// GPL-3.0-or-later. SPD 4.0.3 (0fbf411d), FloatingText, CharSprite.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private readonly List<DungeonFloatingText> _popups = [];
    private readonly Dictionary<string, Texture2D> _popupIcons = [];
    public int ActivePopupCount => _popups.Count;

    private void SpawnCombatPopup(DungeonViewSnapshot snapshot, DungeonFeedbackEvent cue, DungeonViewSnapshot? before)
    {
        int cell = cue.TargetCell;
        if (!snapshot.Size.ContainsCell(cell) || !snapshot.Visible[cell]) return;
        var mob = cell == snapshot.Hero.Cell ? null :
            before?.VisibleMobs.FirstOrDefault(m => m.Cell == cell)
            ?? snapshot.VisibleMobs.FirstOrDefault(m => m.Cell == cell);
        if (mob is { IsHiddenMimic: true, Variant: MobVariant.EbonyMimic }) return;
        var bottom = StatusAnchor(snapshot.Size, cell, snapshot, mob);
        if (cue.HeroDamage is { ShieldGranted: > 0 } beat)
            new DungeonFloatingText(cell, bottom, _defaultZoom, beat.ShieldGranted.ToString(), 0x00ff00ff, "shielding")
                .Push(_popups);
        DungeonFloatingText.Combat(cue, bottom, _defaultZoom, mob?.Kind, mob?.Variant ?? MobVariant.None,
            MenuWidgets.T).Push(_popups);
    }

    internal DungeonFloatingText? SpawnPopup(GridSize size, int cell, string text, Color color, string? icon = null)
    {
        if (!size.ContainsCell(cell)) return null;
        var mob = _snapshot?.VisibleMobs.FirstOrDefault(m => m.Cell == cell);
        var popup = new DungeonFloatingText(cell, StatusAnchor(size, cell, _snapshot, mob), _defaultZoom, text, color.ToRgba32(), icon);
        popup.Push(_popups);
        return popup;
    }

    // CharSprite 按目的格的精灵顶边定位。锚点保留在世界坐标，不跟随接下来的移动。
    private float StatusAnchor(GridSize size, int cell, DungeonViewSnapshot? snapshot, MobSnapshot? mob)
    {
        var center = CellToCenter(size, cell);
        if (snapshot?.Hero.Cell == cell) return center.Y + FeetOffset - HeroHeight;
        if (mob == null) return center.Y - TileBaseSize / 2f;
        return MobRect(mob, center * _tileZoom, MobTexture(mob)).Position.Y / _tileZoom;
    }

    private void DrawPopups(Vector2 origin, GridSize size)
    {
        if (_popups.Count == 0) return;
        var font = SpdTypography.Text;
        int pixels = DungeonFloatingText.FontSize * _tileZoom;
        foreach (var popup in _popups)
        {
            if (popup == BeforeContact?.OpeningPopup) continue;
            Texture2D? icon = null;
            if (popup.Icon is { } name && !_popupIcons.TryGetValue(name, out icon))
                _popupIcons[name] = icon = GD.Load<Texture2D>($"res://resource/art/text_icons/{name}.tres");

            float iconWidth = icon == null ? 0 : (icon.GetWidth() - .5f) * _tileZoom;
            float width = iconWidth + font.GetStringSize(popup.Text, fontSize: pixels).X;
            var anchor = new Vector2(CellToCenter(size, popup.Cell).X, popup.Bottom);
            var baseline = origin + anchor * _tileZoom - Vector2.Right * (width / 2);
            if (icon != null)
            {
                var top = (baseline - Vector2.Down * (popup.Height * _tileZoom)).Round();
                _statusLayer.DrawTextureRect(icon, new Rect2(top, icon.GetSize() * _tileZoom), false,
                    new Color(Colors.White, popup.Alpha));
            }
            var pos = (baseline + Vector2.Right * iconWidth).Round();
            _statusLayer.DrawStringOutline(font, pos, popup.Text, HorizontalAlignment.Left, -1,
                pixels, SpdTypography.ScreenOutline(pixels), new Color(Colors.Black, popup.Alpha));
            _statusLayer.DrawString(font, pos, popup.Text, HorizontalAlignment.Left, -1,
                pixels, new Color(new Color(popup.Rgba), popup.Alpha));
        }
    }
}
