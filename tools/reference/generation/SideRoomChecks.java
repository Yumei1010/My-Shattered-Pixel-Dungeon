// GPL-3.0-or-later. Headless checks against Shattered Pixel Dungeon 4.0.3 (0fbf411d).
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.levels.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.special.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.secret.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.connection.MazeConnectionRoom;
import com.watabou.noosa.Game;
import com.watabou.utils.Random;
import com.watabou.utils.SparseArray;
import java.util.*;

public class SideRoomChecks {
    public static void main(String[] args) throws Exception {
        Game.version = "4.0.3";
        RegionalPaintChecks.setupHeadlessEnv(false, true);
        com.shatteredpixel.shatteredpixeldungeon.tiles.TileSheetChecks.installHeadlessTextures();
        Dungeon.hero = new com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero();
        Probe.run();
    }

    private static class Probe extends SewerLevel {
        private static String name(Room room) {
            return room.getClass().getSimpleName().replaceFirst("Room$", "");
        }

        private void deck(int seed, boolean large) {
            Dungeon.LimitedDrops.LAB_ROOM.count = 0;
            Random.pushGenerator(seed);
            try {
                SpecialRoom.initForRun();
                SecretRoom.initForRun();
                for (int d = 1; d <= 4; d++) {
                    Dungeon.depth = d;
                    int count = specialRooms(large) + (large ? 1 : 0);
                    SpecialRoom.initForFloor();
                    List<String> styles = new ArrayList<>();
                    for (int i = 0; i < count; i++) {
                        Room r = SpecialRoom.createRoom();
                        if (r instanceof PitRoom) count++;
                        styles.add(name(r));
                    }
                    int hidden = SecretRoom.secretsForFloor(d);
                    for (int i = 0; i < hidden; i++) styles.add(name(SecretRoom.createRoom()));
                    System.out.printf("deck %d %b %d %s%n", seed, large, d, String.join(",", styles));
                }
                System.out.println("next " + Random.Long());
            } finally { Random.popGenerator(); }
        }

        private void maze(int seed, int w, int h, boolean secret) {
            Dungeon.depth = 3;
            Random.pushGenerator(0);
            try { Generator.fullReset(); } finally { Random.popGenerator(); }
            Room room = secret ? new SecretMazeRoom() : new MazeConnectionRoom();
            room.set(1, 1, w, h);
            room.connected.put(new MazeConnectionRoom(), new Room.Door(1, 2));
            if (!secret) room.connected.put(new MazeConnectionRoom(), new Room.Door(w, h-1));
            setSize(w+2, h+2);
            Arrays.fill(map, Terrain.WALL);
            mobs = new HashSet<>();
            heaps = new SparseArray<>();
            traps = new SparseArray<>();
            plants = new SparseArray<>();
            Random.pushGenerator(seed);
            try {
                room.paint(this);
                StringBuilder cells = new StringBuilder();
                int prize = -1;
                for (int y=1; y<=h; y++) for (int x=1; x<=w; x++) {
                    int cell = x+y*width();
                    if (heaps.get(cell) != null) prize = cells.length();
                    cells.append(map[cell] == Terrain.WALL ? '#' : '.');
                }
                if (secret && prize < 0) throw new AssertionError("Missing maze chest");
                System.out.printf("maze %d %d %d %b %s %s%n", seed, w, h, secret, cells,
                        secret ? Integer.toString(prize) : Long.toString(Random.Long()));
            } finally { Random.popGenerator(); }
        }

        private void paintSide(Room room, int orientation) {
            Dungeon.depth = 3;
            Random.pushGenerator(0);
            try { Generator.fullReset(); } finally { Random.popGenerator(); }
            int w = orientation % 2 == 0 ? room.minWidth() : room.maxWidth();
            int h = orientation < 2 ? room.maxHeight() : room.minHeight();
            room.set(1, 1, w, h);
            var door = switch (orientation) {
                case 0 -> new Room.Door(1, 3);
                case 1 -> new Room.Door(w, 3);
                case 2 -> new Room.Door(3, 1);
                default -> new Room.Door(3, h);
            };
            if (room instanceof CrystalPathRoom) {
                if (orientation < 2) door.y = 1+h/2;
                else door.x = 1+w/2;
            }
            if (!room.canConnect(door)) throw new AssertionError("Invalid door for " + name(room));
            room.connected.put(new MazeConnectionRoom(), door);
            setSize(w+2, h+2);
            Arrays.fill(map, Terrain.WALL);
            mobs = new HashSet<>();
            heaps = new SparseArray<>();
            traps = new SparseArray<>();
            plants = new SparseArray<>();
            blobs = new HashMap<>();
            customTiles = new ArrayList<>();
            customWalls = new ArrayList<>();
            // Same trap budget and four-room shuffle as the C# graph, with the side room first.
            int seed = orientation*100;
            for (;; seed++) {
                Random.pushGenerator(seed);
                Random.NormalIntRange(2,3);
                List<Integer> ids = new ArrayList<>(List.of(0,1,2,3));
                Random.shuffle(ids);
                if (ids.get(0) == 0) break;
                Random.popGenerator();
            }
            try {
                room.paint(this);
                StringBuilder cells = new StringBuilder();
                for (int y=2; y<h; y++) for (int x=2; x<w; x++)
                    cells.append("0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ".charAt(map[x+y*width()]));
                System.out.printf("paint %s %d %d %d %d %s %s%n", name(room), orientation, seed, w, h, door.type, cells);
            } finally { Random.popGenerator(); }
        }

        static void run() {
            var probe = new Probe();
            for (int seed = 0; seed < 64; seed++) {
                probe.deck(seed, false);
                probe.deck(seed, true);
            }
            List<Class<? extends Room>> types = new ArrayList<>();
            types.addAll(SpecialRoom.runSpecials);
            types.add(LaboratoryRoom.class);
            types.add(PitRoom.class);
            types.addAll(SecretRoom.runSecrets);
            for (var type : types) {
                try {
                    Room room = type.getDeclaredConstructor().newInstance();
                    System.out.printf("size %s %d %d %d %d%n", name(room), room.minWidth(), room.maxWidth(), room.minHeight(), room.maxHeight());
                } catch (ReflectiveOperationException e) { throw new AssertionError(e); }
            }
            for (var type : types) {
                for (int i=0; i<4; i++) {
                    try {
                        new Probe().paintSide(type.getDeclaredConstructor().newInstance(), i);
                    } catch (Exception e) { throw new AssertionError(type.getSimpleName(), e); }
                }
            }
            for (int seed=0; seed<16; seed++) {
                new Probe().maze(seed, 5+seed%6, 5+seed%5, false);
                new Probe().maze(seed, 14+seed%5, 14+(seed+2)%5, true);
            }
        }
    }
}
