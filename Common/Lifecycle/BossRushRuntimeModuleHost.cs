using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed class BossRushRuntimeModuleHost
    {
        private readonly List<IBossRushRuntimeModule> modules = new List<IBossRushRuntimeModule>();
        // 本布局下各模块是否运行（BossRushPacks.IsTypeEnabled，OnAwake 时定一次）。合集全为 true。
        // 未生效包的模块整段生命周期都不回调：不 Awake 也就不 OnDestroy。
        private bool[] enabled;
        private ModBehaviour owner;

        internal void Register(IBossRushRuntimeModule module)
        {
            if (module == null || modules.Contains(module))
            {
                return;
            }

            modules.Add(module);
        }

        internal void OnAwake(ModBehaviour owner)
        {
            this.owner = owner;
            enabled = new bool[modules.Count];
            for (int i = 0; i < modules.Count; i++)
            {
                IBossRushRuntimeModule module = modules[i];
                enabled[i] = module != null && BossRushPacks.IsTypeEnabled(module.GetType());
                if (!enabled[i])
                {
                    ModBehaviour.DevLog("[BossRush] 运行时模块所在的工坊包未生效，跳过: " + module.ModuleName);
                    continue;
                }

                try
                {
                    module.OnAwake(owner);
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnAwake", e);
                }
            }
        }

        internal void OnStart()
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (!IsEnabled(i)) continue;
                IBossRushRuntimeModule module = modules[i];
                try
                {
                    module.OnStart();
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnStart", e);
                }
            }
        }

        internal void OnSceneLoaded(SceneRuntimeContext context)
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (!IsEnabled(i)) continue;
                IBossRushRuntimeModule module = modules[i];
                try
                {
                    module.OnSceneLoaded(context);
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnSceneLoaded", e);
                }
            }
        }

        internal void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (!IsEnabled(i)) continue;
                IBossRushRuntimeModule module = modules[i];
                try
                {
                    module.OnUpdate(deltaTime, unscaledDeltaTime);
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnUpdate", e);
                }
            }
        }

        internal void OnLateUpdate()
        {
            for (int i = 0; i < modules.Count; i++)
            {
                if (!IsEnabled(i)) continue;
                IBossRushRuntimeModule module = modules[i];
                try
                {
                    module.OnLateUpdate();
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnLateUpdate", e);
                }
            }
        }

        internal void OnDestroy()
        {
            for (int i = modules.Count - 1; i >= 0; i--)
            {
                if (!IsEnabled(i)) continue;
                IBossRushRuntimeModule module = modules[i];
                try
                {
                    module.OnDestroy();
                }
                catch (Exception e)
                {
                    LogModuleError(module, "OnDestroy", e);
                }
            }

            owner = null;
            enabled = null;
            // 全部模块收尾之后再清包判定：收尾途中还可能查 IsOn / AssetPath。
            BossRushPacks.ResetStaticCaches();
        }

        /// <summary>OnAwake 之前（或之后才登记的模块）按生效处理，与改动前一致。</summary>
        private bool IsEnabled(int index)
        {
            return enabled == null || index >= enabled.Length || enabled[index];
        }

        private void LogModuleError(IBossRushRuntimeModule module, string lifecycle, Exception e)
        {
            string moduleName = module != null && !string.IsNullOrEmpty(module.ModuleName)
                ? module.ModuleName
                : "<unknown>";
            string message = e != null ? e.Message : string.Empty;
            // 模块生命周期异常按 模块+阶段 去重上报，避免每帧刷屏的同时保证玩家端可见
            ModBehaviour.CriticalLog(
                "runtime-module-" + moduleName + "-" + lifecycle,
                "[BossRush] [WARNING] Runtime module " + moduleName + " " + lifecycle + " failed: " + message);
        }
    }
}
