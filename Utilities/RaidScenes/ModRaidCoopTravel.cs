using System;
using System.Collections;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>独立地图组队切图。原生 COOP 负责投票和加载，各端在切图前准备自己的场景租约。</summary>
    internal sealed class ModRaidCoopTravel : IDisposable
    {
        internal delegate bool EntryCheck(out string reason);

        [Serializable]
        private sealed class Travel
        {
            public string Id, SourceToken, DestinationToken;
            public int Seed, Flags, Generation;
            public bool InRaid;
        }

        private readonly ModRaidSceneIdentity identity;
        private readonly EntryCheck canEnter;
        private readonly Func<CharacterMainControl, bool> canRequestEntry;
        private readonly Func<int> captureFlags;
        private readonly Func<bool> hasSession, travelActive;
        private readonly Action<bool, Action<string, bool>> startSession;
        private readonly Action<string, bool> report;
        private readonly IDisposable start;
        private readonly string startTopic;
        private readonly CoopGameplayChannel<Travel> requestChannel;
        private Travel travel;
        private MultiSceneCore priorDeparture;
        private string priorTravelId;
        private bool scopeConnected, scopeHost, scopeLost, nativeArrival;
        private object scopeService, scopePeer;
        private string scopeRun, scopeAsset;
        private MultiSceneCore departureCore;
        private float publishAt, requestAt;

        internal ModRaidCoopTravel(ModRaidSceneIdentity identity, EntryCheck canEnter,
            Func<CharacterMainControl, bool> canRequestEntry, Func<int> captureFlags, Func<bool> hasSession,
            Func<bool> travelActive, Action<bool, Action<string, bool>> startSession, Action<string, bool> report)
        {
            this.identity = identity;
            this.canEnter = canEnter;
            this.canRequestEntry = canRequestEntry;
            this.captureFlags = captureFlags;
            this.hasSession = hasSession;
            this.travelActive = travelActive;
            this.startSession = startSession;
            this.report = report;
            startTopic = identity.SceneId + ".travel.start";
            start = BossRushCoop.Register(startTopic, OnStart);
            requestChannel = new CoopGameplayChannel<Travel>(identity.SceneId + ".travel", null, null, OnRequest);
            identity.PrepareCoopArrival = PrepareNativeArrival;
        }

        internal int Seed { get { return travel == null ? 0 : travel.Seed; } }
        internal int Flags { get { return travel == null ? 0 : travel.Flags; } }
        internal string TravelId { get { return travel == null ? null : travel.Id; } }
        internal bool JoinedNatively { get { return nativeArrival; } }

        internal bool CanContinue
        {
            get
            {
                if (scopeLost) return false;
                if (scopeConnected != BossRushCoop.IsConnected || scopeConnected &&
                    (scopeHost != BossRushCoop.IsHost || !ReferenceEquals(scopeService, BossRushCoop.NativeService)
                        || !scopeHost && !ReferenceEquals(scopePeer, BossRushCoop.NativeHostPeer)
                        || Changed(scopeRun, BossRushCoop.RunId) || Changed(scopeAsset, BossRushCoop.LocalAssetId)))
                    scopeLost = true;
                else if (scopeConnected)
                {
                    if (string.IsNullOrEmpty(scopeRun)) scopeRun = BossRushCoop.RunId;
                    if (string.IsNullOrEmpty(scopeAsset)) scopeAsset = BossRushCoop.LocalAssetId;
                }
                return !scopeLost;
            }
        }

        private static bool Changed(string prior, string next)
        { return !string.IsNullOrEmpty(prior) && !string.IsNullOrEmpty(next) && prior != next; }

        private void CaptureScope(bool joining)
        {
            scopeConnected = BossRushCoop.IsConnected;
            scopeHost = BossRushCoop.IsHost;
            scopeService = BossRushCoop.NativeService;
            scopePeer = BossRushCoop.NativeHostPeer;
            scopeRun = BossRushCoop.RunId;
            scopeAsset = scopeConnected ? BossRushCoop.LocalAssetId : null;
            scopeLost = false;
            nativeArrival = joining;
            departureCore = MultiSceneCore.Instance;
        }

        internal void Enter(Action<string, bool> status)
        {
            status = status ?? report;
            string reason;
            if (!canEnter(out reason)) { status(reason, true); return; }
            if (BossRushCoop.IsClient)
            {
                if (!BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene)
                {
                    status(L10n.T("正在等待同行者准备完成", "Waiting for your party to be ready"), false);
                    return;
                }
                if (Time.unscaledTime < requestAt) return;
                requestAt = Time.unscaledTime + 2f;
                requestChannel.RequestRepeat("depart");
                status(L10n.T("已向房主申请出发", "Departure requested from the host"), false);
                return;
            }
            StartTravel(status);
        }

        private void OnRequest(CoopGameplayCommand command)
        {
            if (command.Action != "depart" || !BossRushCoop.IsHost) return;
            BossRushCoopPlayer requester = BossRushCoop.FindPlayer(command.PlayerId);
            if (requester == null || !requester.IsAlive || requester.Character == null || !canRequestEntry(requester.Character)) return;
            string reason;
            if (!canEnter(out reason)) { report(reason, true); return; }
            StartTravel(report);
        }

        private void StartTravel(Action<string, bool> status)
        {
            if (!BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene)
            {
                status(L10n.T("正在等待同行者准备完成", "Waiting for your party to be ready"), false);
                return;
            }
            // BossRush 的准备投票还开着：原生只认一张票，两边同时出发会互相顶掉。先不广播，免得各端白准备。
            if (BossRushCoopMapPaymentCompatibility.HoldsMapVote())
            {
                status(L10n.T("请先完成或取消当前的 BossRush 准备投票，再出发。", "Finish or cancel the current BossRush ready vote before departing."), false);
                return;
            }
            CaptureScope(false);
            travel = new Travel { Id = Guid.NewGuid().ToString("N"), Seed = Guid.NewGuid().GetHashCode(),
                Flags = captureFlags == null ? 0 : captureFlags(), Generation = BossRushCoop.SceneGeneration,
                SourceToken = BossRushCoop.SceneToken };
            publishAt = 0f;
            startSession(false, status);
            Publish();
        }

        private void OnStart(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsClient || !message.IsFromHost) return;
            Travel value = message.Read<Travel>();
            Guid id;
            if (value == null || !Guid.TryParseExact(value.Id, "N", out id) || value.Generation < 1) return;
            if (hasSession())
            {
                if (CanContinue && value.InRaid && BossRushCoop.HasBoundScene
                    && ModRaidSceneBridge.IsScene(identity, SceneManager.GetActiveScene()) && value.Generation < BossRushCoop.SceneGeneration
                    && !string.IsNullOrEmpty(value.DestinationToken) && value.DestinationToken == BossRushCoop.SceneToken
                    && (nativeArrival || travel != null && travel.Id == value.Id))
                {
                    priorTravelId = value.Id;
                    travel = value;
                }
                return;
            }
            if (value.InRaid || !BossRushCoop.HasBoundScene || value.Generation != BossRushCoop.SceneGeneration
                || string.IsNullOrEmpty(value.SourceToken) || value.SourceToken != BossRushCoop.SceneToken) return;
            if (priorTravelId == value.Id && ReferenceEquals(priorDeparture, MultiSceneCore.Instance)) return;
            CaptureScope(false);
            travel = value;
            priorDeparture = departureCore;
            priorTravelId = value.Id;
            startSession(false, report);
        }

        private void PrepareNativeArrival()
        {
            if (!BossRushCoop.IsClient || hasSession()) return;
            CaptureScope(true);
            travel = null;
            startSession(true, report);
        }

        private void Publish()
        {
            if (!BossRushCoop.IsHost || !travelActive() || travel == null || Time.unscaledTime < publishAt) return;
            publishAt = Time.unscaledTime + 0.5f;
            travel.InRaid = ModRaidSceneBridge.IsScene(identity, SceneManager.GetActiveScene());
            travel.DestinationToken = travel.InRaid && BossRushCoop.HasBoundScene ? BossRushCoop.SceneToken : null;
            BossRushCoop.Broadcast(startTopic, travel);
        }

        internal void Tick()
        {
            requestChannel.Tick(Time.unscaledDeltaTime);
            if (hasSession() && CanContinue) Publish();
        }

        internal IEnumerator WaitForScene(bool arrival)
        {
            if (!scopeConnected || nativeArrival && !arrival) yield break;
            float deadline = Time.realtimeSinceStartup + 120f;
            while (CanContinue)
            {
                if (!arrival && (travel == null || !ReferenceEquals(departureCore, MultiSceneCore.Instance)
                    || !BossRushCoop.HasBoundScene || BossRushCoop.SceneGeneration != travel.Generation
                    || BossRushCoop.SceneToken != travel.SourceToken))
                    throw new OperationCanceledException("独立地图出发点已经切换");
                if (travel != null && BossRushCoop.SessionReady && BossRushCoop.HasBoundScene &&
                    (!arrival || BossRushCoop.SceneGeneration > travel.Generation
                        && ModRaidSceneBridge.IsScene(identity, SceneManager.GetActiveScene())
                        && BossRushCoop.SceneToken == travel.DestinationToken))
                {
                    string key = identity.SceneId + ":" + travel.Id + (arrival ? ":runtime" : ":prepare");
                    BossRushCoop.MarkSceneReady(key);
                    // 客机已完成本地预载便进入等候原生 Load 的租约。房主负责聚齐出发屏障，避免客机还在源图屏障等回执时被投票切图。
                    if (!arrival && BossRushCoop.IsClient) yield break;
                    if (BossRushCoop.AllPlayersSceneReady(key)) yield break;
                }
                if (Time.realtimeSinceStartup >= deadline)
                    throw new TimeoutException("等待同行者的独立地图准备超时");
                yield return null;
            }
        }

        public void Dispose()
        {
            identity.PrepareCoopArrival = null;
            start.Dispose();
            requestChannel.Dispose();
            travel = null;
            priorDeparture = null;
            priorTravelId = null;
            scopeLost = true;
        }
    }
}
