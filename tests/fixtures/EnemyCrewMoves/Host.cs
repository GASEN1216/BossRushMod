using System;
using System.Collections.Generic;
using System.Linq;
using N = System.Numerics;

namespace UnityEngine
{
    public class Object
    {
        internal bool dead;
        public string name = "";
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.dead, bn = ReferenceEquals(b, null) || b.dead;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object o) { return this == o as Object; }
        public override int GetHashCode() { return base.GetHashCode(); }
        public int GetInstanceID() { return 1; }
        public static void Destroy(Object value)
        {
            if (value == null) return;
            var go = value as GameObject;
            if (go != null)
            {
                foreach (Transform child in go.transform.children.ToArray()) Destroy(child.gameObject);
                foreach (Component c in go.components.ToArray()) { var mono = c as MonoBehaviour; if (mono != null) mono.Send("OnDisable"); if (mono != null) mono.Send("OnDestroy"); c.dead = true; }
                if (!ReferenceEquals(go.transform.parent, null)) go.transform.parent.children.Remove(go.transform);
            }
            else if (value is MonoBehaviour) ((MonoBehaviour)value).Send("OnDisable");
            value.dead = true;
        }
        public static GameObject Instantiate(GameObject from, Vector3 at, Quaternion turn, Transform parent)
        {
            var copy = new GameObject(from.name + "(Clone)");
            copy.transform.SetParent(parent, false);
            copy.transform.position = at; copy.transform.rotation = turn;
            foreach (Component c in from.components) if (c is MeshFilter) copy.AddComponent<MeshFilter>().sharedMesh = ((MeshFilter)c).sharedMesh; else if (c is MeshRenderer) copy.AddComponent<MeshRenderer>();
            return copy;
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform { get { return gameObject.transform; } }
        public T GetComponent<T>() where T : Component { return gameObject.components.OfType<T>().FirstOrDefault(c => !c.dead); }
        public T[] GetComponentsInChildren<T>(bool inactive) where T : Component { return gameObject.GetComponentsInChildren<T>(inactive); }
        public T GetComponentInChildren<T>(bool inactive = false) where T : Component { return GetComponentsInChildren<T>(inactive).FirstOrDefault(); }
    }
    public class MonoBehaviour : Component
    {
        private bool on = true;
        public bool enabled { get { return on; } set { if (on == value) return; on = value; if (!value && gameObject.activeInHierarchy) Send("OnDisable"); } }
        internal void Send(string method)
        {
            var m = GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (m != null && !dead) try { m.Invoke(this, null); } catch (System.Reflection.TargetInvocationException e) { throw new Exception(GetType().Name + "." + method + ": " + e.InnerException, e.InnerException); }
        }
    }
    public class GameObject : Object
    {
        public static readonly List<GameObject> All = new List<GameObject>();
        public Transform transform;
        public int layer = 9;
        internal readonly List<Component> components = new List<Component>();
        private bool self = true;
        public bool activeSelf { get { return self; } }
        public bool activeInHierarchy { get { return !dead && self && (ReferenceEquals(transform.parent, null) || transform.parent.gameObject.activeInHierarchy); } }
        public GameObject(string n) { name = n; transform = AddComponent<Transform>(); All.Add(this); }
        public T AddComponent<T>() where T : Component { var c = (T)Activator.CreateInstance(typeof(T), true); c.gameObject = this; c.name = name; components.Add(c); return c; }
        public T GetComponent<T>() where T : Component { return components.OfType<T>().FirstOrDefault(c => !c.dead); }
        public T[] GetComponentsInChildren<T>(bool inactive) where T : Component
        { return components.OfType<T>().Where(c => !c.dead).Concat(transform.children.SelectMany(c => c.gameObject.GetComponentsInChildren<T>(inactive))).ToArray(); }
        public void SetActive(bool value)
        {
            if (self == value) return;
            bool was = activeInHierarchy;
            self = value;
            if (was && !value) foreach (MonoBehaviour m in GetComponentsInChildren<MonoBehaviour>(true)) if (m.enabled) m.Send("OnDisable");
        }
    }
    public class Transform : Component
    {
        public readonly List<Transform> children = new List<Transform>();
        public Transform parent;
        public Vector3 localPosition, localScale = Vector3.one;
        public Quaternion localRotation = Quaternion.identity;
        private bool Rooted { get { return !ReferenceEquals(parent, null); } }
        public Vector3 lossyScale { get { return Rooted ? Vector3.Scale(parent.lossyScale, localScale) : localScale; } }
        public Quaternion rotation { get { return Rooted ? parent.rotation * localRotation : localRotation; } set { localRotation = Rooted ? Quaternion.Inverse(parent.rotation) * value : value; } }
        public Vector3 position { get { return Rooted ? parent.TransformPoint(localPosition) : localPosition; } set { localPosition = Rooted ? parent.InverseTransformPoint(value) : value; } }
        public Vector3 forward { get { return rotation * Vector3.forward; } }
        public Vector3 up { get { return rotation * Vector3.up; } }
        public Vector3 TransformPoint(Vector3 p) { return position + rotation * Vector3.Scale(lossyScale, p); }
        public Vector3 InverseTransformPoint(Vector3 p) { Vector3 q = Quaternion.Inverse(rotation) * (p - position), s = lossyScale; return new Vector3(q.x / s.x, q.y / s.y, q.z / s.z); }
        public void SetPositionAndRotation(Vector3 p, Quaternion r) { rotation = r; position = p; }
        public Transform GetChild(int i) { return children[i]; }
        public Transform Find(string n) { return children.Find(c => c.gameObject.name == n && !c.dead); }
        public void SetParent(Transform value, bool keep = true)
        {
            Vector3 p = position; Quaternion r = rotation;
            if (Rooted) parent.children.Remove(this);
            parent = value;
            if (Rooted) parent.children.Add(this);
            if (keep) SetPositionAndRotation(p, r);
        }
    }
    public struct Vector2 { public static Vector2 zero { get { return new Vector2(); } } }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static readonly Vector3 zero = new Vector3(), one = new Vector3(1, 1, 1), up = new Vector3(0, 1, 0), down = new Vector3(0, -1, 0), forward = new Vector3(0, 0, 1);
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static Vector3 operator *(Vector3 a, float s) { return new Vector3(a.x * s, a.y * s, a.z * s); }
        public static Vector3 operator /(Vector3 a, float s) { return a * (1f / s); }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public static Vector3 Scale(Vector3 a, Vector3 b) { return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { return a + (b - a) * Mathf.Clamp01(t); }
        public override string ToString() { return "(" + x.ToString("F2") + "," + y.ToString("F2") + "," + z.ToString("F2") + ")"; }
    }
    public struct Quaternion
    {
        private N.Quaternion q;
        private Quaternion(N.Quaternion v) { q = v; }
        public static readonly Quaternion identity = new Quaternion(N.Quaternion.Identity);
        public static Quaternion AngleAxis(float degrees, Vector3 axis) { axis = axis.normalized; return new Quaternion(N.Quaternion.CreateFromAxisAngle(new N.Vector3(axis.x, axis.y, axis.z), degrees * (float)Math.PI / 180f)); }
        public static Quaternion Euler(Vector3 e) { return Euler(e.x, e.y, e.z); }
        public static Quaternion Euler(float x, float y, float z) { return AngleAxis(y, Vector3.up) * AngleAxis(x, new Vector3(1, 0, 0)) * AngleAxis(z, Vector3.forward); }
        public static Quaternion Inverse(Quaternion a) { return new Quaternion(N.Quaternion.Inverse(a.q)); }
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) { return new Quaternion(N.Quaternion.Slerp(a.q, b.q, Mathf.Clamp01(t))); }
        public static Quaternion LookRotation(Vector3 look, Vector3 up)
        {
            Vector3 z = look.normalized, x = Vector3.Cross(up, z).normalized, y = Vector3.Cross(z, x);
            return new Quaternion(N.Quaternion.CreateFromRotationMatrix(new N.Matrix4x4(x.x, x.y, x.z, 0, y.x, y.y, y.z, 0, z.x, z.y, z.z, 0, 0, 0, 0, 1)));
        }
        public static Quaternion operator *(Quaternion a, Quaternion b) { return new Quaternion(a.q * b.q); }
        public static Vector3 operator *(Quaternion a, Vector3 v) { N.Vector3 r = N.Vector3.Transform(new N.Vector3(v.x, v.y, v.z), a.q); return new Vector3(r.X, r.Y, r.Z); }
        public static float Angle(Quaternion a, Quaternion b) { return (float)(Math.Acos(Math.Min(1.0, Math.Abs(N.Quaternion.Dot(a.q, b.q)))) * 360.0 / Math.PI); }
    }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Bounds { public Vector3 center; }
    public class Mesh : Object { }
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component { public bool enabled = true; public object[] sharedMaterials; public Bounds bounds { get { return new Bounds { center = transform.position }; } } }
    public class MeshRenderer : Renderer { }
    public class ParticleSystem : Component { }
    public struct LayerMask { public int value; public static implicit operator int(LayerMask m) { return m.value; } public static implicit operator LayerMask(int v) { return new LayerMask { value = v }; } }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public struct RaycastHit { public Vector3 point; public float distance; }
    public static class Physics
    {
        /// <summary>一堵与 x 轴垂直的墙（NaN 为没有）；掩体只有六十厘米高，挡得住低处的射线，高处的照样过。</summary>
        public static float WallX = float.NaN, CoverX = float.NaN;
        private const float CoverTop = .6f;
        private static bool Between(float x, Vector3 a, Vector3 b) { return !float.IsNaN(x) && (a.x - x) * (b.x - x) < 0f; }
        public static int Casts;
        public static bool Linecast(Vector3 a, Vector3 b, int mask, QueryTriggerInteraction t) { Casts++; return Between(WallX, a, b) || Between(CoverX, a, b) && Math.Min(a.y, b.y) < CoverTop; }
        public static bool Raycast(Vector3 from, Vector3 dir, out RaycastHit hit, float max, int mask, QueryTriggerInteraction t)
        {
            Casts++;
            hit = new RaycastHit();
            if (mask == Duckov.Utilities.GameplayDataSettings.Layers.Ground) { hit.point = new Vector3(from.x, 0f, from.z); hit.distance = from.y; return true; }
            float at = float.NaN;
            foreach (float x in new[] { WallX, from.y < CoverTop ? CoverX : float.NaN }) if (!float.IsNaN(x) && dir.x != 0f && (x - from.x) / dir.x > 0f) at = float.IsNaN(at) ? (x - from.x) / dir.x : Math.Min(at, (x - from.x) / dir.x);
            if (float.IsNaN(at) || at > max) return false;
            hit.distance = at; hit.point = from + dir * at;
            return true;
        }
    }
    public static class Time { public static float time, deltaTime; }
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Clamp01(float t) { return Math.Max(0f, Math.Min(1f, t)); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static float Abs(float a) { return Math.Abs(a); }
        public static float Sin(float a) { return (float)Math.Sin(a); }
        public static float Ceil(float a) { return (float)Math.Ceiling(a); }
        public static int RoundToInt(float a) { return (int)Math.Round(a); }
        public static int FloorToInt(float a) { return (int)Math.Floor(a); }
    }
    public static class Random
    {
        private static readonly System.Random source = new System.Random(7);
        public static float value { get { return (float)source.NextDouble(); } }
        public static float Range(float a, float b) { return a + (b - a) * value; }
        public static Vector3 insideUnitSphere { get { return Vector3.zero; } }
    }
    public static class Debug
    {
        public static readonly List<string> Warnings = new List<string>(), Lines = new List<string>();
        public static void Log(string s) { Lines.Add(s); }
        public static void LogWarning(string s) { Warnings.Add(s); }
    }
}
namespace Duckov.Utilities { internal static class GameplayDataSettings { internal static class Layers { internal const int Ground = 4; internal static UnityEngine.LayerMask wallLayerMask = 1, fowBlockLayers = 3, groundLayerMask = Ground; } } }
namespace Cysharp.Threading.Tasks { internal static class TaskShim { internal static void Forget(this int v) { } } }
namespace Duckov.UI.DialogueBubbles
{
    internal static class DialogueBubblesManager { internal static readonly List<string> Said = new List<string>(); internal static int Show(string s, UnityEngine.Transform t, float f, bool a, bool b, float c, float d) { Said.Add(s); return 1; } }
}
namespace BossRush
{
    using UnityEngine;

