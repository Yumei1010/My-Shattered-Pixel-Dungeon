// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), Generator, Level, RegularLevel, SewerLevel and rooms.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;
using C = MyShatteredPixelDungeon.scripts.world.generation.RoomContentKind;
using S = MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;
using I = MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;
using K = MyShatteredPixelDungeon.scripts.world.items.ItemCategory;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    // 先抽物品还是先找空格取决于房型。保留原顺序，直到本轮整层通过校验才创建实际实例。
    private bool PaintRewardRoom(SewerLoot loot, S style, DungeonRoom r, DoorAxis axis)
    {
        GridPoint Free(TerrainType tile, DungeonRoom? area = null) =>
            SampleFree(area ?? r, area == null ? 1 : 0,
                p => _map[Cell(p)] == tile && !_content.Any(c => c.Cell == Cell(p)));
        void Drop(GridPoint p, GroundItemSpec item) => Reserve(p, C.LooseItem, prize: item);
        GridPoint Corner() => axis.At(axis.Depth - 2, _random.NextInt(2) == 0 ? 1 : axis.Span - 2);
        GroundItemSpec? Catalyst() => loot.Take(K.Catalyst);
        int count;
        switch (style)
        {
            case S.Treasury:
                Inset(r, 1, Empty);
                Set(PickCenter(r), Statue);
                bool chests = _random.NextInt(2) == 0;
                count = _random.IntRange(2, 3);
                for (int i = 0; i < count; i++)
                {
                    var item = Catalyst() ?? loot.GoldPile();
                    var point = Free(Empty);
                    if (chests && _options.Depth > 1 && _random.NextFloat() < .2f * (1 + .5f * _options.Trinkets.Tooth))
                        Reserve(point, C.Mimic, prize: item, extra: loot.MimicPrize());
                    else Reserve(point, chests ? C.Chest : C.LooseItem, prize: item);
                }
                if (!chests)
                    for (int i = 0; i < 6; i++)
                    {
                        var p = SampleFree(r, 1, point => _map[Cell(point)] == Empty);
                        int amount = _random.IntRange(5, 12);
                        int index = _content.FindIndex(c => c.Cell == Cell(p) && c.Prize?.Kind == GroundItemKind.Gold);
                        if (index < 0) Drop(p, new(GroundItemKind.Gold, amount, 0, I.Gold));
                        else
                        {
                            var current = _content[index];
                            var gold = current.Prize!.Value;
                            _content[index] = current with { Prize = gold with { Quantity = gold.Quantity + amount } };
                        }
                    }
                return true;
            case S.ToxicGas:
                Inset(r, 1, Empty);
                Set(PickCenter(r), Statue);
                for (int i = 0; i < Math.Min(r.Width, r.Height) - 2; i++)
                    AddTrap(Cell(SampleFree(r, 2, p => _map[Cell(p)] == Empty)), SewerTrapType.ToxicVent, true, false);
                var positions = new List<GridPoint>();
                for (int i = 0; i < 8; i++)
                    positions.Add(SampleFree(r, 2, p => _map[Cell(p)] != Statue && !positions.Contains(p)));
                var skull = positions.MaxBy(p => (p.X - axis.Door.X) * (p.X - axis.Door.X)
                    + (p.Y - axis.Door.Y) * (p.Y - axis.Door.Y));
                positions.Remove(skull);
                var pile = loot.GoldPile();
                Reserve(skull, C.SkeletonHeap, prize: pile with { Quantity = 2 * pile.Quantity });
                for (int i = 0; i < 2; i++) Reserve(positions[i], C.Chest, prize: Catalyst() ?? loot.GoldPile());
                _bonuses.Add(FloorBonusSpawnKind.PotionPurity);
                return true;
            case S.Pit:
                Inset(r, 1, Empty);
                Set(Corner(), EmptyWell);
                var remains = PickCenter(r);
                var main = loot.Roll(_random.NextInt(3) switch
                {
                    0 => K.Ring, 1 => K.Artifact,
                    _ => _random.NextInt(5) switch { < 2 => K.Weapon, 2 => K.MissileWeapon, _ => K.Armor }
                });
                Reserve(remains, C.SkeletonHeap, prize: main);
                count = _random.IntRange(1, 2);
                for (int i = 0; i < count; i++)
                    Reserve(remains, C.SkeletonHeap, prize: loot.Roll(_random.NextInt(4) switch
                        { 0 => K.Potion, 1 => K.Scroll, 2 => K.Food, _ => K.Currency }));
                Reserve(remains, C.SkeletonHeap, prize: SewerLoot.Item(I.CrystalKey));
                return true;
            case S.SecretHoneypot:
                Inset(r, 1, Empty);
                var middle = PickCenter(r);
                var anchor = new GridPoint((middle.X + axis.Door.X) / 2, (middle.Y + axis.Door.Y) / 2);
                Reserve(anchor, C.Bee, prize: SewerLoot.Item(I.ShatteredPot));
                Drop(Free(Empty), SewerLoot.Item(I.Honeypot));
                var bomb = ItemLoot.RandomBomb(_random);
                Drop(Free(Empty), SewerLoot.Item(bomb));
                return true;
            case S.SecretArtillery:
                Set(PickCenter(r), StatueSp);
                Drop(Free(EmptySp), SewerLoot.Item(I.DoubleBomb));
                for (int i = 0; i < 2; i++)
                    Drop(Free(EmptySp), GroundItemSpec.FromEquipment(loot.Equipment.Roll(K.MissileWeapon, 0, _random, true), 0));
                return true;
            case S.SecretLarder:
                var bush = PickCenter(r);
                Fill(bush.X - 1, bush.Y - 1, bush.X + 1, bush.Y + 1, Water);
                Set(bush, Grass);
                Reserve(bush, C.BlandfruitBush);
                Drop(Free(EmptySp), SewerLoot.Item(I.ChargrilledMeat));
                return true;
            case S.SecretLibrary:
            case S.SecretLaboratory:
                bool library = style == S.SecretLibrary;
                if (library)
                {
                    Inset(r, 1, Bookshelf);
                    FillEllipse(r, 2, EmptySp);
                    Line(axis.At(1, axis.Offset), axis.At((axis.Depth - 3) / 2, axis.Offset), EmptySp);
                }
                else
                {
                    var alchemy = PickCenter(r);
                    Set(alchemy, Alchemy);
                    Reserve(alchemy, C.AlchemyPot);
                    for (int i = 0; i < 2; i++)
                        Drop(Free(EmptySp), SewerLoot.Item(I.EnergyCrystal) with { Quantity = _random.IntRange(3, 5) });
                }
                count = _random.IntRange(2, 3);
                // HashMap<Class, Float> 的遍历顺序取自固定 JVM 的 RunProbe.order。
                int[] order = library ? [9, 11, 3, 6, 7, 5, 8, 2, 10, 1, 4] : [9, 1, 2, 5, 10, 11, 7, 6, 3, 4, 8];
                int[] rarity = [0, 1, 2, 3, 3, 3, 4, 4, 4, 4, 4, 6];
                var chances = order.Select(index => rarity[index]).ToArray();
                for (int i = 0; i < count; i++)
                {
                    var p = Free(EmptySp);
                    int index = SewerLoot.Choose(chances, _random);
                    chances[index] = 0;
                    string id = (library ? ItemCatalog.AllScrollIds : ItemCatalog.AllPotionIds)[order[index]];
                    if (_random.NextFloat() < .2f * _options.Trinkets.Crystals)
                        id = library ? ScrollRules.Counterpart(id) : PotionRules.Counterpart(id);
                    Drop(p, SewerLoot.Item(id) with { Identified = false });
                }
                return true;
            case S.Runestone:
                Inset(r, 1, Chasm);
                Line(axis.At(1, axis.Offset), axis.At(2, axis.Offset), EmptySp);
                Inset(r, 2, Empty);
                count = _random.NormalIntRange(2, 3);
                for (int i = 0; i < count; i++)
                    Drop(Free(Empty), Catalyst() ?? loot.Take(K.Runestone) ?? loot.Roll(K.Runestone));
                return true;
            case S.Library:
                Fill(r.InnerLeft, r.InnerTop, r.InnerRight, r.InnerTop, Bookshelf);
                Set(axis.At(1, axis.Offset), EmptySp);
                count = _random.NormalIntRange(1, 3);
                for (int i = 0; i < count; i++)
                    Drop(Free(EmptySp), i == 0
                        ? SewerLoot.Item(_random.NextInt(2) == 0 ? I.ScrollIdentify : I.ScrollRemoveCurse) with { Identified = false }
                        : Catalyst() ?? loot.Take(K.Scroll) ?? loot.Roll(K.Scroll));
                return true;
            case S.Laboratory:
                var pot = Corner();
                Set(pot, Alchemy);
                Reserve(pot, C.AlchemyPot);
                Drop(Free(EmptySp), SewerLoot.Item(I.EnergyCrystal) with { Quantity = 5 });
                count = _random.NormalIntRange(1, 2);
                for (int i = 0; i < count; i++)
                    Drop(Free(EmptySp), Catalyst() ?? loot.Take(K.Potion, I.PotionStrength) ??
                        loot.Roll(_random.NextInt(2) == 0 ? K.Potion : K.Runestone));
                // LaboratoryRoom.paint 在奖品之后、下一房间之前抽取残页的位置。
                if (_options.LaboratoryPage is int page)
                    Drop(Free(EmptySp), SewerLoot.Item(I.AlchemyPage) with { Page = page });
                return true;
            case S.Pool:
                Inset(r, 1, Water);
                Line(axis.At(1, 1), axis.At(1, axis.Span - 2), EmptySp);
                var far = axis.At(axis.Depth - 2, axis.Span / 2);
                var reward = _random.NextInt(3) == 0 ? loot.Take() : null;
                reward ??= GroundItemSpec.FromEquipment(loot.Equipment.GuardedPrize(0, _random, false), 0);
                Reserve(far, C.Chest, prize: reward);
                Set(far, Pedestal);
                _bonuses.Add(FloorBonusSpawnKind.PotionInvisibility);
                for (int i = 0; i < 3; i++)
                {
                    bool phantom = _random.NextFloat() < .02f * (1 + _options.Trinkets.Skull);
                    Reserve(Free(Water), phantom ? C.PhantomPiranha : C.Piranha);
                }
                return true;
            case S.Crypt:
            case S.Statue:
                Inset(r, 1, Empty);
                int line = axis.Depth - 2;
                var cell = axis.At(line - 1, axis.Along(PickCenter(r)));
                Set(axis.At(line, 1), Statue);
                Set(axis.At(line, axis.Span - 2), Statue);
                if (style == S.Crypt)
                    Reserve(cell, C.TombPrize, prize: GroundItemSpec.FromEquipment(loot.Equipment.CryptArmor(0, _random), 0));
                else
                {
                    Line(axis.At(line, 1), axis.At(line, axis.Span - 2), Statue);
                    bool armored = _random.NextFloat() < .1f + .05f * _options.Trinkets.Skull;
                    var sub = new JavaRandomStream(_random.NextLong());
                    Reserve(cell, C.AnimatedStatue, prize: GroundItemSpec.FromEquipment(loot.Equipment.StatueWeapon(0, sub), 0),
                        extra: armored ? GroundItemSpec.FromEquipment(loot.Equipment.Roll(K.Armor, 0, sub), 0) : null);
                }
                return true;
            case S.Armory:
                Inset(r, 1, Empty);
                Set(Corner(), Statue);
                count = _random.IntRange(2, 3);
                int[] weights = [1, 1, 1, 1];
                for (int i = 0; i < count; i++)
                {
                    var point = Free(Empty);
                    int pick = SewerLoot.Choose(weights, _random);
                    weights[pick] = 0;
                    Drop(point, pick == 0 ? SewerLoot.Item(ItemLoot.RandomBomb(_random))
                        : loot.Roll(pick switch { 1 => K.Weapon, 2 => K.Armor, _ => K.MissileWeapon }));
                }
                if (Catalyst() is { } catalyst) Drop(Free(Empty), catalyst);
                return true;
            case S.MagicalFire:
            case S.Storage:
                DungeonRoom? behind = null;
                if (style == S.MagicalFire)
                {
                    Inset(r, 1, Empty);
                    int divide = axis.Distance(PickCenter(r));
                    InitializeSubrooms(1);
                    for (int i = divide; i <= axis.Depth - 2; i++)
                        Line(axis.At(i, 1), axis.At(i, axis.Span - 2), EmptySp);
                    var a = axis.At(divide + 1, 1);
                    var b = axis.At(axis.Depth - 2, axis.Span - 2);
                    behind = r with { Left = Math.Min(a.X, b.X), Right = Math.Max(a.X, b.X),
                        Top = Math.Min(a.Y, b.Y), Bottom = Math.Max(a.Y, b.Y) };
                    _bonuses.Add(FloorBonusSpawnKind.PotionFrost);
                }
                bool honey = _random.NextInt(2) == 0;
                count = _random.IntRange(3, 4);
                for (int i = 0; i < count; i++)
                {
                    var point = Free(EmptySp, behind);
                    var item = honey && i == 0 ? SewerLoot.Item(I.Honeypot)
                        : _random.NextInt(3) != 0 ? loot.Take() : null;
                    Drop(point, item ?? loot.Roll(_random.NextInt(4) switch
                        { 0 => K.Potion, 1 => K.Scroll, 2 => K.Food, _ => K.Currency }));
                }
                return true;
            default: return false;
        }
    }
}
