// ============================================================================
// StormLordVfx.cs - 岚君的画具：自己的五个着色器，和用它们画的地面示警、风墙、风刃、旋风、闪电、砸地
// ============================================================================
// 着色器和噪声图在 Assets/Bestiary/Bodies/stormlord/stormlord_fx（ArtSource/Bestiary/stormlord_fx/run_fx.py 打的）。
//   缺包、缺着色器、显卡不支持都直接抛：装身体时先取一次，取不到这条龙就不刷，不拿贴片顶替。
// 规矩：墨压着地，亮边正好是判定的边；一层光往前推，推满就是打下来那一刻；打完同一块地裂开，余烬慢慢凉。
//   风和水有厚度、边是被噪声啃出来的，不画圆片和直线。岚使还用 StormBossFx 里那一套，这里只给岚君用。
// 每件东西都是一个 StormLordPane：浓淡由出招的一方每帧给，演出根一收（stage.enabled 变假）自己三分之一秒内淡尽，网格跟着物体一起销毁。
// ============================================================================

using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal enum StormLordPaint { Flow, Ground, Shock, Water, Skin }

    internal static class StormLordPaints
    {
        internal const string BundleFile = "stormlord_fx";
        private const int Count = 5;
        private static Material[] materials;
        private static AssetBundle bundle;

        internal static Material Of(StormLordPaint kind)
        {
            if (materials == null) Load();
            return materials[(int)kind];
        }

        /// <summary>包里五个着色器缺一个都抛。</summary>
        internal static void Load()
        {
            if (materials != null) return;
            string file = Path.Combine(ModBehaviour.GetModPath(), StormLordBody.Folder + BundleFile);
            if (!File.Exists(file)) throw new InvalidOperationException("stormlord_fx_missing " + file);
            var made = new Material[Count];
            AssetBundle loaded = ResourceBundleLoader.FindLoaded(BundleFile);
            bool own = !loaded;
            if (own) loaded = ResourceBundleLoader.LoadFromFile(file);
            if (!loaded) throw new InvalidOperationException("stormlord_fx_unreadable " + file);
            try
            {
                Texture2D noise = null;
                foreach (Texture2D t in ResourceBundleLoader.LoadAllAssets<Texture2D>(loaded)) if (t && t.name == "stormlord_noise") noise = t;
                if (!noise) throw new InvalidOperationException("stormlord_fx_noise_missing");
                var shaders = new Shader[Count];
                foreach (Shader s in ResourceBundleLoader.LoadAllAssets<Shader>(loaded))
                    for (int i = 0; s && i < Count; i++)
                        if (s.name == "BossRush/StormLord/" + (StormLordPaint)i) shaders[i] = s;
                for (int i = 0; i < Count; i++)
                {
                    Shader shader = shaders[i];
                    if (!shader) throw new InvalidOperationException("stormlord_fx_shader_missing " + (StormLordPaint)i);
                    if (!shader.isSupported) throw new InvalidOperationException("stormlord_fx_unsupported " + shader.name);
                }
                for (int i = 0; i < Count; i++)
                {
                    made[i] = new Material(shaders[i]);
                    made[i].name = "BossRush_StormLord" + (StormLordPaint)i;
                    made[i].hideFlags = HideFlags.HideAndDontSave;
                    made[i].SetTexture(NoiseId, noise);
                }
                bundle = own ? loaded : null;
                materials = made;
            }
            catch
            {
                for (int i = 0; i < made.Length; i++) if (made[i]) UnityEngine.Object.Destroy(made[i]);
                if (own) loaded.Unload(true);
                throw;
            }
        }

        internal static void ResetStaticCaches()
        {
            if (materials != null) for (int i = 0; i < materials.Length; i++) if (materials[i]) UnityEngine.Object.Destroy(materials[i]);
            materials = null;
            if (bundle) bundle.Unload(true);
            bundle = null;
        }

        private static readonly int NoiseId = Shader.PropertyToID("_Noise");
        internal static readonly int LevelId = Shader.PropertyToID("_Level"), MainId = Shader.PropertyToID("_Main"), HotId = Shader.PropertyToID("_Hot"), InkId = Shader.PropertyToID("_Ink"),
            TilingId = Shader.PropertyToID("_Tiling"), ScrollId = Shader.PropertyToID("_Scroll"), EdgeId = Shader.PropertyToID("_Edge"), ShapeId = Shader.PropertyToID("_Shape"), CoverId = Shader.PropertyToID("_Cover"), SoftId = Shader.PropertyToID("_Soft"),
            SeedId = Shader.PropertyToID("_Seed"), MeetId = Shader.PropertyToID("_Meet"), KindId = Shader.PropertyToID("_Kind"), SizeId = Shader.PropertyToID("_Size"), DimsId = Shader.PropertyToID("_Dims"),
            GapId = Shader.PropertyToID("_Gap"), FillId = Shader.PropertyToID("_Fill"), MixId = Shader.PropertyToID("_Mix"), RunId = Shader.PropertyToID("_Run"), RingId = Shader.PropertyToID("_Ring"), FrontId = Shader.PropertyToID("_Front");
    }

    /// <summary>一件画出来的东西：一个网格（或一条线）加一份自己的参数。</summary>
    internal sealed class StormLordPane : MonoBehaviour
    {
        internal MaterialPropertyBlock Block;
        private Renderer view;
        private Mesh own;
        private BossSignatureStage stage;
        private float level, left = 1f;

        internal static StormLordPane Open(Transform parent, string name, StormLordPaint kind, Mesh mesh, bool owned, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            StormLordPane pane = On(go, go.AddComponent<MeshRenderer>(), kind, order);
            pane.own = owned ? mesh : null;
            return pane;
        }

        internal static StormLordPane On(GameObject go, Renderer view, StormLordPaint kind, int order)
        {
            StormLordPane pane = go.AddComponent<StormLordPane>();
            view.sharedMaterial = StormLordPaints.Of(kind);
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.sortingOrder = order;
            view.enabled = false;
            pane.view = view;
            pane.stage = go.GetComponentInParent<BossSignatureStage>();
            pane.Block = new MaterialPropertyBlock();
            pane.Block.SetFloat(StormLordPaints.SeedId, StormFx.Rnd(0f, 7f));
            return pane;
        }

        /// <summary>这一帧多浓；Block 里别的参数先写好再调。</summary>
        internal void Show(float to)
        {
            level = to;
            Apply();
        }

        private void Apply()
        {
            if (view == null) return;
            float now = level * left;
            bool on = now > 0.004f;
            if (view.enabled != on) view.enabled = on;
            if (!on) return;
            Block.SetFloat(StormLordPaints.LevelId, now);
            view.SetPropertyBlock(Block);
        }

        private void LateUpdate()
        {
            if (left <= 0f || stage == null || stage.enabled) return;
            left = Mathf.MoveTowards(left, 0f, Time.deltaTime * 3.4f);
            Apply();
        }

        private void OnDestroy() { if (own != null) Destroy(own); }
    }

    /// <summary>会流的那一层长什么样。</summary>
    internal struct StormLordLook
    {
        internal Color Main, Hot, Ink;
        internal float Cover, Meet, Soft;
        internal Vector4 Tiling, Scroll, Edge, Shape;

        internal void Apply(StormLordPane pane)
        {
            MaterialPropertyBlock b = pane.Block;
            b.SetVector(StormLordPaints.MainId, Main);
            b.SetVector(StormLordPaints.HotId, Hot);
            b.SetVector(StormLordPaints.InkId, Ink);
            b.SetFloat(StormLordPaints.CoverId, Cover);
            b.SetFloat(StormLordPaints.MeetId, Meet);
            b.SetFloat(StormLordPaints.SoftId, Soft);
            b.SetVector(StormLordPaints.TilingId, Tiling);
            b.SetVector(StormLordPaints.ScrollId, Scroll);
            b.SetVector(StormLordPaints.EdgeId, Edge);
            b.SetVector(StormLordPaints.ShapeId, Shape);
        }

        private static readonly Color Slate = new Color(0.05f, 0.07f, 0.09f);

        /// <summary>风：青灰的一层，风丝顺着 u 跑，月白的亮筋。</summary>
        internal static StormLordLook Wind(float along, float speed)
        {
            return new StormLordLook
            {
                Main = new Color(0.36f, 0.58f, 0.7f) * 0.95f, Hot = new Color(0.8f, 0.94f, 1f) * 1.8f, Ink = Slate, Cover = 0.6f, Meet = 0.6f,
                Tiling = new Vector4(along, 0.55f, 1.7f, 1.6f), Scroll = new Vector4(-speed, 0.05f, -speed * 0.7f, 0.12f), Edge = new Vector4(0.08f, 0.75f, 0.16f, 0.16f), Shape = new Vector4(0.16f, 0.55f, 0.35f, 0.35f)
            };
        }

        /// <summary>卷起来的灰和水沫：厚，挡光，只透一点亮。</summary>
        internal static StormLordLook Dust(float along, float speed)
        {
            return new StormLordLook
            {
                Main = new Color(0.4f, 0.43f, 0.44f), Hot = new Color(0.5f, 0.66f, 0.74f) * 0.4f, Ink = new Color(0.12f, 0.13f, 0.14f), Cover = 0.96f, Meet = 0.8f, Soft = 1f,
                Tiling = new Vector4(along * 0.6f, 0.4f, 2.3f, 2.1f), Scroll = new Vector4(-speed, -0.2f, -speed * 0.5f, -0.34f), Edge = new Vector4(0.03f, 0.8f, 0f, 0f), Shape = new Vector4(0.02f, 0.4f, 0.5f, 0.05f)
            };
        }

        /// <summary>一刀：细、快、中间白。</summary>
        internal static StormLordLook Blade(float speed)
        {
            return new StormLordLook
            {
                Main = new Color(0.45f, 0.75f, 0.95f) * 1.8f, Hot = new Color(0.95f, 0.98f, 1f) * 4f, Ink = Slate, Cover = 0.35f, Meet = 0f,
                Tiling = new Vector4(0.7f, 0.3f, 2f, 2f), Scroll = new Vector4(-speed, 0f, -speed * 0.6f, 0f), Edge = new Vector4(0.42f, 0.5f, 0.3f, 0.06f), Shape = new Vector4(0.05f, 0.4f, 0.25f, 0.8f)
            };
        }

        /// <summary>电的晕：只发光不挡光。</summary>
        internal static StormLordLook Spark()
        {
            return new StormLordLook
            {
                Main = new Color(0.42f, 0.62f, 1f) * 1.6f, Hot = new Color(0.85f, 0.93f, 1f) * 3f, Ink = Color.black, Cover = 0f, Meet = 0f,
                Tiling = new Vector4(1.2f, 0.4f, 2f, 1.5f), Scroll = new Vector4(-3f, 0f, -2f, 0.3f), Edge = new Vector4(0.5f, 0.5f, 0f, 0.07f), Shape = new Vector4(0.15f, 0.7f, 0.5f, 0.3f)   // 落地那头淡开，不齐齐切平
            };
        }
    }

    // ---------------- 地上 ----------------

    /// <summary>印在地面上的一块图案：圆、长条、圆环（可以留一个缺口）。坡和台阶都贴得住。</summary>
    internal sealed class StormLordGround
    {
        private const float Margin = 1.3f, Deep = 2.6f;
        private readonly StormLordPane pane;
        private readonly Transform box;
        private float up = 0.6f;

        internal StormLordGround(Transform parent, Color main, Color hot, int order = 0)
        {
            pane = StormLordPane.Open(parent, "Ground", StormLordPaint.Ground, Resources.GetBuiltinResource<Mesh>("Cube.fbx"), false, order);
            box = pane.transform;
            Ink(main, hot);
            pane.Block.SetVector(StormLordPaints.InkId, new Vector4(0.02f, 0.024f, 0.03f, 1f));
            pane.Block.SetFloat(StormLordPaints.RunId, 1f);
        }

        internal void Ink(Color main, Color hot)
        {
            pane.Block.SetVector(StormLordPaints.MainId, main);
            pane.Block.SetVector(StormLordPaints.HotId, hot);
        }

        /// <summary>纹理流多快；0 就是静的。</summary>
        internal void Flow(float speed) { pane.Block.SetFloat(StormLordPaints.RunId, speed); }

        internal void Disc(Vector3 at, float radius) { Round(at, 0f, radius, 0f, 0f); }
        /// <summary>rise 是图案最高爬到圆心以上几米，不给就按半径估。圈很大的时候要给：估出来的高度够把站在圈里的人也画上。</summary>
        internal void Ring(Vector3 at, float outer, float inner, float rise = 0f) { Round(at, 2f, outer, inner, rise); }

        private void Round(Vector3 at, float kind, float outer, float inner, float rise)
        {
            float half = outer + Margin;
            box.SetPositionAndRotation(at, Quaternion.identity);
            up = rise > 0f ? rise : 0.4f + outer * 0.06f;
            Fit(kind, half, half, outer, inner);
        }

        /// <summary>从 a 到 b 的一条，半宽 half；rough 是中间的地比这条直线高低多少。</summary>
        internal void Lane(Vector3 a, Vector3 b, float half, float rough = 0f)
        {
            Vector3 d = b - a;
            float run = d.magnitude;
            if (run < 0.05f) { pane.Show(0f); return; }
            box.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d / run));
            up = 0.3f + Mathf.Min(rough, 1.6f);
            Fit(1f, half + Margin, run * 0.5f + Margin, half, run * 0.5f);
        }

        private void Fit(float kind, float x, float z, float a, float b)
        {
            box.localScale = new Vector3(x * 2f, Deep * 2f, z * 2f);
            pane.Block.SetFloat(StormLordPaints.KindId, kind);
            pane.Block.SetVector(StormLordPaints.SizeId, new Vector4(x, z, up, Deep));
            pane.Block.SetVector(StormLordPaints.DimsId, new Vector4(a, b, 0f, 0f));
        }

        /// <summary>朝 dir 留一个缺口，半角 half 度。</summary>
        internal void Gap(Vector3 dir, float half)
        {
            pane.Block.SetVector(StormLordPaints.GapId, new Vector4(dir.x, dir.z, Mathf.Cos(half * Mathf.Deg2Rad), 1f));
        }

        /// <summary>fill 推到几成；后四个是墨、亮边、推着走的光、裂开的余烬各多浓。</summary>
        internal void Show(float fill, float ink, float edge, float light, float scar, float level = 1f)
        {
            pane.Block.SetFloat(StormLordPaints.FillId, Mathf.Clamp(fill, 0f, 1.2f));
            pane.Block.SetVector(StormLordPaints.MixId, new Vector4(ink, edge, light, scar));
            pane.Show(level);
        }

        internal void Off() { pane.Show(0f); }
    }

    /// <summary>要落东西的一小块地：圈边是真实判定的大小，光从中间往外推，推到边就落；落完裂开。</summary>
    internal sealed class StormLordMark
    {
        private readonly StormLordGround ground;

        internal StormLordMark(Transform parent, StormInk ink, int order = 0) { ground = new StormLordGround(parent, ink.Main * 1.5f, ink.Hot * 1.8f, order); }

        /// <summary>k 是临近程度 0–1；level 是整体浓淡。</summary>
        internal void Show(Vector3 at, float radius, float k, float level)
        {
            ground.Disc(at, radius);
            ground.Show(k, 0.72f, 0.55f + 0.6f * k * k, 0.8f + 0.5f * k, 0f, level);
        }

        internal void Hide() { ground.Off(); }

        internal void Fade(float t, float seconds)
        {
            float gone = 1f - BossSignatureFx.Smooth((t - seconds * 0.45f) / (seconds * 0.55f));
            ground.Show(0f, 0.8f, 0f, 0f, 1.25f * Mathf.Exp(-t * 2.2f / Mathf.Max(0.3f, seconds)), gone);
        }
    }

    /// <summary>顺着地面走的一条：道、沟、线全用它。边线是真实判定的宽，里面的光顺着走的方向流。</summary>
    internal sealed class StormLordTrace
    {
        private const int N = 12;
        private readonly StormLordGround ground;
        private Vector3 from, to;
        private float rough, inkNow, heatNow, edgeNow, scarNow, wide = 1f, grownNow = 1f, fillNow;

        internal StormLordTrace(Transform parent, StormInk palette, int order = 0) { ground = new StormLordGround(parent, palette.Main * 1.4f, palette.Hot * 1.6f, order); }

        /// <summary>从 from 沿 dir 铺 run 米。先量一遍高低，图案顺着坡斜过去。</summary>
        internal void Lay(StormLord lord, Vector3 start, Vector3 dir, float run, float minY = float.NegativeInfinity)
        {
            float sum = 0f, lean = 0f, spread = 0f;
            for (int i = 0; i < N; i++)
            {
                float y = high[i] = Mathf.Max(minY, lord.Floor(start + dir * (run * i / (N - 1))).y), k = i / (N - 1f) - 0.5f;
                sum += y;
                lean += y * k;
                spread += k * k;
            }
            float mid = sum / N, slope = Mathf.Clamp(lean / spread, -run * 0.35f, run * 0.35f);
            rough = 0f;
            for (int i = 0; i < N; i++) rough = Mathf.Max(rough, Mathf.Abs(high[i] - mid - slope * (i / (N - 1f) - 0.5f)));
            from = new Vector3(start.x, mid - slope * 0.5f, start.z);
            to = start + dir * run;
            to.y = mid + slope * 0.5f;
        }

        private readonly float[] high = new float[N];

        /// <summary>grown 是画出来几成；half 是真实判定的半宽；后三个量是墨、光、边线各多浓。fill 是离打下来还有多近（负数就整条都在流）。</summary>
        internal void Show(float grown, float half, float ink, float heat, float edge, float dt, float fill = -1f)
        {
            wide = half;
            grownNow = Mathf.Clamp01(grown);
            fillNow = fill < 0f ? 1.2f : fill;
            scarNow = 0f;
            inkNow = Ease(inkNow, ink, dt);
            heatNow = Ease(heatNow, heat, dt);
            edgeNow = Ease(edgeNow, edge, dt);
            Draw();
        }

        /// <summary>打过了：边线立刻灭，沟里的余烬慢慢凉。crack 是裂得多亮，只在刚打完那一下给。</summary>
        internal void Fade(float dt, float crack = 0f)
        {
            scarNow = crack > 0f ? crack : scarNow * Mathf.Exp(-2.4f * dt);
            inkNow = Mathf.MoveTowards(inkNow, 0f, dt * 0.9f);
            heatNow = Mathf.MoveTowards(heatNow, 0f, dt * 2.6f);
            edgeNow = Mathf.MoveTowards(edgeNow, 0f, dt * 4f);
            Draw();
        }

        private static float Ease(float now, float to, float dt) { return Mathf.MoveTowards(now, Mathf.Clamp01(to), dt * (to > now ? 6f : 1.8f)); }

        private void Draw()
        {
            if (inkNow + heatNow + edgeNow + scarNow <= 0.02f) { ground.Off(); return; }
            ground.Lane(from, Vector3.Lerp(from, to, grownNow), wide, rough);
            ground.Show(fillNow, inkNow * 0.9f, edgeNow * 1.15f, heatNow * 1.3f, scarNow);
        }
    }

    // ---------------- 风 ----------------

    /// <summary>一张自己摆点的软网：cols 列顺着走，rows 行从底到顶。</summary>
    internal sealed class StormLordSheet
    {
        internal readonly int Cols, Rows;
        internal readonly StormLordPane Pane;
        private readonly Vector3[] at;
        private readonly Color32[] tint;
        private readonly Mesh mesh;

        internal StormLordSheet(Transform parent, string name, int cols, int rows, int order, StormLordLook look)
        {
            Cols = cols;
            Rows = rows;
            at = new Vector3[cols * rows];
            tint = new Color32[at.Length];
            var uv = new Vector2[at.Length];
            var index = new int[(cols - 1) * (rows - 1) * 6];
            int n = 0;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    int v = c * rows + r;
                    uv[v] = new Vector2(c / (cols - 1f), r / (rows - 1f));
                    tint[v] = new Color32(255, 255, 255, 255);
                    if (c == cols - 1 || r == rows - 1) continue;
                    index[n++] = v; index[n++] = v + 1; index[n++] = v + rows;
                    index[n++] = v + 1; index[n++] = v + rows + 1; index[n++] = v + rows;
                }
            mesh = new Mesh { name = "BossRush_" + name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.vertices = at;
            mesh.uv = uv;
            mesh.colors32 = tint;
            mesh.triangles = index;
            Pane = StormLordPane.Open(parent, name, StormLordPaint.Flow, mesh, true, order);
            look.Apply(Pane);
        }

        internal void Set(int c, int r, Vector3 p, float alpha = 1f)
        {
            int v = c * Rows + r;
            at[v] = p;
            tint[v].a = (byte)(255f * Mathf.Clamp01(alpha));
        }

        /// <summary>点都摆好了（世界坐标）。</summary>
        internal void Upload(float level)
        {
            if (level > 0.004f)
            {
                Pane.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                mesh.vertices = at;
                mesh.colors32 = tint;
                mesh.RecalculateBounds();
            }
            Pane.Show(level);
        }
    }

    /// <summary>一道推过来的风：前沿是一面往前卷的浪，身后拖着贴地的一片。前沿正中就是打到人的那条线。</summary>
    internal sealed class StormLordGale
    {
        private const int C = 25;
        private static readonly float[] High = { -0.08f, 0.28f, 0.62f, 0.9f, 1f }, Lean = { 0f, 0.02f, 0.14f, 0.42f, 0.8f };
        private readonly StormLordSheet wall, skirt;

        internal StormLordGale(Transform parent, int order = 4)
        {
            StormLordLook look = StormLordLook.Wind(1.4f, 0.25f);
            look.Scroll = new Vector4(0.12f, -1.5f, 0.2f, -2.2f);   // 风丝顺着墙面往上翻
            wall = new StormLordSheet(parent, "GaleWall", C, High.Length, order + 1, look);
            look = StormLordLook.Dust(1.8f, 0f);
            look.Scroll = new Vector4(0.05f, 0.9f, 0.1f, 1.4f);
            look.Edge = new Vector4(0.06f, 0.9f, 0.14f, 0.14f);
            skirt = new StormLordSheet(parent, "GaleSkirt", C, 3, order, look);
        }

        /// <summary>刃口正中在 apex，朝 dir 推；half 是真实判定的半宽，high 多高，trail 身后拖多长。</summary>
        internal void Show(Vector3 apex, Vector3 dir, float half, float level, float high = 3.4f, float trail = 7f)
        {
            Vector3 side = StormFx.Side(dir);
            for (int c = 0; c < C; c++)
            {
                float x = c / (C - 1f) * 2f - 1f, far = 1f - 0.45f * x * x;
                Vector3 foot = apex + side * (x * half) - dir * (half * 0.16f * x * x);
                for (int r = 0; r < High.Length; r++) wall.Set(c, r, foot + Vector3.up * (High[r] * high * far) + dir * (Lean[r] * high * 0.55f * far));
                for (int r = 0; r < 3; r++) skirt.Set(c, r, foot + Vector3.up * (0.25f + 0.35f * r) - dir * (r * 0.5f * trail * far - 0.2f));
            }
            wall.Upload(level);
            skirt.Upload(level * 0.85f);
        }

        internal void Off() { wall.Upload(0f); skirt.Upload(0f); }
    }

    /// <summary>立在一条线上的风墙：沟里往上冒的风、往两边推开的风都用它。</summary>
    internal sealed class StormLordWall
    {
        private const int C = 21, R = 4;
        private readonly StormLordSheet sheet;

        internal StormLordWall(Transform parent, StormLordLook look, int order = 5)
        {
            look.Edge.z = Mathf.Max(look.Edge.z, 0.14f);
            look.Edge.w = Mathf.Max(look.Edge.w, 0.14f);
            sheet = new StormLordSheet(parent, "WindWall", C, R, order, look);
        }

        /// <summary>从 a 到 b 立一面 high 米高的，顶上往 lean 那边歪。</summary>
        internal void Show(Vector3 a, Vector3 b, float high, Vector3 lean, float level)
        {
            for (int c = 0; c < C; c++)
            {
                float k = c / (C - 1f), wave = (1f + 0.18f * Mathf.Sin(k * 23f + Time.time * 7f)) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(k, 0.015f, 0.985f)), 0.4f);
                Vector3 foot = Vector3.Lerp(a, b, k);
                for (int r = 0; r < R; r++)
                {
                    float h = r / (R - 1f);
                    sheet.Set(c, r, foot + Vector3.up * (h * high * wave - 0.15f) + lean * (h * h));
                }
            }
            sheet.Upload(level);
        }

        internal void Off() { sheet.Upload(0f); }
    }

    /// <summary>横着抡过去的一道刃光：外沿是刃，里面拖成丝。从 from 度起扫过 sweep 度，扫到的那头最亮。</summary>
    internal sealed class StormLordSlash
    {
        private const int C = 41, R = 4;
        private readonly StormLordSheet sheet;

        internal StormLordSlash(Transform parent, int order = 12, StormLordLook? look = null)
        {
            StormLordLook l = look ?? StormLordLook.Blade(1.6f);
            l.Edge = new Vector4(0.92f, 0.1f, 0.6f, 0.03f);
            sheet = new StormLordSheet(parent, "Slash", C, R, order, l);
        }

        /// <summary>lift 是外沿比里面高多少：刀面微微侧着，看得出厚薄。</summary>
        internal void Show(Vector3 center, float radius, float wide, float from, float sweep, float lift, float level)
        {
            for (int c = 0; c < C && level > 0.004f; c++)
            {
                float k = c / (C - 1f), thin = Mathf.Sin(Mathf.Clamp01(k * 1.06f) * Mathf.PI * 0.5f);
                Vector3 d = StormFx.Dir(from + sweep * k);
                for (int r = 0; r < R; r++)
                {
                    float h = r / (R - 1f);
                    sheet.Set(c, r, center + d * (radius - wide * thin * (1f - h)) + Vector3.up * (lift * h));
                }
            }
            sheet.Upload(level);
        }
    }

    /// <summary>拖在后面的一条风：翼尖、尾尖、抡出去的大件。</summary>
    internal static class StormLordTrail
    {
        internal static TrailRenderer Open(Transform on, Vector3 tip, float wide, float seconds, StormLordLook look, int order = 9)
        {
            var go = new GameObject("Trail");
            go.transform.SetParent(on, false);
            go.transform.localPosition = tip;
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = seconds;
            trail.minVertexDistance = 0.3f;
            trail.widthMultiplier = wide;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.35f));
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.numCornerVertices = 2;
            trail.textureMode = LineTextureMode.Stretch;
            trail.emitting = false;
            StormLordPane pane = StormLordPane.On(go, trail, StormLordPaint.Flow, order);
            look.Edge = new Vector4(0.5f, 0.5f, 0.06f, 0.3f);
            look.Apply(pane);
            pane.Show(1f);
            return trail;
        }
    }

    /// <summary>
    /// 一层套一层转着的风壁。网格不转，只有风丝在转，所以朝镜头那半边能一直淡着，不挡里面的人。
    /// flare 是口子比脚宽几倍；1 就是直筒。
    /// </summary>
    internal sealed class StormLordVortex
    {
        private const int Around = 49, R = 8;
        private readonly StormLordPane[] shells;
        private readonly StormLordLook[] looks;
        private readonly float spin;

        internal StormLordVortex(Transform parent, Vector3 screenUp, int count, float flare, float spin, int order, StormLordLook look, float near = 0.3f)
        {
            this.spin = spin;
            shells = new StormLordPane[count];
            looks = new StormLordLook[count];
            for (int s = 0; s < count; s++)
            {
                var at = new Vector3[Around * R];
                var tint = new Color32[at.Length];
                var uv = new Vector2[at.Length];
                var index = new int[(Around - 1) * (R - 1) * 6];
                int n = 0;
                float wide = 1f + 0.16f * s;
                for (int c = 0; c < Around; c++)
                {
                    float turn = c / (Around - 1f);
                    Vector3 d = StormFx.Dir(turn * 360f);
                    float back = Mathf.Clamp01(Vector3.Dot(d, screenUp) * 0.8f + 0.55f), alpha = Mathf.Lerp(near, 1f, back);
                    for (int r = 0; r < R; r++)
                    {
                        float h = r / (R - 1f), out_ = Mathf.Lerp(1f, flare, h * (0.3f + 0.7f * h)) * wide;
                        int v = c * R + r;
                        at[v] = d * out_ + Vector3.up * h;
                        uv[v] = new Vector2(turn, h);
                        tint[v] = new Color32(255, 255, 255, (byte)(255f * alpha));
                        if (c == Around - 1 || r == R - 1) continue;
                        index[n++] = v; index[n++] = v + 1; index[n++] = v + R;
                        index[n++] = v + 1; index[n++] = v + R + 1; index[n++] = v + R;
                    }
                }
                var mesh = new Mesh { name = "BossRush_StormLordVortex", hideFlags = HideFlags.HideAndDontSave, vertices = at, uv = uv, colors32 = tint, triangles = index };
                mesh.RecalculateBounds();
                shells[s] = StormLordPane.Open(parent, "Vortex" + s, StormLordPaint.Flow, mesh, true, order + s);
                looks[s] = look;
                // 绕一圈正好整数个花纹，接缝才对得上
                looks[s].Tiling = new Vector4(2f + s, 0.5f + 0.1f * s, 2f, 1.6f);
                looks[s].Scroll = new Vector4(-spin * (0.55f - 0.1f * s), -0.28f, -spin * 0.5f, -0.4f);
                looks[s].Apply(shells[s]);
            }
        }

        internal void Show(Vector3 center, float radius, float high, float level)
        {
            for (int s = 0; s < shells.Length; s++)
            {
                shells[s].transform.position = center;
                shells[s].transform.localScale = new Vector3(radius, high * (1f - 0.12f * s), radius);
                shells[s].Show(level * (1f - 0.18f * s));
            }
        }
    }

    // ---------------- 电 ----------------

    /// <summary>一道闪电：白芯、蓝晕、几根岔。每几十毫秒换一个走法。</summary>
    internal sealed class StormLordBolt
    {
        private const int Branches = 3, Long = 15, Short = 7;
        private readonly LineRenderer core, halo;
        private readonly StormLordPane haze;
        private readonly LineRenderer[] forks = new LineRenderer[Branches];
        private readonly Vector3[] path = new Vector3[Long], twig = new Vector3[Short];
        private readonly float jitter;
        private float next;

        internal StormLordBolt(Transform parent, float width, float jitter, int order = 14)
        {
            this.jitter = jitter;
            halo = new GameObject("BoltHaze").AddComponent<LineRenderer>();
            halo.transform.SetParent(parent, false);
            halo.useWorldSpace = true;
            halo.alignment = LineAlignment.View;
            halo.textureMode = LineTextureMode.Stretch;
            halo.widthMultiplier = width * 7f;
            halo.numCornerVertices = 2;
            halo.positionCount = 0;
            haze = StormLordPane.On(halo.gameObject, halo, StormLordPaint.Flow, order);
            StormLordLook.Spark().Apply(haze);
            core = Strand(parent, width, BossRushFxKit.GainHot, order + 2);
            for (int i = 0; i < Branches; i++) forks[i] = Strand(parent, width * 0.4f, BossRushFxKit.GainBright, order + 1);
        }

        private static LineRenderer Strand(Transform parent, float width, float gain, int order)
        {
            LineRenderer line = BossSignatureFx.Line(parent, "Bolt", BossRushFxBlend.Additive, gain, width, order);
            if (line == null) return null;
            line.alignment = LineAlignment.View;
            line.positionCount = 0;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.7f, 1f), new Keyframe(1f, 1.3f));
            return line;
        }

        internal void Show(Vector3 top, Vector3 foot, float level)
        {
            if (level <= 0.01f)
            {
                if (core != null && core.positionCount != 0) core.positionCount = 0;
                for (int i = 0; i < Branches; i++) if (forks[i] != null && forks[i].positionCount != 0) forks[i].positionCount = 0;
                haze.Show(0f);
                return;
            }
            if (Time.time >= next || halo.positionCount == 0)
            {
                next = Time.time + 0.045f;
                Trace(path, top, foot, jitter);
                halo.positionCount = Long;
                halo.SetPositions(path);
                Put(core, path);
                for (int i = 0; i < Branches; i++)
                {
                    int k = 3 + i * 3 + UnityEngine.Random.Range(0, 2);
                    Vector3 off = StormFx.AnyDir() * StormFx.Rnd(1.6f, 3.4f) + (foot - top).normalized * StormFx.Rnd(1.5f, 3.5f);
                    Trace(twig, path[k], path[k] + off, jitter * 0.45f);
                    Put(forks[i], twig);
                }
            }
            ArenaTrialsFx.Tint(core, Color.white, level);
            for (int i = 0; i < Branches; i++) ArenaTrialsFx.Tint(forks[i], new Color(0.7f, 0.85f, 1f), level * 0.8f);
            haze.Show(level);
        }

        private static void Put(LineRenderer line, Vector3[] p)
        {
            if (line == null) return;
            line.positionCount = p.Length;
            line.SetPositions(p);
        }

        private static void Trace(Vector3[] p, Vector3 a, Vector3 b, float wide)
        {
            Vector3 along = (b - a).normalized, x = Vector3.Cross(along, Vector3.forward).normalized, y = Vector3.Cross(along, x);
            float u = 0f, v = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                float k = i / (p.Length - 1f), room = Mathf.Min(1f, k * 6f) * Mathf.Min(1f, (1f - k) * 5f);
                u = Mathf.Lerp(u, StormFx.Rnd(-wide, wide), 0.75f);
                v = Mathf.Lerp(v, StormFx.Rnd(-wide, wide), 0.75f);
                p[i] = Vector3.Lerp(a, b, k) + (x * u + y * v) * room;
            }
        }
    }

    // ---------------- 一次放一场的 ----------------

    internal static class StormLordBurst
    {
        /// <summary>一颗星芒。往镜头这边挪半个身位再亮：贴着地亮的话，下半截会被地面齐齐切掉。</summary>
        internal static void Glint(Vector3 at, Color color, float size, float seconds)
        {
            BossRushFxKit.PlayBurst(at - BossSignatureFx.ViewRotation() * Vector3.forward * (size * 0.5f), BossRushFxKit.Glint(color, size, seconds));
        }

        /// <summary>空气被推开的一圈。facing 是圈朝哪（朝上就是贴地推开，朝镜头就是吼）。</summary>
        internal static void Shock(StormLord lord, Vector3 at, Vector3 facing, float radius, float seconds, float bend, float light)
        {
            try
            {
                StormBossStage stage = StormBossStage.Create("StormLordShock", at, lord, lord.Boss, 3f);
                stage.Land();
                StormLordPane pane = Ripple(stage.transform, at, facing, radius);
                float age = 0f;
                stage.Draw = dt =>
                {
                    age += dt;
                    float k = age / seconds;
                    if (k >= 1f) { stage.End(0f); return; }
                    Push(pane, k, bend, light);
                };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 冲击: " + e.Message); }
        }

        private static StormLordPane Ripple(Transform parent, Vector3 at, Vector3 facing, float radius)
        {
            StormLordPane pane = StormLordPane.Open(parent, "Shock", StormLordPaint.Shock, Resources.GetBuiltinResource<Mesh>("Quad.fbx"), false, 12);
            Vector3 up = Mathf.Abs(facing.y) > 0.9f ? Vector3.forward : Vector3.up;
            pane.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-facing, up));
            pane.transform.localScale = Vector3.one * (radius * 2f);
            pane.Block.SetVector(StormLordPaints.MainId, new Color(0.62f, 0.82f, 0.95f) * 1.4f);
            return pane;
        }

        private static void Push(StormLordPane pane, float k, float bend, float light)
        {
            float out_ = BossSignatureFx.EaseOut(BossSignatureFx.EaseOut(k)), off = (1f - k) * (1f - k);
            pane.Block.SetVector(StormLordPaints.RingId, new Vector4(0.08f + 0.78f * out_, 0.06f + 0.12f * out_, bend, light));
            pane.Show(off);
        }

        /// <summary>
        /// 重东西砸在地上：一圈空气推开，一圈灰贴着地翻出去，地面裂开、缝里的光慢慢凉，碎石往上崩。
        /// power 1 是一爪子的分量；整条身子砸下来给到 2。给了 half，朝 gap 那一扇（半角 half 度）不起灰。
        /// </summary>
        internal static void Slam(StormLord lord, Vector3 at, float radius, float power, StormCue cue = StormCue.Slam, Vector3 gap = default(Vector3), float half = 0f)
        {
            DragonKingFxShared.Shake(at, 0.85f * power);
            lord.Sound.Play(cue, at);
            try
            {
                StormBossStage stage = StormBossStage.Create("StormLordSlam", at, lord, lord.Boss, 7f);
                stage.Land();
                Transform root = stage.transform;
                StormLordPane shock = Ripple(root, at + Vector3.up * 0.35f, Vector3.up, radius * 2.3f);
                var scar = new StormLordGround(root, new Color(0.5f, 0.78f, 0.95f) * 1.3f, new Color(1f, 0.95f, 0.86f) * 2.2f, 0);
                scar.Disc(at, radius * 1.1f);
                const int cols = 33;
                StormLordLook billow = StormLordLook.Dust(1f, 0f);
                billow.Tiling = new Vector4(9f, 0.9f, 2.1f, 2.1f);
                billow.Scroll = new Vector4(0.05f, 0.5f, -0.1f, 0.8f);
                billow.Edge = new Vector4(0.45f, 0.35f, 0f, 0f);
                billow.Shape = new Vector4(0.1f, 0.34f, 0.5f, 0.05f);
                var ring = new StormLordSheet(root, "SlamDust", cols, 6, 3, billow);
                var open = new float[cols];
                for (int c = 0; c < cols; c++) open[c] = half <= 0f ? 1f : BossSignatureFx.Smooth((Vector3.Angle(StormFx.Dir(c * 360f / (cols - 1)), gap) - half * 0.7f) / (half * 0.6f));
                ParticleSystem dust = StormFx.Puffs(root, "SlamSmoke", new Color(0.46f, 0.46f, 0.45f), 0.8f, 2.2f, 40, 2);
                ParticleSystem chips = StormFx.Sparks(root, BossSignatureFx.Ember, 70, 1.5f, 0.05f);
                ParticleSystem rocks = StormFx.Flakes(root, new Color(0.24f, 0.23f, 0.22f), 40, 1f);
                Light lamp = BossSignatureFx.Lamp(root, at + Vector3.up * 1.6f, new Color(0.72f, 0.88f, 1f), radius * 3f);
                StormFx.Ring(dust, at, radius * 0.4f, Mathf.RoundToInt(12 * power), radius * 1.6f, 1.2f, radius * 0.5f, 1f, 0.35f, gap, half <= 0f ? 2f : Mathf.Cos(half * Mathf.Deg2Rad));
                for (int i = 0; i < 34 * power; i++)
                {
                    Vector3 d = StormFx.AnyDir(), p = at + d * StormFx.Rnd(0.2f, radius * 0.5f) + Vector3.up * 0.2f;
                    if (i % 3 == 0) StormFx.Lay(rocks, p, d * StormFx.Rnd(2f, 6f) + Vector3.up * StormFx.Rnd(5f, 11f), StormFx.Rnd(0.16f, 0.42f), StormFx.Rnd(0.6f, 1.1f));
                    else BossSignatureFx.Put(chips, p, d * StormFx.Rnd(4f, 12f) + Vector3.up * StormFx.Rnd(3f, 10f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.35f, 0.8f));
                }
                float age = 0f;
                stage.Draw = dt =>
                {
                    age += dt;
                    float k = age / (0.42f + 0.1f * power);
                    Push(shock, Mathf.Clamp01(k), 0.085f, 0.55f);
                    float roll = BossSignatureFx.EaseOut(age / 0.9f), dusty = 1f - BossSignatureFx.Smooth((age - 0.25f) / 0.95f), r = radius * Mathf.Lerp(0.35f, 2f, roll), high = (0.7f * Mathf.Min(1f, power) + radius * 0.5f) * Mathf.Sqrt(Mathf.Clamp01(age / 0.18f)) * (1f - 0.3f * roll);
                    for (int c = 0; dusty > 0f && c < cols; c++)
                    {
                        Vector3 d = StormFx.Dir(c * 360f / (cols - 1));
                        // 从地里拱起来、往外翻、再落到前沿，从头顶看下去是厚厚一圈
                        float lump = 1f + 0.22f * Mathf.Sin(c * 5f * Mathf.PI * 2f / (cols - 1)) + 0.14f * Mathf.Sin(c * 11f * Mathf.PI * 2f / (cols - 1) + 1.3f);
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i / 5f * Mathf.PI;
                            ring.Set(c, i, at + d * (r - Mathf.Cos(a) * radius * (0.2f + 0.34f * roll) * lump) + Vector3.up * (Mathf.Sin(a) * high * lump + 0.05f), open[c]);
                        }
                    }
                    ring.Upload(dusty * Mathf.Clamp(power, 0.4f, 1f));
                    float gone = 1f - BossSignatureFx.Smooth((age - 2.6f) / 2.4f);
                    scar.Show(0f, 0.85f, 0f, 0f, (1.5f + power) * Mathf.Exp(-age * 1.7f), gone);
                    if (lamp != null) lamp.intensity = 7f * power * Mathf.Exp(-age * 9f);
                    if (age > 5f) stage.End(0.1f);
                };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 砸地: " + e.Message); }
        }
    }
}
