using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>物品弹窗按父容器的逻辑尺寸布局，退树时解除对外部节点的订阅。</summary>
public abstract partial class ItemDialogView : Panel
{
    protected Vector2 AvailableSize => GetParentControl()?.Size ?? GetViewportRect().Size;

    public override void _EnterTree()
    {
        if (GetParentControl() is { } surface) surface.Resized += Fit;
        Fit();
    }

    public override void _ExitTree()
    {
        if (GetParentControl() is { } surface) surface.Resized -= Fit;
    }

    protected abstract void Fit();

    protected void BindRequest(string path, string caption, StringName signal)
    {
        var button = GetNode<Button>(path);
        MenuWidgets.BindButton(button, () => { if (Active(button)) EmitSignal(signal); }, caption);
    }

    protected bool Active(BaseButton button) => !IsQueuedForDeletion() && !button.Disabled &&
        !button.IsQueuedForDeletion() && button.IsVisibleInTree() && IsAncestorOf(button);
}
