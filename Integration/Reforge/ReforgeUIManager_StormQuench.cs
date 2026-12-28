// 叮当的第三页，沿用身上、背包、仓库三栏和当前锻台。
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager
    {
        private TextMeshProUGUI quenchTitle, quenchEffect, quenchGoal, quenchCount, quenchBalance;
        private RectTransform quenchFill;

        private void BuildQuenchPage()
        {
            Transform parent = detail.transform;
            CreateTray(parent, "QuenchTray", DetailTrayLeft, DetailTrayWidth);
            const float x = DetailLeft + 16f, w = DetailWidth - 32f;
            quenchTitle = CreateLabel("Equipment", parent, NameFontSize, x, BodyTop + 16f, w, 78f,
                TextAlignmentOptions.MidlineLeft, BossRushUIColors.TextPrimary);
            quenchEffect = CreateLabel("Effect", parent, TitleFontSize, x, BodyTop + 100f, w, 62f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            quenchGoal = CreateLabel("Goal", parent, BodyFontSize, x, BodyTop + 178f, w, 116f,
                TextAlignmentOptions.TopLeft, BossRushUIColors.TextPrimary);
            quenchGoal.enableWordWrapping = true;
            quenchCount = CreateLabel("Count", parent, NameFontSize, x, BodyTop + 300f, w, 54f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            Image line = CreateBox("Progress", parent, x, BodyTop + 360f, w, 9f).AddComponent<Image>();
            line.color = BossRushUIColors.ButtonSurface;
            Image fill = CreateBox("Fill", line.transform, 0, 0, 0, 9f).AddComponent<Image>();
            fill.color = BossRushUIColors.AccentFill;
            quenchFill = fill.rectTransform;
            var note = CreateLabel("Keep", parent, BodyFontSize, x, BodyTop + 402f, w, 132f,
                TextAlignmentOptions.TopLeft, BossRushUIColors.TextSecondary);
            note.enableWordWrapping = true;
            note.text = L10n.T("一件装备只需一颗岚心。进度跟着装备走，下趟接着淬。重铸和词缀都保留。",
                "One Storm Heart per item. Progress stays with the gear between raids. Reforging and affixes carry over.");
            float middle = ActionLeft + ActionWidth * .5f;
            CreateItemIcon(parent, BossRushItemIds.StormHeart, middle - 48f, StageBottom, LineHeight);
            quenchBalance = CreateLabel("Cost", parent, BodyFontSize, middle, StageBottom, ActionWidth * .5f,
                LineHeight, TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
        }

        private void ShowQuenchItem()
        {
            statusText.text = string.Empty;
            if (!selectedItem) return;
            float value = StormQuench.Read(selectedItem);
            float fraction = Mathf.Clamp01(value - 1f);
            bool gun = AffixItemData.GetEquipMask(selectedItem) == AffixEquipMask.Gun;
            int hearts = ItemFactory.GetItemCountInInventory(BossRushItemIds.StormHeart);
            quenchTitle.text = selectedItem.DisplayName;
            quenchEffect.text = gun ? L10n.T("枪械伤害 +30%", "Gun damage +30%") : L10n.T("护甲等级 +1", "Armor level +1");
            quenchGoal.text = gun ? L10n.T("站在风眼里，用这把枪击倒 12 个敌人。", "Stand in the eye and defeat 12 enemies with this gun.")
                : L10n.T("在风眼里穿着这件防具，让它挡下相当于一管生命的伤害。头部和身体各算各的。",
                    "In the eye, block one full health bar of damage with this piece. Helmets and body armor progress separately.");
            quenchCount.text = gun ? Mathf.RoundToInt(fraction * StormQuench.Kills) + " / " + StormQuench.Kills :
                Mathf.FloorToInt(fraction * 100f) + "%";
            quenchFill.sizeDelta = new Vector2((DetailWidth - 32f) * fraction, 9f);
            quenchBalance.text = hearts + " / 1";
            mainButtonLabel.text = value == 0 ? L10n.T("开淬 · 岚心 × 1", "Begin · 1 Storm Heart") :
                value == 2f ? L10n.T("已淬成", "Tempered") : L10n.T("淬岚中", "In progress");
            mainButton.interactable = value == 0 && hearts > 0;
            if (value < 0) statusText.text = L10n.T("进度无法读取，已保留原件。", "Unknown progress. Gear kept intact.");
            else if (value == 0 && hearts == 0)
                statusText.text = L10n.T("把岚化首领掉落的岚心带在身上。", "Bring a Storm Heart from an empowered boss.");
        }

        private void OnQuenchClick()
        {
            Item item = selectedItem;
            if (!quenchMode || !item || !cells.ContainsKey(item) || IsPaidWithRequisition()) return;
            Item character = CharacterMainControl.Main ? CharacterMainControl.Main.CharacterItem : null;
            if (!character || (item.GetRoot() != character && (!item.InInventory || item.InInventory != PlayerStorage.Inventory))) return;
            bool ok = StormQuench.Begin(item);
            ShowQuenchItem();
            if (!ok) return;
            PlayTemper(true);
        }
    }
}
