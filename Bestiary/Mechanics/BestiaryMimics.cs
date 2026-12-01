// ============================================================================
// BestiaryMimics.cs - 拟态（P11，走法 mimic）装的那只箱子：套上、裂开、悄悄收走
// ============================================================================
// 箱子是官方资源，不另做模型：官方战利品箱预制体 GameplayDataSettings.Prefabs.LootBoxPrefab（鸭科夫源码
//   TeamSoda.Duckov.Core/Duckov/Utilities/GameplayDataSettings.cs 的 Prefabs.LootBoxPrefab，官方尸体箱 / 地上搜集箱用的同一个），
//   经 SkyIsland/SkyIslandRewardCrate.Build 建（天空岛、末班编组站、潮闸镇的箱子都走它：未激活时摘掉 LootBoxLoader 的随机显隐、
//   建独立的 12 格本地库存；searchCache=true 时交互名「搜集」、去掉「搬起」）。库存是空的——走近到 3 米它就现形，摸不到箱子里。
// 箱子挂在拟态自己的角色根下（跟着它、随它销毁）；拟态本身照伏击沉在地下（招式层 StartAmbush），所以看上去就是一只箱子。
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
                return box.gameObject;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 拟态的箱子建不出来 " + familyId + "：" + e.Message);
                return null;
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
