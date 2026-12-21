// SPD 4.0.3 (0fbf411d), WndInfoCell, BlobEmitter, MagicalFireRoom.EternalFire. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

// 持续粒子和地格说明共用投影、可见性及同格覆盖顺序。描述在打开查看窗时按当前语言解析。
public sealed record DungeonField(string Profile, string DescriptionKey,
    Func<DungeonViewSnapshot, ImmutableArray<int>> Cells, float Interval = .4f, bool Light = false, string? Scene = null)
{
    private static readonly DungeonField[] Fields =
    [
        new("elmo", "levels.rooms.special.magicalfireroom$eternalfire.desc", s => s.VisibleEternalFire, .02f, true),
        new("flame", "actors.blobs.fire.desc", s => s.VisibleLiquidFire, .03f, true),
        new("toxic", "actors.blobs.toxicgas.desc", s => s.VisibleToxicGas),
        new("paralysis_gas", "actors.blobs.paralyticgas.desc", s => s.VisibleParalyticGas),
        new("corrosion_gas", "actors.blobs.corrosivegas.desc", s => s.VisibleCorrosiveGas),
        new("stench", "actors.blobs.stenchgas.desc", s => s.VisibleStenchGas, Scene: "toxic"),
        new("confusion", "actors.blobs.confusiongas.desc", s => s.VisibleConfusionGas, Light: true, Scene: "toxic"),
        new("storm", "actors.blobs.stormcloud.desc", s => s.VisibleStormCloud, Scene: "toxic"),
        new("smokescreen", "actors.blobs.smokescreen.desc", s => s.VisibleSmokeScreen, .1f, Scene: "toxic"),
        new("blizzard", "actors.blobs.blizzard.desc", s => s.VisibleBlizzard, Light: true, Scene: "toxic"),
        new("inferno", "actors.blobs.inferno.desc", s => s.VisibleInferno, Light: true, Scene: "toxic"),
        new("snow", "actors.blobs.freezing.desc", s => s.VisibleFreezing, .05f, Scene: "spark"),
        new("spark", "actors.blobs.electricity.desc", s => s.VisibleElectricity, .05f, true)
    ];

    public static IEnumerable<(int Cell, DungeonField Field)> Visible(DungeonViewSnapshot snap)
    {
        foreach (var field in Fields)
        {
            var cells = field.Cells(snap);
            if (cells.IsDefaultOrEmpty) continue;
            foreach (int cell in cells)
            {
                if (!snap.Visible[cell]) continue;
                if (field.Profile == "flame" && !snap.VisibleEternalFire.IsDefaultOrEmpty &&
                    snap.VisibleEternalFire.Contains(cell)) continue;
                yield return (cell, field);
            }
        }
    }
}
