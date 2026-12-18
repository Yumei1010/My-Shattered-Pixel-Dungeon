/*
 * Shattered Pixel Dungeon 4.0.3, items/trinkets, 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.generation;

// 只冻结参与本层抽样的输入。重放时不读取英雄现在的背包。
public readonly record struct FloorTrinkets(int Moss, int Mechanism, int Scrap, int Tooth, int Skull, int Glass, int Crystals)
{
    public static FloorTrinkets Capture(HeroBelongingsState bag) => new(
        bag.Rank(MossyClump), bag.Rank(TrapMechanism), bag.Rank(ParchmentScrap), bag.Rank(MimicTooth),
        bag.Rank(RatSkull), bag.Rank(CrackedSpyglass), bag.Rank(ExoticCrystals));

    internal bool Valid() => Moss is >= 0 and <= 4 && Mechanism is >= 0 and <= 4 && Scrap is >= 0 and <= 4
        && Tooth is >= 0 and <= 4 && Skull is >= 0 and <= 4 && Glass is >= 0 and <= 4 && Crystals is >= 0 and <= 4;

    // 一区只有 2–4 层能覆盖特性，每副六张牌无需第二次洗牌。
    internal SewerFeeling Override(long seed, IRandomStream rng, ref int mossDraws, ref int trapDraws)
    {
        float moss = rng.NextFloat(), trap = rng.NextFloat();
        if (moss < .25f * Moss)
            return Draw(seed, 2, mossDraws++) ? SewerFeeling.Grass : SewerFeeling.Water;
        if (trap < .25f * Mechanism)
            return Draw(seed, 3, trapDraws++) ? SewerFeeling.Traps : SewerFeeling.Chasm;
        return SewerFeeling.Normal;
    }

    private static bool Draw(long seed, int positives, int cursor)
    {
        var rng = new JavaRandomStream(unchecked(seed + 1));
        Span<int> cards = [0, 1, 2, 3, 4, 5];
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
        return cards[cursor] < positives;
    }
}
