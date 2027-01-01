// SPD 4.0.3 (0fbf411d), ItemSlot, InventoryPane, QuickSlotButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>物品格只维护当前展示和手势。由宿主校验会话、解析物品并提交操作。</summary>
public sealed partial class ItemSlotView : Button
{
    [Signal] public delegate void ItemSelectedEventHandler(int itemId);
    [Signal] public delegate void ItemHeldEventHandler(int itemId);
    [Signal] public delegate void ShortcutPressedEventHandler(bool held);
    [Signal] public delegate void GestureStartedEventHandler();
    [Signal] public delegate void GestureEndedEventHandler();

    public int? ItemId { get; private set; }
    internal ItemSnapshot? DisplayItem { get; private set; }
    private TextureRect _glyph = null!, _typeIcon = null!, _aim = null!;
    private ColorRect _background = null!;
    private Label _badge = null!, _strength = null!, _upgrade = null!;
    private CanvasItem[] _foreground = [];
    private bool _nativeButton, _shortcut, _canHold, _suppressClick, _pressing;
    private PressDelay _delay;
    private Material? _glow;

    public override void _Ready()
    {
        _background = GetNode<ColorRect>("Background");
        _glyph = GetNode<TextureRect>("Glyph");
        _typeIcon = GetNode<TextureRect>("TypeIcon");
        _badge = GetNode<Label>("Badge");
        _strength = GetNode<Label>("StrengthBadge");
        _upgrade = GetNode<Label>("UpgradeBadge");
        _aim = GetNode<TextureRect>("AimSource");
        _foreground = [_glyph, _typeIcon, _badge, _strength, _upgrade];
        SpdTypography.ApplySlotBadges(this);
        SetProcess(false);
        ButtonDown += BeginGesture;
        ButtonUp += EndGesture;
        MouseExited += CancelGesture;
        VisibilityChanged += OnVisibilityChanged;
        Pressed += () => CompleteGesture(held: false);
    }

