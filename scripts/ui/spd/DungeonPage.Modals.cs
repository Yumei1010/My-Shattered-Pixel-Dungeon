using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// DungeonPage 弹窗分部：英雄状态、冒险日志（含 36 项单局识别图鉴）、背包与双戒指/快捷槽绑定、卷轴目标选择器与快捷槽绑定器。
/// 纯视图呈现与 CQRS 意图转发，不直接读写业务 Model。
/// </summary>
public partial class DungeonPage
{
    private void OpenScrollTargetPicker(ItemSnapshot scroll) =>
        OpenScrollChoice(scroll.ItemId, scroll.DefinitionId);

    private void OpenQuickSlotPickerForItem(int itemId, string displayNameZh)
    {
        if (_latestSnapshot?.Hero is not { } hero)
            return;

        SpdUiAudio.PlayClick(this);
        var modal = SpdChromeWindow.Create($"为 {displayNameZh} 选择快捷槽", SpdIconType.BackpackSmall, width: 460f, maxHeight: 400f);
        modal.Body.AddChild(SpdUiAtlas.CreatePixelLabel("选择目标快捷槽（快捷键 1–7，0 回合消耗）：", 14, SpdUiAtlas.MutedGrey));

        for (var i = 0; i < HeroQuickSlotsState.SlotCount; i++)
        {
            var slotIdx = i;
            var current = !hero.QuickSlots.IsDefaultOrEmpty && slotIdx < hero.QuickSlots.Length
                ? hero.QuickSlots[slotIdx]
                : null;
            var occ = current is { Kind: not QuickSlotBindingKind.Empty } ? current.DisplayNameZh : "空";
            var btn = SpdUiAtlas.CreateStyledButton(
                $"快捷槽 {slotIdx + 1}  —  当前：{occ}",
                null,
                SpdChromeType.GreyButtonTr,
                current is { Kind: QuickSlotBindingKind.Empty } ? SpdUiAtlas.TitleGold : SpdUiAtlas.BodyWhite,
                fontSize: 15,
                chromeScale: 2);
            btn.Name = $"PickQuickSlot_{slotIdx + 1}";
            btn.CustomMinimumSize = new Vector2(0f, 38f);
            btn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                modal.Close();
                DispatchHeroIntent(HeroIntent.BindQuickSlot(slotIdx, itemId));
            };
            modal.Body.AddChild(btn);
        }

        AddChild(modal);
    }

    private void AddItemActionRow(
        VBoxContainer parent,
        ItemSpriteRect spriteRect,
        string titleText,
        string descText,
        Color titleColor,
        string primaryText,
        bool enabled,
        Action onPrimary,
        string? secondaryText = null,
        Action? onSecondary = null,
        string? tertiaryText = null,
        Action? onTertiary = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);

        row.AddChild(new TextureRect
        {
            Texture = SpdUiAtlas.GetItemSprite(spriteRect),
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(28f, 28f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        });

        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddChild(SpdUiAtlas.CreatePixelLabel(titleText, 14, titleColor));
        info.AddChild(SpdUiAtlas.CreatePixelLabel(descText, 11, SpdUiAtlas.MutedGrey));
        row.AddChild(info);

        var primaryBtn = SpdUiAtlas.CreateStyledButton(primaryText, null, SpdChromeType.GreyButtonTr, fontSize: 13, chromeScale: 2);
        primaryBtn.CustomMinimumSize = new Vector2(68f, 32f);
        primaryBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        primaryBtn.Disabled = !enabled;
        primaryBtn.Pressed += () =>
        {
            SpdUiAudio.PlayClick(this);
            onPrimary();
        };
        row.AddChild(primaryBtn);

        if (!string.IsNullOrEmpty(tertiaryText) && onTertiary is not null)
        {
            var terBtn = SpdUiAtlas.CreateStyledButton(tertiaryText, null, SpdChromeType.GreyButtonTr, SpdUiAtlas.TitleGold, fontSize: 13, chromeScale: 2);
            terBtn.CustomMinimumSize = new Vector2(54f, 32f);
            terBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            terBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                onTertiary();
            };
            row.AddChild(terBtn);
        }

        if (!string.IsNullOrEmpty(secondaryText) && onSecondary is not null)
        {
            var secBtn = SpdUiAtlas.CreateStyledButton(secondaryText, null, SpdChromeType.GreyButtonTr, SpdUiAtlas.MutedGrey, fontSize: 13, chromeScale: 2);
            secBtn.CustomMinimumSize = new Vector2(60f, 32f);
            secBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            secBtn.Pressed += () =>
            {
                SpdUiAudio.PlayClick(this);
                onSecondary();
            };
            row.AddChild(secBtn);
        }
    }
}
