using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    [Serializable]
    internal sealed class TidegateCoopAttackState
    {
        public int Actor;
        public Vector3 Position;
        public float Radius, Charge;
        public Color Tint;
    }

    internal sealed partial class TidegateSession
    {
        [Serializable]
        private sealed class WorldState
        {
            public string Travel;
            public TidegateCoopWaterState Water;
            public TidegateCoopLootState Loot;
            public TidegateCoopCraneState Crane;
            public int Devices;
            public int[] Actors;
            public float RevealSeconds;
            public TidegateCoopAttackState[] Attacks;
        }

        [Serializable]
        private sealed class Receipt
        {
            public string Travel, WheelRequest;
            public bool WheelAccepted, WheelApplied;
            public int Page = -1;
        }

        private ModRaidCoopTravel coopTravel;
        private CoopGameplayChannel<WorldState> coopChannel;
        private CoopPersonalDelivery<Receipt> coopDelivery;
        private ModRaidCoopTransactions transactions;
        private string wheelRequest, wheelOwner, wheelOwnerAsset, wheelOwnerEpoch, wheelApproval;
        private WorldState pendingWorld;
        private float retryExtractionAt;

        internal bool CoopTravelActive { get { return !closed && !returning && !returnRequested; } }

        private void SubscribeCoop()
        {
            if (coopTravel == null) return;
            coopChannel = new CoopGameplayChannel<WorldState>("Tidegate", CaptureWorld, ApplyWorld, ExecuteCoopCommand);
            coopDelivery = new CoopPersonalDelivery<Receipt>("tidegate.raid", ApplyReceipt);
            transactions = new ModRaidCoopTransactions();
        }

        private bool IsWorldSessionValid()
        {
            if (coopTravel == null) return IsSessionValid();
            return !closed && moved && !returning && root != null && entryScene.isLoaded && !SceneLoader.IsSceneLoading
                && coopTravel.CanContinue && BossRushCoop.HasBoundScene && BossRushCoop.AnyPlayerAlive;
        }

        private void TickCoop()
        {
            if (coopChannel == null) return;
            coopChannel.Tick(Time.unscaledDeltaTime);
            coopDelivery.Tick(Time.unscaledDeltaTime);
            if (BossRushCoop.IsHost && wheelOwner != null)
            {
                BossRushCoopPlayer requester = BossRushCoop.FindPlayer(wheelOwner);
                if (requester == null || !requester.IsConnected || requester.AssetId != wheelOwnerAsset || requester.ReadyEpoch != wheelOwnerEpoch) ReleaseWheelLock();
            }
            if (pendingWorld != null && IsWorldSessionValid())
            {
                WorldState state = pendingWorld;
                pendingWorld = null;
                ApplyWorld(state);
            }
        }

        private void TickWorldWhileDead()
        {
            try { TickCoop(); } catch (Exception e) { TickFault("coop", e); }
            if (!BossRushCoop.IsHost) return;
            try { if (tide != null) tide.Tick(Time.deltaTime); } catch (Exception e) { TickFault("tide", e); }
            try { if (loot != null) loot.Tick(player); } catch (Exception e) { TickFault("loot", e); }
            try { if (enemies != null) enemies.Tick(); } catch (Exception e) { TickFault("enemies", e); }
            try { if (devices != null) devices.Tick(); } catch (Exception e) { TickFault("devices", e); }
            try { if (hazards != null) hazards.TickCraneWhileHostDead(Time.deltaTime); } catch (Exception e) { TickFault("crane", e); }
        }

        private WorldState CaptureWorld()
        {
            if (!IsWorldSessionValid() || tide == null) return null;
            return new WorldState { Travel = coopTravel.TravelId, Water = tide.CaptureCoop(),
                Devices = devices == null ? 0 : devices.CoopFlags(), Loot = loot == null ? null : loot.CaptureCoop(),
                Crane = hazards == null ? null : hazards.CaptureCrane(),
                Actors = enemies == null ? null : enemies.CaptureCoopActors(), RevealSeconds = enemies == null ? 0f : enemies.CoopRevealSeconds,
                Attacks = enemies == null ? null : enemies.CaptureCoopAttacks() };
        }

        private void ApplyWorld(WorldState state)
        {
            if (!BossRushCoop.IsClient || state.Travel != coopTravel.TravelId) return;
            if (!IsWorldSessionValid()) { pendingWorld = state; return; }
            pendingWorld = null;
            if (tide != null) tide.ApplyCoop(state.Water);
            if (devices != null) devices.ApplyCoopFlags(state.Devices);
            if (loot != null) loot.ApplyCoop(state.Loot);
            if (hazards != null) hazards.ApplyCrane(state.Crane);
            if (enemies != null)
            {
                enemies.ApplyCoopActors(state.Actors, state.RevealSeconds);
                enemies.ApplyCoopAttacks(state.Attacks);
            }
        }

        private void RequestCoopDevice(int index)
        {
            if (!IsSessionValid() || coopChannel == null) return;
            if (!TidegateDevices.NeedsHandwheel(index))
            {
                coopChannel.RequestRepeat("device", index);
                return;
            }
            if (wheelRequest != null) return;
            TidegateInventory.Reservation reservation;
            if (!TidegateInventory.Reservation.TryCreate(TidegateInventory.FindCarried(player, BossRushItemIds.TidegateHandwheel),
                false, out reservation)) return;
            wheelRequest = Guid.NewGuid().ToString("N");
            string asset = BossRushCoop.LocalAssetId;
            CharacterMainControl original = player;
            if (!transactions.Reserve(wheelRequest, reservation.Commit,
                () => reservation.Rollback(asset == BossRushCoop.LocalAssetId && ReferenceEquals(original, CharacterMainControl.Main))))
            { reservation.Dispose(); wheelRequest = null; return; }
            if (!coopChannel.Request("device", index, wheelRequest))
            {
                transactions.CancelUnsent(wheelRequest);
                wheelRequest = null;
            }
        }

        private void ExecuteCoopCommand(CoopGameplayCommand command)
        {
            if (!IsWorldSessionValid()) return;
            BossRushCoopPlayer requester = BossRushCoop.FindPlayer(command.PlayerId);
            if (requester == null) return;
            if ((command.Action == "wheel_paid" || command.Action == "wheel_cancel") && devices != null && TidegateDevices.NeedsHandwheel(command.Value)
                && requester.Id == wheelOwner && command.AssetId == wheelOwnerAsset
                && command.ReadyEpoch == wheelOwnerEpoch && command.Text == wheelApproval)
            {
                if (command.Action == "wheel_paid" && devices.TryApplyPaidWheel(command.Value))
                    coopDelivery.Deliver(requester.Id, coopTravel.TravelId + ":wheel-paid:" + command.Text,
                        new Receipt { Travel = coopTravel.TravelId, WheelRequest = command.Text, WheelApplied = true }, command.AssetId);
                ReleaseWheelLock();
                return;
            }
            if (!requester.IsAlive || requester.Character == null) return;
            if (command.Action == "loot" && loot != null && loot.TryOpenRemote(command.Text, requester.Character))
            {
                int page = TidegateLoot.PageIndexOf(command.Text);
                if (page >= 0) coopDelivery.Deliver(requester.Id, coopTravel.TravelId + ":page:" + page,
                    new Receipt { Travel = coopTravel.TravelId, Page = page }, command.AssetId);
            }
            else if (command.Action == "device" && devices != null)
            {
                Guid request;
                bool wheel = TidegateDevices.NeedsHandwheel(command.Value);
                if (wheel && !Guid.TryParseExact(command.Text, "N", out request)) return;
                if (!wheel) { devices.TryUseRemote(command.Value, requester.Character); return; }
                bool accepted = wheelOwner == null && devices.CanUseRemote(command.Value, requester.Character);
                if (accepted)
                {
                    wheelOwner = requester.Id;
                    wheelOwnerAsset = command.AssetId;
                    wheelOwnerEpoch = command.ReadyEpoch;
                    wheelApproval = command.Text;
                    devices.WheelReserved = true;
                }
                coopDelivery.Deliver(requester.Id, coopTravel.TravelId + ":wheel:" + command.Text,
                    new Receipt { Travel = coopTravel.TravelId, WheelRequest = command.Text, WheelAccepted = accepted }, command.AssetId);
            }
        }

        private bool ApplyReceipt(Receipt receipt)
        {
            if (receipt.Travel != coopTravel.TravelId) return false;
            if (receipt.WheelRequest != null)
            {
                if (transactions == null || coopChannel == null) return false;
                if (receipt.WheelRequest != wheelRequest) return true;
                if (receipt.WheelApplied) { transactions.ForgetCompleted(wheelRequest); wheelRequest = null; return true; }
                if (receipt.WheelAccepted && !IsSessionValid() && !transactions.IsCommitted(wheelRequest))
                {
                    transactions.CancelUnsent(wheelRequest);
                    wheelRequest = null;
                    return coopChannel.RequestRepeat("wheel_cancel", TidegateDevices.HandwheelIndex, receipt.WheelRequest);
                }
                if (!transactions.Complete(wheelRequest, receipt.WheelAccepted)) return false;
                if (receipt.WheelAccepted)
                    return coopChannel.RequestRepeat("wheel_paid", TidegateDevices.HandwheelIndex, wheelRequest);
                transactions.ForgetCompleted(wheelRequest);
                wheelRequest = null;
                return true;
            }
            if (receipt.Page < 0 || receipt.Page >= TidegateStory.PageCount) return true;
            OnLootOpened(TidegateLoot.StoryContainers[receipt.Page, 0]);
            TidegateStoryData current = TidegateStory.Current;
            return current != null && (current.Pages & (1 << receipt.Page)) != 0;
        }

        private void ReleaseWheelLock()
        {
            wheelOwner = wheelOwnerAsset = wheelOwnerEpoch = wheelApproval = null;
            if (devices != null) devices.WheelReserved = false;
        }

        private void RequestCoopReturn(string exitId)
        {
            if (lease == null || lease.IsReturning || Time.unscaledTime < retryExtractionAt) return;
            retryExtractionAt = Time.unscaledTime + 3f;
            if (extraction != null) extraction.HideCountdown();
            Status(TidegateText.ExitName(exitId) + L10n.T(" · 已发起返航投票", " · Return vote requested"), false);
            lease.ReturnToBase(true);
        }

        private void DisposeCoop()
        {
            if (coopChannel != null) coopChannel.Dispose();
            if (coopDelivery != null) coopDelivery.Dispose();
            coopChannel = null;
            coopDelivery = null;
            pendingWorld = null;
            if (transactions != null) transactions.Dispose();
            transactions = null;
            ReleaseWheelLock();
        }
    }

    internal sealed partial class TidegateEnemies
    {
        private readonly Dictionary<int, LineRenderer> coopAttacks = new Dictionary<int, LineRenderer>();

        internal TidegateCoopAttackState[] CaptureCoopAttacks()
        {
            var states = new List<TidegateCoopAttackState>();
            foreach (Slot slot in slots)
            {
                if (slot.Character == null || slot.Kind != "boss" && slot.Role != TidegateEnemyRole.Gunner) continue;
                int id = BossRushCoop.GetAiId(slot.Character);
                if (id == 0) continue;
                TidegateCoopAttackState warning;
                if (slot.Kind == "boss")
                {
                    var boss = slot.Character.GetComponent<TidegateSandBoss>();
                    warning = boss == null ? null : boss.CaptureCoopAttack(id);
                }
                else
                {
                    var gunner = slot.Character.GetComponent<TidegateGunner>();
                    warning = gunner == null ? null : gunner.CaptureCoopAttack(id);
                }
                if (warning != null) states.Add(warning);
            }
            return states.ToArray();
        }

        internal void ApplyCoopAttacks(TidegateCoopAttackState[] states)
        {
            if (!BossRushCoop.IsClient || closed || states == null || states.Length > 32) return;
            var current = new HashSet<int>();
            foreach (var state in states)
            {
                if (state == null || state.Actor == 0 || !(state.Radius > 0f && state.Radius <= 20f) || !current.Add(state.Actor)) continue;
                LineRenderer line;
                if (!coopAttacks.TryGetValue(state.Actor, out line) || line == null)
                {
                    line = SkyIslandBossForge.CreateGroundRing(world.Root.transform, state.Position);
                    if (line == null) continue;
                    coopAttacks[state.Actor] = line;
                }
                line.transform.position = state.Position;
                SkyIslandBossForge.SetRing(line, state.Radius, Mathf.Clamp01(state.Charge), state.Tint);
            }
            var expired = new List<int>();
            foreach (int id in coopAttacks.Keys) if (!current.Contains(id)) expired.Add(id);
            foreach (int id in expired)
            {
                SkyIslandBossForge.ReleaseRing(coopAttacks[id]);
                coopAttacks.Remove(id);
            }
        }

        private void DisposeCoopAttacks()
        {
            foreach (LineRenderer line in coopAttacks.Values) SkyIslandBossForge.ReleaseRing(line);
            coopAttacks.Clear();
        }
    }
}
