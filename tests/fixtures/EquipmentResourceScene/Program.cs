using System;
using System.Reflection;
using BossRush;
using BossRush.Common.Equipment;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static int assertions;
    private static int failures;
    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) { failures++; Console.WriteLine("FAIL " + message); }
    }
    private static bool Protected(FlightTotemEffectManager manager)
    {
        return (bool)typeof(EquipmentEffectManager<FlightConfig, FlightAbilityManager>)
            .GetField("sceneTransitionProtection", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(manager);
    }
    /// <summary>输入动作替身：三个状态各记被问了几次，用来分辨读的是哪一个动作对象。</summary>
    private sealed class FakeInputAction
    {
        public bool Held, Pressed, Released;
        public int HeldReads, PressedReads, ReleasedReads;
        public bool IsPressed() { HeldReads++; return Held; }
        public bool WasPressedThisFrame() { PressedReads++; return Pressed; }
        public bool WasReleasedThisFrame() { ReleasedReads++; return Released; }
    }
    private static MethodInfo AbilityMethod(string name)
    {
        return typeof(FlightAbilityManager).BaseType.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
    }
    private static void SetInputAction(FlightAbilityManager ability, object action)
    {
        AbilityMethod("SetInputAction").Invoke(ability, new object[] { action });
    }
    private static bool IsInputPressed(FlightAbilityManager ability)
    {
        return (bool)AbilityMethod("IsInputPressed").Invoke(ability, null);
    }
    /// <summary>基类给子类用的「这一帧松开」读法（断界戟在用）：返回读没读到，released 是读数。</summary>
    private static bool TryReadReleased(FlightAbilityManager ability, out bool released)
    {
        object[] args = { false };
        bool read = (bool)AbilityMethod("TryReadInputReleasedThisFrame").Invoke(ability, args);
        released = (bool)args[0];
        return read;
    }
    private static void Main()
    {
        // 2026-12-11 开局动画 / 选难度 / 片尾掉帧：这些场景没有关卡服务，场景门必须早返，且不能每帧去扫描找 LevelManager。
        SceneManager.ActiveScene = new Scene { name = "Intro_EggPlanet" };
        Time.frameCount = 90;
        Check(!SceneRuntimeGate.CanRunGameplayRuntimeCached() && LevelManager.InstanceReads == 1,
            "Scene without LevelManager is rejected after one probe");
        for (int i = 0; i < 5; i++)
        {
            Time.frameCount++;
            SceneRuntimeGate.CanRunGameplayRuntimeCached();
        }
        Check(!SceneRuntimeGate.CanRunGameplayRuntimeCached() && LevelManager.InstanceReads == 1,
            "Missing LevelManager is probed at most once per second, not every frame");
        LevelManager.SetForFixture(new LevelManager());
        SceneManager.ActiveScene = new Scene { name = "Base_SceneV2" };
        SceneManager.ActiveSceneReads = 0;
        Time.frameCount = 100;
        Check(SceneRuntimeGate.CanRunGameplayRuntimeCached(), "Frame cache accepts gameplay scene");
        Check(LevelManager.InstanceReads == 1, "Cached official LevelManager field is read without the scanning getter");
        Check(SceneManager.ActiveSceneReads == 1, "First frame evaluates the active scene once");
        SceneManager.ActiveScene = new Scene { name = "MainMenu" };
        Check(SceneRuntimeGate.CanRunGameplayRuntimeCached() && SceneManager.ActiveSceneReads == 1,
            "Same frame retains its sampled gameplay decision");
        Time.frameCount++;
        Check(!SceneRuntimeGate.CanRunGameplayRuntimeCached() && SceneManager.ActiveSceneReads == 2,
            "Next frame resamples and rejects menu scene");
        SceneManager.ActiveScene = new Scene { name = "Base_SceneV2" };
        SceneLoader.IsSceneLoading = true;
        Time.frameCount++;
        Check(!SceneRuntimeGate.CanRunGameplayRuntimeCached(), "Loading gate is sampled on the new frame");
        SceneLoader.IsSceneLoading = false;
        Check(!SceneRuntimeGate.CanRunGameplayRuntimeCached(), "Loading completion waits for the next frame sample");
        Time.frameCount++;
        Check(SceneRuntimeGate.CanRunGameplayRuntimeCached(), "Gameplay resumes on the next frame");

        var playerObject = new GameObject("Player");
        var player = playerObject.AddComponent<CharacterMainControl>();
        var characterItem = playerObject.AddComponent<Item>();
        var slot = new Slot { Key = "Totem" };
        characterItem.Slots.Add(slot);
        var totem = new GameObject("FlightTotem").AddComponent<Item>();
        totem.TypeID = FlightConfig.TotemTypeIdBase;
        CharacterMainControl.Main = player;
        object originalDash = player.dashAction;
        FlightTotemEffectManager effect = FlightTotemEffectManager.Instance;
        FlightAbilityManager ability = FlightAbilityManager.Instance;
        Scene official = new Scene { name = "Base_SceneV2", path = "Assets/Scenes/Base_SceneV2.unity" };
        foreach (string path in new[] { SceneRuntimeGate.StoneOutpostResourceScenePath,
            SceneRuntimeGate.StoneOutpostResourceScenePath.ToLowerInvariant() })
        {
            SceneManager.Load(official);
            FlightTotemRuntimeModule.Configured = null;
            player.SetSlot(slot, totem);
            Check(FlightTotemRuntimeModule.Configured == totem, "每次激活应刷新本次穿戴的存量图腾");
            Check(ability.IsAbilityEnabled && player.dashAction == null, "穿上图腾应调用生产注册流程并暂存 Dash：" + path);
            Scene resource = new Scene { name = "Resource", path = path };
            SceneManager.Load(resource);
            SceneManager.Unload(resource);
            Check(!Protected(effect), "资源往返不得开启场景切换保护：" + path);
            player.SetSlot(slot, null);
            Check(!ability.IsAbilityEnabled, "资源返回后卸装必须停用真实飞行能力：" + path);
            Check(ReferenceEquals(player.dashAction, originalDash), "资源返回后卸装必须恢复原 Dash：" + path);
            // 即使旧代码未停用，下一测试也从真实 UnregisterAbility 恢复可比基线。
            UnityEngine.Object.Destroy(effect.gameObject);
            effect = FlightTotemEffectManager.Instance;
        }

        player.SetSlot(slot, totem);
        SceneManager.Unload(official);
        Check(Protected(effect), "真实关卡卸载仍启用保护");
        player.SetSlot(slot, null);
        Check(ability.IsAbilityEnabled && player.dashAction == null, "真实切图中的临时空槽不能停用能力或抢回 Dash");
        Scene resourceDuringTransition = new Scene { name = "StoneOutpost", path = SceneRuntimeGate.StoneOutpostResourceScenePath };
        SceneManager.Load(resourceDuringTransition);
        Check(Protected(effect), "真实切图期间的资源加载不得提前解除保护");
        SceneManager.Unload(resourceDuringTransition);
        Check(Protected(effect), "真实切图期间资源卸载不改保护状态");
        SceneManager.Load(official);
        Check(!Protected(effect), "真实关卡加载后应解除保护");
        effect.CheckCurrentEquipment();
        Check(!ability.IsAbilityEnabled && ReferenceEquals(player.dashAction, originalDash), "真实关卡加载后确认空槽，应停用并还原 Dash");

        foreach (string path in new[] { "Assets/SkyIsland/SkyIslandRaid.unity", "Assets/SkyIsland/SkyIslandWorld.unity",
            "Assets/Foreign/StoneOutpost.unity", "Assets/StoneOutpost/StoneOutpost.unity.extra" })
        {
            player.SetSlot(slot, totem);
            Scene foreign = new Scene { name = "SkyIslandWorld", path = path };
            SceneManager.Unload(foreign);
            Check(!SceneRuntimeGate.IsModResourceScene(foreign) && Protected(effect), "同名或仅路径前缀相同的外部 Scene 仍走真实切图保护：" + path);
            SceneManager.Load(official);
            player.SetSlot(slot, null);
            Check(ReferenceEquals(player.dashAction, originalDash), "外部 Scene 后卸装恢复：" + path);
        }
        Check(!SceneRuntimeGate.IsModResourceScene(new Scene()), "空路径不能被视作本 Mod 资源 Scene");
        player.SetSlot(slot, totem);
        Check(ability.TryExecuteAbility(), "正常输入允许启动飞行");
        InputManager.InputActived = false;
        Check(!ability.TryExecuteAbility(), "输入被界面占用时不得启动飞行");
        InputManager.InputActived = true;
        BossRushUI.Paused = true;
        Check(!ability.TryExecuteAbility(), "暂停时不得启动飞行");
        BossRushUI.Paused = false;
        Duckov.UI.View.ActiveView = new Duckov.UI.View();
        Check(!ability.TryExecuteAbility(), "官方面板打开时不得启动飞行");
        Duckov.UI.View.ActiveView = null;
        Check(ability.TryExecuteAbility(), "关闭面板后可重新启动");

        // 2026-12-24：按键状态改由绑在输入动作上的委托读，不再每帧 MethodInfo.Invoke。委托必须跟着动作对象走，
        // 动作换了或切图以后不能还读旧的；读不到时照旧走备用键。
        Input.KeyHeld = true;
        var firstAction = new FakeInputAction { Held = true, Pressed = true };
        SetInputAction(ability, firstAction);
        Check(ability.IsFlightInputHeld() && firstAction.HeldReads == 1, "按住状态读的是当前输入动作");
        firstAction.Held = false;
        Check(!ability.IsFlightInputHeld() && firstAction.HeldReads == 2, "动作读得到时以它为准，没按住不去看备用键");
        Check(IsInputPressed(ability) && firstAction.PressedReads == 1, "这一帧按下同样读当前输入动作");
        bool released;
        firstAction.Released = true;
        Check(TryReadReleased(ability, out released) && released && firstAction.ReleasedReads == 1, "这一帧松开读的也是当前输入动作");
        var secondAction = new FakeInputAction { Held = true };
        SetInputAction(ability, secondAction);
        Check(ability.IsFlightInputHeld() && secondAction.HeldReads == 1 && firstAction.HeldReads == 2, "换了动作以后读新的，旧动作不再被问");
        Check(!IsInputPressed(ability) && secondAction.PressedReads == 1 && firstAction.PressedReads == 1, "按下状态也跟着换到新动作");
        Check(TryReadReleased(ability, out released) && !released && secondAction.ReleasedReads == 1 && firstAction.ReleasedReads == 1, "松开状态也跟着换到新动作");
        ability.OnSceneChanged();
        Check(ability.IsFlightInputHeld() && secondAction.HeldReads == 1, "切图后放下旧动作：读备用键，不再问旧动作");
        Check(!TryReadReleased(ability, out released) && !released && secondAction.ReleasedReads == 1, "切图后没有动作可读：松开状态报读不到，由调用方走自己的备用检测");
        SetInputAction(ability, new object());
        Check(ability.IsFlightInputHeld(), "动作上没有这些方法时走备用键，不抛异常");
        Check(!TryReadReleased(ability, out released) && !released, "动作上没有这个方法时松开状态同样报读不到");
        Input.KeyHeld = false;
        Check(!ability.IsFlightInputHeld(), "备用键没按住就是没按住");
        SetInputAction(ability, null);
        UnityEngine.Object.Destroy(effect.gameObject);
        FlightAbilityManager.CleanupStatic();
        Check(UnityEngine.Object.FindObjectOfType<FlightAbilityManager>() == null,
            "最终清理必须销毁常驻能力管理器，确保 OnDestroy 可以退订并释放输入缓存");
        Console.WriteLine("EquipmentResourceScene: " + (failures == 0 ? "PASS" : "FAIL") +
            " (" + assertions + " assertions, " + failures + " failures)");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }
}
