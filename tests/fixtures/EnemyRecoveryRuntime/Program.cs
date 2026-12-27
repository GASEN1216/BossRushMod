using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Pathfinding;
using UnityEngine;
using UnityEngine.AI;

namespace BossRush
{
    internal static class Program
    {
        private sealed class Owner
        {
            internal readonly EnemyRecoveryMonitor Runtime = new EnemyRecoveryMonitor();
            internal readonly List<CharacterMainControl> D = new List<CharacterMainControl>();
            internal readonly List<CharacterMainControl> E = new List<CharacterMainControl>();
            internal readonly List<CharacterMainControl> F = new List<CharacterMainControl>();
            internal readonly List<CharacterMainControl> G = new List<CharacterMainControl>();
            internal readonly ZombieModeRunState ZombieRun = new ZombieModeRunState();
            internal readonly ZombieModeRuntimeModule Zombie;
            internal readonly WavesArenaRuntimeModule Arena = new WavesArenaRuntimeModule();
            internal bool DActive, EActive, FActive, GActive, ZombieActive, ArenaActive;
            internal bool ThrowGQuery;
            internal bool ReliableAvailable = true;
            internal Vector3 ReliablePoint = new Vector3(2, 0, 0);
            internal int GReads, MarkerAIReads, Pressure, ReliableCalls;
            internal Vector3[] Points = { new Vector3(10, 0, 0), new Vector3(20, 0, 0) };
            internal readonly Dictionary<Teams, List<Vector3>> Allocation = new Dictionary<Teams, List<Vector3>>();
            internal Owner()
            {
                Zombie = new ZombieModeRuntimeModule(ZombieRun);
                Arena.SpawnPoints = () => Points;
                Zombie.BindEnemyRecoveryMonitor(Runtime); Arena.BindEnemyRecoveryMonitor(Runtime);
                Runtime.BindModeQueries(() => DActive, () => EActive, () => FActive, () => ArenaActive, () => ZombieActive,
                    () => { GReads++; if (ThrowGQuery) throw new Exception("G unavailable"); return GActive; });
                Runtime.BindTrackedEnemies(() => D, () => E, () => F, () => G,
                    Zombie.MonitorZombieModeEnemyRecovery, Arena.MonitorNormalBossRushRecovery);
                Runtime.BindSpawnPositions(() => Allocation, () => Points, () => Points, position => Points,
                    Zombie.AppendZombieModeRecoverySpawnCandidates, Reliable);
                Runtime.BindRecoveryPolicies(marker => ((ZombieModeEnemyRuntimeMarker)marker).IsBoss,
                    () => 100f, () => 5f,
                    (go, marker) => { MarkerAIReads++; return go.GetComponent<AICharacterController>(); },
                    enemy => Pressure++);
                Runtime.ClearEnemyRecoveryMonitorState();
            }
            private bool Reliable(out Vector3 position) { ReliableCalls++; position = ReliablePoint; return ReliableAvailable; }
            internal void Tick(float seconds)
            { Time.deltaTime = seconds; Time.time += seconds; Time.unscaledTime += seconds; Runtime.UpdateEnemyRecoveryMonitor(); }
        }
        private static int assertions;
        private static void Check(bool value, string message)
        { assertions++; if (!value) throw new Exception(message); }
        private static void Reset()
        {
            Time.time = 0; Time.deltaTime = 0; Time.unscaledTime = 0; Physics.Probes = 0; NavMesh.Probes = 0;
            Physics.Syncs = 0; Physics.ThrowOnSync = false; GameObject.TreeScans = 0; Debug.Warnings.Clear();
            FieldAdventureRoute.IsWalkable = (fromPoint, toPoint) => true;
            BossRushCoop.IsConnected = BossRushCoop.IsHost = false; BossRushCoop.RunId = string.Empty;
            BossRushCoop.Players.Clear();
            Physics.Ground = pos => pos.x >= 5 ? (Vector3?)new Vector3(pos.x, 0, pos.z) : null;
            Physics.CapsuleChecks = 0; Physics.WallLayer = 0; Physics.Booth = null;
            ArenaTrials.Active = null; AstarPath.active = null;
            NavMesh.PathStatus = NavMeshPathStatus.PathComplete;
            NavMesh.Ground = pos => null;
            CharacterMainControl.Main = new CharacterMainControl("player", new Vector3());
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = CharacterMainControl.Main });
        }
        private static IDictionary States(EnemyRecoveryMonitor runtime)
        { return (IDictionary)typeof(EnemyRecoveryMonitor).GetField("enemyRecoveryStates", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runtime); }
        private static void AppendE(Owner owner)
        { typeof(EnemyRecoveryMonitor).GetMethod("AppendModeERecoverySpawnCandidates", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(owner.Runtime, null); }
        private static CharacterMainControl Enemy(string name, float y = 0)
        { return new CharacterMainControl(name, new Vector3(0, y, 0)); }
        private static bool Finite(Vector3 value)
        { return !float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z) && !float.IsInfinity(value.z); }
        private static bool Same(Vector3 a, Vector3 b)
        { return a.x == b.x && a.y == b.y && a.z == b.z; }
        private static bool Same(Quaternion a, Quaternion b)
        { return a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w; }
        private static CharacterMainControl TrackedZombie(Owner owner, string name)
        {
            var enemy = Enemy(name);
            enemy.gameObject.Add(new ZombieModeEnemyRuntimeMarker());
            owner.ZombieRun.RunOnlyObjects.Add(new ZombieModeRunOnlyRecord { Kind = ZombieModeRunOnlyObjectKind.Enemy, GameObject = enemy.gameObject });
            return enemy;
        }
        private static void InvalidTransformCases()
        {
            Action<Transform>[] faults =
            {
                t => t.position = new Vector3(float.NaN, 0, 0),
                t => t.position = new Vector3(0, float.NegativeInfinity, 0),
                t => t.rotation = new Quaternion(),
                t => t.rotation = new Quaternion(float.MaxValue, float.MaxValue, 0, 1),
                t => t.rotation = new Quaternion(float.NaN, 0, 0, 1),
                t => t.localScale = new Vector3(1, float.PositiveInfinity, 1),
                t => t.localScale = new Vector3(1e30f, 1, 1),
                t => t.localScale = new Vector3(1, float.NaN, 1)
            };
            for (int i = 0; i < faults.Length; i++)
            {
                Reset(); var owner = new Owner { ZombieActive = true }; var enemy = TrackedZombie(owner, "ZombieMode_Run13_fault" + i);
                Quaternion rotation = new Quaternion(0, .6f, 0, .8f); Vector3 scale = new Vector3(1.2f, .9f, .8f);
                enemy.transform.rotation = rotation; enemy.transform.localScale = scale;
                var dynamicBody = enemy.gameObject.Add(new Rigidbody { velocity = new Vector3(float.NaN, 0, 0), angularVelocity = new Vector3(0, float.PositiveInfinity, 0) });
                var child = new GameObject { name = "secondaryBody" }; child.transform.parent = enemy.transform;
                var childBody = child.Add(new Rigidbody { velocity = new Vector3(float.NaN, 2, 3) });
                enemy.Health.CurrentHealth = 17; enemy.HealOnTeleport = true;
                owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position);
                faults[i](enemy.transform);
                enemy.movementControl.forceMove = true; enemy.movementControl.forceMoveVelocity = new Vector3(float.NaN, 0, 0);
                enemy.movementControl.Velocity = new Vector3(float.NaN, 0, 0); enemy.movementControl.MoveInput = new Vector3(float.NaN, 0, 0);
                enemy.Controller.PendingForces = new Vector3(float.NaN, 0, 0);
                enemy.Controller.PendingImpulses = new Vector3(0, float.NaN, 0);
                enemy.Controller.PendingLaunch = new Vector3(0, 0, float.NaN);
                owner.Tick(1);
                Check(enemy.Teleports == 1 && Same(enemy.transform.position, owner.ReliablePoint) && Finite(enemy.transform.position), "root fault " + i + " returns same entity to a reachable point");
                Check(Same(enemy.transform.rotation, rotation) && Same(enemy.transform.localScale, scale), "root fault " + i + " restores legal historical rotation and scale");
                Check(enemy.Health.CurrentHealth == 17 && owner.ZombieRun.RunOnlyObjects.Count == 1 && !enemy.Health.IsDead,
                    "root fault " + i + " keeps HP and registration without replacement or death");
                Check(!enemy.movementControl.forceMove && Same(enemy.movementControl.forceMoveVelocity, Vector3.zero) && Same(enemy.movementControl.Velocity, Vector3.zero) && Same(childBody.velocity, Vector3.zero) && Same(dynamicBody.angularVelocity, Vector3.zero), "root fault " + i + " clears official movement and all dynamic bodies");
                Check(enemy.Controller.ClearForces == 1 && Same(enemy.Controller.PendingForces, Vector3.zero) && Same(enemy.Controller.PendingImpulses, Vector3.zero) && Same(enemy.Controller.PendingLaunch, Vector3.zero) && enemy.PositionEvents == 0,
                    "root fault " + i + " clears accumulated forces without disable/enable or CharacterMainControl position events");
                Check(Debug.Warnings.Count == 1 && Debug.Warnings[0].Contains("node=.") && Debug.Warnings[0].Contains("instanceId=") && Debug.Warnings[0].Contains("velocityFinite=False") && Debug.Warnings[0].Contains("forceVelocityFinite=False") && Debug.Warnings[0].Contains("ZombieMode_Run13"), "root fault " + i + " records original bad state and run-bearing identity");
                enemy.movementControl.Advance(); enemy.Controller.Advance(); Check(Finite(enemy.transform.position), "cleared movement cannot reinfect the next tick");
                enemy.transform.rotation = new Quaternion(); owner.Tick(1);
                Check(enemy.Teleports == 2 && Same(enemy.transform.rotation, rotation) && Debug.Warnings.Count == 1,
                    "invalid transform bypasses ordinary four second fall cooldown and warnings stay throttled");
            }

            Reset(); var recoveryOwner = new Owner { ZombieActive = true }; var zombie = TrackedZombie(recoveryOwner, "child-chain");
            var bone = new GameObject { name = "ModelRoot" }; bone.transform.parent = zombie.transform;
            bone.transform.localPosition = new Vector3(0, 1, 0); bone.transform.localScale = new Vector3(2, 2, 2);
            var head = new GameObject { name = "HeadCollider" }; head.transform.parent = bone.transform; head.Add(new Collider()); head.Add(new HeadCollider());
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position); recoveryOwner.Tick(1);
            int scans = GameObject.TreeScans;
            bone.transform.localRotation = new Quaternion(float.NaN, 0, 0, 1);
            recoveryOwner.Tick(1); Check(zombie.Teleports == 0, "healthy root uses scheduled cached child-chain check");
            recoveryOwner.Tick(1);
            Check(zombie.Teleports == 1 && Same(bone.transform.localRotation, Quaternion.identity) && Same(bone.transform.localScale, new Vector3(2, 2, 2)) && Finite(head.transform.position), "bad collider ancestor is restored from a local snapshot");
            Check(GameObject.TreeScans == scans && Debug.Warnings[0].Contains("node=ModelRoot") && Debug.Warnings[0].Contains("localRotation=(NaN"), "cached child checks avoid tree scans and identify original broken ancestor");
            zombie.mainDamageReceiver.transform.localScale = new Vector3(float.NaN, 1, 1); recoveryOwner.Tick(2);
            Check(zombie.Teleports == 2 && Same(zombie.mainDamageReceiver.transform.localScale, Vector3.one), "body damage receiver has independent recovery coverage");

            Reset(); recoveryOwner = new Owner { ZombieActive = true, ReliableAvailable = false }; zombie = TrackedZombie(recoveryOwner, "pending");
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            zombie.transform.position = new Vector3(float.NaN, 0, 0); recoveryOwner.Tick(1); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 0 && float.IsNaN(zombie.transform.position.x) && Physics.Syncs == 0 && Physics.Probes == 0, "unreachable recovery cannot masquerade as an in-place repair or use ground-only fallback");
            recoveryOwner.ReliableAvailable = true; recoveryOwner.Tick(1);
            Check(zombie.Teleports == 1 && Finite(zombie.transform.position), "failed attempts cannot replace the last valid snapshot with NaN");

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "no snapshot");
            zombie.transform.position = new Vector3(float.NaN, 0, 0); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 0 && recoveryOwner.ReliableCalls == 0, "enemy first seen corrupt has no invented historical pose");
            var firstSeenState = (EnemyRecoveryMonitor.EnemyRecoveryState)States(recoveryOwner.Runtime)[zombie];
            Check(!firstSeenState.invalidTransformRecoveryPending, "no-history corruption cannot latch recovery pending forever");
            zombie.transform.position = Vector3.zero; recoveryOwner.Tick(2);
            zombie.transform.rotation = new Quaternion(); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 1 && Same(zombie.transform.rotation, Quaternion.identity),
                "external repair can establish a first legal snapshot for later corruption");

            for (int failure = 0; failure < 2; failure++)
            {
                Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "interrupted repair " + failure);
                zombie.Health.CurrentHealth = 17; zombie.HealOnTeleport = true;
                recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
                var interruptedState = (EnemyRecoveryMonitor.EnemyRecoveryState)States(recoveryOwner.Runtime)[zombie];
                zombie.transform.position = new Vector3(float.NaN, 0, 0);
                zombie.movementControl.Velocity = new Vector3(float.NaN, 0, 0);
                zombie.Controller.ThrowOnSafeTeleport = failure == 0; Physics.ThrowOnSync = failure == 1;
                recoveryOwner.Tick(1);
                Check(Finite(zombie.transform.position) && interruptedState.invalidTransformRecoveryPending && zombie.Health.CurrentHealth == 17,
                    "partial repair " + failure + " retains pending despite legal transforms and keeps HP");
                Check(Same(interruptedState.validPosition, Vector3.zero) && Same(zombie.movementControl.Velocity, Vector3.zero),
                    "partial repair " + failure + " retains historical snapshot and clears velocity before native teleport");
                zombie.Controller.ThrowOnSafeTeleport = false; Physics.ThrowOnSync = false;
                recoveryOwner.Tick(1);
                Check(zombie.Controller.SafeTeleports == 2 && !interruptedState.invalidTransformRecoveryPending && zombie.Health.CurrentHealth == 17 && Same(zombie.transform.position, recoveryOwner.ReliablePoint),
                    "partial repair " + failure + " retries next monitor tick and only complete sync clears pending");
            }

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "invalid candidate");
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            recoveryOwner.ReliablePoint = new Vector3(float.NaN, 0, 0); zombie.transform.rotation = new Quaternion(); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 0 && Same(zombie.transform.rotation, new Quaternion()), "even a selector success flag cannot admit a nonfinite target");

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "horde");
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            recoveryOwner.Zombie.HordeControlled.Add(zombie);
            zombie.transform.position = new Vector3(float.PositiveInfinity, 0, 0); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 0 && zombie.Controller.SafeTeleports == 0 && recoveryOwner.Zombie.StackChecks == 0,
                "horde-controlled zombies are neither recovered nor un-stacked while the formation places them");
            recoveryOwner.Zombie.HordeControlled.Clear(); zombie.transform.position = Vector3.zero; recoveryOwner.Tick(1);
            Check(recoveryOwner.Zombie.StackChecks > 0 && recoveryOwner.Zombie.LastStackCheck == zombie, "released horde zombies are monitored again");

            Reset(); recoveryOwner = new Owner { DActive = true }; zombie = Enemy("tracked D"); recoveryOwner.D.Add(zombie);
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            zombie.transform.position = new Vector3(float.PositiveInfinity, 0, 0); recoveryOwner.Tick(1);
            Check(zombie.Teleports == 1 && zombie.transform.position.x == 10, "other already tracked modes select nearest ground point using legal historical position");

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "normal");
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            scans = GameObject.TreeScans;
            for (int i = 0; i < 8; i++) recoveryOwner.Tick(1);
            Check(zombie.Teleports == 0 && GameObject.TreeScans == scans && Debug.Warnings.Count == 0, "healthy enemies have no tree rescans, teleports, or diagnostics within cache lifetime");
            Check(recoveryOwner.Zombie.StackChecks > 0 && recoveryOwner.Zombie.LastStackCheck == zombie, "zombie recovery sweep must run the stacked-zombie check on each tracked zombie with its marker");
            var unusedWeapon = new GameObject { name = "unused weapon collider" }; unusedWeapon.transform.parent = zombie.transform;
            unusedWeapon.Add(new Collider()); unusedWeapon.transform.localScale = new Vector3(float.NaN, 1, 1);
            var lateHead = new GameObject { name = "LateHead" }; lateHead.transform.parent = zombie.transform;
            lateHead.Add(new HeadCollider()); lateHead.Add(new Collider());
            Quaternion latestRotation = new Quaternion(.6f, 0, 0, .8f);
            zombie.transform.rotation = latestRotation; recoveryOwner.Tick(3);
            Check(zombie.Teleports == 0, "unrelated weapon colliders cannot trigger character recovery");
            lateHead.transform.localRotation = new Quaternion(); recoveryOwner.Tick(2);
            Check(zombie.Teleports == 1 && Same(lateHead.transform.localRotation, Quaternion.identity) && Same(zombie.transform.rotation, latestRotation),
                "late-created head colliders gain snapshots and current healthy root pose is retained");
            zombie.transform.localScale = new Vector3(0, -1, .00000001f); recoveryOwner.Tick(2);
            Check(zombie.Teleports == 1, "finite deliberate zero, negative, and small scale is not classified as NaN corruption");

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "late child under corrupt ancestor");
            bone = new GameObject { name = "ModelRoot" }; bone.transform.parent = zombie.transform;
            head = new GameObject { name = "KnownHead" }; head.transform.parent = bone.transform; head.Add(new HeadCollider()); head.Add(new Collider());
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position);
            lateHead = new GameObject { name = "UnsampledHead" }; lateHead.transform.parent = bone.transform; lateHead.Add(new HeadCollider()); lateHead.Add(new Collider());
            bone.transform.localScale = new Vector3(float.NaN, 1, 1);
            recoveryOwner.Tick(11);
            Check(zombie.Teleports == 1 && Finite(lateHead.transform.position) && Same(bone.transform.localScale, Vector3.one),
                "ancestor snapshot restores before an unsampled new head with inherited bad world transform");
            var state = (EnemyRecoveryMonitor.EnemyRecoveryState)States(recoveryOwner.Runtime)[zombie]; int cached = state.colliderTransforms.Count;
            lateHead.transform.parent = null; lateHead.transform.localRotation = new Quaternion(float.NaN, 0, 0, 1);
            recoveryOwner.Tick(10);
            Check(zombie.Teleports == 1 && state.colliderTransforms.Count == cached - 1,
                "detached corrupted collider is ignored and retired at hierarchy refresh");

            Reset(); recoveryOwner = new Owner { ZombieActive = true }; zombie = TrackedZombie(recoveryOwner, "reparented cached ancestor");
            var deepParent = zombie.transform;
            for (int i = 0; i < 3; i++)
            {
                var parent = new GameObject { name = "old-parent-" + i }; parent.transform.parent = deepParent; deepParent = parent.transform;
            }
            bone = new GameObject { name = "MovedBone" }; bone.transform.parent = deepParent;
            head = new GameObject { name = "KnownHead" }; head.transform.parent = bone.transform; head.Add(new HeadCollider()); head.Add(new Collider());
            recoveryOwner.Runtime.RegisterEnemyRecoveryAnchor(zombie, zombie.transform.position); recoveryOwner.Tick(1);
            bone.transform.parent = zombie.transform; bone.transform.localPosition = new Vector3(0, 2, 0); recoveryOwner.Tick(2);
            lateHead = new GameObject { name = "NewHeadAfterReparent" }; lateHead.transform.parent = bone.transform; lateHead.Add(new HeadCollider()); lateHead.Add(new Collider());
            bone.transform.localRotation = new Quaternion(float.NaN, 0, 0, 1); recoveryOwner.Tick(8);
            Check(zombie.Teleports == 1 && bone.transform.parent == zombie.transform && Same(bone.transform.localPosition, new Vector3(0, 2, 0)) && Finite(lateHead.transform.position),
                "current depth restores a reparented cached ancestor before its unsampled new head using the new parent snapshot");
        }
        private static void CheckFactionRecovery(bool bloodHunt, int size)
        {
            Reset();
            var owner = new Owner { EActive = !bloodHunt, FActive = bloodHunt };
            var enemies = bloodHunt ? owner.F : owner.E;
            for (int i = 0; i < size; i++)
            {
                var enemy = Enemy("faction" + i);
                enemies.Add(enemy);
                owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position);
            }

            // Give every sample a frame number. Verify coverage and peak work independently of batch order.
            var states = States(owner.Runtime);
            int peak = 0;
            var samples = new int[size];
            for (int frame = 1; frame <= 32; frame++)
            {
                foreach (var enemy in enemies) enemy.transform.position = new Vector3(frame, 0, 0);
                owner.Tick(1f / 32);
                int sampled = 0;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var state = (EnemyRecoveryMonitor.EnemyRecoveryState)states[enemies[i]];
                    if (state.lastSamplePosition.x != frame) continue;
                    samples[i]++;
                    sampled++;
                }
                peak = Math.Max(peak, sampled);
            }
            Check(Array.TrueForAll(samples, count => count == 1), "each E/F enemy sampled once in the first second");
            Check(peak < size / 2, "recovery work spread across frames");
            Console.WriteLine("Recovery " + (bloodHunt ? "F" : "E") + " size=" + size + " peak at 32 Hz=" + peak);

            owner.Tick(.875f);
            var retired = enemies[enemies.Count - 1];
            owner.Runtime.UnregisterEnemyRecovery(retired);
            enemies.Remove(retired);
            var replacement = Enemy("replacement");
            enemies.Add(replacement);
            owner.Runtime.RegisterEnemyRecoveryAnchor(replacement, new Vector3(8, 0, 0));
            replacement.transform.position = new Vector3(42, 0, 0);
            owner.Tick(.125f);
            Check(!states.Contains(retired) && states.Contains(replacement), "retirement and replacement during a sweep");
            owner.Tick(1f);
            var fresh = (EnemyRecoveryMonitor.EnemyRecoveryState)states[replacement];
            Check(fresh.lastSamplePosition.x == 42 && fresh.excludedAnchorPosition.x == 8,
                "next sweep covers replacement and preserves its spawn anchor");

            owner.Tick(.875f);
            owner.Runtime.ClearEnemyRecoveryMonitorState();
            enemies.Clear();
            owner.Tick(1f);
            Check(states.Count == 0, "clearing the run also cancels the unfinished sweep");
        }

        private static Owner FlatArena()
        {
            Reset();
            var owner = new Owner { ArenaActive = true };
            owner.Arena.Placement = new ArenaBossPlacement(owner.Arena);
            owner.Arena.BossesPerWave = 1;
            ArenaTrials.Active = new ArenaTrials { Arena = owner.Arena };
            NavMesh.Ground = Physics.Ground = p => new Vector3(p.x, 0, p.z);
            Physics.WallLayer = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask;
            Physics.WallX = 20; Physics.WallHalfWidth = .2f;
            return owner;
        }

        private static void ArenaPlacementCases()
        {
            var owner = FlatArena();
            var placement = owner.Arena.Placement;
            var island = new GraphNode { Walkable = true, Area = 2 };
            var land = new GraphNode { Walkable = true, Area = 1 };
            // 两处原始点吸附到同一小块地，另两处吸附到墙中和玩家安全距离内。
            AstarPath.active = new AstarPath
            {
                Sample = p => new NNInfo
                {
                    node = p.x == 29 ? island : land,
                    position = new Vector3(p.x == 15.5f ? 14 : p.x == 18.5f ? 20 :
                        p.x == 21.25f || p.x == 24.95f ? 23 : p.x, 0, p.z)
                }
            };
            var points = Array.ConvertAll(new[] { 15.5f, 18.5f, 21.25f, 24.95f, 29, 31, 36 }, x => new Vector3(x, 0, 0));
            Vector3 first, second, third, extra;
            Check(placement.TryFindBoss(points, out first) && Same(first, new Vector3(23, .15f, 0)),
                "a walkable node must still clear the wall and player after snapping");
            placement.Pending.Add(first);
            Check(placement.TryFindBoss(points, out second) && second.x == 31,
                "pending boss blocks both aliases of its landing and the disconnected island is skipped");
            owner.Arena.CurrentWaveBosses.Add(new CharacterMainControl("second", second));
            Check(placement.TryFindBoss(points, out third) && third.x == 36,
                "third boss respects pending and already spawned seats");
            Check(placement.TryFindAffix(points[3], out extra) && (first - extra).sqrMagnitude > 1f,
                "a reinforcement cannot land on a pending boss even through another raw point");
            placement.Pending.Remove(first);
            var twin = new CharacterMainControl("twin", first);
            ArenaTrials.Active.Foes.Add(twin);
            Check(placement.TryFindBoss(points, out extra) && extra.x == 36,
                "an active affix body occupies its point without a wave seat");
            UnityEngine.Object.Destroy(twin.gameObject);
            Check(placement.TryFindBoss(points, out extra) && Same(extra, first),
                "released reservation and destroyed body no longer consume the point");

            var flank = new Vector3(0, 0, 27);
            Check(placement.TryFindBoss(new[] { first, flank }, out extra) && extra.z == 27,
                "a live boss should bias the next seat towards another approach");
            owner.Arena.CurrentWaveBosses.Clear();
            placement.Pending.Add(first);
            Check(placement.TryFindBoss(new[] { new Vector3(27, 0, 0), flank }, out extra) && extra.z == 27,
                "a pending spawn should also bias the next seat towards another approach");
            placement.Pending.Clear();
            Physics.Booth = first;
            Check(placement.TryFindBoss(new[] { first, flank }, out extra) && extra.z == 27,
                "a pocket with no physical exit is not a seat even on the same A* island");
            Physics.Booth = null;
            Check(placement.TryFindAffix(new Vector3(18, 0, 0), out extra, first) && extra.x > 20,
                "a nearby guard should stay on its summoner's side of the wall");

            AstarPath.active.isScanning = true;
            Check(!placement.TryFindBoss(points, out extra), "A* rescan does not silently use an unrelated NavMesh");
            AstarPath.active = null;
            NavMesh.PathStatus = NavMeshPathStatus.PathPartial;
            Check(!placement.TryFindBoss(points, out extra) && !placement.TryFindAffix(first, out extra),
                "partial paths reject all locations including fallback rings");
            NavMesh.PathStatus = NavMeshPathStatus.PathComplete;
            Physics.WallLayer = Duckov.Utilities.GameplayDataSettings.Layers.halfObsticleLayer;
            var large = new CharacterMainControl("giant", first);
            var blink = new Vector3(21, 0, 0);
            Check(placement.TryBlink(large, blink, out extra), "ordinary body fits beside low cover");
            large.mainDamageReceiver.gameObject.Add(new CapsuleCollider { radius = .6f, height = 1.5f });
            large.transform.localScale = Vector3.one * 1.4f;
            Check(!placement.TryBlink(large, blink, out extra), "blink respects the scaled damage capsule at low cover");
        }

        private static void CoopPlacementCases()
        {
            var owner = FlatArena();
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
            var guest = new CharacterMainControl("guest", new Vector3(23, 0, 0));
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = guest });
            var placement = owner.Arena.Placement;
            owner.Points = new[] { guest.transform.position, new Vector3(28, 0, 0), new Vector3(39, 0, 0) };
            Vector3 point;
            Check(placement.TryFindBoss(owner.Points, out point) && point.x == 39,
                "a map point far from the host must still clear the guest");
            var boss = new CharacterMainControl("host boss", new Vector3(20, 0, 0));
            Check(!placement.TryBlink(boss, Vector3.zero, out point),
                "a blink toward the guest cannot overlap another player");
            NavMesh.Ground = p => p.x == 0 ? (Vector3?)null : new Vector3(p.x, 0, p.z);
            Check(placement.TryFindBoss(owner.Points, out point) && point.x == 39,
                "a live host off the navigation surface cannot stall the next wave");

            CharacterMainControl.Main.Health.IsDead = true;
            NavMesh.Ground = p => new Vector3(p.x, 0, p.z);
            Check(placement.TryFindBoss(new[] { Vector3.zero }, out point) && point.x == 0,
                "a dead host no longer excludes a reachable point far from the surviving guest");
            CharacterMainControl.Main = null;
            owner.Runtime.AttachPlacement(boss, placement);
            owner.Runtime.ValidateAndFixBossPosition(boss);
            Check(boss.Teleports == 1 && boss.transform.position.x == 39,
                "wall recovery works with no local body and avoids the survivor");
            owner.ArenaActive = false;
            foreach (bool bloodHunt in new[] { false, true })
            {
                owner.EActive = !bloodHunt; owner.FActive = bloodHunt;
                var enemy = Enemy("faction");
                (bloodHunt ? owner.F : owner.E).Add(enemy);
                owner.Tick(1);
                Check(States(owner.Runtime).Contains(enemy), "E/F sweep continues with only the guest alive");
            }
            guest.Health.IsDead = true;
            Check(!placement.TryFindBoss(owner.Points, out point), "no spawn without a live player");
        }

        private static void ArenaWallCases()
        {
            var owner = FlatArena();
            var wall = new Vector3(20, 0, 0);
            var boss = new CharacterMainControl("boss", wall) { HealOnTeleport = true };
            boss.Health.CurrentHealth = 23;
            owner.Arena.CurrentBoss = boss;
            owner.Runtime.AttachPlacement(boss, owner.Arena.Placement);
            boss.Health.Invincible = true;
            owner.Runtime.ValidateAndFixBossPosition(boss);
            owner.Tick(1); owner.Tick(1);
            Check(boss.Teleports == 0, "spawn and periodic checks do not interrupt an invincible boss phase");
            boss.Health.Invincible = false;
            var delayed = owner.Runtime.DelayedBossPositionValidation(boss, .5f);
            Check(delayed.MoveNext() && !delayed.MoveNext() && boss.Teleports == 1 &&
                Math.Abs(boss.transform.position.x - 20) > .8f && boss.Health.CurrentHealth == 23,
                "normal floor height cannot hide an embedded spawn and the repaired boss retains health");

            boss.Health.IsDead = true;
            owner.Arena.CurrentBoss = null;
            var twin = new CharacterMainControl("last twin", wall) { HealOnTeleport = true };
            twin.Health.CurrentHealth = 17;
            ArenaTrials.Active.Foes.Add(twin);
            owner.Tick(1);
            Check(twin.Teleports == 0, "a single sample of overlap does not move a living twin");
            twin.transform.position = new Vector3(20.51f, 0, 0);
            for (int i = 0; i < 12; i++) owner.Tick(1);
            Check(twin.Teleports == 0, "shooting from cover with the movement capsule outside the wall is allowed");
            twin.transform.position = wall;
            owner.Tick(1);
            Check(twin.Teleports == 0, "leaving a wall resets the consecutive overlap count");
            owner.Tick(1);
            Check(twin.Teleports == 1 && Math.Abs(twin.transform.position.x - 20) > .8f && twin.Health.CurrentHealth == 17,
                "a surviving twin is repaired without healing even after the last wave boss is gone");

            owner = FlatArena();
            boss = new CharacterMainControl("isolated floor", new Vector3(25, 0, 0));
            owner.Arena.CurrentBoss = boss;
            var mainFloor = new GraphNode { Walkable = true, Area = 1 };
            var container = new GraphNode { Walkable = true, Area = 2 };
            AstarPath.active = new AstarPath
            {
                Sample = p => new NNInfo { node = Math.Abs(p.x - 25) < 1 ? container : mainFloor, position = p }
            };
            for (int i = 0; i < 10; i++) owner.Tick(1);
            Check(boss.Teleports == 0, "isolated floor is not a wall collision and waits for the stationary threshold");
            AstarPath.active.isScanning = true;
            owner.Tick(1);
            Check(boss.Teleports == 0, "no isolation decision while the graph is rebuilding");
            AstarPath.active.isScanning = false;
            owner.Tick(1);
            Check(boss.Teleports == 1 && Math.Abs(boss.transform.position.x - 25) >= 1,
                "a stationary boss on a disconnected floor returns to a reachable point without touching a wall");

            owner = FlatArena();
            boss = new CharacterMainControl("closed booth", new Vector3(25, 0, 0));
            owner.Arena.CurrentBoss = boss;
            for (int i = 0; i < 12; i++) owner.Tick(1);
            Check(boss.Teleports == 0, "a stationary boss with a route around cover remains in place");
            Physics.Booth = boss.transform.position;
            owner.Tick(1);
            Check(boss.Teleports == 1, "walls closing around a stationary foe can block exits without changing the graph");

            owner = FlatArena();
            boss = new CharacterMainControl("air wall", new Vector3(25, 0, 0));
            owner.Arena.CurrentBoss = boss;
            owner.Points = new[] { new Vector3(16, 0, 0) };
            FieldAdventureRoute.IsWalkable = (fromPoint, toPoint) => fromPoint.x < Physics.WallX;
            for (int i = 0; i < 12; i++) owner.Tick(1);
            Check(boss.Teleports == 1 && boss.transform.position.x < Physics.WallX,
                "the first nearby retreat is still behind the barrier, so recovery must use the open map seat");

            owner = FlatArena();
            boss = new CharacterMainControl("no exit", wall);
            owner.Arena.CurrentBoss = boss;
            Physics.WallHalfWidth = 100;
            Vector3 rejected;
            Check(!owner.Arena.Placement.TryFindBoss(owner.Points, out rejected) &&
                !owner.Arena.Placement.TryFindAffix(wall, out rejected), "neither wave nor affix falls back into solid geometry");
            owner.Tick(1); owner.Tick(1); owner.Tick(1);
            Check(boss.Teleports == 0 && Same(boss.transform.position, wall), "no recovery via unchecked ground-only points");
            Physics.WallHalfWidth = .2f;
            owner.Tick(1);
            Check(boss.Teleports == 1, "the next inspection retries once space clears");

            foreach (bool bloodHunt in new[] { false, true })
            {
                owner = FlatArena();
                owner.ArenaActive = false; owner.EActive = !bloodHunt; owner.FActive = bloodHunt;
                var enemy = new CharacterMainControl("faction", wall);
                (bloodHunt ? owner.F : owner.E).Add(enemy);
                for (int i = 0; i < 12; i++) owner.Tick(1);
                Check(States(owner.Runtime).Contains(enemy) && Physics.CapsuleChecks == 0 && enemy.Teleports == 0,
                    "faction monitoring does not run arena collision checks");
            }
        }

        private static void Main()
        {
            CoopPlacementCases();
            ArenaPlacementCases();
            ArenaWallCases();
            CheckFactionRecovery(false, 100);
            CheckFactionRecovery(true, 389);
            InvalidTransformCases();
            Reset(); var owner = new Owner(); var enemy = Enemy("inactive");
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position); owner.Tick(1);
            Check(States(owner.Runtime).Count == 0 && Physics.Probes == 0 && owner.GReads == 1, "inactive recovery clears state before geometry work");
            owner.DActive = true; owner.D.Add(enemy); owner.ThrowGQuery = true; owner.Tick(.5f);
            Check(States(owner.Runtime).Count == 0, "subsecond tick returns before enumerating enemies");
            owner.Tick(.5f); Check(States(owner.Runtime).Count == 1, "one second sampling survives unavailable G query");

            Reset(); owner = new Owner { DActive = true, EActive = true }; var d = Enemy("D"); var e = Enemy("E"); owner.D.Add(d); owner.E.Add(e);
            owner.Tick(1); Check(States(owner.Runtime).Contains(d) && !States(owner.Runtime).Contains(e), "D retains priority over E during overlap");
            UnityEngine.Object.Destroy(d.gameObject); owner.Tick(1); Check(States(owner.Runtime).Count == 0, "destroyed components are removed from recovery state");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("falling"); owner.D.Add(enemy);
            enemy.Health.CurrentHealth = 23; enemy.HealOnTeleport = true;
            var body = enemy.gameObject.Add(new Rigidbody { velocity = new Vector3(2, 3, 4), angularVelocity = new Vector3(5, 6, 7) });
            var ai = enemy.gameObject.Add(new AICharacterController());
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position);
            for (int i = 1; i <= 3; i++) { enemy.transform.position = new Vector3(0, -3 * i, 0); owner.Tick(1); }
            Check(enemy.Teleports == 1 && enemy.transform.position.x == 10 && Math.Abs(enemy.transform.position.y - .15f) < .001f,
                "three continuous falling samples recover to nearest alternate grounded point");
            Check(enemy.Health.CurrentHealth == 23 && body.velocity.x == 0 && body.angularVelocity.y == 0,
                "recovery preserves damaged health and clears dynamic velocity");
            Check(ai.noticed && ai.Targets == 1 && ai.Notices == 1 && ai.forceTracePlayerDistance == 500,
                "recovered ordinary enemy regains player aggro");
            for (int i = 1; i <= 3; i++) { enemy.transform.position = new Vector3(0, -3 * i, 0); owner.Tick(1); }
            Check(enemy.Teleports == 1, "four second recovery cooldown blocks immediate repeated falls");
            enemy.transform.position = new Vector3(0, -12, 0);
            owner.Tick(1); Check(enemy.Teleports == 2, "recovery becomes eligible at exact cooldown boundary");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("stationary"); owner.D.Add(enemy);
            CharacterMainControl.Main.transform.position = new Vector3(0, 100, 0);
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position);
            owner.Tick(10); Check(enemy.Teleports == 0, "stationary enemy without ground is not recovered from player height alone");
            Physics.Ground = pos => pos.x == 0 ? (Vector3?)new Vector3(0, 1, 0) : new Vector3(pos.x, 0, 0);
            owner.Tick(1); Check(enemy.Teleports == 1, "stationary enemy below sampled ground recovers after delay");

            Reset(); owner = new Owner { ZombieActive = true }; enemy = new CharacterMainControl("distant", new Vector3(101, 0, 0));
            var marker = enemy.gameObject.Add(new ZombieModeEnemyRuntimeMarker());
            ai = enemy.gameObject.Add(new AICharacterController());
            owner.ZombieRun.RunOnlyObjects.Add(new ZombieModeRunOnlyRecord { Kind = ZombieModeRunOnlyObjectKind.Enemy, GameObject = enemy.gameObject });
            owner.Tick(1); Check(marker.Owner == enemy && owner.ZombieRun.RunOnlyObjects[0].Target == marker, "zombie enumeration backfills marker and owner once found");
            owner.Tick(4); Check(owner.ReliableCalls == 0, "distant recovery waits full five seconds");
            owner.Tick(1); Check(owner.ReliableCalls == 1 && enemy.transform.position.x == 2 && owner.MarkerAIReads == 1 && ai.noticed,
                "eligible distant zombie uses reliable near-player point and marker AI");
            marker.IsBoss = true; enemy.transform.position = new Vector3(101, 0, 0); owner.Tick(6); owner.Tick(6);
            Check(owner.ReliableCalls == 1, "boss marker is excluded from distant recovery");

            Reset(); owner = new Owner { EActive = true }; owner.Allocation[Teams.wolf] = new List<Vector3>();
            AppendE(owner); int probes = Physics.Probes; AppendE(owner);
            Check(probes == 2 && Physics.Probes == probes, "same E source array reuses validated geometry cache");
            owner.Points = new[] { new Vector3(30, 0, 0) }; AppendE(owner);
            Check(Physics.Probes == probes + 1, "replaced source array rebuilds geometry cache");
            owner.Runtime.ClearEnemyRecoveryMonitorState(); AppendE(owner);
            Check(Physics.Probes == probes + 2, "clear invalidates source identity cache");

            Reset(); owner = new Owner { ZombieActive = true }; enemy = Enemy("falling zombie");
            enemy.gameObject.Add(new ZombieModeEnemyRuntimeMarker());
            owner.ZombieRun.RunOnlyObjects.Add(new ZombieModeRunOnlyRecord { Kind = ZombieModeRunOnlyObjectKind.Enemy, GameObject = enemy.gameObject });
            owner.Tick(1);
            for (int i = 1; i <= 3; i++) { enemy.transform.position = new Vector3(0, -3 * i, 0); owner.Tick(1); }
            Check(owner.ReliableCalls == 1 && enemy.Teleports == 1 && enemy.transform.position.x == 2,
                "Falling zombie must use the same validated reachable selector as distant recovery");
            Reset(); owner = new Owner { ZombieActive = true, ReliableAvailable = false }; enemy = Enemy("unreachable zombie");
            enemy.gameObject.Add(new ZombieModeEnemyRuntimeMarker());
            owner.ZombieRun.RunOnlyObjects.Add(new ZombieModeRunOnlyRecord { Kind = ZombieModeRunOnlyObjectKind.Enemy, GameObject = enemy.gameObject });
            owner.Tick(1);
            for (int i = 1; i <= 3; i++) { enemy.transform.position = new Vector3(0, -3 * i, 0); owner.Tick(1); }
            Check(owner.ReliableCalls == 1 && enemy.Teleports == 0,
                "No reachable Zombie point must not fall through to generic raycast-only map points");

            Reset(); owner = new Owner { ArenaActive = true }; var a = Enemy("single"); var b = Enemy("multi");
            owner.Arena.CurrentBoss = a; owner.Arena.BossesPerWave = 1; owner.Tick(1);
            Check(States(owner.Runtime).Contains(a), "arena adapter monitors current single boss");
            owner.Arena.BossesPerWave = 2; owner.Arena.CurrentWaveBosses.Add(b); owner.Tick(1);
            Check(States(owner.Runtime).Contains(b) && !States(owner.Runtime).Contains(a), "arena adapter changes to wave list and retires unseen boss state");

            Reset(); owner = new Owner(); var candidates = new List<Vector3>(); bool validated = true;
            owner.ZombieRun.EffectiveSpawnPoints = new List<ZombieModeSpawnPoint> { new ZombieModeSpawnPoint { Position = new Vector3(8, 0, 0) } };
            owner.ZombieRun.SpawnPoints = new List<ZombieModeSpawnPoint> { new ZombieModeSpawnPoint { Position = new Vector3(9, 0, 0) } };
            owner.Zombie.AppendZombieModeRecoverySpawnCandidates(candidates, ref validated);
            Check(candidates.Count == 1 && candidates[0].x == 8 && !validated, "zombie effective candidates retain priority and reset prevalidation");
            candidates.Clear(); owner.ZombieRun.EffectiveSpawnPoints.Clear(); owner.Zombie.AppendZombieModeRecoverySpawnCandidates(candidates, ref validated);
            Check(candidates.Count == 1 && candidates[0].x == 9, "empty effective candidates fall back to original zombie spawn points");

            Reset(); owner = new Owner { FActive = true }; enemy = Enemy("spawn", -5);
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0)); enemy.Health.CurrentHealth = 31; enemy.HealOnTeleport = true;
            owner.Runtime.ValidateAndFixBossPosition(enemy);
            Check(enemy.Teleports == 1 && enemy.Health.CurrentHealth == 31 && owner.Pressure == 1, "spawn void validation shares recovery state and F pressure policy");
            owner.FActive = false; owner.EActive = true; enemy.transform.position = new Vector3(0, -10, 0);
            ai = enemy.gameObject.Add(new AICharacterController()); owner.Runtime.ValidateAndFixBossPosition(enemy);
            Check(!ai.noticed && owner.Pressure == 1, "E recovery preserves faction aggro policy");
            var delayed = owner.Runtime.DelayedBossPositionValidation(enemy, 2.5f);
            Check(delayed.MoveNext() && ((WaitForSeconds)delayed.Current).Seconds == 2.5f, "delayed validation yields original duration");
            UnityEngine.Object.Destroy(enemy.gameObject); int before = Physics.Probes;
            Check(!delayed.MoveNext() && Physics.Probes == before, "destroyed delayed-validation target exits without probing");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("stopped replica", -5);
            enemy.gameObject.Add(new CoopAiPredictionReplicaMarker { Replica = true });
            owner.D.Add(enemy); owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0));
            owner.Runtime.ValidateAndFixBossPosition(enemy); owner.Tick(12);
            Check(BossRushCoop.HasWorldAuthority && Physics.Probes == 0 && enemy.Teleports == 0,
                "actual entity authority rejects former client replica despite offline world authority and active mode");
            Check(!owner.Runtime.DelayedBossPositionValidation(enemy, 1).MoveNext(),
                "known replica never schedules delayed world validation");

            foreach (string change in new[] { "stop", "room", "role" })
            {
                Reset(); owner = new Owner { FActive = true }; enemy = Enemy("old host " + change, -5);
                BossRushCoop.IsConnected = BossRushCoop.IsHost = true; BossRushCoop.RunId = "original";
                enemy.gameObject.Add(new CoopAiPredictionReplicaMarker { AuthorityBound = true, AuthorityRun = "original" });
                owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0));
                delayed = owner.Runtime.DelayedBossPositionValidation(enemy, 2);
                Check(delayed.MoveNext(), "original host delayed validation starts before " + change);
                if (change == "stop") BossRushCoop.IsConnected = false;
                else if (change == "room") BossRushCoop.RunId = "new";
                else BossRushCoop.IsHost = false;
                Check(!delayed.MoveNext() && Physics.Probes == 0 && enemy.Teleports == 0 && owner.FActive,
                    "delayed actual validation rejects " + change + " while original mode is still active");
                owner.Runtime.MonitorEnemyRecovery(enemy, CharacterMainControl.Main);
                Check(Physics.Probes == 0 && enemy.Teleports == 0, "periodic actual monitor rejects old actor after " + change);
            }

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("new solo", -5);
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0));
            owner.Runtime.ValidateAndFixBossPosition(enemy);
            Check(enemy.Teleports == 1, "new unmarked single-player actor keeps original recovery gameplay");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("commit changed room", -5);
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true; BossRushCoop.RunId = "original";
            enemy.gameObject.Add(new CoopAiPredictionReplicaMarker { AuthorityBound = true, AuthorityRun = "original" });
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0));
            Physics.Ground = pos => { BossRushCoop.RunId = "replacement"; return new Vector3(pos.x, 0, pos.z); };
            owner.Runtime.ValidateAndFixBossPosition(enemy);
            Check(enemy.Teleports == 0 && enemy.transform.position.y == -5,
                "actual movement commit rechecks original entity after fallible geometry callback");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("transform repair changed room");
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true; BossRushCoop.RunId = "original";
            enemy.gameObject.Add(new CoopAiPredictionReplicaMarker { AuthorityBound = true, AuthorityRun = "original" });
            owner.D.Add(enemy); owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, enemy.transform.position);
            enemy.transform.position = new Vector3(float.NaN, 0, 0);
            Physics.Ground = pos => { BossRushCoop.RunId = "replacement"; return new Vector3(pos.x, 0, pos.z); };
            owner.Tick(1);
            Check(enemy.Teleports == 0 && float.IsNaN(enemy.transform.position.x),
                 "lost entity authority blocks transform repair writes after a geometry callback");

            Reset(); owner = new Owner { DActive = true }; enemy = Enemy("fallback lost role", -5);
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true; BossRushCoop.RunId = "original";
            enemy.gameObject.Add(new CoopAiPredictionReplicaMarker { AuthorityBound = true, AuthorityRun = "original" });
            owner.Runtime.RegisterEnemyRecoveryAnchor(enemy, new Vector3(0, 5, 0));
            enemy.ThrowOnSetPosition = true; enemy.BeforeSetPosition = () => BossRushCoop.IsConnected = false;
            owner.Runtime.ValidateAndFixBossPosition(enemy);
            Check(enemy.Teleports == 1 && enemy.transform.position.y == -5,
                "SetPosition exception after StopNetwork cannot fall back to moving old world actor");
            Console.WriteLine("EnemyRecoveryRuntime: PASS " + assertions + " assertions");
        }
    }
}
