using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    [Serializable]
    internal sealed class TidegateCoopLootState
    {
        public int Opened;
        public bool KeyHeld, CabinetOpened, ManifestRead;
        public string[] Routes, SearchedBuried;
    }

    internal sealed partial class TidegateLoot
    {
        private void Open(Point point)
        {
            if (point.Opened) return;
            point.Opened = true;
            opened++;
            if (point.Id == shiftKeyBox && !carryingShiftKey && !openedCabinet) TakeShiftKey();
            else if (point.Id == ForemanCabinet && carryingShiftKey)
            {
                openedCabinet = true; carryingShiftKey = false;
                ClearKeyPin();
                if (announce != null) announce(L10n.T("轮班钥匙留在锁孔里。领班柜已打开。", "The shift key stays in the lock. The foreman's cabinet is open."), false);
            }
            if (closed) return;
            ReadDelivery(point);
            if (closed || !BossRushCoop.HasWorldAuthority) return;
            // 收集品额外一格排在货单装货之后：货单占的是预留的末格，先塞收集品会把它挤掉。
            // 危险箱算高价值；水下箱已有 5–6 档大奖预算，收集品最高 4 档。
            bool risky = point.Kind == "buried" || point.Kind == "wreck" || point.Kind == "safe" || point.Kind == "locker" || point.Kind == "vault";
            int boxCap = IsUnderwaterContainer(point.Id, point.Kind) ? CollectibleTuning.TidegateUnderwaterQualityCap : CollectibleTuning.MaxQuality;
            CollectibleLootRuntime.NotifyModBoxFirstOpened(point.Box, CollectibleSeries.Tidegate,
                risky ? CollectibleBoxTier.High : CollectibleBoxTier.Normal,
                boxCap);
            RaidTierLootRuntime.NotifyModBoxFirstOpened(point.Box, boxCap);
        }

        internal bool TryOpenRemote(string id, CharacterMainControl requester)
        {
            if (closed || !BossRushCoop.IsHost || requester == null || string.IsNullOrEmpty(id) || id.Length > 80) return false;
            Point point = points.Find(candidate => candidate.Id == id);
            if (point == null || point.Box == null || !point.Box.isActiveAndEnabled || IsFlooded(point) || Locked(point)
                || (requester.transform.position - point.Box.transform.position).sqrMagnitude > 16f) return false;
            Open(point);
            return true;
        }

        internal TidegateCoopLootState CaptureCoop()
        {
            var routes = new string[offers.Count];
            for (int i = 0; i < offers.Count; i++) routes[i] = offers[i].Route.Place;
            var buried = new List<string>();
            foreach (Point point in points) if (point.Kind == "buried" && (point.Opened || point.Failed)) buried.Add(point.Id);
            return new TidegateCoopLootState { Opened = opened, KeyHeld = carryingShiftKey, CabinetOpened = openedCabinet,
                ManifestRead = cargoHinted, Routes = routes, SearchedBuried = buried.ToArray() };
        }

        internal void ApplyCoop(TidegateCoopLootState state)
        {
            if (state == null || state.Opened < opened || state.Opened > points.Count || state.Routes == null || state.Routes.Length > 2) return;
            opened = state.Opened;
            if (state.SearchedBuried != null && state.SearchedBuried.Length <= points.Count)
                foreach (Point point in points) if (point.Kind == "buried" && !point.Opened)
                    point.Opened = Array.IndexOf(state.SearchedBuried, point.Id) >= 0;
            if (state.KeyHeld && !carryingShiftKey && !state.CabinetOpened) TakeShiftKey();
            if (state.CabinetOpened && !openedCabinet) { openedCabinet = true; carryingShiftKey = false; ClearKeyPin(); }
            for (int i = offers.Count - 1; i >= 0; i--)
                if (Array.IndexOf(state.Routes, offers[i].Route.Place) < 0) RetireOffer(offers[i], false);
            if (state.ManifestRead && !cargoHinted) RevealOffers(false);
        }
    }
}
