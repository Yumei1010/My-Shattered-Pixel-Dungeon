using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SeedView : Panel
{
    [Signal] public delegate void SubmittedEventHandler(string text);

    // 桌面原版的上限按 UTF-16 码元计，LineEdit 按码点计。粘贴时不能截断代理对。
    private static string SeedLine(string text)
    {
        string line = string.Concat(text.Where(c => !char.IsControl(c))).Trim();
        const int limit = DungeonSeed.MaxTextLength;
        if (line.Length <= limit) return line;
        return line[..(char.IsHighSurrogate(line[limit - 1]) ? limit - 1 : limit)];
    }

    internal void Bind(Control surface, string initial)
    {
        var box = this;
        const string key = "scenes.heroselectscene.custom_seed_";
        FitTitle(box.GetNode<Label>("Title"), T(key + "title"));
        var description = BindBody(box.GetNode<RichTextLabel>("Description"), T(key + "desc"));
        var row = box.GetNode<Control>("Entry");
        var input = row.GetNode<LineEdit>("CustomSeedEdit");
        input.MaxLength = DungeonSeed.MaxTextLength;
        input.Text = initial;
        input.AddThemeFontOverride("font", SpdTypography.Text);
        input.CaretColumn = input.Text.Length;

        void Apply(string text) => EmitSignal(SignalName.Submitted, SeedLine(text));
        BindButton(row.GetNode<Button>("ApplySeedButton"), () => Apply(input.Text), T(key + "set"));
        BindButton(row.GetNode<Button>("ClearSeedButton"), () => Apply(""), T(key + "clear"));
        var copy = BindButton(row.GetNode<Button>("CopySeedButton"), () => DisplayServer.ClipboardSet(input.Text));
        BindButton(row.GetNode<Button>("PasteSeedButton"), () =>
        {
            input.GrabFocus();
            input.Text = SeedLine(DisplayServer.ClipboardGet());
            input.CaretColumn = input.Text.Length;
            RefreshCopy();
        });
        void RefreshCopy()
        {
            copy.Disabled = input.Text.Length == 0;
            copy.Modulate = copy.Disabled ? Colors.Gray : Colors.White;
        }
        input.TextChanged += _ => RefreshCopy();
        input.TextSubmitted += Apply;
        RefreshCopy();
        void Fit()
        {
            float height = description.GetContentHeight();
            row.Position = new(6, 20 + height);
            box.Size = new(228, 59 + height);
            box.Position = ((surface.Size - box.Size) / 2).Round();
        }
        description.MinimumSizeChanged += Fit;
        surface.Resized += Fit;
        TreeExiting += () => surface.Resized -= Fit;
        Fit();
        input.GrabFocus();
    }
}
