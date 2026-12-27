// 仅宿主替身：对象销毁模拟 Unity 的 fake-null 和组件级联；不宣称模拟真实渲染、物理、音频。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine
{
    internal class Object
    {
        internal bool Destroyed;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object value) { return ReferenceEquals(this, value); }
        public override int GetHashCode() { return base.GetHashCode(); }
        internal int GetInstanceID() { return GetHashCode(); }
        public static void Destroy(Object obj)
        {
            if (ReferenceEquals(obj, null) || obj.Destroyed) return;
            var lifecycle = obj as IFixtureLifecycle;
            if (lifecycle != null) lifecycle.DestroyForFixture();
            obj.Destroyed = true;
            GameObject go = obj as GameObject;
            if (ReferenceEquals(go, null)) return;
            foreach (Component c in go.Components) Destroy(c);
            foreach (Transform child in go.transform.Children.ToArray()) Destroy(child.gameObject);
        }
        public static void DestroyImmediate(Object obj) { Destroy(obj); }
    }
    internal class Component : Object
    {
        internal GameObject gameObject;
        internal string name { get { return gameObject.name; } }
        internal Transform transform { get { return gameObject.transform; } }
        internal T GetComponent<T>() where T : Component { return gameObject.GetComponent<T>(); }
        internal T[] GetComponents<T>() where T : Component { return gameObject.GetComponents<T>(); }
        internal T GetComponentInParent<T>() where T : class
        {
            for (Transform current = transform; current != null; current = current.parent)
                foreach (Component component in current.gameObject.Components)
                    if (component is T && component != null) return component as T;
            return null;
        }
    }
    internal class GameObject : Object
    {
        internal static int CreatedCount;
        internal int GetComponentCalls;
        internal string name;
        internal bool activeSelf = true;
        internal int layer;
        internal bool activeInHierarchy { get { return activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy); } }
        internal void SetActive(bool value)
        {
            if (activeSelf == value) return;
            activeSelf = value;
            if (activeInHierarchy) ActivateForFixture();
        }
        private void ActivateForFixture()
        {
            foreach (Component component in Components.ToArray())
            {
                var lifecycle = component as IFixtureLifecycle;
                if (lifecycle != null && component != null) lifecycle.EnableForFixture();
            }
            foreach (Transform child in transform.Children.ToArray())
                if (child != null && child.gameObject.activeInHierarchy) child.gameObject.ActivateForFixture();
        }
        internal Transform transform;
        internal readonly List<Component> Components = new List<Component>();
        internal GameObject(string name, params Type[] types)
        {
            CreatedCount++;
            this.name = name;
            transform = new RectTransform { gameObject = this };
            Components.Add(transform);
        }
        internal T AddComponent<T>() where T : Component
        {
            var c = (T)Activator.CreateInstance(typeof(T), true);
            c.gameObject = this;
            Components.Add(c);
            var lifecycle = c as IFixtureLifecycle;
            if (activeInHierarchy && lifecycle != null) lifecycle.EnableForFixture();
            return c;
        }
        internal T GetComponent<T>() where T : Component
        {
            GetComponentCalls++;
            if (Destroyed) return null;
            foreach (var c in Components) if (c is T && !c.Destroyed) return (T)c;
            return null;
        }
        internal T[] GetComponents<T>() where T : Component
        {
            var found = new List<T>();
            foreach (Component component in Components) if (component is T && component != null) found.Add((T)component);
            return found.ToArray();
        }
    }
    internal class Transform : Component
    {
        internal readonly List<Transform> Children = new List<Transform>();
        internal Transform parent;
        internal Vector3 position, localPosition, forward = Vector3.forward;
        internal Quaternion localRotation;
        internal Vector3 localScale;
        internal void SetParent(Transform value, bool worldPositionStays)
        { if (parent != null) parent.Children.Remove(this); parent = value; if (value != null) value.Children.Add(this); }
        internal Transform Find(string name)
        { foreach (var child in Children) if (child != null && child.name == name) return child; return null; }
        internal bool IsChildOf(Transform ancestor)
        { for (Transform current = this; current != null; current = current.parent) if (ReferenceEquals(current, ancestor)) return true; return false; }
    }
    internal class RectTransform : Transform
    {
        internal Vector2 anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition;
    }
    internal class Canvas : Component { }
    internal class CanvasGroup : Component { internal float alpha = 1f; }
    internal class Sprite : Object { internal Rect rect = new Rect { width = 1024, height = 288 }; }
    internal struct Rect { internal float width, height; }
    internal struct Vector2
    {
        internal float x, y;
        internal Vector2(float x, float y) { this.x = x; this.y = y; }
        internal static Vector2 zero { get { return new Vector2(); } }
    }
    internal struct Vector3
    {
        internal float x, y, z;
        internal Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        internal float sqrMagnitude { get { return x * x + y * y + z * z; } }
        internal static Vector3 zero { get { return new Vector3(); } }
        internal static Vector3 one { get { return new Vector3(1, 1, 1); } }
        internal static Vector3 forward { get { return new Vector3(0, 0, 1); } }
        internal static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public static Vector3 operator *(Vector3 a, float f) { return new Vector3(a.x * f, a.y * f, a.z * f); }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
    }
    internal struct Color
    {
        internal float r, g, b, a;
        internal Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        internal static Color white { get { return new Color(1, 1, 1); } }
        internal static Color Lerp(Color x, Color y, float t)
        { return new Color(Mathf.Lerp(x.r, y.r, t), Mathf.Lerp(x.g, y.g, t), Mathf.Lerp(x.b, y.b, t), Mathf.Lerp(x.a, y.a, t)); }
    }
    internal static class Mathf
    {
        internal const float PI = (float)Math.PI;
        internal static float Cos(float a) { return (float)Math.Cos(a); }
        internal static float Sin(float a) { return (float)Math.Sin(a); }
        internal static float Min(float a, float b) { return Math.Min(a, b); }
        internal static float Max(float a, float b) { return Math.Max(a, b); }
        internal static int Max(int a, int b) { return Math.Max(a, b); }
        internal static float Clamp(float x, float a, float b) { return Max(a, Min(b, x)); }
        internal static int Clamp(int x, int a, int b) { return Math.Max(a, Math.Min(b, x)); }
        internal static float Clamp01(float x) { return Clamp(x, 0, 1); }
        internal static float Floor(float x) { return (float)Math.Floor(x); }
        internal static int CeilToInt(float x) { return (int)Math.Ceiling(x); }
        internal static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        internal static float Abs(float value) { return Math.Abs(value); }
    }
    internal static class Time { internal static float time, unscaledTime; }
    internal static class Debug { internal static void LogWarning(string value) { } internal static void Log(string value) { } }
    internal class Collider : Component { internal bool enabled; }
    internal class BoxCollider : Collider { internal bool isTrigger; internal Vector3 size; }
    internal struct Quaternion { internal static Quaternion identity { get { return new Quaternion(); } } }
    internal static class LayerMask { internal static int NameToLayer(string name) { return 7; } }
    internal class LineRenderer : Component
    {
        private Vector3[] vertices = new Vector3[0];
        private float width;
        private Color start, end;
        internal int VertexWrites, CountWrites, WidthWrites, ColorWrites;
        internal int positionCount { get { return vertices.Length; } set { Array.Resize(ref vertices, value); CountWrites++; } }
        internal void SetPosition(int index, Vector3 value) { vertices[index] = value; VertexWrites++; }
        internal Vector3 GetPosition(int index) { return vertices[index]; }
        internal float widthMultiplier { get { return width; } set { width = value; WidthWrites++; } }
        internal Color startColor { get { return start; } set { start = value; ColorWrites++; } }
        internal Color endColor { get { return end; } set { end = value; ColorWrites++; } }
    }
}

