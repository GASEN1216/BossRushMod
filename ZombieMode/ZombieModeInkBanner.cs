// ============================================================================
// ZombieModeInkBanner.cs - 尸潮水墨横幅（替代官方 NotificationText 的那条大字通知）
// ============================================================================
// 尸潮里的大字通知原来走 ModBehaviour.ShowBigBanner → 官方 NotificationText（一行白字、黑底条），
// 和本模组其它水墨界面不是一路。这里改成墨笔底衬上一行宣纸色字，分三档：
//   Info   小字一笔：墨底扫开、字淡入，停 1.8 秒淡出；不出声。
//   Alert  中字：墨底写出、字随笔势从左到右扫开、鎏金一笔落在字下，配笔刷声；警示与奖励用它。
//   Horde  尸团：画面上下两道墨幅压进来，正中一行超大字（自动缩放到约半屏宽），朱砂粗笔压底、右侧落「尸团」朱印、
//          整块从 1.08 倍沉到原大，配一声战鼓。
// 一次只演一件事：前一条还在时后来的排队（最多 4 条，同文去重；排满时 Alert 可替换最早的 Info）；
//   尸团横幅插队到最前，并让场上的非尸团横幅立刻收尾。有排队时停留时间缩短到六成。
// 画在自己的根画布上（ZombieHud 层，与丧尸 HUD 同层）：失败 / 撤离成功的横幅出现时 HUD 已经销毁，不能挂在 HUD 下面。
// 每帧检查官方 HUD 显隐与暂停（登记 PersistentHudVisibilityGuard），切场景时也藏。隐藏时继续计时，过期不补演。
// 文本由调用方按当前语言解析好；这里去掉颜色 / 字号标签、换行压成一行，统一用 HUD 宣纸色。
// 清理：画布随场景销毁；模块销毁经 ZombieModeRuntimeModule.OnDestroy → ResetStaticCaches 清掉场上与队列。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>尸潮水墨横幅的三档。</summary>
    internal enum ZombieModeInkBannerTone
    {
        Info = 0,
        Alert = 1,
        Horde = 2
    }

    internal sealed class ZombieModeInkBanner : MonoBehaviour
    {
        private const string RootName = "BossRush_ZombieInkBanner";
        internal const int QueueCap = 4;
        private const float LineAnchorY = 0.735f;
        private const float HordeAnchorY = 0.58f;
        private const float LineMaxWidth = 1240f;
        private const float HordeMaxWidth = 900f;
        private const float CutFadeSeconds = 0.25f;

        private struct Entry
        {
            internal string Text;
            internal ZombieModeInkBannerTone Tone;
        }

        private static readonly Regex StripTags = new Regex(@"</?(?:color|size|b|i|u|alpha|mark)(?:=[^>]*)?>", RegexOptions.IgnoreCase);
        private static ZombieModeInkBanner current;
        private static readonly List<Entry> pending = new List<Entry>(QueueCap);

        private Canvas canvas;
        private CanvasGroup rootGroup;
        private string text;
        private ZombieModeInkBannerTone tone;
        private bool built;
        private bool finished;
        private float age;
        private float revealSeconds;
        private float holdSeconds;
        private float fadeSeconds;
        private float cutAt = -1f;

        /// <summary>还没露面就一直被挡着的横幅最多等这么久，过了就不演。</summary>
        private const float HiddenLifeSeconds = 3f;

        /// <summary>出一条横幅（文本已按当前语言解析好）。空串不演。</summary>
        internal static void Show(string text, ZombieModeInkBannerTone tone)
        {
            string clean = Normalize(text);
            if (string.IsNullOrEmpty(clean)) return;
            if (current != null && !current.finished && string.Equals(current.text, clean, StringComparison.Ordinal)) return;
            for (int i = 0; i < pending.Count; i++)
            {
                if (string.Equals(pending[i].Text, clean, StringComparison.Ordinal)) return;
            }

            Entry entry = new Entry { Text = clean, Tone = tone };
            if (current == null)
            {
                Open(entry);
                return;
            }

            if (tone == ZombieModeInkBannerTone.Horde)
            {
                if (pending.Count >= QueueCap)
                {
                    pending.RemoveAt(pending.Count - 1);
                }
                pending.Insert(0, entry);
                if (current.tone != ZombieModeInkBannerTone.Horde) current.CutShort();
                return;
            }

            if (pending.Count >= QueueCap)
            {
                int info = pending.FindIndex(e => e.Tone == ZombieModeInkBannerTone.Info);
                if (info < 0 || tone == ZombieModeInkBannerTone.Info) return;
                pending.RemoveAt(info);
            }
            pending.Add(entry);
        }

        private static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = StripTags.Replace(raw, string.Empty).Replace("\r", string.Empty).Replace("\n", "  ");
            return s.Trim();
        }

        private static void Open(Entry entry)
        {
            Canvas root = null;
            try
            {
                root = BossRushUI.CreateCanvasRoot(RootName, BossRushUILayers.ZombieHud, false);
                ZombieModeInkBanner banner = root.gameObject.AddComponent<ZombieModeInkBanner>();
                banner.canvas = root;
                banner.text = entry.Text;
                banner.tone = entry.Tone;
                banner.rootGroup = root.gameObject.AddComponent<CanvasGroup>();
                banner.rootGroup.blocksRaycasts = false;
                banner.rootGroup.interactable = false;
                root.enabled = false;
                current = banner;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 水墨横幅创建失败: " + e.Message);
                if (root != null) Destroy(root.gameObject);
            }
        }

        /// <summary>尸团插队：场上这条马上淡出。</summary>
        private void CutShort()
        {
            if (finished) return;
            float holdEnd = revealSeconds + holdSeconds;
            if (!built || age < holdEnd) cutAt = age;
        }

        private void LateUpdate()
        {
            if (canvas == null || rootGroup == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused() && !global::SceneLoader.IsSceneLoading;
            canvas.enabled = visible;
            if (!visible)
            {
                // 暂停、结算页挡着的时间也算寿命：关掉选卡页后不补演过时的横幅（「第 N 波已肃清」会接在选卡之后冒出来）。
                age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (age >= (built ? revealSeconds + holdSeconds + fadeSeconds : HiddenLifeSeconds)) Finish();
                return;
            }
            try
            {
                if (!built)
                {
                    built = true;
                    Build();
                }
                age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float holdEnd;
                float fade;
                if (cutAt >= 0f)
                {
                    holdEnd = cutAt;
                    fade = CutFadeSeconds;
                }
                else
                {
                    holdEnd = revealSeconds + (pending.Count > 0 ? holdSeconds * 0.6f : holdSeconds);
                    fade = fadeSeconds;
                }
                if (age < holdEnd) return;
                float k = Mathf.Clamp01((age - holdEnd) / fade);
                rootGroup.alpha = 1f - BossRushUI.SmoothStep(k);
                if (k >= 1f) Finish();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 水墨横幅播放失败: " + e.Message);
                Destroy(gameObject);
            }
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (ReferenceEquals(current, this)) current = null;
            Destroy(gameObject);
            if (pending.Count == 0) return;
            Entry next = pending[0];
            pending.RemoveAt(0);
            Open(next);
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(current, this)) return;
            // 不是自己演完（切图、模块清理）：排着的几条已经过时，一起丢掉。
            current = null;
            pending.Clear();
        }

        /// <summary>模块销毁（经 ZombieModeRuntimeModule.OnDestroy）：场上那条销毁、队列清空。</summary>
        internal static void ResetStaticCaches()
        {
            ZombieModeInkBanner banner = current;
            current = null;
            pending.Clear();
            if (banner != null && banner.gameObject != null) Destroy(banner.gameObject);
        }

        // ── 画面 ──

        private void Build()
        {
            switch (tone)
            {
                case ZombieModeInkBannerTone.Horde:
                    BuildHorde();
                    break;
                case ZombieModeInkBannerTone.Alert:
                    BuildLine(30f, 14f, 0.86f, true);
                    break;
                default:
                    BuildLine(21f, 6f, 0.78f, false);
                    break;
            }
        }

        private TextMeshProUGUI CreateLabel(Transform parent, float fontSize, float spacing, float width)
        {
            TextMeshProUGUI label = ZombieModeUIHelper.CreateText("Text", parent, text, fontSize,
                Vector2.zero, new Vector2(width, fontSize * 1.45f + 4f), TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
            BossRushUI.ApplyGameFont(label);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = spacing;
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            label.margin = Vector4.zero;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>量出整行宽度；超过 <paramref name="maxWidth"/> 时按比例缩字号（不低于 <paramref name="minSize"/>）。</summary>
        private float FitFont(Transform parent, ref float fontSize, float spacing, float maxWidth, float minSize)
        {
            TextMeshProUGUI probe = CreateLabel(parent, fontSize, spacing, 4000f);
            float width = probe.GetPreferredValues(text).x;
            if (width > maxWidth)
            {
                fontSize = Mathf.Max(minSize, fontSize * maxWidth / width);
                probe.fontSize = fontSize;
                width = probe.GetPreferredValues(text).x;
            }
            Destroy(probe.gameObject);
            return Mathf.Min(width + 8f, maxWidth + 8f);
        }

        // Info / Alert：画面上方一行，墨笔底衬 + 宣纸色字。
        private void BuildLine(float fontSize, float cjkSpacing, float washAlpha, bool alert)
        {
            revealSeconds = alert ? 0.7f : 0.35f;
            holdSeconds = alert ? 2.2f : 1.8f;
            fadeSeconds = alert ? 0.6f : 0.5f;

            GameObject center = ZombieModeUIHelper.CreateRect("Banner", canvas.transform, new Vector2(0.5f, LineAnchorY),
                new Vector2(LineMaxWidth + 200f, fontSize * 2.6f));
            RectTransform centerRect = center.GetComponent<RectTransform>();
            BossRushInkMotion motion = BossRushInkMotion.For(center);
            float spacing = BossRushInkWidgets.IsMostlyLatin(text) ? 1f : cjkSpacing;
            float textWidth = FitFont(center.transform, ref fontSize, spacing, LineMaxWidth, fontSize * 0.72f);

            Color wash = BossRushInkColors.InkWash;
            wash.a = washAlpha;
            RectTransform underlay = BossRushInkSkin.CreateBrushStroke(center.transform, "Underlay",
                new Vector2(textWidth + fontSize * (alert ? 4.4f : 4f), fontSize * (alert ? 1.9f : 2f)),
                new Vector2(0f, fontSize * 0.04f), wash);
            BossRushInkSkin.PlayBrushWrite(underlay, 0f, alert ? 0.34f : 0.26f, motion);

            if (alert)
            {
                GameObject mask = ZombieModeUIHelper.CreateRect("TextMask", center.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(textWidth, fontSize * 1.45f + 4f));
                mask.AddComponent<RectMask2D>();
                TextMeshProUGUI label = CreateLabel(mask.transform, fontSize, spacing, textWidth);
                BossRushUIKit.ApplyWorldTextOutline(label);
                RectTransform labelRect = label.rectTransform;
                labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0.5f);
                labelRect.pivot = new Vector2(0.5f, 0.5f);
                labelRect.anchoredPosition = new Vector2(textWidth * 0.5f, 0f);
                BossRushInkSkin.PlayBrushWrite(mask.GetComponent<RectTransform>(), 0.08f, 0.38f, motion);

                RectTransform gold = BossRushInkSkin.CreateBrushStroke(center.transform, "GoldStroke",
                    new Vector2(textWidth * 0.86f, 6f), new Vector2(0f, -fontSize * 0.8f), BossRushInkColors.Gold);
                BossRushInkSkin.PlayBrushWrite(gold, 0.3f, 0.32f, motion);

                centerRect.localScale = Vector3.one * 0.97f;
                motion.Add(0f, 0.5f, true, t => { if (centerRect != null) centerRect.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, t); });
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxBrushSweep);
            }
            else
            {
                TextMeshProUGUI label = CreateLabel(center.transform, fontSize, spacing, textWidth);
                BossRushUIKit.ApplyWorldTextOutline(label);
                CanvasGroup textGroup = label.gameObject.AddComponent<CanvasGroup>();
                textGroup.alpha = 0f;
                motion.Add(0.06f, 0.3f, false, t => { if (textGroup != null) textGroup.alpha = t; });
            }
        }

        // Horde：上下墨幅压进 + 正中超大字 + 朱砂粗笔 + 「尸团」朱印 + 战鼓。
        private void BuildHorde()
        {
            revealSeconds = 1.1f;
            holdSeconds = 2.1f;
            fadeSeconds = 0.7f;

            Transform root = canvas.transform;
            BossRushInkMotion motion = BossRushInkMotion.For(gameObject);
            const float bandHeight = 112f;
            RectTransform top = CreateBand(root, "BandTop", 1f, bandHeight);
            RectTransform bottom = CreateBand(root, "BandBottom", 0f, bandHeight);
            motion.Add(0f, 0.3f, true, t =>
            {
                if (top != null) top.anchoredPosition = new Vector2(0f, Mathf.Lerp(bandHeight, 0f, t));
                if (bottom != null) bottom.anchoredPosition = new Vector2(0f, Mathf.Lerp(-bandHeight, 0f, t));
            });

            GameObject center = ZombieModeUIHelper.CreateRect("Center", root, new Vector2(0.5f, HordeAnchorY), new Vector2(1600f, 520f));
            RectTransform centerRect = center.GetComponent<RectTransform>();
            bool latin = BossRushInkWidgets.IsMostlyLatin(text);
            float spacing = latin ? 6f : 24f;
            float fontSize = latin ? 120f : 240f;
            float textWidth = FitFont(center.transform, ref fontSize, spacing, HordeMaxWidth, 84f);

            GameObject glowObj = ZombieModeUIHelper.CreateRect("Glow", center.transform, new Vector2(0.5f, 0.5f),
                new Vector2(textWidth * 1.5f + fontSize * 2f, fontSize * 2.6f));
            Image glow = glowObj.AddComponent<Image>();
            glow.sprite = BossRushInkSkin.GetGlowSprite();
            glow.raycastTarget = false;
            Color glowColor = BossRushInkColors.Cinnabar;
            glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
            motion.Add(0.1f, 0.6f, true, t => { if (glow != null) glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.34f * t); });

            // 大字底衬：整张笔画贴图等比拉大（九宫格只适合细笔，拉到两三百高笔肚会撕成台阶），遮罩从左往右写出。
            Color wash = BossRushInkColors.InkWash;
            wash.a = 0.9f;
            Vector2 underlaySize = new Vector2(textWidth + fontSize * 2f, fontSize * 1.55f);
            GameObject underlayMask = ZombieModeUIHelper.CreateRect("Underlay", center.transform, new Vector2(0.5f, 0.5f), underlaySize);
            RectTransform underlay = underlayMask.GetComponent<RectTransform>();
            underlay.anchoredPosition = new Vector2(-fontSize * 0.12f, fontSize * 0.04f);
            underlayMask.AddComponent<RectMask2D>();
            GameObject underlayInk = ZombieModeUIHelper.CreateRect("Brush", underlayMask.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, underlaySize, new Vector2(0f, 0.5f));
            Image underlayImage = underlayInk.AddComponent<Image>();
            underlayImage.sprite = BossRushInkSkin.GetBrushSprite();
            underlayImage.type = Image.Type.Simple;
            underlayImage.color = wash;
            underlayImage.raycastTarget = false;
            BossRushInkSkin.PlayBrushWrite(underlay, 0.06f, 0.42f, motion);

            GameObject mask = ZombieModeUIHelper.CreateRect("TextMask", center.transform, new Vector2(0.5f, 0.5f),
                new Vector2(textWidth, fontSize * 1.45f + 4f));
            mask.AddComponent<RectMask2D>();
            TextMeshProUGUI label = CreateLabel(mask.transform, fontSize, spacing, textWidth);
            BossRushUIKit.ApplyWorldTextOutline(label);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0.5f);
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = new Vector2(textWidth * 0.5f, 0f);
            BossRushInkSkin.PlayBrushWrite(mask.GetComponent<RectTransform>(), 0.16f, 0.5f, motion);

            RectTransform stroke = BossRushInkSkin.CreateBrushStroke(center.transform, "CinnabarStroke",
                new Vector2(textWidth * 0.92f, Mathf.Max(10f, fontSize * 0.08f)), new Vector2(0f, -fontSize * 0.7f), BossRushInkColors.Cinnabar);
            BossRushInkSkin.PlayBrushWrite(stroke, 0.5f, 0.36f, motion);

            RectTransform seal = BossRushInkSkin.CreateSeal(center.transform, L10n.T("BossRush_ZombieMode_Banner_SealHorde"),
                Mathf.Clamp(fontSize * 0.5f, 52f, 96f));
            if (seal != null)
            {
                seal.anchoredPosition = new Vector2(textWidth * 0.5f + fontSize * 0.55f, fontSize * 0.2f);
                seal.localRotation = Quaternion.Euler(0f, 0f, -6f);
                Image sealImage = seal.GetComponent<Image>();
                if (sealImage != null) sealImage.color = BossRushInkColors.Cinnabar;
                BossRushInkSkin.StampSeal(seal, centerRect, 0.78f);
            }

            centerRect.localScale = Vector3.one * 1.08f;
            motion.Add(0f, 0.9f, true, t => { if (centerRect != null) centerRect.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, t); });
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxWarDrum);
        }

        private static RectTransform CreateBand(Transform root, string name, float edge, float height)
        {
            GameObject band = ZombieModeUIHelper.CreateRect(name, root, new Vector2(0f, edge), new Vector2(1f, edge),
                Vector2.zero, new Vector2(0f, height), new Vector2(0.5f, edge));
            Image image = band.AddComponent<Image>();
            image.sprite = BossRushInkSkin.GetSurfaceSprite();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.6f;
            image.color = new Color(BossRushInkColors.InkWash.r, BossRushInkColors.InkWash.g, BossRushInkColors.InkWash.b, 0.8f);
            image.raycastTarget = false;
            return band.GetComponent<RectTransform>();
        }
    }
}
