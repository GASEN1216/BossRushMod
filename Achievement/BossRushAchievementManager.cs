// ============================================================================
// BossRushAchievementManager.cs - 成就管理器
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Saves;

namespace BossRush
{
    /// <summary>
    /// BossRush 成就管理器 - 管理成就定义、解锁状态和奖励
    /// </summary>
    public static class BossRushAchievementManager
    {
        #region 常量

        private const string SAVE_KEY_UNLOCKED = "BossRush_Achievements";
        private const string SAVE_KEY_CLAIMED = "BossRush_AchievementRewards";

        #endregion

        #region 私有字段

        private static Dictionary<string, BossRushAchievementDef> allAchievements = new Dictionary<string, BossRushAchievementDef>();
        private static HashSet<string> unlockedAchievements = new HashSet<string>();
        private static HashSet<string> claimedRewards = new HashSet<string>();
        private static bool isInitialized = false;
        // 全局两个键必须一起读成功。异常时保留最后一次有效快照，禁止把空集合写回。
        private static bool dataLoaded;
        private static bool claimingReward;
        private static AchievementRewardJournal rewardJournal;

        #endregion

        #region 事件

        public static event Action<BossRushAchievementDef> OnAchievementUnlocked;
        public static event Action<BossRushAchievementDef> OnRewardClaimed;

        #endregion

        #region 初始化

        /// <summary>
        /// 初始化成就系统
        /// </summary>
        public static void Initialize()
        {
            if (isInitialized)
            {
                if (!dataLoaded) LoadData();
                ModBehaviour.DevLog("[Achievement] 成就系统已初始化，跳过");
                return;
            }

            RegisterAllAchievements();
            LoadData();
            AchievementTracker.Initialize();

            isInitialized = true;
            ModBehaviour.DevLog("[Achievement] 成就系统初始化完成 - 共 " + allAchievements.Count + " 个成就，已解锁 " + unlockedAchievements.Count + " 个");
        }

