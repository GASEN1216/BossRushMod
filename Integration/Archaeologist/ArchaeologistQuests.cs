// ============================================================================
// ArchaeologistQuests.cs - 考古学家的五条官方任务 590219–590223（owner 2026-12-04 授权，AGENTS.md §10）
// ============================================================================
// 依次：认识百兽、夜里和坏天气的怪、巢穴主、不该在那儿的东西、岚潮。前一条交了才出下一条。
// 判据全读百兽志的累计统计：接任务以前打过的也算，老档可以直接交。奖励是百兽志的消耗品与材料，走官方任务界面。
// Mod 分槽事实为权威，登记共享 OfficialQuestProjection（口径同 ZhurongMingQuest）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Quests;
using UnityEngine;

namespace BossRush
{
    internal sealed class ArchaeologistQuests : IOfficialQuestClient
    {
        internal const int FirstQuestId = 590219;
        internal const int GiverId = 5910;
        private const int Count = ArchaeologistPersistence.QuestCount;

        private readonly ArchaeologistRuntimeModule owner;
        private readonly OfficialQuestProjection projection;
        private bool deliveryActive;

        internal ArchaeologistQuests(ArchaeologistRuntimeModule owner, OfficialQuestProjection projection)
        {
            this.owner = owner;
            this.projection = projection;
            if (projection == null) { Debug.LogWarning(ArchaeologistRuntimeModule.LogTag + " 官方任务核心没准备好，考古学家的任务没注册"); return; }
            for (int i = 0; i < Count; i++) projection.Register(Build(i));
        }

        private static string NameKey(int i) { return "BossRush_Archaeologist_Quest" + (i + 1) + "_Name"; }
        private static string BodyKey(int i) { return "BossRush_Archaeologist_Quest" + (i + 1) + "_Description"; }

        internal static void InjectLocalization()
        {
            for (int i = 0; i < Count; i++)
            {
                LocalizationHelper.InjectLocalization(NameKey(i), ArchaeologistText.QuestName(i));
                LocalizationHelper.InjectLocalization(BodyKey(i), ArchaeologistText.QuestBody(i));
            }
        }

        private OfficialQuestBinding Build(int i)
        {
            return new OfficialQuestBinding
            {
                QuestId = FirstQuestId + i, GiverId = GiverId, ObjectName = "BossRush_Archaeologist_OfficialQuest" + (i + 1),
                NameKey = NameKey(i), DescriptionKey = BodyKey(i), Client = this,
                CanOffer = () => CanOffer(i), CanDeliver = () => CanDeliver(i),
                IsAccepted = () => owner.Data != null && owner.Data.Accepted == i + 1,
                IsDelivered = () => owner.Data != null && owner.Data.IsDone(i),
                RewardPaid = () => owner.Data != null && owner.Data.IsDone(i),
                StateStamp = () => Stamp(i),
                Accept = (out string message) => Accept(i, out message),
                Deliver = (out string message) => Deliver(i, out message),
                BeginDelivery = (Func<bool> collect, out string message) => BeginDelivery(i, collect, out message),
                EndDelivery = EndDelivery,
                DeliverBlocked = () => ArchaeologistText.QuestNotYet,
                Tasks = new[]
                {
                    new OfficialQuestTaskBinding
                    {
                        TaskId = 1, Done = () => Progress(i) >= Goal(i),
                        Description = () => Goal(i) > 1
                            ? ArchaeologistText.QuestGoal(i) + " " + Math.Min(Progress(i), Goal(i)) + "/" + Goal(i)
                            : ArchaeologistText.QuestGoal(i),
                        ExtraHint = () => ArchaeologistText.QuestHint(i)
                    }
                },
                RewardItems = Rewards(i)
            };
        }

        private static int Goal(int i) { return i == 0 ? 5 : i == 1 ? 2 : 1; }

        private static OfficialQuestItemStack[] Rewards(int i)
        {
            switch (i)
            {
                case 0: return new[] { new OfficialQuestItemStack(BestiaryItemIds.SeedBait, 2), new OfficialQuestItemStack(BestiaryItemIds.Lure, 1) };
                case 1: return new[] { new OfficialQuestItemStack(BestiaryItemIds.BeeswaxCandle, 2), new OfficialQuestItemStack(BestiaryItemIds.RepellentSmoke, 1) };
                case 2: return new[] { new OfficialQuestItemStack(BestiaryItemIds.LairToken, 1) };
                case 3: return new[] { new OfficialQuestItemStack(BestiaryItemIds.BeastTideHorn, 1) };
                default: return new[] { new OfficialQuestItemStack(BestiaryItemIds.StormCrystal, 2) };
            }
        }

