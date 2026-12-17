using System;
using System.IO;
using System.Reflection;
using Duckov.Modding;
using HarmonyLib;
using Saves;
using UnityEngine;
using GameModBehaviour = Duckov.Modding.ModBehaviour;

namespace BossRushCoop
{
    /// <summary>
    /// 独立联机版的官方入口。核心继续使用 BossRush 程序集和实际组件类型，
    /// 以保留旧档里的类型标识及私有 Unity 消息；本入口不能静态引用核心。
    /// </summary>
    public sealed class ModBehaviour : GameModBehaviour
    {
        private GameModBehaviour core;
        private bool setupAttempted;
        private bool coreDeactivateNotified;

        protected override void OnAfterSetup()
        {
            if (setupAttempted)
                throw new InvalidOperationException("BossRushCoop entry was already set up. Restart the game before reloading.");
            setupAttempted = true;

            try
            {
                if (master == null || string.IsNullOrEmpty(info.path))
                    throw new InvalidOperationException("BossRushCoop requires the official ModManager setup and package path.");

                GameModBehaviour legacy = master.GetActiveModBehaviour(new ModInfo { name = CoopModActivationGate.LegacyName });
                if (legacy != null || CoopModActivationGate.FindLoadedCore() != null)
                    throw new InvalidOperationException(CoopModActivationGate.RestartMessage);

                string corePath = Path.GetFullPath(Path.Combine(info.path, "BossRush.dll"));
                if (!File.Exists(corePath))
                    throw new FileNotFoundException("BossRushCoop core DLL is missing from its own package.", corePath);

                CoopNativeDependencyPreload.Run();

                // 先封住后续 ActivateMod，才允许载入核心或触发其 Awake。
                CoopModActivationGate.Install();
                Assembly assembly = Assembly.LoadFrom(corePath);
                CoopModActivationGate.ObserveLoadedCore();
                if (!string.Equals(assembly.GetName().Name, CoopModActivationGate.LegacyName, StringComparison.Ordinal))
                    throw new InvalidOperationException("BossRushCoop core assembly identity must remain BossRush.");
                if (!string.Equals(Path.GetFullPath(assembly.Location), corePath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("BossRushCoop resolved a core outside its own package. " + CoopModActivationGate.RestartMessage);

                Type coreType = assembly.GetType("BossRush.ModBehaviour", false);
                if (coreType == null || coreType.IsAbstract || !coreType.IsPublic || !typeof(GameModBehaviour).IsAssignableFrom(coreType))
                    throw new InvalidOperationException("The package core must contain public BossRush.ModBehaviour : Duckov.Modding.ModBehaviour.");

                // 与官方顺序相同：AddComponent 先运行核心 Awake，再交付 ModInfo。
                // 包装器和核心共用 GameObject，官方停用时会销毁两者。
                core = gameObject.AddComponent(coreType) as GameModBehaviour;
                if (core == null)
                    throw new InvalidOperationException("BossRushCoop could not create its core component.");
                core.Setup(master, info);
            }
            catch
            {
                CoopModActivationGate.ReleaseIfCoreUnloaded();
                // 官方 Setup 的异常分支不会销毁已创建的入口 GameObject。
                Destroy(gameObject);
                throw;
            }
        }

        protected override void OnBeforeDeactivate()
        {
            NotifyCoreBeforeDeactivate();
        }

        private void NotifyCoreBeforeDeactivate()
        {
            if (coreDeactivateNotified || core == null) return;
            coreDeactivateNotified = true;
            core.NotifyBeforeDeactivate();
        }

        private void OnDestroy()
        {
            try { NotifyCoreBeforeDeactivate(); }
            catch (Exception error) { Debug.LogWarning("[BossRushCoop] Core deactivation notification failed: " + error.Message); }
            core = null;
            CoopModActivationGate.ReleaseIfCoreUnloaded();
        }
    }

    /// <summary>
    /// 第三方联机模组 EscapeFromDuckovCoopMod 的网络类型依赖 LiteNetLib，由 LiteNetLibLoader 模组用
    /// Assembly.LoadFrom 载入。官方按模组列表顺序逐个激活：联机模组排在 LiteNetLibLoader 前面时，
    /// 它的网络类型永久载入失败，整局不能联网（玩家看到的是「点地图没反应、队友看不到天空岛」）。
    /// 本入口排在两者前面时，先替 LiteNetLibLoader 载入它本来就要载入的同一个文件，只提前时机，
    /// 不改变载入哪些程序集；LiteNetLibLoader 没启用或文件不在时什么都不做。
    /// </summary>
    internal static class CoopNativeDependencyPreload
    {
        private const string LoaderModName = "LiteNetLibLoader";
        private const string AssemblyName = "LiteNetLib";

        internal static void Run()
        {
            try
            {
                foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
                    if (string.Equals(loaded.GetName().Name, AssemblyName, StringComparison.OrdinalIgnoreCase)) return;
                foreach (ModInfo mod in ModManager.modInfos)
                {
                    if (!string.Equals(mod.name, LoaderModName, StringComparison.Ordinal) || string.IsNullOrEmpty(mod.path)) continue;
                    // 与官方 ShouldActivateMod 读同一个全局开关：玩家关掉了 LiteNetLibLoader 就不替它载入。
                    if (!SavesSystem.LoadGlobal<bool>("ModActive_" + mod.name, false)) return;
                    string path = Path.GetFullPath(Path.Combine(mod.path, AssemblyName + ".dll"));
                    if (!File.Exists(path)) return;
                    Assembly.LoadFrom(path);
                    Debug.Log("[BossRushCoop] Loaded LiteNetLib from LiteNetLibLoader ahead of the co-op mod.");
                    return;
                }
            }
            catch (Exception error)
            {
                // 预载失败不挡联机版启动：联机模组若因此不可用，核心会按单机运行并提示玩家调整模组顺序。
                Debug.LogWarning("[BossRushCoop] LiteNetLib preload skipped: " + error.Message);
            }
        }
    }

    /// <summary>
    /// 有意保留到进程退出的窄门：Mono 的普通 AppDomain 不能卸载已载入核心，
    /// 停用组件也不能换掉程序集或所有原有补丁。核心载入后禁止两版的任何热重载。
    /// 此门只处理激活调用，不保留 Unity owner、不订事件、不轮询；
    /// 只有核心尚未载入的启动失败才撤销安装。
    /// </summary>
    internal static class CoopModActivationGate
    {
        internal const string LegacyName = "BossRush";
        private const string EntryName = "BossRushCoop";
        private const string PatchOwner = "BossRushCoop.StandaloneActivation";
        internal const string RestartMessage =
            "BossRush 单机版与联机版只能启用一个；切换版本或重新加载前请重启游戏。 / "
            + "Enable only one BossRush edition. Restart the game before switching editions or reloading.";

        private static Harmony harmony;
        private static bool coreLoaded;

        internal static Assembly FindLoadedCore()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (string.Equals(assembly.GetName().Name, LegacyName, StringComparison.OrdinalIgnoreCase))
                    return assembly;
            return null;
        }

        internal static void ObserveLoadedCore()
        {
            if (FindLoadedCore() != null) coreLoaded = true;
        }

        internal static void Install()
        {
            if (harmony != null || coreLoaded)
                throw new InvalidOperationException(RestartMessage);

            MethodInfo target = typeof(ModManager).GetMethod("ActivateMod", BindingFlags.Public | BindingFlags.Instance,
                null, new[] { typeof(ModInfo) }, null);
            MethodInfo prefix = typeof(CoopModActivationGate).GetMethod(nameof(BeforeActivate), BindingFlags.NonPublic | BindingFlags.Static);
            if (target == null || target.ReturnType != typeof(GameModBehaviour) || prefix == null)
                throw new MissingMethodException("The official ModManager.ActivateMod(ModInfo) contract is unavailable.");

            Harmony attempt = new Harmony(PatchOwner);
            harmony = attempt;
            try
            {
                // 不加 HarmonyPatch 元数据，避免核心的全程序集扫描重复安装此门。
                attempt.Patch(target, prefix: new HarmonyMethod(prefix));
            }
            catch
            {
                ReleaseIfCoreUnloaded();
                throw;
            }
        }

        private static bool BeforeActivate(ModInfo info, ref GameModBehaviour __result)
        {
            if (!string.Equals(info.name, LegacyName, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(info.name, EntryName, StringComparison.OrdinalIgnoreCase)) return true;
            __result = null;
            Debug.LogWarning("[BossRushCoop] " + RestartMessage);
            return false;
        }

        internal static void ReleaseIfCoreUnloaded()
        {
            try
            {
                ObserveLoadedCore();
                if (coreLoaded || harmony == null) return;
                harmony.UnpatchAll(PatchOwner);
                harmony = null;
            }
            catch (Exception error)
            {
                // 无法确认已载入状态或撤销失败时保留窄门，不能放行第二个核心。
                Debug.LogWarning("[BossRushCoop] Activation guard retained: " + error.Message);
            }
        }
    }
}
