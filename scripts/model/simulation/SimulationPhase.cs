namespace MyShatteredPixelDungeon.scripts.model.simulation;

public enum SimulationPhase
{
    Stopped = 0,
    Running = 1,
    AwaitingInput = 2,
    AwaitingPresentation = 3,
    Faulted = 4
}
