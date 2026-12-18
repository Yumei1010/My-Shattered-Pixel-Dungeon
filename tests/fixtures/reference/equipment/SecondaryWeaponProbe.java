import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.items.quest.Pickaxe;
import com.shatteredpixel.shatteredpixeldungeon.items.wands.WandOfMagicMissile;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.curses.Wayward;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.melee.MagesStaff;

public class SecondaryWeaponProbe {
    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        Dungeon.hero = new Hero();
        Weapon[] weapons = {new MagesStaff(), new MagesStaff(new WandOfMagicMissile()), new Pickaxe()};
        for (Weapon w : weapons) {
            if (!w.unique || !w.isUpgradable()) throw new AssertionError("Expected unique upgradable weapon");
            for (int i = 0; i <= 12; i++) {
                w.level(i);
                for (boolean master : new boolean[]{false, true})
                for (boolean infused : new boolean[]{false, true}) {
                    w.masteryPotionBonus = master;
                    w.enchantment = infused ? new Wayward() : null;
                    w.curseInfusionBonus = infused;
                    System.out.print(w.level() + "/" + w.STRReq() + "/" + w.min(w.level()) + "/" + w.max(w.level()) + "\n");
                }
            }
        }
    }
}
