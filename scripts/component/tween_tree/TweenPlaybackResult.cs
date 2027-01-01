// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>播放终态结果；Failed 才携带原始错误。</summary>
/// <param name="Outcome">结果种类。</param>
/// <param name="Reason">英文原因说明；正常终态为 null。</param>
/// <param name="Error">Failed 时的原始异常；其他终态为 null。</param>
public sealed record TweenPlaybackResult(
    TweenPlaybackOutcome Outcome,
    string? Reason,
    Exception? Error)
{
    /// <summary>所有片段自然结束。</summary>
    public static TweenPlaybackResult Completed() => new(TweenPlaybackOutcome.Completed, null, null);

    /// <summary>被 Stop、Kill、句柄取消或 token 取消。</summary>
    public static TweenPlaybackResult Cancelled() => new(TweenPlaybackOutcome.Cancelled, null, null);

    /// <summary>被新一次 Play 替换；新请求随后失败也不会恢复本次播放。</summary>
    public static TweenPlaybackResult Replaced() => new(TweenPlaybackOutcome.Replaced, null, null);

    /// <summary>播放宿主退出场景树或被释放。</summary>
    public static TweenPlaybackResult OwnerExited() => new(TweenPlaybackOutcome.OwnerExited, null, null);

    /// <summary>目标失效、配置或构建失败。</summary>
    public static TweenPlaybackResult Failed(string reason, Exception? error = null) =>
        new(TweenPlaybackOutcome.Failed, reason, error);
}
