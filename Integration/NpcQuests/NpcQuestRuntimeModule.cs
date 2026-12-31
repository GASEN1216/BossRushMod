// ============================================================================
// NpcQuestRuntimeModule.cs - 常驻 NPC 的委托（590224–590299，owner 2026-12-10 授权，AGENTS.md §10；现用到 590265）
// ============================================================================
// 走官方任务界面：每人身上挂一个官方 QuestGiver（自定义给予者，号见 NpcQuestCatalog.GiverIds），任务登记共享 OfficialQuestProjection。
//   苇白 / 浮舟 / 钟守不另挂：接在岛上原有的航路任务给予者（5901–5903）下面，原有那条交了才出。
// Mod 分槽事实为权威（BossRush_NpcQuests_v1），官方任务快照由投影核心过滤。人在哪儿就在哪儿接、交；死亡不撤销。
// 目标：交物品由投影核心收（身上带够才能交）；「打倒某 Boss N 回」从接下那一刻起算，
//   龙裔遗族 / 焚天龙皇 / 幽灵女巫自己的死亡回调经 OnBossDead 报进来，天空岛头目走 SkyIslandBossForge.Defeated
//   （都只算主角亲手打倒，基地与 Mode H 不算，同一只只算一次）；
//   剧情进度（闸伯、余响）只读各自剧情存档，剧情自己的交付路径不变，进度满了回去找人交差。闸伯的信寄到时第一条自己挂上。
// 奖励：金钱在交付事实写入前发（写不进就收回，同 SkyIslandStoryService），经验在交付成功那一拍发（PayReward），
//   蓝图 / 配方由投影核心按奖励物品发：在基地进背包（放不下进仓库），出击中寄往官方待领取区。
// 丢图：交过的委托给的蓝图既没录入、身上 / 仓库 / 快递站也都找不到时，在基地每个游戏日最多由阿稳补寄一次（同闸伯补寄信）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using BossRush.Utils;
using Duckov.Quests;
using Duckov.Quests.UI;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using Saves;
using UnityEngine;

namespace BossRush
{
    [BossRushAlwaysOn("各包常驻 NPC 的委托共用；任务在数据层逐条按 PacksOk 门控（任务链 npcQuestChainOwners + 头目 / 剧情 / 物品的包）")]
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
        private MyriadQuestRun myriadRun;
        private OfficialQuestProjection projection;
        private NpcQuestData data;
        private int openedSlot = -1;
        // 交付事实未写成且扣回失败的委托，允许不同 NPC 交错重试。
        private readonly HashSet<int> pendingPayments = new HashSet<int>();
        private float tick;
        private ModBehaviour owner;
        private bool islandSubscribed;
        /// <summary>上一次查丢图的官方游戏日（每天最多补寄一次；不进存档，重开游戏当天再查一回也只是多查一次）。</summary>
        private long resendDay = long.MinValue;

        public override string ModuleName { get { return "NpcQuests"; } }

        private NpcQuestData Data { get { return EnsureData() ? data : null; } }
        private bool Writable { get { return EnsureData() && persistence.Writable; } }

        // ---------------- 生命周期 ----------------

