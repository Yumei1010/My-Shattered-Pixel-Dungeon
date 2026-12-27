using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.simulation.combat;

// 按当前状态预估血量与屏障合计损失。只读当前效果，不消耗随机流，也不预演后续移动或治疗。
public static class MobDamageForecast
{
    // StatusPane.Dot 取 Buff.DOTbuff.totalIncomingDMG 的合计值，实际展示不超过剩余血量和盾量。
    // Burning 在本项目于结算时掷伤害，预览取均值，不额外消耗一次战斗随机数。
    public static int EstimateHero(ActorBuffState buff, int depth)
    {
        if (buff.IsExpired) return 0;
        double turns = Math.Ceiling(buff.Remaining);
        double estimate;
        switch (buff.Kind)
        {
            case BuffKind.Burning:
                estimate = Math.Floor(turns * (2 + depth / 8d) + .5);
                break;
            case BuffKind.Poison:
                // 将每拍 1 + i / 3 按三个连续的 i 分组求和。
                double groups = Math.Floor(turns / 3);
                estimate = turns + 1.5 * groups * (groups - 1) + groups * (turns % 3 + 1);
                break;
            case BuffKind.Ooze:
                estimate = depth < 5 ? Math.Floor(turns / 2) : depth == 5 ? turns : turns * (1 + depth / 5);
                break;
            case BuffKind.Corrosion:
                estimate = 0;
                int power = buff.FlatPerTick;
                for (int i = 0; i < Math.Min(turns, 10); i++)
                {
                    var tick = BuffRules.CorrosionTick(power, depth);
                    estimate += tick.Damage;
                    power = tick.NextPower;
                }
                break;
            case BuffKind.Bleeding:
                estimate = Math.Floor(buff.Remaining * 4d + .5);
                break;
            default:
                return 0;
        }
        return (int)Math.Min(int.MaxValue, estimate);
    }

    public static int Estimate(MobState mob, ActorBuffState buff, int depth, bool onWater)
    {
        if (buff.IsExpired) return 0;
        double turns = Math.Ceiling(buff.Remaining);
        int Hit(int amount) => mob.DamageBeforeBarrier(amount);
        static int Limit(double amount) => (int)Math.Min(int.MaxValue, amount);

        switch (buff.Kind)
        {
            case BuffKind.Burning:
                // 每拍随机伤害的下界为 1。已燃烧过的目标入水立即熄灭。
                if (onWater && buff.Acted) return 0;
                return Limit((onWater ? 1 : turns) * Hit(1));
            case BuffKind.Ooze:
                if (mob.Kind == MobKind.Goo || onWater && buff.Acted) return 0;
                int first = BuffRules.OozeDamage(depth, buff.Remaining);
                if (onWater) return Hit(first);
                if (depth < 5) return Limit(Math.Floor((turns + first) / 2) * Hit(1));
                return Limit(turns * Hit(first));
            case BuffKind.Corrosion:
                int power = buff.FlatPerTick;
                long total = 0;
                // 存档与施加规则限制腐蚀最多持续十拍。
                for (int i = 0; i < Math.Min(turns, 10); i++)
                {
                    var (damage, next) = BuffRules.CorrosionTick(power, depth);
                    total += Hit(mob.Kind == MobKind.Goo ? damage / 2 : damage);
                    power = next;
                }
                return Limit(total);
            case BuffKind.Poison:
                // 延迟只影响首拍时机。逐击取整，累计到整条血量与屏障后即可停止。
                if (Hit(1) == 0) return 0;
                double capacity = (double)mob.Hp + (BuffRules.GetBuff(mob.Buffs, BuffKind.Barrier)?.Remaining ?? 0);
                if (turns >= capacity) return Limit(capacity);
                long poison = 0;
                for (int i = 0; i < turns && poison < capacity; i++)
                    poison += Hit(BuffRules.PoisonDamage(buff.Remaining - i));
                return Limit(Math.Min(poison, capacity));
            case BuffKind.Bleeding:
                // 延用流血强度的四倍近似，随机衰减不参与预测。
                return Hit(Limit(Math.Floor(4d * buff.Remaining + .5)));
            case BuffKind.Corruption:
                return Hit(1) > 0 ? mob.MaxHp : 0;
            default:
                return 0;
        }
    }
}
