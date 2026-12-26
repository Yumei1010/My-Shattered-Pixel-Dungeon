using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>让窗口关闭和页内退出共享一次停播，等待混音线程释放播放实例。</summary>
internal sealed class DesktopExit
{
    private readonly Node _page;
    private SceneTree? _tree;

    public bool IsPending { get; private set; }

    public DesktopExit(Node page)
    {
        _page = page;
        page.TreeEntered += Attach;
        page.TreeExiting += Detach;
        if (page.IsInsideTree()) Attach();
    }

    private void Attach()
    {
        var tree = _page.GetTree();
        if (!tree.AutoAcceptQuit || _page.GetWindow() != tree.Root) return;
        _tree = tree;
        tree.AutoAcceptQuit = false;
        tree.Root.CloseRequested += Request;
    }

    private void Detach()
    {
        if (_tree == null) return;
        _tree.Root.CloseRequested -= Request;
        _tree.AutoAcceptQuit = true;
        _tree = null;
    }

    public void Request()
    {
        if (IsPending || !_page.IsInsideTree()) return;
        IsPending = true;
        var tree = _page.GetTree();
        var stopped = false;
        // 临时音效没有场景 Owner，刚点开暂停菜单时也可能仍在播放。
        foreach (var node in _page.FindChildren("*", nameof(AudioStreamPlayer), owned: false))
        {
            if (node is not AudioStreamPlayer { Playing: true } player) continue;
            player.Stop();
            stopped = true;
        }
        if (!stopped)
        {
            Finish(tree);
            return;
        }

        _page.ProcessMode = Node.ProcessModeEnum.Disabled;
        // Stop 由混音线程消费。驱动挂起时也要能退出，计时器只依赖树。
        double period = AudioServer.GetTimeSinceLastMix() + AudioServer.GetTimeToNextMix();
        tree.CreateTimer(Math.Clamp(2 * period, 0.05, 0.25), ignoreTimeScale: true).Timeout += () => Finish(tree);
    }

    private static void Finish(SceneTree tree)
    {
        // 频繁换窗会留下待终结的纹理包装。只在退出时排空，避免终结线程在
        // Godot 4.8 销毁 C# 绑定表期间仍释放 RefCounted 的原生引用。
        GC.Collect();
        GC.WaitForPendingFinalizers();
        tree.Quit();
    }
}
