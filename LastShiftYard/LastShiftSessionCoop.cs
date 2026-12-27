using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class LastShiftSession
    {
        internal const int ReturnVisitFlag = 1, PresetFlag = 2;
        private const string Cabinet = "stamp";
        internal const string StampTravelKey = "BossRush_LastShift_StampTravel";
        private const float DeviceReachSquared = 9f;
        private ModRaidCoopTravel travel;
        private CoopGameplayChannel<WorldState> channel;
        private CoopPersonalDelivery<PersonalEvent> personal;
        private bool networked, hasCoopState, signedCargo, bossTrainDefeated, storyCommitted;
        private readonly HashSet<Item> arrivalStamps = new HashSet<Item>();
        private readonly Dictionary<string, bool> cabinetEligibility = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly HashSet<string> trainImpacts = new HashSet<string>(StringComparer.Ordinal);
        private ModRaidCoopTransactions payments;
        private string stampRequest, cabinetWinner, cabinetPayment, cabinetAsset, cabinetEpoch;
        private bool cabinetOpened;
        private bool sentStampEligibility;

        [Serializable]
        private sealed class WorldState
        {
            public string Travel;
            public LastShiftTimetable.State Train;
            public LastShiftLoot.BoxState[] Boxes;
            public LastShiftEscortChief.CoopState Chief;
            public LastShiftSpiker.Warning[] Hammers;
            public LastShiftEnemies.LeaderCoopState[] Leaders;
            public LastShiftEnemies.TrolleyCoopState[] Trolleys;
            public float DispatchNotice, Steam, SteamCooldown, BuzzerCooldown;
            public int DispatchLine, BuzzerCount;
            public int Signatures;
            public bool CargoSigned, StoreAlarm, TrainChiefDown;
        }

        [Serializable]
        private sealed class PersonalEvent
        {
            public string Travel, Request;
            public bool TrainImpact, CabinetAccepted, CabinetOpened;
        }

        internal bool CoopTravelActive { get { return !closed && !returning && !returnRequested; } }

        internal static int CaptureTravelFlags()
        {
            return (LastShiftStory.Runs > 0 ? ReturnVisitFlag : 0) | (LastShiftStory.Journal ? PresetFlag : 0);
        }

        private bool IsWorldSessionValid()
        {
            if (!networked) return IsSessionValid();
            return BossRushCoop.HasWorldAuthority && !closed && ready && !returning && root != null && entryScene.isLoaded
                && travel.CanContinue && BossRushCoop.HasBoundScene && !SceneLoader.IsSceneLoading && BossRushCoop.AnyPlayerAlive;
        }

        private void SubscribeCoop()
        {
            channel = new CoopGameplayChannel<WorldState>(LastShiftRaidScene.SceneId, CaptureWorld, ApplyWorld, ExecuteCommand);
            personal = new CoopPersonalDelivery<PersonalEvent>(LastShiftRaidScene.SceneId, ApplyPersonal);
            payments = new ModRaidCoopTransactions();
            BossRushCoop.PlayerDisconnected += OnCoopPlayerDisconnected;
            hasCoopState = BossRushCoop.IsHost;
        }

        private void TickCoop()
        {
            if (channel == null) return;
            if (BossRushCoop.IsHost && !cabinetOpened && cabinetWinner != null)
            {
                BossRushCoopPlayer payer = BossRushCoop.FindPlayer(cabinetWinner);
                if (payer == null || !payer.IsConnected || payer.AssetId != cabinetAsset || payer.ReadyEpoch != cabinetEpoch)
                    ClearCabinetLease();
            }
            if (!sentStampEligibility && BossRushCoop.IsClient)
                sentStampEligibility = channel.Request("stamp_arrival", flag: arrivalStamps.Count > 0);
            channel.Tick(Time.unscaledDeltaTime);
            if (personal != null) personal.Tick(Time.unscaledDeltaTime);
            if (enemies != null)
            {
                enemies.TickChiefReplica();
                enemies.TickHammerWarnings();
                enemies.TickLeaderReplicas();
            }
        }

        private void OnCoopPlayerDisconnected(string id)
        {
            if (!cabinetOpened && id == cabinetWinner) ClearCabinetLease();
        }

        private WorldState CaptureWorld()
        {
            if (!BossRushCoop.IsHost || !ready || trains == null) return null;
            return new WorldState { Travel = travel.TravelId, Train = trains.Timetable.Capture(), DispatchNotice = trains.NoticeLeft,
                DispatchLine = trains.NoticeLine, Boxes = loot == null ? null : loot.CaptureWorld(), CargoSigned = loot != null && loot.CargoClaimed, Signatures = loot == null ? 0 : loot.Signatures,
                StoreAlarm = alarmRaised, TrainChiefDown = enemies != null && enemies.BossRodeTrain && enemies.BossDefeated,
                Steam = enemies == null ? 0f : enemies.SteamLeft, SteamCooldown = enemies == null ? 0f : enemies.SteamCooldownLeft,
                BuzzerCooldown = enemies == null ? 0f : enemies.BuzzerCooldownLeft, BuzzerCount = enemies == null ? 0 : enemies.BuzzerCount,
                Chief = enemies == null ? null : enemies.CaptureChief(),
                Hammers = enemies == null ? null : enemies.CaptureHammers(),
                Leaders = enemies == null ? null : enemies.CaptureLeaders(), Trolleys = enemies == null ? null : enemies.CaptureTrolleys() };
        }

        private void ApplyWorld(WorldState value)
        {
            if (!BossRushCoop.IsClient || !ready || trains == null || value.Travel != travel.TravelId) return;
            if (!trains.ApplyWorld(value.Train, value.DispatchLine, value.DispatchNotice, hasCoopState)) return;
            if (loot != null) loot.ApplyWorld(value.Boxes, value.CargoSigned, value.Signatures);
            if (enemies != null)
            {
                enemies.ApplyWorld(value.Steam, value.SteamCooldown, value.BuzzerCooldown, value.BuzzerCount, hasCoopState);
                enemies.ApplyChief(value.Chief);
                enemies.ApplyHammers(value.Hammers);
                enemies.ApplyLeaders(value.Leaders);
                enemies.ApplyTrolleys(value.Trolleys);
            }
            if (hasCoopState && value.StoreAlarm && !alarmRaised)
                Status(L10n.T("库房警铃响了。", "The store alarm is ringing."), true);
            if (!hasCoopState) lastPhase = trains.Timetable.Phase;
            alarmRaised = value.StoreAlarm;
            bossTrainDefeated = value.TrainChiefDown;
            hasCoopState = true;
        }

        private void RequestDevice(string action) { RequestDevice(action, 0); }

        private void RequestDevice(string action, int value)
        {
            if (!IsSessionValid() || channel == null) return;
            if (action == Cabinet && BossRushCoop.IsClient)
            {
                RequestCabinet();
                return;
            }
            if (BossRushCoop.IsClient) channel.Request(action, value);
            else if (BossRushCoop.IsHost)
                ExecuteDevice(player, BossRushCoop.LocalPlayerId, action, value, null);
        }

        private void ExecuteCommand(CoopGameplayCommand command)
        {
            if (!IsWorldSessionValid()) return;
            BossRushCoopPlayer requester = BossRushCoop.FindPlayer(command.PlayerId);
            if (requester == null || requester.AssetId != command.AssetId) return;
            if (command.Action == "stamp_paid")
            {
                // 钢印在他那边已经销毁：付款途中倒下也照样开柜，否则钢印白扣、柜子整局锁死。
                CompleteRemoteCabinet(requester, command);
                return;
            }
            if (!requester.IsAlive) return;
            if (command.Action == "stamp_arrival")
            {
                // 客端私有背包不镜像给房主。只登记本旅程第一次到场报告，客端仍须实际独占预留原件。
                string key = CabinetEligibilityKey(requester);
                if (!cabinetEligibility.ContainsKey(key)) cabinetEligibility.Add(key, command.Flag);
                return;
            }
            ExecuteDevice(requester.Character, requester.Id, command.Action, command.Value, command.Text);
        }

        private void ExecuteDevice(CharacterMainControl requester, string ownerId, string action, int value, string transaction)
        {
            if (requester == null || string.IsNullOrEmpty(action) || action.Length > 64) return;
            switch (action)
            {
                case "switch":
                case "bell":
                    if (trains != null && NearDevice(requester, action)) trains.ExecuteDevice(action, value);
                    break;
                case "repairBuzzer":
                case "steamValve":
                    if (enemies != null && NearDevice(requester, action)) enemies.ExecuteDevice(action);
                    break;
                case Cabinet:
                    if (ownerId == BossRushCoop.LocalPlayerId)
                    {
                        if (cabinetWinner == null && loot != null && loot.IsNear(requester, Cabinet, false))
                            loot.ExecuteDevice(Cabinet, false);
                    }
                    else ReserveRemoteCabinet(requester, ownerId, transaction);
                    break;
                default:
                    if (loot == null) return;
                    if (action.StartsWith("open:", StringComparison.Ordinal))
                    {
                        string id = action.Substring(5);
                        if (loot.IsNear(requester, id, true)) loot.OpenRemote(id);
                    }
                    else if (loot.IsNear(requester, action, false) && loot.ExecuteDevice(action, false))
                    {
                        if (ownerId == BossRushCoop.LocalPlayerId) signedCargo = true;
                        else DeliverSignedCargo(ownerId);
                    }
                    break;
            }
        }

        private bool NearDevice(CharacterMainControl requester, string id)
        {
            Transform marker;
            return world != null && world.Interacts.TryGetValue(id, out marker)
                && (requester.transform.position - marker.position - LastShiftWorld.InteractOffset(id)).sqrMagnitude <= DeviceReachSquared;
        }

        private void CaptureArrivalStamps(CharacterMainControl owner)
        {
            if (!networked || owner == null || owner.CharacterItem == null) return;
            foreach (Item item in owner.CharacterItem.GetAllChildren(true, true))
                if (item != null && item.TypeID == BossRushItemIds.LastShiftStamp && !item.IsBeingDestroyed
                    && !IsSameTravelStamp(item))
                    arrivalStamps.Add(item);
        }

        private Item StampAtArrival()
        {
            if (player == null || player.CharacterItem == null || arrivalStamps.Count == 0) return null;
            foreach (Item item in player.CharacterItem.GetAllChildren(true, true))
                if (item != null && !item.IsBeingDestroyed && arrivalStamps.Contains(item) && !IsSameTravelStamp(item)) return item;
            return null;
        }

        private bool IsSameTravelStamp(Item item)
        {
            return !string.IsNullOrEmpty(travel.TravelId) && item.GetString(StampTravelKey) == travel.TravelId;
        }

        private void RequestCabinet()
        {
            if (stampRequest != null) return;
            Item stamp = StampAtArrival();
            if (stamp == null)
            {
                Status(L10n.T("铅封侧柜需要上一趟带进站的押运钢印。", "The cabinet requires an escort stamp brought in from a previous run."), false);
                return;
            }
            TidegateInventory.Reservation reservation;
            if (!TidegateInventory.Reservation.TryCreate(stamp, false, out reservation)) return;
            string requestId = Guid.NewGuid().ToString("N");
            string asset = BossRushCoop.LocalAssetId;
            CharacterMainControl owner = player;
            if (!payments.Reserve(requestId, reservation.Commit,
                () => reservation.Rollback(asset == BossRushCoop.LocalAssetId && ReferenceEquals(owner, CharacterMainControl.Main))))
            {
                reservation.Dispose();
                return;
            }
            stampRequest = requestId;
            if (!channel.Request(Cabinet, text: requestId))
            {
                payments.CancelUnsent(requestId);
                stampRequest = null;
            }
        }

        private void ReserveRemoteCabinet(CharacterMainControl requester, string owner, string transaction)
        {
            Guid id;
            BossRushCoopPlayer peer = BossRushCoop.FindPlayer(owner);
            if (peer == null || !Guid.TryParseExact(transaction, "N", out id)) return;
            bool eligible;
            bool accepted = cabinetWinner == owner && cabinetPayment == transaction;
            if (!accepted && cabinetWinner == null && cabinetEligibility.TryGetValue(CabinetEligibilityKey(peer), out eligible) && eligible
                && loot != null && loot.IsNear(requester, Cabinet, false) && loot.PrepareCabinet())
            {
                cabinetWinner = owner;
                cabinetPayment = transaction;
                cabinetAsset = peer.AssetId;
                cabinetEpoch = peer.ReadyEpoch;
                accepted = true;
            }
            personal.Deliver(owner, travel.TravelId + ":cabinet:" + transaction,
                new PersonalEvent { Travel = travel.TravelId, Request = transaction, CabinetAccepted = accepted }, peer.AssetId);
        }

        private static string CabinetEligibilityKey(BossRushCoopPlayer peer) { return peer.Id + ":" + peer.AssetId; }

        private void CompleteRemoteCabinet(BossRushCoopPlayer requester, CoopGameplayCommand command)
        {
            if (cabinetOpened || requester.Id != cabinetWinner || command.AssetId != cabinetAsset
                || command.ReadyEpoch != cabinetEpoch || command.Text != cabinetPayment || loot == null) return;
            cabinetOpened = loot.ExecuteDevice(Cabinet, true);
            if (cabinetOpened) personal.Deliver(requester.Id, travel.TravelId + ":cabinet-open:" + cabinetPayment,
                new PersonalEvent { Travel = travel.TravelId, Request = cabinetPayment, CabinetOpened = true }, requester.AssetId);
        }

        private void ClearCabinetLease()
        {
            cabinetWinner = cabinetPayment = cabinetAsset = cabinetEpoch = null;
        }

        private void DeliverSignedCargo(string owner)
        {
            personal.Deliver(owner, travel.TravelId + ":signed",
                new PersonalEvent { Travel = travel.TravelId, Request = "signed" });
        }

        private void TrainImpact(CharacterMainControl victim)
        {
            string id = BossRushCoop.GetPlayerId(victim);
            if (string.IsNullOrEmpty(id)) return;
            if (victim == CharacterMainControl.Main) { ResolveTrainImpact(); return; }
            BossRushCoopPlayer peer = BossRushCoop.FindPlayer(id);
            if (peer == null || !trainImpacts.Add(id + ":" + peer.ReadyEpoch)) return;
            personal.Deliver(id, travel.TravelId + ":train:" + peer.ReadyEpoch,
                new PersonalEvent { Travel = travel.TravelId, TrainImpact = true }, peer.AssetId);
        }

        private void ResolveTrainImpact()
        {
            if (player == null || player.Health == null || player.Health.IsDead) return;
            if (TidegateHazards.ResolveLethalImpact(player.Health, player.transform.position,
                () => L10n.T("被进站列车正面撞中", "Hit head-on by an incoming train")))
                Status(L10n.T("你被进站列车正面撞中。", "You were hit head-on by an incoming train."), true);
        }

        private bool ApplyPersonal(PersonalEvent value)
        {
            if (closed || !ready || value.Travel != travel.TravelId) return false;
            if (value.TrainImpact) { ResolveTrainImpact(); return true; }
            if (value.Request == "signed") { signedCargo = true; return true; }
            if (value.CabinetOpened)
            {
                payments.ForgetCompleted(value.Request);
                if (value.Request == stampRequest) stampRequest = null;
                Status(L10n.T("钢印压下去，铅封裂开了。", "The stamp comes down and the lead seal cracks."), false);
                return true;
            }
            if (string.IsNullOrEmpty(value.Request) || !payments.Complete(value.Request, value.CabinetAccepted)) return false;
            if (value.CabinetAccepted) return channel.RequestRepeat("stamp_paid", text: value.Request);
            payments.ForgetCompleted(value.Request);
            if (value.Request == stampRequest) stampRequest = null;
            Status(L10n.T("铅封侧柜未打开，钢印已退回。", "The cabinet did not open. The stamp was returned."), true);
            return true;
        }

        private void OnCoopEvacuated(EvacuationInfo info)
        {
            if (closed || !moved || deathPending || player == null || player.Health == null || player.Health.IsDead
                || player != CharacterMainControl.Main || travel == null || !travel.CanContinue) return;
            Safe("story_commit", CommitStory);
        }

        private void DisposeCoop()
        {
            if (!networked) return;
            BossRushCoop.PlayerDisconnected -= OnCoopPlayerDisconnected;
            if (channel != null) { channel.Dispose(); channel = null; }
            if (personal != null) { personal.Dispose(); personal = null; }
            if (payments != null) { payments.Dispose(); payments = null; }
            stampRequest = null;
            arrivalStamps.Clear();
        }
    }
}
