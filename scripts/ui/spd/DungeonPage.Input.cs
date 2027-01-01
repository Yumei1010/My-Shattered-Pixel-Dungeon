using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.simulation.buffs;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private GroundHeapSnapshot? _walkHeap;
    private int? _walkPickupId;
    private bool _walkStairs;
    private Key? _heldKey;
    private ActorId? _walkEnemy;
    private bool _resting;
    private Control _examinePrompt = null!;
    private Button _searchButton = null!;
    private Button _pauseButton = null!;
    private Button _backpackButton = null!;
    private Button? _heldButton;
    private Action? _heldAction, _suppressRelease;
    private PressDelay _holdDelay;
    public bool IsExamining { get; private set; }
    public bool IsResting => _resting;

    private bool CanAcceptMapInput() =>
        _initialized && _latestSnapshot is { IsGameOver: false, Hero.IsAlive: true }
        && !IsPresenting && !HasPendingIntentRequest && !HasPendingSuspendAfterSaveRequest
        && !HasPendingSuspendRunRequest && !HasPendingEndRunRequest && !HasModalOpen();

    public override void _Notification(int what)
    {
        if (_uiBuilt && (long)what is (NotificationWMWindowFocusOut or NotificationApplicationFocusOut or NotificationApplicationPaused))
        {
            _entryKey = null;
            CancelGestures();
        }
    }

    public override void _Input(InputEvent input)
    {
        if (!_uiBuilt) return;
        if (_picker != null && !HasModalOpen() && HandleInventorySelection(input)) return;
        if (_entry.Visible && input is InputEventKey key)
        {
            GetViewport().SetInputAsHandled();
            HandleEntryKey(key);
            return;
        }
        // 槽位的原生悬停提示可能先消费 ui_cancel，返回键要先交到当前地牢状态。
        var action = input is InputEventKey stroke ? DesktopBindings.Resolve(stroke.Keycode) : Key.None;
        if (input is InputEventKey { Pressed: true, Echo: false } && action == Key.Escape
            && _initialized && _latestSnapshot != null && !HasModalOpen() && !IsPresenting)
        {
            HandleDungeonKey((InputEventKey)input);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventKey move && Direction(action) != Vector2I.Zero)
        {
            if (!move.Pressed) { ReleaseDirection(action); return; }
            if (_directions.Count > 0 && !HasModalOpen())
            {
                if (!move.Echo) PressDirection(action);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (IsPresenting && !HasModalOpen() && input is InputEventKey or InputEventMouseButton or InputEventScreenTouch)
        {
            // 模拟鼠标被拦截后，原始触摸仍会送到按钮。松开和取消交还原控件。
            if (input is InputEventScreenTouch touch)
            {
                if (touch.Pressed && !touch.Canceled && (touch.DoubleTap || !CanPressPause(touch.Position)))
                    GetViewport().SetInputAsHandled();
                return;
            }
            // 只让菜单按钮接收完整手势。拖出时也交给原按钮释放鼠标捕获。
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } click &&
                (click.Pressed
                    ? !click.DoubleClick && CanPressPause(click.Position)
                    : _pauseButton.ButtonPressed))
            {
                if (click.Pressed) InterruptInput();
                return;
            }
            GetViewport().SetInputAsHandled();
            if (!input.IsPressed() || input.IsEcho()) return;
            var travelling = _resting || HasAutoWalkTarget || _directions.Count > 0;
            InterruptInput();
            if (action == Key.Space)
                SkipPresentation();
            else if (!travelling && action == Key.Escape &&
                     _latestSnapshot is { IsGameOver: false })
                OpenPauseMenu();
            return;
        }
        if (input is not InputEventMouseButton { Pressed: true } mouse) return;
        if (mouse.DoubleClick && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            // 放大镜的第二次点击属于搜索。地图只接受上一回合已结束的连续操作。
            if (mouse.ButtonIndex == MouseButton.Left && IsExamining && !HasModalOpen() &&
                _searchButton.GetGlobalRect().HasPoint(mouse.Position)) return;
            if (mouse.ButtonIndex == MouseButton.Left && !IsAimingMode && !IsExamining && !_resting &&
                !HasAutoWalkTarget && CanAcceptMapInput() && GetViewport().GuiGetHoveredControl() == _dungeonCanvas)
                return;
            _dungeonCanvas.CancelGesture();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (mouse.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
        {
            StopDirections();
            CancelPress();
            bool resting = _resting;
            CancelAutoWalk();
            if (resting) GetViewport().SetInputAsHandled();
        }
    }

    private bool CanPressPause(Vector2 position) =>
        _latestSnapshot is { IsGameOver: false } && _pauseButton.IsVisibleInTree() &&
        _pauseButton.GetGlobalRect().HasPoint(position);

    private void InterruptInput()
    {
        CancelGestures();
        EndExamine();
    }

    // 失焦和重排只废弃尚未完成的手势。已确认的查看模式仍消费下一次选格。
    private void CancelGestures()
    {
        ClearPressedState(_pauseButton);
        ClearPressedState(_backpackButton);
        StopDirections();
        ClearResume();
        CancelPress();
        CancelAutoWalk();
        _pressedProjection = null;
        if (IsInstanceValid(_dungeonCanvas)) _dungeonCanvas.CancelGesture();
    }

    private void OnCellMenu(int cell)
    {
        if (!CanAcceptMapInput() || _latestSnapshot is not { } snap) return;
        if (IsExamining) EndExamine();
        else ShowCellMenu(snap, cell);
    }

    private static GroundHeapSnapshot? HeapAt(DungeonViewSnapshot snap, int cell) =>
        snap.KnownHeaps.IsDefaultOrEmpty ? null : snap.KnownHeaps.FirstOrDefault(h => h.Cell == cell);

    private static GroundItemSnapshot? TopItem(DungeonViewSnapshot snap, int cell) =>
        HeapAt(snap, cell) != null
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
        ClearResume();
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

        // 打开容器和拾取物品是独立操作。有敌人时仍能打开未被占据的容器。
        _walkHeap = mob == null ? HeapAt(snap, target) : null;
        // 只记住点击时选定的物品。途中生成的掉落和脚下其他堆不能成为新目标。
        if (mob == null && !snap.VisibleMobs.Any(m => snap.Visible[m.Cell] && IsContextEnemy(m)))
        {
            _walkPickupId = TopItem(snap, target)?.ItemId;
            _walkStairs = Underfoot.StairAction(snap, target) != null;
        }
        _autoWalkTargetCell = target;
        AdvanceWalk(snap, target);
    }

    private void AdvanceWalk(DungeonViewSnapshot snap, int target)
    {
        if (_walkHeap is { } heap && snap.Size.AreAdjacent(snap.Hero.Cell, target))
            DispatchHeroIntent(HeroIntent.OpenHeap(snap.Depth, target, heap.Kind));
        else
            DispatchHeroIntent(HeroIntent.WalkTo(target), keepAutoWalk: true);
    }

    private void CheckWalkProgress(DungeonViewSnapshot? previous, DungeonViewSnapshot snap, bool damaged)
    {
        // Hero.checkVisibleMobs 和 Hero.add 只在敌人真正进入视野，或新中麻痹、眩晕时打断。
        // 飞镖标记在视野外也有怪物快照，不能因此漏掉之后的遭遇。
        if (previous == null || damaged || snap.Hero.PendingResurrection ||
            snap.Hero.Buffs.Any(b => b.Kind is BuffKind.Paralysis or BuffKind.Vertigo &&
                !previous.Hero.Buffs.Any(old => old.Kind == b.Kind)) ||
            snap.VisibleMobs.Any(m => snap.Visible[m.Cell] && IsContextEnemy(m) &&
                !previous.VisibleMobs.Any(p => p.ActorId == m.ActorId && previous.Visible[p.Cell] && IsContextEnemy(p))))
        {
            StopDirections();
            if (previous != null && !snap.Hero.PendingResurrection && _walkEnemy == null &&
                _walkHeap == null && _walkPickupId == null && _autoWalkTargetCell is { } target &&
                (target != snap.Hero.Cell || _walkStairs))
            {
                _resumeCell = target;
                _resumeStairs = _walkStairs;
            }
            CancelAutoWalk();
            return;
        }
        if (_resting)
        {
            // 原版在自然回复达到上限时唤醒。已满血时开始长休，仍可等到受伤、饥饿或发现敌人。
            bool recovered = previous.Hero.Hp < previous.Hero.MaxHp && snap.Hero.Hp >= snap.Hero.MaxHp;
            if (snap.VisibleMobs.Any(m => snap.Visible[m.Cell] && IsContextEnemy(m)) || recovered ||
                snap.Hero.HungerLevel >= snap.Hero.HungerStarvingThreshold ||
                snap.Hero.Buffs.Any(b => b.Kind == BuffKind.Paralysis))
                CancelAutoWalk();
        }
        else if (snap.Hero.Cell == previous.Hero.Cell ||
                 snap.Hero.Cell == _autoWalkTargetCell && _walkPickupId == null && !_walkStairs)
        {
            CancelAutoWalk();
        }
        else if (_walkEnemy is { } actor)
        {
            // Hero.actAttack 按目标身份追击。目标换格后重取坐标，不能攻击旧格的后来者。
            var enemy = snap.VisibleMobs.FirstOrDefault(m =>
                m.ActorId == actor && snap.Visible[m.Cell] && IsContextEnemy(m));
            if (enemy == null) CancelAutoWalk();
            else _autoWalkTargetCell = enemy.Cell;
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
            // 选定动作时判断敌情。恢复原换层动作后只复核楼梯是否合法。
            var stairs = _walkStairs ? Underfoot.StairAction(snap, target) : null;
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
        else AdvanceWalk(snap, target);
    }

    private bool BeginToolbarKey(Key key)
    {
        if (key is not (Key.Space or Key.Kp5 or Key.E or Key.F or Key.I)) return false;
        GetViewport().SetInputAsHandled();
        _heldKey = key;
        _holdDelay = new(PressDelay.HoldSeconds);
        _heldAction = key switch
        {
            Key.E => SearchNow,
            Key.I or Key.F => OpenQuickBag,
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

    // 格子负责分辨点按和长按，页面只协调地图输入、顶层窗口与全局打断。
    private bool CanUseInventory(MenuLayer? owner) => owner == null ? CanAcceptMapInput() :
        HasActiveViewSession && owner.IsVisibleInTree() && !owner.IsQueuedForDeletion() && !owner.Busy && MenuLayer.IsTop(owner);

    private void BeginSlotGesture(ItemSlotView slot, MenuLayer? owner)
    {
        CancelAutoWalk();
        CancelPress();
        if (!CanUseInventory(owner)) { slot.CancelGesture(); return; }
        HideItemHint();
        _holdOwner = owner;
        _heldButton = slot;
        _suppressRelease = slot.CancelGesture;
        slot.HighlightPress(HeldHighlight());
    }

    private void EndSlotGesture(ItemSlotView slot)
    {
        if (_heldButton == slot) CancelPress(released: true);
    }

    private void BindInventoryView(InventoryView view, Action<ItemSlotView, int> select,
        Action<ItemSlotView, int> hold, MenuLayer? owner = null)
    {
        view.GestureStarted += slot => BeginSlotGesture(slot, owner);
        view.GestureEnded += EndSlotGesture;
        view.ItemSelected += (slot, id) =>
        {
            if (CanUseInventory(owner)) select(slot, id);
        };
        view.ItemHeld += (slot, id) =>
        {
            if (!CanUseInventory(owner)) return;
            MenuDisplay.HeldFeedback();
            hold(slot, id);
        };
    }

    private void BindQuickBagGesture(ItemSlotView slot, Action<int> select, Action<int> hold, MenuLayer owner)
    {
        slot.GestureStarted += () => BeginSlotGesture(slot, owner);
        slot.GestureEnded += () => EndSlotGesture(slot);
        slot.ItemSelected += id =>
        {
            if (slot.CanInteract && slot.ItemId == id && CanUseInventory(owner)) select(id);
        };
        slot.ItemHeld += id =>
        {
            if (!slot.CanInteract || slot.ItemId != id || !CanUseInventory(owner)) return;
            MenuDisplay.HeldFeedback();
            hold(id);
        };
    }

    private void BindHold(Button button, Action click, Action hold, Func<bool>? canHold = null, MenuLayer? owner = null)
    {
        bool suppressClick = false;
        var baseImage = button.GetNodeOrNull<TextureRect>("Base");
        var glyph = button.GetNodeOrNull<TextureRect>("Glyph");
        Material? original = null;
        bool pressed = false;
        void Release()
        {
            if (!pressed) return;
            pressed = false;
            if (GodotObject.IsInstanceValid(baseImage)) baseImage!.SelfModulate = Colors.White;
            if (GodotObject.IsInstanceValid(glyph) && glyph!.Material == _heldHighlight) glyph.Material = original;
            original = null;
        }
        bool Enabled() => owner == null ? CanAcceptMapInput() :
            owner.IsVisibleInTree() && !owner.IsQueuedForDeletion() && !owner.Busy && !button.Disabled;
        button.ButtonDown += () =>
        {
            CancelAutoWalk();
            suppressClick = !Enabled();
            if (suppressClick) return;
            HideItemHint();
            _holdOwner = owner;
            _heldButton = button;
            _heldAction = canHold == null || canHold() ? () =>
            {
                MenuDisplay.HeldFeedback();
                hold();
            } : null;
            _suppressRelease = () => { suppressClick = true; Release(); };
            pressed = true;
            if (baseImage != null) baseImage.SelfModulate = new(1.4f, 1.4f, 1.4f);
            if (glyph != null)
            {
                original = glyph.Material;
                glyph.Material = HeldHighlight();
            }
            _holdDelay = new(PressDelay.HoldSeconds);
        };
        button.ButtonUp += () =>
        {
            Release();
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
            if (!suppressClick && Enabled()) click();
        };
    }

    private MenuLayer? _holdOwner;

    // 演出可能拦下长按后的松手，失焦也可能丢失它。原生按钮仍被按住时不会再次发出 ButtonDown。
    private static void ClearPressedState(Button? button)
    {
        if (!IsInstanceValid(button) || button is not { ButtonPressed: true, Disabled: false }) return;
        button.Disabled = true;
        button.Disabled = false;
    }

    private void CancelPress(bool released = false)
    {
        var button = _heldButton;
        var cancel = _suppressRelease;
        _suppressRelease = null;
        _heldAction = null;
        _heldButton = null;
        _holdOwner = null;
        _heldKey = null;
        if (released) return;
        // 先清空所有权，避免格子的 GestureEnded 重入本次取消。
        cancel?.Invoke();
        ClearPressedState(button);
    }

    private void UpdateToolbarInput(double delta)
    {
        if (_heldButton == null && _heldKey == null && !IsExamining && !_resting && !HasAutoWalkTarget && _pressedProjection == null) return;
        bool modalPress = _holdOwner != null;
        if (modalPress && (!IsInstanceValid(_holdOwner) || !_holdOwner!.IsVisibleInTree() || _holdOwner.Busy ||
            GetChildren().LastOrDefault(n => n is (SpdChromeWindow or MenuLayer) && !n.IsQueuedForDeletion()) != _holdOwner))
        {
            CancelPress();
            return;
        }
        if (!modalPress && HasModalOpen())
        {
            InterruptInput();
            return;
        }
        if (_heldAction == null || !_holdDelay.Advance(delta)) return;
        var action = _heldAction;
        CancelPress();
        if (modalPress || CanAcceptMapInput()) action();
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
        IsExamining = true;
        _examinePrompt.Show();
        LayoutPromptLog();
    }

    private void SearchNow()
    {
        EndExamine();
        CancelAimingMode();
        DispatchHeroIntent(HeroIntent.Search());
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
        if (!CancelSelection()) DispatchHeroIntent(HeroIntent.RestStep());
    }

    private void BeginRest()
    {
        if (CancelSelection() || !CanAcceptMapInput()) return;
        _resting = true;
        DispatchHeroIntent(HeroIntent.RestStep(), keepAutoWalk: true);
    }
}
