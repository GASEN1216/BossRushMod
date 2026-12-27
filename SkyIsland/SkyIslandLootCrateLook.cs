using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：天空岛搜刮箱的外观（owner 2026-09-30 方案 A；2026-12-24 起换成观感包里重做的三件）。
    ///
    /// 交互、库存、鉴定与搜刮界面仍是官方 `InteractableLootbox`（<see cref="SkyIslandRewardCrate.Build"/>）；这里只把官方
    /// 「敌人死亡掉的包」模型藏起来，换成按档次的三种箱子：生活物资是苹果面包箱靠着木桶麦袋、航务补给是蒙着青布的长货箱、
    /// 星工遗存是长着风晶的铜边老箱子。
    /// - 三件都在观感包的小件架上（<see cref="SkyIslandKit"/>，造形在 tools/sky_island_surface/loot.py），整架在进岛装配时逐件核过。
    /// - 换不成就保留官方包的样子（可失败的装饰，箱子照样能搜）。
    /// - 只有视觉，不加实体碰撞：搜刮点落点只按中心 0.45 m 胶囊验过净空，整只箱子挡路会卡住窄桥。
    /// - 箱盖都朝后掀着，朝向先挑正面对着镜头又不压墙的；都压墙就照点位自己的朝向。
    /// - 箱子搜空后不跟着消失：官方包空了会隐藏整只（`hideIfEmpty`），木箱留在原地更像地上的东西。
    /// 由 <see cref="SkyIslandScavenging"/> 持有一个实例。
    /// </summary>
    internal sealed class SkyIslandLootCrateLook
    {
        /// <summary>三档的小件名，下标即 <see cref="SkyIslandLootTier"/>。</summary>
        internal static readonly string[] Looks = { "loot_supply", "loot_voyage", "loot_starworks" };
        private static readonly Color StarworksGlow = new Color(0.45f, 0.92f, 0.86f, 1f);
        /// <summary>先试贴着点位朝向的四面，再试斜着的四面。</summary>
        private static readonly float[] SquareTurns = { 0f, 90f, 180f, 270f }, SlantTurns = { 45f, 135f, 225f, 315f };

        private readonly SkyIslandKit kit;
        private bool warned;

        internal SkyIslandLootCrateLook(Transform sceneRoot)
        {
            kit = new SkyIslandKit(sceneRoot);
        }

        /// <summary>给一只刚建好的搜刮箱换外观；返回是否换成了。</summary>
        internal bool Apply(InteractableLootbox box, SkyIslandLootTier tier, float bearing)
        {
            if (box == null) return false;
            try
            {
                GameObject look = kit.Take(Looks[(int)tier], box.transform, Vector3.zero, Quaternion.identity);
                Bounds bounds = BoundsOf(look);
                look.transform.rotation = Quaternion.Euler(0f, ClearYaw(box.transform.position, bounds, bearing), 0f);
                foreach (Renderer renderer in box.GetComponentsInChildren<Renderer>(true))
                    if (renderer != null && !renderer.transform.IsChildOf(look.transform)
                        && renderer.GetComponentInParent<InteractMarker>() == null) renderer.enabled = false;
                if (box.hideIfEmpty == box.transform) box.hideIfEmpty = null;
                if (tier == SkyIslandLootTier.Starworks) AddGlow(look.transform, bounds);
                return true;
            }
            catch (Exception e)
            {
                if (!warned) Debug.LogWarning("[SkyIslandLoot] 搜刮箱换外观失败（保留官方包）：" + e.Message);
                warned = true;
                return false;
            }
        }

        /// <summary>整件的包围盒（件自己的坐标）。</summary>
        private static Bounds BoundsOf(GameObject look)
        {
            MeshFilter[] parts = look.GetComponentsInChildren<MeshFilter>(true);
            Bounds bounds = parts[0].sharedMesh.bounds;
            for (int i = 1; i < parts.Length; i++) bounds.Encapsulate(parts[i].sharedMesh.bounds);
            return bounds;
        }

        /// <summary>不压墙的朝向里挑正面最对着镜头的一个；全压墙就用点位自己的朝向。</summary>
        private static float ClearYaw(Vector3 position, Bounds bounds, float bearing)
        {
            Vector3 half = bounds.extents + new Vector3(0.02f, -0.05f, 0.02f);
            float facing = SkyIslandKit.Facing().eulerAngles.y;
            foreach (float[] turns in new[] { SquareTurns, SlantTurns })
            {
                float best = 0f, off = float.MaxValue;
                foreach (float turn in turns)
                {
                    float yaw = bearing + turn, away = Mathf.Abs(Mathf.DeltaAngle(yaw, facing));
                    if (away >= off) continue;
                    Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 centre = position + rotation * bounds.center + Vector3.up * 0.05f;
                    if (Physics.CheckBox(centre, half, rotation, Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask,
                        QueryTriggerInteraction.Ignore)) continue;
                    best = yaw;
                    off = away;
                }
                if (off < float.MaxValue) return best;
            }
            return bearing;
        }

        /// <summary>星工遗存：风晶里透出一点青光，远处也认得出是深处的箱子。灯抬到箱子上头，照得到四周的地面。建一次、没有每帧成本。</summary>
        private static void AddGlow(Transform parent, Bounds bounds)
        {
            GameObject glow = new GameObject("CrateGlow");
            glow.transform.SetParent(parent, false);
            glow.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y + 0.55f, bounds.center.z);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = StarworksGlow;
            light.intensity = 0.9f;
            light.range = 3.5f;
            light.shadows = LightShadows.None;
        }
    }
}
