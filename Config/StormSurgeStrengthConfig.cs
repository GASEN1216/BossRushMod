// ============================================================================
// StormSurgeStrengthConfig.cs - 岚潮外溢「原版地图敌人加强」旋钮（ModConfig 滑条）
// ============================================================================
// 2026-12-20 owner 转玩家反馈：打完口口口口后零号区的杂兵能硬吃 20 发 SPEAR 蓝弹，37 号实验区和迷宫更离谱，
//   原版装备打不动图，想要一个开关。岚潮外溢是恒开的内容系统（总开关不暴露），这里只给一个调参旋钮：
//   原版七张图上官方杂兵与区域首领的加强，按百分比收回「多出来的那部分」（StormSurgeRules.Blend）。
//   100 = 设计值（默认，和以前一样），0 = 原版强度。拉到 0 时这些官方杂兵不再额外掉岚晶；区域首领的岚晶本来就按加强后的生命算。
//   百兽志岚染、巢穴主、风痕、Mod 图头目与守备队不受影响。新刷出的敌人生效，已经在场的不回改。
// 与已取消的百兽志密度滑条同一种接法：Config.cs 只留字段、读写与注册各一行，键名常量在这里。
// 生效值 Current 由这里的三条读法（配置文件、ModConfig 整读、单键热更新）顺手写下，加强处直接读，不经宿主
//   （宿主 partial 有行数预算，不为一个旋钮再加取值方法）。
// ============================================================================

using System;
using System.Reflection;
using UnityEngine;

namespace BossRush
{
    internal static class StormSurgeStrengthConfig
    {
        internal const string Key = "StormSurgeOfficialStrength";
        internal const int DefaultPercent = 100;

        /// <summary>当前生效的比例（0–1），StormSurgeBuff.OfficialStrength 读它。没读过配置时按设计值 1。</summary>
        internal static float Current { get; private set; } = 1f;

        internal static int Normalize(int percent)
        {
            return Mathf.Clamp(percent, 0, 100);
        }

        private static int Apply(int percent)
        {
            int value = Normalize(percent);
            Current = value * 0.01f;
            return value;
        }

        /// <summary>配置文件：旧文件没有这个字段时按默认 100（与 bossHealthPercent 同一种防法，免得读成 0 等于把加强关掉）。</summary>
        internal static int FromFile(string json, int loaded)
        {
            bool present = json != null && json.IndexOf("\"stormSurgeOfficialStrength\"", StringComparison.OrdinalIgnoreCase) >= 0;
            return Apply(present ? loaded : DefaultPercent);
        }

        internal static void Load(string modName, MethodInfo intLoadMethod, ref int value)
        {
            object result = intLoadMethod.Invoke(null, new object[] { modName + "_" + Key, value });
            value = Apply((int)result);
        }

        internal static bool TryLoad(string modName, string changedKey, MethodInfo loadMethod, ref int value)
        {
            if (changedKey != modName + "_" + Key) return false;
            Load(modName, loadMethod.MakeGenericMethod(typeof(int)), ref value);
            return true;
        }

        internal static void Register(string modName, MethodInfo addSliderMethod, int value)
        {
            if (addSliderMethod == null) return;
            try
            {
                string description = L10n.T(
                    "岚潮外溢：原版地图敌人加强（%，100 为默认，0 为原版强度；新刷出的敌人生效）",
                    "Storm Surge: vanilla map enemy boost (%, 100 = default, 0 = vanilla strength; new spawns)");
                BossRushPackOptions.Add(addSliderMethod, new object[] { modName, modName + "_" + Key, description, typeof(int), Normalize(value),
                    new Vector2(0f, 100f) });
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[BossRush] 注册岚潮外溢敌人加强配置项失败: " + ex.Message);
            }
        }
    }
}
