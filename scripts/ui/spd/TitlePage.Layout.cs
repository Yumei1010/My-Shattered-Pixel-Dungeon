/*
 * Layout and fireball animation follow Shattered Pixel Dungeon at
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6 (TitleScene / Fireball / StyledButton).
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * GNU General Public License v3.0 or later (GPL-3.0-or-later).
 */
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class TitlePage
{
    private Window _titleWindow = null!;
    private Vector2I _previousContentSize;

    public override void _EnterTree()
    {
        // 按实际窗口布局，离开后恢复其他页面的视口约定。
        _titleWindow = GetWindow();
        _previousContentSize = _titleWindow.ContentScaleSize;
        if (!SpdUiAudio.IsHeadless)
            _titleWindow.ContentScaleSize = Vector2I.Zero;
    }

    private void RestoreTitleViewport()
    {
        Resized -= LayoutTitleUi;
        if (IsInstanceValid(_titleWindow))
            _titleWindow.ContentScaleSize = _previousContentSize;
    }

    private void LayoutTitleUi()
    {
        if (Size.X <= 0 || Size.Y <= 0)
            return;
        var zoom = MenuWidgets.Zoom(Size);
        SpdTypography.SetTextZoom(zoom);
        _uiLayer.Scale = Vector2.One * zoom;
        _uiLayer.Size = Size / zoom;
        _uiLayer.Position = Vector2.Zero;
    }
}
