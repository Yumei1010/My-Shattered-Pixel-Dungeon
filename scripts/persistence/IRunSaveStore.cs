namespace MyShatteredPixelDungeon.scripts.persistence;

/// <summary>
/// 存档槽位持久化存储抽象（无 Godot 依赖），便于测试注入隔离目录或故障模拟。
/// </summary>
public interface IRunSaveStore
{
    Task<SaveWriteResult> WriteSlotAsync(string slotId, RunSaveDocument document, SaveSlotSummary summary, CancellationToken cancellationToken = default);
    Task<SaveReadResult<ValidatedRunSaveCandidate>> ReadSlotAsync(string slotId, CancellationToken cancellationToken = default);
    Task<SaveReadResult<SaveSlotSummary>> ReadSummaryAsync(string slotId, CancellationToken cancellationToken = default);
    Task<bool> DeleteSlotAsync(string slotId, CancellationToken cancellationToken = default);
}
