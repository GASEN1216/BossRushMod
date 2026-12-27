using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 贴地的一条水墨直道：直线招式共用的预警画法（道钉工的甩锤、押运长的封线、调车长的溜放），判定在出招的那一方，这里一行不碰。
    /// 真实范围先铺一层淡墨，三笔鎏金飞白从脚下写到头、末端封一笔；朱砂用干笔从中线往两边扫，前锋最浓、身后留淡，扫到金边就是要落了。
    /// 三张贴地网格（墨底、朱砂、金边）建一次反复用；贴地高度在 <see cref="Shape"/> 里量好，逐帧只改顶点颜色。
    /// </summary>
    internal sealed class BossRushInkLane : IDisposable
    {
        /// <summary>沿道量几行；每行三点（一侧、中线、另一侧），其余位置在中间插。</summary>
        internal const int Rows = 20;
        private const int Cols = 13, RimPoints = 20;
        private const float Lift = .11f;
        /// <summary>金边一笔多宽、往范围外压出多少；蓄力走到几成时三笔写完。</summary>
        private const float RimWidth = .15f, RimOut = .03f, Written = .2f;
        /// <summary>墨底的浓淡；朱砂从起手到要落时的浓淡；前锋毛边的宽、浓的那一道有多宽、边缘参差多少。</summary>
        private const float Ink = .74f, HeatFrom = .55f, HeatTo = 1f, Soft = .3f, Crest = .3f, Ragged = .22f;
        /// <summary>前锋身后留几成；最后三成蓄力里补满到几成、亮多少：要落的那一刻最亮，不能反而暗下去。</summary>
        private const float Body = .34f, BodyFull = .8f, Flare = .8f, Late = .7f;
        /// <summary>脚下那头没有金边，用几米淡进来。</summary>
        private const float NearFade = 1.2f;
        /// <summary>笔触图一张最多拉多长（米）：四十米的封线来回折着铺几张，不拉成一条糊。</summary>
        private const float PerSheet = 11f;
        internal static readonly Color Wash = new Color(.07f, .06f, .06f, 1f);

        /// <summary>量过高度的地面。</summary>
        internal readonly Vector3[] Grid = new Vector3[Rows * 3];
        /// <summary>前锋每行、每侧各差一点，漫过去的边是毛的。</summary>
        private readonly float[] ragged = new float[Rows * 2];
        private readonly BossRushGroundSheet under, paint, rim;
        private float step = 1f, inked = -1f;
        private readonly Color wash = Wash.linear, cinnabar = new Color(.86f, .30f, .12f, 1f).linear, gilt = new Color(.92f, .76f, .44f, 1f).linear;
        /// <summary>取景：雾团里没有空角的一块；干笔拖出飞白的那一截；笔触的长身子。</summary>
        private static readonly Rect UnderCrop = new Rect(.28f, .34f, .40f, .24f), PaintCrop = new Rect(.30f, .43f, .40f, .16f), RimCrop = new Rect(.07f, .40f, .53f, .23f);

        internal BossRushInkLane(Transform parent, int sortingOrder)
        {
            // 手绘图缺了就用柔边条带的正中一线：平一点，但范围照样看得清。
            under = Painted(parent, "Under", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, 1, Rows, 3, sortingOrder - 9, UnderCrop);
            paint = Painted(parent, "Paint", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, 1, Rows, Cols, sortingOrder - 8, PaintCrop);
            rim = Painted(parent, "Rim", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, 3, RimPoints, 2, sortingOrder - 6, RimCrop);
        }

        /// <summary>一张手绘笔触的贴地网格，贴图只取 <paramref name="crop"/> 那一块（笔触只占图面中间一条，整张铺上去会细成一根线）。</summary>
        internal static BossRushGroundSheet Painted(Transform parent, string name, BestiaryFxTex tex, BossRushFxBlend blend, int strips, int rows, int cols, int order, Rect crop)
        {
            Material drawn = BestiaryFxAtlas.MaterialOf(tex, blend, BossRushFxKit.GainSoft);
            var sheet = new BossRushGroundSheet(parent, name, drawn != null ? drawn
                : BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, blend, BossRushFxKit.GainSoft), strips, rows, cols, order);
            Unroll(sheet, drawn != null ? crop : new Rect(.5f, .5f, 0f, 0f), 1);
            return sheet;
        }

        /// <summary>笔触沿长边铺 <paramref name="sheets"/> 张，一正一反接着来，接缝处不断笔。</summary>
        private static void Unroll(BossRushGroundSheet sheet, Rect crop, int sheets)
        {
            int cols = sheet.Cols, rows = sheet.Rows;
            for (int i = 0; i < sheet.Uv.Length; i++)
                sheet.Uv[i] = new Vector2(crop.x + crop.width * Mathf.PingPong(i / cols % rows * (float)sheets / (rows - 1f), 1f), crop.y + crop.height * (i % cols) / (cols - 1f));
        }

        internal bool Shown { set { under.Shown = paint.Shown = rim.Shown = value; } }

        /// <summary>
        /// 铺一条道：从 <paramref name="origin"/> 沿 <paramref name="dir"/> 走 <paramref name="length"/> 米，半宽 <paramref name="half"/>。
        /// <paramref name="ground"/> 给了就逐点贴地，没给就按起点的高度平铺。<paramref name="fresh"/>：新的一招，前锋的毛边重新掷一遍（半途被车厢截短时不掷）。
        /// </summary>
        internal void Shape(Vector3 origin, Vector3 dir, float length, float half, RaidHalfCover.GroundProbe ground, bool fresh)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir) * half;
            for (int i = 0; i < Grid.Length; i++) Grid[i] = OnGround(origin + dir * (length * (i / 3) / (Rows - 1f)) + side * (i % 3 - 1), ground);
            // 两条长边从脚下写到头，末端封一笔。
            Stroke(0, true, 0f);
            Stroke(1, false, Rows - 1f);
            Stroke(2, true, 2f);
            for (int i = 0; i < paint.Points.Length; i++) paint.Points[i] = At(i / Cols, i % Cols * 2f / (Cols - 1f));
            Array.Copy(Grid, under.Points, Grid.Length);
            int sheets = Mathf.Max(1, Mathf.RoundToInt(length / PerSheet));
            step = length / (Rows - 1f);
            inked = -1f;
            if (BestiaryFxAtlas.TextureOf(BestiaryFxTex.MistPuff) != null) Unroll(under, UnderCrop, sheets);
            if (BestiaryFxAtlas.TextureOf(BestiaryFxTex.BrushDryStroke) != null) { Unroll(paint, PaintCrop, sheets); Unroll(rim, RimCrop, sheets); }
            if (fresh) for (int i = 0; i < ragged.Length; i++) ragged[i] = UnityEngine.Random.Range(-Ragged, Ragged);
            under.Reshape();
            paint.Reshape();
            rim.Reshape();
        }

        internal static Vector3 OnGround(Vector3 p, RaidHalfCover.GroundProbe ground)
        {
            float y;
            if (ground != null && ground(p + Vector3.up * .5f, out y) && Mathf.Abs(y - p.y) < 1.2f) p.y = y + Lift;
            else p.y += Lift;
            return p;
        }

        /// <summary>量过的地面上的一点：<paramref name="row"/> 0→行数−1，<paramref name="across"/> 0→2（一侧、中线、另一侧）。</summary>
        private Vector3 At(float row, float across)
        {
            int i = Mathf.Min((int)row, Rows - 2), j = Mathf.Min((int)across, 1), at = i * 3 + j;
            return Vector3.Lerp(Vector3.Lerp(Grid[at], Grid[at + 1], across - j), Vector3.Lerp(Grid[at + 3], Grid[at + 4], across - j), row - i);
        }

        /// <summary>金边的一笔：<paramref name="along"/> 时顺着行走、定在某一侧；否则横着走、定在某一行。压在范围里面，只往外露一线。</summary>
        private void Stroke(int strip, bool along, float edge)
        {
            for (int k = 0; k < RimPoints; k++)
            {
                float s = k / (RimPoints - 1f);
                Vector3 p = along ? At(s * (Rows - 1), edge) : At(edge, s * 2f);
                Vector3 inward = (along ? At(s * (Rows - 1), 1f) : At(edge < 1f ? 1f : Rows - 2f, s * 2f)) - p;
                inward.y = 0f;
                inward.Normalize();
                int v = (strip * RimPoints + k) * 2;
                rim.Points[v] = p - inward * RimOut;
                rim.Points[v + 1] = p + inward * (RimWidth - RimOut);
            }
        }

        /// <summary>从脚下往远处写，写到 <paramref name="along"/>（0 脚下、1 尽头）这里显出几成。</summary>
        internal static float Drawn(float charged, float along) { return Mathf.Clamp01((Mathf.Clamp01(charged / Written) * 1.15f - along) / .15f); }

        /// <summary>
        /// 蓄力进度 0→1：墨底先到，金边一笔写出来，朱砂从中线扫到边。<paramref name="left"/> 是整体还剩几成（收招时淡出）；
        /// <paramref name="cooled"/> 是落下之后凉了几成：招式还要打一阵的（封线扫射），亮过那一下就退回深色，不把一整块红板留在地上。
        /// </summary>
        internal void Charge(float charged, float left, float cooled = 0f)
        {
            float show = BossRushUI.SmoothStep(Mathf.Clamp01(charged * 4f)) * left, heat = Mathf.Lerp(HeatFrom, HeatTo, charged * charged) * show;
            float brink = BossRushUI.SmoothStep(Mathf.Clamp01((charged - Late) / (1f - Late))) * (1f - cooled), body = Mathf.Lerp(Body, BodyFull, brink);
            // 墨底只在淡入淡出时变。
            if (!Mathf.Approximately(show, inked))
            {
                inked = show;
                for (int i = 0; i < under.Tints.Length; i++) { Color c = wash; c.a = Ink * show * Near(i / 3); under.Tints[i] = c; }
                under.Recolor();
            }
            Color red = cinnabar * (1f + Flare * brink);
            for (int i = 0; i < Rows; i++)
            {
                float near = heat * Near(i);
                for (int j = 0; j < Cols; j++)
                {
                    float t = j * 2f / (Cols - 1f) - 1f, d = Mathf.Abs(t);
                    float front = charged * (1f + Soft) * (1f + ragged[i * 2 + (t < 0f ? 0 : 1)] * (1f - charged * .6f));
                    float behind = Mathf.Max(0f, front - Soft - d) / Crest;
                    red.a = near * Mathf.Clamp01((front - d) / Soft) * Mathf.Lerp(body, 1f, Mathf.Exp(-behind * behind));
                    paint.Tints[i * Cols + j] = red;
                }
            }
            paint.Recolor();
            Color gold = gilt;
            float glow = Mathf.Lerp(.55f, 1f, charged * charged) * left;
            for (int i = 0; i < rim.Tints.Length; i++)
            {
                gold.a = glow * Drawn(charged, i / 2 % RimPoints / (RimPoints - 1f));
                rim.Tints[i] = gold;
            }
            rim.Recolor();
        }

        private float Near(int row) { return BossRushUI.SmoothStep(Mathf.Clamp01(row * step / NearFade)); }

        public void Dispose()
        {
            under.Dispose();
            paint.Dispose();
            rim.Dispose();
        }
    }
}
