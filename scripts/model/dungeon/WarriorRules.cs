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
        if (hero.HeroClassId != "warrior" || !Enum.IsDefined(talent) || expected != state.Ranks.GetValueOrDefault(talent)
            || expected >= 2 || state.Available(hero.Level, WarriorState.Tier(talent)) <= 0) return false;
        hero.Warrior = state with { Ranks = state.Ranks.SetItem(talent, expected + 1) };
        if (talent == VeteransIntuition && state.Replacements?.ContainsKey(talent) != true) Identify(hero, hero.EquippedArmor, false);
        return true;
    }

    public static bool TrainRandom(HeroState hero, int tier, int expectedPoints, int count, IRandomStream rng)
    {
        // 先拒绝过时或伪造的确认，避免消耗随机数或只分配一部分。
        if (hero.HeroClassId != "warrior" || tier is not (1 or 2) || expectedPoints <= 0
            || expectedPoints != hero.Warrior.Available(hero.Level, tier)
            || count != 1 && count != expectedPoints) return false;
        var slots = Enum.GetValues<WarriorTalent>().Where(t => WarriorState.Tier(t) == tier
            && hero.Warrior.Ranks.GetValueOrDefault(t) < 2).ToList();
        if (slots.Sum(t => 2 - hero.Warrior.Ranks.GetValueOrDefault(t)) < count) return false;
        for (int n = 0; n < count; n++)
        {
            int index = rng.NextInt(slots.Count);
            var talent = slots[index];
            int rank = hero.Warrior.Ranks.GetValueOrDefault(talent);
            if (!Train(hero, talent, rank)) throw new InvalidOperationException("Validated talent allocation failed.");
            if (rank == 1) slots.RemoveAt(index);
        }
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
        int adventurer = hero.Warrior.TransformedRank("adventurers_intuition");
        if (adventurer == 2 && item.Definition.Category == ItemCategory.Weapon) used = true;
        int rank = item.Definition.Category == ItemCategory.MissileWeapon ? 0 : hero.Warrior.Rank(VeteransIntuition);
        if (!item.IdentificationReady && (!armor || rank < 2))
        {
            if (!used) return;
            if (item.UsesLeftToId <= 0)
            {
                item.UsesLeftToId = uses;
                item.AvailableUsesToId = item.UsesLeftToId / 2;
            }
            float progress = adventurer == 2 && item.Definition.Category == ItemCategory.Weapon
                ? item.UsesLeftToId
                : Math.Min(item.AvailableUsesToId, (1 + rank * (armor ? 1f : 0.75f)) * (1 + adventurer * (armor ? 0.75f : 1.5f)));
            item.AvailableUsesToId -= progress;
            item.UsesLeftToId -= progress;
            if (item.UsesLeftToId > 0) return;
        }
        item.UsesLeftToId = item.AvailableUsesToId = 0;
        if (hero.Belongings.Rank(ItemDefinitionId.ShardOfOblivion) > 0)
        {
            item.IdentificationReady = true;
            return;
        }
        item.Identified = item.CursedKnown = true;
    }

    public static float Eat(HeroState hero, bool snack = false)
    {
        var state = hero.Warrior;
        if (state.Replacements != null)
        {
            int charged = state.TransformedRank("energizing_meal");
            int mystic = state.TransformedRank("mystical_meal");
            int haste = state.TransformedRank("invigorating_meal");
            int enlightened = state.TransformedRank("enlightening_meal");
            int focus = state.TransformedRank("focused_meal");
            int barrier = state.TransformedRank("satiated_spells");
            int both = enlightened > 0 ? 1 + enlightened : 0;
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Recharging, both + (charged > 0 ? 2 + 3 * charged : 0));
            BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.ArtifactRecharge, both + (mystic > 0 ? 1 + 2 * mystic : 0));
            if (haste > 0) BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Haste, 0.67f + haste);
            if (focus > 0) hero.Warrior = state with { FocusDamage = (int)(0.5f + hero.Level / (4f - focus)) };
            if (barrier > 0) GiveBarrier(hero, 1 + 2 * barrier);
        }
        int rank = hero.Warrior.Rank(HeartyMeal);
        if (rank > 0 && hero.Hp < hero.MaxHp * 0.334f)
            hero.Hp = Math.Min(hero.MaxHp, hero.Hp + 2 + 2 * rank);
        if (hero.Warrior.Rank(IronStomach) == 0) return snack ? 1 : EquipmentRules.FoodEatTime;
        if (snack) return 0;
        hero.Warrior = hero.Warrior with { Protection = 1 };
        return EquipmentRules.FoodEatTime - 2;
    }

    public static void GiveBarrier(HeroState hero, int amount)
    {
        if (amount > hero.Warrior.Barrier)
            hero.Warrior = hero.Warrior with { Barrier = amount, ExternalBarrier = true, Decay = 0 };
    }

    public static void Potion(HeroState hero, float factor = 1)
    {
        var w = hero.Warrior;
        int rank = w.Rank(LiquidWillpower);
        if (rank == 0) return;
        int amount = (int)(factor * hero.MaxHp * (0.030f + 0.035f * rank) + 0.5f);
        if (amount >= w.Barrier) hero.Warrior = w with { Barrier = amount, ExternalBarrier = false, Decay = 0 };
    }

    // 返回是否成功附加致盲，供投掷结算处理拟态怪显形。
    public static bool Throw(HeroState hero, MobState? mob)
    {
        var w = hero.Warrior;
        int rank = w.Rank(ImprovisedProjectiles);
        if (rank == 0 || w.ProjectileCooldown > 0 || mob == null || mob.IsHeroAlly) return false;

        // Item.cast 对阵营不同的原目标消耗冷却，即使落地已击杀目标或目标拒绝负面效果。
        hero.Warrior = w with { ProjectileCooldown = 50 };
        if (!mob.IsAlive || mob.Kind is MobKind.RatKing or MobKind.SadGhost or MobKind.Sheep or MobKind.Sentry or MobKind.Lotus
            || BuffRules.AffectDuration(mob.Buffs, BuffKind.Blindness, 1 + rank) == null) return false;
        if (mob.Kind == MobKind.Statue && mob.IsPassiveNpc)
        {
            mob.IsPassiveNpc = false;
            mob.AiState = MobAiState.Hunting;
            mob.TargetCell = hero.Cell;
        }
        return true;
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
        if (hero.Warrior is { EmpowerHits: > 0 } boost)
        {
            damage += boost.EmpowerDamage;
            hero.Warrior = boost with { EmpowerHits = boost.EmpowerHits - 1,
                EmpowerDamage = boost.EmpowerHits == 1 ? 0 : boost.EmpowerDamage };
        }
        if (hero.Warrior.FocusDamage > 0)
        {
            damage += hero.Warrior.FocusDamage;
            hero.Warrior = hero.Warrior with { FocusDamage = 0 };
        }
        var w = hero.Warrior;
        if (w.Anger == 0) return damage;
        hero.Warrior = w with { Anger = 0 };
        return damage + 1 + 2 * w.Rank(ProvokedAnger);
    }

    public static int Absorb(HeroState hero, int damage) => Absorb(hero, damage, out _);

    public static int Absorb(HeroState hero, int damage, out int absorbed)
    {
        absorbed = 0;
        if (hero.PendingResurrection || hero.InStasis || BuffRules.HasBuff(hero.Buffs, BuffKind.Invulnerability)) return 0;
        if (BuffRules.HasBuff(hero.Buffs, BuffKind.ChallengeArena))
            damage = (int)(damage * 0.67f + 0.5f);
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
        int broken = 0;
        if (block != null)
        {
            int taken = Math.Min(damage, block.FlatPerTick);
            absorbed += taken;
            block.FlatPerTick -= taken;
            if (block.FlatPerTick == 0)
            {
                hero.Buffs.Remove(block);
                if (taken > 0) broken++;
            }
            damage -= taken;
        }
        int seal = Math.Min(w.Shield, damage);
        int barrier = Math.Min(w.Barrier, damage - seal);
        absorbed += seal + barrier;
        if (seal > 0 && seal == w.Shield) broken++;
        if (barrier > 0 && barrier == w.Barrier) broken++;
        if (seal + barrier > 0 || broken > 0)
            hero.Warrior = w with
            {
                Shield = w.Shield - seal,
                Barrier = w.Barrier - barrier,
                ExternalBarrier = w.ExternalBarrier && barrier < w.Barrier,
                Decay = barrier == w.Barrier ? 0 : w.Decay,
                InitialShield = seal == w.Shield ? 0 : w.InitialShield,
                Peace = seal == w.Shield ? 0 : w.Peace,
                // ShieldBuff.processDamage 按破盾次数逐次追加 5 回合。
                Anger = broken > 0 && w.Rank(ProvokedAnger) > 0
                    ? (int)Math.Min(WarriorState.MaxAngerTurns, (long)w.Anger + 5 * broken) : w.Anger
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

    public static void Tick(HeroState hero, bool enemies, bool regen, bool sealActivated = false)
    {
        float factor = ShieldDecayFactor(hero);
        var w = hero.Warrior;
        if (w.Cooldown == 0 && w.Shield == 0 && w.Barrier == 0 && w.Anger == 0
            && w.Protection == 0 && w.ProjectileCooldown == 0) return;
        int cooldown = Math.Max(0, w.Cooldown - (regen && !sealActivated ? 1 : 0));
        float peace = sealActivated || enemies || w.Shield == 0 ? 0 : w.Peace + factor;
        float decay = w.Decay + Math.Min(1, w.Barrier / 20f) * factor;
        int barrier = w.Barrier - (decay >= 1f ? 1 : 0);
        if (peace >= 5)
        {
            float percentLeft = w.Shield / (float)w.InitialShield;
            cooldown = Math.Max(0, (int)(cooldown - 150 * (percentLeft / 2f)));
            w = w with { Shield = 0, InitialShield = 0 };
            peace = 0;
        }
        hero.Warrior = w with
        {
            Peace = peace,
            Cooldown = cooldown,
            Barrier = barrier,
            ExternalBarrier = w.ExternalBarrier && barrier > 0,
            Decay = barrier == 0 || decay >= 1f ? 0 : decay,
            Protection = 0,
            Anger = Math.Max(0, w.Anger - 1),
            ProjectileCooldown = Math.Max(0, w.ProjectileCooldown - 1)
        };
    }
}
