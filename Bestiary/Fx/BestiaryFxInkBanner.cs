// ============================================================================
// BestiaryFxInkBanner.cs - 百兽志特效库：事件开场那一句水墨横幅（FX-B2；计划 753 行「事件只说见闻，不讲规则」、6.13「世界事件」）
// ============================================================================
// 世界事件（赤月夜、兽潮、斥候、猎杀队）与岚潮外溢的那一句见闻，原来走官方右侧提示条；改成画面上方居中一道水墨横幅：
//   墨笔底衬上一行宣纸大字，背后一滴墨洇开，鎏金一笔从左到右写出来（全部复用 BossRushInkSkin：CreateBrushTitle + PlayInkReveal，
//   墨底鎏金、笔刷扫过的声音由它出），停三秒多，再慢慢淡出、自毁。不常驻。
// 三行：看到画面上方居中一行水墨大字（一句见闻，不讲规则）；起 0.9 秒（墨洇开、字淡入、金笔写出），承 3.2 秒，收 1.1 秒淡出；
//   墨、宣纸米、鎏金，横幅宽不过 900（本库画布单位）。
// 一次只演一件事：前一句还在时，后来的排队（最多 3 句，再多丢掉并计数），前一句淡完才出下一句。
// 双门：每帧经官方 HUD 显隐与暂停双门（登记 PersistentHudVisibilityGuard）；被挡住时整块不画、计时也停住，等界面关了 / 不暂停了接着演。
// 中英双语：调用方在取用时解析好那一句（LocalizationHelper / L10n.T），这里只管画。不改 Common/UI/BossRushUI.cs。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxInkBanner : MonoBehaviour
    {
        internal const float RevealSeconds = 0.9f, HoldSeconds = 3.2f, FadeSeconds = 1.1f, FontSize = 30f, AnchorY = 0.72f;
        internal const int QueueCap = 3;

        private static BestiaryFxInkBanner current;
        private static readonly List<string> pending = new List<string>(QueueCap);

        /// <summary>读数（全自动验收 / F3）：真演出过几句、排满丢掉几句、最近一句。</summary>
        internal static int ShownCount, Dropped;
        internal static string LastText;
        /// <summary>读数：上一句从出现到淡完演了几秒（被挡住的时间不算；按时淡出应约等于 TotalSeconds）。</summary>
        internal static float LastSeconds;
        internal static BestiaryFxInkBanner Current { get { return current; } }
        internal static int Pending { get { return pending.Count; } }
        internal static float TotalSeconds { get { return RevealSeconds + HoldSeconds + FadeSeconds; } }
#if BOSSRUSH_DEV
        /// <summary>全自动验收：当作暂停 / 官方界面挡着（只会让横幅藏起来、计时停住，不会让它显示）。</summary>
        internal static bool DevHoldHidden;
#endif

        private Canvas canvas;
        private RectTransform panel;
        private CanvasGroup inkGroup;
        private float age;
        private bool finished;

        /// <summary>读数：演了几秒（被挡住的时间不算）、这一刻的浓度、画布这一刻画不画。</summary>
        internal float Age { get { return age; } }
        internal float Alpha { get { return inkGroup != null ? inkGroup.alpha : 0f; } }
        internal bool CanvasVisible { get { return canvas != null && canvas.enabled; } }

        /// <summary>出一句（已按当前语言解析好）。前一句还在就排队；空串不演。anchorY 是屏幕上多高。</summary>
        internal static void Show(string text, float anchorY = AnchorY)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (current != null)
            {
                if (pending.Count < QueueCap) pending.Add(text);
                else Dropped++;
                return;
            }
            Open(text, anchorY);
        }

        private static void Open(string text, float anchorY = AnchorY)
        {
            Canvas root = null;
            try
            {
                root = BossRushUI.CreateCanvasRoot("BossRush_BestiaryInkBanner", BossRushUILayers.Hud, false);
                if (root == null) return;
                GameObject holder = ZombieModeUIHelper.CreateRect("Banner", root.transform, new Vector2(0.5f, anchorY), new Vector2(900f, FontSize * 2.4f));
                RectTransform rect = holder.GetComponent<RectTransform>();
                RectTransform title = BossRushInkSkin.CreateBrushTitle(holder.transform, text, null, FontSize, onScene: true);
                title.anchoredPosition = Vector2.zero;
                BestiaryFxInkBanner fx = root.gameObject.AddComponent<BestiaryFxInkBanner>();
                fx.canvas = root;
                fx.panel = rect;
                BossRushInkSkin.PlayInkReveal(rect, onScene: true);
                fx.inkGroup = rect.GetComponent<CanvasGroup>();
                current = fx;
                ShownCount++;
                LastText = text;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("水墨横幅", e);
                if (root != null) Destroy(root.gameObject);
            }
        }

        private void LateUpdate()
        {
            if (canvas == null || inkGroup == null || panel == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
#if BOSSRUSH_DEV
            if (DevHoldHidden) visible = false;
#endif
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float fadeAt = RevealSeconds + HoldSeconds;
                if (age < fadeAt) return;
                float k = Mathf.Clamp01((age - fadeAt) / FadeSeconds);
                inkGroup.alpha = 1f - BossRushUI.SmoothStep(k);
                if (k >= 1f) Finish();
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("水墨横幅", e);
                Destroy(gameObject);
            }
        }

        /// <summary>淡完：自毁，排着的下一句接着出。</summary>
        private void Finish()
        {
            if (finished) return;
            finished = true;
            LastSeconds = age;
            if (ReferenceEquals(current, this)) current = null;
            Destroy(gameObject);
            if (pending.Count == 0) return;
            string next = pending[0];
            pending.RemoveAt(0);
            Open(next);
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(current, this)) return;
            // 不是自己淡完（换图、模块清理）：排着的几句已经过时，一起丢掉。
            current = null;
            pending.Clear();
        }

        /// <summary>模块销毁（经 BestiaryAbilityFx.ResetFxB2Caches）：场上那句销毁、队列清空、读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
            pending.Clear();
            ShownCount = 0;
            Dropped = 0;
            LastText = null;
            LastSeconds = 0f;
#if BOSSRUSH_DEV
            DevHoldHidden = false;
#endif
        }
    }
}
