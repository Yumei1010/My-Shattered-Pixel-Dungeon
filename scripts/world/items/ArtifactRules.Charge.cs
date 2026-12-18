/*
 * Shattered Pixel Dungeon 4.0.3, items/artifacts, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public static partial class ArtifactRules
{
    public static float RegenerationDelay(HeroBelongingsState bag, bool suppressed)
    {
        if (suppressed || bag.Artifact(ChaliceOfBlood) is not { } cup) return 10;
        return cup.Cursed ? 15 : ChaliceDelay(cup) / WandAndRingRules.ComputeEnergyRechargeMultiplier(bag);
    }

    internal static float ChaliceDelay(ItemInstance cup) => 10 - (1.33f + cup.Level * .667f);

    // 玫瑰自然恢复和袖章经验只在严格超过一格时进位。魔能额外充能使用 >=。
    private static void Add(ItemInstance item, float amount, bool strict = false)
    {
        bool limited = item.DefinitionId is not (AlchemistsToolkit or EtherealChains);
        if (limited && item.CurCharges >= item.MaxCharges) return;
        item.PartialCharge += amount;
        int whole = strict ? Math.Max(0, (int)MathF.Ceiling(item.PartialCharge) - 1) : (int)item.PartialCharge;
        item.CurCharges += whole;
        item.PartialCharge -= whole;
        if (limited && item.CurCharges >= item.MaxCharges)
        {
            item.CurCharges = item.MaxCharges;
            item.PartialCharge = 0;
        }
    }

    internal static void GainExperience(HeroBelongingsState bag, float portion)
    {
        if (portion <= 0) return;
        float gain = portion * WandAndRingRules.ComputeEnergyRechargeMultiplier(bag);
        foreach (var item in bag.EquippedArtifacts)
        {
            if (item.Cursed) continue;
            switch (item.DefinitionId)
            {
                case HornOfPlenty: Add(item, 5 * (.25f + .125f * item.Level) * gain); break;
                case MasterThievesArmband: Add(item, (3 + .15f * item.Level) * gain, strict: true); break;
                case AlchemistsToolkit: Add(item, (2 + item.Level) * gain); break;
                case EtherealChains:
                    int exp = item.Artifact!.Exp + (int)(portion * 100 + .5f);
                    float factor = item.CurCharges > item.MaxCharges ? item.MaxCharges / (float)item.CurCharges : 1;
                    item.PartialCharge += portion * factor * 6;
                    int threshold = 100 * (1 + item.Level);
                    if (item.Level < 5 && exp > threshold)
                    {
                        exp -= threshold;
                        Upgrade(item);
                    }
                    item.Artifact = item.Artifact with { Exp = exp };
                    break;
            }
        }
    }

    internal static void Trample(ItemInstance sandals, float multiplier) =>
        Add(sandals, (3 + 2 * sandals.Level) / 6f * multiplier);

    internal static void WarmUp(ItemInstance kit, bool suppressed)
    {
        var state = kit.Artifact!;
        if (state.Timer <= 0) return;
        int remaining = 10 - kit.Level;
        float next = remaining == 0 ? 0 : state.Timer == 101 ? 100 : suppressed || kit.Cursed
            ? state.Timer : Math.Max(0, state.Timer - 100f / (remaining * remaining));
        kit.Artifact = state with { Timer = next };
    }

    internal static void Recharge(ItemInstance item, bool natural, float multiplier, bool magic)
    {
        int missing = item.MaxCharges - item.CurCharges;
        string id = item.DefinitionId;
        if (natural && missing > 0)
        {
            float rate = id switch
            {
                CloakOfShadows when item.Artifact!.Active => 0,
                CloakOfShadows or HolyTome => 1 / (45 - missing - 5 * Math.Max(0, item.Level - 7) / 3f),
                TimekeepersHourglass => 1 / (90f - 3 * missing),
                TalismanOfForesight => .067f + .0067f * item.Level,
                SkeletonKey => 1 / (120 - missing * 7.5f),
                UnstableSpellbook => 1 / (120f - missing * 5),
                EtherealChains => 1 / (40f - missing * 2),
                DriedRose => .2f,
                _ => 0
            };
            if (rate > 0) Add(item, rate * multiplier, strict: id == DriedRose);
        }
        if (id == EtherealChains && item.PartialCharge >= 1) Add(item, 0);
        if (magic) ChargeMagic(item, 1);
    }

    internal static void ChargeMagic(ItemInstance item, int turns)
    {
        float bonus = item.DefinitionId switch
        {
            AlchemistsToolkit or CloakOfShadows or HolyTome or HornOfPlenty or TimekeepersHourglass => .25f,
            DriedRose => 4,
            EtherealChains when item.CurCharges < 2 * item.MaxCharges => .5f,
            MasterThievesArmband or UnstableSpellbook => .1f,
            SandalsOfNature or TalismanOfForesight => 2,
            SkeletonKey => .133f,
            _ => 0
        };
        if (bonus > 0) Add(item, bonus * turns);
    }
}
