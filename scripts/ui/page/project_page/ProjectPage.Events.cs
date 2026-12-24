using MyShatteredPixelDungeon.global;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.application.events;

namespace MyShatteredPixelDungeon.scripts.ui.page.project_page;

public partial class ProjectPage
{
    private void RegisterEvents()
    {
        GameEntryPoint.Architecture.Events.Subscribe<ProjectStatusReadyEvent>(OnStatusReady).DisposeWhenNodeExits(this);
    }

    private void OnStatusReady(ProjectStatusReadyEvent message)
    {
        // 框架事件可能在线程池发出；节点更新始终延迟到 Godot 主线程。
        Callable.From(() =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || message.RequestId != _requestId) return;
            Status.Text = $"{message.Snapshot.Milestone} · 基础工程已就绪\n下一阶段：{message.Snapshot.NextMilestone} · 规则基线与地牢核心";
        }).CallDeferred();
    }
}
