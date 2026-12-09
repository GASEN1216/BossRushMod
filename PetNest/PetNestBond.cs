// ============================================================================
// PetNestBond.cs - 崽跟你有多亲，以及它记得的事
// ============================================================================
// 亲近不给数值，只改它怎么待你：认生的躲着看你，熟了会应声，亲近了贴着你睡、给你叼东西，离不开的见你就扑过来。
//   - 分数 = 存档里的 bond + 一起出过的门（careerCount，封顶 40 趟），所以老档里带久了的崽一上来就亲；
//   - 记得的事最多 6 条：第一次一起放倒的 Boss、第一次趴下、第一次送你的东西。点它的立绘时随口说一件；
//   - 每天（游戏日）回到家最多送一次小东西，第一次一定是它自己的碎蛋壳。都是原版不值钱的小物件，不影响经济；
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
        internal const int StageShy = 0;
        internal const int StageFamiliar = 1;
        internal const int StageClose = 2;
        internal const int StageInseparable = 3;

        internal const string MemoryBoss = "boss";
        internal const string MemoryDowned = "downed";
        internal const string MemoryGift = "gift";

        private const int MaxMemories = 6;
        private const int PointsPerTrip = 3;
        private const int CountedTrips = 40;

        /// <summary>官方物品编号（游戏内物品表核对过）：碎蛋壳。</summary>
        private const int EggshellTypeId = 1083;

        #region 亲近程度

        internal static int Points(PetNestPetRecord pet)
        {
            return pet == null ? 0 : pet.bond + Mathf.Clamp(pet.careerCount, 0, CountedTrips) * PointsPerTrip;
        }

        internal static int Stage(PetNestPetRecord pet)
        {
            int points = Points(pet);
            return points >= 120 ? StageInseparable : points >= 45 ? StageClose : points >= 12 ? StageFamiliar : StageShy;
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
            pet.bond = Mathf.Clamp(pet.bond + points, 0, 9999);
        }

        /// <summary>更亲一点；顺便记下一件事（同一类只记第一次，Boss 按名字算）。</summary>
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
                if (memory != null) Remember(pet, memory, subject);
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

        // 存成一行：类别|对象|UTC ticks，多条用分号隔开。对象只会是血脉 key 或物品编号，不含这两个符号。
        private static void Remember(PetNestPetRecord pet, string memory, string subject)
        {
            string head = memory + "|" + (memory == MemoryBoss ? subject + "|" : string.Empty);
            string line = memory + "|" + subject + "|" + DateTime.UtcNow.Ticks;
            if (string.IsNullOrEmpty(pet.memories))
            {
                pet.memories = line;
                return;
            }
            string[] kept = pet.memories.Split(';');
            if (kept.Length >= MaxMemories) return;
            for (int i = 0; i < kept.Length; i++)
                if (kept[i].StartsWith(head, StringComparison.Ordinal)) return;
            pet.memories += ";" + line;
        }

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
            if (pet.careerCount > 0)
                lines.Add(L10n.T("你们一起出过 " + pet.careerCount + " 趟门", "You've been out together " + pet.careerCount + " times"));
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
            if (part[0] == MemoryDowned)
                return date + L10n.T("，它第一次趴下，你等到它站起来", ": it went down, and you waited for it");
            if (part[0] == MemoryGift)
                return date + L10n.T("，它把自己的蛋壳送给了你", ": it gave you its own eggshell");
            return null;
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
        /// 回到家，它要不要送你点什么：够亲、今天还没送过才会。先记档再放东西，放在 at 这个位置。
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
            int typeId = first ? EggshellTypeId : birthdayCake ? BossRushItemIds.BirthdayCake : PickGift(live.personalityId);
            Item gift = null;
            string error;
            if (!PetNestPersistenceAccess.BeginTransaction(out error)) return false;
            bool accepted = false;
            try
            {
                if (ItemAssetsCollection.GetPrefab(typeId) != null) gift = ItemAssetsCollection.InstantiateSync(typeId);
                PetNestPetRecord pet = PetNestService.TryGetPet(petId);
                if (gift == null || pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                pet.lastGiftDay = today;
                if (first) Remember(pet, MemoryGift, typeId.ToString());
                accepted = PetNestService.StageCommit();
                if (!accepted) return false;
                gift.Drop(at, true, Vector3.up, 20f);
                gift = null;
                if (birthdayCake) BirthdayCalendar.MarkPetCakeGiven();
                return true;
            }
            catch (Exception e)
            {
                if (!accepted) PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 送小东西失败: " + e.Message);
                return false;
            }
            finally
            {
                if (gift != null) UnityEngine.Object.Destroy(gift.gameObject);
            }
        }

        // 原版小物件，单价 10–515：什么性子捡什么东西。
        private static int PickGift(string personalityId)
        {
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
