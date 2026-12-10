using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

[Log]
public sealed partial class RequestDungeonSnapshotCommand(RequestId requestId) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var system = this.GetSystem<DungeonGameplaySystem>()
                     ?? throw new InvalidOperationException("DungeonGameplaySystem is not registered in the active architecture.");
        _log.Debug($"Dispatching RequestDungeonSnapshotCommand. RequestId={requestId}.");
        return system.RequestDungeonSnapshotAsync(requestId);
    }
}
