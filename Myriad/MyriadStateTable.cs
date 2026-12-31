using System;
using System.Collections.Generic;

namespace BossRush
{
    // 公开给本模块的符号顺序对应内容规划 §3.2，不用可移动的棋盘格作状态键。
    internal enum MyriadSite
    {
        Kitchen, Water, Stage, Pharmacy, Armory, Flowers, Jail, Chess, Tea,
        Bridge, Terrace, Gear, Store, TowerWindows
    }

    internal static class MyriadStateTable
    {
        internal const int Count = 14;
        internal const string When = "spawn";

        internal sealed class Choice
        {
            internal readonly string Id, Path;
            internal readonly bool Baseline;
            internal readonly float Probability;

            internal Choice(string group, string id, bool baseline)
            {
                Id = id;
                Path = "States/" + group + "/" + id;
                Baseline = baseline;
                Probability = .5f;
            }
        }

        internal sealed class Group
        {
            internal readonly string Id, Region;
            internal readonly MyriadSite Site;
            internal readonly int Room;
            internal readonly Choice Baseline, Alternative;

            internal Group(MyriadSite site, string id, string region, int room, string first, string second)
            {
                Id = id;
                Site = site;
                Region = region;
                Room = room;
                Baseline = new Choice(id, first, true);
                Alternative = new Choice(id, second, false);
            }

            internal Choice Find(string id)
            {
                if (id == Baseline.Id) return Baseline;
                if (id == Alternative.Id) return Alternative;
                throw new FormatException("万间未知现场状态 " + Id + "/" + id);
            }

            internal Choice Roll(double value)
            {
                if (!(value >= 0 && value < 1)) throw new ArgumentOutOfRangeException(nameof(value));
                return value < Baseline.Probability ? Baseline : Alternative;
            }
        }

        // 每行按设计稿从左到右。第一项作作者基底，未指定概率时两态平分。
        // 廊间绑定房号，其他层的固定设施按 Site 绑定，-1 不参与廊间房号查找。
        private static readonly Group[] Catalog =
        {
            new Group(MyriadSite.Kitchen,      "ST-01", "hall",   2, "lit",       "cold"),
            new Group(MyriadSite.Water,        "ST-02", "hall",   3, "full",      "empty"),
            new Group(MyriadSite.Stage,        "ST-03", "hall",  10, "hung",      "drawn_up"),
            new Group(MyriadSite.Pharmacy,     "ST-04", "hall",   6, "shut",      "ransacked"),
            new Group(MyriadSite.Armory,       "ST-05", "hall",   4, "full",      "half_empty"),
            new Group(MyriadSite.Flowers,      "ST-06", "hall",   7, "bloom",     "leaves"),
            new Group(MyriadSite.Jail,         "ST-07", "hall",   8, "locked",    "unlocked"),
            new Group(MyriadSite.Chess,        "ST-08", "hall",  20, "endgame",   "scattered"),
            new Group(MyriadSite.Tea,          "ST-09", "hall",  19, "guests",    "vacant"),
            new Group(MyriadSite.Bridge,       "ST-10", "roof",  -1, "raised",    "lowered"),
            new Group(MyriadSite.Terrace,      "ST-11", "roof",  -1, "quilts",    "bare"),
            new Group(MyriadSite.Gear,         "ST-12", "well",  -1, "turning",   "stopped"),
            new Group(MyriadSite.Store,        "ST-13", "well",  -1, "left",      "right"),
            new Group(MyriadSite.TowerWindows, "ST-14", "tower", -1, "four_open", "two_open")
        };

        internal static Group At(MyriadSite site) { return Catalog[(int)site]; }

        internal static Group Find(string id)
        {
            foreach (var item in Catalog)
                if (item.Id == id) return item;
            throw new FormatException("万间未知现场组 " + id);
        }

        // 状态只属于本趟。按固定组序消耗十四次随机数，作者导出顺序、强制选项都不影响其他组。
        internal static MyriadStates Roll(Random rng, Func<string, string> pinned = null)
        {
            var states = new MyriadStates();
            foreach (var group in Catalog)
            {
                Choice chosen = group.Roll(rng.NextDouble());
                string forced = pinned == null ? null : pinned(group.Id);
                if (forced != null) chosen = group.Find(forced);
                states = states.With(group.Site, chosen.Id);
            }
            return states;
        }

        // 只核对 states.json v2 中这十四组与作者节点的契约。几何、碰撞和导航摘要由实包绑定另核。
        internal static void VerifyExport(BossRushJsonValue data)
        {
            int version;
            List<BossRushJsonValue> groups;
            if (data == null || !data.TryGetInt("version", out version) || version != 2 ||
                !data.TryGetArray("groups", out groups) || groups.Count != Count)
                throw new FormatException("万间现场状态表头无效");
            var bindings = data.GetProperty("bindings");
            if (bindings != null && (bindings.Properties == null || bindings.Properties.Count != 0))
                throw new FormatException("万间现场组不能互相切换");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in groups)
            {
                var group = Find(row.GetString("id", ""));
                List<BossRushJsonValue> choices;
                if (!seen.Add(group.Id) || row.GetString("region", "") != group.Region ||
                    row.GetString("when", "") != When || !row.TryGetArray("states", out choices) ||
                    choices.Count != 2)
                    throw new FormatException("万间现场组无效 " + group.Id);
                int mask = 0;
                foreach (var item in choices)
                {
                    Choice choice = group.Find(item.GetString("id", ""));
                    float p;
                    bool baseline;
                    int bit = choice.Baseline ? 1 : 2;
                    if ((mask & bit) != 0 || !item.TryGetFloat("p", out p) || p != choice.Probability ||
                        !item.TryGetBool("default", out baseline) || baseline != choice.Baseline ||
                        item.GetString("path", "") != choice.Path)
                        throw new FormatException("万间状态路径、默认值或概率无效 " + choice.Path);
                    mask |= bit;
                }
            }
        }
    }

    // 值类型快照。单组操作只改对应位。默认值为所有组的基底态。
    internal readonly struct MyriadStates
    {
        private readonly int alternatives;
        private MyriadStates(int bits) { alternatives = bits; }

        internal MyriadStateTable.Choice Current(MyriadSite site)
        {
            var group = MyriadStateTable.At(site);
            return (alternatives & (1 << (int)site)) == 0 ? group.Baseline : group.Alternative;
        }

        internal MyriadStates With(MyriadSite site, string id)
        {
            int bit = 1 << (int)site;
            var choice = MyriadStateTable.At(site).Find(id);
            return new MyriadStates(choice.Baseline ? alternatives & ~bit : alternatives | bit);
        }
    }
}
