using System;
using Duckov.UI;
using UnityEngine;

namespace UnityEngine
{
    internal class Object
    {
        private bool destroyed;
        public static bool operator ==(Object a, Object b)
        {
            if (ReferenceEquals(a, null)) return ReferenceEquals(b, null) || b.destroyed;
            return ReferenceEquals(b, null) ? a.destroyed : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object obj) { return this == obj as Object; }
        public override int GetHashCode() { return base.GetHashCode(); }

        internal static void Destroy(GameObject go)
        {
            if (go == null) return;
            go.destroyed = true;
            if (!ReferenceEquals(go.View, null)) go.View.destroyed = true;
        }
    }
    internal sealed class Transform { internal void SetParent(Transform parent, bool preserve) { } }
    internal sealed class GameObject : Object
    {
        internal bool Disabled, Reactivated;
        internal readonly Transform transform = new Transform();
        internal View View;
        internal GameObject(string name = "") { }
        internal T AddComponent<T>() where T : View, new()
        {
            var view = new T { gameObject = this };
            View = view;
            return view;
        }
    }
    internal enum CursorLockMode { None, Locked, Confined }
    internal static class Time { internal static float timeScale = 0.7f; }
    internal static class Cursor
    {
        internal static bool visible;
        internal static CursorLockMode lockState = CursorLockMode.Locked;
    }
    internal static class Mathf { internal static int Max(int left, int right) { return Math.Max(left, right); } }
}

namespace Duckov.UI
{
    // 官方 View 用独立的物体占用输入，打开新页面会关闭旧页面。
    internal class View : UnityEngine.Object
    {
        internal static View ActiveView { get; private set; }
        internal GameObject gameObject;
        protected virtual void Awake() { }
        internal void Open() { OnOpen(); }
        internal void Close() { OnClose(); }
        protected virtual void OnOpen()
        {
            if (ActiveView != null && ActiveView != this) ActiveView.Close();
            ActiveView = this;
            InputManager.DisableInput(gameObject);
        }
        protected virtual void OnClose()
        {
            if (ActiveView == this) ActiveView = null;
            InputManager.ActiveInput(gameObject);
        }
    }
    internal sealed class InputManager
    {
        internal readonly Transform transform = new Transform();
        internal int Releases;
        internal static int ActivateAttempts;
        internal static void DisableInput(GameObject token) { if (LevelManager.Instance?.InputManager != null) token.Disabled = true; }
        internal static void ActiveInput(GameObject token) { ActivateAttempts++; LevelManager.Instance.InputManager.Releases++; token.Reactivated = true; }
    }
}

internal static class DialogueManager { internal static bool IsDialogueActive; }

internal sealed class LevelManager
{
    internal static LevelManager Instance = new LevelManager();
    internal Duckov.UI.InputManager InputManager = new Duckov.UI.InputManager();
}

internal static class ModBehaviour
{
    internal static void DevLog(string message) { }
}
internal static class BossRushCoop { internal static bool IsConnected; }

internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        checks++;
    }

    private static void Main()
    {
        var confirmToken = new GameObject();
        var zombieToken = new GameObject();
        var confirm = BossRushUIKit.ClaimModalInput(confirmToken, "ConfirmDialog");
        Check(Time.timeScale == 0f && Cursor.visible && Cursor.lockState == CursorLockMode.None,
            "first consumer pauses and opens cursor");
        View first = View.ActiveView;
        Check(first != null && first.gameObject.Disabled, "a captured cursor is released through the game's active view");
        var zombie = ZombieModeUIHelper.ClaimModalInput(zombieToken, "ZombieChoice");
        Check(BossRushUIKit.ModalInputLeaseCount == 2 && ZombieModeUIHelper.ModalInputLeaseCount == 2,
            "both consumers share one lease count");
        Check(confirmToken.Disabled && zombieToken.Disabled, "both inputs disabled");
        confirm.Release();
        Check(BossRushUIKit.IsModalInputPaused && Time.timeScale == 0f && Cursor.visible,
            "releasing one consumer keeps pause");
        Check(View.ActiveView == first, "closing one layer does not recenter a first-person camera");
        zombie.Release();
        Check(BossRushUIKit.ModalInputLeaseCount == 0 && Time.timeScale == 0.7f,
            "last release restores original time scale");
        Check(!Cursor.visible && Cursor.lockState == CursorLockMode.Locked,
            "last release restores original cursor");
        Check(first == null && View.ActiveView == null && first.gameObject.Reactivated,
            "the last layer releases the view and its own input block");
        Check(confirmToken.Reactivated && zombieToken.Reactivated, "both inputs restored");
        zombie.Release(); confirm.Release();
        Check(BossRushUIKit.ModalInputLeaseCount == 0 && Time.timeScale == 0.7f,
            "duplicate release is idempotent");
        Cursor.lockState = CursorLockMode.Confined;
        var confined = BossRushUIKit.ClaimModalInput(new GameObject(), "PetNest");
        BossRushUIKit.EnforceModalInputPause();
        Check(View.ActiveView != null && Cursor.visible,
            "a focused game window can confine a hidden first-person pointer without locking it");
        confined.Release();
        Check(View.ActiveView == null && !Cursor.visible && Cursor.lockState == CursorLockMode.Confined,
            "closing the panel restores the original confined pointer");
        Cursor.visible = true;
        BossRushCoop.IsConnected = true;
        var partyToken = new GameObject();
        var partyLease = BossRushUIKit.ClaimModalInput(partyToken, "PartyDialogue");
        Check(Time.timeScale == 0.7f && partyToken.Disabled && BossRushUIKit.IsModalInputPaused,
            "connected dialog locks its own input while the party world continues");
        Time.timeScale = 0.5f;
        BossRushUIKit.EnforceModalInputPause();
        Check(Time.timeScale == 0.5f, "connected enforcement preserves the world's independent time scale");
        partyLease.Release();
        Check(Time.timeScale == 0.5f && partyToken.Reactivated, "connected release does not overwrite world time scale");
        BossRushCoop.IsConnected = false;
        var joining = BossRushUIKit.ClaimModalInput(new GameObject(), "Joining");
        Check(Time.timeScale == 0f, "offline dialog still pauses");
        BossRushCoop.IsConnected = true;
        BossRushUIKit.EnforceModalInputPause();
        Check(Time.timeScale == 0.5f, "joining a party releases an existing offline world pause");
        joining.Release();
        Time.timeScale = 0.7f;
        BossRushCoop.IsConnected = false;
        var oldHost = LevelManager.Instance;
        var oldToken = new GameObject();
        var old = BossRushUIKit.ClaimModalInput(oldToken, "previous scene");
        Check(View.ActiveView == null, "an already visible window-confined pointer needs no extra view");
        int attempts = Duckov.UI.InputManager.ActivateAttempts;
        LevelManager.Instance = null;
        old.Release();
        Check(!BossRushUIKit.IsModalInputPaused && Time.timeScale == 0.7f && Cursor.visible && !oldToken.Reactivated
            && Duckov.UI.InputManager.ActivateAttempts == attempts,
            "unloaded manager still closes the last modal and restores presentation");
        var absentToken = new GameObject();
        var absent = BossRushUIKit.ClaimModalInput(absentToken, "loading");
        LevelManager.Instance = new LevelManager();
        absent.Release();
        Check(!absentToken.Disabled && !absentToken.Reactivated && LevelManager.Instance.InputManager.Releases == 0,
            "a silent no-op claim cannot activate input on the next scene");
        var changedToken = new GameObject();
        var changed = BossRushUIKit.ClaimModalInput(changedToken, "swap");
        LevelManager.Instance = oldHost;
        int oldReleases = oldHost.InputManager.Releases;
        changed.Release();
        Check(changedToken.Disabled && !changedToken.Reactivated && oldHost.InputManager.Releases == oldReleases,
            "a different live manager is never released in place of the original");
        var gone = BossRushUIKit.ClaimModalInput(new GameObject(), "input component removed");
        oldHost.InputManager = null;
        gone.Release();
        Check(Duckov.UI.InputManager.ActivateAttempts == attempts && BossRushUIKit.ModalInputLeaseCount == 0,
            "a surviving level without an input manager needs no activation call");
        // 打开那一刻还没有当前 InputManager：之后每帧补占，归还时在实际挡住的那个上放开（收藏册无指针）。
        LevelManager.Instance = null;
        var lateToken = new GameObject();
        var late = BossRushUIKit.ClaimModalInput(lateToken, "late manager");
        Check(!lateToken.Disabled, "a claim without a current manager blocks nothing yet");
        LevelManager.Instance = new LevelManager();
        BossRushUIKit.EnforceModalInputPause();
        Check(lateToken.Disabled && Cursor.visible && Time.timeScale == 0f,
            "the per-frame enforcement blocks input once a manager exists");
        late.Release();
        Check(lateToken.Reactivated && LevelManager.Instance.InputManager.Releases == 1 && BossRushUIKit.ModalInputLeaseCount == 0,
            "the re-asserted block is released on the manager that holds it");
        var lostToken = new GameObject();
        var lost = BossRushUIKit.ClaimModalInput(lostToken, "lost block");
        lostToken.Disabled = false;
        BossRushUIKit.EnforceModalInputPause();
        Check(lostToken.Disabled, "a dropped block is re-asserted every frame while the lease is held");
        lost.Release();
        lostToken.Disabled = false;
        BossRushUIKit.EnforceModalInputPause();
        Check(!lostToken.Disabled && BossRushUIKit.ModalInputLeaseCount == 0, "a released lease is never re-asserted");

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        var hidden = BossRushUIKit.ClaimModalInput(new GameObject(), "PetNest");
        Check(View.ActiveView != null, "a camera can still track a hidden, unlocked pointer");
        hidden.Release();
        Cursor.visible = true;
        var nest = BossRushUIKit.ClaimModalInput(new GameObject(), "PetNest");
        BossRushUIKit.EnforceModalInputPause();
        Check(View.ActiveView == null, "normal free cursor does not change active views");
        Cursor.visible = false;
        BossRushUIKit.EnforceModalInputPause();
        Check(View.ActiveView != null, "capture that starts after opening is detected even without a lock");
        var mailbox = new GameObject().AddComponent<View>();
        mailbox.Open();
        BossRushUIKit.EnforceModalInputPause();
        nest.Release();
        Check(View.ActiveView == mailbox && Cursor.visible && !mailbox.gameObject.Reactivated,
            "a real view replacing the modal keeps its cursor and input block");
        mailbox.Close();

        DialogueManager.IsDialogueActive = true;
        Cursor.visible = false;
        BossRushUIKit.EnforceModalInputPause();
        Check(View.ActiveView != null && Time.timeScale == 0.7f, "dialogue releases the pointer without pausing time");
        DialogueManager.IsDialogueActive = false;
        BossRushUIKit.EnforceModalInputPause();
        Check(View.ActiveView == null, "closing the dialogue hands control back to the camera");
        Console.WriteLine("SharedModalInput regression PASS: " + checks + " checks");
    }
}
