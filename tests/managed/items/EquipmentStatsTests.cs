using System.Globalization;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.Tests.items;

public sealed class EquipmentStatsTests
{
    private static readonly string[] Rows = File.ReadAllLines(
        Path.Combine(AppContext.BaseDirectory, "fixtures", "equipment", "stats.tsv"));

    public static IEnumerable<object[]> Profiles =>
        Rows.Select(r => r.Split('\t')[0]).Distinct().Select(id => new object[] { id });

    [Fact]
    public void FrozenTableContainsAllEquipmentSamples()
    {
        Assert.Equal(71, Profiles.Count());
        Assert.Equal(303, Rows.Length);
        var data = System.Text.Encoding.UTF8.GetBytes(string.Join('\n', Rows) + "\n");
        Assert.Equal("7968518AE568BEF2861CE4E6B8D3F357D22BDD59181F1658D3E681986A6C4A33",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)));
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void OriginalEquipmentStats(string id)
    {
        var def = ItemCatalog.Get(id);
        int count = 0;
        foreach (var row in Rows.Where(r => r.StartsWith(id + "\t", StringComparison.Ordinal)))
        {
            var fields = row.Split('\t');
            int Number(int column) => int.Parse(fields[column], CultureInfo.InvariantCulture);
            float Factor(int column) => float.Parse(fields[column], CultureInfo.InvariantCulture);
            int level = Number(1);
            count++;
            bool missile = def.Category == ItemCategory.MissileWeapon;
            int str = missile ? EquipmentRules.ComputeMissileStrReq(def, level) : EquipmentRules.ComputeStrReq(def, level);
            var (min, max) = def.Category switch
            {
                ItemCategory.Armor => (EquipmentRules.ComputeArmorDrMin(def, level), EquipmentRules.ComputeArmorDrMax(def, level)),
                ItemCategory.MissileWeapon => EquipmentRules.MissileDamage(def, level, null),
                ItemCategory.Weapon => (EquipmentRules.ComputeWeaponMin(def, level), EquipmentRules.ComputeWeaponMax(def, level)),
                _ => throw new InvalidOperationException("Unexpected equipment group.")
            };
            Assert.Equal((Number(2), Number(3), Number(4)), (str, min, max));
            CheckStrengthPenalties(def, level, Number(2), Factor(5), Factor(6));
            if (def.Category == ItemCategory.Armor) continue;
            Assert.Equal((Factor(5), Factor(6), Number(7)), (def.AccuracyFactor, def.DelayFactor, def.Reach));
            if (missile)
                Assert.Equal(Factor(8), EquipmentRules.ComputeMissileDurabilityPerUse(def, level));
        }
        Assert.Equal(def.Upgradable ? 5 : 1, count);
    }

    // 以原版表中的力量需求、基础命中和攻速为起点，逐点降低力量，独立验证叠乘。
    private static void CheckStrengthPenalties(ItemDefinition def, int level, int required, float accuracy, float delay)
    {
        double time = 1, skill = 1;
        for (int strength = 20; strength >= 10; strength--)
        {
            if (strength < required)
            {
                time *= 1.2;
                skill /= 1.5;
            }
            if (def.Category == ItemCategory.Armor)
            {
                Assert.Equal((float)time, EquipmentRules.ComputeArmorMoveDelayMultiplier(def, level, strength), 5);
                Assert.Equal((float)skill, EquipmentRules.ComputeArmorEvasionMultiplier(def, level, strength), 5);
                Assert.Equal(2 * Math.Max(0, required - strength), EquipmentRules.ComputeArmorDrPenalty(def, level, strength));
            }
            else if (def.Category == ItemCategory.MissileWeapon)
            {
                Assert.Equal((float)(delay * time), EquipmentRules.ComputeMissileDelayFactor(def, level, strength), 5);
                Assert.Equal((float)(accuracy * skill * 1.5), EquipmentRules.ComputeMissileAccuracyFactor(def, level, strength, false), 5);
                Assert.Equal(strength >= required, EquipmentRules.CanMissileSurpriseAttack(def, level, strength));
            }
            else
            {
                Assert.Equal((float)(delay * time), EquipmentRules.ComputeWeaponDelayFactor(def, level, strength), 5);
                Assert.Equal((float)(accuracy * skill), EquipmentRules.ComputeWeaponAccuracyFactor(def, level, strength), 5);
                Assert.Equal(strength >= required && !def.PreventsSurprise, EquipmentRules.CanWeaponSurpriseAttack(def, level, strength));
            }
        }
    }
}
