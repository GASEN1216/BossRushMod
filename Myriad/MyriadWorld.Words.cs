using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    // 局内的字从这里出去：交互名登记一次，玩家中途换语言时一起重写。剧情整句走字幕。
    internal sealed partial class MyriadWorld
    {
        private readonly List<KeyValuePair<string, string>> signs = new List<KeyValuePair<string, string>>(48);
        private bool signsChinese;
        private MyriadCaption narration;
        private bool signingLayout;
        private Vector2 regularLine, regularWash;
        internal bool Narrating { get { return narration != null && narration.Speaking; } }

        private void Sign(string key, string line)
        {
            if (signs.Count == 0) signsChinese = L10n.IsChinese;
            LocalizationHelper.InjectLocalization(key, MyriadLines.Text(line));
            foreach (var old in signs) if (old.Key == key) return;
            signs.Add(new KeyValuePair<string, string>(key, line));
        }

        private void TickWords()
        {
            if (signsChinese == L10n.IsChinese) return;
            signsChinese = L10n.IsChinese;
            foreach (var sign in signs) LocalizationHelper.InjectLocalization(sign.Key, MyriadLines.Text(sign.Value));
            MyriadRoster.Label();
        }

        // 拉镜时空枕从正中穿过上沿，门前的人也跟着升高。两句始终共用右上的留白。
        // 展开式画布至少 1920 × 1080，纸墨边距在最窄画布上也避开右上操作键。
        private void PlaceSigning(bool active)
        {
            if (signingLayout == active) return;
            signingLayout = active;
            var line = narration.Line.rectTransform;
            var page = (RectTransform)line.parent;
            var wash = page.GetComponentInChildren<UnityEngine.UI.Image>(true);
            if (active)
            {
                regularLine = line.sizeDelta;
                if (wash) regularWash = wash.rectTransform.sizeDelta;
                page.anchorMin = page.anchorMax = new Vector2(.768f,.794f);
                page.anchoredPosition = Vector2.zero;
                // 英文姓名句和道谢句共用列宽，让长句的后半截与前半截等量，道谢在句号处换行。
                // 不给文本塞换行符。27 磅字下，中文两句各自一行，英文各自两行。
                line.sizeDelta = new Vector2(394f,regularLine.y);
                if (wash) wash.rectTransform.sizeDelta = new Vector2(542f,regularWash.y);
            }
            else
            {
                narration.Rest(MyriadCaption.Perch);
                line.sizeDelta = regularLine;
                if (wash) wash.rectTransform.sizeDelta = regularWash;
            }
        }

        // 一句念完再念下一句，长句不会一闪就没。
        private void Narrate(string line)
        {
            if (disposed || departed != 0) return;
            if (narration == null) narration = new MyriadCaption("MyriadStory");
            PlaceSigning(line == "M1.sign_name" || line == "M1.sign_voice");
            // 门口和床边都可能贴着主角走动。收束的两句共用上方留白，让出人物、落槌与木屑。
            bool farewell = line == "M4B.boss_down" || line == "M4B.keeper_end";
            if (!signingLayout) narration.Rest(takingOver || line == "M4C.row_set" || farewell ? .852f : MyriadCaption.Perch);
            narration.Tell(MyriadLines.Text(line));
        }

        private void DisposeWords()
        {
            narration?.Dispose();
            narration = null;
            signingLayout = false;
            signs.Clear();
        }
    }

    // 官方选项是共用的对象池。只借本次提问的正文和选项，归还前恢复。
    internal sealed class MyriadChoiceFit : IDisposable
    {
        private sealed class Row
        {
            internal LayoutElement Box;
            internal HorizontalLayoutGroup Line;
            internal TMPro.TMP_Text Text;
            internal RectOffset Padding;
            internal float Width, Height, MinWidth, MinHeight;
            internal bool Wrap;

            internal void Restore()
            {
                if (Box)
                {
                    Box.minWidth = MinWidth;
                    Box.minHeight = MinHeight;
                    Box.preferredWidth = Width;
                    Box.preferredHeight = Height;
                }
                if (Line) Line.padding = Padding;
                if (Text) Text.enableWordWrapping = Wrap;
            }
        }

        private static readonly System.Reflection.FieldInfo Body =
            HarmonyLib.AccessTools.Field(typeof(Dialogues.DialogueUI), "text");
        private static readonly System.Reflection.FieldInfo Speaker =
            HarmonyLib.AccessTools.Field(typeof(Dialogues.DialogueUI), "actorNameText");
        private DuckovDialogueActor actor;
        private string[][] words;
        private string[] prompt;
        private TMPro.TMP_Text question, speaker;
        private string previousText, previousSpeaker;
        private RectTransform sheet, frame;
        private Vector2 sheetSize, frameSize, questionSize;
        private float extraHeight;
        private int previousLimit;
        private bool previousWrap, previousAuto, previousEnabled, previousActive;
        private float previousSize;
        private Image emptyPaper;
        private Color previousPaper;
        private RectTransform panel;
        private Vector2 oldPosition, oldSize, viewport;
        private Row[] rows;
        private bool changed, measured;

        internal static Cysharp.Threading.Tasks.UniTask<int> Show(DuckovDialogueActor actor, string[][] words,
            float timeout, string key, System.Threading.CancellationToken token)
        {
            return ShowPrompt(actor, null, words, timeout, key, token);
        }

        internal static async Cysharp.Threading.Tasks.UniTask<int> ShowPrompt(DuckovDialogueActor actor,
            string[] prompt, string[][] words, float timeout, string key, System.Threading.CancellationToken token)
        {
            using (var fit = new MyriadChoiceFit { actor = actor, words = words, prompt = prompt })
            {
                Canvas.preWillRenderCanvases += fit.Measure;
                return await DialogueManager.ShowMultipleChoiceBilingual(actor, words, timeout, key, token);
            }
        }

        // 官方收完字幕才开始多选。沿用上一页的终稿，不再请求一次字幕或推进对白。
        // Options 与正文同属 BG，不能关闭 BG、禁用父物体或改动整层 CanvasGroup。
        private void HoldQuestion(Dialogues.DialogueUI ui)
        {
            // 直接点「烤门牌」等选择时没有前置字幕，原版会留下上一位说话人的名牌。
            var badge = Speaker?.GetValue(ui) as TMPro.TMP_Text;
            if (badge && actor && !string.IsNullOrEmpty(actor.NameKey))
            {
                string current = SodaCraft.Localizations.LocalizationManager.ToPlainText(actor.NameKey);
                if (current != badge.text)
                {
                    speaker = badge;
                    previousSpeaker = badge.text;
                    speaker.text = current;
                }
            }
            var text = Body?.GetValue(ui) as TMPro.TMP_Text;
            if (!text || text.transform.IsChildOf(panel) || panel.IsChildOf(text.transform)) return;
            if (prompt == null)
            {
                if (text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text) && text.maxVisibleCharacters > 0) return;
                // 没有前句的直接选择只收空纸的底色，姓名、头像和选项继续由原版管理。
                for (var node = text.transform; node && node != panel.parent; node = node.parent)
                {
                    var paper = node.GetComponent<Image>();
                    if (!paper || !paper.enabled) continue;
                    emptyPaper = paper;
                    previousPaper = paper.color;
                    var clear = previousPaper;
                    clear.a = 0;
                    paper.color = clear;
                    break;
                }
                return;
            }
            question = text;
            previousText = text.text;
            previousLimit = text.maxVisibleCharacters;
            previousWrap = text.enableWordWrapping;
            previousAuto = text.enableAutoSizing;
            previousEnabled = text.enabled;
            previousActive = text.gameObject.activeSelf;
            previousSize = text.fontSize;
            text.text = L10n.T(prompt[0], prompt[1]);
            text.maxVisibleCharacters = int.MaxValue;
            text.enableWordWrapping = true;
            if (!previousActive) text.gameObject.SetActive(true);
            text.enabled = true;
            FitQuestion(text);
        }

        // 原版 Content 从下沿向上长，姓名牌跟随上沿。按原字号量这一句的自然行高，
        // 连同纸边一起展开。避免把长句挤进两行后，TMP 只保留第三行的行号、丢掉文字。
        private void FitQuestion(TMPro.TMP_Text text)
        {
            var content = text.rectTransform;
            while (content && content.parent != panel.parent) content = content.parent as RectTransform;
            if (!content || content == panel || content == text.rectTransform) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var box = text.rectTransform.rect;
            if (box.width < 1 || box.height < 1) return;
            float size = previousAuto ? text.fontSizeMax : previousSize;
            text.enableAutoSizing = false;
            text.fontSize = size;
            float required = text.GetPreferredValues(text.text, box.width, 10000).y;
            extraHeight = Mathf.Max(0, Mathf.Ceil(required + 1 - box.height));
            if (extraHeight == 0) return;

            sheet = content;
            sheetSize = sheet.sizeDelta;
            questionSize = text.rectTransform.sizeDelta;
            var background = text.GetComponentInParent<Image>();
            if (background && background.transform != content && background.transform.IsChildOf(content))
            {
                frame = background.rectTransform;
                frameSize = frame.sizeDelta;
            }
            sheet.sizeDelta += Vector2.up * extraHeight;
            // TextArea 由内层横排布局在本帧稍后撑高。此时读到的仍是旧高度，
            // 给纵向拉伸的正文再补差会让它长两次，首行越过纸边。只手动扩展固定锚点。
            if (frame && frame.anchorMin.y == frame.anchorMax.y)
                frame.sizeDelta += Vector2.up * extraHeight;
            var body = text.rectTransform;
            if (body.anchorMin.y == body.anchorMax.y)
                body.sizeDelta += Vector2.up * extraHeight;
        }

        private void ReleaseQuestion()
        {
            if (speaker) speaker.text = previousSpeaker;
            if (emptyPaper) emptyPaper.color = previousPaper;
            if (sheet) sheet.sizeDelta = sheetSize;
            if (frame) frame.sizeDelta = frameSize;
            if (!question) return;
            if (sheet) question.rectTransform.sizeDelta = questionSize;
            question.enableAutoSizing = false;
            question.fontSize = previousSize;
            question.enableAutoSizing = previousAuto;
            question.enableWordWrapping = previousWrap;
            question.maxVisibleCharacters = previousLimit;
            question.text = previousText;
            question.enabled = previousEnabled;
            if (!previousActive) question.gameObject.SetActive(false);
        }

        private bool Capture()
        {
            var ui = Dialogues.DialogueUI.instance;
            if (!ui || !Dialogues.DialogueUI.Active || !DialogueManager.IsDialogueActiveFor(actor)) return false;
            var choices = ui.GetComponentsInChildren<Dialogues.DialogueUIChoice>(false);
            if (choices.Length != words.Length || choices.Length == 0) return false;
            var container = choices[0].transform.parent as RectTransform;
            if (!container || !container.GetComponent<VerticalLayoutGroup>()) return false;
            var found = new Row[choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                var option = choices[i];
                if (!option.isActiveAndEnabled || option.transform.parent != container ||
                    option.Index < 0 || option.Index >= words.Length) return false;
                var expected = words[option.Index];
                var label = option.GetComponentInChildren<TMPro.TMP_Text>();
                var element = option.GetComponent<LayoutElement>();
                var line = option.GetComponent<HorizontalLayoutGroup>();
                if (!label || !element || !line || label.text != L10n.T(expected[0], expected[1])) return false;
                found[i] = new Row { Box = element, Text = label, Line = line, Padding = line.padding,
                    Width = element.preferredWidth, Height = element.preferredHeight, MinWidth = element.minWidth,
                    MinHeight = element.minHeight, Wrap = label.enableWordWrapping };
            }
            rows = found;
            panel = container;
            oldPosition = panel.anchoredPosition;
            oldSize = panel.sizeDelta;
            HoldQuestion(ui);
            return true;
        }

        private void Measure()
        {
            if (rows == null && !Capture()) return;
            if (!panel || !(panel.parent is RectTransform canvas) || !panel.gameObject.activeInHierarchy) return;
            var extent = canvas.rect.size;
            if (extent.x < 1 || extent.y < 1 || measured && viewport == extent) return;
            foreach (var row in rows) if (!row.Text || !row.Line || !row.Box) return;
            viewport = extent;
            measured = true;
            const int left = 32, right = 52;
            float natural = 0;
            foreach (var row in rows)
                natural = Mathf.Max(natural, row.Text.GetPreferredValues(row.Text.text, 10000, 10000).x);
            // 留出官方 1000 宽对白框与按钮右侧的选择箭头。窄画布上短选项也必须避开正文。
            float side = (extent.x - 1000) * .5f - 108;
            if (!changed && natural + left + right + 4 <= oldSize.x && side >= oldSize.x) return;
            changed = true;
            float width = Mathf.Min(Mathf.Max(oldSize.x, Mathf.Ceil(natural) + left + right + 6),
                Mathf.Min(626, side >= 440 ? side : extent.x - 144));
            float height = (rows.Length - 1) * panel.GetComponent<VerticalLayoutGroup>().spacing;
            foreach (var row in rows)
            {
                var text = row.Text;
                text.enableWordWrapping = true;
                float available = width - left - right;
                float full = text.GetPreferredValues(text.text, available, 10000).y;
                // 只收紧换行的文字区，使最后一行不单剩一个词。按钮外框仍然等宽。
                if (text.GetPreferredValues(text.text, 10000, 10000).y + 1 < full)
                {
                    float lo = available * .45f, hi = available;
                    for (int j = 0; j < 6; ++j)
                    {
                        float mid = (lo + hi) * .5f;
                        if (text.GetPreferredValues(text.text, mid, 10000).y <= full + .5f) hi = mid;
                        else lo = mid;
                    }
                    available = Mathf.Min(available, hi + 4);
                }
                row.Line.padding = new RectOffset(left, Mathf.FloorToInt(width - left - available), row.Padding.top, row.Padding.bottom);
                row.Box.minWidth = row.Box.preferredWidth = width;
                row.Box.minHeight = row.Box.preferredHeight = Mathf.Ceil(full) + 26;
                height += row.Box.preferredHeight;
            }
            panel.sizeDelta = new Vector2(width, Mathf.Max(oldSize.y, height));
            panel.anchoredPosition = new Vector2(Mathf.Min(oldPosition.x, -72), side >= 440 ? oldPosition.y : 360 + extraHeight);
            LayoutRebuilder.MarkLayoutForRebuild(panel);
        }

        public void Dispose()
        {
            Canvas.preWillRenderCanvases -= Measure;
            ReleaseQuestion();
            if (!changed) return;
            foreach (var row in rows) row.Restore();
            if (!panel) return;
            panel.sizeDelta = oldSize;
            panel.anchoredPosition = oldPosition;
            LayoutRebuilder.MarkLayoutForRebuild(panel);
        }
    }
}
