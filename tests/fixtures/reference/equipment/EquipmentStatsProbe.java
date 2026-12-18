import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.Armor;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.MissileWeapon;

// Each argument is the frozen catalog id and upstream class name.
public class EquipmentStatsProbe {
    public static void main(String[] args) throws Exception {
        com.watabou.noosa.Game.version = "4.0.3";
        Dungeon.hero = new Hero();
        if (args.length != 71) throw new AssertionError("Missing equipment profiles");
        for (String arg : args) {
            String[] entry = arg.split("=", 2);
            Item item = (Item) Class.forName(entry[1]).getConstructor().newInstance();
            for (int level : new int[]{0, 1, 3, 6, 10}) {
                if (level > 0 && !item.isUpgradable()) break;
                item.level(level);
                int min, max, str, reach = 0;
                float acc = 0, delay = 0, wear = 0;
                if (item instanceof Weapon) {
                    Weapon w = (Weapon)item;
                    min = w.min(level);
                    max = w.max(level);
                    str = w.STRReq();
                    acc = w.ACC;
                    delay = w.DLY;
                    reach = w.RCH;
                    if (w instanceof MissileWeapon) wear = ((MissileWeapon)w).durabilityPerUse();
                } else {
                    Armor armor = (Armor)item;
                    min = armor.DRMin(level);
                    max = armor.DRMax(level);
                    str = armor.STRReq();
                }
                System.out.print(entry[0] + "\t" + level + "\t" + str + "\t" + min + "\t" + max + "\t" +
                        acc + "\t" + delay + "\t" + reach + "\t" + wear + "\n");
            }
        }
    }
}
