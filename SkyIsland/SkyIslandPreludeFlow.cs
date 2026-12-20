using System;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.MiniMaps;
using Duckov.Quests;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 晴岚群岛的官方世界序章：官方 Jeff 的 Quest 页面负责接取 / 交付，仓库区放一具航向仪与一名群岛头目（2026-12-18 起，原在零号区），
    /// 状态以 BossRush 自己的分槽存档为权威；官方任务投影由 SkyIslandOfficialQuestBridge 管理。
    /// </summary>
    internal sealed class SkyIslandPreludeFlow : IDisposable
    {
        // 2026-12-18 owner 转新档玩家反馈（极限难度，第一张图就撞上「伤害高又肉」的断风游猎·守）后拍板：
        // 「断风游猎放到仓库区的一个小角落里吧」。航向仪和守卫是一个目标，整组从零号区挪到仓库区，数值不动。
        private const string ObjectiveScene = "Level_HiddenWarehouse";
        private const float TickInterval = 0.25f;
        private const float BossActivationRange = 70f;
        /// <summary>官方地图上圈出的目标半径（米）：够把坠落点和守卫一起圈进去，又不至于盖住半张仓库区。</summary>
        private const float ObjectiveMarkerRadius = 22f;
        /// <summary>交付「云上的坐标」时 Jeff 付的钱。官方完成面板照 Reward_Money 显示，实际发放随交付事实一次完成。</summary>
        internal const int DeliveryMoney = 5000;
        /// <summary>「航向仪在不在玩家身上」的采样间隔：只在任务进行中的那段时间里采，其余时候一次都不扫。</summary>
        private const float InstrumentPollInterval = 1f;
        private const string QuestObjectName = "BossRush_SkyIslandPrelude_OfficialQuest";
        private const string QuestNameKey = "BossRush_SkyIslandPrelude_QuestName";
        private const string QuestDescriptionKey = "BossRush_SkyIslandPrelude_QuestDescription";
        internal const string DepartureNameKey = "BossRush_SkyIsland_Departure";
        internal const string ObjectiveNameKey = "BossRush_SkyIslandPrelude_Objective";
        internal const string InstrumentNameKey = "BossRush_SkyIslandPrelude_Instrument";
        // 仓库区西缘一条夹在岩壁、铁栅与集装箱之间的小路（2026-12-18 隔离副本采样定点）：
        // 全图 704 个官方刷怪点里离它最近 16 米，25 米内 5 个、40 米内 11 个，是同等条件下最少的一处；
        // 离撤离点 92 米、官方狙击头目刷点 83 米、百兽志装卸区巢穴 78 米，头顶露天、四周平地，导航面与出生点连通。
        // 守卫在东侧 6 米（BossOffset），那里同样可走。零号区旧锚点 (304.0, 8.22, 234.0) 随整组目标一起撤掉。
        private static readonly Vector3 ObjectiveAnchor = new Vector3(48.8f, 0.02f, 183.5f);
        private static readonly Vector3 BossOffset = new Vector3(6f, 0f, 0f);
        private static SkyIslandPreludeFlow active;

        private readonly ModBehaviour owner;
        private readonly Action routeOpened;
        private readonly SkyIslandOfficialQuestBridge officialQuest;
        private SkyIslandStoryService story;
        private QuestGiver jeff;
        private GameObject objectiveRoot;
        private SkyIslandPreludeArtifactInteractable artifact;
        private CharacterMainControl boss;
        private SimplePointOfInterest mapMarker;
        private bool disposed, routeUnlocked, bossDead, bossSpawning, objectiveAnnounced, poiWarned, bundleWarned;
        private bool bundleDeployed, storyReady;
        /// <summary>上一次采样时玩家（背包 + 仓库）手上有没有航向仪。任务窗口之外恒为 false，不做无谓扫描。</summary>
        private bool holdsInstrument;
        /// <summary>本次故事打开后是否已经采过一次样。没采过就不拿 <see cref="holdsInstrument"/> 去推翻剧情位，
        /// 否则每次切场景的头一秒官方目标都会先变回未完成、再完成一次，白响一次「目标完成」。</summary>
        private bool instrumentSampled;
        private float nextInstrumentPoll;
        /// <summary>资源可用性由现有关卡调度刷新；常驻任务查询只读内存，真正登岛仍由租约核查文件。</summary>
        internal static bool BundleDeployed { get { return active != null && !active.disposed && active.bundleDeployed; } }
        private int openedSlot = -1, generation, jeffAttempts;
        private float nextTick, nextJeffAttempt, nextBossAttempt, nextPoiAttempt;

        internal SkyIslandPreludeFlow(ModBehaviour host, Action onRouteOpened, SkyIslandOfficialQuestBridge bridge)
        {
            owner = host;
            routeOpened = onRouteOpened;
            active = this;
            officialQuest = bridge;
            InjectLocalizations();
            if (officialQuest != null) officialQuest.Register(BuildDefinition());
        }

        internal static void InjectLocalizations()
        {
            SkyIslandResidentInteractable.InjectLocalizations();
            // 交互体只在 Awake / Start 读取 key；已有目标随全局语言注入刷新，不重建场景对象。
            LocalizationHelper.InjectLocalization(DepartureNameKey,
                L10n.T("前往天空岛 · 晴岚群岛", "Depart for Sky Islands · Qinglan"));
            LocalizationHelper.InjectLocalization(ObjectiveNameKey,
                L10n.T("失落的航向仪", "Lost Navigation Instrument"));
            // 圈中间摆的是一台摔坏的航向仪，不是残骸；守卫的尸体箱另在它倒下的地方（2026-10-17 剧情指引全面核查）。
            LocalizationHelper.InjectLocalization(InstrumentNameKey,
                L10n.T("从摔坏的航向仪上拆一具", "Salvage one from the downed instrument"));
            LocalizationHelper.InjectLocalization(QuestNameKey, L10n.T("云上的坐标", "Coordinates Above the Clouds"));
            LocalizationHelper.InjectLocalization(QuestDescriptionKey,
                L10n.T("仓库区掉下来一台航向仪，不是地面上的东西。守着它的那个家伙也不像本地拾荒者。帮我把航向仪带回来，我想看看它记了什么。",
                    "A navigation instrument fell into the Hidden Warehouse, and it is not from down here. Whatever guards it is no local scavenger either. Bring the instrument back to me. I want to see what it recorded."));
        }

        /// <summary>序章在官方任务表里的定义：给予者官方 Jeff，只在基地可接，交付要求人在基地（见 TryCompleteOfficialQuest）。</summary>
        private SkyIslandOfficialQuestDefinition BuildDefinition()
        {
            return new SkyIslandOfficialQuestDefinition
            {
                QuestId = SkyIslandOfficialQuestTable.PreludeQuestId, GiverId = (int)QuestGiverID.Jeff,
                ObjectName = QuestObjectName, NameKey = QuestNameKey, DescriptionKey = QuestDescriptionKey,
                Name = () => L10n.T("云上的坐标", "Coordinates Above the Clouds"),
                Description = () => L10n.T("仓库区掉下来一台航向仪，守着它的家伙不是本地人。把航向仪带回来给杰夫。",
                    "A navigation instrument fell into the Hidden Warehouse, and its guard is no local. Bring the instrument back to Jeff."),
                AcceptedFlag = SkyIslandStoryFlag.PreludeAccepted, DeliveredFlag = SkyIslandStoryFlag.RouteUnlocked,
                AcceptAction = SkyIslandStoryAction.AcceptPrelude, DeliverAction = SkyIslandStoryAction.UnlockRoute,
                Gate = context => !context.OnIsland && context.InBaseHub && context.BundleDeployed && context.NoConflictingMode,
                Accept = TryAcceptOfficialQuest, Deliver = TryCompleteOfficialQuest,
                // 官方任务页的「所需物品」栏与完成面板的奖励行都只是投影：真正的账记在本槽剧情事实上，
                // 钱在交付那一拍随 RouteUnlocked 一起发，读档重建投影不会再发第二次（见 SkyIslandOfficialQuestBridge）。
                RequiredItemId = SkyIslandNavInstrumentConfig.TYPE_ID, RequiredItemCount = 1, RewardMoney = DeliveryMoney,
                // 2026-09-27 owner：序章也给物品。Jeff 送第一趟上岛的补给：回血的药膏、防夜风的驱风香、夜里照路的风灯。
                // 由共享核心在交付事务里生成、交付成功后发进背包（人在基地，放不下进仓库）；老档回填航线不补发。
                RewardItems = new[]
                {
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandStarmossSalve, 2),
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandWindwardIncense, 2),
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandWindLantern, 1),
                },
                Tasks = new[]
                {
                    new SkyIslandOfficialQuestTaskDefinition
                    {
                        TaskId = 1,
                        // 「交付物在身上」才算目标完成：丢了就把完成按钮收回去，让玩家看到的判据和点下去的判据是同一份。
                        // 已交付的那一份投影在 history 里，这时 holdsInstrument 已经是 false，用航线位兜住。
                        Done = data => data.Has(SkyIslandStoryFlag.PreludeInstrumentRecovered) &&
                            (data.SkyIslandRouteUnlocked || !instrumentSampled || holdsInstrument),
                        // 中文写「杰夫」：官方中文名牌就是这两个字（Character_Jeff / QuestGiver_Jeff），鸭王征程同一位 NPC 也这么写。
                        Description = data => data.SkyIslandRouteUnlocked
                            ? L10n.T("坐标已经交给杰夫了。去基地船边，选「前往天空岛」。", "The coordinates are with Jeff now. Go to the boat at base and pick 'Depart for Sky Islands'.")
                            : !data.Has(SkyIslandStoryFlag.PreludeInstrumentRecovered)
                                ? L10n.T("去仓库区，干掉看守的家伙，把失落的航向仪带回来。",
                                    "Head to the Hidden Warehouse, put down the guard, and bring back the lost navigation instrument.")
                                : !instrumentSampled || holdsInstrument
                                    ? L10n.T("航向仪在你身上了，回基地找杰夫。",
                                        "You have the instrument. Take it back to Jeff at base.")
                                    // 换场景就会把「守卫已倒」清掉，守卫回来之前摔坏的那台拆不了：先说要再打一次（2026-10-17 剧情指引全面核查）。
                                    : L10n.T("航向仪不在你身上了。回仓库区把看守再打倒一次，航向仪在它的箱子里。",
                                        "You are no longer carrying the instrument. Go back to the Hidden Warehouse and put the guard down again; the instrument will be in its box."),
                        ExtraHint = data => data.SkyIslandRouteUnlocked ? null
                            : data.Has(SkyIslandStoryFlag.PreludeInstrumentRecovered) && (!instrumentSampled || holdsInstrument)
                                ? L10n.T("交付的时候杰夫会把航向仪收走。", "Jeff takes the instrument when you hand it in.")
                                // 圈只画在仓库区的地图上，在基地打开地图看不到。
                                : L10n.T("到了仓库区打开地图，圈出来的那一带就是它掉下来的地方。要普通出击去仓库区，开着 BossRush 等模式时它不会出现。",
                                    "Once in the Hidden Warehouse, open the map: the ring is where it came down. Go on a normal raid to the Hidden Warehouse; it won't appear while BossRush or another mode is running."),
                    },
                },
            };
        }

        internal bool RouteUnlocked
        {
            get
            {
                if (!routeUnlocked) return false;
                try { return openedSlot == Saves.SavesSystem.CurrentSlot; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>快速出发（出发地图里的天空岛条目）走和码头小船同一个出发前收尾。</summary>
        internal static bool TryPrepareActiveDeparture(out string reason)
        {
            if (active == null) { CanUseRoute(out reason); return false; }
            return active.TryPrepareDeparture(out reason);
        }

        internal static bool CanUseRoute(out string reason)
        {
            if (active != null && active.RouteUnlocked)
            {
                reason = null;
                return true;
            }
            reason = L10n.T("先在基地找杰夫接下「云上的坐标」，把仓库区那台航向仪带回去交给他。",
                "Take Coordinates Above the Clouds from Jeff at base first, then bring him the instrument from the Hidden Warehouse.");
            return false;
        }

        internal void Schedule()
        {
            bundleDeployed = SkyIslandRaidLease.IsBundleDeployed();
            jeffAttempts = 12;
            nextJeffAttempt = Time.unscaledTime + 0.5f;
            nextTick = 0f;
        }

        internal void OnStartedLoading()
        {
            generation++;
            nextInstrumentPoll = 0f;
            ClearJeff();
            ClearObjective();
            CloseStory();
        }

        internal void Tick()
        {
            if (disposed || owner == null || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + TickInterval;
            if (SceneLoader.IsSceneLoading || LevelManager.LevelInitializing || !LevelManager.LevelInited) return;
            if (owner.GetComponent<SkyIslandSession>() != null) return;
            // 场景包缺失时不把玩家引进一条无法完成的任务链；更新完整资源后，下次关卡就绪会自然恢复。
            if (!bundleDeployed)
            {
                ClearJeff();
                ClearObjective();
                if (!bundleWarned)
                {
                    bundleWarned = true;
                    ModBehaviour.CriticalLog("sky-island-bundle-missing",
                        "[SkyIslandPrelude] 缺少 " + SkyIslandRaidLease.BundleRelativePath + "，不开放 Jeff 前置任务与晴岚航线。");
                }
                return;
            }
            if (!EnsureStory()) return;
            // 航线位每拍按剧情事实重读：F3「清空天空岛进度」等整份替换剧情后，旧缓存会让船点选项在序章交付前还挂着、
            // Jeff 也不再挂任务（2026-10-01 owner 实测）。交付 / 迁移写入同一份事实，这里读到的就是权威值。
            routeUnlocked = story.Current != null && story.Current.SkyIslandRouteUnlocked;
            RefreshInstrumentState();

            Scene scene = SceneManager.GetActiveScene();
            if (SceneRuntimeGate.IsBaseHubSceneName(scene.name))
            {
                ClearObjective();
                if (RouteUnlocked) ClearJeff();
                else EnsureJeff();
                story.Tick(true);
                return;
            }

            ClearJeff();
            if (scene.name == ObjectiveScene && ShouldRunObjective() && NoConflictingMode()) EnsureObjective();
            else
            {
                ClearObjective();
                // 以前这里静默清掉守卫，玩家在 BossRush 里打再多也等不到它。每张图只说一次。
                if (scene.name == ObjectiveScene && ShouldRunObjective() && !bossDead && conflictNoticeGeneration != generation)
                {
                    conflictNoticeGeneration = generation;
                    Report(L10n.T("仓库区正在跑别的模式，断风游猎这趟不会现身；普通出击再来。",
                        "Another mode is running in the Hidden Warehouse, so the Galebreaker won't show up this time. Come back on a normal raid."), false);
                }
            }
            story.Tick(bossDead);
        }

        private bool EnsureStory()
        {
            if (story != null && story.IsCurrentSlot && storyReady) return true;
            if (story != null && !story.IsCurrentSlot) CloseStory();
            try
            {
                if (story == null)
                {
                    // 同槽重开先接回尚未落盘的门面；不能从旧磁盘创建第二个 writer 覆盖待保存事实。
                    story = SkyIslandStorySaveRecovery.TakeCurrent();
                    if (story == null)
                    {
                        story = new SkyIslandStoryService();
                        story.Open();
                    }
                    openedSlot = Saves.SavesSystem.CurrentSlot;
                }
                bool migrated;
                string message;
                if (!story.EnsureRouteCompatibility(out migrated, out message))
                {
                    // 临时写屏障下保留同一门面，下一拍重试；未完成兼容检查前不向任务桥发布半就绪故事。
                    story.Tick(SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name));
                    return false;
                }
                storyReady = true;
                SkyIslandOfficialQuestStory.SetBaseSource(story);
                routeUnlocked = story.Current != null && story.Current.SkyIslandRouteUnlocked;
                if (migrated)
                {
                    story.Tick(true);
                    ModBehaviour.DevLog("[SkyIslandPrelude] 既有群岛进度已迁移为航线解锁，slot=" + openedSlot);
                }
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[SkyIslandPrelude] [WARNING] 序章记录未就绪: " + e.Message);
                CloseStory();
                return false;
            }
        }

        private int conflictNoticeGeneration = -1;

        private bool NoConflictingMode()
        {
            string mode;
            return !owner.ValidationHasActiveMode(out mode);
        }

        internal bool TryAcceptOfficialQuest(out string message)
        {
            if (story == null || !story.IsCurrentSlot || story.Current == null || !story.CanWrite)
            {
                message = story == null ? L10n.T("晴岚任务尚未就绪。", "The Qinglan quest is not ready yet.") : story.SaveStatus;
                return false;
            }
            if (story.Current.Has(SkyIslandStoryFlag.PreludeAccepted))
            {
                message = null;
                return true;
            }
            if (!story.TryApply(SkyIslandStoryAction.AcceptPrelude, out message)) return false;
            story.Tick(true);
            nextInstrumentPoll = 0f;
            Report(L10n.T("杰夫在你仓库区的地图上圈了个地方。到了仓库区打开地图，就在圈里头。东西在谁手上，你到了就知道。",
                "Jeff circles a spot on your Hidden Warehouse map. Open the map once you're there; it's inside the ring. You will find out who is holding it when you get there."), false);
            return true;
        }

        internal bool TryCompleteOfficialQuest(out string reason)
        {
            if (RouteUnlocked) { reason = null; return true; }
            if (story == null || !story.IsCurrentSlot || story.Current == null || !story.CanWrite)
            {
                reason = story == null ? L10n.T("晴岚任务尚未就绪。", "The Qinglan quest is not ready yet.") : story.SaveStatus;
                return false;
            }
            if (!SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name))
            {
                reason = L10n.T("带着航向仪回基地找杰夫。", "Bring the instrument back to Jeff at base.");
                return false;
            }
            // 交付物在身上才算交得掉。丢了不是死局：回仓库区守卫会再出现，打倒它箱子里还有一具。
            if (SkyIslandNavInstrumentConfig.CountOwned() <= 0)
            {
                reason = L10n.T("航向仪不在身上。回仓库区把看守再打倒一次，就能再拿到一具。",
                    "You are not carrying the instrument. Put the guard in the Hidden Warehouse down again and you'll get another one.");
                return false;
            }
            if (!story.RequireAssetSnapshot(null, out reason))
            {
                // 错误码只进日志；玩家看得懂的只有「存档正忙，稍后再交」（发版审查 A-03）。
                Debug.LogWarning("[SkyIslandPrelude] 交付前资产快照未就绪：" + reason);
                reason = L10n.T("存档正忙，请稍后再交。", "The game is busy saving. Try handing it in again in a moment.");
                return false;
            }
            if (!story.TryDeliverQuest(SkyIslandStoryAction.UnlockRoute, DeliveryMoney, out reason)) return false;
            // 先落事实再收物品：收不走最多是玩家手里多一具卖不掉的仪器，反过来就是白扣一件交付物。
            if (!SkyIslandNavInstrumentConfig.TryConsumeOne())
                ModBehaviour.DevLog("[SkyIslandPrelude] [WARNING] 航向仪没有被收走，交付事实已落下。");
            story.Tick(true);
            routeUnlocked = true;
            holdsInstrument = false;
            ClearJeff();
            Report(L10n.T("杰夫把坐标读完，让船工在航路表上添了一条晴岚。想上去看，就去船边。",
                "Jeff finishes reading the coordinates and has the boat crew add Qinglan to the route table. If you want to see it, head down to the boat."), false);
            if (routeOpened != null) routeOpened();
            reason = null;
            return true;
        }

        /// <summary>
        /// 任务进行中才采样「航向仪在不在玩家身上」，并在第一次拿到时把剧情事实落下来。
        /// 窗口之外一次都不扫：官方 ItemUtilities 每次都会遍历仓库与背包并新建一个 List。
        /// </summary>
        private void RefreshInstrumentState()
        {
            SkyIslandStoryData data = story == null ? null : story.Current;
            if (data == null || !data.Has(SkyIslandStoryFlag.PreludeAccepted) || data.SkyIslandRouteUnlocked)
            {
                holdsInstrument = false;
                return;
            }
            if (!story.IsCurrentSlot) return;
            if (Time.unscaledTime < nextInstrumentPoll) return;
            nextInstrumentPoll = Time.unscaledTime + InstrumentPollInterval;
            holdsInstrument = SkyIslandNavInstrumentConfig.CountOwned() > 0;
            instrumentSampled = true;
            if (!holdsInstrument || data.Has(SkyIslandStoryFlag.PreludeInstrumentRecovered)) return;
            if (!story.CanWrite) return;
            string message;
            if (!story.TryApply(SkyIslandStoryAction.RecoverPreludeInstrument, out message)) return;
            story.Tick(SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name));
            if (officialQuest != null) officialQuest.NotifyProgressChanged();
            Report(L10n.T("航向仪到手了。把它带回基地交给杰夫。",
                "You have the instrument. Take it back to Jeff at base."), false);
        }

        /// <summary>
        /// 仓库区那具残骸与守卫要不要在场：接了任务、还没交付、手上也没有航向仪时才摆。
        /// 判据看的是「手上有没有」而不是剧情位：阵亡丢包之后守卫会照常回来，玩家不会被卡在半路。
        /// </summary>
        private bool ShouldRunObjective()
        {
            SkyIslandStoryData data = story == null ? null : story.Current;
            return data != null && data.Has(SkyIslandStoryFlag.PreludeAccepted) &&
                !data.SkyIslandRouteUnlocked && !holdsInstrument;
        }

        private void EnsureJeff()
        {
            if (jeff != null || jeffAttempts <= 0 || Time.unscaledTime < nextJeffAttempt) return;
            nextJeffAttempt = Time.unscaledTime + 1f;
            jeffAttempts--;
            // 按官方公开枚举识别 Jeff（不猜名字或层级）；全局扫描只在 OfficialQuestGiverLocator 一处，与鸭王征程共享同一次扫描。
            QuestGiver candidate;
            if (OfficialQuestGiverLocator.TryFind(QuestGiverID.Jeff, out candidate) && candidate != null)
            {
                jeff = candidate;
                if (officialQuest != null) officialQuest.PrepareGiver(candidate);
                return;
            }
            if (jeffAttempts == 0)
                ModBehaviour.DevLog("[SkyIslandPrelude] 当前基地子场景尚未发现官方 Jeff，后续场景 / 关卡就绪事件会重试。");
        }

        private void ClearJeff()
        {
            jeff = null;
        }

        private void EnsureObjective()
        {
            Vector3 position = GroundPoint(ObjectiveAnchor);
            if (objectiveRoot == null) CreateObjective(position);
            if (mapMarker == null && Time.unscaledTime >= nextPoiAttempt) CreateMapMarker(position);
            if (!objectiveAnnounced)
            {
                objectiveAnnounced = true;
                Report(L10n.T("圈里有东西。航向仪就摔在那儿，旁边还站着一个。",
                    "Something is inside the ring. The instrument came down there, and it is not lying alone."), false);
            }
            if (boss != null || bossDead || bossSpawning || Time.unscaledTime < nextBossAttempt) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || (player.transform.position - position).sqrMagnitude > BossActivationRange * BossActivationRange) return;
            SpawnBoss(position + BossOffset, generation);
        }

        private Vector3 GroundPoint(Vector3 point)
        {
            RaycastHit hit;
            int mask = GameplayDataSettings.Layers.groundLayerMask.value;
            if (Physics.Raycast(point + Vector3.up * 12f, Vector3.down, out hit, 30f, mask, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.05f;
            return point;
        }

        private void CreateObjective(Vector3 position)
        {
            objectiveRoot = new GameObject("BossRush_SkyIslandPrelude_Objective");
            objectiveRoot.SetActive(false);
            objectiveRoot.transform.position = position;
            SphereCollider trigger = objectiveRoot.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.up * 0.55f;
            trigger.radius = 0.7f;
            artifact = objectiveRoot.AddComponent<SkyIslandPreludeArtifactInteractable>();
            artifact.Bind(this);
            // 摔在地上、微微歪着的一具黄铜航向仪（2026-09-23 审美审查 UE-12）：暗铜底座 + 亮黄铜外圈 + 旧羊皮纸表盘 +
            // 红白两截指针 + 顶上的铜帽。旧版是一块青灰圆饼上交叉两根黄方条，在零号区的写实场景里一眼是临时占位。
            // 仍是程序化的小件（没有新模型之前），但有金属度与光泽，读得出「铜的仪器」。碰撞体一律摘掉，触发器不动。
            Transform body = new GameObject("Instrument").transform;
            body.SetParent(objectiveRoot.transform, false);
            body.localRotation = Quaternion.Euler(8f, 23f, -5f);
            CreateInstrumentPiece(body, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.62f, 0.03f, 0.62f), InstrumentBronze, 0.6f, 0.35f);
            CreateInstrumentPiece(body, PrimitiveType.Cylinder, new Vector3(0f, 0.26f, 0f), new Vector3(0.56f, 0.035f, 0.56f), InstrumentBrass, 0.85f, 0.55f);
            CreateInstrumentPiece(body, PrimitiveType.Cylinder, new Vector3(0f, 0.268f, 0f), new Vector3(0.46f, 0.036f, 0.46f), InstrumentDial, 0f, 0.2f);
            Transform needle = new GameObject("Needle").transform;
            needle.SetParent(body, false);
            needle.localPosition = new Vector3(0f, 0.305f, 0f);
            needle.localRotation = Quaternion.Euler(0f, 38f, 0f);
            CreateInstrumentPiece(needle, PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), new Vector3(0.045f, 0.016f, 0.2f), InstrumentNorth, 0.2f, 0.4f);
            CreateInstrumentPiece(needle, PrimitiveType.Cube, new Vector3(0f, 0f, -0.1f), new Vector3(0.045f, 0.016f, 0.2f), InstrumentSouth, 0.2f, 0.4f);
            CreateInstrumentPiece(body, PrimitiveType.Sphere, new Vector3(0f, 0.315f, 0f), new Vector3(0.06f, 0.035f, 0.06f), InstrumentBrass, 0.85f, 0.6f);
            Light signal = objectiveRoot.AddComponent<Light>();
            signal.type = LightType.Point;
            signal.range = 5f;
            signal.intensity = 1.2f;
            // 暖白的光（UE-12）：旧色是 token 之外的一套青色；铜在暖光下才亮得出来。
            signal.color = new Color(1.0f, 0.86f, 0.62f);
            objectiveRoot.SetActive(true);
        }

        private static readonly Color InstrumentBronze = new Color(0.36f, 0.26f, 0.16f);
        private static readonly Color InstrumentBrass = new Color(0.78f, 0.60f, 0.32f);
        private static readonly Color InstrumentDial = new Color(0.80f, 0.74f, 0.58f);
        private static readonly Color InstrumentNorth = new Color(0.62f, 0.18f, 0.14f);
        private static readonly Color InstrumentSouth = new Color(0.86f, 0.84f, 0.78f);

        private static void CreateInstrumentPiece(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale,
            Color color, float metallic, float smoothness)
        {
            GameObject piece = GameObject.CreatePrimitive(type);
            piece.name = "InstrumentPiece";
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = localPosition;
            piece.transform.localScale = localScale;
            Collider collider = piece.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; UnityEngine.Object.Destroy(collider); }
            Renderer renderer = piece.GetComponent<Renderer>();
            if (renderer != null)
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_Color", color);
                properties.SetColor("_BaseColor", color);
                // 默认材质是 URP Lit：金属度与光泽走属性块，共享材质不动。
                properties.SetFloat("_Metallic", metallic);
                properties.SetFloat("_Smoothness", smoothness);
                renderer.SetPropertyBlock(properties);
            }
        }

        private void CreateMapMarker(Vector3 position)
        {
            nextPoiAttempt = Time.unscaledTime + 5f;
            try
            {
                // 官方要的是场景表里的场景 ID，不是 Unity 场景名（见 Utilities/MapPointSceneResolver.cs）。
                // 零号区两者恰好同名（仓库区不同名），所以这里换成共享解析属于加固，不是本轮「地图上没标出来」的成因。
                string sceneId = MapPointSceneResolver.Resolve(ObjectiveScene);
                mapMarker = SimplePointOfInterest.Create(position, sceneId, ObjectiveNameKey, null, false);
                if (mapMarker != null)
                {
                    // 与岛上「当前目标」同一个颜色（UE-12）：旧值是 token 之外的一套青色。
                    mapMarker.Color = BossRushHudColors.WarningText;
                    mapMarker.ScaleFactor = 1.35f;
                    // 画成一个圈：坠落点 + 守卫要占一小片地方，只画一个点在整张图上很容易被漏看
                    // （owner 2026-09-20 反馈「地图上好像没标出来」）。撤离点那种 3 米触发区不适用，仍然只画点。
                    mapMarker.IsArea = true;
                    mapMarker.AreaRadius = ObjectiveMarkerRadius;
                    ModBehaviour.DevLog("[SkyIslandPrelude] 航向仪地图标记已创建 sceneId=" + sceneId +
                        " activeScene=" + SceneManager.GetActiveScene().name + " pos=" + position);
                }
            }
            catch (Exception e)
            {
                if (!poiWarned)
                {
                    poiWarned = true;
                    ModBehaviour.DevLog("[SkyIslandPrelude] [WARNING] 航向仪地图标记创建失败，将重试: " + e.Message);
                }
            }
        }

        // 克隆守卫参照的那位官方 Boss（K3 档案的 EnemyPreset_Boss_BALeader，持枪）。旧口径取名字排最前的拾荒者阵营 preset，
        // 挑到的是近战的校霸小弟，守卫手里的枪一枪不开（SkyIslandEnemySources）。
        private CharacterRandomPreset FindPreset()
        {
            return SkyIslandEnemySources.ForBaseline(SkyIslandCombatBalance.For("K3_Relay", 0, SkyIslandEnemyTier.Chief), "K3_Relay#0");
        }

        private async void SpawnBoss(Vector3 position, int expectedGeneration)
        {
            bossSpawning = true;
            CharacterRandomPreset clone = null;
            CharacterMainControl created = null;
            bool retained = false, presetOwnedByCharacter = false;
            try
            {
                CharacterRandomPreset source = FindPreset();
                if (source == null) throw new InvalidOperationException("没有可用的官方拾荒者角色资源");
                clone = UnityEngine.Object.Instantiate(source);
                clone.name = "BossRush_SkyIslandPrelude_Galebreaker";
                clone.dropBoxOnDead = true;
                clone.setActiveByPlayerDistance = false;
                // 序章与岛内的守共用基准；Forge 只装身份、装备与招式，数值必须在官方创建前准备。
                SkyIslandCombatPreset.Apply(clone, source, "K3_Relay", 0, SkyIslandEnemyTier.Chief, owner.GetBossHealthMultiplier());
                // 序章这一位必掉品质 5–6 的枪，比岛上同名的那位更耐打，免得刚开档就能速推（owner 2026-10-01）；2026-12-18 挪到仓库区，数值不动。
                clone.health *= SkyIslandCombatBalance.PreludeWardenHealthFactor;
                position = GroundPoint(position);
                created = await clone.CreateCharacterAsync(position, Vector3.left, -1, null, false);
                if (created == null) throw new InvalidOperationException("官方角色创建失败");
                if (!IsObjectiveGeneration(expectedGeneration)) return;
                created.transform.SetParent(objectiveRoot.transform, true);
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);
                created.SetTeam(Teams.wolf);
                var life = created.gameObject.AddComponent<SkyIslandPreludeBossOwner>();
                life.Bind(created, clone, OnBossDead);
                presetOwnedByCharacter = true;
                var context = new SkyIslandBossContext
                {
                    Root = objectiveRoot.transform,
                    GroundMask = GameplayDataSettings.Layers.groundLayerMask.value,
                    // 官方仓库区的地不在 objectiveRoot 底下：不放开就一步都冲不出去，只会站桩开枪。
                    AnyGround = true,
                    Valid = () => IsObjectiveGeneration(expectedGeneration),
                    Report = Report,
                    CallGroup = null
                };
                if (!SkyIslandBossForge.TryApply(created, "K3_Relay", 0, context))
                    throw new InvalidOperationException("断风游猎档案装配失败");
                SkyIslandEnemyArmory.Arm(created, SkyIslandEnemyTier.Chief);
                boss = created;
                retained = true;
                Report(L10n.T("风声不对了。看着航向仪的那个，断风游猎 · 守，醒了。",
                    "The wind turns wrong. The one watching the instrument, the Galebreaker Warden, is awake."), false);
            }
            catch (Exception e)
            {
                nextBossAttempt = Time.unscaledTime + 10f;
                Debug.LogWarning("[SkyIslandPrelude] 前置头目生成失败，将重试: " + e);
            }
            finally
            {
                bossSpawning = false;
                if (!retained && created != null) { created.gameObject.SetActive(false); UnityEngine.Object.Destroy(created.gameObject); }
                if (!presetOwnedByCharacter && clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f);
            }
        }

        private bool IsObjectiveGeneration(int expected)
        {
            return !disposed && expected == generation && objectiveRoot != null && ShouldRunObjective() &&
                SceneManager.GetActiveScene().name == ObjectiveScene;
        }

        private void OnBossDead(bool instrumentInBox)
        {
            bossDead = true;
            boss = null;
            nextInstrumentPoll = 0f;
            Report(instrumentInBox
                ? L10n.T("断风游猎倒下了。航向仪在它的箱子里。", "The Galebreaker is down. The instrument is in its box.")
                // 能拆的是圈中间那台摔坏的航向仪，不是守卫倒下的地方（它会追人，倒地点不固定）。
                : L10n.T("断风游猎倒下了，但航向仪没掉进箱子。回圈中间那台摔坏的航向仪，从上面拆一具。",
                    "The Galebreaker is down, but the instrument didn't land in its box. Go back to the downed instrument in the middle of the ring and salvage one from it."), false);
        }

        /// <summary>
        /// 残骸兜底：航向仪本来在守卫的尸体箱里（<see cref="SkyIslandPreludeBossOwner"/> 在建箱前塞进去）。
        /// 箱子被炸掉、背包塞满、或者仪器被卖掉时，才在这里再拆一具，条件是手上一具都没有——
        /// 仪器卖价为 0，所以这条兜底不构成刷钱口。
        /// </summary>
        internal bool CanRecoverInstrument
        {
            get { return bossDead && story != null && story.IsCurrentSlot && ShouldRunObjective(); }
        }

        internal void RecoverInstrument()
        {
            if (!CanRecoverInstrument) return;
            if (!SkyIslandNavInstrumentConfig.TryGiveToPlayer())
            {
                Report(L10n.T("这台航向仪拆不下来，过一会儿再试。",
                    "The instrument won't come loose. Try again in a moment."), true);
                return;
            }
            // 背包满时官方把它寄进自提柜（出击图里没有仓库实例，进待领取缓冲）：背包和仓库都数不到它，
            // 任务停在第一步、也不报「到手了」。说清去哪儿取，免得玩家以为没拆到（2026-10-17 剧情指引全面核查）。
            // 写成 == 0：交付门那句 `<= 0` 被 SkyIslandPreludeGuard 按唯一子串反向探针钉着，这里不能再出现一份。
            if (SkyIslandNavInstrumentConfig.CountOwned() == 0)
                Report(L10n.T("背包满了，航向仪进了自提柜。回基地到马蜂自提点取出来，带在身上再交给杰夫。",
                    "Your pack is full, so the instrument went to the locker. Back at base, take it out of the Wasp Pickup Locker and hand it to Jeff."), false);
            // 剧情事实由下一次采样落下（RefreshInstrumentState），发物品与写存档因此永远只有一个 owner。
            nextInstrumentPoll = 0f;
        }

        internal bool TryPrepareDeparture(out string reason)
        {
            if (!RouteUnlocked)
            {
                CanUseRoute(out reason);
                return false;
            }
            reason = null;
            if (story == null) return true;
            if (!story.TryClose())
            {
                reason = story.SaveStatus;
                return false;
            }
            story = null;
            SkyIslandOfficialQuestStory.SetBaseSource(null);
            return true;
        }

        private void ClearObjective()
        {
            if (mapMarker == null && objectiveRoot == null && boss == null && !bossDead && !bossSpawning && !objectiveAnnounced) return;
            generation++;
            if (mapMarker != null) UnityEngine.Object.Destroy(mapMarker.gameObject);
            if (objectiveRoot != null) UnityEngine.Object.Destroy(objectiveRoot);
            mapMarker = null;
            objectiveRoot = null;
            artifact = null;
            boss = null;
            bossDead = false;
            bossSpawning = false;
            objectiveAnnounced = false;
            poiWarned = false;
        }

        private void CloseStory()
        {
            storyReady = false;
            routeUnlocked = false;
            holdsInstrument = false;
            instrumentSampled = false;
            openedSlot = -1;
            SkyIslandStorySaveRecovery.CloseOrRetain(story);
            story = null;
            SkyIslandOfficialQuestStory.SetBaseSource(null);
        }

        private void Report(string message, bool error)
        {
            if (owner != null && !string.IsNullOrEmpty(message)) owner.ShowMessage(message);
            if (error && !string.IsNullOrEmpty(message)) Debug.LogWarning("[SkyIslandPrelude] " + message);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            generation++;
            ClearJeff();
            ClearObjective();
            if (officialQuest != null) officialQuest.Unregister(SkyIslandOfficialQuestTable.PreludeQuestId);
            CloseStory();
            if (ReferenceEquals(active, this)) active = null;
        }
    }

    public sealed class SkyIslandPreludeArtifactInteractable : BossRushBuildingInteractableBase
    {
        private SkyIslandPreludeFlow flow;
        internal void Bind(SkyIslandPreludeFlow value) { flow = value; }
        protected override string InteractNameKey
        {
            get { return SkyIslandPreludeFlow.InstrumentNameKey; }
        }
        protected override string LogPrefix { get { return "[SkyIslandPrelude] "; } }
        protected override string InteractionGroupLabel { get { return "[SkyIslandPrelude]"; } }
        protected override float InteractMarkerHeight { get { return 1.25f; } }
        protected override bool IsBuildingInteractable() { return flow != null && flow.CanRecoverInstrument; }
        protected override void OnInteractCompleted() { if (flow != null) flow.RecoverInstrument(); }
    }

    /// <summary>
    /// 前置头目的生命周期 owner：死亡回调、克隆 preset 的回收，以及交付物的掉落。
    ///
    /// 【掉落挂在 BeforeCharacterSpawnLootOnDead】官方 <c>CharacterMainControl.OnDead</c> 对非主角先发这个实例事件，
    /// 紧接着按 <c>dropBoxOnDead</c> 调 <c>InteractableLootbox.CreateFromItem</c> 收走「全部槽位 + 全部背包」。
    /// 在这一拍把航向仪塞进头目库存，它就和头目自己的掉落一起躺在同一个尸体箱里，不另建箱子、不搬运物品
    /// （与 <see cref="SkyIslandBossLoot"/> 同一条纪律）。<see cref="dropped"/> 挡住重入。
    /// </summary>
    internal sealed class SkyIslandPreludeBossOwner : MonoBehaviour
    {
        private Health health;
        private CharacterMainControl boss;
        private CharacterRandomPreset preset;
        private Action<bool> died;
        private bool subscribed, lootSubscribed, dropped, instrumentDelivered;

        internal void Bind(CharacterMainControl character, CharacterRandomPreset ownedPreset, Action<bool> onDead)
        {
            health = character == null ? null : character.Health;
            boss = character;
            preset = ownedPreset;
            died = onDead;
            if (health == null) throw new InvalidOperationException("前置头目缺少生命组件");
            health.OnDeadEvent.AddListener(OnDead);
            subscribed = true;
            boss.BeforeCharacterSpawnLootOnDead += OnBeforeLoot;
            lootSubscribed = true;
        }

        private void OnBeforeLoot(DamageInfo damage)
        {
            if (dropped) return;
            dropped = true;
            try { instrumentDelivered = SkyIslandNavInstrumentConfig.TryDropInto(boss); }
            catch (Exception e)
            {
                // 掉落失败不阻断死亡结算：残骸那边还能再拆一具。
                Debug.LogWarning("[SkyIslandPrelude] 航向仪掉落结算失败: " + e.Message);
            }
        }

        private void OnDead(DamageInfo damage)
        {
            Action<bool> callback = died;
            died = null;
            if (callback != null) callback(dropped && instrumentDelivered);
        }

        private void OnDestroy()
        {
            if (subscribed && health != null) health.OnDeadEvent.RemoveListener(OnDead);
            subscribed = false;
            if (lootSubscribed && boss != null) boss.BeforeCharacterSpawnLootOnDead -= OnBeforeLoot;
            lootSubscribed = false;
            if (preset != null) Destroy(preset, 0.1f);
            preset = null;
            died = null;
            health = null;
            boss = null;
        }
    }
}
