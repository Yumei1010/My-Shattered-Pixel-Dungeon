// GPL-3.0-or-later. Regional room & feeling painter probe for Shattered Pixel Dungeon 4.0.3 (0fbf411d).
import com.badlogic.gdx.Preferences;
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.SPDSettings;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.items.Heap;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.items.trinkets.TrapMechanism;
import com.shatteredpixel.shatteredpixeldungeon.items.trinkets.TrinketCatalyst;
import com.shatteredpixel.shatteredpixeldungeon.journal.Document;
import com.shatteredpixel.shatteredpixeldungeon.levels.Level;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.painters.Painter;
import com.shatteredpixel.shatteredpixeldungeon.levels.painters.SewerPainter;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.connection.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.entrance.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.exit.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.traps.Trap;
import com.watabou.noosa.Game;
import com.watabou.utils.Bundle;
import com.watabou.utils.GameSettings;
import com.watabou.utils.Point;
import com.watabou.utils.Random;
import com.watabou.utils.SparseArray;
import java.lang.reflect.Proxy;
import java.util.*;

public final class RegionalPaintChecks {
    private static final String RADIX62 = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private static final Set<String> CONTENT_ROOMS = Set.of(
            "PlantsRoom", "AquariumRoom", "GrassyGraveRoom", "StudyRoom", "SuspiciousChestRoom");

    private static final Map<String, Object> PREFS_MAP = new HashMap<>();

    private static void setupHeadlessEnv(boolean intro, boolean guideFound) {
        PREFS_MAP.clear();
        PREFS_MAP.put("intro", intro);
        Preferences prefs = (Preferences) Proxy.newProxyInstance(
                Preferences.class.getClassLoader(),
                new Class<?>[]{Preferences.class},
                (proxy, method, args) -> {
                    String name = method.getName();
                    if (name.equals("getBoolean")) {
                        Object v = PREFS_MAP.get(args[0]);
                        return v instanceof Boolean ? v : (args.length > 1 ? args[1] : false);
                    }
                    if (name.equals("getInteger")) {
                        Object v = PREFS_MAP.get(args[0]);
                        return v instanceof Integer ? v : (args.length > 1 ? args[1] : 0);
                    }
                    if (name.equals("getString")) {
                        Object v = PREFS_MAP.get(args[0]);
                        return v instanceof String ? v : (args.length > 1 ? args[1] : "");
                    }
                    if (name.equals("putBoolean") || name.equals("putInteger") || name.equals("putString")) {
                        PREFS_MAP.put((String) args[0], args[1]);
                        return proxy;
                    }
                    if (name.equals("contains")) return PREFS_MAP.containsKey(args[0]);
                    if (name.equals("flush")) return null;
                    return proxy;
                });
        GameSettings.set(prefs);
        SPDSettings.intro(intro);

        Bundle pages = new Bundle();
        pages.put(Document.GUIDE_INTRO, guideFound ? 2 : 0);
        pages.put(Document.GUIDE_SEARCHING, guideFound ? 2 : 0);
        Bundle docs = new Bundle();
        docs.put(Document.ADVENTURERS_GUIDE.name(), pages);
        Bundle root = new Bundle();
        root.put("documents", docs);
        Document.restore(root);
    }

    private static String encodeRow(int[] map, int width, int y) {
        StringBuilder sb = new StringBuilder("row ");
        for (int x = 0; x < width; x++) {
            int t = map[y * width + x];
            if (t < 0 || t >= RADIX62.length()) throw new AssertionError("Unsupported terrain " + t);
            sb.append(RADIX62.charAt(t));
        }
        return sb.toString();
    }

