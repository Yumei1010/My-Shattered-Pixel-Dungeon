// Shattered Pixel Dungeon 4.0.3, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
// Hero.move, Item.throwSound, KindOfWeapon.hitSound, Mob.defenseProc, GooSprite.pumpUp.
// Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
// Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
// SPDX-License-Identifier: GPL-3.0-or-later
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.traps;
using static MyShatteredPixelDungeon.scripts.cqrs.dungeon.DungeonFeedbackKind;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class DungeonFeedbackAudio
{
    private readonly record struct Cue(string File, float Volume = 1f, float Pitch = 1f, string? FollowUp = null);

    // 页面决定时点和去重。只返回已经启动的播放器，静音与无声反馈不记为实播。
    public static string? Play(Node host, DungeonViewSnapshot snapshot, DungeonFeedbackEvent feedback,
        string? projectileId = null, DungeonViewSnapshot? before = null)
    {
        string? played = null;
        void Start(Cue cue)
        {
            if (SpdUiAudio.PlaySfx(host, cue.File, cue.Volume, cue.Pitch, cue.FollowUp))
                played = played == null ? cue.File : played + "+" + cue.File;
        }

        var at = feedback.TargetCell;
        var previous = before?.FloorId == snapshot.FloorId ? before : null;
        if (feedback is { Kind: BuffApplied, EffectBuff: BuffKind.Shadows })
        {
            Start(new("meld.mp3"));
            return played;
        }
        if (feedback.Kind == ChainCast)
        {
            Start(new("miss.mp3", .6f, 1.5f));
            Start(new("chains.mp3"));
            return played;
        }
        if (feedback.TriggeredWell != null)
        {
            Start(new("drink.mp3"));
            return played;
        }
        if (feedback.Kind == PotionShattered)
        {
            if (!snapshot.Size.ContainsCell(at) || !(previous ?? snapshot).Visible[at]) return null;
            Start(new("shatter.mp3"));
            // 果实破裂时沿用所含药剂的落地声。
            var potion = SeedRules.PotionInFruit(feedback.Label) ?? feedback.Label;
            if (potion is PotionToxicGas or PotionParalyticGas or PotionCorrosiveGas or
                PotionShroudingFog or PotionStormClouds or PotionLevitation)
                Start(new("gas.mp3"));
            else if (potion == PotionLiquidFlame) Start(new("burning.mp3"));
            return played;
        }
        if (feedback.TriggeredTrap != null && feedback.Kind is ProjectileThrown or HeroAttackHit or MobAttackHit)
        {
            var view = previous ?? snapshot;
            if (feedback.Kind != ProjectileThrown && (view.Visible[feedback.SourceCell] || view.Visible[at]))
                Start(new("hit.mp3", Pitch: (float)GD.RandRange(.8, 1.25)));
            return played;
        }
        var attacker = SpdDungeonCanvas.Attacker(feedback, previous ?? snapshot, snapshot);
        if (attacker?.Kind is MobKind.Sentry or MobKind.Ward)
        {
            // 两种射线都在发射时播放，即使未命中也没有额外的挥空声。
            Start(new("ray.mp3"));
            if (attacker.SentryCharging) Start(new("chargeup.mp3"));
            return played;
        }
        if (feedback.Kind is HeroAttackHit or MobAttackHit && feedback.DamageSource != DungeonDamageSource.Unknown)
            return null;
        if (feedback.IsParried)
        {
            Start(Parry());
            // Char.attack 在物理格挡后仍会播放挥空声，法杖格挡只有金属撞击。
            if (feedback.DamageSource == DungeonDamageSource.Magic) return played;
        }
        if (feedback.Kind == HeroSurpriseHit || feedback is { Kind: HeroAttackHit, IsRapierLunge: true })
        {
            if (projectileId != null && (projectileId == SpiritBowRules.Arrow || DartRules.IsDart(projectileId)))
                SpdUiAudio.PlayDelayed(host, "hit_strong.mp3", .125);
            else Start(new("hit_strong.mp3"));
        }
        if (feedback.Kind == WandZapped && feedback.Label == WandFireblast) Start(new("burning.mp3"));
        if (feedback.IsGooSlam) Start(new("burning.mp3"));
        if (feedback.Kind == TrapTriggered)
        {
            if (!snapshot.Size.ContainsCell(at)) return null;
            // 视野外的警报等依然能听见，盛怒卷轴复用同一事件但不是陷阱。
            if (feedback.TriggeredTrap is not { } kind) return null;
            bool visible = (previous ?? snapshot).Visible[at];
            if (visible) Start(new("trap.mp3"));
            switch (kind)
            {
                case TrapKind.Explosive: Start(new("blast.mp3")); break;
                case TrapKind.Chilling when visible: Start(new("shatter.mp3")); break;
                case TrapKind.Shocking when visible: Start(new("lightning.mp3")); break;
                case TrapKind.Rockfall when visible: Start(new("rocks.mp3")); break;
                case TrapKind.Burning: Start(new("burning.mp3")); break;
                case TrapKind.Alarm: Start(new("alert.mp3")); break;
                case TrapKind.Confusion or TrapKind.Toxic: Start(new("gas.mp3")); break;
                case TrapKind.Flock:
                    Start(new("puff.mp3"));
                    Start(new("sheep.mp3"));
                    break;
            }
            return played;
        }
        if (Resolve(snapshot, feedback, projectileId, previous) is { } cue) Start(cue);
        return played;
    }

    // 只处理不另发 PotionShattered 的投掷物。紊乱魔药按抽中的实际药效播放。
    public static void PlayLanding(Node host, DungeonViewSnapshot before, DungeonViewSnapshot after, int cell, string id)
    {
        if (!before.Size.ContainsCell(cell) || before.Terrain[cell] == TerrainType.Chasm ||
            !ItemCatalog.TryGet(id, out var item)) return;
        if (RunestoneRules.Thrown(item))
        {
            if (before.Hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune)) return;
            switch (id)
            {
                case StoneOfFlock:
                    SpdUiAudio.PlaySfx(host, "puff.mp3");
                    SpdUiAudio.PlaySfx(host, "sheep.mp3");
                    break;
                case StoneOfClairvoyance:
                    if (NoticedSecret(before, after)) SpdUiAudio.PlaySfx(host, "secret.mp3");
                    SpdUiAudio.PlaySfx(host, "teleport.mp3");
                    break;
                case StoneOfDeepSleep: SpdUiAudio.PlaySfx(host, "lullaby.mp3"); break;
                case StoneOfAggression or StoneOfFear: SpdUiAudio.PlaySfx(host, "read.mp3"); break;
                case StoneOfBlast: SpdUiAudio.PlaySfx(host, "blast.mp3"); break;
                case StoneOfShock: SpdUiAudio.PlaySfx(host, "lightning.mp3"); break;
            }
            return;
        }
        if (item.Category is not (ItemCategory.Brew or ItemCategory.Elixir) || id == UnstableBrew ||
            before.Terrain[cell] == TerrainType.Well) return;
        if (id == AquaBrew)
        {
            SpdUiAudio.PlaySfx(host, "gas.mp3", 1, .75f);
            return;
        }
        if (!before.Visible[cell]) return;
        SpdUiAudio.PlaySfx(host, "shatter.mp3");
        if (id is BlizzardBrew or InfernalBrew) SpdUiAudio.PlaySfx(host, "gas.mp3");
        if (id == ShockingBrew) SpdUiAudio.PlaySfx(host, "lightning.mp3");
    }

    private static Cue Step(string file) => new(file, Pitch: (float)GD.RandRange(.96, 1.05));

    private static bool NoticedSecret(DungeonViewSnapshot? before, DungeonViewSnapshot after)
    {
        if (before == null) return true;
        for (int i = 0; i < before.Size.Length; i++)
            if (before.Visible[i] && before.Terrain[i] is TerrainType.SecretDoor or TerrainType.SecretTrap &&
                after.Terrain[i] != before.Terrain[i]) return true;
        return false;
    }

    private static Cue? Resolve(DungeonViewSnapshot snapshot, DungeonFeedbackEvent feedback, string? projectileId,
        DungeonViewSnapshot? before)
    {
        var hero = snapshot.Hero;
        var label = feedback.Label;
        int cell = feedback.TargetCell;
        return feedback.Kind switch
        {
            HeroMoved when feedback.IsRapierLunge => new("miss.mp3"),
            HeroMoved when (before ?? snapshot).Hero.Buffs.Any(b => b.Kind == BuffKind.Levitation) => null,
            HeroMoved when snapshot.Size.ContainsCell(cell) => snapshot.Terrain[cell] switch
            {
                TerrainType.Water or TerrainType.CustomDecoWater => new("water.mp3", Pitch: (float)GD.RandRange(.8, 1.25)),
                TerrainType.EmptySp => Step("sturdy.mp3"),
                TerrainType.Grass or TerrainType.Embers or TerrainType.FurrowedGrass => Step("grass.mp3"),
                _ => Step("step.mp3")
            },
            HeroAttackHit or HeroSurpriseHit => HeroImpact((before ?? snapshot).Hero, projectileId),
            MobAttackHit => MobImpact((before ?? snapshot).Hero, feedback),
            SentryCharging when snapshot.Size.ContainsCell(cell) && snapshot.Visible[cell] => new("chargeup.mp3"),
            HeroAttackMiss or MobAttackMiss => new("miss.mp3"),
            ProjectileThrown when feedback.IsBoomerangReturn => null,
            ProjectileThrown when label == SpiritBowRules.Arrow => new("atk_spiritbow.mp3"),
            ProjectileThrown when feedback.SourceCell == hero.Cell &&
                hero.EquippedWeapon?.DefinitionId == Crossbow && DartRules.IsDart(label) => new("atk_crossbow.mp3"),
            ProjectileThrown => new("miss.mp3", 0.6f, 1.5f),
            WandZapped => label switch
            {
                WandLightning => new("lightning.mp3"),
                WandDisintegration or WandPrismaticLight or WandTransfusion => new("ray.mp3"),
                "cursed_wand" => new("cursed.mp3"),
                _ => new("zap.mp3")
            },
            ArmorInscribed => new("burning.mp3"),
            GhostSpoke => new("ghost.mp3"),
            DoorOpened when before != null && before.Size.ContainsCell(cell) &&
                before.Terrain[cell] is TerrainType.LockedDoor or TerrainType.CrystalDoor or TerrainType.LockedExit =>
                new("unlock.mp3"),
            DoorOpened => new("door_open.mp3"),
            TalismanScan => new("scan.mp3"),
            SecretFound when label == "拟态怪!" => new("mimic.mp3", Pitch:
                before?.VisibleMobs.FirstOrDefault(m => m.Cell == cell) switch
                {
                    { Variant: MobVariant.CrystalMimic } => 1.25f,
                    { Variant: MobVariant.EbonyMimic } or { Kind: MobKind.GoldenMimic } => .85f,
                    _ => 1f
                }),
            SecretFound when label == "全图测绘!" && (feedback.Amount == 0 || !NoticedSecret(before, snapshot)) => null,
            SecretFound when !snapshot.Feedback.IsDefaultOrEmpty &&
                snapshot.Feedback.FirstOrDefault(f => f.Kind == SecretFound) is { Kind: SecretFound } first && first != feedback => null,
            SecretFound => new("secret.mp3"),
            // 只有英雄踏入高草会发出踩倒声，怪物踩草和法术割草不产生脚步。
            GrassTrampled when !snapshot.Feedback.IsDefaultOrEmpty &&
                snapshot.Feedback.Any(f => f.Kind == HeroMoved && f.TargetCell == cell) =>
                Step(before?.Terrain[cell] == TerrainType.FurrowedGrass ? "grass.mp3" : "trample.mp3"),
            PlantGrown => new("plant.mp3"),
            FloorChanged when feedback.DamageSource == DungeonDamageSource.Fall =>
                new("falling.mp3", FollowUp: snapshot.IsGameOver ? null : "descend.mp3"),
            FloorChanged => new("descend.mp3"),
            HeroDied => new("death.mp3"),
            LevelUp => new("levelup.mp3"),
            ItemPickedUp when label.EndsWith('G') => new("gold.mp3", Pitch: (float)GD.RandRange(.9, 1.1)),
            ItemPickedUp when label == "露珠" => new("dewdrop.mp3"),
            ItemPickedUp when feedback.OpenedHeap is GroundHeapKind.Skeleton or GroundHeapKind.Remains => new("bones.mp3"),
            ItemPickedUp when feedback.OpenedHeap == GroundHeapKind.Tomb => new("tomb.mp3"),
            ItemPickedUp when feedback.OpenedHeap.HasValue => new("unlock.mp3"),
            ItemPickedUp when feedback.PickedUpItemId is { } id && before != null &&
                before.KnownItems.Any(item => item.ItemId == id && item.DefinitionId is RosePetal or HourglassSandBag) =>
                new("dewdrop.mp3"),
            ItemPickedUp => new("item.mp3"),
            RingIdentified => new("badge.mp3"),
            HeroTeleported => new("teleport.mp3"),
            QuickSlotChanged => new("click.mp3", 0.7f),
            HeroRevived => new("teleport.mp3"),
            BossPumpUp when feedback.Amount > 0 => new("chargeup.mp3", Pitch: feedback.Amount == 1 ? 0.8f : 1f),
            BossSlain when hero.IsAlive => new("boss.mp3"),
            BadgeEarned => new("badge.mp3"),
            MobSplit when label.Contains("幽灵") => new("ghost.mp3"),
            // 持续治疗与饮水共用同一回血事件，不能每次跳字都重播饮水。
            _ => null
        };
    }

    // 只使用表现层随机数。音调变化不消耗战斗随机流。
    private static float HitPitch() => (float)GD.RandRange(.87, 1.15);

    private static Cue HeroImpact(HeroSnapshot hero, string? projectile)
    {
        if ((projectile ?? hero.EquippedWeapon?.DefinitionId) is { } weapon)
        {
            var hit = Hit(weapon);
            return hit with { Pitch = hit.Pitch * HitPitch() };
        }

        static int Force(ItemSnapshot? ring) => ring is { DefinitionId: RingForce } ? ring.Level + 1 : 0;
        float pitch = Force(hero.EquippedRing1) + Force(hero.EquippedRing2) > 0
            ? Math.Clamp(1.25f - .025f * hero.EffectiveStrength, .75f, 1f) : 1.1f;
        return new("hit.mp3", Pitch: pitch * HitPitch());
    }

    private static Cue Parry() => new("hit_parry.mp3", Pitch: (float)GD.RandRange(.96, 1.05));

    private static Cue MobImpact(HeroSnapshot hero, DungeonFeedbackEvent feedback)
    {
        if (feedback.DisplayAmount == 0 && feedback.TargetCell == hero.Cell && hero.EquippedWeapon is { } weapon &&
            EquipmentRules.ComputeWeaponDefense(ItemCatalog.Get(weapon.DefinitionId), weapon.Level) >= 4)
            return Parry();
        return new("hit.mp3", Pitch: HitPitch());
    }

    public static bool PlayMagicImpact(Node host, DungeonFeedbackEvent feedback)
    {
        if (feedback.WandImpact == WandImpactKind.None) return false;
        float pitch = feedback.Label switch
        {
            WandMagicMissile or HolyTome => 1f,
            WandFrost => 1.1f,
            WandLivingEarth => feedback.WandImpact == WandImpactKind.Guardian ? .9f : .8f,
            WandCorruption => .8f,
            _ => 0f
        };
        return pitch > 0 && SpdUiAudio.PlaySfx(host, "hit_magic.mp3", pitch: pitch * HitPitch());
    }

    private static Cue Hit(string? weapon) => weapon switch
    {
        SpiritBowRules.Arrow => new("hit_arrow.mp3"),
        not null when DartRules.IsDart(weapon) => new("hit_arrow.mp3", Pitch: 1.3f),
        ThrowingStone or MagesStaff or Whip => new("hit.mp3", Pitch: 1.1f),
        Gloves => new("hit.mp3", Pitch: 1.3f),
        WornShortsword or Shortsword or Katana => new("hit_slash.mp3", Pitch: 1.1f),
        Rapier => new("hit_slash.mp3", Pitch: 1.3f),
        Scimitar or ThrowingKnife => new("hit_slash.mp3", Pitch: 1.2f),
        Tomahawk or Trident or BattleAxe or WarScythe => new("hit_slash.mp3", Pitch: 0.9f),
        Glaive => new("hit_slash.mp3", Pitch: 0.8f),
        Greataxe or Greatsword or HandAxe or Longsword or RunicBlade or Sickle or Sword => new("hit_slash.mp3"),
        Dagger or FishingSpear or Kunai => new("hit_stab.mp3", Pitch: 1.1f),
        Shuriken or ThrowingSpike => new("hit_stab.mp3", Pitch: 1.2f),
        Sai => new("hit_stab.mp3", Pitch: 1.3f),
        AssassinsBlade or Spear => new("hit_stab.mp3", Pitch: 0.9f),
        Dirk or ThrowingSpear or Javelin => new("hit_stab.mp3"),
        Cudgel or Gauntlet => new("hit_crush.mp3", Pitch: 1.2f),
        ThrowingClub => new("hit_crush.mp3", Pitch: 1.1f),
        ThrowingHammer or Flail => new("hit_crush.mp3", Pitch: 0.8f),
        Mace or WarHammer or HeavyBoomerang or Quarterstaff => new("hit_crush.mp3"),
        _ => new("hit.mp3")
    };
}
