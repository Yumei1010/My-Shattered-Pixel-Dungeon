/*
 * Layout and fireball animation follow Shattered Pixel Dungeon at
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6 (TitleScene / Fireball / StyledButton).
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.panel.title_banner;

public partial class TitleBannerPanel : Control
{
    private TextureRect _glowBanner = null!;
    private float _glowPhase;

    public override void _Ready()
    {
        _glowBanner = GetNode<TextureRect>("%TitleGlowBanner");
        GetNode<AnimatedSprite2D>("RightTorch").Play();
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;

        // 复刻 TitleScene.java signs 脉冲动画（0..1.5*PI 正弦脉冲，加法混合）
        _glowPhase += dt;
        if (_glowPhase >= 1.5f * MathF.PI)
            _glowPhase = 0f;
        var glowAlpha = MathF.Max(0f, MathF.Sin(_glowPhase));
        _glowBanner.Modulate = new Color(1f, 1f, 1f, glowAlpha);
    }
}