        /// <summary>
        /// 注册所有成就定义
        /// </summary>
        private static void RegisterAllAchievements()
        {
            allAchievements.Clear();

            // ========== 基础通关成就 ==========
            Register("first_clear", "初出茅庐", "First Steps",
                "首次全征通关 BossRush（标准及以上战帖）", "Clear a Full Campaign for the first time (Standard+)",
                AchievementCategory.Basic, 5000, 1);

            Register("easy_clear", "弹指可灭", "Easy Peasy",
                "以[弹指可灭]阵容全征通关（标准及以上战帖）", "Clear a Full Campaign with A Snap (Standard+)",
                AchievementCategory.Basic, 10000, 1);

            Register("normal_clear", "有点意思", "Getting Serious",
                "以[有点意思]阵容全征通关（标准及以上战帖）", "Clear a Full Campaign with Getting Interesting (Standard+)",
                AchievementCategory.Basic, 25000, 2);

            // 出征令（2026-11-24）：噩梦战帖、全征（启用的首领全部登场）通关；短征 / 长征不算。
            // ID 与 WavesArena/ArenaExpeditionTuning.NightmareClearAchievementId 一致。
            Register("nightmare_clear", "噩梦通关", "Nightmare Cleared",
                "以[噩梦]战帖、全征通关", "Clear a Full Campaign on the Nightmare challenge",
                AchievementCategory.Basic, 800000, 5);

            Register("mode_d_clear", "白手起家", "From Scratch",
                "在白手起家模式完成10波", "Complete 10 waves in From Scratch",
                AchievementCategory.Basic, 30000, 2);

            // ========== 累计通关成就 ==========
            Register("clear_10_times", "常客", "Regular",
                "累计全征通关10次（标准及以上战帖）", "Clear 10 Full Campaigns in total (Standard+)",
                AchievementCategory.Cumulative, 50000, 2);

            Register("clear_50_times", "资深挑战者", "Seasoned Challenger",
                "累计全征通关50次（标准及以上战帖）", "Clear 50 Full Campaigns in total (Standard+)",
                AchievementCategory.Cumulative, 250000, 3);

            Register("clear_100_times", "传奇猎人", "Legendary Hunter",
                "累计全征通关100次（标准及以上战帖）", "Clear 100 Full Campaigns in total (Standard+)",
                AchievementCategory.Cumulative, 800000, 4);

            // ========== 无间炼狱成就 ==========
            Register("hell_10", "无间炼狱·十", "Hell Wave 10",
                "在无间炼狱完成10波（标准及以上战帖）", "Survive 10 waves in Infinite Hell (Standard+)",
                AchievementCategory.Basic, 50000, 3);

            Register("hell_25", "无间炼狱·廿五", "Hell Wave 25",
                "在无间炼狱完成25波（标准及以上战帖）", "Survive 25 waves in Infinite Hell (Standard+)",
                AchievementCategory.Basic, 150000, 3);

            Register("hell_50", "无间炼狱·五十", "Hell Wave 50",
                "在无间炼狱完成50波（标准及以上战帖）", "Survive 50 waves in Infinite Hell (Standard+)",
                AchievementCategory.Basic, 350000, 4);

            Register("hell_100", "无间炼狱·百", "Hell Wave 100",
                "在无间炼狱完成100波（标准及以上战帖）", "Survive 100 waves in Infinite Hell (Standard+)",
                AchievementCategory.Basic, 800000, 5);

            Register("hell_200", "无间炼狱·双百", "Hell Wave 200",
                "在无间炼狱完成200波（标准及以上战帖）", "Survive 200 waves in Infinite Hell (Standard+)",
                AchievementCategory.Ultimate, 2000000, 5);

            // ========== 无伤通关成就 ==========
            Register("flawless_easy", "完美弹指", "Flawless A Snap",
                "以[弹指可灭]阵容无伤全征通关（标准及以上）", "Flawless Full Campaign with A Snap (Standard+)",
                AchievementCategory.Flawless, 80000, 3);

            Register("flawless_normal", "完美有点意思", "Flawless Getting Interesting",
                "以[有点意思]阵容无伤全征通关（标准及以上）", "Flawless Full Campaign with Getting Interesting (Standard+)",
                AchievementCategory.Flawless, 250000, 4);

            Register("flawless_mode_d", "完美白手", "Flawless From Scratch",
                "在白手起家模式无伤完成5波", "Complete 5 waves in From Scratch without taking damage",
                AchievementCategory.Flawless, 350000, 4);

            Register("flawless_hell_10", "钢铁意志", "Iron Will",
                "在无间炼狱无伤完成10波（标准及以上战帖）", "Survive 10 Hell waves without taking damage (Standard+)",
                AchievementCategory.Flawless, 500000, 5);

            // ========== 速通成就 ==========
            Register("speedrun_5min", "闪电战", "Lightning Run",
                "5分钟内全征通关、无间10波（标准及以上）或白手起家通关", "In 5 min: Standard+ full clear, Hell wave 10, or From Scratch",
                AchievementCategory.Speedrun, 30000, 2);

            Register("speedrun_3min", "光速通关", "Speed Demon",
                "3分钟内全征通关、无间10波（标准及以上）或白手起家通关", "In 3 min: Standard+ full clear, Hell wave 10, or From Scratch",
                AchievementCategory.Speedrun, 120000, 4);

            Register("speedrun_2min", "时间刺客", "Time Assassin",
                "2分钟内全征通关、无间10波（标准及以上）或白手起家通关", "In 2 min: Standard+ full clear, Hell wave 10, or From Scratch",
                AchievementCategory.Speedrun, 400000, 5);

            // ========== Boss击杀成就 ==========
            Register("kill_dragon_descendant", "龙裔猎手", "Dragon Slayer",
                "首次击杀龙裔遗族", "Defeat the Dragon Descendant for the first time",
                AchievementCategory.BossKill, 30000, 2);

            Register("kill_dragon_descendant_flawless", "完美猎龙", "Perfect Dragon Hunt",
                "无伤击杀龙裔遗族", "Defeat the Dragon Descendant without taking damage",
                AchievementCategory.BossKill, 200000, 4);

            Register("kill_dragon_king", "弑龙者", "Dragonslayer",
                "首次击杀焚天龙皇", "Defeat the Skyburner Dragon Lord for the first time",
                AchievementCategory.BossKill, 100000, 3);

            Register("kill_dragon_king_flawless", "完美弑龙", "Flawless Dragonslayer",
                "无伤击杀焚天龙皇", "Defeat the Skyburner Dragon Lord without taking damage",
                AchievementCategory.BossKill, 500000, 5);

            Register("dragon_slayer_master", "屠龙大师", "Master Dragonslayer",
                "累计击杀焚天龙皇10次", "Defeat the Skyburner Dragon Lord 10 times in total",
                AchievementCategory.BossKill, 600000, 4);

            // ========== 累计击杀成就 ==========
            Register("kill_50_bosses", "新手猎人", "Novice Hunter",
                "累计击杀50个Boss", "Defeat 50 bosses in total",
                AchievementCategory.Cumulative, 20000, 1);

            Register("kill_100_bosses", "百战老兵", "Veteran",
                "累计击杀100个Boss", "Defeat 100 bosses in total",
                AchievementCategory.Cumulative, 80000, 2);

            Register("kill_500_bosses", "五百斩", "Five Hundred Down",
                "累计击杀500个Boss", "Defeat 500 bosses in total",
                AchievementCategory.Cumulative, 500000, 4);

            Register("kill_1000_bosses", "不死战神", "Immortal Warlord",
                "累计击杀1000个Boss", "Defeat 1000 bosses in total",
                AchievementCategory.Ultimate, 1500000, 5);

            // ========== 特殊挑战成就（隐藏）==========
            Register("hell_no_heal", "铁人挑战", "Iron Man",
                "在无间炼狱不用治疗物品完成10波（标准及以上）", "Survive 10 Hell waves without healing items (Standard+)",
                AchievementCategory.Special, 250000, 4, true);

            Register("speedrun_1min", "瞬杀", "Instant Kill",
                "1分钟内全征通关、无间10波（标准及以上）或白手起家通关", "In 1 min: Standard+ full clear, Hell wave 10, or From Scratch",
                AchievementCategory.Special, 800000, 5, true);

            // ========== 收藏类成就 ==========
            Register("collect_dragon_descendant_loot", "龙裔珍藏", "Dragon Descendant Collector",
                "收集龙裔遗族的全部专属掉落物", "Collect all exclusive loot from the Dragon Descendant",
                AchievementCategory.Special, 300000, 3);

            Register("collect_dragon_king_loot", "龙皇宝库", "Dragon Lord Collector",
                "收集焚天龙皇的全部专属掉落物", "Collect all exclusive loot from the Skyburner Dragon Lord",
                AchievementCategory.Special, 500000, 4);

            // ========== 装备能力成就 ==========
            Register("first_flight", "御风而行", "Wind Rider",
                "首次使用腾云驾雾图腾飞天", "Take flight for the first time using Cloud Soar I",
                AchievementCategory.Special, 50000, 1);

            Register("reverse_scale_triggered", "触之必怒", "Dragon's Wrath",
                "逆鳞图腾效果首次触发", "Trigger the Reverse Scale totem effect for the first time",
                AchievementCategory.Special, 80000, 2);

            // ========== 驯养成就（遗种巢）==========
            Register("petnest_first_hatch", "第一声嘎", "First Hatch",
                "在遗种巢孵出第一只幼崽", "Hatch your first hatchling at the Relic Nest",
                AchievementCategory.Taming, 60000, 1);

            Register("petnest_lineage_10", "血脉收藏家", "Bloodline Collector",
                "解锁 10 个血脉图鉴", "Unlock 10 bloodline entries",
                AchievementCategory.Taming, 200000, 3);

            Register("petnest_lineage_30", "一个都不能少", "Every Last One",
                "解锁 30 个血脉图鉴", "Unlock 30 bloodline entries",
                AchievementCategory.Taming, 600000, 4);

            Register("petnest_shiny", "淡紫色的那只", "The Pale Purple One",
                "孵出一只异色幼崽", "Hatch a shiny hatchling",
                AchievementCategory.Taming, 300000, 4);

            // id 沿用旧名：已解锁的玩家不受影响。旧图标是墓碑，先借用第一次孵化的图标。
            Register("petnest_memorial", "自己会回家", "Finds Its Way Home",
                "让崽自己出门一趟，平安回来", "Send a hatchling out on its own and have it come home",
                AchievementCategory.Taming, 120000, 2);
            allAchievements["petnest_memorial"].iconFile = "petnest_first_hatch.png";

            // ========== 图鉴成就（鸭皇图鉴）==========
            // 现金数额必须与 Integration/Codex/CodexTuning.cs 的 MilestoneCash* 台账一致。
            Register(CodexTuning.AchievementFirstEntry, "初次登记", "First Entry",
                "在图鉴里登记第一位鸭皇", "Log your first boss in the codex",
                AchievementCategory.Codex, CodexTuning.MilestoneCashFirstEntry, 1);

            Register(CodexTuning.AchievementTen, "小有收藏", "Ten Logged",
                "解锁 10 条图鉴", "Unlock 10 codex entries",
                AchievementCategory.Codex, CodexTuning.MilestoneCashTen, 2);

            Register(CodexTuning.AchievementTwenty, "半部鸭史", "Half the Record",
                "解锁 20 条图鉴", "Unlock 20 codex entries",
                AchievementCategory.Codex, CodexTuning.MilestoneCashTwenty, 3);

            Register(CodexTuning.AchievementAll, "鸭皇全谱", "The Complete Codex",
                "解锁全部图鉴条目", "Unlock every codex entry",
                AchievementCategory.Codex, CodexTuning.MilestoneCashAll, 5);

            Register(CodexTuning.AchievementFastKill, "十秒之内", "Inside Ten Seconds",
                "十秒内击杀一位鸭皇", "Take down a boss within ten seconds",
                AchievementCategory.Codex, CodexTuning.MilestoneCashFastKill, 4);

            if (MoonwatchRaidScene.Enabled)
            {
                Register("ach_moonwatch_count_heads", "先数人", "Count Heads First",
                    "把没剪的最后一卷交给钟姨。", "Hand the uncut final reel to Auntie Bell.",
                    AchievementCategory.Special, 150000, 3);
                Register("ach_moonwatch_attendance", "全勤", "Perfect Attendance",
                    "望月坝值班簿 12 条全部记满。", "Fill all twelve entries in the Moonwatch Dam duty log.",
                    AchievementCategory.Special, 500000, 5);
                Register("ach_moonwatch_breaker", "闸刀落地", "Breaker Down",
                    "打倒卫队长 · 闸刀。", "Defeat Captain Breaker.",
                    AchievementCategory.Special, 150000, 3);
                Register("ach_moonwatch_moonfall", "月落", "Moonfall",
                    "让滚下来的假月亮一次压倒 3 个敌人。", "Have the rolling prop moon flatten three enemies in one fall.",
                    AchievementCategory.Special, 250000, 4);
                Register("ach_moonwatch_no_tracks", "雪地无痕", "No Tracks in the Snow",
                    "从进灰场到打开厂长保险柜，一个脚印都没留下。", "Open the director's safe without leaving a footprint in the ash yard.",
                    AchievementCategory.Special, 250000, 4);
                Register("ach_moonwatch_beasts_loose", "放虎归山", "Back to the Wild",
                    "放出来的兽替你打倒 3 个盗猎。", "Have the beasts you set free take down three poachers.",
                    AchievementCategory.Special, 250000, 4);
                Register("ach_moonwatch_no_toll", "一分不交", "Not a Penny",
                    "不交保护费，打倒坐地虎。", "Defeat the Racketeer without paying protection money.",
                    AchievementCategory.Special, 150000, 3);
                Register("ach_moonwatch_untouched", "片叶不沾", "Untouched",
                    "一根线都没碰，拿到珍品。", "Take the treasure without touching a single tripwire.",
                    AchievementCategory.Special, 250000, 4);
                Register("ach_moonwatch_face_moon", "对月", "Facing the Moon",
                    "夜里在打开的圆顶下打倒望舒。", "Defeat Wangshu under the open dome at night.",
                    AchievementCategory.Special, 250000, 4);
            }

            if (MyriadRaidScene.Enabled)
            {
                Register("ach_myriad_here_again", "怎么又是这儿", "Here Again?",
                    "头一次绕回自己点亮的灯前。", "Complete your first circuit back to a lantern you lit.",
                    AchievementCategory.Special, 50000, 1);
                Register("ach_myriad_my_beat", "轮到我了", "My Beat",
                    "第一次自己敲鼓。", "Beat the drum yourself for the first time.",
                    AchievementCategory.Special, 50000, 1);
                Register("ach_myriad_special_delivery", "天上掉下来个我", "Special Delivery",
                    "第一次从井底掉回檐上。", "Fall from the Depths to the Rooftops for the first time.",
                    AchievementCategory.Special, 80000, 2);
                Register("ach_myriad_take_a_break", "让他歇会儿", "Take a Break",
                    "打倒掌鼓人。", "Defeat the Drumkeeper.",
                    AchievementCategory.Special, 150000, 3);
                Register("ach_myriad_room_for_everyone", "一人一间", "A Room for Everyone",
                    "走到万间的任意一种结局。", "Reach any ending in The Myriad.",
                    AchievementCategory.Special, 250000, 4);
                Register("ach_myriad_lights_on", "灯火", "Lights On",
                    "点亮楼模的 24 扇窗。", "Light all 24 windows on the model.",
                    AchievementCategory.Special, 500000, 5);
            }

            // ========== 终极成就 ==========
            Register("completionist", "成就收集者", "Completionist",
                "解锁所有成就", "Unlock all achievements",
                AchievementCategory.Ultimate, 5000000, 5);

            ModBehaviour.DevLog("[Achievement] 已注册 " + allAchievements.Count + " 个成就定义");
        }