        // ---------------- 判据 ----------------

        internal static int Known(Func<BestiaryFamily, bool> match)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            if (d == null) return 0;
            int n = 0;
            foreach (BestiaryFamily family in BestiaryData.Catalog.Families)
                if (match(family) && BestiaryLedgerRules.Kills(d, family.Id) > 0) n++;
            return n;
        }

        internal static int KnownBiomes()
        {
            BestiarySaveData d = BestiaryLedger.Data;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (d != null)
                foreach (BestiaryFamily family in BestiaryData.Catalog.Families)
                    if (family.Biome != "all" && BestiaryLedgerRules.Kills(d, family.Id) > 0) seen.Add(family.Biome);
            return seen.Count;
        }

        private static int Progress(int i)
        {
            switch (i)
            {
                case 0: return Known(f => true);
                case 1: return Known(f => f.Slot == BestiarySlot.Night || f.Slot == BestiarySlot.Weather);
                case 2: return Known(f => f.Slot == BestiarySlot.Lair);
                case 3: return Known(f => f.Slot == BestiarySlot.Mimic || f.Slot == BestiarySlot.Event);
                default: return StormSurgeState.FlippedNow ? 1 : 0;
            }
        }

        private int Stamp(int i)
        {
            ArchaeologistData d = owner.Data;
            if (d == null) return 0;
            return d.Accepted == i + 1 ? 1 + Math.Min(Progress(i), Goal(i)) : d.IsDone(i) ? 100 : d.Accepted == 0 && Unlocked(d, i) ? 200 : 0;
        }

        private static bool Unlocked(ArchaeologistData d, int i) { return d.Met && (i == 0 || d.IsDone(i - 1)); }

        private static bool PlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead;
        }

        private bool CanOffer(int i)
        {
            ArchaeologistData d = owner.Data;
            return d != null && owner.Writable && d.Accepted == 0 && !d.IsDone(i) && Unlocked(d, i)
                && ArchaeologistRuntimeModule.InBase() && PlayerAlive();
        }

        private bool CanDeliver(int i)
        {
            ArchaeologistData d = owner.Data;
            return d != null && owner.Writable && d.Accepted == i + 1 && !d.IsDone(i) && Progress(i) >= Goal(i)
                && ArchaeologistRuntimeModule.InBase() && PlayerAlive();
        }

        private bool Accept(int i, out string message)
        {
            message = ArchaeologistText.QuestLater;
            if (!CanOffer(i) || !owner.Commit(d => d.Accepted = i + 1)) return false;
            message = ArchaeologistText.QuestAccept(i);
            Changed();
            return true;
        }

        private bool Deliver(int i, out string message)
        {
            message = ArchaeologistText.QuestNotYet;
            if (!CanDeliver(i) || !owner.Commit(d => { d.Accepted = 0; d.Done |= 1 << i; })) return false;
            message = ArchaeologistText.QuestFinish(i);
            Changed();
            return true;
        }

        private bool BeginDelivery(int i, Func<bool> collect, out string message)
        {
            message = ArchaeologistText.QuestLater;
            if (deliveryActive || !CanDeliver(i) || !owner.Persistence.BeginDelivery(collect)) return false;
            deliveryActive = true;
            message = null;
            return true;
        }

        private void EndDelivery(bool committed)
        {
            deliveryActive = false;
            if (owner.Persistence != null) owner.Persistence.EndDelivery(committed);
        }

        internal void Prepare(QuestGiver giver) { if (projection != null) projection.PrepareGiver(giver); }
        internal void Changed() { if (projection != null) projection.NotifyProgressChanged(this); }
        internal void OnSlotChanged() { deliveryActive = false; }

        string IOfficialQuestClient.LogTag { get { return ArchaeologistRuntimeModule.LogTag; } }
        bool IOfficialQuestClient.Ready { get { return owner.Data != null; } }
        int IOfficialQuestClient.Slot { get { return owner.Slot; } }
        void IOfficialQuestClient.BeginTick() { }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) OfficialQuestGiverLocator.RefreshMarker(owner.Giver); }
        void IOfficialQuestClient.RefreshMarkers() { OfficialQuestGiverLocator.RefreshMarker(owner.Giver); }

        internal void Dispose() { if (projection != null) projection.UnregisterClient(this); }
    }
}
