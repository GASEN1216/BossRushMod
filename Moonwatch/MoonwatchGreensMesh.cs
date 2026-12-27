using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using Kind = BossRush.MoonwatchGreens.Kind;

namespace BossRush
{
    /// <summary>
    /// 每种植物的低模样子，以及把一块地里的几百株拼成一张网格。
    /// 官方镜头朝向固定（偏航 −30°、俯角 55°），叶片只朝镜头那半边转，一面就够，顶点省一半。
    /// 叶片法线大多朝上，明暗跟着地面走，不会一片草东一块亮西一块黑。颜色是线性 RGB，每株按色偏在两套之间取。
    /// 顶点编码与出击包一致（tools/moonwatch_art4_model.py）：颜色存平方根，法线 w 是遮蔽（根部暗、梢头敞亮，风里也只有梢头在动），
    /// uv 里是「枝叶」类别与单株随机数，材质要把 _Packed 设成 1。
    /// </summary>
    internal sealed class MoonwatchGreensMesh
    {
        private const int Shapes = 3;
        /// <summary>镜头在人的东南偏南上方：水平朝向 (0.5, −0.866)。</summary>
        private const float CameraYaw = 150f;
        private static readonly Vector3 ToCamera = new Vector3(0f, .82f, .57f);

        private sealed class Shape
        {
            internal readonly List<Vector3> At = new List<Vector3>(), Normal = new List<Vector3>();
            internal readonly List<Vector3> Young = new List<Vector3>(), Dry = new List<Vector3>();
            internal readonly List<ushort> Index = new List<ushort>();
            internal sbyte[] Open;

            internal int Point(Vector3 at, Vector3 normal, Vector3 young, Vector3 dry)
            {
                At.Add(at);
                Normal.Add(normal.normalized);
                Young.Add(young);
                Dry.Add(dry);
                return At.Count - 1;
            }

            /// <summary>三角形正面朝 face 那边；绕反了就翻过来（背面在着色器里会翻法线、整片发黑）。</summary>
            internal void Face(int a, int b, int c, Vector3 face)
            {
                bool flip = Vector3.Dot(Vector3.Cross(At[b] - At[a], At[c] - At[a]), face) < 0f;
                Index.Add((ushort)a);
                Index.Add((ushort)(flip ? c : b));
                Index.Add((ushort)(flip ? b : c));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            internal Vector3 At;
            internal sbyte Nx, Ny, Nz, Open;
            internal Color32 Color;
            internal ushort U, V;
        }

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2)
        };
        /// <summary>根部遮蔽：贴地那一截几乎晒不到天光。</summary>
        private const float RootOpen = .38f;
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds;

        private static Shape[][] library;
        private const int MaxPoints = 65000;
        private readonly Point[] buffer = new Point[MaxPoints];
        private readonly ushort[] index = new ushort[MaxPoints * 3];
        private int points, corners;
        private Vector3 low, high;

        internal MoonwatchGreensMesh()
        {
            if (library == null) library = Draw();
        }

        internal void Clear()
        {
            points = corners = 0;
            low = Vector3.one * float.MaxValue;
            high = -low;
        }

        internal void Add(Kind kind, int serial, Vector3 position, float turn, float scale, float tint)
        {
            var shapes = library[(int)kind];
            var shape = shapes[(serial * 7 + (int)(turn * 97f)) % shapes.Length];
            if (points + shape.At.Count > MaxPoints || corners + shape.Index.Count > index.Length) return;
            // 四面都长叶的随便转；其余只在朝镜头的 ±60° 里转。
            bool round = kind == Kind.Tea || kind == Kind.Cabbage || kind == Kind.Fern || kind == Kind.Shrub || kind == Kind.Pebble;
            float yaw = round ? turn * 360f : CameraYaw + (turn - .5f) * 120f;
            float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
            int first = points;
            // uv = 4 ×（类别、随机数）+ 1 + 棱边；草叶没有棱边，都取正中。
            ushort u = Mathf.FloatToHalf((kind == Kind.Pebble ? MoonwatchSurface.Rock : MoonwatchSurface.Leaves) * 4f + 1.5f), v = Mathf.FloatToHalf((serial * 11 + (int)(turn * 31f) & 31) * 4f + 1.5f);
            for (int i = 0; i < shape.At.Count; i++)
            {
                Vector3 p = shape.At[i], n = shape.Normal[i], c = Vector3.LerpUnclamped(shape.Young[i], shape.Dry[i], tint);
                var at = new Vector3(position.x + (p.x * cos + p.z * sin) * scale, position.y + p.y * scale, position.z + (p.z * cos - p.x * sin) * scale);
                low = Vector3.Min(low, at);
                high = Vector3.Max(high, at);
                buffer[points++] = new Point
                {
                    At = at, Nx = Signed(n.x * cos + n.z * sin), Ny = Signed(n.y), Nz = Signed(n.z * cos - n.x * sin), Open = shape.Open[i],
                    Color = new Color32(Tone(c.x), Tone(c.y), Tone(c.z), 255), U = u, V = v
                };
            }
            for (int i = 0; i < shape.Index.Count; i++) index[corners++] = (ushort)(first + shape.Index[i]);
        }

