using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class ContextActionsView : VBoxContainer
{
    private Button _attackTag = null!;
    private Button _lootTag = null!;
    private Color _attackBase;
    private float _attackFlash;

    public override void _Ready()
    {
        _attackTag = GetNode<Button>("AttackButton");
        _lootTag = GetNode<Button>("LootButton");
        _attackBase = _attackTag.SelfModulate;
        Art(GetNode<Button>("ResumeButton"), "icons/arrow", 7, 6, 11);
    }

    internal void FlashTarget(bool active)
    {
        _attackFlash = active ? .5f : 0;
        _attackTag.SelfModulate = active ? Colors.White : _attackBase;
    }

    internal void StopFlash() => _attackFlash = 0;

    internal void Dim(bool busy)
    {
        var tint = new Color(1, 1, 1, busy ? .3f : 1f);
        _attackTag.GetNode<TextureRect>("Glyph").SelfModulate = tint;
        _lootTag.GetNode<TextureRect>("Glyph").SelfModulate = tint;
        _lootTag.GetNode<Label>("Quantity").SelfModulate = tint;
    }

    internal void Tick(float dt)
    {
        if (_attackFlash <= 0) return;
        _attackFlash = Math.Max(0, _attackFlash - dt);
        _attackTag.SelfModulate = _attackBase.Lerp(Colors.White, 2f * _attackFlash);
    }
}
