using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.model.dungeon.WarriorTalent;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

public static class WarriorRules
{
    public static bool Train(HeroState hero, WarriorTalent talent, int expected)
    {
        var state = hero.Warrior;
        if (hero.HeroClassId != "warrior" || !Enum.IsDefined(talent) || expected != state.Rank(talent)
            || expected >= 2 || state.Available(hero.Level, WarriorState.Tier(talent)) <= 0) return false;
        hero.Warrior = state with { Ranks = state.Ranks.SetItem(talent, expected + 1) };
        if (talent == VeteransIntuition) Identify(hero, hero.EquippedArmor, false);
        return true;
    }

    public static int StrengthBonus(HeroState hero)
    {
        int rank = hero.Warrior.Rank(Strongman);
        return rank == 0 ? 0 : (int)(hero.Strength * (0.03f + 0.05f * rank));
    }

    public static void GainExperience(ItemInstance? item, float fraction)
    {
        if (item is null || item.Identified || item.UsesLeftToId <= 0) return;
        int uses = EquipmentRules.UsesToIdentify(item.Definition);
        item.AvailableUsesToId = Math.Min(uses / 2f, item.AvailableUsesToId + fraction * uses);
    }

    public static void Identify(HeroState hero, ItemInstance? item, bool used, bool passive = true)
    {
        if (!passive || item is null || item.Identified) return;
        int uses = EquipmentRules.UsesToIdentify(item.Definition);
        if (uses == 0) return;
        bool armor = item.Definition.Category == ItemCategory.Armor;
        int rank = item.Definition.Category == ItemCategory.MissileWeapon ? 0 : hero.Warrior.Rank(VeteransIntuition);
        if (!armor || rank < 2)
        {
            if (!used) return;
            if (item.UsesLeftToId <= 0)
            {
                item.UsesLeftToId = uses;
                item.AvailableUsesToId = item.UsesLeftToId / 2;
            }
            float progress = Math.Min(item.AvailableUsesToId, 1 + rank * (armor ? 1f : 0.75f));
            item.AvailableUsesToId -= progress;
            item.UsesLeftToId -= progress;
            if (item.UsesLeftToId > 0) return;
        }
        item.UsesLeftToId = item.AvailableUsesToId = 0;
        item.Identified = item.CursedKnown = true;
    }

    public static float Eat(HeroState hero, bool snack = false)
    {
        int rank = hero.Warrior.Rank(HeartyMeal);
        if (rank > 0 && hero.Hp < hero.MaxHp * 0.334f)
            hero.Hp = Math.Min(hero.MaxHp, hero.Hp + 2 + 2 * rank);
        if (hero.Warrior.Rank(IronStomach) == 0) return snack ? 1 : EquipmentRules.FoodEatTime;
        if (snack) return 0;
        hero.Warrior = hero.Warrior with { Protection = 1 };
        return EquipmentRules.FoodEatTime - 2;
    }

    public static void Potion(HeroState hero, float factor = 1)
    {
        var w = hero.Warrior;
        int rank = w.Rank(LiquidWillpower);
        if (rank == 0) return;
        int amount = (int)(factor * hero.MaxHp * (0.030f + 0.035f * rank) + 0.5f);
        if (amount >= w.Barrier) hero.Warrior = w with { Barrier = amount, ExternalBarrier = false, Decay = 0 };
    }

