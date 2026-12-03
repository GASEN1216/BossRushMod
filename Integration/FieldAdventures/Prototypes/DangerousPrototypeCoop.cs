using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class DangerousPrototypeRuntimeModule
    {
        [Serializable] private sealed class CoopWorld { public CoopLeaseState[] Leases; public CoopBench[] Benches; }
        [Serializable] private sealed class CoopBench { public string Player, Asset, Scene; public int Kind; public Vector3 Position; }
        [Serializable] private sealed class CoopLeaseState
        {
            public string Asset, Player;
            public int Kind, Progress;
            public bool Active, Completed, Claimed;
            public float Remaining, Charge;
        }
        [Serializable] private sealed class CoopReward { public int Kind; public string SceneToken; }
        [Serializable] private sealed class ShotView
        {
            public string Run, Token, Asset;
            public int Kind;
            public ShotEffect[] Effects;
        }
        [Serializable] private sealed class ShotEffect
        {
            public int Kind, Index;
            public Vector3 From, To;
            public Vector3[] Points;
            public bool Flag;
        }
        private sealed class PeerLease
        {
            internal string Asset, Epoch;
            internal CharacterMainControl Character;
            internal ItemAgent_Gun Gun;
            internal ItemStatsSystem.Item Item;
            internal readonly DangerousPrototypeRules Rules = new DangerousPrototypeRules();
            internal readonly List<FinaleShell> Finales = new List<FinaleShell>();
            internal readonly List<FinaleBomblet> Bomblets = new List<FinaleBomblet>();
            internal bool Claimed;
            internal CoopBench Bench;
            internal bool Unlocked, Rolled, Planned;
            internal float BenchDelay;
            internal int BenchAttempts;
        }

        private CoopGameplayChannel<CoopWorld> coopChannel;
        private static DangerousPrototypeRuntimeModule coopOwner;
        private Harmony coopFireHarmony;
        private IDisposable coopShotView;
        private List<ShotEffect> coopEffects;
        private bool attemptedCoopFireBinding;
        private CoopPersonalDelivery<CoopReward> coopRewards;
        private readonly Dictionary<string, PeerLease> coopLeases = new Dictionary<string, PeerLease>(StringComparer.Ordinal);
        private string coopToken, coopRun;
        private string reportedCommission;
        private bool executingCoopShot;
        private float nextCoopState, pendingCoopLease;

        private void SubscribeCoop()
        {
            if (coopChannel != null) return;
            coopOwner = this;
            coopChannel = new CoopGameplayChannel<CoopWorld>("dangerous-prototype", CaptureCoop, ApplyCoop, ExecuteCoop);
            coopRewards = new CoopPersonalDelivery<CoopReward>("dangerous-prototype", ApplyCoopReward);
            coopShotView = BossRushCoop.Register("dangerous-prototype.shot", ReceiveCoopShotView);
        }

        private bool RequestCoopLease(DangerousPrototypeKind kind)
        {
            if (!BossRushCoop.HasBoundScene || !BossRushCoop.SessionReady || station == null) return false;
            pendingCoopLease = Time.unscaledTime + 2f;
            return coopChannel.Request("borrow", (int)kind);
        }

        private void TickCoop(float dt, float unscaledDt)
        {
            if (coopChannel == null) return;
            string token = BossRushCoop.HasBoundScene ? BossRushCoop.SceneToken : null;
            string run = BossRushCoop.RunId;
            if (token != coopToken || run != coopRun)
            {
                ClearCoopLeases();
                coopToken = token;
                coopRun = run;
            }
            if (!BossRushCoop.IsConnected) return;
            coopRewards.Tick(unscaledDt);
            if (BossRushCoop.IsClient)
            {
                coopChannel.Tick(unscaledDt);
                CharacterMainControl local;
                Scene localScene;
                string current = token + ":" + BossRushCoop.LocalAssetId + ":" + BossRushCoop.LocalReadyEpoch;
                if (DangerousPrototypeCommission.IsUnlocked && reportedCommission != current && token != null
                    && FieldAdventureSupport.TryGetRaid(owner, out local, out localScene)
                    && coopChannel.Request("commission")) reportedCommission = current;
                if (pendingCoopLease > 0f && Time.unscaledTime >= pendingCoopLease)
                {
                    pendingCoopLease = 0f;
                    if (rules.Active) EndLease(true);
                }
                return;
            }
            if (token == null) return;
            BindCoopFire();
            if (coopLeases.Count == 0) return;
            var expired = new List<string>();
            foreach (var entry in coopLeases)
            {
                PeerLease lease = entry.Value;
                BossRushCoopPlayer player = BossRushCoop.FindPlayer(entry.Key);
                if (player == null || player.AssetId != lease.Asset)
                {
                    expired.Add(entry.Key);
                    continue;
                }
                if (!IsCoopOwner(player, lease))
                {
                    if (lease.Rules.Active) lease.Rules.Cancel();
                    ClearCoopLease(lease);
                    continue;
                }
                TryCreateCoopBench(player, lease, dt);
                if (lease.Rules.Active) lease.Rules.Tick(dt, GetHeldCoopGun(player, lease) != null);
                if (lease.Finales.Count > 0 || lease.Bomblets.Count > 0)
                    WithCoopLease(lease, () => TickFinales(dt));
            }
            foreach (string id in expired)
            {
                ClearCoopLease(coopLeases[id]);
                coopLeases.Remove(id);
            }
            if (Time.unscaledTime < nextCoopState) return;
            nextCoopState = Time.unscaledTime + 0.2f;
            coopChannel.Publish();
        }

        private static bool IsCoopOwner(BossRushCoopPlayer player, PeerLease lease)
        {
            return player != null && player.IsAlive && player.Character == lease.Character
                && player.AssetId == lease.Asset && player.ReadyEpoch == lease.Epoch;
        }

        private static ItemAgent_Gun GetHeldCoopGun(BossRushCoopPlayer player, PeerLease lease)
        {
            var gun = player.Character.CurrentHoldItemAgent as ItemAgent_Gun;
            return gun != null && gun.muzzle != null && gun.Holder == player.Character && gun.Item == lease.Item ? gun : null;
        }

        private void TryCreateCoopBench(BossRushCoopPlayer player, PeerLease lease, float dt)
        {
            if (!lease.Unlocked || !lease.Planned || lease.BenchAttempts >= 15 || (lease.BenchDelay -= dt) > 0f) return;
            CharacterMainControl local;
            Scene scene;
            if (!FieldAdventureSupport.TryGetRaid(owner, out local, out scene, true)) return;
            if (lease.Bench != null && lease.Bench.Scene == scene.name) return;
            lease.BenchDelay = 4f;
            lease.BenchAttempts++;
            Vector3 position;
            if (!FieldAdventureSupport.TryFindGroundBands(player.Character.transform.position, BenchBands, out position)) return;
            int kind = lease.Bench != null ? lease.Bench.Kind : (int)DangerousPrototypeRules.RandomKind(UnityEngine.Random.Range(0f, 0.9999f));
            lease.Bench = new CoopBench { Player = player.Id, Asset = player.AssetId, Scene = scene.name, Kind = kind, Position = position };
        }

        private static bool AtCoopBench(BossRushCoopPlayer player, PeerLease lease, Scene scene, DangerousPrototypeKind kind)
        {
            return lease.Bench != null && lease.Bench.Scene == scene.name && lease.Bench.Kind == (int)kind
                && (player.Character.transform.position - lease.Bench.Position).sqrMagnitude <= 16f;
        }

        private void ExecuteCoop(CoopGameplayCommand command)
        {
            CharacterMainControl local;
            Scene scene;
            if (!FieldAdventureSupport.TryGetRaid(owner, out local, out scene, true)) return;
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(command.PlayerId);
            if (player == null || !player.IsAlive) return;
            DangerousPrototypeKind kind = (DangerousPrototypeKind)command.Value;
            if (!DangerousPrototypeRules.IsKnown(kind)) return;
            PeerLease lease;
            if (!coopLeases.TryGetValue(player.Id, out lease) || lease.Asset != player.AssetId)
            {
                if (lease != null) ClearCoopLease(lease);
                if (command.Action != "commission") return;
                coopLeases[player.Id] = lease = new PeerLease
                    { Asset = player.AssetId, Epoch = player.ReadyEpoch, Character = player.Character };
            }
            if (command.Action == "commission")
            {
                lease.Unlocked = true;
                lease.Epoch = player.ReadyEpoch;
                lease.Character = player.Character;
                if (!lease.Rolled)
                {
                    lease.Rolled = true;
                    lease.Planned = UnityEngine.Random.Range(0f, 1f) < BenchChance;
                    lease.BenchDelay = UnityEngine.Random.Range(25f, 110f);
                }
            }
            else if (!IsCoopOwner(player, lease)) return;
            else if (command.Action == "borrow" && AtCoopBench(player, lease, scene, kind))
            {
                var gun = player.Character.CurrentHoldItemAgent as ItemAgent_Gun;
                if (gun == null || gun.muzzle == null || gun.Holder != player.Character || gun.Item == null || !lease.Rules.Borrow(kind)) return;
                lease.Item = gun.Item;
                lease.Claimed = false;
            }
            else if (lease.Rules.Kind == kind && command.Action == "cancel")
            {
                lease.Rules.Cancel();
                ClearCoopLease(lease);
            }
            else if (lease.Rules.Kind == kind && command.Action == "claim" && lease.Rules.Completed && AtCoopBench(player, lease, scene, kind))
            {
                if (coopRewards.Deliver(player.Id, "claim:" + (int)kind,
                    new CoopReward { Kind = (int)kind, SceneToken = BossRushCoop.SceneToken }, lease.Asset))
                {
                    lease.Rules.Claim();
                    lease.Claimed = true;
                }
            }
            coopChannel.Publish();
        }

        private CoopWorld CaptureCoop()
        {
            var states = new List<CoopLeaseState>(coopLeases.Count);
            var benches = new List<CoopBench>(coopLeases.Count);
            foreach (var entry in coopLeases)
            {
                PeerLease lease = entry.Value;
                if (lease.Bench != null) benches.Add(lease.Bench);
                states.Add(new CoopLeaseState { Player = entry.Key, Asset = lease.Asset, Kind = (int)lease.Rules.Kind,
                    Active = lease.Rules.Active, Completed = lease.Rules.Completed, Progress = lease.Rules.Progress,
                    Remaining = lease.Rules.Remaining, Charge = lease.Rules.Charge, Claimed = lease.Claimed });
            }
            return new CoopWorld { Leases = states.ToArray(), Benches = benches.ToArray() };
        }

        private void ApplyCoop(CoopWorld world)
        {
            CharacterMainControl player;
            Scene scene;
            if (world.Benches != null && world.Benches.Length <= 64 && FieldAdventureSupport.TryGetRaid(owner, out player, out scene))
                foreach (CoopBench bench in world.Benches)
                {
                    if (bench == null || bench.Player != BossRushCoop.LocalPlayerId || bench.Asset != BossRushCoop.LocalAssetId
                        || bench.Scene != scene.name || !DangerousPrototypeRules.IsKnown((DangerousPrototypeKind)bench.Kind)) continue;
                    if (station != null && station.scene.handle != scene.handle) ClearEntries();
                    offeredKind = (DangerousPrototypeKind)bench.Kind;
                    CreateStationAt(bench.Position, scene);
                    break;
                }
            if (world.Leases == null || world.Leases.Length > 64) return;
            foreach (CoopLeaseState state in world.Leases)
            {
                if (state == null || state.Player != BossRushCoop.LocalPlayerId || state.Asset != BossRushCoop.LocalAssetId) continue;
                if (state.Kind != (int)rules.Kind || state.Claimed && rules.Completed) return;
                pendingCoopLease = 0f;
                bool wasActive = rules.Active;
                int oldProgress = rules.Progress;
                rules.ApplyCoop((DangerousPrototypeKind)state.Kind, state.Active, state.Completed, state.Progress, state.Remaining, state.Charge);
                if (wasActive && !state.Active)
                {
                    if (state.Completed) CompleteLeaseIfReady();
                    else EndLease(false);
                }
                else if (state.Active && state.Progress > oldProgress)
                    FieldAdventureSupport.Notify("试验命中 " + state.Progress + "/" + rules.Target, "Test hits " + state.Progress + "/" + rules.Target);
                return;
            }
        }

        private void BindCoopFire()
        {
            if (attemptedCoopFireBinding) return;
            Type native = AccessTools.TypeByName("EscapeFromDuckovCoopMod.WeaponHandle");
            if (native == null) return;
            attemptedCoopFireBinding = true;
            var method = AccessTools.Method(native, "Server_HandleFireRequest");
            if (method == null) return;
            try
            {
                coopFireHarmony = new Harmony("BossRush.Coop.DangerousPrototype.Fire");
                coopFireHarmony.Patch(method, postfix: new HarmonyMethod(typeof(DangerousPrototypeRuntimeModule), nameof(OnNativeCoopFire)));
            }
            catch (Exception e) { ModBehaviour.DevLog("[DangerousPrototype] 原生射击接线失败: " + e.Message); }
        }

        private static void OnNativeCoopFire(object __0)
        {
            if (coopOwner == null || !BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || __0 == null) return;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
            {
                if (!ReferenceEquals(player.Peer, __0)) continue;
                PeerLease lease;
                if (!coopOwner.coopLeases.TryGetValue(player.Id, out lease) || !IsCoopOwner(player, lease)) return;
                ItemAgent_Gun gun = GetHeldCoopGun(player, lease);
                if (gun == null || !lease.Rules.TryFire()) return;
                lease.Gun = gun;
                try
                {
                    var effects = new List<ShotEffect>();
                    coopOwner.coopEffects = effects;
                    coopOwner.WithCoopLease(lease, () => coopOwner.ExecuteShot(gun));
                    if (effects.Count > 0) BossRushCoop.SendToPlayer(player.Id, "dangerous-prototype.shot", new ShotView
                    {
                        Run = BossRushCoop.RunId, Token = BossRushCoop.SceneToken, Asset = player.AssetId,
                        Kind = (int)lease.Rules.Kind, Effects = effects.ToArray()
                    });
                }
                catch (Exception e) { ModBehaviour.DevLog("[DangerousPrototype] 联机射击结算失败: " + e.Message); }
                finally { coopOwner.coopEffects = null; }
                return;
            }
        }

        private void ReceiveCoopShotView(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsClient || !message.IsFromHost || !BossRushCoop.HasBoundScene || visuals == null) return;
            ShotView shot = message.Read<ShotView>();
            if (shot == null || shot.Run != BossRushCoop.RunId || shot.Token != BossRushCoop.SceneToken
                || shot.Asset != BossRushCoop.LocalAssetId || shot.Kind != (int)rules.Kind || shot.Effects == null || shot.Effects.Length > 64) return;
            foreach (ShotEffect effect in shot.Effects)
            {
                if (effect == null) continue;
                if (effect.Kind == 1) visuals.Beam(effect.From, effect.To, effect.Flag, effect.Index);
                else if (effect.Kind == 2) visuals.RailBeam(effect.From, effect.To);
                else if (effect.Kind == 3 && effect.Points != null) visuals.Lightning(effect.Points, effect.Flag);
                else if (effect.Kind == 4) visuals.Impact(effect.From, effect.To, effect.Index);
            }
        }

        private void ShowBeam(Vector3 from, Vector3 to, bool jet, int bounce)
        {
            if (visuals != null) visuals.Beam(from, to, jet, bounce);
            if (coopEffects != null && coopEffects.Count < 64) coopEffects.Add(new ShotEffect { Kind = 1, From = from, To = to, Flag = jet, Index = bounce });
        }

        private void ShowRail(Vector3 from, Vector3 to)
        {
            if (visuals != null) visuals.RailBeam(from, to);
            if (coopEffects != null && coopEffects.Count < 64) coopEffects.Add(new ShotEffect { Kind = 2, From = from, To = to });
        }

        private void ShowLightning(Vector3[] points, bool hit)
        {
            if (visuals != null) visuals.Lightning(points, hit);
            if (coopEffects != null && coopEffects.Count < 64) coopEffects.Add(new ShotEffect { Kind = 3, Points = points, Flag = hit });
        }

        private void ShowImpact(Vector3 point, Vector3 normal, int bounce)
        {
            if (visuals != null) visuals.Impact(point, normal, bounce);
            if (coopEffects != null && coopEffects.Count < 64) coopEffects.Add(new ShotEffect { Kind = 4, From = point, To = normal, Index = bounce });
        }

        private bool ApplyCoopReward(CoopReward reward)
        {
            if (reward == null || reward.SceneToken != BossRushCoop.SceneToken) return true;
            if (!rules.Completed || reward.Kind != (int)rules.Kind) return false;
            CharacterMainControl local = CharacterMainControl.Main;
            if (local == null) return false;
            return DeliverReward(station != null ? station.transform.position : local.transform.position);
        }

        private void WithCoopLease(PeerLease lease, Action action)
        {
            DangerousPrototypeRules localRules = rules;
            CharacterMainControl localBorrower = borrower;
            ItemAgent_Gun localGun = borrowedGun;
            DangerousPrototypeVisuals localVisuals = visuals;
            List<FinaleShell> localFinales = finales;
            List<FinaleBomblet> localBomblets = bomblets;
            float localRecoil = recoilTime, localRecoilSpeed = recoilSpeed;
            Vector3 localDirection = recoilDirection;
            try
            {
                executingCoopShot = true;
                rules = lease.Rules; borrower = lease.Character; borrowedGun = lease.Gun;
                visuals = null; finales = lease.Finales; bomblets = lease.Bomblets;
                action();
            }
            finally
            {
                rules = localRules; borrower = localBorrower; borrowedGun = localGun; visuals = localVisuals;
                finales = localFinales; bomblets = localBomblets; recoilTime = localRecoil;
                recoilSpeed = localRecoilSpeed; recoilDirection = localDirection;
                executingCoopShot = false;
            }
        }

        private static void ClearCoopLease(PeerLease lease)
        {
            foreach (FinaleShell shell in lease.Finales) if (shell.Shell != null) UnityEngine.Object.Destroy(shell.Shell);
            lease.Finales.Clear();
            lease.Bomblets.Clear();
        }

        private void ClearCoopLeases()
        {
            foreach (PeerLease lease in coopLeases.Values) ClearCoopLease(lease);
            coopLeases.Clear();
            pendingCoopLease = 0f;
            nextCoopState = 0f;
            reportedCommission = null;
        }

        private void DestroyCoop()
        {
            ClearCoopLeases();
            if (coopChannel != null) coopChannel.Dispose();
            if (coopRewards != null) coopRewards.Dispose();
            if (coopShotView != null) coopShotView.Dispose();
            if (coopFireHarmony != null) coopFireHarmony.UnpatchAll(coopFireHarmony.Id);
            coopFireHarmony = null;
            attemptedCoopFireBinding = false;
            if (coopOwner == this) coopOwner = null;
            coopChannel = null;
            coopRewards = null;
            coopShotView = null;
        }
    }
}
