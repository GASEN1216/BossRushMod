// ============================================================================
// PetNestUIPartnerPage.cs - 伙伴页：左边一格格头像、中间大立绘、右边一张属性卡
// ============================================================================
// 2026-12-03 按《洛克王国：世界》的精灵页重做（owner：不想交互按键这么多、参照洛克王国的界面与交互）：
//   - 盒子里一格一只，点头像就换人，不用在长列表里翻；等级、跟随、外出倒计时直接画在头像上；
//   - 大立绘站在中间，名字、血脉、收藏与改名都贴着它；
//   - 右边一张属性卡（PetNestUIPartnerSheet.cs），这一屏只有一个主操作「跟我走 / 留在家」。
// 与 PetNestUI.cs 是同一个 partial 类：只在已建好的 surface 里摆东西，不创建 canvas、不碰 sortingOrder。
// 三块各自重画：点头像只动描边、立绘与属性卡，盒子不重建。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class PetNestUI
    {
        #region 版面

        private static readonly Vector2 PartnerSize = new Vector2(1328f, 632f);
        private const float PartnerCenterY = -66f;
        private const float BoxWidth = 372f;
        private const float StageLeft = 388f;
        private const float StageWidth = 480f;
        private const float SheetLeft = 880f;
        private const float SheetWidth = 448f;

        private const int BoxColumns = 4;
        private const int BoxRows = 6;
        private const float BoxTop = 52f;
        private const float CellSize = 84f;
        private const float CellStep = 96f;

        private const float StagePortraitSize = 456f;

        private GameObject _partnerRoot;
        private RectTransform _boxRoot;
        private RectTransform _stageRoot;
        private RectTransform _sheetRoot;
        private RectTransform _stagePortrait;
        private PetNestPortraitBreath _stageBreath;
        private TextMeshProUGUI _stageMemory;
        private int _memoryTurn;

        private string _boxSignature;
        private string _stageSignature;
        private string _sheetPetId;
        private bool _pickingTrip;

        private readonly List<PartnerCell> _cells = new List<PartnerCell>();
        private readonly List<TripClock> _boxClocks = new List<TripClock>();
        private readonly List<TripClock> _sheetClocks = new List<TripClock>();
        private float _nextTripTick;
        private float _nextTripSettle;

        /// <summary>盒子里的一格。</summary>
        private sealed class PartnerCell
        {
            internal string PetId;
            internal Image Ring;
        }

        /// <summary>一处跟着外出倒计时走的字（和进度条）。</summary>
        private sealed class TripClock
        {
            internal TextMeshProUGUI Text;
            internal Image Bar;
            internal PetNestExpeditionRecord Trip;
            internal bool Short;
        }

        private void BuildPartnerBody(Transform surface)
        {
            _partnerRoot = ZombieModeUIHelper.CreateRect("Partner", surface, new Vector2(0.5f, 0.5f), PartnerSize);
            _partnerRoot.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, PartnerCenterY);
            _stageRoot = Region(_partnerRoot.transform, "Stage", StageLeft, 0f, StageWidth, PartnerSize.y);
            _boxRoot = Region(_partnerRoot.transform, "Box", 0f, 0f, BoxWidth, PartnerSize.y);
            RectTransform card = Region(_partnerRoot.transform, "Sheet", SheetLeft, 0f, SheetWidth, PartnerSize.y);
            Image sheet = card.gameObject.AddComponent<Image>();
            sheet.color = BossRushUIColors.SurfaceRaised;
            BossRushUI.ApplyPanelSkin(sheet, 10, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(sheet, 10, BossRushUISkinPart.Card, BossRushUIColors.Stroke);
            _sheetRoot = Region(card, "Content", 0f, 0f, SheetWidth, PartnerSize.y);
            _partnerRoot.SetActive(false);
        }

        /// <summary>左上角定位的一块：x 向右、y 向下。伙伴页里的东西都按这个口径摆。</summary>
        private static RectTransform Region(Transform parent, string name, float x, float y, float width, float height)
        {
            return ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, -y), new Vector2(width, height), new Vector2(0f, 1f)).GetComponent<RectTransform>();
        }

        private static TextMeshProUGUI TextAt(Transform parent, string name, string text, float fontSize,
            float x, float y, float width, float height, TextAlignmentOptions align, Color color, bool bold = false)
        {
            TextMeshProUGUI label = ZombieModeUIHelper.CreateTMPText(
                Region(parent, name, x, y, width, height).gameObject, text, fontSize, align, color);
            label.margin = Vector4.zero;
            if (bold) label.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(label);
            return label;
        }

        private static Button ButtonAt(Transform parent, string name, string text, float fontSize,
            float x, float y, float width, float height, Color fill, Action onClick)
        {
            Button button = ZombieModeUIHelper.CreateButton(name, parent, text, new Vector2(0f, 1f), Vector2.zero,
                new Vector2(width, height), fill, fontSize, new Vector2(width - 12f, height - 4f),
                new UnityEngine.Events.UnityAction(onClick), true);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            return button;
        }

        private static Button QuietButtonAt(Transform parent, string name, string text, float fontSize,
            float x, float y, float width, float height, Action onClick)
        {
            Button button = ButtonAt(parent, name, text, fontSize, x, y, width, height, BossRushUIColors.SurfaceRaised, onClick);
            BossRushUIKit.StyleSecondaryButton(button);
            return button;
        }

        /// <summary>按钮 / 卡片的墨笔边换个颜色（共享按钮与次级样式各挂一层，名字不同）。</summary>
        private static void SetEdge(Component host, Color color)
        {
            if (host == null) return;
            BossRushInkSkin.SetFrameColor(host, color);
            Transform stroke = host.transform.Find("Stroke");
            Image image = stroke != null ? stroke.GetComponent<Image>() : null;
            if (image != null) image.color = color;
        }

        private static void ClearRegion(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        #endregion

        #region 重画

        /// <summary>人在基地：孵化、换崽、派出去都只在家里做；出击中只看状态、喂一口、改行动方式。</summary>
        private static bool IsAtHome()
        {
            LevelManager level = LevelManager.Instance;
            return level == null || level.IsBaseLevel;
        }

        private void RenderPartner()
        {
            bool home = IsAtHome();
            // 崽都放生了就没什么可整理的
            if (PetNestService.PetCount == 0) _batchMode = false;
            if (home)
            {
                // 打开面板就是一次自然的结算时机；没到点的记录不受影响
                // 有回来的就当场翻出来看带了什么，不用再点一下
                if (PetNestExpeditionService.SettleDueExpeditions() > 0) _showResultsAt = Time.unscaledTime + 0.6f;
                PetNestExpeditionService.TryGrantPendingRewards();
            }
            else
            {
                _batchMode = false;
                _pickingTrip = false;
            }

            string selectedId = ResolveSelectedPetId();
            PetNestPetRecord pet = PetNestService.TryGetPet(selectedId);
            RenderBox(selectedId, home);
            RenderStage(pet);
            RenderSheet(pet, home);
            _nextTripTick = Time.unscaledTime + 1f;
        }

        /// <summary>换了存档数据、换页回来时强制整页重建。</summary>
        private void InvalidatePartner()
        {
            _boxSignature = null;
            _stageSignature = null;
            _sheetPetId = null;
        }

        /// <summary>
        /// 一秒一次：头像上和属性卡里的外出倒计时往前走；有一只到家了就整页刷新去结算。
        /// 没有在外面的崽时第一行就返回。
        /// </summary>
        private void TickPartner()
        {
            if (_boxClocks.Count == 0 && _sheetClocks.Count == 0) return;
            if (_page != PetNestUIPage.Nest || Time.unscaledTime < _nextTripTick || BossRushUI.IsGamePaused()) return;
            _nextTripTick = Time.unscaledTime + 1f;
            if (TickClocks(_boxClocks) && TickClocks(_sheetClocks)) return;
            // 到点了就刷新一次去结算；一直没结成（存档写不进去）就隔 10 秒再试，别每秒整页重画
            if (Time.unscaledTime < _nextTripSettle) return;
            _nextTripSettle = Time.unscaledTime + 10f;
            Refresh();
        }

        private static bool TickClocks(List<TripClock> clocks)
        {
            for (int i = 0; i < clocks.Count; i++)
            {
                TripClock clock = clocks[i];
                if (clock.Trip.settled || PetNestExpeditionService.GetRemainingTicks(clock.Trip) <= 0L)
                {
                    // 到家了：在基地会刷新结算；出击中结算不了，停在「到家了」
                    if (IsAtHome()) return false;
                    continue;
                }
                WriteClock(clock);
            }
            return true;
        }

        private static void WriteClock(TripClock clock)
        {
            if (clock.Text != null)
            {
                string text = clock.Short
                    ? PetNestUIPages.DescribeTripLeftShort(clock.Trip)
                    : PetNestUIPages.DescribeTripLeft(clock.Trip);
                if (!string.Equals(clock.Text.text, text, StringComparison.Ordinal)) clock.Text.text = text;
            }
            if (clock.Bar != null) clock.Bar.fillAmount = PetNestUIPages.TripProgress(clock.Trip);
        }

        #endregion

        #region 盒子

        private void RenderBox(string selectedId, bool home)
        {
            List<PetNestPetRecord> pets = PetNestUIPages.SortPets(PetNestService.Pets, _sortMode);
            string signature = DescribeBox(pets, home);
            if (!string.Equals(signature, _boxSignature, StringComparison.Ordinal))
            {
                _boxSignature = signature;
                RebuildBox(pets, home);
            }
            for (int i = 0; i < _cells.Count; i++) ApplyCellRing(_cells[i], selectedId);
        }

        /// <summary>盒子画了什么；没变就不重建，点头像时不闪。</summary>
        private string DescribeBox(List<PetNestPetRecord> pets, bool home)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append(PetNestService.Capacity).Append(home ? 'h' : 'r').Append(_batchMode ? 'b' : 'n').Append((int)_sortMode)
                .Append(L10n.IsChinese ? 'c' : 'e').Append(PetNestService.Nest.deployedPetId);
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                sb.Append('|').Append(pet.id).Append(',').Append(pet.level).Append(',').Append(pet.state)
                    .Append(pet.favorite ? 'f' : '-')
                    .Append(_batchSelection.Contains(pet.id) ? 'x' : '-');
            }
            return sb.ToString();
        }

        private void RebuildBox(List<PetNestPetRecord> pets, bool home)
        {
            ClearRegion(_boxRoot);
            _cells.Clear();
            _boxClocks.Clear();

            int capacity = PetNestService.Capacity;
            TextAt(_boxRoot, "Count", pets.Count + " / " + capacity, 20f, 4f, 2f, 130f, 34f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary, true);
            if (pets.Count > 1)
            {
                if (!_batchMode)
                {
                    QuietButtonAt(_boxRoot, "Sort", PetNestUIPages.DescribeSortMode(_sortMode), 16f, 168f, 0f, 98f, 36f, CycleSort);
                }
                if (home)
                {
                    QuietButtonAt(_boxRoot, "Tidy", _batchMode ? L10n.T("好了", "Done") : L10n.T("整理", "Tidy"), 16f,
                        274f, 0f, 98f, 36f, delegate { SetBatchMode(!_batchMode); });
                }
            }

            int slots = Mathf.Max(BoxColumns * BoxRows, pets.Count);
            for (int i = 0; i < slots && i < BoxColumns * BoxRows; i++)
            {
                float x = (i % BoxColumns) * CellStep;
                float y = BoxTop + (i / BoxColumns) * CellStep;
                if (i < pets.Count) CreatePetCell(pets[i], x, y);
                else CreateEmptyCell(i < capacity, x, y);
            }
        }

        private void CreatePetCell(PetNestPetRecord pet, float x, float y)
        {
            RectTransform cell = Region(_boxRoot, "Cell_" + pet.id, x, y, CellSize, CellSize);
            Image disc = CreateDisc(cell, "Disc", BossRushUIColors.SurfaceRaised);
            disc.raycastTarget = true;
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            Sprite sprite = PetNestUIPages.ResolveLineagePortrait(pet.lineageKey);
            bool away = pet.state == (int)PetNestPetState.OnExpedition;
            PetNestExpeditionRecord trip = away ? PetNestUIPages.FindActiveExpedition(pet) : null;
            bool onTheRoad = trip != null;
            if (sprite != null)
            {
                // 圆框里只露上半身：全身立绘放大、脚落在框外
                GameObject picture = ZombieModeUIHelper.CreateRect("Portrait", disc.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, 0f), new Vector2(CellSize * 1.42f, CellSize * 1.42f), new Vector2(0.5f, 1f));
                Image image = picture.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                if (onTheRoad) image.color = new Color(0.42f, 0.42f, 0.42f, 1f);
            }

            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            ZombieModeUIHelper.ApplyButtonColors(button, BossRushUIColors.SurfaceRaised,
                Color.Lerp(BossRushUIColors.SurfaceRaised, BossRushUIColors.Accent, 0.35f), BossRushUIColors.SurfaceRaised);
            SetEdge(disc, Color.clear);
            string petId = pet.id;
            button.onClick.AddListener(delegate { OnCellClicked(petId); });

            GameObject ringObject = ZombieModeUIHelper.CreateRect("Ring", cell, new Vector2(0.5f, 0.5f), new Vector2(CellSize + 2f, CellSize + 2f));
            Image ring = ringObject.AddComponent<Image>();
            ring.sprite = BossRushUI.GetStrokeSprite(32);
            ring.raycastTarget = false;
            _cells.Add(new PartnerCell { PetId = petId, Ring = ring });

            if (string.Equals(petId, PetNestService.Nest.deployedPetId, StringComparison.Ordinal)) CreateCellSeal(cell, L10n.T("随", "ON"));

            if (onTheRoad)
            {
                TextMeshProUGUI left = TextAt(cell, "Clock", string.Empty, 17f, 0f, 27f, CellSize, 30f,
                    TextAlignmentOptions.Center, BossRushHudColors.TextPrimary, true);
                TripClock clock = new TripClock { Text = left, Trip = trip, Short = true };
                WriteClock(clock);
                _boxClocks.Add(clock);
            }

            CreateLevelTag(cell, pet.level);
            if (pet.favorite)
            {
                TextAt(cell, "Favorite", "★", 18f, CellSize - 26f, -4f, 26f, 30f, TextAlignmentOptions.Center, BossRushUIColors.RarityLegendary);
            }
            if (_batchMode && _batchSelection.Contains(petId))
            {
                Image tick = CreateDisc(cell, "Ticked", new Color(BossRushUIColors.Danger.r, BossRushUIColors.Danger.g, BossRushUIColors.Danger.b, 0.72f));
                tick.raycastTarget = false;
                TextAt(cell, "Tick", "√", 34f, 0f, 14f, CellSize, 54f, TextAlignmentOptions.Center, BossRushUIColors.TextOnAccent, true);
            }
        }

        private static Image CreateDisc(Transform parent, string name, Color color)
        {
            GameObject disc = ZombieModeUIHelper.CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image image = disc.AddComponent<Image>();
            image.sprite = BossRushUI.GetRoundedSprite(32);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>头像右下角的等级：一枚墨底小牌压住立绘，白色的崽身上数字也读得清。</summary>
        private static void CreateLevelTag(Transform cell, int level)
        {
            GameObject shade = ZombieModeUIHelper.CreateRect("LevelShade", cell, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-1f, -1f), new Vector2(32f, 25f), new Vector2(1f, 0f));
            Image image = shade.AddComponent<Image>();
            image.sprite = BossRushUI.GetRoundedSprite(10);
            image.type = Image.Type.Sliced;
            image.color = new Color(0.05f, 0.045f, 0.04f, 0.94f);
            image.raycastTarget = false;
            TextAt(cell, "Level", level.ToString(), 18f, CellSize - 34f, CellSize - 27f, 34f, 31f,
                TextAlignmentOptions.Center, BossRushHudColors.TextPrimary, true);
        }

        private static void CreateCellSeal(Transform cell, string text)
        {
            RectTransform seal = BossRushInkSkin.CreateSeal(cell, text, 28f);
            seal.anchorMin = seal.anchorMax = new Vector2(0f, 1f);
            seal.anchoredPosition = new Vector2(12f, -12f);
            // 小印上的两个英文字母按共享印章的字号只剩 7 px，这里单独放大
            TextMeshProUGUI label = seal.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null && text.Length == 2) label.fontSizeMin = label.fontSizeMax = 12f;
        }

        /// <summary>空着的格子；还没扩建的更暗，点一下告诉玩家怎么扩。</summary>
        private void CreateEmptyCell(bool open, float x, float y)
        {
            RectTransform cell = Region(_boxRoot, open ? "Empty" : "Locked", x, y, CellSize, CellSize);
            Image disc = CreateDisc(cell, "Disc", new Color(0f, 0f, 0f, open ? 0.30f : 0.12f));
            Image ring = ZombieModeUIHelper.CreateRect("Ring", cell, new Vector2(0.5f, 0.5f), new Vector2(CellSize, CellSize)).AddComponent<Image>();
            ring.sprite = BossRushUI.GetStrokeSprite(32);
            ring.raycastTarget = false;
            Color edge = BossRushUIColors.Accent;
            ring.color = new Color(edge.r, edge.g, edge.b, open ? 0.16f : 0.04f);
            if (open) return;
            disc.raycastTarget = true;
            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = disc;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(delegate { ShowToast(PetNestUIPages.DescribeCapacityMilestone(), false); });
        }

        private void ApplyCellRing(PartnerCell cell, string selectedId)
        {
            if (cell.Ring == null) return;
            bool selected = !_batchMode && string.Equals(cell.PetId, selectedId, StringComparison.Ordinal);
            PetNestPetRecord pet = PetNestService.TryGetPet(cell.PetId);
            Color rest = BossRushUIColors.Stroke;
            if (pet != null && pet.shiny) rest = BossRushUIColors.RarityLegendary;
            else if (pet != null && PetNestChroma.HasChroma(pet))
            {
                Color chroma;
                PetNestChromaColor frame = PetNestChroma.Find(pet.chromaA);
                if (frame != null && TryParseHexColor(frame.TextHex, out chroma)) rest = chroma;
            }
            Color target = selected ? BossRushUIColors.Accent : new Color(rest.r, rest.g, rest.b, Mathf.Min(rest.a, 0.85f));
            PetNestColorTween.Play(cell.Ring, cell.Ring.color, target, SelectFadeSeconds);
            float size = selected ? CellSize + 10f : CellSize + 2f;
            cell.Ring.rectTransform.sizeDelta = new Vector2(size, size);
        }

        private void OnCellClicked(string petId)
        {
            if (_batchMode)
            {
                string refusal = PetNestUIPages.DescribeReleaseRefusal(PetNestService.TryGetPet(petId));
                if (refusal != null) ShowToast(refusal, true);
                else
                {
                    ToggleBatch(petId);
                    Refresh();
                }
                return;
            }
            if (string.Equals(petId, _selectedPetId, StringComparison.Ordinal) && !_pickingTrip) return;
            _selectedPetId = petId;
            _pickingTrip = false;
            Refresh();
        }

        #endregion

        #region 立绘

        private void RenderStage(PetNestPetRecord pet)
        {
            string signature = pet == null
                ? "none" + PetNestService.IsSaveReadOnly
                : pet.id + "|" + PetNestService.GetDecoratedPetName(pet) + "|" + pet.favorite + "|" + L10n.IsChinese
                    + "|" + PetNestUIPages.DescribeBond(pet) + "|" + pet.memories;
            if (string.Equals(signature, _stageSignature, StringComparison.Ordinal)) return;
            bool changed = _stageSignature == null || pet == null || !_stageSignature.StartsWith(pet.id + "|", StringComparison.Ordinal);
            _stageSignature = signature;
            ClearRegion(_stageRoot);
            _stagePortrait = null;
            _stageBreath = null;
            _stageMemory = null;

            PetNestLineageInfo lineage = null;
            if (pet != null) PetNestLineageCatalog.TryGet(pet.lineageKey, out lineage);
            Color element = ElementInk(lineage != null ? lineage.Element : ElementTypes.physics);
            CreateStageInk(element);
            if (pet == null) return;

            // 先立绘后文字：名字压在立绘上面
            GameObject shadow = ZombieModeUIHelper.CreateRect("Shadow", _stageRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 72f), new Vector2(320f, 64f), new Vector2(0.5f, 0.5f));
            Image shade = shadow.AddComponent<Image>();
            shade.sprite = BossRushInkSkin.GetGlowSprite();
            shade.color = new Color(0f, 0f, 0f, 0.9f);
            shade.raycastTarget = false;

            GameObject holder = ZombieModeUIHelper.CreateRect("Portrait", _stageRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 40f), new Vector2(StagePortraitSize, StagePortraitSize), new Vector2(0.5f, 0f));
            _stagePortrait = holder.GetComponent<RectTransform>();
            Sprite sprite = PetNestUIPages.ResolveLineagePortrait(pet.lineageKey);
            if (sprite != null)
            {
                GameObject body = ZombieModeUIHelper.CreateRect("Body", holder.transform, Vector2.zero, Vector2.one,
                    Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
                Image image = body.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                _stageBreath = body.AddComponent<PetNestPortraitBreath>();
                image.raycastTarget = true;
                Button touch = body.AddComponent<Button>();
                touch.transition = Selectable.Transition.None;
                string touched = pet.id;
                touch.onClick.AddListener(delegate { TouchPortrait(touched); });
            }

            TextMeshProUGUI name = TextAt(_stageRoot, "Name", PetNestService.GetDecoratedPetName(pet), 34f, 8f, 0f, 320f, 54f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary, true);
            name.enableWordWrapping = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 22f;
            name.fontSizeMax = 34f;
            if (pet.shiny) PetNestShinyTextShimmer.Attach(name);
            RectTransform stroke = BossRushInkSkin.CreateBrushStroke(_stageRoot, "NameStroke", new Vector2(200f, 10f), Vector2.zero, BossRushUIColors.Accent);
            stroke.anchorMin = stroke.anchorMax = new Vector2(0f, 1f);
            stroke.pivot = new Vector2(0f, 1f);
            stroke.anchoredPosition = new Vector2(6f, -52f);
            TextAt(_stageRoot, "Lineage", PetNestUIPages.DescribeKind(pet, lineage), 17f, 8f, 66f, 420f, 30f,
                TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);

            TextAt(_stageRoot, "Bond", PetNestUIPages.DescribeBond(pet), 17f, 8f, 94f, 420f, 30f,
                TextAlignmentOptions.Left, BossRushUIColors.Accent);
            _stageMemory = TextAt(_stageRoot, "Memory", PetNestBond.Recall(pet, _memoryTurn), 17f,
                20f, PartnerSize.y - 34f, StageWidth - 40f, 30f, TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);

            string petId = pet.id;
            bool favorite = pet.favorite;
            Button star = QuietButtonAt(_stageRoot, "Favorite", "★", 22f, 336f, 6f, 46f, 42f, delegate { ToggleFavorite(petId, !favorite); });
            TextMeshProUGUI mark = star.GetComponentInChildren<TextMeshProUGUI>();
            if (mark != null) mark.color = favorite ? BossRushUIColors.RarityLegendary : BossRushUIColors.TextSecondary;
            QuietButtonAt(_stageRoot, "Rename", L10n.T("改名", "Rename"), 16f, 388f, 6f, 84f, 42f, delegate { OpenRename(petId); });

            if (!changed) return;
            PetNestFadeIn.Play(holder, 0f, 0.28f);
            BossRushInkSkin.PlayBrushWrite(stroke, 0.05f, 0.35f);
            if (pet.shiny)
            {
                PetNestUIBurst.Play(_stageRoot, new Vector2(0f, -30f), 360f, BossRushUIColors.RarityLegendary, BossRushUIColors.Accent, 10);
            }
        }

        /// <summary>点一下它：凑过来应你一声，再想起你们的一件事。</summary>
        private void TouchPortrait(string petId)
        {
            PetNestPetRecord pet = PetNestService.TryGetPet(petId);
            if (pet == null) return;
            if (_stageBreath != null) _stageBreath.Lean();
            PetNestVoice.Speak(PetNestCareService.FindOnField(petId) ?? CharacterMainControl.Main, pet, false);
            if (_stageMemory == null) return;
            _memoryTurn++;
            _stageMemory.text = PetNestBond.Recall(pet, _memoryTurn);
            PetNestFadeIn.Play(_stageMemory.gameObject, 0f, 0.45f);
        }

        /// <summary>立绘背后那团墨：按血脉的元素染一点颜色。</summary>
        private void CreateStageInk(Color element)
        {
            GameObject wash = ZombieModeUIHelper.CreateRect("InkWash", _stageRoot, new Vector2(0.5f, 0.5f), new Vector2(560f, 560f));
            wash.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -36f);
            Image ink = wash.AddComponent<Image>();
            ink.sprite = BossRushInkSkin.GetBlotSprite();
            ink.color = new Color(element.r, element.g, element.b, 0.34f);
            ink.raycastTarget = false;
            GameObject core = ZombieModeUIHelper.CreateRect("InkGlow", _stageRoot, new Vector2(0.5f, 0.5f), new Vector2(420f, 420f));
            core.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -20f);
            Image glow = core.AddComponent<Image>();
            glow.sprite = BossRushInkSkin.GetGlowSprite();
            glow.color = new Color(element.r, element.g, element.b, 0.38f);
            glow.raycastTarget = false;
        }

        private static Color ElementInk(ElementTypes element)
        {
            switch (element)
            {
                case ElementTypes.fire: return new Color(0.80f, 0.30f, 0.14f);
                case ElementTypes.poison: return new Color(0.46f, 0.58f, 0.20f);
                case ElementTypes.electricity: return new Color(0.84f, 0.66f, 0.20f);
                case ElementTypes.space: return new Color(0.48f, 0.34f, 0.70f);
                case ElementTypes.ghost: return new Color(0.34f, 0.54f, 0.54f);
                case ElementTypes.ice: return new Color(0.38f, 0.62f, 0.78f);
                default: return new Color(0.62f, 0.52f, 0.38f);
            }
        }

        private void ToggleFavorite(string petId, bool favorite)
        {
            string reason;
            bool ok = PetNestService.TrySetFavorite(petId, favorite, out reason);
            ReportAction(ok, reason, favorite ? L10n.T("点上星星了，它不会被送走", "Starred. It won't be sent away") : null);
            Refresh();
        }

        #endregion
    }
}
