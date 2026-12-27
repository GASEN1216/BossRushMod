// ============================================================================
// StormSurgeStrengthConfig.cs - 「岚潮强度」旋钮（ModConfig 滑条）
// ============================================================================
// 2026-12-20 owner 转玩家反馈：打完口口口口后原版装备打不动图，想要一个开关。岚潮是恒开的内容系统（总开关不暴露），
//   这里只给一个调参旋钮。2026-12-22 岚潮改成只占几处地方，旋钮跟着扩成「岚潮强度」：岚染怪、岚化巢穴主、
//   沾上岚染的原版敌人与守备队员、岚化首领、其余官方首领（12-23 起血 ×2）多出来的那部分按百分比收回（StormSurgeRules.Blend / Toward）。
//   100 = 设计值（默认），0 = 和平时一样的数值。地图版新 Boss 与风痕不受影响。新刷出的敌人生效，已经在场的不回改。
//   键名是已发布的（StormSurgeOfficialStrength），不改名。
// 接法：Config.cs 只留字段、读写与注册各一行，键名常量在这里。生效值 Current 由三条读法（配置文件、ModConfig 整读、
//   单键热更新）写下，加强处直接读，不经宿主（宿主 partial 有行数预算）。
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

        /// <summary>当前生效的比例（0–1），StormSurgeBuff.Strength 读它。没读过配置时按设计值 1。</summary>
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
                    "岚潮强度（%，100 为默认，0 和岚潮前一样强；新刷出的敌人生效）",
                    "Storm Surge strength (%, 100 = default, 0 = as before the surge; new spawns)");
                BossRushPackOptions.Add(addSliderMethod, new object[] { modName, modName + "_" + Key, description, typeof(int), Normalize(value),
                    new Vector2(0f, 100f) });
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[BossRush] 注册岚潮强度配置项失败: " + ex.Message);
            }
        }
    }
}
