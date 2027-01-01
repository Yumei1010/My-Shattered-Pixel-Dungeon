namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal struct PressDelay(double seconds)
{
    public const double HoldSeconds = .5;
    private double _remaining = seconds;
    private bool _firstFrame = true;

    public readonly bool Pending => _remaining > 0;

    public bool Advance(double delta)
    {
        // 按下当帧的 delta 属于上一帧。按下后的耗时由下一次更新统一结算。
        if (_firstFrame) _firstFrame = false;
        else _remaining -= delta;
        return !Pending;
    }
}
