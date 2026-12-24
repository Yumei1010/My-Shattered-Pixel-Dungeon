using GFramework.Cqrs.Abstractions.Cqrs;
using Microsoft.Extensions.Logging;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.system.dungeon;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.command;

public sealed class SubmitHeroIntentCommand(RunRequestContext context, HeroIntent intent) : IRequest<Unit>
{
    public RunRequestContext Context { get; } = context;
    public HeroIntent Intent { get; } = intent;
}

internal sealed class SubmitHeroIntentCommandHandler(
    DungeonGameplaySystem system,
    ILogger<SubmitHeroIntentCommand> logger)
    : IRequestHandler<SubmitHeroIntentCommand, Unit>
{
    public async ValueTask<Unit> Handle(SubmitHeroIntentCommand request, CancellationToken cancellationToken)
    {
        logger.LogDebug("Dispatching SubmitHeroIntentCommand. RunId={RunId}; RequestId={RequestId}; Intent={Kind}.",
            request.Context.RunId, request.Context.RequestId, request.Intent.Kind);
        await system.SubmitHeroIntentAsync(request.Context, request.Intent).ConfigureAwait(false);
        return Unit.Value;
    }
}
