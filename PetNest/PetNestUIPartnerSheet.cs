// ============================================================================
// PetNestUIPartnerSheet.cs - 伙伴页右侧的属性卡
// ============================================================================
// 从上到下：等级与经验 → 喂食 / 献魂 → 六维图 → 性格与出身 → 行动方式 → 底部操作。
// 底部只有一个主操作「跟我走」（已经跟着的换成「留在家」），旁边一颗次级「派出去」；
// 点了「派出去」，卡片中段换成三条路，点哪条就走哪条，不换页、不弹窗。
// 整理（批量放生）时整张卡换成挑选摘要。没有「点不动的灰按钮」：喂不了就写一句什么时候能喂。
// ============================================================================

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class PetNestUI
    {
        private const float SheetPad = 24f;
        private const float SheetInner = SheetWidth - SheetPad * 2f;
        private const float SheetFooterTop = 558f;
        private const float SheetFooterHeight = 52f;

        private void RenderSheet(PetNestPetRecord pet, bool home)
        {
            string sheetKey = pet != null ? pet.id : null;
            bool changed = !string.Equals(sheetKey, _sheetPetId, StringComparison.Ordinal);
            _sheetPetId = sheetKey;
            ClearRegion(_sheetRoot);
            _sheetClocks.Clear();

            if (_batchMode) RenderTidySheet();
            else if (pet == null) RenderEmptySheet(home);
            else RenderPetSheet(pet, home, changed);
            if (changed) PetNestFadeIn.Play(_sheetRoot.gameObject, 0.35f, DetailFadeSeconds);
        }

        private void SheetRule(float y)
        {
            RectTransform rule = BossRushInkSkin.CreateInkDivider(_sheetRoot, SheetInner, Vector2.zero);
            rule.anchorMin = rule.anchorMax = new Vector2(0f, 1f);
            rule.pivot = new Vector2(0f, 0.5f);
            rule.anchoredPosition = new Vector2(SheetPad, -y);
        }

        #region 一只崽

        private void RenderPetSheet(PetNestPetRecord pet, bool home, bool animate)
        {
            RenderLevel(pet);
            bool away = pet.state == (int)PetNestPetState.OnExpedition;
            CharacterMainControl body = PetNestCareService.FindOnField(pet.id);
            // 出击中只照顾身边这只；外出的崽喂不着
            bool reachable = !away && (home || body != null);
            if (_pickingTrip && home && !away)
            {
                RenderTripPicker(pet);
                return;
            }
            RenderFeeding(pet, body, reachable, home);
            SheetRule(160f);
            RenderRadar(pet, animate);
            RenderNature(pet);
            if (away)
            {
                RenderAway(pet);
                return;
            }
            RenderBehaviour(pet, reachable);
            RenderFooterActions(pet, body, home);
        }

        private void RenderLevel(PetNestPetRecord pet)
        {
            bool adult = PetNestProgressionService.IsAdult(pet);
            TextAt(_sheetRoot, "LevelLabel", "Lv", 20f, SheetPad, 34f, 34f, 34f, TextAlignmentOptions.Left, BossRushUIColors.Accent, true);
            TextAt(_sheetRoot, "LevelValue", pet.level.ToString(), 42f, SheetPad + 34f, 8f, 64f, 66f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary, true);

            float barLeft = SheetPad + 112f;
            float barWidth = SheetInner - 112f;
            TextAt(_sheetRoot, "ExpText", adult ? L10n.T("长成了", "Fully grown") : pet.exp + " / " + PetNestTuning.PetExpPerLevel, 16f,
                barLeft, 18f, barWidth, 28f, TextAlignmentOptions.Right, BossRushUIColors.TextSecondary);
            float progress = adult ? 1f : Mathf.Clamp01(pet.exp / (float)PetNestTuning.PetExpPerLevel);
            Image fill = CreateProgressBar(_sheetRoot, barLeft, 50f, barWidth, progress);
            // 刚喂完：经验条从旧值走到新值
            string key = "exp:" + pet.id;
            float previous;
            if (_lastProgress.TryGetValue(key, out previous) && !Mathf.Approximately(previous, progress))
            {
                fill.fillAmount = previous <= progress ? previous : 0f;
                fill.gameObject.AddComponent<PetNestHudBarSmoother>().SetTarget(progress);
            }
            _lastProgress[key] = progress;
        }

        /// <summary>两格喂养：左边喂吃的，右边献同脉的遗魂。喂得了是一颗按钮，喂不了只写一句话。</summary>
        private void RenderFeeding(PetNestPetRecord pet, CharacterMainControl body, bool reachable, bool home)
        {
            const float Top = 82f;
            const float Height = 62f;
            float width = (SheetInner - 12f) * 0.5f;
            string petId = pet.id;

            string foodNote;
            bool canFeed = PetNestUIPages.DescribeFood(pet, reachable, out foodNote);
            FeedTile("Feed", L10n.T("喂食", "Feed"), foodNote, SheetPad, Top, width, Height, canFeed, delegate
            {
                string message;
                bool ok = PetNestCareService.TryFeed(petId, body, out message);
                ShowToast(message, !ok);
                if (ok) PulsePortrait();
                Refresh();
            });

            string soulNote;
            bool canOffer = PetNestUIPages.DescribeSoulFeed(pet, home, out soulNote);
            FeedTile("Souls", L10n.T("献魂", "Offer souls"), soulNote, SheetPad + width + 12f, Top, width, Height, canOffer,
                delegate { FeedSouls(petId); });
        }

        private void FeedTile(string name, string title, string note, float x, float y, float width, float height, bool enabled, Action onClick)
        {
            Transform parent = _sheetRoot;
            if (enabled)
            {
                Button tile = QuietButtonAt(_sheetRoot, name, string.Empty, 18f, x, y, width, height, onClick);
                parent = tile.transform;
                x = 0f;
                y = 0f;
            }
            TextAt(parent, name + "Title", title, 18f, x + 12f, y + 4f, width - 24f, 31f, TextAlignmentOptions.Center,
                enabled ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary, true);
            TextAt(parent, name + "Note", note, 15f, x + 8f, y + 32f, width - 16f, 26f, TextAlignmentOptions.Center,
                enabled ? BossRushUIColors.Accent : BossRushUIColors.TextSecondary);
        }

        private void PulsePortrait()
        {
            if (_stagePortrait != null) PetNestPulse.Play(_stagePortrait, 1.05f, 0.4f);
        }

        private void RenderRadar(PetNestPetRecord pet, bool animate)
        {
            PetNestRadarAxis[] axes = PetNestRadar.Build(pet);
            Vector2 center = new Vector2(SheetPad + SheetInner * 0.5f, 272f);
            const float Radius = 76f;
            RectTransform chart = Region(_sheetRoot, "Radar", center.x - Radius, center.y - Radius, Radius * 2f, Radius * 2f);
            chart.gameObject.AddComponent<CanvasRenderer>();
            chart.gameObject.AddComponent<PetNestRadarGraphic>().Show(axes, animate);
            for (int i = 0; i < axes.Length; i++)
            {
                Vector2 direction = PetNestRadarGraphic.Direction(i);
                bool side = Mathf.Abs(direction.x) > 0.2f;
                string text = axes[i].Label + (axes[i].Value.Length > 0
                    ? " <color=#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.Accent) + ">" + axes[i].Value + "</color>"
                    : string.Empty);
                const float LabelWidth = 120f;
                float x = center.x + direction.x * (Radius + 12f);
                float y = center.y - direction.y * (Radius + 16f) - 14f;
                if (!side) x -= LabelWidth * 0.5f;
                else if (direction.x < 0f) x -= LabelWidth;
                TextAt(_sheetRoot, "Axis" + i, text, 16f, x, y, LabelWidth, 28f,
                    !side ? TextAlignmentOptions.Center : (direction.x > 0f ? TextAlignmentOptions.Left : TextAlignmentOptions.Right),
                    BossRushUIColors.TextSecondary);
            }
        }

        private void RenderNature(PetNestPetRecord pet)
        {
            TextMeshProUGUI nature = TextAt(_sheetRoot, "Nature",
                PetNestUIPages.DescribeNature(pet) + "\n" + PetNestUIPages.DescribeTalents(pet), 16f,
                SheetPad, 376f, SheetInner, 84f, TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);
            nature.lineSpacing = 14f;
        }

        private void RenderBehaviour(PetNestPetRecord pet, bool reachable)
        {
            SheetRule(468f);
            PetNestBehaviour current = PetNestCareService.Resolve(pet);
            const float Gap = 10f;
            float width = (SheetInner - Gap * 2f) / 3f;
            string petId = pet.id;
            for (int i = 0; i <= (int)PetNestBehaviour.Avoid; i++)
            {
                PetNestBehaviour option = (PetNestBehaviour)i;
                float x = SheetPad + i * (width + Gap);
                Button button = QuietButtonAt(_sheetRoot, "Behaviour" + i, PetNestCareService.Describe(option), 17f, x, 480f, width, 36f, delegate
                {
                    if (option == current) return;
                    if (PetNestCareService.TrySetBehaviour(petId, option)) Refresh();
                    else ShowToast(PetNestLocalization.DescribeFailure("commit_failed"), true);
                });
                if (option != current) continue;
                BossRushInkWidgets.SetSegmentUnderline(button, true, false);
                TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.color = BossRushUIColors.Accent;
                    label.fontStyle = FontStyles.Bold;
                }
            }
            TextAt(_sheetRoot, "BehaviourNote", PetNestCareService.DescribeEffect(current), 15f, SheetPad, 519f, SheetInner, 26f,
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
        }

        private void RenderFooterActions(PetNestPetRecord pet, CharacterMainControl body, bool home)
        {
            string petId = pet.id;
            if (!home)
            {
                PetNestCompanionAgent agent = PetNestCompanionRuntime.CompanionAgent;
                string state = body == null
                    ? L10n.T("在家等你", "Waiting at home")
                    : (agent != null && agent.RestSecondsLeft > 0f
                        ? L10n.T("在歇着，" + Mathf.CeilToInt(agent.RestSecondsLeft) + " 秒后回来", "Resting, back in " + Mathf.CeilToInt(agent.RestSecondsLeft) + "s")
                        : L10n.T("跟在你身边", "At your side"));
                TextAt(_sheetRoot, "Where", state, 18f, SheetPad, SheetFooterTop + 10f, SheetInner, 32f,
                    TextAlignmentOptions.Center, BossRushUIColors.Accent);
                return;
            }

            bool following = string.Equals(petId, PetNestService.Nest.deployedPetId, StringComparison.Ordinal);
            string sendNote;
            const float SendWidth = 140f;
            float left = SheetPad + SendWidth + 12f;
            if (!PetNestUIPages.DescribeSendOut(pet, out sendNote))
            {
                TextAt(_sheetRoot, "SendNote", sendNote, 16f, SheetPad, SheetFooterTop, SendWidth, SheetFooterHeight,
                    TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            }
            else
            {
                QuietButtonAt(_sheetRoot, "SendOut", L10n.T("派出去", "Send out"), 18f, SheetPad, SheetFooterTop, SendWidth, SheetFooterHeight, delegate
                {
                    _pickingTrip = true;
                    Refresh();
                });
            }
            float width = SheetPad + SheetInner - left;
            if (following)
            {
                QuietButtonAt(_sheetRoot, "StayHome", L10n.T("留在家", "Stay home"), 20f, left, SheetFooterTop, width, SheetFooterHeight, delegate
                {
                    string failure;
                    bool ok = PetNestService.ClearDeployedPet(out failure);
                    ReportAction(ok, failure, L10n.T("它留在家里了", "It stays home"));
                    Refresh();
                });
                return;
            }
            ButtonAt(_sheetRoot, "Follow", L10n.T("跟我走", "Come along"), 20f, left, SheetFooterTop, width, SheetFooterHeight, BossRushUIColors.AccentFill, delegate
            {
                string failure;
                bool ok = PetNestService.TrySetDeployedPet(petId, out failure);
                ReportAction(ok, failure, L10n.T("它跟着你了", "It's coming with you"));
                if (ok) PulsePortrait();
                Refresh();
            });
        }

        #endregion

        #region 外出

        private void RenderTripPicker(PetNestPetRecord pet)
        {
            string petId = pet.id;
            TextAt(_sheetRoot, "TripTitle", L10n.T("让它去哪儿转转？", "Where should it go?"), 22f, SheetPad, 92f, SheetInner, 40f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary, true);
            SheetRule(140f);
            for (int i = 0; i <= (int)PetNestTripTier.Long; i++)
            {
                PetNestTripTier tier = (PetNestTripTier)i;
                const float Height = 118f;
                Button row = QuietButtonAt(_sheetRoot, "Trip" + i, string.Empty, 18f, SheetPad, 156f + i * (Height + 12f), SheetInner, Height,
                    delegate { SendOut(petId, tier); });
                TextAt(row.transform, "Name", PetNestLocalization.DescribeTrip(i), 21f, 20f, 12f, 220f, 36f,
                    TextAlignmentOptions.Left, BossRushUIColors.TextPrimary, true);
                TextAt(row.transform, "Time", PetNestUIPages.FormatDuration(PetNestExpeditionService.GetDurationHours(tier)), 17f,
                    SheetInner - 160f, 14f, 140f, 32f, TextAlignmentOptions.Right, BossRushUIColors.Accent);
                TextMeshProUGUI gain = TextAt(row.transform, "Gain", PetNestUIPages.DescribeTripGain(tier), 16f, 20f, 50f, SheetInner - 40f, 58f,
                    TextAlignmentOptions.TopLeft, BossRushUIColors.TextSecondary);
                gain.lineSpacing = 14f;
            }
            QuietButtonAt(_sheetRoot, "TripBack", L10n.T("不去了", "Never mind"), 18f, SheetPad, SheetFooterTop, SheetInner, SheetFooterHeight, delegate
            {
                _pickingTrip = false;
                Refresh();
            });
        }

        private void SendOut(string petId, PetNestTripTier tier)
        {
            PetNestExpeditionRecord record;
            string reason;
            bool ok = PetNestExpeditionService.TryDepart(petId, tier, out record, out reason);
            _pickingTrip = !ok;
            ReportAction(ok, reason, record != null
                ? L10n.T("它往" + PetNestLocalization.DescribeDestination(record.destinationId) + "去了",
                    "Off to " + PetNestLocalization.DescribeDestination(record.destinationId))
                : null);
            Refresh();
        }

        private void RenderAway(PetNestPetRecord pet)
        {
            SheetRule(468f);
            PetNestExpeditionRecord trip = PetNestUIPages.FindActiveExpedition(pet);
            if (trip == null) return;
            TextAt(_sheetRoot, "Where", PetNestLocalization.DescribeDestination(trip.destinationId), 20f, SheetPad, 486f, SheetInner, 36f,
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary, true);
            TripClock clock = new TripClock { Trip = trip };
            clock.Text = TextAt(_sheetRoot, "Left", string.Empty, 17f, SheetPad, 526f, SheetInner, 30f,
                TextAlignmentOptions.Center, BossRushUIColors.Accent);
            clock.Bar = CreateProgressBar(_sheetRoot, SheetPad, 574f, SheetInner, 0f);
            WriteClock(clock);
            _sheetClocks.Add(clock);
        }

        #endregion

        #region 空巢与整理

        private void RenderEmptySheet(bool home)
        {
            bool broken = PetNestService.IsSaveReadOnly;
            TextAt(_sheetRoot, "EmptyTitle", broken ? L10n.T("存档没读出来", "Save could not be read") : L10n.T("还没有伙伴", "No partner yet"),
                26f, SheetPad, 190f, SheetInner, 46f, TextAlignmentOptions.Center, BossRushUIColors.TextPrimary, true);
            TextAt(_sheetRoot, "EmptyBody", broken
                    ? L10n.T("崽没有丢。退回主菜单重进这个存档试试。", "Your hatchlings are not lost. Return to the main menu and reload this save.")
                    : PetNestUIPages.DescribeEmptyNest(),
                18f, SheetPad, 244f, SheetInner, 110f, TextAlignmentOptions.Top, BossRushUIColors.TextSecondary);
            if (broken || !home) return;
            ButtonAt(_sheetRoot, "GoHatch", L10n.T("去孵一只", "Hatch one"), 20f, SheetPad, SheetFooterTop, SheetInner, SheetFooterHeight,
                BossRushUIColors.AccentFill, delegate { SwitchPage(PetNestUIPage.Hatch); });
        }

        /// <summary>整理：在盒子里挑几只放生。稀有的和跟着你的那只要自己点，不会被「挑出普通的」带上。</summary>
        private void RenderTidySheet()
        {
            List<string> picked = new List<string>();
            List<string> common = new List<string>();
            PetNestUIPages.CollectReleaseTargets(_batchSelection, picked, common);

            TextAt(_sheetRoot, "TidyCount", L10n.T("挑了 " + picked.Count + " 只", picked.Count + " picked"), 30f, SheetPad, 150f, SheetInner, 50f,
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary, true);
            TextAt(_sheetRoot, "TidyNote", picked.Count > 0
                    ? L10n.T("送走能收回 " + PetNestTuning.ReleaseSoulRefund * picked.Count + " 遗魂", "Sending them away returns " + PetNestTuning.ReleaseSoulRefund * picked.Count + " souls")
                    : L10n.T("点左边的头像，挑出要送走的", "Pick the ones to send away on the left"),
                18f, SheetPad, 206f, SheetInner, 34f, TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);

            bool allCommon = common.Count > 0;
            for (int i = 0; i < common.Count && allCommon; i++) allCommon = _batchSelection.Contains(common[i]);
            bool clear = picked.Count > 0 && (allCommon || common.Count == 0);
            if (clear || common.Count > 0)
            {
                QuietButtonAt(_sheetRoot, "TidyAll", clear ? L10n.T("都不挑了", "Clear picks") : L10n.T("挑出普通的", "Pick common ones"), 18f,
                    SheetPad, SheetFooterTop - 64f, SheetInner, SheetFooterHeight, delegate
                    {
                        _batchSelection.Clear();
                        if (!clear) for (int i = 0; i < common.Count; i++) _batchSelection.Add(common[i]);
                        Refresh();
                    });
            }
            if (picked.Count == 0) return;
            ButtonAt(_sheetRoot, "Release", L10n.T("送走 " + picked.Count + " 只", "Send away " + picked.Count), 20f, SheetPad, SheetFooterTop,
                SheetInner, SheetFooterHeight, BossRushUIColors.Danger, delegate { OpenRelease(picked); });
        }

        #endregion
    }
}
