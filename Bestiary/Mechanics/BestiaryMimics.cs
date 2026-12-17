// ============================================================================
// BestiaryMimics.cs - 拟态（P11，走法 mimic）装的那只箱子：套上、裂开、悄悄收走
// ============================================================================
// 箱子是官方资源，不另做模型：官方战利品箱预制体 GameplayDataSettings.Prefabs.LootBoxPrefab（鸭科夫源码
//   TeamSoda.Duckov.Core/Duckov/Utilities/GameplayDataSettings.cs 的 Prefabs.LootBoxPrefab，官方尸体箱 / 地上搜集箱用的同一个），
//   经 SkyIsland/SkyIslandRewardCrate.Build 建（天空岛、末班编组站、潮闸镇的箱子都走它：未激活时摘掉 LootBoxLoader 的随机显隐、
//   建独立的 12 格本地库存；searchCache=true 时交互名「搜集」、去掉「搬起」）。库存是空的——走近到 3 米它就现形，摸不到箱子里。
// 仓库货箱复用该家族的货箱网格覆盖官方尸体包外观。箱子挂在角色根下；拟态本身照伏击沉在地下（招式层 StartAmbush）。
// 现形：箱子当场销毁，同时放木屑纸屑（特效库 BestiaryFxCrateBurst，登记表 gait_mimic）。注销 / 关闭：悄悄销毁，不放特效。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryMimics
    {
        /// <summary>给拟态套上箱子（朝向随拟态）。建不出来返回 null（拟态照样潜伏，只是没有箱子；记一次 Dev 日志）。</summary>
        internal static GameObject Disguise(CharacterMainControl mimic, string familyId)
        {
            if (mimic == null) return null;
            try
            {
                Transform root = mimic.transform;
                string error;
                InteractableLootbox box = SkyIslandRewardCrate.Build(root, root.position, root.eulerAngles.y,
                    "BossRush_BestiaryMimic_" + familyId, out error, true);
                if (box == null)
                {
                    ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 拟态的箱子建不出来 " + familyId + "：" + error);
                    return null;
                }
                if (familyId == "wh_mimic") DressWarehouseBox(box);
                return box.gameObject;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 拟态的箱子建不出来 " + familyId + "：" + e.Message);
                return null;
            }
        }

        private static void DressWarehouseBox(InteractableLootbox box)
        {
            // 官方尸体箱的肉身、底托都在此模型节点；交互、碰撞和库存留在原对象上。
            Transform original = box.transform.Find("Model/BBQChicken");
            if (original == null) return;
            Renderer meat = original.GetComponent<Renderer>();
            Transform tray = original.Find("rr");
            Renderer plate = tray == null ? null : tray.GetComponent<Renderer>();
            if (meat == null) return;
            GameObject skin = null;
            bool acquired = false;
            try
            {
                var template = BestiaryBodyAssets.Acquire(BestiaryProps.ModelPrefix + "wh_mimic_cargo_box", BestiaryBodyKind.Bounce);
                acquired = true;
                skin = UnityEngine.Object.Instantiate(template, box.transform, false);
                skin.AddComponent<BestiaryPropLease>();
                acquired = false;
                skin.name = "WarehouseMimicCarton";
                meat.enabled = false;
                if (plate != null) plate.enabled = false;
            }
            catch (Exception e)
            {
                if (acquired) BestiaryBodyAssets.Release();
                if (skin != null) UnityEngine.Object.Destroy(skin);
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "仓库拟态保留官方搜集箱外观：" + e.Message);
            }
        }

        /// <summary>现形：箱子裂开（木屑纸屑），当场销毁。</summary>
        internal static void Crack(GameObject box, Vector3 at)
        {
            BestiaryFxCrateBurst.Launch(at);
            Remove(box);
        }

        /// <summary>注销 / 关闭：悄悄收走箱子。幂等。</summary>
        internal static void Remove(GameObject box)
        {
            if (box == null) return;
            try
            {
                box.SetActive(false);
                UnityEngine.Object.Destroy(box);
            }
            catch (Exception) { /* 宿主防崩：箱子随拟态一起销毁时可能已经没了 */ }
        }
    }
}
