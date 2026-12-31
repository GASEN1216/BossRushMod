// ============================================================================
// PetNestBond.cs - 崽跟你有多亲，以及它记得的事
// ============================================================================
// 亲近不给数值，只改它怎么待你：认生的躲着看你，熟了会应声，亲近了贴着你睡、给你叼东西，离不开的见你就扑过来。
//   - 分数与「记得的事」的规则都在 PetNestMemories（纯逻辑，夹具直接编）：一起出门 3 分、自己出门 1 分，各封顶 40 趟；
//     记得的事按类配额（Boss 2 条、地方 3 条、自己出门 1 条，其余一次性的各一条）。点它的立绘时随口说一件；
//   - 每天（游戏日）回到家最多送一次小东西，第一次一定是它自己的碎蛋壳。都是原版不值钱的小物件，不影响经济；
//     2026-12-09 起一半按性子、一半按元素（PetNestQuirks），单价都在 10–515；
//   - 写档走遗种巢既有事务，战斗里只入队。SCHEMA+：旧档缺字段即 0 / 空。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class PetNestBond
    {
        internal const int StageShy = PetNestMemories.StageShy;
        internal const int StageFamiliar = PetNestMemories.StageFamiliar;
        internal const int StageClose = PetNestMemories.StageClose;
        internal const int StageInseparable = PetNestMemories.StageInseparable;

        internal const string MemoryBoss = PetNestMemories.Boss;
        internal const string MemoryDowned = PetNestMemories.Downed;
        internal const string MemoryGift = PetNestMemories.Gift;
        internal const string MemoryPlace = PetNestMemories.Place;
        internal const string MemorySleep = PetNestMemories.Sleep;
        internal const string MemoryRescue = PetNestMemories.Rescue;
        internal const string MemoryMyriadLoop = "myriad-loop";
        internal const string MemoryMyriadJump = "myriad-jump";

        /// <summary>官方物品编号（游戏内物品表核对过）：碎蛋壳。</summary>
        private const int EggshellTypeId = 1083;

        #region 亲近程度

        internal static int Points(PetNestPetRecord pet)
        {
            return PetNestMemories.Points(pet);
        }

        internal static int Stage(PetNestPetRecord pet)
        {
            return PetNestMemories.Stage(pet);
        }

        internal static string Describe(PetNestPetRecord pet)
        {
            switch (Stage(pet))
            {
                case StageFamiliar: return L10n.T("熟了", "Used to you");
                case StageClose: return L10n.T("很亲你", "Fond of you");
                case StageInseparable: return L10n.T("离不开你", "Never leaves your side");
                default: return L10n.T("有点认生", "Still shy");
            }
        }

        /// <summary>出壳到现在一起过了几天（现实日期，当天算第 1 天）；旧档没有出壳时间返回 0。</summary>
        internal static int DaysTogether(PetNestPetRecord pet)
        {
            if (pet == null || pet.birthTicks <= 0) return 0;
            double days = (DateTime.UtcNow - new DateTime(pet.birthTicks, DateTimeKind.Utc)).TotalDays;
            return days < 0d || days > 36500d ? 0 : (int)days + 1;
        }

        /// <summary>已经开着事务时直接加。</summary>
        internal static void Add(PetNestPetRecord pet, int points)
        {
            PetNestMemories.AddBond(pet, points);
        }

        /// <summary>这件事它记过没有：一次性的事先问一句，省掉一次事务。</summary>
        internal static bool Knows(string petId, string memory)
        {
            return PetNestMemories.Knows(PetNestService.TryGetPet(petId), memory);
        }

        /// <summary>这一类里记过这个对象没有（地方按场景算）。</summary>
        internal static bool Knows(string petId, string memory, string subject)
        {
            return PetNestMemories.Knows(PetNestService.TryGetPet(petId), memory, subject);
        }

        /// <summary>更亲一点；顺便记下一件事（一次性的只记第一次，Boss 与地方按对象算、满了换最新的）。</summary>
        internal static bool Grow(string petId, int points, string memory = null, string subject = null)
        {
            string error;
            if (string.IsNullOrEmpty(petId) || !PetNestPersistenceAccess.BeginTransaction(out error)) return false;
            try
            {
                PetNestPetRecord pet = PetNestService.TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                Add(pet, points);
                if (memory != null) PetNestMemories.Note(pet, memory, subject);
                return PetNestService.StageCommit();
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 记录亲近失败: " + e.Message);
                return false;
            }
        }

        #endregion

        #region 记得的事

        /// <summary>它记得的一件事，按 turn 轮着说；总有一句（出壳那天）。</summary>
        internal static string Recall(PetNestPetRecord pet, int turn)
        {
            if (pet == null) return string.Empty;
            List<string> lines = new List<string>();
            if (pet.birthTicks > 0)
                lines.Add(Date(pet.birthTicks) + L10n.T("出壳，第一眼看见的是你", ": hatched, and saw you first"));
            if (!string.IsNullOrEmpty(pet.memories))
            {
                string[] kept = pet.memories.Split(';');
                for (int i = 0; i < kept.Length; i++)
                {
                    string line = DescribeMemory(kept[i]);
                    if (line != null) lines.Add(line);
                }
            }
            int together = PetNestMemories.TogetherTripsShown(pet);
            if (together > 0)
                lines.Add(L10n.T("你们一起出过 " + together + " 趟门", "You've been out together " + together + " times"));
            if (pet.expeditionCount > 0)
                lines.Add(L10n.T("它自己出过 " + pet.expeditionCount + " 趟门", "It's been out on its own " + pet.expeditionCount + " times"));
            return lines.Count == 0 ? string.Empty : lines[Mathf.Abs(turn) % lines.Count];
        }

        private static string DescribeMemory(string raw)
        {
            string[] part = raw.Split('|');
            long ticks;
            if (part.Length != 3 || !long.TryParse(part[2], out ticks)) return null;
            string date = Date(ticks);
            if (part[0] == MemoryBoss)
            {
                PetNestLineageInfo boss;
                if (!PetNestLineageCatalog.TryGet(part[1], out boss) || boss == null) return null;
                return date + L10n.T("，你们一起放倒了" + boss.DisplayName, ": you took down " + boss.DisplayName + " together");
            }
            switch (part[0])
            {
                case MemoryMyriadLoop:
                    return date + " " + L10n.T("又见那盏灯", "That Lantern Again") + "\n"
                        + L10n.T("我还没认出来，它已经在灯底下闻自己的脚印了。", "Before I knew where we were, it was sniffing its own tracks under the lantern.");
                case MemoryMyriadJump:
                    return date + " " + L10n.T("抱紧了", "Hold Tight") + "\n"
                        + L10n.T("往下跳的时候它抱住我的脚。踩上瓦片好一阵了，才肯松开。", "It clung to my foot all the way down. We were back on the tiles a good while before it let go.");
                case PetNestMemories.Downed:
                    return date + L10n.T("，它第一次趴下，你等到它站起来", ": it went down, and you waited for it");
                case PetNestMemories.Gift:
                    return date + L10n.T("，它把自己的蛋壳送给了你", ": it gave you its own eggshell");
                case PetNestMemories.Place:
                {
                    string map = PetNestLookups.PlaceName(part[1]);
                    return string.IsNullOrEmpty(map) ? null : date + L10n.T("，你第一次带它去了" + map, ": you took it to " + map + " for the first time");
                }
                case PetNestMemories.Trip:
                    return DescribeTrip(date, part[1]);
                case PetNestMemories.Sleep:
                    return date + L10n.T("，它第一次在外面挨着你睡着了", ": it fell asleep next to you out there");
                case PetNestMemories.Rescue:
                    return date + L10n.T("，你快撑不住的时候，它替你放倒了一个", ": when you were about to drop, it took one down for you");
                case PetNestMemories.Grown:
                    return date + L10n.T("，它长成了", ": it grew up");
                case PetNestMemories.Bonded:
                    return date + L10n.T("，它开始离不开你了", ": it started following you everywhere");
                default:
                    return null;
            }
        }

        /// <summary>「它自己去了风暴海域，叼回来一个贝壳」；对象是「目的地,物品编号」。</summary>
        private static string DescribeTrip(string date, string subject)
        {
            string[] trip = subject.Split(',');
            string where = trip.Length > 0 ? PetNestLookups.DestinationName(trip[0]) : null;
            if (string.IsNullOrEmpty(where)) return null;
            if (trip[0] == "moonwatch")
                return date + L10n.T("，它去了望月川，在坝顶看见一只吊着的大月亮", ", it went to Moonwatch Vale and saw a huge moon hanging above the dam crest");
            int typeId;
            string what = trip.Length > 1 && int.TryParse(trip[1], out typeId) ? PetNestLookups.ItemName(typeId) : null;
            return string.IsNullOrEmpty(what)
                ? date + L10n.T("，它自己去了" + where, ": it went to " + where + " on its own")
                : date + L10n.T("，它自己去了" + where + "，叼回来一个" + what, ": it went to " + where + " on its own and brought back " + what);
        }

        private static string Date(long utcTicks)
        {
            if (utcTicks <= 0 || utcTicks > DateTime.MaxValue.Ticks) return string.Empty;
            DateTime day = new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime();
            return L10n.T(day.Month + " 月 " + day.Day + " 日", day.Month + "/" + day.Day);
        }

        #endregion

        #region 送你的小东西

        /// <summary>
        /// 回到家，够亲、今天还没送过才会送礼。礼物成功落地后才提交当天记录。
        /// 送了返回 true。
        /// </summary>
        internal static bool TryLeaveGift(string petId, Vector3 at)
        {
            long today = PetNestService.SoulFeedDayStamp();
            PetNestPetRecord live = PetNestService.TryGetPet(petId);
            if (live == null || today <= 0L || live.lastGiftDay == today || Stage(live) < StageClose) return false;
            bool first = live.lastGiftDay == 0L;
            // 12-16 起的生日活动周：今年这个存档第一次送礼换成一整块生日蛋糕（每存档每年一次，BirthdayCalendar）。
            bool birthdayCake = !first && BirthdayCalendar.PetCakeDue;
            int typeId = first ? EggshellTypeId : birthdayCake ? BossRushItemIds.BirthdayCake : PickGift(live.personalityId, PetNestQuirks.Of(live.lineageKey));
            Item gift = null;
            string error;
            if (!PetNestPersistenceAccess.BeginTransaction(out error)) return false;
            bool accepted = false;
            try
            {
                if (ItemAssetsCollection.GetPrefab(typeId) != null) gift = ItemAssetsCollection.InstantiateSync(typeId);
                PetNestPetRecord pet = PetNestService.TryGetPet(petId);
                if (gift == null || pet == null) return false;
                if (gift.Drop(at, true, Vector3.up, 20f) == null) return false;
                pet.lastGiftDay = today;
                if (first) PetNestMemories.Note(pet, MemoryGift, typeId.ToString());
                accepted = PetNestService.StageCommit();
                if (!accepted) return false;
                if (birthdayCake) BirthdayCalendar.MarkPetCakeGiven();
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 送小东西失败: " + e.Message);
                return false;
            }
            finally
            {
                if (!accepted)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    // 官方 Item.OnDestroy 会一并释放已经创建的拾取体。
                    if (gift != null) UnityEngine.Object.Destroy(gift.gameObject);
                }
            }
        }

        // 原版小物件，单价 10–515：一半看性子，一半看它是什么系的（编号与价值 2026-12-09 离线读 resources.assets 核过）。
        private static int PickGift(string personalityId, PetNestQuirk quirk)
        {
            if (quirk != PetNestQuirk.Plain && UnityEngine.Random.value < 0.5f)
            {
                bool first = UnityEngine.Random.value < 0.5f;
                switch (quirk)
                {
                    // 冰：雪球 10、虚化的羽毛 200
                    case PetNestQuirk.Frost: return first ? 1351 : 368;
                    // 火：木棍 10、报纸 347
                    case PetNestQuirk.Ember: return first ? 365 : 116;
                    // 电：电线 150、R6 电池 194
                    case PetNestQuirk.Spark: return first ? 337 : 8;
                    // 毒：蚯蚓 212、胶带 84
                    case PetNestQuirk.Toxic: return first ? 1134 : 765;
                    // 幽灵：虚化的羽毛 200、杯子 177
                    case PetNestQuirk.Ghost: return first ? 368 : 131;
                    // 空间：小石头 10、虚化的羽毛 200
                    case PetNestQuirk.Space: return first ? 932 : 368;
                }
            }
            switch (personalityId)
            {
                // 莽撞：小石头、木棍、蚯蚓
                case PetNestTuning.PersonalityReckless: return Pick(932, 365, 1134);
                // 谨慎：贝壳、杯子、鸭蛋
                case PetNestTuning.PersonalityCautious: return Pick(1646, 131, 84);
                // 懒散：棒棒糖、苹果、蛋糕
                case PetNestTuning.PersonalityLazy: return Pick(1181, 888, 132);
                // 忠诚：贝壳、红金鱼、苹果
                case PetNestTuning.PersonalityLoyal: return Pick(1646, 1119, 888);
                default: return Pick(932, 1646, 1181);
            }
        }

        private static int Pick(int a, int b, int c)
        {
            int roll = UnityEngine.Random.Range(0, 3);
            return roll == 0 ? a : roll == 1 ? b : c;
        }

        #endregion
    }
}
