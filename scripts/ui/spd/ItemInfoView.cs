// SPD 4.0.3 (0fbf411d), WndInfoItem, WndUseItem, WndBag, WndAlchemizeItem. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>物品详情与查看地格共用标题和正文。窗口只测量已格式化的文字。</summary>
public partial class ItemInfoView : PanelContainer
{
    internal RichTextLabel? Description => GetNodeOrNull<RichTextLabel>("Body/Description");
    internal TextureRect Icon => GetNode<TextureRect>("Body/Header/Icon");
    internal Label Title => GetNode<Label>("Body/Header/Title");
    internal VBoxContainer Actions => GetNode<VBoxContainer>("Body/Actions");
    private bool _bound;

    internal void BindHeader(string title, Texture2D icon)
    {
        if (_bound) throw new InvalidOperationException("Item panel already bound.");
        _bound = true;
        SpdTypography.StyleDialogTitle(Title);
        Title.Text = title;
        Icon.Texture = icon;
        if (Description is { } text) MenuWidgets.StyleBody(text);
    }

    internal void BindItem(ItemSnapshot? item, string name, string description)
    {
        bool detail = Description != null;
        var quantity = detail && item is { Quantity: > 1 } ? $" x{item.Quantity}" : "";
        BindHeader(MenuWidgets.TitleCase(name) + quantity,
            item == null ? SpdUiAtlas.GetItemWaterskin() : SpdUiAtlas.GetItemSprite(item.SpriteRect));
        Icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        ItemIconEmitter.Bind(Icon, item);
        if (Description is not { } text) return;
        if (item is { Identified: true }) TintTitle(item.Level);
        text.Text = description;
    }

    internal void TintTitle(int level)
    {
        if (level != 0) Title.AddThemeColorOverride("font_color", new Color(level > 0 ? "44ff44" : "ff4444"));
    }

    // 指针坐标和背包中心在窗口缩放后重新换算。多目标查看菜单自行测量提示行。
    internal void Mount(MenuLayer layer, Vector2? pointer = null, Control? anchor = null,
        bool inspect = false, bool fitText = true)
    {
        MinimumSizeChanged += ResetSize;
        layer.Mount(this);
        var text = fitText ? Description : null;
        float width = text == null ? 0 : ItemDescriptionWidth(text);
        void Place()
        {
            var surface = layer.Surface;
            if (text != null) FitDescription(surface.Size, text, width);
            var center = anchor != null && anchor.IsVisibleInTree()
                ? surface.GetGlobalTransform().AffineInverse() * anchor.GetGlobalRect().GetCenter() : surface.Size / 2;
            var origin = pointer is { } mouse ? mouse / surface.Scale - Vector2.One * 3 : center - Size / 2;
            var margin = pointer.HasValue || inspect ? Vector2.Zero : Vector2.One * 3;
            Position = origin.Clamp(margin, (surface.Size - Size - margin).Max(margin)).Round();
        }
        Resized += Place;
        layer.Resized += Place;
        TreeExiting += () =>
        {
            Resized -= Place;
            layer.Resized -= Place;
            MinimumSizeChanged -= ResetSize;
        };
        Place();
    }

    // WndInfoItem 的短说明用 120 逻辑像素，只有长文才逐档加宽。测量时去掉 BBCode 标记。
    private static float ItemDescriptionWidth(RichTextLabel description)
    {
        var font = description.GetThemeFont("normal_font");
        int size = description.GetThemeFontSize("normal_font_size");
        string text = description.GetParsedText();
        int width = 120;
        // 字体测量不含 RichTextLabel 的紧凑行距，长说明会因此过早加宽。
        int spacing = Math.Min(0, description.GetThemeConstant("line_separation"));
        float lineHeight = font.GetHeight(size);
        while (width < 220)
        {
            float height = font.GetMultilineStringSize(text, HorizontalAlignment.Left, width, size).Y;
            int gaps = Math.Max(0, Mathf.RoundToInt(height / lineHeight) - 1);
            if (height + gaps * spacing <= 100) break;
            width += 20;
        }
        return width;
    }

    // 物品、怪物和地形共用详情模板。仅说明区滚动，标题及动作行留在屏内。
    private void FitDescription(Vector2 space, RichTextLabel description, float preferred)
    {
        var body = GetNode<VBoxContainer>("Body");
        var frame = GetThemeStylebox("panel").GetMinimumSize();
        float width = Math.Min(space.X > space.Y ? preferred : 120, Math.Max(1, Mathf.Floor(space.X * .36f) - frame.X));
        CustomMinimumSize = new(width + frame.X, 0);
        float reserved = frame.Y + body.GetNode<Control>("Header").GetCombinedMinimumSize().Y
            + body.GetNode<Control>("Actions").GetCombinedMinimumSize().Y
            + 2 * body.GetThemeConstant("separation");
        description.CustomMaximumSize = new(width, Math.Max(1, MenuWidgets.DetailHeight(space) - reserved));
    }
}
