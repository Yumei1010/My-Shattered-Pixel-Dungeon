/*
 * Shattered Pixel Dungeon 4.0.3, items/Recipe, items/spells, items/potions and scenes/AlchemyScene.
 * 0fbf411d7e785c4cd99e2459d5361e2c534d65f6
 * Pixel Dungeon Copyright (C) 2012-2015 Oleg Dolya
 * Shattered Pixel Dungeon Copyright (C) 2014-2026 Evan Debenham
 * SPDX-License-Identifier: GPL-3.0-or-later
 */
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.world.items;

// 与能量估价分开。法术按整批产量折算，装备只计入已知的等级和诅咒。
public static class AlchemySale
{
    public static int Price(ItemInstance item, int count)
    {
        if (item.Seal != null || item.ClassArmor != null || item.GhostWeapon != null || item.GhostArmor != null ||
            count < 1 || count > item.Quantity ||
            count != 1 && count != item.Quantity || item.Definition.Category == ItemCategory.MissileWeapon &&
            item.CanUpgrade && count != item.Quantity) return 0;
        string id = item.DefinitionId;
        if (id is Alchemize or Pickaxe or MirrorSword or MagesStaff or HolyTome or CloakOfShadows) return 0;
        long unit = id switch
        {
            Berry or MysteryMeat or ShatteredPot or Dart => 5,
            ChargrilledMeat or StewedMeat or Torch => 8,
            Ration or SmallRation or SupplyRation or FishLeftover or FrozenCarpaccio or BlandfruitChunks => 10,
            PhantomMeat or SeedRotberry or SeedStarflower or GooBlob or StoneOfAugmentation or StoneOfEnchantment
                or Stylus or HourglassSandBag or Honeypot or ArcaneResin => 30,
            MeatPie or UnstableSpell or UnstableBrew or ElixirHoneyedHealing => 40,
            MetalShard or Ankh or BlessedAnkh => 50,
            Bomb or DoubleBomb or CurseInfusion => 15,
            Noisemaker or SmokeBombItem or MagicalInfusion => 60,
            ShrapnelBomb => 70,
            LiquidMetal => 1, Recycle => 5, PhaseShift => 10, WildEnergy or ReclaimTrap or BeaconOfReturning => 12,
            _ => item.Definition.Category switch
            {
                ItemCategory.Potion => PotionRules.KnowledgeKey(id) == id ? 30 : 50,
                ItemCategory.Scroll => ScrollRules.Exotic(id) ? 60 : 30,
                ItemCategory.Food => 20, ItemCategory.Runestone => 15, ItemCategory.Seed => 10,
                ItemCategory.Brew or ItemCategory.Elixir => 60,
                ItemCategory.Bomb or ItemCategory.Remains => 50,
                ItemCategory.Weapon or ItemCategory.Armor => 20 * item.Definition.Tier,
                ItemCategory.MissileWeapon => DartRules.IsTipped(id) ? 15 : 5 * item.Definition.Tier,
                ItemCategory.Wand or ItemCategory.Ring => 75,
                ItemCategory.Artifact => 100 + 20 * ArtifactRules.DisplayLevel(id, item.Level),
                _ => 0
            }
        };
        long price = id switch
        {
            AquaBrew => 60L * count / 8, TelekineticGrab => 50L * count / 8, _ => unit * count
        };
        bool curse = WeaponModifierRules.IsCurse(item.Modifier) || item.Glyph?.Grade == GlyphGrade.Curse;
        if (!curse && (item.Modifier != null || item.Glyph != null)) price += price / 2;
        if (item.CursedKnown && (item.Cursed || curse)) price /= 2;
        if (item.CanUpgrade && item.Identified)
        {
            if (price > int.MaxValue) return 0;
            price *= 1L + item.EquipmentLevel;
        }
        if (id == ThrowingStone) price = (price + 1) / 2;
        return price is > 0 and <= int.MaxValue ? (int)price : 0;
    }
}
