using System;
using UnityEngine;

namespace BossRush
{
    // 三层都使用同一个裁过门洞的截面：底墨、推进的朱砂、贴在外沿的金线。
    internal sealed class MyriadFxInk : IDisposable
    {
        private const int Rows = 53, Cols = 11;
        private const float RimWidth = .158f;
        private readonly BossRushGroundSheet ink, wash, edge;
        private readonly BossRushInkLane lane;
        private readonly Color shade = new Color(.105f, .058f, .032f).linear;
        private readonly Color red = new Color(.86f, .275f, .081f).linear;
        private readonly Color gilt = new Color(1f, .77f, .365f).linear;
        private readonly float[] roughness;
        private readonly bool[] behind,overGap;
        internal readonly MyriadStrike Strike;

        // 单轴推排的带子沿屋心轴铺设。把原有的采样行贴到实板与半桥边，
        // 末端恰好压住板缝时只收窄金线，不把桥外的淡墨插值到可走的桥面上。
        private const float TowerDeck=10f,TowerLane=1.5f;
        private static float PushRow(float x,int row,MyriadFxMask.Band part)
        {
            if (row==0 || row==Rows-1) return x;
            float mid=MyriadGrid.Pitch*Mathf.Round(x/MyriadGrid.Pitch);
            float side=x-mid;
            float edge=mid+Mathf.Sign(side)*(Mathf.Abs(side)<(TowerLane+TowerDeck)*.5f ? TowerLane : TowerDeck);
            float start=part.Start+RimWidth,end=part.End-RimWidth;
            if (row==1) return edge>part.Start && edge<start ? edge : x;
            if (row==Rows-2) return edge<part.End && edge>end ? edge : x;
            if (edge<=start || edge>=end) return x;
            int closest=1+Mathf.RoundToInt((edge-start)*(Rows-3)/(end-start));
            return row==Mathf.Clamp(closest,2,Rows-3) ? edge : x;
        }

        // sheltered 给出挡住了的落点，那里不上色。判伤用的是同一条视线。
        internal MyriadFxInk(Transform parent, MyriadStrike strike, MyriadPoint viewer, Func<Vector3, bool> sheltered = null)
        {
            Strike = strike;
            var mask = new MyriadFxMask(strike, viewer);
            int count = mask.Parts.Count;
            if (count == 0) return;
            try
            {
                // 墨线和针匣沿直道铺现成的干笔带，锁定点到终点的测量来自同一掩码。
                if (strike.Move == MyriadMove.Cut || strike.Move == MyriadMove.Needles)
                {
                    var part = mask.Parts[0];
                    lane = new BossRushInkLane(parent, 65);
                    lane.Shape(World(parent, strike.Origin), parent.TransformDirection(Plane(strike.Axis)),
                        part.End - part.Start, part.Radius, null, true);
                    lane.Shown = true;
                    return;
                }
                roughness = new float[Rows * count];
                if (sheltered != null) behind = new bool[Rows * count * Cols];
                if (strike.Move == MyriadMove.Push) overGap = new bool[Rows * count * Cols];
                ink = BossRushInkLane.Painted(parent, "fx_my_wash", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha,
                    count, Rows, Cols, 56, new Rect(.24f, .31f, .44f, .35f));
                wash = BossRushInkLane.Painted(parent, "fx_my_cinnabar", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha,
                    count, Rows, Cols, 57, new Rect(.17f, .42f, .58f, .175f));
                edge = BossRushInkLane.Painted(parent, "fx_my_edge", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive,
                    count, Rows, Cols, 58, new Rect(.19f, .474f, .52f, .047f));
                for (int s = 0; s < count; ++s)
                {
                    var part = mask.Parts[s];
                    int copies = Mathf.Max(1, Mathf.RoundToInt((part.End - part.Start) / 5f));
                    // 推排可长达 96 米。端线若吃满第一格会扩成 1.85 米的发光板。
                    // 将紧邻两端的顶点收进与侧线等宽的范围，保持判定端点、顶点数与弧形预警不变。
                    bool cap = strike.Move == MyriadMove.Push || strike.Move == MyriadMove.Cross;
                    float inset = Mathf.Min(1f / (Rows - 1), RimWidth / (part.End - part.Start));
                    for (int row = 0; row < Rows; ++row)
                    {
                        float t = row / (Rows - 1f);
                        // 圆弧两端多排几个采样点，亮边不会出现两条削平的直线。
                        if (part.Curved) t = .5f - .5f * Mathf.Cos(t * Mathf.PI);
                        else if (cap && row > 0 && row < Rows - 1)
                            t = Mathf.Lerp(inset, 1f - inset, (row - 1f) / (Rows - 3));
                        int strip = s * Rows + row;
                        roughness[strip] = Mathf.PerlinNoise(.417f * strip, .794f) * .2f - .1f;
                        float x = Mathf.Lerp(part.Start, part.End, t);
                        if (overGap != null)
                        {
                            x = PushRow(x,row,part);
                            t = (x-part.Start)/(part.End-part.Start);
                        }
                        float radius = mask.Width(part, x);
                        for (int col = 0; col < Cols; ++col)
                        {
                            float side = col / (Cols - 1f);
                            int index = strip * Cols + col;
                            float offset = side * 2f - 1;
                            if (col == 1 || col == Cols - 2)
                                offset = Mathf.Sign(offset) * (1 - Mathf.Min(.18f, RimWidth / Mathf.Max(.1f, radius)));
                            float across = offset * radius;
                            if (overGap != null)
                            {
                                int k=Math.Abs(col-Cols/2);
                                if (k==1) across=Mathf.Sign(offset)*TowerLane;
                                if (k==3) across=Mathf.Sign(offset)*TowerDeck;
                                float dx=Mathf.Abs(x-MyriadGrid.Pitch*Mathf.Round(x/MyriadGrid.Pitch));
                                float dz=Mathf.Abs(across);
                                overGap[index]=dx>TowerDeck && dz>TowerLane || dz>TowerDeck && dx>TowerLane;
                            }
                            float z = part.Side - across;
                            var p = World(parent, mask.Point(x, z)) + Vector3.up * .068f;
                            ink.Points[index] = wash.Points[index] = edge.Points[index] = p;
                            if (behind != null) behind[index] = sheltered(p);
                            wash.Uv[index].x = .17f + .58f * Mathf.PingPong(t * copies, 1f);
                            edge.Uv[index].x = .19f + .52f * Mathf.PingPong(t * copies, 1f);
                        }
                    }
                }
                ink.Reshape(); wash.Reshape(); edge.Reshape();
                ink.Shown = wash.Shown = edge.Shown = true;
            }
            catch { Dispose(); throw; }
        }

