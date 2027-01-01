// SPD 4.0.3 (0fbf411d), GameScene, BossHealthBar, BloodParticle. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class BossBarView : TextureRect
{
    [Signal] public delegate void InfoRequestedEventHandler();
    private TextureRect _bossHpFill = null!;
    private AnimatedSprite2D _bossFace = null!;
    private Node2D _bossBlood = null!;
    private Button _bossInfo = null!;
    private Label _bossHpLabel = null!;
    private readonly List<TextureRect> _bossBuffs = [];

    internal void Bind()
    {
        Hide();
        _bossHpFill = GetNode<TextureRect>("BossHpFill");
        _bossHpLabel = GetNode<Label>("BossHpLabel");
        SpdTypography.ApplyBitmap(_bossHpLabel);
        _bossFace = GetNode<AnimatedSprite2D>("BossPortrait");
        _bossFace.SpriteFrames = new ActorArt(MobKind.Goo, MobVariant.None, 0, null).Load();
        _bossBlood = GetNode<Node2D>("BossBleeding");
        _bossBlood.Call("configure_field", "blood", .3f, false, 403);
        _bossInfo = GetNode<Button>("BossInfo");
        _bossInfo.Pressed += () => EmitSignal(SignalName.InfoRequested);
    }

    internal void Refresh(DungeonViewSnapshot snap)
    {
        var boss = snap.ActiveBoss;
        bool bleeding = boss is { IsEnraged: true };
        if (_bossBlood.Get("playing").AsBool() != bleeding)
            _bossBlood.Call(bleeding ? "play" : "stop");
        Visible = boss != null;
        if (boss == null) { _bossFace.Stop(); return; }
        if (!_bossFace.IsPlaying()) _bossFace.Play("idle");
        // 大血条头像向 0xcc0000 混合 30%，黑色轮廓也要着色。
        if (bleeding) _bossFace.Material ??= GD.Load<ShaderMaterial>("res://resource/materials/boss_bleeding.tres");
        else _bossFace.Material = null;
        _bossHpLabel.Text = $"{boss.Hp}/{boss.MaxHp}";
        _bossHpFill.Size = new Vector2(96f * Math.Clamp(boss.Hp / (float)Math.Max(1, boss.MaxHp), 0, 1), 9);
        _bossInfo.TooltipText = boss.NameZh;
        var mob = snap.VisibleMobs.FirstOrDefault(m => m.ActorId == boss.ActorId);
        var buffs = mob?.Buffs ?? [];
        int count = 0;
        foreach (var buff in buffs.AsSpan())
        {
            if (BuffIcon.For(buff) is not { } glyph) continue;
            if (count == _bossBuffs.Count)
                _bossBuffs.Add(MenuWidgets.Put(this, UiScenes.Create<TextureRect>("component/common/sprite"),
                    31 + 17 * (count % 6), 14 + 17 * (count / 6), 16, 16));
            var icon = _bossBuffs[count++];
            icon.Texture = glyph.Texture;
            icon.Modulate = glyph.Tint;
            icon.Show();
            if (count == 12) break;
        }
        for (int i = count; i < _bossBuffs.Count; i++) _bossBuffs[i].Hide();
    }
}
