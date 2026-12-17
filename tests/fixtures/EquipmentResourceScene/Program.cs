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
            player.SetSlot(slot, totem);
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
        UnityEngine.Object.Destroy(effect.gameObject);
        FlightAbilityManager.CleanupStatic();
        Check(UnityEngine.Object.FindObjectOfType<FlightAbilityManager>() == null,
            "最终清理必须销毁常驻能力管理器，确保 OnDestroy 可以退订并释放输入缓存");
        Console.WriteLine("EquipmentResourceScene: " + (failures == 0 ? "PASS" : "FAIL") +
            " (" + assertions + " assertions, " + failures + " failures)");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }
}