        private static byte Tone(float v) { return (byte)Mathf.Clamp(Mathf.Sqrt(Mathf.Max(v, 0f)) * 255f + .5f, 0f, 255f); }
        private static sbyte Signed(float v) { return (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f); }

        internal void Write(Mesh mesh)
        {
            mesh.Clear();
            if (points == 0) return;
            mesh.SetVertexBufferParams(points, Layout);
            mesh.SetVertexBufferData(buffer, 0, 0, points, 0, Quiet);
            mesh.SetIndexBufferParams(corners, IndexFormat.UInt16);
            mesh.SetIndexBufferData(index, 0, 0, corners, Quiet);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, corners), Quiet);
            mesh.bounds = new Bounds((low + high) * .5f, high - low);
        }

        private static Vector3 C(float r, float g, float b) { return new Vector3(r, g, b); }

        // 一片从地面往外弯的叶子：根宽、中段折一下、尖收成一点。
        private static void Blade(Shape s, Vector3 foot, float lean, float side, float height, float width, Vector3 rootA, Vector3 rootB, Vector3 tipA, Vector3 tipB)
        {
            Vector3 out1 = new Vector3(Mathf.Sin(side), 0f, Mathf.Cos(side));
            Vector3 mid = foot + Vector3.up * height * .58f + out1 * lean * .38f, tip = foot + Vector3.up * height + out1 * lean;
            Vector3 wide = Vector3.right * width * .5f;
            Vector3 up = new Vector3(0f, 1f, .15f) + out1 * .25f;
            int a = s.Point(foot - wide, up, rootA, rootB), b = s.Point(foot + wide, up, rootA, rootB);
            Vector3 mA = Vector3.Lerp(rootA, tipA, .55f), mB = Vector3.Lerp(rootB, tipB, .55f);
            int c = s.Point(mid - wide * .8f, up, mA, mB), d = s.Point(mid + wide * .8f, up, mA, mB);
            int e = s.Point(tip, up, tipA, tipB);
            s.Face(a, b, c, ToCamera);
            s.Face(b, d, c, ToCamera);
            s.Face(c, d, e, ToCamera);
        }

        private static void Card(Shape s, Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Vector3 a, Vector3 b, Vector3 face)
        {
            int p = s.Point(center - right - up, normal, a * .82f, b * .82f), q = s.Point(center + right - up, normal, a * .82f, b * .82f);
            int r = s.Point(center - right + up, normal, a, b), t = s.Point(center + right + up, normal, a, b);
            s.Face(p, q, r, face);
            s.Face(q, t, r, face);
        }

        private static Shape[][] Draw()
        {
            var all = new Shape[Enum.GetValues(typeof(Kind)).Length][];
            for (int k = 0; k < all.Length; k++)
            {
                all[k] = new Shape[Shapes];
                for (int v = 0; v < Shapes; v++)
                {
                    var s = all[k][v] = new Shape();
                    Draw(s, (Kind)k, new System.Random(k * 101 + v * 17 + 5));
                    float top = .05f;
                    foreach (var p in s.At) top = Mathf.Max(top, p.y);
                    s.Open = new sbyte[s.At.Count];
                    for (int i = 0; i < s.Open.Length; i++) s.Open[i] = Signed(Mathf.Lerp(RootOpen, 1f, Mathf.Sqrt(Mathf.Clamp01(s.At[i].y / top))));
                }
            }
            return all;
        }

        private static float R(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

        private static void Tuft(Shape s, System.Random r, int blades, float spread, float low, float high, float lean, float width,
            Vector3 rootA, Vector3 rootB, Vector3 tipA, Vector3 tipB)
        {
            for (int i = 0; i < blades; i++)
            {
                float side = R(r, -Mathf.PI, Mathf.PI), far = spread * Mathf.Sqrt(R(r, 0f, 1f));
                var foot = new Vector3(Mathf.Sin(side) * far, -.03f, Mathf.Cos(side) * far);
                Blade(s, foot, R(r, .4f, 1f) * lean, side, R(r, low, high), width * R(r, .8f, 1.2f), rootA, rootB, tipA, tipB);
            }
        }

        private static void Draw(Shape s, Kind kind, System.Random r)
        {
            switch (kind)
            {
                case Kind.Grass:
                    Tuft(s, r, 6, .20f, .24f, .44f, .22f, .085f, C(.095f, .095f, .035f), C(.16f, .12f, .05f), C(.25f, .27f, .085f), C(.42f, .34f, .14f));
                    break;
                case Kind.TallGrass:
                    Tuft(s, r, 8, .24f, .50f, .86f, .40f, .085f, C(.10f, .10f, .035f), C(.17f, .125f, .05f), C(.27f, .27f, .09f), C(.50f, .39f, .17f));
                    break;
                case Kind.Stubble:
                    Tuft(s, r, 5, .09f, .10f, .19f, .04f, .035f, C(.34f, .24f, .10f), C(.40f, .27f, .11f), C(.62f, .47f, .21f), C(.70f, .52f, .24f));
                    break;
                case Kind.Garlic:
                    Tuft(s, r, 5, .035f, .24f, .40f, .12f, .038f, C(.36f, .38f, .25f), C(.30f, .33f, .18f), C(.15f, .28f, .10f), C(.24f, .32f, .10f));
                    break;
                case Kind.Corn: Corn(s, r); break;
                case Kind.Rape: Rape(s, r); break;
                case Kind.Reed: Reed(s, r); break;
                case Kind.Tea: Tea(s, r); break;
                case Kind.Cabbage: Cabbage(s, r); break;
                case Kind.Fern: Fern(s, r); break;
                case Kind.Flower: Flower(s, r); break;
                case Kind.Shrub: Shrub(s, r); break;
                case Kind.Pebble: Pebbles(s, r); break;
            }
        }

        private static void Stem(Shape s, Vector3 foot, Vector3 top, float width, Vector3 a, Vector3 b)
        {
            Vector3 wide = Vector3.right * width * .5f, n = new Vector3(0f, .8f, .6f);
            int p = s.Point(foot - wide, n, a * .7f, b * .7f), q = s.Point(foot + wide, n, a * .7f, b * .7f);
            int t = s.Point(top - wide * .6f, n, a, b), u = s.Point(top + wide * .6f, n, a, b);
            s.Face(p, q, t, ToCamera);
            s.Face(q, u, t, ToCamera);
        }

        private static void Corn(Shape s, System.Random r)
        {
            float height = R(r, 1.32f, 1.55f);
            Vector3 stalkA = C(.24f, .27f, .09f), stalkB = C(.42f, .34f, .13f), leafA = C(.15f, .24f, .06f), leafB = C(.40f, .33f, .12f);
            Stem(s, new Vector3(0f, -.05f, 0f), new Vector3(R(r, -.05f, .05f), height, 0f), .055f, stalkA, stalkB);
            for (int i = 0; i < 6; i++)
            {
                float side = (i % 2 == 0 ? 1f : -1f) * R(r, .9f, 1.9f), y = height * (.28f + i * .115f), reach = R(r, .34f, .52f);
                Vector3 dir = new Vector3(Mathf.Sin(side), 0f, Mathf.Cos(side)), across = Vector3.Cross(Vector3.up, dir) * .045f;
                Vector3 foot = new Vector3(0f, y, 0f), knee = foot + dir * reach * .5f + Vector3.up * .16f, tip = foot + dir * reach + Vector3.down * R(r, .02f, .18f);
                Vector3 n = Vector3.up + dir * .3f;
                int a = s.Point(foot, n, leafA * .8f, leafB * .8f), b = s.Point(knee - across, n, leafA, leafB), c = s.Point(knee + across, n, leafA, leafB), d = s.Point(tip, n, leafA * 1.25f, leafB * 1.15f);
                s.Face(a, b, c, ToCamera);
                s.Face(b, d, c, ToCamera);
            }
            // 顶上的穗和腰间一个包着苞叶的棒子。
            for (int i = -1; i <= 1; i++)
                Stem(s, new Vector3(0f, height - .04f, 0f), new Vector3(i * .09f, height + .2f, 0f), .028f, C(.50f, .36f, .14f), C(.58f, .42f, .18f));
            Card(s, new Vector3(.055f, height * .52f, .03f), Vector3.right * .042f, new Vector3(.02f, .12f, 0f), new Vector3(.3f, .7f, .6f), C(.52f, .47f, .17f), C(.66f, .50f, .20f), ToCamera);
        }

        private static void Rape(Shape s, System.Random r)
        {
            Tuft(s, r, 4, .10f, .30f, .46f, .16f, .075f, C(.09f, .14f, .04f), C(.12f, .15f, .045f), C(.19f, .28f, .08f), C(.25f, .30f, .08f));
            for (int i = 0; i < 5; i++)
            {
                float side = R(r, -Mathf.PI, Mathf.PI), far = R(r, .04f, .21f), y = R(r, .72f, .98f);
                var top = new Vector3(Mathf.Sin(side) * far, y, Mathf.Cos(side) * far);
                Stem(s, new Vector3(top.x * .3f, 0f, top.z * .3f), top, .022f, C(.18f, .24f, .07f), C(.24f, .27f, .08f));
                Card(s, top, new Vector3(.062f, 0f, .015f), new Vector3(0f, .045f, -.05f), new Vector3(0f, 1f, .3f), C(.86f, .62f, .035f), C(.78f, .50f, .03f), ToCamera);
            }
        }

        private static void Reed(Shape s, System.Random r)
        {
            Tuft(s, r, 6, .22f, .85f, 1.30f, .30f, .06f, C(.12f, .13f, .05f), C(.22f, .17f, .07f), C(.29f, .30f, .11f), C(.50f, .40f, .18f));
            for (int i = 0; i < 3; i++)
            {
                float side = R(r, -Mathf.PI, Mathf.PI), y = R(r, 1.25f, 1.58f);
                var foot = new Vector3(R(r, -.14f, .14f), 0f, R(r, -.14f, .14f));
                var top = foot + new Vector3(Mathf.Sin(side) * .14f, y, Mathf.Cos(side) * .14f);
                Stem(s, foot, top, .022f, C(.36f, .30f, .13f), C(.44f, .34f, .16f));
                // 芦花：斜着垂下来的一小把
                Card(s, top + new Vector3(.03f, .06f, 0f), new Vector3(.04f, -.012f, 0f), new Vector3(.035f, .13f, 0f), new Vector3(0f, .9f, .4f), C(.52f, .42f, .30f), C(.64f, .53f, .39f), ToCamera);
            }
        }

        private static void Tea(Shape s, System.Random r)
        {
            // 一段修剪过的茶蓬：顶上修平、两肩圆下来，顺着垄（局部 x）前后叠着接成一条，中间不断开；几片嫩叶冒出顶面。
            const int cuts = 6, rim = 7;
            float[] wide = { -.40f, -.49f, -.35f, 0f, .35f, .49f, .40f }, high = { .02f, .38f, .63f, .68f, .63f, .38f, .02f };
            float[] along = { -.60f, -.46f, -.16f, .16f, .46f, .60f }, full = { .62f, .94f, 1f, 1f, .94f, .62f };
            Vector3 deepA = C(.045f, .075f, .028f), deepB = C(.06f, .075f, .03f), topA = C(.15f, .235f, .060f), topB = C(.21f, .26f, .072f);
            var ring = new int[cuts, rim];
            for (int c = 0; c < cuts; c++)
                for (int i = 0; i < rim; i++)
                {
                    float bump = R(r, .93f, 1.06f), lit = Mathf.Clamp01(high[i] / .68f);
                    var at = new Vector3(along[c] + R(r, -.03f, .03f), high[i] * Mathf.Lerp(1f, full[c], .55f) * (i == 0 || i == rim - 1 ? 1f : bump), wide[i] * full[c] * bump);
                    var normal = new Vector3((c - 2.5f) * (c == 0 || c == cuts - 1 ? .5f : .06f), .25f + lit * lit * 1.5f, wide[i] * 2.4f);
                    ring[c, i] = s.Point(at, normal, Vector3.Lerp(deepA, topA, lit * lit) * bump, Vector3.Lerp(deepB, topB, lit * lit) * bump);
                }
            for (int c = 0; c + 1 < cuts; c++)
                for (int i = 0; i + 1 < rim; i++)
                {
                    Vector3 face = s.Normal[ring[c, i]] + s.Normal[ring[c, i + 1]] + s.Normal[ring[c + 1, i]];
                    s.Face(ring[c, i], ring[c, i + 1], ring[c + 1, i], face);
                    s.Face(ring[c, i + 1], ring[c + 1, i + 1], ring[c + 1, i], face);
                }
            for (int side = 0; side < cuts; side += cuts - 1)
                for (int i = 1; i + 1 < rim; i++)
                    s.Face(ring[side, 0], ring[side, i], ring[side, i + 1], new Vector3(side == 0 ? -1f : 1f, .1f, 0f));
            for (int i = 0; i < 9; i++)
            {
                float turn = R(r, 0f, Mathf.PI * 2f), z = R(r, -.32f, .32f), reach = R(r, .10f, .17f);
                Vector3 dir = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)), across = Vector3.Cross(Vector3.up, dir) * .035f;
                Vector3 foot = new Vector3(R(r, -.5f, .5f), .63f - Mathf.Abs(z) * .12f, z), tip = foot + dir * reach + Vector3.up * R(r, .07f, .13f), n = Vector3.up + dir * .4f;
                int a = s.Point(foot - across, n, topA, topB), b = s.Point(foot + across, n, topA, topB), d = s.Point(tip, n, topA * 1.35f, topB * 1.3f);
                s.Face(a, b, d, Vector3.up);
            }
        }

        private static void Leaf(Shape s, float side, float reach, float rise, float drop, float width, float from, Vector3 a, Vector3 b)
        {
            Vector3 dir = new Vector3(Mathf.Sin(side), 0f, Mathf.Cos(side)), across = Vector3.Cross(Vector3.up, dir) * width * .5f;
            Vector3 n = Vector3.up + dir * .35f, face = Vector3.up + dir * .2f;
            Vector3 foot = dir * from + Vector3.up * .02f, knee = dir * (from + reach * .55f) + Vector3.up * rise, tip = dir * (from + reach) + Vector3.up * (rise - drop);
            int p = s.Point(foot, n, a * .6f, b * .6f), q = s.Point(knee - across, n, a, b), t = s.Point(knee + across, n, a, b), u = s.Point(tip, n, a * 1.2f, b * 1.2f);
            s.Face(p, q, t, face);
            s.Face(q, u, t, face);
        }

        private static void Cabbage(Shape s, System.Random r)
        {
            Vector3 a = C(.17f, .29f, .11f), b = C(.24f, .33f, .12f);
            for (int i = 0; i < 6; i++) Leaf(s, (i + R(r, -.2f, .2f)) / 6f * Mathf.PI * 2f, .26f, .15f, .09f, .23f, .02f, a, b);
            for (int i = 0; i < 4; i++) Leaf(s, (i + .5f) / 4f * Mathf.PI * 2f, .13f, .21f, .015f, .17f, 0f, C(.34f, .46f, .20f), C(.42f, .50f, .22f));
        }

        private static void Fern(Shape s, System.Random r)
        {
            Vector3 a = C(.085f, .15f, .045f), b = C(.17f, .19f, .06f);
            for (int i = 0; i < 8; i++)
                Leaf(s, (i + R(r, -.3f, .3f)) / 8f * Mathf.PI * 2f, R(r, .36f, .56f), R(r, .24f, .36f), R(r, .12f, .24f), .13f, .02f, a, b);
        }

        private static void Shrub(Shape s, System.Random r)
        {
            // 三层宽叶往外撑开：底层深、顶层亮，色偏大的发枯发红。
            Vector3 a = C(.060f, .100f, .032f), b = C(.170f, .095f, .038f);
            for (int layer = 0; layer < 3; layer++)
            {
                int leaves = 8 - layer * 2;
                float reach = .50f - layer * .13f, rise = .20f + layer * .20f, bright = 1f + layer * .55f;
                for (int i = 0; i < leaves; i++)
                    Leaf(s, (i + layer * .5f + R(r, -.3f, .3f)) / leaves * Mathf.PI * 2f, reach * R(r, .8f, 1.2f), rise * R(r, .85f, 1.2f),
                        R(r, .04f, .16f), .24f - layer * .03f, .03f, a * bright, b * bright);
            }
        }

        /// <summary>地上几颗半埋的散石、土坷垃：都不高过 5 厘米，踩得过去，没有碰撞也不会硌着谁。</summary>
        private static void Pebbles(Shape s, System.Random r)
        {
            const int sides = 6;
            int stones = 3 + r.Next(3);
            for (int n = 0; n < stones; n++)
            {
                float turn = R(r, 0f, 6.28f), far = R(r, .02f, .34f), wide = R(r, .035f, .10f) * (n == 0 ? 1.25f : 1f), tall = Mathf.Min(.046f, wide * R(r, .45f, .75f)), shade = R(r, .78f, 1.18f);
                var middle = new Vector3(Mathf.Sin(turn) * far, 0f, Mathf.Cos(turn) * far);
                Vector3 a = C(.215f, .180f, .135f) * shade, b = C(.40f, .365f, .305f) * shade;
                var ring = new int[2, sides];
                for (int i = 0; i < sides; i++)
                {
                    float at = (i + R(r, -.3f, .3f)) / sides * Mathf.PI * 2f, reach = wide * R(r, .78f, 1.18f);
                    var side = new Vector3(Mathf.Sin(at), 0f, Mathf.Cos(at) * .8f);
                    ring[0, i] = s.Point(middle + side * reach + Vector3.down * .012f, side + Vector3.up * .25f, a * .8f, b * .8f);
                    ring[1, i] = s.Point(middle + side * reach * .68f + Vector3.up * tall * R(r, .7f, .95f), side * .8f + Vector3.up, a, b);
                }
                int cap = s.Point(middle + Vector3.up * tall, Vector3.up, a * 1.1f, b * 1.1f);
                for (int i = 0; i < sides; i++)
                {
                    int k = (i + 1) % sides;
                    Vector3 face = s.Normal[ring[0, i]] + s.Normal[ring[0, k]];
                    s.Face(ring[0, i], ring[0, k], ring[1, i], face);
                    s.Face(ring[0, k], ring[1, k], ring[1, i], face);
                    s.Face(ring[1, i], ring[1, k], cap, Vector3.up);
                }
            }
        }

        private static void Flower(Shape s, System.Random r)
        {
            Tuft(s, r, 4, .14f, .18f, .32f, .13f, .075f, C(.09f, .10f, .035f), C(.12f, .11f, .04f), C(.20f, .25f, .08f), C(.28f, .27f, .09f));
            for (int i = 0; i < 3; i++)
            {
                float side = R(r, -Mathf.PI, Mathf.PI), far = R(r, .03f, .15f);
                var top = new Vector3(Mathf.Sin(side) * far, R(r, .28f, .46f), Mathf.Cos(side) * far);
                Stem(s, new Vector3(top.x * .4f, 0f, top.z * .4f), top, .022f, C(.15f, .20f, .06f), C(.19f, .20f, .07f));
                Card(s, top, new Vector3(.052f, 0f, .014f), new Vector3(0f, .036f, -.042f), new Vector3(0f, 1f, .3f), C(.80f, .66f, .52f), C(.74f, .30f, .22f), ToCamera);
            }
        }
    }
}