        /// <summary>
        /// 注册单个成就（简化方法）
        /// </summary>
        private static void Register(string id, string nameCN, string nameEN, string descCN, string descEN,
            AchievementCategory category, long cashReward, int difficulty, bool isHidden = false)
        {
            if (allAchievements.ContainsKey(id))
            {
                ModBehaviour.DevLog("[Achievement] 成就ID重复: " + id);
                return;
            }
            allAchievements[id] = new BossRushAchievementDef(id, nameCN, nameEN, descCN, descEN, category, cashReward, difficulty, isHidden);
        }

        #endregion

        #region 核心功能

        /// <summary>
        /// 尝试解锁成就
        /// </summary>
        public static bool TryUnlock(string achievementId)
        {
            if (!EnsureDataLoaded()) return false;
            if (!allAchievements.TryGetValue(achievementId, out var achievement)) return false;
            if (unlockedAchievements.Contains(achievementId)) return false;

            unlockedAchievements.Add(achievementId);
            SaveData();

            ModBehaviour.DevLog("[Achievement] 成就解锁: " + achievement.nameCN + " (" + achievementId + ")");

            OnAchievementUnlocked?.Invoke(achievement);
            BossRushEventBus.Publish(new BossRushAchievementUnlockedEvent(achievement));

            if (achievementId != "completionist")
            {
                TryUnlockCompletionistIfReady();
            }

            return true;
        }

