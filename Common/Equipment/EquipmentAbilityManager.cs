// ============================================================================
// EquipmentAbilityManager.cs - 装备能力管理器基类
// ============================================================================
// 模块说明：
//   为所有装备能力提供统一的管理器基类
//   处理能力注册、输入拦截、生命周期管理
// ============================================================================

using System;
using System.Reflection;
using UnityEngine;

namespace BossRush.Common.Equipment
{
    /// <summary>
    /// 装备能力管理器基类 - 管理装备能力的激活和输入处理
    /// </summary>
    public abstract class EquipmentAbilityManager<TConfig, TAction> : MonoBehaviour
        where TConfig : EquipmentAbilityConfig
        where TAction : EquipmentAbilityAction
    {
        // ========== 单例 ==========

        private static EquipmentAbilityManager<TConfig, TAction> _instance;

        /// <summary>
        /// 单例实例
        /// </summary>
        public static EquipmentAbilityManager<TConfig, TAction> Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<EquipmentAbilityManager<TConfig, TAction>>();
                    // 不在这里创建实例 — 抽象泛型类无法 AddComponent
                    // 具体实例由 EnsureInstance() 或 Bootstrap 创建
                }
                return _instance;
            }
        }

        // ========== 状态变量 ==========

        /// <summary>
        /// 能力是否已启用
        /// </summary>
        protected bool abilityEnabled = false;

        /// <summary>
        /// 能力动作组件
        /// </summary>
        protected TAction abilityAction = null;

        /// <summary>
        /// 目标角色
        /// </summary>
        protected CharacterMainControl targetCharacter = null;

        /// <summary>
        /// 动作所在的 GameObject
        /// </summary>
        protected GameObject actionObject = null;

        // ========== 输入拦截相关 ==========

        /// <summary>
        /// 缓存的 InputAction 对象。只经 SetInputAction 改：绑在它上面的委托要跟着一起换
        /// </summary>
        protected object cachedInputAction = null;

        /// <summary>
        /// 绑在 cachedInputAction 上的状态委托：这一帧按下、按住、这一帧松开。
        /// 能力启用时每帧都要问，直接调委托，不走 MethodInfo.Invoke（每次都把返回值装箱）
        /// </summary>
        private Func<bool> inputPressedThisFrame = null;
        private Func<bool> inputHeld = null;
        private Func<bool> inputReleasedThisFrame = null;

        /// <summary>
        /// 是否已成功缓存输入动作
        /// </summary>
        protected bool inputActionCached = false;

        // ========== 配置 ==========

        /// <summary>
        /// 获取该能力的配置对象（由子类实现）
        /// </summary>
        protected abstract TConfig GetConfig();

        /// <summary>
        /// 获取要拦截的输入动作名称（如 "Dash"）
        /// </summary>
        protected abstract string GetInputActionName();

        /// <summary>
        /// 创建能力动作实例（由子类实现）
        /// </summary>
        protected abstract TAction CreateAbilityAction();

        // ========== 公开属性 ==========

        /// <summary>
        /// 能力是否已启用
        /// </summary>
        public bool IsAbilityEnabled => abilityEnabled;

        /// <summary>
        /// 能力动作是否正在运行
        /// </summary>
        public bool IsActionRunning => abilityAction != null && abilityAction.Running;

        /// <summary>
        /// 当前绑定的目标角色
        /// </summary>
        public CharacterMainControl TargetCharacter => targetCharacter;

        // ========== 生命周期 ==========

        protected virtual void Awake()
        {
            // 确保单例唯一性
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            OnManagerInitialized();
        }

        protected virtual void Update()
        {
            if (!abilityEnabled) return;

            // 检测输入并尝试执行能力
            CheckAndInterceptInput();
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            CleanupAbilityAction();
            CleanupInputCache();
        }

        // ========== 子类钩子 ==========

        /// <summary>
        /// 管理器初始化完成时调用（子类可重写）
        /// </summary>
        protected virtual void OnManagerInitialized()
        {
            LogIfVerbose($"{GetType().Name} 初始化完成");
        }

        /// <summary>
        /// 能力激活前调用（子类可重写，返回 false 阻止激活）
        /// </summary>
        protected virtual bool OnBeforeActivate(CharacterMainControl character)
        {
            return true;
        }

        /// <summary>
        /// 能力激活后调用（子类可重写）
        /// </summary>
        protected virtual void OnAfterActivate(CharacterMainControl character)
        {
        }

        /// <summary>
        /// 能力停用后调用（子类可重写）
        /// </summary>
        protected virtual void OnAfterDeactivate()
        {
        }

        /// <summary>
        /// 尝试执行能力前调用（子类可重写，返回 false 阻止执行）
        /// </summary>
        protected virtual bool OnBeforeTryExecute()
        {
            return true;
        }

        // ========== 输入拦截 ==========

        /// <summary>
        /// 检测输入并尝试拦截执行能力
        /// </summary>
        protected virtual void CheckAndInterceptInput()
        {
            // 尝试缓存 InputAction
            if (!inputActionCached)
            {
                TryCacheInputAction();
            }

            // 检测输入是否刚刚按下
            bool inputPressed = IsInputPressed();

            if (inputPressed)
            {
                LogIfVerbose($"检测到 {GetInputActionName()} 输入，尝试执行能力...");
                bool success = TryExecuteAbility();
                LogIfVerbose($"能力执行结果: {(success ? "成功" : "失败")}");
            }
        }

        /// <summary>
        /// 尝试缓存 InputAction 引用
        /// </summary>
        protected virtual void TryCacheInputAction()
        {
            try
            {
                var inputControlType = Utils.ReflectionCache.GetType("CharacterInputControl", "TeamSoda.Duckov.Core");
                if (inputControlType == null)
                {
                    LogIfVerbose("找不到 CharacterInputControl 类型");
                    return;
                }

                var instanceProperty = Utils.ReflectionCache.GetProperty(
                    inputControlType,
                    "Instance",
                    BindingFlags.Public | BindingFlags.Static
                );
                if (instanceProperty == null)
                {
                    LogIfVerbose("找不到 CharacterInputControl.Instance 属性");
                    return;
                }

                var inputControlInstance = instanceProperty.GetValue(null);
                if (inputControlInstance == null)
                {
                    return; // 场景可能还没加载完
                }

                // 获取 inputActions 字段
                var inputActionsField = Utils.ReflectionCache.GetField(
                    inputControlType,
                    "inputActions",
                    BindingFlags.NonPublic | BindingFlags.Instance
                );
                if (inputActionsField == null)
                {
                    LogIfVerbose("找不到 inputActions 字段");
                    return;
                }

                var inputActions = inputActionsField.GetValue(inputControlInstance);
                if (inputActions == null) return;

                // 获取指定的输入字段
                var actionName = GetInputActionName();
                var actionField = Utils.ReflectionCache.GetField(
                    inputActions.GetType(),
                    actionName,
                    BindingFlags.Public | BindingFlags.Instance
                );
                if (actionField == null)
                {
                    LogIfVerbose($"找不到 {actionName} 输入字段");
                    return;
                }

                SetInputAction(actionField.GetValue(inputActions));
                if (cachedInputAction != null)
                {
                    // 缓存检测方法：绑成委托，之后每帧直接调
                    inputPressedThisFrame = Utils.ReflectionCache.BindBool(cachedInputAction, "WasPressedThisFrame");

                    if (inputPressedThisFrame != null)
                    {
                        inputActionCached = true;
                        LogIfVerbose($"成功缓存 {actionName} InputAction");
                    }
                }
            }
            catch (Exception e)
            {
                LogIfVerbose($"缓存 InputAction 失败: {e.Message}");
            }
        }

        /// <summary>
        /// 检测输入是否按下
        /// </summary>
        protected virtual bool IsInputPressed()
        {
            // 方法1：使用缓存的 InputAction
            try
            {
                bool pressed;
                if (TryReadInput(ref inputPressedThisFrame, "WasPressedThisFrame", out pressed))
                {
                    return pressed;
                }
            }
            catch
            {
                // 继续尝试备用方法
            }

            // 方法2：备用键盘检测（子类可重写）
            return IsInputPressedFallback();
        }

        /// <summary>
        /// 缓存的输入动作现在是否按住（InputAction.IsPressed）。没有动作或问不到时返回 false，调用方走自己的备用检测
        /// </summary>
        protected bool TryReadInputHeld(out bool held)
        {
            return TryReadInput(ref inputHeld, "IsPressed", out held);
        }

        /// <summary>
        /// 缓存的输入动作是否在这一帧松开（WasReleasedThisFrame）。没有动作或问不到时返回 false，调用方走自己的备用检测
        /// </summary>
        protected bool TryReadInputReleasedThisFrame(out bool released)
        {
            return TryReadInput(ref inputReleasedThisFrame, "WasReleasedThisFrame", out released);
        }

        /// <summary>
        /// 在缓存的输入动作上问一个「无参、返回 bool」的状态。委托按需绑一次，之后直接调
        /// </summary>
        private bool TryReadInput(ref Func<bool> bound, string methodName, out bool value)
        {
            value = false;
            if (cachedInputAction == null) return false;

            if (bound == null)
            {
                bound = Utils.ReflectionCache.BindBool(cachedInputAction, methodName);
                if (bound == null) return false;
            }

            value = bound();
            return true;
        }

        /// <summary>
        /// 换掉缓存的输入动作，绑在旧动作上的委托一起放下：切图后旧动作可能作废，委托不能还指着它
        /// </summary>
        private void SetInputAction(object action)
        {
            cachedInputAction = action;
            inputPressedThisFrame = null;
            inputHeld = null;
            inputReleasedThisFrame = null;
        }

        /// <summary>
        /// 备用输入检测方法（子类可重写）
        /// </summary>
        protected virtual bool IsInputPressedFallback()
        {
            // 默认检测 Space 键（通常是 dash）
            return Input.GetKeyDown(KeyCode.Space);
        }

        // ========== 公开方法 ==========

        /// <summary>
        /// 注册能力到指定角色
        /// </summary>
        /// <param name="character">目标角色</param>
        public virtual void RegisterAbility(CharacterMainControl character)
        {
            if (character == null)
            {
                LogIfVerbose("RegisterAbility: character is null");
                return;
            }

            // 如果已经注册到同一个角色，跳过
            if (abilityEnabled && targetCharacter == character)
            {
                LogIfVerbose("能力已注册到该角色");
                return;
            }

            // 清理之前的能力动作
            CleanupAbilityAction();

            // 设置目标角色
            targetCharacter = character;

            // 检查是否可以激活
            if (!OnBeforeActivate(character))
            {
                LogIfVerbose("能力激活被阻止");
                return;
            }

            // 创建能力动作
            SetupAbilityAction();

            // 启用能力
            abilityEnabled = true;

            OnAfterActivate(character);
            LogIfVerbose($"能力已注册到角色: {character.name}");
        }

        /// <summary>
        /// 注销能力
        /// </summary>
        public virtual void UnregisterAbility()
        {
            if (!abilityEnabled) return;

            abilityEnabled = false;
            CleanupAbilityAction();
            targetCharacter = null;

            OnAfterDeactivate();
            LogIfVerbose("能力已注销");
        }

        /// <summary>
        /// 尝试执行能力
        /// </summary>
        /// <returns>是否成功执行</returns>
        public virtual bool TryExecuteAbility()
        {
            if (!abilityEnabled) return false;
            if (!OnBeforeTryExecute()) return false;
            if (abilityAction == null)
            {
                LogIfVerbose("TryExecuteAbility: abilityAction is null");
                return false;
            }
            if (targetCharacter == null)
            {
                LogIfVerbose("TryExecuteAbility: targetCharacter is null");
                return false;
            }

            if (abilityAction.characterController != targetCharacter)
            {
                abilityAction.characterController = targetCharacter;
            }

            if (!abilityAction.IsReady())
            {
                return false;
            }

            bool success = targetCharacter.StartAction(abilityAction);
            if (success)
            {
                LogIfVerbose("能力动作已启动");
            }

            return success;
        }

        /// <summary>
        /// 场景切换时重置
        /// </summary>
        public virtual void OnSceneChanged()
        {
            // 场景切换后 InputAction 可能失效，需要重新缓存
            SetInputAction(null);
            inputActionCached = false;

            if (!abilityEnabled)
            {
                LogIfVerbose("场景切换，但能力未启用，跳过");
                return;
            }

            LogIfVerbose("场景切换，保留角色引用并重建动作");

            // 清理旧的动作
            CleanupAbilityAction();

            // 主动重建能力动作（修复：不再等待 RebindToCharacter，避免角色引用相同时无法重建）
            if (targetCharacter != null)
            {
                SetupAbilityAction();
                LogIfVerbose("场景切换后已主动重建能力动作");
            }
        }

        /// <summary>
        /// 重新绑定到新场景的角色
        /// </summary>
        /// <param name="character">新场景的角色</param>
        public virtual void RebindToCharacter(CharacterMainControl character)
        {
            if (character == null)
            {
                LogIfVerbose("RebindToCharacter: character is null");
                return;
            }

            if (!abilityEnabled)
            {
                LogIfVerbose("RebindToCharacter: 能力未启用");
                return;
            }

            LogIfVerbose($"RebindToCharacter: 重新绑定到角色 {character.name}");

            CleanupAbilityAction();

            targetCharacter = character;
            SetupAbilityAction();

            LogIfVerbose("RebindToCharacter: 重新绑定完成");
        }

        // ========== 内部方法 ==========

        /// <summary>
        /// 设置能力动作
        /// </summary>
        protected virtual void SetupAbilityAction()
        {
            if (targetCharacter == null) return;

            // 创建动作 GameObject
            actionObject = new GameObject($"Action_{typeof(TAction).Name}");
            actionObject.transform.position = targetCharacter.transform.position;
            actionObject.transform.SetParent(transform);

            // 添加动作组件
            abilityAction = CreateAbilityAction();

            if (abilityAction != null)
            {
                abilityAction.characterController = targetCharacter;
            }

            LogIfVerbose("能力动作组件已创建");
        }

        /// <summary>
        /// 清理能力动作
        /// </summary>
        protected virtual void CleanupAbilityAction()
        {
            if (abilityAction != null)
            {
                abilityAction.ResetState();
                if (abilityAction.Running)
                {
                    abilityAction.StopAction();
                }
                abilityAction = null;
            }

            if (actionObject != null)
            {
                Destroy(actionObject);
                actionObject = null;
            }
        }

        /// <summary>
        /// 清理输入缓存
        /// </summary>
        protected void CleanupInputCache()
        {
            SetInputAction(null);
            inputActionCached = false;
        }

        /// <summary>
        /// 输出日志
        /// </summary>
        protected void LogIfVerbose(string message)
        {
            var config = GetConfig();
            ModBehaviour.DevLog($"{config.LogPrefix} {message}");
        }

        // ========== 静态方法 ==========

        /// <summary>
        /// 确保管理器实例存在
        /// </summary>
        public static void EnsureInstance()
        {
            // 不再通过 Instance 属性创建 — 抽象泛型类无法 AddComponent
            // 具体实例由各自的 Bootstrap 手动创建
            // 例如：FenHuangHalberdBootstrap 创建 FenHuangHalberdAbilityManager
            var _ = Instance; // 仅检查是否已存在
        }

        /// <summary>
        /// 清理静态实例
        /// </summary>
        public static void CleanupStatic()
        {
            // 部分旧子类维护自己的单例并覆盖 Awake；经只读查找仍能取得真实 owner。
            var manager = Instance;
            if (manager != null)
            {
                _instance = null;
                manager.UnregisterAbility();
                Destroy(manager.gameObject);
            }
        }
    }
}
