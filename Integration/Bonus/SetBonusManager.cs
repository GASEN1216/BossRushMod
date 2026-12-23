// ============================================================================
// SetBonusManager.cs - 套装效果统一管理器
// ============================================================================
// 模块说明：
//   统一管理所有套装（冰霜套、雷霆套）的检测与激活/停用生命周期。
//   挂载到 OnMainCharacterSlotContentChangedEvent 事件，
//   在装备槽变化时检测套装状态。
//
// 设计原则：
//   - 与 DragonSetBonus 并行运行，互不干扰
//   - 套装之间天然互斥（同时只能穿一套头盔+护甲）
//   - 使用 TypeID 匹配，比名称匹配更可靠
// ============================================================================

using System;
using System.Reflection;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace BossRush
{
    /// <summary>
    /// 套装效果统一管理器 - 检测装备变化并分发到各套装效果模块
    /// </summary>
    internal partial class SetBonusRuntimeModule
    {
        #region 套装管理器配置

        // 套装的头甲认法在套装注册表（Integration/Bestiary/GearSetRegistry.cs）：冰霜 / 雷霆按 TypeID（编号取 FrostThunderSetConfig），
        // 百兽志 18 套按段算；本文件只按注册表的结果分派激活 / 停用。

        // 百兽志两件套的常驻属性（脱套、进图重建、停用全部套装时摘掉）
        private readonly BestiaryGearSetEffects bestiarySetEffects = new BestiaryGearSetEffects();
        private readonly MoonsquallSet moonsquall = new MoonsquallSet();

        // 套装管理器状态
        private bool setBonusEventRegistered = false;
        private bool setBonusLevelEventRegistered = false;

        #endregion

        #region 事件注册

        /// <summary>
        /// 注册套装管理器事件（在 Integration 初始化时调用）
        /// </summary>
        internal void RegisterSetBonusEvents()
        {
            if (setBonusEventRegistered && setBonusLevelEventRegistered) return;

            try
            {
                // 复用 DragonSetBonus 已缓存的 FieldInfo
                if (!setBonusEventRegistered)
                {
                    FieldInfo eventField = GetCachedSlotChangedEventField();

                    if (eventField != null)
                    {
                        var currentDelegate = eventField.GetValue(null) as Delegate;
                        var newDelegate = Delegate.Combine(currentDelegate,
                            new Action<CharacterMainControl, Slot>(OnSlotChangedForSetBonus));
                        eventField.SetValue(null, newDelegate);

                        setBonusEventRegistered = true;
                        DevLog("[SetBonus] 已注册装备槽变化事件");
                    }
                    else
                    {
                        DevLog("[SetBonus] 未找到 OnMainCharacterSlotContentChangedEvent 字段");
                    }
                }

                // 订阅场景加载事件，处理已穿戴装备进入游戏的情况
                if (!setBonusLevelEventRegistered)
                {
                    LevelManager.OnAfterLevelInitialized += OnLevelInitializedCheckSetBonus;
                    setBonusLevelEventRegistered = true;
                    DevLog("[SetBonus] 已注册场景加载事件");
                }
            }
            catch (Exception e)
            {
                DevLog("[SetBonus] 注册事件失败: " + e.Message);
            }
        }

        /// <summary>
        /// 取消注册套装管理器事件（在 Integration 销毁时调用）
        /// </summary>
        internal void UnregisterSetBonusEvents()
        {
            try
            {
                if (setBonusEventRegistered)
                {
                    FieldInfo eventField = GetCachedSlotChangedEventField();

                    if (eventField != null)
                    {
                        var currentDelegate = eventField.GetValue(null) as Delegate;
                        var newDelegate = Delegate.Remove(currentDelegate,
                            new Action<CharacterMainControl, Slot>(OnSlotChangedForSetBonus));
                        eventField.SetValue(null, newDelegate);
                    }

                    setBonusEventRegistered = false;
                    DevLog("[SetBonus] 已取消注册装备槽变化事件");
                }

                if (setBonusLevelEventRegistered)
                {
                    LevelManager.OnAfterLevelInitialized -= OnLevelInitializedCheckSetBonus;
                    setBonusLevelEventRegistered = false;
                    DevLog("[SetBonus] 已取消注册场景加载事件");
                }
            }
            catch (Exception e)
            {
                DevLog("[SetBonus] 取消注册事件失败: " + e.Message);
            }

            // 停用所有套装效果
            DeactivateFrostSetBonus();
            DeactivateThunderSetBonus();
            bestiarySetEffects.Clear();
            moonsquall.Clear();
        }

        #endregion

        #region 套装检测

        /// <summary>
        /// 每帧：百兽志两件套的条件效果（不奔跑、站定、挨打后、涉水、暴风天、下落减速；PC3）。没穿齐时第一句 O(1) 返回（§4.12）。
        /// </summary>
        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            bestiarySetEffects.Frame(Time.time);
            moonsquall.Frame(deltaTime);
        }

        /// <summary>
        /// 场景加载完成后检测套装状态
        /// </summary>
        private void OnLevelInitializedCheckSetBonus()
        {
            try
            {
                DevLog("[SetBonus] 场景加载完成，检测套装状态...");
                // 官方每次进图都重建主角与 CharacterItem：挂在旧 Item 上的抗性 Modifier、挂在旧角色上的
                // 眼光/霜雾都已随之作废，而 frostSetActive / thunderSetActive 仍为 true，单纯重查不会翻转。
                // 先停用再重查，Modifier / 事件 / 视觉一次全部重建；announce=false 避免每图刷横幅。
                DeactivateFrostSetBonus();
                DeactivateThunderSetBonus();
                bestiarySetEffects.Clear();
                moonsquall.Clear();
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null)
                {
                    CheckSetBonusStatus(main, false);
                }
            }
            catch (Exception e)
            {
                DevLog("[SetBonus] OnLevelInitializedCheckSetBonus 出错: " + e.Message);
            }
        }

        /// <summary>
        /// 装备槽变化回调
        /// </summary>
        private void OnSlotChangedForSetBonus(CharacterMainControl character, Slot slot)
        {
            if (character == null || slot == null) return;

            // 只关心护甲槽和头盔槽
            string slotKey = slot.Key;
            if (slotKey != ARMOR_SLOT_NAME && slotKey != HELMET_SLOT_NAME) return;

            CheckSetBonusStatus(character);
        }

        /// <summary>
        /// 检测所有套装状态
        /// </summary>
        /// <param name="announce">激活时是否弹横幅；场景重载后的静默重建传 false</param>
        private void CheckSetBonusStatus(CharacterMainControl character, bool announce = true)
        {
            try
            {
                if (character == null || character.CharacterItem == null)
                {
                    // 角色无效，停用所有套装
                    if (frostSetActive) DeactivateFrostSetBonus();
                    if (thunderSetActive) DeactivateThunderSetBonus();
                    bestiarySetEffects.Clear();
                    moonsquall.Clear();
                    return;
                }

                // 获取当前装备的 TypeID
                Item helmetItem = character.GetHelmatItem();
                Item armorItem = character.GetArmorItem();

                int helmetId = helmetItem != null ? helmetItem.TypeID : 0;
                int armorId = armorItem != null ? armorItem.TypeID : 0;

                // 冰霜套检测
                bool newFrostSet = GearSetRegistry.IsWorn(GearSetRegistry.Frost, helmetId, armorId);
                if (newFrostSet != frostSetActive)
                {
                    if (newFrostSet)
                    {
                        ActivateFrostSetBonus(character, announce);
                    }
                    else
                    {
                        DeactivateFrostSetBonus();
                    }
                }

                // 雷霆套检测
                bool newThunderSet = GearSetRegistry.IsWorn(GearSetRegistry.Thunder, helmetId, armorId);
                if (newThunderSet != thunderSetActive)
                {
                    if (newThunderSet)
                    {
                        ActivateThunderSetBonus(character, announce);
                    }
                    else
                    {
                        DeactivateThunderSetBonus();
                    }
                }

                // 百兽志套装：同群系、同为本体或同为岚染的头甲成套，挂常驻属性
                bestiarySetEffects.Refresh(character.CharacterItem, helmetId, armorId);
                // 月岚套：穿齐才订阅受伤、才亮胸口的月亮
                moonsquall.Refresh(character, GearSetRegistry.IsWorn(GearSetRegistry.Moonsquall, helmetId, armorId));
            }
            catch (Exception e)
            {
                DevLog("[SetBonus] CheckSetBonusStatus 出错: " + e.Message);
            }
        }

        #endregion
    }
}
