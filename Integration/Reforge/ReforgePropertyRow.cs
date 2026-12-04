using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>
    /// 重铸页的一条属性：读数值、固定与解除。
    /// 数值一律取原始值：配件的加成不归重铸管，上下限也不按它算。
    /// </summary>
    internal sealed class ReforgePropertyRow
    {
        internal Item TargetItem;
        internal string PropertyKey;
        internal PropertyType PropType;
        /// <summary>ModifierDescription / Stat / CustomData。</summary>
        internal object Source;
        internal string DisplayName;
        internal float FactoryValue;

        internal Button Button;
        /// <summary>标尺的墨迹：从中间的出厂值画到现在的值，-1 与 1 是两头。</summary>
        internal Image Gauge;
        internal float GaugeTarget;
        internal float GaugeShown;
        internal TextMeshProUGUI NameText;
        internal TextMeshProUGUI ValueText;
        /// <summary>和出厂值差多少，到头时带 Max / Min。</summary>
        internal TextMeshProUGUI ChangeText;
        /// <summary>只盯这一条时，行首的一笔朱砂。</summary>
        internal GameObject TargetMark;
        internal Button LockButton;
        internal TextMeshProUGUI LockLabel;
        internal TextMeshProUGUI LockedTag;

        private bool applyingPropertyChange;

        internal bool IsLocked
        {
            get { return PropertyLockSystem.IsPropertyLocked(TargetItem, PropertyKey, PropType); }
        }

        internal float ReadValue()
        {
            return PropType == PropertyType.Modifier ? ((ModifierDescription)Source).Value
                : PropType == PropertyType.Stat ? ((Stat)Source).BaseValue
                : ((CustomData)Source).GetFloat();
        }

        internal string ReadText()
        {
            return PropType == PropertyType.Modifier ? ItemModifierDisplayTextFormatter.GetDisplayText((ModifierDescription)Source)
                : PropType == PropertyType.Stat ? ((Stat)Source).BaseValue.ToString(StatInfoDatabase.Get(PropertyKey).DisplayFormat)
                : ((CustomData)Source).GetValueDisplayString("");
        }

        /// <summary>消耗一瓶冷淬液固定，或一瓶回火液解除：预留材料、写入并核对锁标记、提交；中途失败还原材料。</summary>
        internal bool TryChangeLockWithMaterial(bool locked, int materialTypeId)
        {
            if (applyingPropertyChange || TargetItem == null || TargetItem.Variables == null || IsLocked == locked) return false;
            applyingPropertyChange = true;
            try
            {
                SkyIslandInventoryTransaction material;
                if (!SkyIslandInventoryTransaction.TryReserve(CharacterMainControl.Main,
                    new[] { new SkyIslandIngredient(materialTypeId, 1) }, out material)) return false;
                using (material)
                {
                    bool changed = locked ? PropertyLockSystem.LockProperty(TargetItem, PropertyKey, PropType)
                        : PropertyLockSystem.UnlockProperty(TargetItem, PropertyKey, PropType);
                    // 变量已写入后的通知也可能抛错，以实际标记为准，不再反向写回已完成的结果。
                    if (!changed && IsLocked != locked) return false;
                    material.Commit();
                    return true;
                }
            }
            finally { applyingPropertyChange = false; }
        }
    }
}
