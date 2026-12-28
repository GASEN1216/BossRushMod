// ============================================================================
// StormLordArena.cs - 岚君走到哪带到哪的那些：落着的雨、暗下来的天、甩下来的大件、立在附近的纸月亮、镜头
// ============================================================================
// 没有场地：没有墙，不认哪块地方。owner 是 StormLord：开打时建，收场或换关时 Close（幂等），借来的镜头远近、碰撞、灯一样不留。
//   大件（StormLordDebris）是真掩体：落稳才有碰撞，挡人、挡子弹、挡雨；场上最多三件，被爪子碰到就碎。
//   纸月亮架在三脚架上，立在开打的地方附近一块空地：点亮一次，龙会放下一切飞过去，愣着看（每场一次）。
//   暗场是罩在镜头前的一片墨，中间留一块圆的亮处，亮处的边就是判定的边。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using Duckov.Weathers;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>甩下来的一件东西。</summary>
    internal sealed class StormLordDebris
    {
        internal readonly GameObject Go;
        internal readonly Vector3 Size;
        internal Vector3 At;
        internal float Yaw;
        internal bool Down;
        private BoxCollider box;
        private readonly bool leased;

        internal StormLordDebris(GameObject go, Vector3 size, bool leased) { Go = go; Size = size; this.leased = leased; }

        internal float Reach { get { return Mathf.Max(Size.x, Size.z) * 0.5f; } }

        internal void Carry(Vector3 at, Quaternion turn) { if (Go != null) Go.transform.SetPositionAndRotation(at, turn); }

        internal void Settle(Vector3 at, float yaw)
        {
            At = at;
            Yaw = yaw;
            Down = true;
            Carry(at, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>人不在里面了才变实。</summary>
        internal void Firm(Vector3 feet)
        {
            if (!Down || box != null || Go == null) return;
            Vector3 p = Quaternion.Euler(0f, -Yaw, 0f) * (feet - At);
            if (Mathf.Abs(p.x) < Size.x * 0.5f + 0.5f && Mathf.Abs(p.z) < Size.z * 0.5f + 0.5f) return;
            var block = new GameObject("Block") { layer = StormLordBody.FirstLayer(GameplayDataSettings.Layers.wallLayerMask.value) };
            block.transform.SetParent(Go.transform, false);
            block.transform.SetPositionAndRotation(At + Vector3.up * (Size.y * 0.5f), Quaternion.Euler(0f, Yaw, 0f));
            box = block.AddComponent<BoxCollider>();
            Vector3 lossy = block.transform.lossyScale;
            box.size = new Vector3(Size.x / lossy.x, Size.y / lossy.y, Size.z / lossy.z);
        }

        /// <summary>雨沿 dir 横着来，这一点有没有躲在它后面。</summary>
        internal bool Covers(Vector3 at, Vector3 dir)
        {
            if (!Down) return false;
            Vector3 d = Quaternion.Euler(0f, -Yaw, 0f) * dir;
            float half = Mathf.Abs(d.z) * Size.x * 0.5f + Mathf.Abs(d.x) * Size.z * 0.5f;
            float deep = Mathf.Abs(d.x) * Size.x * 0.5f + Mathf.Abs(d.z) * Size.z * 0.5f;
            return StormLordRules.Sheltered(at.x, at.z, dir.x, dir.z, At.x, At.z, half, deep);
        }

        internal void Destroy()
        {
            Down = false;
            if (Go != null) UnityEngine.Object.Destroy(Go);
            if (leased) BestiaryBodyAssets.Release();
        }
    }

    internal sealed class StormLordArena
    {
        /// <summary>望月川现成的东西，按顺序轮着甩：吊在门机上的铁箱、渡船；都不在就用片场的运输箱。</summary>
        private static readonly string[] Wrecks = { "Movers/gantry_box", "Movers/ferry" };
        private const string Crate = MoonwatchModels.Folder + "mw_wooden_transport_crate.brcm", PaperMoon = MoonwatchModels.Folder + "mw_paper_moon.brcm", Tripod = MoonwatchModels.Folder + "mw_ir_tripod_emitter.brcm";
        private const float MoonHigh = 2.7f;
        private Vector3 moonAt;
        private float moonNext;

        private StormLord lord;
        private readonly GameObject root;
        internal readonly List<StormLordDebris> Debris = new List<StormLordDebris>();
        private readonly StormLordDark dark;
        private ParticleSystem dust, grit, rain;
        private Transform moon;
        private GameObject moonStand;
        private Light moonGlow;
        private bool moonLeased, tripodLeased, moonLit, closed;
        private float moonAge, rainWanted = 1f, rainNow, zoom, zoomWanted, homeFov, homeAds;
        private GameCamera camera;
        private int thrown;
        private float lampsWanted, lampsOut, lampsNext;
        private Transform stage;

        internal bool MoonLit { get { return moonLit; } }
        internal bool Owns(Transform t) { return root != null && t.IsChildOf(root.transform); }
        internal Vector3 MoonPoint { get { return moonAt + Vector3.up * MoonHigh; } }

        internal StormLordArena(Transform stage)
        {
            this.stage = stage;
            root = new GameObject("BossRush_StormLordArena");
            dark = new StormLordDark(root.transform);
            Safe("rain", BuildRain);
            root.SetActive(false);
        }

        internal void Open(StormLord owner)
        {
            lord = owner;
            root.transform.position = lord.PlayerAt;
            root.SetActive(true);
            if (rain != null) rain.Play(true);
            Safe("smoke", ClearSmoke);
        }

        private static void Safe(string what, Action build)
        {
            try { build(); }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 场子缺一样 " + what + ": " + e.Message); }
        }

        // ---------------- 每帧 ----------------

        internal void Step(float now, float dt)
        {
            if (closed) return;
            Vector3 feet = lord.PlayerAt;
            for (int i = Debris.Count - 1; i >= 0; i--)
            {
                if (StormBossActor.Flat(Debris[i].At - feet).sqrMagnitude > StormLordRules.DebrisFar * StormLordRules.DebrisFar) Clear(i);
                else Debris[i].Firm(feet);
            }
            Sweep(now, false);
            Wake(dt);
            if (moon == null && lord.Fighting && now >= moonNext) { moonNext = now + 1f; TryMoon(); }
            Rain(feet, dt);
            Glow(dt);
            Lens(dt);
            Lamps(now, dt);
        }

        /// <summary>这一帧暗到几成。</summary>
        internal void Late() { if (!closed) dark.Place(); }

        // ---------------- 大件 ----------------

        internal StormLordDebris Lift()
        {
            Vector3 size;
            GameObject go = null;
            for (int i = 0; i < Wrecks.Length && go == null; i++)
            {
                Transform from = stage != null ? stage.Find(Wrecks[(thrown + i) % Wrecks.Length]) : null;
                if (from != null) go = Copy(from);
            }
            bool leased = false;
            if (go == null)
            {
                go = UnityEngine.Object.Instantiate(BestiaryBodyAssets.AcquireFile(Crate));
                leased = true;
            }
            thrown++;
            go.name = "BossRush_StormLordWreck" + thrown;
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            size = Fit(go, 3.1f + 0.5f * (thrown % 3));
            go.SetActive(true);
            return new StormLordDebris(go, size, leased);
        }

        /// <summary>只抄看得见的：网格和材质，不抄碰撞、交互和脚本。</summary>
        private static GameObject Copy(Transform from)
        {
            var go = new GameObject("Wreck");
            int parts = 0;
            foreach (MeshRenderer r in from.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || r.isPartOfStaticBatch) continue;
                Transform t = new GameObject(r.name).transform;
                t.SetParent(go.transform, false);
                t.localPosition = from.InverseTransformPoint(r.transform.position);
                t.localRotation = Quaternion.Inverse(from.rotation) * r.transform.rotation;
                t.localScale = r.transform.lossyScale;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                MeshRenderer copy = t.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                parts++;
            }
            if (parts > 0) return go;
            UnityEngine.Object.Destroy(go);
            return null;
        }

        /// <summary>缩放到最长边 longest 米，底面落在原点；返回实际大小。</summary>
        internal static Vector3 Fit(GameObject go, float longest)
        {
            Bounds b;
            if (!Measure(go, out b)) return Vector3.one * longest;
            float k = longest / Mathf.Max(0.05f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            for (int i = 0; i < go.transform.childCount; i++)
            {
                Transform t = go.transform.GetChild(i);
                t.localPosition = (t.localPosition - new Vector3(b.center.x, b.min.y, b.center.z)) * k;
                t.localScale *= k;
            }
            return b.size * k;
        }

        private static bool Measure(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                Bounds m = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? 1f : -1f, (i & 2) == 0 ? 1f : -1f, (i & 4) == 0 ? 1f : -1f));
                    p = go.transform.InverseTransformPoint(r.transform.TransformPoint(p));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return any;
        }

        /// <summary>断招时从尾巴上掉下去的那件：落到地上再收。</summary>
        internal void Discard(StormLordDebris wreck, float seconds) { falling.Add(wreck); fallUntil.Add(Time.time + seconds); }

        private readonly List<StormLordDebris> falling = new List<StormLordDebris>();
        private readonly List<float> fallUntil = new List<float>();

        private void Sweep(float now, bool all)
        {
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                if (!all && now < fallUntil[i]) continue;
                falling[i].Destroy();
                falling.RemoveAt(i);
                fallUntil.RemoveAt(i);
            }
        }

        /// <summary>落点离场上别的件太近就挪开一点。</summary>
        internal Vector3 Apart(Vector3 at)
        {
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < Debris.Count; i++)
                {
                    Vector3 d = StormBossActor.Flat(at - Debris[i].At);
                    if (d.magnitude >= StormLordRules.DebrisSpacing) continue;
                    at = Debris[i].At + (d.sqrMagnitude > 0.01f ? d.normalized : lord.Side) * StormLordRules.DebrisSpacing;
                }
            return lord.Floor(at);
        }

        internal bool Sheltered(Vector3 at, Vector3 dir)
        {
            for (int i = 0; i < Debris.Count; i++) if (Debris[i].Covers(at, dir)) return true;
            return false;
        }

        /// <summary>主角身边 far 米里有几件。</summary>
        internal int Near(float far)
        {
            int n = 0;
            for (int i = 0; i < Debris.Count; i++) if (StormBossActor.Flat(Debris[i].At - lord.PlayerAt).sqrMagnitude < far * far) n++;
            return n;
        }

        /// <summary>添一件；多出来就把离主角最远的旧的那件弄碎。</summary>
        internal void Add(StormLordDebris wreck)
        {
            if (Debris.Count >= StormLordRules.MaxDebris)
            {
                int far = 0;
                for (int i = 1; i < Debris.Count; i++)
                    if (StormBossActor.Flat(Debris[i].At - lord.PlayerAt).sqrMagnitude > StormBossActor.Flat(Debris[far].At - lord.PlayerAt).sqrMagnitude) far = i;
                Shatter(far);
            }
            Debris.Add(wreck);
        }

        private void Clear(int i)
        {
            Debris[i].Destroy();
            Debris.RemoveAt(i);
        }

        /// <summary>离 center 不到 reach 米的件当场碎开。</summary>
        internal void ShatterRound(Vector3 center, float reach)
        {
            for (int i = Debris.Count - 1; i >= 0; i--)
                if (StormBossActor.Flat(Debris[i].At - center).magnitude < reach + Debris[i].Reach) Shatter(i);
        }

        /// <summary>从 from 起、朝 dir 的一条道上，near 到 far 米、半宽 half 米里的件当场碎开。</summary>
        internal void ShatterAlong(Vector3 from, Vector3 dir, float near, float far, float half)
        {
            for (int i = Debris.Count - 1; i >= 0; i--)
            {
                StormLordDebris d = Debris[i];
                float along, across;
                StormLordRules.Project(d.At.x, d.At.z, from.x, from.z, dir.x, dir.z, out along, out across);
                if (Mathf.Abs(across) < half + d.Reach * 0.8f && along > near - d.Reach && along < far + d.Reach) Shatter(i);
            }
        }

        private void Shatter(int i)
        {
            StormLordDebris d = Debris[i];
            Vector3 at = d.At + Vector3.up * (d.Size.y * 0.5f);
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Dust(new Color(0.36f, 0.33f, 0.3f), 26));
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(BossSignatureFx.Gold, 18));
            StormFx.Thud(d.At, 3f, BossSignatureFx.Ember, 0.45f, null);
            lord.Sound.Play(StormCue.Crumble, d.At);
            Clear(i);
        }

        private float scatterNext = -1.1f;

        /// <summary>打赢以后，它盘到头顶、快要散成风的时候，场上的大件一件接一件碎掉，赶在胜利的曲子起头之前响完；散成风那一下纸月亮收走。都留到收场才拆的话，几只大箱子会在眼前一帧里没掉。since 从散成风那一刻算起，之前是负的。</summary>
        internal void Scatter(float since)
        {
            if (Debris.Count > 0)
            {
                if (since < scatterNext) return;
                scatterNext = since + 0.16f;
                Shatter(Debris.Count - 1);
                return;
            }
            if (moon == null || since < 0f) return;
            BossRushFxKit.PlayBurst(MoonPoint, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 3f, 0.35f));
            ReturnMoon();
        }

        // ---------------- 雨和它带起来的风 ----------------

        private void BuildRain()
        {
            dust = StormFx.Puffs(root.transform, "Downwash", new Color(0.44f, 0.45f, 0.44f), 0.4f, 1.9f, 90, 1);
            grit = StormFx.Sparks(root.transform, BossSignatureFx.MoonWhite, 160, 0.2f, 0.08f);
            Material streak = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            rain = BossRushFxKit.CreateEmitter("StormRain", root.transform, Vector3.zero, streak, 340, true);
            if (rain == null) return;
            BossSignatureFx.Tint(rain, new Color(0.72f, 0.8f, 0.88f, 0.5f), new Color(0.72f, 0.8f, 0.88f, 0.5f), new Color(0.72f, 0.8f, 0.88f, 0f), 0.05f);
            ParticleSystemRenderer look = rain.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.035f;
            look.lengthScale = 1f;
        }

        private float washDebt, rainDebt;

        /// <summary>它贴着地飞过的地方，灰和水沫被翅膀压着往两边跑。</summary>
        private void Wake(float dt)
        {
            StormLordBody body = lord.Body;
            if (dust == null || body.Veil || body.Speed < 6f) return;
            Vector3 ground = lord.Floor(body.Joint);
            float near = 1f - Mathf.Clamp01((body.Joint.y - ground.y - 1.5f) / 4.5f);
            washDebt += dt * 46f * near * Mathf.Clamp01(body.Speed / 14f);
            Vector3 side = StormFx.Side(StormBossActor.Flat(lord.Heading).normalized);
            while (washDebt >= 1f)
            {
                washDebt -= 1f;
                float s = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                Vector3 at = ground + side * (s * StormFx.Rnd(0.6f, 4f)) + Vector3.up * 0.3f, away = side * (s * StormFx.Rnd(3f, 7f)) + lord.Heading * StormFx.Rnd(1f, 4f);
                StormFx.Lay(dust, at, away + Vector3.up * 0.7f, StormFx.Rnd(1f, 2f), StormFx.Rnd(0.6f, 1.1f));
                BossSignatureFx.Put(grit, at, away * 1.8f + Vector3.up * StormFx.Rnd(0.5f, 2.5f), StormFx.Rnd(0.03f, 0.07f), 0.5f);
            }
        }

        /// <summary>雨下多大（0 停住，1 照常）：悬雨那一招会让它停在半空。</summary>
        private readonly List<ParticleSystem> smoke = new List<ParticleSystem>();

        /// <summary>风暴天官方那团紫烟贴着地走，会盖住地上的记号：开场让它散掉，收场再还回去。官方只调它喷得多快，不碰这个开关。</summary>
        private void ClearSmoke()
        {
            GameCamera now = GameCamera.Instance;
            if (now == null) return;
            foreach (WeatherFxControl fx in now.GetComponentsInChildren<WeatherFxControl>(true))
            {
                if (fx.rainyFxParticles == null || (fx.targetWeather != Weather.Stormy_I && fx.targetWeather != Weather.Stormy_II)) continue;
                foreach (ParticleSystem p in fx.rainyFxParticles)
                {
                    if (p == null || !p.emission.enabled) continue;
                    ParticleSystem.EmissionModule jet = p.emission;
                    jet.enabled = false;
                    smoke.Add(p);
                }
            }
        }

        private void ReturnSmoke()
        {
            for (int i = 0; i < smoke.Count; i++)
            {
                if (smoke[i] == null) continue;
                ParticleSystem.EmissionModule jet = smoke[i].emission;
                jet.enabled = true;
            }
            smoke.Clear();
        }

        internal void Pour(float level) { rainWanted = Mathf.Clamp01(level); }

        private void Rain(Vector3 feet, float dt)
        {
            rainNow = Mathf.MoveTowards(rainNow, lord.Fighting ? rainWanted : 0f, dt * 2.5f);
            rainWanted = 1f;
            rainDebt += dt * 210f * rainNow;
            while (rainDebt >= 1f)
            {
                rainDebt -= 1f;
                Vector3 at = feet + new Vector3(StormFx.Rnd(-17f, 17f), StormFx.Rnd(7f, 12f), StormFx.Rnd(-11f, 17f));
                BossSignatureFx.Put(rain, at, new Vector3(-2.4f, -26f, -1f), StormFx.Rnd(0.025f, 0.05f), 0.42f);
            }
        }

        // ---------------- 纸月亮 ----------------

        /// <summary>立到一半出了错就整套拆掉，过几秒重来：别留一个点不亮的空架子。</summary>
        private void TryMoon()
        {
            try { StandMoon(); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormLord] [WARNING] 纸月亮没立起来: " + e.Message);
                ReturnMoon();
                moonNext = Time.time + 5f;
            }
        }

        private void ReturnMoon()
        {
            if (moonStand != null) UnityEngine.Object.Destroy(moonStand);
            moonStand = null;
            moon = null;
            moonGlow = null;
            if (moonLeased) { moonLeased = false; BestiaryBodyAssets.Release(); }
            if (tripodLeased) { tripodLeased = false; BestiaryBodyAssets.Release(); }
        }

        /// <summary>在主角附近找一块空的平地，把月亮立起来；这会儿找不到就过一秒再找。</summary>
        private void StandMoon()
        {
            Vector3 feet = lord.PlayerAt, at = Vector3.zero;
            int walls = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.halfObsticleLayer.value;
            bool found = false;
            float turn = StormFx.Rnd(0f, 360f);
            for (int i = 0; i < 12 && !found; i++)
            {
                at = lord.Floor(feet + StormFx.Dir(turn + i * 30f) * (8.5f + i % 3));
                if (Mathf.Abs(at.y - feet.y) > 1f || Physics.CheckCapsule(at + Vector3.up * 0.9f, at + Vector3.up * 2.4f, 0.8f, walls, QueryTriggerInteraction.Ignore)) continue;
                found = !Physics.Linecast(feet + Vector3.up * 0.8f, at + Vector3.up * 0.8f, walls, QueryTriggerInteraction.Ignore);
            }
            if (!found) return;
            moonAt = at;
            moonStand = new GameObject("PaperMoonStand");
            moonStand.transform.SetParent(root.transform, false);
            GameObject body = UnityEngine.Object.Instantiate(BestiaryBodyAssets.AcquireFile(PaperMoon));
            moonLeased = true;
            moon = body.transform;
            moon.name = "PaperMoon";
            moon.SetParent(moonStand.transform, false);
            Vector3 size = Fit(body, 1.5f);
            float yaw = Quaternion.LookRotation(StormBossActor.Flat(feet - at)).eulerAngles.y;
            moon.SetPositionAndRotation(MoonPoint - Vector3.up * (size.y * 0.5f), Quaternion.Euler(0f, yaw, 0f));
            body.SetActive(true);
            GameObject legs = UnityEngine.Object.Instantiate(BestiaryBodyAssets.AcquireFile(Tripod));
            tripodLeased = true;
            legs.name = "Tripod";
            legs.transform.SetParent(moonStand.transform, false);
            Vector3 stand = Fit(legs, 1f);
            legs.transform.localScale = Vector3.one * ((MoonHigh - size.y * 0.42f) / Mathf.Max(0.2f, stand.y));
            legs.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            legs.SetActive(true);
            moonGlow = BossSignatureFx.Lamp(moonStand.transform, moonStand.transform.InverseTransformPoint(MoonPoint), new Color(1f, 0.93f, 0.74f), 9f);
            Transform mark = new GameObject("StormLordMoon").transform;
            mark.SetParent(moonStand.transform, false);
            mark.position = at + Vector3.up * 0.2f + (feet - at).normalized * 0.7f;
            MoonwatchDevices.Bind(mark, 0.8f, () => L10n.T("点亮纸月亮", "Light the paper moon"), () => lord.Fighting && !moonLit, LightMoon);
        }

        internal void LightMoon()
        {
            if (moonLit || closed) return;
            moonLit = true;
            moonAge = 0f;
            lord.Sound.Play(StormCue.Lantern, MoonPoint);
            BossRushFxKit.PlayBurst(MoonPoint, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 5f, 0.35f));
            lord.Stare();
        }

        private void Glow(float dt)
        {
            if (moonGlow == null) return;
            if (!moonLit) { moonGlow.intensity = 0.7f; return; }   // 没点亮也透一点光，远远看得见
            moonAge += dt;
            float on = BossSignatureFx.EaseOut(moonAge / 0.4f), off = 1f - 0.6f * BossSignatureFx.Smooth((moonAge - StormLordRules.StareSeconds) / 2f);
            moonGlow.intensity = 5f * on * off * (0.93f + 0.07f * Mathf.Sin(moonAge * 9f));
        }

        // ---------------- 镜头与天色 ----------------

        /// <summary>登场、必杀、收场拉远：1 是远三成；不说就按平时那一档。</summary>
        internal void Pull(float level) { zoomWanted = Mathf.Clamp01(level); }

        /// <summary>天暗到几成，中间留一块多大的亮处（半径 ≤ 0 就是整片均匀地暗）。</summary>
        internal void Dim(float level, Vector3 center, float radius) { dark.Show(level, center, radius); }

        /// <summary>望月坝顶那排路灯灭到第几成（在别处打就看不见）：0 全亮，1 全灭，由西往东一盏一盏来；停喂就由东往西亮回来。四下的风雨声跟着压下去。</summary>
        internal void Hush(float level) { lampsWanted = Mathf.Clamp01(level); lord.Sound.Hush(lampsWanted); }

        private void Lamps(float now, float dt)
        {
            lampsOut = Mathf.MoveTowards(lampsOut, lampsWanted, dt * 0.8f);
            lampsWanted = 0f;
            if (lampsOut <= 0f || now < lampsNext) return;
            lampsNext = now + 0.2f;
            for (int i = 0; i < MoonwatchNightLamps.Crest; i++) MoonwatchNightLamps.Hush(i, 1f - Mathf.Clamp01(lampsOut * MoonwatchNightLamps.Crest - i));
        }

        private void Lens(float dt)
        {
            zoom = Mathf.MoveTowards(zoom, zoomWanted, dt * 0.9f);
            zoomWanted = lord.Fighting ? 0.5f : 0f;   // 平时也略远一点，盘旋的那几圈才装得进画面
            GameCamera now = GameCamera.Instance;
            if (camera == null && zoom > 0f && now != null)
            {
                camera = now;
                homeFov = now.defaultFOV;
                homeAds = now.adsFOV;
            }
            if (camera == null) return;
            float k = 1f + 0.3f * BossSignatureFx.Smooth(zoom);
            camera.defaultFOV = homeFov * k;
            camera.adsFOV = homeAds * k;
            if (zoom <= 0f) camera = null;
        }

        private void ReturnLens()
        {
            if (camera == null) return;
            camera.defaultFOV = homeFov;
            camera.adsFOV = homeAds;
            camera = null;
        }

        internal void Close()
        {
            if (closed) return;
            closed = true;
            ReturnLens();
            ReturnSmoke();
            dark.Close();
            for (int i = 0; i < Debris.Count; i++) Debris[i].Destroy();
            Debris.Clear();
            Sweep(0f, true);
            ReturnMoon();
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }

    /// <summary>罩在镜头前的一片墨，中间留一个圆洞：洞边就是地上那个圆投到画面里的样子。</summary>
    internal sealed class StormLordDark
    {
        private const int Around = 56, Rings = 4;
        /// <summary>这张墨压在别的特效上面；要透出来的（必杀前的朱砂眼光）得再往上排。</summary>
        internal const int Order = 40;
        private readonly GameObject go;
        private readonly Mesh mesh;
        private readonly Vector3[] at = new Vector3[(Around + 1) * Rings];
        private readonly Color32[] tint = new Color32[(Around + 1) * Rings];
        private float level, wanted, radius = 200f;
        private Camera lens;
        private bool listening;
        private Vector3 center;

        internal StormLordDark(Transform parent)
        {
            Material material = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture);
            go = new GameObject("StormLordDark");
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "BossRush_StormLordDark" };
            mesh.MarkDynamic();
            var index = new int[Around * (Rings - 1) * 6];
            int n = 0;
            for (int r = 0; r < Rings - 1; r++)
                for (int i = 0; i < Around; i++)
                {
                    int a = r * (Around + 1) + i, b = a + Around + 1;
                    index[n++] = a; index[n++] = b; index[n++] = a + 1;
                    index[n++] = a + 1; index[n++] = b; index[n++] = b + 1;
                }
            mesh.vertices = at;
            mesh.uv = new Vector2[at.Length];
            mesh.colors32 = tint;
            mesh.triangles = index;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.sortingOrder = Order;
            go.SetActive(false);
        }

        internal void Show(float to, Vector3 where, float open)
        {
            if (radius > 0f && open <= 0f && level > 0.03f) { wanted = 0f; return; }   // 中间那块亮处还没散：先带着它退干净再换成整片，不然人脚下会黑一下
            wanted = Mathf.Clamp01(to);
            center = where;
            radius = open;
        }

        internal void Place()
        {
            level = Mathf.MoveTowards(level, wanted, Time.deltaTime * (wanted > level ? 1.6f : 4.5f));
            wanted = 0f;
            GameCamera view = GameCamera.Instance;
            lens = view != null ? view.renderCamera : null;
            bool on = level > 0.005f && lens != null && mesh != null;
            if (go.activeSelf != on) go.SetActive(on);
            Listen(on);
        }

        private void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            if (on) RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            else RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        /// <summary>
        /// 要画了才摆：这张墨离镜头不到一米，照上一刻的镜头摆，镜头挪半步地上的圆就偏出去好几米。
        /// </summary>
        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (mesh == null || lens == null || camera != lens) return;
            Transform eye = lens.transform;
            float depth = lens.nearClipPlane + 0.6f;
            bool hole = radius > 0f;
            Vector3 c = Flatten(eye, center, depth);
            float full = 1f + level;
            Color ink = new Color(0.02f, 0.025f, 0.04f, 1f);
            byte deep = (byte)(255f * Mathf.Clamp01(level * 0.94f)), soft = (byte)(255f * Mathf.Clamp01(level * 0.6f));
            for (int i = 0; i <= Around; i++)
            {
                float a = i * Mathf.PI * 2f / Around;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 rim = hole ? Flatten(eye, center + dir * radius, depth) : c;
                Vector3 mid = hole ? Flatten(eye, center + dir * (radius * 1.16f + 0.35f), depth) : c;
                Vector3 outward = Flatten(eye, center + dir * (hole ? radius + 4f : 4f), depth) - c;
                outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector3.up;
                Set(0, i, rim, ink, hole ? (byte)0 : deep);
                Set(1, i, Vector3.Lerp(rim, mid, 0.5f), ink, hole ? soft : deep);
                Set(2, i, mid, ink, deep);
                Set(3, i, c + outward * (depth * 3f * full), ink, deep);
            }
            go.transform.SetPositionAndRotation(eye.position, eye.rotation);
            mesh.vertices = at;
            mesh.colors32 = tint;
            mesh.bounds = new Bounds(Vector3.forward * depth, Vector3.one * 60f);
        }

        /// <summary>世界里的一点投到镜头前 depth 米的那张纸上（镜头的局部坐标）。</summary>
        private static Vector3 Flatten(Transform eye, Vector3 world, float depth)
        {
            Vector3 p = Quaternion.Inverse(eye.rotation) * (world - eye.position);
            return p * (depth / Mathf.Max(0.5f, p.z));
        }

        private void Set(int ring, int i, Vector3 p, Color ink, byte alpha)
        {
            int n = ring * (Around + 1) + i;
            at[n] = p;
            tint[n] = new Color32((byte)(ink.r * 255f), (byte)(ink.g * 255f), (byte)(ink.b * 255f), alpha);
        }

        internal void Close()
        {
            Listen(false);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
        }
    }
}
