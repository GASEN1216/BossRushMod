// ============================================================================
// WishFountainFetchPipeline.cs - 许愿台心愿读取与弹幕缓存
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BossRush
{
    public static partial class WishFountainService
    {
        private const int DANMAKU_POOL_FETCH_SIZE = 500;
        internal const int DANMAKU_DISPLAY_TOTAL = 100;
        private const float DANMAKU_LATEST_RATIO = 0.6f;
        private const string DANMAKU_CACHE_FILE_NAME = "wish_danmaku_cache.txt";
        private const string DANMAKU_CACHE_HEADER = "WISH_DANMAKU_CACHE_V1";

        private sealed class WishRecord
        {
            public string time;
            public string content;
        }

        /// <summary>
        /// 拉取已保存的心愿记录。
        /// 联网成功时优先使用服务端结果并刷新本地缓存；
        /// 联网失败时，自动回退到最近一次成功缓存的弹幕池。
        /// </summary>
        public static void RequestRecentWishes(Action<List<string>> onSuccess, Action<string> onFailure)
        {
            if (TryReturnRecentDanmakuResult(onSuccess, onFailure))
            {
                return;
            }

            if (onSuccess != null)
            {
                danmakuFetchSuccessWaiters += onSuccess;
            }

            if (onFailure != null)
            {
                danmakuFetchFailureWaiters += onFailure;
            }

            if (danmakuFetchInProgress)
            {
                return;
            }

            ModBehaviour owner = ModBehaviour.Instance;
            if (owner == null)
            {
                CompleteDanmakuFetchFailure("runtime_unavailable");
                return;
            }

            danmakuFetchInProgress = true;
            lastDanmakuFetchAttemptRealtime = Time.realtimeSinceStartup;
            danmakuFetchBackgroundCoroutine = owner.StartCoroutine(FetchRecentWishesQueued());
        }

        public static void CancelRecentWishesRequest(Action<List<string>> onSuccess, Action<string> onFailure)
        {
            if (onSuccess != null)
            {
                danmakuFetchSuccessWaiters -= onSuccess;
            }

            if (onFailure != null)
            {
                danmakuFetchFailureWaiters -= onFailure;
            }
        }

        public static IEnumerator FetchRecentWishes(Action<List<string>> onSuccess, Action<string> onFailure)
        {
            RequestRecentWishes(onSuccess, onFailure);
            yield break;
        }

        private static IEnumerator FetchRecentWishesQueued()
        {
            IEnumerator fetchEnumerator = FetchRecentWishesQueuedCore();
            while (true)
            {
                object currentYield;
                Exception stepError;
                if (!TryAdvanceDanmakuFetchEnumerator(fetchEnumerator, out currentYield, out stepError))
                {
                    if (stepError != null)
                    {
                        ModBehaviour.DevLog("[WishFountain] [WARNING] 弹幕读取异常: " + stepError.Message);
                        CompleteDanmakuFetchFailure("unexpected_exception");
                    }
                    yield break;
                }

                yield return currentYield;
            }
        }

        private static IEnumerator FetchRecentWishesQueuedCore()
        {
            List<WishRecord> records;
            const string fetchFailureReason = "wish_service_error";
            using (UnityWebRequest request = UnityWebRequest.Get(WishEndpoint))
            {
                request.timeout = REQUEST_TIMEOUT;
                request.redirectLimit = 0;
                yield return request.SendWebRequest();
                records = ParseWishRecordsFromResponse(ReadWishResponse(request));
            }

            if (records != null)
            {
                List<string> selected = SelectWishContentsForDanmaku(records);
                if (selected.Count > 0)
                {
                    SaveDanmakuCacheToDisk(selected);
                }
                ModBehaviour.DevLog("[WishFountain] 弹幕读取成功，原始 " + records.Count + " 条，展示 " + selected.Count + " 条");
                CompleteDanmakuFetchSuccess(selected);
                yield break;
            }

            List<string> cachedDanmaku;
            if (TryLoadCachedDanmakuFallback(fetchFailureReason, out cachedDanmaku))
            {
                CompleteDanmakuFetchSuccess(cachedDanmaku);
                yield break;
            }

            CompleteDanmakuFetchFailure(fetchFailureReason);
        }

        private static bool TryAdvanceDanmakuFetchEnumerator(IEnumerator enumerator, out object current, out Exception error)
        {
            current = null;
            error = null;

            try
            {
                if (!enumerator.MoveNext())
                {
                    return false;
                }

                current = enumerator.Current;
                return true;
            }
            catch (Exception e)
            {
                error = e;
                return false;
            }
        }

        private static bool TryLoadCachedDanmakuFallback(string reason, out List<string> cached)
        {
            cached = TryLoadDanmakuCacheSnapshot();
            if (cached == null || cached.Count <= 0)
            {
                return false;
            }

            ModBehaviour.DevLog("[WishFountain] 弹幕读取回退到本地缓存(" + reason + ")，共 " + cached.Count + " 条");
            return true;
        }

        private static bool TryReturnRecentDanmakuResult(Action<List<string>> onSuccess, Action<string> onFailure)
        {
            float age = Time.realtimeSinceStartup - lastDanmakuFetchAttemptRealtime;
            if (age < 0f || age > DANMAKU_FETCH_TTL_SECONDS)
            {
                return false;
            }

            if (lastDanmakuFetchSucceeded)
            {
                List<string> snapshot = cachedDanmakuFetchSnapshot != null
                    ? new List<string>(cachedDanmakuFetchSnapshot)
                    : new List<string>();
                if (onSuccess != null)
                {
                    onSuccess(snapshot);
                }
                return true;
            }

            return false;
        }

        private static void CompleteDanmakuFetchSuccess(List<string> wishContents)
        {
            danmakuFetchInProgress = false;
            danmakuFetchBackgroundCoroutine = null;
            lastDanmakuFetchSucceeded = true;
            lastDanmakuFetchFailureReason = null;
            cachedDanmakuFetchSnapshot = wishContents != null && wishContents.Count > 0
                ? new List<string>(wishContents)
                : null;

            Action<List<string>> successWaiters = danmakuFetchSuccessWaiters;
            danmakuFetchSuccessWaiters = null;
            danmakuFetchFailureWaiters = null;

            if (successWaiters != null)
            {
                successWaiters(cachedDanmakuFetchSnapshot != null
                    ? new List<string>(cachedDanmakuFetchSnapshot)
                    : new List<string>());
            }
        }

        private static void CompleteDanmakuFetchFailure(string reason)
        {
            danmakuFetchInProgress = false;
            danmakuFetchBackgroundCoroutine = null;
            lastDanmakuFetchSucceeded = false;
            lastDanmakuFetchFailureReason = string.IsNullOrEmpty(reason) ? "unknown" : reason;
            cachedDanmakuFetchSnapshot = null;

            Action<string> failureWaiters = danmakuFetchFailureWaiters;
            danmakuFetchSuccessWaiters = null;
            danmakuFetchFailureWaiters = null;

            if (failureWaiters != null)
            {
                failureWaiters(lastDanmakuFetchFailureReason);
            }
        }

        private static void ResetDanmakuFetchState()
        {
            if (danmakuFetchBackgroundCoroutine != null && ModBehaviour.Instance != null)
            {
                ModBehaviour.Instance.StopCoroutine(danmakuFetchBackgroundCoroutine);
            }

            danmakuFetchBackgroundCoroutine = null;
            danmakuFetchInProgress = false;
            lastDanmakuFetchAttemptRealtime = -999f;
            lastDanmakuFetchSucceeded = false;
            lastDanmakuFetchFailureReason = null;
            cachedDanmakuFetchSnapshot = null;
            danmakuFetchSuccessWaiters = null;
            danmakuFetchFailureWaiters = null;
        }

        internal static List<string> TryLoadDanmakuCacheSnapshot()
        {
            List<string> cached = LoadDanmakuCacheFromDisk();
            return cached != null && cached.Count > 0
                ? new List<string>(cached)
                : null;
        }

        private static string GetDanmakuCacheFilePath()
        {
            try
            {
                string modPath = ModBehaviour.GetModPath();
                if (string.IsNullOrEmpty(modPath))
                {
                    return null;
                }

                string cacheDirectory = Path.Combine(modPath, "Cache");
                Directory.CreateDirectory(cacheDirectory);
                return Path.Combine(cacheDirectory, DANMAKU_CACHE_FILE_NAME);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WishFountain] [WARNING] 弹幕缓存路径创建失败: " + e.Message);
                return null;
            }
        }

        private static void SaveDanmakuCacheToDisk(List<string> wishContents)
        {
            try
            {
                string filePath = GetDanmakuCacheFilePath();
                if (string.IsNullOrEmpty(filePath))
                {
                    return;
                }

                List<string> safeContents = wishContents ?? new List<string>();
                StringBuilder sb = new StringBuilder(64 + safeContents.Count * 32);
                sb.AppendLine(DANMAKU_CACHE_HEADER);

                for (int i = 0; i < safeContents.Count; i++)
                {
                    string content = safeContents[i];
                    if (string.IsNullOrEmpty(content))
                    {
                        continue;
                    }

                    string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(content));
                    sb.AppendLine(encoded);
                }

                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WishFountain] [WARNING] 弹幕缓存写入失败: " + e.Message);
            }
        }

        private static List<string> LoadDanmakuCacheFromDisk()
        {
            try
            {
                string filePath = GetDanmakuCacheFilePath();
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                {
                    return null;
                }

                string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
                if (lines == null || lines.Length <= 0)
                {
                    return null;
                }

                int startIndex = 0;
                if (string.Equals(lines[0], DANMAKU_CACHE_HEADER, StringComparison.Ordinal))
                {
                    startIndex = 1;
                }

                List<string> result = new List<string>(Mathf.Min(lines.Length - startIndex, DANMAKU_DISPLAY_TOTAL));
                for (int i = startIndex; i < lines.Length; i++)
                {
                    if (result.Count >= DANMAKU_DISPLAY_TOTAL)
                    {
                        break;
                    }

                    string encoded = lines[i];
                    if (string.IsNullOrEmpty(encoded))
                    {
                        continue;
                    }

                    try
                    {
                        string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
                        if (!string.IsNullOrEmpty(decoded))
                        {
                            result.Add(decoded);
                        }
                    }
                    catch
                    {
                    }
                }

                return result;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[WishFountain] [WARNING] 弹幕缓存读取失败: " + e.Message);
                return null;
            }
        }

        private static List<WishRecord> ParseWishRecordsFromResponse(BossRushJsonValue root)
        {
            BossRushJsonValue data = root?.GetObject("data");
            List<BossRushJsonValue> items;
            if (data == null || !data.TryGetArray("items", out items) || items.Count > DANMAKU_POOL_FETCH_SIZE) return null;

            var records = new List<WishRecord>(items.Count);
            foreach (BossRushJsonValue item in items)
            {
                BossRushJsonValue fields = item?.GetObject("fields");
                string content = fields?.GetString("心愿内容", null);
                if (string.IsNullOrWhiteSpace(content)) continue;
                records.Add(new WishRecord
                {
                    content = content.Trim(),
                    time = fields.GetString("时间", string.Empty)
                });
            }
            return items.Count > 0 && records.Count == 0 ? null : records;
        }

        private static List<string> SelectWishContentsForDanmaku(List<WishRecord> records)
        {
            List<string> result = new List<string>();
            if (records == null || records.Count == 0)
            {
                return result;
            }

            records.Sort((a, b) => string.CompareOrdinal(
                b != null ? b.time : string.Empty,
                a != null ? a.time : string.Empty));

            if (records.Count <= DANMAKU_DISPLAY_TOTAL)
            {
                for (int i = 0; i < records.Count; i++)
                {
                    if (records[i] != null && !string.IsNullOrEmpty(records[i].content))
                    {
                        result.Add(records[i].content);
                    }
                }

                ShuffleInPlace(result);
                return result;
            }

            int latestCount = Mathf.RoundToInt(DANMAKU_DISPLAY_TOTAL * DANMAKU_LATEST_RATIO);
            latestCount = Mathf.Clamp(latestCount, 0, records.Count);

            for (int i = 0; i < latestCount; i++)
            {
                if (records[i] != null && !string.IsNullOrEmpty(records[i].content))
                {
                    result.Add(records[i].content);
                }
            }

            int randomCount = DANMAKU_DISPLAY_TOTAL - latestCount;
            if (randomCount > 0 && records.Count > latestCount)
            {
                List<int> remainingIndices = new List<int>(records.Count - latestCount);
                for (int i = latestCount; i < records.Count; i++)
                {
                    remainingIndices.Add(i);
                }

                int pickable = Mathf.Min(randomCount, remainingIndices.Count);
                for (int i = 0; i < pickable; i++)
                {
                    int swap = UnityEngine.Random.Range(i, remainingIndices.Count);
                    int tmp = remainingIndices[i];
                    remainingIndices[i] = remainingIndices[swap];
                    remainingIndices[swap] = tmp;

                    WishRecord picked = records[remainingIndices[i]];
                    if (picked != null && !string.IsNullOrEmpty(picked.content))
                    {
                        result.Add(picked.content);
                    }
                }
            }

            ShuffleInPlace(result);
            return result;
        }

        private static void ShuffleInPlace(List<string> list)
        {
            if (list == null)
            {
                return;
            }

            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                string tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
