import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.HeroClass;
import com.shatteredpixel.shatteredpixeldungeon.items.BrokenSeal;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.Armor;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.ClassArmor;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.glyphs.Flow;
import java.util.Arrays;
import java.util.Locale;
import java.util.stream.Collectors;

public class ClassArmorProbe {
    public static void main(String[] args) {
        com.watabou.noosa.Game.version = "4.0.3";
        for (HeroClass type : HeroClass.values()) {
            Hero hero = Dungeon.hero = new Hero();
            hero.heroClass = type;
            String choices = Arrays.stream(type.armorAbilities()).map(a -> a.getClass().getSimpleName())
                    .collect(Collectors.joining(","));
            for (int tier = 1; tier <= 5; tier++) {
                for (boolean known : new boolean[]{false, true}) {
                    Armor base = new Armor(tier);
                    base.level(tier - 1);
                    base.augment = Armor.Augment.DEFENSE;
                    base.cursed = !known;
                    base.levelKnown = base.cursedKnown = known;
                    if (type == HeroClass.WARRIOR) base.affixSeal(new BrokenSeal());
                    base.inscribe(new Flow());
                    ClassArmor armor = ClassArmor.upgrade(hero, base);
                    hero.belongings.armor = armor;
                    if (armor.augment != base.augment || armor.glyph != base.glyph ||
                            armor.checkSeal() != base.checkSeal() || armor.cursed != base.cursed ||
                            !armor.cursedKnown || armor.levelKnown != known || armor.charge != 50)
                        throw new AssertionError("Class armor state mismatch for " + type);
                    String id = armor.getClass().getSimpleName().replace("Armor", "_armor").toLowerCase(Locale.ROOT);
                    System.out.print(id + "/" + choices + "/" + armor.tier + "/" + hero.tier() + "/"
                            + armor.level() + "/" + armor.STRReq() + "/" + armor.DRMin(armor.level()) + "/"
                            + armor.DRMax(armor.level()) + "/" + (known ? 1 : 0) + "\n");
                }
            }
        }
    }
}
