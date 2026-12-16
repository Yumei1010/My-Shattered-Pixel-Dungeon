// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), controlled layout and door checkpoint.
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.levels.Level;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.builders.Builder;
import com.shatteredpixel.shatteredpixeldungeon.levels.painters.*;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.watabou.utils.Random;
import java.util.ArrayList;

public class LayoutProbe extends SewerLevel {
    int attempts;
    ArrayList<Room> initial;

    protected ArrayList<Room> initRooms() {
        var input = super.initRooms();
        initial = new ArrayList<>(input);
        return input;
    }

    protected Builder builder() {
        Builder actual = super.builder();
        return new Builder() {
            public ArrayList<Room> build(ArrayList<Room> input) {
                if (++attempts > 256) throw new AssertionError("Layout exhausted");
                return actual.build(input);
            }
        };
    }

    protected Painter painter() {
        return new SewerPainter() {
            public boolean paint(Level level, ArrayList<Room> rooms) {
                System.out.println(Dungeon.seed+" "+Dungeon.depth+" "+feeling+" "+attempts);
                try {
                    var place = RegularPainter.class.getDeclaredMethod("placeDoors", Room.class);
                    place.setAccessible(true);
                    for (Room r : rooms) {
                        place.invoke(this, r);
                        System.out.print(initial.indexOf(r)+" "+r.getClass().getSimpleName()+" "+
                            r.left+" "+r.top+" "+r.right+" "+r.bottom);
                        for (var e : r.connected.entrySet())
                            System.out.print(" "+rooms.indexOf(e.getKey())+","+e.getValue().x+","+e.getValue().y);
                        System.out.println();
                    }
                } catch (ReflectiveOperationException e) { throw new AssertionError(e); }
                System.out.println("next "+Random.Long());
                throw new CreationProbe.Floor.Stop();
            }
        };
    }
}