    private static void emitLevel(Level level, List<Room> order, boolean includeNext, boolean includeContent) {
        System.out.println("map " + level.width() + " " + level.height() + " " + level.entrance() + " " + level.exit());
        for (int i = 0; i < order.size(); i++) {
            Room r = order.get(i);
            String cat = r instanceof StandardRoom ? ((StandardRoom) r).sizeCat.name() : "NONE";
            System.out.printf("room %d %s %s %d %d %d %d%n", i, r.getClass().getSimpleName(), cat,
                    r.left, r.top, r.right, r.bottom);
            for (Room n : r.connected.keySet()) {
                int j = order.indexOf(n);
                Room.Door d = r.connected.get(n);
                if (j < 0 || d == null || n.connected.get(r) != d) throw new AssertionError("Invalid edge");
                if (i < j) System.out.printf("edge %d %d %d %d %s%n", i, j, d.x, d.y, d.type);
            }
        }
        for (int i = 0; i < level.map.length; i++) {
            Trap t = level.traps.get(i);
            if (t != null) {
                System.out.printf("trap %d %s %b %b%n", i, t.getClass().getSimpleName(), t.visible, t.active);
            }
        }
        if (includeContent) {
            for (int i = 0; i < level.map.length; i++) {
                if (level.plants.get(i) != null) System.out.println("plant " + i);
                Heap h = level.heaps.get(i);
                if (h != null) System.out.println("heap " + i + " " + h.type);
            }
            List<Integer> mobCells = new ArrayList<>();
            for (var m : level.mobs) mobCells.add(m.pos);
            Collections.sort(mobCells);
            for (int pos : mobCells) System.out.println("mob " + pos);
        }
        for (int y = 0; y < level.height(); y++) {
            System.out.println(encodeRow(level.map, level.width(), y));
        }
        if (includeNext) System.out.println("next " + Random.Long());
    }

    private static final class FloorProbe extends SewerLevel {
        final List<Room> builtOrder = new ArrayList<>();
        boolean hasContentRoom;

        @Override protected ArrayList<Room> initRooms() {
            ArrayList<Room> input = new ArrayList<>();
            input.add(roomEntrance = EntranceRoom.createEntrance());
            input.add(roomExit = ExitRoom.createExit());
            boolean large = feeling == Feeling.LARGE;
            int budget = standardRooms(large);
            if (large) budget = (int) Math.ceil(1.5 * budget);
            for (int remaining = budget; remaining > 0; ) {
                StandardRoom room = StandardRoom.createRoom();
                if (!room.setSizeCat(remaining)) continue;
                remaining -= room.sizeFactor();
                input.add(room);
            }
            for (Room r : input) {
                if (CONTENT_ROOMS.contains(r.getClass().getSimpleName())) hasContentRoom = true;
            }
            return input;
        }

        @Override protected com.shatteredpixel.shatteredpixeldungeon.levels.builders.Builder builder() {
            var delegate = super.builder();
            return new com.shatteredpixel.shatteredpixeldungeon.levels.builders.Builder() {
                @Override public ArrayList<Room> build(ArrayList<Room> input) {
                    ArrayList<Room> result = delegate.build(input);
                    if (result != null) {
                        builtOrder.clear();
                        builtOrder.addAll(result);
                    }
                    return result;
                }
            };
        }

        @Override protected Painter painter() {
            if (hasContentRoom) {
                return new Painter() {
                    @Override public boolean paint(Level level, ArrayList<Room> rooms) {
                        return true;
                    }
                };
            }
            return super.painter();
        }

        boolean runBuild() {
            initContainers();
            return build();
        }

        Painter makePainter(boolean env) {
            int traps = nTraps();
            SewerPainter p = env ? new SewerPainter() : new SewerPainter() {
                @Override protected void decorate(Level level, ArrayList<Room> rooms) {}
            };
            if (env) {
                p.setWater(feeling == Level.Feeling.WATER ? 0.85f : 0.30f, 5)
                 .setGrass(feeling == Level.Feeling.GRASS ? 0.80f : 0.20f, 4)
                 .setTraps(traps, trapClasses(), trapChances());
            } else {
                p.setTraps(0, trapClasses(), trapChances());
            }
            return p;
        }

        @Override public Heap drop(Item item, int cell) {
            if (item == null) return new Heap();
            return super.drop(item, cell);
        }

        void addPrizeItem() {
            itemsToSpawn.add(new TrinketCatalyst());
        }

        void initContainers() {
            transitions = new ArrayList<>();
            mobs = new HashSet<>();
            heaps = new SparseArray<>();
            traps = new SparseArray<>();
            plants = new SparseArray<>();
            blobs = new HashMap<>();
        }
    }

