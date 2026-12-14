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
        internal const int StateTileCount = 688;
        private sealed class Tile
        {
            internal int X, Z;
            internal Int3[] Points;
            internal int[] Indices, Bits;
            internal string[] Doors;
            internal int Conditions;
            internal int[] Filter(int mask, HashSet<string> closed, MoonwatchConditions conditions)
            {
                if (Conditions == 0) return (int[])Indices.Clone();
                var result = new List<int>(Indices.Length);
                for (int n = 0; n < Bits.Length; ++n)
                {
                    if (conditions != null)
                    {
                        if (!conditions.Open[Bits[n]]) continue;
                    }
                    else if ((Bits[n] & mask) != 0 || (Doors[n] != null && closed.Contains(Doors[n]))) continue;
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
            internal Sprite Map;
            internal bool ShowMap = true;
            internal int GridWidth, GridHeight;
            internal float Pitch { get { return Size / 120000f; } }

            // 5.2 的 landingCell 按原栅格行宽编号，最后一块的补齐区域不能参与解码。
            internal void ReadGrid(PlayableDirector source)
            {
                switch (Id)
                {
                    case "main": GridWidth = 2880; GridHeight = 2400; break;
                    case "gallery": GridWidth = 704; GridHeight = 112; break;
                    case "upper": GridWidth = 1224; GridHeight = 352; break;
                    case "roofs": GridWidth = 528; GridHeight = 992; break;
                    case "canopy": GridWidth = 680; GridHeight = 456; break;
                    case "truck_roof": GridWidth = 64; GridHeight = 72; break;
                    case "dome_ring": GridWidth = GridHeight = 128; break;
                    case "tower": GridWidth = 176; GridHeight = 64; break;
                    case "tunnel": GridWidth = 1296; GridHeight = 768; break;
                    case "G": GridWidth = 256; GridHeight = 304; break;
                    case "T": GridWidth = 256; GridHeight = 304; break;
                    case "D": GridWidth = 256; GridHeight = 304; break;
                    case "air_raid": GridWidth = 720; GridHeight = 480; break;
                    case "archive": GridWidth = 560; GridHeight = 400; break;
                    case "observatory": GridWidth = 368; GridHeight = 288; break;
                    case "obs2": GridWidth = 368; GridHeight = 288; break;
                    case "obs3": GridWidth = 368; GridHeight = 288; break;
                    case "obs4": GridWidth = 368; GridHeight = 288; break;
                    case "conveyor": GridWidth = 800; GridHeight = 320; break;
                    case "soundstage": GridWidth = 480; GridHeight = 320; break;
                    default: throw new FormatException(Id);
                }
                if ((GridWidth + 119) / 120 != Width || (GridHeight + 119) / 120 != Height)
                    throw new FormatException("图层尺寸 " + Id);
                Transform mark = source.transform.Find(Id + "/Map");
                if (!mark) return;
                ShowMap = mark.gameObject.activeSelf;
                bool found;
                Map = source.GetReferenceValue(new PropertyName("map/" + Id), out found) as Sprite;
                if (!found || !Map) throw new FormatException("map/" + Id);
            }
            internal readonly List<Tile> Tiles = new List<Tile>();
        }

        private readonly List<Layer> layers = new List<Layer>();
        // 公开接入只放行设计复核过的整组引用，未知版本不能降级成旧禁行位。
#if BOSSRUSH_DEV
        private const string ReviewedStates = "a1c9220f07568c848ba006d6e3aa5e11840ad7bdae19b59807b6c44783f22639";
        // 阶段 5.2 的候选导出，只供隔离副本验证。
        private static readonly string ReviewedMechanisms = "77d7f3e31aa7a33020bb2d19854ae9213cc4c24446c37d3e59f06a5cf88fcb4b";
        private static readonly string ReviewedNavigation = "742ea4389fa477b2f158bfe55f4912d6287181b630c82527dfb79305d09b2fc4";
#else
        private static readonly string ReviewedStates = null;
        private static readonly string ReviewedMechanisms = null;
        private static readonly string ReviewedNavigation = null;
#endif
        // 5.3 会增加主图格灰面数据，未交付摘要前不得接受未知二进制表。
        private static readonly string ReviewedPrint = null;
        private byte[] print;
        private MoonwatchConditions conditions;
        private readonly Dictionary<string, Tile> byKey = new Dictionary<string, Tile>();
        internal int TileCount { get { return byKey.Count; } }
        private AstarPath owner;
        private int previousMask;
        private HashSet<string> previousDoors = new HashSet<string>();
        internal BossRushJsonValue Mechanisms { get; private set; }
        internal List<BossRushJsonValue> Hops { get; private set; }

        private static byte[] ReadBytes(PlayableDirector source, string id, string sha)
        {
            bool ok;
            var asset = source.GetReferenceValue(new PropertyName(id), out ok) as TextAsset;
            if (!ok || asset == null) throw new InvalidOperationException("缺少引用 " + id);
            var bytes = asset.bytes;
            using (var hash = SHA256.Create())
                if (!String.Equals(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("引用版本不符 " + id);
            return bytes;
        }

        private static BossRushJsonValue Read(PlayableDirector source, string id, string sha)
        {
            var bytes = ReadBytes(source, id, sha);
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
            bool found;
            director.GetReferenceValue(new PropertyName("states"), out found);
            if (found)
            {
                bool hasPrint;
                director.GetReferenceValue(new PropertyName("print"), out hasPrint);
                if (hasPrint != (ReviewedPrint != null)) throw new FormatException("灰面格版本不符");
                if (hasPrint)
                {
                    print = ReadBytes(director, "print", ReviewedPrint);
                    if (!MoonwatchFieldRules.ValidPrint(print)) throw new FormatException("灰面格无效");
                }
                States = new MoonwatchStateTable(Read(director, "states", ReviewedStates));
                if (ReviewedMechanisms == null || ReviewedNavigation == null)
                    throw new InvalidOperationException("5.2 的机制与导航摘要尚未复核");
            }
            Mechanisms = Read(director, "mechanisms", found ? ReviewedMechanisms :
                "2ab631de2b2b16c64007c58cdcf99ff67835c2f890886de8fe4691134710dcd1");
            var nav = Read(director, "navigation", found ? ReviewedNavigation :
                "55140cde6e54848b7732d915dabc8e50ecc68740c93699b2f45ddec96c97c7e1");
            if (found) conditions = new MoonwatchConditions(States, nav);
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
                if (found) layer.ReadGrid(director);
                layers.Add(layer);
                foreach (var tile in row.GetArray("tiles"))
                {
                    var t = ParseTile(layer, tile);
                    layer.Tiles.Add(t);
                    byKey.Add(MoonwatchConditions.Key(layer.Id, t.X, t.Z), t);
                    triangles += t.Bits.Length;
                    blocks++;
                }
            }
            if (conditions == null)
            {
                if (triangles != 245073 || blocks != 576 || layers.Count != 9)
                    throw new InvalidOperationException("导航表不完整");
            }
            else
            {
                if (triangles != 258150 || blocks != StateTileCount || layers.Count != 18 || Hops.Count != 71)
                    throw new InvalidOperationException("现场导航表不完整");
                if (print != null && !layers.Exists(l => l.Id == "dome_ring")) throw new FormatException("dome_ring");
                conditions.Verify();
                var graphs = new HashSet<string>();
                foreach (var l in layers)
                    if (!graphs.Add(l.Id) || l.Tiles.Count == 0) throw new FormatException("重复或空图 " + l.Id);
                foreach (string id in new[] { "main", "tunnel", "G", "T", "D", "air_raid", "archive", "observatory",
                    "obs2", "obs3", "obs4", "conveyor", "soundstage", "tower", "gallery", "upper", "roofs", "canopy" })
                    if (!graphs.Contains(id)) throw new FormatException("缺少寻路图 " + id);
            }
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
            string key = MoonwatchConditions.Key(layer.Id, t.X, t.Z);
            for (int i = 0; i < bits.Count; i++)
            {
                int flag = bits[i].AsInt(-1);
                if (conditions != null)
                {
                    t.Bits[i] = flag;
                    if (flag != 0)
                    {
                        conditions.Attach(key, flag);
                        t.Conditions = 1;
                    }
                    continue;
                }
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
        private readonly HashSet<Tile> dirty = new HashSet<Tile>();

        internal void Select(MoonwatchStateTable.Choice previous, MoonwatchStateTable.Choice next)
        {
            if (previous == next) return;
            foreach (var key in conditions.Select(next.GroupId, next.Id)) dirty.Add(byKey[key]);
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

        internal bool LeavesPrint(Vector3 at)
        {
            return print == null ? MoonwatchFieldRules.Dusty(at.x, at.z) :
                MoonwatchFieldRules.LeavesPrint(print, at.x, at.z);
        }

        internal Vector3 LandingCell(BossRushJsonValue hop)
        {
            var layer = layers.Find(l => l.Id == hop.GetString("dest", ""));
            int cell = hop.GetInt("landingCell", -1);
            if (layer == null || cell < 0 || cell >= layer.GridWidth * layer.GridHeight)
                throw new FormatException("落脚格 " + hop.GetString("source", ""));
            return layer.Origin + layer.Pitch * new Vector3(cell % layer.GridWidth + .5f, 0, cell / layer.GridWidth + .5f);
        }

        internal bool ShowsMap(string id)
        {
            var layer = layers.Find(l => l.Id == id);
            return layer != null && layer.ShowMap;
        }

        internal int Revision { get; private set; }

        // 副图只有一层的可走面进入 M 图。以半米为一像素，地面变更后整层再画一次。
        internal Sprite FloorPlan(string graph, out Vector3 center, out float width, out bool borrowed)
        {
            var layer = layers.Find(l => l.Id == graph);
            if (layer == null) throw new InvalidOperationException(graph);
            borrowed = layer.Map != null;
            if (borrowed)
            {
                width = layer.Pitch * layer.GridWidth;
                center = layer.Origin + new Vector3(width * .5f, 0, layer.Pitch * layer.GridHeight * .5f);
                return layer.Map;
            }
            float tileSize = layer.Size * .001f;
            width = layer.Width * tileSize;
            float height = layer.Height * tileSize;
            center = layer.Origin + new Vector3(width*.5f,0,height*.5f);
            int sx = Mathf.CeilToInt(width*2), sy = Mathf.CeilToInt(height*2);
            var pixels = new Color32[sx*sy];
            bool dark = graph.StartsWith("obs", StringComparison.Ordinal);
            for (int k=0;k<pixels.Length;k++) pixels[k] = new Color32(25,32,37,236);
            if (!dark)
            foreach (var source in layer.Tiles)
            {
                Tile tile = source;
                Vector3 shift = new Vector3(tile.X*tileSize,0,tile.Z*tileSize);
                var indices = tile.Filter(previousMask, previousDoors, conditions);
                for (int i=0;i<indices.Length;i+=3)
                {
                    var a = ((Vector3)tile.Points[indices[i]] + shift)*2;
                    var b = ((Vector3)tile.Points[indices[i+1]] + shift)*2;
                    var c = ((Vector3)tile.Points[indices[i+2]] + shift)*2;
                    float sign = Mathf.Sign(Side(a,b,c));
                    int x0 = Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                    int x1 = Mathf.Min(sx,Mathf.CeilToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                    int y0 = Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.z,Mathf.Min(b.z,c.z))));
                    int y1 = Mathf.Min(sy,Mathf.CeilToInt(Mathf.Max(a.z,Mathf.Max(b.z,c.z))));
                    for (int y=y0;y<y1;y++)
                        for (int x=x0;x<x1;x++)
                        {
                            var p = new Vector3(x+.5f,0,y+.5f);
                            if (Side(a,b,p)*sign >= 0 && Side(b,c,p)*sign >= 0 && Side(c,a,p)*sign >= 0)
                                pixels[y*sx+x] = new Color32(118,143,145,255);
                        }
                }
            }
            var tex = new Texture2D(sx,sy,TextureFormat.RGBA32,false);
            tex.name = "MoonwatchFloor_" + graph;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex,new Rect(0,0,sx,sy),new Vector2(.5f,.5f),sx/width,0,SpriteMeshType.FullRect);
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

        // 取基底上的洪峰条件三角面。洪峰期间这些面已经从活动 A* 图移除。
        internal bool InSurge(string graph, Vector3 at)
        {
            if (graph != "main" && graph != "tunnel") return false;
            foreach (var layer in layers)
            {
                if (layer.Id != graph) continue;
                var local = at - layer.Origin;
                float tileSize = layer.Size * .001f;
                int x = Mathf.FloorToInt(local.x / tileSize), z = Mathf.FloorToInt(local.z / tileSize);
                local -= new Vector3(x, 0, z) * tileSize;
                foreach (var tile in layer.Tiles)
                {
                    if (tile.X != x || tile.Z != z || (conditions == null && (tile.Conditions & 2) == 0)) continue;
                    for (int i = 0; i < tile.Bits.Length; i++)
                    {
                        if (conditions != null ? !conditions.Flooded[tile.Bits[i]] : (tile.Bits[i] & 2) == 0) continue;
                        Vector3 a = (Vector3)tile.Points[tile.Indices[3*i]];
                        Vector3 b = (Vector3)tile.Points[tile.Indices[3*i+1]];
                        Vector3 c = (Vector3)tile.Points[tile.Indices[3*i+2]];
                        float area = Side(a, b, c);
                        if (Mathf.Abs(area) < 1e-6f) continue;
                        float u = Side(b,c,local) / area, v = Side(c,a,local) / area;
                        if (u < 0 || v < 0 || u+v > 1) continue;
                        if (Mathf.Abs(local.y - (a.y*u + b.y*v + c.y*(1-u-v))) < 1) return true;
                    }
                }
            }
            return false;
        }

        private static float Side(Vector3 a, Vector3 b, Vector3 c)
        {
            return (b.x-a.x)*(c.z-a.z) - (b.z-a.z)*(c.x-a.x);
        }

        internal void Apply(bool initial, bool peak, bool wet, HashSet<string> closed)
        {
            int mask = (peak ? 2 : 0) | (wet ? 4 : 0);
            int changed = (mask ^ previousMask) | (previousDoors.SetEquals(closed) ? 0 : 8);
            if (conditions != null)
            {
                changed = 0;
                conditions.Evaluate();
            }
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
                                Tile t = source;
                                if (!initial && !dirty.Contains(source) && (changed & t.Conditions) == 0) continue;
                                if (!batch) { g.StartBatchTileUpdate(); batch = true; }
                                var indices = t.Filter(mask, closed, conditions);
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
            Revision++;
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
            print = null;
            conditions = null;
            byKey.Clear();
            dirty.Clear();
            States = null;
            owner = null;
            Hops = null;
            Mechanisms = null;
        }
    }
}
