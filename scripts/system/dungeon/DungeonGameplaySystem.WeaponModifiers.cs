/*
 * Shattered Pixel Dungeon 4.0.3, items/weapon, actors/Char.java,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.simulation;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.random;
using MyShatteredPixelDungeon.scripts.world.visibility;
using Mod = MyShatteredPixelDungeon.scripts.world.items.WeaponModifierRules;
using static MyShatteredPixelDungeon.scripts.simulation.combat.WeaponEffects;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    // 已加载的楼层都是权威状态，重附魔时直接清理散落件上的旧效果，无需再持久化一份组别表。
    private static void ClearPreviousMissileModifiers(DungeonModel dungeon, ItemInstance target)
    {
        int set = target.MissileSetId;
        if (set == 0) return;
        foreach (var floor in dungeon.CaptureFloors())
        {
            foreach (var ground in floor.Items.Concat(floor.FallingItems))
                if (ground.MissileSetId == set && ground.Level == target.Level && ground.Modifier?.Id != target.Modifier?.Id)
                {
                    ground.Modifier = null;
                    ground.Bonuses = ground.Bonuses with { CurseInfused = false };
                }
            foreach (var loose in floor.Heaps.Values.SelectMany(h => h.Items)
                .Concat(floor.ReturningBoomerangs.Select(b => b.Item))
                .Concat(floor.Mobs.Values.SelectMany(m => m.StuckMissiles.Concat(m.LootItems))))
                if (loose.MissileSetId == set && loose.Level == target.Level && loose.Modifier?.Id != target.Modifier?.Id)
                    loose.Modifier = null;
        }
        foreach (var owned in dungeon.Hero!.Belongings.Backpack)
            if (owned.MissileSetId == set && owned != target) owned.Modifier = target.Modifier;
    }

    private int ResolveWeaponHit(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState target, ActorModel actors, SimulationModel simulation, ItemInstance? weapon, int damage,
        IRandomStream rng, List<DungeonFeedbackEvent> feedback, out bool exploded, MobState? ghost = null)
    {
        var previous = weapon?.Modifier;
        BuffRules.RemoveBuff(target.Buffs, BuffKind.Illuminated);
        if (ghost == null)
        {
            if (BuffRules.HasBuff(hero.Buffs, BuffKind.FireImbue) && rng.NextInt(2) == 0) BuffRules.ApplyBurning(target.Buffs);
            if (BuffRules.HasBuff(hero.Buffs, BuffKind.FrostImbue)) BuffRules.ApplyDurationBuff(target.Buffs, BuffKind.Chill, 3);
        }
        bool holy = ghost == null && !hero.MagicImmune && weapon == hero.EquippedWeapon && BuffRules.HasBuff(hero.Buffs, BuffKind.HolyWeapon);
        var source = ghost == null && hero.MagicImmune || holy && !Mod.IsCurse(previous) ? null : weapon;
        var hit = OnHit(hero, target, source, damage, floor.Depth, rng, ghost);
        exploded = hit.Effect == Mod.Explosive;
        if (previous is { Id: Mod.Crystal or Mod.Explosive } && weapon!.Modifier != previous)
        {
            static int Stage(WeaponModifier? m) => m == null ? 0 :
                (m.Id == Mod.Crystal ? m.Visual : m.Durability) switch { > 50 => 3, > 10 => 2, _ => 1 };
            if (Stage(previous) > Stage(weapon.Modifier))
                dungeon.AppendLog(runId, (previous.Id, Stage(weapon.Modifier)) switch
                {
                    (Mod.Crystal, 0) => "魔晶碎裂了，附魔消失了。",
                    (Mod.Crystal, 1) => "魔晶即将碎裂！",
                    (Mod.Crystal, _) => "魔晶出现了瑕疵。",
                    (_, 1) => "易爆武器烫得发红！",
                    _ => "易爆武器开始发热。"
                });
        }

        switch (hit.Effect)
        {
            case Mod.Annoying:
                foreach (var other in floor.Mobs.Values.Where(IsEnemy))
                {
                    other.AiState = MobAiState.Hunting;
                    other.TargetCell = hero.Cell;
                }
                DispelStealth(hero);
                dungeon.AppendLog(runId, "武器尖叫着引来了整层的敌人！");
                break;
            case Mod.Friendly:
                // 本次命中的魅惑恢复已经结算，新施加的魅惑从下次受伤算起。
                BuffRules.AffectDuration(hero.Buffs, BuffKind.Charm, 10)!.FlatPerTick = target.ActorId.Value;
                BuffRules.AffectDuration(target.Buffs, BuffKind.Charm, 5)!.FlatPerTick = hero.ActorId.Value;
                break;
            case Mod.Eldritch or Mod.Dazzling:
                AffectObservers(floor, hero, target, hit);
                break;
            case Mod.Blooming:
                GrowGrass(floor, hero, target.Cell, (int)hit.Power, rng);
                break;
            case Mod.Displacing when !floor.IsLocked && !target.Immovable:
                int dest = FindRandomTeleportDestination(floor, hero.Cell, rng);
                if (dest >= 0)
                {
                    target.Cell = dest;
                    target.TargetCell = -1;
                    if (target.AiState == MobAiState.Hunting) target.AiState = MobAiState.Wandering;
                    if (!target.Flying) TryTriggerPlantAtCell(runId, dungeon, floor, hero, actors, simulation, dest, rng, feedback);
                }
                break;
            case Mod.Elastic:
                RepelAttacker(runId, dungeon, floor, hero, target, actors, simulation,
                    Round(2 * hit.Power), rng, feedback, collisionDamage: weapon!.Definition.Category is not (ItemCategory.MissileWeapon or ItemCategory.SpiritBow),
                    from: ghost?.Cell);
                break;
            case Mod.Pressurized:
                SprayGeyser(runId, dungeon, floor, hero, target, actors, simulation, rng, feedback,
                    weapon!.Definition.Category == ItemCategory.MissileWeapon);
                break;
            case Mod.Wondrous:
                var bolt = Ballistica.Cast(floor.Size, floor.Terrain, BuildOccupiedMobMask(floor),
                    hero.Cell, target.Cell, BallisticaFlags.StopTarget);
                ResolveCursedWandZap(runId, dungeon, floor, hero, actors, simulation, weapon!, CurseOrigin.WeaponProc, bolt, rng, feedback);
                break;
            case Mod.Shocking:
                foreach (var other in ChainTargets(floor, target))
                    DamageOther(other, Round(damage * 0.5f * hit.Power), DungeonDamageSource.Magic);
                break;
            case Mod.Explosive:
                var center = Neighbors(floor.Size, target.Cell)
                    .Where(c => (floor.GetCachedFlags()[c] & TerrainFlags.Solid) == 0)
                    .OrderBy(c => floor.Size.EuclideanDistanceSquared(hero.Cell, c)).FirstOrDefault(target.Cell);
                dungeon.AppendLog(runId, "易爆武器爆炸了！");
                int BombDamage(int dr) => Math.Max(0, rng.NormalIntRange(4 + floor.Depth, 12 + 3 * floor.Depth) - dr);
                foreach (int cell in CubeCells(floor.Size, center))
                {
                    if (cell == hero.Cell)
                    {
                        int blast = ApplyHeroDamage(hero, BombDamage(rng.NormalIntRange(hero.ArmorDrMin, hero.ArmorDrMax)), out var damageBeat);
                        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, center, hero.Cell, blast, $"爆炸 -{blast}") { HeroDamage = damageBeat, DamageSource = DungeonDamageSource.Blast });
                    }
                    else if (FindAliveMobAt(floor, cell) is { Kind: not MobKind.RatKing } mob)
                        DamageOther(mob, BombDamage(rng.NormalIntRange(0, mob.DrMax)), DungeonDamageSource.Blast);
                }
                break;
        }

        if (!hero.IsAlive && !dungeon.IsGameOver)
        {
            FatalDamage(runId, dungeon, "你被武器诅咒击败了。", hero.Cell, feedback);
        }
        if (!target.IsAlive) return 0;
        int applied = holy ? DamageMob(runId, dungeon, floor, target, Round(2 * WandAndRingRules.ComputeArcanaPowerMultiplier(hero.Belongings)), feedback) : 0;
        if (target.IsAlive)
            applied += DealDamage(hero, target, hit, rng, ghost,
                amount => DamageMob(runId, dungeon, floor, target, amount, feedback, attack: true));
        if (!target.IsAlive && !target.IsHeroAlly)
        {
            if (hit.Effect == Mod.Lucky)
                DropLuckyLoot(runId, dungeon, floor, hero, target.Cell, hit.Power, rng);
            if (hit.Effect == Mod.Corrupting && !target.IsBossOrMiniboss && !target.IsPassiveNpc)
                SpawnCorrupted(runId, dungeon, floor, target, actors, simulation.Now, hit.Power, feedback);
        }
        return applied;

        void DamageOther(MobState mob, int amount, DungeonDamageSource source)
        {
            if (amount <= 0) return;
            BuffRules.RecoverCharm(mob.Buffs);
            BuffRules.RemoveBuff(mob.Buffs, BuffKind.Frost);
            DamageMob(runId, dungeon, floor, mob, amount, feedback);
            feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.BuffDamage, target.Cell, mob.Cell, amount, $"-{amount}")
                { DamageSource = source });
            if (!mob.IsAlive && mob != target) HandleMobDeath(runId, dungeon, floor, hero, mob, actors, rng, feedback);
        }
    }

    private static bool IsEnemy(MobState mob) => mob.IsAlive && !mob.IsHeroAlly && !mob.IsPassiveNpc && !mob.IsHiddenMimic;

    private static void AffectObservers(FloorRuntimeState floor, HeroState hero, MobState target, WeaponHit hit)
    {
        var blocking = TerrainRules.BuildLosBlockingMask(floor.GetCachedFlags());
        bool[] sight = new bool[floor.Size.Length];
        void Observe(int cell, List<ActorBuffState> buffs)
        {
            var range = BuffRules.HasBuff(buffs, BuffKind.Blindness) ? 1 : CombatRules.DefaultHeroViewDistance;
            ShadowCaster.CastShadow(floor.Size, cell, blocking, range, sight);
        }
        if (hit.Effect == Mod.Dazzling)
        {
            Observe(hero.Cell, hero.Buffs);
            if (sight[target.Cell]) BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Blindness, 10);
        }
        foreach (var mob in floor.Mobs.Values)
        {
            if (!mob.IsAlive || mob.IsHiddenMimic) continue;
            Observe(mob.Cell, mob.Buffs);
            if (hit.Effect == Mod.Dazzling)
            {
                if (sight[target.Cell]) BuffRules.ApplyDurationBuff(mob.Buffs, BuffKind.Blindness, 5);
            }
            else if (mob != target && IsEnemy(mob) && (sight[hero.Cell] || sight[target.Cell]))
            {
                BuffRules.AffectDuration(mob.Buffs, BuffKind.Terror, hit.Power * 5)!.FlatPerTick = hero.ActorId.Value;
            }
        }
    }

    private static void GrowGrass(FloorRuntimeState floor, HeroState hero, int center, int count, IRandomStream rng)
    {
        void Plant(int c)
        {
            if (floor.Plants.ContainsKey(c) || floor.Terrain[c] is not (TerrainType.Empty or TerrainType.EmptyDeco
                or TerrainType.Embers or TerrainType.Grass or TerrainType.FurrowedGrass)) return;
            floor.SetTerrain(c, floor.IsLocked ? TerrainType.FurrowedGrass : TerrainType.HighGrass);
            count--;
        }
        Plant(center);
        if (count <= 0) return;
        var cells = Neighbors(floor.Size, center).Where(c => c != hero.Cell).ToList();
        for (int i = 0; i < cells.Count - 1; i++)
        {
            int swap = i + rng.NextInt(cells.Count - i);
            (cells[i], cells[swap]) = (cells[swap], cells[i]);
        }
        if (floor.Size.AreAdjacent(hero.Cell, center)) cells.Add(hero.Cell);
        foreach (int c in cells)
        {
            Plant(c);
            if (count <= 0) break;
        }
    }

    private IEnumerable<MobState> ChainTargets(FloorRuntimeState floor, MobState target)
    {
        var mask = floor.GetCachedFlags().ToArray().Select(f => (f & TerrainFlags.Solid) == 0).ToArray();
        var seen = new HashSet<MobState> { target };
        var queue = new Queue<MobState>();
        queue.Enqueue(target);
        while (queue.TryDequeue(out var origin))
        {
            int radius = origin == target || !origin.Flying && floor.Terrain[origin.Cell] == TerrainType.Water ? 2 : 1;
            var distance = _pathfinder.BuildDistanceMap(floor.Size, origin.Cell, mask, radius);
            foreach (var next in floor.Mobs.Values.Where(m => m.IsAlive && distance[m.Cell] <= radius).OrderBy(m => m.Cell))
            {
                if (!seen.Add(next)) continue;
                queue.Enqueue(next);
                if (!next.IsHeroAlly && next.Kind != MobKind.RatKing) yield return next;
            }
        }
    }

    private void SprayGeyser(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        MobState? target, ActorModel actors, SimulationModel simulation, IRandomStream rng,
        List<DungeonFeedbackEvent> feedback, bool missile, int? location = null)
    {
        int center = location ?? target!.Cell;
        int attacker = hero.Cell;
        var mask = floor.GetCachedFlags().ToArray().Select(f => (f & TerrainFlags.Solid) == 0).ToArray();
        var distances = _pathfinder.BuildDistanceMap(floor.Size, center, mask, 2);
        for (int c = 0; c < distances.Length; c++)
        {
            if (distances[c] > 2 || distances[c] == 2 && rng.NextInt(3) == 0) continue;
            if (floor.Terrain[c] is TerrainType.Empty or TerrainType.EmptyDeco or TerrainType.Embers
                or TerrainType.Grass or TerrainType.FurrowedGrass or TerrainType.HighGrass)
                floor.SetTerrain(c, TerrainType.Water);
        }
        var around = Neighbors(floor.Size, center).ToArray();
        foreach (int cell in around)
        {
            if (cell == attacker)
            {
                var occupied = BuildAllCharOccupiedMask(floor, hero);
                var ray = Ballistica.Cast(floor.Size, floor.Terrain, occupied, center, cell, BallisticaFlags.StopTarget);
                int steps = 0;
                foreach (int next in ray.Path.Skip(2).Take(2))
                {
                    if (occupied[next] || (floor.GetCachedFlags()[next] & TerrainFlags.Passable) == 0) break;
                    hero.Cell = next;
                    steps++;
                }
                if (steps == 1)
                {
                    ApplyIndirectDamage(hero, rng.NormalIntRange(1, 2), center, feedback);
                    BuffRules.ApplyDurationBuff(hero.Buffs, BuffKind.Paralysis, 1.5f);
                }
                if (hero.IsAlive) PressGround(runId, dungeon, floor, hero, actors, simulation, hero.Cell, rng, feedback);
            }
            else if (FindAliveMobAt(floor, cell) is { Kind: not MobKind.RatKing } adjacent)
                RepelAttacker(runId, dungeon, floor, hero, adjacent, actors, simulation, 2, rng, feedback, from: center);
        }
        if (target?.IsAlive == true)
            RepelAttacker(runId, dungeon, floor, hero, target, actors, simulation, 2, rng, feedback,
                from: missile ? around[rng.NextInt(around.Length)] : attacker);
    }

    private static void DropLuckyLoot(RunId runId, DungeonModel dungeon, FloorRuntimeState floor, HeroState hero,
        int cell, float power, IRandomStream rng)
    {
        int level = -10 + Round(5 * power);
        float roll = rng.NextFloat();
        int tier = roll < 0.6f - 0.04f * level ? 1 : roll < 0.9f - 0.02f * level ? 2 : 3;
        int count = 1;
        // 缺少异种药卷、炸弹与蜂蜜罐时，中档使用原池中已支持的双份基础掉落。
        string Basic() => rng.NextInt(4) switch
        {
            0 => ItemDefinitionId.Gold,
            1 => rng.NextInt(2) == 0 ? ItemDefinitionId.StoneOfAugmentation : ItemDefinitionId.StoneOfEnchantment,
            2 => ItemCatalog.AllPotionIds[1 + rng.NextInt(ItemCatalog.AllPotionIds.Count - 1)],
            _ => ItemCatalog.AllScrollIds[1 + rng.NextInt(ItemCatalog.AllScrollIds.Count - 1)]
        };
        string Multiple(int n)
        {
            count = n;
            return Basic();
        }
        string id = tier switch
        {
            1 => Basic(),
            2 => Multiple(2),
            _ => rng.NextInt(4) switch
            {
                0 => Multiple(4),
                1 => ItemDefinitionId.StoneOfEnchantment,
                2 => ItemDefinitionId.PotionExperience,
                _ => ItemDefinitionId.ScrollTransmutation
            }
        };
        if (id == ItemDefinitionId.Gold) count *= rng.IntRange(30 + 10 * floor.Depth, 60 + 20 * floor.Depth) / 2;
        var item = ItemInstance.Create(dungeon.AllocateItemId(runId), id, count, 0,
            !ItemCatalog.Get(id).UsesAppearanceTable || hero.Belongings.IsTypeIdentified(id), false);
        AddToGroundHeap(floor, item, cell);
    }

    private static void SpawnCorrupted(RunId runId, DungeonModel dungeon, FloorRuntimeState floor,
        MobState original, ActorModel actors, float now, float power, List<DungeonFeedbackEvent> feedback)
    {
        var id = actors.AllocateActorId(runId);
        var ally = MobState.Create(id, original.Kind, original.Cell, floor.Depth);
        ally.Hp = ally.MaxHp = original.MaxHp;
        ally.AttackSkill = original.AttackSkill;
        ally.DefenseSkill = original.DefenseSkill;
        ally.DamageMin = original.DamageMin;
        ally.DamageMax = original.DamageMax;
        ally.DrMax = original.DrMax;
        ally.ExpReward = 0;
        ally.Flying = original.NaturallyFlying;
        ally.MoveSpeed = original.MoveSpeed;
        ally.SplitGeneration = original.SplitGeneration;
        ally.IsPassiveNpc = ally.IsHiddenMimic = false;
        // 活体雕像的武器随新角色转移。拟态怪的战利品仍由原尸体掉落。
        if (original.Kind == MobKind.Statue)
        {
            ally.LootItems.AddRange(original.LootItems);
            original.LootItems.Clear();
        }
        ally.AiState = MobAiState.Hunting;
        ally.NextBuffTickTime = MathF.Floor(now) + 1;
        BuffRules.ApplyDurationBuff(ally.Buffs, BuffKind.Corruption, 100);
        if (power > 1.1f) BuffRules.ApplyDurationBuff(ally.Buffs, BuffKind.Adrenaline, Round(5 * (power - 1)));
        floor.Mobs.Add(id, ally);
        actors.RegisterActor(runId, id, now, 1f, ActorPriorities.Mob, dungeon.AllocateRegistrationOrder(runId));
        feedback.Add(new DungeonFeedbackEvent(DungeonFeedbackKind.MobSplit, original.Cell, ally.Cell, 0, $"腐化{ally.NameZh}"));
    }
}
