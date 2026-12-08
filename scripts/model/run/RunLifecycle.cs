namespace MyShatteredPixelDungeon.scripts.model.run;

public enum RunLifecycle
{
    NoRun = 0,
    Starting = 1,
    Active = 2,
    Transitioning = 3,
    Ended = 4,
    Faulted = 5
}
