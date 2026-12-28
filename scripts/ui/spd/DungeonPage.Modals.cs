using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// DungeonPage 弹窗分部：英雄状态、冒险日志（含 36 项单局识别图鉴）、背包与卷轴目标选择器。
/// 纯视图呈现与 CQRS 意图转发，不直接读写业务 Model。
/// </summary>
public partial class DungeonPage
{
    private void OpenScrollTargetPicker(ItemSnapshot scroll) =>
        OpenScrollChoice(scroll.ItemId, scroll.DefinitionId);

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
