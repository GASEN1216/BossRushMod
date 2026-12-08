using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal static class SkyIslandControls
    {
        /// <summary>三个按钮共用同一句「先进岛」提示，中英各写一遍容易漂。</summary>
        private static string EnterFirst
        { get { return L10n.T("先进天空岛再用", "Enter the Sky Islands first"); } }

        internal static void Build(Transform parent, ModBehaviour host, Action closeMenu, Action<string, bool> report)
        {
            GameObject panel = new GameObject("SkyIslandControls", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            Image background = panel.GetComponent<Image>();
            background.color = BossRushHudColors.SurfaceRaised;
            BossRushUI.ApplyPanelSkin(background, 10, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(background, 10, BossRushUISkinPart.Card, BossRushHudColors.Stroke);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 8;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(panel.transform, L10n.T("天空岛 · 晴岚群岛", "Sky Islands · Qinglan Archipelago"), 24, 34);
            // 撤离点由 SkyIslandExtractionRings 画出贴地圆环，半径等于 SkyIslandSession.ExtractionRadius。
            // 颜色写实际色：码头用 BossRushHudColors.Accent（青绿），其余三处用 SuccessText（薄荷绿）。
            // 布局 v2：悬根林 / 残星工坊广场随各自航标点亮出现，钟庭在两端航标都亮之后出现（与撤离判定同一事实源 *ExitIfUnlocked）。
            // 以前写的「蓝环」与画出来的颜色对不上，照着找的人会以为环没刷出来。
            Label(panel.transform, L10n.T("从基地的船点出发。岛上按地图键看全岛；站进码头的青色环停 3 秒就能返航。修好风标或星灯，悬根林或残星工坊广场会出现绿环；两端航标都亮了，归航钟庭的绿环也能用。",
                "Leave from the boat at base. Press the map key on the island to see all of it; stand in the teal ring at the dock for 3 seconds to head back. Fixing the wind beacon or the star lamp opens a green ring on the Hanging Root Wood or Fallen Star Workshop plaza; once both beacons are lit, the green ring at the Homecoming Bell Court works too."), 17, 66);
            Button(panel.transform, L10n.T("从基地前往天空岛", "Depart base for Sky Islands"), BossRushHudColors.Success, delegate
            {
                string reason;
                if (!SkyIslandSession.CanEnter(host, out reason)) { report(reason, true); return; }
                closeMenu();
                RaidTierSelectionUI.ShowModal(
                    SkyIslandSceneReferenceBridge.SceneId,
                    L10n.T("天空岛", "Sky Islands"),
                    () => SkyIslandSession.Enter(host, report));
            });
            Button(panel.transform, L10n.T("打开天空岛地图", "Open the Sky Islands map"), BossRushHudColors.Accent, delegate
            {
                SkyIslandSession session = host.GetComponent<SkyIslandSession>();
                if (session == null) { report(EnterFirst, true); return; }
                closeMenu(); session.OpenMap();
            });
            SkyIslandSession currentSession = host.GetComponent<SkyIslandSession>();
            string lightName = currentSession == null ? L10n.T("晴昼", "Daylight") : currentSession.LightingPresetName;
            Button lightButton = Button(panel.transform, L10n.T("光色：", "Lighting: ") + lightName +
                L10n.T(" · 点击切换", " · Cycle preset"), BossRushHudColors.Accent, delegate
            {
                SkyIslandSession session = host.GetComponent<SkyIslandSession>();
                if (session == null || !session.CanChangeLighting)
                { report(L10n.T("岛上还在准备，稍等一下", "The Sky Islands are still getting ready"), true); return; }
                closeMenu(); session.CycleLighting();
            });
            lightButton.interactable = currentSession != null && currentSession.CanChangeLighting;
#if BOSSRUSH_DEV
            // 开发构建：强制夜里，验收云蚋与夜风用。只改本 Mod 读到的钟点（SkyIslandLighting.ClockHours），不拨官方时钟——时钟随存档保存。
            Button(panel.transform, L10n.T("强制夜里：", "Force night: ") + (SkyIslandNight.DevForceNight ? L10n.T("开", "on") : L10n.T("关", "off")) +
                L10n.T(" · 点击切换", " · toggle"), BossRushHudColors.Warning, delegate
            {
                SkyIslandNight.DevForceNight = !SkyIslandNight.DevForceNight;
                report(SkyIslandNight.DevForceNight ? L10n.T("已强制夜里（只改本 Mod 读数）", "Night forced (mod reading only)")
                    : L10n.T("已恢复官方时钟", "Back to the official clock"), false);
                closeMenu();
            });
#endif
            GameObject row = new GameObject("Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(panel.transform, false);
            row.GetComponent<HorizontalLayoutGroup>().spacing = 8;
            row.AddComponent<LayoutElement>().preferredHeight = 44;
            Button(row.transform, L10n.T("巡览下一地标", "Visit next landmark"), BossRushHudColors.Accent, delegate
            {
                SkyIslandSession session = host.GetComponent<SkyIslandSession>();
                if (session == null) { report(EnterFirst, true); return; }
                closeMenu(); session.VisitNextLandmark();
            });
            Button(row.transform, L10n.T("本区测试敌人", "Local test enemy"), BossRushHudColors.Warning, delegate
            {
                SkyIslandSession session = host.GetComponent<SkyIslandSession>();
                if (session == null) { report(EnterFirst, true); return; }
                closeMenu(); session.SpawnEnemy();
            });
            Button(row.transform, L10n.T("立即返回基地", "Return to base"), BossRushHudColors.Danger, delegate
            {
                SkyIslandSession session = host.GetComponent<SkyIslandSession>();
                if (session == null)
                { report(L10n.T("现在不在天空岛上", "You are not on the Sky Islands right now"), false); return; }
                closeMenu(); session.Close(true, "manual_return");
            });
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
            // 只给下限、不钉死高度：LayoutElement 的布局优先级高于 TMP，钉死 preferredHeight 会让
            // 纵向布局永远取这个数，长说明（尤其英文）折行后多出来的行直接画到下面的按钮上。
            child.GetComponent<LayoutElement>().minHeight = height;
            return text;
        }

        private static Button Button(Transform parent, string label, Color color, Action action)
        {
            GameObject child = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            BossRushUI.ApplyPanelSkin(image, 8);
            child.GetComponent<LayoutElement>().flexibleWidth = 1;
            child.GetComponent<LayoutElement>().preferredHeight = 44;
            child.GetComponent<Button>().targetGraphic = image;
            child.GetComponent<Button>().onClick.AddListener(() => action());
            TextMeshProUGUI text = Label(child.transform, label, 18, 44);
            // 按钮标签必须按底色挑字色，不能一律白字。实算：白字压在 Accent(0.20,0.72,0.67) 上
            // 只有 **2.23:1**、Success 4.15:1、Warning 4.34:1，三个都过不了正文 4.5:1；
            // 而 GetButtonTextColor 正是为此写的（亮底给深字 TextOnAccent，Accent 上是 7.93:1）。
            // 这里绕开它是本文件独有的疏漏，共享库里的 CreateButton 一直走的是它。
            text.color = BossRushUI.GetButtonTextColor(color);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(6, 0);
            text.rectTransform.offsetMax = new Vector2(-6, 0);
            return child.GetComponent<Button>();
        }
    }
}
