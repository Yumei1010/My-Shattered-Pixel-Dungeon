import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.ScaleArmor;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.curses.Stench;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.glyphs.Swiftness;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.SpiritBow;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.curses.Wayward;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.enchantments.Chilling;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.melee.Greataxe;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.ThrowingStone;
import com.watabou.utils.Random;

public class EquipmentBonusProbe {
    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        Hero hero = Dungeon.hero = new Hero();
        for (int type = 0; type < 3; type++)
        for (int level = 0; level <= 12; level++)
        for (int effect = 0; effect < 4; effect++)
        for (boolean hard : new boolean[]{false, true})
        for (boolean mastery : new boolean[]{false, true})
        for (int sample = 0; sample < 8; sample++) {
            long seed = sample * 1234567L;
            if (type == 0) {
                ScaleArmor a = new ScaleArmor();
                a.level(level);
                a.glyph = effect == 0 ? null : effect == 1 ? new Swiftness() : new Stench();
                a.cursed = effect >= 2;
                a.glyphHardened = hard;
                a.masteryPotionBonus = mastery;
                a.curseInfusionBonus = effect == 3;
                Random.pushGenerator(seed);
                a.upgrade();
                row(a.trueLevel(), a.level(), a.STRReq(), a.glyphHardened, a.curseInfusionBonus, a.glyph != null, a.cursed);
            } else {
                Weapon w = type == 1 ? new Greataxe() : new ThrowingStone();
                w.level(level);
                w.enchantment = effect == 0 ? null : effect == 1 ? new Chilling() : new Wayward();
                w.cursed = effect >= 2;
                w.enchantHardened = hard;
                w.masteryPotionBonus = mastery;
                w.curseInfusionBonus = effect == 3;
                Random.pushGenerator(seed);
                w.upgrade();
                row(w.trueLevel(), w.level(), w.STRReq(), w.enchantHardened, w.curseInfusionBonus, w.enchantment != null, w.cursed);
            }
            Random.popGenerator();
        }
        SpiritBow bow = new SpiritBow();
        bow.enchantment = new Wayward();
        bow.curseInfusionBonus = true;
        for (int i = 1; i <= 30; i++) {
            hero.lvl = i;
            System.out.print(i + "/" + bow.level() + "/" + bow.STRReq() + "/" +
                    bow.min(bow.level()) + "/" + bow.max(bow.level()) + "\n");
        }
    }

    private static void row(int raw, int effective, int str, boolean hard, boolean infused, boolean kept, boolean cursed) {
        System.out.print(raw + "/" + effective + "/" + str + "/" + (hard ? 1 : 0) + "/" +
                (infused ? 1 : 0) + "/" + (kept ? 1 : 0) + "/" + (cursed ? 1 : 0) + "/" + Random.Int(1000) + "\n");
    }
}
