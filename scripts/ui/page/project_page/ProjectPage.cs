using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using GFramework.Core.SourceGenerators.Abstractions.Rule;
using GFramework.Godot.Extensions;
using Godot;
using MyShatteredPixelDungeon.global;
using MyShatteredPixelDungeon.scripts.cqrs.application.command;
using MyShatteredPixelDungeon.scripts.cqrs.application.events;
using MyShatteredPixelDungeon.scripts.framework.command;

namespace MyShatteredPixelDungeon.scripts.ui.page.project_page;

[Log]
[ContextAware]
public partial class ProjectPage : Control
{
    private Guid _requestId;

    public override async void _Ready()
    {
        try
        {
            InitializeDependencies();
            await GameEntryPoint.InitializationTask;
            if (!IsInstanceValid(this) || !IsInsideTree()) return;
            RegisterEvents();
            ConnectSignals();
            RequestStatus();
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize project page: {exception}");
            GetTree().Quit(1);
        }
    }

    private void RequestStatus()
    {
        _requestId = Guid.NewGuid();
        this.SendCommandDetached(new RequestProjectStatusCommand(_requestId), _log);
    }
}
