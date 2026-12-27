// ============================================================================
// CollectibleDescriptionStatus.cs - 收集品描述首行登记状态（只改展示层，不动本地化原文）
// ============================================================================
// 覆盖官方两处物品说明：
//   - 悬停浮窗 ItemHoveringUI：订阅官方公开静态事件 onSetupItem / onSetupMeta（模块 OnDestroy 退订）；
//   - 选中详情栏 ItemDetailsDisplay：后置补丁 Setup(Item)（该官方方法为 internal，字符串匹配 + 显式参数类型）。
// 文案与收藏册共用 CollectiblesLocalization.StatusLabel（[未登记] / [已登记]；[Not logged] / [Logged]）。
// 配色走官方深底语义色：未登记暖金 IntegrationUIFeedback.WarningHex，已登记柔绿 IntegrationUIFeedback.SuccessHex。
// 收藏册 500219 与非收集品 O(1) 早返；存档未就绪 / 写屏障（Data == null）时不输出虚假状态。
// ============================================================================

using System;
using System.Reflection;
using BossRush.Common.Utils;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using TMPro;

namespace BossRush
{
    internal sealed class CollectibleDescriptionStatus : IDisposable
    {
        private bool subscribed;

        internal CollectibleDescriptionStatus()
        {
            if (subscribed) return;
            ItemHoveringUI.onSetupItem += OnHoveringSetupItem;
            ItemHoveringUI.onSetupMeta += OnHoveringSetupMeta;
            subscribed = true;
        }

        public void Dispose()
        {
            if (!subscribed) return;
            ItemHoveringUI.onSetupItem -= OnHoveringSetupItem;
            ItemHoveringUI.onSetupMeta -= OnHoveringSetupMeta;
            subscribed = false;
        }

        private static void OnHoveringSetupItem(ItemHoveringUI ui, Item item)
        {
            try
            {
                if (ui == null || item == null) return;
                ApplyToHoveringUI(ui, item.TypeID);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 悬停描述状态附加失败: " + e.Message);
            }
        }

        private static void OnHoveringSetupMeta(ItemHoveringUI ui, ItemMetaData meta)
        {
            try
            {
                if (ui == null) return;
                ApplyToHoveringUI(ui, meta.id);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 悬停元数据描述状态附加失败: " + e.Message);
            }
        }

        private static void ApplyToHoveringUI(ItemHoveringUI ui, int typeId)
        {
            bool registered;
            if (!TryResolveStatus(typeId, out registered)) return;
            FieldInfo field = ReflectionCache.GetField(typeof(ItemHoveringUI), "itemDescription", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null) return;
            TextMeshProUGUI description = field.GetValue(ui) as TextMeshProUGUI;
            ApplyToText(description, registered);
        }

        internal static void ApplyToDetailsDisplay(Item item, TextMeshProUGUI description)
        {
            try
            {
                if (item == null || description == null) return;
                bool registered;
                if (!TryResolveStatus(item.TypeID, out registered)) return;
                ApplyToText(description, registered);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 详情描述状态附加失败: " + e.Message);
            }
        }

        private static bool TryResolveStatus(int typeId, out bool registered)
        {
            registered = false;
            if (!CollectibleCatalog.IsCollectible(typeId)) return false;
            CollectiblesRuntimeModule module = CollectiblesRuntimeModule.Current;
            CollectionBookData data = module != null ? module.Data : null;
            if (data == null) return false;
            registered = data.Registered.Contains(typeId);
            return true;
        }

        private static void ApplyToText(TextMeshProUGUI text, bool registered)
        {
            if (text == null) return;
            text.richText = true;
            text.text = CollectiblesLocalization.PrependStatusLine(
                text.text, registered, IntegrationUIFeedback.SuccessHex, IntegrationUIFeedback.WarningHex);
        }
    }

    [BossRushPack(BossRushPackIds.Collectibles)]
    [HarmonyPatch(typeof(ItemDetailsDisplay), "Setup", new Type[] { typeof(Item) })]
    internal static class CollectibleDescriptionDetailsPatch
    {
        [HarmonyPostfix]
        internal static void AfterSetup(Item target, TextMeshProUGUI ___description)
        {
            try
            {
                CollectibleDescriptionStatus.ApplyToDetailsDisplay(target, ___description);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 详情描述补丁失败: " + e.Message);
            }
        }
    }
}
