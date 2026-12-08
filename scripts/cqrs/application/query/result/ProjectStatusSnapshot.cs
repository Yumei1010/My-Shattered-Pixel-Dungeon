namespace MyShatteredPixelDungeon.scripts.cqrs.application.query.result;

public sealed record ProjectStatusSnapshot(string Milestone, bool GameplayAvailable, string NextMilestone);