namespace UnityEngine.UI
{
    internal class Image : UnityEngine.Component
    {
        internal UnityEngine.Color color;
        internal bool raycastTarget, preserveAspect;
        internal UnityEngine.Sprite sprite;
        internal void CrossFadeColor(UnityEngine.Color value, float duration, bool ignoreTimeScale, bool useAlpha) { color = value; }
    }
    internal struct ColorBlock { internal UnityEngine.Color normalColor; }
    internal struct Navigation { internal enum Mode { None } internal Mode mode; }
    internal sealed class ButtonEvent
    {
        private Action handler;
        internal void AddListener(Action callback) { handler += callback; }
        internal void Invoke() { if (handler != null) handler(); }
    }
    internal class Button : UnityEngine.Component
    {
        internal Image targetGraphic;
        internal ColorBlock colors;
        internal Navigation navigation;
        internal bool interactable = true;
        internal readonly ButtonEvent onClick = new ButtonEvent();
    }
    internal class ScrollRect : UnityEngine.Component { }
}
namespace UnityEngine.EventSystems
{
    internal enum EventTriggerType { PointerEnter }
    internal class EventTrigger : UnityEngine.Component
    {
        internal sealed class Callback { internal void AddListener(Action<object> callback) { } }
        internal sealed class Entry { internal EventTriggerType eventID; internal Callback callback = new Callback(); }
        internal List<Entry> triggers = new List<Entry>();
    }
}
namespace TMPro
{
    internal class TextMeshPro : TextMeshProUGUI { }
    internal enum TextAlignmentOptions { Left, TopLeft }
    internal enum TextOverflowModes { Ellipsis }
    internal class TextMeshProUGUI : UnityEngine.Component
    {
        private string value;
        internal int TextWrites;
        internal string text { get { return value; } set { this.value = value; TextWrites++; } }
        internal float fontSize;
        internal bool enableAutoSizing, enableWordWrapping, raycastTarget;
        internal float lineSpacing;
        internal UnityEngine.Color color;
        internal TextAlignmentOptions alignment;
        internal TextOverflowModes overflowMode;
        internal UnityEngine.RectTransform rectTransform { get { return (UnityEngine.RectTransform)transform; } }
        internal UnityEngine.Vector2 GetPreferredValues(string value, float width, float height)
        { return new UnityEngine.Vector2((value ?? "").Length * fontSize * 0.6f, fontSize * 1.25f); }
    }
}

