using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.page.project_page;

public partial class ProjectPage
{
    private void ConnectSignals()
    {
        _refreshButton!.Pressed += RequestStatus;
        _quitButton!.Pressed += QuitApplication;
    }

    private void QuitApplication() => GetTree().Quit();

    public override void _ExitTree()
    {
        // 子节点先于父节点退出；此时不重新解析唯一名称。
        if (IsInstanceValid(_refreshButton)) _refreshButton!.Pressed -= RequestStatus;
        if (IsInstanceValid(_quitButton)) _quitButton!.Pressed -= QuitApplication;
    }
}