        public override void OnAwake(ModBehaviour host)
        {
            Current = this;
            owner = host;
            persistence = new NpcQuestPersistence(OnSlotChanged);
            if (!islandSubscribed)
            {
                SkyIslandBossForge.Defeated += OnIslandBossDefeated;
                islandSubscribed = true;
            }
            projection = host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null;
            InjectLocalization();
            if (projection == null) { Debug.LogWarning(LogTag + " 官方任务核心没准备好，常驻 NPC 的委托没注册"); return; }
            NpcQuestDef[] all = NpcQuestCatalog.Quests;
            foreach (var quest in all)
                if (Enabled(quest)) projection.Register(Build(quest));
        }

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(QuestVerbKey, L10n.T("任务", "Quests"));
            for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
                if (NpcQuestCatalog.HasOwnGiver(chain) && (chain >= NpcQuestCatalog.FirstMyriadChain
                    ? MyriadRaidScene.Enabled && BossRushPacks.IsOn(BossRushPackIds.Myriad)
                    : chain < NpcQuestCatalog.FirstMoonwatchChain || MoonwatchRaidScene.Enabled)) // 苇白 / 浮舟 / 钟守的名字由天空岛那边注入
                    LocalizationHelper.InjectLocalization("Character_" + NpcQuestCatalog.GiverIds[chain],
                        L10n.T(NpcQuestCatalog.NpcNameZh(chain), NpcQuestCatalog.NpcNameEn(chain))); // 官方任务页按这个键写给予者名字
            NpcQuestDef[] all = NpcQuestCatalog.Quests;
            for (int i = 0; i < all.Length; i++)
            {
                if (!Enabled(all[i])) continue;
                LocalizationHelper.InjectLocalization(all[i].NameKey, L10n.T(all[i].NameZh, all[i].NameEn));
                LocalizationHelper.InjectLocalization(all[i].BodyKey, L10n.T(all[i].BodyZh, all[i].BodyEn));
            }
            NpcBlueprints.InjectLocalization();
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            ReleaseMyriad();
            countedKills.Clear();
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            persistence.Tick();
            tick -= unscaledDeltaTime;
            if (tick > 0f) return;
            tick = 1f;
            NpcBlueprints.InjectPending();
            if (!InLevel()) return;
            for (int chain = 0; chain < hosts.Length; chain++) TryAttach(chain);
            TryAutoStart();
            TryResendLostBlueprints();
        }

        public override void OnDestroy()
        {
            ReleaseMyriad();
            if (islandSubscribed)
            {
                SkyIslandBossForge.Defeated -= OnIslandBossDefeated;
                islandSubscribed = false;
            }
            if (projection != null) projection.UnregisterClient(this);
            NpcBlueprints.RemoveInjected();
            if (persistence != null) persistence.Dispose();
            persistence = null;
            projection = null;
            data = null;
            countedKills.Clear();
            for (int i = 0; i < hosts.Length; i++) hosts[i] = null;
            owner = null;
            if (Current == this) Current = null;
        }

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot = SavesSystem.CurrentSlot;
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
            ReleaseMyriad();
            data = null;
            openedSlot = -1;
            resendDay = long.MinValue;
            pendingPayments.Clear();
            countedKills.Clear();
        }

        /// <summary>
        /// 大多数人不住基地：叮当、羽织在普通出击图，阿稳还跑竞技场与阵营模式，余响在剪票处，岛上的人在岛上，
        /// 闸伯在地堡下水道，结婚的那位在婚礼教堂。所以人在哪儿就在哪儿接、交（官方原版的 NPC 也是人在哪儿任务就在哪儿），
        /// 只要关卡已就绪、不在切图。
        /// </summary>
        private static bool InLevel()
        {
            return !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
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

        // ---------------- 任务入口（各人的交互组） ----------------

        /// <summary>各人整理交互组时报到一次（幂等）；关卡就绪、官方任务页在场时挂上官方 QuestGiver。</summary>
        internal static void RegisterGiverHost(int chain, InteractableBase owner, List<InteractableBase> group)
        {
            NpcQuestRuntimeModule module = Current;
            if (module == null || owner == null || group == null || chain < 0 || chain >= module.hosts.Length) return;
            if (!NpcQuestCatalog.HasOwnGiver(chain)) return;
            GiverHost host = module.hosts[chain];
            if (host == null || host.Owner != owner || host.Group != group)
                module.hosts[chain] = new GiverHost { Owner = owner, Group = group };
            if (InLevel()) module.TryAttach(chain);
        }

        /// <summary>永久捏脸 NPC 装配交互组时报到（闸伯、晴禾、眠苔、折翎；在岛上、婚后在基地都走这里）。别的人直接返回。</summary>
        internal static void RegisterPermanentNpc(string npcId, InteractableBase owner, List<InteractableBase> group)
        {
            int chain = ChainOfPermanentNpc(npcId);
            if (chain >= 0) RegisterGiverHost(chain, owner, group);
        }

        private static int ChainOfPermanentNpc(string npcId)
        {
            switch (npcId)
            {
                case TidegateZhabo.BlueprintId: return NpcQuestCatalog.Zhabo;
                case "sky_qinghe": return NpcQuestCatalog.Qinghe;
                case "sky_miantai": return NpcQuestCatalog.Miantai;
                case "sky_zheling": return NpcQuestCatalog.Zheling;
                default: return -1;
            }
        }

        private void TryAttach(int chain)
        {
            GiverHost host = hosts[chain];
            if (host == null) return;
            if (host.Owner == null) { hosts[chain] = null; return; }
            if (host.Giver != null) { RefreshPaperDoor(chain, host); return; }
            if (GiverIdField == null || QuestGiverView.Instance == null) return;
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
            RefreshPaperDoor(chain, host);
        }

        // 戏台照常接交两件委托。纸门边只在能交「今天轮到谁」时显示官方任务项。
        private void RefreshPaperDoor(int chain, GiverHost host)
        {
            if (chain != NpcQuestCatalog.FirstMyriadChain + 6 || OutsideBase() || !host.Giver ||
                !(host.Owner is MyriadTalk talk) || !talk || persistence.DeliveryActive ||
                (QuestGiverView.Instance && Duckov.UI.View.ActiveView == QuestGiverView.Instance)) return;
            var q = NpcQuestCatalog.Quest(chain, 1);
            bool show = q != null && q.QuestId == 590413 && CanDeliver(q);
            if (!talk || !host.Giver || host.Giver.gameObject.activeSelf == show) return;
            host.Giver.gameObject.SetActive(show);
            talk.RefreshMenuTarget();
        }

        // ---------------- 任务定义 → 官方投影 ----------------

        private static bool Enabled(NpcQuestDef quest)
        {
            if (!PacksOk(quest)) return false;
            if (quest.Chain >= NpcQuestCatalog.FirstMyriadChain) return MyriadRaidScene.Enabled;
            if (quest.Chain >= NpcQuestCatalog.FirstMoonwatchChain) return MoonwatchRaidScene.Enabled;
            return quest.QuestId < 590263 || quest.QuestId > 590265 || MoonwatchRaidScene.Enabled;
        }

        // 房间和敌人的事件只送到本槽、本趟。场景退出后即使有迟到的动画回调也不能给下一趟补进度。
        internal static MyriadQuestRun MyriadVisit
        {
            get
            {
                var module = Current;
                if (module == null || !InLevel() || !MyriadRaidScene.Enabled || !MyriadRaidScene.IsActiveScene
                    || MyriadRuntimeModule.Persistence == null || !BossRushPacks.IsOn(BossRushPackIds.Myriad)
                    || !module.EnsureData()) return null;
                if (module.myriadRun == null)
                {
                    int slot = module.openedSlot;
                    module.myriadRun = new MyriadQuestRun(
                        id => slot == SavesSystem.CurrentSlot && Tracking(id),
                        id => module.CompleteMyriad(id, slot));
                }
                return module.myriadRun;
            }
        }

        private void ReleaseMyriad()
        {
            myriadRun?.Release();
            myriadRun = null;
        }

        // 只有黄先生最后的委托可在基地听门完成。发声时锁定槽位，音频播完后再查门牌和任务。
        internal static void HeardThroughDoor(int slot)
        {
            var module = Current;
            if (module == null || !InLevel() || OutsideBase() || !PlayerAlive() || slot != SavesSystem.CurrentSlot ||
                MyriadRuntimeModule.Persistence?.Load().SignedBefore != true || !Tracking(590413)) return;
            module.CompleteMyriad(590413, slot, true);
        }

        private bool CompleteMyriad(int id, int slot, bool atDoor = false)
        {
            var task = MyriadContracts.Find(id);
            if (atDoor && (id != 590413 || OutsideBase())) return false;
            if (task == null || Current != this || !InLevel() || (!atDoor && !MyriadRaidScene.IsActiveScene)
                || slot != SavesSystem.CurrentSlot || !Tracking(id) || persistence.DeliveryActive) return false;
            if ((data.MyriadGoals & task.GoalBit) != 0) return true;
            if (!Commit(next => next.MyriadGoals |= task.GoalBit)) return false;
            Changed();
            return true;
        }

        internal static bool Tracking(int id)
        {
            if (Current == null) return false;
            foreach (var q in NpcQuestCatalog.Quests)
                if (q.QuestId == id) return Enabled(q) && Current.IsAccepted(q);
            return false;
        }

        internal static void ProgressChanged() { Current?.Changed(); }

        internal static bool Finished(int id)
        {
            if (Current == null) return false;
            foreach (var q in NpcQuestCatalog.Quests)
                if (q.QuestId == id) return Enabled(q) && Current.IsDelivered(q);
            return false;
        }

        /// <summary>
        /// 拆分版：这条委托涉及的包都生效才出现（交集按条目逐个 AllOn）：给予者所在的任务链、要打的头目、
        /// 要推进的剧情、要交的东西、送的东西、蓝图做出来的成品。合集版恒 true。不分配，热路径也能调。
        /// </summary>
        private static bool PacksOk(NpcQuestDef q)
        {
            if (!BossRushPacks.IsSplitEdition) return true;
            if (!BossRushPacks.IsOn(BossRushPacks.PackOfNpcQuestChain(q.Chain))) return false;
            if (q.Boss != NpcQuestBoss.None
                && !BossRushPacks.IsOn(q.Boss >= NpcQuestBoss.SkySickle ? BossRushPackIds.SkyIsland : BossRushPackIds.Arena)) return false;
            for (int i = 0; i < q.Facts.Length; i++)
                if (!BossRushPacks.IsOn(PackOfFact(q.Facts[i]))) return false;
            for (int i = 0; i < q.SubmitIds.Length; i++)
                if (!BossRushPacks.IsItemOn(q.SubmitIds[i])) return false;
            if (q.GiftTypeId != 0 && !BossRushPacks.IsItemOn(q.GiftTypeId)) return false;
            for (int i = 0; i < q.RewardItemIds.Length; i++)
            {
                if (!BossRushPacks.IsItemOn(q.RewardItemIds[i])) return false;
                NpcBlueprintDef blueprint = NpcQuestCatalog.Blueprint(q.RewardItemIds[i]);
                if (blueprint != null && !BossRushPacks.IsItemOn(blueprint.ResultTypeId)) return false;
            }
            return true;
        }

        private static string PackOfFact(NpcQuestFact fact)
        {
            if (MyriadContracts.ForFact(fact) != null) return BossRushPackIds.Myriad;
            switch (fact)
            {
                case NpcQuestFact.ZhaboLetterRead:
                case NpcQuestFact.ZhaboPages:
                case NpcQuestFact.ZhaboWatch:
                    return BossRushPackIds.Tidegate;
                case NpcQuestFact.YuXiangNotes:
                case NpcQuestFact.YuXiangStub:
                    return BossRushPackIds.LastShift;
                case NpcQuestFact.MoonwatchGauge:
                case NpcQuestFact.MoonwatchLever:
                case NpcQuestFact.MoonwatchOutlet:
                case NpcQuestFact.MoonwatchSide:
                    return BossRushPackIds.Moonwatch;
                default:
                    return BossRushPackIds.Core;
            }
        }

        private OfficialQuestBinding Build(NpcQuestDef q)
        {
            var binding = new OfficialQuestBinding
            {
                // 包已由 Enabled → PacksOk 逐条判过；这里写明任务链的包，免得投影按任务号把 5902xx 一律当成基地伙伴
                Packs = new[] { BossRushPacks.PackOfNpcQuestChain(q.Chain) },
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
                EndDelivery = persistence.EndDelivery,
                PayReward = () => PayExp(q),
                RewardsToInbox = OutsideBase,
                DeliverBlocked = () => NotYet(q.Chain),
            };
            var tasks = new List<OfficialQuestTaskBinding>();
            if (q.IsKill)
            {
                tasks.Add(new OfficialQuestTaskBinding
                {
                    TaskId = 1,
                    Done = () => IsDelivered(q) || (IsAccepted(q) && KillProgress(q) >= q.KillGoal),
                    Description = () => L10n.T("打倒" + NpcQuestCatalog.BossNameZh(q.Boss), "Defeat the " + NpcQuestCatalog.BossNameEn(q.Boss))
                        + " " + (IsDelivered(q) ? q.KillGoal : Math.Min(KillProgress(q), q.KillGoal)) + "/" + q.KillGoal,
                });
            }
            for (int i = 0; i < q.Facts.Length; i++)
            {
                NpcQuestFact fact = q.Facts[i];
                int goal = q.FactGoals[i];
                tasks.Add(new OfficialQuestTaskBinding
                {
                    TaskId = 2 + i,
                    Done = () => IsDelivered(q) || (IsAccepted(q) && FactProgress(fact) >= goal),
                    Description = () => FactText(fact) + (goal > 1 ? " " + (IsDelivered(q) ? goal : Math.Min(FactProgress(fact), goal)) + "/" + goal : string.Empty),
                });
            }
            if (tasks.Count > 0) binding.Tasks = tasks.ToArray();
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
            if (q.QuestId == 590306)
                binding.RewardItems = new[] { new OfficialQuestItemStack(q.GiftTypeId, 30) };
            else if (q.GiftTypeId != 0)
                binding.RewardItems = new[] { new OfficialQuestItemStack(q.GiftTypeId, 1) };
            else if (q.RewardItemIds.Length > 0)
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

        /// <summary>
        /// 前一条做完就解锁。拆分版里前一条因缺包不出现时跳过它（它自己的前一条做完即可），
        /// 免得整串卡死；装回包后那一条照常能补做。
        /// </summary>
        private static bool Unlocked(NpcQuestData d, NpcQuestDef q)
        {
            if (q.QuestId == 590413 && MyriadRuntimeModule.Persistence?.Load().SignedBefore != true) return false;
            if (q.Index == 0 || d.IsDone(q.Chain, q.Index - 1)) return true;
            NpcQuestDef previous = NpcQuestCatalog.Quest(q.Chain, q.Index - 1);
            return previous != null && !PacksOk(previous) && Unlocked(d, previous);
        }

        private int Stamp(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            if (d == null) return 0;
            if (d.Accepted[q.Chain] == q.Index + 1)
            {
                int stamp = 1 + Math.Min(KillProgress(q), q.KillGoal);
                for (int i = 0; i < q.Facts.Length; i++) stamp += (i + 1) * 16 * Math.Min(FactProgress(q.Facts[i]), q.FactGoals[i]);
                return stamp;
            }
            if (d.IsDone(q.Chain, q.Index)) return 1000;
            return d.Accepted[q.Chain] == 0 && Unlocked(d, q) && !q.AutoStart && GateOpen(q.Chain) ? 2000 : 0;
        }

        private bool CanOffer(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            return d != null && !q.AutoStart && persistence.Writable && !persistence.DeliveryActive && d.Accepted[q.Chain] == 0 && !d.IsDone(q.Chain, q.Index)
                && Unlocked(d, q) && InLevel() && PlayerAlive() && GateOpen(q.Chain);
        }

        private bool CanDeliver(NpcQuestDef q)
        {
            NpcQuestData d = Data;
            if (q.QuestId == 590413 && !OutsideBase())
            {
                // 只扩展听鼓的交付地点，接取仍须回到万间。提前关惊喜不能提前请出黄先生。
                if (d == null || d.Accepted[q.Chain] != q.Index + 1 || !Enabled(q) ||
                    !BossRushPacks.IsOn(BossRushPackIds.Myriad)) return false;
                var story = MyriadRuntimeModule.Persistence?.Load();
                var host = hosts[q.Chain];
                if (story == null || !story.SignedBefore || !story.HuangAtBase ||
                    host == null || !host.Owner || !host.Owner.gameObject.activeInHierarchy) return false;
            }
            else if (q.Chain >= NpcQuestCatalog.FirstMoonwatchChain && !GateOpen(q.Chain)) return false;
            if (MyriadContracts.Find(q.QuestId)?.GrantsService == true && MyriadRuntimeModule.Persistence?.Writable != true) return false;
            return d != null && persistence.Writable && d.Accepted[q.Chain] == q.Index + 1 && !d.IsDone(q.Chain, q.Index)
                && (!q.IsKill || d.Kills[q.Chain] >= q.KillGoal) && FactsDone(q) && InLevel() && PlayerAlive()
                && (q.Exp <= 0 || Duckov.EXPManager.Instance != null);
        }

        private static bool FactsDone(NpcQuestDef q)
        {
            for (int i = 0; i < q.Facts.Length; i++)
                if (FactProgress(q.Facts[i]) < q.FactGoals[i]) return false;
            return true;
        }

        // ---------------- 剧情进度与门槛（只读各自剧情的存档） ----------------

        private static int FactProgress(NpcQuestFact fact)
        {
            var task = MyriadContracts.ForFact(fact);
            if (task != null)
            {
                var d = Current?.Data;
                return d != null && (d.MyriadGoals & task.GoalBit) != 0 ? 1 : 0;
            }
            int side = MoonwatchContracts.Index(fact);
            if (side >= 0) return MoonwatchRuntimeModule.Zones?.Completed(side) == true ? 1 : 0;
            switch (fact)
            {
                case NpcQuestFact.MoonwatchGauge: return MoonwatchRuntimeModule.Visits?.Gauge == true ? 1 : 0;
                case NpcQuestFact.MoonwatchLever: return (MoonwatchRuntimeModule.Visits?.Duty ?? 0) >> 8 & 1;
                case NpcQuestFact.MoonwatchOutlet: return (MoonwatchRuntimeModule.Visits?.Duty ?? 0) >> 9 & 1;
                case NpcQuestFact.ZhaboLetterRead: return TidegateStory.RouteUnlocked ? 1 : 0;
                case NpcQuestFact.ZhaboPages:
                {
                    int n = 0;
                    for (int i = 0; i < TidegateStory.PageCount; i++) if (TidegateStory.HasPage(i)) n++;
                    return n;
                }
                case NpcQuestFact.ZhaboWatch: return TidegateStory.WatchDelivered ? 1 : 0;
                case NpcQuestFact.YuXiangNotes: return LastShiftStory.Count(LastShiftStory.Notes & LastShiftStory.AllNotes);
                case NpcQuestFact.YuXiangStub: return LastShiftStory.Journal ? 1 : 0;
                default: return 0;
            }
        }

        private static string FactText(NpcQuestFact fact)
        {
            var task = MyriadContracts.ForFact(fact);
            if (task != null) return L10n.T(task.GoalZh, task.GoalEn);
            int side = MoonwatchContracts.Index(fact);
            if (side >= 0)
                foreach (var q in NpcQuestCatalog.Quests)
                    if (q.QuestId == MoonwatchContracts.Start + side)
                        return L10n.T(string.IsNullOrEmpty(q.GoalZh) ? q.BodyZh : q.GoalZh,
                            string.IsNullOrEmpty(q.GoalEn) ? q.BodyEn : q.GoalEn);
            switch (fact)
            {
                case NpcQuestFact.MoonwatchGauge: return string.Format(L10n.T("去望月坝坝顶，看一眼启闭机房外的水尺（{0}/1）", "Read the staff gauge outside the Hoist House on the Moonwatch Dam crest ({0}/1)"), FactProgress(fact));
                case NpcQuestFact.MoonwatchLever: return L10n.T("在望月坝亲手开一次泄洪闸，活着回来", "Open the Moonwatch Dam spillway yourself once, and come back alive");
                case NpcQuestFact.MoonwatchOutlet: return L10n.T("从望月坝导流洞的出水口钻出来一次，活着回来", "Come out through the Moonwatch Dam diversion tunnel outlet once, and come back alive");
                case NpcQuestFact.ZhaboLetterRead: return L10n.T("读闸伯的信", "Read Old Zha's letter");
                case NpcQuestFact.ZhaboPages: return L10n.T("找回闸工日志", "Recover the Gatekeeper's Log pages");
                case NpcQuestFact.ZhaboWatch: return L10n.T("把潮汐怀表交给闸伯", "Give the Tide Pocket Watch to Old Zha");
                case NpcQuestFact.YuXiangNotes: return L10n.T("带出末班票的线索", "Bring out clues to the last ticket");
                case NpcQuestFact.YuXiangStub: return L10n.T("把末班票根交给余响", "Give the Last Shift Ticket Stub to Yu Xiang");
                default: return string.Empty;
            }
        }

        /// <summary>苇白 / 浮舟 / 钟守接在各自原有的航路任务之后；折翎要先和解或者打赢他。其余没有门槛。</summary>
        private bool GateOpen(int chain)
        {
            if (chain >= NpcQuestCatalog.FirstMyriadChain)
                return MyriadRaidScene.Enabled && MyriadRaidScene.IsActiveScene && MyriadRuntimeModule.Persistence != null
                    && BossRushPacks.IsOn(BossRushPackIds.Myriad);
            if (chain >= NpcQuestCatalog.FirstMoonwatchChain) return MoonwatchRaidScene.Enabled && MoonwatchRaidScene.IsActiveScene;
            switch (chain)
            {
                case NpcQuestCatalog.Weibai: return IslandHas(SkyIslandStoryFlag.BeaconQuestDelivered);
                case NpcQuestCatalog.Fuzhou: return IslandHas(SkyIslandStoryFlag.BellCourtQuestDelivered);
                case NpcQuestCatalog.Bellkeeper: return IslandHas(SkyIslandStoryFlag.HomecomingQuestDelivered);
                case NpcQuestCatalog.Zheling:
                {
                    SkyIslandStoryData island = IslandStory();
                    return island != null && island.ZhelingResolved;
                }
                default: return true;
            }
        }

        private bool IslandHas(SkyIslandStoryFlag flag)
        {
            SkyIslandStoryData island = IslandStory();
            return island != null && island.Has(flag);
        }

        private SkyIslandStoryData IslandStory()
        {
            bool onIsland;
            SkyIslandStoryService story = SkyIslandOfficialQuestStory.Resolve(owner, out onIsland);
            return story != null ? story.Current : null;
        }

        /// <summary>剧情到了就把串首挂上（闸伯的信寄到）。每秒一拍，11 串整数比较。</summary>
        private void TryAutoStart()
        {
            NpcQuestData d = Data;
            if (d == null || persistence.DeliveryActive || !persistence.Writable) return;
            for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
            {
                if (d.Accepted[chain] != 0 || d.Done[chain] != 0) continue;
                NpcQuestDef q = NpcQuestCatalog.Quest(chain, 0);
                if (q == null || !q.AutoStart || !AutoStartReady(q)) continue;
                int startChain = chain;
                if (Commit(next => { next.Accepted[startChain] = 1; next.Kills[startChain] = 0; })) Changed();
                d = Data;
                if (d == null) return;
            }
        }

        private static bool AutoStartReady(NpcQuestDef q)
        {
            if (q.Chain != NpcQuestCatalog.Zhabo || !TidegateStory.Writable) return false;
            TidegateStoryData story = TidegateStory.Current;
            return story != null && story.LetterDelivered;
        }

        private bool Accept(NpcQuestDef q, out string message)
        {
            message = Later(q.Chain);
            if (!CanOffer(q)) return false;
            var task = MyriadContracts.Find(q.QuestId);
            // 只有四角屋认可此前已合的缝。其余任务一律从接取之后开始计。
            bool corners = q.QuestId == 590411 && MyriadRuntimeModule.Persistence?.Load().Seams == 15;
            if (!Commit(d =>
            {
                d.Accepted[q.Chain] = q.Index + 1;
                d.Kills[q.Chain] = 0;
                if (task != null)
                    d.MyriadGoals = corners ? d.MyriadGoals | task.GoalBit : d.MyriadGoals & ~task.GoalBit;
            })) return false;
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
            if (q.Money > 0 && !pendingPayments.Contains(q.QuestId))
            {
                if (!BossRushMoneyTransfer.TryAdd(q.Money, "NpcQuests")) { message = Later(q.Chain); return false; }
                paidNow = true;
                pendingPayments.Add(q.QuestId);
            }
            var task = MyriadContracts.Find(q.QuestId);
            var services = task?.GrantsService == true ? MyriadRuntimeModule.Persistence : null;
            int slot = SavesSystem.CurrentSlot;
            bool granted = services != null && (services.Load().Services & (1 << task.Resident)) == 0;
            if (granted && !services.SetService(task.Resident, true)) return false;
            if (slot != SavesSystem.CurrentSlot || !Commit(d =>
            {
                d.Accepted[q.Chain] = 0;
                d.Kills[q.Chain] = 0;
                d.Done[q.Chain] |= 1 << q.Index;
                if (task != null) d.MyriadGoals &= ~task.GoalBit;
            }))
            {
                if (granted && slot == SavesSystem.CurrentSlot && !services.SetService(task.Resident, false))
                    Debug.LogWarning(LogTag + " 万间优惠未能撤回，交付事实仍须核对。quest=" + q.QuestId);
                if (paidNow && BossRushMoneyTransfer.TryDebit(q.Money, true, true, "NpcQuests"))
                {
                    pendingPayments.Remove(q.QuestId);
                    message = L10n.T("这笔没记上，钱先收回了，过会儿再来交。", "That didn't get recorded, so the money was taken back. Hand it in again shortly.");
                }
                else if (pendingPayments.Contains(q.QuestId))
                {
                    message = L10n.T("钱已经给你了，这笔还没记上。过会儿再交一次，不会再给钱。", "You've already been paid, but it wasn't recorded. Hand it in again shortly; you won't be paid twice.");
                }
                return false;
            }
            pendingPayments.Remove(q.QuestId);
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
            if (!CanDeliver(q) || !persistence.BeginDelivery(collect, OutsideBase())) return false;
            message = null;
            return true;
        }

        private static MyriadCommission CurrentMyriad(int chain)
        {
            if (chain < NpcQuestCatalog.FirstMyriadChain || chain >= NpcQuestCatalog.ChainCount) return null;
            var d = Current?.Data;
            int index = d == null ? 0 : Math.Max(0, d.Accepted[chain] - 1);
            var def = NpcQuestCatalog.Quest(chain, index);
            return def == null ? null : MyriadContracts.Find(def.QuestId);
        }

        private static string Later(int chain)
        {
            var task = CurrentMyriad(chain);
            if (task != null) return L10n.T(task.WaitZh, task.WaitEn);
            switch (chain)
            {
                case NpcQuestCatalog.Dingdang: return L10n.T("叮当的锤子卡住了，等一下再说！", "Dingdang's hammer is stuck. Hold on a sec!");
                case NpcQuestCatalog.Yuzhi: return L10n.T("手上有病人，等会儿。", "I've got a patient. Give me a minute.");
                case NpcQuestCatalog.Awen: return L10n.T("老板稍等，我这儿在对单子。", "One sec, boss. I'm checking my orders.");
                case NpcQuestCatalog.Zhabo: return L10n.T("等等，水声太大，我没听清。", "Hold on. The water's too loud, I didn't catch that.");
                case NpcQuestCatalog.YuXiang: return L10n.T("等这班车过去。", "Wait for this train to pass.");
                case NpcQuestCatalog.Qinghe: return L10n.T("手上全是泥，等我洗洗。", "My hands are all mud. Let me wash up.");
                case NpcQuestCatalog.Miantai: return L10n.T("药在火上，等会儿。", "The medicine's on the fire. In a bit.");
                case NpcQuestCatalog.Zheling: return L10n.T("等一下。", "One moment.");
                case NpcQuestCatalog.Weibai: return L10n.T("嘘，我在听风铃。", "Shh. I'm listening to the chimes.");
                case NpcQuestCatalog.Fuzhou: return L10n.T("等我把这一页点完。", "Let me finish counting this page.");
                case NpcQuestCatalog.FirstMoonwatchChain + 0: return L10n.T("先等着，货还没归拢清。", "Hold on — still sorting out the stock.");
                case NpcQuestCatalog.FirstMoonwatchChain + 1: return L10n.T("炉火正旺，等我这铁家伙凉一凉。", "Furnace is still hot — wait for this piece to cool.");
                case NpcQuestCatalog.FirstMoonwatchChain + 2: return L10n.T("嘘，别惊着栏里的家伙。", "Shh, don't spook the ones in the pens.");
                case NpcQuestCatalog.FirstMoonwatchChain + 3: return L10n.T("账本还没翻到这一行，稍等。", "Still thumbing the ledger to your page — one sec.");
                case NpcQuestCatalog.FirstMoonwatchChain + 4: return L10n.T("我在数弹壳呢，别岔了数！", "Counting casings here — don't make me lose count!");
                case NpcQuestCatalog.FirstMoonwatchChain + 5: return L10n.T("药碾子正响着，老婆子手慢，等等。", "Mortar's going — old hands take a moment.");
                case NpcQuestCatalog.FirstMoonwatchChain + 6: return L10n.T("正封邮袋呢！等我按完邮戳！", "Sealing the mailbag! Wait till I stamp this!");
                case NpcQuestCatalog.FirstMoonwatchChain + 7: return L10n.T("喝口茶喘口气，下回分解且听一会儿！", "Sip your tea and catch a breath — next chapter in a moment!");
                case NpcQuestCatalog.FirstMoonwatchChain + 8: return L10n.T("货架刚摆齐，客官稍微等一等。", "Just straightening the shelves — one moment, please.");
                case NpcQuestCatalog.FirstMoonwatchChain + 9: return L10n.T("先让我清清嗓子——岁数大了废话多。", "Let me clear my throat first — old bones talk slow.");
                case NpcQuestCatalog.FirstMoonwatchChain + 10: return L10n.T("对时还没完，仪表别碰！", "Still syncing the timer — don't touch the dials!");
                case NpcQuestCatalog.FirstMoonwatchChain + 11: return L10n.T("手里握着火线呢，别靠太近！", "Got a live wire in hand — stand back a bit!");
                default: return L10n.T("（他摆摆手，示意你等一等。）", "(He waves you to wait a moment.)");
            }
        }

        private static string NotYet(int chain)
        {
            var task = CurrentMyriad(chain);
            if (task != null) return L10n.T(task.WaitZh, task.WaitEn);
            switch (chain)
            {
                case NpcQuestCatalog.Dingdang: return L10n.T("还没好呢！叮当等着。", "Not done yet! Dingdang is waiting.");
                case NpcQuestCatalog.Yuzhi: return L10n.T("还没好。去吧。", "Not yet. Go on.");
                case NpcQuestCatalog.Awen: return L10n.T("老板，这单还没完呢。", "Boss, this one isn't done yet.");
                case NpcQuestCatalog.Zhabo: return L10n.T("不急，水又跑不了。", "No hurry. The water's not going anywhere.");
                case NpcQuestCatalog.YuXiang: return L10n.T("还没到站。", "We haven't reached the stop yet.");
                case NpcQuestCatalog.Qinghe: return L10n.T("还差一点，地不等人的。", "Not quite. The fields won't wait.");
                case NpcQuestCatalog.Miantai: return L10n.T("还没好。", "Not yet.");
                case NpcQuestCatalog.Zheling: return L10n.T("还没了结。", "It's not settled yet.");
                case NpcQuestCatalog.Weibai: return L10n.T("音还不准呢。", "It's still out of tune.");
                case NpcQuestCatalog.Fuzhou: return L10n.T("人还没点齐。", "Not everyone's accounted for yet.");
                case NpcQuestCatalog.FirstMoonwatchChain + 0: return L10n.T("还没办妥？别跟外头瞎打听。", "Not settled yet? Keep quiet about it outside.");
                case NpcQuestCatalog.FirstMoonwatchChain + 1: return L10n.T("事儿还没办妥，急什么。", "Hold your horses, it's not sorted yet.");
                case NpcQuestCatalog.FirstMoonwatchChain + 2: return L10n.T("栏里的事还没安顿好呢。", "Things at the pens aren't settled yet.");
                case NpcQuestCatalog.FirstMoonwatchChain + 3: return L10n.T("账还没交清，跑快点再去办。", "Tab isn't cleared yet — hurry along.");
                case NpcQuestCatalog.FirstMoonwatchChain + 4: return L10n.T("箱子还没见到影儿，回头再来。", "Haven't seen hide nor hair of those crates yet.");
                case NpcQuestCatalog.FirstMoonwatchChain + 5: return L10n.T("方药的事还没凑齐，心急熬不出好药。", "Still missing pieces. Rushing never brewed good medicine.");
                case NpcQuestCatalog.FirstMoonwatchChain + 6: return L10n.T("单子还没收齐呢，快去跑一趟！", "Still short on that run — go check again!");
                case NpcQuestCatalog.FirstMoonwatchChain + 7: return L10n.T("折子还没凑齐，醒木拍不响。", "Pages aren't whole yet — can't snap the clapper on half a tale.");
                case NpcQuestCatalog.FirstMoonwatchChain + 8: return L10n.T("章还没盖满，纪念品还不能交差哟。", "Stamps aren't full yet — can't cash in the keepsake.");
                case NpcQuestCatalog.FirstMoonwatchChain + 9: return L10n.T("那份底稿还没拿到手吗？慢慢找。", "Haven't fetched that draft yet? Take your time.");
                case NpcQuestCatalog.FirstMoonwatchChain + 10: return L10n.T("手头这摊事还没对上，急不得。", "This log still doesn't square yet — can't rush it.");
                case NpcQuestCatalog.FirstMoonwatchChain + 11: return L10n.T("线路还没接通，等灯亮了再说。", "Circuit isn't live yet — come back when the bulbs light.");
                default: return L10n.T("（他摇摇头。）", "(He shakes his head.)");
            }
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
                module.CountKill(boss);
            }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 记 Boss 击倒失败: " + e.Message); }
        }

        /// <summary>天空岛头目 / 岛主被主角打倒（岛上剧情同一个事件，只算主角、每只派发一次）。</summary>
        private void OnIslandBossDefeated(SkyIslandBossProfile profile, Vector3 position)
        {
            try
            {
                NpcQuestBoss boss = profile == null ? NpcQuestBoss.None : NpcQuestCatalog.IslandBoss(profile.Id);
                if (boss == NpcQuestBoss.None || !WantsKill(boss)) return;
                CountKill(boss);
            }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 记岛上头目击倒失败: " + e.Message); }
        }

        private void CountKill(NpcQuestBoss boss)
        {
            if (Commit(d =>
            {
                for (int chain = 0; chain < NpcQuestCatalog.ChainCount; chain++)
                {
                    NpcQuestDef q = d.Accepted[chain] > 0 ? NpcQuestCatalog.Quest(chain, d.Accepted[chain] - 1) : null;
                    if (q != null && q.Boss == boss && d.Kills[chain] < q.KillGoal) d.Kills[chain]++;
                }
            })) Changed();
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
            if (module == null || index < 0 || index >= NpcQuestCatalog.Blueprints.Length) return false;
            NpcQuestData d = module.Data;
            if (d == null || module.persistence.DeliveryActive) return false;
            if (d.IsRecorded(blueprintTypeId)) return true;
            return module.Commit(next => next.Recorded |= 1 << index);
        }

        // ---------------- 丢图补寄 ----------------

        /// <summary>
        /// 交过的委托给的蓝图，既没录入、身上 / 仓库 / 快递站也都找不到（出击时带丢了）：在基地由阿稳补寄到快递站，
        /// 每个游戏日最多一次（口径同闸伯补寄信，TidegateStory）。蓝图不能卖，多寄一张也只是多一张废纸。
        /// </summary>
        private void TryResendLostBlueprints()
        {
            LevelManager level = LevelManager.Instance;
            if (level == null || !level.IsBaseLevel || persistence.DeliveryActive) return;
            long day = GameClock.Instance == null ? -1L : GameClock.Day;
            if (day < 0 || day == resendDay) return;
            NpcQuestData d = Data;
            if (d == null || !persistence.Writable) return;
            HashSet<int> owned = null;
            var items = new List<Item>();
            string firstNpcZh = null, firstNpcEn = null, firstNameZh = null, firstNameEn = null;
            try
            {
                foreach (NpcQuestDef quest in NpcQuestCatalog.Quests)
                {
                    if (!d.IsDone(quest.Chain, quest.Index)) continue;
                    foreach (int typeId in quest.RewardItemIds)
                    {
                        if (d.IsRecorded(typeId)) continue;
                        if (owned == null)
                        {
                            // 玩家、仓库和快递都准备好才查，加载中留到下一拍。
                            if (!OfficialQuestItems.CanCollectAssets(false)) return;
                            owned = OwnedBlueprints();
                        }
                        if (owned.Contains(typeId) || !NpcBlueprints.EnsureRuntimeRegistration(typeId)) continue;
                        Item item = ItemAssetsCollection.InstantiateSync(typeId);
                        if (item == null) continue;
                        items.Add(item);
                        owned.Add(typeId);
                        if (firstNpcZh != null) continue;
                        firstNpcZh = NpcQuestCatalog.NpcNameZh(quest.Chain);
                        firstNpcEn = NpcQuestCatalog.NpcNameEn(quest.Chain);
                        NpcBlueprintDef def = NpcQuestCatalog.Blueprint(typeId);
                        firstNameZh = def.NameZh;
                        firstNameEn = def.NameEn;
                    }
                }
                resendDay = day;
                if (items.Count == 0) return;
                string banner = items.Count == 1
                    ? L10n.T("阿稳：" + firstNpcZh + "说你那张「" + firstNameZh + "」多半弄丢了，又画了一张托我捎来，放快递站了。",
                        "Awen: " + firstNpcEn + " figures you lost the \"" + firstNameEn + "\", so they drew another. It's waiting at the delivery point.")
                    : L10n.T("阿稳：" + firstNpcZh + "他们说你有几张图纸多半弄丢了，又画了几张托我捎来，放快递站了。",
                        "Awen: " + firstNpcEn + " and the others figure you lost a few of their drawings, so they made new ones. They're waiting at the delivery point.");
                int fallback;
                int sent = CourierService.QuickDeliverItems(items, banner, true, out fallback);
                Debug.Log(LogTag + " BLUEPRINT_RESENT day=" + day + " count=" + items.Count + " sent=" + sent + " fallback=" + fallback);
            }
            catch (Exception e)
            {
                resendDay = day;
                Debug.LogWarning(LogTag + " 补寄蓝图失败，明天再试：" + e.Message);
            }
            finally
            {
                OfficialQuestItems.Discard(items);
            }
        }

        /// <summary>
        /// Boss 额外掉落用（SetBonusBossDropHandler）：候选里等概率挑一张还没录入、主角身上也没带着的；一张都没有返回 0。
        /// 只在 Boss 死亡那一拍调一次。存档读不了时不掉（不知道录没录过）。
        /// </summary>
        internal static int PickUnrecordedBlueprint(int[] candidates)
        {
            NpcQuestRuntimeModule module = Current;
            NpcQuestData d = module == null ? null : module.Data;
            if (d == null || candidates == null) return 0;
            HashSet<int> carried = new HashSet<int>();
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null && player.CharacterItem != null) CollectBlueprints(player.CharacterItem, carried);
            int pick = 0, seen = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                int typeId = candidates[i];
                if (NpcQuestCatalog.Blueprint(typeId) == null || d.IsRecorded(typeId) || carried.Contains(typeId)) continue;
                seen++;
                if (UnityEngine.Random.Range(0, seen) == 0) pick = typeId;
            }
            return pick;
        }

        /// <summary>调用方已核实主角、基地仓库和快递缓冲都已就绪。</summary>
        private static HashSet<int> OwnedBlueprints()
        {
            var owned = new HashSet<int>();
            CollectBlueprints(CharacterMainControl.Main.CharacterItem, owned);
            List<Item> stored = PlayerStorage.Inventory.Content;
            for (int i = 0; i < stored.Count; i++) if (stored[i] != null) CollectBlueprints(stored[i], owned);
            foreach (ItemTreeData tree in PlayerStorage.IncomingItemBuffer)
                if (tree != null && tree.entries != null)
                    foreach (ItemTreeData.DataEntry entry in tree.entries)
                        if (entry != null && NpcQuestCatalog.Blueprint(entry.typeID) != null) owned.Add(entry.typeID);
            return owned;
        }

        private static void CollectBlueprints(Item root, HashSet<int> owned)
        {
            if (NpcQuestCatalog.Blueprint(root.TypeID) != null) owned.Add(root.TypeID);
            List<Item> children = root.GetAllChildren(true, true);
            for (int i = 0; i < children.Count; i++)
                if (children[i] != null && NpcQuestCatalog.Blueprint(children[i].TypeID) != null) owned.Add(children[i].TypeID);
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
                if (hosts[i] != null && hosts[i].Giver != null)
                {
                    OfficialQuestGiverLocator.RefreshMarker(hosts[i].Giver);
                    RefreshPaperDoor(i, hosts[i]);
                }
            SkyIslandOfficialQuestGivers.RefreshMarkers(); // 苇白 / 浮舟 / 钟守挂在岛上原有的给予者下面
        }
    }
}
