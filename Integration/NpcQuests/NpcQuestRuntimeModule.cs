// ============================================================================
// NpcQuestRuntimeModule.cs - 叮当 / 羽织 / 阿稳的委托（590224–590240，owner 2026-12-10 授权，AGENTS.md §10）
// ============================================================================
// 走官方任务界面：三人身上各挂一个官方 QuestGiver（自定义给予者 5911 / 5912 / 5913），任务登记共享 OfficialQuestProjection。
// Mod 分槽事实为权威（BossRush_NpcQuests_v1），官方任务快照由投影核心过滤。人在哪儿就在哪儿接、交（三人都不住基地）；死亡不撤销。
// 目标：交物品由投影核心收（身上带够才能交）；「打倒某 Boss N 回」从接下那一刻起算，
//   三位 Boss 自己的死亡回调经 OnBossDead 报进来（只算主角亲手打倒，基地与 Mode H 不算，同一只只算一次）。
// 奖励：金钱在交付事实写入前发（写不进就收回，同 SkyIslandStoryService），经验在交付成功那一拍发（PayReward），
//   蓝图 / 配方由投影核心按奖励物品发：在基地进背包（放不下进仓库），出击中寄往官方待领取区。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using BossRush.Utils;
using Duckov.Quests;
using Duckov.Quests.UI;
using HarmonyLib;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed class NpcQuestRuntimeModule : BossRushRuntimeModuleBase, IOfficialQuestClient
    {
        internal const string LogTag = "[NpcQuests]";
        private const string QuestVerbKey = "BossRush_NpcQuests_Verb";
        private const string GiverChildName = "NpcQuests";
        private const int MaxCountedKills = 256;
        private static readonly FieldInfo GiverIdField = AccessTools.Field(typeof(QuestGiver), "questGiverID");

        internal static NpcQuestRuntimeModule Current { get; private set; }

        private sealed class GiverHost
        {
            internal InteractableBase Owner;
            internal List<InteractableBase> Group;
            internal QuestGiver Giver;
        }

        private readonly GiverHost[] hosts = new GiverHost[NpcQuestCatalog.ChainCount];
        private readonly HashSet<int> countedKills = new HashSet<int>();
        private NpcQuestPersistence persistence;
        private OfficialQuestProjection projection;
        private NpcQuestData data;
        private int openedSlot = -1;
        private int cashPaidQuest;
        private bool deliveryActive;
        private float tick;

        public override string ModuleName { get { return "NpcQuests"; } }

        private NpcQuestData Data { get { return EnsureData() ? data : null; } }
        private bool Writable { get { return EnsureData() && persistence.Writable; } }

        // ---------------- 生命周期 ----------------

        public override void OnAwake(ModBehaviour host)
        {
            Current = this;
            persistence = new NpcQuestPersistence(OnSlotChanged);
            projection = host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null;
            InjectLocalization();
            if (projection == null) { Debug.LogWarning(LogTag + " 官方任务核心没准备好，叮当 / 羽织 / 阿稳的委托没注册"); return; }
            NpcQuestDef[] all = NpcQuestCatalog.Quests;
            for (int i = 0; i < all.Length; i++) projection.Register(Build(all[i]));
        }

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(QuestVerbKey, L10n.T("任务", "Quests"));
            for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
                LocalizationHelper.InjectLocalization("Character_" + NpcQuestCatalog.GiverIds[chain],
                    L10n.T(NpcQuestCatalog.NpcNameZh(chain), NpcQuestCatalog.NpcNameEn(chain))); // 官方任务页按这个键写给予者名字
            NpcQuestDef[] all = NpcQuestCatalog.Quests;
            for (int i = 0; i < all.Length; i++)
            {
                LocalizationHelper.InjectLocalization(all[i].NameKey, L10n.T(all[i].NameZh, all[i].NameEn));
                LocalizationHelper.InjectLocalization(all[i].BodyKey, L10n.T(all[i].BodyZh, all[i].BodyEn));
            }
            NpcBlueprints.InjectLocalization();
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            countedKills.Clear();
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (persistence != null && !deliveryActive) persistence.Tick();
            tick -= unscaledDeltaTime;
            if (tick > 0f) return;
            tick = 1f;
            NpcBlueprints.InjectPending();
            if (!InLevel()) return;
            for (int chain = 0; chain < hosts.Length; chain++) TryAttach(chain);
        }

        public override void OnDestroy()
        {
            if (projection != null) projection.UnregisterClient(this);
            NpcBlueprints.RemoveInjected();
            if (persistence != null) persistence.Dispose();
            persistence = null;
            projection = null;
            data = null;
            countedKills.Clear();
            for (int i = 0; i < hosts.Length; i++) hosts[i] = null;
            if (Current == this) Current = null;
        }

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (slot < 0) return false;
            if (data == null || openedSlot != slot) { data = persistence.Load(); openedSlot = slot; }
            return data != null && !persistence.HasWriteBarrier;
        }

        private bool Commit(Action<NpcQuestData> change)
        {
            if (!Writable) return false;
            NpcQuestData next = data.Clone();
            change(next);
            if (!persistence.Store(next)) return false;
            data = next;
            return true;
        }

        private void OnSlotChanged()
        {
            data = null;
            openedSlot = -1;
            cashPaidQuest = 0;
            deliveryActive = false;
            countedKills.Clear();
        }

        /// <summary>
        /// 三人不住基地：叮当、羽织在普通出击图，阿稳还跑竞技场与阵营模式，结婚的那位在婚礼教堂。
        /// 所以人在哪儿就在哪儿接、交（官方原版的 NPC 也是人在哪儿任务就在哪儿），只要关卡已就绪、不在切图。
        /// </summary>
        private static bool InLevel()
        {
            return LevelManager.Instance != null && !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
        }

        /// <summary>出击中交付：蓝图寄往官方待领取区（回基地在仓库领），不进背包，免得倒在半路连图一起丢；也不为发奖提前保存整趟背包。</summary>
        private static bool OutsideBase()
        {
            LevelManager level = LevelManager.Instance;
            return level == null || !level.IsBaseLevel;
        }

        private static bool PlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead;
        }

        // ---------------- 任务入口（三人的交互组） ----------------

        /// <summary>叮当 / 羽织 / 阿稳整理交互组时报到一次（幂等）；关卡就绪、官方任务页在场时挂上官方 QuestGiver。</summary>
        internal static void RegisterGiverHost(int chain, InteractableBase owner, List<InteractableBase> group)
        {
            NpcQuestRuntimeModule module = Current;
            if (module == null || owner == null || group == null || chain < 0 || chain >= module.hosts.Length) return;
            GiverHost host = module.hosts[chain];
            if (host == null || host.Owner != owner || host.Group != group)
                module.hosts[chain] = new GiverHost { Owner = owner, Group = group };
            if (InLevel()) module.TryAttach(chain);
        }

        private void TryAttach(int chain)
        {
            GiverHost host = hosts[chain];
            if (host == null) return;
            if (host.Owner == null) { hosts[chain] = null; return; }
            if (host.Giver != null || GiverIdField == null || QuestGiverView.Instance == null) return;
            int giverId = NpcQuestCatalog.GiverIds[chain];
            LocalizationHelper.InjectLocalization(QuestVerbKey, L10n.T("任务", "Quests"));
            host.Giver = NPCInteractionGroupHelper.AddSubInteractable<QuestGiver>(host.Owner.transform, GiverChildName, host.Group, component =>
            {
                GiverIdField.SetValue(component, (QuestGiverID)giverId);
                component.spawnPOI = false;
                component.overrideInteractName = true;
                component._overrideInteractNameKey = QuestVerbKey;
                component.finishWhenTimeOut = false;
            });
            if (host.Giver != null && projection != null) projection.PrepareGiver(host.Giver);
        }

        // ---------------- 任务定义 → 官方投影 ----------------

        private OfficialQuestBinding Build(NpcQuestDef q)
        {
            var binding = new OfficialQuestBinding
            {
                QuestId = q.QuestId, GiverId = NpcQuestCatalog.GiverIds[q.Chain], ObjectName = "BossRush_NpcQuest_" + q.QuestId,
                NameKey = q.NameKey, DescriptionKey = q.BodyKey, Client = this,
                RewardMoney = q.Money, RewardExp = q.Exp,
                CanOffer = () => CanOffer(q), CanDeliver = () => CanDeliver(q),
                IsAccepted = () => IsAccepted(q),
                IsDelivered = () => IsDelivered(q),
                RewardPaid = () => IsDelivered(q),
                StateStamp = () => Stamp(q),
                Accept = (out string message) => Accept(q, out message),
                Deliver = (out string message) => Deliver(q, out message),
                BeginDelivery = (Func<bool> collect, out string message) => BeginDelivery(q, collect, out message),
                EndDelivery = EndDelivery,
                PayReward = () => PayExp(q),
                RewardsToInbox = OutsideBase,
                DeliverBlocked = () => NotYet(q.Chain),
            };
            if (q.IsKill)
            {
                binding.Tasks = new[]
                {
                    new OfficialQuestTaskBinding
                    {
                        TaskId = 1,
                        Done = () => IsDelivered(q) || (IsAccepted(q) && KillProgress(q) >= q.KillGoal),
                        Description = () => L10n.T("打倒" + NpcQuestCatalog.BossNameZh(q.Boss), "Defeat the " + NpcQuestCatalog.BossNameEn(q.Boss))
                            + " " + (IsDelivered(q) ? q.KillGoal : Math.Min(KillProgress(q), q.KillGoal)) + "/" + q.KillGoal,
                    }
                };
            }
            if (q.SubmitIds.Length > 0)
            {
                var submissions = new OfficialQuestSubmission[q.SubmitIds.Length];
                for (int i = 0; i < submissions.Length; i++)
                {
                    int typeId = q.SubmitIds[i];
                    submissions[i] = new OfficialQuestSubmission
                    {
                        TypeIds = new[] { typeId }, Count = q.SubmitCounts[i],
                        Description = () => L10n.T("交给" + NpcQuestCatalog.NpcNameZh(q.Chain) + "：", "Give " + NpcQuestCatalog.NpcNameEn(q.Chain) + ": ")
                            + OfficialQuestItems.DisplayName(typeId),
                    };
                }
                binding.Submissions = submissions;
            }
            if (q.RewardItemIds.Length > 0)
            {
                var rewards = new OfficialQuestItemStack[q.RewardItemIds.Length];
                for (int i = 0; i < rewards.Length; i++) rewards[i] = new OfficialQuestItemStack(q.RewardItemIds[i], 1);
                binding.RewardItems = rewards;
            }
            return binding;
        }

        private bool IsAccepted(NpcQuestDef q) { NpcQuestData d = Data; return d != null && d.Accepted[q.Chain] == q.Index + 1; }
        private bool IsDelivered(NpcQuestDef q) { NpcQuestData d = Data; return d != null && d.IsDone(q.Chain, q.Index); }
        private int KillProgress(NpcQuestDef q) { NpcQuestData d = Data; return d != null && d.Accepted[q.Chain] == q.Index + 1 ? d.Kills[q.Chain] : 0; }

        private static bool Unlocked(NpcQuestData d, NpcQuestDef q) { return q.Index == 0 || d.IsDone(q.Chain, q.Index - 1); }

        private int Stamp(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            if (d == null) return 0;
            if (d.Accepted[q.Chain] == q.Index + 1) return 1 + Math.Min(KillProgress(q), q.KillGoal);
            if (d.IsDone(q.Chain, q.Index)) return 100;
            return d.Accepted[q.Chain] == 0 && Unlocked(d, q) ? 200 : 0;
        }

        private bool CanOffer(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            return d != null && persistence.Writable && !deliveryActive && d.Accepted[q.Chain] == 0 && !d.IsDone(q.Chain, q.Index)
                && Unlocked(d, q) && InLevel() && PlayerAlive();
        }

        private bool CanDeliver(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            return d != null && persistence.Writable && d.Accepted[q.Chain] == q.Index + 1 && !d.IsDone(q.Chain, q.Index)
                && (!q.IsKill || d.Kills[q.Chain] >= q.KillGoal) && InLevel() && PlayerAlive();
        }

        private bool Accept(NpcQuestDef q, out string message)
        {
            message = Later(q.Chain);
            if (!CanOffer(q) || !Commit(d => { d.Accepted[q.Chain] = q.Index + 1; d.Kills[q.Chain] = 0; })) return false;
            message = L10n.T(q.AcceptZh, q.AcceptEn);
            Changed();
            return true;
        }

        /// <summary>先发钱、再写「交过了」；写不进就把钱收回。收不回时记下这条已付过，下次再交不重复给钱。</summary>
        private bool Deliver(NpcQuestDef q, out string message)
        {
            message = NotYet(q.Chain);
            if (!CanDeliver(q)) return false;
            bool paidNow = false;
            if (q.Money > 0 && cashPaidQuest != q.QuestId)
            {
                if (!BossRushMoneyTransfer.TryAdd(q.Money, "NpcQuests")) { message = Later(q.Chain); return false; }
                paidNow = true;
                cashPaidQuest = q.QuestId;
            }
            if (!Commit(d => { d.Accepted[q.Chain] = 0; d.Kills[q.Chain] = 0; d.Done[q.Chain] |= 1 << q.Index; }))
            {
                if (paidNow && BossRushMoneyTransfer.TryDebit(q.Money, true, true, "NpcQuests"))
                {
                    cashPaidQuest = 0;
                    message = L10n.T("这笔没记上，钱先收回了，过会儿再来交。", "That didn't get recorded, so the money was taken back. Hand it in again shortly.");
                }
                else if (cashPaidQuest == q.QuestId)
                {
                    message = L10n.T("钱已经给你了，这笔还没记上。过会儿再交一次，不会再给钱。", "You've already been paid, but it wasn't recorded. Hand it in again shortly; you won't be paid twice.");
                }
                return false;
            }
            if (cashPaidQuest == q.QuestId)
            {
                cashPaidQuest = 0;
                persistence.MarkCashPaid();
            }
            message = L10n.T(q.FinishZh, q.FinishEn);
            Changed();
            return true;
        }

        private void PayExp(NpcQuestDef q)
        {
            if (q.Exp <= 0) return;
            try
            {
                if (!Duckov.EXPManager.AddExp(q.Exp)) Debug.LogWarning(LogTag + " 经验没发出去（官方经验管理器不在）quest=" + q.QuestId);
            }
            catch (Exception e) { Debug.LogWarning(LogTag + " 发经验失败 quest=" + q.QuestId + ": " + e.Message); }
        }

        private bool BeginDelivery(NpcQuestDef q, Func<bool> collect, out string message)
        {
            message = Later(q.Chain);
            if (deliveryActive || !CanDeliver(q) || !persistence.BeginDelivery(collect)) return false;
            deliveryActive = true;
            message = null;
            return true;
        }

        private void EndDelivery(bool committed)
        {
            deliveryActive = false;
            if (persistence != null) persistence.EndDelivery(committed);
        }

        private static string Later(int chain)
        {
            return chain == NpcQuestCatalog.Dingdang ? L10n.T("叮当的锤子卡住了，等一下再说！", "Dingdang's hammer is stuck. Hold on a sec!")
                : chain == NpcQuestCatalog.Yuzhi ? L10n.T("手上有病人，等会儿。", "I've got a patient. Give me a minute.")
                : L10n.T("老板稍等，我这儿在对单子。", "One sec, boss. I'm checking my orders.");
        }

        private static string NotYet(int chain)
        {
            return chain == NpcQuestCatalog.Dingdang ? L10n.T("还没好呢！叮当等着。", "Not done yet! Dingdang is waiting.")
                : chain == NpcQuestCatalog.Yuzhi ? L10n.T("还没好。去吧。", "Not yet. Go on.")
                : L10n.T("老板，这单还没完呢。", "Boss, this one isn't done yet.");
        }

        private void Changed() { if (projection != null) projection.NotifyProgressChanged(this); }

        // ---------------- 打倒 Boss ----------------

        /// <summary>
        /// 龙裔遗族、焚天龙皇、幽灵女巫自己的死亡回调各调一次。只算主角亲手打倒的；基地与 Mode H 不算；同一只只算一次。
        /// 手上没有对应委托时一次判空加三次整数比较就返回。
        /// </summary>
        internal static void OnBossDead(Health target, DamageInfo info, NpcQuestBoss boss)
        {
            NpcQuestRuntimeModule module = Current;
            if (module == null || target == null || boss == NpcQuestBoss.None) return;
            try
            {
                if (!module.WantsKill(boss)) return;
                if (info.fromCharacter == null || !info.fromCharacter.IsMainCharacter) return;
                if (ModBehaviour.IsModeHRunInProgressSafe()) return;
                LevelManager level = LevelManager.Instance;
                if (level != null && level.IsBaseLevel) return;
                if (module.countedKills.Count >= MaxCountedKills) module.countedKills.Clear();
                if (!module.countedKills.Add(target.GetInstanceID())) return;
                if (module.Commit(d =>
                {
                    for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
                    {
                        NpcQuestDef q = d.Accepted[chain] > 0 ? NpcQuestCatalog.Quest(chain, d.Accepted[chain] - 1) : null;
                        if (q != null && q.Boss == boss && d.Kills[chain] < q.KillGoal) d.Kills[chain]++;
                    }
                })) module.Changed();
            }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 记 Boss 击倒失败: " + e.Message); }
        }

        private bool WantsKill(NpcQuestBoss boss)
        {
            NpcQuestData d = Data;
            if (d == null) return false;
            for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
            {
                if (d.Accepted[chain] <= 0) continue;
                NpcQuestDef q = NpcQuestCatalog.Quest(chain, d.Accepted[chain] - 1);
                if (q != null && q.Boss == boss && d.Kills[chain] < q.KillGoal) return true;
            }
            return false;
        }

        // ---------------- 蓝图录入 ----------------

        internal static bool IsRecorded(int blueprintTypeId)
        {
            NpcQuestRuntimeModule module = Current;
            NpcQuestData d = module != null ? module.Data : null;
            return d != null && d.IsRecorded(blueprintTypeId);
        }

        /// <summary>把「这张蓝图已录入」写进本槽；已录入返回 true，写不进返回 false（不收蓝图）。</summary>
        internal static bool TryRecord(int blueprintTypeId)
        {
            NpcQuestRuntimeModule module = Current;
            int index = blueprintTypeId - NpcQuestCatalog.FirstBlueprintTypeId;
            if (module == null || index < 0 || index >= NpcQuestCatalog.Blueprints.Length || module.deliveryActive) return false;
            NpcQuestData d = module.Data;
            if (d == null) return false;
            if (d.IsRecorded(blueprintTypeId)) return true;
            return module.Commit(next => next.Recorded |= 1 << index);
        }

        // ---------------- IOfficialQuestClient ----------------

        string IOfficialQuestClient.LogTag { get { return LogTag; } }
        bool IOfficialQuestClient.Ready { get { return Data != null; } }
        int IOfficialQuestClient.Slot { get { return openedSlot; } }
        void IOfficialQuestClient.BeginTick() { }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) RefreshGiverMarkers(); }
        void IOfficialQuestClient.RefreshMarkers() { RefreshGiverMarkers(); }

        private void RefreshGiverMarkers()
        {
            for (int i = 0; i < hosts.Length; i++)
                if (hosts[i] != null && hosts[i].Giver != null) OfficialQuestGiverLocator.RefreshMarker(hosts[i].Giver);
        }
    }
}
