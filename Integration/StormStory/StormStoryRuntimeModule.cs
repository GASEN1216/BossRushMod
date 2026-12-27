// ============================================================================
// StormStoryRuntimeModule.cs - 岚潮终局接力主线与《岚潮风录》宿主模块（独立模块，不膨胀 ModBehaviour）
// ============================================================================
// 职责：管理 BossRush_StormStory_v1 分槽数据、登记 StormStoryQuests 到共享投影、
// 驱动 StormStoryNoteBridge 镜像，并向日报提供首岚使 / 三岚使 / 岚君的触发期号查询。
// ============================================================================

using System;
using Saves;
using UnityEngine;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal sealed class StormStoryRuntimeModule : BossRushRuntimeModuleBase
    {
        internal const string LogTag = "[StormStory]";

        private static StormStoryRuntimeModule current;
        private ModBehaviour host;
        private StormStoryPersistence persistence;
        private StormStoryQuests quests;
        private StormStoryData data;
        private int openedSlot = -1;
        private float nextTick;

        public override string ModuleName { get { return "StormStory"; } }
        internal ModBehaviour Host { get { return host; } }
        internal StormStoryPersistence Persistence { get { return persistence; } }
        internal StormStoryData Data { get { return EnsureData() ? data : null; } }
        internal bool Writable { get { return persistence != null && persistence.Writable; } }
        internal int Slot { get { return openedSlot; } }

        private static readonly string[] StormCodexKeys =
        {
            "BossRush_StormEnvoy_Anchor",
            "BossRush_StormEnvoy_Derail",
            "BossRush_StormEnvoy_Longsail",
            StormLordHost.NameKey
        };

        private static readonly string[] StormEnvoyCodexKeys =
        {
            "BossRush_StormEnvoy_Anchor",
            "BossRush_StormEnvoy_Derail",
            "BossRush_StormEnvoy_Longsail"
        };

        public override void OnAwake(ModBehaviour owner)
        {
            current = this;
            host = owner;
            StormStoryText.InjectLocalization();
            persistence = new StormStoryPersistence(OnSlotChanged, CreateInitialData);
            StormStoryNoteBridge.EnsureRuntime();
            SkyIslandStoryService.ExtraResidentLine = StormStoryText.SkyIslandResidentLine;
            LastShiftYuXiang.ExtraStormLine = StormStoryText.YuXiangStormLine;
            CodexBossCatalog.ExtraStormKeys = CodexStormKeys;
            DailyReportContent.ExtraMilestoneHeadline = StormStoryText.DailyMilestoneHeadline;
            OfficialQuestProjection projection = owner != null && owner.OfficialQuestRuntime != null
                ? owner.OfficialQuestRuntime.Projection : null;
            quests = new StormStoryQuests(this, projection);
        }

        private static string[] CodexStormKeys()
        {
            if (!StormSurgeState.FlippedNow) return null;
            return MoonwatchRaidScene.Enabled ? StormCodexKeys : StormEnvoyCodexKeys;
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            StormStoryNoteBridge.RequestSync();
            if (quests != null) quests.RefreshAllMarkers();
            nextTick = 0f;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            float now = Time.unscaledTime;
            if (now < nextTick) return;
            nextTick = now + 1f;
            if (persistence != null) persistence.Tick();
            if (EnsureData()) RecordMilestonesIfDue();
            StormStoryNoteBridge.Tick();
        }

        public override void OnDestroy()
        {
            SkyIslandStoryService.ExtraResidentLine = null;
            LastShiftYuXiang.ExtraStormLine = null;
            CodexBossCatalog.ExtraStormKeys = null;
            DailyReportContent.ExtraMilestoneHeadline = null;
            if (quests != null) { quests.Dispose(); quests = null; }
            if (persistence != null) { persistence.Dispose(); persistence = null; }
            StormStoryNoteBridge.ResetStaticCaches();
            data = null;
            host = null;
            if (current == this) current = null;
        }

        internal bool Commit(Action<StormStoryData> mutate)
        {
            if (mutate == null || !EnsureData() || !Writable) return false;
            StormStoryData next = data.Clone();
            mutate(next);
            if (!persistence.Store(next)) return false;
            data = next;
            return true;
        }

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (slot < 0) return false;
            if (data == null || openedSlot != slot)
            {
                data = persistence.Load();
                openedSlot = slot;
            }
            return data != null && !persistence.HasWriteBarrier;
        }

        private void OnSlotChanged()
        {
            data = null;
            openedSlot = -1;
            if (quests != null) quests.OnSlotChanged();
            StormStoryNoteBridge.RequestSync();
        }

        private static StormStoryData CreateInitialData()
        {
            return new StormStoryData { SeenMilestones = CurrentMilestones() };
        }

        private static int CurrentMilestones()
        {
            int beaten = StormEnvoyHost.Beaten();
            int envoyMask = beaten & StormEnvoyRules.AllBeaten;
            int seen = 0;
            if (envoyMask != 0) seen |= StormStoryData.MilestoneFirstEnvoy;
            if (envoyMask == StormEnvoyRules.AllBeaten) seen |= StormStoryData.MilestoneAllEnvoys;
            if ((beaten & StormEnvoyRules.LordBeaten) != 0) seen |= StormStoryData.MilestoneStormLord;
            return seen;
        }

        private void RecordMilestonesIfDue()
        {
            if (!Writable || data == null) return;
            int unseen = CurrentMilestones() & ~data.SeenMilestones;
            if (unseen == 0) return;
            bool firstNow = (unseen & StormStoryData.MilestoneFirstEnvoy) != 0;
            bool allNow = (unseen & StormStoryData.MilestoneAllEnvoys) != 0;
            bool lordNow = (unseen & StormStoryData.MilestoneStormLord) != 0;

            int today = BestiaryLedger.ReportDay();
            Commit(next =>
            {
                if (firstNow) { next.SeenMilestones |= StormStoryData.MilestoneFirstEnvoy; next.FirstEnvoyDay = today; }
                if (allNow) { next.SeenMilestones |= StormStoryData.MilestoneAllEnvoys; next.AllEnvoysDay = today; }
                if (lordNow) { next.SeenMilestones |= StormStoryData.MilestoneStormLord; next.LordDay = today; }
            });
            StormStoryNoteBridge.RequestSync();
        }

        /// <summary>岚使或岚君倒下时立刻刷新任务投影、风录与日报期号。</summary>
        internal static void NotifyStormProgress()
        {
            StormStoryRuntimeModule m = current;
            if (m == null) return;
            if (m.EnsureData()) m.RecordMilestonesIfDue();
            StormStoryNoteBridge.RequestSync();
            StormStoryNoteBridge.Tick();
            if (m.quests != null) m.quests.Changed();
        }

        internal static void PrepareForStormProgress()
        {
            if (current == null) return;
            try { current.EnsureData(); }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " [WARN] Failed preparing the story save: " + e.Message); }
        }

        internal static bool FirstEnvoySlainOn(int reportDay)
        {
            return reportDay >= 1 && current != null && current.EnsureData() && current.data.FirstEnvoyDay == reportDay;
        }

        internal static bool AllEnvoysSlainOn(int reportDay)
        {
            return reportDay >= 1 && current != null && current.EnsureData() && current.data.AllEnvoysDay == reportDay;
        }

        internal static bool StormLordSlainOn(int reportDay)
        {
            return reportDay >= 1 && current != null && current.EnsureData() && current.data.LordDay == reportDay;
        }
    }
}
