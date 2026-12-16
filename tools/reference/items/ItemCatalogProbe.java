/*
 * Copyright (C) 2026 My-Shattered-Pixel-Dungeon Contributors
 *
 * Read-only headless introspection probe for P1-02 item & recipe catalog
 * against pinned Shattered Pixel Dungeon v4.0.3 (0fbf411d7e785c4cd99e2459d5361e2c534d65f6).
 */

import com.badlogic.gdx.graphics.Pixmap;
import com.badlogic.gdx.graphics.g2d.Gdx2DPixmap;
import com.shatteredpixel.shatteredpixeldungeon.Assets;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.HeroClass;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.items.Recipe;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.Armor;
import com.shatteredpixel.shatteredpixeldungeon.items.artifacts.Artifact;
import com.shatteredpixel.shatteredpixeldungeon.items.bags.Bag;
import com.shatteredpixel.shatteredpixeldungeon.items.bombs.Bomb;
import com.shatteredpixel.shatteredpixeldungeon.items.food.Food;
import com.shatteredpixel.shatteredpixeldungeon.items.potions.Potion;
import com.shatteredpixel.shatteredpixeldungeon.items.potions.exotic.ExoticPotion;
import com.shatteredpixel.shatteredpixeldungeon.items.rings.Ring;
import com.shatteredpixel.shatteredpixeldungeon.items.scrolls.Scroll;
import com.shatteredpixel.shatteredpixeldungeon.items.scrolls.exotic.ExoticScroll;
import com.shatteredpixel.shatteredpixeldungeon.items.trinkets.Trinket;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.melee.MeleeWeapon;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.MissileWeapon;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.darts.TippedDart;
import com.shatteredpixel.shatteredpixeldungeon.journal.Catalog;
import com.shatteredpixel.shatteredpixeldungeon.plants.Plant;
import com.shatteredpixel.shatteredpixeldungeon.utils.Holiday;
import com.watabou.gltextures.SmartTexture;
import com.watabou.gltextures.TextureCache;
import java.io.File;
import java.lang.reflect.Constructor;
import java.lang.reflect.Field;
import java.lang.reflect.Modifier;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Collections;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

public final class ItemCatalogProbe {

    private static final String PKG_PREFIX = "com.shatteredpixel.shatteredpixeldungeon.";
    private static final String ITEMS_PREFIX = PKG_PREFIX + "items.";

    private static final class HeadlessPixmap extends Pixmap {
        private final int w;
        private final int h;

        HeadlessPixmap(int width, int height) {
            super((Gdx2DPixmap) null);
            this.w = width;
            this.h = height;
        }

        @Override
        public int getWidth() {
            return w;
        }

        @Override
        public int getHeight() {
            return h;
        }
    }

    private static final class HeadlessTexture extends SmartTexture {
        HeadlessTexture(int width, int height) {
            super(new HeadlessPixmap(width, height));
        }
    }

    private static void installHeadlessTextures() throws Exception {
        // Pre-populate TextureCache so ItemSpriteSheet$Icons initializes without libGDX/OpenGL.
        Field allField = TextureCache.class.getDeclaredField("all");
        allField.setAccessible(true);
        @SuppressWarnings("unchecked")
        Map<Object, SmartTexture> all = (Map<Object, SmartTexture>) allField.get(null);
        all.put(Assets.Sprites.ITEMS, new HeadlessTexture(256, 256));
        all.put(Assets.Sprites.ITEM_ICONS, new HeadlessTexture(128, 128));
    }

    private static String esc(String s) {
        if (s == null) return "null";
        StringBuilder sb = new StringBuilder("\"");
        for (int i = 0; i < s.length(); i++) {
            char c = s.charAt(i);
            switch (c) {
                case '\\': sb.append("\\\\"); break;
                case '"': sb.append("\\\""); break;
                case '\n': sb.append("\\n"); break;
                case '\r': sb.append("\\r"); break;
                case '\t': sb.append("\\t"); break;
                default: sb.append(c); break;
            }
        }
        sb.append("\"");
        return sb.toString();
    }

