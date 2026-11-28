// ============================================================================
// ZhurongFlameFx.cs - 祝融喷火器的火焰表现：引火苗、喷流（白芯 / 火身 / 余烟 / 火星）、撞墙溅火、落地余火、枪口火光、命中燎火
// ============================================================================
// 只管画面，不碰伤害（伤害在官方 Projectile + ZhurongCombat）。全部由 ZhurongRuntime 持有：
// 主角拿在手上才建，离手 / 死亡 / 切图 / 宿主清理时 Release（发射器停发、已喷出的火走完寿命、灯淡出后整棵销毁）。
//
// 喷流分四层，各管一件事（廉价火焰的根因是「一层贴图又平又齐」）：
//   1. 白芯：加色热档、火舌形、尺寸小、出口白黄→橙，随机自转，看得出「喷口压着一股高温」；
//   2. 火身：加色亮档、更大、橙→深红，扇面跟着官方 ShotAngle（瞄准时官方减半，火舌自然收成一道）；
//   3. 余烟：普通混合、烟缕形，前三成透明、后段才浮出暗褐烟，向上飘，给火焰一个「烧完」的去处；
//   4. 火星：加色热档、拉伸光点，带重力往下落，只在喷的时候出。
// 粒子按「出口速度 + 阻力」走：寿命固定，出口速度由射程反推，火在射程末端正好减速散开，和判定的射程对得上。
// 火有落点：
//   - 每帧沿准星方向朝墙层打一条射线：前面有墙就把喷流收到墙面（火不穿墙），墙上溅开一簇顺墙铺的火舌；
//     官方火焰弹真打到墙时（ZhurongFlameProjectile 的撞墙转发体）也在那一点溅火，两路共用一个限频；
//   - 喷流尽头的地面上一直冒一小片余火，扫过去会在地上留一道很快熄掉的火痕。
// 灯跟着火走：开喷时从龙口往前推到火流三分之一处（不越过墙），照亮火下面的地，松手退回龙口。
// 一次性的火（开喷火球、松手残烟、命中燎火、撞墙溅火、落地余火）都由常驻的世界空间发射器 Emit，不逐次新建物体。
// 大型能量弹（熔金）换一套更白更金的配色、多一倍火星；瞄准时射程变长，出口速度跟着变快。
// 不喷的时候喷口只留一朵蓝芯引火苗和一盏很暗的灯：拿在手上就知道「它是活的」。
// 物理查询只在开喷时做：每帧至多两条射线（前方墙、落点地面）。
// ============================================================================

