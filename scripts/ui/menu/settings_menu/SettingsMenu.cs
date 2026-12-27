using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.scripts.ui.menu.settings_menu;

public partial class SettingsMenu : Control
{
    private enum Tab { Display, Interface, Input, Network, Audio, Language }
    private static Tab _lastTab;
    private Control Panel(Tab tab) => _panels[(int)tab];
    private Control _host = null!;
    private MenuLayer _layer = null!;
    private AudioStreamPlayer? _music;
    private Action? _languageSelected;
    private Button[] _tabs = [];
    private Control[] _panels = [];
    private readonly List<Action> _disconnect = [];

    public static void Open(Control host, AudioStreamPlayer? musicPlayer = null, Action? closed = null,
        Action? languageSelected = null)
    {
        var menu = GD.Load<PackedScene>("res://scenes/ui/menu/settings_menu/settings_menu.tscn")
            .Instantiate<SettingsMenu>();
        menu._host = host;
        menu._music = musicPlayer;
        menu._languageSelected = languageSelected;
        menu._layer = MenuLayer.Open(host, minimum: menu.Size + new Vector2(20, 16));
        menu._layer.Dismissed = closed;
        menu._layer.Mount(menu, menu.Cycle);
    }

    public override void _Ready()
    {
        var pages = Enum.GetValues<Tab>();
        _tabs = pages.Select(tab => GetNode<Button>($"%Tab{(int)tab}")).ToArray();
        _panels = pages.Select(tab => GetNode<Control>($"%{tab}Panel")).ToArray();
        foreach (var tab in pages)
            OnPress(_tabs[(int)tab], () => Select(tab));
        Select(_lastTab);
        // 支持在编辑器单独运行菜单。
        if (_host == null) return;
        BindOptions();
        RefreshText();
        _host.Resized += SyncScale;
    }

    public override void _ExitTree()
    {
        if (_host != null) _host.Resized -= SyncScale;
        foreach (var disconnect in _disconnect) disconnect();
        _disconnect.Clear();
    }

    private void Cycle() => Select((Tab)(((int)_lastTab + 1) % _tabs.Length));

    private void Select(Tab tab)
    {
        _lastTab = tab;
        int index = (int)tab;
        for (int i = 0; i < _panels.Length; i++)
        {
            _tabs[i].SetPressedNoSignal(i == index);
            _panels[i].Visible = i == index;
        }
    }

    private void OnPress(Button button, Action action)
    {
        void Pressed()
        {
            SpdUiAudio.PlayClick(button);
            action();
        }
        button.Pressed += Pressed;
        _disconnect.Add(() => button.Pressed -= Pressed);
    }

    private void Refresh()
    {
        if (_host is TitlePage title) title.RefreshMenu();
        _layer.Reflow();
        RefreshText();
    }
}
