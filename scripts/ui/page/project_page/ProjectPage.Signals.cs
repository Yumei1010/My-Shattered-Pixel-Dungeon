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

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        var error = GetTree().ChangeSceneToFile(spd.SpdSessionNavigation.TitlePagePath);
        if (error != Error.Ok) GD.PushError($"Cannot return to title: {error}");
    }
#endif

    public override void _ExitTree()
    {
        // 子节点先于父节点退出；此时不重新解析唯一名称。
        if (IsInstanceValid(_refreshButton)) _refreshButton!.Pressed -= RequestStatus;
        if (IsInstanceValid(_quitButton)) _quitButton!.Pressed -= QuitApplication;
    }
}