    private static void runFloors() {
        setupHeadlessEnv(false, true);
        Level.Feeling[] feelings = {
                Level.Feeling.NONE, Level.Feeling.LARGE, Level.Feeling.WATER, Level.Feeling.GRASS,
                Level.Feeling.CHASM, Level.Feeling.TRAPS, Level.Feeling.SECRETS, Level.Feeling.DARK
        };
        Set<String> seenRooms = new HashSet<>();
        Set<String> seenEdges = new HashSet<>();
        int emitted = 0;

        for (int depth = 1; depth <= 4; depth++) {
            Dungeon.depth = depth;
            for (Level.Feeling feeling : feelings) {
                int target = (feeling == Level.Feeling.NONE) ? 4 : 2;
                int found = 0;
                for (long seed = 0; seed < 400 && found < target; seed++) {
                    Random.pushGenerator(seed);
                    try {
                        FloorProbe probe = new FloorProbe();
                        probe.feeling = feeling;
                        if (!probe.runBuild()) throw new AssertionError("Build failed");
                        if (probe.hasContentRoom) continue;
                        System.out.printf("case %d %d %s%n", seed, depth, feeling.name());
                        emitLevel(probe, probe.builtOrder, true, false);
                        for (Room r : probe.builtOrder) {
                            String name = r.getClass().getSimpleName();
                            seenRooms.add(name);
                            if (name.equals("RingRoom")) {
                                seenRooms.add(Math.min(r.width(), r.height()) >= 10 ? "RingRoom:big" : "RingRoom:small");
                            }
                            for (Room.Door d : r.connected.values()) seenEdges.add(d.type.name());
                        }
                        found++;
                        emitted++;
                    } finally {
                        Random.popGenerator();
                    }
                }
                if (found < target) throw new AssertionError("Insufficient cases for d=" + depth + " f=" + feeling);
            }
        }

        // Supplement specific seeds if any rare room style or connector wasn't hit yet.
        List<String> required = List.of(
                "WaterBridgeEntranceRoom", "RegionDecoPatchEntranceRoom", "RingEntranceRoom", "CircleBasinEntranceRoom",
                "WaterBridgeExitRoom", "RegionDecoPatchExitRoom", "RingExitRoom", "CircleBasinExitRoom",
                "SewerPipeRoom", "RingRoom:small", "RingRoom:big", "WaterBridgeRoom", "RegionDecoPatchRoom",
                "CircleBasinRoom", "PlatformRoom", "BurnedRoom", "FissureRoom", "StripedRoom", "MinefieldRoom",
                "TunnelRoom", "BridgeRoom", "WalkwayRoom", "RingTunnelRoom", "RingBridgeRoom");
        for (String req : required) {
            if (seenRooms.contains(req)) continue;
            boolean hit = false;
            for (int depth = 3; depth <= 4 && !hit; depth++) {
                Dungeon.depth = depth;
                for (long seed = 400; seed < 4000 && !hit; seed++) {
                    Random.pushGenerator(seed);
                    try {
                        FloorProbe probe = new FloorProbe();
                        probe.feeling = Level.Feeling.LARGE;
                        if (!probe.runBuild() || probe.hasContentRoom) continue;
                        boolean matches = false;
                        for (Room r : probe.builtOrder) {
                            String name = r.getClass().getSimpleName();
                            if (name.equals(req) || (req.equals("RingRoom:big") && name.equals("RingRoom")
                                    && Math.min(r.width(), r.height()) >= 10)
                                    || (req.equals("RingRoom:small") && name.equals("RingRoom")
                                    && Math.min(r.width(), r.height()) < 10)) {
                                matches = true;
                            }
                        }
                        if (!matches) continue;
                        System.out.printf("case %d %d %s%n", seed, depth, probe.feeling.name());
                        emitLevel(probe, probe.builtOrder, true, false);
                        for (Room r : probe.builtOrder) {
                            String name = r.getClass().getSimpleName();
                            seenRooms.add(name);
                            if (name.equals("RingRoom")) {
                                seenRooms.add(Math.min(r.width(), r.height()) >= 10 ? "RingRoom:big" : "RingRoom:small");
                            }
                        }
                        hit = true;
                        emitted++;
                    } finally {
                        Random.popGenerator();
                    }
                }
            }
            if (!hit) throw new AssertionError("Never covered required room: " + req);
        }
        System.err.println("Regional floors emitted: " + emitted + ", rooms: " + seenRooms.size() + ", edges: " + seenEdges);
    }

