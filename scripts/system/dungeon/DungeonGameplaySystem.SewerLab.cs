using GFramework.Core.Extensions;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.combat;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.random;
using MyShatteredPixelDungeon.scripts.model.simulation;
using MyShatteredPixelDungeon.scripts.system.run;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.dev;
using MyShatteredPixelDungeon.scripts.cqrs.run.command;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.system.dungeon;

public sealed partial class DungeonGameplaySystem
{
    internal async Task<(int Item, int Target)> PrepareSewerCaseAsync(RunRequestContext context, SewerCase plan)
    {
        int itemId = 0, target = -1;
        var before = plan.Placement is "before" or "equipped";
        ItemInstance PrepareItem(HeroBelongingsState bag, int id)
        {
            var item = plan.Placement == "vault_reward"
                ? VaultMirrorRules.CreateWeapon(plan.Holder, id, new JavaRandomStream(plan.Seed))
                : plan.Create(id);
            if (item.Artifact != null && !bag.CanClaimArtifact(item.DefinitionId, id))
                throw new ArgumentException($"Artifact already assigned: {item.DefinitionId}.");
            // 外观类物品按类型合并，不能让已有堆静默覆盖配置的诅咒状态。
            if ((plan.Placement != "ground" || plan.Action == "move") &&
                bag.Backpack.Any(existing => existing.DefinitionId == item.DefinitionId && item.Definition.UsesAppearanceTable &&
                    item.Definition.Stackable && existing.Cursed != item.Cursed))
                throw new ArgumentException($"Incompatible curse state for existing stack: {item.DefinitionId}.");
            return item;
        }

        void Collect(HeroBelongingsState bag, int id)
        {
            var item = PrepareItem(bag, id);
            if (!bag.TryCollect(item)) throw new InvalidOperationException("Cannot collect test item.");
            itemId = (bag.FindInBackpack(id) ?? bag.Backpack.Single(i => i.CanStackWith(item))).ItemId;
            if (plan.Placement == "equipped" && !bag.TryEquipFromBackpack(itemId, out _, out _))
                throw new InvalidOperationException($"Cannot equip {plan.Id}.");
        }

        int PrepareFirst(HeroBelongingsState bag)
        {
            int next = 1;
            bag.InitializeStarterLoadout(plan.Holder, () => next++, new JavaRandomStream(unchecked(plan.Seed + 1)));
            Collect(bag, next++);
            return next;
        }

        var runId = context.RunId;
        await EnterDungeonCoreAsync(RunRequestContext.Create(runId, RequestId.NewId()), plan.Holder,
            default, before && plan.Depth == 1 ? PrepareFirst : null).ConfigureAwait(false);

        await RequireSession().ExecuteSerializedOperationAsync(context, "PrepareSewerCase", async scope =>
        {
            var dungeon = RequireModel<DungeonModel>();
            var hero = dungeon.Hero ?? throw new InvalidOperationException("Dungeon initialization failed.");
            var bag = hero.Belongings;
            scope.MarkMutated("prepare_sewer_case");
            var levelFeedback = new List<DungeonFeedbackEvent>();
            while (hero.Level < plan.HeroLevel)
            {
                EarnExperience(runId, dungeon, hero, CombatRules.MaxExpForLevel(hero.Level), levelFeedback);
            }
            for (int depth = 2; depth <= plan.Depth; depth++)
            {
                if (before && depth == plan.Depth) Collect(bag, dungeon.AllocateItemId(runId));
                var result = TransitionToDepth(scope, runId, depth, true, dungeon, RequireModel<ActorModel>(),
                    RequireModel<SimulationModel>(), RequireModel<RandomModel>(), []);
                if (!result.Accepted) throw new InvalidOperationException($"Cannot enter depth {depth}.");
                await this.SendCommandAsync(new SetRunCurrentFloorCommand(runId, dungeon.CurrentFloor.FloorId))
                    .ConfigureAwait(false);
            }

            var floor = dungeon.CurrentFloor;
            target = ResolveTarget(floor, hero.Cell, plan);
            if (plan.Terrain.HasValue) floor.SetTerrain(target, plan.Terrain.Value);
            if (plan.Id == "lost_backpack")
            {
                var heap = new GroundHeapState { Cell = target, Kind = GroundHeapKind.LostBackpack };
                bag.LeaveBackpack(heap, bag.EquippedWeapon?.ItemId ?? 0, bag.EquippedArmor?.ItemId ?? 0);
                floor.Heaps.Add(target, heap);
            }
            else if (plan.Id is not (null or "backpack"))
            {
                if (plan.Placement == "ground")
                {
                    itemId = dungeon.AllocateItemId(runId);
                    floor.Items.Add(GroundItemState.FromItemInstance(PrepareItem(bag, itemId), target, plan.Page));
                }
                else if (!before) Collect(bag, dungeon.AllocateItemId(runId));
                if (plan.Id == ItemDefinitionId.BeaconOfReturningSet)
                    hero.Alchemy = hero.Alchemy with { Beacon = new(floor.Depth, floor.FloorId.Branch, hero.Cell) };
                if (plan.Id == ItemDefinitionId.ReclaimTrapStored)
                    hero.Alchemy = hero.Alchemy with { Trap = world.traps.TrapKind.Alarm };
                if (plan.Identified == true && ItemCatalog.Get(plan.RuntimeId).UsesAppearanceTable)
                    bag.MarkTypeIdentified(plan.RuntimeId);
            }
            if (plan.TargetItem is int other && bag.FindOwnedAnywhere(other) is null)
                throw new ArgumentException("Missing target item.");
            hero.UpdateMaxHpForRingsAndLevel(true);
            RecomputeHeroFov(floor, hero);
            dungeon.TouchMutation(runId);
            if (plan.Depth == 1)
                await this.SendCommandAsync(new AdvanceRunRevisionCommand(runId)).ConfigureAwait(false);
            return RunOperationOutcome.Accepted(true, false);
        }).ConfigureAwait(false);
        return (itemId, target);
    }

    private static int ResolveTarget(FloorRuntimeState floor, int origin, SewerCase plan)
    {
        bool Free(int cell) => floor.Size.IsInteriorCell(cell) && cell != origin &&
            cell != floor.ExitCell && !floor.Mobs.Values.Any(m => m.Cell == cell) &&
            !floor.Heaps.ContainsKey(cell) && !floor.Wells.ContainsKey(cell) &&
            !floor.Items.Any(i => i.Cell == cell) && !floor.Traps.ContainsKey(cell) &&
            !floor.Plants.ContainsKey(cell) &&
            (TerrainRules.GetBaseFlags(floor.Terrain[cell]) & TerrainFlags.Passable) != 0;
        if (plan.Target is int target)
        {
            if (!floor.Size.IsInteriorCell(target) ||
                ((plan.Terrain.HasValue || plan.Placement == "ground") && !Free(target)))
                throw new ArgumentException($"Invalid or occupied target cell {target}.");
            return target;
        }
        var cells = Enumerable.Range(0, floor.Size.Length)
            .Where(i => floor.Size.AreAdjacent(i, origin) && Free(i)).ToArray();
        if (cells.Length == 0)
        {
            if (plan.Terrain.HasValue || plan.Placement == "ground" || plan.Action is "throw" or "shoot" or "zap" or "move")
                throw new ArgumentException("No free adjacent target. Specify a cell.");
            return origin;
        }
        var random = new JavaRandomStream(unchecked(plan.Seed ^ (0x5345574552L + plan.Depth)));
        return cells[random.NextInt(cells.Length)];
    }
}
