using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 第三键只在前两键之一松开后补位。按键重复事件不驱动步数。
    private readonly List<Key> _directions = new(3);
    private PressDelay _directionDelay;
    private bool _releaseGrace;
    private int _lastKeyCell = -1;
    private int? _resumeCell;
    private bool _resumeStairs;
    private bool _resumingTravel;
    private Button _resumeTag = null!;

    private static Vector2I Direction(Key key) => key switch
    {
        Key.W or Key.Up or Key.Kp8 => Vector2I.Up,
        Key.S or Key.Down or Key.Kp2 => Vector2I.Down,
        Key.A or Key.Left or Key.Kp4 => Vector2I.Left,
        Key.D or Key.Right or Key.Kp6 => Vector2I.Right,
        Key.Kp7 => new(-1, -1),
        Key.Kp9 => new(1, -1),
        Key.Kp1 => new(-1, 1),
        Key.Kp3 => new(1, 1),
        _ => Vector2I.Zero
    };

    private static double DirectionDelay => MenuDisplay.MovementSensitivity switch
    {
        0 => double.PositiveInfinity, 1 => .13, 2 => .09, 4 => .03, _ => .06
    };

    private void StopDirections()
    {
        _directions.Clear();
        _lastKeyCell = -1;
        _directionDelay = default;
        _releaseGrace = false;
    }

    private void PressDirection(Key key)
    {
        if (_directions.Contains(key) || CancelSelection()) return;
        if (_directions.Count == 0)
        {
            _directionDelay = new(DirectionDelay);
            _releaseGrace = false;
        }
        if (_directions.Count < 3) _directions.Add(key);
        else _directions[2] = key;
        _lastKeyCell = -1;
    }

    private void ReleaseDirection(Key key)
    {
        if (!_directions.Remove(key)) return;
        GetViewport().SetInputAsHandled();
        if (_directionDelay.Pending && !_releaseGrace) MoveFromKeys(Direction(key));
        if (_directions.Count == 0) StopDirections();
        else
        {
            _releaseGrace = true;
            _directionDelay = new(DirectionDelay);
        }
    }

    private void TickDirections(double delta)
    {
        if (_directions.Count == 0) return;
        if (HasModalOpen()) { StopDirections(); return; }
        if (_directionDelay.Advance(delta) && !HasAutoWalkTarget) MoveFromKeys(Vector2I.Zero);
    }

    private void MoveFromKeys(Vector2I direction)
    {
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        for (var i = 0; i < Math.Min(2, _directions.Count); i++)
            direction += Direction(_directions[i]);
        if (direction == Vector2I.Zero) return;
        int dx = Math.Sign(direction.X), dy = Math.Sign(direction.Y);
        var origin = snap.Size.CellToPoint(snap.Hero.Cell);
        if (!snap.Size.ContainsPoint(origin.X + dx, origin.Y + dy)) return;
        int cell = snap.Size.PointToCell(origin.X + dx, origin.Y + dy);
        if (cell == _lastKeyCell) return;
        _lastKeyCell = cell;
        ClearResume();
        if (TopItem(snap, cell) is { } top && (snap.VisibleMobs.Any(IsContextEnemy) ||
            snap.KnownItems.Any(i => i.Cell == cell && i.ItemId != top.ItemId)))
            BeginWalk(snap, cell);
        else
            DispatchHeroIntent(HeroIntent.Step(dx, dy));
    }

    private void ClearResume()
    {
        _resumeCell = null;
        _resumeStairs = false;
        _resumeTag?.Hide();
    }

    private bool ResumeTravel()
    {
        if (!CanUseTag() || _resumeCell is not { } target || _latestSnapshot is not { } snap) return false;
        bool stairs = _resumeStairs;
        ClearResume();
        if (!snap.Size.ContainsCell(target) || !snap.Visited[target] && !snap.Visible[target] ||
            snap.VisibleMobs.Any(m => m.Cell == target) ||
            stairs && Underfoot.StairAction(snap, target) == null) return false;
        // 恢复原动作，不重新解析成途中出现的拾取或攻击。
        if (target == snap.Hero.Cell)
        {
            if (!stairs) return false;
            DispatchHeroIntent(Underfoot.StairAction(snap, target)!);
            return true;
        }
        _autoWalkTargetCell = target;
        _walkStairs = stairs;
        _resumingTravel = true;
        DispatchHeroIntent(HeroIntent.WalkTo(target), keepAutoWalk: true);
        return true;
    }
}
