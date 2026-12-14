using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Pathfinding;
using UnityEngine;
using UnityEngine.Playables;

namespace BossRush
{
    // 图的原点、块内毫米、条件和面序是同一份导出合同。不得扫描当前场景几何。
    internal sealed class MoonwatchNavigation : IDisposable
    {
        private sealed class Tile
        {
            internal int X, Z;
            internal Int3[] Points;
            internal int[] Indices, Bits;
            internal string[] Doors;
            internal int Conditions;
            internal int[] Filter(int mask, HashSet<string> closed)
            {
                if (Conditions == 0) return (int[])Indices.Clone();
                var result = new List<int>(Indices.Length);
                for (int n = 0; n < Bits.Length; ++n)
                {
                    if ((Bits[n] & mask) != 0 || (Doors[n] != null && closed.Contains(Doors[n]))) continue;
                    for (int j = 0; j < 3; j++) result.Add(Indices[n * 3 + j]);
                }
                return result.ToArray();
            }
        }

        private sealed class Layer
        {
            internal string Id;
            internal Vector3 Origin;
            internal int Size, Width, Height;
            internal RecastGraph Graph;
            internal readonly List<Tile> Tiles = new List<Tile>();
        }

        private readonly List<Layer> layers = new List<Layer>();
        private AstarPath owner;
        private int previousMask;
        private HashSet<string> previousDoors = new HashSet<string>();
        internal BossRushJsonValue Mechanisms { get; private set; }
        internal List<BossRushJsonValue> Hops { get; private set; }

        private static BossRushJsonValue Read(PlayableDirector source, string id, string sha)
        {
            bool ok;
            var asset = source.GetReferenceValue(new PropertyName(id), out ok) as TextAsset;
            if (!ok || asset == null) throw new InvalidOperationException("缺少引用 " + id);
            var bytes = asset.bytes;
            using (var hash = SHA256.Create())
                if (!String.Equals(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("引用版本不符 " + id);
            BossRushJsonValue root;
            string error;
            if (!BossRushJsonParser.TryParse(Encoding.UTF8.GetString(bytes), out root, out error))
                throw new InvalidOperationException(id + " " + error);
            return root;
        }

        internal void ReadData(Transform world)
        {
            var director = world.Find("Navigation").GetComponent<PlayableDirector>();
            if (director == null || director.enabled) throw new InvalidOperationException("导航引用表无效");
            Mechanisms = Read(director, "mechanisms", "2ab631de2b2b16c64007c58cdcf99ff67835c2f890886de8fe4691134710dcd1");
            bool found;
            var asset = director.GetReferenceValue(new PropertyName("states"), out found) as TextAsset;
            if (found)
            {
                if (!asset) throw new FormatException("states.json");
                States = new MoonwatchStateTable(BossRushJsonParser.ParseOrNull(asset.text)
                    ?? throw new FormatException("states.json"));
            }
            var nav = Read(director, "navigation", "55140cde6e54848b7732d915dabc8e50ecc68740c93699b2f45ddec96c97c7e1");
            Hops = nav.GetArray("hops");
            int triangles = 0, blocks = 0;
            foreach (var row in nav.GetArray("graphs"))
            {
                var origin = row.GetArray("origin");
                var dims = row.GetArray("dimensions");
                var layer = new Layer {
                    Id = row.GetString("id", ""), Size = row.GetInt("tileSizeMM", 0),
                    Width = dims[0].AsInt(0), Height = dims[1].AsInt(0),
                    Origin = new Vector3(origin[0].AsFloat(0), origin[1].AsFloat(0), origin[2].AsFloat(0))
                };
                layers.Add(layer);
                foreach (var tile in row.GetArray("tiles"))
                {
                    var t = ParseTile(layer, tile);
                    layer.Tiles.Add(t);
                    triangles += t.Bits.Length;
                    blocks++;
                }
            }
            if (triangles != 245073 || blocks != 576 || layers.Count != 9)
                throw new InvalidOperationException("导航表不完整");
        }

        private Tile ParseTile(Layer layer, BossRushJsonValue tile)
        {
            var points = tile.GetArray("vertices");
            var raw = tile.GetArray("triangles");
            var bits = tile.GetArray("conditions");
            if (points.Count > 4095 || raw.Count != bits.Count * 3) throw new InvalidOperationException(layer.Id);
            var t = new Tile { X = tile.GetInt("x",-1), Z = tile.GetInt("z",-1),
                Points = new Int3[points.Count], Indices = new int[raw.Count],
                Bits = new int[bits.Count], Doors = new string[bits.Count] };
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i].Items;
                t.Points[i] = new Int3(p[0].AsInt(0), p[1].AsInt(0), p[2].AsInt(0));
            }
            for (int i = 0; i < raw.Count; i++)
            {
                int index = raw[i].AsInt(-1);
                if (index < 0 || index >= points.Count) throw new InvalidOperationException("三角形越界");
                t.Indices[i] = index;
            }
            for (int i = 0; i < bits.Count; i++)
            {
                int flag = bits[i].AsInt(-1);
                if ((flag & ~14) != 0) throw new InvalidOperationException("未知导航条件");
                t.Conditions |= t.Bits[i] = flag;
                if ((flag & 8) == 0) continue;
                Vector3 c = layer.Origin + new Vector3(t.X,0,t.Z) * (layer.Size * .001f);
                for (int j = 0; j < 3; j++) c += (Vector3)t.Points[t.Indices[3*i+j]] / 3f;
                t.Doors[i] = DoorAt(c);
            }
            if (t.X < 0 || t.X >= layer.Width || t.Z < 0 || t.Z >= layer.Height)
                throw new FormatException("导航块越界 " + layer.Id);
            return t;
        }

