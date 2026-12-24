using GFramework.Cqrs.Abstractions.Cqrs;
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;

public sealed record AlchemyPreview(long Sequence, ImmutableArray<RecipeOffer> Recipes);

// 只返回当前公开的配方信息。提交命令会重新核对地点、实例归属、数量与费用。
public sealed class GetAlchemyRecipesQuery(RunId runId, int first, int second = 0, int third = 0) : IRequest<AlchemyPreview>
{
    public RunId RunId { get; } = runId;
    public int First { get; } = first;
    public int Second { get; } = second;
    public int Third { get; } = third;
}

internal sealed class GetAlchemyRecipesQueryHandler(DungeonModel dungeon)
    : IRequestHandler<GetAlchemyRecipesQuery, AlchemyPreview>
{
    public ValueTask<AlchemyPreview> Handle(GetAlchemyRecipesQuery request, CancellationToken cancellationToken)
    {
        if (dungeon.BoundRunId != request.RunId || dungeon.Hero is not { IsAlive: true } hero ||
            hero.Alchemy.Choice != null || request.Second == 0 && request.Third != 0)
            return ValueTask.FromResult(new AlchemyPreview(-1, []));
        int[] slots = request.Second == 0 ? [request.First] : request.Third == 0 ? [request.First, request.Second] : [request.First, request.Second, request.Third];
        return ValueTask.FromResult(new AlchemyPreview(hero.Alchemy.Sequence, [.. AlchemyRecipes.Find(hero.Belongings, slots)]));
    }
}
