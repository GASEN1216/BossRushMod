using System;
using Cysharp.Threading.Tasks;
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
        /// <summary>付了钱、还没离开基地的那段时间里，出发失败就退钱；超过这个时长不再认。</summary>
        private const float RefundWindowSeconds = 180f;
        /// <summary>末班编组站只能在出击途中转车：快速出发先进仓库区，站稳这么久后自动转车。</summary>
        private const string TransferSceneId = "Level_HiddenWarehouse_Main";
        private const float TransferSettleSeconds = 1.2f;
        private const float TransferTimeoutSeconds = 240f;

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
        private bool transferPending;
        private long transferFee;
        private int transferFromScene;
        private float transferDeadline, transferReadyAt;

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
            refundAmount = 0;
            transferPending = false;
            if (current == this) current = null;
            ResetStaticCaches();
        }

        internal static void ResetStaticCaches()
        {
            Array.Clear(departures, 0, departures.Length);
            ModMapTravelSelection.ResetStaticCaches();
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
            if (transferPending) TickTransfer();
            float now = Time.unscaledTime;
            if (now < nextScan) return;
            nextScan = now + ScanInterval;
            TryPlaceSignpost();
        }

        // ---------------- 开放记录 ----------------

        private void OnSlotChanged()
        {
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
            if (refundAmount > 0 || transferPending) { reason = Text.Busy; return false; }
            string id = dest.Id;
            if (id == LastShiftRaidScene.SceneId) return LastShiftSession.CanEnter(owner, false, out reason);
            if (id == TidegateRaidScene.SceneId) return departures[IndexOf(id)] != null ? TidegateSession.CanEnter(owner, out reason) : Fail(out reason);
            if (id == MoonwatchRaidScene.SceneId) return departures[IndexOf(id)] != null ? MoonwatchSession.CanEnter(owner, out reason) : Fail(out reason);
            if (id == SkyIslandSceneReferenceBridge.SceneId)
                return SkyIslandPreludeFlow.CanUseRoute(out reason) && SkyIslandSession.CanEnter(owner, out reason);
            return Fail(out reason);
        }

        private static bool Fail(out string reason)
        {
            reason = Text.Unavailable;
            return false;
        }

        /// <summary>钱已按官方 Cost 付过：交给那张图自己的出发入口；还在基地就出发失败的，把这笔钱退回去。</summary>
        internal void Depart(ModMapTravelDestination dest, long paid)
        {
            if (dest == null || owner == null) return;
            refundAmount = paid;
            refundScene = SceneManager.GetActiveScene().handle;
            refundUntil = Time.unscaledTime + RefundWindowSeconds;
            Action<string, bool> report = (message, error) => Report(dest, message, error);
            try
            {
                string id = dest.Id, reason;
                if (id == LastShiftRaidScene.SceneId) StartTransfer(paid);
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
                transferPending = false;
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

        private void Report(ModMapTravelDestination dest, string message, bool error)
        {
            if (error && refundAmount > 0 && StillInBase())
            {
                long amount = refundAmount;
                refundAmount = 0;
                bool refunded = BossRushMoneyTransfer.TryAdd(amount, "ModMapTravel");
                Debug.LogWarning("[ModMapTravel] 出发失败，退入场费 " + amount + " ok=" + refunded + "：" + message);
                if (refunded) message = (string.IsNullOrEmpty(message) ? "" : message + "\n") + Text.Refunded(amount);
            }
            Notify(message);
        }

        /// <summary>末班编组站：先照官方出发进仓库区（剪票口那条路本来也是从仓库区转车），站稳后由 <see cref="TickTransfer"/> 接着转车。</summary>
        private void StartTransfer(long paid)
        {
            transferPending = true;
            transferFee = paid;
            transferFromScene = SceneManager.GetActiveScene().handle;
            transferDeadline = Time.unscaledTime + TransferTimeoutSeconds;
            transferReadyAt = 0f;
            LevelManager.loadLevelBeaconIndex = 0;
            SceneLoader.Instance.LoadScene(TransferSceneId, null, false).Forget();
        }

        private void TickTransfer()
        {
            float now = Time.unscaledTime;
            Scene scene = SceneManager.GetActiveScene();
            ModMapTravelDestination dest = ModMapTravelCatalog.Find(LastShiftRaidScene.SceneId);
            if (now > transferDeadline)
            {
                transferPending = false;
                // 一直没离开基地（加载没起来）就退钱；已经离开基地的不退。
                bool stillHome = scene.handle == transferFromScene && !SceneLoader.IsSceneLoading;
                bool refunded = stillHome && BossRushMoneyTransfer.TryAdd(transferFee, "ModMapTravel");
                Debug.LogWarning("[ModMapTravel] 转车超时，没有进到仓库区 refunded=" + refunded);
                Notify(refunded ? Text.TransferFailed + "\n" + Text.Refunded(transferFee) : Text.TransferFailed);
                return;
            }
            if (scene.handle == transferFromScene || SceneLoader.IsSceneLoading || !LevelManager.LevelInited
                || CharacterMainControl.Main == null || LevelManager.Instance == null)
            {
                transferReadyAt = 0f;
                return;
            }
            if (!LevelManager.Instance.IsRaidMap || !string.IsNullOrEmpty(FieldAdventureSupport.ModRaidSceneIdOf(scene)))
            {
                // 没落在仓库区（回了基地或别处）：这趟作罢，钱已随离开基地生效，不再转车。
                transferPending = false;
                Debug.LogWarning("[ModMapTravel] 转车落点不是仓库区出击：" + scene.name);
                Notify(Text.TransferFailed);
                return;
            }
            if (transferReadyAt <= 0f) { transferReadyAt = now + TransferSettleSeconds; return; }
            if (now < transferReadyAt) return;
            transferPending = false;
            // 转车这一步失败（还没开始切场景）就把入场费退回，玩家人在仓库区，还能自己去剪票口。
            refundAmount = transferFee;
            refundScene = scene.handle;
            refundUntil = now + RefundWindowSeconds;
            Debug.Log("[ModMapTravel] TRANSFER " + LastShiftRaidScene.SceneId + " from " + scene.name);
            LastShiftSession.Enter(owner, (message, error) => Report(dest, message, error));
        }

        private bool StillInBase()
        {
            return SceneManager.GetActiveScene().handle == refundScene && !SceneLoader.IsSceneLoading;
        }

        private void TickRefund()
        {
            // 场景开始切换就算走成了；超时也不再认退款。
            if (SceneLoader.IsSceneLoading || SceneManager.GetActiveScene().handle != refundScene || Time.unscaledTime > refundUntil)
                refundAmount = 0;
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
            internal static string TransferFailed { get { return L10n.T("没赶上转车，这趟没去成末班编组站。", "Missed the transfer, so this trip didn't reach Last Shift Yard."); } }
            internal static string MarkFailed { get { return L10n.T("记号没钉上，缓口气再试。", "Couldn't mark it just now. Try again in a moment."); } }
        }
    }
}
