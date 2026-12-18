import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.HeroClass;
import com.shatteredpixel.shatteredpixeldungeon.actors.mobs.npcs.VaultMirror;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.SpiritBow;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.watabou.utils.Random;

public class SpiritBowProbe {
    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        Hero hero = Dungeon.hero = new Hero();
        SpiritBow bow = new SpiritBow();
        for (int level = 1; level <= 30; level++) {
            hero.lvl = level;
            if (bow.isUpgradable() || bow.STRReq() != bow.knockArrow().STRReq())
                throw new AssertionError("Incorrect arrow requirements");
            System.out.print(level + "/" + bow.level() + "/" + bow.STRReq() + "/" +
                    bow.min(bow.level()) + "/" + bow.max(bow.level()) + "\n");
        }
        VaultMirror mirror = new VaultMirror();
        for (HeroClass type : new HeroClass[]{HeroClass.HUNTRESS, HeroClass.DUELIST}) {
            hero.heroClass = type;
            Random.pushGenerator(456L);
            mirror.createReward(type);
            Random.popGenerator();
            Weapon weapon = (Weapon)mirror.reward;
            if (!weapon.unique || !weapon.isIdentified() || weapon.enchantment == null || weapon.hasCurseEnchant())
                throw new AssertionError("Invalid mirror reward for " + type);
            System.out.print(weapon.getClass().getSimpleName() + "/" + weapon.level() + "/" +
                    weapon.STRReq() + "/" + weapon.min(weapon.level()) + "/" + weapon.max(weapon.level()) + "/" +
                    weapon.enchantment.getClass().getSimpleName() + "\n");
        }
    }
}
