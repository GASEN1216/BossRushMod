// ============================================================================
// ArchaeologistTalk.cs - 和考古学家的一次对话（官方 DialogueUI）
// ============================================================================
// 开场：说外头的变化、给图鉴。聊天：头一回聊就说「底下有人打呼噜」并问下不下去；以后先说没说过的见闻，再随机说一段。
// 提过以后，下去走他身上第三个选项「百兽厅」（ArchaeologistRuntimeModule.OfferHollow）。
// 厅里聊天只问回不回。按 ESC 取消、人走开、切图都从取消源收场；弹窗与卷入在对话框关掉以后才出现。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed class ArchaeologistTalk
    {
        private const string Key = "BossRush_Archaeologist_Line";

        private readonly ArchaeologistRuntimeModule owner;
        private readonly DuckovDialogueActor actor;
        private readonly CharacterMainControl player;
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private bool subscribed;

        internal ArchaeologistTalk(ArchaeologistRuntimeModule owner, DuckovDialogueActor actor)
        {
            this.owner = owner;
            this.actor = actor;
            player = CharacterMainControl.Main;
        }

        private bool Valid
        {
            get
            {
                return !cancellation.IsCancellationRequested && actor != null && actor.isActiveAndEnabled && player != null
                    && player == CharacterMainControl.Main && !player.Health.IsDead && ArchaeologistRuntimeModule.InBase();
            }
        }

        internal void Run(bool introduction, Action closed)
        {
            UIInputManager.OnCancelEarly += OnCancel;
            subscribed = true;
            RunAsync(introduction, closed).Forget();
        }

        private async UniTaskVoid RunAsync(bool introduction, Action closed)
        {
            Action after = null;
            try
            {
                if (BeastHollowSession.Current != null) await InHollow(x => after = x);
                else if (introduction) await Introduce();
                else await Chat(x => after = x);
            }
            catch (OperationCanceledException) { after = null; }
            catch (Exception e) { Debug.LogWarning(ArchaeologistRuntimeModule.LogTag + " 话说到一半：" + e); }
            finally
            {
                Detach();
                closed();
            }
            if (after == null || player == null || player != CharacterMainControl.Main) return;
            // 官方对话框收起要一两帧，弹窗和扭曲等它收干净。
            await UniTask.DelayFrame(3);
            after();
        }

        private async UniTask<bool> Say(string[][] lines, string key)
        {
            if (!Valid) return false;
            int failures = DialogueManager.SequenceFailureSerial;
            await DialogueManager.ShowDialogueSequenceBilingual(actor, lines, Key + key, cancellation.Token);
            return Valid && failures == DialogueManager.SequenceFailureSerial;
        }

        // ---------------- 头一回见面 ----------------

        private async UniTask Introduce()
        {
            bool owns = OwnsBook();
            try { await Say(ArchaeologistText.Intro(owns), "_Intro"); }
            catch (OperationCanceledException) { if (player == null || player != CharacterMainControl.Main) return; }
            // 跳过台词也算见过；图鉴照给。
            if (!ArchaeologistRuntimeModule.InBase() || !owner.Commit(d => d.Met = true)) return;
            GiveBook(owns);
            owner.NotifyQuests();
        }

        private static bool OwnsBook() { return ItemUtilities.GetItemCount(BossRushItemIds.CodexBook) > 0; }

        /// <summary>图鉴和「给过了」同一批落盘；这会儿给不出去就留到下次聊天。</summary>
        private void GiveBook(bool owns)
        {
            ArchaeologistData data = owner.Data;
            if (data == null || data.Book) return;
            if (owns) { owner.Commit(d => d.Book = true); return; }
            if (!OfficialQuestItems.CanCollectAssets(false) || !owner.Persistence.BeginDelivery(OfficialQuestItems.AssetCollector(false))) return;
            bool given = false;
            var made = new List<ItemStatsSystem.Item>();
            OfficialQuestRewardReservation receipt = null;
            try
            {
                string reason;
                given = OfficialQuestItems.TryCreate(new[] { new OfficialQuestItemStack(BossRushItemIds.CodexBook, 1) }, made, out reason)
                    && OfficialQuestItems.TryGive(made, false, out receipt, out reason) && owner.Commit(d => d.Book = true);
            }
            finally
            {
                if (receipt != null)
                {
                    if (given) receipt.Commit();
                    receipt.Dispose(); // 没确认的在这里退回
                }
                if (!given) OfficialQuestItems.Discard(made);
                owner.Persistence.EndDelivery(given);
            }
        }

        // ---------------- 聊天 ----------------

        private async UniTask Chat(Action<Action> then)
        {
            ArchaeologistData data = owner.Data;
            if (data == null) return;
            if (!data.Book) GiveBook(OwnsBook());
            if (data.HollowKnown)
            {
                int slot = owner.Slot;
                var story = MyriadNews.Story();
                if (story != null && story.Arrived && owner.LastMyriadSlot != slot)
                {
                    if (await Say(ArchaeologistText.MyriadSeen, "_MyriadSeen") && owner.Slot == slot)
                        owner.LastMyriadSlot = slot;
                    return;
                }
                if (story != null && story.Arrived && story.Hidden == 7 && owner.LastSurveySlot != slot)
                {
                    int choice = await DialogueManager.ShowMultipleChoiceBilingual(actor, ArchaeologistText.MyriadChoices,
                        0f, Key + "_MyriadAsk", cancellation.Token);
                    if (!Valid || owner.Slot != slot) return;
                    if (choice == 0)
                    {
                        if (await Say(ArchaeologistText.MyriadSurvey, "_MyriadSurvey") && owner.Slot == slot)
                            owner.LastSurveySlot = slot;
                        return;
                    }
                    // 改天再听时继续聊原有话题，手记仍可再问。
                }
            }
            var dam = MoonwatchRuntimeModule.Story;
            if (dam != null && dam.Writable && MoonwatchRuntimeModule.Visits?.First == false)
            {
                var street = MoonwatchRuntimeModule.Zones;
                if (street != null && street.FairNews(1))
                {
                    if (await Say(new[] { new[] { "赶集那天，连老观测员都下了山。他坐在台下，拿观测本记戏词。", "Even the old observer came down for the fair. He sat by the stage copying the lyrics into his logbook." } }, "_OldStreet"))
                        street.HeardFair(1);
                    return;
                }
                var notes = MoonwatchRuntimeModule.Zones?.Current.Notes ?? 0;
                int slot = owner.Slot;
                if ((notes & 32) != 0 && owner.LastFalseMoonSlot != slot)
                {
                    if (await Say(new[] { MoonwatchText.Pair("AR-11") }, "_FalseMoon")) owner.LastFalseMoonSlot = slot;
                    return;
                }
                var state = dam.Current;
                int day = BestiaryLedger.CurrentDay();
                if (state.Delivered && (owner.LastTracksSlot != slot || owner.LastTracksDay != day))
                {
                    if (!await Say(new[] { MoonwatchNews.Tracks() }, "_Tracks")) return;
                    owner.LastTracksSlot = slot;
                    owner.LastTracksDay = day;
                    if (MoonwatchNews.Late && !await Say(new[] { MoonwatchText.Pair("AR-10") }, "_Wind")) return;
                    if ((state.Told & MoonwatchStoryData.PaperMoon) != 0) return;
                }
                if ((state.Told & MoonwatchStoryData.OldFilm) == 0)
                {
                    if (await Say(new[] { MoonwatchText.Pair("AR-01") }, "_OldFilm")) dam.Told(MoonwatchStoryData.OldFilm);
                    return;
                }
                var finale = dam.ArchaeologistFinale();
                if (finale != null)
                {
                    if (await Say(finale, "_Headcount") && owner.Slot == slot)
                        dam.Told(MoonwatchStoryData.Headcount | MoonwatchStoryData.PaperMoon);
                    return;
                }
                if (data.HollowKnown && UnityEngine.Random.value < .2f)
                {
                    if (!await Say(new[] { MoonwatchText.Pair("AR-03") }, "_Valley")) return;
                    if (StormSurgeState.FlippedNow) await Say(new[] { MoonwatchText.Pair("AR-04") }, "_Fur");
                    return;
                }
            }
            int count = data.Chats + 1;
            bool hollow = !data.HollowKnown;
            int topic = hollow ? -1 : NextTopic(data);
            owner.Commit(d => { d.Chats = Math.Min(count, 1000000); if (hollow) d.Invited = true; if (topic >= 0) d.Told |= 1 << topic; });
            if (hollow)
            {
                if (await Say(ArchaeologistText.HollowInvite, "_Hollow")) then(owner.OfferHollow);
                return;
            }
            if (topic >= 0) { await Say(ArchaeologistText.Topic(topic), "_Topic" + topic); return; }
            int line = owner.NextChatLine();
            await Say(ArchaeologistText.Chat(line), "_Chat" + line);
        }

        /// <summary>玩家碰上过、他还没说过的一件事；没有为 -1。</summary>
        private static int NextTopic(ArchaeologistData data)
        {
            for (int i = 0; i < ArchaeologistText.TopicCount; i++)
                if ((data.Told & (1 << i)) == 0 && Happened(i)) return i;
            return -1;
        }

        private static bool Happened(int topic)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            if (d == null) return false;
            switch (topic)
            {
                case 0: return ArchaeologistQuests.Known(f => f.Slot == BestiarySlot.Rare) > 0;
                case 1: return d.DiscoveredLairs.Count > 0;
                case 2: return ArchaeologistQuests.Known(f => f.Slot == BestiarySlot.Mimic) > 0;
                case 3: return ArchaeologistQuests.Known(f => f.Slot == BestiarySlot.Event && f.Id.IndexOf("_redmoon_", StringComparison.Ordinal) >= 0) > 0;
                case 4: return d.BannersIssued.Count > 0;
                case 5: return d.RecordedBlueprints.Count > 0;
                case 6: return StormSurgeState.FlippedNow;
                case 7: return d.SeenCritters.Count > 0;
                case 8: return ArchaeologistQuests.KnownBiomes() >= BestiaryItemIds.BiomeCount;
                case 9: return ArchaeologistQuests.Known(f => true) >= BestiaryData.Catalog.Families.Count;
                // 进度话题按区间：顺序选题时前面的档位早于后面的，旧档已经越过的那一档不再补说（三面旗之于十面旗，半本之于全本）。
                case 10: return d.BannersIssued.Count >= 3 && d.BannersIssued.Count < 10;
                case 11: { int known = ArchaeologistQuests.Known(f => true), total = BestiaryData.Catalog.Families.Count; return known * 2 >= total && known < total; }
                case 12: return d.BannersIssued.Count >= 10;
                case 13: return StormSurgeState.FlippedNow;
                case 14: return StormSurgeState.FlippedNow;
                case 15: return (StormEnvoyHost.Beaten() & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten;
                case 16: return (StormEnvoyHost.Beaten() & StormEnvoyRules.LordBeaten) != 0;
                default: return false;
            }
        }

        // ---------------- 百兽厅里 ----------------

        private async UniTask InHollow(Action<Action> then)
        {
            if (!await Say(ArchaeologistText.HollowLeaveAsk, "_Leave")) return;
            var visit = BeastHollowSession.Current;
            if (visit == null || visit.Ambience == null) return;
            int choice = await DialogueManager.ShowMultipleChoiceBilingual(actor, ArchaeologistText.HollowLeaveChoices(visit.Ambience.Enabled), 0f, Key + "_LeaveChoice", cancellation.Token);
            if (!Valid || BeastHollowSession.Current != visit) return;
            if (choice == 0) then(() => { if (BeastHollowSession.Current == visit) visit.Leave(); });
            if (choice == 2) visit.Ambience.Set(!visit.Ambience.Enabled);
        }

        // ---------------- 收场 ----------------

        internal void Tick() { if (!Valid && !cancellation.IsCancellationRequested) Cancel(); }

        private void OnCancel(UIInputEventData input)
        {
            if (input == null || input.Used || !DialogueManager.IsDialogueActiveFor(actor)) return;
            input.Use();
            cancellation.Cancel();
        }

        internal void Cancel()
        {
            Detach();
            if (!cancellation.IsCancellationRequested) cancellation.Cancel();
        }

        private void Detach()
        {
            if (!subscribed) return;
            subscribed = false;
            UIInputManager.OnCancelEarly -= OnCancel;
        }
    }
}
