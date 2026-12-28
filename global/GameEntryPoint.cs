using Microsoft.Extensions.Logging;
using GFramework.Core.Abstractions.Properties;
using GFramework.Core.Architectures;
using Godot;
using MyShatteredPixelDungeon.scripts.core;
using MyShatteredPixelDungeon.scripts.framework.logging;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.global;

public partial class GameEntryPoint : Node
{
    private static TaskCompletionSource _ready = new();
    private SessionFileLoggerFactoryProvider? _logging;

    // 退树早于 Godot 清理托管包装器，保留这三份共享场景至运行时关闭。
    private static PackedScene[]? _navigationScenes;
    private Window? _androidWindow;
    private bool _quitOnGoBack;

    public static Task InitializationTask => _ready.Task;
    public static GameArchitecture Architecture { get; private set; } = null!;

    public override void _EnterTree()
    {
        _ready = new TaskCompletionSource();
    }

    public override async void _Ready()
    {
        try
        {
            // Godot 4.8：首次切页前保留场景及其依赖，让 ChangeSceneToFile 和 GDScript load 共用资源缓存。
            _navigationScenes ??=
            [
                LoadScene(SpdSessionNavigation.DungeonPagePath),
                LoadScene(SpdSessionNavigation.TitlePagePath),
                // 开始菜单也持有选角页复用的 enter、exit 图标。
                LoadScene("res://scenes/ui/menu/start_menu/start_menu.tscn")
            ];
            var directory = ProjectSettings.GlobalizePath("user://logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.jsonl");
            _logging = new SessionFileLoggerFactoryProvider(path);
            IRunSaveStore? deviceSaves = null;
            if (OS.HasFeature("android"))
            {
                deviceSaves = new AtomicFileRunSaveStore(ProjectSettings.GlobalizePath("user://saves"));
                _androidWindow = GetWindow();
                _quitOnGoBack = GetTree().QuitOnGoBack;
                GetTree().QuitOnGoBack = false;
                _androidWindow.GoBackRequested += BackOnAndroid;
            }
            Architecture = new GameArchitecture(new ArchitectureConfiguration
            {
                LoggerProperties = new LoggerProperties { LoggerFactory = _logging.Factory }
            }, deviceSaves);
            await Architecture.InitializeAsync();
            _logging.Factory.CreateLogger(nameof(GameEntryPoint)).LogInformation("Application architecture initialized.");
            GD.Print($"Session log: {path}");
            _ready.TrySetResult();
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize application: {exception}");
            _ready.TrySetException(exception);
            GetTree().Quit(1);
        }
    }

    private static PackedScene LoadScene(string path) =>
        GD.Load<PackedScene>(path) ?? throw new InvalidOperationException($"Failed to load scene: {path}");

    // 复用弹窗、选人和地牢的取消逻辑，让系统返回手势只触发一次操作。
    private void BackOnAndroid()
    {
        if (_androidWindow is not { } window) return;
        window.PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        window.PushInput(new InputEventKey { Keycode = Key.Escape });
    }

    public override async void _ExitTree()
    {
        if (_androidWindow is not null)
        {
            _androidWindow.GoBackRequested -= BackOnAndroid;
            _androidWindow = null;
            GetTree().QuitOnGoBack = _quitOnGoBack;
        }
        try
        {
            if (Architecture is not null)
                await Architecture.DestroyAsync();
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to destroy application architecture: {exception}");
        }
        finally
        {
            _logging?.Flush();
            _logging?.Dispose();
        }
    }
}
