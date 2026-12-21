using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private int? _walkPickupId;
    private bool _walkStairs;
    private Key? _heldKey;
    private ActorId? _walkEnemy;
    private bool _resting;
    private Control _examinePrompt = null!;
    private Button _searchButton = null!;
    private Button? _heldButton;
    private Action? _heldAction, _suppressRelease;
    private double _holdTime;
    private const double HoldSeconds = .5;
    public bool IsExamining { get; private set; }
    public bool IsResting => _resting;

    private bool CanAcceptMapInput() =>
        _initialized && _latestSnapshot is { IsGameOver: false, Hero.IsAlive: true }
        && !IsPresenting && !HasPendingIntentRequest && !HasPendingSuspendAfterSaveRequest
        && !HasPendingSuspendRunRequest && !HasPendingEndRunRequest && !HasModalOpen();

    public override void _Notification(int what)
    {
        if (_uiBuilt && (long)what is (NotificationWMWindowFocusOut or NotificationApplicationFocusOut))
        {
            _entryKey = null;
            InterruptInput();
        }
    }

    public override void _Input(InputEvent input)
    {
        if (!_uiBuilt) return;
        if (_entry.Visible && input is InputEventKey key)
        {
            GetViewport().SetInputAsHandled();
            HandleEntryKey(key);
            return;
        }
        if (IsPresenting && !HasModalOpen() && input is InputEventKey or InputEventMouseButton)
        {
            GetViewport().SetInputAsHandled();
            if (!input.IsPressed() || input.IsEcho()) return;
            var travelling = _resting || HasAutoWalkTarget;
            InterruptInput();
            if (input is InputEventKey { Keycode: Key.Space })
                SkipPresentation();
            else if (!travelling && input is InputEventKey { Keycode: Key.Escape or Key.Backspace } &&
                     _latestSnapshot is { IsGameOver: false })
                OpenPauseMenu();
            return;
        }
        if (input is not InputEventMouseButton { Pressed: true } mouse) return;
        if (mouse.DoubleClick && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            // 放大镜的第二次点击属于搜索。其余双击不复用第一次的命中结果。
            if (mouse.ButtonIndex == MouseButton.Left && IsExamining && !HasModalOpen() &&
                _searchButton.GetGlobalRect().HasPoint(mouse.Position)) return;
            _dungeonCanvas.CancelGesture();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (mouse.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
        {
            CancelPress();
            bool resting = _resting;
            CancelAutoWalk();
            if (resting) GetViewport().SetInputAsHandled();
        }
    }

    private void InterruptInput()
    {
        CancelPress();
        CancelAutoWalk();
        EndExamine();
        _pressedProjection = null;
        if (IsInstanceValid(_dungeonCanvas)) _dungeonCanvas.CancelGesture();
    }

    private void OnCellMenu(int cell)
    {
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        if (IsExamining) EndExamine();
        else ShowCellMenu(snap, cell);
    }

    private bool TryMoveWithKey(Key key)
    {
        var (dx, dy) = key switch
        {
            Key.W or Key.Up or Key.Kp8 => (0, -1),
            Key.S or Key.Down or Key.Kp2 => (0, 1),
            Key.A or Key.Left or Key.Kp4 => (-1, 0),
            Key.D or Key.Right or Key.Kp6 => (1, 0),
            Key.Kp7 => (-1, -1),
            Key.Kp9 => (1, -1),
            Key.Kp1 => (-1, 1),
            Key.Kp3 => (1, 1),
            _ => (0, 0)
        };
        if (dx == 0 && dy == 0) return false;
        if (CancelSelection() || _latestSnapshot is not { } snap) return true;

        var origin = snap.Size.CellToPoint(snap.Hero.Cell);
        if (!snap.Size.ContainsPoint(origin.X + dx, origin.Y + dy)) return true;
        int cell = snap.Size.PointToCell(origin.X + dx, origin.Y + dy);
        // 安全的单件落格保留单步结算。遇敌或同格多件时，不能让 Step 连带收走整堆。
        if (TopItem(snap, cell) is { } top && (snap.VisibleMobs.Any(IsContextEnemy) ||
            snap.KnownItems.Any(i => i.Cell == cell && i.ItemId != top.ItemId)))
            BeginWalk(snap, cell);
        else
            DispatchHeroIntent(HeroIntent.Step(dx, dy));
        return true;
    }

    private static GroundItemSnapshot? TopItem(DungeonViewSnapshot snap, int cell) =>
        !snap.KnownHeaps.IsDefaultOrEmpty && snap.KnownHeaps.Any(h => h.Cell == cell)
            ? null : snap.KnownItems.LastOrDefault(i => i.Cell == cell && !i.Hidden);

    private bool TryTrample(DungeonViewSnapshot snap)
    {
        var cell = snap.Hero.Cell;
        if (!Underfoot.CanTrample(snap.Terrain[cell], Underfoot.HasPlant(snap, cell), snap.Hero.HeroClassId)
            || snap.Hero.Buffs.Any(b => b.Kind is BuffKind.Roots or BuffKind.Levitation))
            return false;
        DispatchHeroIntent(HeroIntent.MoveTo(snap.Hero.Cell));
        return true;
    }

    private void BeginWalk(DungeonViewSnapshot snap, int target)
    {
        var mob = snap.VisibleMobs.FirstOrDefault(m => m.Cell == target);
        if (mob != null && IsContextEnemy(mob))
        {
            if (!InAttackReach(snap, target))
            {
                _walkEnemy = mob.ActorId;
                _autoWalkTargetCell = target;
            }
            DispatchHeroIntent(HeroIntent.Attack(mob.ActorId, target), keepAutoWalk: true);
            return;
        }

        // 只记住点击时选定的物品。途中生成的掉落和脚下其他堆不能成为新目标。
        if (mob == null && !snap.VisibleMobs.Any(IsContextEnemy))
        {
            _walkPickupId = TopItem(snap, target)?.ItemId;
            _walkStairs = Underfoot.StairAction(snap, target) != null;
        }
        _autoWalkTargetCell = target;
        DispatchHeroIntent(HeroIntent.WalkTo(target), keepAutoWalk: true);
    }

    private void CheckWalkProgress(DungeonViewSnapshot? previous, DungeonViewSnapshot snap, bool damaged)
    {
        if (previous == null || damaged || snap.Hero.PendingResurrection ||
            snap.VisibleMobs.Any(m => IsContextEnemy(m) &&
                !previous.VisibleMobs.Any(p => p.ActorId == m.ActorId && IsContextEnemy(p))))
        {
            CancelAutoWalk();
            return;
        }
        if (_resting)
        {
            if (snap.VisibleMobs.Any(IsContextEnemy) || snap.Hero.Hp >= snap.Hero.MaxHp ||
                snap.Hero.HungerLevel >= snap.Hero.HungerStarvingThreshold ||
                snap.Hero.Buffs.Any(b => b.Kind == BuffKind.Paralysis))
                CancelAutoWalk();
        }
        else if (snap.Hero.Cell == previous.Hero.Cell ||
                 snap.Hero.Cell == _autoWalkTargetCell && _walkPickupId == null && !_walkStairs ||
                 _walkEnemy.HasValue && !snap.VisibleMobs.Any(m =>
                     m.ActorId == _walkEnemy && m.Cell == _autoWalkTargetCell && IsContextEnemy(m)))
        {
            CancelAutoWalk();
        }
        if (_resting || HasAutoWalkTarget) _autoWalkCooldown = AutoWalkStepInterval;
    }

    private void ContinueWalk(double delta)
    {
        if ((!_resting && !HasAutoWalkTarget) || HasPendingIntentRequest) return;
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap)
        {
            CancelAutoWalk();
            return;
        }
        _autoWalkCooldown -= (float)delta;
        if (_autoWalkCooldown > 0) return;
        if (_resting)
        {
            DispatchHeroIntent(HeroIntent.RestStep(), keepAutoWalk: true);
            return;
        }
        if (_autoWalkTargetCell is not { } target) return;
        if (AtAlchemyPot(snap, target))
        {
            CancelAutoWalk();
            TryOpenAlchemyPot(snap, target);
            return;
        }
        if (target == snap.Hero.Cell)
        {
            // 只有起步时选中的楼梯可自动换层。到达时再检查占用和敌情。
            var stairs = _walkStairs && !snap.VisibleMobs.Any(IsContextEnemy) ? Underfoot.StairAction(snap, target) : null;
            var selected = _walkPickupId;
            CancelAutoWalk();
            if (selected is { } id && TopItem(snap, target)?.ItemId == id)
                DispatchHeroIntent(HeroIntent.PickUp(target, id));
            else if (stairs != null)
                DispatchHeroIntent(stairs);
        }
        else if (_walkEnemy is { } id)
        {
            DispatchHeroIntent(HeroIntent.Attack(id, target), keepAutoWalk: !InAttackReach(snap, target));
        }
        else DispatchHeroIntent(HeroIntent.WalkTo(target), keepAutoWalk: true);
    }

    private bool BeginToolbarKey(Key key)
    {
        if (key is not (Key.Space or Key.Kp5 or Key.E or Key.F or Key.I)) return false;
        GetViewport().SetInputAsHandled();
        _heldKey = key;
        _holdTime = 0;
        _heldAction = key switch
        {
            Key.E => SearchNow,
            Key.Space or Key.Kp5 => BeginRest,
            _ => null
        };
        return true;
    }

    private void ReleaseToolbarKey(Key key)
    {
        if (_heldKey != key) return;
        GetViewport().SetInputAsHandled();
        CancelPress();
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        switch (key)
        {
            case Key.F or Key.I:
                ToggleInventory();
                break;
            case Key.E:
                ExamineOrSearch();
                break;
            case Key.Space or Key.Kp5:
                if (!CancelSelection() && !TryContextAction(false) && !TryTrample(snap)) WaitOnce();
                break;
        }
    }

    private void BindHold(Button button, Action click, Action hold)
    {
        bool suppressClick = false;
        button.ButtonDown += () =>
        {
            CancelAutoWalk();
            suppressClick = !CanAcceptMapInput();
            if (suppressClick) return;
            _heldButton = button;
            _heldAction = hold;
            _suppressRelease = () => suppressClick = true;
            _holdTime = 0;
        };
        button.ButtonUp += () =>
        {
            if (_heldButton == button) CancelPress(released: true);
        };
        button.MouseExited += () =>
        {
            if (_heldButton != button) return;
            suppressClick = true;
            CancelPress();
        };
        button.Pressed += () =>
        {
            if (!suppressClick && CanAcceptMapInput()) click();
        };
    }

    private void CancelPress(bool released = false)
    {
        if (!released) _suppressRelease?.Invoke();
        _suppressRelease = null;
        _heldAction = null;
        _heldButton = null;
        _heldKey = null;
    }

    private void UpdateToolbarInput(double delta)
    {
        if (_heldButton == null && _heldKey == null && !IsExamining && !_resting && !HasAutoWalkTarget && _pressedProjection == null) return;
        if (HasModalOpen())
        {
            InterruptInput();
            return;
        }
        if (_heldAction == null || (_holdTime += delta) < HoldSeconds) return;
        var action = _heldAction;
        CancelPress();
        if (CanAcceptMapInput()) action();
    }

    private void EndExamine()
    {
        if (!IsExamining) return;
        IsExamining = false;
        _examinePrompt.Hide();
        LayoutPromptLog();
    }

    private void ExamineOrSearch()
    {
        if (!CanAcceptMapInput()) return;
        if (IsAimingMode) { CancelAimingMode(); return; }
        if (IsExamining) { SearchNow(); return; }
        CancelAutoWalk();
        SpdUiAudio.PlayClick(this);
        IsExamining = true;
        _examinePrompt.Show();
        LayoutPromptLog();
    }

    private void SearchNow()
    {
        EndExamine();
        CancelAimingMode();
        Act(HeroIntent.Search());
    }

    private bool CancelSelection()
    {
        if (!IsExamining && !IsAimingMode) return false;
        EndExamine();
        CancelAimingMode();
        return true;
    }

    private void WaitOnce()
    {
        if (!CancelSelection()) Act(HeroIntent.RestStep());
    }

    private void BeginRest()
    {
        if (CancelSelection() || !CanAcceptMapInput()) return;
        _resting = true;
        DispatchHeroIntent(HeroIntent.RestStep(), keepAutoWalk: true);
    }
}
