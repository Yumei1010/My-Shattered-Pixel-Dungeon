using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>笔记删除和数量上限提示。关闭提示不发出删除请求。</summary>
public sealed partial class NotePromptView : ItemDialogView
{
    [Signal] public delegate void DeleteRequestedEventHandler();
    [Signal] public delegate void DismissRequestedEventHandler();

    private bool _bound;
    private RichTextLabel? _description;

    internal void BindDelete(string warning, string confirm, string cancel)
    {
        if (_bound) throw new InvalidOperationException("Note prompt already bound.");
        _bound = true;
        Caption(this, "Prompt", warning);
        BindRequest("NoteConfirm", confirm, SignalName.DeleteRequested);
        BindRequest("NoteCancel", cancel, SignalName.DismissRequested);
    }

    internal void BindLimit(string title, string message, string dismiss)
    {
        if (_bound) throw new InvalidOperationException("Note prompt already bound.");
        _bound = true;
        GetNode<TextureRect>("Icon").Texture = ArtTexture("info");
        FitTitle(GetNode<Label>("Title"), title);
        _description = BindBody(GetNode<RichTextLabel>("Description"), message);
        BindRequest("NoteDismiss", dismiss, SignalName.DismissRequested);
        Fit();
    }

    protected override void Fit()
    {
        if (_description == null || !IsInsideTree()) return;
        int height = Language == "eng" ? 80 : 66;
        Size = new(160, height);
        _description.Size = new(148, height - 44);
    }
}
