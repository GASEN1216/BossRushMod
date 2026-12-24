// ============================================================================
// StormLordRig.cs - 岚君的蒙皮：把六件模型和绸带变成一条连着的龙
// ============================================================================
// 凡是接在身上的东西都是蒙皮，和身子同一刻更新：不会身子先走、附件后到。
//   Trunk  四节龙身加尾巴，按离头的距离分给 26 节骨头；粗细按颈口和尾根的断面自动收，两肩各鼓一块。
//   Head   颈根那一截跟着身子弯，往前才归头；下颌单独一根骨头，绕着嘴角开合（模型本来是张着嘴的）。
//   Wing   主骨四节，膜的后缘另有四节，扇起来后缘晚到。翅根的筋肉（Limb）一头长在肩上、一头裹住翅骨。
//   Limb   一节没有骨刺的龙身，拉长、变粗细、中间弯一下：前腿和翅根都是它。
//   Silks  尾梢五条长绸、鼻翼两根须：中间厚两边薄的实心带子，根埋在身子里。
// 只算网格，不挂物体；断面一律按 z 那一处的顶点量，不看外框（头上的角伸过颈口，按外框量会接歪）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class StormLordRig
    {
        internal const int Segments = 4, WingBones = 4, HeadBones = 3, LimbBones = 2;
        internal const float TrunkLength = 22.5f, WingSpan = 16f;
        /// <summary>下颌绕着哪转（头的局部坐标），闭上要往上抬几度。</summary>
        internal static readonly Vector3 JawPivot = new Vector3(0f, -0.16f, 3.05f);
        internal const float JawClose = 21f;
        /// <summary>颈根这么长一截跟着身子弯，再往前全归头；高过 NeckTop 的是角，永远归头。</summary>
        private const float NeckLong = 2.1f, NeckTop = 1.35f;

        // ---------------- 断面 ----------------

        /// <summary>z 那一处断面的半径：半宽和轴线以下的深度取平均。轴线以上不量，那里有骨刺和往后伸的角。</summary>
        internal static float Radius(Mesh mesh, float z)
        {
            float band = 0.2f, wide = 0.1f, deep = 0.1f;
            Vector3[] v = mesh.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                if (Mathf.Abs(v[i].z - z) > band) continue;
                wide = Mathf.Max(wide, Mathf.Abs(v[i].x));
                deep = Mathf.Max(deep, -v[i].y);
            }
            return (wide + deep) * 0.5f;
        }

        private static float Bump(float s, float at, float half) { float k = (s - at) / half; return Mathf.Exp(-k * k); }

        /// <summary>离头 s 米处比那节龙身粗几成：颈口接头、尾根接尾巴，中段最粗；长翅膀和前腿的地方鼓出肩膀。</summary>
        private static float Girth(float s, float neck, float tail)
        {
            float shoulders = 0.07f * Bump(s, 5.4f, 1.9f) + 0.05f * Bump(s, 13.6f, 1.5f);
            if (s < 5.5f) return Mathf.Lerp(neck, 1.06f, Mathf.SmoothStep(0f, 1f, s / 5.5f)) + shoulders;   // 胸厚腰细
            return (s < 8f ? 1.06f : Mathf.Lerp(1.06f, tail, Mathf.SmoothStep(0f, 1f, (s - 8f) / (TrunkLength - 8f)))) + shoulders;
        }

        // ---------------- 身子 ----------------

        internal static Mesh BuildTrunk(Mesh body, Mesh tail, float neck, float end)
        {
            neck = Mathf.Clamp(neck, 0.45f, 1.1f);
            end = Mathf.Clamp(end, 0.3f, 0.95f);
            Vector3[] bv = body.vertices, bn = body.normals, tv = tail.vertices, tn = tail.normals;
            Vector2[] bu = body.uv, tu = tail.uv;
            int[] bi = body.triangles, ti = tail.triangles;
            int total = bv.Length * Segments + tv.Length;
            var v = new Vector3[total];
            var n = new Vector3[total];
            var u = new Vector2[total];
            var run2 = new Vector2[total];   // x 离头几成，y 是不是骨刺
            var w = new BoneWeight[total];
            var trunkIndex = new int[bi.Length * Segments];
            const float run = TrunkLength / Segments, lap = 0.05f;   // 节与节互相压过去一点，接口不露缝
            Bounds bb = body.bounds, tb = tail.bounds;
            float thick = Radius(body, 0f);
            for (int s = 0; s < Segments; s++)
            {
                int at = s * bv.Length;
                for (int i = 0; i < bv.Length; i++)
                {
                    float from = s * run - lap + (bb.max.z - bv[i].z) / bb.size.z * (run + 2f * lap), g = Girth(from, neck, end), tuck = Mathf.Clamp01(1f - from / 1.1f);
                    from -= 0.5f * tuck;   // 最前面一截收细，插进颈口的鳞里，不露断面
                    g *= 1f - 0.16f * tuck;
                    v[at + i] = new Vector3(bv[i].x * g, bv[i].y * g, -from);
                    n[at + i] = bn[i];
                    u[at + i] = bu[i];
                    run2[at + i] = new Vector2(HeadShare + (1f - HeadShare) * from / StormLordSpine.Length, Spike(bv[i], thick));
                    w[at + i] = Along(from);
                }
                for (int i = 0; i < bi.Length; i++) trunkIndex[s * bi.Length + i] = bi[i] + at;
            }
            int tailAt = Segments * bv.Length;
            float tailLong = StormLordSpine.Length - TrunkLength;
            for (int i = 0; i < tv.Length; i++)
            {
                // 尾巴往身子里插进去一小截，接口不露缝
                float from = TrunkLength - 0.35f + (tb.max.z - tv[i].z) / tb.size.z * (tailLong + 0.35f);
                v[tailAt + i] = new Vector3(tv[i].x, tv[i].y, -from);
                n[tailAt + i] = tn[i];
                u[tailAt + i] = tu[i];
                run2[tailAt + i] = new Vector2(HeadShare + (1f - HeadShare) * from / StormLordSpine.Length, Spike(tv[i], thick * Mathf.Lerp(end, 0.15f, (tb.max.z - tv[i].z) / tb.size.z)));
                w[tailAt + i] = Along(from);
            }
            var tailIndex = new int[ti.Length];
            for (int i = 0; i < ti.Length; i++) tailIndex[i] = ti[i] + tailAt;

            Mesh mesh = NewMesh("BossRush_StormLordTrunk", total);
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = u;
            mesh.uv2 = run2;
            mesh.boneWeights = w;
            var bind = new Matrix4x4[StormLordSpine.Nodes];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(new Vector3(0f, 0f, i * StormLordSpine.Spacing));
            mesh.bindposes = bind;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunkIndex, 0);
            mesh.SetTriangles(tailIndex, 1);
            Sheathe(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>整条龙从嘴尖到尾尖算 1，头占这么多。</summary>
        private const float HeadShare = 0.12f;

        /// <summary>背上高出断面的那些是骨刺。</summary>
        private static float Spike(Vector3 p, float radius) { return Mathf.SmoothStep(0f, 1f, (p.y - radius * 1.08f) / (radius * 0.5f)); }

        /// <summary>多加一个把所有三角都再画一遍的子网格，留给罩在外头的那层光；不另做一份蒙皮。</summary>
        private static void Sheathe(Mesh mesh)
        {
            int count = mesh.subMeshCount;
            int[] all = mesh.triangles;
            mesh.subMeshCount = count + 1;
            mesh.SetTriangles(all, count);
        }

        private static BoneWeight Along(float from)
        {
            float f = Mathf.Clamp(from / StormLordSpine.Spacing, 0f, StormLordSpine.Nodes - 1.001f);
            int i = (int)f;
            return Two(i, i + 1, f - i);
        }

        private static BoneWeight Two(int a, int b, float k)
        {
            if (k > 0.5f) return new BoneWeight { boneIndex0 = b, boneIndex1 = a, weight0 = k, weight1 = 1f - k };
            return new BoneWeight { boneIndex0 = a, boneIndex1 = b, weight0 = 1f - k, weight1 = k };
        }

        // ---------------- 头 ----------------

        /// <summary>骨头 0 头、1 颈根（跟身子）、2 下颌。</summary>
        internal static Mesh BuildHead(Mesh source)
        {
            Mesh mesh = Object.Instantiate(source);
            mesh.name = "BossRush_StormLordHead";
            Vector3[] v = mesh.vertices;
            var w = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float jaw = Jaw(v[i]);
                w[i] = jaw > 0f ? Two(0, 2, jaw) : Two(0, 1, Neck(v[i]));
            }
            mesh.boneWeights = w;
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(-JawPivot) };
            Bounds b = mesh.bounds;
            var run2 = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) run2[i] = new Vector2(HeadShare * (b.max.z - v[i].z) / b.size.z, 0f);
            mesh.uv2 = run2;
            Sheathe(mesh);
            return mesh;
        }

        private static float Neck(Vector3 p)
        {
            return (1f - Mathf.SmoothStep(0f, 1f, p.z / NeckLong)) * (1f - Mathf.SmoothStep(0f, 1f, (p.y - NeckTop) / 0.3f));
        }

        /// <summary>嘴里那道斜线以下是下颌：从嘴角往前下方去，上牙全在线上面、下牙全在线下面。</summary>
        private static float Jaw(Vector3 p)
        {
            float under = JawPivot.y - 0.4f * (p.z - JawPivot.z) - p.y;
            return under <= 0f ? 0f : Mathf.SmoothStep(0f, 1f, (p.z - 2.7f) / 0.75f) * Mathf.SmoothStep(0f, 1f, under / 0.1f);
        }

        // ---------------- 翅膀 ----------------

        /// <summary>骨头 0–3 是主骨，4–7 是同一段的膜后缘。</summary>
        internal static Mesh BuildWing(Mesh source, bool left)
        {
            Mesh mesh = left ? Mirror(source) : Object.Instantiate(source);
            mesh.name = left ? "BossRush_StormLordWingLeft" : "BossRush_StormLordWingRight";
            Vector3[] v = mesh.vertices;
            var w = new BoneWeight[v.Length];
            const float bone = WingSpan / WingBones;
            for (int i = 0; i < v.Length; i++)
            {
                float f = Mathf.Clamp(Mathf.Abs(v[i].x) / bone - 0.5f, 0f, WingBones - 1.001f), cloth = Mathf.SmoothStep(0f, 1f, (-0.25f - v[i].z) / 3.6f);
                int k = (int)f, next = Mathf.Min(k + 1, WingBones - 1);
                float b = f - k;
                int near = b <= 0.5f ? k : next, far = b <= 0.5f ? next : k;
                float nearWeight = Mathf.Max(1f - b, b), farWeight = Mathf.Min(1f - b, b);
                int primary = cloth <= 0.5f ? 0 : WingBones, secondary = WingBones - primary;
                float primaryWeight = Mathf.Max(1f - cloth, cloth), secondaryWeight = Mathf.Min(1f - cloth, cloth);
                // 两方向各取较大的系数，乘积就是最大权重。只需比较中间两个乘积。
                float nearSecondary = nearWeight * secondaryWeight, farPrimary = farWeight * primaryWeight;
                bool nearFirst = nearSecondary >= farPrimary;
                w[i] = new BoneWeight
                {
                    boneIndex0 = primary + near, boneIndex1 = nearFirst ? secondary + near : primary + far,
                    boneIndex2 = nearFirst ? primary + far : secondary + near, boneIndex3 = secondary + far,
                    weight0 = nearWeight * primaryWeight, weight1 = nearFirst ? nearSecondary : farPrimary,
                    weight2 = nearFirst ? farPrimary : nearSecondary, weight3 = farWeight * secondaryWeight
                };
            }
            mesh.boneWeights = w;
            var bind = new Matrix4x4[WingBones * 2];
            for (int i = 0; i < WingBones; i++) bind[i] = bind[WingBones + i] = Matrix4x4.Translate(new Vector3((left ? 1f : -1f) * i * bone, 0f, 0f));
            mesh.bindposes = bind;
            return mesh;
        }

        // ---------------- 腿和翅根 ----------------

        /// <summary>
        /// 一条顺着 +Z 长出去的腿：0 是根，long 是梢，joint 处有个弯（0–1）。thick 是从根到梢的粗细。
        /// 骨头 0 在根上，1 在弯的地方。
        /// </summary>
        internal static Mesh BuildLimb(Mesh source, string name, float length, int copies, float joint, AnimationCurve thick)
        {
            Vector3[] sv = source.vertices, sn = source.normals;
            Vector2[] su = source.uv;
            int[] si = source.triangles;
            Bounds box = source.bounds;
            int n = sv.Length;
            var v = new Vector3[n * copies];
            var nor = new Vector3[n * copies];
            var uv = new Vector2[n * copies];
            var w = new BoneWeight[n * copies];
            var index = new int[si.Length * copies];
            float half = 0.13f * length;
            for (int c = 0; c < copies; c++)
            {
                for (int i = 0; i < n; i++)
                {
                    int at = c * n + i;
                    // 鳞片尖朝梢长：源网格顺着 −Z 掠，倒过来放
                    float k = (c + (box.max.z - sv[i].z) / box.size.z) / copies, r = thick.Evaluate(k);
                    v[at] = new Vector3(-sv[i].x * r, sv[i].y * r, k * length);
                    nor[at] = new Vector3(-sn[i].x, sn[i].y, -sn[i].z);
                    uv[at] = su[i];
                    w[at] = Two(0, 1, Mathf.SmoothStep(0f, 1f, (k * length - joint * length + half) / (2f * half)));
                }
                for (int i = 0; i < si.Length; i++) index[c * si.Length + i] = si[i] + c * n;
            }
            Mesh mesh = NewMesh(name, v.Length);
            mesh.vertices = v;
            mesh.normals = nor;
            mesh.uv = uv;
            mesh.boneWeights = w;
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.Translate(new Vector3(0f, 0f, -joint * length)) };
            mesh.triangles = index;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- 绸带 ----------------

        /// <summary>几条带子拼成一张网：每条顺着自己的 −Z 长出去，一节一根骨头。round 的是圆须，其余中间厚、两边薄。</summary>
        internal static Mesh BuildSilks(StormLordSilk[] silks)
        {
            int total = 0, tris = 0, bones = 0;
            foreach (StormLordSilk s in silks) { total += Rings(s) * (Around + 1) * 2; tris += (Rings(s) - 1) * Around * 6; bones += s.Points; }
            var v = new Vector3[total];
            var n = new Vector3[total];
            var u = new Vector2[total];
            var w = new BoneWeight[total];
            var index = new int[tris];
            var bind = new Matrix4x4[bones];
            int vi = 0, ti = 0, root = 0;
            foreach (StormLordSilk s in silks)
            {
                int first = vi, rings = Rings(s);
                for (int r = 0; r < rings; r++)
                {
                    float k = r / (float)(rings - 1), f = Mathf.Min(k * (s.Points - 1), s.Points - 1.001f), wide = s.Width * Taper(k, s.Round), thick = s.Round ? wide : wide * 0.24f;
                    for (int a = 0; a <= Around; a++)
                    {
                        float angle = a * Mathf.PI * 2f / Around, x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                        v[vi] = new Vector3(x * wide, y * thick, -k * s.Length);
                        n[vi] = new Vector3(x * thick, y * wide, 0f).normalized;
                        u[vi] = new Vector2(k, s.Round ? Mathf.Lerp(0.03f, 0.21f, x * 0.5f + 0.5f) : Mathf.Lerp(0.3f, 0.98f, x * 0.5f + 0.5f));
                        w[vi] = Two(root + (int)f, root + (int)f + 1, f - (int)f);
                        vi++;
                    }
                }
                for (int r = 0; r < rings - 1; r++)
                    for (int a = 0; a < Around; a++)
                    {
                        int p = first + r * (Around + 1) + a, q = p + Around + 1;
                        index[ti++] = p; index[ti++] = q; index[ti++] = p + 1;
                        index[ti++] = p + 1; index[ti++] = q; index[ti++] = q + 1;
                    }
                for (int i = 0; i < s.Points; i++) bind[root + i] = Matrix4x4.Translate(new Vector3(0f, 0f, i * s.Step));
                root += s.Points;
            }
            System.Array.Resize(ref v, vi);
            System.Array.Resize(ref n, vi);
            System.Array.Resize(ref u, vi);
            System.Array.Resize(ref w, vi);
            Mesh mesh = NewMesh("BossRush_StormLordSilks", vi);
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = u;
            mesh.boneWeights = w;
            mesh.bindposes = bind;
            mesh.triangles = index;
            mesh.RecalculateBounds();
            return mesh;
        }

        private const int Around = 8;
        private static int Rings(StormLordSilk s) { return (s.Points - 1) * 2 + 1; }

        /// <summary>绸带根上细、三成处最宽、梢收成尖；须是一路细下去。</summary>
        private static float Taper(float k, bool round)
        {
            if (round) return Mathf.Lerp(1f, 0.22f, k);
            float open = Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 1f, k / 0.32f));
            return open * Mathf.Pow(1f - Mathf.Clamp01((k - 0.3f) / 0.7f), 0.8f) + 0.02f;
        }

        // ---------------- 杂 ----------------

        internal static Mesh Mirror(Mesh source)
        {
            Vector3[] v = source.vertices, n = source.normals;
            int[] index = source.triangles;
            for (int i = 0; i < v.Length; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
            for (int i = 0; i < index.Length; i += 3) { int t = index[i]; index[i] = index[i + 1]; index[i + 1] = t; }
            Mesh mesh = NewMesh(source.name + "_Left", v.Length);
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = source.uv;
            mesh.triangles = index;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh NewMesh(string name, int vertices)
        {
            var mesh = new Mesh { name = name };
            if (vertices > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            return mesh;
        }
    }

    /// <summary>
    /// 一条飘着的带子或一根须。根跟着身子走，后面每一节都有自己的速度：被风拖着、被身子带着甩、慢慢荡回来。
    /// 节长不变，相邻两节弯得有限，所以不会折成纸片，也不会被拽断。
    /// </summary>
    internal sealed class StormLordSilk
    {
        internal readonly int Points;
        internal readonly float Length, Width, Step;
        internal readonly bool Round;
        /// <summary>根从哪出来（所在那一节的局部坐标）、往哪张开、荡得多大。</summary>
        internal readonly Vector3 Root, Fan;
        private readonly float phase, wave, stiff;
        private readonly Vector3[] at;
        private Quaternion lean;
        private bool fresh = true;
        // 自己荡一个来回约五秒。每一节只慢慢追上前一节，不带惯性：带弹簧的话停着会自己甩，飞快了又被风拉紧，一秒荡两下
        private const float Pace = 1.25f, Lag = 0.42f, Follow = 0.8f, Turning = 5f;

        internal StormLordSilk(int points, float length, float width, bool round, Vector3 root, Vector3 fan, float phase, float wave, float stiff)
        {
            Points = points;
            Length = length;
            Width = width;
            Round = round;
            Root = root;
            Fan = fan.normalized;
            this.phase = phase;
            this.wave = wave;
            this.stiff = stiff;
            Step = length / (points - 1);
            at = new Vector3[points];
        }

        /// <summary>换了地方重新出现：不从老地方甩过来。</summary>
        internal void Reset() { fresh = true; }

        internal void Move(Vector3 root, Quaternion frame, float now, float dt)
        {
            bool anew = fresh || (at[0] - root).sqrMagnitude > 400f;
            lean = anew ? frame : Quaternion.Slerp(lean, frame, 1f - Mathf.Exp(-Turning * dt));
            Vector3 back = lean * Fan, across = lean * Vector3.right, up = lean * Vector3.up;
            if (anew)
            {
                fresh = false;
                for (int i = 0; i < Points; i++) { at[i] = root + back * (Step * i); }
                return;
            }
            int parts = Mathf.Clamp(Mathf.CeilToInt(dt / 0.017f), 1, 4);
            float h = dt / parts;
            Vector3 start = at[0];
            for (int k = 1; k <= parts; k++) Part(Vector3.Lerp(start, root, k / (float)parts), back, across, up, now - dt + h * k, h);
        }

        private void Part(Vector3 root, Vector3 back, Vector3 across, Vector3 up, float now, float h)
        {
            at[0] = root;
            Vector3 along = back;
            for (int i = 1; i < Points; i++)
            {
                float far = i / (float)(Points - 1), t = now * Pace + phase - i * Lag;
                Vector3 rest = (back + (across * Mathf.Sin(t) + up * (0.55f * Mathf.Sin(t * 0.77f + 1.3f))) * (wave * far)).normalized;
                float catching = 1f - Mathf.Exp(-Follow * Mathf.Sqrt(Mathf.Lerp(stiff, stiff * 0.07f, Mathf.Sqrt(far))) * h);
                Vector3 dir = Vector3.Lerp(at[i], at[i - 1] + rest * Step, catching) - at[i - 1];
                dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : along;
                along = StormLordSpine.Bend(along, dir, i == 1 ? 34f : 27f);
                at[i] = at[i - 1] + along * Step;
            }
        }

        /// <summary>摆骨头。绸面顺着自己的走向慢慢拧，看得出是布不是尺子。</summary>
        internal void Pose(Transform[] bones, int first, Vector3 up, float now)
        {
            for (int i = 0; i < Points; i++)
            {
                Vector3 d = i < Points - 1 ? at[i + 1] - at[i] : at[i] - at[i - 1];
                if (i > 0) d += at[i] - at[i - 1];
                Vector3 flat = Vector3.ProjectOnPlane(up, d);
                if (flat.sqrMagnitude > 1e-6f) up = flat.normalized;
                float twist = Round ? 0f : Mathf.Sin(now * 0.8f + phase * 1.7f - i * 0.4f) * 24f * i / (Points - 1);
                bones[first + i].SetPositionAndRotation(at[i], Quaternion.LookRotation(-d, up) * Quaternion.Euler(0f, 0f, twist));
            }
        }
    }
}