internal static class HUDManager
{
    internal static readonly List<UnityEngine.GameObject> Tokens = new List<UnityEngine.GameObject>();
    internal static void RegisterHideToken(UnityEngine.GameObject token) { Tokens.Add(token); }
    internal static void UnregisterHideToken(UnityEngine.GameObject token) { Tokens.Remove(token); }
}
internal sealed class TestHealth
{
    internal float CurrentHealth = 50, MaxHealth = 100;
    internal void SetHealth(float health) { CurrentHealth = health; }
}
internal sealed class CharacterMainControl : UnityEngine.Object
{
    internal TestHealth Health = new TestHealth();
    internal UnityEngine.Transform transform = new UnityEngine.GameObject("player").transform;
}
namespace Duckov.Economy
{
    internal struct Cost { internal long Amount; internal Cost(long amount) { Amount = amount; } }
    internal static class EconomyManager
    {
        internal static bool Enough = true, Payment = true;
        internal static int Payments;
        internal static bool IsEnough(Cost cost, bool account, bool cash) { return Enough; }
        internal static bool Pay(Cost cost, bool account, bool cash) { if (!Payment || !Enough) return false; Payments++; return true; }
    }
}
namespace Duckov
{
    internal enum StopMode { Immediate = 1 }
    // 统一入口 BossRushOfficialAudio 按 typeof 绑定；本夹具只验证停止，不需要 PostCustomSFX。
    internal sealed class AudioManager : UnityEngine.Component
    {
        internal static AudioManager Instance => null;
        internal static bool Initialized => false;
    }
    internal class AudioObject : UnityEngine.Component
    {
        internal int Stops;
        internal bool StoppedBeforeDestroy;
        private void StopAll(StopMode mode) { Stops++; StoppedBeforeDestroy = !Destroyed && mode == StopMode.Immediate; }
    }
}

