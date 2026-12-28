// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Armor.emitter, Speck.RED_LIGHT,
// MagesStaff.StaffParticle and the wand staffFx methods.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// SPDX-License-Identifier: GPL-3.0-or-later
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class ItemIconEmitter : Node2D
{
    private readonly record struct Spark(float Born, float Life, Color Tint, Vector2 Offset, Vector2 Speed,
        Vector2 Acceleration, float StartSize, float EndSize, float Angle = 0);

    private readonly List<Spark> _sparks = new(32);
    private string? _effect;
    private float _time, _next;
    private Texture2D? _light;

    // 图标会在背包换页、重新绑定和每回合刷新时复用。只在特效改变时重置发射器。
    internal static void Bind(TextureRect icon, ItemSnapshot? item)
    {
        string? effect = item switch
        {
            { Seal: not null } => BrokenSeal,
            { DefinitionId: MagesStaff } => item.WandInfo?.DefinitionId,
            _ => null
        };
        var emitter = icon.GetNodeOrNull<ItemIconEmitter>(nameof(ItemIconEmitter));
        if (emitter == null)
        {
            if (effect == null) return;
            emitter = new ItemIconEmitter { Name = nameof(ItemIconEmitter) };
            icon.AddChild(emitter);
        }
        if (emitter._effect == effect) return;
        emitter._effect = effect;
        emitter._sparks.Clear();
        emitter._time = emitter._next = 0;
        emitter.Visible = effect != null;
        emitter.SetProcess(effect != null);
        if (effect == null) return;
        if (effect == BrokenSeal) emitter._light ??= GD.Load<Texture2D>("res://resource/art/specks/light.tres");
        emitter.Material = effect is BrokenSeal or WandDisintegration or WandCorruption or WandCorrosion or WandRegrowth or WandLivingEarth
            ? null : new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        emitter.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _effect == null) return;
        _time += Math.Min(.2f, (float)delta);
        while (_sparks.Count > 0 && _time - _sparks[0].Born >= _sparks[0].Life)
            _sparks.RemoveAt(0);
        while (_next <= _time)
        {
            _sparks.Add(Emit(_effect, _next));
            _next += _effect == BrokenSeal ? .6f : .1f;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (GetParent() is not TextureRect { Texture: { } texture } icon) return;
        Vector2 size = texture.GetSize();
        var origin = ((icon.Size - size) * .5f).Floor();
        if (_effect == BrokenSeal)
        {
            var seal = origin + new Vector2(size.X / 2 + 2, size.Y / 3);
            foreach (var spark in _sparks)
            {
                float age = _time - spark.Born;
                float scale = age < .2f ? 5 * age : (1 - age) * 1.25f;
                DrawSetTransform(seal, spark.Angle + age * Mathf.Pi / 2, Vector2.One * scale);
                DrawTexture(_light!, new Vector2(-3.5f, -3.5f), new Color(.8f, 0, 0, scale));
            }
            return;
        }

        // StaffParticle 的 (12.5, 3) 是 1×1 像素的左上角，缩放围绕像素中心。
        var tip = origin + new Vector2(13, 3.5f);
        foreach (var spark in _sparks)
        {
            float age = _time - spark.Born;
            var center = tip + spark.Offset + spark.Speed * age + spark.Acceleration * (.5f * age * age);
            float side = Mathf.Lerp(spark.StartSize, spark.EndSize, age / spark.Life);
            if (_effect == WandLightning) side += Random.Shared.NextSingle();
            var extent = Vector2.One * side;
            DrawRect(new Rect2(center - extent / 2, extent), spark.Tint);
        }
    }

    private static Spark Emit(string id, float born)
    {
        static float Unit() => Random.Shared.NextSingle();
        static Vector2 Scatter(float radius) => new Vector2(Unit() * 2 - 1, Unit() * 2 - 1) * radius;
        static Color Between(string a, string b) => new Color(a).Lerp(new Color(b), Unit());
        static Vector2 Shaft(float length) => Scatter(.5f) + new Vector2(-1, 1) * (Unit() * length);
        Spark Radial(Color color, float life = 1, float radius = .5f, float speed = 2)
        {
            var direction = Vector2.FromAngle(Unit() * Mathf.Tau);
            return new(born, life, color, direction * radius, direction * speed, default, 2, 1);
        }

        return id switch
        {
            BrokenSeal => new(born, 1, default, default, default, default, 0, 0, Unit() * Mathf.Tau),
            WandBlastWave => Radial(new("66442299"), 3, 2.5f, .3f),
            WandWarding => Radial(new("8822ff4d"), 3, 2.5f, .3f),
            WandTransfusion => Radial(new("cc000099")),
            WandPrismaticLight => Radial(new(Unit(), Unit(), Unit(), .5f)),
            WandCorrosion => new(born, 1, Between("aaaaaa99", "ff880099"), Scatter(1), default, new(0, 20), 3, .5f),
            WandCorruption => new(born, 2, new("00000099"), Scatter(1), new(0, 5), default, 2, .5f),
            WandDisintegration => new(born, 1, new("22002299"), Scatter(1), default, new(10, -10), 3, .5f),
            WandFireblast => new(born, .6f, new("ee772280"), Scatter(1.5f), default, new(0, -40), 3, 0),
            WandFrost => Radial(new("88ccff99"), 2, Unit()) with { Acceleration = Vector2.Down, StartSize = 1.5f, EndSize = 0 },
            WandLightning => new(born, .6f, new("ffffff99"), Scatter(1) + new Vector2(-1, 1) * Unit(),
                Vector2.FromAngle(-Unit() * Mathf.Pi) * 6, new(0, 10), 1.5f, 0),
            WandRegrowth => new(born, 1, Between("004400", "88cc44"), Shaft(11), default, default, 1.5f, 1),
            WandLivingEarth => new(born, 2, Unit() < .1f ? Between("fff568", "80791a") : Between("805500", "332500"),
                Shaft(11), default, default, 2, 1),
            _ => Radial(new Color(1, 1, 1, .3f))
        };
    }
}