        /// <summary>
        /// 检查成就收集者成就（解锁所有其他成就后自动补发）。
        /// </summary>
        public static void CheckCompletionistAchievement()
        {
            if (!isInitialized) return;
            TryUnlockCompletionistIfReady();
        }

        private static void TryUnlockCompletionistIfReady()
        {
            if (unlockedAchievements.Contains("completionist")) return;
            if (!allAchievements.ContainsKey("completionist")) return;

            foreach (var achievement in allAchievements.Values)
            {
                if (achievement == null || achievement.id == "completionist")
                    continue;

                if (!unlockedAchievements.Contains(achievement.id))
                    return;
            }

            TryUnlock("completionist");
        }

        /// <summary>
        /// 检查成就是否已解锁
        /// </summary>
        public static bool IsUnlocked(string achievementId)
        {
            return unlockedAchievements.Contains(achievementId);
        }

        /// <summary>
        /// 检查奖励是否已领取
        /// </summary>
        public static bool IsRewardClaimed(string achievementId)
        {
            return claimedRewards.Contains(achievementId);
        }

        /// <summary>
        /// 领取成就奖励
        /// </summary>
        public static bool ClaimReward(string achievementId)
        {
            if (!EnsureDataLoaded()) return false;
            if (!allAchievements.TryGetValue(achievementId, out var achievement)) return false;
            if (!unlockedAchievements.Contains(achievementId)) return false;
            if (claimedRewards.Contains(achievementId)) return false;

            if (claimingReward) return false;
            claimingReward = true;
            try
            {
                if (rewardJournal == null) rewardJournal = new AchievementRewardJournal();
                long cash = achievement.reward == null ? 0 : achievement.reward.cashReward;
                if (!rewardJournal.TryPay(achievementId, cash, IsRewardClaimed)) return false;
                claimedRewards.Add(achievementId);
                try { SavesSystem.SaveGlobal(SAVE_KEY_CLAIMED, claimedRewards.ToList()); }
                catch { claimedRewards.Remove(achievementId); throw; }
                // 全局标记已成功；意向清理失败下次会按已领事实自动补清，不撤回奖励。
                try { rewardJournal.Complete(); }
                catch (Exception e) { ModBehaviour.DevLog("[Achievement] 待清领奖意向: " + e.Message); }
                try { OnRewardClaimed?.Invoke(achievement); }
                catch (Exception e) { ModBehaviour.DevLog("[Achievement] 领奖通知异常: " + e.Message); }
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.LogError("[Achievement] 领奖未完成，可在原存档槽重试: " + e.Message);
                return false;
            }
            finally { claimingReward = false; }
        }