namespace BossRush
{
    internal static class L10n
    { internal static bool IsChinese = true; internal static string T(string cn, string en) { return IsChinese ? cn : en; } }
    internal enum BossRushUISkinPart { Panel, Card, Rule }
    internal static class BossRushUILayers { internal const int Modal = 10; }
    internal static class BossRushUIColors
    {
        internal static Color TextPrimary = Color.white, SurfaceRaised = new Color(.1f, .1f, .1f), Surface = new Color(.05f, .05f, .05f),
            Stroke = Color.white, Accent = Color.white, Divider = Color.white, TextSecondary = Color.white,
            DangerText = new Color(1f, .61f, .59f), WarningText = new Color(1f, .79f, .40f);
    }
    internal static class BossRushHudColors
    {
        internal static Color TextPrimary = Color.white, SurfaceRaised = new Color(.1f, .1f, .1f), Surface = new Color(.05f, .05f, .05f),
            Stroke = Color.white, Accent = Color.white, Divider = Color.white, TextSecondary = Color.white,
            DangerText = new Color(1f, .61f, .59f), WarningText = new Color(1f, .79f, .40f);
    }
    internal static class BossRushUI
    {
        internal static int Canvases, Opens;
        internal static Canvas CreateCanvasRoot(string name, int layer, bool events) { Canvases++; return new GameObject(name).AddComponent<Canvas>(); }
        internal static int Backdrops;
        internal static UnityEngine.UI.Image LastBackdrop;
        internal static UnityEngine.UI.Image CreateBackdrop(Transform t)
        {
            Backdrops++;
            var image = new GameObject("Backdrop").AddComponent<UnityEngine.UI.Image>();
            LastBackdrop = image;
            // 共享遮罩自带淡入：替身照样挂一个入场组件，面板重开时要把它当帧落定。
            image.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            image.gameObject.AddComponent<BossRushUIEntranceAnimation>();
            return image;
        }
        internal static void ApplyGameFont(TMPro.TextMeshProUGUI t) { }
        internal static float MeasureTextHeight(TMPro.TextMeshProUGUI text, float width, float minimum)
        { return Math.Max(minimum, ((text.text ?? "").Length / 35 + 1) * 30); }
        internal static void ApplyPanelSkin(UnityEngine.UI.Image i, float radius, BossRushUISkinPart p) { }
        internal static UnityEngine.UI.Image ApplyPanelStroke(UnityEngine.UI.Image i, float radius, BossRushUISkinPart part, Color color)
        { return i.gameObject.AddComponent<UnityEngine.UI.Image>(); }
        internal static Color GetDisabledColor(Color c) { return c; }
        internal static Color GetButtonTextColor(Color c) { return Color.white; }
        internal static void PlayOpenAnimation(GameObject go) { Opens++; }
    }
    // 2026-12-09：选项行描边的强调色经 BossRushInkTheme.FitCardStroke 换成干净细线；夹具只看交互，不换形状，照常渐变。
    internal static class BossRushInkTheme
    {
        internal static bool FitCardStroke(UnityEngine.UI.Image stroke, Color target) { return true; }
    }

    internal static class ZombieModeUIHelper
    {
        internal sealed class ModalInputLease
        {
            private bool released;
            internal void Release() { if (released) return; released = true; Leases--; }
        }
        internal static int Leases;
        internal static Vector2 GetReferenceViewportSize() { return new Vector2(1920, 1080); }
        internal static ModalInputLease ClaimModalInput(GameObject go, string owner) { Leases++; return new ModalInputLease(); }
        internal static void ApplyButtonColors(UnityEngine.UI.Button b, Color normal, Color hover, Color disabled)
        { b.colors = new UnityEngine.UI.ColorBlock { normalColor = normal }; }
    }
    internal sealed class BossRushUIEntranceAnimation : Component
    {
        internal bool enabled = true;
        internal static int Plays;
        internal static void Play(GameObject go, float delay, float seconds, float rise) { Plays++; }
    }
    internal static class BossRushUIKit
    {
        internal static int Closes;
        internal static GameObject LastClosed;
        internal static void PlayCloseAndDestroy(GameObject root, float seconds = 0.12f)
        { Closes++; LastClosed = root; UnityEngine.Object.Destroy(root); }
    }
    internal static class SkyIslandUiArt { internal static Sprite GetPanelBackground(Sprite banner) { return banner; } }
    internal static class SkyIslandNoteBridge
    {
        internal static int Unlocks;
        internal static void Unlock(string key) { Unlocks++; }
        internal static void EnsureRegistered(SkyIslandStoryData data) { }
    }
    internal static class ModBehaviour { internal static void DevLog(string text) { } }
    internal enum SkyIslandLootTier { Supply, Voyage, Starworks }
    internal static class SkyIslandLetters { internal static int CollectedCount(SkyIslandStoryData data) { return 0; } }
    internal static class SkyIslandRewardCrate
    {
        internal static bool PlacementAvailable = true, Created = true;
        internal static int CreateCalls;
        internal static bool TryFindCratePosition(Transform root, Vector3 anchor, float bearing, float distance, int mask, out Vector3 result)
        { result = anchor + Vector3.forward * distance; return PlacementAvailable; }
        internal static bool Create(Transform root, Vector3 position, SkyIslandLootTier tier, string name, string stream, int seed, int count, bool guarantee)
        { CreateCalls++; return Created; }
    }
}

namespace BossRush
{
    // 保留覆盖字典，模拟官方 SetLanguage 不清 overrideTexts；生产注入必须覆盖已有值。
    internal static class LocalizationHelper
    {
        internal static readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
        internal static int Writes;
        internal static void InjectLocalization(string key, string value) { Texts[key] = value; Writes++; }
        internal static void InjectLocalizations(Dictionary<string, string> values)
        { foreach (var entry in values) InjectLocalization(entry.Key, entry.Value); }
    }
}
