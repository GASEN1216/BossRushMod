using System;
using Duckov.Economy;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 快速出发（owner 2026-12-18）：官方出发地图末尾挂上 Mod 图，先锁着；
    /// 玩家在图里找到传送路牌、读条钉上记号后开放；每趟按官方确认流程付入场费出发。
    /// 本模块持有开放记录、出击图里的路牌、出发与失败退款；出发地图的界面在 <see cref="ModMapTravelSelection"/>。
    /// </summary>
    internal sealed class ModMapTravelRuntimeModule : BossRushRuntimeModuleBase
    {
        private const float ScanInterval = 1f;
        private const int MaxPlaceAttempts = 20;
        // 购票即占用出发入口。同一笔交易跟到地图确认入场，或退回原存档为止。
        internal sealed class Departure
        {
            internal ModMapTravelDestination Destination;
            internal int Slot, Origin;
            internal long Amount;
            internal bool AwaitDispatch = true;
            internal Action<string, bool> Receipt;
        }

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
        private Departure pending;
        private int departureNumber;

        public override string ModuleName { get { return "ModMapTravel"; } }

        internal static ModMapTravelRuntimeModule Current { get { return current; } }
        internal int SlotRevision { get; private set; }
        internal bool MarkSavePending { get { return persistence != null && persistence.SavePending; } }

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
            if (pending != null && StillInBase(pending)) TryRefund(pending);
            if (persistence != null) persistence.Dispose();
            persistence = null;
            data = null;
            pending = null;
            departureNumber++;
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
            if (pending != null) TickRefund();
            float now = Time.unscaledTime;
            if (now < nextScan) return;
            nextScan = now + ScanInterval;
            TryPlaceSignpost();
        }

        // ---------------- 开放记录 ----------------

        private void OnSlotChanged()
        {
            // 即便重读的是同一槽，也不能让读档前开始的读条写进新一轮游戏。
            SlotRevision++;
            placedScene = attemptScene = placeAttempts = 0;
            nextScan = 0f;
            pending = null;
            departureNumber++;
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

        // 万间的路牌是地图剧情档的即时记录。只认该槽的 signpost，避免两份存档分开写时一份成功一份失败。
        internal bool IsUnlocked(string id)
        {
            // 即便该图另有自己的开放记录，付款与退款也要绑定共享交易所打开的存档槽。
            if (!EnsureData()) return false;
            if (id == MyriadRaidScene.SceneId)
                return MyriadRuntimeModule.Persistence != null && MyriadRuntimeModule.Persistence.Load().Signpost;
            return data.Has(id);
        }

        internal bool CanMark(ModMapTravelDestination dest)
        {
            if (dest == null || !ModMapTravelCatalog.Offered(dest)) return false;
            if (dest.Id == MyriadRaidScene.SceneId)
                return MyriadRuntimeModule.Persistence != null && MyriadRuntimeModule.Persistence.Writable;
            return EnsureData() && persistence.Writable;
        }

        internal bool Unlock(ModMapTravelDestination dest)
        {
            if (!CanMark(dest)) return false;
            // 重钉必须重新提交。已亮灯只说明本次读到过记号，不能证明上一笔已落盘。
            if (dest.Id == MyriadRaidScene.SceneId)
                return MyriadRuntimeModule.Persistence.PinSignpost();
            int revision = SlotRevision;
            ModMapTravelData next = data.With(dest.Id);
            if (!persistence.Store(next) || revision != SlotRevision || openedSlot != SavesSystem.CurrentSlot) return false;
            data = next;
            Debug.Log("[ModMapTravel] UNLOCKED " + dest.Id);
            return true;
        }

        // ---------------- 出发 ----------------

        internal string LockedReason(ModMapTravelDestination dest)
        {
            return CanMark(dest) ? Text.Locked(dest) :
                L10n.T("暂时无法读写路牌记录，请检查当前存档。", "Can't read or update signposts. Please check your current save.");
        }

        /// <summary>出发地图里点开这张图前的门：开放了、这张图现在进得去。reason 是给玩家看的一句话。</summary>
        internal bool CanDepart(ModMapTravelDestination dest, out string reason)
        {
            reason = null;
            if (dest == null || owner == null || !ModMapTravelCatalog.Offered(dest)) { reason = Text.Unavailable; return false; }
            if (!IsUnlocked(dest.Id)) { reason = LockedReason(dest); return false; }
            if (pending != null) { reason = Text.Busy; return false; }
            string id = dest.Id;
            if (id == LastShiftRaidScene.SceneId) return LastShiftSession.CanEnter(owner, false, out reason);
            if (id == TidegateRaidScene.SceneId) return departures[IndexOf(id)] != null ? TidegateSession.CanEnter(owner, out reason) : Fail(out reason);
            if (id == MoonwatchRaidScene.SceneId)
            {
                if (departures[IndexOf(id)] == null) return Fail(out reason);
                if (MoonwatchSession.CanEnter(owner, out reason)) return true;
                if (string.IsNullOrEmpty(reason))
                    reason = L10n.T("望月川路牌已钉好。请先激活农场的两处信标。", "Moonwatch signpost marked. Activate both farm beacons first.");
                return false;
            }
            if (id == MyriadRaidScene.SceneId) return departures[IndexOf(id)] != null ? MyriadSession.CanTravel(owner, out reason) : Fail(out reason);
            // 航线那一问 CanEnter 里就有，排在查文件之后：漏装资源包时要说「少了天空岛的资源」，别把人支去找杰夫
            if (id == SkyIslandSceneReferenceBridge.SceneId) return SkyIslandSession.CanEnter(owner, out reason);
            return Fail(out reason);
        }

        private static bool Fail(out string reason)
        {
            reason = Text.Unavailable;
            return false;
        }

        // 免费入口与快速出发共用。预读场景包时官方 IsSceneLoading 仍为 false。
        internal static bool IsDepartureBusy(ModBehaviour host)
        {
            return (current != null && current.pending != null && current.pending.AwaitDispatch)
                || host.GetComponent<MyriadSession>() != null
                || host.GetComponent<MoonwatchSession>() != null || host.GetComponent<TidegateSession>() != null
                || host.GetComponent<SkyIslandSession>() != null || host.GetComponent<LastShiftSession>() != null
                || host.GetComponent<ArenaPrototypeSession>() != null;
        }

        internal Departure TryPay(ModMapTravelDestination dest, Cost cost, out string reason)
        {
            reason = Text.Unavailable;
            if (pending != null || current != this || dest == null || dest.Fee <= 0 || cost.money != dest.Fee
                || (cost.items != null && cost.items.Length != 0) || openedSlot != SavesSystem.CurrentSlot
                || EconomyManager.Instance == null) return null;

            long account = EconomyManager.Money, cash = EconomyManager.Cash;
            var trip = new Departure { Destination = dest, Slot = openedSlot, Origin = SceneManager.GetActiveScene().handle };
            pending = trip;
            bool paid = false;
            try { paid = cost.Pay(); }
            catch (Exception e) { Debug.LogWarning("[ModMapTravel] 付款通知异常，核对实扣金额：" + e.Message); }
            if (pending != trip || trip.Slot != SavesSystem.CurrentSlot) return null;
            // 官方先扣账户，派发余额通知，再扣背包现金。通知抛错时可能只扣了前一笔。
            if (paid) trip.Amount = dest.Fee;
            else
            {
                long fromAccount = Math.Min(dest.Fee, Math.Max(0L, account - EconomyManager.Money));
                long fromCash = Math.Min(dest.Fee - fromAccount, Math.Max(0L, cash - EconomyManager.Cash));
                trip.Amount = fromAccount + fromCash;
            }
            if (trip.Amount == dest.Fee) return trip;
            reason = L10n.T("入场费支付未完成，请稍后再试。", "Entry payment incomplete. Please try again later.");
            CancelDeparture(trip);
            return null;
        }

        internal void CancelDeparture(Departure trip)
        {
            if (pending != trip || !trip.AwaitDispatch) return;
            trip.AwaitDispatch = false;
            if (trip.Amount == 0) pending = null;
            else if (StillInBase(trip)) TryRefund(trip);
        }

        internal void Depart(Departure trip)
        {
            if (pending != trip || !trip.AwaitDispatch) return;
            if (owner == null || trip.Slot != SavesSystem.CurrentSlot || !StillInBase(trip))
            {
                CancelDeparture(trip);
                return;
            }
            ModMapTravelDestination dest = trip.Destination;
            int currentDeparture = ++departureNumber;
            Action<string, bool> report = (message, error) =>
            {
                if (currentDeparture != departureNumber) return;
                if (error && pending == trip && StillInBase(trip)) TryRefund(trip);
                Notify(message);
            };
            trip.Receipt = report;
            trip.AwaitDispatch = false;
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
                Debug.Log("[ModMapTravel] DEPART " + id + " fee=" + dest.Fee);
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

        internal void ConfirmEntry(Action<string, bool> receipt)
        {
            // 免费入口或旧会话的回调无权结清新一趟的入场费。
            if (receipt != null && pending != null && ReferenceEquals(receipt, pending.Receipt)) pending = null;
        }

        private void TryRefund(Departure trip)
        {
            long amount = trip.Amount;
            if (amount <= 0 || trip.Slot != SavesSystem.CurrentSlot || EconomyManager.Instance == null) return;
            if (EconomyManager.Money > long.MaxValue - amount) return;
            // 同步通知可能重入或换档。到账前保留交易、暂时置零，未到账才恢复原金额。
            trip.Amount = 0;
            if (!BossRushMoneyTransfer.TryAdd(amount, "ModMapTravel"))
            {
                if (pending == trip && trip.Slot == SavesSystem.CurrentSlot) trip.Amount = amount;
                return;
            }
            if (pending != trip) return;
            pending = null;
            Debug.LogWarning("[ModMapTravel] 出发失败，已退入场费 " + amount);
            Notify(Text.Refunded(amount));
        }

        private static bool StillInBase(Departure trip)
        {
            return SceneManager.GetActiveScene().handle == trip.Origin && !SceneLoader.IsSceneLoading;
        }

        private void TickRefund()
        {
            Departure trip = pending;
            if (trip.Slot != SavesSystem.CurrentSlot) { pending = null; return; }
            // 成功装配会清除交易。未确认的等会话释放、原档基地与钱包恢复后再退，不因换图或超时放弃。
            if (!SceneLoader.IsSceneLoading && LevelManager.AfterInit && LevelManager.Instance != null
                && LevelManager.Instance.IsBaseLevel && owner != null && !IsDepartureBusy(owner))
                TryRefund(trip);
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
            if (dest == null || !ModMapTravelCatalog.Offered(dest)) { placedScene = scene.handle; return; }
            if (id == MyriadRaidScene.SceneId)
            {
                if (MyriadRuntimeModule.SignpostAnchor == null || MyriadRuntimeModule.Persistence == null) return;
            }
            if (!EnsureData()) return;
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
            internal static string Marked(ModMapTravelDestination d, bool pending)
            {
                if (d.Id == MyriadRaidScene.SceneId)
                    return L10n.T("去万间的路牌钉好了。请回到基地完成存档。", "The sign for the Myriad is up. Return to base to finish saving.");
                if (pending)
                    return L10n.T("路牌钉好了。请回到基地完成存档，之后可直达" + d.NameCN + "（每趟入场费 " + d.Fee + "）。",
                        "Signpost marked. Return to base to finish saving and travel directly to " + d.NameEN + " (" + d.Fee + " per trip).");
                return L10n.T("路牌钉好了。回基地打开出发地图，就能直接去" + d.NameCN + "（每趟入场费 " + d.Fee + "）。",
                    "Signpost marked. Back at base, pick " + d.NameEN + " straight from the departure map (entry fee " + d.Fee + " per trip).");
            }
            internal static string MarkFailed { get { return L10n.T("记号没钉上，缓口气再试。", "Couldn't mark it just now. Try again in a moment."); } }
        }
    }
}
