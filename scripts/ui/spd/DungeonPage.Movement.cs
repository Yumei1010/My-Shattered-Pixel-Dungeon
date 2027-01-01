using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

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

    // 连续步行时，异步命令间的空隙不构成一次停步。接近交互目标后及时收步。
    private bool ContinuingJourney => _latestSnapshot is { } view &&
        (_autoWalkTargetCell is { } target
            ? target != view.Hero.Cell && (_walkEnemy == null ||
               view.Size.ChebyshevDistance(view.Hero.Cell, target) > view.Hero.WeaponReach)
              && (_walkHeap == null || !view.Size.AreAdjacent(view.Hero.Cell, target))
            : _directions.Count > 0 && !_directionDelay.Pending);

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
        // Hero.handle 同样用出发时的敌情选择拾取或换层。抵达后还要复核物品和楼梯。
        if (HeapAt(snap, cell) != null || TopItem(snap, cell) != null || Underfoot.StairAction(snap, cell) != null)
            BeginWalk(snap, cell);
        else
            DispatchHeroIntent(HeroIntent.Step(dx, dy));
    }

    private (RequestId Request, DungeonViewSnapshot State, int Cell)? _jumpCandidate;

    // SPD 4.0.3 (0fbf411d) levels/features/Chasm.heroJump. GPL-3.0-or-later.
    private void ConfirmJump(DungeonViewSnapshot snap, int target)
    {
        StopDirections();
        _resumeCell = target;
        _resumeStairs = false;
        _resumeTag.Show();
        const string key = "levels.features.chasm.";
        var layer = MenuLayer.Open(this, "JumpConfirm");
        var panel = InventoryDialog(layer, "jump", 152, 86, centerOnScreen: true);
        panel.GetNode<TextureRect>("Icon").Texture = SpdUiAtlas.CreateAtlas(
            GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png"), 176, 16, 16, 16);
        FitTitle(panel.GetNode<Label>("Title"), T(key + "chasm"));
        var body = BindBody(panel.GetNode<RichTextLabel>("Description"), T(key + "jump"));
        body.Position = new(6, 24);
        body.Size = new(140, 10);
        int y = 27 + body.GetContentHeight();
        panel.Size = new(152, y + 45);
        Btn(panel, "JumpYes", T(key + "yes"), 6, y, 140, 18, () =>
        {
            if (layer.Busy || layer.IsQueuedForDeletion() || !MenuLayer.IsTop(layer)) return;
            layer.Close();
            if (!ReferenceEquals(snap, _latestSnapshot) || !CanAcceptMapInput()) return;
            ClearResume();
            DispatchHeroIntent(HeroIntent.Jump(snap.Depth, snap.Hero.Cell, target));
        }, "red_button");
        Btn(panel, "JumpNo", T(key + "no"), 6, y + 20, 140, 18, layer.Close, "red_button");
        // 防止触发窗口的重复点击或松键立即确认。
        layer.Busy = true;
        layer.GetTree().CreateTimer(.2).Timeout += () =>
        {
            if (IsInstanceValid(layer) && !layer.IsQueuedForDeletion()) layer.Busy = false;
        };
    }

    private void ClearResume()
    {
        _resumeCell = null;
        _resumeStairs = false;
        _resumeTag?.Hide();
    }

    // 迷雾中的终点可以紧邻已知路线。这里只看已知范围，实际走法仍由寻路系统判定。
    private static bool TouchesKnownMap(DungeonViewSnapshot snap, int target)
    {
        var point = snap.Size.CellToPoint(target);
        for (int y = point.Y - 1; y <= point.Y + 1; y++)
        for (int x = point.X - 1; x <= point.X + 1; x++)
        {
            if (!snap.Size.ContainsPoint(x, y)) continue;
            int cell = snap.Size.PointToCell(x, y);
            if (snap.Visible[cell] || snap.Visited[cell]) return true;
        }
        return false;
    }

    private bool ResumeTravel()
    {
        if (!CanUseTag() || _resumeCell is not { } target || _latestSnapshot is not { } snap) return false;
        bool stairs = _resumeStairs;
        ClearResume();
        if (!snap.Size.ContainsCell(target) || !TouchesKnownMap(snap, target) ||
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
