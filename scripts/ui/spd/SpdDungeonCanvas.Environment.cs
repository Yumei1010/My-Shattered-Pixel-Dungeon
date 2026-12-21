// SPD 4.0.3 (0fbf411d), BlobEmitter, MagicalFireRoom, actors/blobs. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private readonly Dictionary<(string Profile, int Cell), Node2D> _emitters = [];
    private readonly Dictionary<string, PackedScene> _fieldScenes = [];
    private readonly List<Node2D> _bursts = [];
    private Node2D? _rageSpray;
    private MobSnapshot? _sprayingGoo;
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
        if (_rageSpray != null && _sprayingGoo != null)
            _rageSpray.Position = (MobCenter(_sprayingGoo) - origin) / _tileZoom - new Vector2(8, 14);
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
            ClearBursts();
            _cellEffects.Clear();
            foreach (var effect in _emitters.Values) Retire(effect);
            _emitters.Clear();
            expired.Clear();
        }
        foreach (var (cell, field) in DungeonField.Visible(snap))
            Keep(field.Profile, cell, field.Scene ?? field.Profile, field.Interval, field.Light);
        // 狂暴喷溅跟随身体，打断蓄力只清除地面预警。
        _sprayingGoo = snap.VisibleMobs.FirstOrDefault(m => m.Kind == MobKind.Goo && m.IsEnraged && snap.Visible[m.Cell]);
        if (_rageSpray != null && (floorChanged || _sprayingGoo == null))
        {
            Retire(_rageSpray);
            _rageSpray = null;
        }
        if (_sprayingGoo != null)
            _rageSpray ??= SpawnField(snap, _sprayingGoo.Cell, "elmo", "goo", .04f, false, centered: true);
        foreach (var mob in snap.VisibleMobs)
            if (mob.Kind == MobKind.Goo && mob.PumpedUp > 0)
                foreach (int cell in GooTelegraph.Cells(snap, mob.Cell, mob.PumpedUp))
                    Keep("goo", cell, "elmo", .04f, false);
        foreach (var key in expired)
        {
            Retire(_emitters[key]);
            _emitters.Remove(key);
        }

        void Keep(string profile, int cell, string scene, float interval, bool light)
        {
            var key = (profile, cell);
            expired.Remove(key);
            if (!_emitters.ContainsKey(key))
                _emitters.Add(key, SpawnField(snap, cell, scene, profile, interval, light));
        }
    }

    private Node2D SpawnField(DungeonViewSnapshot snap, int cell, string scene, string profile,
        float interval, bool light, int burst = 0, bool centered = false)
    {
        if (!_fieldScenes.TryGetValue(scene, out var packed))
            _fieldScenes[scene] = packed = GD.Load<PackedScene>($"res://resource/effects/scenes/{scene}.tscn");
        var effect = packed.Instantiate<Node2D>();
        effect.Name = centered ? "RageSpray" : burst > 0 && profile == "elmo" ? $"slam_{cell}" : $"{profile}_{cell}";
        effect.Position = new Vector2(cell % snap.Size.Width, cell / snap.Size.Width) * TileBaseSize;
        effect.Call("configure_field", profile, interval, light, cell + 403 * snap.Depth, burst, centered);
        _fieldLayer.AddChild(effect);
        return effect;
    }

    private void ShowGooSlam(DungeonViewSnapshot snap, int source)
    {
        foreach (int cell in GooTelegraph.Cells(snap, source, 2))
            _bursts.Add(SpawnField(snap, cell, "elmo", "elmo", .04f, true, burst: 10));
    }

    private void ClearBursts(bool completedOnly = false)
    {
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            if (completedOnly && !_bursts[i].Get("completed").AsBool()) continue;
            Retire(_bursts[i]);
            _bursts.RemoveAt(i);
        }
    }

    private static void Retire(Node2D effect)
    {
        effect.Hide();
        effect.QueueFree();
    }
}
