// SPD 4.0.3 (0fbf411d), BlobEmitter, MagicalFireRoom, actors/blobs. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private readonly Dictionary<(string Profile, int Cell), Node2D> _emitters = [];
    private readonly Dictionary<string, PackedScene> _fieldScenes = [];
    private Node2D _fieldLayer = null!;
    private Sprite2D _fog = null!;
    private DungeonFog _fogLayout = null!;
    private bool _brightFog;
    private Texture2D _occlusionTexture = null!;
    private Texture2D _gridTexture = null!;
    private int[] _occlusion = [];
    private Texture2D _blockTexture = null!;
    private readonly List<(int Cell, int Tile)> _blockers = [];

    private void CreateEnvironmentLayers()
    {
        _blockTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "wall_blocking.png");
        _occlusionTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "occlusion_shadows.png");
        _gridTexture = GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "visual_grid.png");
        _fieldLayer = new Node2D { Name = "EnvironmentFields" };
        _fog = new Sprite2D { Name = "FogOfWar", Centered = false, TextureFilter = TextureFilterEnum.Linear,
            TextureRepeat = TextureRepeatEnum.Disabled };
        AddChild(_fieldLayer);
        AddChild(_fog);
    }

    private void RefreshFog(DungeonViewSnapshot snap)
    {
        _brightFog = MenuDisplay.Brightness > 0;
        int width = 2 * snap.Size.Width, height = 2 * snap.Size.Height;
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8,
            _fogLayout.Rasterize(_brightFog));
        if (_fog.Texture is ImageTexture old && old.GetWidth() == width && old.GetHeight() == height)
            old.Update(image);
        else
            _fog.Texture = ImageTexture.CreateFromImage(image);
    }

    private void AlignEnvironment(Vector2 origin)
    {
        if (_brightFog != (MenuDisplay.Brightness > 0)) RefreshFog(_snapshot!);
        _fieldLayer.Position = _fog.Position = origin;
        _fieldLayer.Scale = Vector2.One * _tileZoom;
        _fog.Scale = _fieldLayer.Scale * (TileBaseSize / 2);
    }

    private void UpdateEnvironment(DungeonViewSnapshot snap, bool floorChanged)
    {
        _fogLayout = new DungeonFog(snap);
        RefreshFog(snap);
        if (_occlusion.Length != snap.Size.Length) _occlusion = new int[snap.Size.Length];
        _blockers.Clear();
        for (int cell = 0; cell < snap.Size.Length; cell++)
        {
            _occlusion[cell] = _fogLayout.Occlusion(cell);
            int tile = _fogLayout.WallBlock(cell);
            if (tile >= 0) _blockers.Add((cell, tile));
        }
        // 只按投影增删，移动镜头和原地等待都不应重置同格粒子年龄。
        var expired = _emitters.Keys.ToHashSet();
        if (floorChanged)
        {
            foreach (var effect in _emitters.Values) Retire(effect);
            _emitters.Clear();
            expired.Clear();
        }
        Add(snap.VisibleEternalFire, "elmo", .02f, true);
        Add(snap.VisibleLiquidFire, "flame", .03f, true);
        Add(snap.VisibleToxicGas, "toxic");
        Add(snap.VisibleParalyticGas, "paralysis_gas");
        Add(snap.VisibleCorrosiveGas, "corrosion_gas");
        Add(snap.VisibleStenchGas, "stench", scene: "toxic");
        Add(snap.VisibleConfusionGas, "confusion", .4f, true, "toxic");
        Add(snap.VisibleStormCloud, "storm", scene: "toxic");
        Add(snap.VisibleSmokeScreen, "smokescreen", .1f, false, "toxic");
        Add(snap.VisibleBlizzard, "blizzard", .4f, true, "toxic");
        Add(snap.VisibleInferno, "inferno", .4f, true, "toxic");
        Add(snap.VisibleFreezing, "snow", .05f, false, "spark");
        Add(snap.VisibleElectricity, "spark", .05f, true);
        foreach (var key in expired)
        {
            Retire(_emitters[key]);
            _emitters.Remove(key);
        }

        static void Retire(Node2D effect)
        {
            effect.Hide();
            effect.QueueFree();
        }

        void Add(ImmutableArray<int> cells, string profile, float interval = .4f, bool light = false, string? scene = null)
        {
            if (cells.IsDefaultOrEmpty) return;
            scene ??= profile;
            foreach (int cell in cells)
            {
                if (!snap.Visible[cell]) continue;
                if (profile == "flame" && !snap.VisibleEternalFire.IsDefaultOrEmpty &&
                    snap.VisibleEternalFire.Contains(cell)) continue;
                if (expired.Remove((profile, cell))) continue;
                if (!_fieldScenes.TryGetValue(scene, out var packed))
                    _fieldScenes[scene] = packed = GD.Load<PackedScene>($"res://resource/effects/scenes/{scene}.tscn");
                var effect = packed.Instantiate<Node2D>();
                effect.Name = $"{profile}_{cell}";
                effect.Position = new Vector2(cell % snap.Size.Width, cell / snap.Size.Width) * TileBaseSize;
                effect.Call("configure_field", profile, interval, light, cell + 403 * snap.Depth);
                _fieldLayer.AddChild(effect);
                _emitters.Add((profile, cell), effect);
            }
        }
    }
}
