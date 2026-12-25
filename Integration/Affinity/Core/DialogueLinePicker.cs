using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 按桶避免连续抽到同一句台词的轻量选择器（仅限主线程）。
    /// </summary>
    internal static class DialogueLinePicker
    {
        private static readonly Dictionary<string, int> lastIndices = new Dictionary<string, int>(StringComparer.Ordinal);

        internal static int PickIndex(string bucketKey, int count)
        {
            if (count <= 0)
            {
                return -1;
            }
            if (count == 1)
            {
                return 0;
            }

            int index;
            int previous;
            if (!string.IsNullOrEmpty(bucketKey) && lastIndices.TryGetValue(bucketKey, out previous)
                && previous >= 0 && previous < count)
            {
                int roll = UnityEngine.Random.Range(0, count - 1);
                index = roll >= previous ? roll + 1 : roll;
            }
            else
            {
                index = UnityEngine.Random.Range(0, count);
            }

            if (!string.IsNullOrEmpty(bucketKey))
            {
                lastIndices[bucketKey] = index;
            }
            return index;
        }

        internal static T Pick<T>(string bucketKey, T[] pool)
        {
            if (pool == null || pool.Length == 0)
            {
                return default(T);
            }
            int index = PickIndex(bucketKey, pool.Length);
            return index >= 0 ? pool[index] : default(T);
        }

        internal static T Pick<T>(string bucketKey, IList<T> pool)
        {
            if (pool == null || pool.Count == 0)
            {
                return default(T);
            }
            int index = PickIndex(bucketKey, pool.Count);
            return index >= 0 ? pool[index] : default(T);
        }

        public static void ResetStaticCaches()
        {
            lastIndices.Clear();
        }
    }
}
