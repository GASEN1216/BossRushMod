// 全 Mod 字体、缩放与模态输入租约的唯一实现。ZombieModeUIHelper 仅保留兼容转发。
using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal static partial class BossRushUIKit
    {
        private static TMP_FontAsset _cachedFont;
        private static int _modalInputLeaseCount;
        private static float _modalPreviousTimeScale = 1f;
        private static bool _modalPreviousCursorVisible;
        private static CursorLockMode _modalPreviousCursorLockState;
        private static bool _modalChangedTimeScale;

        /// <summary>还没归还的租约，供每帧补占输入（<see cref="EnforceModalInputPause"/>）。</summary>
        private static readonly List<ModalInputLease> _activeModalLeases = new List<ModalInputLease>();

        internal static bool IsModalInputPaused
        {
            get { return _modalInputLeaseCount > 0; }
        }

        /// <summary>只读诊断计数。用于跨场景清理和 F3 验收，不改变租约语义。</summary>
        internal static int ModalInputLeaseCount
        {
            get { return _modalInputLeaseCount; }
        }

        // 官方静态 DisableInput 在没有实例时直接返回，ActiveInput 却直接解引用实例。两者都取自当前 LevelManager。
        internal static InputManager CurrentInputManager
        {
            get { LevelManager level = LevelManager.Instance; return level != null ? level.InputManager : null; }
        }

        internal sealed class ModalInputLease
        {
            internal readonly GameObject InputToken;
            internal readonly string OwnerLabel;
            internal InputManager InputOwner;
            private bool active;

            internal ModalInputLease(GameObject inputToken, string ownerLabel)
            {
                InputToken = inputToken;
                OwnerLabel = string.IsNullOrEmpty(ownerLabel) ? "ZombieModeModal" : ownerLabel;
                active = true;
            }

            internal void Release()
            {
                if (!active)
                {
                    return;
                }

                active = false;
                BossRushUIKit.ReleaseModalInput(this);
            }
        }

        internal static ModalInputLease ClaimModalInput(GameObject inputToken, string ownerLabel)
        {
            ModalInputLease lease = new ModalInputLease(inputToken, ownerLabel);
            if (_modalInputLeaseCount == 0)
            {
                _modalPreviousTimeScale = Time.timeScale;
                _modalPreviousCursorVisible = Cursor.visible;
                _modalPreviousCursorLockState = Cursor.lockState;

                // 联机模态只占用本机输入；世界时钟仍由房主推进。
                _modalChangedTimeScale = !BossRushCoop.IsConnected;
                if (_modalChangedTimeScale) Time.timeScale = 0f;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }

            _modalInputLeaseCount++;
            _activeModalLeases.Add(lease);

            try
            {
                InputManager manager = CurrentInputManager;
                if (inputToken != null && manager != null)
                {
                    InputManager.DisableInput(inputToken);
                    lease.InputOwner = manager;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] " + lease.OwnerLabel + " 输入占用失败: " + e.Message);
            }

            return lease;
        }

        internal static void EnforceModalInputPause()
        {
            if (_modalInputLeaseCount <= 0)
            {
                return;
            }

            if (_modalChangedTimeScale && !BossRushCoop.IsConnected) Time.timeScale = 0f;
            else if (_modalChangedTimeScale)
            {
                Time.timeScale = _modalPreviousTimeScale;
                _modalChangedTimeScale = false;
            }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            ReassertModalInputBlocks();
        }

        /// <summary>
        /// 每帧把没归还的租约 token 补进当前官方 InputManager 的输入阻断。
        /// 官方 InputManager.UpdateCursor 每帧按「输入是否被挡」重写 Cursor.visible：只在打开那一刻挡一次的话，
        /// token 丢了（打开时还没有当前 InputManager、关卡换了 InputManager）官方就判定可以操作角色、把光标藏起来，
        /// 和上面的 Cursor.visible = true 每帧来回拉扯，玩家看到的就是模态面板开着却没有鼠标指针，
        /// 要开一下地图（官方 View）才出来（2026-11-21 玩家反馈：收藏册）。
        /// blockInputSources 是 HashSet，重复 DisableInput 幂等；记下实际挡住的 InputManager，归还时才在它身上放开。
        /// </summary>
        private static void ReassertModalInputBlocks()
        {
            InputManager manager;
            try { manager = CurrentInputManager; }
            catch (Exception) { return; }
            if (manager == null) return;
            for (int i = 0; i < _activeModalLeases.Count; i++)
            {
                ModalInputLease lease = _activeModalLeases[i];
                if (lease == null || lease.InputToken == null) continue;
                try
                {
                    InputManager.DisableInput(lease.InputToken);
                    lease.InputOwner = manager;
                }
                catch (Exception) { /* 补占失败只是光标可能被官方藏起，不阻断模态 */ }
            }
        }

        private static void ReleaseModalInput(ModalInputLease lease)
        {
            if (lease == null)
            {
                return;
            }

            try
            {
                if (lease.InputOwner != null && lease.InputOwner == CurrentInputManager && lease.InputToken != null)
                    InputManager.ActiveInput(lease.InputToken);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] " + lease.OwnerLabel + " 输入释放失败: " + e.Message);
            }

            lease.InputOwner = null;
            _activeModalLeases.Remove(lease);
            _modalInputLeaseCount = Mathf.Max(0, _modalInputLeaseCount - 1);
            if (_modalInputLeaseCount > 0)
            {
                return;
            }

            if (_modalChangedTimeScale) Time.timeScale = _modalPreviousTimeScale;
            _modalChangedTimeScale = false;
            Cursor.visible = _modalPreviousCursorVisible;
            Cursor.lockState = _modalPreviousCursorLockState;
        }

        /// <summary>
        /// 获取游戏 TMP 字体资产（带缓存），与 HealthBar 名字显示使用相同字体。
        /// </summary>
        internal static TMP_FontAsset GetGameFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            // 优先从 TMP 全局默认字体获取
            try
            {
                if (TMP_Settings.defaultFontAsset != null)
                {
                    _cachedFont = TMP_Settings.defaultFontAsset;
                    return _cachedFont;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] UIHelper TMP_Settings 读取失败: " + e.Message);
            }

            // 回退：从 HealthBar prefab 的 nameText 获取
            try
            {
                Duckov.UI.HealthBarManager manager = Duckov.UI.HealthBarManager.Instance;
                if (manager != null && manager.healthBarPrefab != null)
                {
                    FieldInfo nameTextField = BossRush.Common.Utils.ReflectionCache.GetField(
                        typeof(Duckov.UI.HealthBar),
                        "nameText",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    if (nameTextField != null)
                    {
                        TMP_Text nameText = nameTextField.GetValue(manager.healthBarPrefab) as TMP_Text;
                        if (nameText != null && nameText.font != null)
                        {
                            _cachedFont = nameText.font;
                            return _cachedFont;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] UIHelper HealthBar 字体读取失败: " + e.Message);
            }

            // 回退：从场景中任意已有的 TMP_Text 获取
            try
            {
                TMP_Text existing = UnityEngine.Object.FindObjectOfType<TMP_Text>();
                if (existing != null && existing.font != null)
                {
                    _cachedFont = existing.font;
                    return _cachedFont;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] UIHelper TMP_Text 扫描失败: " + e.Message);
            }

            // 最后回退：从已加载的资源中查找
            try
            {
                _cachedFont = ObjectCache.GetFirstTmpFont();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] UIHelper 字体资源回退失败: " + e.Message);
            }

            return _cachedFont;
        }

        /// <summary>
        /// 配置 CanvasScaler 为统一参考分辨率
        /// </summary>
        internal static void ConfigureCanvasScaler(CanvasScaler scaler)
        {
            if (scaler == null)
            {
                return;
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            // 保证参考布局在 4:3、16:10 和超宽屏上完整可见，不沿短边裁掉按钮。
            // Expand 下 matchWidthOrHeight 不参与运算，留着只会让人以为它还在生效。
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        /// <summary>
        /// 照抄另一块画布（官方 HUD）的缩放。只给贴着官方 HUD 元素画的东西用（友好 NPC 名牌克隆官方血条那行名字，
        /// 字号要和原版 NPC 一样大）；本 Mod 自己的界面一律走 <see cref="ConfigureCanvasScaler"/>。
        /// </summary>
        internal static void MatchCanvasScaler(CanvasScaler target, CanvasScaler source)
        {
            if (target == null || source == null)
            {
                return;
            }

            target.uiScaleMode = source.uiScaleMode;
            target.referenceResolution = source.referenceResolution;
            target.screenMatchMode = source.screenMatchMode;
            target.matchWidthOrHeight = source.matchWidthOrHeight;
            target.scaleFactor = source.scaleFactor;
            target.referencePixelsPerUnit = source.referencePixelsPerUnit;
        }

        internal static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        /// <summary>与 Expand 缩放一致的逻辑视口，供 Canvas 创建前的面板尺寸计算。</summary>
        internal static Vector2 GetReferenceViewportSize()
        {
            float scale = Mathf.Min(Screen.width / ReferenceResolution.x, Screen.height / ReferenceResolution.y);
            return scale > 0f ? new Vector2(Screen.width / scale, Screen.height / scale) : ReferenceResolution;
        }

    }
}
