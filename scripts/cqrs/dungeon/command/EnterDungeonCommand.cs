using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

public sealed class EnterDungeonCommand(RunRequestContext context, string heroClassId, StarterOptions? options = null,
    string? customSeed = null) : IRequest<Unit>
{
    public RunRequestContext Context { get; } = context;
    public string HeroClassId { get; } = heroClassId;
    public StarterOptions? Options { get; } = options;
    public string? CustomSeed { get; } = customSeed;
}

internal sealed class EnterDungeonCommandHandler(DungeonGameplaySystem system, ILogger<EnterDungeonCommand> logger)
    : IRequestHandler<EnterDungeonCommand, Unit>
{
    public async ValueTask<Unit> Handle(EnterDungeonCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching EnterDungeonCommand. RunId={RunId}; RequestId={RequestId}; HeroClass={HeroClassId}.",
            request.Context.RunId, request.Context.RequestId, request.HeroClassId);
        await system.EnterDungeonAsync(request.Context, request.HeroClassId,
            options: request.Options, customSeed: request.CustomSeed).ConfigureAwait(false);
        return Unit.Value;
    }
}
