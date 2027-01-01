// SPD 4.0.3 (0fbf411d), CustomNoteButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>楼层与类别共用选择网格。信号下标对应本次展示的列表，包含禁用项。</summary>
public sealed partial class NoteChoicesView : ItemDialogView
{
    [Signal] public delegate void ChoiceRequestedEventHandler(int index);
    internal sealed record Choice(string Name, string Label, Texture2D? Icon = null, bool Disabled = false);
    private GridContainer _grid = null!;
    private RichTextLabel _prompt = null!;

    internal void Bind(string title, string prompt, bool floors, IReadOnlyList<Choice> choices)
    {
        if (_grid != null) throw new InvalidOperationException("Note choices already bound.");
        GetNode<TextureRect>("Icon").Texture = ArtTexture(floors ? "stairs" : "scroll_color");
        FitTitle(GetNode<Label>("Title"), title);
        _prompt = BindBody(GetNode<RichTextLabel>("Description"), prompt);
        _grid = GetNode<GridContainer>("Choices");
        _grid.Columns = floors ? 5 : 6;
        Vector2 size = floors ? new(23, 16) : new(19, 19);
        foreach (var (index, choice) in choices.Index())
        {
            var button = UiScenes.Create<Button>("component/common/button");
            button.Name = choice.Name;
            button.CustomMinimumSize = button.Size = size;
            Skin(button, "red_button");
            _grid.AddChild(button);
            BindButton(button, choice.Disabled ? null : () =>
            {
                if (Active(button)) EmitSignal(SignalName.ChoiceRequested, index);
            }, choice.Icon == null ? choice.Label : "");
            if (choice.Icon == null) continue;
            button.TooltipText = choice.Label;
            Put(button, UiScenes.Create<TextureRect>("component/common/icon"), 1, 1, 16, 16).Texture = choice.Icon;
        }
        _prompt.MinimumSizeChanged += Fit;
        _grid.MinimumSizeChanged += Fit;
        Fit();
    }

    protected override void Fit()
    {
        if (_grid == null || !IsInsideTree()) return;
        int height = Math.Max(Language == "eng" ? 20 : 12, _prompt.GetContentHeight());
        _prompt.Size = new(120, height);
        _grid.Position = new(6, 19 + height);
        _grid.Size = _grid.GetCombinedMinimumSize();
        Size = new(132, _grid.Position.Y + _grid.Size.Y + 6);
    }
}
