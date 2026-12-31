// ============================================================================
// PetNestLocalization.cs - 遗种巢本地化的唯一 source of truth（实施计划 步骤 4 / 10）
// ============================================================================
// 形态照 Localization/ModeHLocalization.cs：独立文件而不是继续膨胀
// LocalizationInjector.cs。接线点是
// Integration/BossRushIntegration_StartAndScene.cs 的 InjectLocalization_Extra_Integration()。
//
// 冻结要求（AGENTS.md 4.4）：凡设置 DisplayNameRaw = "BossRush_PetNest_*" 的物品、
// 面板文案、演出提示都必须在这里注入；缺失会在游戏内显示 *raw key*。
//
// 前缀统一 PetNestTuning.LocalizationPrefix = "BossRush_PetNest_"。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>遗种巢全部 `BossRush_PetNest_` 键的注入入口。</summary>
    public static class PetNestLocalization
    {
        /// <summary>把全部遗种巢键注入官方本地化表。</summary>
        public static void Inject()
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            AddCore(map);
            AddDropAndSouls(map);
            AddFailureReasons(map);
            AddPersonalities(map);
            AddStatsAndTalents(map);
            AddDestinationsAndTrips(map);
            LocalizationHelper.InjectLocalizations(map);

            // 遗种蛋物品自身的键（含 Var_ 展示名）由物品配置注入
            RelicEggConfig.InjectLocalization();
            // 建筑与交互点的键（官方 Building_ 前缀，不带本模块前缀）
            InjectBuildingKeys();
        }

        private static void Add(Dictionary<string, string> map, string suffix, string cn, string en)
        {
            map[PetNestTuning.LocalizationPrefix + suffix] = L10n.T(cn, en);
        }

        #region 核心

        private static void AddCore(Dictionary<string, string> map)
        {
            Add(map, "Page_Nest", "伙伴", "Partners");
            Add(map, "Page_Hatch", "孵化", "Hatch");
            Add(map, "Page_Museum", "图鉴", "Bloodlines");
            Add(map, "Backpack", "背包", "Backpack");
            Add(map, "Pat", "摸摸它", "Pet it");
            Add(map, "Feed", "喂它", "Feed it");

            // 命名弹窗（PetNestRenameModal）
            Add(map, "Rename_Title", "给它起个名字", "Name this hatchling");
            Add(map, "Rename_Confirm", "就叫这个", "Confirm");
            Add(map, "Rename_Reset", "用回血脉名", "Use bloodline name");

            // 送走（2026-12-09 前叫「放生」，键名不变）与巢扩建
            Add(map, "Release_Title", "送走确认", "Send it away?");
            Add(map, "Release_Warn",
                "放回外面就不回来了。能收回一部分遗魂。",
                "Once it's back in the wild, it won't come back. You get some relic souls back.");
            Add(map, "Release_Confirm", "放回外面", "Let it go");
            Add(map, "Release_Cancel", "再想想", "Keep it");
            Add(map, "CapacityMilestoneHint",
                "解锁更多血脉（Boss 与百兽都算）可以扩建巢", "Unlock more bloodlines (bosses and beasts both count) to expand the nest");
        }

        #endregion

        #region 掉落与遗魂

        private static void AddDropAndSouls(Dictionary<string, string> map)
        {
            // 说明：遗魂没有实体道具，只有账本，因此不需要单独的物品名 key。
            Add(map, "SoulGained", "获得遗魂", "Relic souls gained");
            Add(map, "SoulLedger", "遗魂账本", "Relic Soul Ledger");
            Add(map, "CondenseEgg", "凝成遗种蛋", "Condense Relic Egg");
        }

        #endregion

        #region 失败原因（面板提示用；口径与服务层 failureReasonId 一一对应）

        /// <summary>
        /// 失败原因文案。**覆盖面是硬要求**：`DescribeFailure` 查不到键时会原样返回 id，
        /// 而 `PetNestCompanionRuntime.NotifyBlockReasonOnce` 会把它直接 `ShowMessage` 给玩家——
        /// 漏一个键，玩家就会在屏幕上读到 `mode_g_banned` 这种裸串（违反 AGENTS §4.4）。
        /// 带 `:异常名` 后缀的 id（`depart_failed:NullReferenceException` 等）由
        /// `DescribeFailure` 截断到冒号前再查，因此这里只登记前缀。
        /// 覆盖面由 `tests/PetNestUILayerGuard.py` 逐条核对。
        /// </summary>
        private static void AddFailureReasons(Dictionary<string, string> map)
        {
            // —— 巢 CRUD 与席位 ——
            Add(map, "Fail_nest_full", "巢已经满了", "The nest is full");
            Add(map, "Fail_pet_not_found", "找不到这只崽", "That hatchling cannot be found");
            Add(map, "Fail_pet_duplicate", "这只崽已经在巢里了", "That hatchling is already in the nest");
            Add(map, "Fail_pet_locked_by_expedition", "它出门还没回来", "It is still out on its own");
            Add(map, "Fail_backpack_not_empty", "先取出这只崽背包里的物品", "Empty this hatchling's backpack first");
            Add(map, "Fail_backpack_unavailable", "背包暂时打不开，物品记录已保留，请稍后重试", "The backpack is unavailable. Its saved contents are intact; try again later");
            Add(map, "Fail_backpack_save_failed", "背包保存失败，请稍后重试", "The backpack could not be saved; try again later");
            Add(map, "Fail_pet_invalid", "这只崽的记录坏了，没能进巢",
                "This hatchling's record is damaged, so it couldn't move in");
            Add(map, "Fail_souls_insufficient", "遗魂不够", "Not enough relic souls");
            Add(map, "Fail_pet_max_level", "它已经长成了，魂火添不进去", "It's fully grown; the soul fire won't take");
            Add(map, "Fail_soul_fed_today", "今日魂火已燃，明天再来", "Its soul fire already burned today; come back tomorrow");
            Add(map, "Fail_soul_feed_clock_missing", "此刻辨不清时辰，回基地再献", "Can't tell the hour right now; try again at base");
            Add(map, "Fail_soul_feed_failed", "献魂未能保存", "The offering could not be stored");
            Add(map, "Fail_pet_favorite", "点了星星的崽不能送走", "Starred hatchlings can't be sent away");
            Add(map, "Fail_favorite_failed", "星星没点上，再试一次", "Couldn't star it; try again");
            Add(map, "Fail_invalid_request", "没弄成，再试一次", "That didn't work; try again");

            // —— 孵化 ——
            Add(map, "Fail_lineage_unknown", "这枚蛋的血脉无法识别，已原样保留",
                "This egg's bloodline cannot be identified; the egg is left untouched");
            Add(map, "Fail_egg_missing", "找不到这枚蛋", "That egg is gone");
            Add(map, "Fail_egg_owner_missing", "这枚蛋不在背包或仓库里，先把它放回容器",
                "That egg is not in your inventory or storage; put it back into a container first");
            Add(map, "Fail_egg_detach_failed", "取出这枚蛋失败，已原样保留",
                "The egg could not be taken out; it is left untouched");
            Add(map, "Fail_roll_failed", "孵化失败，蛋已原样保留",
                "Hatching failed; the egg is left untouched");
            Add(map, "Fail_hatch_stats_failed", "图鉴统计写入失败，本次孵化已撤销",
                "Codex stats could not be written; this hatch was rolled back");
            Add(map, "Fail_add_pet_failed", "入巢失败，本次改动未保存",
                "The hatchling could not enter the nest; nothing was saved");

            // —— 外出 ——
            Add(map, "Fail_record_missing", "找不到这趟外出的记录", "That trip's record is gone");
            Add(map, "Fail_not_settled", "它还没回来", "It isn't back yet");
            Add(map, "Fail_not_due", "还没到回来的时间", "It is not due back yet");
            Add(map, "Fail_depart_failed", "没能出门，本次改动未保存",
                "It couldn't set out; nothing was saved");
            Add(map, "Fail_settle_failed", "带回来的东西还没点清，稍后会重试",
                "Its haul hasn't been counted yet; it will be retried");
            Add(map, "Fail_expedition_slots_full", "已经有崽在外面了，等它们回来再出门",
                "Enough hatchlings are out already; wait for one to come back");
            Add(map, "Fail_bring_home_failed", "没能接回来，稍后再试", "Couldn't bring them home; try again later");

            // —— 随从进局（模式门控与入场）——
            Add(map, "Fail_mode_g_banned", "宿命回响不能带崽：宿敌的旧账，得你自己一个人算",
                "No hatchlings in Fate Echo: you have to settle scores with your nemesis alone");
            Add(map, "Fail_zombie_mode_banned", "末日丧尸里腐气太重，崽受不住，先留它在窝里",
                "The blight in Zombie Mode is too harsh for a hatchling - leave it safe in the nest");
            Add(map, "Fail_mode_h_banned", "鸭王杯只许看台观赛，你都不下擂台，崽也得留在窝里",
                "You only watch from the stands at the Duck Cup - no bringing a hatchling into the ring");
            Add(map, "Fail_no_run_active", "这张图带不了崽",
                "Hatchlings can't come to this map");
            Add(map, "Fail_mode_query_failed", "它没跟上来，这趟先不带",
                "It couldn't keep up, so it stays home this run");
            Add(map, "Fail_lineage_preset_missing", "它今天起不来，这趟先不带",
                "It won't get up today, so it stays home this run");
            Add(map, "Fail_companion_handle_invalid", "它没跟上来，这趟先不带",
                "It couldn't keep up, so it stays home this run");
            Add(map, "Fail_companion_activate_failed", "它没跟上来，这趟先不带",
                "It couldn't keep up, so it stays home this run");

            // —— 存档 ——
            Add(map, "Fail_save_write_barrier", "存档暂时写不进去，本次改动没保存",
                "The save can't be written right now; this change wasn't stored.");
            Add(map, "Fail_save_store_faulted", "存档暂时写不进去，本次改动没保存",
                "The save can't be written right now; this change wasn't stored.");
            Add(map, "Fail_transaction_missing", "存档暂时写不进去，本次改动没保存",
                "The save can't be written right now; this change wasn't stored.");
            Add(map, "Fail_nested_transaction", "上一次存档操作还没结束，请稍后再试",
                "The previous save operation is still running; try again in a moment");
            Add(map, "Fail_transaction_clone_failed", "存档暂时写不进去，本次改动没保存",
                "The save can't be written right now; this change wasn't stored.");
            Add(map, "Fail_asset_save_not_ready", "背包与仓库还没就绪，请稍后再试",
                "Inventory and storage are not ready yet; try again in a moment");
            Add(map, "Fail_commit_failed", "本次改动未能保存", "This change could not be stored");
            Add(map, "Fail_remove_pet_failed", "本次改动未能保存", "This change could not be stored");
            Add(map, "Fail_release_pet_failed", "送走没能保存", "Couldn't save sending it away");
            Add(map, "Fail_release_failed", "送走没能保存", "Couldn't save sending it away");
            Add(map, "Fail_rename_pet_failed", "改名未能保存", "The new name could not be stored");
            Add(map, "Fail_rename_failed", "改名未能保存", "The new name could not be stored");
            Add(map, "Fail_set_deployed_failed", "没能带上它，再试一次",
                "Couldn't bring it along; try again");
            Add(map, "Fail_clear_deployed_failed", "没能让它留下，再试一次",
                "Couldn't leave it home; try again");
            Add(map, "Fail_spend_souls_failed", "扣除遗魂失败，本次改动未保存",
                "Spending relic souls failed; nothing was stored");

            // —— 落盘协调器（BossRushSaveCoordinatorEngine / PetNestSaveCoordinator）——
            // 孵化与崽背包走 RequestAssetFlush，失败码原样经 DescribeFailure 显示给玩家；
            // 这几条此前没登记，玩家看到的是 key_flush_failed 这类裸串。
            // 改动已进内存候选包，协调器会重试，所以文案说「稍后自动再存」而不是「没保存」。
            Add(map, "Fail_flush_deferred_is_saving", "游戏正在存档，这次改动稍后会自动补存",
                "The game is saving right now; this change will be saved shortly");
            Add(map, "Fail_key_flush_failed", "这次改动暂时没写进存档，稍后会自动再试",
                "This change couldn't be written to the save yet; it will retry shortly");
            Add(map, "Fail_store_faulted", "遗种巢存档出了故障，改动会在游戏下次存档时一起保存",
                "The Relic Nest save hit an error; this change will be stored with the game's next save");
            Add(map, "Fail_flush_exception", "存档时出了错，稍后会自动再试",
                "Saving hit an error; it will retry shortly");
            Add(map, "Fail_snapshot_unavailable", "背包和仓库暂时没法存档，请稍后再试",
                "Your inventory and storage can't be saved right now; try again in a moment");
            Add(map, "Fail_asset_collect_failed", "背包和仓库暂时没法存档，请稍后再试",
                "Your inventory and storage can't be saved right now; try again in a moment");
        }

        #endregion

        #region 性格

        private static void AddPersonalities(Dictionary<string, string> map)
        {
            Add(map, "Personality_reckless", "莽撞", "Reckless");
            Add(map, "Personality_cautious", "谨慎", "Cautious");
            Add(map, "Personality_lazy", "懒散", "Lazy");
            Add(map, "Personality_loyal", "忠诚", "Loyal");
            Add(map, "Personality_unknown", "未知性格", "Unknown temperament");

            // 效果说明：性格此前只是个词，接上实际效果之后必须让玩家知道它在做什么。
            // 文案与 PetNest/PetNestPersonality.cs 的那张表一一对应，改表要同步改这里。
            Add(map, "Personality_reckless_Desc",
                "看见谁都想冲上去，打人疼，自己也不经打。",
                "Charges at anything it sees. Hits hard, bruises easily.");
            Add(map, "Personality_cautious_Desc",
                "先躲好再开枪，很耐打，枪法一般。",
                "Finds cover first. Tough, but not much of a shot.");
            Add(map, "Personality_lazy_Desc",
                "懒得打架，跑得也慢，倒是肯多背一格东西。",
                "Would rather not fight or run, but carries one more thing for you.");
            Add(map, "Personality_loyal_Desc",
                "总贴着你走，命也硬。",
                "Never strays far from you, and hard to knock down.");
        }

        #endregion

        #region 属性与出身天赋（展示文案）

        /// <summary>
        /// 属性与天赋文案。
        ///
        /// 此前面板与孵化揭晓直接拼英文 statKey，中文玩家看到的是 `PetCapcity+2`
        /// （还是官方拼错的那个词）与 `GunScatterMultiplier-6%`。
        /// `PetNestTalentEntry.id` 的注释一直写着"本地化 key 后缀"，但从来没有对应的键。
        /// </summary>
        private static void AddStatsAndTalents(Dictionary<string, string> map)
        {
            // stat key -> 玩家可读属性名。key 必须与 PetNestHatchService.TalentPool、
            // PetNestPersonality 用的 statKey 完全一致。
            Add(map, "Stat_WalkSpeed", "步行速度", "Walk speed");
            Add(map, "Stat_RunSpeed", "奔跑速度", "Run speed");
            Add(map, "Stat_MaxHealth", "生命上限", "Max health");
            Add(map, "Stat_GunDamageMultiplier", "枪械伤害", "Gun damage");
            Add(map, "Stat_MeleeDamageMultiplier", "近战伤害", "Melee damage");
            Add(map, "Stat_BodyArmor", "护甲", "Body armor");
            Add(map, "Stat_GunScatterMultiplier", "枪械散布", "Gun spread");
            Add(map, "Stat_PetCapcity", "独立背包格", "Hatchling backpack slots");

            // 出身天赋名。id 与 PetNestHatchService.TalentPool 的第一列一一对应。
            Add(map, "Talent_swift", "轻步", "Light Step");
            Add(map, "Talent_sprinter", "疾奔", "Sprinter");
            Add(map, "Talent_tough", "结实", "Hardy");
            Add(map, "Talent_fierce", "凶性", "Ferocious");
            Add(map, "Talent_packmule", "驮兽", "Pack Mule");
            Add(map, "Talent_brawler", "好斗", "Brawler");
            Add(map, "Talent_thickhide", "厚皮", "Thick Hide");
            Add(map, "Talent_steady", "稳手", "Steady Hands");
        }

        #endregion

        #region 外出目的地与档位

        /// <summary>
        /// 建筑与交互点的键。官方约定 BuildingInfo.DisplayNameKey = "Building_" + id，
        /// DescriptionKey = "Building_" + id + "_Desc"，因此这一组不带 BossRush_PetNest_ 前缀。
        /// 由建筑注入器在注入前调用（建造 UI 会立刻读这些键）。
        /// </summary>
        public static void InjectBuildingKeys()
        {
            try
            {
                string name = L10n.T("遗种巢", "Relic Nest");
                string desc = L10n.T(
                    "把 Boss 留下的遗种孵成幼崽，带着一起出门。",
                    "Hatch the relics bosses leave behind and take a hatchling along on your runs.");

                LocalizationHelper.InjectLocalization("Building_petnest_relic_nest", name);
                LocalizationHelper.InjectLocalization("Building_petnest_relic_nest_Desc", desc);

                LocalizationHelper.InjectLocalization(
                    "BossRush_PetNest_Interact", L10n.T("查看遗种巢", "Open Relic Nest"));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 建筑本地化注入失败: " + e.Message);
            }
        }

        private static void AddDestinationsAndTrips(Dictionary<string, string> map)
        {
            Add(map, "Dest_storm_sea", "风暴海域", "Storm Sea");
            Add(map, "Dest_acid_ruins", "酸雨废墟", "Acid Rain Ruins");
            Add(map, "Dest_frozen_waste", "极寒荒原", "Frozen Waste");
            Add(map, "Dest_moonwatch", "望月川", "Moonwatch Vale");
            Add(map, "Dest_myriad", "万间", "The Myriad");

            Add(map, "Trip_short", "近处转转", "Short stroll");
            Add(map, "Trip_medium", "出趟门", "Day out");
            Add(map, "Trip_long", "跑远路", "Long haul");
        }

        #endregion

        #region 查询辅助

        /// <summary>取一个本模块前缀下的本地化文本。</summary>
        private static string T(string suffix)
        {
            return LocalizationHelper.GetLocalizedText(PetNestTuning.LocalizationPrefix + suffix);
        }

        /// <summary>
        /// Modifier 数值的统一格式化。百分比项在数据层存的是**小数**（0.08 = 8%，
        /// 官方 PercentageAdd 口径），直接拼 "%" 会显示成 "+0.08%"，因此展示侧一律走这里。
        /// 非百分比项（PetCapcity 一类格子数）按整数显示。
        /// </summary>
        internal static string FormatModifierValue(float value, bool percentage)
        {
            if (!percentage)
            {
                return (value >= 0f ? "+" : "") + ((int)Math.Round(value)).ToString();
            }
            float percent = value * 100f;
            return (percent >= 0f ? "+" : "") + percent.ToString("0.#") + "%";
        }

        /// <summary>
        /// 一条属性增减的完整文案，例如「生命上限 +12%」。
        /// **唯一入口**：伙伴页天赋与孵化揭晓共用，避免哪一处又拼回英文 statKey。
        /// 未登记的 statKey 回落原样显示，宁可露出 key 也不吞掉这一条。
        /// </summary>
        internal static string DescribeStatDelta(string statKey, float value, bool percentage)
        {
            return DescribeStatName(statKey) + " " + FormatModifierValue(value, percentage);
        }

        /// <summary>stat key -> 玩家可读属性名。未登记时原样返回 key。</summary>
        internal static string DescribeStatName(string statKey)
        {
            if (string.IsNullOrEmpty(statKey)) return string.Empty;
            string text = T("Stat_" + statKey);
            return IsMissingKey(text, PetNestTuning.LocalizationPrefix + "Stat_" + statKey)
                ? statKey
                : text;
        }

        /// <summary>一条出身天赋的完整文案，例如「结实 · 生命上限 +12%」。</summary>
        internal static string DescribeTalent(PetNestTalentEntry entry)
        {
            if (entry == null) return string.Empty;
            string delta = DescribeStatDelta(entry.statKey, entry.value, entry.percentage);
            if (string.IsNullOrEmpty(entry.id)) return delta;

            string key = PetNestTuning.LocalizationPrefix + "Talent_" + entry.id;
            string name = LocalizationHelper.GetLocalizedText(key);
            return IsMissingKey(name, key) ? delta : name + " · " + delta;
        }

        /// <summary>性格名。空 / 未登记时回落到「未知性格」，不把裸 key 摆给玩家。</summary>
        internal static string DescribePersonality(string personalityId)
        {
            if (string.IsNullOrEmpty(personalityId)) return T("Personality_unknown");
            string key = PetNestTuning.LocalizationPrefix + "Personality_" + personalityId;
            string text = LocalizationHelper.GetLocalizedText(key);
            return IsMissingKey(text, key) ? T("Personality_unknown") : text;
        }

        /// <summary>性格的效果说明。未登记时返回空串（调用方不显示这一行）。</summary>
        internal static string DescribePersonalityEffect(string personalityId)
        {
            if (string.IsNullOrEmpty(personalityId)) return string.Empty;
            string key = PetNestTuning.LocalizationPrefix + "Personality_" + personalityId + "_Desc";
            string text = LocalizationHelper.GetLocalizedText(key);
            return IsMissingKey(text, key) ? string.Empty : text;
        }

        /// <summary>外出走多远的玩家可读名。面板与归来演出共用。</summary>
        internal static string DescribeTrip(int tier)
        {
            switch ((PetNestTripTier)tier)
            {
                case PetNestTripTier.Medium: return T("Trip_medium");
                case PetNestTripTier.Long: return T("Trip_long");
                default: return T("Trip_short");
            }
        }

        /// <summary>目的地的玩家可读名。未登记时原样返回 id。</summary>
        internal static string DescribeDestination(string destinationId)
        {
            if (string.IsNullOrEmpty(destinationId)) return string.Empty;
            string key = PetNestTuning.LocalizationPrefix + "Dest_" + destinationId;
            string text = LocalizationHelper.GetLocalizedText(key);
            return IsMissingKey(text, key) ? destinationId : text;
        }

        /// <summary>
        /// 失败原因 id -> 玩家可读文案。
        ///
        /// 服务层的失败码有两种形态：纯 id（`nest_full`）与带异常名的
        /// `xxx_failed:ExceptionName`。后者的异常名是诊断信息、不进文案，
        /// 因此先按冒号截断再查键，让整族 `depart_failed:*` 落到同一条 `Fail_depart_failed`。
        /// 仍然查不到时原样返回 id（fail-open，宁可露出 id 也不吞掉失败反馈）。
        /// </summary>
        public static string DescribeFailure(string failureReasonId)
        {
            if (string.IsNullOrEmpty(failureReasonId)) return string.Empty;

            string lookupId = failureReasonId;
            int colon = lookupId.IndexOf(':');
            if (colon > 0) lookupId = lookupId.Substring(0, colon);

            string key = PetNestTuning.LocalizationPrefix + "Fail_" + lookupId;
            string text = LocalizationHelper.GetLocalizedText(key);
            return IsMissingKey(text, key) ? failureReasonId : text;
        }

        /// <summary>
        /// 官方 LocalizationManager.GetPlainText 查不到时返回的是 **"*" + key + "*"**，
        /// 不是 key 本身（源码 :132-139）。按 `text == key` 判据会恒不成立，
        /// 未登记的键会以 `*BossRush_PetNest_xxx*` 的形态直接显示给玩家。
        /// 这里按真实的星号包裹形态判定；两种形态都认，空串也算缺失。
        /// </summary>
        private static bool IsMissingKey(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return true;
            if (text == key) return true;
            return text.Length >= 2 && text[0] == '*' && text[text.Length - 1] == '*'
                && text.Substring(1, text.Length - 2) == key;
        }

        #endregion
    }
}
