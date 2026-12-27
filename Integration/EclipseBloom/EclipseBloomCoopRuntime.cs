using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [Serializable]
    internal sealed class EclipseBloomCoopState
    {
        public int Ai, Phase, IntactMask, AttackMask;
        public string Key;
        public float Rotation, Progress;
        public bool Damaging;
        public EclipseBloomCoopFlare[] Flares;
    }

    [Serializable]
    internal sealed class EclipseBloomCoopFlare
    {
        public Vector3 Position;
        public float Radius, Left, Duration;
    }

    /// <summary>花冠底模由原生 AI 同步；玩法频道只传部位、预警和本地引导进度请求。</summary>
    [BossRushAlwaysOn("原创首领也在竞技场外生成，联机碰撞、特效与 AI 必须跟随实体")]
    internal sealed class EclipseBloomCoopRuntime : BossRushRuntimeModuleBase
    {
        [Serializable] private sealed class World { public EclipseBloomCoopState[] Battles; }
        [Serializable] private sealed class Defeat { public string Key, Attempt; }
        private sealed class Eligibility { internal string Asset, Epoch, Attempt; internal int Value; }
        private sealed class Battle
        {
            internal EclipseBloomAbilityController Controller;
            internal bool Natural;
            internal bool Completed;
            internal readonly Dictionary<string, Eligibility> Attempts = new Dictionary<string, Eligibility>(StringComparer.Ordinal);
        }

        private static EclipseBloomCoopRuntime current;
        private readonly Dictionary<CharacterMainControl, Battle> battles = new Dictionary<CharacterMainControl, Battle>();
        private readonly Dictionary<string, Eligibility> eligibility = new Dictionary<string, Eligibility>(StringComparer.Ordinal);
        private readonly Dictionary<int, EclipseBloomAbilityController> replicas = new Dictionary<int, EclipseBloomAbilityController>();
        private CoopGameplayChannel<World> channel;
        private CoopPersonalDelivery<Defeat> delivery;
        private World latest;
        private World rendered;
        private string run, token, reportedAsset, reportedEpoch, reportedAttempt;
        private int generation, reportedEligibility = -1;
        private float nextPublish;
        private bool hadWorld;

        public override string ModuleName { get { return "EclipseBloomCoop"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            current = this;
            channel = new CoopGameplayChannel<World>("eclipse-bloom", CaptureWorld, ApplyWorld, Execute);
            delivery = new CoopPersonalDelivery<Defeat>("eclipse-bloom", ApplyDefeat);
        }

        private static int LocalEligibility()
        {
            if (!EclipseBloomIntroduction.CanSpawnEncounter) return 0;
            return EclipseBloomIntroduction.EncounterIsQuestObjective ? 2 : 1;
        }

        internal static int GetEncounterEligibility()
        {
            int result = LocalEligibility();
            if (!BossRushCoop.IsHost || current == null) return result;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                Eligibility report;
                if (player.IsLocal || !player.IsAlive || !current.eligibility.TryGetValue(player.Id, out report)
                    || report.Asset != player.AssetId || report.Epoch != player.ReadyEpoch) continue;
                result = Math.Max(result, report.Value);
            }
            return result;
        }

        internal static void Track(CharacterMainControl character, EclipseBloomAbilityController controller)
        {
            if (current == null || !BossRushCoop.IsHost) return;
            current.RefreshWorld();
            current.battles[character] = new Battle { Controller = controller };
            BossRushCoop.RequestAiRegistration(character);
        }

        internal static void MarkEncounter(CharacterMainControl character)
        {
            Battle battle;
            if (current == null || !current.battles.TryGetValue(character, out battle)) return;
            battle.Natural = true;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (!player.IsAlive) continue;
                if (player.IsLocal)
                {
                    string attempt = EclipseBloomIntroduction.CoopAttempt;
                    if (attempt != null) battle.Attempts[player.Id] = new Eligibility { Asset = player.AssetId, Attempt = attempt };
                    continue;
                }
                Eligibility report;
                if (current.eligibility.TryGetValue(player.Id, out report) && report.Asset == player.AssetId
                    && report.Epoch == player.ReadyEpoch && report.Value == 2) battle.Attempts[player.Id] = report;
            }
        }

        internal static void CompleteEncounter(CharacterMainControl character)
        {
            Battle battle;
            if (current == null || !BossRushCoop.IsHost || !BossRushCoop.HasBoundScene
                || !current.battles.TryGetValue(character, out battle) || !battle.Natural || battle.Completed) return;
            battle.Completed = true;
            string key = battle.Controller.CoopKey;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                Eligibility report;
                if (battle.Attempts.TryGetValue(player.Id, out report) && player.IsAlive && report.Asset == player.AssetId)
                    current.delivery.Deliver(player.Id, key, new Defeat { Key = key, Attempt = report.Attempt }, report.Asset);
            }
        }

        private static bool ApplyDefeat(Defeat receipt)
        {
            return receipt != null && !string.IsNullOrEmpty(receipt.Key) && !string.IsNullOrEmpty(receipt.Attempt)
                && EclipseBloomIntroduction.ApplyCoopDefeat(receipt.Attempt);
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            RefreshWorld();
            if (!BossRushCoop.IsConnected) return;
            delivery.Tick(unscaledDeltaTime);
            if (BossRushCoop.IsClient)
            {
                channel.Tick(unscaledDeltaTime);
                if (BossRushCoop.HasBoundScene) UpdateReplicas();
                Scene scene;
                if (!BossRushCoop.HasBoundScene || !EclipseBloomEncounterPlacement.TryGetExplorationScene(out scene)) return;
                int value = LocalEligibility();
                string asset = BossRushCoop.LocalAssetId;
                string epoch = BossRushCoop.LocalReadyEpoch;
                string attempt = value == 2 ? EclipseBloomIntroduction.CoopAttempt : null;
                if (value == reportedEligibility && asset == reportedAsset && epoch == reportedEpoch && attempt == reportedAttempt) return;
                if (channel.Request("eligible", value, attempt))
                {
                    reportedEligibility = value;
                    reportedAsset = asset;
                    reportedEpoch = epoch;
                    reportedAttempt = attempt;
                }
                return;
            }
            if (!BossRushCoop.HasBoundScene || Time.unscaledTime < nextPublish || (battles.Count == 0 && !hadWorld)) return;
            nextPublish = Time.unscaledTime + 0.1f;
            channel.Publish();
        }

        private void Execute(CoopGameplayCommand command)
        {
            RefreshWorld();
            Scene scene;
            Guid attempt;
            if (command.Action != "eligible" || command.Value < 0 || command.Value > 2
                || command.Value == 2 && !Guid.TryParseExact(command.Text, "N", out attempt)
                || !EclipseBloomEncounterPlacement.TryGetExplorationScene(out scene)) return;
            eligibility[command.PlayerId] = new Eligibility
                { Asset = command.AssetId, Epoch = command.ReadyEpoch, Value = command.Value, Attempt = command.Text };
        }

        private World CaptureWorld()
        {
            var states = new List<EclipseBloomCoopState>(battles.Count);
            var expired = new List<CharacterMainControl>();
            foreach (var entry in battles)
            {
                CharacterMainControl character = entry.Key;
                if (character == null || entry.Value.Controller == null || character.Health == null || character.Health.IsDead)
                { expired.Add(character); continue; }
                int ai = BossRushCoop.GetAiId(character);
                if (ai == 0) continue;
                EclipseBloomCoopState state = entry.Value.Controller.CaptureCoop(ai);
                if (state != null) states.Add(state);
            }
            foreach (CharacterMainControl character in expired) battles.Remove(character);
            hadWorld = states.Count > 0;
            return new World { Battles = states.ToArray() };
        }

        private void ApplyWorld(World state)
        {
            if (state.Battles != null && state.Battles.Length <= 128) latest = state;
        }

        private void UpdateReplicas()
        {
            if (latest == null) return;
            bool fresh = !ReferenceEquals(rendered, latest);
            var present = new HashSet<int>();
            foreach (EclipseBloomCoopState state in latest.Battles)
            {
                if (state == null || state.Ai == 0 || string.IsNullOrEmpty(state.Key) || !present.Add(state.Ai)) continue;
                CharacterMainControl character = BossRushCoop.FindAi(state.Ai);
                if (character == null || !character.gameObject.scene.isLoaded || character.Health == null || character.Health.IsDead) continue;
                EclipseBloomAbilityController controller;
                if (replicas.TryGetValue(state.Ai, out controller) && controller != null
                    && (controller.gameObject != character.gameObject || controller.CoopKey != state.Key))
                { RemoveReplica(state.Ai, false); controller = null; }
                if (controller == null)
                {
                    controller = character.gameObject.AddComponent<EclipseBloomAbilityController>();
                    try { controller.InitializeReplica(character, state); }
                    catch (Exception e)
                    {
                        controller.StopBattle(false);
                        UnityEngine.Object.Destroy(controller);
                        ModBehaviour.DevLog("[EclipseBloomCoop] 复制体装配失败: " + e.Message);
                        continue;
                    }
                    replicas[state.Ai] = controller;
                }
                else if (fresh) controller.ApplyReplica(state);
            }
            var expired = new List<int>();
            foreach (var entry in replicas) if (!present.Contains(entry.Key) || entry.Value == null) expired.Add(entry.Key);
            foreach (int id in expired) RemoveReplica(id, true);
            rendered = latest;
        }

        private void RemoveReplica(int id, bool showDeath)
        {
            EclipseBloomAbilityController replica;
            if (!replicas.TryGetValue(id, out replica)) return;
            replicas.Remove(id);
            if (replica == null) return;
            CharacterMainControl character = replica.GetComponent<CharacterMainControl>();
            replica.StopBattle(showDeath && character != null && character.Health != null && character.Health.IsDead);
            UnityEngine.Object.Destroy(replica);
        }

        private void RefreshWorld()
        {
            string nextToken = BossRushCoop.HasBoundScene ? BossRushCoop.SceneToken : null;
            if (run == BossRushCoop.RunId && token == nextToken && generation == BossRushCoop.SceneGeneration) return;
            ClearWorld();
            run = BossRushCoop.RunId;
            token = nextToken;
            generation = BossRushCoop.SceneGeneration;
        }

        private void ClearWorld()
        {
            foreach (int id in new List<int>(replicas.Keys)) RemoveReplica(id, false);
            battles.Clear();
            eligibility.Clear();
            latest = rendered = null;
            hadWorld = false;
            reportedEligibility = -1;
            nextPublish = 0f;
        }

        public override void OnDestroy()
        {
            ClearWorld();
            if (delivery != null) delivery.Dispose();
            if (channel != null) channel.Dispose();
            if (current == this) current = null;
        }
    }
}
