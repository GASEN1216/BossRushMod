// ============================================================================
// ZhurongFlameFx.cs - 祝融喷火器的火焰表现：火身、火芯、余烟、喷口热点、引火苗、火星、开喷火球、松手残烟、命中燎火、撞墙溅火、落地余火
// ============================================================================
// 只管画面，不碰伤害（伤害在官方 Projectile + ZhurongCombat）。全部由 ZhurongRuntime 持有：
// 主角拿在手上才建，离手 / 死亡 / 切图 / 宿主清理时 Release（发射器停发、已喷出的火走完寿命、灯淡出后整棵销毁）。
// 联机时队友喷的火另由 ZhurongPeerFlame（同在 ZhurongRuntime.cs）各持一份，他开喷才建，停喷几秒后撤。
//
// 2026-11-29 第二轮（owner 实机截图：火看着喷到了敌人，实际没打到；「不依赖游戏已有的火焰粒子，做得更像喷火器，要最像的」）：
//   1. 火全部换成 Mod 自己的程序化序列帧（ZhurongFlameTextures：火团 16 帧、烟团 16 帧），不再借官方火球 / 燃烧火焰 / 火星材质；
//      火团用预乘混合（BossRushFxBlend.Premultiplied）：同一颗粒子亮芯发光、焦边挡光，顶点色把亮度压到 0 就从火变成烟，
//      所以火流前段是白黄的高压燃料、中段橙红翻滚、尾段发暗成烟，像真的喷火器那样「烧完的燃料变成黑烟」。
//   2. 「看着打到了、其实没打到」的根因：上一版画面按「出口速度 + 阻力」走，阻力在 Unity 里不是按指数衰减，
//      火实际飞出射程的四成多；火团又大，往上飘、带噪声扰动，看着比判定远一截、宽一截。改成：
//      - 速度曲线写死：限速模块 dampen = 1、上限 = 出口速度 × S(τ)，S(τ) = 0.06 + 0.94 ×（1 − τ）²（先猛后缓），
//        粒子每帧被压到这条曲线上，走多远由「出口速度 × 寿命 × 曲线面积」算得出来，不再依赖阻力怎么实现；
//      - 判定子弹以弹速匀速飞，T = 射程 ÷ 弹速 时到射程尽头；火身寿命 L = T ÷ FrontTau（FrontTau 是走完全程九成的时刻），
//        火身全程 = 射程 × 0.9，于是 T 时刻火身中心在射程八成一处，加上火团自身半径，可见火头正好落在射程上；
//      - 可见扇面只取判定扇面的 0.66（火芯 0.18），火团自身宽度补满其余：看得见火的地方都在判定扇面里；
//      - 火身 / 火芯不加噪声扰动、不往上飘，烟另走一层。
//   3. 发射走粒子系统自己的发射（rateOverTime，喷口跟着枪动）：Unity 对一帧内出生的粒子按出生时刻补位，不会一帧一团成串珠。
//   4. 贴墙：火身分左中右三段，分别用限长射线收在墙前，出口速度不变。墙面溅火只取官方火焰弹的真实撞点。
//
// 火流分三层喷流 + 一次性的火：
//   火身：铺满可见扇面（竖直方向压扁成扇），出生小、沿速度拉长，越往前越大（最后约 1.75 米一团），
//         亮度 0～0.4 寿命满亮、0.62 处一半、0.8 处只剩一成（变成焦黑的烟团），挡光 0.42 左右；
//   火芯：窄（扇面 0.18）、亮（材质 2 倍）、只走射程一半，是喷口压出来的一股白黄燃料；
//   余烟：火流后半段冒出来，往上、往外飘、越来越大，深褐色，挡光为主；
//   火星（从火流后半段飘起、又短又慢）、喷口热点（白热光团一闪一闪）、引火苗（不喷时喷口一朵小火）；
//   开喷火球、松手残烟、命中燎火、撞墙溅火、落地余火都由常驻的世界空间发射器 Emit，不逐次新建物体。
// 两盏灯跟着火走：喷口灯开喷时推到火流三成五处，火头灯落在八成五处照亮落火的地面；都带火焰式闪烁，都不越过墙。
// 大型能量弹（熔金）：材质更亮（火身 1.6 倍、火芯 2.6 倍），火星多一倍，灯更亮；瞄准时射程变长，火飞得更久。
// 枪身上的烟、火星和暖光与焚天龙铳同一套（ZhurongRuntime 绑定时复制带火 AK-47 的枪身特效），不在这里。
// 拿到手上先建轻量喷口光与点火发射器，首发立即可见；贴图逐行生成、单独上传，完整粒子层分批接上。
// 开喷时每帧最多三条限长射线；地火按采样推进，落地点由有界的地面射线确认。
// ============================================================================

