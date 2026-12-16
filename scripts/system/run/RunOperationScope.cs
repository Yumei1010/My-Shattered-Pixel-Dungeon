namespace MyShatteredPixelDungeon.scripts.system.run;

public sealed class RunOperationScope
{
    public string CurrentStage { get; private set; } = "validate";
    public bool HasMutatedState { get; private set; }

    public void EnterStage(string stageName)
    {
        if (string.IsNullOrWhiteSpace(stageName))
            throw new ArgumentException("Stage name must not be empty.", nameof(stageName));

        CurrentStage = stageName;
    }

    internal T ExecuteInPlace<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch
        {
            MarkMutated();
            throw;
        }
    }

    public void MarkMutated(string? stageName = null)
    {
        if (!string.IsNullOrWhiteSpace(stageName))
            CurrentStage = stageName;

        HasMutatedState = true;
    }
}
