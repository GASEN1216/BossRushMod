using System;
using System.Collections.Generic;

namespace BossRush
{
    // 5.2 所有状态的并集面。编号 0 恒可走，其余条件为若干分支的并集。
    // 条件只在换态时求值。每块只保存条件编号，不会为每个面新建谓词。
    internal sealed class MoonwatchConditions
    {
        private sealed class Term
        {
            internal string Group;
            internal readonly HashSet<string> States = new HashSet<string>(StringComparer.Ordinal);
        }

        private sealed class Condition
        {
            internal readonly List<List<Term>> Any = new List<List<Term>>();
            internal readonly HashSet<string> Groups = new HashSet<string>(StringComparer.Ordinal);
            // 所有分支都要求平水的面，即使还叠着漂物，洪峰时也属于急流。
            internal bool RequiresBaseWater = true;

            internal bool Matches(Dictionary<string, string> current, string group = null, string value = null)
            {
                foreach (var branch in Any)
                {
                    bool pass = true;
                    foreach (var t in branch)
                    {
                        string state = t.Group == group ? value : current[t.Group];
                        if (t.States.Contains(state)) continue;
                        pass = false;
                        break;
                    }
                    if (pass) return true;
                }
                return false;
            }
        }

        private readonly List<Condition> sets = new List<Condition>();
        private readonly Dictionary<string, string> selected = new Dictionary<string, string>();
        private readonly Dictionary<string, HashSet<string>> tiles = new Dictionary<string, HashSet<string>>();
        private readonly Dictionary<string, HashSet<string>> referenced = new Dictionary<string, HashSet<string>>();
        private readonly MoonwatchStateTable table;
        internal readonly bool[] Open;
        internal readonly bool[] Flooded;

        internal static string Key(string graph, int x, int z)
        {
            if (string.IsNullOrEmpty(graph) || x < 0 || z < 0) throw new FormatException("非法导航块");
            return graph + "/" + x + "/" + z;
        }

        internal MoonwatchConditions(MoonwatchStateTable table, BossRushJsonValue nav)
        {
            this.table = table;
            foreach (var pair in table.Groups)
            {
                selected.Add(pair.Key, pair.Value.Baseline.Id);
                tiles.Add(pair.Key, new HashSet<string>());
                referenced.Add(pair.Key, new HashSet<string>());
            }
            var rows = nav.GetArray("conditionSets");
            if (rows == null || rows.Count == 0 || rows[0].Items == null || rows[0].Items.Count != 1 ||
                rows[0].Items[0].Items == null || rows[0].Items[0].Items.Count != 0)
                throw new FormatException("缺少恒真条件");
            sets.Add(new Condition());
            for (int i = 1; i < rows.Count; i++)
            {
                var c = new Condition();
                var alternatives = rows[i].Items;
                if (alternatives == null || alternatives.Count == 0) throw new FormatException("空条件 " + i);
                foreach (var branch in alternatives)
                {
                    if (branch.Items == null || branch.Items.Count == 0) throw new FormatException("空分支 " + i);
                    var conjunction = new List<Term>();
                    foreach (var field in branch.Items)
                    {
                        string key = field.GetString("group", "");
                        var allowed = field.GetArray("states");
                        MoonwatchStateTable.Group group;
                        if (!table.Groups.TryGetValue(key, out group) || allowed.Count == 0 || conjunction.Exists(t => t.Group == key))
                            throw new FormatException("条件引用错误 " + key);
                        var term = new Term { Group = key };
                        c.Groups.Add(key);
                        foreach (var value in allowed)
                        {
                            string id = value.AsString("");
                            if (!group.Choices.Exists(choice => choice.Id == id) || !term.States.Add(id))
                                throw new FormatException("条件状态错误 " + key + "/" + id);
                        }
                        conjunction.Add(term);
                    }
                    if (!conjunction.Exists(term => term.Group == "flood" &&
                        term.States.Contains("base") && !term.States.Contains("peak")))
                        c.RequiresBaseWater = false;
                    c.Any.Add(conjunction);
                }
                sets.Add(c);
            }
            var reverse = nav.GetObject("groupTiles");
            if (reverse == null) throw new FormatException("缺少 groupTiles");
            foreach (var r in reverse.Properties)
            {
                HashSet<string> list;
                if (!tiles.TryGetValue(r.Name, out list) || r.Value.Items == null) throw new FormatException("无效组 " + r.Name);
                foreach (var t in r.Value.Items)
                    if (!list.Add(Key(t.GetString("graph", ""), t.GetInt("x", -1), t.GetInt("z", -1))))
                        throw new FormatException("组内重复图块 " + r.Name);
            }
            Open = new bool[sets.Count];
            Flooded = new bool[sets.Count];
            Open[0] = true;
            Evaluate();
        }

        internal void Attach(string key, int condition)
        {
            if (condition < 0 || condition >= sets.Count) throw new FormatException("未知条件 " + condition);
            foreach (var group in sets[condition].Groups) referenced[group].Add(key);
        }

        internal void Verify()
        {
            foreach (var row in tiles)
                if (!row.Value.SetEquals(referenced[row.Key]))
                    throw new FormatException("导航反向索引与三角面不一致 " + row.Key);
        }

        internal IEnumerable<string> Select(string group, string state)
        {
            table.Groups[group].Find(state);
            selected[group] = state;
            return tiles[group];
        }

        internal void Evaluate()
        {
            for (int i = 1; i < sets.Count; i++)
            {
                var c = sets[i];
                Open[i] = c.Matches(selected);
                // 漂物只阻挡通行，不消除洪峰伤害。混合分支与洞内渗水仍按其余条件判定。
                Flooded[i] = c.RequiresBaseWater || (c.Groups.Contains("flood") && c.Matches(selected, "flood", "base") &&
                    !c.Matches(selected, "flood", "peak")) ||
                    (c.Groups.Contains("seep") && c.Matches(selected, "seep", "dry") &&
                    !c.Matches(selected, "seep", "high"));
            }
        }
    }
}
