// ============================================================================
// BestiarySpawnerPatches.cs - 百兽志在官方刷怪上的接点：三个只读后置（只服务百兽志，按 Patches/AGENTS.md 留在模块目录）
// ============================================================================
// 1) CharacterSpawnerRoot.AddCreatedCharacter：官方每创建一个角色都会调（RandomCharacterSpawner / WaveCharacterSpawner 的 CreateAt
//    状态机，2026-11-29 用 il_refs 核过）。记下角色引用、出生位置与刷怪根的子场景（BestiaryRoster）。
// 2) RandomCharacterSpawner.Init / WaveCharacterSpawner.Init：官方刷怪根在关卡初始化时调它（编组 CharacterSpawnerGroup 会逐个调子刷怪器）。
//    只读它公开的点位 spawnPoints 与敌人表 randomPresetInfos，敌人表里有家族底模时把全部点位记成刷点（这趟没抽中的点也算）。
//    子场景按官方的口径取：官方紧接着就把 relatedScene 设成 SceneManager.GetActiveScene().buildIndex（CharacterSpawnerRoot.Init）。
// 都不改官方角色、刷怪器与刷怪根的任何字段，也不跳过、不重放官方方法。官方敌人、任务计数、OnStartEvent / OnAllDeadEvent 全部原样。
// 先看 BestiaryRuntimeModule.Current，判空即返回；异常吞掉只记一次：百兽志出错时官方照常刷自己的怪。
// ============================================================================

using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [HarmonyPatch(typeof(CharacterSpawnerRoot), nameof(CharacterSpawnerRoot.AddCreatedCharacter))]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class BestiarySpawnerCreatedPatch
    {
        private static bool warned;

        [HarmonyPostfix]
        private static void Postfix(CharacterSpawnerRoot __instance, CharacterMainControl c)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || c == null || __instance == null) return;
            try
            {
                module.OnOfficialCreated(c, __instance.RelatedScene);
            }
            catch (Exception e)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning(BestiaryData.LogPrefix + "记录官方角色时出错（官方照常刷怪）: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(RandomCharacterSpawner), nameof(RandomCharacterSpawner.Init))]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class BestiaryRandomSpawnerInitPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RandomCharacterSpawner __instance)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || __instance == null) return;
            BestiarySpawnerPointsForward.Forward(module, __instance.spawnPoints, __instance.randomPresetInfos);
        }
    }

    [HarmonyPatch(typeof(WaveCharacterSpawner), nameof(WaveCharacterSpawner.Init))]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class BestiaryWaveSpawnerInitPatch
    {
        [HarmonyPostfix]
        private static void Postfix(WaveCharacterSpawner __instance)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || __instance == null) return;
            BestiarySpawnerPointsForward.Forward(module, __instance.spawnPoints, __instance.randomPresetInfos);
        }
    }

    internal static class BestiarySpawnerPointsForward
    {
        private static bool warned;

        internal static void Forward(BestiaryRuntimeModule module, Points points, System.Collections.Generic.List<CharacterRandomPresetInfo> presets)
        {
            try
            {
                module.OnOfficialSpawnerInit(points, presets, SceneManager.GetActiveScene().buildIndex);
            }
            catch (Exception e)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning(BestiaryData.LogPrefix + "记录官方刷怪点位时出错（官方照常刷怪）: " + e);
            }
        }
    }
}
