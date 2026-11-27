// ============================================================================
// ZhurongFlameFx.cs - 祝融喷火器的火焰表现：引火苗、喷流（白芯 / 火身 / 余烟 / 火星）、枪口火光、命中燎火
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
// 大型能量弹（熔金）换一套更白更金的配色、多一倍火星；瞄准时射程变长，出口速度跟着变快。
// 不喷的时候喷口只留一朵蓝芯引火苗和一盏很暗的灯：拿在手上就知道「它是活的」。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZhurongFlameFx
    {
        /// <summary>每颗喷流粒子的寿命（秒）。射程靠出口速度调，不靠寿命。</summary>
        private const float JetLife = 0.5f;
        /// <summary>喷流阻力：火出口快、到射程末端明显减速。</summary>
        private const float JetDrag = 1.4f;
        private const float HitInterval = 0.07f;

        private struct Palette
        {
            public Color CoreBirth, CoreMid, CoreEnd;
            public Color BodyBirth, BodyMid, BodyEnd;
            public Color Ember, EmberEnd;
            public Color Light;
            public float LightIntensity;
            public float EmberRate;
        }

        private static readonly Palette Cinnabar = new Palette
        {
            CoreBirth = new Color(1f, 0.95f, 0.8f, 1f), CoreMid = new Color(1f, 0.62f, 0.2f, 0.9f), CoreEnd = new Color(0.9f, 0.22f, 0.05f, 0f),
            BodyBirth = new Color(1f, 0.55f, 0.16f, 0.85f), BodyMid = new Color(0.92f, 0.3f, 0.07f, 0.7f), BodyEnd = new Color(0.45f, 0.08f, 0.03f, 0f),
            Ember = new Color(1f, 0.78f, 0.35f, 1f), EmberEnd = new Color(1f, 0.3f, 0.05f, 0f),
            Light = new Color(1f, 0.55f, 0.22f), LightIntensity = 2.6f, EmberRate = 26f
        };

        private static readonly Palette Molten = new Palette
        {
            CoreBirth = new Color(1f, 0.98f, 0.9f, 1f), CoreMid = new Color(1f, 0.76f, 0.3f, 0.95f), CoreEnd = new Color(0.95f, 0.3f, 0.06f, 0f),
            BodyBirth = new Color(1f, 0.68f, 0.24f, 0.9f), BodyMid = new Color(0.95f, 0.36f, 0.08f, 0.75f), BodyEnd = new Color(0.55f, 0.07f, 0.04f, 0f),
            Ember = new Color(1f, 0.9f, 0.55f, 1f), EmberEnd = new Color(1f, 0.42f, 0.08f, 0f),
            Light = new Color(1f, 0.66f, 0.3f), LightIntensity = 3.4f, EmberRate = 52f
        };

        private GameObject root;
        private Transform jetRoot;
        private ParticleSystem core;
        private ParticleSystem body;
        private ParticleSystem smoke;
        private ParticleSystem embers;
        private ParticleSystem pilot;
        private Light glow;
        private BossRushFxLightFade glowFade;
        private bool firing;
        private bool molten;
        private bool paletteApplied;
        private float nextHitTime;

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

            GameObject lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(jetRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.6f);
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

        private ParticleSystem CreateJetLayer(string name, BossRushParticleShape shape, BossRushFxBlend blend, float gain, int maxParticles)
        {
            Material material = BossRushFxKit.GetShapeMaterial(shape, blend, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, jetRoot, Vector3.zero, material, maxParticles, true);
            if (ps == null) return null;
            ParticleSystem.ShapeModule shapeModule = ps.shape;
            shapeModule.shapeType = ParticleSystemShapeType.Cone;
            shapeModule.radius = 0.04f;
            shapeModule.angle = 12f;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = new ParticleSystem.MinMaxCurve(1000f);
            limit.dampen = 0f;
            limit.drag = new ParticleSystem.MinMaxCurve(JetDrag);
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
            ps.Play(true);
            return ps;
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
            if (core != null)
            {
                ParticleSystem.ColorOverLifetimeModule color = core.colorOverLifetime;
                color.enabled = true;
                color.color = BossRushFxKit.FadeGradient(p.CoreBirth, p.CoreMid, p.CoreEnd, 0f);
            }
            if (body != null)
            {
                ParticleSystem.ColorOverLifetimeModule color = body.colorOverLifetime;
                color.enabled = true;
                color.color = BossRushFxKit.FadeGradient(p.BodyBirth, p.BodyMid, p.BodyEnd, 0.08f);
            }
            if (embers != null)
            {
                ParticleSystem.ColorOverLifetimeModule color = embers.colorOverLifetime;
                color.enabled = true;
                color.color = BossRushFxKit.FadeGradient(p.Ember, p.Ember, p.EmberEnd, 0f);
            }
            if (glow != null) glow.color = p.Light;
            molten = useMolten;
            paletteApplied = true;
        }

        /// <summary>每帧由运行时调：喷口位置朝向、是否在喷、弹种、射程（米）与扇面半角（度）。</summary>
        internal void Update(Vector3 muzzle, Vector3 aim, bool isFiring, bool useMolten, float range, float halfAngle)
        {
            if (root == null) return;
            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) return;
            jetRoot.position = muzzle;
            jetRoot.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);

            if (!paletteApplied || useMolten != molten) ApplyPalette(useMolten);

            // 出口速度由射程反推：距离 = v0 / d × (1 - e^(-d·T))，喷流在射程末端正好减速散开
            float speed = Mathf.Max(4f, range) * JetDrag / (1f - Mathf.Exp(-JetDrag * JetLife));
            float cone = Mathf.Clamp(halfAngle, 3f, 30f);
            SetJet(core, speed, cone * 0.6f);
            SetJet(body, speed * 0.92f, cone);
            SetJet(smoke, speed * 0.72f, cone * 1.1f);
            SetJet(embers, speed * 1.05f, cone * 1.3f);

            if (isFiring != firing) SetEmitting(isFiring);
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

        /// <summary>开喷第一下：喷口一团往前冲的火球。</summary>
        internal void PlayIgnite(Vector3 muzzle, Vector3 aim)
        {
            BossRushFxBurst spec = new BossRushFxBurst
            {
                Shape = BossRushParticleShape.Flame, Blend = BossRushFxBlend.Additive, Gain = BossRushFxKit.GainHot,
                Count = 9, SpeedMin = 2.5f, SpeedMax = 5.5f, SizeMin = 0.3f, SizeMax = 0.5f, LifeMin = 0.18f, LifeMax = 0.3f,
                Drag = 4f, GrowTo = 2.2f, FastGrow = true, Spin = 240f, Cone = 24f, Direction = aim, ShapeRadius = 0.05f,
                Core = new Color(1f, 0.97f, 0.85f, 1f), Main = new Color(1f, 0.6f, 0.2f, 0.9f), End = new Color(0.8f, 0.15f, 0.04f, 0f)
            };
            BossRushFxKit.PlayBurst(muzzle, spec);
        }

        /// <summary>松手：喷口吐一口残烟。</summary>
        internal void PlayCutoff(Vector3 muzzle, Vector3 aim)
        {
            BossRushFxBurst spec = new BossRushFxBurst
            {
                Shape = BossRushParticleShape.Wisp, Blend = BossRushFxBlend.Alpha, Gain = BossRushFxKit.GainSoft,
                Count = 5, SpeedMin = 0.4f, SpeedMax = 1.1f, SizeMin = 0.25f, SizeMax = 0.4f, LifeMin = 0.6f, LifeMax = 0.9f,
                Gravity = -0.2f, Drag = 2f, GrowTo = 2.6f, Spin = 60f, Cone = 30f, Direction = aim + Vector3.up * 0.4f, ShapeRadius = 0.05f,
                Core = new Color(0.32f, 0.28f, 0.25f, 0f), Main = new Color(0.24f, 0.21f, 0.19f, 0.4f), End = new Color(0.15f, 0.14f, 0.13f, 0f), FadeIn = 0.2f
            };
            BossRushFxKit.PlayBurst(muzzle, spec);
        }

        /// <summary>火打在敌人身上：几条往上舔的火舌和一撮火星。限频，五股火一起命中也只画一次。</summary>
        internal void PlayHit(Vector3 point)
        {
            float now = Time.time;
            if (now < nextHitTime) return;
            nextHitTime = now + HitInterval;
            Palette p = molten ? Molten : Cinnabar;
            BossRushFxBurst licks = new BossRushFxBurst
            {
                Shape = BossRushParticleShape.Flame, Blend = BossRushFxBlend.Additive, Gain = BossRushFxKit.GainBright,
                Count = 4, SpeedMin = 0.6f, SpeedMax = 1.5f, SizeMin = 0.3f, SizeMax = 0.5f, LifeMin = 0.3f, LifeMax = 0.5f,
                Gravity = -0.3f, Drag = 2.5f, GrowTo = 1.6f, Upward = true, ShapeRadius = 0.18f,
                Core = p.CoreBirth, Main = p.BodyBirth, End = p.BodyEnd, FadeIn = 0.1f
            };
            BossRushFxKit.PlayBurst(point, licks);
            BossRushFxBurst sparks = BossRushFxKit.Sparks(p.Ember, molten ? 8 : 5);
            BossRushFxKit.PlayBurst(point, sparks);
        }

        /// <summary>撤掉：停发射、灯淡出，已经喷出去的火走完寿命再整棵销毁。</summary>
        internal void Release()
        {
            GameObject old = root;
            root = null;
            core = body = smoke = embers = pilot = null;
            glow = null;
            glowFade = null;
            if (old != null) BossRushFxKit.Release(old, 0.25f, 2f, true);
        }
    }
}
