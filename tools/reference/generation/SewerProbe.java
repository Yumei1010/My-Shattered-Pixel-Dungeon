// GPL-3.0-or-later. JVM probe for Shattered Pixel Dungeon 4.0.3 (0fbf411d).
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.Level;
import com.shatteredpixel.shatteredpixeldungeon.levels.painters.Painter;
import com.shatteredpixel.shatteredpixeldungeon.levels.painters.SewerPainter;
import com.shatteredpixel.shatteredpixeldungeon.levels.builders.Builder;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.EmptyRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.StandardRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.entrance.EntranceRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.exit.ExitRoom;
import com.watabou.utils.Random;
import com.watabou.utils.SparseArray;
import java.util.*;

public class SewerProbe extends SewerLevel {
    private static final boolean BASE_PAINT = Boolean.getBoolean("basePaint");
    private static final boolean LAYOUT_ONLY = Boolean.getBoolean("layoutOnly");
    static final boolean REGIONAL = Boolean.getBoolean("regional");
    private final List<Room> initial = new ArrayList<>();
    private int attempts;
    private final List<Room> order = new ArrayList<>();

    @Override protected ArrayList<Room> initRooms() {
        ArrayList<Room> input = new ArrayList<>();
        input.add(roomEntrance = REGIONAL ? EntranceRoom.createEntrance() : new EntranceRoom());
        input.add(roomExit = REGIONAL ? ExitRoom.createExit() : new ExitRoom());
        boolean large = feeling == Feeling.LARGE;
        int budget = standardRooms(large);
        if (large) budget = (int)Math.ceil(1.5 * budget);
        System.out.println("budget " + budget);
        for (int remaining = budget; remaining > 0;) {
            StandardRoom room = REGIONAL ? StandardRoom.createRoom() : new EmptyRoom();
            if (!room.setSizeCat(remaining)) continue;
            remaining -= room.sizeFactor();
            input.add(room);
        }
        if (REGIONAL) for (Room room : input)
            System.out.println("spec " + room.getClass().getSimpleName() + " " + ((StandardRoom)room).sizeCat);
        initial.addAll(input);
        return input;
    }

    @Override protected Builder builder() {
        Builder delegate = super.builder();
        System.out.println("builder " + delegate.getClass().getSimpleName());
        return new Builder() {
            @Override public ArrayList<Room> build(ArrayList<Room> input) {
                if (++attempts > 256) throw new AssertionError("Builder retry limit");
                for (Room room : input)
                    if (!room.connected.isEmpty() || !room.neigbours.isEmpty())
                        throw new AssertionError("Stale connection");
                if (attempts == 1) {
                    System.out.print("shuffle");
                    for (Room r : input) System.out.print(" " + initial.indexOf(r));
                    System.out.println();
                }
                ArrayList<Room> result = delegate.build(input);
                if (result != null) {
                    order.addAll(result);
                    for (Room r : order)
                        System.out.printf("layout %d %s %d %d %d %d%n", initial.indexOf(r),
                            r.getClass().getSimpleName(), r.left, r.top, r.right, r.bottom);
                } else {
                    int links = 0;
                    for (Room r : initial) links += r.connected.size();
                    System.out.println("retry " + attempts + " " + links);
                }
                return result;
            }
        };
    }

    @Override protected Painter painter() {
        if (BASE_PAINT) {
            System.out.println("trapBudget " + nTraps());
            return new SewerPainter() {
                @Override protected void paintDoors(Level level, ArrayList<Room> rooms) {
                    System.out.print("paintOrder");
                    for (Room room : rooms) System.out.print(" " + order.indexOf(room));
                    System.out.println();
                    super.paintDoors(level, rooms);
                }
                @Override protected void decorate(Level level, ArrayList<Room> rooms) {
                    System.out.println("environmentFirst " + Random.Long());
                }
            };
        }
        if (!LAYOUT_ONLY) return super.painter();
        return new Painter() {
            @Override public boolean paint(Level level, ArrayList<Room> rooms) {
                for (int i = 0; i < rooms.size(); i++) {
                    for (Room n : rooms.get(i).connected.keySet()) {
                        System.out.println("link " + i + " " + rooms.indexOf(n));
                    }
                }
                System.out.println("attempts " + attempts);
                System.out.println("next " + Random.Long());
                return true;
            }
        };
    }

    void run() {
        transitions = new ArrayList<>();
        mobs = new HashSet<>();
        heaps = new SparseArray<>();
        traps = new SparseArray<>();
        plants = new SparseArray<>();
        blobs = new HashMap<>();
        if (!build()) throw new AssertionError("Painter rejected layout");
        if (LAYOUT_ONLY) return;
        Set<Room> reached = new HashSet<>();
        Deque<Room> queue = new ArrayDeque<>();
        queue.add(roomEntrance);
        while (!queue.isEmpty()) {
            Room r = queue.remove();
            if (reached.add(r)) queue.addAll(r.connected.keySet());
        }
        if (reached.size() != order.size() || !reached.containsAll(order)
                || roomEntrance.connected.containsKey(roomExit))
            throw new AssertionError("Invalid room graph");
        System.out.println("attempts " + attempts);
        System.out.println("map " + width() + " " + height() + " " + entrance() + " " + exit());
        for (int i = 0; i < order.size(); i++) {
            Room r = order.get(i);
            System.out.printf("room %d %s %d %d %d %d%n", i, r.getClass().getSimpleName(),
                r.left, r.top, r.right, r.bottom);
            for (Room n : r.connected.keySet()) {
                int j = order.indexOf(n);
                Room.Door d = r.connected.get(n);
                if (j < 0 || d == null || n.connected.get(r) != d) throw new AssertionError("Invalid edge");
                if (i < j) System.out.printf("edge %d %d %d %d %s%n", i, j, d.x, d.y, d.type);
            }
        }
        for (int i = 0; i < map.length; i++) {
            if (traps.get(i) != null) System.out.println("trap " + i + " " + traps.get(i).getClass().getSimpleName());
        }
        for (int y = 0; y < height(); y++) {
            if (BASE_PAINT) {
                StringBuilder row = new StringBuilder("row ");
                for (int x = 0; x < width(); x++) {
                    int terrain = map[y * width() + x];
                    if (terrain < 0 || terrain >= 36) throw new AssertionError("Unsupported base terrain " + terrain);
                    row.append(Character.forDigit(terrain, 36));
                }
                System.out.println(row);
            } else {
                System.out.println(Arrays.toString(Arrays.copyOfRange(map, y*width(), (y+1)*width())));
            }
        }
        System.out.println("next " + Random.Long());
    }

}

class ProbeMain {
    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        Locale.setDefault(Locale.ROOT);
        Dungeon.depth = 3;
        for (String seed : args) {
            System.out.println("seed " + seed);
            String[] fields = seed.split(",");
            if (SewerProbe.REGIONAL) Dungeon.depth = Integer.parseInt(fields[1]);
            Random.pushGenerator(Long.parseLong(fields[0]));
            try {
                SewerProbe probe = new SewerProbe();
                if (SewerProbe.REGIONAL && fields[2].equals("large")) probe.feeling = Level.Feeling.LARGE;
                probe.run();
            }
            finally { Random.popGenerator(); }
        }
    }
}
