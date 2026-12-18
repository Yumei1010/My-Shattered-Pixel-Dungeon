using System.Text.Json.Nodes;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class GasTests : EquipmentCommandFixture
{
    private int OpenTarget()
    {
        var size = Floor.Size;
        var pos = size.CellToPoint(Hero.Cell);
        Hero.Cell = size.PointToCell(Math.Clamp(pos.X, 3, size.Width - 6), Math.Clamp(pos.Y, 3, size.Height - 4));
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -2; dx <= 4; dx++)
        {
            var cell = Hero.Cell + dy * size.Width + dx;
            if (cell != Floor.EntranceCell && cell != Floor.ExitCell)
                Floor.SetTerrain(cell, TerrainType.Empty);
        }
        return Hero.Cell + 1;
    }

    [Theory]
    [InlineData(PotionToxicGas, true)]
    [InlineData(PotionParalyticGas, true)]
    [InlineData(PotionLevitation, true)]
    [InlineData(PotionToxicGas, false)]
    [InlineData(PotionParalyticGas, false)]
    [InlineData(PotionLevitation, false)]
    public async Task P303_OnlyVisibleShatterRevealsTypeAndSpreadResumes(string id, bool visible)
    {
        int cell = OpenTarget();
        var fov = new bool[Floor.Size.Length];
        fov[Hero.Cell] = true;
        fov[cell] = visible;
        Floor.Visibility.ApplyCurrentFov(fov);
        var stack = ItemInstance.Create(Dungeon.AllocateItemId(Run), id, 2, 0, false, false);
        Assert.True(Bag.TryCollect(stack));
        Assert.False(Bag.IsTypeIdentified(id));
        await Act(HeroIntent.Throw(stack.ItemId, cell));
        Assert.Equal(visible, Bag.IsTypeIdentified(id));
        Assert.Equal(1, stack.Quantity);
        Assert.Equal(visible, stack.Identified);
        var snapshot = Dungeon.BuildViewSnapshot();
        var projection = id switch
        {
            PotionToxicGas => snapshot.VisibleToxicGas,
            PotionParalyticGas => snapshot.VisibleParalyticGas,
            _ => snapshot.VisibleConfusionGas
        };
        Dictionary<int, int> Field() => id switch
        {
            PotionToxicGas => Floor.ToxicGas,
            PotionParalyticGas => Floor.ParalyticGas,
            _ => Floor.ConfusionGas
        };
        Assert.Equal(5, Field().Count);
        Assert.Equal(199, Field()[cell]);
        Assert.Equal(Field().Keys.Where(Floor.Visibility.IsVisible).Order(), projection);
        Assert.Equal(100, Hero.Hp);
        Assert.Empty(Hero.Buffs);
        var before = Field().OrderBy(kv => kv.Key).ToArray();
        await Resume();
        Assert.Equal(before, Field().OrderBy(kv => kv.Key));
        Assert.Equal(visible, Bag.IsTypeIdentified(id));
        await Act(HeroIntent.Wait());
        Assert.True(Field().Count > 5);
        if (id == PotionToxicGas)
        {
            Assert.Equal(99, Hero.Hp);
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Poison));
            await Act(HeroIntent.Throw(Give(PotionPurity).ItemId, cell));
            Assert.Empty(Field());
            Assert.Equal(99, Hero.Hp);
            Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.BlobImmunity));
        }
        else
        {
            var kind = id == PotionParalyticGas ? BuffKind.Paralysis : BuffKind.Vertigo;
            Assert.Equal(id == PotionParalyticGas ? 9 : 1, BuffRules.GetBuff(Hero.Buffs, kind)!.Remaining);
            await Resume();
            Assert.True(BuffRules.HasBuff(Hero.Buffs, kind));
        }
    }

    [Fact]
    public async Task P303_SteppingOutBeforeGasSpreadsAvoidsDamageUntilNextTick()
    {
        int target = OpenTarget();
        await Act(HeroIntent.Throw(Give(PotionToxicGas).ItemId, target));
        Assert.Contains(Hero.Cell, Floor.ToxicGas.Keys);
        int safe = Hero.Cell - 1;
        Assert.DoesNotContain(safe, Floor.ToxicGas.Keys);
        await Resume();
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(safe, Hero.Cell);
        Assert.Equal(100, Hero.Hp);
        Assert.Contains(safe, Floor.ToxicGas.Keys);
        await Act(HeroIntent.Wait());
        Assert.Equal(99, Hero.Hp);
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Poison));
    }

    [Fact]
    public async Task P303_PurityRespectsDoorsAndCannotCureBlindness()
    {
        var cell = OpenTarget();
        int w = Floor.Size.Width;
        for (int y = -2; y <= 2; y++) Floor.SetTerrain(cell + 1 + y * w, TerrainType.Wall);
        Floor.SetTerrain(cell + 1, TerrainType.Door);
        foreach (var field in new[] { Floor.ToxicGas, Floor.ParalyticGas, Floor.ConfusionGas })
        {
            field[Hero.Cell] = 12;
            field[cell + 2] = 100;
        }
        await Act(HeroIntent.Throw(Give(Dreamfruit).ItemId, cell));
        Assert.False(Bag.IsTypeIdentified(PotionPurity));
        foreach (var field in new[] { Floor.ToxicGas, Floor.ParalyticGas, Floor.ConfusionGas })
        {
            Assert.False(field.ContainsKey(Hero.Cell));
            Assert.False(field.ContainsKey(cell + 1));
            Assert.True(field.ContainsKey(cell + 2));
        }
        Assert.Empty(Hero.Buffs);
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Blindness, 10);
        Floor.ToxicGas[Hero.Cell] = Floor.ParalyticGas[Hero.Cell] = Floor.ConfusionGas[Hero.Cell] = 1000;
        await Act(HeroIntent.UseItem(Give(PotionPurity).ItemId));
        Assert.Equal(100, Hero.Hp);
        Assert.True(Bag.IsTypeIdentified(PotionPurity));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.Blindness));
        Assert.True(BuffRules.HasBuff(Hero.Buffs, BuffKind.BlobImmunity));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Vertigo));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Paralysis));
        Assert.True(Floor.ToxicGas.ContainsKey(Hero.Cell));
        await Act(HeroIntent.UseItem(Give(PotionHealing).ItemId));
        Assert.False(BuffRules.HasBuff(Hero.Buffs, BuffKind.Blindness));
    }

    [Fact]
    public async Task P303_BlockedVertigoSpendsTimeAndDoesNotAttack()
    {
        int target = OpenTarget();
        var mob = Target();
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            var cell = Hero.Cell + x + y * Floor.Size.Width;
            if (cell != Hero.Cell && cell != target && cell != Hero.Cell - 1)
                Floor.SetTerrain(cell, TerrainType.Wall);
        }
        BuffRules.ApplyDurationBuff(Hero.Buffs, BuffKind.Vertigo, 2);
        var from = Hero.Cell;
        var start = Time;
        await Act(HeroIntent.Step(-1, 0));
        Assert.Equal(start + 1, Time);
        Assert.Equal(100, mob.Hp);
        Assert.Equal(from, Hero.Cell);
    }

    [Theory]
    [InlineData("confusionGas")]
    [InlineData("paralyticGas")]
    [InlineData("toxicGas")]
    public async Task P303_BadGasCellOrVolumeRejectedAndMissingFieldsAccepted(string name)
    {
        await Resume();
        var doc = JsonNode.Parse(await File.ReadAllTextAsync(new AtomicFileRunSaveStore(_dir)
            .GetPrimaryPath(SaveFormatConstants.DefaultSlotId)))!;
        var floor = doc["dungeon"]!["floors"]![0]!;
        Assert.Null(floor[name]);
        Assert.True(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        foreach (var (cell, amount) in new[] { (-1, 1), (0, 1), (Floor.Size.Length, 1), (Hero.Cell, 0), (Hero.Cell, -1) })
        {
            floor[name] = new JsonObject { [cell.ToString()] = amount };
            Assert.False(RunSaveCodec.DeserializeAndValidate(doc.ToJsonString()).Success);
        }
    }
}
