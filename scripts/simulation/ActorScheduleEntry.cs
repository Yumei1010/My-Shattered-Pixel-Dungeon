using MyShatteredPixelDungeon.scripts.model.actor;

namespace MyShatteredPixelDungeon.scripts.simulation;

public readonly record struct ActorScheduleEntry(
    ActorId ActorId,
    float Time,
    int Priority,
    long RegistrationOrder,
    bool Active);
