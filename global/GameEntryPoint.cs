using GFramework.Core.Abstractions.Logging;
using GFramework.Core.Abstractions.Properties;
using GFramework.Core.Architectures;
using Godot;
using MyShatteredPixelDungeon.scripts.core;
using MyShatteredPixelDungeon.scripts.framework.logging;

namespace MyShatteredPixelDungeon.global;

public partial class GameEntryPoint : Node
{
    private static TaskCompletionSource _ready = new();
    private SessionFileLoggerFactoryProvider? _logging;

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
            var directory = ProjectSettings.GlobalizePath("user://logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.jsonl");
            _logging = new SessionFileLoggerFactoryProvider(path) { MinLevel = LogLevel.Debug };
            Architecture = new GameArchitecture(new ArchitectureConfiguration
            {
                LoggerProperties = new LoggerProperties { LoggerFactoryProvider = _logging }
            });
            await Architecture.InitializeAsync();
            _logging.CreateLogger(nameof(GameEntryPoint)).Info("Application architecture initialized.");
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

    public override async void _ExitTree()
    {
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