    internal sealed class BossRushCoopPlayer
    {
        internal CharacterMainControl Character;
        internal bool IsAlive => Character != null && !Character.Health.IsDead;
    }
    internal static class BossRushCoop
    {
        internal static bool IsHost, IsClient;
        internal static readonly List<BossRushCoopPlayer> Players = new List<BossRushCoopPlayer>();
    }
    internal static class CoopCombat
    {
        internal static int Relays;
        internal static bool HurtPlayer(CharacterMainControl victim, DamageInfo damage)
        {
            if (victim != CharacterMainControl.Main) Relays++;
            victim.Health.Hurt(damage);
            return true;
        }
    }

    // ---------------- 官方 ----------------
    internal enum Teams { player, scav, usec = 3, bear, middle, lab, all, wolf }
    internal static class Team { internal static bool IsEnemy(Teams self, Teams target) { return self != Teams.middle && (self == Teams.all || (target != Teams.middle && self != target)); } }
    internal struct DamageInfo { public CharacterMainControl from; public float damageValue; public int fromWeaponItemID; public Vector3 damagePoint, damageNormal; public DamageInfo(CharacterMainControl c) : this() { from = c; } }
    internal sealed class Health { public bool IsDead; public float CurrentHealth = 100f, MaxHealth = 100f; public readonly List<DamageInfo> Hits = new List<DamageInfo>(); public void Hurt(DamageInfo d) { Hits.Add(d); } }
    internal sealed class DamageReceiver : Component { public CharacterMainControl Owner; }
    internal class DuckovItemAgent : Component { }
    internal sealed class ItemAgent_Gun { public bool Reloading; public bool IsReloading() { return Reloading; } }
    internal sealed class ItemAgentHolder { public CharacterMainControl Owner; public void ChangeHoldItem(object item) { Owner.Hold(false); } }
    internal sealed class Movement { public Vector3 Aim; public void ForceSetAimDirectionToAimPoint() { } }
    internal sealed class CharacterModel : Component { public int Attacks; public void ForcePlayAttackAnimation() { Attacks++; } }
    internal sealed class CharacterMainControl : Component
    {
        public static CharacterMainControl Main;
        public Health Health = new Health();
        public DamageReceiver mainDamageReceiver;
        public CharacterRandomPreset characterPreset;
        public CharacterModel characterModel;
        public readonly ItemAgentHolder agentHolder;
        public readonly Movement movementControl = new Movement();
        public ItemAgent_Gun Gun;
        public DuckovItemAgent CurrentHoldItemAgent;
        public bool Dashing, Hidden, Running, NoMesh, Busy;
        public Teams Team = Teams.scav;
        public readonly Dictionary<string, float> Speed = new Dictionary<string, float>();
        public CharacterMainControl() { agentHolder = new ItemAgentHolder { Owner = this }; }
        public ItemAgent_Gun GetGun() { return Gun; }
        public void SetTeam(Teams t) { Team = t; }
        public void SetMoveInput(Vector3 v) { }
        public void SetAimPoint(Vector3 v) { movementControl.Aim = v; }
        public void SetRunInput(bool on) { Running = on; }
        public void Hold(bool weapon)
        {
            if (CurrentHoldItemAgent != null) UnityEngine.Object.Destroy(CurrentHoldItemAgent.gameObject);
            CurrentHoldItemAgent = null;
            if (!weapon) return;
            // 官方大锤手持件：握点在原点，锤头在 +Y 那头。
            var agent = new GameObject("MeleeWeaponAgent_HammerL"); agent.transform.SetParent(transform, false);
            agent.transform.localPosition = new Vector3(.3f, .8f, .2f);
            CurrentHoldItemAgent = agent.AddComponent<DuckovItemAgent>();
            var mesh = new GameObject("Hammer03"); mesh.transform.SetParent(agent.transform, false);
            if (NoMesh) return;
            mesh.AddComponent<MeshFilter>().sharedMesh = new Mesh(); mesh.AddComponent<MeshRenderer>();
        }
        /// <summary>官方口径：手上的动作没走完不让换手持，可 SwitchToWeapon 照样回真。</summary>
        public bool CanEditInventory() { return !Busy; }
        public bool SwitchToWeapon(int index) { if (!Busy) Hold(true); return true; }
        public bool SwitchToFirstAvailableWeapon() { Hold(true); return true; }
    }
    internal sealed class AI_PathControl : MonoBehaviour { }
    internal sealed class AICharacterController : MonoBehaviour
    {
        public CharacterMainControl Body;
        public DamageReceiver searchedEnemy;
        public bool noticed, Blocked;
        public Vector3? Goal;
        public int Moves;
        public float NoticedAt = -99f;
        public void SetNoticedToTarget(DamageReceiver t) { NoticedAt = Time.time; }
        public void MoveToPos(Vector3 at) { Goal = at; Moves++; }
        public void StopMove() { Goal = null; }
        public bool WaitingForPathResult() { return false; }
        /// <summary>寻路组件：开着、有目的地就每帧往那边走。</summary>
        internal void Walk(float speed)
        {
            AI_PathControl legs = GetComponent<AI_PathControl>();
            if (Goal == null || Blocked || legs == null || !legs.enabled) return;
            Vector3 to = Goal.Value - Body.transform.position; to.y = 0f;
            Body.transform.position += to.normalized * Math.Min(to.magnitude, speed * Time.deltaTime);
        }
    }
    internal sealed class CharacterRandomPreset : UnityEngine.Object { public float health, reactionTime, shootDelay, gunScatterMultiplier, damageMultiplier = 1f, aiCombatFactor = 1f; }

