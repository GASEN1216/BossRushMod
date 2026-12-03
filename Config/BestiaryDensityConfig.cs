using System;
using System.Reflection;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryDensityConfig
    {
        internal const string Key = "BestiaryDensity";

        internal static void Load(string modName, MethodInfo floatLoadMethod, ref float value)
        {
            object result = floatLoadMethod.Invoke(null, new object[] { modName + "_" + Key, value });
            value = BestiaryRules.NormalizeSpawnDensity((float)result);
        }

        internal static bool TryLoad(string modName, string changedKey, MethodInfo loadMethod, ref float value)
        {
            if (changedKey != modName + "_" + Key) return false;
            Load(modName, loadMethod.MakeGenericMethod(typeof(float)), ref value);
            return true;
        }

        internal static void Register(string modName, MethodInfo addSliderMethod, float value)
        {
            if (addSliderMethod == null) return;
            try
            {
                string description = L10n.T("百兽志密度（普通刷怪频率倍率）", "Bestiary density (ambient spawn rate multiplier)");
                addSliderMethod.Invoke(null, new object[] { modName, modName + "_" + Key, description, typeof(float), value,
                    new Vector2(BestiaryRules.MinSpawnDensity, BestiaryRules.MaxSpawnDensity) });
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[BossRush] 注册百兽志密度配置项失败: " + ex.Message);
            }
        }
    }
}
