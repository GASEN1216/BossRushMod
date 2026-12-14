using System;
using System.Collections.Generic;

namespace BossRush
{
    // 只解析作者数据。节点是否存在与整份引用的摘要分别在场景、导航绑定时检查。
    internal sealed class MoonwatchStateTable
    {
        internal sealed class Choice
        {
            internal string Id, Path;
            internal float Probability;
            internal int ChangedCells;
            internal List<BossRushJsonValue> Tiles;
        }

        internal sealed class Group
        {
            internal string Id, Region, When;
            internal readonly List<Choice> Choices = new List<Choice>();
            internal Choice Baseline;
            internal Choice Find(string id)
            {
                foreach (var candidate in Choices) if (candidate.Id == id) return candidate;
                throw new InvalidOperationException(Id + "/" + id);
            }

            internal Choice Roll(double roll)
            {
                if (When == "runtime") return Baseline;
                foreach (var choice in Choices)
                {
                    roll -= choice.Probability;
                    if (roll < 0) return choice;
                }
                for (int i = Choices.Count - 1; i >= 0; --i)
                    if (Choices[i].Probability > 0) return Choices[i];
                return Baseline;
            }
        }

        internal readonly Dictionary<string, Group> Groups = new Dictionary<string, Group>(StringComparer.Ordinal);
        internal readonly Dictionary<string, BossRushJsonValue> Movers = new Dictionary<string, BossRushJsonValue>(StringComparer.Ordinal);

        private static string Id(BossRushJsonValue item)
        {
            string id = item.GetString("id", "");
            if (String.IsNullOrWhiteSpace(id) || id == "." || id == ".." || id.Contains("/") || id.Contains("\\"))
                throw new FormatException("状态标识无效 " + id);
            return id;
        }

        internal MoonwatchStateTable(BossRushJsonValue root)
        {
            var owners = new Dictionary<string, string>();
            foreach (var row in root.GetArray("groups"))
            {
                var group = new Group { Id = Id(row), Region = row.GetString("region", "main"), When = row.GetString("when", "") };
                if (group.When != "runtime" && group.When != "spawn" && group.When != "both")
                    throw new FormatException("状态时机 " + group.Id);
                Groups.Add(group.Id, group);
                double sum = 0;
                var seen = new HashSet<string>();
                foreach (var state in row.GetArray("states"))
                {
                    string id = Id(state);
                    string path = "States/" + group.Id + "/" + id;
                    float p = state.GetFloat("p", 0);
                    if (state.GetString("path", path) != path || !seen.Add(id) || !(p >= 0 && p <= 1))
                        throw new FormatException(path);
                    var choice = new Choice { Id = id, Path = path, Probability = p, ChangedCells = state.GetInt("changed", 0), Tiles = state.GetArray("tiles") };
                    if (state.GetBool("default", false) || row.GetString("default", "") == id)
                    {
                        if (group.Baseline != null) throw new FormatException("重复默认态 " + path);
                        group.Baseline = choice;
                    }
                    var tiles = new HashSet<string>();
                    if (choice.Tiles != null)
                        foreach (var tile in choice.Tiles)
                        {
                            string key = tile.GetString("graph", group.Region) + "/" + tile.GetInt("x", -1) + "/" + tile.GetInt("z", -1);
                            string owner;
                            if (!tiles.Add(key) || (owners.TryGetValue(key, out owner) && owner != group.Id))
                                throw new FormatException("状态差块重叠 " + key);
                            owners[key] = group.Id;
                        }
                    sum += p;
                    group.Choices.Add(choice);
                }
                if (group.Baseline == null || (group.When != "runtime" && Math.Abs(1 - sum) > 0.0001))
                    throw new FormatException("缺默认态或概率不守恒 " + group.Id);
            }
            if (Groups.Count == 0) throw new FormatException("状态组表为空");
            foreach (var mover in root.GetArray("movers"))
            {
                string id = Id(mover), path = "Movers/" + id;
                if (mover.GetString("path", path) != path) throw new FormatException(path);
                string owner = mover.GetString("group", "");
                if (owner.Length != 0 && !Groups.ContainsKey(owner)) throw new FormatException("可动件缺组 " + path);
                Movers.Add(id, mover);
            }
        }
    }
}