        #endregion

        #region 查询功能

        public static List<BossRushAchievementDef> GetAllAchievements() => allAchievements.Values.ToList();

        public static List<BossRushAchievementDef> GetAchievementsByCategory(AchievementCategory category)
            => allAchievements.Values.Where(a => a.category == category).ToList();

        public static BossRushAchievementDef GetAchievement(string achievementId)
            => allAchievements.TryGetValue(achievementId, out var def) ? def : null;

        public static List<string> GetUnlockedAchievementIds() => unlockedAchievements.ToList();

        public static (int unlocked, int total) GetStats() => (unlockedAchievements.Count, allAchievements.Count);

        public static long GetTotalRewardCash() => allAchievements.Values.Sum(a => a.reward?.cashReward ?? 0);

        public static long GetClaimedRewardCash() => claimedRewards
            .Where(id => allAchievements.ContainsKey(id))
            .Sum(id => allAchievements[id].reward?.cashReward ?? 0);

        #endregion

        #region 存档功能

        public static void SaveData()
        {
            if (!dataLoaded) return;
            try
            {
                SavesSystem.SaveGlobal(SAVE_KEY_UNLOCKED, unlockedAchievements.ToList());
                SavesSystem.SaveGlobal(SAVE_KEY_CLAIMED, claimedRewards.ToList());
            }
            catch (Exception e)
            {
                ModBehaviour.LogError("[Achievement] 保存数据失败: " + e.Message);
            }
        }

