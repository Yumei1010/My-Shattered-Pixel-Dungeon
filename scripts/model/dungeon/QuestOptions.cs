using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.model.dungeon;

internal static class QuestOptions
{
    public static ImmutableArray<QuestOption> Capture(HeroState hero, FloorRuntimeState floor,
        Func<ItemInstance, ItemSnapshot> preview)
    {
        var bag = hero.Belongings;
        var options = ImmutableArray.CreateBuilder<QuestOption>();
        bool Adjacent(int c) => floor.Size.ChebyshevDistance(hero.Cell, c) == 1;
        if (!hero.GhostQuestCompleted && hero.Quests.Hunt is { Processed: true } hunt && hunt.Depth == floor.Depth &&
            floor.FloorId.Branch == 0 && floor.Mobs.Values.FirstOrDefault(m => m.Kind == MobKind.SadGhost
                && m.IsAlive && Adjacent(m.Cell)) is { } ghost)
        {
            foreach (var prize in ghost.LootItems)
            {
                // 原版只在领奖时写入附魔或刻印。投影基础装备，保留真正的领奖实例号。
                var plain = ItemInstance.Create(prize.ItemId, prize.DefinitionId, 1, 0, false, false);
                options.Add(new("Ghost" + prize.ItemId, prize.Definition.NameZh,
                    new(HeroIntentKind.ClaimGhostReward, TargetCell: ghost.Cell, TargetActor: ghost.ActorId,
                        TargetItemId: prize.ItemId), preview(plain)));
            }
        }
        foreach (var item in bag.EnumerateAllOwned())
        {
            int id = item.ItemId;
            if (floor.Wandmaker is { } maker && !hero.Quests.WandDelivered && maker.Request == item.DefinitionId && Adjacent(maker.Cell))
            {
                AddWand(0, maker.FirstWand, maker.FirstLevel);
                AddWand(1, maker.SecondWand, maker.SecondLevel);
                void AddWand(int slot, string wand, int level) => options.Add(new($"Wand{slot}",
                    $"换取{ItemCatalog.Get(wand).NameZh} +{level}",
                    new(HeroIntentKind.GiveWandmaker, TargetCell: maker.Cell, ItemId: id, SlotIndex: slot)));
            }
            switch (item.DefinitionId)
            {
                case TengusMask when hero.Quests.Subclass == null:
                    foreach (var path in QuestProgress.Choices.Where(c => c.Holder == hero.HeroClassId))
                        options.Add(new(path.Id, path.NameZh, HeroIntent.WearMask(id, path.Id)));
                    break;
                case KingsCrown when hero.EquippedArmor is { ClassArmor: null } armor && hero.ArmorAbility == null:
                    foreach (var ability in ClassArmorRules.Choices(hero.HeroClassId))
                        options.Add(new(ability.Ability.ToString(), ability.NameZh, HeroIntent.WearCrown(id, armor.ItemId, ability.Ability)));
                    options.Add(new("Random", "随机选择", HeroIntent.WearCrownRandomly(id, armor.ItemId)));
                    break;
                case Amulet when hero.Quests.Amulet is not (AmuletStage.Ascending or AmuletStage.Won):
                    options.Add(new("End", "带着护符离开", new(HeroIntentKind.EndWithAmulet, ItemId: id)));
                    if (hero.Quests.Amulet == AmuletStage.Choosing)
                        options.Add(new("Stay", "留在地牢", new(HeroIntentKind.KeepAmulet, ItemId: id)));
                    if (hero.Quests.Amulet == AmuletStage.Staying && floor.FloorId is { Branch: 0, Depth: 25 } && hero.Cell == floor.EntranceCell && !floor.IsLocked)
                        options.Add(new("Ascend", "开始返程", new(HeroIntentKind.BeginAscent, ItemId: id)));
                    break;
                case DwarfToken when hero.Deposit != null && item.Quantity >= 10 && floor.Vault is { Open: false } gate && Adjacent(gate.Door):
                    options.Add(new("Open", "交出徽记开门", new(HeroIntentKind.OpenTokenDoor, ItemId: id, TargetCell: gate.Door)));
                    break;
                case Pickaxe:
                    if (item == hero.EquippedWeapon && hero.HeroClassId == "duelist" && hero.Quests.WeaponCharge >= 1)
                        foreach (var mob in floor.Mobs.Values.Where(m => m.IsAlive && !m.IsPassiveNpc && !m.IsHeroAlly && !m.IsHiddenMimic
                            && Adjacent(m.Cell) && floor.Visibility.IsVisible(m.Cell)))
                            options.Add(new($"Strike{mob.ActorId.Value}", $"镐击 {mob.NameZh}（{(int)hero.Quests.WeaponCharge} 点充能）",
                                new(HeroIntentKind.PickaxeStrike, TargetCell: mob.Cell, TargetActor: mob.ActorId, ItemId: id)));
                    if (hero.Quests.SmithFavor != null) break;
                    if (floor.Smith is { } smith && Adjacent(smith.Cell))
                        options.Add(new("Smith", "交还镐子和矿石", new(HeroIntentKind.GiveSmith, ItemId: id, TargetCell: smith.Cell)));
                    if (floor.FloorId is { Branch: 1, Depth: >= 11 and <= 14 })
                    {
                        var center = floor.Size.CellToPoint(hero.Cell);
                        string[] directions = ["西北", "北", "东北", "西", "", "东", "西南", "南", "东南"];
                        for (int i = 0; i < 9; i++)
                        {
                            int x = center.X + i % 3 - 1, y = center.Y + i / 3 - 1;
                            if (i == 4 || !floor.Size.IsInterior(x, y)) continue;
                            int c = floor.Size.PointToCell(x, y);
                            if (floor.Terrain[c] is TerrainType.Wall or TerrainType.WallDeco or TerrainType.MineCrystal or TerrainType.MineBoulder)
                                options.Add(new($"Mine{i}", $"开采{directions[i]}方", new(HeroIntentKind.Mine, ItemId: id, TargetCell: c)));
                        }
                    }
                    break;
                case EscapeCrystal when floor.Vault is { } vault && hero.Deposit is { } deposit:
                    if (!hero.Quests.MirrorUsed && vault.Mirror is int mirror && Adjacent(mirror))
                        options.Add(new("Mirror", "领取镜中奖励", new(HeroIntentKind.ClaimMirror, TargetCell: mirror, ItemId: id)));
                    int score = vault.Score(bag);
                    if (score < 50) break;
                    options.Add(new("Leave", $"直接离开（{score} 分）", new(HeroIntentKind.EscapeVault, ItemId: id)));
                    foreach (var loot in bag.EnumerateAllOwned().Where(i => deposit.CanBringBack(score, i)))
                        options.Add(new($"Keep{loot.ItemId}", $"带出{loot.FormatDisplayNameZh(bag.Identification)}",
                            new(HeroIntentKind.EscapeVault, ItemId: id, TargetItemId: loot.ItemId)));
                    break;
            }
        }
        return options.Count == 0 ? default : options.ToImmutable();
    }
}
