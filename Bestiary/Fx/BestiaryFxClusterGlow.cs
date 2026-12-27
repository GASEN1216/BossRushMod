// ============================================================================
// BestiaryFxClusterGlow.cs - 岚晶簇的暖光（登记表 storm_cluster_glow）
// ============================================================================
// 晶簇（StormSurgeCluster）长出来时挂一盏不投影的暖琥珀点光，慢慢呼吸，夜里、雨天隔着草丛也看得见在哪；
// 敲碎时跟着晶体矮下去一起暗掉。只有这一盏灯，没有粒子（身边的暖灰雾归 BestiaryFxStormTaint）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxClusterGlow : MonoBehaviour
    {
        private static readonly Color Amber = new Color(1f, 0.66f, 0.32f, 1f);
        private const float Range = 5f, Intensity = 2.2f, Height = 1.3f, FadeIn = 0.8f;

        private BossRushFxLightFade fade;

        internal static BestiaryFxClusterGlow Attach(Transform cluster)
        {
            GameObject go = new GameObject("Glow");
            go.transform.SetParent(cluster, false);
            go.transform.localPosition = Vector3.up * Height;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Amber;
            light.range = Range;
            light.shadows = LightShadows.None;
            BestiaryFxClusterGlow glow = go.AddComponent<BestiaryFxClusterGlow>();
            glow.fade = BossRushFxLightFade.Attach(light, Intensity, FadeIn, 0.12f, 3.6f);
            return glow;
        }

        /// <summary>晶簇敲碎：seconds 秒里暗掉。</summary>
        internal void FadeOut(float seconds)
        {
            if (fade != null) fade.FadeOut(seconds, false);
        }
    }
}
