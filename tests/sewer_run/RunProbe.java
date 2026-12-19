// GPL-3.0-or-later. Headless host for SPD 4.0.3 (0fbf411d).
package com.shatteredpixel.shatteredpixeldungeon.levels;

import com.badlogic.gdx.Preferences;
import com.shatteredpixel.shatteredpixeldungeon.*;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.HeroClass;
import com.shatteredpixel.shatteredpixeldungeon.items.*;
import com.shatteredpixel.shatteredpixeldungeon.journal.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.secret.SecretRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.special.SpecialRoom;
import com.watabou.noosa.Game;
import com.watabou.utils.*;
import java.lang.reflect.Proxy;
import java.io.*;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.Armor;
import com.shatteredpixel.shatteredpixeldungeon.actors.mobs.npcs.Ghost;
import java.util.*;
import java.util.stream.Collectors;

public final class RunProbe {
    static Object field(Class<?> type, String name, Object value) throws Exception {
        var f = type.getDeclaredField(name);
        f.setAccessible(true);
        if (value != null) f.set(null, value);
        return f.get(null);
    }
    static String names(List<? extends Class<?>> types) {
        return types.stream().map(Class::getSimpleName).collect(Collectors.joining(","));
    }
    static void headless() throws Exception {
        com.shatteredpixel.shatteredpixeldungeon.tiles.TileSheetChecks.installHeadlessTextures();
        Game.versionCode = 932;
        Game.version = "4.0.3";
        GameSettings.set((Preferences) Proxy.newProxyInstance(Preferences.class.getClassLoader(),
            new Class[]{Preferences.class}, (proxy, method, args) -> {
                if (method.getReturnType() == Preferences.class) return proxy;
                if (args != null && args.length > 1) return args[0].equals(SPDSettings.KEY_INTRO) ? false : args[1];
                if (method.getReturnType() == boolean.class) return false;
                if (method.getReturnType() == int.class) return 0;
                return null;
            }));
        field(Badges.class, "global", new HashSet<>(EnumSet.allOf(Badges.Badge.class)));
        field(Journal.class, "loaded", true);
        field(Bones.class, "depth", 0);
        GamesInProgress.selectedClass = HeroClass.WARRIOR;
        Bundle docs = new Bundle(), root = new Bundle();
        for (Document doc : Document.values()) {
            Bundle pages = new Bundle();
            for (String page : doc.pageNames()) pages.put(page, 2);
            docs.put(doc.name(), pages);
        }
        root.put("documents", docs);
        Document.restore(root);
    }
    public static void main(String[] args) throws Exception {
        headless();
        for (String arg : args) {
            Dungeon.seed = Long.parseLong(arg);
            Dungeon.init();
            for (int d = 1; d <= 5; ++d) {
                Dungeon.depth = d;
                RegularLevel l = (RegularLevel)Dungeon.newLevel();
                if (Boolean.getBoolean("scan")) {
                    System.out.printf("%s %d %s %s%n", arg, d, l.feeling,
                        l.rooms.stream().map(r -> name(r)).collect(Collectors.joining(",")));
                } else {
                    output(l);
                }
            }
        }
        if (!Boolean.getBoolean("scan")) {
            order("SecretLibraryRoom", "scrollChances");
            order("SecretLaboratoryRoom", "potionChances");
        }
    }

    static void order(String name, String key) throws Exception {
        Class<?> cls = Class.forName("com.shatteredpixel.shatteredpixeldungeon.levels.rooms.secret." + name);
        Map<?,?> weights = (Map<?,?>)field(cls, key, null);
        System.err.println(name + " " + new HashMap<>(weights).keySet().stream().map(k -> ((Class<?>)k).getSimpleName()).toList());
    }

    static final Map<String, Long> next = new LinkedHashMap<>();
    static int painted;
    public static void room(Room r) {
        mark("draw " + painted++ + " " + name(r));
    }
    public static void mark(String stage) {
        if (Boolean.getBoolean("scan")) return;
        if (stage.equals("attempts")) {
            if (Dungeon.depth < 5) next.merge(stage, 1L, Long::sum);
            return;
        }
        try {
            var stack = (Deque<?>)field(com.watabou.utils.Random.class, "generators", null);
            var bytes = new ByteArrayOutputStream();
            try (var out = new ObjectOutputStream(bytes)) { out.writeObject(stack.peek()); }
            try (var in = new ObjectInputStream(new ByteArrayInputStream(bytes.toByteArray()))) {
                next.put(stage, ((java.util.Random)in.readObject()).nextLong());
            }
        } catch (Exception e) { throw new IllegalStateException(e); }
    }

