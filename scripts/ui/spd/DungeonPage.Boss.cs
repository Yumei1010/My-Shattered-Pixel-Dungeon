// SPD 4.0.3 (0fbf411d), GameScene, BossHealthBar, BloodParticle. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private TextureRect _bossBarPanel = null!, _bossHpFill = null!;
    private AnimatedSprite2D _bossFace = null!;
    private Node2D _bossBlood = null!;
    private Button _bossInfo = null!;
    private Label _bossHpLabel = null!;
    private readonly List<TextureRect> _bossBuffs = [];

    private void BuildBossHealthBar()
    {
        _bossBarPanel = UiScenes.Create<TextureRect>("panel/dungeon/boss_bar");
        _bossBarPanel.Hide();
        _bossHpFill = _bossBarPanel.GetNode<TextureRect>("BossHpFill");
        _bossHpLabel = _bossBarPanel.GetNode<Label>("BossHpLabel");
        SpdTypography.ApplyBitmap(_bossHpLabel);
        _bossFace = _bossBarPanel.GetNode<AnimatedSprite2D>("BossPortrait");
        _bossFace.SpriteFrames = new ActorArt(MobKind.Goo, MobVariant.None, 0, null).Load();
        _bossBlood = _bossBarPanel.GetNode<Node2D>("BossBleeding");
        _bossBlood.Call("configure_field", "blood", .3f, false, 403);
        _bossInfo = _bossBarPanel.GetNode<Button>("BossInfo");
        AddChild(_bossBarPanel);
        _bossInfo.Pressed += () =>
        {
            if (!CanAcceptMapInput() || _latestSnapshot is not { ActiveBoss: { } boss } snap) return;
            var mob = snap.VisibleMobs.FirstOrDefault(m => m.ActorId == boss.ActorId);
            if (mob == null || !snap.Visible[mob.Cell]) return;
            InterruptInput();
            ShowCellInfo(snap, mob.Cell);
        };
    }

    private void LayoutBossBar()
    {
        _bossBarPanel.Scale = _hud.Scale;
        _bossBarPanel.Position = new Vector2((Size.X - 128 * _hud.Scale.X) / 2, 7 * _hud.Scale.Y).Round();
        _aimBannerPanel.Scale = _hud.Scale / 2;
        _aimBannerPanel.Position = new Vector2((Size.X - _aimBannerPanel.Size.X * _aimBannerPanel.Scale.X) / 2,
            (_bossBarPanel.Visible ? 38 : 23) * _hud.Scale.Y).Round();
    }

    private void RefreshBossBar(DungeonViewSnapshot snap)
    {
        var boss = snap.ActiveBoss;
        bool bleeding = boss is { IsEnraged: true };
        if (_bossBlood.Get("playing").AsBool() != bleeding)
            _bossBlood.Call(bleeding ? "play" : "stop");
        _bossBarPanel.Visible = boss != null;
        LayoutBossBar();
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
                _bossBuffs.Add(MenuWidgets.Put(_bossBarPanel, UiScenes.Create<TextureRect>("component/common/sprite"),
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
