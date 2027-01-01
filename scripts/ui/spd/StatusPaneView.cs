using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class StatusPaneView : Control
{
    [Signal] public delegate void HeroRequestedEventHandler();
    private const int StatusBarFullWidth = 128;
    private TextureRect _hpBar = null!;
    private Label _hpLabel = null!;
    private TextureRect _expBar = null!;
    private Label _expLabel = null!;
    private Label _levelBadge = null!;
    private TextureRect _shieldBar = null!;
    private TextureRect _incomingDamageBar = null!;
    internal string ExperienceText => _expLabel.Text;
    private float _dialAngle, _turnSweep;
    private TextureRect _busyIndicator = null!;
    private Polygon2D _turnCounter = null!;
    internal bool Busy => _busyIndicator.Visible;

    internal void Bind()
    {
        _levelBadge = GetNode<Label>("LevelLabel");
        _hpBar = GetNode<TextureRect>("HpBar");
        _hpLabel = GetNode<Label>("HpLabel");
        _expBar = GetNode<TextureRect>("ExpBar");
        _expLabel = GetNode<Label>("ExpLabel");
        _hpLabel.Modulate = new Color(1, 1, 1, .6f);
        _expLabel.Modulate = new Color(1, 1, .667f, .6f);
        _shieldBar = GetNode<TextureRect>("ShieldBar");
        MoveChild(_shieldBar, _hpBar.GetIndex());
        _incomingDamageBar = GetNode<TextureRect>("IncomingDamage");
        _incomingDamageBar.Texture = _hpBar.Texture;
        _busyIndicator = GetNode<TextureRect>("TurnDial/BusyIndicator");
        _turnCounter = GetNode<Polygon2D>("TurnDial/Counter");
        GetNode<Button>("HeroStatusButton").Pressed += () => EmitSignal(SignalName.HeroRequested);
    }

    internal void ShowExperience(int experience, int max, int level)
    {
        var ratio = Math.Clamp(experience / (float)Math.Max(1, max), 0f, 1f);
        _expBar.Size = new(StatusBarFullWidth * ratio, 7f);
        _expLabel.Text = $"{experience}/{max}";
        _levelBadge.Text = $"lv. {level}";
    }

    internal void ShowHealth(HeroVitals hero, long incoming)
    {
        long shield = hero.Shield;
        _shieldBar.Visible = shield > 0;
        float unit = StatusBarFullWidth / (float)Math.Max(1, Math.Max(hero.MaxHp, hero.Hp + shield));
        _shieldBar.Size = new((hero.Hp + shield) * unit, 9);
        _hpBar.Size = new(hero.Hp * unit, 9);
        var width = Math.Min(hero.Hp + shield, incoming) * unit;
        _incomingDamageBar.Visible = width > 0;
        _incomingDamageBar.Position = _hpBar.Position + new Vector2(_shieldBar.Size.X - width, 0);
        _incomingDamageBar.Size = new(width, 9);
        _hpLabel.Text = shield > 0 ? $"{hero.Hp}+{shield}/{hero.MaxHp}" : $"{hero.Hp}/{hero.MaxHp}";
    }

    // SPD 4.0.3 StatusPane、BusyIndicator、CircleArc。转速用画面时间，扇形只看模拟时间。
    internal void TickTurnDial(float delta, bool busy, bool presenting, float now)
    {
        _dialAngle = (_dialAngle + Mathf.Tau * 2 * delta) % Mathf.Tau;
        _busyIndicator.Visible = busy;
        if (_busyIndicator.Visible) _busyIndicator.Rotation = _dialAngle;

        // 反击等动作结束前，保留出手时的扇形。半回合剩余时仍能看到左半圆。
        if (presenting) return;
        float sweep = (1f - now % 1f) % 1f;
        if (_turnSweep == sweep) return;
        _turnSweep = sweep;
        _turnCounter.Visible = sweep > 0;
        if (!_turnCounter.Visible) return;
        const int segments = 18;
        var points = new Vector2[segments + 2];
        for (int i = 0; i <= segments; i++)
            points[i + 1] = Vector2.Up.Rotated(-Mathf.Tau * sweep * (segments - i) / segments) * 4.25f;
        _turnCounter.Polygon = points;
    }
}