    private static StandardRoom makeRoom(StandardRoom r, StandardRoom.SizeCategory cat, int l, int t, int ri, int b) {
        r.sizeCat = cat;
        r.set(l, t, ri, b);
        return r;
    }

    private static void paintGraph(String label, int depth, Level.Feeling feeling, boolean hideEntrance,
                                   boolean env, boolean includeNext, boolean includeContent,
                                   boolean withPrize, long seed, List<Room> rooms) {
        setupHeadlessEnv(hideEntrance, !hideEntrance);
        Dungeon.depth = depth;
        if (includeContent) {
            Random.pushGenerator(0);
            try { Generator.fullReset(); } finally { Random.popGenerator(); }
        }
        Random.pushGenerator(seed);
        try {
            FloorProbe probe = new FloorProbe();
            probe.feeling = feeling;
            probe.initContainers();
            if (withPrize) probe.addPrizeItem();
            Painter painter = probe.makePainter(env);
            ArrayList<Room> list = new ArrayList<>(rooms);
            if (!painter.paint(probe, list)) throw new AssertionError("Painter rejected " + label);
            System.out.printf("case %s %d %s %b %b %d %.1f%n", label, depth, feeling.name(),
                    hideEntrance, env, seed, TrapMechanism.revealHiddenTrapChance());
            emitLevel(probe, rooms, includeNext, includeContent);
        } finally {
            Random.popGenerator();
        }
    }

    private static void connect(Room a, Room b) {
        if (!a.connect(b)) throw new AssertionError("Failed to connect " + a + " and " + b);
    }

