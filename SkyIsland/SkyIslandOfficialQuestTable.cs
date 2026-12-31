using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>
    /// 官方任务桥每次同步时采一次的运行时上下文。纯值：隔离回归直接构造，判据函数不碰 Unity。
    /// </summary>
    internal struct SkyIslandOfficialQuestContext
    {
        /// <summary>当前权威剧情事实；null = 故事未就绪。</summary>
        internal SkyIslandStoryData Data;
        internal bool StoryReady;
        internal bool CanWrite;
        /// <summary>岛上会话在跑（事实来自会话的故事门面）。</summary>
        internal bool OnIsland;
        /// <summary>只有序章用：人在基地、场景包已部署、没有别的模式在跑。</summary>
        internal bool InBaseHub;
        internal bool BundleDeployed;
        internal bool NoConflictingMode;
        internal int Slot;
    }

    /// <summary>官方 Task 的一条目标：判据与文案都只读剧情事实。</summary>
    internal sealed class SkyIslandOfficialQuestTaskDefinition
    {
        /// <summary>Quest 内唯一。</summary>
        internal int TaskId;
        internal Func<SkyIslandStoryData, bool> Done;
        /// <summary>官方任务日志里的目标行；未完成时与自绘面板的「还差什么」同一句。</summary>
        internal Func<SkyIslandStoryData, string> Description;
        /// <summary>可空：ExtraDescriptsions 的一行提示。</summary>
        internal Func<SkyIslandStoryData, string> ExtraHint;
    }

    internal delegate bool SkyIslandOfficialQuestCommit(out string message);

    /// <summary>交付奖励物品（纯值）。桥转成共享核心的 OfficialQuestItemStack，由核心在交付事务里生成并发进背包。</summary>
    internal struct SkyIslandQuestReward
    {
        internal int TypeId;
        internal int Count;
        internal SkyIslandQuestReward(int typeId, int count) { TypeId = typeId; Count = count; }
    }

    /// <summary>
    /// 一条投影到官方 <c>Duckov.Quests</c> 的任务定义。Mod 分槽故事是权威：接取 / 交付各写一位旗标，
    /// 官方 active / history 只是从这两位重建出来的投影（读档时官方快照里没有我们的 ID）。
    /// </summary>
    internal sealed class SkyIslandOfficialQuestDefinition
    {
        internal int QuestId;
        /// <summary>官方 <c>QuestGiverID</c> 的整数值：Jeff = 1；岛上给予者用 5900–5949 保留区间。</summary>
        internal int GiverId;
        internal string ObjectName;
        internal string NameKey;
        internal string DescriptionKey;
        internal Func<string> Name;
        internal Func<string> Description;
        /// <summary>HUD 的接取 / 交付引导与任务表共用地点；进行中的探索目标仍由剧情规则描述。</summary>
        internal Func<string> Contact;
        /// <summary>
        /// 可选：官方任务详情页「所需物品」栏显示的交付物（0 = 不显示）。纯展示——
        /// 官方只把它画出来，收物品仍由本条任务自己的 Deliver 负责。
        /// </summary>
        internal int RequiredItemId;
        internal int RequiredItemCount;
        /// <summary>
        /// 可选：交付时发的金钱（0 = 无）。官方完成面板按 Reward_Money 照常显示，
        /// 但真正发放由桥在「未交付 → 已交付」那一拍做一次，读档重建投影不会再发第二次。
        /// </summary>
        internal int RewardMoney;
        /// <summary>
        /// 可空：交付时另发的物品（2026-09-27 owner：岛上三条也给物品，直接进背包）。
        /// 由共享核心在交付事务里先生成、交付成功才发：背包优先，放不下走官方仓库（出击中进待领取缓冲，回基地可领）。
        /// 与奖金同一拍、同一次，读档重建投影不会补发；老档已交付的不回填。
        /// </summary>
        internal SkyIslandQuestReward[] RewardItems;
        internal SkyIslandStoryFlag AcceptedFlag;
        internal SkyIslandStoryFlag DeliveredFlag;
        internal SkyIslandStoryAction AcceptAction;
        internal SkyIslandStoryAction DeliverAction;
        internal SkyIslandOfficialQuestTaskDefinition[] Tasks;
        /// <summary>纯门：表里写，隔离回归穷举。</summary>
        internal Func<SkyIslandOfficialQuestContext, bool> Gate;
        /// <summary>可空：null 时桥走默认实现（<see cref="SkyIslandStoryService.TryApply"/> 对应动作）。</summary>
        internal SkyIslandOfficialQuestCommit Accept;
        internal SkyIslandOfficialQuestCommit Deliver;
    }

    /// <summary>
    /// 天空岛接进官方任务系统的唯一任务表（COMPAT / SCHEMA+）。
    ///
    /// - 序章 590001 由 <c>SkyIslandPreludeFlow</c> 登记（给予者官方 Jeff，交付要求回基地）。
    /// - 岛上三条 590011–590013 在这里定义，给予者是岛上居民（自定义 <c>QuestGiverID</c> 整数：官方 UI 不显示给予者名，
    ///   <c>Quest.Compare</c> 只做整数减法，<c>Quest.SaveData.questGiverID</c> 随整条记录从官方快照剥离，所以安全）。
    /// - 三条任务都只能在岛上接、在岛上交，官方日志里的目标行与自绘面板的「还差什么」取同一份 <see cref="SkyIslandStoryRules"/> 文案。
    /// - 整体回退开关：<see cref="Island"/> 返回空表即回到只有序章。
    ///
    /// 无 Unity / Duckov 依赖：<c>tests/fixtures/SkyIslandStory</c> 直接链接执行。
    /// </summary>
    internal static class SkyIslandOfficialQuestTable
    {
        internal const int PreludeQuestId = 590001;
        internal const int BeaconQuestId = 590011;
        internal const int BellCourtQuestId = 590012;
        internal const int HomecomingQuestId = 590013;

        /// <summary>(int)QuestGiverID.Jeff。</summary>
        internal const int JeffGiverId = 1;
        /// <summary>自定义给予者区间 5900–5949 归 BossRush；5904 晴禾 / 5905 折翎 / 5906 眠苔归 NPC 委托（NpcQuestCatalog），苇白 / 浮舟 / 钟守的后续委托也挂在下面三个号上。</summary>
        internal const int WeibaiGiverId = 5901;
        internal const int FuzhouGiverId = 5902;
        internal const int BellKeeperGiverId = 5903;

        /// <summary>
        /// 岛上三条主线的交付奖金，按链条递进（序章是 5000，见 <c>SkyIslandPreludeFlow.DeliveryMoney</c>）。
        /// 口径参照岛上既有价码（渡口整备下限 60、满血苔药 480）与商店大件（新武器 20000、套装 30000）：
        /// 一条主线任务给得比一趟整备多得多，又不至于一条任务顶掉半件大装备。
        /// 发放与序章同一条：桥只在「未交付 → 已交付」那一拍发一次，老档回填不补发。
        /// </summary>
        internal const int BeaconQuestMoney = 3000;
        internal const int BellCourtQuestMoney = 5000;
        internal const int HomecomingQuestMoney = 8000;

        internal const string BeaconQuestNameKey = "BossRush_SkyIslandQuest_Beacons_Name";
        internal const string BeaconQuestDescriptionKey = "BossRush_SkyIslandQuest_Beacons_Description";
        internal const string BellCourtQuestNameKey = "BossRush_SkyIslandQuest_BellCourt_Name";
        internal const string BellCourtQuestDescriptionKey = "BossRush_SkyIslandQuest_BellCourt_Description";
        internal const string HomecomingQuestNameKey = "BossRush_SkyIslandQuest_Homecoming_Name";
        internal const string HomecomingQuestDescriptionKey = "BossRush_SkyIslandQuest_Homecoming_Description";

        private static readonly SkyIslandOfficialQuestDefinition[] island = BuildIsland();

        /// <summary>岛上三条任务，按链条顺序。</summary>
        internal static IList<SkyIslandOfficialQuestDefinition> Island { get { return island; } }

        /// <summary>居民 id → 给予者整数；不发任务的居民返回 0。</summary>
        internal static int GiverIdOfResident(string residentId)
        {
            switch (residentId)
            {
                case "sky_weibai": return WeibaiGiverId;
                case "sky_fuzhou": return FuzhouGiverId;
                case "sky_bellkeeper": return BellKeeperGiverId;
                default: return 0;
            }
        }

        /// <summary>给予者整数 → 居民缺席那一趟兜底的装置标记（委托板 / 渡口工台 / 钟庭装置）。</summary>
        internal static string FallbackMarkerOfGiver(int giverId)
        {
            switch (giverId)
            {
                case WeibaiGiverId: return "Search_B";
                case FuzhouGiverId: return "Search_A";
                case BellKeeperGiverId: return "Search_H";
                default: return null;
            }
        }

        /// <summary>给予者整数 → 兜底装置对应的居民 id（判「居民在不在岛上」用）。</summary>
        internal static string ResidentOfGiver(int giverId)
        {
            switch (giverId)
            {
                case WeibaiGiverId: return "sky_weibai";
                case FuzhouGiverId: return "sky_fuzhou";
                case BellKeeperGiverId: return "sky_bellkeeper";
                default: return null;
            }
        }

        internal static bool TryGet(int questId, out SkyIslandOfficialQuestDefinition definition)
        {
            for (int i = 0; i < island.Length; i++)
                if (island[i].QuestId == questId) { definition = island[i]; return true; }
            definition = null;
            return false;
        }

        /// <summary>此刻能不能出现在给予者的「可接取」页。与 <see cref="SkyIslandStoryRules.CanApply"/>(AcceptAction) 同源。</summary>
        internal static bool CanOffer(SkyIslandOfficialQuestDefinition definition, SkyIslandOfficialQuestContext context)
        {
            if (definition == null || !context.StoryReady || !context.CanWrite || context.Data == null) return false;
            if (context.Data.Has(definition.AcceptedFlag) || context.Data.Has(definition.DeliveredFlag)) return false;
            string blocker;
            if (!SkyIslandStoryRules.CanApply(context.Data, definition.AcceptAction, out blocker)) return false;
            // 运行时才知道的门（序章的场景 / 包 / 模式）也写在 Gate 里，由 SkyIslandOfficialQuestContext 带进来。
            return definition.Gate == null || definition.Gate(context);
        }

        internal static bool TasksDone(SkyIslandOfficialQuestDefinition definition, SkyIslandStoryData data)
        {
            if (definition == null || data == null) return false;
            for (int i = 0; i < definition.Tasks.Length; i++)
                if (!definition.Tasks[i].Done(data)) return false;
            return true;
        }

        /// <summary>官方「完成任务」按钮此刻能不能真的交付：已接取、目标全完成、事实可写。</summary>
        internal static bool CanDeliver(SkyIslandOfficialQuestDefinition definition, SkyIslandOfficialQuestContext context)
        {
            if (definition == null || !context.StoryReady || !context.CanWrite || context.Data == null) return false;
            if (context.Data.Has(definition.DeliveredFlag) || !context.Data.Has(definition.AcceptedFlag)) return false;
            if (definition.Gate != null && !definition.Gate(context)) return false;
            return TasksDone(definition, context.Data);
        }

        /// <summary>
        /// 官方「完成任务」被 <see cref="CanDeliver"/> 拦下时给玩家的原因（共享核心读 binding 的 DeliverBlocked）。
        /// 以前不给，核心退回泛称「做完了，回去找交代你这件事的人」，玩家明明就站在杰夫 / 委托板跟前（2026-10-17 剧情指引全面核查）。
        /// 门与判据同 <see cref="CanDeliver"/>；拦不下时返回 null。
        /// </summary>
        internal static string DeliverBlocked(SkyIslandOfficialQuestDefinition definition, SkyIslandOfficialQuestContext context)
        {
            if (definition == null) return null;
            if (!context.StoryReady || !context.CanWrite || context.Data == null)
                return L10n.T("群岛记录还没准备好，过一会儿再交。", "The archipelago record isn't ready yet. Try handing it in again in a moment.");
            if (definition.QuestId == PreludeQuestId && definition.Gate != null && !definition.Gate(context))
                return !context.InBaseHub ? L10n.T("带着航向仪回基地找杰夫。", "Bring the instrument back to Jeff at base.")
                    : !context.NoConflictingMode ? L10n.T("先把正在进行的模式结束了，再来交。", "Finish the mode that's running first, then hand it in.")
                    : L10n.T("天空岛的场景资源没装好，暂时交不了。", "The Sky Islands scene files are missing, so this can't be handed in right now.");
            if (definition.QuestId != PreludeQuestId && !context.OnIsland)
                return L10n.T("这条任务要在晴岚群岛上交。", "This quest is handed in on the Qinglan isles.");
            for (int i = 0; i < definition.Tasks.Length; i++)
                if (!definition.Tasks[i].Done(context.Data)) return definition.Tasks[i].Description(context.Data);
            return null;
        }

        /// <summary>
        /// 只补任务接取和复命这两个旧 HUD 漏掉的步骤，不把支线、和解或战斗改成强制任务。
        /// 第一句直接说「去找谁、干什么」；第二句说在哪儿点：任务挂在官方任务给予者上，和「聊聊航路」同一个交互组，
        /// 要切到「航路任务」那一项（<see cref="QuestSwitchHint"/>）。
        /// 以前只写「航路任务：接取「…」」，玩家不知道这是要去找人、还要在交互里切一项（2026-09-29 引导复核）。
        /// </summary>
        internal static string NextContactObjective(SkyIslandStoryData data)
        {
            SkyIslandOfficialQuestDefinition quest = NextContactQuest(data);
            if (quest == null) return null;
            bool accepted = data.Has(quest.AcceptedFlag);
            // 「交付 / complete」两个词被执行回归钉着（HUD directs completed objectives back to their giver）。
            return L10n.T("去找", "Find ") + quest.Contact() + L10n.T("，", " and ") +
                (accepted ? L10n.T("交付「", "complete ") : L10n.T("接下「", "take ")) + quest.Name() + L10n.T("」", "") +
                " · " + QuestSwitchHint();
        }

        /// <summary>
        /// 岛上三条接下、交掉时居民当面回的话，关掉任务页后由本人说。意思与 <see cref="SkyIslandStoryRules"/> 同一动作的提示一致，
        /// 换成他自己的口气；那句提示留给任务由装置代收的时候。钟守不开口，写在铜牌上。
        /// </summary>
        internal static string Reply(SkyIslandStoryAction action, SkyIslandStoryData data)
        {
            switch (action)
            {
                case SkyIslandStoryAction.AcceptBeaconQuest:
                    return L10n.T("西边悬根林的风标，东边残星工坊的星灯，两盏都修好了回来跟我说。地图上我给你圈出来了。",
                        "The wind beacon west in Hanging Root Wood, the star lamp east at Fallen Star Workshop. Fix them both and come tell me. I've circled them on your map.");
                case SkyIslandStoryAction.DeliverBeaconQuest:
                    return L10n.T("两盏都亮了，船又看得见岛了。你去码头找浮舟，钟庭那边还有件事。",
                        "Both are lit. Ships can see the isles again. Go find Fuzhou at the dock. There's still the matter of the Bell Court.");
                case SkyIslandStoryAction.AcceptBellCourtQuest:
                    return L10n.T("灯亮了，钟守还是不让敲钟。过鸣风栈道去钟庭，跟他谈，谈不拢就把他那台守钟装置打停。办完回码头说一声。",
                        "The lamps are lit, but the Bell Keeper still won't let anyone ring the bell. Cross Windsong Boardwalk to the Bell Court and talk to him. If that fails, stop his bell engine. Tell me at the dock when it's done.");
                case SkyIslandStoryAction.DeliverBellCourtQuest:
                    return data != null && data.Has(SkyIslandStoryFlag.Ending)
                        ? L10n.T("钟声我听见了。这下回家的船能靠岸了。", "I heard the bell. Ships coming home can dock now.")
                        : L10n.T("行，那就等你把钟敲响。", "All right. Now go ring that bell.");
                case SkyIslandStoryAction.AcceptHomecomingQuest:
                    return L10n.T("（他把铜牌转过来给你看。）去敲钟吧。钟庭西南角的「钟守留言」那儿就能敲，地图上圈着，找我也行。敲完回来跟我说一声。",
                        "(He turns his brass plate toward you.) Go ring it. You can do it at 'the Bell Keeper's message' in the southwest corner of the Bell Court, circled on your map, or with me. Come tell me when it's done.");
                case SkyIslandStoryAction.DeliverHomecomingQuest:
                    return data != null && data.Has(SkyIslandStoryFlag.BellCourtQuestDelivered)
                        ? L10n.T("（他在铜牌上添了一行。）听见了。他们都听见了。", "(He adds a line to his brass plate.) They heard it. All of them.")
                        : L10n.T("（他在铜牌上添了一行。）听见了。他们都听见了。码头浮舟那件事，记得去交。",
                            "(He adds a line to his brass plate.) They heard it. All of them. Don't forget to report back to Fuzhou at the dock.");
                default: return null;
            }
        }

        /// <summary>接 / 交任务要切到哪一项：目标卡、居民台词与面板正文共用这一句。</summary>
        internal static string QuestSwitchHint()
        {
            // 官方默认滚轮切交互项，但玩家可以在设置里把滚轮改成换武器（ScrollWheelBehaviour），所以只说「切」不点名按键。
            return L10n.T("走到跟前，把交互切到「航路任务」那一项", "walk up and switch the interaction to 'Route quests'");
        }

        /// <summary>HUD、地图与罗盘共用下一次接取/复命；探索阶段返回 null。</summary>
        internal static SkyIslandOfficialQuestDefinition NextContactQuest(SkyIslandStoryData data)
        {
            if (data == null || !data.SkyIslandRouteUnlocked) return null;
            for (int i = 0; i < island.Length; i++)
            {
                SkyIslandOfficialQuestDefinition quest = island[i];
                if (data.Has(quest.DeliveredFlag)) continue;
                bool accepted = data.Has(quest.AcceptedFlag);
                if (accepted && !TasksDone(quest, data)) return null;
                // 钟庭事件完成后先处理就在面前的归航钟，之后再提示回码头复命。
                if (quest.QuestId == BellCourtQuestId && accepted && !data.Has(SkyIslandStoryFlag.HomecomingQuestDelivered)) continue;
                return quest;
            }
            return null;
        }

        internal static void InjectLocalizations()
        {
            // 与任务标题一起由全局语言切换注入；不能只在居民生成时缓存一次中文。
            LocalizationHelper.InjectLocalization("BossRush_SkyIsland_QuestGiver", L10n.T("航路任务", "Route quests"));
            for (int i = 0; i < island.Length; i++)
            {
                LocalizationHelper.InjectLocalization(island[i].NameKey, island[i].Name());
                LocalizationHelper.InjectLocalization(island[i].DescriptionKey, island[i].Description());
            }
        }

        private static bool OnIslandWithRoute(SkyIslandOfficialQuestContext context)
        {
            return context.OnIsland && context.Data != null && context.Data.SkyIslandRouteUnlocked;
        }

        /// <summary>未完成时的目标行取自绘面板同一份「还差什么」；前置都满足、只差去做时用 <paramref name="fallback"/>。</summary>
        private static string Blocker(SkyIslandStoryData data, SkyIslandStoryAction action, string fallback)
        {
            string blocker;
            SkyIslandStoryRules.CanApply(data, action, out blocker);
            return string.IsNullOrEmpty(blocker) ? fallback : blocker;
        }

        private static SkyIslandOfficialQuestDefinition[] BuildIsland()
        {
            var beacons = new SkyIslandOfficialQuestDefinition
            {
                QuestId = BeaconQuestId, GiverId = WeibaiGiverId,
                ObjectName = "BossRush_SkyIsland_Quest_590011",
                NameKey = BeaconQuestNameKey, DescriptionKey = BeaconQuestDescriptionKey,
                Name = () => L10n.T("点亮两端航标", "Light Both Beacons"),
                Contact = () => L10n.T("风铃集的苇白（不在就找委托板）", "Weibai at Windchime Market (or the board if she's away)"),
                // 每盏灯要清两伙人（WindBeaconGuards / StarLampGuards），其中一伙离灯五十米：不写「灯旁边一伙」（2026-10-17 剧情指引全面核查）。
                Description = () => L10n.T("苇白：两头的灯都灭了，船看不见岛。西边悬根林有个风标，东边残星工坊有盏星灯，每盏灯附近都占着两伙人。把人清了、灯修好，回来跟我说。我不在就找风铃集的委托板。",
                    "Weibai: Both lights are out, so ships can't see the isles. There's a wind beacon west in Hanging Root Wood and a star lamp east at Fallen Star Workshop, and two gangs hold the ground near each one. Clear them out, fix the lights, and come tell me. If I'm away, use the Windchime Market board."),
                AcceptedFlag = SkyIslandStoryFlag.BeaconQuestAccepted, DeliveredFlag = SkyIslandStoryFlag.BeaconQuestDelivered,
                AcceptAction = SkyIslandStoryAction.AcceptBeaconQuest, DeliverAction = SkyIslandStoryAction.DeliverBeaconQuest,
                RewardMoney = BeaconQuestMoney,
                // 苇白修灯的人：送灯与驱风香，正好用在接下来走鸣风栈道去钟庭的那一段。
                RewardItems = new[]
                {
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandWindLantern, 2),
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandWindwardIncense, 2),
                },
                Gate = OnIslandWithRoute,
                Tasks = new[]
                {
                    new SkyIslandOfficialQuestTaskDefinition
                    {
                        TaskId = 1, Done = data => data.Has(SkyIslandStoryFlag.WindBeacon),
                        Description = data => data.Has(SkyIslandStoryFlag.WindBeacon)
                            ? L10n.T("悬根林的风标修好了。", "The Hanging Root Wood wind beacon is fixed.")
                            : Blocker(data, SkyIslandStoryAction.RepairWindBeacon,
                                L10n.T("守卫清完了。走到悬根林的风标跟前按交互，选「校准西侧风标」。", "The guards are down. Walk up to the Hanging Root Wood wind beacon, interact, and pick 'Calibrate the west wind beacon'.")),
                    },
                    new SkyIslandOfficialQuestTaskDefinition
                    {
                        TaskId = 2, Done = data => data.Has(SkyIslandStoryFlag.StarLamp),
                        Description = data => data.Has(SkyIslandStoryFlag.StarLamp)
                            ? L10n.T("残星工坊的星灯修好了。", "The Fallen Star Workshop star lamp is fixed.")
                            : Blocker(data, SkyIslandStoryAction.RepairStarLamp,
                                L10n.T("守卫清完了。走到残星工坊的星灯跟前按交互，选「修复东侧星灯」。", "The guards are down. Walk up to the Fallen Star Workshop star lamp, interact, and pick 'Repair the east star lamp'.")),
                        ExtraHint = data => L10n.T("两盏都亮了，回风铃集找苇白交差；她不在，就去委托板。", "Once both burn, report to Weibai at Windchime Market, or to the board if she's away."),
                    },
                },
            };
            var bellCourt = new SkyIslandOfficialQuestDefinition
            {
                QuestId = BellCourtQuestId, GiverId = FuzhouGiverId,
                ObjectName = "BossRush_SkyIsland_Quest_590012",
                NameKey = BellCourtQuestNameKey, DescriptionKey = BellCourtQuestDescriptionKey,
                Name = () => L10n.T("钟庭之争", "The Bell Court Standoff"),
                // 居民不在岛上时任务挂在兜底装置上（EnsureDeviceFallback）：写出装置走近时的交互名，与苇白那条「不在就找委托板」同一写法。
                Contact = () => L10n.T("码头的浮舟（不在就找「渡口整备」）", "Fuzhou at the dock (or 'Dock refit' if he's away)"),
                Description = () => L10n.T("浮舟：灯亮了，钟还是哑的，钟守不让敲。你过鸣风栈道去钟庭找他。想打就把他那台守钟装置打停；想和平解决，就先把栈道上的「噬风」打掉，他就肯松口。办完回码头说一声。",
                    "Fuzhou: The lights are on, but the bell's still silent. The Bell Keeper won't let anyone ring it. Cross Windsong Boardwalk to the Bell Court. If you want a fight, stop his bell engine. If you want peace, beat the Windeater on the boardwalk first and he'll give in. Tell me at the dock when it's done."),
                AcceptedFlag = SkyIslandStoryFlag.BellCourtQuestAccepted, DeliveredFlag = SkyIslandStoryFlag.BellCourtQuestDelivered,
                AcceptAction = SkyIslandStoryAction.AcceptBellCourtQuest, DeliverAction = SkyIslandStoryAction.DeliverBellCourtQuest,
                RewardMoney = BellCourtQuestMoney,
                // 浮舟是摆渡的：给出航的补给。
                RewardItems = new[]
                {
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandStarmossSalve, 3),
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandHomecomingBento, 2),
                },
                Gate = context => OnIslandWithRoute(context) && context.Data.Has(SkyIslandStoryFlag.BeaconQuestDelivered),
                Tasks = new[]
                {
                    new SkyIslandOfficialQuestTaskDefinition
                    {
                        TaskId = 1, Done = data => data.BellKeeperResolved,
                        Description = data => data.BellKeeperResolved
                            ? L10n.T("钟守松口了。", "The Bell Keeper has stood down.")
                            // 钟守婚后留家时选项挂在「钟守留言」上：与 Contact 同一写法补上兜底（2026-10-17 剧情指引全面核查）。
                            : L10n.T("去归航钟庭找钟守（不在就找「钟守留言」）：跟他谈，或者把守钟装置打停。",
                                "Go to the Bell Court and find the Bell Keeper (or 'the Bell Keeper's message' if he's away). Talk him down, or stop his bell engine."),
                        ExtraHint = data => data.BellKeeperResolved
                            ? (data.Has(SkyIslandStoryFlag.HomecomingQuestDelivered)
                                ? L10n.T("回码头交差：找浮舟，他不在就找「渡口整备」。", "Go back to the dock and hand it in: to Fuzhou, or to 'Dock refit' if he's away.")
                                : L10n.T("钟就在眼前，先接「归航钟」去敲，回头再回码头交差。", "The bell is right here. Take The Homecoming Bell and ring it first, then hand this in at the dock on the way back."))
                            : Blocker(data, SkyIslandStoryAction.ReconcileBellKeeper,
                                L10n.T("证据够了，直接跟钟守谈就行。", "You have enough proof. Just talk to the Bell Keeper.")),
                    },
                },
            };
            var homecoming = new SkyIslandOfficialQuestDefinition
            {
                QuestId = HomecomingQuestId, GiverId = BellKeeperGiverId,
                ObjectName = "BossRush_SkyIsland_Quest_590013",
                NameKey = HomecomingQuestNameKey, DescriptionKey = HomecomingQuestDescriptionKey,
                Name = () => L10n.T("归航钟", "The Homecoming Bell"),
                Contact = () => L10n.T("归航钟庭的钟守（不在就找「钟守留言」）", "the Bell Keeper at the Bell Court (or 'the Bell Keeper's message' if he's away)"),
                Description = () => L10n.T("钟守留字：这钟以前是催人出海的，这回不是。去敲吧，让外头的人知道家里有人等。敲完回来跟我说。",
                    "The Bell Keeper's note: This bell used to send people out to sea. Not this time. Go ring it, so the people out there know someone's waiting. Come tell me after."),
                AcceptedFlag = SkyIslandStoryFlag.HomecomingQuestAccepted, DeliveredFlag = SkyIslandStoryFlag.HomecomingQuestDelivered,
                AcceptAction = SkyIslandStoryAction.AcceptHomecomingQuest, DeliverAction = SkyIslandStoryAction.DeliverHomecomingQuest,
                RewardMoney = HomecomingQuestMoney,
                // 钟守的托付收尾：护符保下一趟，星屑给渡口工台与灶台的高阶配方（护符、纱笠都要星屑）。
                RewardItems = new[]
                {
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandQinglanCharm, 1),
                    new SkyIslandQuestReward(BossRushItemIds.SkyIslandStardust, 3),
                },
                // 钟庭事件就地衔接敲钟；浮舟的复命可留在返航路上，避免钟庭→码头→钟庭的空跑。
                Gate = context => OnIslandWithRoute(context) && context.Data.BothBeacons && context.Data.BellKeeperResolved,
                Tasks = new[]
                {
                    new SkyIslandOfficialQuestTaskDefinition
                    {
                        TaskId = 1, Done = data => data.Has(SkyIslandStoryFlag.Ending),
                        Description = data => data.Has(SkyIslandStoryFlag.Ending)
                            ? L10n.T("钟响过了。", "The bell has rung.")
                            : Blocker(data, SkyIslandStoryAction.RingHomecomingBell,
                                // 不说「走到归航钟跟前」：看得见的大钟挂在钟庭北头的钟架上，离交互点「归航钟 · 钟守留言」（Search_H）55 米，那儿没有可交互的东西。
                                L10n.T("走到钟庭的「钟守留言」（地图上圈着）按交互，或者直接找钟守，选「敲响归航钟」。", "Go to 'the Bell Keeper's message' in the Bell Court (circled on the map), or to the Keeper himself, interact, and pick 'Ring the Homecoming Bell'.")),
                    },
                },
            };
            return new[] { beacons, bellCourt, homecoming };
        }
    }
}
