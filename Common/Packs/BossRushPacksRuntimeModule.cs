// ============================================================================
// BossRushPacksRuntimeModule.cs - 工坊包的玩家提示
// ============================================================================
// 进基地后各提示一次（官方 NotificationText），并写一行到 Player.log 方便排查：
//   1. 某个包的资源版本落后：按未装处理，提示更新。
//   2. 勾选了某个包，但它的硬依赖（例如挑战模式要竞技场）没生效。
//   3. 合集与拆分版核心同时订阅：官方按 name 只加载其中一个。
//   4. 游戏运行中改了资源包的勾选：重启后生效。
// 没有勾选的包不提示：玩家按官方 Mod 列表自己选（2026-12-21 owner 拍板）。
// 合集布局下只做第 3 条的只读检查；不订阅官方事件。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using Duckov.Modding;
using Duckov.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BossRushPacksRuntimeModule : BossRushRuntimeModuleBase
    {
        private readonly List<string> pendingCN = new List<string>();
        private readonly List<string> pendingEN = new List<string>();
        private readonly HashSet<string> tickedAtStart = new HashSet<string>(StringComparer.Ordinal);
        private bool statusSubscribed;
        private bool restartNoticeQueued;
        private bool inBase;

        public override string ModuleName { get { return "BossRushPacks"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            List<BossRushInstalledMod> installed = BossRushPacks.SnapshotInstalledMods();
            bool split = BossRushPacks.IsSplitEdition;
            Debug.Log("[BossRush] 工坊布局：" + (split ? "拆分版核心，已生效的包 " + DescribeActive() : "合集（全部内容内置）"));

            int coreCopies = 0;
            bool anySplitCore = false;
            for (int i = 0; i < installed.Count; i++)
            {
                if (!string.Equals(installed[i].Name, BossRushPacks.CoreInfoName, StringComparison.Ordinal)) continue;
                coreCopies++;
                if (IsSplitCoreDirectory(installed[i].Directory)) anySplitCore = true;
            }
            if (coreCopies > 1 && anySplitCore)
                Queue("主 Mod「异象 · Anomaly」和「异象 · 核心」都订阅了，游戏只会加载其中一个，留一个就好。",
                    "Both the main mod \"Anomaly\" and \"Anomaly · Core\" are subscribed. Only one of them loads; keep one.");
            if (!split) return;

            IList<string> outdated = BossRushPacks.OutdatedPacks;
            for (int i = 0; i < outdated.Count; i++)
            {
                BossRushPackDefinition pack = BossRushPacks.Find(outdated[i]);
                Queue("「" + pack.NameCN + "」需要更新，更新前先不加载。",
                    "\"" + pack.NameEN + "\" needs an update and stays off until it is updated.");
            }
            IList<string> missing = BossRushPacks.PacksMissingDependency;
            for (int i = 0; i < missing.Count; i++)
            {
                BossRushPackDefinition pack = BossRushPacks.Find(missing[i]);
                BossRushPackDefinition dep = FirstMissingDependency(pack);
                if (dep == null) continue;
                Queue("「" + pack.NameCN + "」要先订阅并勾选「" + dep.NameCN + "」。",
                    "\"" + pack.NameEN + "\" needs \"" + dep.NameEN + "\" subscribed and enabled.");
            }

            for (int i = 0; i < installed.Count; i++)
                if (installed[i].Ticked && installed[i].Name.StartsWith(BossRushPacks.PackInfoPrefix, StringComparison.Ordinal))
                    tickedAtStart.Add(installed[i].Name);
            if (!statusSubscribed)
            {
                ModManager.OnModStatusChanged += OnModStatusChanged;
                statusSubscribed = true;
            }
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            // 基地的附加子场景也算基地；整场景切换到别处才算离开。
            bool isBase = SceneRuntimeGate.IsBaseHubSceneName(context.SceneName);
            if (isBase || context.LoadMode == LoadSceneMode.Single) inBase = isBase;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (pendingCN.Count == 0 || !inBase || !LevelManager.AfterInit) return;
            for (int i = 0; i < pendingCN.Count; i++)
            {
                string text = L10n.T(pendingCN[i], pendingEN[i]);
                try { NotificationText.Push(text); }
                catch (Exception e) { Debug.LogWarning("[BossRush] 工坊包提示推送失败: " + e.Message); }
            }
            pendingCN.Clear();
            pendingEN.Clear();
        }

        public override void OnDestroy()
        {
            if (statusSubscribed)
            {
                ModManager.OnModStatusChanged -= OnModStatusChanged;
                statusSubscribed = false;
            }
            pendingCN.Clear();
            pendingEN.Clear();
            tickedAtStart.Clear();
            restartNoticeQueued = false;
        }

        private void OnModStatusChanged()
        {
            if (restartNoticeQueued) return;
            HashSet<string> now = new HashSet<string>(StringComparer.Ordinal);
            List<BossRushInstalledMod> installed = BossRushPacks.SnapshotInstalledMods();
            for (int i = 0; i < installed.Count; i++)
                if (installed[i].Ticked && installed[i].Name.StartsWith(BossRushPacks.PackInfoPrefix, StringComparison.Ordinal))
                    now.Add(installed[i].Name);
            if (now.SetEquals(tickedAtStart)) return;
            restartNoticeQueued = true;
            Queue("内容包的勾选变了，重启游戏后生效。", "Your content pack selection changed. Restart the game to apply it.");
        }

        private void Queue(string cn, string en)
        {
            pendingCN.Add(cn);
            pendingEN.Add(en);
            Debug.Log("[BossRush] [WARNING] " + cn);
        }

        private static BossRushPackDefinition FirstMissingDependency(BossRushPackDefinition pack)
        {
            if (pack == null) return null;
            for (int i = 0; i < pack.HardDeps.Length; i++)
                if (!BossRushPacks.IsOn(pack.HardDeps[i])) return BossRushPacks.Find(pack.HardDeps[i]);
            return null;
        }

        private static string DescribeActive()
        {
            List<string> on = new List<string>();
            for (int i = 0; i < BossRushPacks.Definitions.Length; i++)
                if (BossRushPacks.IsOn(BossRushPacks.Definitions[i].Id)) on.Add(BossRushPacks.Definitions[i].Id);
            return on.Count == 0 ? "（无）" : string.Join(", ", on.ToArray());
        }

        private static bool IsSplitCoreDirectory(string directory)
        {
            try
            {
                string path = string.IsNullOrEmpty(directory) ? null : Path.Combine(directory, BossRushPacks.EditionFileName);
                return path != null && File.Exists(path) && File.ReadAllText(path).Contains("\"core\"");
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