    private static List<Room> wrapMiddle(Room mid, int depth) {
        Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL,
                mid.left - 5, mid.top, mid.left, mid.top + 4);
        Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL,
                mid.right, mid.top, mid.right + 5, mid.top + 4);
        connect(ent, mid);
        connect(mid, ext);
        return List.of(ent, mid, ext);
    }

    private static List<Room> wrapPair(Room first, Room second) {
        Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL,
                first.left - 8, first.top, first.left - 3, first.top + 4);
        Room t1 = new TunnelRoom();
        t1.set(first.left - 3, first.top, first.left, first.top + 4);
        Room t2 = new TunnelRoom();
        t2.set(second.right, second.top, second.right + 3, second.top + 4);
        Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL,
                second.right + 3, second.top, second.right + 8, second.top + 4);
        connect(ent, t1);
        connect(t1, first);
        connect(first, second);
        connect(second, t2);
        connect(t2, ext);
        return List.of(ent, t1, first, second, t2, ext);
    }

    private static void requireEdgeType(List<Room> rooms, int a, int b, Room.Door.Type expected, String label) {
        Room.Door d = rooms.get(a).connected.get(rooms.get(b));
        if (d == null || d.type != expected)
            throw new AssertionError(label + ": expected edge(" + a + "," + b + ")=" + expected + ", got " + (d == null ? "null" : d.type));
    }

    private static void runRooms() {
        // Content-sampling rooms (verified for exact terrain, merges, passages, and content cell positions)
        paintGraph("plants_small", 3, Level.Feeling.NONE, false, true, false, true, false, 11,
                wrapMiddle(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 4, 4), 3));
        paintGraph("plants_wide", 3, Level.Feeling.NONE, false, true, false, true, false, 12,
                wrapMiddle(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 8, 6), 3));
        paintGraph("plants_tall", 3, Level.Feeling.NONE, false, true, false, true, false, 13,
                wrapMiddle(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 8), 3));
        paintGraph("plants_large", 3, Level.Feeling.NONE, false, true, false, true, false, 14,
                wrapMiddle(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10), 3));
        paintGraph("aquarium_normal", 3, Level.Feeling.NONE, false, true, false, true, false, 15,
                wrapMiddle(makeRoom(new AquariumRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6), 3));
        paintGraph("aquarium_large", 3, Level.Feeling.NONE, false, true, false, true, false, 16,
                wrapMiddle(makeRoom(new AquariumRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10), 3));
        paintGraph("grave_wide", 3, Level.Feeling.NONE, false, true, false, true, false, 1,
                wrapMiddle(makeRoom(new GrassyGraveRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 5), 3));
        paintGraph("grave_tall", 3, Level.Feeling.NONE, false, true, false, true, false, 1,
                wrapMiddle(makeRoom(new GrassyGraveRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 7), 3));
        paintGraph("study_normal", 3, Level.Feeling.NONE, false, true, true, true, true, 2,
                wrapMiddle(makeRoom(new StudyRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6), 3));
        paintGraph("study_large", 3, Level.Feeling.NONE, false, true, true, true, true, 2,
                wrapMiddle(makeRoom(new StudyRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10), 3));
        paintGraph("suspicious_chest", 3, Level.Feeling.NONE, false, true, true, true, true, 1,
                wrapMiddle(makeRoom(new SuspiciousChestRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5), 3));
        paintGraph("suspicious_mimic", 3, Level.Feeling.NONE, false, true, false, true, true, 5,
                wrapMiddle(makeRoom(new SuspiciousChestRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5), 3));

        // Pure-terrain & content special merges (buffered with TunnelRooms so the target pair actually merges!)
        {
            var g = wrapPair(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_plants_plants", 3, Level.Feeling.NONE, false, true, false, true, false, 29, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_plants_plants");
        }
        {
            var g = wrapPair(makeRoom(new PlantsRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new GrassyGraveRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_plants_grave", 3, Level.Feeling.NONE, false, true, false, true, false, 2, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_plants_grave");
        }
        {
            var g = wrapPair(makeRoom(new GrassyGraveRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new GrassyGraveRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_grave_grave", 3, Level.Feeling.NONE, false, true, false, true, false, 1, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_grave_grave");
        }
        {
            var g = wrapPair(makeRoom(new StripedRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new StripedRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_striped_pair", 3, Level.Feeling.NONE, false, true, true, false, false, 32, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_striped_pair");
        }
        {
            var g = wrapPair(makeRoom(new PlatformRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new PlatformRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_platform_pair", 3, Level.Feeling.NONE, false, true, true, false, false, 33, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_platform_pair");
        }
        {
            var g = wrapPair(makeRoom(new WaterBridgeRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 6),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 7, 0, 13, 6));
            paintGraph("merge_waterbridge_empty", 3, Level.Feeling.NONE, false, true, true, false, false, 34, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_waterbridge_empty");
        }
        {
            var g = wrapPair(makeRoom(new BurnedRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 10, 0, 16, 6));
            paintGraph("merge_burned_blocked", 3, Level.Feeling.NONE, false, true, true, false, false, 35, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.UNLOCKED, "merge_burned_blocked");
        }
        {
            var g = wrapPair(makeRoom(new BurnedRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 10, 0, 16, 9));
            paintGraph("merge_burned_empty", 3, Level.Feeling.NONE, false, true, true, false, false, 3, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_burned_empty");
        }
        {
            var g = wrapPair(makeRoom(new MinefieldRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 10, 0, 16, 6));
            paintGraph("merge_minefield_blocked", 3, Level.Feeling.NONE, false, true, true, false, false, 36, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.UNLOCKED, "merge_minefield_blocked");
        }
        {
            var g = wrapPair(makeRoom(new MinefieldRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 10, 0, 16, 9));
            paintGraph("merge_minefield_empty", 3, Level.Feeling.NONE, false, true, true, false, false, 1, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.REGULAR, "merge_minefield_empty");
        }
        {
            var g = wrapPair(makeRoom(new SewerPipeRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                             makeRoom(new SewerPipeRoom(), StandardRoom.SizeCategory.NORMAL, 10, 0, 17, 7));
            paintGraph("merge_sewerpipe_pair", 3, Level.Feeling.NONE, false, true, true, false, false, 37, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.WATER, "merge_sewerpipe_pair");
        }
        {
            var g = wrapPair(makeRoom(new SewerPipeRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6),
                             makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 6, 0, 12, 6));
            paintGraph("merge_sewerpipe_empty", 3, Level.Feeling.NONE, false, true, true, false, false, 38, g);
            requireEdgeType(g, 2, 3, Room.Door.Type.UNLOCKED, "merge_sewerpipe_empty");
        }

        // Entrance merge depth<=2 vs depth=3, and Large multi-merge
        {
            Room ent2 = makeRoom(new WaterBridgeEntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 7);
            Room mid2 = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.LARGE, 7, 0, 17, 10);
            Room ext2 = makeRoom(new WaterBridgeExitRoom(), StandardRoom.SizeCategory.NORMAL, 17, 0, 24, 7);
            connect(ent2, mid2);
            connect(mid2, ext2);
            paintGraph("entrance_merge_d2", 2, Level.Feeling.NONE, false, true, true, false, false, 39, List.of(ent2, mid2, ext2));
        }
        {
            Room ent3 = makeRoom(new WaterBridgeEntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 7);
            Room mid3 = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.LARGE, 7, 0, 17, 10);
            Room ext3 = makeRoom(new WaterBridgeExitRoom(), StandardRoom.SizeCategory.NORMAL, 17, 0, 24, 7);
            connect(ent3, mid3);
            connect(mid3, ext3);
            paintGraph("entrance_merge_d3", 3, Level.Feeling.NONE, false, true, true, false, false, 39, List.of(ent3, mid3, ext3));
        }

        // CircleBasin odd sizes 11, 13, 15, 17
        for (int size : new int[]{11, 13, 15, 17}) {
            StandardRoom.SizeCategory cat = size >= 15 ? StandardRoom.SizeCategory.GIANT : StandardRoom.SizeCategory.LARGE;
            paintGraph("circle_basin_" + size, 3, Level.Feeling.NONE, false, true, true, false, false, 40 + size,
                    wrapMiddle(makeRoom(new CircleBasinRoom(), cat, 0, 0, size - 1, size - 1), 3));
        }

        // FissureRoom tiny (5x5) and large (9x9)
        paintGraph("fissure_tiny", 3, Level.Feeling.NONE, false, true, true, false, false, 60,
                wrapMiddle(makeRoom(new FissureRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 4, 4), 3));
        paintGraph("fissure_large", 3, Level.Feeling.NONE, false, true, true, false, false, 61,
                wrapMiddle(makeRoom(new FissureRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10), 3));

        // RingRoom small (7x7) and large (11x11)
        paintGraph("ring_small", 3, Level.Feeling.NONE, false, true, true, false, false, 62,
                wrapMiddle(makeRoom(new RingRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 6, 6), 3));
        paintGraph("ring_large", 3, Level.Feeling.NONE, false, true, true, true, true, 63,
                wrapMiddle(makeRoom(new RingRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10), 3));

        // SewerPipe 1-door (branch) and 3-door (perimeter)
        {
            Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5);
            Room mid = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 5, 0, 11, 6);
            Room pipe = makeRoom(new SewerPipeRoom(), StandardRoom.SizeCategory.NORMAL, 5, 6, 11, 12);
            Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL, 11, 0, 16, 5);
            connect(ent, mid);
            connect(mid, pipe);
            connect(mid, ext);
            paintGraph("pipe_1door", 3, Level.Feeling.NONE, false, true, true, false, false, 64, List.of(ent, mid, pipe, ext));
        }
        {
            Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5);
            Room pipe = makeRoom(new SewerPipeRoom(), StandardRoom.SizeCategory.LARGE, 5, 0, 15, 10);
            Room side = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 5, 10, 11, 15);
            Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL, 15, 0, 20, 5);
            connect(ent, pipe);
            connect(pipe, side);
            connect(pipe, ext);
            paintGraph("pipe_3door", 3, Level.Feeling.NONE, false, true, true, false, false, 65, List.of(ent, pipe, side, ext));
        }

        // Tutorial hideEntranceDoors on depth 1 and 2 (base-only so unseeded guidebook drop does not touch grass)
        {
            Room ent = makeRoom(new WaterBridgeEntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 7);
            Room mid = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 7, 0, 13, 7);
            Room ext = makeRoom(new WaterBridgeExitRoom(), StandardRoom.SizeCategory.NORMAL, 13, 0, 20, 7);
            connect(ent, mid);
            connect(mid, ext);
            paintGraph("tutorial_hide_d1", 1, Level.Feeling.NONE, true, false, true, false, false, 70, List.of(ent, mid, ext));
        }
        {
            Room ent = makeRoom(new RegionDecoPatchEntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 7, 7);
            Room mid = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 7, 0, 13, 7);
            Room ext = makeRoom(new RegionDecoPatchExitRoom(), StandardRoom.SizeCategory.NORMAL, 13, 0, 20, 7);
            connect(ent, mid);
            connect(mid, ext);
            paintGraph("tutorial_hide_d2", 2, Level.Feeling.NONE, true, false, true, false, false, 71, List.of(ent, mid, ext));
        }

        // Secrets feeling: two 2-standard-room clusters joined through a tunnel bridge (CanHide allows hiding bridge doors)
        {
            Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5);
            Room a = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 5, 0, 10, 5);
            Room t = new TunnelRoom();
            t.set(10, 0, 13, 5);
            Room b = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 13, 0, 18, 5);
            Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL, 18, 0, 23, 5);
            connect(ent, a);
            connect(a, t);
            connect(t, b);
            connect(b, ext);
            paintGraph("secrets_two_clusters", 4, Level.Feeling.SECRETS, false, true, true, false, false, 72,
                    List.of(ent, a, t, b, ext));
        }

        // Adjacent-but-unconnected bridge rooms (BridgeRoom + WalkwayRoom share wall without edge; RingBridge connected to Bridge)
        {
            Room ent = makeRoom(new EntranceRoom(), StandardRoom.SizeCategory.NORMAL, 0, 0, 5, 5);
            Room bridge = new BridgeRoom();
            bridge.set(5, 0, 10, 5);
            Room walkway = new WalkwayRoom();
            walkway.set(5, 5, 10, 10);
            Room mid = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 0, 5, 5, 10);
            Room side = makeRoom(new EmptyRoom(), StandardRoom.SizeCategory.NORMAL, 10, 6, 16, 10);
            Room rbridge = new RingBridgeRoom();
            rbridge.set(10, 0, 16, 6);
            Room ext = makeRoom(new ExitRoom(), StandardRoom.SizeCategory.NORMAL, 16, 0, 21, 5);
            if (!bridge.addNeigbour(walkway)) throw new AssertionError("Expected bridge-walkway neighbour");
            connect(ent, bridge);
            connect(ent, mid);
            connect(mid, walkway);
            connect(walkway, side);
            connect(bridge, rbridge);
            connect(rbridge, ext);
            if (bridge.connected.containsKey(walkway)) throw new AssertionError("Bridge and walkway must stay unconnected");
            paintGraph("bridge_adjacent_unconnected", 3, Level.Feeling.NONE, false, true, true, false, false, 73,
                    List.of(ent, bridge, walkway, mid, side, rbridge, ext));
        }

        // TrapMechanism +2 -> TrapRevealChance = 0.3f across BurnedRoom, MinefieldRoom, and Feeling.TRAPS
        {
            Hero hero = new Hero();
            TrapMechanism tm = new TrapMechanism();
            tm.level(2);
            tm.collect(hero.belongings.backpack);
            Dungeon.hero = hero;
            try {
                var g = wrapPair(makeRoom(new BurnedRoom(), StandardRoom.SizeCategory.LARGE, 0, 0, 10, 10),
                                 makeRoom(new MinefieldRoom(), StandardRoom.SizeCategory.LARGE, 10, 0, 20, 10));
                paintGraph("trap_reveal_03", 3, Level.Feeling.TRAPS, false, true, true, false, false, 74, g);
            } finally {
                Dungeon.hero = null;
            }
        }
    }

    public static void main(String[] args) {
        Game.version = "4.0.3";
        Locale.setDefault(Locale.ROOT);
        if (args.length == 0 || args[0].equals("floors")) {
            runFloors();
        } else if (args[0].equals("rooms")) {
            runRooms();
        } else {
            throw new IllegalArgumentException("Unknown mode: " + args[0]);
        }
    }
}
