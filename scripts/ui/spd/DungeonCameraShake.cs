// SPD 4.0.3 (0fbf411d), Goo.attackProc, RockfallTrap, WandOfLightning, PixelScene.shake, Camera.update. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed class DungeonCameraShake
{
    // 每帧取样仅消耗画布自己的随机流。
    private readonly Random _noise = new();
    private float _magnitude, _duration, _remaining;
    public float Amplitude => _remaining > 0 ? _magnitude * (_remaining / _duration) : 0;
    public (float X, float Y) Offset { get; private set; }

    public void Observe(DungeonFeedbackEvent cue, int heroCell, TrapKind? visibleTrap, int strength)
    {
        switch (cue.Kind)
        {
            case DungeonFeedbackKind.MobAttackHit when cue.IsGooSlam:
                Start(3, .2f);
                break;
            case DungeonFeedbackKind.TrapTriggered when visibleTrap == TrapKind.Rockfall:
                Start(3, .7f);
                break;
            case DungeonFeedbackKind.WandZapped when cue.Label == ItemDefinitionId.WandLightning &&
                cue.TargetCell == heroCell && cue.SourceCell != heroCell:
                Start(2, .3f);
                break;
        }

        void Start(float magnitude, float duration)
        {
            _magnitude = magnitude * Math.Clamp(strength, 0, 4);
            _duration = _remaining = duration;
            if (_magnitude == 0) Clear();
        }
    }

    public void Advance(float dt)
    {
        if (_remaining <= 0) return;
        _remaining -= dt;
        if (_remaining <= 0)
        {
            Clear();
            return;
        }
        float scale = Amplitude;
        Offset = ((2 * _noise.NextSingle() - 1) * scale, (2 * _noise.NextSingle() - 1) * scale);
    }

    public void Clear()
    {
        _remaining = 0;
        Offset = default;
    }
}
