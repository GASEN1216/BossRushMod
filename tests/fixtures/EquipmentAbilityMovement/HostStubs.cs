// 宿主替身：只给生产的 EquipmentAbilityAction / CA_Flight 编译和执行所需的最小表面。
// 官方类型（CharacterActionBase、CharacterMainControl、Movement、ECM2.CharacterMovement）的成员形状照官方程序集的元数据写：
// Movement.IsOnGround 是公开只读属性、characterMovement 是私有字段；CharacterMovement.velocity 是只读的 ref 属性、PauseGroundConstraint(float) 公开。
using System;

namespace UnityEngine
{
    public enum HideFlags { None, HideInHierarchy }

    public class Object
    {
        public string name = "";
        public HideFlags hideFlags;
        public bool Destroyed;

        public static int DestroyCalls;
        /// <summary>销毁一个物体时，它身上的组件一起失效（和引擎一样）。</summary>
        public static void Destroy(Object target)
        {
            if (ReferenceEquals(target, null) || target.Destroyed) return;
            target.Destroyed = true;
            DestroyCalls++;
            GameObject owner = target as GameObject;
            if (!ReferenceEquals(owner, null)) owner.DestroyComponents();
        }

        private static bool Gone(Object o) { return ReferenceEquals(o, null) || o.Destroyed; }
        public static bool operator ==(Object a, Object b) { return Gone(a) ? Gone(b) : !Gone(b) && ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
    }

    public struct Vector2
    {
        public float x, y;
        public static Vector2 zero { get { return default(Vector2); } }
        public float sqrMagnitude { get { return x * x + y * y; } }
        public void Normalize() { float m = (float)Math.Sqrt(sqrMagnitude); if (m > 1e-6f) { x /= m; y /= m; } }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return default(Vector3); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform;
    }

    public sealed class Transform : Component
    {
        public Vector3 position;
    }

    public class GameObject : Object
    {
        public Transform transform = new Transform();
        private readonly System.Collections.Generic.List<Component> components = new System.Collections.Generic.List<Component>();
        public GameObject() { transform.gameObject = this; transform.transform = transform; }
        public GameObject(string name) : this() { this.name = name; }
        public T AddComponent<T>() where T : Component, new()
        {
            T component = new T();
            component.gameObject = this;
            component.transform = transform;
            components.Add(component);
            return component;
        }

        internal void DestroyComponents()
        {
            transform.Destroyed = true;
            foreach (Component component in components) component.Destroyed = true;
        }
    }

    public class MonoBehaviour : Component { }

    public class BoxCollider : Component
    {
        public bool isTrigger;
        public Vector3 center, size;
    }

    public enum KeyCode { Space, W, S, A, D, UpArrow, DownArrow, LeftArrow, RightArrow }

    public static class Input
    {
        public static bool GetKey(KeyCode key) { return false; }
    }

    public static class Time
    {
        public static float time;
        public static float deltaTime = 0.02f;
        public static float fixedDeltaTime = 0.02f;
    }

    public static class Mathf
    {
        public static float Abs(float value) { return Math.Abs(value); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
    }
}

namespace ECM2
{
    /// <summary>官方移动体的替身。velocity 和官方一样是只读的 ref 属性：反射写不进去。</summary>
    public class CharacterMovement : UnityEngine.MonoBehaviour
    {
        private UnityEngine.Vector3 _velocity;
        public int VelocityReads;
        public int Pauses;
        public float LastPause;

        public ref UnityEngine.Vector3 velocity { get { VelocityReads++; return ref _velocity; } }
        public UnityEngine.Vector3 VelocityNow { get { return _velocity; } }
        public void PauseGroundConstraint(float seconds) { Pauses++; LastPause = seconds; }
    }
}

public class Health
{
    public bool IsDead;
}

/// <summary>官方移动组件的替身：落地状态是公开只读属性，移动体放在同名私有字段里（生产用反射取）。</summary>
public class Movement : UnityEngine.MonoBehaviour
{
    private ECM2.CharacterMovement characterMovement;
    public bool Grounded;
    public int GroundReads;
    public bool ThrowOnGroundRead;

    public bool IsOnGround
    {
        get
        {
            GroundReads++;
            if (ThrowOnGroundRead) throw new NullReferenceException("no character movement");
            return Grounded;
        }
    }

    public void Attach(ECM2.CharacterMovement movement) { characterMovement = movement; }
}

public class CharacterMainControl : UnityEngine.MonoBehaviour
{
    public Movement movementControl;
    public Health Health;
    public float CurrentStamina = 100f;
    public void UseStamina(float amount) { CurrentStamina -= amount; }
}

public abstract class CharacterActionBase : UnityEngine.MonoBehaviour
{
    public enum ActionPriorities { Whatever, Skills }

    public bool Running { get; private set; }
    public CharacterMainControl characterController;

    public abstract ActionPriorities ActionPriority();
    public abstract bool CanMove();
    public abstract bool CanRun();
    public abstract bool CanUseHand();
    public abstract bool CanControlAim();
    public abstract bool IsReady();

    protected virtual void OnUpdateAction(float deltaTime) { }
    protected virtual bool OnStart() { return true; }
    protected virtual void OnStop() { }

    public bool StartActionByCharacter(CharacterMainControl character)
    {
        if (!IsReady()) return false;
        characterController = character;
        if (!OnStart()) return false;
        Running = true;
        return true;
    }

    public void UpdateAction(float deltaTime) { if (Running) OnUpdateAction(deltaTime); }

    public bool StopAction()
    {
        if (!Running) return false;
        Running = false;
        OnStop();
        return true;
    }
}

namespace BossRush
{
    public static class ModBehaviour
    {
        public static void DevLog(string message) { }
    }

    public static class BossRushOfficialAudio
    {
        public static int Posts;
        public static void Post(string soundKey, UnityEngine.GameObject source) { Posts++; }
    }

    public class FlightCloudEffect
    {
        public static int Created, Stopped;
        public static T Create<T>(UnityEngine.Transform parent, UnityEngine.Vector3 position) where T : FlightCloudEffect, new() { Created++; return new T(); }
        public void StopEffect() { Stopped++; }
    }

    /// <summary>飞行管理器不在这份夹具的范围里：没有实例，飞行动作读按键时走它自己的备用键。</summary>
    public class FlightAbilityManager
    {
        public static FlightAbilityManager Instance;
        public bool IsFlightInputHeld() { return false; }
    }
}
