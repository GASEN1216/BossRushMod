// ============================================================================
// BestiaryFishingPatches.cs - 百兽志在官方钓鱼上的两个前缀（P9，计划 6.10；只服务百兽志，按 Patches/AGENTS.md 留在模块目录）
// ============================================================================
// 这是百兽志第二个写入点（第一个是岚潮加强），单独由 tests/BestiaryFishingGuard.py 守卫；百兽志其余文件仍不许有 Prefix。
// 1) Action_FishingV2.SpawnFish（私有异步方法，官方在落钩那一刻 TransToWaiting 里调）：交给 BestiaryFishingRuntime.BeforeOfficialSpawn 判档。
//    第 3 档（官方原样）返回 true，官方 SpawnFish 照常跑、一个字段都不碰；只有第 1、2 档返回 false 跳过它（不出鱼、官方也不扣饵）。
// 2) Action_FishingV2.OnUpdateAction：只对改写过的那一竿做事（BestiaryFishingRuntime 记着是哪个钓点的哪一竿，别的一律 O(1) 返回）：
//    等鱼时玩家收竿 → 这一竿作废；到了官方本该咬钩的时刻 → 把 catchInput 置真，借官方自己的收竿（TransToCancleBack）收掉动作，
//    所以永远走不到 currentFish 为空时的「Error:Spawn fish failed」。前缀不返回 bool，官方方法本体照常跑。
// 两个前缀都先看 BestiaryRuntimeModule.Current，判空即放行；异常吞掉只记一次：百兽志出错时官方照常钓鱼。
// ============================================================================

using System;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    [HarmonyPatch(typeof(Action_FishingV2), "SpawnFish")]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class BestiaryFishingSpawnPatch
    {
        private static bool warned;

        /// <summary>返回 true = 官方 SpawnFish 照常；false = 这一竿归百兽志（第 1、2 档），跳过官方出鱼。</summary>
        [HarmonyPrefix]
        private static bool Prefix(Action_FishingV2 __instance, Item ___baitItem)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || __instance == null) return true;
            try
            {
                return module.Fishing.BeforeOfficialSpawn(__instance, ___baitItem);
            }
            catch (Exception e)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + "判档出错（这一竿照官方钓）: " + e);
                }
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Action_FishingV2), "OnUpdateAction")]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class BestiaryFishingWaitPatch
    {
        private static bool warned;

        [HarmonyPrefix]
        private static void Prefix(Action_FishingV2 __instance, ref bool ___catchInput, float ___stateTimer, float ___waitTime)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || __instance == null) return;
            try
            {
                module.Fishing.BeforeOfficialUpdate(__instance, ref ___catchInput, ___stateTimer, ___waitTime);
            }
            catch (Exception e)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + "等鱼时出错（这一竿照官方收）: " + e);
            }
        }
    }
}
