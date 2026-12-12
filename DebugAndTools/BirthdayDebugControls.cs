#if BOSSRUSH_DEV
// ============================================================================
// BirthdayDebugControls.cs - F3「NPC/剧情」页的生日活动区（只在 Dev 构建里存在）
// ============================================================================
// 2026-12-09：12 月生日活动的人工测试捷径，不用等到 12-16。
// - 当成活动周：只改内存（BirthdayCalendar.DevForceFestival），模块销毁时还原；
//   打开后礼包季、许愿台寿灯与【生日】标记、NPC 见闻、伙伴叼蛋糕都按活动周走。
// - 重置今年的礼包 / 伙伴蛋糕：写存档，只许专用测试档、在基地；重置礼包后重进基地会再发一份。
// - 给 3 瓶随机传送药剂：直接进背包，放不下进仓库。
// 宿主 ModBehaviour 的 partial 预算已满，这里自建面板，由 CampaignPetNestDebugControls.Build 挂上。
// ============================================================================

using System;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal static class BirthdayDebugControls
    {
        internal static void Build(Transform parent, ModBehaviour host, Action<string, bool> report)
        {
            GameObject panel = new GameObject("BirthdayDebugControls", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = BossRushHudColors.SurfaceRaised;
            BossRushUI.ApplyPanelSkin(panel.GetComponent<Image>(), 10);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 8;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(panel.transform, L10n.T("12 月生日活动", "December birthday event"), 24, 38);
            Label(panel.transform,
                L10n.T("「当成活动周」只影响这次运行；重置礼包 / 伙伴蛋糕会写存档，只限专用测试档、在基地用，重进基地再发。",
                    "\"Treat as event week\" only affects this session. Resetting the parcel / pet cake writes the save: test save only, at base; re-enter base to get it again."),
                18, 64);
            Button(panel.transform, L10n.T("当成活动周：开 / 关", "Treat as event week: on / off"), BossRushHudColors.SurfaceRaised, () =>
            {
                BirthdayCalendar.DevForceFestival = !BirthdayCalendar.DevForceFestival;
                Debug.Log("[Birthday] F3_FORCE_FESTIVAL=" + BirthdayCalendar.DevForceFestival);
                report(BirthdayCalendar.DevForceFestival
                    ? L10n.T("已当成活动周（许愿台重开后生效）", "Event week on (reopen the wish altar to see it)")
                    : L10n.T("已恢复按本机日期", "Back to the real date"), false);
            });
            Button(panel.transform, L10n.T("重置今年的礼包", "Reset this year's parcel"), BossRushHudColors.SurfaceRaised,
                () => ResetKey(host, report, BirthdayCalendar.GiftKey(BirthdayCalendar.CurrentYear)));
            Button(panel.transform, L10n.T("重置今年的伙伴蛋糕", "Reset this year's pet cake"), BossRushHudColors.SurfaceRaised,
                () => ResetKey(host, report, BirthdayCalendar.PetCakeKey(BirthdayCalendar.CurrentYear)));
            Button(panel.transform, L10n.T("给 3 瓶随机传送药剂", "Give 3 Random Teleport Potions"), BossRushHudColors.SurfaceRaised, () => GivePotions(report));
        }

        private static void ResetKey(ModBehaviour host, Action<string, bool> report, string key)
        {
            string reason;
            if (!F3GameplayValidationRunner.CanRunManualProgression(host, out reason)) { report(reason, true); return; }
            try
            {
                Saves.SavesSystem.Save<bool>(key, false);
                // 重置今年的礼包时连「已送到第几件」一起清，不然重领只会接着送剩下的。
                if (key == BirthdayCalendar.GiftKey(BirthdayCalendar.CurrentYear)) Saves.SavesSystem.Save<int>(BirthdayCalendar.GiftProgressKey(BirthdayCalendar.CurrentYear), 0);
                Debug.Log("[Birthday] F3_RESET key=" + key);
                report(L10n.T("已重置：", "Reset: ") + key, false);
            }
            catch (Exception e)
            {
                report(L10n.T("失败：", "Failed: ") + e.Message, true);
            }
        }

        private static void GivePotions(Action<string, bool> report)
        {
            Item item = null;
            try
            {
                item = ItemAssetsCollection.InstantiateSync(BossRushItemIds.RandomTeleportPotion);
                if (item == null || item.TypeID != BossRushItemIds.RandomTeleportPotion)
                {
                    report(L10n.T("物品实例化失败", "Failed to create the item"), true);
                    return;
                }
                item.StackCount = 3;
                if (!ItemUtilities.SendToPlayerCharacterInventory(item, false)) ItemUtilities.SendToPlayerStorage(item, false);
                item = null;
                report(L10n.T("已给 3 瓶", "Gave 3"), false);
            }
            catch (Exception e)
            {
                report(L10n.T("失败：", "Failed: ") + e.Message, true);
            }
            finally
            {
                if (item != null && item.InInventory == null && item.gameObject != null) UnityEngine.Object.Destroy(item.gameObject);
            }
        }

        private static void Button(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            GameObject child = new GameObject("BirthdayDebugButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            BossRushUI.ApplyPanelSkin(image, 8);
            child.GetComponent<LayoutElement>().preferredHeight = 44;
            child.GetComponent<Button>().targetGraphic = image;
            child.GetComponent<Button>().onClick.AddListener(onClick);
            TextMeshProUGUI text = Label(child.transform, label, 18, 44);
            text.color = BossRushUI.GetButtonTextColor(image.color);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8, 0);
            text.rectTransform.offsetMax = new Vector2(-8, 0);
        }

        private static TextMeshProUGUI Label(Transform parent, string value, int size, float height)
        {
            GameObject child = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            BossRushUI.ApplyGameFont(text);
            text.text = value;
            text.fontSize = size;
            text.color = BossRushHudColors.TextPrimary;
            text.raycastTarget = false;
            child.GetComponent<LayoutElement>().preferredHeight = height;
            return text;
        }
    }
}
#endif
