using System;
using System.IO;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 直线重击的地面表现（道钉工的「甩锤」在用；判定在出招的那一方，这里一行不碰）：一条直道，三段演完——
    /// 起：真实范围先铺一层淡墨，三笔鎏金飞白把外沿写出来，朱砂从中线往两边漫，前锋最浓、身后留淡，漫到金边就是要落了；
    /// 承：冲击沿范围推过去，碎石翻起、尘土贴地滚；
    /// 收：地上留一笔飞白似的干痕，两秒多淡尽。
    /// 前半段的画法在 <see cref="BossRushInkLane"/>；这里再加一张干痕网格和两只发射器（碎石是真石头模型，会翻滚、有明暗），建一次反复用，不按帧建对象；
    /// 没人出招时整套停用，<see cref="Update"/> 也不跑。
    /// </summary>
    internal sealed class EnemyStrikeMark : MonoBehaviour
    {
        private const int StoneCap = 72, DustCap = 30;
        private const float ScarSeconds = 2.4f, FadeSeconds = .35f;
        /// <summary>官方单次音效的发声体留多久（最长的一条两秒出头）。</summary>
        private const float CueSeconds = 3f;
        /// <summary>碎石的模型（借尸潮首领的碎石块）；没装那个内容包就退回程序薄片。</summary>
        private const string StoneFile = "Assets/ZombieMode/BossGear/chunk_rock.brcm";

        private RaidHalfCover.GroundProbe ground;
        private BossRushInkLane lane;
        private BossRushGroundSheet scar;
        private ParticleSystem stones, dust;
        private Color stoneTint, dustTint, wash;
        private float charged, scarFrom = -1f, fadeFrom = -1f;
        private bool telegraph, rocks;
        /// <summary>粒子尺寸 × 模型自身尺寸 = 实际大小：先把模型的最长边折成 1 米。</summary>
        private float stoneUnit = 1f;

        /// <summary>有没有在演（含干痕淡出）。</summary>
        internal bool Busy { get { return telegraph || scarFrom >= 0f || fadeFrom >= 0f; } }

        /// <summary>
        /// 进图读条时调：在地底下把一整招空走一遍就销毁，代码编译、材质、贴图和碎石模型（那张图自己占着整趟的租约）都落在读条里，
        /// 第一次落锤不再多花十几毫秒。没预热成只是第一下慢一点，绝不能连累刷怪，所以整段兜住。
        /// </summary>
        internal static void Preload()
        {
            EnemyStrikeMark mark = null;
            try
            {
                mark = Create(null, null, Color.white, Color.white);
                if (mark == null) return;
                Vector3 nowhere = Vector3.down * 500f;
                mark.Lane(nowhere, Vector3.forward, 1f, .5f);
                mark.Charge(1f);
                mark.Strike();
                mark.Kick(nowhere, Vector3.forward, .1f, 1, true);
            }
            catch (Exception e) { ModBehaviour.DevLog("[EnemyStrike] 重击预警没预热成：" + e.Message); }
            finally { if (mark != null) Destroy(mark.gameObject); }
        }

        internal static EnemyStrikeMark Create(Transform root, RaidHalfCover.GroundProbe probe, Color stone, Color dustColor)
        {
            var go = new GameObject("EnemyStrikeMark");
            if (root != null) go.transform.SetParent(root, false);
            var mark = go.AddComponent<EnemyStrikeMark>();
            mark.enabled = false;
            mark.ground = probe;
            mark.stoneTint = stone;
            mark.dustTint = dustColor;
            try { mark.Build(); return mark; }
            catch (Exception e)
            {
                Debug.LogWarning("[EnemyStrike] 重击预警不可用（这一招不出）：" + e.Message);
                Destroy(go);
                return null;
            }
        }

        private void Build()
        {
            int order = SkyIslandGroundRing.SortingOrder;
            wash = BossRushInkLane.Wash.linear;
            lane = new BossRushInkLane(transform, order);
            scar = BossRushInkLane.Painted(transform, "Scar", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, 1, BossRushInkLane.Rows, 3, order - 9, new Rect(.05f, .39f, .88f, .255f));
            Material mist = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            Material shard = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            stones = BossRushFxKit.CreateEmitter("Stones", transform, Vector3.zero, shard, StoneCap, true);
            if (stones == null) throw new InvalidOperationException("碎石发射器不可用");
            Shape(stones, 2.6f, .35f, 0f);
            UseRocks();
            if (mist == null) return;
            dust = BossRushFxKit.CreateEmitter("Dust", transform, Vector3.zero, mist, DustCap, true);
            if (dust == null) return;
            Shape(dust, -.03f, 1.9f, 2.4f);
            ParticleSystem.MainModule main = dust.main;
            main.startColor = dustTint;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        /// <summary>碎石换成真的石头块：不透明、吃场景光，三个轴都在转。网格要留着 CPU 顶点，粒子系统才画得出来。</summary>
        private void UseRocks()
        {
            var renderer = stones.GetComponent<ParticleSystemRenderer>();
            GameObject template;
            try { template = BestiaryBodyAssets.AcquireColliderFile(StoneFile); }
            catch (Exception e) { ModBehaviour.DevLog("[EnemyStrike] 碎石模型不可用，改用薄片：" + e.Message); return; }
            rocks = true;
            MeshFilter rock = template.GetComponentInChildren<MeshFilter>(true);
            Vector3 extent = rock.sharedMesh.bounds.size;
            stoneUnit = 1f / Mathf.Max(.01f, Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z)));
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = rock.sharedMesh;
            renderer.sharedMaterial = rock.GetComponent<MeshRenderer>().sharedMaterial;
            ParticleSystem.MainModule main = stones.main;
            main.startRotation3D = true;
            ParticleSystem.RotationOverLifetimeModule spin = stones.rotationOverLifetime;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
        }

        private void OnDestroy()
        {
            if (lane != null) lane.Dispose();
            if (scar != null) scar.Dispose();
            if (rocks) { rocks = false; BestiaryBodyAssets.Release(); }
        }

        private static void Shape(ParticleSystem ps, float gravity, float growTo, float drag)
        {
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false; // 只用 Emit(EmitParams) 逐粒发
            ParticleSystem.ColorOverLifetimeModule colors = ps.colorOverLifetime;
            colors.enabled = true;
            colors.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), drag > 0f ? .15f : 0f);
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, drag > 0f ? .55f : 1f, 1f, growTo));
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = drag > 0f ? new ParticleSystem.MinMaxCurve(-.4f, .4f) : new ParticleSystem.MinMaxCurve(-7f, 7f);
            if (drag > 0f)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = drag;
                limit.dampen = 0f;
            }
            ps.Play();
        }

        // ---------------- 起 ----------------
        /// <summary>一条直道：从 <paramref name="origin"/> 沿 <paramref name="dir"/> 走 <paramref name="length"/> 米，半宽 <paramref name="half"/>。</summary>
        internal void Lane(Vector3 origin, Vector3 dir, float length, float half)
        {
            lane.Shape(origin, dir, length, half, ground, true);
            Array.Copy(lane.Grid, scar.Points, lane.Grid.Length);
            scar.Reshape();
            telegraph = true;
            scarFrom = fadeFrom = -1f;
            scar.Shown = false;
            Charge(0f);
            lane.Shown = true;
            enabled = true;
        }

        /// <summary>蓄力进度 0→1：墨底先到，金边一笔写出来，朱砂从中线漫到边。</summary>
        internal void Charge(float k)
        {
            if (!telegraph) return;
            charged = k;
            lane.Charge(k, 1f);
        }

        // ---------------- 承与收 ----------------
        /// <summary>落下：预警收掉，留一笔干痕。</summary>
        internal void Strike()
        {
            if (!telegraph) return;
            telegraph = false;
            charged = 1f;
            fadeFrom = scarFrom = Time.time;
            Score(1f);
            scar.Shown = true;
        }

        /// <summary>没打出来：预警静静淡掉，不留痕。</summary>
        internal void Withdraw()
        {
            if (!telegraph) return;
            telegraph = false;
            fadeFrom = Time.time;
        }

        /// <summary>干痕还剩几成。</summary>
        private void Score(float left)
        {
            Color c = wash;
            c.a = .7f * left;
            scar.Fill(c);
        }

        /// <summary>冲击走到这里：翻起几颗碎石、滚起一团尘。<paramref name="flow"/> 是往前推的方向（带力度）。</summary>
        internal void Kick(Vector3 at, Vector3 flow, float spread, int stoneCount, bool withDust)
        {
            at = BossRushInkLane.OnGround(at, ground);
            Vector3 side = Vector3.Cross(Vector3.up, flow.sqrMagnitude > .01f ? flow.normalized : Vector3.forward);
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < stoneCount; i++)
            {
                float lateral = UnityEngine.Random.Range(-spread, spread);
                emit.position = at + side * lateral;
                emit.velocity = flow * UnityEngine.Random.Range(.35f, 1f) + side * (lateral * 1.4f) + Vector3.up * UnityEngine.Random.Range(2.6f, 5.2f);
                emit.startSize = (rocks ? UnityEngine.Random.Range(.1f, .3f) : UnityEngine.Random.Range(.16f, .38f)) * stoneUnit;
                emit.startLifetime = UnityEngine.Random.Range(.45f, .8f);
                emit.startColor = Color.Lerp(stoneTint, BossRushInkLane.Wash, UnityEngine.Random.Range(0f, .3f));
                if (rocks) emit.rotation3D = UnityEngine.Random.insideUnitSphere * 360f;
                else emit.rotation = UnityEngine.Random.Range(0f, 360f);
                stones.Emit(emit, 1);
            }
            if (!withDust || dust == null) return;
            // 大团朝镜头挪开半个身位再放，不会被地面齐齐切掉一截。
            BossSignatureFx.Billow(dust, at + Vector3.up * .25f + side * UnityEngine.Random.Range(-spread * .5f, spread * .5f),
                flow * .55f + Vector3.up * UnityEngine.Random.Range(.4f, .9f), UnityEngine.Random.Range(1.2f, 2f), UnityEngine.Random.Range(.8f, 1.25f));
        }

        private void Update()
        {
            float now = Time.time;
            if (fadeFrom >= 0f)
            {
                float left = 1f - (now - fadeFrom) / FadeSeconds;
                if (left <= 0f)
                {
                    fadeFrom = -1f;
                    lane.Shown = false;
                }
                else lane.Charge(charged, left);
            }
            if (scarFrom >= 0f)
            {
                float age = (now - scarFrom) / ScarSeconds;
                if (age >= 1f) { scarFrom = -1f; scar.Shown = false; }
                else Score(1f - BossRushUI.SmoothStep(age));
            }
            if (!Busy) enabled = false;
        }

        /// <summary>在某处放一段 Mod 自带录音（Assets/Sounds 下的相对路径）；放不出来同一段只记一次警告，招式照常。</summary>
        internal static void Sound(string relative, Vector3 at, float keepSeconds)
        {
            GameObject emitter = null;
            try
            {
                string path = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Sounds", relative);
                if (!BossRushOfficialAudio.HasPostCustomSfx) throw new InvalidOperationException("官方音效入口缺失");
                if (!File.Exists(path)) throw new FileNotFoundException("音效未部署");
                emitter = new GameObject("BossRush_EnemySfx");
                emitter.transform.position = at;
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, emitter, false, out instance, out error)) throw error ?? new InvalidOperationException("播放失败");
                Destroy(emitter, keepSeconds);
            }
            catch (Exception e)
            {
                if (emitter != null) Destroy(emitter);
                ModBehaviour.CriticalLog("enemy-sfx-" + relative, "[EnemyStrike] 音效不可用（招式照常）" + relative + "：" + e.Message);
            }
        }

        /// <summary>
        /// 传得远的响动（汽笛、哨子、船笛）该放在哪：官方的自定义音效 19 米外就没声，所以顺着真方向挪到主角跟前几米，方向不变、越远越轻。
        /// 曲线和岚君同一条：10 米外比贴身轻 5 分贝，一百米外也只轻 10 分贝。
        /// </summary>
        internal static Vector3 Carry(Vector3 at, Vector3 ear)
        {
            Vector3 way = at - ear;
            float far = way.magnitude;
            return far < 0.05f ? at : ear + way * (StormLordRules.Hear(far) / far);
        }

        /// <summary>在某处放一声官方音效（FMOD 事件名，不带 event:/）。volume 只压音量，不改音高；放不出来同一条只记一次警告，招式照常。</summary>
        internal static void Cue(string official, Vector3 at, float volume = 1f)
        {
            GameObject emitter = null;
            try
            {
                if (!BossRushOfficialAudio.HasPost) throw new InvalidOperationException("官方音效入口缺失");
                emitter = new GameObject("BossRush_EnemyCue");
                emitter.transform.position = at;
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPost(official, emitter, out instance, out error)) throw error ?? new InvalidOperationException("播放失败");
                if (instance == null) throw new InvalidOperationException("官方没有这一条");
                if (volume < 1f) BossRushOfficialAudio.TrySetEventVolume(instance, volume, out error);
                Destroy(emitter, CueSeconds);
            }
            catch (Exception e)
            {
                if (emitter != null) Destroy(emitter);
                ModBehaviour.CriticalLog("enemy-cue-" + official, "[EnemyStrike] 官方音效不可用（招式照常）" + official + "：" + e.Message);
            }
        }

        /// <summary>放一段官方的循环音效，到点收尾：官方自己的组件随物体销毁淡出。</summary>
        internal static void Buzz(string official, Vector3 at, float seconds)
        {
            var emitter = new GameObject("BossRush_EnemyCue");
            emitter.transform.position = at;
            emitter.AddComponent<LoopSoundWithObject>().sfx = official;
            Destroy(emitter, seconds);
        }

        /// <summary>重家伙砸在地上：一圈冲击、往下一震、一声真录的撞击。不走 BestiaryHitFeel.PlayLanding：那里配的是磬声，铁砸地不是这个声。</summary>
        internal static void Crash(Vector3 at, float radius, string official, float volume)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            BestiaryFxRingWave.Launch(at, Mathf.Max(radius, BestiaryHitFx.ImpactHeavy), BestiaryFxStyle.Slam);
            BestiaryHitFx.Shake(BestiaryHitTier.Medium, at, Vector3.down, main != null ? main.transform.position : at, Time.time);
            Cue(official, at, volume);
        }
    }

    /// <summary>一张图的重击表现池：同时最多两处在演，借不到就这一招先不出（同一时刻只演一件事）。归那张图的刷怪 owner，随它收走。</summary>
    internal sealed class EnemyStrikeMarkPool : IDisposable
    {
        private const int Size = 2;
        private readonly EnemyStrikeMark[] marks = new EnemyStrikeMark[Size];
        private readonly Transform root;
        private readonly RaidHalfCover.GroundProbe ground;
        private readonly Color stone, dust;
        private bool broken, closed;

        internal EnemyStrikeMarkPool(Transform root, RaidHalfCover.GroundProbe ground, Color stone, Color dust)
        {
            this.root = root; this.ground = ground; this.stone = stone; this.dust = dust;
        }

        internal EnemyStrikeMark Rent()
        {
            if (broken || closed || root == null) return null;
            for (int i = 0; i < Size; i++)
            {
                if (marks[i] == null)
                {
                    marks[i] = EnemyStrikeMark.Create(root, ground, stone, dust);
                    if (marks[i] == null) broken = true;
                    return marks[i];
                }
                if (!marks[i].Busy) return marks[i];
            }
            return null;
        }

        public void Dispose()
        {
            closed = true;
            for (int i = 0; i < Size; i++)
            {
                if (marks[i] != null) UnityEngine.Object.Destroy(marks[i].gameObject);
                marks[i] = null;
            }
        }
    }
}
