// ============================================================================
// BestiaryLedgerRules.cs - 百兽志统计的记账规则（P1；纯函数、不引用 Unity，夹具 BestiaryRules 直接编它）
// ============================================================================
// 只改传进来的那份数据（BestiaryLedger 先 Clone 再交给这里，改完 Store），自己不碰存档层。
// 每个写入都先看上限：超了就拒（返回 false），不写出一份下次读不回来的档（上限与 BestiarySaveCodec.Validate 同一组常量）。
//   - 击杀：本体与岚染合计记在 Kills（旗帜门槛按合计），岚染另记 StormKills；两个「第一次打倒」各记各的：
//     本体记家族 id，岚染 / 岚化记 id + "_storm"（名册 2.4）。巢穴主、稀有另记当天小计，跨日滚进 Prev*（日报读）。
//   - 世界阶段只能 0 → 1；没有写回 0 的方法（StormSurgeIrreversibleGuard 盯着）。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal static class BestiaryLedgerRules
    {
        /// <summary>岚染 / 岚化那份「第一次打倒」的后缀。</summary>
        internal const string StormSuffix = "_storm";

        /// <summary>「第一次打倒」的记账键：本体是家族 id，岚染 / 岚化加后缀。</summary>
        internal static string FirstKillKey(string familyId, bool storm)
        {
            return storm ? familyId + StormSuffix : familyId;
        }

        /// <summary>
        /// 记一只百兽志成员（口径见 BestiaryLedger.CollectKill：主角或伙伴打倒，或打中过后被补刀）。day 是日报期号（BestiaryLedger.ReportDay；-1 表示读不到，不动当天小计）。
        /// 返回 false 表示没记（参数不对或撞上限），调用方不 Store。
        /// first 为 false 时只加数、不写「第一次打倒」（联机队友收房主分来的击杀：那一次的掉落没按他的首杀算）。
        /// </summary>
        internal static bool RecordKill(BestiarySaveData d, string familyId, bool storm, BestiarySlot slot, int day, bool first = true)
        {
            if (d == null || !BestiarySaveCodec.ValidKey(familyId)) return false;
            string firstKey = FirstKillKey(familyId, storm);
            if (!BestiarySaveCodec.ValidKey(firstKey)) return false;
            if (!d.Kills.ContainsKey(familyId) && d.Kills.Count >= BestiarySaveCodec.MaxKeys) return false;
            if (storm && !d.StormKills.ContainsKey(familyId) && d.StormKills.Count >= BestiarySaveCodec.MaxKeys) return false;
            if (first && !d.FirstKills.Contains(firstKey) && d.FirstKills.Count >= BestiarySaveCodec.MaxKeys) return false;

            d.Kills[familyId] = Increment(Get(d.Kills, familyId));
            if (storm) d.StormKills[familyId] = Increment(Get(d.StormKills, familyId));
            if (first) d.FirstKills.Add(firstKey);
            if (day >= 0 && (slot == BestiarySlot.Lair || slot == BestiarySlot.Rare))
            {
                RollDay(d, day);
                if (slot == BestiarySlot.Lair) d.TallyLair = Increment(d.TallyLair);
                else d.TallyRare = Increment(d.TallyRare);
            }
            return true;
        }

        /// <summary>当天小计换日：往后翻一天（或几天）把旧小计滚进 Prev*；日子倒退（换档 / 读旧档）只清当天、不动 Prev*。</summary>
        internal static void RollDay(BestiarySaveData d, int day)
        {
            if (d == null || day < 0 || d.TallyDay == day) return;
            if (d.TallyDay >= 0 && day > d.TallyDay)
            {
                d.PrevDay = d.TallyDay;
                d.PrevLair = d.TallyLair;
                d.PrevRare = d.TallyRare;
            }
            d.TallyDay = day;
            d.TallyLair = 0;
            d.TallyRare = 0;
        }

        /// <summary>
        /// 日报读「昨天」的巢穴主 / 稀有小计：昨天还挂在当天格子里（今天没打过）就读当天格子，否则读 Prev*。不改数据。
        /// </summary>
        internal static void YesterdayTally(BestiarySaveData d, int today, out int lair, out int rare)
        {
            lair = 0;
            rare = 0;
            if (d == null || today < 1) return;
            int yesterday = today - 1;
            if (d.TallyDay == yesterday) { lair = d.TallyLair; rare = d.TallyRare; return; }
            if (d.TallyDay == today && d.PrevDay == yesterday) { lair = d.PrevLair; rare = d.PrevRare; }
        }

        internal static int Kills(BestiarySaveData d, string familyId)
        {
            return d == null || familyId == null ? 0 : Get(d.Kills, familyId);
        }

        internal static int StormKills(BestiarySaveData d, string familyId)
        {
            return d == null || familyId == null ? 0 : Get(d.StormKills, familyId);
        }

        /// <summary>见过它掉的这件物品。已经记过返回 false。</summary>
        internal static bool RecordSeenDrop(BestiarySaveData d, string familyId, int typeId)
        {
            if (d == null || !BestiarySaveCodec.ValidKey(familyId) || typeId <= 0) return false;
            List<int> drops;
            if (!d.SeenDrops.TryGetValue(familyId, out drops) || drops == null)
            {
                if (d.SeenDrops.Count >= BestiarySaveCodec.MaxKeys) return false;
                drops = new List<int>();
                d.SeenDrops[familyId] = drops;
            }
            if (drops.Contains(typeId) || drops.Count >= BestiarySaveCodec.MaxDropsPerFamily) return false;
            drops.Add(typeId);
            return true;
        }

        /// <summary>往字符串集合里加一个键（旗帜已发、已发现巢穴）。已有或撞上限返回 false。</summary>
        internal static bool AddKey(HashSet<string> set, string key)
        {
            if (set == null || !BestiarySaveCodec.ValidKey(key) || set.Contains(key) || set.Count >= BestiarySaveCodec.MaxKeys) return false;
            return set.Add(key);
        }

        /// <summary>往物品编号集合里加一个（见过的材料、录入过的蓝图）。已有或撞上限返回 false。</summary>
        internal static bool AddId(HashSet<int> set, int typeId)
        {
            if (set == null || typeId <= 0 || set.Contains(typeId) || set.Count >= BestiarySaveCodec.MaxIds) return false;
            return set.Add(typeId);
        }

        /// <summary>这只地图版 Boss 今天发过专属掉落没有。</summary>
        internal static bool MapBossRewardedOn(BestiarySaveData d, string bossId, int day)
        {
            int last;
            return d != null && bossId != null && day >= 0 && d.MapBossRewardDay.TryGetValue(bossId, out last) && last == day;
        }

        /// <summary>记下今天成功发了专属掉落（掷了没出不调）。同一天第二次返回 false。</summary>
        internal static bool RecordMapBossReward(BestiarySaveData d, string bossId, int day)
        {
            if (!CanRecordMapBossReward(d, bossId, day)) return false;
            d.MapBossRewardDay[bossId] = day;
            return true;
        }

        internal static bool CanRecordMapBossReward(BestiarySaveData d, string bossId, int day)
        {
            return d != null && BestiarySaveCodec.ValidKey(bossId) && day >= 0 && !MapBossRewardedOn(d, bossId, day)
                && (d.MapBossRewardDay.ContainsKey(bossId) || d.MapBossRewardDay.Count < BestiarySaveCodec.MaxKeys);
        }

        /// <summary>世界阶段 0 → 1。已经是 1、参数不对都返回 false。没有反方向的方法。</summary>
        internal static bool FlipWorldStage(StormSurgeSaveData s, int day, string scene)
        {
            if (s == null || s.WorldStage != 0) return false;
            if (string.IsNullOrEmpty(scene) || scene.Length > BestiarySaveCodec.MaxKeyLength * 2) return false;
            s.WorldStage = 1;
            s.FlipDay = day >= 0 ? day : -1;
            s.FlipScene = scene;
            return true;
        }

        private static int Get(Dictionary<string, int> map, string key)
        {
            int value;
            return map.TryGetValue(key, out value) ? value : 0;
        }

        /// <summary>计数加一，到 int 上限就停（不回绕成负数，否则下次读档整份进写屏障）。</summary>
        private static int Increment(int value)
        {
            return value < int.MaxValue ? value + 1 : value;
        }
    }
}
