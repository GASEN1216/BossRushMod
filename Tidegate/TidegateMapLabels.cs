using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>
    /// 官方 M 图把名字一律写在图标正下方，几处挨得近就叠成一团。Mod 自己的 M 图（潮闸镇、天空岛）开着时给名字换位置：
    /// 依次试图标的下、上、右、左，挑第一个不压别的名字和图标的。先排撤离点，再排只出现一次的名字，
    /// 会走动的和重复的（一张图好几处的兽窝）最后排；重复的实在放不下先收起，放大地图就出来。
    /// 只挪名字那一行，图标、点选、文字内容都不动；标记是官方跨地图共用的，离开时原样还回去。
    /// </summary>
    internal sealed class TidegateMapLabels : MonoBehaviour
    {
        private const float PassInterval = 0.2f, Gap = 2f, Margin = 6f, RowTrim = 5f, IconFill = 0.8f;
        private const int Below = 0, Above = 1, Right = 2, Slots = 4;
        private static readonly FieldInfo NameField = AccessTools.Field(typeof(PointOfInterestEntry), "displayName");
        private static readonly FieldInfo IconField = AccessTools.Field(typeof(PointOfInterestEntry), "icon");
        private static TidegateMapLabels shown;

        private sealed class Label
        {
            internal PointOfInterestEntry Entry;
            internal TextMeshProUGUI Name;
            internal Image Icon;
            internal RectTransform Row, Stack;
            internal int Slot, Rank, Order;
            internal bool Moves;
            internal MonoBehaviour Target;
            internal Vector3 TargetAt;
        }

        private readonly Dictionary<PointOfInterestEntry, Label> labels = new Dictionary<PointOfInterestEntry, Label>();
        private readonly Dictionary<string, int> times = new Dictionary<string, int>();
        private readonly List<PointOfInterestEntry> entries = new List<PointOfInterestEntry>();
        private readonly List<Label> live = new List<Label>();
        private readonly List<Rect> taken = new List<Rect>();
        private float shownZoom, nextPass;
        private bool listening, failed;

        internal static void Attach(MiniMapDisplay display)
        {
            if (display == null || NameField == null || IconField == null) return;
            if (shown != null && shown.gameObject != display.gameObject) Detach();
            if (shown == null) shown = display.gameObject.AddComponent<TidegateMapLabels>();
            shown.nextPass = 0f;
        }

        internal static void Detach()
        {
            if (shown == null) { shown = null; return; }
            TidegateMapLabels old = shown;
            shown = null;
            old.Listen(false);
            old.Restore();
            Destroy(old);
        }

        private void OnEnable() { Listen(true); nextPass = 0f; }
        private void OnDisable() { Listen(false); }
        private void OnDestroy() { Listen(false); if (shown == this) shown = null; }

        // 官方的竖排布局在 willRenderCanvases 里才算完，跟在它后面挪，当帧就是对的、不会先闪一下原位。
        private void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            if (on) Canvas.willRenderCanvases += Arrange;
            else Canvas.willRenderCanvases -= Arrange;
        }

        private void Arrange()
        {
            if (failed) return;
            float zoom = transform.lossyScale.x;
            if (Mathf.Approximately(zoom, shownZoom) && Time.unscaledTime < nextPass) return;
            shownZoom = zoom;
            nextPass = Time.unscaledTime + PassInterval;
            try
            {
                Collect();
                foreach (Label label in live) Place(label);
            }
            catch (Exception e)
            {
                failed = true;
                Debug.LogWarning("[BossRush] 地图标签避让停用，退回官方排法：" + e.Message);
                Restore();
            }
        }

        private void Collect()
        {
            live.Clear();
            taken.Clear();
            times.Clear();
            GetComponentsInChildren(false, entries);
            for (int i = 0; i < entries.Count; i++)
            {
                Label label = Wrap(entries[i]);
                if (label == null) continue;
                if (label.Icon.isActiveAndEnabled) taken.Add(IconBox(label));
                if (!label.Name.isActiveAndEnabled || string.IsNullOrEmpty(label.Name.text)) continue;
                int seen;
                times.TryGetValue(label.Name.text, out seen);
                times[label.Name.text] = seen + 1;
                label.Order = i;
                live.Add(label);
            }
            foreach (Label label in live)
            {
                IPointOfInterest point = label.Target as IPointOfInterest;
                label.Rank = times[label.Name.text] > 1 ? 3 : label.Moves ? 2 : point != null && point.IsArea ? 0 : 1;
            }
            live.Sort(Earlier);
        }

        private static readonly Comparison<Label> Earlier = (a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order);

        private Label Wrap(PointOfInterestEntry entry)
        {
            Label label;
            if (!labels.TryGetValue(entry, out label))
            {
                var name = NameField.GetValue(entry) as TextMeshProUGUI;
                var icon = IconField.GetValue(entry) as Image;
                RectTransform row = name != null ? name.transform.parent as RectTransform : null;
                RectTransform stack = row != null ? row.parent as RectTransform : null;
                label = icon != null && stack != null ? new Label { Entry = entry, Name = name, Icon = icon, Row = row, Stack = stack } : null;
                labels.Add(entry, label);
            }
            if (label == null) return null;
            if (label.Target != entry.Target) { label.Target = entry.Target; label.Slot = Below; label.Moves = false; if (label.Target != null) label.TargetAt = label.Target.transform.position; }
            else if (!label.Moves && label.Target != null) label.Moves = (label.Target.transform.position - label.TargetAt).sqrMagnitude > 0.04f;
            return label;
        }

        private void Place(Label label)
        {
            int best = label.Slot;
            float least = float.MaxValue;
            for (int slot = 0; slot < Slots; slot++)
            {
                // 换位置要多留一圈空当，待在原位不用：缩放和走动时名字不会来回跳
                float covered = Covered(RowBox(label, slot, slot == label.Slot ? 0f : Margin));
                if (covered <= 0f) { best = slot; least = 0f; break; }
                if (covered < least) { least = covered; best = slot; }
            }
            bool folded = least > 0f && label.Rank == 3;
            label.Slot = best;
            label.Row.localScale = folded ? Vector3.zero : Vector3.one;
            label.Row.anchoredPosition = Home(label) + Offset(label, best);
            if (!folded) taken.Add(RowBox(label, best, 0f));
        }

        private float Covered(Rect box)
        {
            float area = 0f;
            for (int i = 0; i < taken.Count; i++)
            {
                Rect other = taken[i];
                float w = Mathf.Min(box.xMax, other.xMax) - Mathf.Max(box.xMin, other.xMin);
                float h = Mathf.Min(box.yMax, other.yMax) - Mathf.Max(box.yMin, other.yMin);
                if (w > 0f && h > 0f) area += w * h;
            }
            return area;
        }

        private static float IconSize(Label label) { return label.Icon.gameObject.activeSelf ? label.Icon.rectTransform.rect.height : 0f; }

        /// <summary>官方布局给名字那一行的原位（锚点在左上角、轴心在上边中点）。</summary>
        private static Vector2 Home(Label label) { return new Vector2(label.Stack.rect.width * 0.5f, -IconSize(label)); }

        private static Vector2 Offset(Label label, int slot)
        {
            if (slot == Below) return Vector2.zero;
            Vector2 row = label.Row.rect.size;
            float icon = IconSize(label);
            if (slot == Above) return new Vector2(0f, icon + row.y);
            float aside = (icon + row.x) * 0.5f + Gap;
            return new Vector2(slot == Right ? aside : -aside, (icon + row.y) * 0.5f);
        }

        private static Rect RowBox(Label label, int slot, float margin)
        {
            Vector2 row = label.Row.rect.size, at = Offset(label, slot);
            return Box(label, new Vector2(at.x, label.Stack.rect.height * 0.5f - IconSize(label) - row.y * 0.5f + at.y),
                new Vector2(row.x + margin * 2f, row.y - RowTrim * 2f + margin * 2f));
        }

        private static Rect IconBox(Label label)
        {
            float icon = IconSize(label);
            return Box(label, new Vector2(0f, (label.Stack.rect.height - icon) * 0.5f), Vector2.one * (icon * IconFill));
        }

        /// <summary>以图标和名字这一摞的中心为原点的局部方框，换算到画布坐标。</summary>
        private static Rect Box(Label label, Vector2 centre, Vector2 size)
        {
            float scale = label.Stack.lossyScale.x;
            Vector2 at = (Vector2)label.Stack.position + centre * scale;
            size *= scale;
            return new Rect(at - size * 0.5f, size);
        }

        private void Restore()
        {
            foreach (Label label in labels.Values)
            {
                if (label == null || label.Entry == null || label.Row == null || label.Stack == null) continue;
                label.Row.localScale = Vector3.one;
                label.Row.anchoredPosition = Home(label);
            }
            labels.Clear();
            live.Clear();
        }
    }
}
