// SPD 4.0.3 (0fbf411d), Enchanting, WndUpgrade, Speck and PurpleParticle. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private sealed record ScrollEffect(string Source, float Start, Texture2D? Item = null, Texture2D? Mask = null, Color Tint = default);
    private readonly List<ScrollEffect> _scrollEffects = [];
    private Texture2D? _upgradeArrow, _stoneLight;

    private void ShowScroll(HeroSnapshot hero, string id, int target, ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        if (!feedback.Any(f => f.Kind is DungeonFeedbackKind.ItemIdentified or DungeonFeedbackKind.ItemUpgraded))
            SpdUiAudio.PlaySfx(this, "read.mp3");
        switch (id)
        {
            case ScrollIdentify:
                _identificationOrigin = HeroVisualCenter + HeroAnchor + Vector2.Up * TileBaseSize;
                _identificationTime = 0;
                break;
            case ScrollUpgrade:
                _scrollEffects.Add(new(id, _animClock));
                break;
            case ScrollEnchantment:
                ShowEnchanting(hero, target, id);
                break;
        }
    }

    private void ShowEnchanting(HeroSnapshot hero, int target, string source)
    {
        var item = hero.EquippedWeapon?.ItemId == target ? hero.EquippedWeapon
            : hero.EquippedArmor?.ItemId == target ? hero.EquippedArmor
            : hero.Backpack.FirstOrDefault(i => i.ItemId == target);
        if (item == null) return;
        var sprite = SpdUiAtlas.GetItemSprite(item.SpriteRect);
        using var image = sprite.GetImage();
        if (image == null || image.IsEmpty()) return;
        // 把物品的透明轮廓单独保留，附魔颜色可覆盖深色像素。
        image.Convert(Image.Format.Rgba8);
        var rgba = image.GetData();
        for (int i = 0; i < rgba.Length; i += 4) rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
        using var mask = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, rgba);
        _scrollEffects.Add(new(source, _animClock, sprite, ImageTexture.CreateFromImage(mask), EquipmentGlow.Tint(item.Modifier?.Id ?? item.Glyph?.Id)));
    }

    private void DrawScrollEffects()
    {
        if (_scrollEffects.Count == 0) return;
        var center = MapOrigin + (HeroVisualCenter + HeroAnchor) * _tileZoom;
        foreach (var effect in _scrollEffects)
        {
            float age = _animClock - effect.Start;
            if (effect.Item is { } item && effect.Mask is { } mask)
            {
                float fade = Mathf.Clamp((age - 1.2f) / .4f, 0, 1);
                float enter = Math.Min(1, age / .2f);
                float alpha = .6f * enter * (1 - fade);
                float tint = Mathf.Clamp(age - .2f, 0, 1) * .8f;
                var size = item.GetSize() * ((enter + fade) * _tileZoom);
                var pos = center + Vector2.Up * ((HeroHeight / 2f + 8) * _tileZoom);
                var rect = new Rect2((pos - size / 2).Round(), size);
                _statusLayer.DrawTextureRect(item, rect, false, new Color(1, 1, 1, alpha * (1 - tint) / (1 - tint * alpha)));
                _statusLayer.DrawTextureRect(mask, rect, false, new Color(effect.Tint, alpha * tint));
            }
            if (effect.Source is ScrollEnchantment or Stylus) continue;
            bool upgrade = effect.Source == ScrollUpgrade;
            // WndUpgrade 确认和 ScrollOfUpgrade.upgradeItem 各发射三枚箭头。
            int count = upgrade ? 6 : 5;
            for (int i = 0; i < count; i++)
            {
                float t = age - (upgrade ? (i / 2) * .2f : i * .1f);
                if (t is <= 0 or >= 1) continue;
                float angle = effect.Start + i * 2.4f;
                var direction = Vector2.FromAngle(angle);
                var texture = upgrade ? _upgradeArrow ??= GD.Load<Texture2D>("res://resource/art/specks/up.tres")
                    : _stoneLight ??= GD.Load<Texture2D>("res://resource/art/specks/light.tres");
                float scale = upgrade ? 2 * MathF.Sqrt(Math.Min(t, 1 - t)) : Math.Min(t * 5, (1 - t) * 1.25f);
                var delta = direction * (3 + i % 4) + (upgrade ? Vector2.Up * (20 * t) : Vector2.Zero);
                _statusLayer.DrawSetTransform(center + delta * _tileZoom, upgrade ? 0 : angle + t * MathF.PI / 2,
                    Vector2.One * (scale * _tileZoom));
                _statusLayer.DrawTexture(texture, -texture.GetSize() / 2, new Color(1, 1, 1, upgrade ? 1 : scale));
            }
            _statusLayer.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }
}
