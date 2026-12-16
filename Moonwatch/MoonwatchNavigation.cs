using System;
using System.Collections;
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
        internal const int StateTileCount = 689;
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

            // landingCell 按原栅格行宽编号，最后一块的补齐区域不能参与解码。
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
                    case "dome_ring": GridWidth = 128; GridHeight = 128; break;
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
                if (Size != (Id == "main" ? 30000 : 15000) ||
                    (GridWidth + 119) / 120 != Width || (GridHeight + 119) / 120 != Height)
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
        // 5.6 的四份引用 Dev 与正式成套放行；两支保持同值，下次换包时先在 Dev 支验证再同步正式支。
#if BOSSRUSH_DEV
        private static readonly string ReviewedStates = "da1ad1c1ddd7a6774192a5aa73ff3be01cf7b985f37b86a97a190dc2442faab5";
        private static readonly string ReviewedMechanisms = "e4507f3196a1358806672843cdeb18d19274aeb6d20669dcbe41ac3ad7a31423";
        private static readonly string ReviewedNavigation = "4f7938215c2c0ea14991ae7b04cb9d902408bc2ae06d900e428458e0a4f97dde";
        private static readonly string ReviewedPrint = "c8170c91704e46615ce7edecb26013ca8fad23f22dd86158debcb145c667557c";
#else
        private static readonly string ReviewedStates = "da1ad1c1ddd7a6774192a5aa73ff3be01cf7b985f37b86a97a190dc2442faab5";
        private static readonly string ReviewedMechanisms = "e4507f3196a1358806672843cdeb18d19274aeb6d20669dcbe41ac3ad7a31423";
        private static readonly string ReviewedNavigation = "4f7938215c2c0ea14991ae7b04cb9d902408bc2ae06d900e428458e0a4f97dde";
        private static readonly string ReviewedPrint = "c8170c91704e46615ce7edecb26013ca8fad23f22dd86158debcb145c667557c";