    public static void Throw(HeroState hero, MobState? mob)
    {
        var w = hero.Warrior;
        int rank = w.Rank(ImprovisedProjectiles);
        if (rank == 0 || w.ProjectileCooldown > 0 || mob is not { IsAlive: true } || mob.IsPassiveNpc || mob.Kind == MobKind.RatKing) return;
        BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, 1 + rank);
        hero.Warrior = w with { ProjectileCooldown = 50 };
    }

    public static bool Momentum(HeroState hero, IRandomStream rng) =>
        hero.Warrior.Rank(LethalMomentum) switch
        {
            1 => rng.NextFloat() < .67f,
            2 => rng.NextFloat() < 1f,
            _ => false
        };

    public static int Attack(HeroState hero, int damage)
    {
        var w = hero.Warrior;
        if (w.Anger == 0) return damage;
        hero.Warrior = w with { Anger = 0 };
        return damage + 1 + 2 * w.Rank(ProvokedAnger);
    }

    public static int Absorb(HeroState hero, int damage)
    {
        var w = hero.Warrior;
        if (w.Protection > 0) damage = w.Rank(IronStomach) == 2 ? 0 : (damage + 2) / 4;
        if (damage <= 0) return 0;
        var block = BuffRules.GetBuff(hero.Buffs, BuffKind.Blocking);
        int limit = hero.ShieldLimit;
        if (limit > 0 && w.Cooldown == 0 && (hero.Hp <= hero.MaxHp / 2
            || (long)hero.Hp + w.Shield + w.Barrier + (block?.FlatPerTick ?? 0) - damage <= hero.MaxHp / 2))
        {
            w = w with { Shield = w.Shield + limit, InitialShield = limit, Peace = 0, Cooldown = 150 };
            hero.Warrior = w;
        }
        if (block != null)
        {
            int taken = Math.Min(damage, block.FlatPerTick);
            block.FlatPerTick -= taken;
            if (block.FlatPerTick == 0) hero.Buffs.Remove(block);
            damage -= taken;
            if (damage == 0) return 0;
        }
        int seal = Math.Min(w.Shield, damage);
        int barrier = Math.Min(w.Barrier, damage - seal);
        bool broken = (seal > 0 && seal == w.Shield) || (barrier > 0 && barrier == w.Barrier);
        if (seal + barrier > 0)
            hero.Warrior = w with
            {
                Shield = w.Shield - seal,
                Barrier = w.Barrier - barrier,
                ExternalBarrier = w.ExternalBarrier && barrier < w.Barrier,
                Decay = barrier == w.Barrier ? 0 : w.Decay,
                InitialShield = seal == w.Shield ? 0 : w.InitialShield,
                Peace = seal == w.Shield ? 0 : w.Peace,
                Anger = broken && w.Rank(ProvokedAnger) > 0 ? 5 : w.Anger
            };
        return damage - seal - barrier;
    }

    public static void Rest(HeroState hero)
    {
        if (hero.Warrior.Rank(HoldFast) > 0 && (hero.ShieldLimit > 0 || hero.Warrior.Cooldown + hero.Warrior.Shield > 0))
            hero.Warrior = hero.Warrior with { RestCell = hero.Cell };
    }

    public static int Guard(HeroState hero)
    {
        if (hero.Warrior.RestCell == hero.Cell) return hero.Warrior.Rank(HoldFast);
        if (hero.Warrior.RestCell != -1) hero.Warrior = hero.Warrior with { RestCell = -1 };
        return 0;
    }

    public static float ShieldDecayFactor(HeroState hero) =>
        Guard(hero) switch { 1 => .5f, 2 => .25f, 3 => 0, _ => 1 };

    public static void Tick(HeroState hero, bool enemies, bool regen)
    {
        float factor = ShieldDecayFactor(hero);
        var w = hero.Warrior;
        if (w.Cooldown == 0 && w.Shield == 0 && w.Barrier == 0 && w.Anger == 0
            && w.Protection == 0 && w.ProjectileCooldown == 0) return;
        int cooldown = Math.Max(0, w.Cooldown - (regen ? 1 : 0));
        float peace = enemies || w.Shield == 0 ? 0 : w.Peace + factor;
        float decay = w.Decay + Math.Min(1, w.Barrier / 20f) * factor;
        if (peace >= 5)
        {
            cooldown = Math.Max(0, (int)(cooldown - 75f * w.Shield / w.InitialShield));
            w = w with { Shield = 0, InitialShield = 0 };
            peace = 0;
        }
        hero.Warrior = w with
        {
            Peace = peace,
            Cooldown = cooldown,
            Barrier = w.Barrier - (int)decay,
            ExternalBarrier = w.ExternalBarrier && w.Barrier > (int)decay,
            Decay = w.Barrier == (int)decay ? 0 : decay - (int)decay,
            Protection = 0,
            Anger = Math.Max(0, w.Anger - 1),
            ProjectileCooldown = Math.Max(0, w.ProjectileCooldown - 1)
        };
    }
}
