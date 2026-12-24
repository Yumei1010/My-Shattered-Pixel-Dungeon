using System.Text;

namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 基于临时文件刷盘 + 原子替换（保留 .bak 备份）的本地文件存档库（SAVE-03）。
/// </summary>
public sealed class AtomicFileRunSaveStore : IRunSaveStore
{
    private readonly string _fallbackRootDirectory;
    private readonly Func<string, string?>? _readEnvironment;
    private readonly Func<string, string, CancellationToken, Task>? _writeTempHook;

    public string RootDirectory => ResolveRootDirectory();

    public AtomicFileRunSaveStore(
        string rootDirectory,
        Func<string, string, CancellationToken, Task>? writeTempHook = null,
        bool allowEnvOverride = false,
        Func<string, string?>? readEnvironment = null)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("Save root directory must not be empty.", nameof(rootDirectory));

        _fallbackRootDirectory = Path.GetFullPath(rootDirectory);
        if (allowEnvOverride) _readEnvironment = readEnvironment ?? Environment.GetEnvironmentVariable;
        _writeTempHook = writeTempHook;
    }

    public static AtomicFileRunSaveStore CreateDefault(Func<string, string?>? readEnvironment = null)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var baseDir = string.IsNullOrWhiteSpace(localAppData) ? AppContext.BaseDirectory : localAppData;
        return new AtomicFileRunSaveStore(
            Path.Combine(baseDir, "MyShatteredPixelDungeon", "saves"),
            writeTempHook: null,
            allowEnvOverride: true,
            readEnvironment: readEnvironment);
    }

    private string ResolveRootDirectory()
    {
        if (_readEnvironment is not null)
        {
            var envOverride = _readEnvironment(SaveFormatConstants.SaveDirectoryEnvVar);
            if (!string.IsNullOrWhiteSpace(envOverride))
                return Path.GetFullPath(envOverride);
        }

        return _fallbackRootDirectory;
    }

    public string GetPrimaryPath(string slotId) => Path.Combine(ResolveRootDirectory(), $"{slotId}.json");
    public string GetTempPath(string slotId) => Path.Combine(ResolveRootDirectory(), $"{slotId}.json.tmp");
    public string GetBackupPath(string slotId) => Path.Combine(ResolveRootDirectory(), $"{slotId}.json.bak");

    public async Task<SaveWriteResult> WriteSlotAsync(
        string slotId,
        RunSaveDocument document,
        SaveSlotSummary summary,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidSlotId(slotId))
            return SaveWriteResult.Fail(SaveErrorCode.InvalidSlotId, $"SlotId '{slotId}' is invalid.");

        var primaryPath = GetPrimaryPath(slotId);
        var tempPath = GetTempPath(slotId);
        var backupPath = GetBackupPath(slotId);

        try
        {
            Directory.CreateDirectory(ResolveRootDirectory());
            var payload = RunSaveCodec.Serialize(document);

            if (_writeTempHook is not null)
            {
                await _writeTempHook(tempPath, payload, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var bytes = Encoding.UTF8.GetBytes(payload);
                await using var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, useAsync: true);
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            // 只有能恢复的完整临时档可以替换上一份有效存档。
            var staged = await File.ReadAllTextAsync(tempPath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(payload, staged, StringComparison.Ordinal))
                throw new IOException("Staged save content differs from the serialized payload.");
            var validation = RunSaveCodec.DeserializeAndValidate(staged);
            if (!validation.Success)
            {
                TryDeleteQuietly(tempPath);
                return SaveWriteResult.Fail(validation.ErrorCode, validation.DiagnosticMessage);
            }
            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(primaryPath))
            {
                File.Replace(tempPath, primaryPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, primaryPath, overwrite: true);
            }

            return SaveWriteResult.Ok(summary);
        }
        catch (OperationCanceledException)
        {
            TryDeleteQuietly(tempPath);
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDeleteQuietly(tempPath);
            return SaveWriteResult.Fail(SaveErrorCode.IoFailure, $"Failed to write save slot '{slotId}': {ex.Message}");
        }
    }

    public async Task<SaveReadResult<ValidatedRunSaveCandidate>> ReadSlotAsync(string slotId, CancellationToken cancellationToken = default)
    {
        if (!IsValidSlotId(slotId))
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.InvalidSlotId, $"SlotId '{slotId}' is invalid.");

        var primaryPath = GetPrimaryPath(slotId);
        if (!File.Exists(primaryPath))
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.NotFound, $"No save file exists for slot '{slotId}'.");

        try
        {
            var json = await File.ReadAllTextAsync(primaryPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            return RunSaveCodec.DeserializeAndValidate(json);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SaveReadResult<ValidatedRunSaveCandidate>.Fail(SaveErrorCode.IoFailure, $"Failed to read save slot '{slotId}': {ex.Message}");
        }
    }

    public async Task<SaveReadResult<SaveSlotSummary>> ReadSummaryAsync(string slotId, CancellationToken cancellationToken = default)
    {
        var read = await ReadSlotAsync(slotId, cancellationToken).ConfigureAwait(false);
        if (!read.Success || read.Value is null)
            return SaveReadResult<SaveSlotSummary>.Fail(read.ErrorCode, read.DiagnosticMessage);

        return SaveReadResult<SaveSlotSummary>.Ok(read.Value.ToSummary(slotId));
    }

    public Task<bool> DeleteSlotAsync(string slotId, CancellationToken cancellationToken = default)
    {
        if (!IsValidSlotId(slotId))
            return Task.FromResult(false);

        // 保留主存档直到辅助文件清理成功。
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            File.Delete(GetTempPath(slotId));
            File.Delete(GetBackupPath(slotId));
            File.Delete(GetPrimaryPath(slotId));
            return Task.FromResult(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(false);
        }
    }

    public static bool IsValidSlotId(string? slotId)
    {
        if (string.IsNullOrWhiteSpace(slotId) || slotId.Length > 32)
            return false;

        foreach (var ch in slotId)
        {
            var ok = (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch is '_' or '-';
            if (!ok)
                return false;
        }

        return true;
    }

    private static bool TryDeleteQuietly(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;
            File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
