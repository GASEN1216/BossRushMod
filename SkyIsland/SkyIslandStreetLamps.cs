using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 夜灯的纯规则：昼夜系数、灯位标记名、每种灯的照明半径与强度。无 Unity 场景依赖，隔离回归可直接执行。
    /// </summary>
    internal static class SkyIslandStreetLampRules
    {
        /// <summary>生成器写进场景的灯位标记前缀：NightLamp_&lt;种类&gt;_&lt;序号&gt;（不以 Search / POI_ / EnemySpawn / Lamp 开头，不进玩法标记）。</summary>
        internal const string MarkerPrefix = "NightLamp_";
        /// <summary>同时亮着的点光数：只放在离玩家最近的几盏灯上。不投影，只画它照到的那一圈。</summary>
        internal const int MaxLights = 14;
        /// <summary>挑灯的半径：一屏约 28×20 m，40 m 覆盖镜头外一圈，走动时灯不会在画面边上突然亮起。</summary>
        internal const float SelectRadius = 40f;
        /// <summary>夜里重新挑灯的间隔（现实秒）。</summary>
        internal const float RefreshSeconds = 0.25f;

        /// <summary>
        /// 昼夜系数：与着色器自发光的昼夜压暗同一口径，都读 SkyIslandLighting 写下的日光色亮度。
        /// 星夜（亮度约 0.36）全亮，暮色（约 0.63）约两成，晨光 / 晴昼（0.84 / 0.92）熄灭；导览牌锁定的天色同样生效。
        /// </summary>
        internal static float NightFactor(float r, float g, float b)
        {
            float luminance = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            float t = (luminance - 0.40f) / 0.30f;
            if (float.IsNaN(t)) return 0f;
            return t <= 0f ? 1f : t >= 1f ? 0f : 1f - t;
        }

        /// <summary>从标记名取灯的种类；不是夜灯标记返回 false。</summary>
        internal static bool TryParseKind(string markerName, out string kind)
        {
            kind = null;
            if (markerName == null || !markerName.StartsWith(MarkerPrefix, StringComparison.Ordinal)) return false;
            string rest = markerName.Substring(MarkerPrefix.Length);
            int last = rest.LastIndexOf('_');
            if (last <= 0) return false;
            kind = rest.Substring(0, last);
            return true;
        }

        /// <summary>
        /// 每种灯的照明半径（米）、点光强度、光源比灯罩高出多少。点光按距离平方衰减，强度按灯高定：灯下地面约 1.6 倍暖光，五米外落到三成，星夜里是一圈看得清路的亮地；
        /// 光源往上提一点，灯下不至于一个白点、走近的人也不会被照得发白。
        /// 路灯（雕花路灯、铜灯柱、程序化灯笼）照得最远；石灯次之；护栏上的小风灯只照亮一圈护栏与桥面。
        /// </summary>
        internal static void Profile(string kind, out float range, out float intensity, out float lift)
        {
            switch (kind)
            {
                case "glass_street_lamp": range = 13f; intensity = 26f; lift = .7f; return;
                case "glass_brass_lamp_post": range = 12f; intensity = 24f; lift = .7f; return;
                case "lantern": range = 12f; intensity = 24f; lift = .7f; return;
                case "stone": range = 7.5f; intensity = 8f; lift = .5f; return;
                case "rail": range = 6f; intensity = 4.5f; lift = .4f; return;
                default: range = 8f; intensity = 10f; lift = .5f; return;
            }
        }
    }

    /// <summary>
    /// COMPAT（2026-10-01，2026-12-24 改）：天空岛路灯夜里照亮周围。
    ///
    /// 灯罩玻璃分进带自发光的材质，入夜就亮（生成器 sky_island_surface_materials，着色器按日照压暗）；
    /// 本类在夜里给玩家附近最多 <see cref="SkyIslandStreetLampRules.MaxLights"/> 盏灯各放一个点光源。
    /// 岛面、房屋、草木换成真正受光的着色器（SkyIslandSurface）之后，点光直接照得到它们，和官方角色、敌人、掉落是同一盏灯。
    /// 点光按距离平方衰减，灯头自己离光源不到一米，亮度是地面的二十多倍，会糊成一团白：亮着的灯位写进 <c>_SkyLampAt</c>，
    /// 物件着色器只拿它给灯头周围两米多的铁件、石柱减光，不拿它加光。
    ///
    /// 门控（AGENTS 4.12）：只在天空岛会话里存在；白天（系数为 0）Tick 是 O(1) 早返；
    /// 点光源第一次入夜才创建，之后复用；会话清理时 <see cref="Dispose"/> 销毁。
    /// </summary>
    internal sealed class SkyIslandStreetLamps : IDisposable
    {
        private struct Lamp
        {
            internal Vector3 Position;
            internal float Range;
            internal float Intensity;
            internal float Lift;
        }

        // 暖黄灯色（与灯罩玻璃的自发光色 #ffc27a 同色）。
        private static readonly Color LampColor = new Color(1f, 0.76f, 0.48f, 1f);

        private static readonly int LampAt = Shader.PropertyToID("_SkyLampAt"), LampCountId = Shader.PropertyToID("_SkyLampCount");

        private readonly Vector4[] spots = new Vector4[SkyIslandStreetLampRules.MaxLights];
        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly int[] chosen = new int[SkyIslandStreetLampRules.MaxLights];
        private readonly float[] chosenDistance = new float[SkyIslandStreetLampRules.MaxLights];
        private GameObject lightRoot;
        private Light[] lights;
        private bool published;
        private float appliedFactor = -1f;
        private float nextRefresh;

        internal int LampCount { get { return lamps.Count; } }

        internal void Apply(GameObject root)
        {
            if (root == null) throw new ArgumentNullException("root");
            foreach (Transform child in root.transform)
            {
                string kind;
                if (!SkyIslandStreetLampRules.TryParseKind(child.name, out kind)) continue;
                float range, intensity, lift;
                SkyIslandStreetLampRules.Profile(kind, out range, out intensity, out lift);
                lamps.Add(new Lamp { Position = child.position, Range = range, Intensity = intensity, Lift = lift });
            }
            lightRoot = new GameObject("SkyIslandStreetLamps");
            lightRoot.transform.SetParent(root.transform, false);
            Debug.Log("[SkyIsland] night lamps=" + lamps.Count);
        }

        internal void Tick(Vector3 viewer, Color sun)
        {
            if (lamps.Count == 0) return;
            float factor = SkyIslandStreetLampRules.NightFactor(sun.r, sun.g, sun.b);
            if (factor <= 0f)
            {
                if (published) Clear();
                return;
            }
            float now = Time.time;
            if (published && now < nextRefresh && Mathf.Abs(factor - appliedFactor) < 0.02f) return;
            nextRefresh = now + SkyIslandStreetLampRules.RefreshSeconds;
            appliedFactor = factor;
            int count = SelectNearest(viewer);
            EnsureLights();
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null) continue;
                bool on = i < count;
                if (on)
                {
                    Lamp lamp = lamps[chosen[i]];
                    light.transform.position = lamp.Position + Vector3.up * lamp.Lift;
                    light.range = lamp.Range;
                    light.intensity = lamp.Intensity * factor;
                    Vector3 at = light.transform.position;
                    spots[i] = new Vector4(at.x, at.y, at.z, factor);
                }
                if (light.enabled != on) light.enabled = on;
            }
            Shader.SetGlobalVectorArray(LampAt, spots);
            Shader.SetGlobalFloat(LampCountId, count);
            published = true;
        }

        /// <summary>挑离 viewer 最近、在 <see cref="SkyIslandStreetLampRules.SelectRadius"/> 以内的灯，按距离从近到远放进 chosen。</summary>
        private int SelectNearest(Vector3 viewer)
        {
            int count = 0;
            float limit = SkyIslandStreetLampRules.SelectRadius * SkyIslandStreetLampRules.SelectRadius;
            for (int index = 0; index < lamps.Count; index++)
            {
                Vector3 delta = lamps[index].Position - viewer;
                delta.y = 0f;
                float distance = delta.sqrMagnitude;
                if (distance > limit) continue;
                if (count == chosen.Length && distance >= chosenDistance[count - 1]) continue;
                int slot = count < chosen.Length ? count++ : count - 1;
                while (slot > 0 && chosenDistance[slot - 1] > distance)
                {
                    chosen[slot] = chosen[slot - 1];
                    chosenDistance[slot] = chosenDistance[slot - 1];
                    slot--;
                }
                chosen[slot] = index;
                chosenDistance[slot] = distance;
            }
            return count;
        }

        private void EnsureLights()
        {
            if (lights != null) return;
            lights = new Light[SkyIslandStreetLampRules.MaxLights];
            for (int i = 0; i < lights.Length; i++)
            {
                GameObject holder = new GameObject("NightLampLight_" + i);
                holder.transform.SetParent(lightRoot.transform, false);
                Light light = holder.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = LampColor;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lights[i] = light;
            }
        }

        private void Clear()
        {
            if (lights != null)
                for (int i = 0; i < lights.Length; i++)
                    if (lights[i] != null) lights[i].enabled = false;
            Shader.SetGlobalFloat(LampCountId, 0f);
            published = false;
            appliedFactor = -1f;
        }

        public void Dispose()
        {
            if (published) Clear();
            if (lightRoot != null) UnityEngine.Object.Destroy(lightRoot);
            lightRoot = null;
            lights = null;
            lamps.Clear();
            published = false;
        }
    }
}