    // ---------------- 本仓库里不在这次检查范围内的部分 ----------------
    /// <summary>停手记账：口径同生产（清目标、收武器、关 AI 与寻路；松手时还目标）。</summary>
    internal sealed class BossAIController
    {
        internal static int Held, Cleaned;
        private readonly CharacterMainControl owner; private readonly AICharacterController ai; private readonly AI_PathControl legs;
        private DamageReceiver saved; private bool paused;
        internal BossAIController(CharacterMainControl c, string tag) { owner = c; ai = c.GetComponentInChildren<AICharacterController>(true); legs = c.GetComponentInChildren<AI_PathControl>(true); }
        internal void Pause()
        {
            if (paused) return;
            paused = true; Held++;
            ai.StopMove(); owner.Hold(false); saved = ai.searchedEnemy; ai.searchedEnemy = null; ai.noticed = false; ai.enabled = false; legs.enabled = false;
        }
        internal void Resume(CharacterMainControl player = null)
        {
            if (!paused) return;
            paused = false; Held--;
            legs.enabled = true; ai.enabled = true;
            ai.searchedEnemy = player != null && !player.Health.IsDead ? player.mainDamageReceiver : saved; ai.noticed = true;
        }
        internal void Cleanup() { if (paused) { paused = false; Held--; Cleaned++; } }
    }
    internal static class RaidHalfCover { internal delegate bool GroundProbe(Vector3 p, out float y); }
    internal sealed class EnemyStrikeMark
    {
        /// <summary>每一声官方音效记一笔；砸地几回；循环的那段一共开了几秒。</summary>
        internal static readonly List<string> Cues = new List<string>(); internal static int Crashes; internal static float Buzzing;
        internal static void Quiet() { Cues.Clear(); Crashes = 0; Buzzing = 0f; BestiaryHitFx.Shakes = 0; }
        internal int Lanes, Strikes, Withdraws, Kicks; internal bool Telegraph; internal float Length, Half, Charged, StruckAt = -99f;
        internal bool Busy { get { return Telegraph || Time.time < StruckAt + 2.75f; } }
        internal void Lane(Vector3 origin, Vector3 dir, float length, float half) { Lanes++; Length = length; Half = half; Telegraph = true; Charged = 0f; }
        internal void Charge(float k) { Charged = k; }
        internal void Strike() { if (!Telegraph) throw new Exception("struck without a warning"); Telegraph = false; Strikes++; StruckAt = Time.time; }
        internal void Withdraw() { if (Telegraph) { Withdraws++; Telegraph = false; } }
        internal void Kick(Vector3 at, Vector3 flow, float spread, int stones, bool dust) { Kicks++; }
        internal static void Cue(string official, Vector3 at, float volume = 1f) { Cues.Add(official); }
        internal static void Buzz(string official, Vector3 at, float seconds) { Cues.Add(official); Buzzing += seconds; }
        internal static void Crash(Vector3 at, float radius, string official, float volume) { Crashes++; Cues.Add(official); }
        internal static void Preload() { }
    }
    internal sealed class EnemyStrikeMarkPool : IDisposable
    {
        internal readonly EnemyStrikeMark[] Marks = { new EnemyStrikeMark(), new EnemyStrikeMark() }; internal bool Broken;
        internal EnemyStrikeMarkPool(Transform root, RaidHalfCover.GroundProbe ground, Color stone, Color dust) { }
        internal EnemyStrikeMark Rent() { return Broken ? null : Marks.FirstOrDefault(m => !m.Busy); }
        public void Dispose() { }
    }
    internal static class EnemyBodyKit
    {
        internal const string Crawler = "crawler", MeleeScav = "melee", Brute = "brute";
        internal static CharacterRandomPreset Find(string n) { return new CharacterRandomPreset { name = n }; }
        internal static void TameMachine(CharacterRandomPreset c, CharacterRandomPreset like) { }
        internal static void SwapBody(CharacterRandomPreset c, CharacterRandomPreset body) { }
        internal static void TintFeathers(CharacterModel m, int rgb) { }
    }
    internal static class EnemyOutfitKit { internal static void EquipFixedWeapon(CharacterMainControl c, string slot, int id, string prefab, int ammo, bool a, bool b) { c.Hold(true); } }
    internal static class BestiaryBodyAssets { internal static int Leases; internal static void Hold() { Leases++; } internal static void Release() { Leases--; } }
    internal sealed class BestiaryPropLease : MonoBehaviour { private void OnDestroy() { BestiaryBodyAssets.Release(); } }
    internal enum BestiaryPropSource { Moonwatch, Collectible }
    internal enum BestiaryPropSocket { Head, Face, Chest, Back }
    internal sealed class BestiaryPropLook { }
    internal static class BestiaryProps
    {
        internal const string InstancePrefix = "BestiaryProp_";
        internal static BestiaryPropLook Worn(BestiaryPropSource s, string model, BestiaryPropSocket at, float size, Vector3 p, Vector3 r) { return new BestiaryPropLook(); }
        internal static void AttachAll(CharacterMainControl c, string family, BestiaryPropLook[] kit) { }
        internal static void Preload(BestiaryPropLook[] kit) { }
        internal static Transform Socket(CharacterModel m, BestiaryPropSocket at) { return m == null ? null : m.transform.Find("Backpack"); }
    }
    internal enum BestiaryFxStyle { Lightning, Slam, Dust, Water }
    internal enum BestiaryFxTex { MistPuff }
    internal enum BossRushParticleShape { GlowDot }
    internal enum BossRushFxBlend { Alpha }
    internal static class BossRushFxKit { internal const float GainSoft = 1f; }
    internal struct BestiaryFxEmitSpec { public BestiaryFxTex Tex; public bool World; public float FadeIn, Area, Height, Rate, Life, SizeMin, SizeMax, GrowFrom, GrowTo, Rise, Drift, Spin; }
    internal static class BestiaryFxShared
    {
        internal static readonly Color Ink = new Color(), WarmGrey = new Color(); internal static bool Shown = true; internal static int Shows;
        internal static Color A(Color c, float a) { return c; }
        internal static void Show(ParticleSystem ps, bool on) { Shown = on; Shows++; }
    }
    internal static class BestiaryAbilityFx
    {
        internal static int Puffs, Emitters; internal static readonly List<BestiaryFxStyle> Splashes = new List<BestiaryFxStyle>();
        internal static void HitPuff(Vector3 at, BestiaryFxStyle s) { Puffs++; }
        internal static BestiaryFxEmitSpec Spec(BossRushParticleShape s, BossRushFxBlend b, float gain, Color a, Color c) { return new BestiaryFxEmitSpec(); }
        internal static ParticleSystem Emitter(Transform t, string n, BestiaryFxEmitSpec s) { Emitters++; return t.gameObject.AddComponent<ParticleSystem>(); }
        internal static void Splash(Vector3 at, BestiaryFxStyle s) { Splashes.Add(s); }
    }
    internal enum BestiaryHitTier { Medium }
    internal static class BestiaryHitFx { internal static int Shakes; internal static void Shake(BestiaryHitTier t, Vector3 at, Vector3 dir, Vector3 listener, float now) { Shakes++; } }
    internal static class ArenaTrialsFx { internal static void Flash(Vector3 at, Color c, float i, float r, float s) { } }
    internal static class BossRushUI { internal static float SmoothStep(float k) { return k * k * (3f - 2f * k); } }
    internal static class ModBehaviour { internal static readonly List<string> Dev = new List<string>(); internal static void DevLog(string s) { Dev.Add(s); } }
    internal static class L10n { internal static string T(string zh, string en) { return zh; } }
    internal sealed class BossRushStatModifierRecord { public CharacterMainControl On; public string Stat; public float By; }
    internal static class RuntimeStatModifierTracker
    {
        internal static bool TryAdd(CharacterMainControl c, string stat, float by, object source, List<BossRushStatModifierRecord> into, string context)
        { float now; c.Speed.TryGetValue(stat, out now); c.Speed[stat] = now + by; into.Add(new BossRushStatModifierRecord { On = c, Stat = stat, By = by }); return true; }
        internal static void RemoveAll(List<BossRushStatModifierRecord> records, string context) { foreach (var r in records) r.On.Speed[r.Stat] -= r.By; records.Clear(); }
    }
    internal static class LastShiftRaidScene { internal const string LogTag = "[LastShift]"; }
    internal static class TidegateRaidScene { internal const string LogTag = "[Tidegate]"; }
    internal static class TidegateSandRig { internal static void Preload() { } }
    internal static class TidegateDroneWreck { internal static void Preload() { } }
    internal static class LastShiftLeaderFx { internal static void Preload(Transform t) { } }
    internal sealed class TidegateTide { internal float Level = -5f; internal float WaterLevelAt(Vector3 p) { return Level; } }
    internal static class LastShiftChiefFx { internal static void Preload(Transform t) { } }
    internal static class LastShiftEnemyIdentity
    {
        internal static void Preload() { }
        internal static int Wears(LastShiftPost post) { return post == LastShiftPost.Crawler ? 1 : post == LastShiftPost.Spiker ? 3 : 4; }
    }
    internal enum LastShiftPost { Walker, Escort, Inspector, Crawler, Spiker }
    internal sealed class LastShiftWorld { internal readonly GameObject Root = new GameObject("yard"); internal bool TryGroundAt(Vector3 p, out float y) { y = 0f; return true; } }
    internal sealed partial class LastShiftEnemies
    {
        internal sealed class Guard { internal CharacterMainControl Character; internal AICharacterController Ai; internal LastShiftPost Post; internal string Id, Duty; internal int Index, Wear = -1, GoalKey; internal float BellUntil = -1f; internal bool Boss, Frozen, Suspended, Spawning, Lured; }
        internal readonly List<Guard> guards = new List<Guard>(), queue = new List<Guard>(); internal readonly List<string> Barks = new List<string>();
        internal bool closed; private readonly LastShiftWorld world = new LastShiftWorld(); private readonly CharacterRandomPreset scav = null; private readonly Func<bool> valid = () => Program.Valid;
        private static bool IsAlive(Guard g) { return g.Character != null && !g.Character.Health.IsDead; }
        private static bool Counts(Guard g) { return g.Spawning || IsAlive(g); }
        internal LastShiftPost Seat(LastShiftPost post, string duty) { return Crewed(post, duty); } internal int Wear(Guard g) { return WearSeat(g, g.Character.transform.position); }
        private void Bark(Guard g, string text) { Barks.Add(g.Id + ":" + text); }
        internal Transform Root { get { return world.Root.transform; } } internal EnemyStrikeMarkPool Marks { get { return crewMarks; } }
        internal void Open() { BuildCrew(); } internal void Bind(Guard g) { BindCrew(g); } internal bool Ignores(Guard g) { return OffLeash(g); }
    }
    internal static partial class TidegateEnemyActors
    {
        private static readonly BestiaryPropLook[] DroneKit = { };
        static partial void PrepareHauler(ref CharacterRandomPreset source);
        static partial void CheckHauler(CharacterRandomPreset source, ref bool ok);
        static partial void TuneHauler(CharacterRandomPreset clone);
        static partial void EquipHauler(CharacterMainControl character, TidegateTide tide, Func<bool> valid);
        internal static void Equip(CharacterMainControl c, TidegateTide tide) { EquipHauler(c, tide, () => Program.Valid); }
    }
}
