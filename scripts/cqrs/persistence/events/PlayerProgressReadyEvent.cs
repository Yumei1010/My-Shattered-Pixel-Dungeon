using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.model.run;

namespace MyShatteredPixelDungeon.scripts.cqrs.persistence.events;

public sealed record PlayerProgressReadyEvent(RequestId RequestId, RunId? RunId, PlayerProgress Progress, string? Diagnostic);
