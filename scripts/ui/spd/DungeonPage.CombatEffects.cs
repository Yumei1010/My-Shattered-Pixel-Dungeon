// SPD 4.0.3 (0fbf411d), Toolbar.PickedUpItem, MenuPane.pickup, GameScene.flashForDocument, Hero.damage, PixelScene.Fader. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private ColorRect? _damageFlash;
    private Sprite2D? _pickup;
    private Color _flashColor;
    private float _flashLeft, _pickupLeft;
    private Vector2 _pickupFrom;
    private Button _pickupTarget = null!;
    private float _pickupZoom;

    private void ShowDamageFlash(HeroDamageBeat beat)
    {
        float intensity = CombatVisualRules.FlashIntensity(beat);
        if (intensity == 0) return;
        // PixelScene.Fader 仅保留最新一次闪光，颜色先按 8 位红色通道截断。
        ShowScreenFlash(new Color((int)(255 * intensity) / 255f, 0, 0));
        if (beat.After.Hp <= 0) return;
        bool critical = intensity >= 1 / 6f;
        SpdUiAudio.PlaySfx(this, critical ? "health_critical.mp3" : "health_warn.mp3",
            1 / 3f + intensity * (critical ? 2 : 4));
    }

    private void ShowScreenFlash(Color color)
    {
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
        _flashColor = color;
        _flashLeft = 1;
        _damageFlash.Color = color;
        _damageFlash.Show();
    }

    private void ShowPickup(DungeonViewSnapshot before, DungeonViewSnapshot after, DungeonFeedbackEvent cue)
    {
        int cell = cue.SourceCell;
        // 只让实际从地面取走的物品回飞，开箱、地面堆叠和重复投影不得生成替身。
        var item = before.KnownItems.LastOrDefault(i => i.Cell == cell && !i.Hidden &&
            (cue.PickedUpItemId == null || cue.PickedUpItemId == i.ItemId) &&
            !after.KnownItems.Any(a => a.ItemId == i.ItemId && a.Cell == cell && a.Quantity >= i.Quantity));
        if (item == null || !before.Visible[cell]) return;
        var category = ItemCatalog.Get(item.DefinitionId).Category;
        if (category == ItemCategory.Key) _journalTab = 0;
        if (item.DefinitionId is ItemDefinitionId.Guidebook or ItemDefinitionId.GuidePage)
            _dungeonCanvas.SpawnPopup(after.Size, after.Hero.Cell, MenuWidgets.T("items.journal.guidebook.hint_status"), Colors.Lime);
        else if (item.DefinitionId is ItemDefinitionId.Gold or ItemDefinitionId.EnergyCrystal)
        {
            bool gold = item.DefinitionId == ItemDefinitionId.Gold;
            _dungeonCanvas.SpawnPopup(after.Size, after.Hero.Cell, cue.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                gold ? Colors.Yellow : Color.FromHtml("44ccff"), gold ? "gold" : "energy");
        }

        if (_pickup == null)
        {
            _pickup = new Sprite2D { Name = "PickedUpItem", TextureFilter = TextureFilterEnum.Nearest };
            AddChild(_pickup);
        }
        _pickup.Texture = SpdUiAtlas.GetItemSprite(item.SpriteRect);
        _pickup.Material = _equipmentGlow.ForPickup(item);
        _pickupZoom = _dungeonCanvas.TileZoom;
        var start = _dungeonCanvas.CellCenter(cell) - Vector2.Down * (6.4f * _pickupZoom);
        _pickupFrom = ToPage(_dungeonCanvas.GetGlobalTransform() * start);
        var target = category is ItemCategory.Document or ItemCategory.Key
            ? "MenuPane/HudJournalButton" : "Dock/DesktopToolbar/BackpackToolButton";
        _pickupTarget = _hud.GetNode<Button>(target);
        _pickup.Position = _pickupFrom;
        _pickup.Scale = Vector2.One * _pickupZoom;
        _pickupLeft = .5f;
        _pickup.Show();
    }

    private Vector2 ToPage(Vector2 point) => GetGlobalTransform().AffineInverse() * point;

    private void AdvanceCombatEffects(float dt)
    {
        if (_damageFlash is { Visible: true })
        {
            if ((_flashLeft -= dt) <= 0) _damageFlash.Hide();
            else _damageFlash.Color = new Color(_flashColor, _flashColor.A * _flashLeft);
        }
        if (_pickup is not { Visible: true }) return;
        if ((_pickupLeft -= dt) <= 0) { _pickup.Hide(); return; }
        float remaining = _pickupLeft / .5f;
        // 调整界面尺寸时背包按钮会移动，飞行中的物品仍需落在当前按钮上。
        _pickup.Position = ToPage(_pickupTarget.GetGlobalRect().GetCenter()).Lerp(_pickupFrom, remaining);
        _pickup.Scale = Vector2.One * (_pickupZoom * MathF.Sqrt(remaining));
    }
}
