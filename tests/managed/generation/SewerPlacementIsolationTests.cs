using MyShatteredPixelDungeon.scripts.model.world;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.Tests.generation;

public sealed class SewerPlacementIsolationTests
{
    private static PrizeResponse Respond(PrizeRequest request) => new(request, "fixture");

    private static PrizeResponse NoRedraw(PrizeRequest request) =>
        throw new InvalidOperationException($"Unexpected prize request on revisit: {request}.");

    [Fact]
    public void B_NestedVisitToAnotherRunDoesNotReleaseOuterGuard()
    {
        var outer = new SewerPlacementRun(0);
        var other = new SewerPlacementRun(0);
        SewerPlacement? nested = null;
        var first = outer.Visit(1, request =>
        {
            if (nested is null)
            {
                nested = other.Visit(1, inner =>
                {
                    Assert.Throws<InvalidOperationException>(() => outer.Visit(1, Respond));
                    return new(inner, "other");
                });
                Assert.Throws<InvalidOperationException>(() => outer.Visit(1, Respond));
                Assert.Equal(0, outer.Deepest);
            }
            return Respond(request);
        });

        Assert.NotNull(nested);
        Assert.Equal(first.Prizes.Select(p => p.Request), nested.Prizes.Select(p => p.Request));
        Assert.All(first.Prizes, p => Assert.Equal("fixture", p.DefinitionId));
        Assert.All(nested.Prizes, p => Assert.Equal("other", p.DefinitionId));
        Assert.Same(first, outer.Visit(1, NoRedraw));
        Assert.Same(nested, other.Visit(1, NoRedraw));
    }

    [Fact]
    public void B_CancelLastGhostRewardPreservesPreviousFloorAndRetrySequence()
    {
        const long seed = 0;
        var run = new SewerPlacementRun(seed);
        var first = run.Visit(1, Respond);
        using var stop = new CancellationTokenSource();
        var requests = new List<PrizeRequest>();
        Assert.Throws<OperationCanceledException>(() => run.Visit(2, request =>
        {
            requests.Add(request);
            if (request.Source == "GhostWeapon") stop.Cancel();
            return new(request, "discarded");
        }, stop.Token));

        Assert.Equal("GhostWeapon", requests[^1].Source);
        Assert.Equal(1, run.Deepest);
        Assert.Null(run.Quest);
        Assert.Throws<OperationCanceledException>(() => run.Visit(1, NoRedraw, stop.Token));
        Assert.Same(first, run.Visit(1, NoRedraw));

        var second = run.Visit(2, Respond);
        Assert.Equal(requests, second.Prizes.Select(p => p.Request));
        Assert.All(second.Prizes, p => Assert.Equal("fixture", p.DefinitionId));
        Assert.NotNull(second.Ghost);
        Assert.Same(second.Ghost, run.Quest);

        var third = run.Visit(3, Respond);
        var expected = SewerFloorGenerator.GeneratePlacement(seed, 3, ghostSpawned: true, Respond);
        Assert.Equal<EnemyPlacement>(expected.Enemies, third.Enemies);
        Assert.Equal<GroundItemSpec>(expected.Resources, third.Resources);
        Assert.Equal<PrizeResponse>(expected.Prizes, third.Prizes);
        Assert.Null(third.Ghost);
        Assert.Same(second, run.Visit(2, NoRedraw));
        Assert.Same(second.Ghost, run.Quest);
    }
}
