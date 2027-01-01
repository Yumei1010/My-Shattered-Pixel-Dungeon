using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class UiScenes
{
    // 只缓存场景资源，每次打开都有自己的节点、焦点和信号。
    private static readonly Dictionary<string, PackedScene> Templates = [];

    internal static T Create<T>(string path) where T : Control
    {
        if (!Templates.TryGetValue(path, out var template))
            Templates[path] = template = GD.Load<PackedScene>($"res://scenes/ui/{path}.tscn");
        return template.Instantiate<T>();
    }

    internal static T Add<T>(Node parent, string path) where T : Control
    {
        var view = Create<T>(path);
        parent.AddChild(view);
        return view;
    }
}
