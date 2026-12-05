// ============================================================================
// ArchaeologistTalk.cs - 和考古学家的一次对话（官方 DialogueUI）
// ============================================================================
// 开场：说外头的变化、给图鉴。聊天：先说没说过的见闻，再随机说一段；第二次聊天必带「底下有人打呼噜」，以后偶尔。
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
        private const float HollowChance = 0.25f;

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
            int count = data.Chats + 1;
            bool hollow = count == 2 || (count > 2 && UnityEngine.Random.value < HollowChance);
            int topic = hollow ? -1 : NextTopic(data);
            owner.Commit(d => { d.Chats = Math.Min(count, 1000000); if (topic >= 0) d.Told |= 1 << topic; });
            if (hollow)
            {
                bool been = data.Visits > 0;
                if (await Say(ArchaeologistText.HollowInvite(been), been ? "_HollowAgain" : "_Hollow")) then(Ask);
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
                default: return ArchaeologistQuests.Known(f => true) >= BestiaryData.Catalog.Families.Count;
            }
        }

        // ---------------- 基地底下 ----------------

        private void Ask()
        {
            if (owner.Npc == null || !ArchaeologistRuntimeModule.PlayerFree()) return;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = ArchaeologistText.HollowTitle, Body = ArchaeologistText.HollowBody,
                ConfirmLabel = ArchaeologistText.HollowConfirm, CancelLabel = ArchaeologistText.HollowCancel,
                Danger = false, Anchor = owner.Npc.gameObject, OnConfirm = Descend
            });
        }

        private void Descend()
        {
            if (owner.Npc == null || owner.Data == null) return;
            BeastHollowSession session = BeastHollowSession.Enter(owner.Npc, owner.Data.Visits > 0, visited =>
            {
                if (visited) owner.Say(ArchaeologistText.HollowReturned, 3f);
            });
            if (session != null) owner.Commit(d => d.Visits++);
        }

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
