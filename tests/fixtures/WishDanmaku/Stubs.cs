using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public sealed class Coroutine { }
    public static class Time { public static float realtimeSinceStartup; }
    public static class Mathf
    {
        public static int CeilToInt(float n) => (int)Math.Ceiling(n);
        public static int RoundToInt(float n) => (int)Math.Round(n);
        public static int Clamp(int x, int min, int max) => Math.Clamp(x, min, max);
        public static int Min(int a, int b) => Math.Min(a, b);
    }
    public static class Random { public static int Range(int min, int max) => min; }
}

namespace UnityEngine.SceneManagement
{
    public static class SceneManager
    {
        internal static Scene GetActiveScene() => new Scene();
        internal struct Scene { internal string name => "Base"; }
    }
}

namespace UnityEngine.Networking
{
    public sealed class UploadHandlerRaw
    {
        internal readonly byte[] data;
        public UploadHandlerRaw(byte[] data) { this.data = data; }
    }
    public sealed class DownloadHandlerBuffer { public string text; }
    public sealed class UnityWebRequest : IDisposable
    {
        public enum Result { InProgress, Success, ConnectionError, ProtocolError }
        public Result result;
        public long responseCode;
        public int timeout, redirectLimit;
        public DownloadHandlerBuffer downloadHandler;
        public UploadHandlerRaw uploadHandler;
        public readonly string method;
        public UnityWebRequest(string url, string method) { this.method = method; }
        public static UnityWebRequest Get(string url) => new UnityWebRequest(url, "GET");
        public void SetRequestHeader(string name, string value) { }
        public object SendWebRequest() => this;
        public void Dispose() { }
    }
}

namespace BossRush
{
    internal class ModBehaviour
    {
        internal static ModBehaviour Instance => null;
        internal static string GetModPath() => null;
        internal static string TryGetSteamPersonaName() => throw new Exception("anonymous request read player name");
        internal static void DevLog(string message) { }
        internal UnityEngine.Coroutine StartCoroutine(IEnumerator routine) => throw new NotSupportedException();
        internal void StopCoroutine(UnityEngine.Coroutine coroutine) { }
    }
    internal static class BirthdayCalendar
    {
        public static bool FestivalNow => false;
        public const string BlessingTag = "【生日】";
    }
    internal static class L10n
    {
        public static bool IsChinese => true;
        public static string T(string zh, string en) => zh;
    }
    public static partial class WishFountainService
    {
        private const string WishEndpoint = "https://example.invalid/wishes";
        private const int REQUEST_TIMEOUT = 15, MAX_CHARS = 10000;
        private const float SEND_COOLDOWN = 30f, DANMAKU_FETCH_TTL_SECONDS = 45f;
        private static float lastSendTime = -999f, lastDanmakuFetchAttemptRealtime = -999f;
        private static bool IsSending, danmakuFetchInProgress, lastDanmakuFetchSucceeded;
        private static string lastDanmakuFetchFailureReason;
        private static List<string> cachedDanmakuFetchSnapshot;
        private static UnityEngine.Coroutine danmakuFetchBackgroundCoroutine;
        private static Action<List<string>> danmakuFetchSuccessWaiters;
        private static Action<string> danmakuFetchFailureWaiters;
        private static string GetModVersion() => "v1.2.3";
    }
}
