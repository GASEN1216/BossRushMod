// ============================================================================
// PetNestMemories.cs - 崽有多亲、记得哪些事：纯规则，不碰 Unity
// ============================================================================
// 2026-12-09 生态优化（docs/design/遗种巢生态优化_2026-12-09.md）：
//   - 旧规则「最多 6 条、先到先得」：BossRush 一局连打几只 Boss 就写满，「第一次趴下」「送你蛋壳」常常永远记不进去。
//     现在按类配额：Boss 2 条（第一只固定，最新一只滚动）、地方 3 条（前两处固定，第三处滚动）、自己出门 1 条（滚动）；
//     趴下、送礼、挨着你睡着、救了你、长成、离不开你各一条。不设总上限，最多 12 条。
//   - 亲近分：自己出门（soloTrips）只算 1 分，一起出门算 3 分。soloTrips 从 2026-12-09 起才记，旧档为 0，分数不变。
//     回忆里说「一起出过几趟」用 TogetherTripsShown：减的是 expeditionCount，旧档自己出的门不再两句各算一次（复审 2026-12-10-015）。
//   - 地方那条滚动时，被挤掉的场景 id 记进 formerPlaces，再去不会又记成「第一次带它去了」（复审 2026-12-10-016）。
// 存法不变：「类别|对象|UTC ticks」，分号分隔；对象只会是血脉 key、场景 id、「目的地,物品编号」或物品编号，不含这两个符号。
// 事务由调用方开；本文件只改传进来的记录。夹具 PetNestCare / ContentTransactions 直接编这个文件。
// ============================================================================

using System;

namespace BossRush
{
    internal static class PetNestMemories
    {
        internal const int StageShy = 0;
        internal const int StageFamiliar = 1;
        internal const int StageClose = 2;
        internal const int StageInseparable = 3;

        internal const string Boss = "boss";
        internal const string Downed = "downed";
        internal const string Gift = "gift";
        internal const string Place = "place";
        internal const string Trip = "trip";
        internal const string Sleep = "sleep";
        internal const string Rescue = "rescue";
        internal const string Grown = "grown";
        internal const string Bonded = "bonded";

        private const int TogetherPoints = 3;
        private const int SoloPoints = 1;
        private const int CountedTrips = 40;
        private const int MaxBond = 9999;

        #region 亲近

        /// <summary>一起出过的门（进局回家 + 旧档里自己出的门）。</summary>
        internal static int TogetherTrips(PetNestPetRecord pet)
        {
            return pet == null ? 0 : Math.Max(0, pet.careerCount - Math.Max(0, pet.soloTrips));
        }

        /// <summary>回忆里说的「一起出过几趟门」：生涯减去自己出过的全部门（旧档的也在 expeditionCount 里）。只管显示，亲近分照 TogetherTrips 算。</summary>
        internal static int TogetherTripsShown(PetNestPetRecord pet)
        {
            return pet == null ? 0 : Math.Max(0, pet.careerCount - Math.Max(0, pet.expeditionCount));
        }

        internal static int Points(PetNestPetRecord pet)
        {
            if (pet == null) return 0;
            return pet.bond
                + Math.Min(TogetherTrips(pet), CountedTrips) * TogetherPoints
                + Math.Min(Math.Max(0, pet.soloTrips), CountedTrips) * SoloPoints;
        }

        internal static int Stage(PetNestPetRecord pet)
        {
            int points = Points(pet);
            return points >= 120 ? StageInseparable : points >= 45 ? StageClose : points >= 12 ? StageFamiliar : StageShy;
        }

        /// <summary>加亲近（事务已开）；第一次跨进「离不开你」时记一笔。</summary>
        internal static void AddBond(PetNestPetRecord pet, int points)
        {
            if (pet == null || points == 0) return;
            int before = Stage(pet);
            pet.bond = Math.Max(0, Math.Min(MaxBond, pet.bond + points));
            if (before < StageInseparable && Stage(pet) == StageInseparable) Note(pet, Bonded, null);
        }

        /// <summary>一起回家一趟（事务已开）：生涯 +1（亲近按一起出门的分算）；第一次跨进「离不开你」时记一笔。</summary>
        internal static void CountTogetherTrip(PetNestPetRecord pet)
        {
            if (pet == null) return;
            int before = Stage(pet);
            pet.careerCount = SafeIncrement(pet.careerCount);
            if (before < StageInseparable && Stage(pet) == StageInseparable) Note(pet, Bonded, null);
        }

        /// <summary>自己出门回来一趟（事务已开）：生涯与外出各 +1，亲近只按 1 分算。</summary>
        internal static void CountSoloTrip(PetNestPetRecord pet)
        {
            if (pet == null) return;
            int before = Stage(pet);
            pet.expeditionCount = SafeIncrement(pet.expeditionCount);
            pet.careerCount = SafeIncrement(pet.careerCount);
            pet.soloTrips = SafeIncrement(Math.Max(0, pet.soloTrips));
            if (before < StageInseparable && Stage(pet) == StageInseparable) Note(pet, Bonded, null);
        }

