using MyShatteredPixelDungeon.scripts.model.run;
using MyShatteredPixelDungeon.scripts.model.simulation;

namespace MyShatteredPixelDungeon.scripts.cqrs.run;

/// <summary>
/// 动作完成/取消等与具体动作绑定的请求信封；不将 ActionId 混入无关查询。
/// </summary>
public sealed record RunActionRequestContext
{
    public required RunRequestContext Request { get; init; }
    public required ActionId ActionId { get; init; }

    public RunId RunId => Request.RunId;
    public RequestId RequestId => Request.RequestId;
    public bool IsValid => Request is not null && Request.IsValid && ActionId.IsValid;

    public static RunActionRequestContext Create(RunId runId, RequestId requestId, ActionId actionId)
    {
        if (!actionId.IsValid)
            throw new ArgumentException("A valid ActionId is required.", nameof(actionId));

        return new RunActionRequestContext
        {
            Request = RunRequestContext.Create(runId, requestId),
            ActionId = actionId
        };
    }
}
