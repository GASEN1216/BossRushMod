// ============================================================================
// WishFountainSendPipeline.cs - 心愿发送
// ============================================================================

using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace BossRush
{
    public static partial class WishFountainService
    {
        public static bool IsInCooldown()
        {
            return Time.realtimeSinceStartup - lastSendTime < SEND_COOLDOWN;
        }

        /// <summary>获取剩余冷却秒数</summary>
        public static int GetCooldownRemaining()
        {
            float remaining = SEND_COOLDOWN - (Time.realtimeSinceStartup - lastSendTime);
            return remaining > 0 ? Mathf.CeilToInt(remaining) : 0;
        }

        private static string BuildWishJson(string playerName, string wishText, string sceneName, string language, string modVersion)
        {
            StringBuilder sb = SimpleJsonHelper.GetBuilder();
            sb.Append("{\"fields\":{");
            SimpleJsonHelper.AppendString(sb, "时间", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
            SimpleJsonHelper.AppendString(sb, "版本", modVersion);
            SimpleJsonHelper.AppendString(sb, "玩家名", playerName);
            SimpleJsonHelper.AppendString(sb, "心愿内容", wishText);
            SimpleJsonHelper.AppendString(sb, "场景", sceneName);
            SimpleJsonHelper.AppendString(sb, "语言", language, false);
            sb.Append("}}");
            return sb.ToString();
        }

        private static BossRushJsonValue ReadWishResponse(UnityWebRequest request)
        {
            if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200
                || request.downloadHandler == null) return null;

            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(request.downloadHandler.text);
            int code;
            return root != null && root.TryGetInt("code", out code) && code == 0 ? root : null;
        }

        public static IEnumerator SendWish(string wishText, bool isAnonymous,
            Action onSuccess, Action<string> onFailure)
        {
            if (IsSending)
            {
                if (onFailure != null)
                {
                    onFailure(L10n.T("正在发送中，请稍候…", "Sending in progress, please wait…"));
                }
                yield break;
            }

            if (IsInCooldown())
            {
                if (onFailure != null)
                {
                    int remaining = GetCooldownRemaining();
                    onFailure(L10n.T(
                        "请 " + remaining + " 秒后再试",
                        "Please wait " + remaining + " seconds"));
                }
                yield break;
            }

            IsSending = true;

            try
            {
                // 截断超长文本
                if (wishText.Length > MAX_CHARS)
                {
                    wishText = wishText.Substring(0, MAX_CHARS);
                }

                // 12-16 起的生日活动周：写进飞书「心愿内容」时前面加【生日】，飞书表结构不变（BirthdayCalendar）。
                if (BirthdayCalendar.FestivalNow)
                {
                    wishText = BirthdayCalendar.BlessingTag + wishText;
                }

                // 获取玩家名
                string playerName;
                if (isAnonymous)
                {
                    playerName = L10n.T("无名旅鸭", "Nameless Wanderer");
                }
                else
                {
                    playerName = ModBehaviour.TryGetSteamPersonaName();
                    if (string.IsNullOrEmpty(playerName))
                    {
                        playerName = L10n.T("无名旅鸭", "Nameless Wanderer");
                    }
                }

                // 获取当前场景
                string sceneName = "";
                try
                {
                    sceneName = SceneManager.GetActiveScene().name;
                }
                catch { }

                // 获取语言
                string language = L10n.IsChinese ? "zh-CN" : "en";
                string modVersion = GetModVersion();

                string jsonBody = BuildWishJson(playerName, wishText, sceneName, language, modVersion);
                byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
                using (UnityWebRequest request = new UnityWebRequest(WishEndpoint, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.timeout = REQUEST_TIMEOUT;
                    request.redirectLimit = 0;
                    yield return request.SendWebRequest();

                    BossRushJsonValue reply = ReadWishResponse(request);
                    bool ok;
                    if (reply == null || !reply.TryGetBool("ok", out ok) || !ok)
                    {
                        ModBehaviour.DevLog("[WishFountain] 提交失败，HTTP " + request.responseCode);
                        onFailure?.Invoke(request.responseCode == 429
                            ? L10n.T("提交过于频繁，请稍后再试", "Too many requests, please try again later")
                            : L10n.T("星空暂时联系不上，请稍后再试", "The stars are unreachable, please try again later"));
                        yield break;
                    }

                    lastSendTime = Time.realtimeSinceStartup;
                    lastDanmakuFetchSucceeded = false;
                    onSuccess?.Invoke();
                }
            }
            finally
            {
                IsSending = false;
            }
        }
    }
}
