using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>右键菜单和查看窗口共享标题、图标与定位。主操作独立于可查看对象的下标。</summary>
public sealed partial class CellMenuView : ItemInfoView
{
    [Signal] public delegate void PrimaryRequestedEventHandler();
    [Signal] public delegate void ExamineRequestedEventHandler(int index);

    internal sealed record Header(string Title, Texture2D Icon, float Opacity);
    private RichTextLabel? _prompt;

    private void BindSubject(Header header)
    {
        BindHeader(header.Title, header.Icon);
        Icon.Modulate = new Color(Colors.White, header.Opacity);
    }

    internal void BindDetail(Header header, string markup, int level, bool item, float? health)
    {
        BindSubject(header);
        TintTitle(level);
        if (item) Icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        Description!.Text = markup;
        if (health is { } ratio)
        {
            var track = UiScenes.Add<ColorRect>(Title, "component/dungeon/mob_health");
            track.GetNode<ColorRect>("Health").AnchorRight = Math.Clamp(ratio, 0, 1);
        }
    }

    internal void BindChoices(Header header, string prompt, string? primary, IReadOnlyList<string> subjects)
    {
        BindSubject(header);
        bool context = Description == null;
        if (context)
        {
            if (primary != null)
                AddChoice("CellPrimary", primary, true, () => EmitSignal(SignalName.PrimaryRequested));
        }
        else
        {
            _prompt = Description!;
            GetNode<VBoxContainer>("Body").AddThemeConstantOverride("separation", 4);
            Actions.AddThemeConstantOverride("separation", 2);
            _prompt.Text = prompt;
            _prompt.ThemeChanged += FitChoices;
        }
        foreach (var (index, label) in subjects.Index())
            AddChoice($"CellExamine{index}", label, context, () => EmitSignal(SignalName.ExamineRequested, index));
        FitChoices();
    }

    private void AddChoice(string name, string caption, bool context, Action request)
    {
        var button = ItemActionView.CreateButton(context);
        button.Name = name;
        button.Text = caption;
        button.CustomMinimumSize = new(0, context ? 12 : 18);
        if (context)
        {
            foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color" })
                button.AddThemeColorOverride(color, SpdUiAtlas.TitleGold);
        }
        button.Pressed += () =>
        {
            if (!IsQueuedForDeletion() && !button.Disabled && !button.IsQueuedForDeletion() &&
                button.IsVisibleInTree() && button.GetParent() == Actions) request();
        };
        Actions.AddChild(button);
    }

    public override void _EnterTree()
    {
        if (GetParentControl() is { } surface) surface.Resized += FitChoices;
        FitChoices();
    }

    public override void _ExitTree()
    {
        if (GetParentControl() is { } surface) surface.Resized -= FitChoices;
    }

    private void FitChoices()
    {
        if (_prompt == null || !IsInsideTree() || GetParentControl() is not { } surface) return;
        var space = surface.Size;
        float width = 120;
        // 横屏给短提示留出一行，长译文和窄屏仍可换行。
        if (space.X > space.Y)
        {
            var font = _prompt.GetThemeFont("normal_font");
            int size = _prompt.GetThemeFontSize("normal_font_size");
            width = Math.Clamp(MathF.Ceiling(font.GetStringSize(_prompt.Text, fontSize: size).X) + 2, 144, 200);
        }
        CustomMinimumSize = new(Math.Min(width + 12, space.X - 12), 0);
    }
}
