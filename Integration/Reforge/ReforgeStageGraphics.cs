// ============================================================================
// ReforgeStageGraphics.cs - 锻台用的自绘图形：刻度环、火星；以及悬停转发
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>锻台的刻度环：一圈细线加刻度，上面一笔朱砂从顶上画到当前幅度，起笔细、收笔粗；出 Max 时转金。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ForgeRingGraphic : MaskableGraphic
    {
        private const int Segments = 120;
        private const int Ticks = 40;
        private float fill;
        private float gold;

        internal void Follow(float target, float goldTarget, float follow)
        {
            if (Mathf.Abs(target - fill) < 0.0005f && Mathf.Abs(goldTarget - gold) < 0.0005f)
            {
                return;
            }
            fill = Mathf.Abs(target - fill) < 0.003f ? target : Mathf.Lerp(fill, target, follow);
            gold = Mathf.Abs(goldTarget - gold) < 0.01f ? goldTarget : Mathf.Lerp(gold, goldTarget, follow);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            float radius = rectTransform.rect.width * 0.5f - 12f;
            Color line = BossRushUIColors.TextSecondary;
            line.a = 0.34f;
            for (int i = 0; i < Segments; i++)
            {
                AddArc(helper, radius, i / (float)Segments, (i + 1) / (float)Segments, 1.2f, 1.2f, line);
            }
            for (int i = 0; i < Ticks; i++)
            {
                float at = i / (float)Ticks;
                AddArc(helper, radius - 11f, at - 0.0008f, at + 0.0008f, i % 10 == 0 ? 6f : 3f, i % 10 == 0 ? 6f : 3f, line);
            }
            Color brush = Color.Lerp(BossRushUIColors.AccentFill, BossRushUIColors.RarityLegendary, gold);
            int steps = Mathf.CeilToInt(fill * Segments);
            for (int i = 0; i < steps; i++)
            {
                float from = fill * i / steps;
                float to = fill * (i + 1) / steps;
                AddArc(helper, radius, from, to, BrushWidth(from), BrushWidth(to), brush);
            }
        }

        private float BrushWidth(float at)
        {
            float press = 1.6f + (3.6f + gold) * Mathf.Clamp01(at / Mathf.Max(0.05f, fill));
            return press * (0.88f + 0.24f * Mathf.PerlinNoise(at * 26f, 0.37f));
        }

        /// <summary>一小段弧带，内外各留 1 单位羽化；<paramref name="from"/> 从顶上顺时针量，一圈是 1。</summary>
        private static void AddArc(VertexHelper helper, float radius, float from, float to, float halfFrom, float halfTo, Color color)
        {
            int start = helper.currentVertCount;
            Color edge = color;
            edge.a = 0f;
            for (int side = 0; side < 2; side++)
            {
                float angle = (side == 0 ? from : to) * Mathf.PI * 2f;
                float half = side == 0 ? halfFrom : halfTo;
                Vector3 direction = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                helper.AddVert(direction * (radius - half - 1f), edge, Vector2.zero);
                helper.AddVert(direction * (radius - half), color, Vector2.zero);
                helper.AddVert(direction * (radius + half), color, Vector2.zero);
                helper.AddVert(direction * (radius + half + 1f), edge, Vector2.zero);
            }
            for (int i = 0; i < 3; i++)
            {
                helper.AddTriangle(start + i, start + i + 1, start + i + 5);
                helper.AddTriangle(start + i, start + i + 5, start + i + 4);
            }
        }
    }

    /// <summary>锤子砸出来的火星：拖着尾巴飞出去，受重力下坠，从亮黄凉到暗红。固定一批格子循环用，不产生物体。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ForgeSparkGraphic : MaskableGraphic
    {
        private struct Spark
        {
            internal Vector2 Position;
            internal Vector2 Velocity;
            internal float Age;
            internal float Life;
            internal float Width;
            internal Color Hot;
            internal Color Cool;
        }

        private const int Capacity = 96;
        private const float Gravity = 1150f;
        private readonly Spark[] sparks = new Spark[Capacity];
        private int next;
        private bool flying;

        internal void Burst(Vector2 origin, int count, float speed, Color hot, Color cool)
        {
            for (int i = 0; i < count; i++)
            {
                // 多数贴着台面往两侧溅，少数往上窜
                float angle = UnityEngine.Random.Range(8f, 172f) * Mathf.Deg2Rad;
                float push = speed * Mathf.Lerp(0.25f, 1f, UnityEngine.Random.value);
                sparks[next] = new Spark
                {
                    Position = origin,
                    Velocity = new Vector2(Mathf.Cos(angle) * push * 1.15f, Mathf.Sin(angle) * push * 0.8f),
                    Life = UnityEngine.Random.Range(0.35f, 0.8f),
                    Width = UnityEngine.Random.Range(0.9f, 2.1f),
                    Hot = hot,
                    Cool = cool
                };
                next = (next + 1) % Capacity;
            }
            flying = true;
        }

        private void Update()
        {
            if (!flying || BossRushUI.IsGamePaused())
            {
                return;
            }
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float drag = Mathf.Exp(-2.2f * delta);
            flying = false;
            for (int i = 0; i < Capacity; i++)
            {
                if (sparks[i].Age >= sparks[i].Life)
                {
                    continue;
                }
                sparks[i].Age += delta;
                sparks[i].Velocity *= drag;
                sparks[i].Velocity.y -= Gravity * delta;
                sparks[i].Position += sparks[i].Velocity * delta;
                flying = true;
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            for (int i = 0; i < Capacity; i++)
            {
                Spark spark = sparks[i];
                if (spark.Age >= spark.Life)
                {
                    continue;
                }
                float t = spark.Age / spark.Life;
                Color head = Color.Lerp(spark.Hot, spark.Cool, t * 1.3f);
                head.a = Mathf.Clamp01((1f - t) * 2.5f);
                Color tail = spark.Cool;
                tail.a = 0f;
                Vector2 along = spark.Velocity.normalized;
                Vector2 side = new Vector2(-along.y, along.x) * (spark.Width * (1f - 0.5f * t));
                Vector2 back = along * Mathf.Clamp(spark.Velocity.magnitude * 0.085f, 9f, 70f);
                int start = helper.currentVertCount;
                helper.AddVert(spark.Position + along * spark.Width * 1.5f, head, Vector2.zero);
                helper.AddVert(spark.Position + side, head, Vector2.zero);
                helper.AddVert(spark.Position - side, head, Vector2.zero);
                helper.AddVert(spark.Position - back, tail, Vector2.zero);
                helper.AddTriangle(start, start + 1, start + 2);
                helper.AddTriangle(start + 1, start + 3, start + 2);
            }
        }
    }

    /// <summary>鼠标进出时各回调一次。不用 EventTrigger：它会吃掉滚轮，列表就滚不动了。</summary>
    internal sealed class ForgeHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Action enter;
        private Action exit;

        internal static void Attach(GameObject target, Action onEnter, Action onExit)
        {
            ForgeHover hover = target.AddComponent<ForgeHover>();
            hover.enter = onEnter;
            hover.exit = onExit;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            enter();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            exit();
        }
    }
}
