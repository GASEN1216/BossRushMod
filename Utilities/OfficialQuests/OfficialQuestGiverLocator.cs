using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Quests;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 官方给予者（基地的 Jeff 等）的唯一查找口：全仓库只有这里一处 <c>FindObjectsOfType&lt;QuestGiver&gt;</c>。
    /// 通过官方 Start 登记。Mod 迟加载时按场景补查一次，包括未激活的给予者。
    /// 扫描失败或已登记对象失效才重试，所有入口共用同一份有界预算。
    /// 头顶标记刷新走官方私有 <c>RefreshInspectionIndicator</c>（官方只在任务列表变化时自己刷，我们的事实变化不经那些事件）。
    /// </summary>
    internal static class OfficialQuestGiverLocator
    {
        private const int ScanBudgetPerScene = 12;
        private const float ScanInterval = 1f;

        private static readonly MethodInfo RefreshIndicatorMethod = AccessTools.Method(typeof(QuestGiver), "RefreshInspectionIndicator");
        private static readonly Dictionary<int, QuestGiver> found = new Dictionary<int, QuestGiver>();
        private static int generation, cachedGeneration = -1, scans;
        private static float nextScan;
        private static bool scanComplete;

        /// <summary>场景切换：缓存作废、预算重置。</summary>
        internal static void NotifySceneChanged()
        {
            generation++;
        }

        private static void EnsureScene()
        {
            if (cachedGeneration == generation) return;
            cachedGeneration = generation;
            found.Clear();
            scans = 0;
            nextScan = 0f;
            scanComplete = false;
        }

        internal static void Register(QuestGiver candidate)
        {
            if (candidate == null) return;
            EnsureScene();
            int key = (int)candidate.ID;
            QuestGiver current;
            if (!found.TryGetValue(key, out current) || current == null || (int)current.ID != key)
                found[key] = candidate;
        }

        internal static bool TryFind(QuestGiverID id, out QuestGiver giver)
        {
            giver = null;
            EnsureScene();
            QuestGiver cached;
            if (found.TryGetValue((int)id, out cached))
            {
                if (cached != null && cached.ID == id) { giver = cached; return true; }
                found.Remove((int)id);
                // 同 ID 可能有备选实例，此前保留了第一个。
                scanComplete = false;
            }
            if (scanComplete) return false;
            if (scans >= ScanBudgetPerScene || Time.unscaledTime < nextScan) return false;
            scans++;
            nextScan = Time.unscaledTime + ScanInterval;
            QuestGiver[] candidates;
            try { candidates = UnityEngine.Object.FindObjectsOfType<QuestGiver>(true); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[OfficialQuest] [WARNING] 扫描官方给予者失败: " + e.Message);
                return false;
            }
            for (int i = 0; i < candidates.Length; i++) Register(candidates[i]);
            scanComplete = true;
            return found.TryGetValue((int)id, out giver) && giver != null;
        }

        /// <summary>让一位给予者重算头顶标记（反射官方私有方法，失败只记日志）。</summary>
        internal static void RefreshMarker(QuestGiver giver)
        {
            if (giver == null || RefreshIndicatorMethod == null) return;
            try { RefreshIndicatorMethod.Invoke(giver, null); }
            catch (Exception e) { ModBehaviour.DevLog("[OfficialQuest] [WARNING] 任务标记刷新失败: " + e.Message); }
        }

        /// <summary>按给予者整数刷标记（客户端目录不引用官方类型时用）。找不到返回 false。</summary>
        internal static bool RefreshMarkerFor(int giverId)
        {
            QuestGiver giver;
            if (!TryFind((QuestGiverID)giverId, out giver)) return false;
            RefreshMarker(giver);
            return true;
        }

        internal static void ResetStaticCaches()
        {
            found.Clear();
            cachedGeneration = -1;
            generation = 0;
            scans = 0;
            scanComplete = false;
            nextScan = 0f;
        }
    }
}
