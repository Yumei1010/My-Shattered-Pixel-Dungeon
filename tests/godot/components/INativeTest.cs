// Adapted for My-Shattered-Pixel-Dungeon from Bladesmith-2048 745a54c1 (Apache-2.0). See THIRD_PARTY_NOTICES.md.
using Godot;

namespace MyShatteredPixelDungeon.GodotTests;

/// <summary>
///     原生测试用例接口：在真实 Godot 运行时中执行的一个用例。
/// </summary>
/// <remarks>
///     用例通过 <see cref="RunAsync" /> 交付结果：正常返回为通过，抛出任何异常为失败
///     （含超时与断言失败）。需要节点时经 <see cref="NativeTestContext.AddNode" /> 登记，
///     由宿主统一清理，避免用例间残留。
/// </remarks>
public interface INativeTest
{
    /// <summary>用例名（用于日志与汇总）。</summary>
    string Name { get; }

    /// <summary>执行用例；正常返回为通过。</summary>
    Task RunAsync(NativeTestContext context);
}
