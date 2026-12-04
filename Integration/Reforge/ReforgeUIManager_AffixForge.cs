// ============================================================================
// ReforgeUIManager_AffixForge.cs - 词缀锻造页
// ============================================================================
// 右边一槽一张卡，锁定 / 解锁挂在卡上，底下列这件能随机到的词缀；锻台下面随机没锁的槽。
// 锁定花熔石、解锁不退，所以解锁先弹确认。未知词缀（来自其它版本）原样保留，不给解锁。
// ============================================================================

using System.Text.RegularExpressions;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager
    {
        private const int MaxAffixSlots = 3;
        private const float AffixCardSpacing = 12f;
        private const float AffixCardPadding = 20f;
        private const float AffixIconSize = 88f;
        private const float AffixNameHeight = 40f;
        private const float AffixTextHeight = AffixNameHeight + 2f + 74f;
        private const float AffixButtonWidth = 112f;
        private const int AffixPoolTier = 3;
        private const int AffixPoolColumns = 6;
        private const float AffixPoolIconSize = 50f;
        private const float AffixPoolHeight = 222f;

        private RectTransform affixCards;
        private RectTransform affixPool;
        private TextMeshProUGUI affixPoolText;
        private Image affixStoneIcon;
        private TextMeshProUGUI affixCostText;
        private bool affixForging;

        private void BuildAffixPage()
        {
            float height = panelHeight - BodyTop - Padding;
            bool roomForPool = height - AffixPoolHeight >= MaxAffixSlots * (AffixTextHeight + 8f + AffixCardSpacing);
            float cardsHeight = roomForPool ? height - AffixPoolHeight - AffixCardSpacing : height;
            affixCards = CreateBox("Slots", detail.transform, DetailTrayLeft, BodyTop, DetailTrayWidth, cardsHeight).GetComponent<RectTransform>();
            if (roomForPool)
            {
                CreateTray(detail.transform, "PoolTray", DetailTrayLeft, DetailTrayWidth, BodyTop + height - AffixPoolHeight);
            }
            affixPool = roomForPool
                ? CreateBox("Pool", detail.transform, DetailTrayLeft, BodyTop + height - AffixPoolHeight, DetailTrayWidth, AffixPoolHeight).GetComponent<RectTransform>() : null;
            float middle = ActionLeft + ActionWidth * 0.5f;
            affixStoneIcon = CreateItemIcon(panel, AffixForgeStoneConfig.TYPE_ID, middle - 48f, StageBottom, LineHeight);
            affixCostText = CreateLabel("Cost", panel, BodyFontSize, middle, StageBottom, ActionWidth * 0.5f, LineHeight,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
        }

        private void ShowAffixItem()
        {
            RefreshAffixPage(null, false);
            RefreshAffixPool();
        }

        /// <summary>这件装备能随机到的词缀，指上去写效果。</summary>
        private void RefreshAffixPool()
        {
            if (affixPool == null)
            {
                return;
            }
            for (int i = affixPool.childCount - 1; i >= 0; i--)
            {
                Destroy(affixPool.GetChild(i).gameObject);
            }
            if (selectedItem == null)
            {
                return;
            }

            string hint = Paint(L10n.T("指上去看效果", "Hover for details"), BossRushUIColors.TextSecondary);
            float left = AffixCardPadding;
            float width = DetailTrayWidth - AffixCardPadding * 2f;
            CreateLabel("Title", affixPool, NoteFontSize, left, 6f, width, 28f, TextAlignmentOptions.Left,
                BossRushUIColors.TextSecondary).text = L10n.T("这件能随机到", "Possible affixes");
            affixPoolText = CreateLabel("Effect", affixPool, NoteFontSize, left, AffixPoolHeight - 56f, width, 50f,
                TextAlignmentOptions.TopLeft, BossRushUIColors.TextPrimary);

            affixPoolText.text = hint;

            AffixEquipMask mask = AffixItemData.GetEquipMask(selectedItem);
            float step = width / AffixPoolColumns;
            int count = 0;
            foreach (AffixDefinition definition in AffixDefinitions.GetAll())
            {
                if (!AffixDefinitions.IsApplicableTo(definition, mask))
                {
                    continue;
                }
                CreatePoolIcon(definition, hint, left + count % AffixPoolColumns * step + (step - AffixPoolIconSize) * 0.5f,
                    36f + count / AffixPoolColumns * (AffixPoolIconSize + 14f));
                count++;
            }
        }

        private void CreatePoolIcon(AffixDefinition definition, string hint, float x, float y)
        {
            GameObject cell = CreateBox("Affix", affixPool, x, y, AffixPoolIconSize, AffixPoolIconSize);
            Image icon = cell.AddComponent<Image>();
            icon.sprite = ModSprites.Get(AffixDefinitions.GetIconRelativePath(definition));
            icon.preserveAspect = true;
            Image stroke = CreateBox("Rarity", cell.transform, 4f, AffixPoolIconSize + 1f, AffixPoolIconSize - 8f, 6f).AddComponent<Image>();
            stroke.sprite = BossRushInkSkin.GetBrushSprite();
            stroke.color = GetAffixColor(definition);
            stroke.raycastTarget = false;

            string effect = Paint(AffixDefinitions.GetDisplayName(definition.Id, AffixPoolTier), GetAffixColor(definition))
                + "  " + KeepNumbersWhole(AffixDefinitions.GetDisplayDescription(definition.Id, AffixPoolTier));
            ForgeHover.Attach(cell, () => affixPoolText.text = effect, () => affixPoolText.text = hint);
        }

        /// <summary>「-12%」不拆成两行。</summary>
        private static string KeepNumbersWhole(string text)
        {
            return Regex.Replace(text, "[+-]?[0-9.]+%?", "<nobr>$0</nobr>");
        }

        private static Color GetAffixColor(AffixDefinition definition)
        {
            Color color = definition.Rarity == AffixRarity.Rare ? BossRushUIColors.RarityRare
                : definition.Rarity == AffixRarity.Curse ? BossRushUIColors.RarityEpic : BossRushUIColors.RarityUncommon;
            color.a = 1f;
            return color;
        }

        /// <summary>重画槽位与费用；<paramref name="reveal"/> 时没锁的槽依次升起。</summary>
        private void RefreshAffixPage(AffixForgeResult result, bool reveal)
        {
            for (int i = affixCards.childCount - 1; i >= 0; i--)
            {
                Destroy(affixCards.GetChild(i).gameObject);
            }

            bool rare = false;
            int revealed = 0;
            int slots = selectedItem != null ? AffixForgeSystem.GetSlotCount(selectedItem) : 0;
            for (int slot = 1; slot <= slots; slot++)
            {
                AffixSlotView view;
                if (!AffixItemData.TryReadSlot(selectedItem, slot, out view))
                {
                    view = default(AffixSlotView);
                }
                if (view.IsEmpty)
                {
                    CreateSlotNote(slot, 1f, L10n.T("空词缀槽", "Empty slot"));
                    continue;
                }
                AffixDefinition definition = AffixDefinitions.Find(view.AffixId);
                GameObject card = CreateAffixCard(slot, view, definition);
                if (reveal && !view.Locked)
                {
                    RevealAffixCard(card, definition, SwingSeconds + revealed++ * 0.14f);
                    rare |= definition != null && definition.Rarity == AffixRarity.Rare;
                }
            }
            for (int slot = slots + 1; selectedItem != null && slot <= MaxAffixSlots; slot++)
            {
                // 品质不够，这件没有这一槽
                CreateSlotNote(slot, 0.45f, string.Format(L10n.T("品质 {0} 起有这一槽", "Needs quality {0} or higher"),
                    slot == MaxAffixSlots ? AffixDefinitions.SlotQualityThreshold3 : AffixDefinitions.SlotQualityThreshold2));
            }
            if (rare)
            {
                IntegrationUIFeedback.PlaySound(IntegrationUIFeedback.SoundLevelUp);
            }
            RefreshAffixCosts(result);
        }

        /// <summary>一张张显出来：图标由墨影显色，稀有和诅咒再扫一笔颜色。</summary>
        private static void RevealAffixCard(GameObject card, AffixDefinition definition, float delay)
        {
            BossRushUIEntranceAnimation.Play(card, delay, 0.26f, 16f);
            Transform iconTransform = card.transform.Find("Icon");
            if (definition == null || iconTransform == null)
            {
                return;
            }
            Image icon = iconTransform.GetComponent<Image>();
            Color ink = BossRushUIColors.TextPrimary;
            Color color = GetAffixColor(definition);
            BossRushInkMotion.For(icon.gameObject).Add(delay + 0.08f, 0.42f, true, t =>
            {
                icon.color = Color.Lerp(ink, BossRushUIHero.ArtTint, t);
                iconTransform.localScale = Vector3.one * Mathf.Lerp(1.22f, 1f, t);
            });
            BossRushInkMotion.For(card).Add(delay + 0.1f, 0.02f, true, t => { }, () => BossRushInkSkin.SpawnRing(card.transform,
                BossRushInkSkin.CenterInParent((RectTransform)iconTransform), AffixIconSize * 0.8f, color, 0.6f, 1.7f, 0.45f));
            if (definition.Rarity != AffixRarity.Common)
            {
                PlaySweep(card.transform, color, delay + 0.12f);
            }
        }

        private float AffixCardHeight
        {
            get { return (affixCards.sizeDelta.y - AffixCardSpacing * (MaxAffixSlots - 1)) / MaxAffixSlots; }
        }

        private GameObject CreateSlotPaper(int slot, float alpha)
        {
            float height = AffixCardHeight;
            GameObject card = CreateBox("Slot" + slot, affixCards, 0f, (slot - 1) * (height + AffixCardSpacing), DetailTrayWidth, height);
            Image background = card.AddComponent<Image>();
            Color paper = BossRushUIColors.SurfaceRaised;
            background.color = new Color(paper.r, paper.g, paper.b, paper.a * alpha);
            BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            return card;
        }

        private void CreateSlotNote(int slot, float alpha, string text)
        {
            CreateLabel("Note", CreateSlotPaper(slot, alpha).transform, BodyFontSize, 0f, 0f, DetailTrayWidth, AffixCardHeight,
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary).text = text;
        }

        private GameObject CreateAffixCard(int slot, AffixSlotView view, AffixDefinition definition)
        {
            float height = AffixCardHeight;
            GameObject card = CreateSlotPaper(slot, 1f);

            float textTop = (height - AffixTextHeight) * 0.5f;
            float textLeft = AffixCardPadding + 6f;
            Sprite icon = definition != null ? ModSprites.Get(AffixDefinitions.GetIconRelativePath(definition)) : null;
            if (icon != null)
            {
                Image image = CreateBox("Icon", card.transform, textLeft, (height - AffixIconSize) * 0.5f, AffixIconSize, AffixIconSize).AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                textLeft += AffixIconSize + 16f;
            }

            string name;
            string description;
            Color nameColor = BossRushUIColors.TextSecondary;
            if (definition != null)
            {
                name = AffixDefinitions.GetDisplayName(view.AffixId, view.Tier);
                description = KeepNumbersWhole(AffixDefinitions.GetDisplayDescription(view.AffixId, view.Tier));
                nameColor = GetAffixColor(definition);
                // 左边一笔词缀的颜色
                RectTransform stroke = BossRushInkSkin.CreateVerticalBrushStroke(card.transform, "Rarity",
                    new Vector2(9f, height - 28f), new Vector2(13f - DetailTrayWidth * 0.5f, 0f), nameColor);
                stroke.SetAsFirstSibling();
            }
            else
            {
                name = L10n.T("未知词缀", "Unknown affix");
                description = L10n.T("来自其它版本，暂不生效", "From another version, inactive for now");
            }

            // 锁定的判据与 LockSlot 的拒绝同一份；熔石不够照挂，点了在右边写还差多少
            bool canUnlock = definition != null && view.Locked;
            bool canLock = definition != null && !view.Locked && AffixForgeSystem.LeavesUnlockedSlotAfterLock(selectedItem);
            float nameRight = DetailTrayWidth - AffixCardPadding;
            if (canUnlock || canLock)
            {
                nameRight -= AffixButtonWidth + 8f;
                Button button = CreateActionButton("Lock", card.transform,
                    canUnlock ? L10n.T("解锁", "Unlock") : string.Format(L10n.T("锁定 · {0} 熔石", "Lock · {0} stone"), AffixForgeSystem.GetLockStoneCost()),
                    nameRight + 8f, textTop + 2f, AffixButtonWidth, 36f, BossRushUIColors.ButtonSurface, NoteFontSize,
                    delegate { OnAffixLockClick(slot, view); });
                if (canUnlock)
                {
                    IntegrationUIFeedback.StyleDangerSecondary(button);
                }
                else
                {
                    BossRushUIKit.StyleSecondaryButton(button);
                }
            }
            else if (definition != null && AffixForgeSystem.GetSlotCount(selectedItem) > 1)
            {
                nameRight -= AffixButtonWidth + 8f;
                CreateLabel("KeepOpen", card.transform, NoteFontSize, nameRight + 8f, textTop + 2f, AffixButtonWidth, 36f,
                    TextAlignmentOptions.Right, BossRushUIColors.TextSecondary).text = L10n.T("得留一槽不锁", "Must stay open");
            }

            TextMeshProUGUI nameText = CreateLabel("Name", card.transform, NameFontSize, textLeft, textTop,
                nameRight - textLeft, AffixNameHeight, TextAlignmentOptions.Left, nameColor);
            nameText.text = view.Locked ? name + Paint("  " + L10n.T("已锁定", "Locked"), BossRushUIColors.TextSecondary) : name;
            nameText.fontStyle = FontStyles.Bold;
            nameText.enableWordWrapping = false;
            CreateLabel("Description", card.transform, BodyFontSize, textLeft, textTop + AffixNameHeight + 2f,
                DetailTrayWidth - AffixCardPadding - textLeft, AffixTextHeight - AffixNameHeight - 2f, TextAlignmentOptions.TopLeft, BossRushUIColors.TextPrimary).text = description;
            return card;
        }

        private void RefreshAffixCosts(AffixForgeResult result)
        {
            RefreshMoney();
            statusText.text = string.Empty;
            affixCostText.text = string.Empty;
            affixStoneIcon.gameObject.SetActive(selectedItem != null);
            if (selectedItem == null)
            {
                return;
            }

            int moneyCost = AffixForgeSystem.GetMoneyCost(selectedItem);
            int stoneCost = AffixForgeSystem.GetStoneCost(selectedItem);
            int ownedStones = AffixForgeSystem.GetOwnedStoneCount();
            long shortfall = moneyCost - GetPlayerMoney();
            affixCostText.text = ownedStones + " / " + stoneCost;
            affixCostText.color = ownedStones < stoneCost ? BossRushUIColors.DangerText : BossRushUIColors.TextPrimary;

            mainButton.interactable = !affixForging && shortfall <= 0L && ownedStones >= stoneCost
                && AffixForgeSystem.GetUnlockedSlotCount(selectedItem) > 0;
            mainButtonLabel.text = string.Format(L10n.T("随机词缀 · {0}", "Reroll Affixes · {0}"), FormatAmount(moneyCost));
            if (result != null && !result.Success)
            {
                statusText.text = string.IsNullOrEmpty(result.ErrorMessage) ? L10n.T("锻造失败", "Forge failed") : result.ErrorMessage;
            }
            else if (shortfall > 0L)
            {
                statusText.text = string.Format(L10n.T("还差 {0}", "{0} short"), FormatAmount(shortfall));
            }
        }

        private void OnAffixRollClick()
        {
            if (affixForging || selectedItem == null)
            {
                return;
            }

            affixForging = true;
            AffixForgeResult result;
            try
            {
                result = AffixForgeSystem.RollUnlockedSlots(selectedItem);
            }
            finally
            {
                affixForging = false;
            }

            bool success = result != null && result.Success;
            if (success)
            {
                BossRushAudioManager.Instance.PlayReforgeSFX();
                PlayStrike();
            }
            RefreshAffixPage(result, success);
        }

        private void OnAffixLockClick(int slot, AffixSlotView view)
        {
            if (view.Locked)
            {
                RequestAffixUnlock(slot, view);
                return;
            }

            AffixForgeResult result = AffixForgeSystem.LockSlot(selectedItem, slot);
            if (result != null && result.Success)
            {
                PlayTemper(true);
            }
            RefreshAffixPage(result, false);
        }

        private void RequestAffixUnlock(int slot, AffixSlotView view)
        {
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("解锁这条词缀？", "Unlock this affix?"),
                Target = AffixDefinitions.GetDisplayName(view.AffixId, view.Tier),
                Body = L10n.T("解锁后，下次「随机词缀」会把它一起重抽。",
                    "Once unlocked, the next Reroll Affixes rerolls it too."),
                Warning = string.Format(L10n.T("锁定时花的 {0} 颗词缀熔石不退，想再锁要重新付。",
                    "The {0} Affix Forge Stone(s) spent on the lock are not refunded; locking again costs more."),
                    AffixForgeSystem.GetLockStoneCost()),
                ConfirmLabel = L10n.T("解锁（不退熔石）", "Unlock (no refund)"),
                CancelLabel = L10n.T("留着锁", "Keep locked"),
                Danger = true,
                OnConfirm = delegate { RefreshAffixPage(AffixForgeSystem.UnlockSlot(selectedItem, slot), false); },
                Anchor = gameObject
            });
        }
    }
}