        private static Vector3 Plane(MyriadPoint p) { return new Vector3(p.X, 0f, p.Z); }
        private static Vector3 World(Transform parent, MyriadPoint p) { return parent.TransformPoint(Plane(p)); }

        internal void Charge(float elapsed)
        {
            float filled = Mathf.Clamp01(elapsed / Strike.Delay);
            float fade = 1f - Mathf.SmoothStep(0, 1, (elapsed - Strike.Delay) / .36f);
            if (fade <= 0f)
            {
                if (lane != null) lane.Shown = false;
                if (ink != null) ink.Shown = wash.Shown = edge.Shown = false;
                return;
            }
            if (lane != null) { lane.Charge(filled, fade, 1f - fade); return; }
            if (ink == null) return;
            float hot = Mathf.SmoothStep(0, 1, (filled - .73f) / .27f) * fade;
            float open = Mathf.SmoothStep(0, 1, filled * 7f) * fade;
            var ground = shade;
            ground.a = .52f * open;
            if (overGap==null) ink.Fill(ground);
            for (int i = 0; i < wash.Tints.Length; ++i)
            {
                int line = i / Cols, row = line % Rows, col = i % Cols;
                float fromCenter = Mathf.Abs(col * 2f / (Cols - 1f) - 1f);
                float travel = filled * 1.21f + roughness[line] - fromCenter;
                float crest = Mathf.Clamp01(1f - Mathf.Abs(travel - .10f) * 3.7f);
                Color body = red * (1f + .65f * hot);
                body.a = open * Mathf.Clamp01(travel * 10f) * (.43f + .44f * crest + .12f * hot);
                wash.Tints[i] = body;
                var rim = gilt;
                bool side = col == 0 || col == Cols - 1 || row == 0 || row == Rows - 1;
                rim.a = side ? (.68f + .32f * hot) * open *
                    BossRushInkLane.Drawn(filled, row / (Rows - 1f)) : 0f;
                edge.Tints[i] = rim;
                if (overGap!=null)
                {
                    ink.Tints[i]=ground;
                    if (overGap[i])
                    {
                        // 跨过两楼之间的空处仍留同向的朱砂与细金线，别把脚下的落差涂平。
                        ink.Tints[i].a*=.16f;
                        wash.Tints[i].a*=.16f;
                        edge.Tints[i].a*=.4f;
                    }
                }
                if (behind != null && behind[i]) wash.Tints[i].a = edge.Tints[i].a = ink.Tints[i].a = 0f;
            }
            if (behind != null || overGap!=null) ink.Recolor();
            wash.Recolor();
            edge.Recolor();
        }

        public void Dispose()
        {
            lane?.Dispose();
            ink?.Dispose();
            wash?.Dispose();
            edge?.Dispose();
        }
    }
}
