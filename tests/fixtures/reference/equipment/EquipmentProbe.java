import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.actors.hero.Hero;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.missiles.MissileWeapon;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.items.armor.Armor;
import com.shatteredpixel.shatteredpixeldungeon.items.weapon.Weapon;
import com.watabou.utils.Random;
import java.util.Locale;

public class EquipmentProbe {
    static String id(Object o) {
        return o.getClass().getSimpleName().replaceAll("([a-z])([A-Z])", "$1_$2").toLowerCase(Locale.ROOT);
    }

    static void emit(Item item) {
        if (item.cursedKnown || item.levelKnown || item.quantity() != (item instanceof MissileWeapon ? 3 : 1))
            throw new AssertionError("Unexpected initial state for " + id(item));
        boolean armor = item instanceof Armor;
        String type = armor ? "armor_" + id(item).replace("_armor", "") : id(item);
        Object effect = armor ? ((Armor)item).glyph : ((Weapon)item).enchantment;
        String prefix = armor ? (item.cursed ? "curse_arm_" : "glyph_") : (item.cursed ? "curse_wep_" : "ench_");
        System.out.print(type + "/" + item.level() + "/" + (effect == null ? "" : prefix + id(effect)) + "\n");
    }

    public static void main(String[] args) {
        Dungeon.hero = new Hero();
        Random.pushGenerator(123L);
        Generator.fullReset();
        Random.popGenerator();
        Random.pushGenerator(456L);
        for (int i = 0; i < 2000; i++) {
            emit(Generator.randomWeapon(0));
            emit(Generator.randomArmor(0));
            emit(Generator.randomMissile(0));
        }
        Random.popGenerator();
    }
}