        private static int SafeIncrement(int value)
        {
            return value >= int.MaxValue ? int.MaxValue : value + 1;
        }

        #endregion

        #region 记得的事

        /// <summary>这一类最多留几条；0 = 一次性的，只记第一次。</summary>
        private static int Cap(string memory)
        {
            switch (memory)
            {
                case Boss: return 2;
                case Place: return 3;
                case Trip: return 1;
                default: return 0;
            }
        }

        /// <summary>记过这一类没有（一次性的事用来省掉一次事务）。</summary>
        internal static bool Knows(PetNestPetRecord pet, string memory)
        {
            if (pet == null || string.IsNullOrEmpty(pet.memories) || string.IsNullOrEmpty(memory)) return false;
            string[] kept = pet.memories.Split(';');
            for (int i = 0; i < kept.Length; i++)
                if (kept[i].StartsWith(memory + "|", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>这一类里记过这个对象没有（地方、Boss 用来省掉一次事务）；地方还算上被挤掉的。</summary>
        internal static bool Knows(PetNestPetRecord pet, string memory, string subject)
        {
            if (pet == null || string.IsNullOrEmpty(memory)) return false;
            if (memory == Place && WasFormerlyAt(pet, subject)) return true;
            if (string.IsNullOrEmpty(pet.memories)) return false;
            return pet.memories.StartsWith(memory + "|" + subject + "|", StringComparison.Ordinal)
                || pet.memories.IndexOf(";" + memory + "|" + subject + "|", StringComparison.Ordinal) >= 0;
        }

        /// <summary>记下一件事（事务已开）。记了返回 true；重复的、对象里带分隔符的不记。</summary>
        internal static bool Note(PetNestPetRecord pet, string memory, string subject)
        {
            return Note(pet, memory, subject, DateTime.UtcNow.Ticks);
        }

        internal static bool Note(PetNestPetRecord pet, string memory, string subject, long utcTicks)
        {
            if (pet == null || string.IsNullOrEmpty(memory)) return false;
            subject = subject ?? string.Empty;
            if (subject.IndexOf('|') >= 0 || subject.IndexOf(';') >= 0) return false;
            if (memory == Place && WasFormerlyAt(pet, subject)) return false;
            string line = memory + "|" + subject + "|" + utcTicks;
            if (string.IsNullOrEmpty(pet.memories))
            {
                pet.memories = line;
                return true;
            }

            string[] kept = pet.memories.Split(';');
            int cap = Cap(memory);
            string head = memory + "|";
            string same = head + subject + "|";
            int count = 0;
            int latest = -1;
            for (int i = 0; i < kept.Length; i++)
            {
                if (!kept[i].StartsWith(head, StringComparison.Ordinal)) continue;
                // 一次性的只记第一次；滚动的同一个对象不记两遍（自己出门例外：每趟都换成最新的）
                if (cap == 0) return false;
                if (memory != Trip && kept[i].StartsWith(same, StringComparison.Ordinal)) return false;
                count++;
                latest = i;
            }
            if (cap > 0 && count >= cap && latest >= 0)
            {
                // 满了：换掉这一类里最新的那条，前面的一直留着
                if (memory == Place) KeepFormerPlace(pet, kept[latest]);
                kept[latest] = line;
                pet.memories = string.Join(";", kept);
                return true;
            }
            pet.memories += ";" + line;
            return true;
        }

        /// <summary>去过、但那条回忆已经被挤掉的地方。</summary>
        private static bool WasFormerlyAt(PetNestPetRecord pet, string sceneId)
        {
            if (string.IsNullOrEmpty(pet.formerPlaces) || string.IsNullOrEmpty(sceneId)) return false;
            return ("," + pet.formerPlaces + ",").IndexOf("," + sceneId + ",", StringComparison.Ordinal) >= 0;
        }

        /// <summary>地方那条被挤掉时把它的场景 id 记进 formerPlaces（逗号分隔，带逗号的 id 不记）。</summary>
        private static void KeepFormerPlace(PetNestPetRecord pet, string evicted)
        {
            int start = Place.Length + 1;
            int end = evicted.IndexOf('|', start);
            if (end <= start) return;
            string sceneId = evicted.Substring(start, end - start);
            if (sceneId.IndexOf(',') >= 0 || WasFormerlyAt(pet, sceneId)) return;
            pet.formerPlaces = string.IsNullOrEmpty(pet.formerPlaces) ? sceneId : pet.formerPlaces + "," + sceneId;
        }

        #endregion
    }
}
