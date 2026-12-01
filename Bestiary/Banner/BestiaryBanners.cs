// ============================================================================
// BestiaryBanners.cs - 百兽志旗帜的运行时（计划 6.5：点亮判定、加成、旗帜物品、NPC 最爱礼物）
// ============================================================================
// owner：BestiaryRuntimeModule（Tick 每秒转一次、OnDestroy 清静态）。本类不订事件、不挂组件、不做运行时查找。
// 点亮：每秒比一次 BestiaryLedger.Data 的引用（每次记账都换新引用），变了才按 89 面旗重算点亮集合；
//   门槛与档位只看纯判据 BestiaryBannerRules（本体 + 岚染合计击杀）。受击时只查这张集合，O(1)、不分配。
// 加成：DamageReceiver.Hurt 前缀（Patches/Combat/ModeHFriendlyFireReceiverPatch）里一行转进 Apply，招式伤害在
//   BestiaryEcologyAbilityEffects.HitOne 里乘 TakenScale；不另加 Harmony 补丁。只算主角本人。
// 发旗：点亮了、存档里没记「已发」的，在基地或百兽志出击里每秒发一面：先造出物品，再 BestiaryLedger.MarkBannerIssued，
//   记不上（写屏障 / 读不动）就销毁这件、不发，等存档引用变了再试；记上了先进背包，背包放不下进仓库（出击中进官方缓冲区）。
// 礼物：叮当、羽织的 INPCGiftConfig.PositiveItems（NPCGiftSystem 判喜好、算好感、心意簿都读它）里补上各自最爱的旗，
//   已有的键不覆盖；模块销毁时撤掉自己补的。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryBanners
    {
        private const string LogPrefix = "[Bestiary][Banner] ";

        /// <summary>89 面旗对应的家族 id 与门槛（首次用到时按 BestiaryItemIds 的旗帜顺序建一次）。</summary>
        private static string[] families;
        private static int[] thresholds;

        private static readonly HashSet<string> lit = new HashSet<string>(StringComparer.Ordinal);
        private static bool armed;
        /// <summary>上次重算时的存档引用；引用没变就不重算。</summary>
        private static BestiarySaveData seen;
        /// <summary>有点亮了还没发的旗。</summary>
        private static bool pending;
        /// <summary>在这份存档引用上发旗失败过：引用变了才再试，不每秒反复造物品。</summary>
        private static BestiarySaveData blockedOn;

        private static bool giftsRegistered;
        private static readonly List<int> addedDingdang = new List<int>();
        private static readonly List<int> addedYuZhi = new List<int>();

        /// <summary>至少点亮了一面：受击前缀与招式伤害先读它早返。</summary>
        internal static bool IsArmed { get { return armed; } }

        /// <summary>这个家族的旗点亮了没有（岚染、岚化巢穴主与本体共用，成员身上记的就是本体 id）。</summary>
        internal static bool IsLit(string familyId)
        {
            return armed && familyId != null && lit.Contains(familyId);
        }

        /// <summary>家族的击杀门槛；不发旗帜的家族为 0。</summary>
        internal static int ThresholdOf(string familyId)
        {
            if (string.IsNullOrEmpty(familyId) || BestiaryItemIds.Banner(familyId) == 0) return 0;
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            BestiaryFamily family = catalog != null ? catalog.Family(familyId) : null;
            return BestiaryBannerRules.Threshold(BestiaryBannerRules.TierOf(familyId, family != null, family != null ? family.Slot : BestiarySlot.Common));
        }

        /// <summary>页签「旗帜」一行的值（只读）。</summary>
        internal static string ProgressLine(string familyId, int combinedKills, bool zh)
        {
            return BestiaryBannerRules.ProgressText(combinedKills, ThresholdOf(familyId), zh);
        }

        // ---------------- 每秒 ----------------

        /// <summary>由 BestiaryRuntimeModule.Tick 每秒调一次；canIssue = 在基地或百兽志出击里（别的模式占着地图时不发）。</summary>
        internal static void Tick(bool canIssue)
        {
            try
            {
                if (!giftsRegistered) RegisterGifts();
                BestiarySaveData d = BestiaryLedger.Data;
                if (!ReferenceEquals(d, seen))
                {
                    seen = d;
                    Rebuild(d);
                }
                if (canIssue && pending && d != null && !ReferenceEquals(d, blockedOn)) IssueOne(d);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 每秒更新失败: " + e.Message);
            }
        }

        private static void EnsureFamilies()
        {
            if (families != null) return;
            var ids = new string[BestiaryItemIds.BannerCount];
            var limits = new int[BestiaryItemIds.BannerCount];
            for (int i = 0; i < ids.Length; i++)
            {
                string key = BestiaryItemIds.Key(BestiaryItemIds.BannerFirst + i);
                ids[i] = key != null && key.StartsWith("Banner_", StringComparison.Ordinal) ? key.Substring("Banner_".Length) : null;
                limits[i] = ThresholdOf(ids[i]);
            }
            families = ids;
            thresholds = limits;
        }

        private static void Rebuild(BestiarySaveData d)
        {
            lit.Clear();
            pending = false;
            if (d != null)
            {
                EnsureFamilies();
                for (int i = 0; i < families.Length; i++)
                {
                    string id = families[i];
                    if (id == null) continue;
                    int kills = BestiaryLedgerRules.Kills(d, id);
                    if (!BestiaryBannerRules.IsLit(kills, thresholds[i])) continue;
                    lit.Add(id);
                    if (BestiaryBannerRules.ShouldIssue(kills, thresholds[i], d.BannersIssued.Contains(id))) pending = true;
                }
            }
            armed = lit.Count > 0;
        }

        /// <summary>发一面：先造物品，记上「已发」才交给玩家；记不上就销毁、不发。一秒最多一面（补发时一面一句提示）。</summary>
        private static void IssueOne(BestiarySaveData d)
        {
            LevelManager level = LevelManager.Instance;
            CharacterMainControl main = level != null ? level.MainCharacter : null;
            if (main == null || main.Health == null || main.Health.IsDead) return;
            for (int i = 0; i < families.Length; i++)
            {
                string id = families[i];
                if (id == null || !BestiaryBannerRules.ShouldIssue(BestiaryLedgerRules.Kills(d, id), thresholds[i], d.BannersIssued.Contains(id))) continue;
                int typeId = BestiaryItemIds.BannerFirst + i;
                Item item = null;
                try
                {
                    if (BossRushDynamicItemRegistry.EnsureRegistered(typeId)) item = ItemAssetsCollection.InstantiateSync(typeId);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 造旗帜失败 " + typeId + ": " + e.Message);
                    item = null;
                }
                if (item == null)
                {
                    blockedOn = d;
                    return;
                }
                if (!BestiaryLedger.MarkBannerIssued(id))
                {
                    Discard(item);
                    blockedOn = d;
                    Debug.LogWarning(LogPrefix + "旗帜没记上存档，这次不发 family=" + id + " err=" + BestiaryLedger.LastError);
                    return;
                }
                Deliver(item, id);
                return;
            }
            pending = false;
        }

        private static void Deliver(Item item, string familyId)
        {
            bool stored = false;
            try
            {
                if (!ItemUtilities.SendToPlayerCharacter(item, false))
                {
                    ItemUtilities.SendToPlayerStorage(item, false);
                    stored = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "旗帜交给玩家失败 family=" + familyId + ": " + e.Message);
                return;
            }
#if BOSSRUSH_DEV
            DevIssued++;
            DevLastIssued = familyId;
            DevLastStored = stored;
#endif
            try
            {
                string format = LocalizationHelper.GetLocalizedText(stored ? BestiaryLocalization.NoticeBannerStored : BestiaryLocalization.NoticeBannerEarned);
                Duckov.UI.NotificationText.Push(string.Format(format, item.DisplayName));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 旗帜提示失败: " + e.Message);
            }
            BestiaryHitFeel.PlayUi();
        }

        private static void Discard(Item item)
        {
            try { item.DestroyTree(); }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "[WARNING] 销毁没发出去的旗帜失败: " + e.Message); }
        }

        // ---------------- 加成（受击热路径：不分配、不写日志） ----------------

        /// <summary>
        /// DamageReceiver.Hurt 前缀里调：主角打点亮了的家族乘 1.15，点亮了的家族打主角乘 0.9。别的组合原样放行。
        /// </summary>
        internal static void Apply(DamageReceiver receiver, ref DamageInfo info)
        {
            if (!armed || ReferenceEquals(receiver, null) || !(info.damageValue > 0f)) return;
            try
            {
                CharacterMainControl from = info.fromCharacter;
                if (from == null) return;
                if (from.IsMainCharacter)
                {
                    Health health = receiver.health;
                    CharacterMainControl victim = health != null ? health.TryGetCharacter() : null;
                    BestiaryMember member = victim != null ? victim.GetComponent<BestiaryMember>() : null;
                    if (member != null) info.damageValue *= BestiaryBannerRules.DealtScale(true, IsLit(member.FamilyId));
                }
                else if (receiver.IsMainCharacter)
                {
                    BestiaryMember member = from.GetComponent<BestiaryMember>();
                    if (member != null) info.damageValue *= BestiaryBannerRules.TakenScale(true, IsLit(member.FamilyId));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 加成判定失败，按原伤害: " + e.Message);
            }
        }

        /// <summary>招式打主角时的倍率（BestiaryEcologyAbilityEffects.HitOne 在算出伤害后乘它）。</summary>
        internal static float TakenScale(CharacterMainControl source)
        {
            if (!armed || source == null) return 1f;
            BestiaryMember member = source.GetComponent<BestiaryMember>();
            return member != null ? BestiaryBannerRules.TakenScale(true, IsLit(member.FamilyId)) : 1f;
        }

        // ---------------- 礼物 ----------------

        /// <summary>两位的礼物配置都登记进好感系统后补一次；还没登记的下一秒再看。</summary>
        private static void RegisterGifts()
        {
            INPCGiftConfig dingdang = AffinityManager.GetNPCConfig(BestiaryBannerRules.DingdangNpcId) as INPCGiftConfig;
            INPCGiftConfig yuZhi = AffinityManager.GetNPCConfig(BestiaryBannerRules.YuZhiNpcId) as INPCGiftConfig;
            if (dingdang == null || yuZhi == null) return;
            EnsureFamilies();
            for (int i = 0; i < families.Length; i++)
            {
                BestiaryBannerGiftee who = BestiaryBannerRules.GifteeOf(families[i]);
                int typeId = BestiaryItemIds.BannerFirst + i;
                if ((who & BestiaryBannerGiftee.Dingdang) != 0) AddLiked(dingdang, typeId, addedDingdang);
                if ((who & BestiaryBannerGiftee.YuZhi) != 0) AddLiked(yuZhi, typeId, addedYuZhi);
            }
            giftsRegistered = true;
        }

        private static void AddLiked(INPCGiftConfig config, int typeId, List<int> added)
        {
            Dictionary<int, int> liked = config.PositiveItems;
            if (liked == null || liked.ContainsKey(typeId)) return;
            if (config.NegativeItems != null && config.NegativeItems.ContainsKey(typeId)) return;
            liked[typeId] = BestiaryBannerRules.GiftAffinity;
            added.Add(typeId);
        }

        private static void RemoveLiked(string npcId, List<int> added)
        {
            try
            {
                INPCGiftConfig config = AffinityManager.GetNPCConfig(npcId) as INPCGiftConfig;
                Dictionary<int, int> liked = config != null ? config.PositiveItems : null;
                if (liked != null)
                {
                    for (int i = 0; i < added.Count; i++)
                    {
                        int value;
                        if (liked.TryGetValue(added[i], out value) && value == BestiaryBannerRules.GiftAffinity) liked.Remove(added[i]);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 撤回礼物登记失败 " + npcId + ": " + e.Message);
            }
            added.Clear();
        }

        internal static void ResetStaticCaches()
        {
            RemoveLiked(BestiaryBannerRules.DingdangNpcId, addedDingdang);
            RemoveLiked(BestiaryBannerRules.YuZhiNpcId, addedYuZhi);
            giftsRegistered = false;
            lit.Clear();
            armed = false;
            seen = null;
            blockedOn = null;
            pending = false;
            families = null;
            thresholds = null;
#if BOSSRUSH_DEV
            DevIssued = 0;
            DevLastIssued = null;
            DevLastStored = false;
#endif
        }

#if BOSSRUSH_DEV
        /// <summary>F3：本次运行发出去几面、最后一面是哪个家族、是否进了仓库。</summary>
        internal static int DevIssued;
        internal static string DevLastIssued;
        internal static bool DevLastStored;

        internal static bool DevGiftsRegistered { get { return giftsRegistered; } }

        /// <summary>F3：下一次 Tick 前强制按当前存档重算（还原存档后立即生效，不等引用比较）。</summary>
        internal static void DevInvalidate()
        {
            seen = null;
            blockedOn = null;
        }
#endif
    }
}
