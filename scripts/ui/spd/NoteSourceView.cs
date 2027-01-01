// SPD 4.0.3 (0fbf411d), CustomNoteButton. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>新建笔记的四个入口。取消下一级选择后继续使用原窗口。</summary>
public sealed partial class NoteSourceView : ItemDialogView
{
    [Signal] public delegate void TextRequestedEventHandler();
    [Signal] public delegate void FloorRequestedEventHandler();
    [Signal] public delegate void InventoryRequestedEventHandler();
    [Signal] public delegate void TypeRequestedEventHandler();

    private RichTextLabel _description = null!;

    internal void Bind(string title, string description, string text, string floor, string inventory, string type)
    {
        if (_description != null) throw new InvalidOperationException("Note source already bound.");
        GetNode<TextureRect>("Icon").Texture = ArtTexture("scroll_color");
        FitTitle(GetNode<Label>("Title"), title);
        _description = BindBody(GetNode<RichTextLabel>("Description"), description);
        // 容器首次排序前，按钮仍需按实际宽度测量多语言标题。
        var options = GetNode<VBoxContainer>("Options");
        foreach (var child in options.GetChildren())
            if (child is Button button) button.Size = button.CustomMinimumSize;
        BindRequest("Options/NewNoteText", text, SignalName.TextRequested);
        BindRequest("Options/NewNoteFloor", floor, SignalName.FloorRequested);
        BindRequest("Options/NewNoteInventory", inventory, SignalName.InventoryRequested);
        BindRequest("Options/NewNoteType", type, SignalName.TypeRequested);
        _description.MinimumSizeChanged += Fit;
        Fit();
    }

    protected override void Fit()
    {
        if (_description == null || !IsInsideTree()) return;
        int height = Math.Max(Language == "eng" ? 40 : 32, _description.GetContentHeight());
        _description.Size = new(150, height);
        Size = new(162, height + 106);
    }
}
