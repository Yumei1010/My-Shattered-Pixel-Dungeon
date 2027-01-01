// SPD 4.0.3 (0fbf411d), StoneOfIntuition.WndGuess. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>候选只显示类型图标。标题和确认按钮保留本局未知外观，改选只更新本窗口。</summary>
public sealed partial class StoneGuessView : ItemDialogView
{
    [Signal] public delegate void GuessRequestedEventHandler(int index);

    internal sealed record Candidate(string Id, string Name, string Icon);
    private RichTextLabel _prompt = null!;
    private Control _grid = null!;
    private int _selection = -1;

    internal void Bind(ItemSpriteRect sprite, string title, string prompt, IReadOnlyList<Candidate> guesses)
    {
        if (_prompt != null) throw new InvalidOperationException("Stone guess already bound.");
        InventoryIcon(this, sprite, 6, 6);
        int titleSize = GuessFontSize(title, 102);
        Text(this, title, 24, 6, 102, 16, titleSize, SpdUiAtlas.TitleGold, HorizontalAlignment.Left, SpdTypography.DialogFont(titleSize));
        _prompt = BindBody(GetNode<RichTextLabel>("Description"), prompt);
        _grid = GetNode<Control>("Candidates");
        var confirm = GetNode<Button>("ConfirmGuess");
        BindButton(confirm, () =>
        {
            if (_selection >= 0 && Active(confirm)) EmitSignal(SignalName.GuessRequested, _selection);
        });
        confirm.Disabled = true;
        var icon = InventoryIcon(confirm, sprite, 0, 2);
        var name = Text(confirm, "", 20, 0, 98, 20);
        name.Name = "GuessName";

        int columns = guesses.Count <= 5 ? guesses.Count : (guesses.Count + 1) / 2;
        foreach (var (index, guess) in guesses.Index())
        {
            int row = index / columns;
            int count = Math.Min(columns, guesses.Count - row * columns);
            int x = (132 - count * 20) / 2 + index % columns * 20;
            int y = guesses.Count <= 5 ? 10 : row * 20;
            Button button = null!;
            button = Btn(_grid, "Guess_" + guess.Id, "", x, y, 20, 20, () =>
            {
                if (!Active(button)) return;
                _selection = index;
                name.Text = guess.Name;
                int size = GuessFontSize(name.Text, 98);
                var font = SpdTypography.DialogFont(size);
                name.AddThemeFontOverride("font", font);
                name.AddThemeFontSizeOverride("font_size", size);
                name.AddThemeConstantOverride("outline_size", SpdTypography.Outline(size));
                float width = Math.Min(98, font.GetStringSize(name.Text, fontSize: size).X);
                icon.Position = new(Mathf.Floor((102 - width) / 2), 2);
                name.Position = new(icon.Position.X + 18, 0);
                name.Size = new(Mathf.Ceil(width) + 1, 20);
                confirm.Disabled = false;
                confirm.Show();
            }, "");
            var glyph = Art(button, guess.Icon, 3, 3, 14);
            glyph.Name = "TypeIcon";
            // 各帧裁切尺寸不同，按原图两倍显示，保留戒指和卷轴图标的留白。
            glyph.Size = glyph.Texture.GetSize() * 2;
            glyph.Position = (button.Size - glyph.Size) / 2;
        }
        _prompt.MinimumSizeChanged += Fit;
        Fit();
    }

    private static int GuessFontSize(string text, int width)
    {
        int size = 9;
        while (size > 5 && SpdTypography.DialogFont(size).GetStringSize(text, fontSize: size).X > width) size--;
        return size;
    }

    protected override void Fit()
    {
        if (_grid == null || !IsInsideTree()) return;
        int top = 25 + _prompt.GetContentHeight();
        _grid.Position = new(0, top);
        Size = new(132, Math.Max(86, top + 42) + 26);
    }
}