    private static String numList(float[] arr) {
        if (arr == null) return "null";
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append(",");
            float v = arr[i];
            if (v == (long) v) {
                sb.append((long) v);
            } else {
                sb.append(v);
            }
        }
        sb.append("]");
        return sb.toString();
    }

    private static String intList(int[] arr) {
        if (arr == null) return "null";
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append(",");
            sb.append(arr[i]);
        }
        sb.append("]");
        return sb.toString();
    }

    private static String classList(Class<?>[] arr) {
        if (arr == null) return "null";
        StringBuilder sb = new StringBuilder("[");
        for (int i = 0; i < arr.length; i++) {
            if (i > 0) sb.append(",");
            sb.append(esc(arr[i].getName()));
        }
        sb.append("]");
        return sb.toString();
    }

    private static String classMap(Map<? extends Class<?>, ? extends Class<?>> map) {
        List<Map.Entry<? extends Class<?>, ? extends Class<?>>> entries = new ArrayList<>(map.entrySet());
        entries.sort(Comparator.comparing(e -> e.getKey().getName()));
        StringBuilder sb = new StringBuilder("{");
        for (int i = 0; i < entries.size(); i++) {
            if (i > 0) sb.append(",");
            sb.append(esc(entries.get(i).getKey().getName()))
              .append(":")
              .append(esc(entries.get(i).getValue().getName()));
        }
        sb.append("}");
        return sb.toString();
    }

    private static List<String> allClassNames(Path classesDir) throws Exception {
        List<String> names = new ArrayList<>();
        Files.walk(classesDir).filter(p -> p.toString().endsWith(".class")).forEach(p -> {
            String rel = classesDir.relativize(p).toString();
            String cls = rel.substring(0, rel.length() - 6).replace(File.separatorChar, '.').replace('/', '.');
            if (cls.startsWith(PKG_PREFIX)) {
                names.add(cls);
            }
        });
        Collections.sort(names);
        return names;
    }

    public static void main(String[] args) throws Exception {
        if (args.length < 1) {
            System.err.println("Usage: ItemCatalogProbe <classesDir>");
            System.exit(2);
        }
        installHeadlessTextures();

        Path classesDir = Paths.get(args[0]);
        List<String> allNames = allClassNames(classesDir);

        List<Class<?>> itemClasses = new ArrayList<>();
        List<Class<?>> recipeClasses = new ArrayList<>();
        for (String name : allNames) {
            Class<?> c = Class.forName(name, false, ItemCatalogProbe.class.getClassLoader());
            if (Item.class.isAssignableFrom(c)) {
                itemClasses.add(c);
            }
            if (Recipe.class.isAssignableFrom(c)) {
                recipeClasses.add(c);
            }
        }

        Field defaultActionField = Item.class.getDeclaredField("defaultAction");
        defaultActionField.setAccessible(true);
        Field usesTargetingField = Item.class.getDeclaredField("usesTargeting");
        usesTargetingField.setAccessible(true);
        Field levelCapField = Artifact.class.getDeclaredField("levelCap");
        levelCapField.setAccessible(true);

        StringBuilder out = new StringBuilder();
        out.append("{\n");

        // 1. All Item subclasses in bytecode
        out.append("  \"item_classes\": [\n");
        for (int i = 0; i < itemClasses.size(); i++) {
            Class<?> c = itemClasses.get(i);
            int mods = c.getModifiers();
            boolean isAbstract = Modifier.isAbstract(mods);
            boolean isAnon = c.isAnonymousClass();
            boolean isLocal = c.isLocalClass();
            boolean isMember = c.isMemberClass();
            boolean isStatic = Modifier.isStatic(mods);
            boolean outsideItemsDir = !c.getName().startsWith(ITEMS_PREFIX);
            String superName = c.getSuperclass() != null ? c.getSuperclass().getName() : "";
            String enclosingName = c.getEnclosingClass() != null ? c.getEnclosingClass().getName() : "";
            String topLevelName = c.getName().contains("$")
                ? c.getName().substring(0, c.getName().indexOf('$'))
                : c.getName();
            String sourceFile = "core/src/main/java/" + topLevelName.replace('.', '/') + ".java";

            Boolean stackable = null;
            Boolean unique = null;
            Boolean bones = null;
            Boolean upgradable = null;
            Boolean identifiedByDefault = null;
            Boolean usesTargeting = null;
            String defaultAction = null;
            Integer value = null;
            Integer energyVal = null;
            Integer tier = null;
            Integer artifactLevelCap = null;
            Float foodEnergy = null;
            boolean instantiated = false;

            boolean skipDirectBase =
                c == Item.class
                || c == Armor.class
                || c == Artifact.class
                || c == Bag.class
                || c == ExoticPotion.class
                || c == Potion.class
                || c == Ring.class
                || c == MeleeWeapon.class
                || c == Plant.Seed.class;

            if (!isAbstract && !isAnon && !isLocal && !skipDirectBase) {
                try {
                    Constructor<?> ctor = c.getDeclaredConstructor();
                    ctor.setAccessible(true);
                    Item inst = (Item) ctor.newInstance();
                    instantiated = true;
                    stackable = inst.stackable;
                    unique = inst.unique;
                    bones = inst.bones;
                    usesTargeting = (Boolean) usesTargetingField.get(inst);
                    defaultAction = (String) defaultActionField.get(inst);
                    try { upgradable = inst.isUpgradable(); } catch (Throwable ignored) {}
                    try { identifiedByDefault = inst.isIdentified(); } catch (Throwable ignored) {}
                    try { value = inst.value(); } catch (Throwable ignored) {}
                    try { energyVal = inst.energyVal(); } catch (Throwable ignored) {}
                    if (inst instanceof MeleeWeapon) {
                        tier = ((MeleeWeapon) inst).tier;
                    } else if (inst instanceof MissileWeapon) {
                        tier = ((MissileWeapon) inst).tier;
                    } else if (inst instanceof Armor) {
                        tier = ((Armor) inst).tier;
                    }
                    if (inst instanceof Artifact) {
                        artifactLevelCap = (Integer) levelCapField.get(inst);
                    }
                    if (inst instanceof Food) {
                        foodEnergy = ((Food) inst).energy;
                    }
                } catch (Throwable ignored) {
                    // Non-static inner classes (e.g. SpiritBow$SpiritArrow) have no 0-arg constructor.
                }
            }

            out.append("    {")
               .append("\"class\":").append(esc(c.getName())).append(",")
               .append("\"source_file\":").append(esc(sourceFile)).append(",")
               .append("\"super\":").append(esc(superName)).append(",")
               .append("\"enclosing\":").append(esc(enclosingName)).append(",")
               .append("\"abstract\":").append(isAbstract).append(",")
               .append("\"anonymous\":").append(isAnon).append(",")
               .append("\"local\":").append(isLocal).append(",")
               .append("\"member\":").append(isMember).append(",")
               .append("\"static\":").append(isStatic).append(",")
               .append("\"outside_items_dir\":").append(outsideItemsDir).append(",")
               .append("\"instantiated\":").append(instantiated).append(",")
               .append("\"stackable\":").append(stackable).append(",")
               .append("\"unique\":").append(unique).append(",")
               .append("\"bones\":").append(bones).append(",")
               .append("\"upgradable\":").append(upgradable).append(",")
               .append("\"identified_by_default\":").append(identifiedByDefault).append(",")
               .append("\"uses_targeting\":").append(usesTargeting).append(",")
               .append("\"default_action\":").append(esc(defaultAction)).append(",")
               .append("\"value\":").append(value).append(",")
               .append("\"energy_val\":").append(energyVal).append(",")
               .append("\"tier\":").append(tier).append(",")
               .append("\"artifact_level_cap\":").append(artifactLevelCap).append(",")
               .append("\"food_energy\":").append(foodEnergy == null ? "null" : (foodEnergy == foodEnergy.longValue() ? Long.toString(foodEnergy.longValue()) : foodEnergy.toString()))
               .append("}").append(i + 1 < itemClasses.size() ? ",\n" : "\n");
        }
        out.append("  ],\n");

        // 2. Recipe arrays & all Recipe subclasses
        Map<String, List<String>> recipeBuckets = new LinkedHashMap<>();
        for (String arrName : new String[]{"variableRecipes", "oneIngredientRecipes", "twoIngredientRecipes", "threeIngredientRecipes"}) {
            Field f = Recipe.class.getDeclaredField(arrName);
            f.setAccessible(true);
            Recipe[] arr = (Recipe[]) f.get(null);
            for (Recipe r : arr) {
                recipeBuckets.computeIfAbsent(r.getClass().getName(), k -> new ArrayList<>()).add(arrName);
            }
        }

        Field fIn = Recipe.SimpleRecipe.class.getDeclaredField("inputs");
        Field fQty = Recipe.SimpleRecipe.class.getDeclaredField("inQuantity");
        Field fCost = Recipe.SimpleRecipe.class.getDeclaredField("cost");
        Field fOut = Recipe.SimpleRecipe.class.getDeclaredField("output");
        Field fOutQ = Recipe.SimpleRecipe.class.getDeclaredField("outQuantity");
        fIn.setAccessible(true);
        fQty.setAccessible(true);
        fCost.setAccessible(true);
        fOut.setAccessible(true);
        fOutQ.setAccessible(true);

        out.append("  \"recipe_classes\": [\n");
        for (int i = 0; i < recipeClasses.size(); i++) {
            Class<?> c = recipeClasses.get(i);
            boolean isAbstract = Modifier.isAbstract(c.getModifiers());
            boolean isSimple = !isAbstract && Recipe.SimpleRecipe.class.isAssignableFrom(c);
            String superName = c.getSuperclass() != null ? c.getSuperclass().getName() : "";
            List<String> buckets = recipeBuckets.getOrDefault(c.getName(), Collections.emptyList());

            Class<?>[] ins = null;
            int[] qtys = null;
            Integer cost = null;
            Class<?> outCls = null;
            Integer outQty = null;

            if (isSimple) {
                Constructor<?> ctor = c.getDeclaredConstructor();
                ctor.setAccessible(true);
                Recipe.SimpleRecipe r = (Recipe.SimpleRecipe) ctor.newInstance();
                ins = (Class<?>[]) fIn.get(r);
                qtys = (int[]) fQty.get(r);
                cost = (Integer) fCost.get(r);
                outCls = (Class<?>) fOut.get(r);
                outQty = (Integer) fOutQ.get(r);
            }

            StringBuilder bJson = new StringBuilder("[");
            for (int j = 0; j < buckets.size(); j++) {
                if (j > 0) bJson.append(",");
                bJson.append(esc(buckets.get(j)));
            }
            bJson.append("]");

            out.append("    {")
               .append("\"class\":").append(esc(c.getName())).append(",")
               .append("\"super\":").append(esc(superName)).append(",")
               .append("\"abstract\":").append(isAbstract).append(",")
               .append("\"is_simple_recipe\":").append(isSimple).append(",")
               .append("\"registered_buckets\":").append(bJson).append(",")
               .append("\"inputs\":").append(classList(ins)).append(",")
               .append("\"in_quantity\":").append(intList(qtys)).append(",")
               .append("\"cost\":").append(cost).append(",")
               .append("\"output\":").append(esc(outCls != null ? outCls.getName() : null)).append(",")
               .append("\"out_quantity\":").append(outQty)
               .append("}").append(i + 1 < recipeClasses.size() ? ",\n" : "\n");
        }
        out.append("  ],\n");

        // 3. Static mapping tables used by dynamic recipes & transformations
        Field fBombCosts = Bomb.EnhanceBomb.class.getDeclaredField("bombCosts");
        fBombCosts.setAccessible(true);
        @SuppressWarnings("unchecked")
        Map<Class<? extends Bomb>, Integer> bombCosts = (Map<Class<? extends Bomb>, Integer>) fBombCosts.get(null);

        Field fStones = Scroll.ScrollToStone.class.getDeclaredField("stones");
        fStones.setAccessible(true);
        @SuppressWarnings("unchecked")
        Map<Class<? extends Scroll>, Class<?>> scrollToStone = (Map<Class<? extends Scroll>, Class<?>>) fStones.get(null);

        Field fDartTypes = TippedDart.class.getDeclaredField("types");
        fDartTypes.setAccessible(true);
        @SuppressWarnings("unchecked")
        Map<Class<?>, Class<?>> dartTypes = (Map<Class<?>, Class<?>>) fDartTypes.get(null);

        out.append("  \"static_maps\": {\n");
        out.append("    \"exotic_potions\":").append(classMap(ExoticPotion.regToExo)).append(",\n");
        out.append("    \"exotic_scrolls\":").append(classMap(ExoticScroll.regToExo)).append(",\n");
        out.append("    \"scroll_to_stone\":").append(classMap(scrollToStone)).append(",\n");
        out.append("    \"seed_to_potion\":").append(classMap(Potion.SeedToPotion.types)).append(",\n");
        out.append("    \"seed_to_tipped_dart\":").append(classMap(dartTypes)).append(",\n");
        out.append("    \"enhance_bomb\": [\n");
        List<Map.Entry<Class<? extends Item>, Class<? extends Bomb>>> bombEntries =
            new ArrayList<>(Bomb.EnhanceBomb.validIngredients.entrySet());
        bombEntries.sort(Comparator.comparing(e -> e.getValue().getName()));
        for (int i = 0; i < bombEntries.size(); i++) {
            Map.Entry<Class<? extends Item>, Class<? extends Bomb>> e = bombEntries.get(i);
            out.append("      {")
               .append("\"catalyst\":").append(esc(e.getKey().getName())).append(",")
               .append("\"output\":").append(esc(e.getValue().getName())).append(",")
               .append("\"cost\":").append(bombCosts.get(e.getValue()))
               .append("}").append(i + 1 < bombEntries.size() ? ",\n" : "\n");
        }
        out.append("    ]\n");
        out.append("  },\n");

        // 4. Generator.Category tables
        out.append("  \"generator_categories\": [\n");
        Generator.Category[] cats = Generator.Category.values();
        for (int i = 0; i < cats.length; i++) {
            Generator.Category cat = cats[i];
            out.append("    {")
               .append("\"name\":").append(esc(cat.name())).append(",")
               .append("\"first_prob\":").append(cat.firstProb == (long) cat.firstProb ? Long.toString((long) cat.firstProb) : Float.toString(cat.firstProb)).append(",")
               .append("\"second_prob\":").append(cat.secondProb == (long) cat.secondProb ? Long.toString((long) cat.secondProb) : Float.toString(cat.secondProb)).append(",")
               .append("\"super_class\":").append(esc(cat.superClass != null ? cat.superClass.getName() : null)).append(",")
               .append("\"classes\":").append(classList(cat.classes)).append(",")
               .append("\"probs\":").append(numList(cat.probs)).append(",")
               .append("\"default_probs\":").append(numList(cat.defaultProbs)).append(",")
               .append("\"default_probs2\":").append(numList(cat.defaultProbs2)).append(",")
               .append("\"default_probs_total\":").append(numList(cat.defaultProbsTotal))
               .append("}").append(i + 1 < cats.length ? ",\n" : "\n");
        }
        out.append("  ],\n");

        // 5. Catalog groups
        out.append("  \"catalog_groups\": [\n");
        Catalog[] cgroups = Catalog.values();
        for (int i = 0; i < cgroups.length; i++) {
            Catalog cg = cgroups[i];
            Collection<Class<?>> items = cg.items();
            List<String> clsNames = new ArrayList<>();
            for (Class<?> ic : items) {
                clsNames.add(ic.getName());
            }
            out.append("    {\"name\":").append(esc(cg.name())).append(",\"items\":[");
            for (int j = 0; j < clsNames.size(); j++) {
                if (j > 0) out.append(",");
                out.append(esc(clsNames.get(j)));
            }
            out.append("]}").append(i + 1 < cgroups.length ? ",\n" : "\n");
        }
        out.append("  ],\n");

        // 6. HeroClass & Holiday enums (grounded for class-exclusive & Pasty seasonal variants)
        HeroClass[] heroClasses = HeroClass.values();
        out.append("  \"hero_classes\": [");
        for (int i = 0; i < heroClasses.length; i++) {
            if (i > 0) out.append(",");
            out.append(esc(heroClasses[i].name()));
        }
        out.append("],\n");

        Holiday[] holidays = Holiday.values();
        out.append("  \"holidays\": [");
        for (int i = 0; i < holidays.length; i++) {
            if (i > 0) out.append(",");
            out.append(esc(holidays[i].name()));
        }
        out.append("]\n");
        out.append("}\n");

        System.out.print(out.toString());
    }
}
