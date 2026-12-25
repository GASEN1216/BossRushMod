using System;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 快速出发（owner 2026-12-18）：官方出发地图末尾挂上四张 Mod 图，先锁着；
    /// 玩家在图里找到传送路牌、读条钉上记号后开放；每趟按官方确认流程付入场费出发。
    /// 本模块持有开放记录、出击图里的路牌、出发与失败退款；出发地图的界面在 <see cref="ModMapTravelSelection"/>。
    /// </summary>
    internal sealed class ModMapTravelRuntimeModule : BossRushRuntimeModuleBase
    {
        private const float ScanInterval = 1f;
        private const int MaxPlaceAttempts = 20;
        /// <summary>未提供入场确认的路线只覆盖从基地出发的阶段。</summary>
        private const float RefundWindowSeconds = 180f;

        private static ModMapTravelRuntimeModule current;
        /// <summary>潮闸镇、望月川的出发要带上各自模块的光照准备，由它们在 OnAwake 里登记、OnDestroy 里撤掉。</summary>
        private static readonly Action<Action<string, bool>>[] departures = new Action<Action<string, bool>>[ModMapTravelCatalog.All.Length];

        private ModBehaviour owner;
        private ModMapTravelPersistence persistence;
        private ModMapTravelData data;
        private int openedSlot = -1;
        private float nextScan;
        private int placedScene, placeAttempts, attemptScene;
        private ModMapTravelSignpost signpost;
        private long refundAmount;
        private int refundScene;
        private float refundUntil;
        private int refundSlot, departureNumber;
        // 每次出发都有独立的回调。免费班车或上一趟的回调不能确认本次扣款。
        private Action<string, bool> moonwatchReceipt;

        public override string ModuleName { get { return "ModMapTravel"; } }

        internal static ModMapTravelRuntimeModule Current { get { return current; } }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            current = this;
            persistence = new ModMapTravelPersistence(OnSlotChanged);
        }

        public override void OnDestroy()
        {
            if (signpost != null) UnityEngine.Object.Destroy(signpost.gameObject);
            signpost = null;
            if (persistence != null) persistence.Dispose();
            persistence = null;
            data = null;
            ClearRefund();
            if (current == this) current = null;
            ResetStaticCaches();
        }

        internal static void ResetStaticCaches()
        {
            Array.Clear(departures, 0, departures.Length);
            ModMapTravelSelection.ResetStaticCaches();
            ModMapTravelSignpost.ResetStaticCaches();
        }

        internal static void RegisterDeparture(string id, Action<Action<string, bool>> depart)
        {
            int index = IndexOf(id);
            if (index >= 0) departures[index] = depart;
        }

        internal static void UnregisterDeparture(string id)
        {
            int index = IndexOf(id);
            if (index >= 0) departures[index] = null;
        }

        private static int IndexOf(string id)
        {
            for (int i = 0; i < ModMapTravelCatalog.All.Length; i++)
                if (string.Equals(ModMapTravelCatalog.All[i].Id, id, StringComparison.Ordinal)) return i;
            return -1;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (persistence == null) return;
            persistence.Tick();
            if (refundAmount > 0) TickRefund();
            float now = Time.unscaledTime;
            if (now < nextScan) return;
            nextScan = now + ScanInterval;
            TryPlaceSignpost();
        }

        // ---------------- 开放记录 ----------------

        private void OnSlotChanged()
        {
            ClearRefund();
            data = null;
            openedSlot = -1;
        }

        private bool EnsureData()
        {
            if (persistence == null) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (data != null && openedSlot == slot) return true;
            data = persistence.Load();
            openedSlot = slot;
            return data != null;
        }

        internal bool IsUnlocked(string id) { return EnsureData() && data.Has(id); }
        internal bool Writable { get { return persistence != null && persistence.Writable && EnsureData(); } }

        internal bool Unlock(ModMapTravelDestination dest)
        {
            if (dest == null || !Writable) return false;
            if (data.Has(dest.Id)) return true;
            ModMapTravelData next = data.With(dest.Id);
            if (!persistence.Store(next)) return false;
            data = next;
            Debug.Log("[ModMapTravel] UNLOCKED " + dest.Id);
            return true;
        }

        // ---------------- 出发 ----------------

        /// <summary>出发地图里点开这张图前的门：开放了、这张图现在进得去。reason 是给玩家看的一句话。</summary>
        internal bool CanDepart(ModMapTravelDestination dest, out string reason)
        {
            reason = null;
            if (dest == null || owner == null || !ModMapTravelCatalog.Offered(dest)) { reason = Text.Unavailable; return false; }
            if (!IsUnlocked(dest.Id)) { reason = Text.Locked(dest); return false; }
            if (refundAmount > 0) { reason = Text.Busy; return false; }
            string id = dest.Id;
            if (id == LastShiftRaidScene.SceneId) return LastShiftSession.CanEnter(owner, false, out reason);
            if (id == TidegateRaidScene.SceneId) return departures[IndexOf(id)] != null ? TidegateSession.CanEnter(owner, out reason) : Fail(out reason);
            if (id == MoonwatchRaidScene.SceneId) return departures[IndexOf(id)] != null ? MoonwatchSession.CanEnter(owner, out reason) : Fail(out reason);
            // 航线那一问 CanEnter 里就有，排在查文件之后：漏装资源包时要说「少了天空岛的资源」，别把人支去找杰夫
            if (id == SkyIslandSceneReferenceBridge.SceneId) return SkyIslandSession.CanEnter(owner, out reason);
            return Fail(out reason);
        }

        private static bool Fail(out string reason)
        {
            reason = Text.Unavailable;
            return false;
        }

        /// <summary>按官方 Cost 付款后交给目标地图。望月川保留退款资格到整张图装配成功。</summary>
        internal void Depart(ModMapTravelDestination dest, long paid)
        {
            if (dest == null || owner == null) return;
            refundAmount = paid;
            refundScene = SceneManager.GetActiveScene().handle;
            refundUntil = Time.unscaledTime + RefundWindowSeconds;
            refundSlot = openedSlot;
            int currentDeparture = ++departureNumber;
            Action<string, bool> report = (message, error) =>
            {
                if (currentDeparture == departureNumber) Report(message, error);
            };
            moonwatchReceipt = dest.Id == MoonwatchRaidScene.SceneId && paid > 0 ? report : null;
            try
            {
                string id = dest.Id, reason;
                // 末班编组站和潮闸镇、望月川一样登记成出击图：从基地直接进，官方 LevelManager 在本图开新一趟出击。
                if (id == LastShiftRaidScene.SceneId) LastShiftSession.Enter(owner, report, false);
                else if (id == SkyIslandSceneReferenceBridge.SceneId)
                {
                    if (!SkyIslandPreludeFlow.TryPrepareActiveDeparture(out reason)) { report(reason ?? Text.Unavailable, true); return; }
                    SkyIslandSession.Enter(owner, report);
                }
                else
                {
                    Action<Action<string, bool>> depart = departures[IndexOf(id)];
                    if (depart == null) { report(Text.Unavailable, true); return; }
                    depart(report);
                }
                Debug.Log("[ModMapTravel] DEPART " + id + " fee=" + paid);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 出发失败 " + dest.Id + "：" + e);
                report(Text.Unavailable, true);
            }
        }

        internal void StartCoroutine(System.Collections.IEnumerator routine)
        {
            if (owner != null && routine != null) owner.StartCoroutine(routine);
        }

        internal void Notify(string message)
        {
            if (owner != null && !string.IsNullOrEmpty(message)) owner.ShowMessage(message);
        }

        internal void ConfirmMoonwatchEntry(Action<string, bool> receipt)
        {
            if (receipt != null && ReferenceEquals(receipt, moonwatchReceipt)) ClearRefund();
        }

        private void ClearRefund()
        {
            refundAmount = 0;
            moonwatchReceipt = null;
        }

        private void Report(string message, bool error)
        {
            if (error && refundAmount > 0 && StillInBase()) TryRefund();
            Notify(message);
        }

        private void TryRefund()
        {
            long amount = refundAmount;
            if (amount <= 0 || refundSlot != SavesSystem.CurrentSlot) return;
            if (Duckov.Economy.EconomyManager.Money > long.MaxValue - amount) return;
            // Add 的同步通知可能重入。只有确认没到账且仍在同一档时，才保留重试资格。
            refundAmount = 0;
            if (!BossRushMoneyTransfer.TryAdd(amount, "ModMapTravel"))
            {
                if (refundSlot == SavesSystem.CurrentSlot) refundAmount = amount;
                return;
            }
            ClearRefund();
            Debug.LogWarning("[ModMapTravel] 出发失败，已退入场费 " + amount);
            Notify(Text.Refunded(amount));
        }

        private bool StillInBase()
        {
            return SceneManager.GetActiveScene().handle == refundScene && !SceneLoader.IsSceneLoading;
        }

        private void TickRefund()
        {
            if (refundSlot != SavesSystem.CurrentSlot) { ClearRefund(); return; }
            if (moonwatchReceipt != null)
            {
                // 换图时经济系统会重建。装配未确认且会话已清理，等同一存档回到可操作的基地再退。
                if (!SceneLoader.IsSceneLoading && LevelManager.AfterInit && LevelManager.Instance != null
                    && LevelManager.Instance.IsBaseLevel && owner != null && owner.GetComponent<MoonwatchSession>() == null)
                    TryRefund();
                return;
            }
            if (!StillInBase() || Time.unscaledTime > refundUntil) ClearRefund();
        }

        // ---------------- 图里的路牌 ----------------

        private void TryPlaceSignpost()
        {
            CharacterMainControl player;
            Scene scene;
            string id;
            if (!FieldAdventureSupport.TryGetModRaid(owner, out player, out scene, out id)) return;
            if (scene.handle == placedScene) return;
            if (scene.handle != attemptScene) { attemptScene = scene.handle; placeAttempts = 0; }
            ModMapTravelDestination dest = ModMapTravelCatalog.Find(id);
            if (dest == null || !ModMapTravelCatalog.Offered(dest) || !EnsureData()) { placedScene = scene.handle; return; }
            // 世界根节点和导航图可能晚几帧才建好：每秒试一次，最多 20 次；最后一次才退到出生点旁。
            bool final = ++placeAttempts >= MaxPlaceAttempts;
            AstarPath astar = AstarPath.active;
            if ((astar == null || astar.isScanning) && !final) return;
            if (signpost != null) UnityEngine.Object.Destroy(signpost.gameObject);
            signpost = ModMapTravelSignpost.Place(this, dest, scene, player.transform.position, final);
            if (signpost != null || final) placedScene = scene.handle;
        }

        internal static class Text
        {
            internal static string Unavailable { get { return L10n.T("这条路现在走不了。", "That route isn't available right now."); } }
            internal static string Busy { get { return L10n.T("上一趟还在出发，稍等一下。", "Your last departure is still under way. Hold on a moment."); } }
            internal static string Locked(ModMapTravelDestination d)
            {
                return L10n.T("还没开放：先去" + d.NameCN + "，找到那块传送路牌钉上记号。",
                    "Not open yet: find the travel signpost in " + d.NameEN + " and mark it first.");
            }
            internal static string Refunded(long amount)
            {
                return L10n.T("入场费 " + amount + " 已退回。", "Entry fee of " + amount + " refunded.");
            }
            internal static string Marked(ModMapTravelDestination d)
            {
                return L10n.T("路牌钉好了。回基地打开出发地图，就能直接去" + d.NameCN + "（每趟入场费 " + d.Fee + "）。",
                    "Signpost marked. Back at base, pick " + d.NameEN + " straight from the departure map (entry fee " + d.Fee + " per trip).");
            }
            internal static string MarkFailed { get { return L10n.T("记号没钉上，缓口气再试。", "Couldn't mark it just now. Try again in a moment."); } }
        }
    }
}
