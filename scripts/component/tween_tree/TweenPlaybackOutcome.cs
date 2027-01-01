// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
namespace MyShatteredPixelDungeon.scripts.component.tween_tree;

/// <summary>
///     播放终态：预期取消与替换以结果交付，不伪装成自然完成。
/// </summary>
public enum TweenPlaybackOutcome
{
    /// <summary>所有片段自然结束。</summary>
    Completed,

    /// <summary>Stop、Kill、当前句柄取消或 token 取消；属性停在当前值。</summary>
    Cancelled,

    /// <summary>被新一次 Play 替换（新请求开始即终止旧请求）。</summary>
    Replaced,

    /// <summary>播放宿主退出场景树或被释放。</summary>
    OwnerExited,

    /// <summary>目标失效、配置或构建失败；携带原始错误。</summary>
    Failed,
}
