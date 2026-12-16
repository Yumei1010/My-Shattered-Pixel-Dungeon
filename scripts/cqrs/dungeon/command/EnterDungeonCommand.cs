using MyShatteredPixelDungeon.scripts.world.items;
using GFramework.Core.Command;
using GFramework.Core.Extensions;
using GFramework.Core.SourceGenerators.Abstractions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

[Log]
public sealed partial class EnterDungeonCommand(RunRequestContext context, string heroClassId, StarterOptions? options = null) : AbstractAsyncCommand
{
    protected override Task OnExecuteAsync()
    {
        var system = this.GetSystem<DungeonGameplaySystem>()
                     ?? throw new InvalidOperationException("DungeonGameplaySystem is not registered in the active architecture.");
        _log.Debug($"Dispatching EnterDungeonCommand. RunId={context.RunId}; RequestId={context.RequestId}; HeroClass={heroClassId}.");
        return system.EnterDungeonAsync(context, heroClassId, options: options);
    }
}
