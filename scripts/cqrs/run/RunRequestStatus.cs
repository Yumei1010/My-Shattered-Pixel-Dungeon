namespace MyShatteredPixelDungeon.scripts.cqrs.run;

public enum RunRequestStatus
{
    Accepted = 0,
    Rejected = 1,
    Cancelled = 2,
    Faulted = 3
}
