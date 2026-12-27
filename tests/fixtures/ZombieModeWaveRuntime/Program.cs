using System;
using BossRush;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static int assertions, scenarios;
    private static readonly ZombieModeCombatPhase[] PreparationPhases = {
        ZombieModeCombatPhase.InitialPreparation, ZombieModeCombatPhase.Preparation,
        ZombieModeCombatPhase.ExtractionOpportunity
    };

    private sealed class World
    {
        internal ModBehaviour Host;
        internal ZombieModeRunState State;
        internal ZombieModeRuntimeModule Runtime;
    }

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new Exception(message);
    }

    private static World New(ZombieModeCombatPhase phase = ZombieModeCombatPhase.Combat, int wave = 23, bool inside = false)
    {
        scenarios++;
        BossRushCoop.IsConnected = BossRushCoop.IsHost = false;
        BossRushCoop.AnyPlayerAlive = true;
        BossRushCoop.RunId = string.Empty;
        BossRushCoop.LocalAssetId = "fixture-asset";
        BossRushCoop.RemotePlayer = null;
        BossRushCoop.Players.Clear();
        Health.Reset();
        Debug.Warnings.Clear();
        Duckov.UI.NotificationText.Messages.Clear();
        SceneManager.ActiveBuildIndex = 3;
        Time.unscaledTime = 100f;
        Time.unscaledDeltaTime = 1f;
        CharacterMainControl.Main = new CharacterMainControl("player", true);
        CharacterMainControl.Main.transform.position = new Vector3(inside ? 0f : 30f, 0f, 0f);
        var world = new World {
            Host = new ModBehaviour(),
            State = new ZombieModeRunState {
                RunId = 7, SceneBuildIndex = 3, LifecyclePhase = ZombieModeLifecyclePhase.Active,
                CombatPhase = phase, CurrentWave = wave, CurrentWaveKillTarget = 10,
                CurrentWaveKills = 9, ActiveSafeZoneActive = true, ActiveSafeZoneRadius = 8f,
                PreparationTimer = 2f, BeaconChannelDuration = 1f
            }
        };
        world.Runtime = new ZombieModeRuntimeModule(world.Host, world.State);
        world.Runtime.RegisterZombieModeEventListeners(world.State.RunId);
        ZombieModeInkBanner.Host = world.Host;
        return world;
    }

    private static void FullProgressTick()
    {
        foreach (bool inside in new[] { false, true })
        foreach (int wave in new[] { 1, 23, 24, 25, 26 })
        {
            World world = New(wave: wave, inside: inside);
            bool boss = wave % 5 == 0;
            world.State.CurrentWaveKillTarget = boss ? 0 : 10;
            world.State.CurrentWaveKills = boss ? 0 : 10;
            world.State.CurrentWaveBossesRemaining = 0;
            // A stale/failing safe-zone presentation must not precede completed combat.
            world.Host.Faults.Add("safe-zone-tick");
            world.Runtime.TickZombieModeWaveController(0.1f);
            Check(world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection, "full combat goal must settle inside and outside circle, wave " + wave);
            Check(world.Host.Count("reward-selection") == 1, "one reward transition for full goal");
            Check(world.Host.Count("safe-zone-tick") == 0, "goal fallback runs before safe-zone work");
            Check(world.State.PollutionFromNatural == (boss ? 1 : 0), "boss pollution credited once");
            world.Host.Faults.Clear();
            world.Runtime.TickZombieModeWaveController(5f);
            world.Runtime.StartZombieModeWave(world.State.RunId);
            Check(world.Host.Count("reward-selection") == 1 && world.State.CurrentWave == wave, "reward phase cannot resettle or start wave");
            Check(world.State.LastCompletedWave == wave, "successful settlement records the wave for medal payout");
        }

        World incomplete = New();
        incomplete.Runtime.TickZombieModeWaveController(10f);
        Check(incomplete.State.CombatPhase == ZombieModeCombatPhase.Combat && incomplete.Host.Count("ambient-pressure") == 1, "incomplete ordinary goal stays combat");
        World bossAlive = New(wave: 25);
        bossAlive.State.CurrentWaveKillTarget = 0;
        bossAlive.State.CurrentWaveBossesRemaining = 1;
        bossAlive.Runtime.TickZombieModeWaveController(1f);
        Check(bossAlive.State.CombatPhase == ZombieModeCombatPhase.Combat, "live boss prevents fallback settlement");
        World hordeUp = New();
        hordeUp.State.CurrentWaveKillTarget = 10;
        hordeUp.State.CurrentWaveKills = 10;
        hordeUp.Runtime.horde = new ZombieModeHordeRuntime { HoldsWave = true };
        hordeUp.Runtime.TickZombieModeWaveController(1f);
        Check(hordeUp.State.CombatPhase == ZombieModeCombatPhase.Combat && hordeUp.Host.Count("reward-selection") == 0, "a standing horde holds the wave open");
        // CR-2026-12-09-002：压着结算时战斗更新照跑（便携安全区驱逐），不能在达标后整帧早返。
        Check(hordeUp.Host.Count("safe-zone-tick") == 1, "safe-zone eviction keeps ticking while a horde holds the wave");
        Check(hordeUp.Runtime.horde.Hurried == 1, "a held wave asks the horde to hurry a pending opener");
        hordeUp.Runtime.horde.HoldsWave = false;
        hordeUp.Runtime.TickZombieModeWaveController(1f);
        Check(hordeUp.State.CombatPhase == ZombieModeCombatPhase.RewardSelection, "wave settles once the horde is gone");
    }

    private static void HordeHoldsFinishedObjective()
    {
        foreach (bool succeed in new[] { true, false })
        {
            World world = New(wave: 3, inside: succeed);
            world.State.CurrentWaveKillTarget = 0;
            world.State.CurrentWaveObjective = ZombieModeWaveObjectiveType.DefendPurificationTower;
            world.State.ObjectiveActive = true;
            world.State.ObjectiveDurationSeconds = world.State.ObjectiveTargetCount = 2;
            world.State.ObjectiveTimeoutSeconds = 3f;
            world.Runtime.horde = new ZombieModeHordeRuntime { HoldsWave = true };
            for (int frame = 0; frame < 6; frame++)
                world.Runtime.TickZombieModeWaveController(1f);

            Check(world.State.CombatPhase == ZombieModeCombatPhase.Combat && world.Host.Count("safe-zone-tick") == 6,
                  "a held tactical wave keeps combat and safe-zone eviction active");
            Check(world.Host.Count("WaveObjective") == (succeed ? 1 : 0), "a held tower completion grants a single requisition");
            Check(world.State.PollutionFromNatural == (succeed ? 0 : 1) && CharacterMainControl.Main.Health.SetHealthCalls == (succeed ? 0 : 1),
                  "a held tower timeout applies pollution and damage just once");
            world.Runtime.horde.HoldsWave = false;
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.Host.Count("reward-selection") == 1 && world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection,
                  "the horde releases completed and timed-out objectives alike");
            Check(world.State.ObjectiveElapsedSeconds == (succeed ? 2f : 3f), "finished objective stops ticking while waiting for a horde");
        }
    }

    private static void TacticalAmbientPressure()
    {
        World world = New(wave: 23);
        int endOfKillWavePressure = world.Runtime.GetZombieModeAmbientPressureTarget();
        foreach (var objective in new[] { ZombieModeWaveObjectiveType.DefendPurificationTower, ZombieModeWaveObjectiveType.GrabAirdrop })
        {
            world.State.CurrentWaveObjective = objective;
            world.State.CurrentWaveKillTarget = 0;
            int previousSpawns = world.Host.Count("ambient-spawn");
            world.Runtime.TickAmbientForTest(10f);
            Check(world.Host.Count("ambient-spawn") == previousSpawns + 1, "tactical wave gets reinforcements: " + objective);
            Check(world.Runtime.GetZombieModeAmbientPressureTarget() > endOfKillWavePressure,
                "tactical wave pressure stays above the end-of-kill-wave floor");
        }

        world.State.CurrentWaveObjective = ZombieModeWaveObjectiveType.KillCount;
        world.State.CurrentWaveKillTarget = world.State.CurrentWaveKills;
        int tacticalSpawns = world.Host.Count("ambient-spawn");
        world.Runtime.TickAmbientForTest(10f);
        Check(world.Host.Count("ambient-spawn") == tacticalSpawns, "completed kill-count wave still stops ambient spawning");
    }

    private static void PreparationAndPhaseGates()
    {
        foreach (ZombieModeCombatPhase phase in PreparationPhases)
        foreach (bool inside in new[] { false, true })
        {
            World world = New(phase, inside: inside);
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.State.PreparationTimer == 1f, "preparation timer advances regardless of circle position: " + phase);
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.State.CombatPhase == ZombieModeCombatPhase.Combat && world.State.CurrentWave == 24, "preparation timeout starts next wave");
            Check(world.State.CurrentWaveKills == 0 && world.State.CurrentWaveKillTarget == 10, "start initializes ordinary wave goal");
            Check(world.State.LastCompletedWave < world.State.CurrentWave, "starting a wave cannot count it as completed for medals");
            world.Runtime.StartZombieModeWave(world.State.RunId);
            Check(world.State.CurrentWave == 24 && world.Host.Count("cleanup-preparation") == 1, "start wave is idempotent after combat transition");
        }

        foreach (ZombieModeCombatPhase phase in new[] { ZombieModeCombatPhase.None, ZombieModeCombatPhase.Combat,
            ZombieModeCombatPhase.Settling, ZombieModeCombatPhase.RewardSelection, ZombieModeCombatPhase.SuccessExit,
            ZombieModeCombatPhase.FailedExit })
        {
            World world = New(phase);
            world.Runtime.StartZombieModeWave(world.State.RunId);
            Check(world.State.CurrentWave == 23 && world.Host.Count("cleanup-preparation") == 0, "direct start rejects phase " + phase);
        }
        foreach (bool extraction in new[] { false, true })
        {
            World world = New(ZombieModeCombatPhase.Preparation);
            world.State.BeaconChanneling = !extraction;
            world.State.ExtractionChanneling = extraction;
            world.Runtime.TickZombieModeWaveController(50f);
            Check(world.State.PreparationTimer == 2f && world.State.CurrentWave == 23, "active channel holds preparation countdown");
        }
        foreach (string fault in new[] { "spawn-elite-squad", "banner" })
        {
            World world = New(ZombieModeCombatPhase.Preparation, wave: 24);
            world.Host.Faults.Add(fault);
            world.Runtime.StartZombieModeWave(world.State.RunId);
            Check(world.State.CurrentWave == 25 && world.State.CurrentWaveBossesRemaining == 1, "optional start failure preserves initialized boss goal");
            Check(world.Host.Count("spawn-boss-wave") == 1, "optional start failure does not skip boss spawning");
        }
    }

    private static void DeathFailuresAndReentry()
    {
        foreach (string fault in new[] { "safe-zone-attack", "death-stars", "option-death", "enemy-drop", "elite-effect", "special-effect", "prune-records" })
        foreach (bool inside in new[] { false, true })
        {
            World world = New(inside: inside);
            var enemy = new CharacterMainControl("zombie");
            ZombieModeEnemyKind kind = fault == "elite-effect" ? ZombieModeEnemyKind.Elite :
                fault == "special-effect" ? ZombieModeEnemyKind.Special : ZombieModeEnemyKind.Normal;
            ZombieModeEnemyRuntimeMarker marker = world.Runtime.Track(enemy, kind);
            world.Host.Faults.Add(fault);
            enemy.Health.DeliverDeath(CharacterMainControl.Main);
            Check(!enemy.gameObject.activeSelf, "death exception must not skip official post-OnDead deactivation: " + fault);
            Check(marker.DeathSettled && world.State.CurrentWaveKills == 10 && world.State.LivingZombieCount == 0 && world.State.LivingNormalZombieCount == 0,
                "death core count survives optional failure: " + fault);
            Check(world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection && world.Host.Count("reward-selection") == 1,
                "death failure does not block settlement: " + fault);
            Check(Debug.Warnings.Count > 0, "isolated failure leaves diagnostic: " + fault);
            enemy.Health.DeliverDeath(CharacterMainControl.Main);
            Check(world.State.CurrentWaveKills == 10 && world.Host.Count("death-stars") == 1 && world.Host.Count("reward-selection") == 1,
                "duplicate death cannot count or reward twice");
        }
        foreach (string fault in new[] { "option-death", "death-stars", "boss-effect", "boss-drop", "prune-records" })
        {
            World world = New(wave: 25);
            world.State.CurrentWaveKillTarget = 0;
            world.State.CurrentWaveBossesRemaining = 1;
            var enemy = new CharacterMainControl("boss");
            world.Runtime.Track(enemy, boss: true);
            world.Host.Faults.Add(fault);
            enemy.Health.DeliverDeath(CharacterMainControl.Main);
            Check(!enemy.gameObject.activeSelf && world.State.CurrentWaveBossesRemaining == 0, "boss death count reaches official disable despite " + fault);
            Check(world.Host.Count("reward-selection") == 1 && world.State.PollutionFromNatural == 1 && world.State.CurrentWaveKills == 9, "boss settlement exactly once despite " + fault);
        }

        World reentrant = New();
        var sameEnemy = new CharacterMainControl("reentrant-zombie");
        ZombieModeEnemyRuntimeMarker sameMarker = reentrant.Runtime.Track(sameEnemy);
        bool reentered = false;
        reentrant.Host.OnStage = delegate(string stage) {
            if (stage != "option-death" || reentered) return;
            reentered = true;
            Check(sameMarker.DeathSettled && reentrant.State.CurrentWaveKills == 10 && reentrant.Host.Count("death-stars") == 1,
                "death count and own stars are committed before optional death callback");
            sameEnemy.Health.DeliverDeath(CharacterMainControl.Main);
        };
        sameEnemy.Health.DeliverDeath(CharacterMainControl.Main);
        Check(reentered && reentrant.State.CurrentWaveKills == 10 && reentrant.Host.Count("reward-selection") == 1 && reentrant.Host.Count("option-death") == 1,
            "reentrant optional callback cannot double settle same health");
    }

    private static void CompletionFailuresAndRetries()
    {
        foreach (string fault in new[] { "cleanup-enemies", "recycle-npcs", "recycle-real-npcs", "clear-healing", "clear-banner" })
        {
            World world = New();
            world.State.CurrentWaveKills = 10;
            world.Host.Faults.Add(fault);
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection && world.Host.Count("reward-selection") == 1, "optional completion failure cannot strand Settling: " + fault);
            Check(world.Host.Count("start-coroutine") == 1 && world.Host.Count("clear-healing") == 1, "completion makes one settlement attempt despite " + fault);
        }
        foreach (bool returnNull in new[] { false, true })
        foreach (bool boss in new[] { false, true })
        {
            World world = New(wave: boss ? 25 : 23);
            world.State.CurrentWaveKills = boss ? 0 : 10;
            world.State.CurrentWaveKillTarget = boss ? 0 : 10;
            world.Host.ReturnNullCoroutine = returnNull;
            if (!returnNull) world.Host.Faults.Add("start-coroutine");
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.State.CombatPhase == ZombieModeCombatPhase.Settling, "launch failure retains retryable phase");
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.Host.Count("start-coroutine") == 1, "settlement retry is throttled against repeated failed launch");
            world.Host.ReturnNullCoroutine = false;
            world.Host.Faults.Clear();
            Time.unscaledTime += 1f;
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.Host.Count("start-coroutine") == 2 && world.Host.Count("reward-selection") == 1, "settlement retries after launch failure");
            Check(world.Host.Count("clear-healing") == 1 && world.Host.Count("cleanup-enemies") == 1, "retry does not duplicate completion side effects");
            Check(world.State.PollutionFromNatural == (boss ? 1 : 0), "launch retries do not duplicate boss pollution");
        }

        World delayed = New();
        delayed.State.CurrentWaveKills = 10;
        delayed.Host.PendingStars = true;
        delayed.Runtime.TickZombieModeWaveController(1f);
        delayed.Runtime.TickZombieModeWaveController(1f);
        Check(delayed.Host.Count("start-coroutine") == 1 && delayed.State.CombatPhase == ZombieModeCombatPhase.Settling, "active settlement retains single iterator owner");
        delayed.Host.Faults.Add("collect-stars");
        delayed.Host.Frame(4f);
        Check(delayed.Host.CoroutineErrors.Count == 1 && delayed.State.CombatPhase == ZombieModeCombatPhase.Settling, "host observes iterator fault while phase remains recoverable");
        delayed.Host.Faults.Clear();
        delayed.Host.PendingStars = false;
        delayed.Runtime.TickZombieModeWaveController(1f);
        Check(delayed.Host.Count("reward-selection") == 1 && delayed.Host.Count("start-coroutine") == 2, "iterator finally releases owner for tick retry");
        Check(delayed.Host.Count("clear-healing") == 1, "iterator retry does not repeat healing");

        World settlingPause = New();
        settlingPause.State.CurrentWaveKills = 10;
        settlingPause.Host.PendingStars = true;
        settlingPause.Host.Paused = true;
        settlingPause.Runtime.TickZombieModeWaveController(1f);
        settlingPause.Host.Frame(20f);
        Check(settlingPause.State.CombatPhase == ZombieModeCombatPhase.Settling && settlingPause.Host.Count("collect-stars") == 0,
            "paused settlement does not consume star collection deadline");
        settlingPause.Host.Paused = false;
        settlingPause.Host.Frame(ZombieModeTuning.SettlementMaxWaitSeconds + 0.1f);
        Check(settlingPause.State.CombatPhase == ZombieModeCombatPhase.RewardSelection && settlingPause.Host.Count("reward-selection") == 1,
            "active settlement timeout force collects and reaches reward once");

        World rewardFault = New();
        rewardFault.State.CurrentWaveKills = 10;
        rewardFault.Host.Faults.Add("reward-selection");
        rewardFault.Runtime.TickZombieModeWaveController(1f);
        Check(rewardFault.State.CombatPhase == ZombieModeCombatPhase.Settling, "synchronous iterator reward failure is caught at launch");
        rewardFault.Host.Faults.Clear();
        Time.unscaledTime += 1f;
        rewardFault.Runtime.TickZombieModeWaveController(1f);
        Check(rewardFault.State.CombatPhase == ZombieModeCombatPhase.RewardSelection && rewardFault.Host.Count("clear-healing") == 1, "reward UI startup may retry without reapplying completion grants");
    }

    private static void BeaconGatesAndOwnership()
    {
        foreach (bool inside in new[] { false, true })
        {
            World combat = New(inside: inside);
            combat.State.ActiveSafeZoneActive = false;
            combat.State.PortableSafeZoneActive = true;
            Check(!combat.Runtime.CanUseZombieModeBeacon() && !combat.Runtime.TryUseZombieModeBeacon(), "combat portable safe-zone does not unlock beacon");
            Check(combat.Host.Count("start-coroutine") == 0 && !combat.State.BeaconChanneling, "rejected beacon starts no channel");
        }
        foreach (ZombieModeCombatPhase phase in PreparationPhases)
        foreach (bool inside in new[] { false, true })
        {
            World world = New(phase, inside: inside);
            Check(world.Runtime.CanUseZombieModeBeacon() && world.Runtime.TryUseZombieModeBeacon(), "preparation beacon works inside and outside safe-zone: " + phase);
            Coroutine channel = world.Host.Coroutines[0];
            Check(!world.Runtime.TryUseZombieModeBeacon(), "duplicate use cannot start a second channel");
            world.Runtime.TickZombieModeWaveController(50f);
            Check(world.State.PreparationTimer == 2f && world.State.CurrentWave == 23, "last-frame channel prevents timer auto-start");
            world.Host.Step(channel);
            Check(world.State.CurrentWave == 24 && world.State.CombatPhase == ZombieModeCombatPhase.Combat && !world.State.BeaconChanneling,
                "one completed beacon starts exactly one wave");
            world.Host.Step(channel);
            Check(world.State.CurrentWave == 24 && world.Host.Count("cleanup-preparation") == 1, "completed coroutine cannot restart wave");
        }

        foreach (string stale in new[] { "phase", "extraction", "flag", "wave", "run", "scene", "cleanup" })
        {
            World world = New(ZombieModeCombatPhase.Preparation);
            Check(world.Runtime.TryUseZombieModeBeacon(), "stale case starts valid beacon");
            int expectedWave = 23;
            switch (stale)
            {
                case "phase": world.State.CombatPhase = ZombieModeCombatPhase.Combat; break;
                case "extraction": world.State.ExtractionChanneling = true; break;
                case "flag": world.State.BeaconChanneling = false; break;
                case "wave": expectedWave = ++world.State.CurrentWave; break;
                case "run": world.State.RunId++; break;
                case "scene": SceneManager.ActiveBuildIndex++; break;
                case "cleanup": world.State.IsCleaningUp = true; break;
            }
            world.Host.Step(world.Host.Coroutines[0]);
            Check(world.State.CurrentWave == expectedWave && world.Host.Count("cleanup-preparation") == 0, "last yield revalidates beacon " + stale);
            if (stale == "phase" || stale == "extraction") Check(!world.State.BeaconChanneling, "cancelled current operation releases owned flag");
        }

        World generations = New(ZombieModeCombatPhase.Preparation);
        Check(generations.Runtime.TryUseZombieModeBeacon(), "old operation starts");
        Coroutine old = generations.Host.Coroutines[0];
        // Simulate external cancellation followed by a fresh same-run/same-wave use.
        // This needs an operation owner, since run/wave alone are identical.
        generations.State.BeaconChanneling = false;
        generations.State.BeaconChannelDuration = 10f;
        Time.unscaledTime += 2f;
        Check(generations.Runtime.TryUseZombieModeBeacon(), "new operation starts in same run and wave");
        float newStart = generations.State.BeaconChannelStartTime;
        generations.Host.Step(old);
        Check(generations.State.BeaconChanneling && generations.State.BeaconChannelStartTime == newStart && generations.State.CurrentWave == 23,
            "old generation cannot clear or complete newer same-wave beacon");
        Coroutine current = generations.Host.Coroutines[1];
        ((IDisposable)current.Iterator).Dispose();
        current.Destroyed = true;
        Check(!generations.State.BeaconChanneling && generations.State.BeaconChannelStartTime == 0f, "disposing current operation releases channel flag");

        World timed = New(ZombieModeCombatPhase.Preparation);
        timed.State.BeaconChannelDuration = 3f;
        Check(timed.Runtime.TryUseZombieModeBeacon(), "three second beacon starts");
        timed.Host.Frame(1f);
        Check(timed.State.CurrentWave == 23, "two active seconds cannot complete three second beacon");
        timed.Host.Frame(1f);
        Check(timed.State.CurrentWave == 23, "completion waits for final yield boundary");
        timed.Host.Frame(0f);
        Check(timed.State.CurrentWave == 24, "three active seconds complete beacon after final yield");

        World paused = New(ZombieModeCombatPhase.Preparation);
        paused.State.BeaconChannelDuration = 3f;
        paused.Host.Paused = true;
        Check(paused.Runtime.TryUseZombieModeBeacon(), "paused beacon is created");
        paused.Host.Frame(20f);
        Check(paused.State.CurrentWave == 23 && paused.State.BeaconChannelStartTime == 121f, "paused beacon waits and advances display origin");
        paused.Host.Paused = false;
        paused.Host.Frame(1f);
        paused.Host.Frame(1f);
        Check(paused.State.CurrentWave == 23, "paused time gives no credit to three second channel");
        paused.Host.Frame(1f);
        paused.Host.Frame(0f);
        Check(paused.State.CurrentWave == 24, "unpaused beacon completes after active time");

        World rejectedLaunch = New(ZombieModeCombatPhase.Preparation);
        rejectedLaunch.Host.ReturnNullCoroutine = true;
        Check(!rejectedLaunch.Runtime.TryUseZombieModeBeacon() && !rejectedLaunch.State.BeaconChanneling && rejectedLaunch.State.BeaconChannelStartTime == 0f,
            "null coroutine launch rolls channel state back and reports use failure");
    }

    private static void DestroyAndCleanupBoundary()
    {
        World world = New();
        var enemy = new CharacterMainControl("destroyed-on-map-exit");
        ZombieModeEnemyRuntimeMarker marker = world.Runtime.Track(enemy);
        UnityEngine.Object.Destroy(enemy.gameObject);
        Check(enemy == null && enemy.Health == null && marker == null, "destroying root fake-nulls all components");
        enemy.Health.DeliverDeath(CharacterMainControl.Main);
        Check(world.State.CurrentWaveKills == 9 && !marker.DeathSettled, "destroyed enemy death cannot settle after map exit");
        foreach (Action cleanup in world.Host.Cleanup) cleanup();
        world.State.LifecyclePhase = ZombieModeLifecyclePhase.None;
        var afterCleanup = new CharacterMainControl("unsubscribed");
        world.Runtime.Track(afterCleanup);
        afterCleanup.Health.DeliverDeath(CharacterMainControl.Main);
        world.Runtime.TickZombieModeWaveController(50f);
        Check(world.State.CurrentWaveKills == 9 && world.Host.Count("reward-selection") == 0, "cleanup unsubscribes global death owner and inactive tick does no work");
    }

    // 玩家反馈 2026-11-06：第 10 波两只 Boss，死亡广播被前面的订阅者异常截断 / Boss 被外部销毁，本波永远不结束。
    private static void SilentBossDeathSweep()
    {
        World world = New(wave: 10);
        world.State.CurrentWaveKillTarget = 0;
        world.State.CurrentWaveKills = 0;
        world.State.CurrentWaveBossesRemaining = 2;
        var hunter = new CharacterMainControl("hunter");
        var splitter = new CharacterMainControl("splitter");
        var hunterSkill = new ZombieModeHunterState();
        ZombieModeBossInstance first = world.Runtime.TrackBoss(hunter, hunterSkill);
        ZombieModeBossInstance second = world.Runtime.TrackBoss(splitter);
        int living = world.State.LivingZombieCount;

        // 截断者先订阅、本模式后订阅（与实机订阅顺序相同）：重新登记一次让本模式排到后面。
        Health.Reset();
        Health.OnDead += (h, i) => { throw new NullReferenceException("killnotice reads fromCharacter"); };
        world.Runtime.RegisterZombieModeEventListeners(world.State.RunId);
        bool escaped = false;
        try { hunter.Health.DeliverDeath(null); } catch (NullReferenceException) { escaped = true; }
        Check(escaped && hunter.Health.IsDead, "bug baseline: death broadcast truncated before zombie handler");
        Check(world.State.CurrentWaveBossesRemaining == 2 && !first.Marker.DeathSettled, "bug baseline: boss counter not decremented");
        world.Runtime.TickZombieModeWaveController(0.1f);
        Check(world.State.CombatPhase == ZombieModeCombatPhase.Combat, "bug baseline: wave tick alone cannot finish the wave");

        world.Runtime.SweepForTest();
        Check(first.Marker.DeathSettled && !first.Lifecycle.Alive, "sweep settles the dead boss through the death route");
        Check(!hunter.gameObject.activeSelf, "a truncated death broadcast must not leave the boss active");
        Check(world.State.CurrentWaveBossesRemaining == 1, "sweep decrements boss counter once");
        Check(world.Host.Count("boss-drop") == 1 && world.Host.Count("death-stars") == 1, "settled boss keeps its drop and stars");
        Check(world.State.CombatPhase == ZombieModeCombatPhase.Combat, "second boss still alive keeps combat");

        // 节流：0.25 秒内再次扫描不做事；随后晚到的官方死亡回调被 DeathSettled 去重。
        UnityEngine.Object.Destroy(splitter.gameObject);
        world.Runtime.SweepForTest();
        Check(world.State.CurrentWaveBossesRemaining == 1 && second.Lifecycle.Alive, "sweep throttled inside its interval");
        Health.Reset();
        world.Runtime.RegisterZombieModeEventListeners(world.State.RunId);
        hunter.Health.IsDead = false;
        hunter.Health.DeliverDeath(null);
        Check(world.State.CurrentWaveBossesRemaining == 1 && world.Host.Count("boss-drop") == 1, "late death broadcast deduplicated");

        // 第二只没走死亡就被销毁：按本波扣除、注销记录、不发奖励箱，并推进本波结算。
        Time.unscaledTime += 0.3f;
        int splitterId = splitter.GetInstanceID();
        world.Runtime.SweepForTest();
        Check(!second.Lifecycle.Alive && second.Marker.DeathSettled, "destroyed boss settled once");
        Check(!world.Runtime.zombieModeEnemyInstanceIds.Contains(splitterId)
              && !world.Runtime.zombieModeEnemyMarkersByInstanceId.ContainsKey(splitterId), "destroyed boss unregistered by instance id");
        Check(world.State.LivingZombieCount == living - 2, "living count reduced for both bosses");
        Check(world.Host.Count("boss-drop") == 1, "vanished boss gets no loot box");
        Check(world.State.CurrentWaveBossesRemaining == 0, "boss counter reaches zero");
        Check(world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection && world.Host.Count("reward-selection") == 1,
              "wave settles into boss reward selection");
        Check(world.State.PollutionFromNatural == 1, "boss node credited once");
        Check(hunterSkill.ModifierRemovals == 0, "dead-boss path leaves frenzy cleanup to the boss-defeated route");

        // 战斗外 / 无 Boss：早返。
        World idle = New(phase: ZombieModeCombatPhase.Preparation, wave: 10);
        var parked = new CharacterMainControl("parked");
        ZombieModeBossInstance parkedBoss = idle.Runtime.TrackBoss(parked);
        parked.Health.IsDead = true;
        idle.Runtime.SweepForTest();
        Check(parkedBoss.Lifecycle.Alive && idle.Host.Count("boss-drop") == 0, "sweep is a no-op outside combat");
        World vanishedHunter = New(wave: 15);
        vanishedHunter.State.CurrentWaveKillTarget = 0;
        vanishedHunter.State.CurrentWaveBossesRemaining = 2;
        var lost = new CharacterMainControl("lost");
        var lostSkill = new ZombieModeHunterState();
        vanishedHunter.Runtime.TrackBoss(lost, lostSkill);
        vanishedHunter.Runtime.TrackBoss(new CharacterMainControl("alive"));
        UnityEngine.Object.Destroy(lost.gameObject);
        vanishedHunter.Runtime.SweepForTest();
        Check(lostSkill.ModifierRemovals == 1 && vanishedHunter.State.CurrentWaveBossesRemaining == 1
              && vanishedHunter.State.CombatPhase == ZombieModeCombatPhase.Combat, "vanished hunter: frenzy cleared, other boss keeps combat");
    }

    // 玩家反馈 2026-12-11「尸潮依旧有无敌 bug、只能退出」：Boss 血量钉在 -1 或成了 NaN 却没判死，本波永远不结束。
    private static void BrokenHealthBossSweep()
    {
        foreach (bool officialDeathWorks in new[] { true, false })
        {
            string tag = officialDeathWorks ? "health -1, official death succeeds: " : "health NaN, official death keeps failing: ";
            World world = New(wave: 10);
            world.State.CurrentWaveKillTarget = 0;
            world.State.CurrentWaveKills = 0;
            world.State.CurrentWaveBossesRemaining = 1;
            var titan = new CharacterMainControl("titan");
            ZombieModeBossInstance boss = world.Runtime.TrackBoss(titan);
            Health.Reset();
            world.Runtime.RegisterZombieModeEventListeners(world.State.RunId);
            titan.Health.CurrentHealth = officialDeathWorks ? -1f : float.NaN;
            ZombieModeRuntimeModule.ForceDeathKills = officialDeathWorks;
            ZombieModeRuntimeModule.ForceDeathCalls = 0;

            world.Runtime.SweepForTest();
            Check(boss.Lifecycle.Alive && ZombieModeRuntimeModule.ForceDeathCalls == 0, tag + "first sighting only starts the grace clock");
            Time.unscaledTime += 0.3f;
            world.Runtime.SweepForTest();
            Check(boss.Lifecycle.Alive && ZombieModeRuntimeModule.ForceDeathCalls == 0, tag + "still inside the 1 s grace");
            Time.unscaledTime += 0.8f;
            world.Runtime.SweepForTest();
            Check(ZombieModeRuntimeModule.ForceDeathCalls == 1, tag + "official death attempted once after the grace");
            Check(!boss.Lifecycle.Alive && boss.Marker.DeathSettled, tag + "boss settled through the death route");
            Check(world.Host.Count("boss-drop") == 1, tag + "settled boss keeps its drop");
            Check(world.State.CurrentWaveBossesRemaining == 0 && world.State.CombatPhase == ZombieModeCombatPhase.RewardSelection,
                  tag + "wave advances to boss reward selection");
            Check(!titan.gameObject.activeSelf, tag + "the stuck body leaves the field");
        }

        // 血量回到正数（例如只是同一拍里的瞬时值）：计时作废，不补刀。
        World recovering = New(wave: 10);
        recovering.State.CurrentWaveKillTarget = 0;
        recovering.State.CurrentWaveBossesRemaining = 1;
        var splitter = new CharacterMainControl("splitter");
        ZombieModeBossInstance alive = recovering.Runtime.TrackBoss(splitter);
        ZombieModeRuntimeModule.ForceDeathCalls = 0;
        splitter.Health.CurrentHealth = 0f;
        recovering.Runtime.SweepForTest();
        splitter.Health.CurrentHealth = 40f;
        Time.unscaledTime += 0.3f;
        recovering.Runtime.SweepForTest();
        splitter.Health.CurrentHealth = 0f;
        Time.unscaledTime += 0.3f;
        recovering.Runtime.SweepForTest();
        Time.unscaledTime += 0.8f;
        recovering.Runtime.SweepForTest();
        Check(alive.Lifecycle.Alive && ZombieModeRuntimeModule.ForceDeathCalls == 0, "health back above zero resets the grace clock");
        ZombieModeRuntimeModule.ForceDeathKills = false;
    }

    private static void ObjectiveTimeoutIsNeverLethal()
    {
        // 2026-12-08: the timeout penalty takes 12% of max health (at least 5) but always leaves 1 HP,
        // and it never goes through Hurt, so elemental weakness or crit patches cannot amplify it into a kill.
        foreach (float start in new[] { 100f, 30f, 5f, 3f, 2.5f })
        {
            World world = New();
            Health health = CharacterMainControl.Main.Health;
            health.CurrentHealth = start;
            int pollution = world.State.PollutionFromNatural;
            world.Runtime.ApplyObjectiveTimeoutForTest();
            float expected = Math.Max(1f, start - Math.Min(start - 1f, Math.Max(5f, 12f)));
            Check(health.CurrentHealth >= 1f && !health.IsDead, "objective timeout killed the player from " + start + " HP");
            Check(Math.Abs(health.CurrentHealth - expected) < 0.001f, "objective timeout took the wrong amount from " + start + " HP");
            Check(world.State.ObjectiveTimedOut && world.State.PollutionFromNatural == pollution + 1, "objective timeout must flag the wave and add one pollution");
        }

        World low = New();
        Health lowHealth = CharacterMainControl.Main.Health;
        lowHealth.CurrentHealth = 2f;
        low.Runtime.ApplyObjectiveTimeoutForTest();
        Check(lowHealth.CurrentHealth == 2f && lowHealth.SetHealthCalls == 0, "objective timeout must leave a player at 2 HP alone");

        World dead = New();
        Health deadHealth = CharacterMainControl.Main.Health;
        deadHealth.IsDead = true;
        deadHealth.CurrentHealth = 50f;
        dead.Runtime.ApplyObjectiveTimeoutForTest();
        Check(deadHealth.SetHealthCalls == 0, "objective timeout must not touch a dead player's health");
    }

    private static void Main()
    {
        ObjectiveTimeoutIsNeverLethal();
        SilentBossDeathSweep();
        BrokenHealthBossSweep();
        FullProgressTick();
        HordeHoldsFinishedObjective();
        TacticalAmbientPressure();
        PreparationAndPhaseGates();
        DeathFailuresAndReentry();
        CompletionFailuresAndRetries();
        BeaconGatesAndOwnership();
        DestroyAndCleanupBoundary();
        CoopOwnershipBoundaries();
        CoopObjectives();
        Console.WriteLine("ZombieModeWaveRuntime PASS: " + scenarios + " scenarios, " + assertions + " assertions (production-linked wave/death/beacon)");
    }

    private static void CoopObjectives()
    {
        // 房主倒下、队友站圈也要推进；圈外、阵亡或没入场的人不算。
        foreach (string guest in new[] { "holding", "outside", "dead", "observer" })
        {
            World world = New(wave: 3);
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
            BossRushCoop.RunId = "fixture-room";
            world.Runtime.BindCoopRun();
            world.State.CurrentWaveKillTarget = 0;
            world.State.CurrentWaveObjective = ZombieModeWaveObjectiveType.DefendPurificationTower;
            world.State.ObjectiveActive = true;
            world.State.ObjectiveDurationSeconds = world.State.ObjectiveTargetCount = 5;
            world.State.ObjectiveTimeoutSeconds = 60f;
            CharacterMainControl.Main.Health.IsDead = true;
            var teammate = new CharacterMainControl("teammate");
            teammate.transform.position = new Vector3(guest == "outside" ? 7f : 5f, 20f, 0f);
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = CharacterMainControl.Main, IsAlive = false });
            BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = teammate, IsAlive = guest != "dead", Participant = guest != "observer" });
            world.Runtime.TickZombieModeWaveController(1f);
            world.Runtime.TickZombieModeWaveController(1f);
            Check(world.State.ObjectiveProgressCount == (guest == "holding" ? 2 : 0), "co-op tower hold progress: " + guest);
        }

        World client = New(wave: 3);
        BossRushCoop.IsConnected = true;
        var state = new CoopZombieWorld
        {
            Run = 7, Wave = 3, ObjectiveOn = true, Objective = (int)ZombieModeWaveObjectiveType.GrabAirdrop,
            NextObjective = (int)ZombieModeWaveObjectiveType.HuntEliteSquad, ObjectiveTarget = 1, ObjectiveSeconds = 80f,
            ObjectiveCenter = new Vector3(4f, 0f, 2f)
        };
        client.Runtime.MirrorObjectiveForTest(state);
        state.ObjectiveSeconds = 79f;
        client.Runtime.MirrorObjectiveForTest(state);
        Check(client.Runtime.ObjectiveMarkers == 1 && client.Host.Count("objective-announce") == 1, "repeated snapshots draw and announce an objective once");
        Check(client.State.ObjectiveActive && client.State.CurrentWaveObjective == ZombieModeWaveObjectiveType.GrabAirdrop
              && client.State.ObjectiveTimeoutSeconds - client.State.ObjectiveElapsedSeconds == 79f && client.State.ObjectiveCenter.x == 4f,
              "guest HUD and compass read the host objective");
        state.ObjectiveOn = false;
        client.Runtime.MirrorObjectiveForTest(state);
        Check(!client.State.ObjectiveActive && client.State.CurrentWaveObjective == ZombieModeWaveObjectiveType.KillCount
              && client.State.NextWaveObjective == ZombieModeWaveObjectiveType.HuntEliteSquad, "a finished objective is retired while the next preview stays");
    }

    private static void CoopOwnershipBoundaries()
    {
        World guest = New(ZombieModeCombatPhase.Preparation);
        BossRushCoop.IsConnected = true;
        BossRushCoop.RunId = "fixture-room";
        guest.Runtime.BindCoopRun();
        Check(guest.Runtime.TryUseZombieModeBeacon() && guest.Host.Count("coop-command:beacon") == 1
              && !guest.State.BeaconChanneling && guest.Host.Coroutines.Count == 0,
              "guest beacon use requests the host without starting a local channel");
        BossRushCoop.LocalAssetId = "other-asset";
        Check(!guest.Runtime.TryUseZombieModeBeacon() && guest.Host.Count("coop-command:beacon") == 1,
            "changing assets prevents a guest from sending the old run's beacon command");
        BossRushCoop.LocalAssetId = "fixture-asset";
        var replica = new CharacterMainControl("replica");
        ZombieModeEnemyRuntimeMarker marker = guest.Runtime.Track(replica);
        replica.Health.DeliverDeath(CharacterMainControl.Main);
        Check(!marker.DeathSettled && guest.Host.Count("death-stars") == 0 && guest.State.CurrentWaveKills == 9,
            "guest replica death cannot settle a wave or issue world rewards");

        World host = New(ZombieModeCombatPhase.Preparation);
        BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
        BossRushCoop.RunId = "fixture-room";
        host.Runtime.BindCoopRun();
        Check(host.Runtime.TryUseZombieModeBeacon(), "host starts its local beacon channel");
        BossRushCoop.RunId = "replacement-room";
        host.Host.Step(host.Host.Coroutines[0]);
        BossRushCoop.RunId = "fixture-room";
        Check(!host.Runtime.IsZombieModeRunValid(host.State.RunId) && host.State.CurrentWave == 23 && host.Host.Count("cleanup-preparation") == 0,
            "room change revokes the old beacon lease even after the same room identity reappears");

        host = New();
        BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
        BossRushCoop.RunId = "fixture-room";
        host.Runtime.BindCoopRun();
        var remote = new CharacterMainControl("guest");
        BossRushCoop.RemotePlayer = remote;
        remote.Health.DeliverDeath(null);
        Check(host.Host.Count("fail-run") == 0, "a remote player's death leaves the host run active while another player lives");
        BossRushCoop.AnyPlayerAlive = false;
        CharacterMainControl.Main.Health.DeliverDeath(null);
        Check(host.Host.Count("fail-run") == 1, "host fails the run when the last player dies");
    }
}
