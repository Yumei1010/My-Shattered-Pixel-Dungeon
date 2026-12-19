/*
 * Shattered Pixel Dungeon 4.0.3, items/Generator, actors/mobs/Statue, levels/rooms/special,
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.generation;

// 固定装备位消耗各阶牌组。条件宝箱按默认权重独立抽取，不依赖可变地形、已拾取物或布局重试次数。
internal sealed class SewerEquipment
{
    private readonly EquipmentGenerator _generator;
    private readonly IRandomStream _rng;
    public IRandomStream FoodRandom { get; }
    private readonly int _floorSet;
    private readonly Dictionary<(SewerRoomStyle, RoomContentKind), EquipmentRoll> _reserved = [];

    public EquipmentRoll Weapon { get; }
    public EquipmentRoll Armor { get; }
    public EquipmentRoll Missiles { get; }

    public static SewerEquipment Create(long rootSeed, SewerFloorPlan plan)
    {
        SewerFloorPlan.InitializeRun(rootSeed, new RunIdentificationTable(), "warrior", out var init);
        var generator = new EquipmentGenerator(init);
        // 仅重放之前至多三层的计划，读旧档无需猜测哪些投掷物已被消耗。
        foreach (var prior in SewerFloorGenerator.ReplayFloorPlans(rootSeed, plan.State.Depth - 1, new RuleRandomContext(rootSeed)))
            _ = new SewerEquipment(rootSeed, prior, generator);
        generator.ParchmentRank = plan.State.Trinkets.Scrap;
        return new SewerEquipment(rootSeed, plan, generator);
    }

    private SewerEquipment(long rootSeed, SewerFloorPlan plan, EquipmentGenerator generator)
    {
        _generator = generator;
        _floorSet = plan.State.Depth / 5;
        var floor = new JavaRandomStream(FloorSeedRules.ForFloor(rootSeed, FloorId.Create(plan.State.Depth)));
        _rng = new JavaRandomStream(floor.NextLong());
        FoodRandom = new JavaRandomStream(floor.NextLong());
        Weapon = generator.Roll(ItemCategory.Weapon, _floorSet, _rng);
        Armor = generator.Roll(ItemCategory.Armor, _floorSet, _rng);
        Missiles = generator.Roll(ItemCategory.MissileWeapon, _floorSet, _rng);
        foreach (var room in plan.Rooms)
        {
            switch (room.Style)
            {
                case SewerRoomStyle.Statue:
                    _reserved.Add((room.Style, RoomContentKind.AnimatedStatue), generator.StatueWeapon(_floorSet, _rng));
                    break;
                case SewerRoomStyle.Armory:
                    var gear = generator.Roll(_rng.NextInt(2) == 0 ? ItemCategory.Weapon : ItemCategory.Armor, _floorSet, _rng);
                    _reserved.Add((room.Style, RoomContentKind.WeaponOrArmor), gear);
                    _reserved.Add((room.Style, RoomContentKind.MissileItem), generator.Roll(ItemCategory.MissileWeapon, _floorSet, _rng));
                    break;
            }
        }
    }

    public GroundItemSpec SidePrize(RoomContent slot, SewerRoomStyle style, ItemCategory fallback)
    {
        var result = _reserved.TryGetValue((style, slot.Kind), out var reserved)
            ? reserved : _generator.Roll(fallback, _floorSet, _rng, useDefaults: true);
        return GroundItemSpec.FromEquipment(result, slot.Cell);
    }

    public GroundItemSpec RoomPrize(int cell, SewerRoomStyle? style, IRandomStream placement)
    {
        // 只替换原奖励表的装备分支。保留原楼层流的品类、等级和诅咒抽数。
        var category = placement.NextInt(2) == 0 ? ItemCategory.Armor : ItemCategory.Weapon;
        placement.NextInt(3);
        placement.NextInt(5);
        var result = style switch
        {
            SewerRoomStyle.Crypt => _generator.CryptArmor(_floorSet, _rng),
            SewerRoomStyle.Pool or SewerRoomStyle.Sentry => _generator.GuardedPrize(_floorSet, _rng),
            _ => _generator.Roll(category, _floorSet, _rng, useDefaults: true)
        };
        return GroundItemSpec.FromEquipment(result, cell);
    }
}
