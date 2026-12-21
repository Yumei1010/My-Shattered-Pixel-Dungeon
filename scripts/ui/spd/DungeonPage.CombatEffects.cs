// SPD 4.0.3 (0fbf411d), Toolbar.PickedUpItem, Hero.damage, PixelScene.Fader. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private ColorRect? _damageFlash;
    private Sprite2D? _pickup;
    private float _flashStrength, _flashLeft, _pickupLeft;
    private Vector2 _pickupFrom, _pickupTo;
    private float _pickupZoom;

    private void ShowDamageFlash(HeroSnapshot oldHero, HeroSnapshot hero)
    {
        static float Health(HeroSnapshot h) => (float)h.Hp + (h.Warrior?.Shield ?? 0) + (h.Warrior?.Barrier ?? 0);
        float intensity = CombatVisualRules.FlashIntensity(Health(oldHero), Health(hero), hero.MaxHp);
        if (intensity == 0) return;
        if (_damageFlash == null)
        {
            _damageFlash = new ColorRect
            {
                Name = "DamageFlash", MouseFilter = MouseFilterEnum.Ignore,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
            };
            AddChild(_damageFlash);
            _damageFlash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        _flashStrength = intensity;
        _flashLeft = 1;
        _damageFlash.Color = new Color(intensity, 0, 0);
        _damageFlash.Show();
        if (!hero.IsAlive) return;
        bool critical = intensity >= 1 / 6f;
        SpdUiAudio.PlaySfx(this, critical ? "health_critical.mp3" : "health_warn.mp3",
            1 / 3f + intensity * (critical ? 2 : 4));
    }

    private void ShowPickup(DungeonViewSnapshot before, DungeonViewSnapshot after, int cell)
    {
        // 只让实际从地面取走的物品回飞，开箱、地面堆叠和重复投影不得生成替身。
        var item = before.KnownItems.LastOrDefault(i => i.Cell == cell && !i.Hidden &&
            !after.KnownItems.Any(a => a.ItemId == i.ItemId && a.Cell == cell && a.Quantity >= i.Quantity));
        if (item == null || !before.Visible[cell]) return;
        if (_pickup == null)
        {
            _pickup = new Sprite2D { Name = "PickedUpItem", TextureFilter = TextureFilterEnum.Nearest };
            AddChild(_pickup);
        }
        _pickup.Texture = SpdUiAtlas.GetItemSprite(item.SpriteRect);
        _pickupZoom = _dungeonCanvas.TileZoom;
        _pickupFrom = _dungeonCanvas.CellCenter(cell) - Vector2.Down * (6.4f * _pickupZoom);
        _pickupTo = GetGlobalTransform().AffineInverse() *
            _hud.GetNode<Button>("Dock/DesktopToolbar/BackpackToolButton").GetGlobalRect().GetCenter();
        _pickup.Position = _pickupFrom;
        _pickup.Scale = Vector2.One * _pickupZoom;
        _pickupLeft = .5f;
        _pickup.Show();
    }

    private void AdvanceCombatEffects(float dt)
    {
        if (_damageFlash is { Visible: true })
        {
            if ((_flashLeft -= dt) <= 0) _damageFlash.Hide();
            else _damageFlash.Color = new Color(_flashStrength, 0, 0, _flashLeft);
        }
        if (_pickup is not { Visible: true }) return;
        if ((_pickupLeft -= dt) <= 0) { _pickup.Hide(); return; }
        float remaining = _pickupLeft / .5f;
        _pickup.Position = _pickupTo.Lerp(_pickupFrom, remaining);
        _pickup.Scale = Vector2.One * (_pickupZoom * MathF.Sqrt(remaining));
    }
}