using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZhurongFlameFx
    {
        /// <summary>每颗喷流粒子的寿命（秒）。射程靠出口速度调，不靠寿命。</summary>
        private const float JetLife = 0.5f;
        /// <summary>喷流阻力：火出口快、到射程末端明显减速。</summary>
        private const float JetDrag = 1.4f;
        /// <summary>喷流最短的「射程」：贴着墙喷时火团在龙口前鼓起来，而不是缩成一点。</summary>
        private const float MinJetReach = 1.2f;
        private const float HitInterval = 0.07f;
        private const float SplashInterval = 0.06f;
        /// <summary>落地余火每秒冒几簇。</summary>
        private const float GroundFireRate = 26f;
        private const float GlowIdleZ = 0.6f;

        private struct Palette
        {
            public Color CoreBirth, CoreMid, CoreEnd;
            public Color BodyBirth, BodyMid, BodyEnd;
            public Color Ember, EmberEnd;
            public Color Light;
            public float LightIntensity;
            public float EmberRate;
            public int HitSparks;
        }

        private static readonly Palette Cinnabar = new Palette
        {
            CoreBirth = new Color(1f, 0.95f, 0.8f, 1f), CoreMid = new Color(1f, 0.62f, 0.2f, 0.9f), CoreEnd = new Color(0.9f, 0.22f, 0.05f, 0f),
            BodyBirth = new Color(1f, 0.55f, 0.16f, 0.85f), BodyMid = new Color(0.92f, 0.3f, 0.07f, 0.7f), BodyEnd = new Color(0.45f, 0.08f, 0.03f, 0f),
            Ember = new Color(1f, 0.78f, 0.35f, 1f), EmberEnd = new Color(1f, 0.3f, 0.05f, 0f),
            Light = new Color(1f, 0.55f, 0.22f), LightIntensity = 2.6f, EmberRate = 26f, HitSparks = 5
        };

        private static readonly Palette Molten = new Palette
        {
            CoreBirth = new Color(1f, 0.98f, 0.9f, 1f), CoreMid = new Color(1f, 0.76f, 0.3f, 0.95f), CoreEnd = new Color(0.95f, 0.3f, 0.06f, 0f),
            BodyBirth = new Color(1f, 0.68f, 0.24f, 0.9f), BodyMid = new Color(0.95f, 0.36f, 0.08f, 0.75f), BodyEnd = new Color(0.55f, 0.07f, 0.04f, 0f),
            Ember = new Color(1f, 0.9f, 0.55f, 1f), EmberEnd = new Color(1f, 0.42f, 0.08f, 0f),
            Light = new Color(1f, 0.66f, 0.3f), LightIntensity = 3.4f, EmberRate = 52f, HitSparks = 8
        };

        private GameObject root;
        private Transform jetRoot;
        private ParticleSystem core;
        private ParticleSystem body;
        private ParticleSystem smoke;
        private ParticleSystem embers;
        private ParticleSystem pilot;
        // 一次性的火：常驻世界空间发射器，按需 Emit
        private ParticleSystem ignite;
        private ParticleSystem puff;
        private ParticleSystem licks;
        private ParticleSystem sparks;
        private Light glow;
        private BossRushFxLightFade glowFade;
        private bool firing;
        private bool molten;
        private bool paletteApplied;
        private float nextHitTime;
        private float nextSplashTime;
        private float groundFireDebt;
        private float glowZ = GlowIdleZ;
        private int wallMask;
        private int groundMask;

        internal static ZhurongFlameFx Create(Transform parent)
        {
            ZhurongFlameFx fx = new ZhurongFlameFx();
            try
            {
                fx.Build(parent);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 火焰特效创建失败: " + e.Message);
                fx.Release();
                return null;
            }
        }

        private void Build(Transform parent)
        {
            root = new GameObject("Zhurong_FlameFx");
            if (parent != null) root.transform.SetParent(parent, false);
            jetRoot = new GameObject("Jet").transform;
            jetRoot.SetParent(root.transform, false);
            ResolveMasks();

            core = CreateJetLayer("Core", BossRushParticleShape.Flame, BossRushFxBlend.Additive, BossRushFxKit.GainHot, 90);
            body = CreateJetLayer("Body", BossRushParticleShape.Flame, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 70);
            smoke = CreateJetLayer("Smoke", BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 60);
            embers = CreateJetLayer("Embers", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot, 70);
            ConfigureCore();
            ConfigureBody();
            ConfigureSmoke();
            ConfigureEmbers();

            Material pilotMaterial = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Flame, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            pilot = BossRushFxKit.CreateEmitter("Pilot", jetRoot, Vector3.zero, pilotMaterial, 12, false);
            ConfigurePilot();

            // 一次性的火挂在 root 下（root 不转），全部世界空间，位置与速度逐颗给
            ignite = CreateOneShotLayer("Ignite", BossRushParticleShape.Flame, BossRushFxBlend.Additive, BossRushFxKit.GainHot, 27, 4f, 0f, 240f,
                new AnimationCurve(new Keyframe(0f, 1f, 0f, 3.1f), new Keyframe(1f, 2.2f, 0f, 0f)));
            puff = CreateOneShotLayer("Puff", BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 15, 2f, -0.2f, 60f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 2.6f));
            licks = CreateOneShotLayer("Licks", BossRushParticleShape.Flame, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 120, 2.5f, -0.3f, 160f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 1.6f));
            sparks = CreateOneShotLayer("Sparks", BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot, 72, 6f, 0.6f, 0f,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f));
            if (sparks != null)
            {
                ParticleSystemRenderer renderer = sparks.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                {
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.04f;
                    renderer.lengthScale = 1f;
                    renderer.cameraVelocityScale = 0f;
                }
            }
            if (puff != null)
            {
                ParticleSystem.ColorOverLifetimeModule color = puff.colorOverLifetime;
                color.enabled = true;
                color.color = BossRushFxKit.FadeGradient(new Color(0.32f, 0.28f, 0.25f, 0f), new Color(0.24f, 0.21f, 0.19f, 0.4f),
                    new Color(0.15f, 0.14f, 0.13f, 0f), 0.2f);
            }

            GameObject lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(jetRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, GlowIdleZ);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 6.5f;
            glow.shadows = LightShadows.None;
            glow.color = Cinnabar.Light;
            glowFade = BossRushFxLightFade.Attach(glow, 0.35f, 0.3f, 0f, 2.9f, 0.3f);

            ApplyPalette(false);
            SetEmitting(false);
            if (pilot != null) pilot.Play(true);
        }

        /// <summary>官方墙层 / 地面层；读不到时两者为 0，射线整段跳过（火照旧按射程喷，只是不收墙）。</summary>
        private void ResolveMasks()
        {
            try
            {
                if (GameplayDataSettings.Layers == null) return;
                wallMask = GameplayDataSettings.Layers.wallLayerMask.value;
                groundMask = GameplayDataSettings.Layers.groundLayerMask.value;
            }
            catch (Exception e)
            {
                wallMask = groundMask = 0;
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 读官方墙层失败，火焰不收墙: " + e.Message);
            }
        }

        private ParticleSystem CreateJetLayer(string name, BossRushParticleShape shape, BossRushFxBlend blend, float gain, int maxParticles)
        {
            Material material = BossRushFxKit.GetShapeMaterial(shape, blend, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, jetRoot, Vector3.zero, material, maxParticles, true);
            if (ps == null) return null;
            ParticleSystem.ShapeModule shapeModule = ps.shape;
            shapeModule.shapeType = ParticleSystemShapeType.Cone;
            shapeModule.radius = 0.04f;
            shapeModule.angle = 12f;
            SetDrag(ps, JetDrag);
            ps.Play(true);
            return ps;
        }

        /// <summary>按需 Emit 的世界空间发射器：零速率，寿命 / 尺寸 / 速度在 Emit 时逐颗给；阻力、重力、自转、尺寸曲线在这里定。</summary>
        private ParticleSystem CreateOneShotLayer(string name, BossRushParticleShape shape, BossRushFxBlend blend, float gain, int maxParticles,
            float drag, float gravity, float spinDegrees, AnimationCurve growth)
        {
            Material material = BossRushFxKit.GetShapeMaterial(shape, blend, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, root.transform, Vector3.zero, material, maxParticles, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = gravity;
            if (spinDegrees > 0f) SetSpin(ps, spinDegrees);
            SetGrowth(ps, growth);
            if (drag > 0f) SetDrag(ps, drag);
            ps.Play(true);
            return ps;
        }

        private static void SetDrag(ParticleSystem ps, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = new ParticleSystem.MinMaxCurve(1000f);
            limit.dampen = 0f;
            limit.drag = new ParticleSystem.MinMaxCurve(drag);
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        private static void SetSpin(ParticleSystem ps, float degreesPerSecond)
        {
            ParticleSystem.MainModule main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.RotationOverLifetimeModule rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            float radians = degreesPerSecond * Mathf.Deg2Rad;
            rotation.z = new ParticleSystem.MinMaxCurve(-radians, radians);
        }

        private static void SetGrowth(ParticleSystem ps, AnimationCurve curve)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private void ConfigureCore()
        {
            if (core == null) return;
            ParticleSystem.MainModule main = core.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(JetLife * 0.7f, JetLife * 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            SetSpin(core, 220f);
            SetGrowth(core, new AnimationCurve(new Keyframe(0f, 0.6f, 0f, 3.2f), new Keyframe(1f, 2.4f, 0f, 0f)));
        }

        private void ConfigureBody()
        {
            if (body == null) return;
            ParticleSystem.MainModule main = body.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(JetLife * 0.9f, JetLife * 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.56f);
            SetSpin(body, 160f);
            SetGrowth(body, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 3.6f), new Keyframe(1f, 3.1f, 0f, 0f)));
        }

        private void ConfigureSmoke()
        {
            if (smoke == null) return;
            ParticleSystem.MainModule main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(JetLife * 1.4f, JetLife * 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.75f);
            main.gravityModifier = -0.12f;
            SetSpin(smoke, 70f);
            SetGrowth(smoke, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 3.8f));
            ParticleSystem.ColorOverLifetimeModule color = smoke.colorOverLifetime;
            color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.3f, 0.2f, 0.14f), 0f), new GradientColorKey(new Color(0.16f, 0.13f, 0.11f), 0.6f), new GradientColorKey(new Color(0.12f, 0.11f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0f, 0.32f), new GradientAlphaKey(0.42f, 0.55f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private void ConfigureEmbers()
        {
            if (embers == null) return;
            ParticleSystem.MainModule main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(JetLife * 0.9f, JetLife * 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            main.gravityModifier = 0.35f;
            ParticleSystemRenderer renderer = embers.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 1f;
                renderer.cameraVelocityScale = 0f;
            }
        }

        private void ConfigurePilot()
        {
            if (pilot == null) return;
            ParticleSystem.MainModule main = pilot.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            ParticleSystem.ShapeModule shape = pilot.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.01f;
            ParticleSystem.EmissionModule emission = pilot.emission;
            emission.rateOverTime = 22f;
            SetGrowth(pilot, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f));
            ParticleSystem.ColorOverLifetimeModule color = pilot.colorOverLifetime;
            color.enabled = true;
            // 蓝白的根、橙色的尖：引火苗一眼就和喷出来的火分开
            color.color = BossRushFxKit.FadeGradient(new Color(0.6f, 0.78f, 1f, 0.9f), new Color(1f, 0.7f, 0.35f, 0.8f), new Color(1f, 0.35f, 0.1f, 0f), 0.15f);
        }

        private void ApplyPalette(bool useMolten)
        {
            Palette p = useMolten ? Molten : Cinnabar;
            SetGradient(core, BossRushFxKit.FadeGradient(p.CoreBirth, p.CoreMid, p.CoreEnd, 0f));
            SetGradient(body, BossRushFxKit.FadeGradient(p.BodyBirth, p.BodyMid, p.BodyEnd, 0.08f));
            SetGradient(embers, BossRushFxKit.FadeGradient(p.Ember, p.Ember, p.EmberEnd, 0f));
            SetGradient(ignite, BossRushFxKit.FadeGradient(p.CoreBirth, p.CoreMid, p.CoreEnd, 0f));
            SetGradient(licks, BossRushFxKit.FadeGradient(p.CoreBirth, p.BodyBirth, p.BodyEnd, 0.1f));
            SetGradient(sparks, BossRushFxKit.FadeGradient(Color.white, new Color(p.Ember.r, p.Ember.g, p.Ember.b, 0.9f),
                new Color(p.Ember.r * 0.6f, p.Ember.g * 0.6f, p.Ember.b * 0.6f, 0f), 0f));
            if (glow != null) glow.color = p.Light;
            molten = useMolten;
            paletteApplied = true;
        }

        private static void SetGradient(ParticleSystem ps, ParticleSystem.MinMaxGradient gradient)
        {
            if (ps == null) return;
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        /// <summary>每帧由运行时调：喷口位置朝向、是否在喷、弹种、射程（米）、扇面半角（度）与地面高度（主角脚下）。</summary>
        internal void Update(Vector3 muzzle, Vector3 aim, bool isFiring, bool useMolten, float range, float halfAngle, float groundY)
        {
            if (root == null) return;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) return;
            aim.Normalize();
            jetRoot.position = muzzle;
            jetRoot.rotation = Quaternion.LookRotation(aim, Vector3.up);

            if (!paletteApplied || useMolten != molten) ApplyPalette(useMolten);
            if (isFiring != firing) SetEmitting(isFiring);

            // 前面有墙就把火收到墙面：只在喷的时候打射线
            float reach = Mathf.Max(1f, range);
            RaycastHit wallHit = default(RaycastHit);
            bool blocked = firing && wallMask != 0
                && Physics.Raycast(muzzle, aim, out wallHit, reach, wallMask, QueryTriggerInteraction.Ignore);
            if (blocked) reach = wallHit.distance;

            // 出口速度由射程反推：距离 = v0 / d × (1 - e^(-d·T))，喷流在射程末端正好减速散开
            float speed = Mathf.Max(MinJetReach, reach) * JetDrag / (1f - Mathf.Exp(-JetDrag * JetLife));
            float cone = Mathf.Clamp(halfAngle, 3f, 30f);
            SetJet(core, speed, cone * 0.6f);
            SetJet(body, speed * 0.92f, cone);
            SetJet(smoke, speed * 0.72f, cone * 1.1f);
            SetJet(embers, speed * 1.05f, cone * 1.3f);

            float dt = Time.deltaTime;
            if (firing && dt > 0f)
            {
                if (blocked) PlaySplash(wallHit.point, wallHit.normal);
                EmitGroundFire(muzzle + aim * (blocked ? Mathf.Max(0.3f, reach - 0.35f) : reach * 0.9f), groundY, dt);
            }
            else
            {
                groundFireDebt = 0f;
            }

            // 灯跟着火往前推到三分之一处，不越过墙
            float glowTarget = firing ? Mathf.Clamp(reach * 0.35f, GlowIdleZ, Mathf.Max(GlowIdleZ, reach - 0.4f)) : GlowIdleZ;
            glowZ = Mathf.MoveTowards(glowZ, glowTarget, Mathf.Max(0f, dt) * (firing ? 14f : 8f));
            if (glow != null) glow.transform.localPosition = new Vector3(0f, 0f, glowZ);
            if (glowFade != null) glowFade.SetTarget(firing ? (molten ? Molten.LightIntensity : Cinnabar.LightIntensity) : 0.35f);
        }

        private static void SetJet(ParticleSystem ps, float speed, float cone)
        {
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.88f, speed);
            ParticleSystem.ShapeModule shape = ps.shape;
            if (!Mathf.Approximately(shape.angle, cone)) shape.angle = cone;
        }

        private void SetEmitting(bool on)
        {
            firing = on;
            Palette p = molten ? Molten : Cinnabar;
            SetRate(core, on ? 75f : 0f);
            SetRate(body, on ? 48f : 0f);
            SetRate(smoke, on ? 22f : 0f);
            SetRate(embers, on ? p.EmberRate : 0f);
            // 喷的时候引火苗被火吞掉，不另画
            SetRate(pilot, on ? 0f : 22f);
        }

        private static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
        }

        // ------------------------------------------------------------------
        // 一次性的火（常驻发射器 Emit，不新建物体）
        // ------------------------------------------------------------------

        /// <summary>开喷第一下：喷口一团往前冲的火球。</summary>
        internal void PlayIgnite(Vector3 muzzle, Vector3 aim)
        {
            if (ignite == null) return;
            Vector3 axis = Flat(aim);
            for (int i = 0; i < 9; i++)
            {
                Emit(ignite, muzzle + UnityEngine.Random.insideUnitSphere * 0.05f, RandomInCone(axis, 24f) * UnityEngine.Random.Range(2.5f, 5.5f),
                    UnityEngine.Random.Range(0.3f, 0.5f), UnityEngine.Random.Range(0.18f, 0.3f));
            }
        }

        /// <summary>松手：喷口吐一口残烟，往上飘。</summary>
        internal void PlayCutoff(Vector3 muzzle, Vector3 aim)
        {
            if (puff == null) return;
            Vector3 axis = (Flat(aim) + Vector3.up * 0.4f).normalized;
            for (int i = 0; i < 5; i++)
            {
                Emit(puff, muzzle + UnityEngine.Random.insideUnitSphere * 0.05f, RandomInCone(axis, 30f) * UnityEngine.Random.Range(0.4f, 1.1f),
                    UnityEngine.Random.Range(0.25f, 0.4f), UnityEngine.Random.Range(0.6f, 0.9f));
            }
        }

        /// <summary>火打在敌人身上：几条往上舔的火舌和一撮火星。限频，五股火一起命中也只画一次。</summary>
        internal void PlayHit(Vector3 point)
        {
            float now = Time.time;
            if (now < nextHitTime) return;
            nextHitTime = now + HitInterval;
            Palette p = molten ? Molten : Cinnabar;
            for (int i = 0; i < 4 && licks != null; i++)
            {
                Vector3 offset = UnityEngine.Random.insideUnitSphere * 0.18f;
                offset.y = Mathf.Abs(offset.y);
                Vector3 velocity = UnityEngine.Random.insideUnitSphere * 0.4f + Vector3.up * UnityEngine.Random.Range(0.6f, 1.5f);
                Emit(licks, point + offset, velocity, UnityEngine.Random.Range(0.3f, 0.5f), UnityEngine.Random.Range(0.3f, 0.5f));
            }
            EmitSparks(point, Vector3.zero, p.HitSparks);
        }

        /// <summary>
        /// 火撞在墙上：火舌顺着墙面往两边、往上铺开，迸几颗火星。射线收墙与官方火焰弹真撞墙（转发体）共用一个限频。
        /// </summary>
        internal void PlaySplash(Vector3 point, Vector3 normal)
        {
            float now = Time.time;
            if (now < nextSplashTime || licks == null) return;
            nextSplashTime = now + SplashInterval;
            Vector3 n = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(Vector3.up, n);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
            side.Normalize();
            Vector3 origin = point + n * 0.12f;
            for (int i = 0; i < 5; i++)
            {
                float along = UnityEngine.Random.Range(-1f, 1f);
                Vector3 velocity = side * (along * UnityEngine.Random.Range(1.2f, 2.6f)) + Vector3.up * UnityEngine.Random.Range(0.3f, 1.2f)
                    + n * UnityEngine.Random.Range(0.15f, 0.5f);
                Emit(licks, origin + side * (along * 0.15f), velocity, UnityEngine.Random.Range(0.32f, 0.55f), UnityEngine.Random.Range(0.28f, 0.45f));
            }
            EmitSparks(origin, n, 3);
        }

        /// <summary>喷流尽头的地上冒余火：按 dt 累计，每秒约 <see cref="GroundFireRate"/> 簇；往下找不到地（悬空、崖边）就不冒。</summary>
        private void EmitGroundFire(Vector3 end, float groundY, float dt)
        {
            if (licks == null) return;
            groundFireDebt += GroundFireRate * dt;
            if (groundFireDebt < 1f) return;
            float y = groundY;
            if (groundMask != 0 || wallMask != 0)
            {
                RaycastHit floor;
                if (!Physics.Raycast(new Vector3(end.x, groundY + 1.5f, end.z), Vector3.down, out floor, 4f, groundMask | wallMask, QueryTriggerInteraction.Ignore))
                {
                    groundFireDebt = 0f;
                    return;
                }
                y = floor.point.y;
            }
            int count = Mathf.Min(4, (int)groundFireDebt);
            groundFireDebt -= count;
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = UnityEngine.Random.insideUnitCircle * 0.55f;
                Vector3 position = new Vector3(end.x + spread.x, y + 0.08f, end.z + spread.y);
                Vector3 velocity = new Vector3(spread.x * 0.5f, UnityEngine.Random.Range(0.4f, 0.95f), spread.y * 0.5f);
                Emit(licks, position, velocity, UnityEngine.Random.Range(0.22f, 0.4f), UnityEngine.Random.Range(0.35f, 0.6f));
            }
        }

        private void EmitSparks(Vector3 point, Vector3 bias, int count)
        {
            if (sparks == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = (UnityEngine.Random.onUnitSphere + bias * 0.8f).normalized * UnityEngine.Random.Range(4f, 7f);
                Emit(sparks, point + UnityEngine.Random.insideUnitSphere * 0.1f, velocity, UnityEngine.Random.Range(0.05f, 0.08f),
                    UnityEngine.Random.Range(0.18f, 0.3f));
            }
        }

        private static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float life)
        {
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
            emit.position = position;
            emit.velocity = velocity;
            emit.startSize = size;
            emit.startLifetime = life;
            emit.startColor = Color.white;
            ps.Emit(emit, 1);
        }

        private static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        }

        /// <summary>以 axis 为轴、半顶角 halfAngleDegrees 的圆锥里随机取一个单位方向。</summary>
        private static Vector3 RandomInCone(Vector3 axis, float halfAngleDegrees)
        {
            Vector2 d = UnityEngine.Random.insideUnitCircle * Mathf.Tan(halfAngleDegrees * Mathf.Deg2Rad);
            return (Quaternion.LookRotation(axis, Vector3.up) * new Vector3(d.x, d.y, 1f)).normalized;
        }

        /// <summary>撤掉：停发射、灯淡出，已经喷出去的火走完寿命再整棵销毁。</summary>
        internal void Release()
        {
            GameObject old = root;
            root = null;
            core = body = smoke = embers = pilot = null;
            ignite = puff = licks = sparks = null;
            glow = null;
            glowFade = null;
            if (old != null) BossRushFxKit.Release(old, 0.25f, 2f, true);
        }
    }
}
