// Shattered Pixel Dungeon 4.0.3, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
// Hero.move, Item.throwSound, KindOfWeapon.hitSound, Mob.defenseProc, GooSprite.pumpUp.
// Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
// Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
// SPDX-License-Identifier: GPL-3.0-or-later
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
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
        string? projectileId = null)
    {
        string? played = null;
        void Start(Cue cue)
        {
            if (SpdUiAudio.PlaySfx(host, cue.File, cue.Volume, cue.Pitch, cue.FollowUp))
                played = played == null ? cue.File : played + "+" + cue.File;
        }

        if (feedback.Kind == ItemIdentified && (snapshot.Hero.PendingScroll != null ||
            snapshot.Feedback.Any(c => c.Kind == PotionDrunk))) return null;
        if (feedback.Kind == PotionShattered && feedback.Label is PotionToxicGas or PotionParalyticGas or
            PotionCorrosiveGas or PotionShroudingFog or PotionStormClouds or PotionLevitation)
            Start(new("gas.mp3"));
        if (feedback.Kind == HeroSurpriseHit) Start(new("hit_strong.mp3"));
        if (feedback.IsGooSlam) Start(new("burning.mp3"));
        if (feedback.Kind == TrapTriggered && !snapshot.KnownTraps.IsDefaultOrEmpty)
        {
            var trap = snapshot.KnownTraps.FirstOrDefault(t => t.Cell == feedback.TargetCell);
            if (trap?.Kind == TrapKind.Explosive) Start(new("blast.mp3"));
            if (trap?.Kind == TrapKind.Chilling) Start(new("shatter.mp3"));
            if (trap?.Kind == TrapKind.Flock)
            {
                Start(new("puff.mp3"));
                Start(new("sheep.mp3"));
            }
        }
        if (Resolve(snapshot, feedback, projectileId) is { } cue) Start(cue);
        return played;
    }

    private static Cue? Resolve(DungeonViewSnapshot snapshot, DungeonFeedbackEvent feedback, string? projectileId)
    {
        var hero = snapshot.Hero;
        var label = feedback.Label;
        return feedback.Kind switch
        {
            HeroMoved when hero.Buffs.Any(b => b.Kind == BuffKind.Levitation) => null,
            HeroMoved when snapshot.Size.ContainsCell(feedback.TargetCell) => snapshot.Terrain[feedback.TargetCell] switch
            {
                TerrainType.Water or TerrainType.CustomDecoWater => new("water.mp3"),
                TerrainType.EmptySp => new("sturdy.mp3"),
                TerrainType.Grass or TerrainType.Embers or TerrainType.FurrowedGrass => new("grass.mp3"),
                _ => new("step.mp3")
            },
            HeroAttackHit or HeroSurpriseHit => Hit(projectileId ??
                (feedback.SourceCell == hero.Cell ? hero.EquippedWeapon?.DefinitionId : null)),
            MobAttackHit => new("hit.mp3"),
            HeroAttackMiss or MobAttackMiss => new("miss.mp3"),
            ProjectileThrown when label == SpiritBowRules.Arrow => new("atk_spiritbow.mp3"),
            ProjectileThrown when feedback.SourceCell == hero.Cell &&
                hero.EquippedWeapon?.DefinitionId == Crossbow && DartRules.IsDart(label) => new("atk_crossbow.mp3"),
            ProjectileThrown => new("miss.mp3", 0.6f, 1.5f),
            WandZapped => label switch
            {
                WandLightning => new("lightning.mp3"),
                WandDisintegration => new("ray.mp3"),
                WandFireblast => new("burning.mp3"),
                "cursed_wand" => new("cursed.mp3"),
                _ => new("zap.mp3")
            },
            ArmorInscribed => new("burning.mp3"),
            GhostSpoke => new("ghost.mp3"),
            DoorOpened => new("door_open.mp3"),
            SecretFound => new("secret.mp3"),
            GrassTrampled => new("trample.mp3"),
            PlantGrown => new("plant.mp3"),
            TrapTriggered when label.Contains("警报") => new("alert.mp3"),
            TrapTriggered when label.Contains("火焰") => new("burning.mp3"),
            TrapTriggered => new("trap.mp3"),
            FloorChanged when feedback.DamageSource == DungeonDamageSource.Fall =>
                new("falling.mp3", FollowUp: snapshot.IsGameOver ? null : "descend.mp3"),
            FloorChanged => new("descend.mp3"),
            HeroDied => new("death.mp3"),
            LevelUp => new("levelup.mp3"),
            ItemPickedUp when label.EndsWith('G') => new("gold.mp3"),
            ItemPickedUp when label == "露珠" => new("dewdrop.mp3"),
            ItemPickedUp when feedback.OpenedHeap is GroundHeapKind.Skeleton or GroundHeapKind.Remains => new("bones.mp3"),
            ItemPickedUp when feedback.OpenedHeap == GroundHeapKind.Tomb => new("tomb.mp3"),
            ItemPickedUp when feedback.OpenedHeap.HasValue => new("unlock.mp3"),
            ItemPickedUp or EquipmentChanged => new("item.mp3"),
            ItemUpgraded or ItemIdentified => new("read.mp3"),
            RingIdentified => new("badge.mp3"),
            PotionShattered => new("shatter.mp3"),
            HeroTeleported => new("teleport.mp3"),
            QuickSlotChanged => new("click.mp3", 0.7f),
            BuffDamage when label.Length == 0 => null,
            BuffDamage when feedback.EffectBuff == BuffKind.Burning => null,
            BuffDamage => new("debuff.mp3", 0.75f),
            BuffApplied when label is "中毒!" or "淤泥!" or "燃烧!" => new("debuff.mp3"),
            BuffCleared when label is "火焰熄灭" or "淤泥洗净" => new("water.mp3"),
            HeroHealed when label == "复活" => new("teleport.mp3"),
            BossPumpUp when feedback.Amount > 0 => new("chargeup.mp3", Pitch: feedback.Amount == 1 ? 0.8f : 1f),
            BossSlain when hero.IsAlive => new("boss.mp3"),
            BadgeEarned => new("badge.mp3"),
            MobSplit when label == "分裂!" => new("bee.mp3"),
            MobSplit when label.Contains("幽灵") => new("ghost.mp3"),
            // 持续治疗与饮水共用同一回血事件，不能每次跳字都重播饮水。
            _ => null
        };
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
