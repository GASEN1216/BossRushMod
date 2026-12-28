using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.MiniMaps.UI;
using TMPro;
using UnityEngine;

namespace BossRush
{
    /// <summary>出击地图借用官方 M 窗口时只移动文字。图钉、点击目标和定位保留在实物坐标，关图时归还文字。</summary>
    internal sealed class ModMapLabelLayout
    {
        internal enum Placement { Fixed, Primary, Secondary }

        private readonly Dictionary<Transform, Vector3> moved = new Dictionary<Transform, Vector3>();
        private int revision;
        private bool dirty;

        internal void Open(MiniMapView view, MiniMapDisplay display, TMP_Text title, TMP_Text info,
            Func<PointOfInterestEntry, Placement> classify)
        {
            Close();
            var host = ModBehaviour.Instance;
            if (host) host.StartCoroutine(Watch(view, display, title, info, classify, revision));
        }

        internal void Close()
        {
            revision++;
            Invalidate();
        }

        internal void Invalidate()
        {
            foreach (var pair in moved)
                if (pair.Key) pair.Key.localPosition = pair.Value;
            moved.Clear();
            dirty = true;
        }

        private static Rect RenderedBounds(TMP_Text label)
        {
            label.ForceMeshUpdate();
            Bounds bounds = label.textBounds;
            Vector3 a = label.transform.TransformPoint(bounds.min);
            Vector3 b = label.transform.TransformPoint(bounds.max);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // 每个横向相交的标签给出一个不可用的纵向区间。
        // 从零位向下、从越过图标的位置向上各找一次，选最近的空位。
        private static Rect LabelSlot(Rect origin, float row, List<Rect> occupied, List<Vector2> blocked)
        {
            blocked.Clear();
            bool overlaps = false;
            foreach (Rect old in occupied)
            {
                if (old.xMin >= origin.xMax || old.xMax <= origin.xMin) continue;
                var gap = new Vector2(old.yMin - origin.yMax - 2f, old.yMax - origin.yMin + 2f);
                blocked.Add(gap);
                if (gap.x < 0 && gap.y > 0) overlaps = true;
            }
            if (!overlaps) return origin;
            blocked.Sort((a, b) => a.x.CompareTo(b.x));
            float above = origin.height + row * 1.8f, below = 0;
            foreach (var span in blocked)
                if (span.x < above && span.y > above) above = span.y;
            for (int i = blocked.Count - 1; i >= 0; --i)
            {
                var span = blocked[i];
                if (span.x < below && span.y > below) below = span.x;
            }
            // 可见名字不移出窗口，拥挤区也不超过半屏。优先保留图标下方。
            float limit = Screen.height * .4f;
            bool lower = -below <= limit && (origin.yMin < 0 || origin.yMin + below >= 0);
            bool upper = above <= limit && (origin.yMax > Screen.height || origin.yMax + above <= Screen.height);
            if (lower && (!upper || -below <= above)) origin.y += below;
            else if (upper) origin.y += above;
            return origin;
        }

        private void Shift(TMP_Text label, float dy)
        {
            if (Mathf.Abs(dy) < .01f) return;
            moved[label.transform] = label.transform.localPosition;
            label.transform.position += Vector3.up * dy;
        }

        private void Arrange(MiniMapView view, TMP_Text title, TMP_Text info,
            Func<PointOfInterestEntry, Placement> classify)
        {
            Invalidate();
            var occupied = new List<Rect>();
            var blocked = new List<Vector2>();
            var first = new List<TMP_Text>();
            var others = new List<TMP_Text>();
            if (info && info.isActiveAndEnabled && !string.IsNullOrEmpty(info.text))
                occupied.Add(RenderedBounds(info));
            if (title && title.isActiveAndEnabled)
            {
                Rect heading = RenderedBounds(title);
                if (occupied.Count > 0)
                {
                    // 末班的两行标题位于顶栏和北公路之间。开图动画、再次切换语言时，
                    // 官方会从不同的高度恢复标题，按实际包围框把它放回同一位置。
                    float shift = Mathf.Max(occupied[0].yMax + 4f - heading.yMin,
                        Screen.height * .858f - heading.center.y);
                    Shift(title, shift);
                    heading.y += shift;
                }
                occupied.Add(heading);
            }
            foreach (var entry in view.GetComponentsInChildren<PointOfInterestEntry>(false))
            {
                var label = entry.GetComponentInChildren<TextMeshProUGUI>(false);
                if (!label || !label.enabled || string.IsNullOrEmpty(label.text)) continue;
                switch (classify(entry))
                {
                    case Placement.Primary: first.Add(label); break;
                    case Placement.Secondary: others.Add(label); break;
                    default: occupied.Add(RenderedBounds(label)); break;
                }
            }
            // 同级使用视图现有层级，反复开图不交换上下行。
            first.AddRange(others);
            foreach (var label in first)
            {
                Rect original = RenderedBounds(label);
                if (original.width <= 0 || original.height <= 0) continue;
                float row = original.height / Mathf.Max(1, label.textInfo.lineCount) * 1.08f;
                Rect best = LabelSlot(original, row, occupied, blocked);
                Shift(label, best.y - original.y);
                occupied.Add(best);
            }
            dirty = false;
        }

        private bool LabelsReset()
        {
            // 开图动画的布局重建可能在标记生成后再次把文字放回图标正下方。
            foreach (var pair in moved)
                if (!pair.Key || pair.Key.localPosition == pair.Value) return true;
            return false;
        }

        private IEnumerator Watch(MiniMapView view, MiniMapDisplay display, TMP_Text title, TMP_Text info,
            Func<PointOfInterestEntry, Placement> classify, int opened)
        {
            // 官方 PointOfInterestEntry 下一帧才应用图标容器的缩放。
            yield return null;
            Vector3 scale = Vector3.zero, position = Vector3.zero;
            int width = 0, height = 0;
            // 首次打开时遗失物和发件台可能晚一帧才加入，冒险区标题也有淡入动画。
            // 第一次排版立即完成，动画结束后再核一次，后续只响应变化。
            float next = 0, settle = Time.unscaledTime + .8f;
            int entries = -1;
            var pins = new List<PointOfInterestEntry>();
            while (opened == revision && view && display && Duckov.UI.View.ActiveView == view)
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + .15f;
                    view.GetComponentsInChildren(false, pins);
                    bool settled = Time.unscaledTime >= settle;
                    if (settled) settle = float.PositiveInfinity;
                    if (dirty || settled || entries != pins.Count || LabelsReset() || scale != display.transform.lossyScale ||
                        position != display.transform.position || width != Screen.width || height != Screen.height)
                    {
                        entries = pins.Count;
                        scale = display.transform.lossyScale;
                        position = display.transform.position;
                        width = Screen.width;
                        height = Screen.height;
                        Arrange(view, title, info, classify);
                    }
                }
                yield return null;
            }
            if (opened == revision) Invalidate();
        }
    }
}
