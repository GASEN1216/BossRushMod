using System;
using System.Collections.Generic;
using BossRush;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class NurseRegression
{
    private static void Main()
    {
        CheckHealing();
        CheckBell();
        Console.WriteLine("Nurse: blood debt quotes, refunds, bell arrival, fallback landing, slope, dialogue and map gate PASS");
    }

    private static void CheckHealing()
    {
        CharacterMainControl.Main = new CharacterMainControl();
        Health health = CharacterMainControl.Main.Health;
        NurseHealingService.Balance = 1000;
        ArenaTrialsCurses.Blocked = true;
        NurseHealingService.HealingStatus status;

        int price = NurseHealingService.CalculateHealCost(out status);
        Require(price == 0 && status == NurseHealingService.HealingStatus.BloodDebt, "blood debt wound has no paid quote");
        Require(NurseHealingService.PerformHealing(999) == NurseHealingService.HealingExecutionResult.Failure, "stale caller cannot force a heal");
        Require(health.CurrentHealth == 60f && health.Sets == 0 && NurseHealingService.Balance == 1000, "blocked wound caused side effects");

        NurseHealingService.HasDebuff = true;
        price = NurseHealingService.CalculateHealCost(out status);
        Require(price == 50 && status == NurseHealingService.HealingStatus.DebuffOnly, "blood debt must bill only the debuff");
        Require(NurseHealingService.PerformHealing(price) == NurseHealingService.HealingExecutionResult.Success, "debuff treatment must work under debt");
        Require(health.CurrentHealth == 60f && health.Sets == 0 && !NurseHealingService.HasDebuff
            && NurseHealingService.Balance == 950, "debuff-only transaction changed health or took the wrong price");

        ArenaTrialsCurses.Blocked = false;
        NurseHealingService.AfterPayment = () => ArenaTrialsCurses.Blocked = true;
        Require(NurseHealingService.PerformHealing(400) == NurseHealingService.HealingExecutionResult.Failure, "new debt during payment did not cancel");
        Require(NurseHealingService.Balance == 950 && health.Sets == 0, "blocked transaction should refund before raising health");
        NurseHealingService.AfterPayment = null;

        ArenaTrialsCurses.Blocked = false;
        Require(NurseHealingService.PerformHealing(400) == NurseHealingService.HealingExecutionResult.Success, "ordinary treatment failed");
        Require(health.CurrentHealth == 100f && health.Sets == 1 && NurseHealingService.Balance == 550, "ordinary treatment changed its price or result");
    }

    private static void CheckBell()
    {
        CharacterMainControl player = CharacterMainControl.Main;
        player.transform.position = new Vector3(10f, 0f, 0f);
        Time.time = Time.unscaledTime = 20f;
        var bell = new NurseBellUsage();
        var item = new Item();
        NurseNpcRuntimeModule.Current = new NurseNpcRuntimeModule();
        NurseNPCController controller = NurseNpcRuntimeModule.Current.GetNurseController();
        BellMovement movement = controller.Movement;
        NurseBellUsage.ResetStaticCaches();

        // 1. 召唤途中再摇不重复寻路；寻路失败直接落在玩家身边，算赶到并开始冷却。
        bell.Use(item, player);
        movement.Tick();
        bell.Use(item, player);
        Require(movement.Seeker.Requests == 1 && IntegrationUIFeedback.Confirmations == 0, "a second ring must not submit or confirm a pending run");
        movement.Seeker.Resolve(PathCompleteState.Error, player.transform.position);
        Require(controller.Warps == 1 && controller.Arrivals == 1 && IntegrationUIFeedback.Confirmations == 1
            && Distance(movement.transform.position, player.transform.position) <= 4f, "a failed path must land her beside the player");
        bell.Use(item, player);
        movement.Tick();
        Require(movement.Seeker.Requests == 1, "the fallback arrival must start the cooldown");

        // 2. 部分路径同样兜底。
        NurseBellUsage.ResetStaticCaches();
        bell.Use(item, player);
        movement.Tick();
        movement.Seeker.Resolve(PathCompleteState.Partial, player.transform.position);
        Require(movement.Seeker.Requests == 2 && controller.Warps == 2 && controller.Arrivals == 2, "a partial path must fall back to arriving beside the player");

        // 3. 玩家离开原落点时按新位置重新寻路，跑到身边才算赶到；冷却从赶到算起。
        NurseBellUsage.ResetStaticCaches();
        movement.transform.position = new Vector3(0f, 0f, 0f);
        bell.Use(item, player);
        movement.Tick();
        Vector3 originalTarget = player.transform.position;
        movement.Seeker.Resolve(PathCompleteState.Complete, originalTarget);
        player.transform.position = new Vector3(16f, 0f, 0f);
        movement.transform.position = originalTarget;
        movement.Tick();
        movement.Tick();
        Require(controller.Arrivals == 2 && movement.Seeker.Requests == 4, "nurse arrived at an old player position");
        movement.Seeker.Resolve(PathCompleteState.Complete, player.transform.position);
        movement.transform.position = player.transform.position;
        Time.time = Time.unscaledTime = 30f;
        movement.Tick();
        Require(controller.Arrivals == 3 && controller.Warps == 2 && IntegrationUIFeedback.Confirmations == 3, "nearby arrival did not confirm");

        Time.time = Time.unscaledTime = 209f;
        bell.Use(item, player);
        movement.Tick();
        Require(movement.Seeker.Requests == 4, "cooldown was not measured from confirmed arrival");

        Time.time = Time.unscaledTime = 210f;
        bell.Use(item, player);
        movement.Tick();
        Require(movement.Seeker.Requests == 5, "cooldown did not open at 180 seconds");

        // 4. 场景已换：旧召唤的回调既不算赶到，也不兜底换位。
        movement.Seeker.Resolve(PathCompleteState.Complete, player.transform.position);
        SceneManager.Handle++;
        movement.Tick();
        Require(controller.Arrivals == 3 && controller.Warps == 2 && IntegrationUIFeedback.Confirmations == 3, "stale scene arrival started cooldown");

        // 5. 超时：落在玩家身边；超时后迟到的寻路回调不重复计数。
        movement.transform.position = new Vector3(0f, 0f, 0f);
        bell.Use(item, player);
        movement.Tick();
        Time.time = Time.unscaledTime = 231f;
        movement.Tick();
        Require(controller.Arrivals == 4 && controller.Warps == 3, "a timed-out run must land her beside the player");
        movement.Seeker.Resolve(PathCompleteState.Complete, player.transform.position);
        Require(controller.Arrivals == 4, "timed-out path callback accepted a stale request");
        int requests = movement.Seeker.Requests;
        bell.Use(item, player);
        movement.Tick();
        Require(movement.Seeker.Requests == requests, "the timeout fallback must start the cooldown");

        // 6. 坡地：路径终点离玩家水平 3.4 m、高 1.9 m 也算跑到，不再兜底换位。
        NurseBellUsage.ResetStaticCaches();
        Vector3 slopeEnd = player.transform.position + new Vector3(3.4f, 1.9f, 0f);
        movement.transform.position = slopeEnd;
        bell.Use(item, player);
        movement.Tick();
        movement.Seeker.Resolve(PathCompleteState.Complete, slopeEnd);
        movement.Tick();
        Require(controller.Arrivals == 5 && controller.Warps == 3, "a slope arrival was judged a failure");

        // 7. 半路被玩家叫住说话：算赶到，静默开始冷却，不换位、不弹到达。
        NurseBellUsage.ResetStaticCaches();
        movement.transform.position = player.transform.position + new Vector3(8f, 0f, 0f);
        int confirmations = IntegrationUIFeedback.Confirmations;
        bell.Use(item, player);
        movement.Tick();
        controller.IsInDialogue = true;
        movement.StopMoveForDialogue();
        Require(!movement.IsRunningToPlayer && controller.Arrivals == 5 && controller.Warps == 3
            && IntegrationUIFeedback.Confirmations == confirmations, "talking to her mid-run must end the run quietly");
        controller.IsInDialogue = false;
        requests = movement.Seeker.Requests;
        bell.Use(item, player);
        movement.Tick();
        Require(movement.Seeker.Requests == requests, "a run ended by conversation must still start the cooldown");

        // 8. 离得太远：先换到画面外约 12 m 处，再跑完最后一段。
        NurseBellUsage.ResetStaticCaches();
        movement.transform.position = player.transform.position + new Vector3(200f, 0f, 0f);
        requests = movement.Seeker.Requests;
        bell.Use(item, player);
        movement.Tick();
        float approach = Distance(movement.transform.position, player.transform.position);
        Require(controller.Warps == 4 && approach >= 9f && approach <= 15f && movement.Seeker.Requests == requests + 1
            && movement.IsRunningToPlayer, "a far nurse must be moved just off-screen before running in");

        // 9. 挑战图等不在七张出击图里的官方图不响应。
        movement.StopMove();
        NurseBellUsage.ResetStaticCaches();
        StormSurgeRules.Allow = false;
        int warps = controller.Warps;
        requests = movement.Seeker.Requests;
        bell.Use(item, player);
        movement.Tick();
        Require(controller.Warps == warps && movement.Seeker.Requests == requests && !movement.IsRunningToPlayer,
            "the bell must not work outside the seven official raid maps");
        StormSurgeRules.Allow = true;
    }

    private static float Distance(Vector3 a, Vector3 b)
    {
        Vector3 d = a - b;
        return (float)Math.Sqrt(d.x * d.x + d.z * d.z);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}

namespace BossRush
{
    public static partial class NurseHealingService
    {
        private const float HEALTH_EPSILON = 0.01f;
        private const int COST_MULTIPLIER = 10;
        private const int DEBUFF_ONLY_COST_MULTIPLIER = 50;
        private const string LOG_PREFIX = "";
        internal static int Balance;
        internal static Action AfterPayment;
        internal static bool HasDebuff;

        private static bool TryReadPlayerHealthSnapshot(out CharacterMainControl player, out float deficit)
        {
            player = CharacterMainControl.Main;
            deficit = player.Health.MaxHealth - player.Health.CurrentHealth;
            return true;
        }

        private static bool HasDebuffs() { return HasDebuff; }
        private static bool HasDebuffsInternal(CharacterMainControl player) { return HasDebuff; }
        private static int GetPlayerLevel() { return 1; }
        private static float GetCurrentDiscount() { return 0f; }
        private static bool CanAffordHealing(int cost, Component context) { return cost <= Balance; }

        private static bool DeductMoney(int cost, Component context)
        {
            Balance -= cost;
            AfterPayment?.Invoke();
            return true;
        }

        private static bool TryRefundMoney(int cost, string reason, Component context)
        {
            Balance += cost;
            return true;
        }

        private static int ClearAllDebuffs(CharacterMainControl player)
        {
            HasDebuff = false;
            return 1;
        }
    }

    internal sealed partial class BellMovement : Component
    {
        internal readonly Seeker Seeker = new Seeker();
        private Seeker seeker { get { return Seeker; } }
        internal NurseNPCController controller;
        private Path path;
        private int currentWaypoint;
        private int activePathRequestId;
        private bool waitingForPathResult;
        private bool moving;
        private bool reachedEndOfPath;
        private CharacterMainControl bellPlayer;
        private Action<bool> bellRunCompleted;
        private float bellRunDeadline;
        private Vector3 bellPathTarget;
        private const float BellRunTimeout = 20f;
        private const float BellTargetMovedDistance = 1f;
        private const float FOLLOW_STOP_DISTANCE = 2.8f;
        private bool isInitialized = true;
        private bool isActiveAndEnabled = true;
        private float nextWaypointDistance = 0.5f;
        private float turnSpeed = 360f;
        private float runSpeed = 4.5f;
        private float walkSpeed = 1.8f;
        private float verticalVelocity;
        private CharacterController characterController;
        internal bool IsRunningToPlayer { get { return bellRunCompleted != null; } }
        internal void Tick() { if (IsRunningToPlayer) UpdateBellRun(); }
        private void UpdateMoveAnimation(float speed) { }
        private bool IsHeldByInteraction() { return false; }
    }

    internal sealed class NurseNpcRuntimeModule
    {
        internal static NurseNpcRuntimeModule Current;
        private readonly NurseNPCController nurse = new NurseNPCController();
        internal GameObject NurseNPCInstance { get { return new GameObject { Controller = nurse }; } }
        internal NurseNPCController GetNurseController() { return nurse; }
        internal ModBehaviour OwnerForRuntime = new ModBehaviour();
        internal void SpawnNurseNPC(Vector3 position, bool stay, bool force) { }
    }

    internal sealed class NurseNPCController
    {
        internal readonly BellMovement Movement = new BellMovement();
        internal bool IsInStoryDialogue;
        internal bool IsInDialogue;
        internal int Arrivals;
        internal int Warps;
        internal bool IsBellSummonPending { get { return Movement.IsRunningToPlayer; } }
        internal Transform NpcTransform { get { return Movement.transform; } }
        internal void WarpForBell(Vector3 position)
        {
            Warps++;
            Movement.StopMove();
            Movement.transform.position = position;
        }
        internal NurseNPCController() { Movement.controller = this; }
        internal bool TryRunToPlayerFromBell(CharacterMainControl player, Action<bool> finished)
        {
            return Movement.TryRunToPlayer(player, finished);
        }
        internal bool TryAcceptBellArrival(CharacterMainControl player)
        {
            if (IsInDialogue || IsInStoryDialogue) return false;
            Arrivals++;
            return true;
        }
    }

    internal static class ArenaTrialsCurses
    {
        internal static bool Blocked;
        internal static bool HealBlocked(Health health) { return Blocked; }
    }

    internal static class NurseBellConfig { internal const float COOLDOWN_SECONDS = 180f; }
    internal static class StormSurgeRules
    {
        internal static bool Allow = true;
        internal static bool IsBuffScene(string mainScene) { return Allow && mainScene == "Level_GroundZero_Main"; }
    }
    internal static class L10n { internal static string T(string cn, string en) { return en; } }
    internal static class FieldAdventureSupport { internal static string ModRaidSceneIdOf(Scene scene) { return null; } }
    internal static class SpawnPositionHelper
    {
        internal static bool TryResolveReachableFrom(Vector3 point, Vector3 anchor, float snap, float lift, out Vector3 resolved)
        {
            resolved = point;
            return true;
        }
    }

    internal static class IntegrationUIFeedback
    {
        internal const int SoundConfirm = 1;
        internal static int Confirmations;
        internal static void PlaySound(int sound) { Confirmations++; }
    }

    internal class ModBehaviour
    {
        internal bool IsZombieModeActive, IsModeDActive, IsModeEActive, IsModeFActive, IsCampaignFinalBossActive, IsBossRushArenaActive, IsActive;
        internal ZombieRun CampaignZombieRunForRuntime;
        internal ModeHOwner ModeHRuntime;
        internal static bool IsModeGRunInProgressSafe() { return false; }
        internal static bool IsModeHRunInProgressSafe() { return false; }
        internal static void DevLog(string line) { }
    }

    internal enum ZombieModeLifecyclePhase { None }
    internal class ZombieRun { internal ZombieModeLifecyclePhase LifecyclePhase; }
    internal enum ModeHLifecycle { None }
    internal class ModeHRun { internal ModeHLifecycle Lifecycle; }
    internal class ModeHOwner { internal ModeHRun RunState; }
    internal static class WavesArenaRuntimeModule { internal static bool ArenaActive; }
}

namespace BossRush.Utils
{
    internal static class NPCExceptionHandler
    {
        internal static void TryExecute(Action action, string operation, bool log) { action(); }
        internal static void LogAndIgnore(Exception exception, string operation) { }
    }
}

internal sealed class CharacterMainControl : Component
{
    internal static CharacterMainControl Main;
    internal readonly Health Health = new Health();
}

internal sealed class Health
{
    internal bool IsDead;
    internal float CurrentHealth = 60f;
    internal float MaxHealth = 100f;
    internal int Sets;
    internal void SetHealth(float amount) { CurrentHealth = amount; Sets++; }
}

internal sealed class LevelManager
{
    internal static readonly LevelManager Instance = new LevelManager();
    internal static bool AfterInit = true;
    internal bool IsBaseLevel;
    internal bool IsRaidMap = true;
    internal readonly GameObject gameObject = new GameObject();
}

internal static class SceneLoader { internal static bool IsSceneLoading; }

namespace Pathfinding
{
    internal sealed class AstarPath { internal static readonly AstarPath active = new AstarPath(); }
    internal enum PathCompleteState { Error, Complete, Partial }
    public sealed class Path
    {
        internal PathCompleteState CompleteState;
        internal bool error { get { return CompleteState == PathCompleteState.Error; } }
        internal string errorLog = "no path";
        internal List<Vector3> vectorPath;
    }

    internal sealed class Seeker
    {
        private Action<Path> callback;
        internal int Requests;
        internal void StartPath(Vector3 from, Vector3 to, Action<Path> callback)
        {
            Requests++;
            this.callback = callback;
        }

        internal void Resolve(PathCompleteState state, Vector3 endpoint)
        {
            Action<Path> report = callback;
            callback = null;
            report(new Path { CompleteState = state, vectorPath = new List<Vector3> { endpoint } });
        }
    }
}

namespace UnityEngine
{
    public class Component { internal readonly Transform transform = new Transform(); }
    internal sealed class Camera : Component { internal static Camera main; }
    internal class Transform { internal Vector3 position; internal Vector3 forward = Vector3.forward; internal Quaternion rotation; }
    internal class CharacterController { internal void Move(Vector3 displacement) { } }
    internal class GameObject
    {
        internal Scene scene;
        internal NurseNPCController Controller;
        internal T GetComponent<T>() where T : class { return Controller as T; }
    }

    internal struct Vector3
    {
        internal float x, y, z;
        internal Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        internal static Vector3 zero = new Vector3();
        internal static Vector3 forward = new Vector3(0f, 0f, 1f);
        internal float sqrMagnitude { get { return x * x + y * y + z * z; } }
        internal void Normalize() { this = this * (1f / Mathf.Sqrt(sqrMagnitude)); }
        public static Vector3 operator *(Vector3 v, float scale) { return new Vector3(v.x * scale, v.y * scale, v.z * scale); }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static bool operator !=(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude != 0f; }
        public static bool operator ==(Vector3 a, Vector3 b) { return !(a != b); }
        public override bool Equals(object other) { return other is Vector3 && this == (Vector3)other; }
        public override int GetHashCode() { return HashCode.Combine(x, y, z); }
    }

    internal struct Quaternion
    {
        internal static Quaternion Euler(float pitch, float yaw, float roll) { return new Quaternion(); }
        internal static Quaternion LookRotation(Vector3 direction) { return new Quaternion(); }
        internal static Quaternion RotateTowards(Quaternion from, Quaternion to, float turn) { return to; }
        public static Vector3 operator *(Quaternion rotation, Vector3 direction) { return direction; }
    }

    internal static class Mathf
    {
        internal static float Sqrt(float value) { return (float)Math.Sqrt(value); }
        internal static float Abs(float value) { return Math.Abs(value); }
        internal static float Max(float left, float right) { return Math.Max(left, right); }
        internal static int Max(int left, int right) { return Math.Max(left, right); }
        internal static int CeilToInt(float value) { return (int)Math.Ceiling(value); }
    }

    internal static class Time
    {
        internal static float time, unscaledTime;
        internal const float deltaTime = 0.02f;
    }
}

namespace UnityEngine.SceneManagement
{
    internal struct Scene { internal int handle; }
    internal static class SceneManager
    {
        internal static int Handle;
        internal static Scene GetActiveScene() { return new Scene { handle = Handle }; }
    }
}

namespace ItemStatsSystem
{
    public sealed class Item { }
    public abstract class UsageBehavior
    {
        public struct DisplaySettingsData { public bool display; public string description; }
        public virtual DisplaySettingsData DisplaySettings { get { return default; } }
        public abstract bool CanBeUsed(Item item, object user);
        protected abstract void OnUse(Item item, object user);
        public void Use(Item item, object user) { if (CanBeUsed(item, user)) OnUse(item, user); }
    }
}

namespace Duckov.Scenes
{
    internal sealed class MultiSceneCore
    {
        internal static MultiSceneCore Instance;
        internal static string MainSceneID = "Level_GroundZero_Main";
        internal bool IsLoading;
        internal GameObject gameObject;
    }
}
namespace Duckov.UI.DialogueBubbles
{
    internal static class DialogueBubblesManager
    {
        internal static object Show(string text, Transform target, float duration, bool a, bool b, float c, float d) { return null; }
    }
}
namespace Duckov.UI { internal static class NotificationText { internal static void Push(string text) { } } }
namespace Cysharp.Threading.Tasks { internal static class UniTaskExtensions { internal static void Forget(object task) { } } }
