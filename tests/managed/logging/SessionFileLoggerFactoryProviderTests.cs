using System.Text.Json;
using GFramework.Core.Abstractions.Logging;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.framework.logging;

namespace MyShatteredPixelDungeon.Tests.logging;

public sealed class SessionFileLoggerFactoryProviderTests
{
    [Fact]
    public void DebugCommandGoesOnceToEachOutputAndDisposeReleasesTheFile()
    {
        var path = Path.GetTempFileName();
        var console = new RecordingConsole();
        try
        {
            using (var session = new SessionFileLoggerFactoryProvider(path, console))
            {
                var log = session.Factory.CreateLogger("RunSessionSystem");
                log.LogTrace("Filtered");
                log.LogDebug("Completed SubmitHeroIntent:RestStep. RequestId={RequestId}; Status=Accepted; ReasonCode=none;", 17);
                session.Flush();

                const string command = "Completed SubmitHeroIntent:RestStep. RequestId=17; Status=Accepted; ReasonCode=none;";
                Assert.True(console.Flushed);
                Assert.Equal(command, Assert.Single(console.Entries).Message);
                using var json = JsonDocument.Parse(Assert.Single(File.ReadAllLines(path)));
                var entry = json.RootElement;
                Assert.Equal(DateTimeKind.Utc, entry.GetProperty("timestamp").GetDateTime().Kind);
                Assert.Equal("DEBUG", entry.GetProperty("level").GetString());
                Assert.Equal("RunSessionSystem", entry.GetProperty("logger").GetString());
                Assert.Equal(command, entry.GetProperty("message").GetString());
                Assert.Equal(17, entry.GetProperty("properties").GetProperty("RequestId").GetInt32());
                Assert.False(entry.TryGetProperty("exception", out _));
            }
            Assert.Equal(1, console.DisposeCount);
            using var reopened = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void JsonLinesPreserveLevelNamesAndMultilineExceptions()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var session = new SessionFileLoggerFactoryProvider(path, new RecordingConsole()))
            {
                var log = session.Factory.CreateLogger("GameEntryPoint");
                log.LogInformation("Started");
                log.LogCritical(new InvalidOperationException("Bad state\nSecond line"), "Failure");
            }

            var lines = File.ReadAllLines(path);
            Assert.Equal(2, lines.Length);
            using var info = JsonDocument.Parse(lines[0]);
            Assert.Equal("INFO", info.RootElement.GetProperty("level").GetString());
            Assert.False(info.RootElement.TryGetProperty("properties", out _));
            using var fatal = JsonDocument.Parse(lines[1]);
            Assert.Equal("FATAL", fatal.RootElement.GetProperty("level").GetString());
            var exception = fatal.RootElement.GetProperty("exception");
            Assert.Equal("System.InvalidOperationException", exception.GetProperty("type").GetString());
            Assert.Equal("Bad state\nSecond line", exception.GetProperty("message").GetString());
            Assert.Equal(JsonValueKind.Null, exception.GetProperty("stackTrace").ValueKind);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class RecordingConsole : ILogAppender, IDisposable
    {
        public List<LogEntry> Entries { get; } = [];
        public bool Flushed { get; private set; }
        public int DisposeCount { get; private set; }
        public void Append(LogEntry entry) => Entries.Add(entry);
        public void Flush() => Flushed = true;
        public void Dispose() => DisposeCount++;
    }
}