using System;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZhurongFlameFx
    {
        /// <summary>速度曲线 S(τ) = SpeedFloor + (1 − SpeedFloor)(1 − τ)²：出口最快，到寿命尽头只剩出口的 6%。</summary>
        private const float SpeedFloor = 0.06f;
        /// <summary>∫₀¹ S(τ) dτ：以出口速度 v₀ 活满寿命 L，一共走 v₀ × L × CurveArea。</summary>
        private const float CurveArea = SpeedFloor + (1f - SpeedFloor) / 3f;
        /// <summary>判定子弹到射程尽头的那一刻，火身走完了自己全程的几成。</summary>
        private const float FrontFraction = 0.9f;
        /// <summary>火身全程 = 射程的几成（火团自身半径补上其余）。</summary>
        private const float BodyReach = 0.9f;
        /// <summary>火芯全程 = 射程的几成。</summary>
        private const float CoreReach = 0.5f;
        /// <summary>可见扇面 = 判定扇面半角的几倍（火团自身宽度补满其余）。</summary>
        private const float BodyConeScale = 0.66f;
        private const float CoreConeScale = 0.18f;
        /// <summary>竖直方向的散开（度）：喷火器的火流是一道扁扇，不是圆锥。</summary>
        private const float BodyVerticalDegrees = 3f;
        private const float CoreVerticalDegrees = 1.5f;
        private const float BodyRate = 320f;
        private const float CoreRate = 280f;
        private const float SmokeRate = 34f;
        /// <summary>飞到射程的时间上下限（秒）：弹速被别的系统改得很极端时，火也不会快成一闪或慢成一摊。</summary>
        private const float MinTravelTime = 0.18f;
        private const float MaxTravelTime = 0.9f;
        private const int BodySectorCount = 3;
        private const float MinimumVisualLifetime = 0.005f;
        private const float JetFps = 20f;
        private const float SmokeFps = 14f;
        private const float LickFps = 24f;
        private const float HitInterval = 0.07f;
        private const float SplashInterval = 0.06f;
        /// <summary>落地余火每秒冒几簇。</summary>
        private const float GroundFireRate = 26f;
        private const float GlowIdleZ = 0.6f;

        /// <summary>火身走完全程 <see cref="FrontFraction"/> 的时刻（按寿命归一化，约 0.634）。</summary>
        private static readonly float FrontTau = SolveFrontTau(FrontFraction);

        // 顶点色的亮度 / 挡光包络（时间, 值）成对；亮度是线性空间的倍数，写进渐变前换成 sRGB
        private static readonly float[] BodyBrightness = { 0f, 1f, 0.4f, 0.9f, 0.62f, 0.5f, 0.8f, 0.12f, 1f, 0f };
        private static readonly float[] BodyAlpha = { 0f, 0f, 0.05f, 0.42f, 0.55f, 0.42f, 0.85f, 0.44f, 1f, 0f };
        private static readonly float[] CoreBrightness = { 0f, 1f, 0.7f, 0.85f, 1f, 0f };
        private static readonly float[] CoreAlpha = { 0f, 0f, 0.06f, 0.25f, 0.7f, 0.25f, 1f, 0f };
        private static readonly float[] SmokeBrightness = { 0f, 0f, 0.15f, 1f, 0.6f, 0.8f, 1f, 0f };
        private static readonly float[] SmokeAlpha = { 0f, 0f, 0.15f, 0.6f, 0.6f, 0.48f, 1f, 0f };
        private static readonly float[] PuffAlpha = { 0f, 0f, 0.15f, 0.45f, 0.6f, 0.36f, 1f, 0f };
        private static readonly float[] LickBrightness = { 0f, 1f, 0.5f, 0.9f, 0.8f, 0.35f, 1f, 0f };
        private static readonly float[] LickAlpha = { 0f, 0f, 0.12f, 0.5f, 0.6f, 0.45f, 1f, 0f };
        private static readonly float[] IgniteBrightness = { 0f, 1f, 0.6f, 0.8f, 1f, 0f };
        private static readonly float[] IgniteAlpha = { 0f, 0f, 0.08f, 0.45f, 0.6f, 0.4f, 1f, 0f };
        private static readonly Color ColdIgniteTint = new Color(1f, 0.36f, 0.085f, 1f);
        private static readonly float[] PilotBrightness = { 0f, 1f, 0.6f, 0.7f, 1f, 0f };
        private static readonly float[] PilotAlpha = { 0f, 0f, 0.15f, 0.3f, 1f, 0f };
        /// <summary>烟的颜色（线性）：深褐，几乎不发光，主要是挡光。</summary>
        private static readonly Color SmokeTone = new Color(0.05f, 0.042f, 0.036f, 1f);

        private struct Palette
        {
            public float BodyGain, CoreGain, LickGain;
            public Color Ember, EmberEnd;
            public Color FlareBirth, FlareMid, FlareEnd;
            public Color Light;
            public float LightIntensity;
            public float FrontLightIntensity;
            public float EmberRate;
            public float FlareSize;
            public int HitSparks;
        }

        // 火的颜色在贴图里（温度色表），这里只定材质亮度倍数、火星 / 热点 / 灯的颜色
        private static readonly Palette Cinnabar = new Palette
        {
            BodyGain = 1.25f, CoreGain = 2f, LickGain = 1.6f,
            Ember = new Color(1f, 0.78f, 0.35f, 1f), EmberEnd = new Color(1f, 0.3f, 0.05f, 0f),
            FlareBirth = new Color(1f, 0.95f, 0.85f, 0.75f), FlareMid = new Color(1f, 0.72f, 0.45f, 0.5f), FlareEnd = new Color(1f, 0.38f, 0.16f, 0f),
            Light = new Color(1f, 0.55f, 0.22f), LightIntensity = 2.6f, FrontLightIntensity = 1.9f,
            EmberRate = 14f, FlareSize = 0.42f, HitSparks = 5
        };

        private static readonly Palette Molten = new Palette
        {
            BodyGain = 1.6f, CoreGain = 2.6f, LickGain = 2f,
            Ember = new Color(1f, 0.9f, 0.55f, 1f), EmberEnd = new Color(1f, 0.42f, 0.08f, 0f),
            FlareBirth = new Color(1f, 1f, 0.95f, 0.85f), FlareMid = new Color(1f, 0.86f, 0.58f, 0.6f), FlareEnd = new Color(1f, 0.48f, 0.2f, 0f),
            Light = new Color(1f, 0.66f, 0.3f), LightIntensity = 3.4f, FrontLightIntensity = 2.5f,
            EmberRate = 28f, FlareSize = 0.52f, HitSparks = 8
        };

        /// <summary>喷流的一层：走射程的几成、扇面几倍、竖直散开几度、每秒几颗；模块属性只在值变了时才写。</summary>
        private sealed class JetLayer
        {
            internal ParticleSystem Ps;
            internal float Reach;
            internal float ConeScale;
            internal float OffsetScale;
            internal float VerticalDegrees;
            internal float Rate;
            internal float AppliedSpeed = -1f;
            internal float AppliedLife = -1f;
            internal float AppliedCone = -1f;
            internal float AppliedRate = -1f;
        }

        private GameObject root;
        private Transform jetRoot;
        private readonly JetLayer[] body = new JetLayer[BodySectorCount];
        private JetLayer core;
        private ParticleSystem smoke;
        private ParticleSystem flare;
        private ParticleSystem pilot;
        // 一次性的火：常驻世界空间发射器，按需 Emit
        private ParticleSystem ignite;
        private ParticleSystem puff;
        private ParticleSystem licks;
        private ParticleSystem sparks;
        private ParticleSystem embers;
        private Light glow;
        private BossRushFxLightFade glowFade;
        private Light frontGlow;
        private BossRushFxLightFade frontGlowFade;
        private bool layersBuilt;
        private int layerStage;
        private int layerBuildFrame = -1;
        private bool firing;

        /// <summary>远端表现按采样当时的方向和弹速定到达时间，横扫时不会被当前准星提前拉走。</summary>
        private struct AimSample
        {
            internal float ArriveAt, Span, Cone, GroundY, Delta;
            internal Vector3 Muzzle, Aim;
            internal bool Pending;
        }

        private const float AimSampleInterval = 0.02f;
        private static readonly int AimSampleCount = Mathf.CeilToInt(MaxTravelTime / AimSampleInterval) + 2;
        private readonly AimSample[] aimSamples = new AimSample[AimSampleCount];
        private int aimSampleHead;
        private float nextAimSampleTime;
        private float aimSampleDelta;
        private Vector3 frontGlowPosition;
        private bool frontReached;
        private bool molten;
        private bool paletteApplied;
        private float nextHitTime;
        private float nextSplashTime;
        private float groundFireDebt;
        private float emberDebt;
        private float smokeDebt;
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

        /// <summary>先建根、灯与可立即显示的点火；完整粒子只提交已完成上传的贴图。</summary>
        private void Build(Transform parent)
        {
            root = new GameObject("Zhurong_FlameFx");
            if (parent != null) root.transform.SetParent(parent, false);
            jetRoot = new GameObject("Jet").transform;
            jetRoot.SetParent(root.transform, false);
            ResolveMasks();

            GameObject lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(jetRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, GlowIdleZ);
            glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 6.5f;
            glow.shadows = LightShadows.None;
            glow.color = Cinnabar.Light;
            glowFade = BossRushFxLightFade.Attach(glow, 0.35f, 0.3f, 0f, 2.9f, 0.3f);

            GameObject frontGo = new GameObject("FrontGlow");
            frontGo.transform.SetParent(jetRoot, false);
            frontGo.transform.localPosition = new Vector3(0f, 0f, GlowIdleZ);
            frontGlow = frontGo.AddComponent<Light>();
            frontGlow.type = LightType.Point;
            frontGlow.range = 4.8f;
            frontGlow.shadows = LightShadows.None;
            frontGlow.color = Cinnabar.Light;
            frontGlowFade = BossRushFxLightFade.Attach(frontGlow, 0f, 0.15f, 0f, 2.9f, 0.45f);

            Material glowDot = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            flare = BossRushFxKit.CreateEmitter("Flare", jetRoot, new Vector3(0f, 0f, 0.08f), glowDot, 16, false);
            ConfigureFlare();
            ignite = CreateOneShotLayer("Ignite", glowDot, 27, 4f, 0f, 40f,
                new AnimationCurve(new Keyframe(0f, 1f, 0f, 3.1f), new Keyframe(1f, 2.2f, 0f, 0f)), -12f);
            SetEnvelope(ignite, ColdIgniteTint, IgniteBrightness, IgniteAlpha);
            ApplyPalette(false);
        }

        /// <summary>只有持枪驱动推进预热。每帧最多上传一张贴图或创建一批发射器。</summary>
        private void WarmLayers(bool urgent)
        {
            if (layersBuilt || root == null || layerBuildFrame == Time.frameCount) return;
            layerBuildFrame = Time.frameCount;
            if (!ZhurongFlameTextures.Ready)
            {
                ZhurongFlameTextures.Build(urgent ? ZhurongFlameTextures.FiringBuildBudgetMilliseconds : ZhurongFlameTextures.BuildBudgetMilliseconds);
                return;
            }
            try
            {
                layersBuilt = BuildLayers(layerStage++);
            }
            catch (Exception e)
            {
                layersBuilt = true;
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 火焰粒子层创建失败: " + e.Message);
            }
        }

        private bool BuildLayers(int stage)
        {
            Texture2D flameSheet = ZhurongFlameTextures.Flame;
            Texture2D smokeSheet = ZhurongFlameTextures.Smoke;
            Palette p = molten ? Molten : Cinnabar;
            if (stage < BodySectorCount)
            {
                BuildBodySector(stage, Premultiplied(flameSheet, p.BodyGain));
                if (stage == 1)
                {
                    core = CreateJetLayer("Core", Premultiplied(flameSheet, p.CoreGain), 420, 0.24f, 0.3f,
                        LinearCurve(0f, 0.75f, 0.5f, 1.8f, 1f, 2.6f), 0.022f, -10f);
                    core.Reach = CoreReach;
                    core.ConeScale = CoreConeScale;
                    core.VerticalDegrees = CoreVerticalDegrees;
                    core.Rate = CoreRate;
                    SetEnvelope(core.Ps, Color.white, CoreBrightness, CoreAlpha);
                }
                return false;
            }

            if (stage == BodySectorCount)
            {
                // 烟最先画，火身随后，火芯与热点覆盖在上面。
                smoke = CreateOneShotLayer("Smoke", Premultiplied(smokeSheet, 1f), 90, 0.6f, 0f, 30f, LinearCurve(0f, 1.1f, 1f, 2.9f), 10f);
                SetLoopingSheet(smoke, SmokeFps);
                SetEnvelope(smoke, ScaleColor(SmokeTone, 1f / ZhurongFlameTextures.SmokeShadeScale), SmokeBrightness, SmokeAlpha);
                puff = CreateOneShotLayer("Puff", Premultiplied(smokeSheet, 1f), 15, 2f, -0.2f, 40f, AnimationCurve.EaseInOut(0f, 1f, 1f, 2.6f), 10f);
                SetLoopingSheet(puff, SmokeFps);
                SetEnvelope(puff, ScaleColor(SmokeTone, 1f / ZhurongFlameTextures.SmokeShadeScale), SmokeBrightness, PuffAlpha);
                if (ignite != null) ignite.Clear(true);
                SetMaterial(ignite, Premultiplied(flameSheet, p.CoreGain));
                SetLoopingSheet(ignite, LickFps);
                SetEnvelope(ignite, Color.white, IgniteBrightness, IgniteAlpha);
                return false;
            }

            pilot = BossRushFxKit.CreateEmitter("Pilot", jetRoot, Vector3.zero, Premultiplied(flameSheet, p.CoreGain), 12, false);
            ConfigurePilot();
            // 燎火：往上飘、长大一点再收，慢慢转
            licks = CreateOneShotLayer("Licks", Premultiplied(flameSheet, p.LickGain), 120, 2.5f, -0.3f, 25f,
                AnimationCurve.EaseInOut(0f, 0.8f, 1f, 1.5f), -5f);
            SetLoopingSheet(licks, LickFps);
            SetEnvelope(licks, Color.white, LickBrightness, LickAlpha);
            Material glowDot = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            sparks = CreateOneShotLayer("Sparks", glowDot, 72, 6f, 0.6f, 0f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f), -15f);
            SetStretch(sparks, 0.04f);
            // 火星：先被热气托起来、再慢慢往下落，拉伸只有一点点（不是顺着火流飞的亮线）
            embers = CreateOneShotLayer("Embers", glowDot, 90, 1.2f, 0.25f, 0f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.35f), -15f);
            SetStretch(embers, 0.012f);

            ApplyPalette(molten);
            SetRate(pilot, firing ? 0f : 20f);
            if (pilot != null) pilot.Play(true);
            return true;
        }

        private void BuildBodySector(int sector, Material material)
        {
            JetLayer layer = CreateJetLayer("Body" + sector, material, 480 / BodySectorCount, 0.3f, 0.4f,
                LinearCurve(0f, 0.6f, 0.2f, 1.5f, 0.5f, 3f, 1f, 5f), 0.012f, 0f);
            layer.Reach = BodyReach;
            layer.ConeScale = BodyConeScale / BodySectorCount;
            layer.OffsetScale = 2f * layer.ConeScale * (sector - 1);
            layer.VerticalDegrees = BodyVerticalDegrees;
            layer.Rate = BodyRate / BodySectorCount;
            SetEnvelope(layer.Ps, Color.white, BodyBrightness, BodyAlpha);
            body[sector] = layer;
        }

        private static Material Premultiplied(Texture2D texture, float gain)
        {
            return texture != null ? BossRushFxKit.GetMaterial(BossRushFxBlend.Premultiplied, texture, gain) : null;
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

        /// <summary>
        /// 喷流的一层：挂在喷口上、世界空间、粒子系统自己按发射率发（一帧内出生的粒子 Unity 按出生时刻补位），
        /// 锥形发射（竖直方向压扁成扇）、沿速度拉长、不自转、不加噪声；
        /// 速度由限速模块压在「出口速度 × S(τ)」上（dampen = 1：超过上限就直接压到上限），出口速度与寿命每帧由 ApplyJetLayer 给。
        /// </summary>
        private JetLayer CreateJetLayer(string name, Material material, int maxParticles, float minSize, float maxSize,
            AnimationCurve growth, float velocityScale, float sortingFudge)
        {
            JetLayer layer = new JetLayer();
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, jetRoot, Vector3.zero, material, maxParticles, true);
            layer.Ps = ps;
            if (ps == null) return layer;
            ParticleSystem.MainModule main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.04f;
            shape.angle = 10f;
            SetGrowth(ps, growth);

            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.separateAxes = false;
            limit.limit = new ParticleSystem.MinMaxCurve(1f, SpeedCurve());
            limit.dampen = 1f;
            limit.drag = 0f;

            SetStretch(ps, velocityScale);
            SetLoopingSheet(ps, JetFps);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
                renderer.sortingFudge = sortingFudge;
            }
            ps.Play(true);
            return layer;
        }

        /// <summary>按需 Emit 的世界空间发射器：零速率，寿命 / 尺寸 / 速度在 Emit 时逐颗给；阻力、重力、自转、尺寸曲线在这里定。</summary>
        private ParticleSystem CreateOneShotLayer(string name, Material material, int maxParticles,
            float drag, float gravity, float spinDegrees, AnimationCurve growth, float sortingFudge)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, root.transform, Vector3.zero, material, maxParticles, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = gravity;
            if (spinDegrees > 0f) SetSpin(ps, spinDegrees);
            SetGrowth(ps, growth);
            if (drag > 0f) SetDrag(ps, drag);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.sortingFudge = sortingFudge;
            ps.Play(true);
            return ps;
        }

        /// <summary>
        /// 速度倍数曲线 S(τ)。S 是二次式：两端给准数值与斜率（S′(τ) = −2(1 − SpeedFloor)(1 − τ)），
        /// Unity 的三次 Hermite 插值在区间内就逐点等于它。
        /// </summary>
        private static AnimationCurve SpeedCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1f, 0f, -2f * (1f - SpeedFloor)),
                new Keyframe(1f, SpeedFloor, 0f, 0f));
        }

        /// <summary>活到 τ 时走过全程的几成：∫₀^τ S ÷ CurveArea。</summary>
        private static float TraveledFraction(float tau)
        {
            float rest = 1f - tau;
            return (SpeedFloor * tau + (1f - SpeedFloor) * (1f - rest * rest * rest) / 3f) / CurveArea;
        }

        private static float SolveFrontTau(float fraction)
        {
            float lo = 0f;
            float hi = 1f;
            for (int i = 0; i < 30; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (TraveledFraction(mid) < fraction) lo = mid;
                else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>折线曲线：(时间, 值) 成对，切线取两侧线段斜率。</summary>
        private static AnimationCurve LinearCurve(params float[] pairs)
        {
            int count = pairs.Length / 2;
            Keyframe[] keys = new Keyframe[count];
            for (int i = 0; i < count; i++) keys[i] = new Keyframe(pairs[i * 2], pairs[i * 2 + 1]);
            for (int i = 0; i < count; i++)
            {
                keys[i].inTangent = i > 0 ? Slope(keys[i - 1], keys[i]) : 0f;
                keys[i].outTangent = i < count - 1 ? Slope(keys[i], keys[i + 1]) : 0f;
            }
            return new AnimationCurve(keys);
        }

        private static float Slope(Keyframe a, Keyframe b)
        {
            float dt = b.time - a.time;
            return dt > 0.0001f ? (b.value - a.value) / dt : 0f;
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

        /// <summary>
        /// 4×4 序列帧从随机一帧开始、按固定帧率循环（两张贴图的 16 帧首尾相接）；相邻的火不会同步「起爆」。
        /// 起始帧取 0～1（Unity 脚本里按整张序列帧归一化）。
        /// </summary>
        private static void SetLoopingSheet(ParticleSystem ps, float fps)
        {
            if (ps == null) return;
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = ZhurongFlameTextures.Tiles;
            sheet.numTilesY = ZhurongFlameTextures.Tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
            sheet.fps = fps;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.cycleCount = 1;
        }

        private static void SetStretch(ParticleSystem ps, float velocityScale)
        {
            if (ps == null) return;
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer == null) return;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = 1f;
            renderer.cameraVelocityScale = 0f;
        }

        /// <summary>
        /// 生命期顶点色：亮度包络乘在 tint（线性色）上、换成 sRGB 写进渐变（粒子顶点色在线性色彩空间下按 sRGB 解读）；
        /// 挡光包络原样写 alpha。预乘材质里两者各管各的：亮度压到 0、挡光还在，就是烟。
        /// </summary>
        private static void SetEnvelope(ParticleSystem ps, Color tint, float[] brightness, float[] alpha)
        {
            if (ps == null) return;
            GradientColorKey[] colorKeys = new GradientColorKey[brightness.Length / 2];
            for (int i = 0; i < colorKeys.Length; i++)
            {
                float k = brightness[i * 2 + 1];
                colorKeys[i] = new GradientColorKey(new Color(
                    Mathf.LinearToGammaSpace(tint.r * k), Mathf.LinearToGammaSpace(tint.g * k), Mathf.LinearToGammaSpace(tint.b * k)),
                    brightness[i * 2]);
            }
            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[alpha.Length / 2];
            for (int i = 0; i < alphaKeys.Length; i++) alphaKeys[i] = new GradientAlphaKey(alpha[i * 2 + 1], alpha[i * 2]);
            Gradient gradient = new Gradient();
            gradient.SetKeys(colorKeys, alphaKeys);
            SetGradient(ps, new ParticleSystem.MinMaxGradient(gradient));
        }

        private static Color ScaleColor(Color color, float scale)
        {
            return new Color(color.r * scale, color.g * scale, color.b * scale, color.a);
        }

        /// <summary>喷口热点：本地空间、原地一闪一闪的白热光团，只在喷的时候出。</summary>
        private void ConfigureFlare()
        {
            if (flare == null) return;
            ParticleSystem.MainModule main = flare.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
            ParticleSystem.ShapeModule shape = flare.shape;
            shape.radius = 0.02f;
            SetGrowth(flare, AnimationCurve.EaseInOut(0f, 0.8f, 1f, 1.15f));
            ParticleSystemRenderer renderer = flare.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.sortingFudge = -20f;
            flare.Play(true);
        }

        /// <summary>引火苗：不喷的时候喷口一朵小火，往前探一点就散。</summary>
        private void ConfigurePilot()
        {
            if (pilot == null) return;
            ParticleSystem.MainModule main = pilot.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.17f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.ShapeModule shape = pilot.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.01f;
            ParticleSystem.EmissionModule emission = pilot.emission;
            emission.rateOverTime = 20f;
            SetGrowth(pilot, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.5f));
            SetLoopingSheet(pilot, LickFps);
            SetEnvelope(pilot, Color.white, PilotBrightness, PilotAlpha);
        }

        private void ApplyPalette(bool useMolten)
        {
            Palette p = useMolten ? Molten : Cinnabar;
            Texture2D flameSheet = ZhurongFlameTextures.Flame;
            if (flameSheet != null)
            {
                Material bodyMaterial = Premultiplied(flameSheet, p.BodyGain);
                for (int i = 0; i < body.Length; i++)
                {
                    if (body[i] != null) SetMaterial(body[i].Ps, bodyMaterial);
                }
                SetMaterial(core != null ? core.Ps : null, Premultiplied(flameSheet, p.CoreGain));
                if (layerStage > BodySectorCount) SetMaterial(ignite, Premultiplied(flameSheet, p.CoreGain));
                SetMaterial(pilot, Premultiplied(flameSheet, p.CoreGain));
                SetMaterial(licks, Premultiplied(flameSheet, p.LickGain));
            }
            SetGradient(embers, BossRushFxKit.FadeGradient(p.Ember, p.Ember, p.EmberEnd, 0f));
            SetGradient(sparks, BossRushFxKit.FadeGradient(Color.white, new Color(p.Ember.r, p.Ember.g, p.Ember.b, 0.9f),
                new Color(p.Ember.r * 0.6f, p.Ember.g * 0.6f, p.Ember.b * 0.6f, 0f), 0f));
            SetGradient(flare, BossRushFxKit.FadeGradient(p.FlareBirth, p.FlareMid, p.FlareEnd, 0f));
            if (flare != null)
            {
                ParticleSystem.MainModule main = flare.main;
                main.startSize = new ParticleSystem.MinMaxCurve(p.FlareSize * 0.8f, p.FlareSize * 1.15f);
            }
            if (glow != null) glow.color = p.Light;
            if (frontGlow != null) frontGlow.color = p.Light;
            molten = useMolten;
            paletteApplied = true;
        }

        private static void SetMaterial(ParticleSystem ps, Material material)
        {
            if (ps == null || material == null) return;
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null && renderer.sharedMaterial != material) renderer.sharedMaterial = material;
        }

        private static void SetGradient(ParticleSystem ps, ParticleSystem.MinMaxGradient gradient)
        {
            if (ps == null) return;
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        /// <summary>
        /// 每帧由运行时调：喷口位置朝向、是否在喷、弹种、射程（米）、扇面半角（度）、地面高度（主角脚下）、判定子弹的实际弹速（米 / 秒）。
        /// </summary>
        internal void Update(Vector3 muzzle, Vector3 aim, bool isFiring, bool useMolten, float range, float halfAngle, float groundY, float flameSpeed)
        {
            if (root == null) return;
            if (aim.sqrMagnitude < 0.0001f) return;
            aim.Normalize();
            jetRoot.position = muzzle;
            jetRoot.rotation = Quaternion.LookRotation(aim, Vector3.up);

            WarmLayers(isFiring);
            if (!paletteApplied || useMolten != molten) ApplyPalette(useMolten);
            if (isFiring != firing) SetEmitting(isFiring);

            // 火头与判定同时到：判定子弹 T = 射程 ÷ 弹速 时到射程尽头；火身寿命 L = T ÷ FrontTau，T 时刻正好走完全程九成
            float reach = Mathf.Max(1f, range);
            float travel = Mathf.Clamp(reach / Mathf.Max(1f, flameSpeed), MinTravelTime, MaxTravelTime);
            float life = travel / FrontTau;

            // 左右扇区分别收墙，中心被挡时不会同时截断两侧空路。
            float cone = Mathf.Clamp(halfAngle, 3f, 30f);
            float span = WallSpan(muzzle, aim, reach);
            for (int i = 0; i < body.Length; i++)
            {
                JetLayer layer = body[i];
                if (layer == null) continue;
                float sectorSpan = i == 1 ? span : WallSpan(muzzle, Quaternion.AngleAxis(layer.OffsetScale * cone, jetRoot.up) * aim, reach);
                ApplyJetLayer(layer, reach, life, sectorSpan / reach, cone);
            }
            ApplyJetLayer(core, reach, life, span / reach, cone);

            float dt = Time.deltaTime;
            if (firing && dt > 0f)
            {
                // 溅火由官方弹体实际碰撞触发。远端烟、火星和地火等各自这笔火真的飞到后再画。
                float now = Time.time;
                RecordAimSample(now, muzzle, aim, span, cone, groundY, flameSpeed, dt);
                PlayArrivedSamples(now);
            }
            else
            {
                groundFireDebt = 0f;
                emberDebt = 0f;
                smokeDebt = 0f;
            }

            // 喷口灯推到火流三成五处，火头灯落在八成五处照亮落火的地面；都不越过墙
            float wallLimit = Mathf.Max(GlowIdleZ, span - 0.4f);
            float glowTarget = firing ? Mathf.Clamp(span * 0.35f, GlowIdleZ, wallLimit) : GlowIdleZ;
            float step = Mathf.Max(0f, dt);
            glowZ = Mathf.MoveTowards(glowZ, glowTarget, step * (firing ? 14f : 8f));
            if (glow != null) glow.transform.localPosition = new Vector3(0f, 0f, glowZ);
            if (frontGlow != null && frontReached) frontGlow.transform.position = frontGlowPosition;
            Palette p = molten ? Molten : Cinnabar;
            if (glowFade != null) glowFade.SetTarget(firing ? p.LightIntensity : 0.35f);
            if (frontGlowFade != null) frontGlowFade.SetTarget(firing && frontReached ? p.FrontLightIntensity : 0f);
        }

        private float WallSpan(Vector3 muzzle, Vector3 direction, float reach)
        {
            RaycastHit hit;
            return firing && wallMask != 0 && Physics.Raycast(muzzle, direction, out hit, reach, wallMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, hit.distance - 0.06f) : reach;
        }

        private void RecordAimSample(float now, Vector3 muzzle, Vector3 aim, float span, float cone, float groundY, float speed, float dt)
        {
            aimSampleDelta = Mathf.Min(aimSampleDelta + dt, 0.12f);
            if (now < nextAimSampleTime || !(speed > 0f)) return;
            nextAimSampleTime = now + AimSampleInterval;
            aimSamples[aimSampleHead] = new AimSample
            {
                ArriveAt = now + span / speed,
                Span = span, Cone = cone, GroundY = groundY, Delta = aimSampleDelta, Muzzle = muzzle, Aim = aim, Pending = true
            };
            aimSampleHead = (aimSampleHead + 1) % AimSampleCount;
            aimSampleDelta = 0f;
        }

        /// <summary>每帧只处理少量已到达的样本，变速或急转不提前结算新的方向。</summary>
        private void PlayArrivedSamples(float time)
        {
            int index = aimSampleHead;
            int arrivals = 0;
            for (int i = 0; i < AimSampleCount && arrivals < 3; i++)
            {
                AimSample sample = aimSamples[index];
                if (sample.Pending && sample.ArriveAt <= time)
                {
                    aimSamples[index].Pending = false;
                    arrivals++;
                    Vector3 landing = sample.Muzzle + sample.Aim * (sample.Span * 0.85f);
                    frontGlowPosition = landing + Vector3.up * 0.15f;
                    frontReached = true;
                    EmitGroundFire(landing, sample.GroundY, sample.Delta);
                    EmitEmbers(sample.Muzzle, sample.Aim, sample.Span, sample.Cone, sample.Delta);
                    EmitSmoke(sample.Muzzle, sample.Aim, sample.Span, sample.Cone, sample.Delta);
                }
                index = (index + 1) % AimSampleCount;
            }
        }

        /// <summary>
        /// 给一层喷流定这一帧的出口速度、寿命、扇面与发射率。
        /// 出口速度 = 本层全程 ÷（寿命 × 曲线面积）：以它出口、按 S(τ) 减速、活满寿命，正好走完 Reach × 射程。
        /// 收墙时寿命乘 lifeScale（同一出口速度，按比例早散），火走到墙面为止。
        /// </summary>
        private void ApplyJetLayer(JetLayer layer, float reach, float life, float lifeScale, float cone)
        {
            if (layer == null || layer.Ps == null) return;
            ParticleSystem ps = layer.Ps;
            float speed = layer.Reach * reach / (life * CurveArea);
            float layerLife = Mathf.Max(MinimumVisualLifetime, life * lifeScale);
            if (Mathf.Abs(layer.AppliedSpeed - speed) > 0.01f)
            {
                ParticleSystem.MainModule main = ps.main;
                main.startSpeed = speed;
                ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
                limit.limitMultiplier = speed;
                layer.AppliedSpeed = speed;
            }
            if (Mathf.Abs(layer.AppliedLife - layerLife) > 0.001f)
            {
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = layerLife;
                layer.AppliedLife = layerLife;
            }

            float angle = cone * layer.ConeScale;
            if (Mathf.Abs(layer.AppliedCone - angle) > 0.01f)
            {
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.angle = angle;
                ps.transform.localRotation = Quaternion.Euler(0f, layer.OffsetScale * cone, 0f);
                // 竖直方向压扁：锥的截面 y 轴缩到「竖直散开 ÷ 水平散开」
                float flat = Mathf.Clamp(Mathf.Tan(layer.VerticalDegrees * Mathf.Deg2Rad) / Mathf.Tan(angle * Mathf.Deg2Rad), 0.05f, 1f);
                shape.scale = new Vector3(1f, flat, 1f);
                layer.AppliedCone = angle;
            }

            float rate = firing && life * lifeScale > MinimumVisualLifetime ? layer.Rate : 0f;
            if (Mathf.Abs(layer.AppliedRate - rate) > 0.5f)
            {
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = rate;
                layer.AppliedRate = rate;
            }
        }

        private void SetEmitting(bool on)
        {
            firing = on;
            if (on)
            {
                Array.Clear(aimSamples, 0, aimSamples.Length);
                aimSampleHead = 0;
                nextAimSampleTime = 0f;
                aimSampleDelta = 0f;
                frontReached = false;
            }
            if (!on)
            {
                for (int i = 0; i < body.Length; i++) StopJet(body[i]);
                StopJet(core);
            }
            SetRate(flare, on ? 45f : 0f);
            // 喷的时候引火苗被火吞掉，不另画
            SetRate(pilot, on ? 0f : 20f);
        }

        private static void StopJet(JetLayer layer)
        {
            if (layer == null || layer.Ps == null) return;
            ParticleSystem.EmissionModule emission = layer.Ps.emission;
            emission.rateOverTime = 0f;
            layer.AppliedRate = 0f;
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

        /// <summary>开喷第一下直接用已就绪的点火发射器，预热期间先用共享火光材质。</summary>
        internal void PlayIgnite(Vector3 muzzle, Vector3 aim)
        {
            if (ignite == null) return;
            Vector3 axis = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector3.forward;
            for (int i = 0; i < 9; i++)
            {
                Emit(ignite, muzzle + UnityEngine.Random.insideUnitSphere * 0.05f, RandomInCone(axis, 24f) * UnityEngine.Random.Range(2.5f, 5.5f),
                    UnityEngine.Random.Range(0.4f, 0.65f), UnityEngine.Random.Range(0.22f, 0.34f));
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

        /// <summary>火打在敌人身上：几团往上蹿的燎火和一撮火星。限频，五股火一起命中也只画一次。</summary>
        internal void PlayHit(Vector3 point)
        {
            float now = Time.time;
            ParticleSystem impact = licks != null ? licks : ignite;
            if (now < nextHitTime || impact == null) return;
            nextHitTime = now + HitInterval;
            Palette p = molten ? Molten : Cinnabar;
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = UnityEngine.Random.insideUnitSphere * 0.18f;
                offset.y = Mathf.Abs(offset.y);
                Vector3 velocity = UnityEngine.Random.insideUnitSphere * 0.4f + Vector3.up * UnityEngine.Random.Range(0.6f, 1.5f);
                Emit(impact, point + offset, velocity, UnityEngine.Random.Range(0.45f, 0.7f), UnityEngine.Random.Range(0.4f, 0.6f));
            }
            EmitSparks(point, Vector3.zero, p.HitSparks);
        }

        /// <summary>
        /// 官方火焰弹撞墙后，火团沿真实墙面两边与上方铺开。
        /// </summary>
        internal void PlaySplash(Vector3 point, Vector3 normal)
        {
            float now = Time.time;
            ParticleSystem impact = licks != null ? licks : ignite;
            if (now < nextSplashTime || impact == null) return;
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
                Emit(impact, origin + side * (along * 0.15f), velocity, UnityEngine.Random.Range(0.42f, 0.66f), UnityEngine.Random.Range(0.36f, 0.6f));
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
                Vector3 position = new Vector3(end.x + spread.x, y + 0.12f, end.z + spread.y);
                Vector3 velocity = new Vector3(spread.x * 0.5f, UnityEngine.Random.Range(0.4f, 0.95f), spread.y * 0.5f);
                Emit(licks, position, velocity, UnityEngine.Random.Range(0.35f, 0.6f), UnityEngine.Random.Range(0.4f, 0.7f));
            }
        }

        /// <summary>
        /// 火星从火流后半段（三成五到尽头）的火团里飘出来：被热气托起、往外溅一点、只带一点向前的速度，又短又慢。
        /// 按 dt 累计，每秒约调色板火星数（熔金加倍）。
        /// </summary>
        private void EmitEmbers(Vector3 muzzle, Vector3 aim, float span, float cone, float dt)
        {
            if (embers == null) return;
            Palette p = molten ? Molten : Cinnabar;
            emberDebt += p.EmberRate * dt;
            if (emberDebt < 1f) return;
            int count = Mathf.Min(4, (int)emberDebt);
            emberDebt -= count;
            Vector3 side = Vector3.Cross(Vector3.up, aim);
            float spread = Mathf.Tan(cone * BodyConeScale * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++)
            {
                float distance = span * UnityEngine.Random.Range(0.35f, 0.9f);
                Vector3 position = muzzle + aim * distance + side * (distance * spread * UnityEngine.Random.Range(-1f, 1f))
                    + Vector3.up * UnityEngine.Random.Range(0f, 0.25f);
                Vector3 velocity = aim * UnityEngine.Random.Range(1.5f, 4.5f) + side * UnityEngine.Random.Range(-1.2f, 1.2f)
                    + Vector3.up * UnityEngine.Random.Range(0.8f, 2.2f);
                Emit(embers, position, velocity, UnityEngine.Random.Range(0.035f, 0.065f), UnityEngine.Random.Range(0.4f, 0.8f));
            }
        }

        /// <summary>
        /// 余烟：从火流后半段（五成到尽头）冒出来，往上、顺着火流往前飘，越来越大。按 dt 累计，每秒约 <see cref="SmokeRate"/> 团。
        /// </summary>
        private void EmitSmoke(Vector3 muzzle, Vector3 aim, float span, float cone, float dt)
        {
            if (smoke == null) return;
            smokeDebt += SmokeRate * dt;
            if (smokeDebt < 1f) return;
            int count = Mathf.Min(4, (int)smokeDebt);
            smokeDebt -= count;
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(UnityEngine.Random.Range(-cone, cone) * 0.8f, Vector3.up) * aim;
                Vector3 position = muzzle + direction * (span * UnityEngine.Random.Range(0.5f, 1f)) + Vector3.up * UnityEngine.Random.Range(0.1f, 0.5f);
                Vector3 velocity = direction * UnityEngine.Random.Range(0.3f, 1.2f) + Vector3.up * UnityEngine.Random.Range(0.7f, 1.4f);
                Emit(smoke, position, velocity, UnityEngine.Random.Range(0.7f, 1f), UnityEngine.Random.Range(1f, 1.6f));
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

        /// <summary>撤掉：停发射、灯淡出，已经喷出去的火和烟走完寿命再整棵销毁。贴图是进程级缓存，不在这里销毁。</summary>
        internal void Release()
        {
            if (root != null) SetEmitting(false);
            GameObject old = root;
            root = null;
            Array.Clear(body, 0, body.Length);
            core = null;
            smoke = flare = pilot = null;
            ignite = puff = licks = sparks = embers = null;
            glow = frontGlow = null;
            glowFade = frontGlowFade = null;
            if (old != null) BossRushFxKit.Release(old, 0.25f, 2.2f, true);
        }
    }
}
