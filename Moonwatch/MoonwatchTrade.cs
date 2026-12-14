using System;

namespace BossRush
{
    // 只做整数估价。与官方价同单位，卖出、换入向下取整，购买、邮资向上取整。
    internal static class MoonwatchTrade
    {
        internal static int Price(int value, int quantity, int tenths, bool roundUp)
        {
            if (value <= 0 || quantity <= 0 || tenths <= 0) return 0;
            long total = (long)value * quantity;
            if (total > (long)int.MaxValue * 10 / tenths) return 0;
            return (int)((total * tenths + (roundUp ? 9 : 0)) / 10);
        }

        internal static int Exchange(int unit, int count, int target, int capacity)
        {
            if (target <= 0 || capacity <= 0) return 0;
            int received = Price(unit, count, 9, false) / target;
            return received > capacity ? 0 : received;
        }

        internal static int Repair(int value, float maximum, float remaining, float current, float ratio, out float loss)
        {
            loss = 0;
            if (value <= 0 || maximum <= 0 || remaining < 1 || remaining > maximum ||
                current < 0 || current >= remaining || ratio < 0 || ratio >= 1) return 0;
            float missing = remaining - current;
            float lost = missing * ratio;
            float restored = missing - lost;
            if (!(restored > 0)) return 0;
            loss = lost / maximum;
            return Price((int)Math.Ceiling(value * (restored / maximum) * .5f), 1, 12, true);
        }

        internal static bool Credit(bool paid, bool tab, int owed, int price, bool prescription)
        {
            return !paid && !tab && owed == 0 && price > 0 && price <= (prescription ? 6000 : 3000);
        }

        internal sealed class Goods
        {
            internal readonly int Type, Count, Weight;
            internal Goods(int type, int count, int weight)
            {
                Type = type;
                Count = count;
                Weight = weight;
            }
        }

        // 价格取整前期望回收率九成。权重之和 100，开袋不重抽，价格永远不依赖本次抽中的物品。
        internal static readonly Goods[][] Sacks =
        {
            new[] { new Goods(12, 1, 40), new Goods(13, 2, 30), new Goods(140, 30, 25), new Goods(68, 1, 5) },
            new[] { new Goods(17, 1, 40), new Goods(19, 1, 30), new Goods(137, 1, 20), new Goods(15, 1, 10) },
            new[] { new Goods(15, 1, 45), new Goods(14, 1, 30), new Goods(119, 1, 20), new Goods(500182, 1, 5) }
        };

        internal static int SackCost(int size, Func<int,int> value)
        {
            long sum = 0;
            foreach (var g in Sacks[size])
            {
                int price = value(g.Type);
                if (price <= 0) return 0;
                sum += (long)g.Weight * g.Count * price;
            }
            return (int)((sum + 45) / 90);
        }

        internal static Goods Draw(int size, int roll)
        {
            if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException("roll");
            foreach (var g in Sacks[size])
            {
                roll -= g.Weight;
                if (roll < 0) return g;
            }
            throw new ArgumentOutOfRangeException("roll");
        }
    }
}
