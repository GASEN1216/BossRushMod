using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ink = BossRush.BossRushHudColors;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 官方界面或暂停盖住画面时，字和读秒一起停下，回来接着读。
    internal sealed class MyriadCaptionVisibility : MonoBehaviour
    {
        internal MyriadCaption owner;
        private void LateUpdate()
        {
            var canvas = owner.Canvas;
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (visible) owner.Advance(Time.deltaTime);
        }
    }

    // 剧情里的整句话。官方通知一条只留一秒多，长句读不完。这里按字数留时间，一句念完再上下一句。
    internal sealed class MyriadCaption : IDisposable
    {
        // 首领名条在 .79，血条在更上面，主角在正中。字幕落在名条与主角之间。
        internal const float Perch = .68f;
        private const float In = .18f, Out = .30f;
        private readonly Canvas canvas;
        private readonly CanvasGroup group;
        private readonly RectTransform page;
        private readonly Queue<string> waiting = new Queue<string>(3);
        internal readonly TextMeshProUGUI Line;
        private float age, hold;
        private bool snap;
        internal Canvas Canvas { get { return canvas; } }
        internal float LastReadAt { get; private set; }
        internal bool Speaking { get { return canvas && canvas.gameObject.activeSelf; } }

        internal MyriadCaption(string name)
        {
            canvas = BossRushUI.CreateCanvasRoot(name, BossRushUILayers.Hud, false);
            canvas.gameObject.SetActive(false);
            canvas.gameObject.AddComponent<MyriadCaptionVisibility>().owner = this;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(canvas.transform, false);
            page.sizeDelta = new Vector2(1040, 92);
            Rest(Perch);
            // 字后垫一道淡墨。金光、白墙和火色上都看得清，不另加边框。
            var wash = new GameObject("Wash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            wash.transform.SetParent(page, false);
            wash.rectTransform.sizeDelta = new Vector2(1120, 118);
            wash.sprite = BossRushInkSkin.GetBrushSprite();
            var tint = Ink.BackdropStrong;
            tint.a = .46f;
            wash.color = tint;
            wash.raycastTarget = false;
            Line = ZombieModeUIHelper.CreateText("Words", page, "", 27f, Vector2.zero,
                new Vector2(980, 86), TextAlignmentOptions.Center, Ink.TextPrimary);
            Line.enableAutoSizing = true;
            Line.fontSizeMin = 19f;
            Line.fontSizeMax = 27f;
            Line.raycastTarget = false;
            BossRushUIKit.ApplyWorldTextOutline(Line);
        }

        internal void Rest(float height)
        {
            page.anchorMin = page.anchorMax = new Vector2(.5f, height);
            page.anchoredPosition = Vector2.zero;
        }

        // 中文一秒约十个字，英文一秒约二十四个字母，再加起头的一眼。
        internal static float Reading(string words)
        {
            float time = 1f;
            foreach (char c in words) time += c > 0x2e7f ? .095f : .042f;
            return Mathf.Clamp(time, 1.7f, 7.2f);
        }

        // 接在前一句后头念，不顶掉它。
        internal void Tell(string words)
        {
            if (Speaking) waiting.Enqueue(words);
            else Say(words, Reading(words));
        }

        internal void Say(string words, float seconds, bool sudden = false)
        {
            Line.text = words;
            hold = seconds;
            age = 0;
            snap = sudden;
            group.alpha = sudden ? 1 : 0;
            canvas.gameObject.SetActive(true);
        }

        internal void Advance(float delta)
        {
            if (delta > 0f) LastReadAt = Time.time;
            age += delta;
            if (age >= hold)
            {
                if (waiting.Count > 0) { var next = waiting.Dequeue(); Say(next, Reading(next)); }
                else canvas.gameObject.SetActive(false);
                return;
            }
            group.alpha = snap ? 1 : Mathf.SmoothStep(0, 1, age / In) * Mathf.SmoothStep(0, 1, (hold - age) / Out);
        }

        internal void Clear()
        {
            waiting.Clear();
            if (canvas) canvas.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Clear();
            if (canvas) Object.Destroy(canvas.gameObject);
        }
    }
}