        private static bool EnsureDataLoaded()
        {
            if (!isInitialized) return false;
            if (!dataLoaded) LoadData();
            return dataLoaded;
        }

        public static void LoadData()
        {
            dataLoaded = false;
            try
            {
                var unlockedList = SavesSystem.LoadGlobal<List<string>>(SAVE_KEY_UNLOCKED, new List<string>());
                var claimedList = SavesSystem.LoadGlobal<List<string>>(SAVE_KEY_CLAIMED, new List<string>());
                var unlocked = new HashSet<string>(unlockedList);
                var claimed = new HashSet<string>(claimedList);
                unlockedAchievements = unlocked;
                claimedRewards = claimed;
                dataLoaded = true;

                ModBehaviour.DevLog("[Achievement] 数据已加载 - 解锁: " + unlockedAchievements.Count + ", 领取: " + claimedRewards.Count);
            }
            catch (Exception e)
            {
                ModBehaviour.LogError("[Achievement] 未能完整读取成就，已暂停写入: " + e.Message);
            }
        }

        public static void ResetStaticCaches()
        {
            if (rewardJournal != null) { rewardJournal.Shutdown(); rewardJournal = null; }
            claimingReward = false;
            AchievementTracker.ForceSave();
            SaveData();
            dataLoaded = false;
            allAchievements.Clear();
            unlockedAchievements.Clear();
            claimedRewards.Clear();
            OnAchievementUnlocked = null;
            OnRewardClaimed = null;
            isInitialized = false;
        }

        #endregion

        #region 调试功能

        public static void DebugUnlockAll()
        {
            if (!EnsureDataLoaded()) return;
            foreach (var id in allAchievements.Keys)
                unlockedAchievements.Add(id);
            SaveData();
            ModBehaviour.DevLog("[Achievement] [DEBUG] 已解锁所有成就");
        }

        public static void DebugResetAll()
        {
            if (!EnsureDataLoaded()) return;
            unlockedAchievements.Clear();
            claimedRewards.Clear();
            SaveData();
            AchievementTracker.TotalBossKills = 0;
            AchievementTracker.TotalClears = 0;
            AchievementTracker.SaveStats();
            ModBehaviour.DevLog("[Achievement] [DEBUG] 已重置所有成就");
        }

        #endregion
    }
}