        internal MoonwatchStateTable States { get; private set; }
        private readonly Dictionary<Tile, Tile> selectedTiles = new Dictionary<Tile, Tile>();
        private readonly Dictionary<MoonwatchStateTable.Choice, Dictionary<Tile, Tile>> patches =
            new Dictionary<MoonwatchStateTable.Choice, Dictionary<Tile, Tile>>();
        private readonly HashSet<Tile> dirty = new HashSet<Tile>();

        // 差块始终相对于基底。切回默认必须还原所有上一个状态独有的块。
        internal void PrepareStates()
        {
            if (States == null) return;
            foreach (var group in States.Groups.Values)
                foreach (var option in group.Choices)
                {
                    var changes = new Dictionary<Tile, Tile>();
                    foreach (var row in option.Tiles)
                    {
                        string id = row.GetString("graph", group.Region);
                        var layer = layers.Find(l => l.Id == id);
                        if (layer == null) throw new FormatException("未知图 " + id);
                        var replacement = ParseTile(layer, row);
                        var source = layer.Tiles.Find(t => t.X == replacement.X && t.Z == replacement.Z);
                        if (source == null) throw new FormatException("差块没有基底 " + id);
                        changes.Add(source, replacement);
                    }
                    patches.Add(option, changes);
                }
        }

        internal void Select(MoonwatchStateTable.Choice previous, MoonwatchStateTable.Choice next)
        {
            if (previous == next) return;
            if (previous != null)
                foreach (Tile tile in patches[previous].Keys)
                {
                    selectedTiles.Remove(tile);
                    dirty.Add(tile);
                }
            foreach (var change in patches[next])
            {
                selectedTiles[change.Key] = change.Value;
                dirty.Add(change.Key);
            }
        }

        private string DoorAt(Vector3 center)
        {
            float best = float.PositiveInfinity;
            string id = null;
            foreach (var door in Mechanisms.GetArray("doors"))
            {
                var point = new Vector3(door.GetFloat("x",0),door.GetFloat("base",0),door.GetFloat("z",0));
                float score = (center - point).sqrMagnitude;
                if (score >= best) continue;
                id = door.GetString("id", null);
                best = score;
            }
            if (id == null || best > 9f) throw new InvalidOperationException("导航门位置未配对 " + center);
            return id;
        }

