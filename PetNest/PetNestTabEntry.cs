// ============================================================================
// PetNestTabEntry.cs - 官方 Tab 菜单里的「伙伴」页签
// ============================================================================
// owner 2026-12-03：「不想交互按键这么多」。崽身上只留「背包」一项，看状态、喂食、换行动方式都从这里进：
// 按 Tab、点爪印，局内局外都一样。
// 做法照 AffinityTabInjector：页签栏随官方 View 打开时复制一颗「笔记」按钮，换图标、换点击事件。
// 有崽才显示；按名字判重，官方画布随关卡重建后再挂一次。只在官方页面打开那一刻跑一次，不占每帧开销。
// ============================================================================

using System;
using System.Reflection;
using Duckov.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BossRush
{
    internal static class PetNestTabEntry
    {
        private const string ButtonName = "BossRush_PetNestTabButton";
        private const string TemplateButtonName = "NoteIndexButton";
        private const int IconSize = 96;

        private static bool _installed;
        private static Sprite _paw;

        internal static void Install()
        {
            if (_installed) return;
            ManagedUIElement.onOpen += OnManagedUIElementOpen;
            _installed = true;
        }

        internal static void Uninstall()
        {
            if (_installed) ManagedUIElement.onOpen -= OnManagedUIElementOpen;
            _installed = false;
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            Uninstall();
            if (_paw != null)
            {
                UnityEngine.Object.Destroy(_paw.texture);
                UnityEngine.Object.Destroy(_paw);
            }
            _paw = null;
        }

        private static void OnManagedUIElementOpen(ManagedUIElement element)
        {
            View view = element as View;
            if (view == null) return;
            try
            {
                Transform parent = view.transform.parent;
                Transform tabs = parent != null ? parent.parent : null;
                if (tabs == null || tabs.GetComponent<ViewTabs>() == null) return;
                Transform buttons = tabs.Find("ViewButtons");
                if (buttons == null) return;
                Transform entry = buttons.Find(ButtonName);
                bool visible = PetNestUIBridge.IsPetNestUsable() && PetNestService.PetCount > 0;
                if (entry == null)
                {
                    if (visible) CreateButton(buttons);
                }
                else if (entry.gameObject.activeSelf != visible)
                {
                    entry.gameObject.SetActive(visible);
                    LayoutRebuilder.MarkLayoutForRebuild(buttons as RectTransform);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] [WARNING] 挂伙伴页签失败: " + e.Message);
            }
        }

        /// <summary>要复制的官方「笔记」按钮；少了哪个零件都当没有。</summary>
        private static Transform FindTemplate(Transform buttons, out FieldInfo typeName)
        {
            typeName = typeof(ViewTabDisplayEntry).GetField("viewTypeName", BindingFlags.NonPublic | BindingFlags.Instance);
            Transform template = buttons != null ? buttons.Find(TemplateButtonName) : null;
            return template != null && typeName != null && template.GetComponent<GenericButton>() != null
                && template.GetComponent<ViewTabDisplayEntry>() != null ? template : null;
        }

#if BOSSRUSH_DEV
        /// <summary>F3：官方菜单里那颗模板按钮还找得到，图标节点也在。只读。</summary>
        internal static bool ValidationTemplate(out string metrics, out string reason)
        {
            reason = "view_tabs_missing";
            metrics = "installed=" + _installed;
            foreach (ViewTabs tabs in Resources.FindObjectsOfTypeAll<ViewTabs>())
            {
                if (tabs == null || !tabs.gameObject.scene.IsValid()) continue;
                FieldInfo typeName;
                Transform template = FindTemplate(tabs.transform.Find("ViewButtons"), out typeName);
                Transform icon = template != null ? template.Find("Icon") : null;
                metrics += ",template=" + (template != null) + ",icon=" + (icon != null && icon.GetComponent<Image>() != null);
                reason = template == null ? "template_missing" : icon == null || icon.GetComponent<Image>() == null ? "icon_missing" : null;
                break;
            }
            if (reason == null && !_installed) reason = "tab_entry_not_installed";
            return reason == null;
        }
#endif

        private static void CreateButton(Transform buttons)
        {
            FieldInfo typeName;
            Transform template = FindTemplate(buttons, out typeName);
            if (template == null)
            {
                ModBehaviour.DevLog("[PetNest] [WARNING] 官方页签模板不在或结构变了，跳过伙伴页签");
                return;
            }
            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, buttons, false);
            clone.name = ButtonName;
            clone.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
            // 克隆带着官方「笔记」页的持久监听：整份换成新的事件
            GenericButton button = clone.GetComponent<GenericButton>();
            button.onPointerClick = new UnityEvent();
            button.onPointerClick.AddListener(OpenPartners);
            // 伙伴面板不是官方 View：这颗页签永远不亮成「当前页」
            typeName.SetValue(clone.GetComponent<ViewTabDisplayEntry>(), ButtonName);

            Transform icon = clone.transform.Find("Icon");
            Image image = icon != null ? icon.GetComponent<Image>() : null;
            if (image != null)
            {
                image.sprite = GetPawSprite();
                image.preserveAspect = true;
            }
            LayoutRebuilder.MarkLayoutForRebuild(buttons as RectTransform);
        }

        private static void OpenPartners()
        {
            try
            {
                // 先收起官方菜单：两层界面叠着时 ESC 会先关到底下那层
                if (View.ActiveView != null) View.ActiveView.Close();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 收起官方菜单失败: " + e.Message);
            }
            PetNestUIBridge.OpenPage(PetNestUIPage.Nest);
        }

        /// <summary>白色扁平爪印，与官方页签图标同一画法：一块掌垫、四个脚趾。</summary>
        private static Sprite GetPawSprite()
        {
            if (_paw != null) return _paw;
            Texture2D texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            texture.name = "BossRush_PetNestPaw";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            // 圆心 x、y、半轴 a、b（以边长为 1，y 向上）
            float[,] pads =
            {
                { 0.50f, 0.32f, 0.23f, 0.19f }, { 0.20f, 0.54f, 0.095f, 0.13f }, { 0.39f, 0.75f, 0.10f, 0.14f },
                { 0.61f, 0.75f, 0.10f, 0.14f }, { 0.80f, 0.54f, 0.095f, 0.13f },
            };
            Color32[] pixels = new Color32[IconSize * IconSize];
            for (int y = 0; y < IconSize; y++)
            {
                for (int x = 0; x < IconSize; x++)
                {
                    float alpha = 0f;
                    for (int i = 0; i < pads.GetLength(0); i++)
                    {
                        float dx = ((x + 0.5f) / IconSize - pads[i, 0]) / pads[i, 2];
                        float dy = ((y + 0.5f) / IconSize - pads[i, 1]) / pads[i, 3];
                        float edge = (1f - Mathf.Sqrt(dx * dx + dy * dy)) * pads[i, 2] * IconSize;
                        alpha = Mathf.Max(alpha, Mathf.Clamp01(edge + 0.5f));
                    }
                    pixels[y * IconSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _paw = Sprite.Create(texture, new Rect(0f, 0f, IconSize, IconSize), new Vector2(0.5f, 0.5f), 100f);
            _paw.name = texture.name;
            return _paw;
        }
    }
}
