using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.pathfinding;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private Button _actionTag = null!;
    private Button _attackTag = null!, _lootTag = null!, _dangerTag = null!;
    private TextureRect _shieldBar = null!;
    private TextureRect _incomingDamageBar = null!;
    private float _portraitHealth = 1f;
    private MobSnapshot? _attackTarget;
    private Color _attackBase;
    private float _attackFlash;
    private bool _tagsBusy;
    private ActorId? _lastAimTarget;
    private int _enemyIndex;
    private DungeonViewSnapshot? _pressedProjection;

    private void BindContextActions()
    {
        var status = _hud.GetNode<Control>("StatusPane");
        _shieldBar = status.GetNode<TextureRect>("ShieldBar");
        status.MoveChild(_shieldBar, _hpBar.GetIndex());
        _incomingDamageBar = new TextureRect
        {
            Name = "IncomingDamage", Texture = _hpBar.Texture, SelfModulate = new Color(0, 0, 0, .25f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore
        };
        status.AddChild(_incomingDamageBar);
        status.MoveChild(_incomingDamageBar, _hpBar.GetIndex() + 1);
        foreach (var button in new[] { status.GetNode<Button>("HeroStatusButton"), _hud.GetNode<Button>("HeroBarsButton") })
        {
            button.Pressed += OpenHudHero;
        }
        BindJournalHud();

        _attackTag = BindTag("Dock/ContextActions/AttackButton", () => TryContextAction(true));
        _attackBase = _attackTag.SelfModulate;
        _lootTag = BindTag("Dock/ContextActions/LootButton", () => TryContextAction(false));
        _resumeTag = BindTag("Dock/ContextActions/ResumeButton", ResumeTravel);
        MenuWidgets.Art(_resumeTag, "icons/arrow", 7, 6, 11);
        _actionTag = BindTag("Dock/ContextActions/ActionButton", TryQuickAction);
        _dangerTag = BindTag("DangerButton", CycleVisibleEnemy);
    }

    private Button BindTag(string path, Func<bool> activate)
    {
        var button = _hud.GetNode<Button>(path);
        var color = button.SelfModulate;
        button.ButtonDown += () =>
        {
            _pressedProjection = CanUseTag(button) ? _latestSnapshot : null;
            if (_pressedProjection == null) return;
            if (button == _attackTag) _attackFlash = 0;
            button.SelfModulate = new Color(color.R * 1.5f, color.G * 1.5f, color.B * 1.5f);
        };
        button.ButtonUp += () => button.SelfModulate = color;
        button.Pressed += () =>
        {
            // 按住期间换层、目标移动或轮到另一只敌人时，松开不得改投新目标。
            if (_pressedProjection != null && ReferenceEquals(_pressedProjection, _latestSnapshot))
                activate();
            _pressedProjection = null;
        };
        return button;
    }

    // AttackIndicator.enable 只调低图像不透明度，保留底板位置，长按期间禁止改投。
    private void DimContextTags(bool busy)
    {
        if (_tagsBusy == busy) return;
        _tagsBusy = busy;
        if (busy) _pressedProjection = null;
        var tint = new Color(1, 1, 1, busy ? .3f : 1f);
        _attackTag.GetNode<TextureRect>("Glyph").SelfModulate = tint;
        _lootTag.GetNode<TextureRect>("Glyph").SelfModulate = tint;
        _lootTag.GetNode<Label>("Quantity").SelfModulate = tint;
    }

    private void TickAttackTag(float dt)
    {
        DimContextTags(IsPresenting || HasPendingIntentRequest);
        if (_attackFlash <= 0) return;
        _attackFlash = Math.Max(0, _attackFlash - dt);
        _attackTag.SelfModulate = _attackBase.Lerp(Colors.White, 2f * _attackFlash);
    }

    private void OpenHudHero()
    {
        if (_latestSnapshot == null || HasModalOpen() || HasPendingIntentRequest) return;
        _dungeonCanvas.RecenterOnHero();
        OpenHeroStatusModal();
    }

    private void OpenHudJournal()
    {
        if (_latestSnapshot == null || HasModalOpen() || HasPendingIntentRequest) return;
        CancelAutoWalk();
        OpenJournalModal();
    }

    private bool CanUseTag(Button? button = null) => CanAcceptMapInput() && !IsExamining &&
        (!IsAimingMode || button == _actionTag && _artifactAim == ArtifactAction.GuidingLight &&
            _aimSlot != null && _aimEnemy != null && _latestSnapshot is { } snapshot &&
            QuickTome(snapshot.Hero) is { Artifact.QuickSpell: ArtifactAction.GuidingLight } tome && tome.ItemId == _aimingItemId);

    private bool TryContextAction(bool attack)
    {
        if (!CanUseTag() || !(attack ? _attackTag : _lootTag).IsVisibleInTree()) return false;
        if (_latestSnapshot is not { } snap) return false;
        if (attack)
        {
            if (_attackTarget is not { } target) return false;
            DispatchHeroIntent(HeroIntent.Attack(target.ActorId, target.Cell));
        }
        else if (TopItem(snap, snap.Hero.Cell) is { } item)
            DispatchHeroIntent(HeroIntent.PickUp(item.Cell, item.ItemId));
        else if (HeapAt(snap, snap.Hero.Cell) is { } heap)
            DispatchHeroIntent(HeroIntent.OpenHeap(snap.Depth, heap.Cell, heap.Kind));
        else return false;
        return true;
    }

    private void ResetContextActions()
    {
        _attackTarget = null;
        _attackFlash = 0;
        _lastAimTarget = null;
        _pressedProjection = null;
        _enemyIndex = 0;
        _dangerTag?.Hide();
        _attackTag?.Hide();
        _lootTag?.Hide();
        _actionTag?.Hide();
        ClearResume();
    }

    private void RefreshAimTarget(DungeonViewSnapshot? previous, DungeonViewSnapshot snap,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        if (previous == null || previous.RunId != snap.RunId || previous.FloorId != snap.FloorId)
        {
            _lastAimTarget = null;
            return;
        }

        // 命中格属于行动前的投影。敌人行动后可能换格，只按身份在新投影中追踪。
        foreach (var hit in feedback)
        {
            if ((!hit.IsRapierLunge && hit.SourceCell != previous.Hero.Cell) || hit.Kind is not (DungeonFeedbackKind.HeroAttackHit
                    or DungeonFeedbackKind.HeroAttackMiss or DungeonFeedbackKind.HeroSurpriseHit)) continue;
            _lastAimTarget = previous.VisibleMobs.FirstOrDefault(m => m.Cell == hit.TargetCell && IsContextEnemy(m))?.ActorId;
            break;
        }
        if (_lastAimTarget is { } id && !snap.VisibleMobs.Any(m =>
                m.ActorId == id && snap.Visible[m.Cell] && IsContextEnemy(m)))
            _lastAimTarget = null;
    }

    private void RefreshContextActions(DungeonViewSnapshot snap)
    {
        RefreshHealth(snap.Hero.Vitals);
        RefreshExperience(snap.Hero);
        if (snap.IsGameOver || !snap.Hero.IsAlive)
        {
            ResetContextActions();
            return;
        }

        int count = snap.VisibleMobs.Count(IsContextEnemy);
        _dangerTag.Visible = count > 0;
        _dangerTag.GetNode<Label>("Count").Text = count.ToString();
        if (count == 0) _enemyIndex = 0;
        SetAttackTarget(FindAttackTarget(snap));
        _dungeonCanvas.HealthTarget = count > 0 ? _lastAimTarget ?? FindProjectileTarget(snap)?.ActorId : null;
        RefreshLootTag(snap);
        _resumeTag.Visible = _resumeCell.HasValue;
        var tome = QuickTome(snap.Hero);
        _actionTag.Visible = tome != null;
        if (tome != null)
        {
            var spell = tome.Artifact!.QuickSpell;
            var icon = spell switch
            {
                ArtifactAction.HolyWeapon => "holy_weapon",
                ArtifactAction.HolyWard => "holy_ward",
                _ => "guiding_light"
            };
            _actionTag.GetNode<TextureRect>("Glyph").Texture =
                GD.Load<Texture2D>($"res://resource/art/hero_icons/{icon}_action.tres");
            SetHudHint(_actionTag, SpellName(spell) + DesktopBindings.Hint("tag_action"));
        }
    }

    private bool CycleVisibleEnemy()
    {
        if (!CanUseTag() || _latestSnapshot is not { } snap) return false;
        var enemies = snap.VisibleMobs.Where(IsContextEnemy).ToArray();
        if (enemies.Length == 0) return false;
        CancelAutoWalk();
        _enemyIndex = (_enemyIndex + 1) % enemies.Length;
        var target = enemies[_enemyIndex];
        _lastAimTarget = _dungeonCanvas.HealthTarget = target.ActorId;
        _dungeonCanvas.FollowEnemy(target);
        if (snap.Visible[target.Cell] && InAttackReach(snap, target.Cell)) SetAttackTarget(target);
        return true;
    }

    private void SetAttackTarget(MobSnapshot? target)
    {
        if (_attackTarget?.ActorId != target?.ActorId)
        {
            _pressedProjection = null;
            _attackFlash = target == null ? 0 : .5f;
            _attackTag.SelfModulate = target == null ? _attackBase : Colors.White;
        }
        _attackTag.Visible = target != null;
        if (target != null && (_attackTarget?.Kind != target.Kind || _attackTarget.Variant != target.Variant))
        {
            _attackTag.GetNode<TextureRect>("Glyph").Texture = MobPortrait(target, _latestSnapshot?.Hero);
        }
        _attackTarget = target;
        if (target != null)
            SetHudHint(_attackTag, $"{MenuWidgets.T("windows.wndkeybindings.tag_attack")} {target.NameZh}" + DesktopBindings.Hint("tag_attack"));
    }

    private void RefreshLootTag(DungeonViewSnapshot snap)
    {
        var cell = snap.Hero.Cell;
        var heap = HeapAt(snap, cell);
        var item = TopItem(snap, cell);
        _lootTag.Visible = heap != null || item != null;
        if (!_lootTag.Visible) return;
        _lootTag.GetNode<TextureRect>("Glyph").Texture = SpdUiAtlas.GetItemSprite(
            heap != null ? GroundHeapCatalog.GetSpriteRect(heap.Kind) : item!.SpriteRect);
        _lootTag.GetNode<Label>("Quantity").Text = item is { Quantity: > 1 } ? item.Quantity.ToString() : "";
        SetHudHint(_lootTag, $"{MenuWidgets.T("windows.wndkeybindings.tag_loot")} {heap?.NameZh ?? ItemName(item!.DefinitionId, item.DisplayNameZh)}" + DesktopBindings.Hint("tag_loot"));
    }

    private void RefreshHealth(HeroVitals hero)
    {
        long shield = hero.Shield;
        _shieldBar.Visible = shield > 0;
        float unit = StatusBarFullWidth / (float)Math.Max(1, Math.Max(hero.MaxHp, hero.Hp + shield));
        _shieldBar.Size = new((hero.Hp + shield) * unit, 9);
        _hpBar.Size = new(hero.Hp * unit, 9);
        _portraitHealth = hero.Hp / (float)Math.Max(1, hero.MaxHp);
        // 预估损失从护盾最右端向左覆盖，最大值与血条共用同一比例。
        long incoming = 0;
        if (_latestSnapshot?.Hero is { } actor)
        {
            incoming = actor.DeferredDamage;
            foreach (var buff in actor.Buffs.AsSpan()) incoming += buff.EstimatedDamage;
        }
        var width = Math.Min(hero.Hp + shield, incoming) * unit;
        _incomingDamageBar.Visible = width > 0;
        _incomingDamageBar.Position = _hpBar.Position + new Vector2(_shieldBar.Size.X - width, 0);
        _incomingDamageBar.Size = new(width, 9);
        _hpLabel.Text = shield > 0 ? $"{hero.Hp}+{shield}/{hero.MaxHp}" : $"{hero.Hp}/{hero.MaxHp}";
    }

    private static bool IsContextEnemy(MobSnapshot mob) =>
        mob is { Hp: > 0, IsPassiveNpc: false, IsHiddenMimic: false }
        && (mob.Buffs.IsDefaultOrEmpty || !mob.Buffs.Any(b => b.Kind == BuffKind.Invisibility));

    private MobSnapshot? FindAttackTarget(DungeonViewSnapshot snap)
    {
        MobSnapshot? fallback = null;
        int candidates = 0;
        foreach (var mob in snap.VisibleMobs)
        {
            if (!IsContextEnemy(mob) || !snap.Visible[mob.Cell] || !InAttackReach(snap, mob.Cell)) continue;
            if (mob.ActorId == _lastAimTarget) return mob;
            if (mob.ActorId == _attackTarget?.ActorId) fallback = mob;
            else if ((fallback == null || fallback.ActorId != _attackTarget?.ActorId) &&
                Random.Shared.Next(++candidates) == 0) fallback = mob;
        }
        return fallback;
    }

    private static bool InAttackReach(DungeonViewSnapshot snap, int cell)
    {
        int reach = snap.Hero.WeaponReach;
        int distance = snap.Size.ChebyshevDistance(snap.Hero.Cell, cell);
        if (distance <= 1) return distance == 1;
        if (distance > reach) return false;

        // 长柄武器只预览已知空隙。实际可达性、魅惑和行动代价由 Attack 命令复核。
        var passable = new bool[snap.Size.Length];
        for (int i = 0; i < passable.Length; i++)
            passable[i] = snap.Visible[i] && (TerrainRules.GetBaseFlags(snap.Terrain[i]) & TerrainFlags.Solid) == 0;
        foreach (var other in snap.VisibleMobs) passable[other.Cell] = false;
        passable[snap.Hero.Cell] = true;
        return new GridPathfinder().BuildDistanceMap(snap.Size, cell, passable, reach)[snap.Hero.Cell] <= reach;
    }

    private static string ActorStem<T>(T kind) where T : struct, Enum =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(kind.ToString());
}