        internal void Prepare()
        {
            owner = AstarPath.active;
            if (owner == null || owner.data == null || owner.isScanning) throw new InvalidOperationException("寻路服务未就绪");

            foreach (var l in layers)
            {
                RecastGraph g = l.Graph = owner.data.AddGraph<RecastGraph>();
                if (g.graphIndex >= 32) throw new InvalidOperationException("寻路图掩码已满");
                g.name = "BossRush_Moonwatch_" + l.Id;
                g.scanEmptyGraph = g.useTiles = true;
                g.enableNavmeshCutting = false;
                g.rotation = Vector3.zero;
                g.editorTileSize = 120;
                g.cellSize = l.Size / 120000f;
                float width = l.Size * .001f;
                g.forcedBoundsSize = new Vector3(width*l.Width, 64, width*l.Height);
                g.forcedBoundsCenter = l.Origin + g.forcedBoundsSize * .5f;
            }
        }

        internal void Apply(bool initial, bool peak, bool wet, HashSet<string> closed)
        {
            int mask = (peak ? 2 : 0) | (wet ? 4 : 0);
            int changed = (mask ^ previousMask) | (previousDoors.SetEquals(closed) ? 0 : 8);
            if (!initial && changed == 0 && dirty.Count == 0) return;
            Exception fault = null;
            owner.AddWorkItem(context =>
            {
                try
                {
                    foreach (var l in layers)
                    {
                        var g = l.Graph;
                        // 初始化空布局。当前 A* 版本空扫描会留下未初始化的 cutSettings。
                        if (initial) g.EnsureInitialized();
                        if (g.tileXCount != l.Width || g.tileZCount != l.Height)
                            throw new InvalidOperationException("块数量 " + l.Id + " " + g.tileXCount + "x" + g.tileZCount);
                        bool batch = false;
                        try
                        {
                            foreach (var source in l.Tiles)
                            {
                                Tile t;
                                if (!selectedTiles.TryGetValue(source, out t)) t = source;
                                if (!initial && !dirty.Contains(source) && (changed & t.Conditions) == 0) continue;
                                if (!batch) { g.StartBatchTileUpdate(); batch = true; }
                                var indices = t.Filter(mask, closed);
                                g.ReplaceTile(t.X, t.Z, (Int3[])t.Points.Clone(), indices, new uint[indices.Length/3], false);
                            }
                        }
                        finally
                        {
                            if (batch) { g.EndBatchTileUpdate(); context.SetGraphDirty(g); }
                        }
                    }
                }
                catch (Exception e) { fault = e; }
            });
            owner.FlushWorkItems();
            if (fault != null) throw new InvalidOperationException("写入图块失败", fault);
            dirty.Clear();
            previousMask = mask;
            previousDoors = new HashSet<string>(closed);
        }

        internal GraphMask Mask(string id)
        {
            foreach (var l in layers) if (l.Id == id) return GraphMask.FromGraph(l.Graph);
            throw new ArgumentOutOfRangeException("id", id);
        }

        internal int Count(string id)
        {
            int count = 0;
            foreach (var layer in layers)
                if (layer.Id == id) layer.Graph.GetNodes((Action<GraphNode>)(n => { if (n.Walkable) count++; }));
            return count;
        }

        public void Dispose()
        {
            foreach (var l in layers)
                if (l.Graph != null && owner != null && owner.data != null) owner.data.RemoveGraph(l.Graph);
            layers.Clear();
            selectedTiles.Clear();
            patches.Clear();
            dirty.Clear();
            States = null;
            owner = null;
            Hops = null;
            Mechanisms = null;
        }
    }
}
