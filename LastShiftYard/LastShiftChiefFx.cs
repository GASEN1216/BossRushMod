using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 押运长招式的表现层（根 AGENTS.md §4.15：表现写独立类型；判定、伤害与时序全在 <see cref="LastShiftEscortChief"/>，这里一行不碰）。
    /// 2026-11-12 owner「特效有点塑料」之后的重做，替掉两根纯色 LineRenderer：
    /// - 封线（小队的调车长「溜放」也用它）：一条共用的水墨直道（<see cref="BossRushInkLane"/>，朱砂漫到金边就是要落了），上面再斜着刷一排旧金漆的
    ///   斜杠，每笔的角度、长短、浓淡都差一点，认得出是站场的「封闭线路」；在第一处墙层 / 车厢处截断。2026-12-25 之前是一条平涂的黄黑斜纹，像路牌贴在地上。
    ///   开火那一下最亮，随即退回深色，接着是一串落在带子里的弹着点（共享扬尘 / 火花发射器）与几道一闪即灭的曳光。
    /// - 信号旗：一根旗杆 + 一面会飘的红旗（六点布条，程序化布褶贴图，随时间起伏）；半血后换成手提红灯（点光 + 亮芯，呼吸）。
    /// - 响墩：飞行时一颗拖着火星的红点，落地后贴地一圈红光随引信加快闪烁；预警圈与爆炸复用天空岛头目的地面圈与官方爆炸（在押运长那边调）。
    /// 全部懒建、复用，不按帧建对象；只在押运长出招或亮灯时由调用方逐帧驱动，其余时间什么都不跑（§4.12）。材质走共享工厂 BossRushFxMaterials，
    /// 旗布的程序化贴图在 <see cref="ResetStaticCaches"/>（LastShiftRuntimeModule.OnDestroy）销毁。
    /// </summary>
    internal sealed class LastShiftChiefFx : IDisposable
    {
        internal static readonly Color Amber = new Color(1f, .72f, .24f, 1f);
        internal static readonly Color Signal = new Color(.95f, .2f, .1f, 1f);
        private static readonly Color Hot = new Color(1f, .42f, .16f, 1f);
        private static readonly Color TracerTint = new Color(1f, .88f, .6f, 1f);
        private static readonly Color PoleTint = new Color(.2f, .17f, .14f, .95f);
        private static readonly Color ClothNear = new Color(.86f, .12f, .08f, 1f), ClothFar = new Color(.62f, .07f, .05f, 1f);
        internal const int LaneCount = 2, CapCount = 3;
        private const int TracerCount = 4, FlagPoints = 6, EmberCap = 160, SlashCount = 22;
        /// <summary>斜杠每隔几米一笔、多粗、多浓；和带子垂直方向的夹角。开火亮过一下之后几秒退回深色。</summary>
        private const float SlashGap = 1.85f, SlashWidth = .5f, SlashInk = .8f, SlashLean = 34f, Cooling = .35f;
        private const float Lift = .16f, TracerLife = .07f;

        private static readonly Color SlashTint = new Color(.88f, .72f, .40f, 1f);
        private static Texture2D clothTexture;

        private readonly Transform root, boss, model;
        private readonly CharacterMainControl owner;
        private GameObject holder;
        private LineRenderer pole, cloth;
        private readonly BossRushInkLane[] lanes = new BossRushInkLane[LaneCount];
        private readonly BossRushGroundSheet[] slashes = new BossRushGroundSheet[LaneCount];
        private readonly Vector3[] laneFrom = new Vector3[LaneCount], laneTo = new Vector3[LaneCount];
        private readonly bool[] laneUp = new bool[LaneCount];
        private readonly float[] laneFired = new float[LaneCount];
        private readonly LineRenderer[] tracers = new LineRenderer[TracerCount];
        private readonly float[] tracerUntil = new float[TracerCount];
        private readonly Transform[] caps = new Transform[CapCount];
        private readonly SpriteRenderer[] capGlow = new SpriteRenderer[CapCount];
        private readonly Vector3[] flag = new Vector3[FlagPoints];
        private readonly Vector3[] two = new Vector3[2];
        private ParticleSystem embers;
        private Light lamp;
        private SpriteRenderer lampGlow;
        private int nextTracer;
        private bool built, broken, flagUp, lampOn, disposed;

        /// <param name="chiefModel">押运长的模型节点（官方转身转的是它，不是角色根）：旗朝它的右手边飘，红灯挂在它左手上。</param>
        internal LastShiftChiefFx(Transform worldRoot, Transform chief, Transform chiefModel) { root = worldRoot; boss = chief; model = chiefModel != null ? chiefModel : chief; owner = chief != null ? chief.GetComponent<CharacterMainControl>() : null; }

        /// <summary>视野外的敌人，官方把身子和枪整个藏起来；旗和提灯是另挂的，跟着一起收，不留一面旗悬在半空。地上的带子照画。</summary>
        private bool Unseen { get { return owner != null && owner.Hidden; } }

        /// <summary>进图读条时调：在地底下建一套、画一条就收，第一次遇上小队长或押运长不在开火前卡一下。没预热成不影响刷怪。</summary>
        internal static void Preload(Transform worldRoot)
        {
            try
            {
                using (var fx = new LastShiftChiefFx(worldRoot, worldRoot, worldRoot))
                    fx.Lane(0, Vector3.down * 500f, Vector3.down * 500f + Vector3.forward, .5f, 1f, false, 1f);
            }
            catch (Exception e) { ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 封线没预热成：" + e.Message); }
        }

        /// <summary>材质与发射器都建得起来（首次调用时懒建）。封线没有这层就没有预警，押运长据此不出这一招。</summary>
        internal bool Available { get { return Ready(); } }

        private bool Ready()
        {
            if (disposed || broken) return false;
            // 建过一次就不重建：地图根被整棵销毁（切图）时 holder 跟着没了，这时押运长自己也在销毁路上。
            if (built) return holder != null;
            try { Build(); built = true; return true; }
            catch (Exception e)
            {
                broken = true;
                if (holder != null) UnityEngine.Object.Destroy(holder);
                holder = null;
                // 表现缺了招式照打：判定与伤害都不经过这里。
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 押运长特效不可用（招式照打）：" + e.Message);
                return false;
            }
        }

        private void Build()
        {
            Material band = SkyIslandImpactFx.SoftLineMaterial(false), glow = SkyIslandImpactFx.SoftLineMaterial(true);
            Material clothMaterial = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, ClothTexture());
            Sprite dot = BossRushFxKit.GetShapeSprite(BossRushParticleShape.GlowDot);
            Material dotMaterial = BossRushFxKit.GetSpriteMaterial(dot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            Material ember = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            if (band == null || glow == null || clothMaterial == null || dot == null || dotMaterial == null || ember == null)
                throw new InvalidOperationException("共享特效材质不可用");
            holder = new GameObject("LastShiftChiefFx");
            if (root != null) holder.transform.SetParent(root, false);
            pole = Line("FlagPole", band);
            pole.widthMultiplier = .055f;
            pole.startColor = pole.endColor = PoleTint;
            cloth = Line("FlagCloth", clothMaterial);
            cloth.positionCount = FlagPoints;
            cloth.widthMultiplier = .42f;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(ClothNear, 0f), new GradientColorKey(ClothFar, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.92f, 1f) });
            cloth.colorGradient = fade;
            for (int i = 0; i < LaneCount; i++)
            {
                lanes[i] = new BossRushInkLane(holder.transform, SkyIslandGroundRing.SortingOrder);
                slashes[i] = BossRushInkLane.Painted(holder.transform, "LaneSlashes" + i, BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, SlashCount, 2, 2,
                    SkyIslandGroundRing.SortingOrder - 7, new Rect(.05f, .39f, .88f, .255f));
            }
            for (int i = 0; i < TracerCount; i++)
            {
                tracers[i] = Line("Tracer" + i, glow);
                SkyIslandImpactFx.Taper(tracers[i], .09f, .25f);
                tracers[i].startColor = tracers[i].endColor = TracerTint;
            }
            for (int i = 0; i < CapCount; i++)
            {
                var go = new GameObject("Torpedo" + i);
                go.transform.SetParent(holder.transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = dot;
                sr.sharedMaterial = dotMaterial;
                sr.color = Signal;
                sr.sortingOrder = SkyIslandGroundRing.SortingOrder + 1;
                capGlow[i] = sr;
                caps[i] = go.transform;
                go.SetActive(false);
            }
            embers = BossRushFxKit.CreateEmitter("Embers", holder.transform, Vector3.zero, ember, EmberCap, true);
            if (embers == null) throw new InvalidOperationException("火星发射器不可用");
            ParticleSystem.MainModule main = embers.main;
            main.gravityModifier = .6f;
            ParticleSystem.ColorOverLifetimeModule col = embers.colorOverLifetime;
            col.enabled = true;
            col.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), 0f);
            ParticleSystem.SizeOverLifetimeModule size = embers.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .3f));
            embers.Play();
            // 红灯挂在模型上跟着走（不按帧挪）；不在 holder 下，Dispose 单独收。
            var lampObject = new GameObject("LastShiftChiefSignalLamp");
            lampObject.transform.SetParent(model, false);
            lampObject.transform.localPosition = new Vector3(-.38f, 1.05f, .18f);
            lamp = lampObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = Signal;
            lamp.range = 5f;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            lampGlow = new GameObject("SignalLampGlow").AddComponent<SpriteRenderer>();
            lampGlow.transform.SetParent(lampObject.transform, false);
            lampGlow.sprite = dot;
            lampGlow.sharedMaterial = dotMaterial;
            lampGlow.color = Signal;
            lampGlow.transform.localScale = Vector3.one * .45f;
            lampGlow.enabled = false;
        }

        private LineRenderer Line(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holder.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = material;
            line.alignment = LineAlignment.View;
            line.enabled = false;
            return line;
        }

        // ---------------- 信号旗 / 红灯 ----------------
        /// <summary>旗举着时逐帧调：旗杆在右手边，红旗朝押运长右侧飘，布条六个点按时间起伏。</summary>
        internal void Flag(bool up, float time)
        {
            // 离场时场景先卸、会话后收尾，旗杆和红灯那时已经没了：先看还在不在，不然后面的网格收不掉。
            if (!up) { if (flagUp && pole != null) pole.enabled = false; if (flagUp && cloth != null) cloth.enabled = false; flagUp = false; return; }
            if (!Ready() || boss == null) return;
            flagUp = true;
            if (Unseen) { pole.enabled = cloth.enabled = false; return; }
            Vector3 forward = model.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward.normalized), feet = boss.position;
            Vector3 hand = feet + right * .34f + Vector3.up * 1.2f, top = hand + Vector3.up * 1.55f;
            two[0] = hand; two[1] = top;
            pole.SetPositions(two);
            for (int i = 0; i < FlagPoints; i++)
            {
                float u = i / (float)(FlagPoints - 1);
                float wave = Mathf.Sin(time * 9f - u * 4.2f) * .09f * u + Mathf.Sin(time * 15f - u * 7f) * .025f * u;
                flag[i] = top + Vector3.down * .24f + right * (.04f + .78f * u * (1f - .06f * Mathf.Abs(wave) * 8f)) + Vector3.up * wave;
            }
            cloth.SetPositions(flag);
            pole.enabled = cloth.enabled = true;
        }

        /// <summary>半血后的手提红灯：挂在押运长左手，点光呼吸、亮芯朝镜头。只在玩家附近时由调用方开着。</summary>
        internal void Lamp(bool on, float time)
        {
            if (!on)
            {
                // 灯挂在角色模型下：联机客机的复刻一销毁灯就跟着没了，关灯要先清标志再判空。
                bool was = lampOn;
                lampOn = false;
                if (was && lamp != null) lamp.enabled = false;
                if (was && lampGlow != null) lampGlow.enabled = false;
                return;
            }
            if (!Ready() || boss == null || lamp == null || lampGlow == null) return;
            lampOn = true;
            if (Unseen) { lamp.enabled = lampGlow.enabled = false; return; }
            float breathe = .8f + .2f * Mathf.Sin(time * 3.1f);
            lamp.intensity = 1.6f * breathe;
            lamp.enabled = true;
            lampGlow.transform.localScale = Vector3.one * (.38f + .1f * breathe);
            Camera cam = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : null;
            if (cam != null) lampGlow.transform.rotation = cam.transform.rotation;
            lampGlow.enabled = true;
        }

        // ---------------- 封线 ----------------
        /// <summary>
        /// 一条封线带：<paramref name="start"/> 到 <paramref name="end"/>（贴地），半宽 <paramref name="half"/>。
        /// <paramref name="charge"/> 是蓄力 0..1（朱砂漫到哪儿），<paramref name="firing"/> 时整条烧着，<paramref name="alpha"/> 是整体淡入淡出。
        /// 位置没变就只改颜色；半途被进站的车厢截短时才重铺。
        /// </summary>
        internal void Lane(int index, Vector3 start, Vector3 end, float half, float charge, bool firing, float alpha)
        {
            if (index < 0 || index >= LaneCount || !Ready()) return;
            Vector3 run = end - start;
            float reach = run.magnitude;
            if (reach < .1f || alpha <= .01f) { HideLane(index); return; }
            if (firing) charge = 1f;
            if (!laneUp[index] || laneFrom[index] != start || laneTo[index] != end)
            {
                lanes[index].Shape(start, run / reach, reach, half, null, !laneUp[index]);
                Slash(index, start + Vector3.up * Lift, run / reach, reach, half);
                laneFrom[index] = start;
                laneTo[index] = end;
            }
            if (!firing) laneFired[index] = Time.time;
            lanes[index].Charge(charge, alpha, Mathf.Clamp01((Time.time - laneFired[index]) / Cooling));
            BossRushGroundSheet s = slashes[index];
            Color paint = SlashTint.linear;
            for (int i = 0; i < SlashCount; i++)
            {
                paint.a = SlashInk * (.7f + .3f * Jitter(index, i, 2)) * BossRushInkLane.Drawn(charge, Mathf.Min(1f, SlashAt(i) / reach)) * alpha;
                for (int k = 0; k < 4; k++) s.Tints[i * 4 + k] = paint;
            }
            s.Recolor();
            if (!laneUp[index]) lanes[index].Shown = s.Shown = laneUp[index] = true;
        }

        /// <summary>第几笔斜杠离脚下多远：按米数定死，带子被截短时不跟着滑。</summary>
        private static float SlashAt(int i) { return SlashGap * (i + .65f); }

        /// <summary>每笔固定的一点参差（−1..1）：同一条带子从头到尾不抖。</summary>
        private static float Jitter(int index, int i, int salt) { return Mathf.Repeat(Mathf.Sin(i * 12.9898f + index * 4.137f + salt * 7.31f) * 43758.547f, 2f) - 1f; }

        private void Slash(int index, Vector3 start, Vector3 dir, float reach, float half)
        {
            BossRushGroundSheet s = slashes[index];
            for (int i = 0; i < SlashCount; i++)
            {
                float lean = SlashLean + 5f * Jitter(index, i, 0), long_ = half * (.80f + .06f * Jitter(index, i, 1)) / Mathf.Cos(lean * Mathf.Deg2Rad), at = SlashAt(i);
                Vector3 along = Quaternion.Euler(0f, 90f - lean, 0f) * dir * long_, thick = Vector3.Cross(Vector3.up, along).normalized * (SlashWidth * .5f), centre = start + dir * at;
                // 够不着的那几笔缩成一点，画不出来。
                if (at + long_ * Mathf.Sin(lean * Mathf.Deg2Rad) > reach - .1f) { along = thick = Vector3.zero; centre = start; }
                s.Points[i * 4] = centre - along - thick;
                s.Points[i * 4 + 1] = centre - along + thick;
                s.Points[i * 4 + 2] = centre + along - thick;
                s.Points[i * 4 + 3] = centre + along + thick;
            }
            s.Reshape();
        }

        private void HideLane(int index)
        {
            laneUp[index] = false;
            if (lanes[index] != null) lanes[index].Shown = false;
            if (slashes[index] != null) slashes[index].Shown = false;
        }

        internal void HideLanes()
        {
            if (!built) return;
            for (int i = 0; i < LaneCount; i++) HideLane(i);
        }

        /// <summary>一道曳光：从枪口到弹着点，<see cref="TracerLife"/> 后熄。轮流复用四根。</summary>
        internal void Tracer(Vector3 from, Vector3 to, float now)
        {
            if (!Ready()) return;
            LineRenderer line = tracers[nextTracer];
            tracerUntil[nextTracer] = now + TracerLife;
            nextTracer = (nextTracer + 1) % TracerCount;
            two[0] = from; two[1] = to;
            line.SetPositions(two);
            line.enabled = true;
        }

        /// <summary>枪口一闪：几颗加色亮点。</summary>
        internal void Muzzle(Vector3 at, Vector3 direction)
        {
            if (!Ready()) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < 3; i++)
            {
                p.position = at;
                p.velocity = (direction + UnityEngine.Random.insideUnitSphere * .35f) * UnityEngine.Random.Range(2.5f, 5f);
                p.startSize = UnityEngine.Random.Range(.08f, .16f);
                p.startLifetime = UnityEngine.Random.Range(.06f, .12f);
                p.startColor = TracerTint;
                embers.Emit(p, 1);
            }
        }

        // ---------------- 响墩 ----------------
        /// <summary>
        /// 一颗响墩：<paramref name="landed"/> 前是飞行中的红点（拖火星），之后贴地一圈红光，按 <paramref name="fuse"/>（0..1）越闪越快。
        /// </summary>
        internal void Cap(int index, Vector3 at, bool landed, float fuse, float time)
        {
            if (index < 0 || index >= CapCount || !Ready()) return;
            Transform t = caps[index];
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            SpriteRenderer sr = capGlow[index];
            if (!landed)
            {
                t.position = at;
                Camera cam = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : null;
                if (cam != null) t.rotation = cam.transform.rotation;
                t.localScale = Vector3.one * .32f;
                sr.color = Signal;
                Trail(at);
                return;
            }
            t.position = at + Vector3.up * (Lift + .02f);
            t.rotation = Quaternion.Euler(90f, 0f, 0f);
            // 引信越短闪得越快（约 3 Hz 涨到 12 Hz）：闪的圈数按引信进度累积，不按「时间 × 变化的频率」算。
            float cycles = fuse * (3.6f + 5.4f * fuse);
            float blink = .5f + .5f * Mathf.Sin(Mathf.PI * 2f * cycles);
            t.localScale = Vector3.one * Mathf.Lerp(.55f, .95f, blink);
            sr.color = new Color(Signal.r, Signal.g * (.7f + .6f * blink), Signal.b, .55f + .45f * blink);
            if (UnityEngine.Random.value < .35f + .5f * fuse) Spit(at);
        }

        internal void HideCap(int index)
        {
            if (index < 0 || index >= CapCount || !built || caps[index] == null) return;
            caps[index].gameObject.SetActive(false);
        }

        private void Trail(Vector3 at)
        {
            var p = new ParticleSystem.EmitParams();
            p.position = at + UnityEngine.Random.insideUnitSphere * .05f;
            p.velocity = UnityEngine.Random.insideUnitSphere * .4f;
            p.startSize = UnityEngine.Random.Range(.05f, .1f);
            p.startLifetime = UnityEngine.Random.Range(.25f, .4f);
            p.startColor = Hot;
            embers.Emit(p, 1);
        }

        private void Spit(Vector3 at)
        {
            var p = new ParticleSystem.EmitParams();
            p.position = at + Vector3.up * .08f;
            p.velocity = new Vector3(UnityEngine.Random.Range(-.6f, .6f), UnityEngine.Random.Range(1.2f, 2.4f), UnityEngine.Random.Range(-.6f, .6f));
            p.startSize = UnityEngine.Random.Range(.04f, .08f);
            p.startLifetime = UnityEngine.Random.Range(.2f, .35f);
            p.startColor = Amber;
            embers.Emit(p, 1);
        }

        /// <summary>出招中逐帧调：到点的曳光熄掉。</summary>
        internal void Tick(float now)
        {
            if (!built) return;
            for (int i = 0; i < TracerCount; i++)
                if (tracers[i] != null && tracers[i].enabled && now >= tracerUntil[i]) tracers[i].enabled = false;
        }

        /// <summary>收招：旗、封线、曳光、响墩全收（红灯另由调用方管）。</summary>
        internal void Clear()
        {
            Flag(false, 0f);
            HideLanes();
            if (!built) return;
            for (int i = 0; i < TracerCount; i++) if (tracers[i] != null) tracers[i].enabled = false;
            for (int i = 0; i < CapCount; i++) HideCap(i);
        }

        public void Dispose()
        {
            if (disposed) return;
            // 旗、带子、响墩与红灯当场收起；火星已经飞出去的照常落完再销毁，不在同一帧整团消失。
            Clear();
            Lamp(false, 0f);
            disposed = true;
            if (lamp != null) UnityEngine.Object.Destroy(lamp.gameObject);
            lamp = null;
            lampGlow = null;
            foreach (BossRushInkLane lane in lanes) if (lane != null) lane.Dispose();
            foreach (BossRushGroundSheet slash in slashes) if (slash != null) slash.Dispose();
            if (holder != null) BossRushFxKit.Release(holder, .2f, 1f, false);
            holder = null;
        }

        // ---------------- 程序化贴图 ----------------
        /// <summary>旗布：竖向几道布褶的明暗、外缘一圈收边，颜色走顶点色（红）。</summary>
        private static Texture2D ClothTexture()
        {
            if (clothTexture != null) return clothTexture;
            const int w = 32, h = 16;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            texture.name = "LastShiftChief_FlagCloth";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + .5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w;
                    float fold = .82f + .18f * Mathf.Sin(u * Mathf.PI * 5f + .6f);
                    float hem = Mathf.Min(Mathf.Min(u, 1f - u) * w, Mathf.Min(v, 1f - v) * h) < 1.2f ? .72f : 1f;
                    float alpha = Mathf.Clamp01(Mathf.Min(v, 1f - v) * h * .8f);
                    byte c = (byte)Mathf.RoundToInt(255f * fold * hem);
                    pixels[y * w + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            clothTexture = texture;
            return clothTexture;
        }

        /// <summary>Mod 卸载路径（LastShiftRuntimeModule.OnDestroy）：销毁旗布那张程序化贴图。材质归 BossRushFxMaterials。</summary>
        internal static void ResetStaticCaches()
        {
            if (clothTexture != null) UnityEngine.Object.Destroy(clothTexture);
            clothTexture = null;
        }
    }
}
