using System.Collections.Immutable;
using GFramework.Core.Extensions;
using GFramework.Core.Query;
using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;

public sealed record AlchemyPreview(long Sequence, ImmutableArray<RecipeOffer> Recipes);

// 只返回当前公开的配方信息。提交命令会重新核对地点、实例归属、数量与费用。
public sealed class GetAlchemyRecipesQuery(RunId runId, int first, int second = 0, int third = 0)
    : AbstractAsyncQuery<AlchemyPreview>
{
    protected override Task<AlchemyPreview> OnDoAsync()
    {
        var dungeon = this.GetModel<DungeonModel>() ?? throw new InvalidOperationException("Missing dungeon model.");
        if (dungeon.BoundRunId != runId || dungeon.Hero is not { IsAlive: true } hero ||
            hero.Alchemy.Choice != null || second == 0 && third != 0)
            return Task.FromResult(new AlchemyPreview(-1, []));
        int[] slots = second == 0 ? [first] : third == 0 ? [first, second] : [first, second, third];
        return Task.FromResult(new AlchemyPreview(hero.Alchemy.Sequence, [.. AlchemyRecipes.Find(hero.Belongings, slots)]));
    }
}