    static String name(Object o) { return o == null ? "-" : o.getClass().getSimpleName(); }
    static String item(Item i) {
        Object effect = i instanceof Armor a ? a.glyph : i instanceof Weapon w ? w.enchantment : null;
        return i.getClass().getName().replaceAll("^.*[.]", "") + ":" + i.quantity() + ":" + i.level()
            + ":" + i.cursed + ":" + i.cursedKnown + ":" + i.isIdentified() + ":" + name(effect);
    }
    @SuppressWarnings("unchecked")
    static void book(List<String> rows, int cell, Item item) throws Exception {
        if (!(item instanceof com.shatteredpixel.shatteredpixeldungeon.items.artifacts.UnstableSpellbook)) return;
        var scrolls = item.getClass().getDeclaredField("scrolls");
        scrolls.setAccessible(true);
        rows.add("book " + cell + " " + names((List<Class<?>>)scrolls.get(item)));
    }
    static void output(RegularLevel l) throws Exception {
        System.out.println("floor " + Dungeon.seed + " " + Dungeon.depth + " " + l.feeling + " "
            + l.width() + " " + l.height() + " " + l.entrance() + " " + l.exit());
        next.forEach((k,v) -> System.out.println(k + " " + v));
        next.clear();
        painted = 0;
        System.out.println("special " + names(SpecialRoom.runSpecials));
        System.out.println("secret " + names(SecretRoom.runSecrets));
        System.out.println("remaining " + Arrays.toString((int[])field(SecretRoom.class,"regionSecretsThisRun",null))
            + " " + field(SpecialRoom.class,"pitNeededDepth",null) + " " + Dungeon.LimitedDrops.LAB_ROOM.count);
        var rows = new ArrayList<String>();
        var doors = new TreeSet<Integer>();
        for (Room r : l.rooms) {
            rows.add("room " + name(r) + " " + r.left + " " + r.top + " " + r.right + " " + r.bottom);
            for (var door : r.connected.values()) doors.add(l.pointToCell(door));
        }
        for (int pos : doors) rows.add("door " + pos + " " + l.map[pos]);
        for (var m : l.mobs) {
            rows.add("mob " + name(m) + " " + m.pos);
            if (m instanceof com.shatteredpixel.shatteredpixeldungeon.actors.mobs.Mimic mimic && mimic.items != null)
                for (var i : mimic.items) {
                    rows.add("carry " + m.pos + " " + item(i));
                    book(rows, m.pos, i);
                }
            if (m instanceof com.shatteredpixel.shatteredpixeldungeon.actors.mobs.Statue statue)
                rows.add("carry " + m.pos + " " + item(statue.weapon()));
            if (m instanceof com.shatteredpixel.shatteredpixeldungeon.actors.mobs.ArmoredStatue statue)
                rows.add("carry " + m.pos + " " + item(statue.armor()));
        }
        for (var t : l.traps.valueList()) rows.add("trap " + name(t) + " " + t.pos + " " + t.visible + " " + t.active);
        for (var p : l.plants.valueList()) rows.add("plant " + name(p) + " " + p.pos);
        var fire = l.blobs.get(com.shatteredpixel.shatteredpixeldungeon.actors.blobs.SacrificialFire.class);
        if (fire != null) {
            var prize = fire.getClass().getDeclaredField("prize");
            prize.setAccessible(true);
            for (int cell = 0; cell < fire.cur.length; ++cell)
                if (fire.cur[cell] > 0)
                    rows.add("altar " + cell + " " + fire.cur[cell] + " " + item((Item)prize.get(fire)));
        }
        for (var h : l.heaps.valueList())
            for (var i : h.items) {
                rows.add("item " + h.pos + " " + h.type + " " + item(i));
                book(rows, h.pos, i);
            }
        if (l.mobs.stream().anyMatch(m -> m instanceof Ghost))
            rows.add("ghost " + item(Ghost.Quest.weapon) + " " + item(Ghost.Quest.armor)
                + " " + name(Ghost.Quest.enchant) + " " + name(Ghost.Quest.glyph));
        rows.stream().sorted().forEach(System.out::println);
        var map = new StringBuilder("map ");
        for (int t : l.map) map.append("0123456789abcdefghijklmnopqrstuvwxyzABCD".charAt(t));
        System.out.println(map);
    }
}
