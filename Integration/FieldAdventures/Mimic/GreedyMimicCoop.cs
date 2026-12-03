using System;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [Serializable]
    internal sealed class GreedyMimicCoopState
    {
        public string Key, Scene;
        public Vector3 Position;
        public Quaternion Facing;
        public int[] Food;
        public int Attack;
        public bool Fighting, Settled;
        public float Health, Warning, WarningDuration, Leap;
        public Vector3[] Targets, Shells;
        public int ShellMask;
    }

    internal sealed partial class GreedyMimicRuntimeModule
    {
        [Serializable] private sealed class World { public GreedyMimicCoopState Mimic; }
        [Serializable] private sealed class MealReply { public string Request; public bool Accepted; }
        private sealed class PendingMeal
        {
            internal string Run, Asset, Request, Token;
            internal GreedyMimicInventory.MealReservation Reservation;
        }

        private CoopGameplayChannel<World> coopChannel;
        private CoopPersonalDelivery<MealReply> coopMeals;
        private GreedyMimicEncounter replica;
        private GreedyMimicCoopState replicaState;
        private readonly Dictionary<string, PendingMeal> pendingMeals = new Dictionary<string, PendingMeal>(StringComparer.Ordinal);
        private readonly Dictionary<string, MealReply> mealResults = new Dictionary<string, MealReply>(StringComparer.Ordinal);
        private string coopRun, coopToken;
        private bool coopWasConnected, sentMimic;
        private float nextCoopPublish;

        private void SubscribeCoop()
        {
            coopChannel = new CoopGameplayChannel<World>("greedy-mimic", CaptureWorld, ApplyWorld, ExecuteCoop);
            coopMeals = new CoopPersonalDelivery<MealReply>("greedy-mimic", ApplyMealReply);
        }

        internal void RequestStart(string key)
        {
            if (BossRushCoop.IsClient && BossRushCoop.HasBoundScene) coopChannel.Request("start", 0, key);
        }

        internal void RequestMeal(string key, Item item, int slot, GreedyMimicFood food)
        {
            if (!BossRushCoop.IsClient || !BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene
                || pendingMeals.Count != 0 || item == null) return;
            int typeId = item.TypeID;
            GreedyMimicInventory.MealReservation cost;
            if (!GreedyMimicInventory.MealReservation.TryCreate(item, CharacterMainControl.Main, slot, food, out cost)) return;
            string request = Guid.NewGuid().ToString("N");
            pendingMeals.Add(request, new PendingMeal
                { Run = BossRushCoop.RunId, Asset = BossRushCoop.LocalAssetId, Request = request, Token = BossRushCoop.SceneToken, Reservation = cost });
            if (!coopChannel.Request("meal", (int)food, key + ":" + request + ":" + typeId.ToString(CultureInfo.InvariantCulture)))
            {
                pendingMeals.Remove(request);
                cost.Dispose();
            }
        }

        private bool ApplyMealReply(MealReply reply)
        {
            if (reply == null || string.IsNullOrEmpty(reply.Request)) return true;
            PendingMeal meal;
            if (!pendingMeals.TryGetValue(reply.Request, out meal)) return true;
            if (meal.Run != BossRushCoop.RunId || meal.Asset != BossRushCoop.LocalAssetId) return false;
            pendingMeals.Remove(reply.Request);
            if (reply.Accepted) meal.Reservation.Commit();
            meal.Reservation.Dispose();
            if (!reply.Accepted)
                FieldAdventureSupport.Notify("这口没喂成，食材已归还。", "The meal could not be fed. Your ingredient was returned.");
            return true;
        }

        private void ExecuteCoop(CoopGameplayCommand command)
        {
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(command.PlayerId);
            if (player == null) return;
            if (command.Action == "meal-result")
            {
                Guid receiptId;
                if (!Guid.TryParseExact(command.Text, "N", out receiptId)) return;
                MealReply result;
                string receiptKey = player.Id + ":" + command.AssetId + ":" + command.Text;
                if (!mealResults.TryGetValue(receiptKey, out result))
                    mealResults[receiptKey] = result = new MealReply { Request = command.Text, Accepted = false };
                coopMeals.Deliver(player.Id, "meal:" + command.Text, result, command.AssetId);
                return;
            }
            if (command.Action == "start")
            {
                if (encounter != null && encounter.CoopKey == command.Text && player.IsAlive)
                    encounter.StartForPeer(player.Character);
                return;
            }
            if (command.Action != "meal" || command.Text == null || command.Text.Length > 100) return;
            string[] parts = command.Text.Split(':');
            Guid request;
            int typeId;
            if (parts.Length != 3 || !Guid.TryParseExact(parts[1], "N", out request)
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out typeId)) return;
            string key = player.Id + ":" + command.AssetId + ":" + parts[1];
            MealReply reply;
            if (!mealResults.TryGetValue(key, out reply))
            {
                bool accepted = player.IsAlive && encounter != null && encounter.CoopKey == parts[0]
                    && encounter.FeedForPeer(player.Character, (GreedyMimicFood)command.Value, typeId);
                mealResults[key] = reply = new MealReply { Request = parts[1], Accepted = accepted };
            }
            coopMeals.Deliver(player.Id, "meal:" + parts[1], reply, command.AssetId);
        }

        private World CaptureWorld()
        {
            GreedyMimicCoopState state = encounter != null ? encounter.CaptureCoop() : null;
            sentMimic = state != null;
            return new World { Mimic = state };
        }

        private void ApplyWorld(World state)
        {
            replicaState = state.Mimic;
        }

        private void TickCoop(float dt)
        {
            bool connected = BossRushCoop.IsConnected;
            if (connected != coopWasConnected)
            {
                coopWasConnected = connected;
                Cleanup();
                raidOwner = null;
            }
            string token = BossRushCoop.HasBoundScene ? BossRushCoop.SceneToken : null;
            string run = BossRushCoop.RunId;
            if (token != coopToken)
            {
                if (!string.IsNullOrEmpty(coopToken)) Cleanup();
                coopToken = token;
                ClearReplica();
                sentMimic = false;
            }
            if (!string.IsNullOrEmpty(run) && run != coopRun)
            {
                if (!string.IsNullOrEmpty(coopRun)) RefundPending();
                mealResults.Clear();
                coopRun = run;
            }
            if (!connected) return;
            coopMeals.Tick(dt);
            if (BossRushCoop.IsClient)
            {
                coopChannel.Tick(dt);
                if (!string.IsNullOrEmpty(token) && BossRushCoop.SessionReady)
                    foreach (PendingMeal meal in pendingMeals.Values)
                        if (meal.Asset == BossRushCoop.LocalAssetId && meal.Token != token)
                            coopChannel.RequestRepeat("meal-result", 0, meal.Request);
                TickReplica(dt);
            }
            else if (token != null && (encounter != null || sentMimic) && Time.unscaledTime >= nextCoopPublish)
            {
                nextCoopPublish = Time.unscaledTime + 0.1f;
                coopChannel.Publish();
            }
        }

        private void TickReplica(float dt)
        {
            GreedyMimicCoopState state = replicaState;
            CharacterMainControl player;
            Scene scene;
            if (state == null || string.IsNullOrEmpty(state.Key) || !FieldAdventureSupport.TryGetRaid(owner, out player, out scene)
                || scene.name != state.Scene)
            {
                if (replica != null) replica.Dispose();
                replica = null;
                return;
            }
            if (replica == null || replica.CoopKey != state.Key || replica.Scene.handle != scene.handle)
            {
                if (replica != null) replica.Dispose();
                replica = new GreedyMimicEncounter(owner, scene, state.Position, player, this, state.Key);
            }
            replica.RenderCoop(state, Mathf.Clamp(dt, 0f, 0.1f), player);
        }

        private void ClearReplica()
        {
            if (replica != null) replica.Dispose();
            replica = null;
            replicaState = null;
        }

        private void RefundPending()
        {
            foreach (PendingMeal meal in pendingMeals.Values) meal.Reservation.Dispose();
            pendingMeals.Clear();
        }

        private void DestroyCoop()
        {
            ClearReplica();
            RefundPending();
            mealResults.Clear();
            if (coopChannel != null) coopChannel.Dispose();
            if (coopMeals != null) coopMeals.Dispose();
        }
    }

    internal sealed partial class GreedyMimicEncounter
    {
        private readonly GreedyMimicRuntimeModule coopOwner;
        private readonly string coopKey;
        private readonly bool coopReplica;
        private readonly int[] mealFoods = new int[GreedyMimicRules.MaximumMeals];
        private float replicaWarning;
        private GreedyMimicCoopState replicaFrame;
        internal string CoopKey { get { return coopKey; } }
        internal Vector3 Position { get { return Center; } }

        private float ResolveArmor(DamageInfo info)
        {
            if (coopKey != null && info.fromCharacter != null && !BossRushCoop.IsPlayer(info.fromCharacter)) return 0f;
            return visual != null && visual.MouthOpen ? 1f : GreedyMimicRules.ShellArmor;
        }

        private bool CanPeerInteract(CharacterMainControl player)
        {
            return !coopReplica && !disposed && !fighting && !pendingDeath && !settled && !busy
                && player != null && (player.transform.position - Center).sqrMagnitude <= 49f;
        }

        internal void StartForPeer(CharacterMainControl player)
        {
            if (CanPeerInteract(player)) BeginCombat();
        }

        internal bool FeedForPeer(CharacterMainControl player, GreedyMimicFood food, int typeId)
        {
            if (!CanPeerInteract(player) || !Rules.CanFeed(food) || typeId <= 0 || typeId >= BossRushItemIds.BossRushTicket) return false;
            Item prefab = ItemAssetsCollection.GetPrefab(typeId);
            if (!GreedyMimicInventory.MatchesFood(prefab, food)) return false;
            busy = true;
            try
            {
                ApplyMeal(Rules.Meals, food, typeId);
                if (Rules.Meals == GreedyMimicRules.MaximumMeals) BeginCombat();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GreedyMimic] 联机投喂失败: " + e.Message);
                Dispose();
                return false;
            }
            finally { busy = false; }
        }

        private void ApplyMeal(int meal, GreedyMimicFood food, int typeId)
        {
            Rules.Feed(food);
            mealFoods[meal] = (int)food;
            paidTypeIds[meal] = typeId;
            paidCounts[meal] = GreedyMimicRules.Cost(food) * 2;
            visual.Grow(Rules);
            CreateReceiver();
        }

        internal GreedyMimicCoopState CaptureCoop()
        {
            if (disposed || visual == null || visual.Root == null || string.IsNullOrEmpty(coopKey)) return null;
            var meals = new int[Rules.Meals];
            Array.Copy(mealFoods, meals, meals.Length);
            var warningTargets = new Vector3[targetCount];
            Array.Copy(targets, warningTargets, targetCount);
            var shells = new Vector3[shellActive.Length];
            int shellMask = 0;
            for (int i = 0; i < shells.Length; i++)
            {
                if (!shellActive[i]) continue;
                shellMask |= 1 << i;
                shells[i] = shellPosition[i];
            }
            return new GreedyMimicCoopState
            {
                Key = coopKey, Scene = Scene.name, Position = Center, Facing = visual.Facing.rotation, Food = meals,
                Fighting = fighting, Settled = settled, Health = HealthFraction, Attack = (int)attack,
                Warning = warningLeft, WarningDuration = warningDuration,
                Leap = leapLeft > 0f ? 1f - leapLeft / GreedyMimicRules.LeapSeconds : -1f,
                Targets = warningTargets, Shells = shells, ShellMask = shellMask
            };
        }

        internal void RenderCoop(GreedyMimicCoopState state, float dt, CharacterMainControl player)
        {
            if (!coopReplica || disposed || visual == null || visual.Root == null) return;
            if (!ReferenceEquals(replicaFrame, state))
            {
                if (state.Food != null && state.Food.Length <= GreedyMimicRules.MaximumMeals)
                {
                    int previousMeals = Rules.Meals;
                    for (int i = previousMeals; i < state.Food.Length; i++) Rules.Feed((GreedyMimicFood)state.Food[i]);
                    if (Rules.Meals != previousMeals) { visual.Grow(Rules); if (!state.Settled) CreateReceiver(); }
                }
                visual.Root.transform.position = state.Position;
                visual.SetLeap(state.Leap);
                fighting = state.Fighting;
                interactionRoot.SetActive(!fighting && !state.Settled);
                if (state.Settled && !settled)
                {
                    settled = true;
                    RemoveReceiver();
                    visual.Defeated();
                }
                replicaWarning = state.Warning;
                DrawCoopWarning(state);
                if (state.Shells != null && state.Shells.Length == shellActive.Length)
                    for (int i = 0; i < shellActive.Length; i++)
                        visual.SetShell(i, state.Shells[i], (state.ShellMask & (1 << i)) != 0);
                replicaFrame = state;
            }
            replicaWarning = Mathf.Max(0f, replicaWarning - dt);
            visual.Tick(dt, player.transform.position, fighting, state.Health, replicaWarning, (GreedyMimicAttack)state.Attack);
            visual.Facing.rotation = state.Facing;
            SyncReceiverGeometry();
        }

        private void DrawCoopWarning(GreedyMimicCoopState state)
        {
            visual.ClearAttack();
            if (state.Settled || state.Targets == null || state.Targets.Length > targets.Length) return;
            GreedyMimicAttack type = (GreedyMimicAttack)state.Attack;
            if (state.Warning <= 0f && state.Leap < 0f) return;
            if (type == GreedyMimicAttack.Recovery) { visual.ShowCircle(0, state.Position, 3.5f, true); return; }
            for (int i = 0; i < state.Targets.Length; i++)
            {
                Vector3 target = state.Targets[i];
                if (type == GreedyMimicAttack.Pounce) visual.ShowCircle(i, target, Rules.PounceRadius, false);
                else if (type == GreedyMimicAttack.Bombs)
                {
                    visual.ShowCircle(i, target, 2.8f, false);
                    visual.AnimateBomb(i, state.Position + Vector3.up * 2.5f, target,
                        state.WarningDuration > 0f ? 1f - state.Warning / state.WarningDuration : 0f);
                }
                else visual.ShowLane(i, state.Position, target);
            }
        }
    }
}
