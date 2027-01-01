// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     每次播放的独立句柄：本次播放的唯一完成等待，与只针对本次播放的取消能力。
/// </summary>
/// <remarks>
///     旧句柄的取消不影响后续播放；完成与取消竞争时只有一个终态
///     （终态胜负以主线程处理顺序为准，取消请求本身不等于已取消）。
/// </remarks>
public sealed class TweenPlayback
{
    private readonly Action _cancelRequest;

    /// <summary>创建播放句柄。</summary>
    /// <param name="completion">本次播放的唯一完成等待任务。</param>
    /// <param name="cancelRequest">请求取消本次播放（引擎操作由宿主在主线程处理）。</param>
    public TweenPlayback(Task<TweenPlaybackResult> completion, Action cancelRequest)
    {
        Completion = completion ?? throw new ArgumentNullException(nameof(completion));
        _cancelRequest = cancelRequest ?? throw new ArgumentNullException(nameof(cancelRequest));
    }

    /// <summary>本次播放的唯一完成等待任务。</summary>
    public Task<TweenPlaybackResult> Completion { get; }

    /// <summary>请求取消本次播放；已结算的会话为无操作。</summary>
    public void Cancel() => _cancelRequest();
}