    public override void _ExitTree() => CancelGesture();

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) CancelGesture();
    }

    internal bool CanInteract => !_nativeButton && (_shortcut || ItemId.HasValue) && !Disabled && IsVisibleInTree() && !IsQueuedForDeletion();

    private void BeginGesture()
    {
        if (!CanInteract || _pressing) return;
        _suppressClick = false;
        _pressing = true;
        _delay = new(PressDelay.HoldSeconds);
        SetProcess(_canHold);
        EmitSignal(SignalName.GestureStarted);
    }

    internal void HighlightPress(Material highlight)
    {
        if (_pressing) _glyph.Material = highlight;
    }

    private void EndGesture()
    {
        if (!_pressing) return;
        _pressing = false;
        SetProcess(false);
        _glyph.Material = _glow;
        EmitSignal(SignalName.GestureEnded);
    }

    internal void CancelGesture()
    {
        if (!_pressing) return;
        _suppressClick = true;
        EndGesture();
        // 弹窗、换页或失焦可能吞掉松手事件，复位原生按钮。
        if (ButtonPressed && !Disabled)
        {
            Disabled = true;
            Disabled = false;
        }
    }

    private void CompleteGesture(bool held)
    {
        if (_suppressClick || !CanInteract) return;
        var id = ItemId;
        if (held) CancelGesture();
        else EndGesture();
        if (!CanInteract || ItemId != id) return;
        if (_shortcut) EmitSignal(SignalName.ShortcutPressed, held);
        else if (id.HasValue) EmitSignal(held ? SignalName.ItemHeld : SignalName.ItemSelected, id.Value);
    }

    public override void _Process(double delta)
    {
        if (!_pressing || !_canHold) return;
        if (!CanInteract)
        {
            CancelGesture();
            return;
        }
        if (_delay.Advance(delta)) CompleteGesture(held: true);
    }

    internal void ShowAim(bool visible) => _aim.Visible = visible;

    // 复活保留位只使用格子外观，手势由原生按钮处理。
    internal void UseButtonFrame()
    {
        _nativeButton = true;
        _background.Hide();
    }

    internal void SetDimmed(bool dimmed)
    {
        foreach (var item in _foreground)
            item.SelfModulate = dimmed && item.Modulate.A > .3f ? new Color(1, 1, 1, .3f) : Colors.White;
    }

    internal void Render(ItemSnapshot? item, HeroSnapshot? hero = null, Material? glow = null, string? placeholder = null,
        bool water = false, bool equipped = false, bool excluded = false, bool canHold = true)
    {
        // 同一格子会换页复用。按下期间重绑后，旧松手不能作用到新物品。
        CancelGesture();
        DisplayItem = item;
        ItemId = water ? HeroIntent.WaterskinQuickSlotItemId : item?.ItemId;
        string? fallback = water ? "waterskin" : placeholder;
        _canHold = canHold;
        _background.Color = InventoryBackground(item, equipped);
        _glyph.Material = _glow = glow;
        _glyph.Texture = item != null ? SpdUiAtlas.GetItemSprite(item.SpriteRect)
            : fallback == null ? null : GD.Load<Texture2D>($"res://resource/art/items/{fallback}.tres");
        ItemIconEmitter.Bind(_glyph, item);
        _glyph.Modulate = item == null && fallback is not ("pouch" or "waterskin") ? new Color(1,1,1,.25f) : Colors.White;
        Disabled = !ItemId.HasValue || excluded;
        Modulate = excluded ? new Color(1, 1, 1, .35f) : Colors.White;
        TooltipText = "";
        string badge = item != null ? SlotBadgeText(item, hero)
            : water && hero != null ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : "";
        SetBadges(item, badge, hero?.EffectiveStrength, showStrength: true);
    }

    // 快捷栏按固定槽号响应操作，即使为空也可长按绑定。由工具栏管理输入。
    internal void ConfigureShortcut(bool first, bool last)
    {
        _shortcut = _canHold = true;
        _background.Hide();
        _badge.Position = new(first ? 2 : 0, 2);
        _typeIcon.Position += new Vector2(last ? -3 : -2, 2);
        _upgrade.Position -= new Vector2(last ? 3 : 2, 2);
    }

    internal void RenderShortcut(QuickSlotSnapshot? slot, ItemSnapshot? bound, HeroSnapshot hero, Material? glow)
    {
        CancelGesture();
        _glyph.Visible = slot != null;
        _glyph.Material = _glow = glow;
        _glyph.Texture = slot == null ? null : SpdUiAtlas.GetItemSprite(slot.SpriteRect);
        ItemIconEmitter.Bind(_glyph, bound);
        string badge = bound != null ? SlotBadgeText(bound, hero) : slot?.Kind == QuickSlotBindingKind.Waterskin
            ? $"{hero.DewCharges}/{hero.MaxDewCharges}" : slot?.BadgeText ?? "";
        SetBadges(bound, badge);
        // 快捷槽按持有状态显示，空水袋或充能耗尽的装备仍然亮起。
        bool owned = slot?.Kind == QuickSlotBindingKind.Waterskin ? !hero.WaterskinLost : bound is { Quantity: > 0 };
        bool placeholder = slot?.Kind == QuickSlotBindingKind.Placeholder;
        _glyph.Modulate = placeholder ? new Color(.42f, .42f, .46f, .58f)
            : owned ? Colors.White : new Color(.45f, .45f, .45f, .72f);
        _badge.AddThemeColorOverride("font_color", !placeholder && owned ? Colors.White : SpdUiAtlas.DimGrey);
    }

    // SPD 4.0.3 (0fbf411d), InventorySlot.item。普通和装备底色取自 4.0.4 实际合成结果，
    // RGB 偏移按原版背景 0x99 的不透明度换算，避免改变物品图标和角标的颜色。
    internal static Color InventoryBackground(ItemSnapshot? item, bool equipped)
    {
        if (item?.Category == ItemCategory.Bag) return Colors.Transparent;
        var color = equipped ? new Color(0x6c6e67ff) : new Color(0x474a41ff);
        if (item == null) return color;
        const float opacity = .6f;
        if (item.Cursed)
            return color + new Color(.3f, -.15f, -.15f, 0) * opacity;

        bool gear = item.Equippable || item.Category is ItemCategory.Wand or ItemCategory.MissileWeapon or ItemCategory.SpiritBow;
        if (item.TypeIdentified && (!gear || item.FullyIdentified && item.CursedKnown)) return color;
        if (gear && item.CursedKnown) return color + new Color(-.1f, 0, .3f, 0) * opacity;
        return equipped ? color + new Color(.35f, 0, .35f, 0) * opacity : new Color(0x7c4a77ff);
    }

    private static string SlotBadgeText(ItemSnapshot item, HeroSnapshot? hero) =>
        item.Category == ItemCategory.Weapon && !item.IsWand && hero is { WeaponChargeCap: > 0 }
            && hero.EquippedWeapon?.ItemId == item.ItemId ? $"{hero.WeaponCharges}/{hero.WeaponChargeCap}"
        : item.ClassArmor is { } armor ? $"{(int)armor.Charge}%"
        : item.Category == ItemCategory.Artifact ? ArtifactBadge(item)
        : item.IsWand ? WandAndRingRules.WandStatus(item.Identified, item.CurChargeKnown, item.CurCharges, item.MaxCharges)
        : item.Quantity > 1 || item.Category == ItemCategory.MissileWeapon ? item.Quantity.ToString() : "";

    private static string ArtifactBadge(ItemSnapshot item)
    {
        if (item.Cursed || !item.Identified) return "";
        if (item.Artifact?.Warning == true) return "!";
        if (item.DefinitionId == ItemDefinitionId.AlchemistsToolkit && item.Artifact is { Timer: > 0 } state)
            return $"{Math.Max(0, 100 - (int)state.Timer)}%";
        return item.MaxCharges switch
        {
            100 => $"{item.CurCharges}%",
            > 0 when item.DefinitionId != ItemDefinitionId.EtherealChains => $"{item.CurCharges}/{item.MaxCharges}",
            _ => item.CurCharges > 0 ? item.CurCharges.ToString() : ""
        };
    }

    private void SetBadges(ItemSnapshot? item, string text, int? strength = null, bool showStrength = false)
    {
        // ItemSlot 只在已知种类时显示药剂、卷轴和戒指的小图标。换页清空旧图标。
        string? category = item?.Category switch
        {
            ItemCategory.Scroll => "scrolls",
            ItemCategory.Potion => "potions",
            ItemCategory.Ring => "rings",
            _ => null
        };
        var status = _badge;
        _typeIcon.Texture = category != null && item is { TypeIdentified: true } &&
            MenuLibrary.TypeIcon(category, item.DefinitionId) is { } name
            ? MenuWidgets.ArtTexture("item_icons/" + name) : null;
        status.Text = text;
        status.Modulate = item is { LastThrow: true } ? new Color("ff8800") : Colors.White;
        float width = SpdTypography.BitmapWidth(status);
        float available = Math.Max(1, CustomMinimumSize.X - status.Position.X - 1);
        status.Scale = width > available ? new Vector2(Math.Min(.8f, available / width), 1) : Vector2.One;
        if (showStrength)
        {
            var extra = _strength;
            extra.Text = item is not { StrReq: > 0 } ? "" : item.Identified ? $":{item.StrReq}" : $"{item.StrReq}?";
            extra.Modulate = item is { Identified: false } ? new Color("ff8800")
                : item?.StrReq > strength ? new Color("ff4444")
                : item is { Bonuses.Mastered: true } ? new Color("ffff44") : Colors.White;
            extra.Visible = width * status.Scale.X + SpdTypography.BitmapWidth(extra) <= Size.X;
        }
        else _strength.Text = "";
        var upgrade = _upgrade;
        int level = item is { Identified: true } or { Category: ItemCategory.Trinket } ? item.Level : 0;
        if (item?.Category == ItemCategory.Artifact && level != 0) level = ArtifactRules.DisplayLevel(item.DefinitionId, level);
        upgrade.Text = level == 0 ? "" : level.ToString("+0;-0");
        upgrade.Modulate = level <= 0 ? new Color("ff4444") :
            item is { Bonuses.CurseInfused: true } ? new Color("8800ff") : new Color("44ff44");
    }
}
