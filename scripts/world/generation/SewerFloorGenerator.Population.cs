// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Generator, Level, RegularLevel, SewerLevel and rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public static partial class SewerFloorGenerator
{
    private static bool SpawnPopulation(PaintedSewerFloor floor, SewerPaintOptions options, SewerLoot loot,
        TerrainType[] terrain, List<MobSpawnSpec> mobs, HashSet<int> blocked, IRandomStream random)
    {
        int depth = options.Depth;
        var size = floor.Base.Frame.Size;
        var flags = TerrainRules.BuildFlagMap(size, terrain);
        if (depth > 1 && loot.GhostDepth == 0 && random.NextInt(5 - depth) == 0)
        {
            var exit = floor.Rooms.Single(r => r.Bounds.Kind == DungeonRoomKind.Exit);
            var open = TerrainRules.BuildOpenSpaceMask(size, flags);
            int cell = -1;
            for (int n = 0; n < 256; n++)
            {
                int pos = PickCell(exit.Bounds, size, random);
                if (pos == floor.Base.ExitCell || !flags[pos].HasFlag(TerrainFlags.Passable) || !open[pos] || flags[pos].HasFlag(TerrainFlags.Solid)
                    || !blocked.Add(pos)) continue;
                cell = pos;
                break;
            }
            if (cell < 0) return false;
            loot.GhostDepth = depth;
            mobs.Add(new(MobKind.SadGhost, cell, depth, IsPassiveNpc: true,
                CarriedLoot: GhostRewards(loot, random, cell, options.Trinkets.Scrap)));
        }
        var enemies = new List<EnemyPlacement>();
        if (!PlaceBatch(floor, options, random, flags, blocked, enemies)) return false;
        foreach (var enemy in enemies) mobs.Add(SpawnSpec(enemy, depth));
        foreach (var mob in mobs) FlattenGrass(terrain, mob.Cell);
        return true;
    }

    internal static MobSpawnSpec RollRespawn(int depth, int cell, int skull, IRandomStream rng)
    {
        var kind = Rotation(depth, rng, skull)[0];
        bool artifact = kind is SewerEnemy.Thief or SewerEnemy.Bandit && rng.NextInt(2) == 1;
        rng.NextInt(6);
        return SpawnSpec(new EnemyPlacement(kind, cell) { ThiefArtifact = artifact }, depth);
    }

    private static MobSpawnSpec SpawnSpec(EnemyPlacement enemy, int depth)
    {
        var (kind, variant) = enemy.Kind switch
        {
            SewerEnemy.Rat => (MobKind.Rat, MobVariant.None),
            SewerEnemy.Snake => (MobKind.Snake, MobVariant.None),
            SewerEnemy.Gnoll => (MobKind.Gnoll, MobVariant.None),
            SewerEnemy.Crab => (MobKind.Crab, MobVariant.None),
            SewerEnemy.Swarm => (MobKind.Swarm, MobVariant.None),
            SewerEnemy.Slime => (MobKind.Slime, MobVariant.None),
            SewerEnemy.Thief => (MobKind.Thief, MobVariant.None),
            SewerEnemy.Albino => (MobKind.Rat, MobVariant.Albino),
            SewerEnemy.GnollExile => (MobKind.Gnoll, MobVariant.GnollExile),
            SewerEnemy.HermitCrab => (MobKind.Crab, MobVariant.HermitCrab),
            SewerEnemy.CausticSlime => (MobKind.Slime, MobVariant.CausticSlime),
            SewerEnemy.Bandit => (MobKind.Thief, MobVariant.Bandit),
            _ => throw new ArgumentOutOfRangeException(nameof(enemy))
        };
        return new(kind, enemy.Cell, depth, Variant: variant, ThiefArtifact: enemy.ThiefArtifact);
    }

    private static System.Collections.Immutable.ImmutableArray<GroundItemSpec> GhostRewards(
        SewerLoot loot, IRandomStream random, int cell, int scrap)
    {
        int Tier() => 2 + SewerLoot.Choose([10, 6, 3, 1], random);
        string armor = Tier() switch { 2 => ArmorLeather, 3 => ArmorMail, 4 => ArmorScale, _ => ArmorPlate };
        var weapon = loot.Equipment.RollTier(ItemCategory.Weapon, Tier(), random);
        int level = random.NextFloat() switch { < .5f => 0, < .8f => 1, < .95f => 2, _ => 3 };
        var enchant = WeaponModifierRules.Roll(random, null);
        var glyph = ArmorGlyphRules.RollInscription(random, null);
        bool keep = random.NextFloat() <= .2f * TrinketRules.EnchantFactor(scrap);
        return [new(GroundItemKind.Equipment, 1, cell, weapon.DefinitionId, level, false, Modifier: keep ? enchant : null),
                new(GroundItemKind.Equipment, 1, cell, armor, level, false, Glyph: keep ? glyph : null)];
    }

    private static void FlattenGrass(TerrainType[] terrain, int cell)
    {
        if (terrain[cell] is TerrainType.HighGrass or TerrainType.FurrowedGrass) terrain[cell] = TerrainType.Grass;
    }

    private static bool PlaceLoot(PaintedSewerFloor floor, SewerPaintOptions options, SewerLoot loot,
        TerrainType[] terrain, List<MobSpawnSpec> mobs, List<GroundItemSpec> items, List<GroundHeapSpec> heaps,
        HashSet<int> used, IRandomStream random)
    {
        var map = floor.Base;
        var order = map.PaintOrder.Select(id => floor.Rooms[id]).ToList();
        int DropCell()
        {
            for (int n = 0; n < 100; n++)
            {
                ShufflePlacement(order, random);
                var room = order.First(Standard);
                if (room.Bounds.Kind == DungeonRoomKind.Entrance) continue;
                int cell = PickCell(room.Bounds, map.Frame.Size, random);
                if (cell == map.ExitCell || used.Contains(cell) || !OutsideBridge(room, cell, map.Frame.Size.Width) ||
                    !AllowsActor(room, terrain[cell], TerrainRules.GetBaseFlags(terrain[cell]))) continue;
                used.Add(cell);
                FlattenGrass(terrain, cell);
                return cell;
            }
            return -1;
        }

        void Mimic(GroundItemSpec item, bool golden)
        {
            var bonus = loot.MimicPrize() with { Cell = item.Cell };
            GroundItemSpec Improve(GroundItemSpec gear)
            {
                var category = ItemCatalog.Get(gear.ResolvedDefinitionId).Category;
                if (!golden || category is not (ItemCategory.Weapon or ItemCategory.MissileWeapon or ItemCategory.Armor
                    or ItemCategory.Wand or ItemCategory.Ring or ItemCategory.Artifact)) return gear;
                return gear with { Cursed = false, CursedKnown = true,
                    Glyph = gear.Glyph?.Grade == GlyphGrade.Curse ? null : gear.Glyph,
                    Modifier = WeaponModifierRules.IsCurse(gear.Modifier) ? null : gear.Modifier,
                    Level = category != ItemCategory.Artifact && gear.Level == 0 && random.NextInt(2) == 0 ? 1 : gear.Level };
            }
            mobs.Add(new(golden ? MobKind.GoldenMimic : MobKind.Mimic, item.Cell, options.Depth,
                HiddenMimic: true, CarriedLoot: [Improve(item), Improve(bonus)]));
        }

        int count = 3 + SewerLoot.Choose([6, 3, 1], random) + (options.Feeling == SewerFeeling.Large ? 2 : 0);
        float tooth = 1 + .5f * options.Trinkets.Tooth;
        for (int n = 0; n < count; n++)
        {
            var item = loot.Draw() with { Cell = DropCell() };
            if (item.Cell < 0) return false;
            int roll = random.NextInt(20);
            if (roll is >= 1 and <= 4 && random.NextFloat() < (tooth - 1) / 4 || roll == 5 && options.Depth > 1)
            {
                Mimic(item, false);
                continue;
            }
            var category = ItemCatalog.Get(item.ResolvedDefinitionId).Category;
            bool upgradable = category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.MissileWeapon
                or ItemCategory.Wand or ItemCategory.Ring;
            if (category == ItemCategory.Artifact && random.NextInt(2) == 0 ||
                upgradable && random.NextInt(4 - item.Level) == 0)
            {
                if (options.Depth > 1 && random.NextFloat() < .1f * tooth) Mimic(item, true);
                else
                {
                    heaps.Add(new(GroundHeapKind.LockedChest, item.Cell, [item]));
                    loot.Pending.Add(SewerLoot.Item(GoldenKey));
                }
            }
            else if (roll <= 5)
            {
                if (roll == 0 && item.Cursed) item = item with { CursedKnown = true };
                heaps.Add(new(roll == 0 ? GroundHeapKind.Skeleton : GroundHeapKind.Chest, item.Cell, [item]));
            }
            else items.Add(item);
        }

        foreach (var pending in loot.Pending)
        {
            int cell = DropCell();
            if (cell < 0) return false;
            var item = pending with { Cell = cell };
            if (item.DefinitionId == TrinketCatalyst)
            {
                heaps.Add(new(GroundHeapKind.LockedChest, cell, [item]));
                int key = DropCell();
                if (key < 0) return false;
                items.Add(SewerLoot.Item(GoldenKey) with { Cell = key });
            }
            else items.Add(item);
        }
        return true;
    }
}
