using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 联机 Mod 1.4.8 的副机每帧为每个同步敌人查一次小地图区域预制件（AISyncService.NativeAreaPrefabs）。
    /// 预设按名字查不到时它不缓存结果，于是每次都用 Resources.FindObjectsOfTypeAll 扫遍已加载资源（一次约 30 ms）。
    /// 本 Mod 的敌人用运行时克隆的预设，副机没有同名对象，天空岛 16 个角色就把副机拖到 1–2 帧。
    /// 这里只记住「这个名字没有区域预制件」；生成敌人、换外观走的 ResolveCharacterPreset 不动。
    /// </summary>
    internal sealed class BossRushCoopAreaLookup : IDisposable
    {
        private const string PatchOwner = "BossRush.Coop.AreaLookup";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        /// <summary>没找到的名字隔多久允许再查一次；换场景立即清空，不等它。</summary>
        private const float RetrySeconds = 30f;
        /// <summary>到期的名字排队重查，避免同一帧扫十几遍。</summary>
        private const float RetrySpacing = 2f;
        /// <summary>
        /// 房主运行时克隆的预设（百兽志、鸭生无常、各 Mod 图守备都带 Unity 的「(Clone)」后缀）只在房主进程里有，
        /// 副机扫多少遍都找不到；这类名字在本场景里不再重查，否则十几个百兽志家族轮流到期，每 2 秒卡一下。
        /// </summary>
        private const string RuntimeCloneMark = "(Clone)";

        private static BossRushCoopAreaLookup active;
        private static readonly AISpecialAttachmentBase[] None = new AISpecialAttachmentBase[0];
        private readonly Dictionary<string, float> misses = new Dictionary<string, float>(StringComparer.Ordinal);
        private Harmony harmony;
        private float nextRetry;
        private bool subscribed;

        /// <summary>只影响性能：目标方法不存在或签名变了就不装，联机照常。</summary>
        internal void Install(Assembly native)
        {
            if (harmony != null) return;
            if (active != null) active.Dispose();
            try
            {
                Type service = native.GetType("EscapeFromDuckovCoopMod.AISyncService", false);
                MethodInfo target = service == null ? null
                    : service.GetMethod("NativeAreaPrefabs", Flags, null, new[] { typeof(string) }, null);
                if (target == null || target.ReturnType != typeof(AISpecialAttachmentBase[])) return;
                active = this;
                harmony = new Harmony(PatchOwner);
                harmony.Patch(target, new HarmonyMethod(typeof(BossRushCoopAreaLookup), "BeforeLookup"),
                    new HarmonyMethod(typeof(BossRushCoopAreaLookup), "AfterLookup"));
                SceneManager.sceneLoaded += OnSceneLoaded;
                subscribed = true;
            }
            catch (Exception e)
            {
                Dispose();
                ModBehaviour.CriticalLog("coop-area-lookup", "[BossRush Coop] Area lookup cache unavailable: " + e.Message);
            }
        }

        private static bool BeforeLookup(string __0, ref AISpecialAttachmentBase[] __result, out bool __state)
        {
            __state = true;
            BossRushCoopAreaLookup current = active;
            float retryAt;
            if (current == null || string.IsNullOrEmpty(__0) || !current.misses.TryGetValue(__0, out retryAt)) return true;
            float now = Time.unscaledTime;
            if (now >= retryAt && now >= current.nextRetry) { current.nextRetry = now + RetrySpacing; return true; }
            __result = None;
            __state = false;
            return false;
        }

        private static void AfterLookup(string __0, AISpecialAttachmentBase[] __result, bool __state)
        {
            BossRushCoopAreaLookup current = active;
            if (!__state || current == null || string.IsNullOrEmpty(__0)) return;
            if (__result == null || __result.Length == 0)
                current.misses[__0] = __0.IndexOf(RuntimeCloneMark, StringComparison.Ordinal) >= 0
                    ? float.PositiveInfinity : Time.unscaledTime + RetrySeconds;
            else current.misses.Remove(__0);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) { misses.Clear(); nextRetry = 0f; }

        public void Dispose()
        {
            if (subscribed) { SceneManager.sceneLoaded -= OnSceneLoaded; subscribed = false; }
            if (harmony != null) { harmony.UnpatchAll(PatchOwner); harmony = null; }
            misses.Clear();
            if (ReferenceEquals(active, this)) active = null;
        }
    }
}
