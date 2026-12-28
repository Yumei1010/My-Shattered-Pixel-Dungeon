// Shattered Pixel Dungeon 4.0.3 (0fbf411d), Item.cast, MissileSprite.setup, CharSprite.move, PotionOfDragonsBreath.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.cqrs.dungeon.DungeonFeedbackKind;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private IEnumerator<float>? _presentation;
    private float _delay;
    private ulong _lastPresentationTick;
    private bool _playingStrike;
    private RequestId _cueRequest;
    private RequestId? _pauseOnIntent;
    private long _cueRevision;
    public bool IsPresenting => _presentation != null || _changingFloor;
    public int DisplayedTurn => _dungeonCanvas?.CurrentSnapshot?.TurnCount ?? -1;
    public int FlyingProjectiles => _dungeonCanvas?.ProjectileCount ?? 0;

    private Node2D? _portraitStars;

    private void ShowPortraitStars(int seed)
    {
        if (_portraitStars == null)
        {
            _portraitStars = GD.Load<PackedScene>("res://resource/effects/scenes/healing.tscn").Instantiate<Node2D>();
            _portraitStars.Name = "PortraitStars";
            _portraitStars.Call("configure_field", "star", .04f, false, seed, 12, true);
            var preset = (Resource)_portraitStars.Get("preset").AsGodotObject();
            preset.Set("texture", GD.Load<Texture2D>("res://resource/art/specks/star.tres"));
            _avatarRect.AddChild(_portraitStars);
            return;
        }
        _portraitStars.Set("preview_seed", seed);
        _portraitStars.Call("play");
    }

    private void BeginPresentation(DungeonViewSnapshot before, DungeonViewSnapshot after,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        _playingStrike = false;
        _presentation = PresentTurn(before, after, feedback).GetEnumerator();
        _delay = 0;
        AdvancePresentation(0);
        // 原版单次等待也会短暂显示一帧，不延长输入锁。
        _instantTurn = !IsPresenting && !_busyIndicator.Visible && before.SimulationNow != after.SimulationNow;
        if (IsPresenting)
        {
            SetDockDimmed(true);
            DimContextTags(true);
        }
    }

    private void TickPresentation(float delta)
    {
        // 首次加载资源或等待业务命令的耗时不属于新动作，不能在第一帧一并扣除。
        if (_presentation != null)
        {
            var now = Time.GetTicksUsec();
            // Game.update 对战斗帧的上限是 200ms。掉帧时动作和打击仍按同一时钟推进。
            float elapsed = (now - _lastPresentationTick) * .000001f;
            float scale = (float)Engine.TimeScale;
            delta = _playingStrike ? Math.Min(.2f, elapsed) * scale : Math.Min(.05f, elapsed * scale);
            _lastPresentationTick = now;
        }
        _dungeonCanvas.AdvancePresentation(delta);
        AdvanceCombatEffects(delta);
        if (_presentation != null) AdvancePresentation(delta);
    }

    private void AdvancePresentation(float delta)
    {
        if (_presentation == null) return;
        _delay -= delta;
        if (_resting || HasAutoWalkTarget) _autoWalkCooldown -= delta;
        if (_delay > 0) return;
        if (_presentation.MoveNext())
        {
            _delay = _presentation.Current;
            _lastPresentationTick = Time.GetTicksUsec();
            return;
        }
        EndPresentation("complete");
    }

    private void EndPresentation(string reason)
    {
        _presentation?.Dispose();
        _presentation = null;
        SetDockDimmed(false);
        DimContextTags(false);
        if (_latestSnapshot is not { } snapshot) return;
        _dungeonCanvas.FinishEmotes(snapshot);
        RefreshContextActions(snapshot);
        RefreshLogDisplay();
        ShowResultIfNeeded(snapshot);
        TraceCue(snapshot, "end", reason);
    }

    private void StopPresentation()
    {
        _instantTurn = false;
        _pauseOnIntent = null;
        _presentation?.Dispose();
        _presentation = null;
        if (IsInstanceValid(_hud))
        {
            SetDockDimmed(false);
            DimContextTags(false);
        }
        _portraitStars?.Call("stop");
        if (IsInstanceValid(_dungeonCanvas)) _dungeonCanvas.ClearFeedback();
        _pickup?.Hide();
        _damageFlash?.Hide();
        SpdUiAudio.StopSfx(this);
    }

    private void SkipPresentation()
    {
        var displayed = _dungeonCanvas.CurrentSnapshot;
        StopPresentation();
        if (_latestSnapshot is { } snapshot && !ReferenceEquals(displayed, snapshot))
            ShowProjection(displayed, snapshot, snapshot.Feedback, displayed?.Hero.Cell != snapshot.Hero.Cell);
        EndPresentation("skip");
    }

    // 会话已接收整批事实。这里只持有当前页的表现游标，下一拍由主线程推进。
    private IEnumerable<float> PresentTurn(DungeonViewSnapshot before, DungeonViewSnapshot after,
        ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        string? missile = null;
        var magic = false;
        var blastCell = -1;
        var heardLightning = false;
        var moved = feedback.Any(f => f.Kind == HeroMoved);
        var projected = false;
        var hasDamage = feedback.Any(f => f.HeroDamage != null);
        var movementTime = 0f;
        void Project()
        {
            if (projected) return;
            projected = true;
            ShowProjection(before, after, feedback, false);
            // 地图可在移动时投影，生命与护盾要等各次受击，不能提前泄露整回合结果。
            if (!hasDamage) RefreshHealth(after.Hero.Vitals);
            _dungeonCanvas.StartWalkEmotes(after);
            movementTime = _dungeonCanvas.StartMobMovement(before, after, blastCell, feedback);
            if (moved) movementTime = Math.Max(movementTime, SpdDungeonCanvas.HeroStepDuration);
        }

        if (_dungeonCanvas.PendingDragonsBreath is { } breath)
        {
            yield return breath.Duration;
            var flight = _dungeonCanvas.ShowDragonsBreath(before, breath.Target);
            TraceCue(after, "breath", SpdUiAudio.PlaySfx(this, "burning.mp3") ? "burning.mp3" : "-");
            yield return flight;
            _dungeonCanvas.FinishDragonsBreath();
            Project();
        }

        for (var i = 0; i < feedback.Length; i++)
        {
            var cue = feedback[i];
            // 锁链完全展开后才开始牵引。用落地时的格子衔接陷阱、死亡和怪物行动。
            if (cue.Kind == ChainCast && cue.PullLanding is { } landing)
            {
                yield return PlayCue(after, cue, i, null, before: before);
                before = _dungeonCanvas.PullChain(before, cue.TargetCell, landing);
                yield return SpdDungeonCanvas.PushDuration;
                if (before.FloorId != after.FloorId)
                {
                    ProjectArrival(before, after, feedback[(i + 1)..], travel: true, intent: null);
                    yield break;
                }
                continue;
            }
            // 弓步刺落地后才出手。前进和前摇期间不能提前显示目标的警觉、扣血或死亡。
            if (!projected && cue is { Kind: HeroMoved, IsRapierLunge: true } &&
                cue.TargetCell == after.Hero.Cell && feedback.Any(f => f.IsRapierLunge &&
                    f.Kind is HeroAttackHit or HeroSurpriseHit or HeroAttackMiss))
            {
                _dungeonCanvas.ApplySnapshot(before with { Hero = before.Hero with { Cell = cue.TargetCell }, Feedback = [cue] });
                PlayCue(after, cue, i, null, before: before);
                moved = false;
                yield return SpdDungeonCanvas.HeroStepDuration;
                continue;
            }
            // 踩中陷阱时先走到触发格，不能让飞镖和伤害在英雄迈步前落下。
            if (cue.Kind == TrapTriggered && cue.TriggeredTrap != null && moved && movementTime > 0 &&
                cue.TargetCell == after.Hero.Cell)
            {
                yield return movementTime;
                movementTime = 0;
            }
            // attackProc 的附加效果先于扣血结算，但与命中共享同一次攻击前摇。
            var contact = cue.Kind == BuffApplied && cue.EffectBuff != null && i + 1 < feedback.Length &&
                feedback[i + 1] is { Kind: MobAttackHit } hit &&
                hit.SourceCell == cue.SourceCell && hit.TargetCell == cue.TargetCell;
            if (contact) cue = feedback[++i];
            if (cue.Kind is ProjectileThrown or WandZapped)
            {
                magic = cue.Kind == WandZapped;
                missile = magic ? null : cue.Label;
                if (cue.TriggeredTrap == null && !cue.IsBoomerangReturn)
                    _dungeonCanvas.StartActorFeedback(cue, before, after);
                var lightning = magic && cue.Label == ItemDefinitionId.WandLightning;
                var duration = PlayCue(after, cue, i, null, silent: lightning && heardLightning, before: before);
                heardLightning |= lightning;
                if (duration > 0) yield return duration;
                if (magic) _dungeonCanvas.ShowMagicImpact(before, after, cue);
                if (magic && DungeonFeedbackAudio.PlayMagicImpact(this, cue))
                    TraceCue(after, "impact", "hit_magic.mp3");
                if (magic && cue.Label == ItemDefinitionId.WandBlastWave)
                {
                    blastCell = cue.TargetCell;
                    TraceCue(after, "blast", SpdUiAudio.PlaySfx(this, "blast.mp3") ? "blast.mp3" : "-");
                    Project();
                }
                if (!magic && cue.TriggeredTrap == null)
                {
                    if (cue.Label == ItemDefinitionId.StoneOfBlink && before.Hero.Cell != after.Hero.Cell &&
                        after.Hero.Cell == cue.TargetCell && !feedback.Any(f => f.Kind == HeroTeleported))
                    {
                        Project();
                        _dungeonCanvas.ShowArrival(after);
                        SpdUiAudio.PlaySfx(this, "teleport.mp3");
                    }
                    _dungeonCanvas.StartLanding(before, after, cue.ReboundCell ?? cue.TargetCell, cue.Label,
                        cue.ReboundCell.HasValue ? cue.TargetCell : null);
                }
                continue;
            }

            var enemyAttack = cue.Kind is MobAttackHit or MobAttackMiss;
            var heroAttack = cue.Kind is HeroAttackHit or HeroSurpriseHit or HeroAttackMiss;
            if (cue.DamageSource == DungeonDamageSource.Collision && movementTime > 0)
            {
                yield return movementTime;
                movementTime = 0;
            }
            var attacker = SpdDungeonCanvas.Attacker(cue, before, after);
            if (attacker != null || heroAttack && missile == null && !magic &&
                cue.DamageSource == DungeonDamageSource.Unknown)
            {
                // 一步到位后出手也必须先投影攻击者，不能只检查多步路径。
                if (!projected && attacker != null && before.VisibleMobs.All(m =>
                        m.ActorId != attacker.ActorId || m.Cell != attacker.Cell)) Project();
                // Actor.process 只等出手者自身停步，其他怪物可以在前摇时继续移动。
                float wait = attacker != null && blastCell < 0
                    ? _dungeonCanvas.AttackerMoveTime(attacker) : movementTime;
                if (wait > 0)
                {
                    TraceCue(after, "move", _dungeonCanvas.HasMobMovement ? "mob" : "hero");
                    yield return wait;
                    movementTime = Math.Max(0, movementTime - wait);
                }
                var windup = _dungeonCanvas.StartActorFeedback(cue, before, after);
                if (windup > 0)
                {
                    TraceCue(after, i.ToString(), "windup");
                    _playingStrike = true;
                    yield return windup;
                    _playingStrike = false;
                    movementTime = Math.Max(0, movementTime - windup);
                }
            }

            if (heroAttack || enemyAttack || cue.Kind is HeroMoved or HeroTeleported or MobDied or HeroDied)
                Project();
            var action = cue.Kind is MobDied or HeroDied
                ? _dungeonCanvas.StartActorFeedback(cue, before, after) : 0;
            var grass = cue.Kind == HeroMoved && feedback.Any(f => f.Kind == GrassTrampled && f.TargetCell == cue.TargetCell);
            if (contact) PlayCue(after, feedback[i - 1], i - 1, null, before: before);
            if (cue.Kind == ExperienceGained) GainDisplayedExperience(cue.Amount);
            if (cue.Kind == MobDied) _dungeonCanvas.StartLanding(before, after, cue.TargetCell);
            PlayCue(after, cue, i, heroAttack ? missile : null, silent: grass, before: before);
            if (cue.HeroDamage is { } damage)
            {
                RefreshHealth(damage.After);
                ShowDamageFlash(damage);
            }
            if (heroAttack || enemyAttack) missile = null;
            if (cue.Kind == HeroDied && action > 0) yield return action;
        }

        Project();
        foreach (var cue in feedback)
            if (cue.Kind == GhostSpoke) ShowGhostDialogue(before, after, cue.SourceCell);
        if (after.Hero.DewCharges < before.Hero.DewCharges && after.Hero.IsAlive)
            TraceCue(after, "dew", SpdUiAudio.PlaySfx(this, "drink.mp3") ? "drink.mp3" : "-");
        if (movementTime > 0)
        {
            TraceCue(after, "move", _dungeonCanvas.HasMobMovement ? "mob" : "hero");
            yield return movementTime;
        }
    }

    private float PlayCue(DungeonViewSnapshot snapshot, DungeonFeedbackEvent cue, int index, string? missile,
        bool silent = false, DungeonViewSnapshot? before = null)
    {
        if (cue.Kind == HeroRevived) ShowScreenFlash(new Color("ffff4080"));
        if (cue.Kind == LevelUp || cue is { Kind: PotionDrunk, Label: ItemDefinitionId.PotionDivineInspiration })
            ShowPortraitStars(snapshot.TurnCount);
        if (cue.Kind == ItemPickedUp && before != null) ShowPickup(before, snapshot, cue);
        ShowReward(snapshot, cue);
        float duration = _dungeonCanvas.ShowFeedback(snapshot, cue, before);
        var sound = silent ? null : DungeonFeedbackAudio.Play(this, snapshot, cue, missile, before);
        TraceCue(snapshot, index.ToString(), $"{cue.Kind} {cue.SourceCell}->{cue.TargetCell} {sound ?? "-"}");
        return duration;
    }

    private void PlayLateFeedback(DungeonStateUpdatedEvent message, ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        RecordConsumedFeedback(feedback);
        var source = message.Snapshot;
        if (_latestSnapshot is not { } current || current.FloorId != source.FloorId || current.Size != source.Size)
            return;
        for (var i = 0; i < feedback.Length; i++)
        {
            var cue = feedback[i];
            var sound = DungeonFeedbackAudio.Play(this, source, cue);
            // 迟到的反馈不能移动当前角色、重置镜头或启动另一轮输入锁。
            if (ReferenceEquals(current, source)) ShowReward(current, cue);
            if (cue.Kind != HeroTeleported)
                _dungeonCanvas.ShowFeedback(current, cue, cue.Kind == ProjectileThrown ? source : null);
            TraceCue(source, i.ToString(), $"late {cue.Kind} {sound ?? "-"}", message);
        }
    }

    private void TraceCue(DungeonViewSnapshot snapshot, string index, string detail, DungeonStateUpdatedEvent? source = null)
    {
        if (!OS.IsStdOutVerbose()) return;
        GD.Print($"Feedback {Time.GetTicksUsec()} {snapshot.RunId}/{source?.RequestId ?? _cueRequest}/" +
            $"{source?.StateRevision ?? _cueRevision}/{index} turn={snapshot.TurnCount} {detail} " +
            $"input={CanAcceptMapInput()} attack={_attackTag.Visible}");
    }
}
