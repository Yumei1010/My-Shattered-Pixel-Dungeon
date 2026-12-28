// SPD 4.0.3 (0fbf411d), CharSprite, ShieldHalo, TorchHalo, Halo, BlobEmitter, MagicalFireRoom, actors/blobs. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private readonly Dictionary<(string Profile, int Cell), Node2D> _emitters = [];
    private readonly Dictionary<string, PackedScene> _fieldScenes = [];
    private readonly List<Node2D> _bursts = [];
    private readonly Dictionary<(ActorId Actor, BuffKind Kind), (Node2D Effect, MobSnapshot? Mob)> _actorFields = [];
    private GradientTexture2D? _torchHalo;
    private readonly Dictionary<int, (float Start, float Next)> _sinkRipples = [];
    private readonly float _gardenPhase = Random.Shared.NextSingle();
    private Node2D? _wellHealing;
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
        foreach (var (effect, mob) in _actorFields.Values)
            TrackActorEmitter(effect, mob, origin);
        if (_wellHealing != null) TrackActorEmitter(_wellHealing, null, origin);
        AlignHalos(origin);
        foreach (var (cell, cycle) in _sinkRipples)
            if (_animClock >= cycle.Next) _sinkRipples[cell] = SinkCycle();
    }

    private Rect2 ActorBounds(MobSnapshot? mob, Vector2 origin)
    {
        var rect = mob == null
            ? ActorRect(origin + HeroVisualCenter * _tileZoom, HeroWidth, HeroHeight)
            : MobRect(mob, MobCenter(mob), MobTexture(mob));
        return new Rect2((rect.Position - origin) / _tileZoom, rect.Size / _tileZoom);
    }

    private void TrackActorEmitter(Node2D effect, MobSnapshot? mob, Vector2 origin) =>
        effect.Call("track_emitter", ActorBounds(mob, origin));

    // 角色身上的粒子跟随角色，不随地块重建，也不显示视野外的状态。
    private void UpdateActorFields(DungeonViewSnapshot snap, bool floorChanged)
    {
        if (floorChanged)
        {
            foreach (var (effect, _) in _actorFields.Values) Retire(effect);
            _actorFields.Clear();
            foreach (var state in _appearances.Values)
            {
                if (state.Shield != null) Retire(state.Shield);
                if (state.Light != null) Retire(state.Light);
            }
            _appearances.Clear();
        }
        var expired = _actorFields.Keys.ToHashSet();
        var unseen = _appearances.Keys.ToHashSet();
        if (snap.Hero.IsAlive) Keep(snap.Hero.ActorId, snap.Hero.Cell, snap.Hero.Buffs.AsSpan(), null);
        foreach (var mob in snap.VisibleMobs)
            if (mob.Hp > 0 && !mob.IsHiddenMimic && snap.Visible[mob.Cell])
                Keep(mob.ActorId, mob.Cell, mob.Buffs.AsSpan(), mob);
        foreach (var id in unseen)
        {
            if (_appearances[id].Shield is { } shield) Retire(shield);
            if (_appearances[id].Light is { } light) Retire(light);
            _appearances.Remove(id);
        }
        foreach (var key in expired)
        {
            var (effect, mob) = _actorFields[key];
            if (mob == null ? snap.Hero.IsAlive :
                snap.VisibleMobs.Any(m => m.ActorId == key.Actor && m.Hp > 0 && !m.IsHiddenMimic && snap.Visible[m.Cell]))
            {
                effect.Call("stop_emitting");
                _bursts.Add(effect);
            }
            else Retire(effect);
            _actorFields.Remove(key);
        }

        void Keep(ActorId actor, int cell, ReadOnlySpan<BuffSnapshot> buffs, MobSnapshot? mob)
        {
            unseen.Remove(actor);
            UpdateAppearance(actor, cell, buffs, mob, snap.Hero);
            foreach (var buff in buffs)
            {
                var key = (actor, buff.Kind);
                if (!_actorFields.TryGetValue(key, out var current))
                {
                    var emission = buff.Kind switch
                    {
                        BuffKind.Burning => ("flame", "flame", .06f, true),
                        BuffKind.Chill => ("spark", "snow", .1f, false),
                        BuffKind.Healing => ("healing", "healing", .5f, false),
                        BuffKind.Levitation => ("steam", "jet", .02f, false),
                        _ => default
                    };
                    if (emission.Item1 == null) continue;
                    var (scene, profile, interval, light) = emission;
                    current.Effect = SpawnField(snap, cell, scene, profile, interval, light, actor: actor);
                    TrackActorEmitter(current.Effect, mob, MapOrigin);
                    if (buff.Kind == BuffKind.Burning) SpdUiAudio.PlaySfx(this, "burning.mp3");
                }
                expired.Remove(key);
                _actorFields[key] = (current.Effect, mob);
            }
        }
    }

    private (float Start, float Next) SinkCycle() => (_animClock, _animClock + .4f + .2f * Random.Shared.NextSingle());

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
        UpdateActorFields(snap, floorChanged);
        foreach (var (cell, field) in DungeonField.Visible(snap))
            Keep(field.Profile, cell, field.Scene ?? field.Profile, field.Interval, field.Light);
        if (floorChanged) _sinkRipples.Clear();
        // SewerLevel.Sink 在墙面下沿滴水，波纹中心正好落在下方地砖的上边缘。
        if (snap.Depth <= 5)
            for (int cell = 0; cell < snap.Size.Length; cell++)
            {
                if (!snap.Visible[cell] || snap.Terrain[cell] != TerrainType.WallDeco) continue;
                var key = ("sink", cell);
                expired.Remove(key);
                if (_emitters.ContainsKey(key)) continue;
                var sink = SpawnField(snap, cell, "spark", "sink", .1f, false);
                sink.Call("track_emitter", new Rect2(sink.Position + new Vector2(6, 11), new Vector2(4, 0)));
                _emitters[key] = sink;
                _sinkRipples[cell] = SinkCycle();
            }
        // 第五层出口的灯槽是静态装饰，火焰与光晕只在视野内出现。
        if (!snap.KnownRoomFeatures.IsDefaultOrEmpty)
        {
            foreach (var part in snap.KnownRoomFeatures)
            {
                if (part is not { Style: SewerRoomStyle.SewerBossExit, Y: 2, X: 0 or 2 } ||
                    !snap.Visible[part.Cell] || snap.Terrain[part.Cell] == TerrainType.WallDeco) continue;
                var key = ("torch", part.Cell);
                expired.Remove(key);
                if (!_emitters.ContainsKey(key)) _emitters.Add(key, SpawnTorch(snap, part.Cell));
            }
        }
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
        // SentrySprite.charge 的吸入粒子持续到离开机关区，重新进入视野时不补播声音。
        foreach (var sentry in snap.VisibleMobs)
        {
            if (!sentry.SentryCharging) continue;
            var key = ("magic_attracting", sentry.Cell);
            expired.Remove(key);
            if (!_emitters.TryGetValue(key, out var charge))
                _emitters[key] = charge = SpawnField(snap, sentry.Cell, "spark", key.Item1, .05f, true,
                    centered: true, actor: sentry.ActorId);
            charge.Position = SpriteCenter(snap, sentry.Cell) - Vector2.One * 8;
        }
        foreach (var key in expired)
        {
            var effect = _emitters[key];
            if (key.Profile == "sink") _sinkRipples.Remove(key.Cell);
            // BlobEmitter 不再往已经散开的格子里发射；在途烟雾和火星按自身寿命消退。
            // 暗影融合会立即收窄视野，原本已经发出的光柱仍在雾层下完成渐隐。
            if (key.Profile == "shaft" || snap.Visible[key.Cell] && key.Profile is not ("sink" or "torch" or "goo"))
            {
                effect.Call("stop_emitting");
                _bursts.Add(effect);
            }
            else Retire(effect);
            _emitters.Remove(key);
        }

        void Keep(string profile, int cell, string scene, float interval, bool light)
        {
            var key = (profile, cell);
            expired.Remove(key);
            if (_emitters.TryGetValue(key, out var existing))
            {
                if (profile == "sacrifice") existing.Call("set_field_interval", interval);
                return;
            }
            var effect = SpawnField(snap, cell, scene, profile, interval, light);
            // Foliage 共用一个 BlobEmitter，刚进入视野的格子沿用同一拍，粒子延迟独立随机。
            if (profile == "shaft") effect.Call("sync_emission", _animClock + _gardenPhase * interval);
            _emitters.Add(key, effect);
        }
    }

    private Node2D SpawnField(DungeonViewSnapshot snap, int cell, string scene, string profile,
        float interval, bool light, int burst = 0, bool centered = false, ActorId? actor = null, int pourCount = 0)
    {
        if (!_fieldScenes.TryGetValue(scene, out var packed))
            _fieldScenes[scene] = packed = GD.Load<PackedScene>($"res://resource/effects/scenes/{scene}.tscn");
        var effect = packed.Instantiate<Node2D>();
        effect.Name = actor is { } owner ? $"actor_{owner.Value}_{profile}" : centered ? "RageSpray" : burst > 0 && profile == "elmo" ? $"slam_{cell}" : $"{profile}_{cell}";
        effect.Position = new Vector2(cell % snap.Size.Width, cell / snap.Size.Width) * TileBaseSize;
        effect.Call("configure_field", profile, interval, light, cell + 403 * snap.Depth + (actor?.Value ?? 0), burst, centered, pourCount);
        _fieldLayer.AddChild(effect);
        return effect;
    }

    private GradientTexture2D? _shieldTexture;

    private Sprite2D SpawnShield(ActorId actor)
    {
        // ShieldHalo 对 Halo 的透明度取反。原图由 64 个间隔 2 像素、透明度 8/255 的同心圆叠成。
        if (_shieldTexture == null)
        {
            var gradient = new Gradient();
            gradient.SetColor(1, Colors.Transparent);
            for (int i = 0; i < 64; i++)
            {
                var color = new Color(187f / 255f, 170f / 255f, 204f / 255f, MathF.Pow(247f / 255f, 64 - i));
                if (i == 0) gradient.SetColor(0, color);
                else gradient.AddPoint(i / 64f, color);
            }
            _shieldTexture = new GradientTexture2D
            {
                Width = 257, Height = 257, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new(.5f, .5f), FillTo = new(1, .5f), Gradient = gradient
            };
        }
        var shield = new Sprite2D
        {
            Name = $"actor_{actor.Value}_shield", Texture = _shieldTexture,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
        _fieldLayer.AddChild(shield);
        return shield;
    }

    private void AlignHalos(Vector2 origin)
    {
        foreach (var state in _appearances.Values)
        {
            // TorchHalo 光照在半秒内展开，失效后再扩散一秒。
            if (state.Light is { } light)
            {
                float alpha = state.LightEndedAt is { } off ? 1 - (_animClock - off) :
                    MathF.Min(1, 2 * (_animClock - state.LightStartedAt));
                if (alpha <= 0 && state.LightEndedAt.HasValue)
                {
                    Retire(light);
                    state.Light = null;
                }
                else
                {
                    light.Position = ActorBounds(state.Mob, origin).GetCenter();
                    light.Scale = Vector2.One * ((state.LightEndedAt.HasValue ? 2 - alpha : alpha) * 40f / light.Texture.GetWidth());
                    light.Modulate = new Color(1, 221f / 255f, .8f, .2f * alpha);
                }
            }
            if (state.Shield is not { } shield) continue;
            float phase = state.ShieldEndedAt is { } end ? .999f - (_animClock - end) : 1f;
            if (phase <= 0)
            {
                Retire(shield);
                state.Shield = null;
                continue;
            }
            var bounds = ActorBounds(state.Mob, origin);
            shield.Position = bounds.GetCenter();
            shield.Scale = Vector2.One * ((2 - phase) * bounds.Size.Length() / 256f);
            shield.Modulate = new Color(1, 1, 1, phase < 1 ? phase : .33f);
        }
    }

    private Node2D SpawnTorch(DungeonViewSnapshot snap, int cell)
    {
        var flame = SpawnField(snap, cell, "flame", "flame", .15f, true, centered: true);
        flame.Name = $"torch_{cell}";
        flame.Call("track_emitter", new Rect2(flame.Position + new Vector2(7, 10), new Vector2(2, 0)));
        var halo = CreateTorchHalo();
        halo.Position = new(8, 9);
        halo.ShowBehindParent = true;
        halo.Modulate = new Color(1, 1, .8f, .4f);
        flame.AddChild(halo);
        return flame;
    }

    private Sprite2D SpawnLight(ActorId actor)
    {
        var halo = CreateTorchHalo();
        halo.Name = $"actor_{actor.Value}_illuminated";
        _fieldLayer.AddChild(halo);
        return halo;
    }

    private Sprite2D CreateTorchHalo()
    {
        if (_torchHalo == null)
        {
            // Halo 按 64 层同心圆叠加，火炬和神导之光使用各自的尺寸、颜色与亮度。
            var gradient = new Gradient();
            gradient.SetColor(1, new Color(1, 1, 1, 0));
            for (int i = 0; i < 64; i++)
            {
                var tint = new Color(1, 1, 1, 1 - MathF.Pow(247f / 255f, 64 - i));
                if (i == 0) gradient.SetColor(0, tint);
                else gradient.AddPoint(i / 64f, tint);
            }
            _torchHalo = new GradientTexture2D
            {
                Width = 24, Height = 24, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new(.5f, .5f), FillTo = new(1, .5f), Gradient = gradient
            };
        }
        return new Sprite2D
        {
            Texture = _torchHalo,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
        };
    }

    private void ShowGooSlam(DungeonViewSnapshot snap, int source)
    {
        foreach (int cell in GooTelegraph.Cells(snap, source, 2))
            _bursts.Add(SpawnField(snap, cell, "elmo", "elmo", .04f, true, burst: 10));
    }

    // TerrainFeaturesTilemap.growPlant 以格内 (8,12) 为原点，换种时同一格也要重新生长。
    private readonly Dictionary<int, float> _growingPlants = [];

    private Rect2 GrowingPlantRect(int cell, Rect2 tile)
    {
        if (!_growingPlants.TryGetValue(cell, out float start)) return tile;
        float scale = Math.Clamp((_animClock - start) / .2f, 0, 1);
        var pivot = new Vector2(.5f, .75f) * tile.Size;
        return new Rect2(tile.Position + pivot * (1 - scale), tile.Size * scale);
    }

    private void ShowSacrifice(DungeonViewSnapshot snap, DungeonFeedbackEvent cue, DungeonViewSnapshot? before)
    {
        int cell = cue.TargetCell;
        if (!snap.Size.ContainsCell(cell)) return;
        void Burst(int at, int count)
        {
            if (snap.Size.ContainsCell(at))
                _bursts.Add(SpawnField(snap, at, "spark", "sacrifice", .1f, true, burst: count));
        }
        if (cue.Kind == DungeonFeedbackKind.SacrificeMarked)
        {
            Burst(cell, 5);
            return;
        }
        bool reward = cue.Amount == 0;
        if (reward)
        {
            foreach (int offset in new[] { -snap.Size.Width, 0, snap.Size.Width })
                for (int dx = -1; dx <= 1; dx++) Burst(cell + offset + dx, 20);
            if (before?.FloorId == snap.FloorId) StartLanding(before, snap, cell);
        }
        else Burst(cell, 20);
        for (int i = 0; i < (reward ? 3 : 1); i++) SpdUiAudio.PlaySfx(this, "burning.mp3");
    }

    // WaterOfAwareness 在迈步刚开始时取角色中心，投物则在飞行结束后取井格中心。
    private void ShowWellFeedback(DungeonViewSnapshot snap, DungeonFeedbackEvent cue, WellKind well, DungeonViewSnapshot? before)
    {
        int cell = cue.TargetCell;
        if (!snap.Size.ContainsCell(cell)) return;
        if (well == WellKind.Awareness)
        {
            if (cue.Kind == DungeonFeedbackKind.WellUsed && before?.FloorId == snap.FloorId && cue.Amount > 0)
                for (var i = 0; i < snap.Size.Length; i++)
                    if (before.Visible[i] && before.Terrain[i] is TerrainType.SecretDoor or TerrainType.SecretTrap
                        && snap.Terrain[i] != before.Terrain[i])
                        _cellEffects.Add(new(i, CellEffectKind.Discovery));
            if (!snap.Visible[cell]) return;
            _identificationOrigin = cue.Kind == DungeonFeedbackKind.ItemIdentified
                ? CellToCenter(snap.Size, cell) : HeroVisualCenter + HeroAnchor;
            _identificationTime = 0;
            return;
        }

        switch (cue.Kind)
        {
            case DungeonFeedbackKind.HeroHealed:
                // CharSprite 的飘字锚在迈步前的位置，红十字发射器才跟随角色移动。
                var start = before?.FloorId == snap.FloorId ? before : snap;
                SpawnCombatPopup(start, cue with { TargetCell = start.Hero.Cell }, null);
                _bursts.Add(SpawnField(snap, cell, "spark", "shaft", .2f, true, pourCount: 3));
                _wellHealing = SpawnField(snap, cell, "healing", "healing", .4f, false, pourCount: 4);
                TrackActorEmitter(_wellHealing, null, MapOrigin);
                _bursts.Add(_wellHealing);
                break;
            case DungeonFeedbackKind.WellUsed when cue.Amount > 0:
                _bursts.Add(SpawnField(snap, cell, "healing", "healing", .4f, false, pourCount: 4));
                break;
            case DungeonFeedbackKind.ItemUpgraded:
                _bursts.Add(SpawnField(snap, cell, "healing", "light", .2f, false, pourCount: 3));
                break;
            case DungeonFeedbackKind.BuffCleared:
                _bursts.Add(SpawnField(snap, cell, "spark", "shadow_up", .05f, false, pourCount: 10));
                break;
        }
    }

    private void ShowPlantFeedback(DungeonViewSnapshot before, DungeonViewSnapshot after, DungeonFeedbackEvent cue)
    {
        int cell = cue.TargetCell;
        if (!after.Size.ContainsCell(cell) || !after.Visible[cell] || before.FloorId != after.FloorId) return;
        if (cue.Kind == DungeonFeedbackKind.PlantGrown)
        {
            _growingPlants[cell] = _animClock;
            return;
        }

        bool grass = cue.Kind == DungeonFeedbackKind.GrassTrampled;
        if (!grass) _growingPlants.Remove(cell);
        _bursts.Add(SpawnField(after, cell, "leaf", grass && after.Depth <= 5 ? "sewer_leaf" : "leaf", .04f, false, grass ? 4 : 6));
        StartLanding(before, after, cell);
        if (cue.EffectBuff != BuffKind.Sungrass) return;
        _bursts.Add(SpawnField(after, cell, "spark", "shaft", .2f, true, pourCount: 3));
        if (after.Hero.Cell == cell && !before.Hero.Buffs.Any(b => b.Kind == BuffKind.Sungrass) &&
            after.Hero.Buffs.FirstOrDefault(b => b.Kind == BuffKind.Sungrass) is { } healing)
            SpawnPopup(after.Size, cell, HeroEffectText.Describe(healing).Name, Colors.Lime);
    }

    private void ClearBursts(bool completedOnly = false)
    {
        if (!completedOnly) _growingPlants.Clear();
        else if (_growingPlants.Count != 0)
            foreach (var (cell, start) in _growingPlants)
                if (_animClock - start >= .2f) _growingPlants.Remove(cell);
        for (int i = _bursts.Count - 1; i >= 0; i--)
        {
            if (completedOnly && !_bursts[i].Get("completed").AsBool()) continue;
            if (_bursts[i] == _wellHealing) _wellHealing = null;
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
