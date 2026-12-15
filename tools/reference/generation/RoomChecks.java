// GPL-3.0-or-later. Contract checks against the unmodified 4.0.3 room classes.
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.connection.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.EmptyRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.entrance.EntranceRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.exit.ExitRoom;
import com.watabou.utils.Point;
import com.watabou.utils.Random;

public final class RoomChecks {
    private static void require(boolean ok, String label) {
        if (!ok) throw new AssertionError(label);
    }

    private static void bounds(Room r, int min, int minLinks) {
        String name = r.getClass().getSimpleName();
        require(r.minWidth() == min && r.minHeight() == min, name + " minimum");
        require(r.maxWidth() == 10 && r.maxHeight() == 10, name + " maximum");
        require(r.minConnections(Room.ALL) == minLinks, name + " links");
        require(r.forceSize(min, 10) && r.width() == min && r.height() == 10, name + " size");
        require(!r.setSizeWithLimit(min - 1, 10) && !r.forceSize(min, 11), name + " rejection");
        require(r.width() == min && r.height() == 10, name + " changed after rejection");
    }

    private static void adjacency() {
        Room a = new EmptyRoom();
        Room b = new EmptyRoom();
        a.set(-4, -2, 0, 2);
        require(a.width() == 5 && a.height() == 5, "Inclusive bounds");
        for (int y : new int[]{2, 1}) {
            b.set(0, y, 4, y + 4);
            require(!a.connect(b) && a.neigbours.isEmpty(), "Short overlap " + y);
        }
        b.set(0, 0, 4, 4);
        require(!a.canConnect(new Point(0, 2)) && !b.canConnect(new Point(0, 0)), "Corner");
        require(a.canConnect(new Point(0, 1)) && b.canConnect(new Point(0, 1)), "Door candidate");
        require(a.connect(b) && !b.connect(a), "Single undirected edge");
        require(a.connected.containsKey(b) && a.connected.get(b) == null
                && b.connected.containsKey(a) && b.connected.get(a) == null, "Unpainted edge");
        a.clearConnections();
        require(a.connected.isEmpty() && b.connected.isEmpty()
                && a.neigbours.isEmpty() && b.neigbours.isEmpty(), "Bidirectional cleanup");
        Room start = new EntranceRoom();
        Room end = new ExitRoom();
        start.set(0, 0, 4, 4);
        end.set(4, 0, 8, 4);
        require(!start.connect(end) && !end.connect(start), "Direct entrance to exit");
        require(start.neigbours.contains(end) && end.neigbours.contains(start)
                && start.connected.isEmpty() && end.connected.isEmpty(), "Adjacent but unconnected");
    }

    private static void capacity() {
        EmptyRoom hub = new EmptyRoom();
        hub.sizeCat = EmptyRoom.SizeCategory.LARGE;
        require(hub.forceSize(10, 11), "Large hub");
        for (int i = 0; i < 5; i++) {
            Room side = new TunnelRoom();
            side.set(9, i * 2, 11, i * 2 + 2);
            require(hub.addNeigbour(side), "Expected three shared cells");
            require(hub.connect(side) == (i < 4), "Right edge number " + (i + 1));
        }
        require(hub.remConnections(Room.RIGHT) == 0 && hub.remConnections(Room.ALL) == 12,
                "Side and total capacities");
    }

    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        com.shatteredpixel.shatteredpixeldungeon.Dungeon.depth = 3;
        new RoomRolls().sample();
        Random.pushGenerator(0);
        try {
            bounds(new EmptyRoom(), 4, 1);
            bounds(new EntranceRoom(), 5, 1);
            bounds(new ExitRoom(), 5, 1);
            bounds(new TunnelRoom(), 3, 2);
            bounds(new BridgeRoom(), 3, 2);
            bounds(new WalkwayRoom(), 3, 2);
            bounds(new RingTunnelRoom(), 5, 2);
            bounds(new RingBridgeRoom(), 5, 2);
            adjacency();
            capacity();
        } finally {
            Random.popGenerator();
        }
    }
}

class RoomRolls extends com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel {
    void sample() {
        for (int seed : new int[]{0, 1, 13, 24, 25}) {
            Random.pushGenerator(seed);
            try {
                int budget = standardRooms(false);
                ConnectionRoom room = ConnectionRoom.createRoom();
                if (!room.setSizeWithLimit(6, 8)) throw new AssertionError("Connector rejected");
                System.out.println(seed + " " + budget + " " + room.getClass().getSimpleName()
                        + " " + room.width() + " " + room.height() + " " + Random.Long());
            } finally {
                Random.popGenerator();
            }
        }
    }
}
