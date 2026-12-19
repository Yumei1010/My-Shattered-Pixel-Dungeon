/*
 * Shattered Pixel Dungeon 4.0.3, levels/{LastLevel,CityLevel,VaultLevel}, rooms/quest and actors/mobs.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6.
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

public enum QuestTrigger
{
    MassGrave, RitualSite, RotberryPlant, SmithOffer, EnterVault, VaultEntrance, VaultGuard, VaultFinalRoom
}

public static class QuestLoot
{
    public static LootDrop? Boss(int depth, bool defeated, IRandomStream rng) => !defeated ? null : depth switch
    {
        10 => new(TengusMask),
        15 => new(MetalShard, ItemLoot.BossMaterialCount(rng)),
        20 => new(KingsCrown),
        26 => new(Amulet),
        _ => null
    };

    public static IEnumerable<LootDrop> Rewards(int depth, QuestTrigger trigger, QuestProgress progress)
    {
        if (depth is >= 7 and <= 9 && !progress.WandDelivered)
        {
            if (trigger == QuestTrigger.MassGrave) yield return new(CorpseDust);
            if (trigger == QuestTrigger.RitualSite) yield return new(CeremonialCandle, 4);
            if (trigger == QuestTrigger.RotberryPlant) yield return new(SeedRotberry);
        }
        if (depth is >= 12 and <= 14 && progress.SmithFavor == null && trigger == QuestTrigger.SmithOffer)
            yield return new(Pickaxe);
        if (depth is < 17 or > 19 || progress.VaultScore != null) yield break;
        switch (trigger)
        {
            case QuestTrigger.EnterVault: yield return new(EscapeCrystal); break;
            case QuestTrigger.VaultEntrance:
                yield return new(VaultBeacon);
                yield return new(VaultBeacon);
                yield return new(Dart, 2);
                break;
            case QuestTrigger.VaultGuard: yield return new(DwarfToken); break;
            case QuestTrigger.VaultFinalRoom: yield return new(ImpStatue); break;
        }
    }
}
