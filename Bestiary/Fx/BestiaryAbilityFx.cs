// ============================================================================
// BestiaryAbilityFx.cs - 百兽志特效库的入口：库的总约定、常量与配色（2026-12-01 F 包搬库，由原 Bestiary/BestiaryAbilityFx.cs 拆出，行为不变）
// ============================================================================
// 百兽志的特效都在 Bestiary/Fx/ 这一套库里，各包只调库，不在自己的文件里现画（计划 6.13）。按类别分文件：
//   - BestiaryAbilityFx.cs（本文件）：常量、配色（每种风格的亮色 / 暗色 / 尘）；
//   - BestiaryFxEmitters.cs：一次性爆发预设（碎屑、尘）与常驻发射器工厂（地面区域、抛物拖尾、护盾用）；
//   - BestiaryFxOneShots.cs：公开的一次性演出（命中、落点爆发、现身、号令、闪现、撒粮、光束、扑击尘迹、狂暴、水花、散去）；
//   - BestiaryFxRingWave.cs：号令环；
//   - 持续对象各一份：BestiaryFxTelegraph.cs 地面预警、BestiaryFxField.cs 地面区域、BestiaryFxLob.cs 抛物、BestiaryFxShield.cs 护盾、
//     BestiaryFxBeamFade.cs 一闪的光。
// BestiaryAbilityFx 是 static partial class，分在前三份里；特效登记表 Assets/Data/BestiaryFxManifest.json 由 BestiaryFxManifestGuard 核对。
//
// 只管表现。招式逻辑在 BestiaryEcologyAbilities.cs（每帧喂位置与进度），风格枚举 BestiaryFxStyle 在 BestiaryAbilityRules.cs。
// 质感口径（owner：水墨史诗、无塑料感、暖色调；同出征令 ArenaTrialsFx 文件头）：
//   - 颜色守在原版暖琥珀里（H18–40）；冰、电、毒、水用各自的色，但压低饱和、往墨里靠，不用纯红纯蓝纯绿；
//   - 一次只演一件事：一个落点 = 一圈冲击环 + 一撮碎屑 + 一缕尘 +（亮的风格才有）一颗亮芯；重的（震地、泥、墨、尘）垫一圈墨晕；
//   - 慢而沉：冲击环 0.5–0.75 秒撑开后淡尽，号令环 0.9–1.8 秒向外推开，不回弹不弹跳；
//   - 预警与地面区域都画在真实半径上（固定俯视下，地上的圈是唯一能读出「多大」的东西）。
// 位置约定：HitPuff、Beam 与护盾的 Hit 收的是身上的点（命中点 / 调用方已抬到身上的高度），原样使用；
//   其余入口（含各 Create、Follow、SetPosition）收的是脚下（地面）位置，身上的迸发由这里抬到胸口高度（BodyLift）。
// 资源：贴地精灵、贴地线、冲击、落雷、瞬时灯、退场复用 ArenaTrialsFx；材质与一次性爆发取 BossRushFxKit 共享工厂，
//   库里不 new 材质、不持有任何静态可变状态（只有只读颜色）。
// 点光源只在火焰、照明弹、落雷三种风格上出，都是 0.35–0.5 秒的瞬时灯（抛物照明弹的随身灯最多亮 2.5 秒）；预警、地面区域、护盾都不带灯。
// 声音用水墨套件里已有的几声（ArenaTrialsFx.SoundAt）；抛物落地放官方现成的音效（EnemyStrikeMark.Cue，2026-12-25），落雷放岚君那两段真录音（EnemyStrikeMark.Sound）；没有合适的就不出声。
// 持续对象的共同约定：
//   - 每个对象是一棵独立的根（不挂在角色身上，角色倒下 0.5 秒后会被官方销毁），根上挂本类型的 MonoBehaviour：
//     调用方拿到的引用在场景卸载 / 销毁后用 Unity 的 == null 判断就安全；
//   - 所有公开方法先判「已退场 / 已销毁」（this == null 走 Unity 的重载），之后再调一律什么都不做；各自 try/catch，不抛给调用方（§4.7）；
//   - 退场一律交给 ArenaTrialsFx.Retire：退场前先停掉本组件的 Update（不和退场淡出抢颜色），精灵与线淡尽、粒子走完寿命再销毁根；
//   - 每帧只改颜色、缩放、旋转与位置（结构体），不分配；粒子在建时配好，改强度时才写发射速率（变化超过 1% 才写）。
// 预算：地面区域同时 3–6 个，每个 2–4 张贴地精灵 + 至多 3 个发射器，稳态每个约 5–25 颗粒子。
// 宿主防崩（§4.7）：每个公开入口各自 try/catch，失败静默（Dev 构建记一条日志），不抛给招式逻辑。
// 性能（§4.12）：一次性演出只建自毁的粒子 / 灯；号令环与一闪的光各是一个演完自毁的 MonoBehaviour，每帧不分配（点位数组建时分配）。
// 不做任何场景查找、不用反射；所有对象都是不挂在角色身上的独立根。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 百兽志招式的一次性演出：都是自毁的粒子 / 瞬时灯 / 自毁小件，调用方不持有任何东西。
    /// 另有给持续对象用的配色、碎屑与发射器预设（internal）。
    /// </summary>
    internal static partial class BestiaryAbilityFx
    {
        /// <summary>细环 / 涟漪贴图（Ring、Ripple）的环在 r=0.84 处 → 1 个单位宽的精灵可见半径 0.42。</summary>
        internal const float RingRadius = 0.42f;
        /// <summary>身上迸发的高度（胸口）。</summary>
        internal const float BodyLift = 0.9f;

        /// <summary>宣纸白（墨风格的亮色、风痕）。</summary>
        internal static readonly Color Paper = new Color(0.90f, 0.85f, 0.76f, 1f);
        /// <summary>电：金白细弧，不用蓝白（计划 6.13）。</summary>
        internal static readonly Color GoldArc = new Color(1f, 0.90f, 0.66f, 1f);
        /// <summary>极光的第二色（苔绿）：月白的帘子，下沿透一点绿。</summary>
        internal static readonly Color AuroraMoss = new Color(0.58f, 0.70f, 0.46f, 1f);
        /// <summary>落叶（风）。</summary>
        internal static readonly Color Autumn = new Color(0.62f, 0.47f, 0.30f, 1f);
        /// <summary>火星 / 光点出生时的暖白亮芯。</summary>
        internal static readonly Color HotCore = new Color(1f, 0.95f, 0.84f, 1f);

        // ------------------------------------------------------------------
        // 配色
        // ------------------------------------------------------------------

        /// <summary>
        /// 每种风格三种颜色：glow 亮色（符环、冲击环、亮芯，加色）、shade 暗色（地上的晕、实物碎屑，半透明）、
        /// haze 尘 / 烟（半透明，alpha 即浓度；0 表示这一风格不扬尘）。
        /// </summary>
        internal static void Palette(BestiaryFxStyle style, out Color glow, out Color shade, out Color haze)
        {
            switch (style)
            {
                case BestiaryFxStyle.Fire:
                    glow = ArenaTrialsFx.Ember; shade = new Color(0.10f, 0.07f, 0.05f, 1f); haze = new Color(0.12f, 0.09f, 0.07f, 0.5f); return;
                case BestiaryFxStyle.Frost:
                    glow = new Color(0.80f, 0.88f, 0.94f, 1f); shade = new Color(0.56f, 0.64f, 0.70f, 1f); haze = new Color(0.84f, 0.89f, 0.93f, 0.3f); return;
                case BestiaryFxStyle.Acid:
                    glow = new Color(0.70f, 0.76f, 0.44f, 1f); shade = new Color(0.22f, 0.26f, 0.13f, 1f); haze = new Color(0.46f, 0.54f, 0.32f, 0.34f); return;
                case BestiaryFxStyle.Tape:
                    glow = new Color(0.86f, 0.70f, 0.42f, 1f); shade = new Color(0.38f, 0.36f, 0.31f, 1f); haze = new Color(0.52f, 0.50f, 0.45f, 0.28f); return;
                case BestiaryFxStyle.Bees:
                    glow = new Color(0.94f, 0.72f, 0.32f, 1f); shade = new Color(0.14f, 0.10f, 0.06f, 1f); haze = new Color(0f, 0f, 0f, 0f); return;
                case BestiaryFxStyle.Mud:
                    glow = new Color(0.70f, 0.56f, 0.38f, 1f); shade = new Color(0.24f, 0.18f, 0.12f, 1f); haze = new Color(0.30f, 0.23f, 0.16f, 0.45f); return;
                case BestiaryFxStyle.Spark:
                    glow = GoldArc; shade = new Color(0.19f, 0.17f, 0.14f, 1f); haze = new Color(0.55f, 0.51f, 0.44f, 0.16f); return;
                case BestiaryFxStyle.Water:
                    glow = new Color(0.72f, 0.82f, 0.86f, 1f); shade = new Color(0.20f, 0.25f, 0.27f, 1f); haze = new Color(0.80f, 0.86f, 0.88f, 0.26f); return;
                case BestiaryFxStyle.Glass:
                    glow = new Color(0.88f, 0.92f, 0.90f, 1f); shade = new Color(0.30f, 0.33f, 0.32f, 1f); haze = new Color(0.60f, 0.62f, 0.60f, 0.18f); return;
                case BestiaryFxStyle.Gold:
                    glow = new Color(0.92f, 0.76f, 0.44f, 1f); shade = new Color(0.30f, 0.22f, 0.10f, 1f); haze = new Color(0.50f, 0.40f, 0.22f, 0.16f); return;
                case BestiaryFxStyle.Aurora:
                    glow = BestiaryFxShared.MoonWhite; shade = new Color(0.14f, 0.17f, 0.15f, 1f); haze = new Color(0.46f, 0.52f, 0.46f, 0.18f); return;
                case BestiaryFxStyle.Lightning:
                    glow = GoldArc; shade = new Color(0.12f, 0.11f, 0.10f, 1f); haze = new Color(0.14f, 0.13f, 0.12f, 0.42f); return;
                case BestiaryFxStyle.Slam:
                    glow = new Color(0.88f, 0.70f, 0.46f, 1f); shade = new Color(0.20f, 0.16f, 0.12f, 1f); haze = new Color(0.46f, 0.38f, 0.29f, 0.5f); return;
                case BestiaryFxStyle.Wind:
                    glow = new Color(0.92f, 0.90f, 0.84f, 1f); shade = new Color(0.56f, 0.52f, 0.46f, 1f); haze = new Color(0.90f, 0.88f, 0.82f, 0.24f); return;
                case BestiaryFxStyle.Flare:
                    glow = new Color(0.94f, 0.44f, 0.28f, 1f); shade = new Color(0.30f, 0.08f, 0.06f, 1f); haze = new Color(0.38f, 0.11f, 0.08f, 0.4f); return;
                case BestiaryFxStyle.Grain:
                    glow = new Color(0.92f, 0.78f, 0.50f, 1f); shade = new Color(0.56f, 0.44f, 0.28f, 1f); haze = new Color(0.70f, 0.58f, 0.40f, 0.32f); return;
                case BestiaryFxStyle.Ink:
                    glow = Paper; shade = ArenaTrialsFx.InkDark; haze = new Color(0.07f, 0.06f, 0.06f, 0.55f); return;
                default:
                    // Dust：尘土、木屑
                    glow = new Color(0.86f, 0.72f, 0.52f, 1f); shade = new Color(0.42f, 0.34f, 0.26f, 1f); haze = new Color(0.56f, 0.47f, 0.36f, 0.42f); return;
            }
        }

        internal static Color Glow(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return glow;
        }

        internal static Color Shade(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return shade;
        }

        internal static Color HazeColor(BestiaryFxStyle style)
        {
            Color glow, shade, haze;
            Palette(style, out glow, out shade, out haze);
            return haze;
        }

        /// <summary>重的风格：落点垫一圈墨晕，冲击环压暗。</summary>
        internal static bool Heavy(BestiaryFxStyle style)
        {
            return style == BestiaryFxStyle.Slam || style == BestiaryFxStyle.Ink || style == BestiaryFxStyle.Mud
                || style == BestiaryFxStyle.Dust || style == BestiaryFxStyle.Acid || style == BestiaryFxStyle.Tape;
        }

        /// <summary>暗的风格：不出亮芯（墨、泥、蜂、胶带、尘与震地本来就不发光）。</summary>
        internal static bool Dark(BestiaryFxStyle style)
        {
            return style == BestiaryFxStyle.Ink || style == BestiaryFxStyle.Mud || style == BestiaryFxStyle.Bees
                || style == BestiaryFxStyle.Tape || style == BestiaryFxStyle.Slam || style == BestiaryFxStyle.Dust;
        }

        internal static Color A(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        private static float WaveAlpha(BestiaryFxStyle style)
        {
            return Dark(style) ? 0.42f : 0.72f;
        }
    }
}
