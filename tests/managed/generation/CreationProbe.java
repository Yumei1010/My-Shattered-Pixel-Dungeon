// GPL-3.0-or-later. Controlled Level.create probe for SPD 4.0.3 (0fbf411d).
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.items.scrolls.Scroll;
import com.shatteredpixel.shatteredpixeldungeon.items.potions.Potion;
import com.shatteredpixel.shatteredpixeldungeon.items.rings.Ring;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.special.SpecialRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.secret.SecretRoom;
import com.watabou.utils.Random;

public class CreationProbe {
    static class Floor extends SewerLevel {
        static class Stop extends RuntimeException {}
        protected boolean build() {
            if (Dungeon.depth != 5) {
                builder = builder();
                for (var room : initRooms())
                    if (room instanceof SpecialRoom || room instanceof SecretRoom)
                        System.out.print(room.getClass().getSimpleName()+" ");
            }
            try {
                var remaining = SecretRoom.class.getDeclaredField("regionSecretsThisRun");
                var pit = SpecialRoom.class.getDeclaredField("pitNeededDepth");
                remaining.setAccessible(true);
                pit.setAccessible(true);
                for (var type : SpecialRoom.runSpecials) System.out.print(type.getSimpleName()+",");
                for (var type : SecretRoom.runSecrets) System.out.print(type.getSimpleName()+",");
                System.out.print(java.util.Arrays.toString((int[])remaining.get(null))+" "+pit.getInt(null)+" ");
            } catch (ReflectiveOperationException e) { throw new AssertionError(e); }
            System.out.printf("%d %d %s %d %d %d %d %d %d %d%n", Dungeon.seed, Dungeon.depth, feeling,
                Dungeon.LimitedDrops.STRENGTH_POTIONS.count, Dungeon.LimitedDrops.UPGRADE_SCROLLS.count,
                Dungeon.LimitedDrops.ARCANE_STYLI.count, Dungeon.LimitedDrops.INT_STONE.count,
                Dungeon.LimitedDrops.TRINKET_CATA.count, Dungeon.LimitedDrops.LAB_ROOM.count, Random.Long());
            throw new Stop();
        }
    }
    public static void main(String[] args) throws Exception {
        com.watabou.noosa.Game.version = "4.0.3";
        RegionalPaintChecks.setupHeadlessEnv(false, true);
        com.shatteredpixel.shatteredpixeldungeon.tiles.TileSheetChecks.installHeadlessTextures();
        Dungeon.hero = new com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero();
        boolean layout = args.length > 0;
        for (long seed : layout ? java.util.stream.LongStream.range(0,64).toArray() : new long[]{0,20260401}) {
            Dungeon.seed = seed;
            for (var drop : Dungeon.LimitedDrops.values()) drop.count = 0;
            Random.pushGenerator(seed+1);
            Scroll.initLabels(); Potion.initColors(); Ring.initGems();
            SpecialRoom.initForRun(); SecretRoom.initForRun(); Generator.fullReset();
            Random.popGenerator();
            for (Dungeon.depth=1; Dungeon.depth<=(layout ? 4 : 5); Dungeon.depth++) {
                try { (layout ? new LayoutProbe() : new Floor()).create(); }
                catch (Floor.Stop done) { Random.popGenerator(); }
            }
        }
    }
}