#endif
        private BitArray print;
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
            bool hasPrint;
            director.GetReferenceValue(new PropertyName("print"), out hasPrint);
            if (found != hasPrint || found != (world.Find("States") != null))
                throw new FormatException("状态树与导航引用版本不符");
            if (found)
            {
                if (ReviewedStates == null || ReviewedMechanisms == null || ReviewedNavigation == null || ReviewedPrint == null)
                    throw new InvalidOperationException("当前构建未开放现场状态包");
                print = MoonwatchFieldRules.PackPrint(ReadBytes(director, "print", ReviewedPrint));
                States = new MoonwatchStateTable(Read(director, "states", ReviewedStates));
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
                if (triangles != 267601 || blocks != StateTileCount || layers.Count != 20 ||
                    Hops.Count != 85 || conditions.Open.Length != 100)
                    throw new InvalidOperationException("现场导航表不完整");
                conditions.Verify();
                var graphs = new HashSet<string>();
                foreach (var l in layers)
                    if (!MoonwatchRaidScene.OpenLayer(l.Id) || !graphs.Add(l.Id) || l.Tiles.Count == 0)
                        throw new FormatException("未开放、重复或空图 " + l.Id);
                var sources = new HashSet<string>();
                foreach (var hop in Hops)
                {
                    string id = hop.GetString("source", "");
                    if (id.Length == 0 || !sources.Add(id) || !graphs.Contains(hop.GetString("layer", "")))
                        throw new FormatException("无效导航起点 " + id);
                    LandingCell(hop);
                }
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

        // 缺作者底图时只画当前层可走面。车顶和环道保留原格精度，避免半米取样吞掉窄道。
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
            width = layer.GridWidth > 0 ? layer.Pitch * layer.GridWidth : layer.Width * tileSize;
            float height = layer.GridHeight > 0 ? layer.Pitch * layer.GridHeight : layer.Height * tileSize;
            float density = graph == "truck_roof" || graph == "dome_ring" ? 1f / layer.Pitch : 2f;
            center = layer.Origin + new Vector3(width*.5f,0,height*.5f);
            int sx = Mathf.CeilToInt(width*density), sy = Mathf.CeilToInt(height*density);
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
                    var a = ((Vector3)tile.Points[indices[i]] + shift)*density;
                    var b = ((Vector3)tile.Points[indices[i+1]] + shift)*density;
                    var c = ((Vector3)tile.Points[indices[i+2]] + shift)*density;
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
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var plan = Sprite.Create(tex,new Rect(0,0,sx,sy),new Vector2(.5f,.5f),sx/width,0,SpriteMeshType.FullRect);
            plan.name = tex.name;
            return plan;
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
                // 与导出顶点同用毫米，避免共边格心因浮点舍入被两侧同时判到面外。
                var point = (Int3)local;
                foreach (var tile in layer.Tiles)
                {
                    if (tile.X != x || tile.Z != z || (conditions == null && (tile.Conditions & 2) == 0)) continue;
                    for (int i = 0; i < tile.Bits.Length; i++)
                    {
                        if (conditions != null ? !conditions.Flooded[tile.Bits[i]] : (tile.Bits[i] & 2) == 0) continue;
                        Int3 a = tile.Points[tile.Indices[3*i]];
                        Int3 b = tile.Points[tile.Indices[3*i+1]];
                        Int3 c = tile.Points[tile.Indices[3*i+2]];
                        long area = SideMm(a, b, c);
                        if (area == 0) continue;
                        long u = SideMm(b, c, point), v = SideMm(c, a, point), w = area - u - v;
                        if (area > 0 ? u < 0 || v < 0 || w < 0 : u > 0 || v > 0 || w > 0) continue;
                        long height = a.y * u + b.y * v + c.y * w;
                        if (Math.Abs(point.y * area - height) < 1000 * Math.Abs(area)) return true;
                    }
                }
            }
            return false;
        }

        // 洪峰找岸：从脚下的急流面出发，只穿过急流面，按路程找最近一块此刻在图上又不算急流的面。
        // 路线只走导航面，不下河槽。accept 拒掉的岸（实体墙挡路、终点仍算急流）附近 2.5 m 不再选，最多试三处。
        private sealed class Links
        {
            internal int[] Next;
            internal readonly List<int> Rim = new List<int>();
        }

        private struct Edge : IEquatable<Edge>
        {
            private readonly Int3 a, b;
            internal Edge(Int3 p, Int3 q)
            {
                bool swap = p.x != q.x ? p.x > q.x : p.z != q.z ? p.z > q.z : p.y > q.y;
                a = swap ? q : p;
                b = swap ? p : q;
            }
            public bool Equals(Edge o) { return a == o.a && b == o.b; }
            public override bool Equals(object o) { return o is Edge && Equals((Edge)o); }
            public override int GetHashCode() { return a.GetHashCode() * 31 + b.GetHashCode(); }
        }

        private readonly Dictionary<Tile, Links> links = new Dictionary<Tile, Links>();
        private readonly Dictionary<long, Tile> tileAt = new Dictionary<long, Tile>();
        private readonly Dictionary<long, float> shoreCost = new Dictionary<long, float>();
        private readonly Dictionary<long, long> shoreFrom = new Dictionary<long, long>();
        private readonly Dictionary<long, Vector3> shoreGate = new Dictionary<long, Vector3>();
        private readonly HashSet<long> shoreDone = new HashSet<long>();
        private readonly List<KeyValuePair<float, long>> shoreHeap = new List<KeyValuePair<float, long>>();
        private readonly List<Vector3> shoreRejected = new List<Vector3>(3);

        internal bool TryShorePath(string graph, Vector3 at, List<Vector3> path, Func<Vector3, List<Vector3>, bool> accept)
        {
            path.Clear();
            int li = layers.Count - 1;
            while (li >= 0 && layers[li].Id != graph) li--;
            if (conditions == null || li < 0) return false;
            var layer = layers[li];
            float tileSize = layer.Size * .001f;
            var local = at - layer.Origin;
            int x = Mathf.FloorToInt(local.x / tileSize), z = Mathf.FloorToInt(local.z / tileSize);
            var start = TileOf(li, x, z);
            if (start == null) return false;
            var point = (Int3)(local - new Vector3(x, 0, z) * tileSize);
            int first = -1;
            long nearest = long.MaxValue;
            for (int i = 0; i < start.Bits.Length; i++)
            {
                if (!conditions.Flooded[start.Bits[i]]) continue;
                Int3 a = start.Points[start.Indices[3*i]], b = start.Points[start.Indices[3*i+1]], c = start.Points[start.Indices[3*i+2]];
                long area = SideMm(a, b, c);
                if (area == 0) continue;
                long u = SideMm(b, c, point), v = SideMm(c, a, point), w = area - u - v;
                if (area > 0 ? u < 0 || v < 0 || w < 0 : u > 0 || v > 0 || w > 0) continue;
                long gap = Math.Abs(point.y * area - (a.y * u + b.y * v + c.y * w)) / Math.Abs(area);
                if (gap < 1000 && gap < nearest) { nearest = gap; first = i; }
            }
            if (first < 0) return false;
            shoreCost.Clear(); shoreFrom.Clear(); shoreGate.Clear(); shoreDone.Clear(); shoreHeap.Clear(); shoreRejected.Clear();
            long origin = Node(start, first);
            shoreCost[origin] = 0;
            shoreGate[origin] = at;
            shoreFrom[origin] = -1;
            HeapPush(0, origin);
            while (shoreHeap.Count > 0 && shoreDone.Count < 6000)
            {
                var top = HeapPop();
                long id = top.Value;
                if (top.Key > 45) break;
                if (!shoreDone.Add(id)) continue;
                var t = TileOf(li, (int)(id >> 16) / 1024, (int)(id >> 16) % 1024);
                int tri = (int)(id & 0xffff), bits = t.Bits[tri];
                if (conditions.Open[bits] && !conditions.Flooded[bits])
                {
                    var center = World(layer, t, (Vector3)(t.Points[t.Indices[3*tri]] + t.Points[t.Indices[3*tri+1]] + t.Points[t.Indices[3*tri+2]]) / 3f);
                    bool near = false;
                    foreach (var r in shoreRejected) near |= new Vector2(r.x - center.x, r.z - center.z).sqrMagnitude < 6.25f;
                    if (near) continue;
                    path.Add(center);
                    for (long n = id; shoreFrom[n] >= 0; n = shoreFrom[n]) path.Add(shoreGate[n]);
                    path.Reverse();
                    if (accept(at, path)) return true;
                    path.Clear();
                    shoreRejected.Add(center);
                    if (shoreRejected.Count == 3) return false;
                    continue;
                }
                var l = LinksOf(t, layer.Size);
                for (int s = 0; s < 3; s++)
                {
                    int e = 3 * tri + s;
                    Int3 a = t.Points[t.Indices[e]], b = t.Points[t.Indices[3 * tri + (s + 1) % 3]];
                    if (l.Next[e] >= 0) { Reach(id, t, l.Next[e] / 3, World(layer, t, (Vector3)(a + b) * .5f)); continue; }
                    int side = OnRim(a, b, layer.Size);
                    if (side < 0) continue;
                    var other = TileOf(li, t.X + (side == 0 ? -1 : side == 1 ? 1 : 0), t.Z + (side == 2 ? -1 : side == 3 ? 1 : 0));
                    if (other == null) continue;
                    foreach (int f in LinksOf(other, layer.Size).Rim)
                    {
                        Int3 c = other.Points[other.Indices[f]], d = other.Points[other.Indices[f - f % 3 + (f % 3 + 1) % 3]];
                        if (OnRim(c, d, layer.Size) != (side ^ 1)) continue;
                        bool alongZ = side < 2;
                        int lo = Math.Max(Math.Min(alongZ ? a.z : a.x, alongZ ? b.z : b.x), Math.Min(alongZ ? c.z : c.x, alongZ ? d.z : d.x));
                        int hi = Math.Min(Math.Max(alongZ ? a.z : a.x, alongZ ? b.z : b.x), Math.Max(alongZ ? c.z : c.x, alongZ ? d.z : d.x));
                        if (hi - lo < 20) continue;
                        int mid = (lo + hi) / 2;
                        float ya = RimHeight(a, b, mid, alongZ), yc = RimHeight(c, d, mid, alongZ);
                        if (Math.Abs(ya - yc) > 600) continue;
                        var gate = alongZ ? new Vector3(side == 0 ? 0 : layer.Size, ya, mid) : new Vector3(mid, ya, side == 2 ? 0 : layer.Size);
                        Reach(id, other, f / 3, World(layer, t, gate * .001f));
                    }
                }
            }
            return false;
        }

        private void Reach(long from, Tile tile, int tri, Vector3 gate)
        {
            if (!conditions.Open[tile.Bits[tri]] && !conditions.Flooded[tile.Bits[tri]]) return;
            long id = Node(tile, tri);
            float cost = shoreCost[from] + Vector3.Distance(shoreGate[from], gate);
            float known;
            if (shoreDone.Contains(id) || shoreCost.TryGetValue(id, out known) && known <= cost) return;
            shoreCost[id] = cost;
            shoreFrom[id] = from;
            shoreGate[id] = gate;
            HeapPush(cost, id);
        }

        private static long Node(Tile t, int tri) { return ((long)(t.X * 1024 + t.Z) << 16) | (long)tri; }

        private static Vector3 World(Layer layer, Tile t, Vector3 local)
        {
            return layer.Origin + new Vector3(t.X, 0, t.Z) * (layer.Size * .001f) + local;
        }

        private static int OnRim(Int3 a, Int3 b, int size)
        {
            if (Math.Abs(a.x) <= 2 && Math.Abs(b.x) <= 2) return 0;
            if (Math.Abs(a.x - size) <= 2 && Math.Abs(b.x - size) <= 2) return 1;
            if (Math.Abs(a.z) <= 2 && Math.Abs(b.z) <= 2) return 2;
            if (Math.Abs(a.z - size) <= 2 && Math.Abs(b.z - size) <= 2) return 3;
            return -1;
        }

        private static float RimHeight(Int3 a, Int3 b, int at, bool alongZ)
        {
            int p = alongZ ? a.z : a.x, q = alongZ ? b.z : b.x;
            return p == q ? (a.y + b.y) * .5f : a.y + (b.y - a.y) * (float)(at - p) / (q - p);
        }

        private Tile TileOf(int layer, int x, int z)
        {
            if (tileAt.Count == 0)
                for (int i = 0; i < layers.Count; i++)
                    foreach (var t in layers[i].Tiles) tileAt[((long)i << 20) | (long)(t.X * 1024 + t.Z)] = t;
            Tile tile;
            return tileAt.TryGetValue(((long)layer << 20) | (long)(x * 1024 + z), out tile) ? tile : null;
        }

        // 块内同一条边的两侧互为邻面；落在块边上的边单记，过块时按沿边坐标找对面重叠的边。
        private Links LinksOf(Tile t, int size)
        {
            Links l;
            if (links.TryGetValue(t, out l)) return l;
            l = new Links { Next = new int[t.Indices.Length] };
            var open = new Dictionary<Edge, int>();
            for (int e = 0; e < t.Indices.Length; e++)
            {
                l.Next[e] = -1;
                Int3 a = t.Points[t.Indices[e]], b = t.Points[t.Indices[e - e % 3 + (e % 3 + 1) % 3]];
                if (OnRim(a, b, size) >= 0) { l.Rim.Add(e); continue; }
                var key = new Edge(a, b);
                int other;
                if (open.TryGetValue(key, out other)) { l.Next[e] = other; l.Next[other] = e; open.Remove(key); }
                else open[key] = e;
            }
            links[t] = l;
            return l;
        }

        private void HeapPush(float cost, long id)
        {
            shoreHeap.Add(new KeyValuePair<float, long>(cost, id));
            for (int i = shoreHeap.Count - 1; i > 0;)
            {
                int up = (i - 1) / 2;
                if (shoreHeap[up].Key <= shoreHeap[i].Key) break;
                var swap = shoreHeap[up]; shoreHeap[up] = shoreHeap[i]; shoreHeap[i] = swap;
                i = up;
            }
        }

        private KeyValuePair<float, long> HeapPop()
        {
            var top = shoreHeap[0];
            int last = shoreHeap.Count - 1;
            shoreHeap[0] = shoreHeap[last];
            shoreHeap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int left = 2 * i + 1, min = i;
                if (left < shoreHeap.Count && shoreHeap[left].Key < shoreHeap[min].Key) min = left;
                if (left + 1 < shoreHeap.Count && shoreHeap[left + 1].Key < shoreHeap[min].Key) min = left + 1;
                if (min == i) break;
                var swap = shoreHeap[min]; shoreHeap[min] = shoreHeap[i]; shoreHeap[i] = swap;
                i = min;
            }
            return top;
        }

        private static long SideMm(Int3 a, Int3 b, Int3 c)
        {
            return (long)(b.x - a.x) * (c.z - a.z) - (long)(b.z - a.z) * (c.x - a.x);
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
            links.Clear();
            tileAt.Clear();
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
