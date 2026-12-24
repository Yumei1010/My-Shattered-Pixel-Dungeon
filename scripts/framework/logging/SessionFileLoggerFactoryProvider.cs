using System.Globalization;
using System.Text.Json;
using GFramework.Core.Abstractions.Logging;
using GFramework.Core.Logging;
using GFramework.Core.Logging.Appenders;
using GFramework.Godot.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MyShatteredPixelDungeon.scripts.framework.logging;

/// <summary>为单次游戏会话提供 Godot 控制台和 JSONL 文件日志。</summary>
public sealed class SessionFileLoggerFactoryProvider : IDisposable
{
    private readonly ILogAppender _console;
    private readonly FileAppender _file;

    public ILoggerFactory Factory { get; }
    public string SessionFilePath { get; }

    public SessionFileLoggerFactoryProvider(string sessionFilePath)
        : this(sessionFilePath, new GodotLogAppender(GodotLoggerOptions.ForMinimumLevel(LogLevel.Debug)))
    {
    }

    /// <summary>会话接管两个输出端的生命周期。托管测试可以注入无需引擎的控制台。</summary>
    public SessionFileLoggerFactoryProvider(string sessionFilePath, ILogAppender console)
    {
        ArgumentNullException.ThrowIfNull(console);
        SessionFilePath = sessionFilePath;
        _console = console;
        _file = new FileAppender(sessionFilePath, new SessionJsonFormatter());
        Factory = LoggerFactory.Create(builder =>
        {
            // P5 的验收脚本从控制台逐行读取 Debug 级别的命令结果。
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.Services.AddSingleton<ILoggerProvider>(_ => new AppenderLoggerProvider([_console, _file]));
        });
    }

    public void Flush()
    {
        _file.Flush();
        _console.Flush();
    }

    public void Dispose() => Factory.Dispose();

    // 保留原日志的 UTC 时间、INFO / FATAL 名称以及可选属性和异常结构。
    private sealed class SessionJsonFormatter : ILogFormatter
    {
        public string Format(LogEntry entry)
        {
            var record = new Dictionary<string, object>
            {
                ["timestamp"] = entry.Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                ["level"] = entry.Level switch
                {
                    LogLevel.Information => "INFO",
                    LogLevel.Critical => "FATAL",
                    _ => entry.Level.ToString().ToUpperInvariant()
                },
                ["logger"] = entry.LoggerName,
                ["message"] = entry.Message
            };
            if (entry.Properties is { Count: > 0 })
                record["properties"] = entry.Properties;
            if (entry.Exception is { } error)
                record["exception"] = new { type = error.GetType().FullName, message = error.Message, stackTrace = error.StackTrace };
            return JsonSerializer.Serialize(record);
        }
    }
}
