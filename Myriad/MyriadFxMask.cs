using System;
using System.Collections.Generic;

namespace BossRush
{
    // 预警在判定坐标系中裁开，门洞、静止格不铺底色。屏幕内的一段永远跨过最近的循环接缝。
    internal sealed class MyriadFxMask
    {
        internal readonly struct Band
        {
            internal readonly float Start, End, Side, Radius;
            internal readonly bool Curved;

            internal Band(float start, float end, float side, float radius, bool curved)
            {
                Start = start;
                End = end;
                Side = side;
                Radius = radius;
                Curved = curved;
            }
        }

        internal readonly MyriadStrike Strike;
        internal readonly List<Band> Parts = new List<Band>(4);

        internal MyriadFxMask(MyriadStrike strike, MyriadPoint viewer)
        {
            Strike = strike;
            var d = viewer - strike.Origin;
            float x = d.Dot(strike.Axis), z = d.Dot(strike.Axis.Left);
            float width = strike.HalfWidth + MyriadStrike.Body;
            const int pitch = MyriadGrid.Pitch, period = pitch * 4;
            switch (strike.Move)
            {
                case MyriadMove.Push:
                    // 按本次实际门洞拆成两段。靠近回绕点时门洞也可能在区间两端各切一刀。
                    float gap = Math.Max(0, strike.doorHalf - MyriadStrike.Body);
                    float door = (float)MyriadGrid.Nearest(strike.doorCenter, x, period);
                    float center = (float)MyriadGrid.Nearest(0, z, period);
                    float begin = x - strike.Reach, end = x + strike.Reach;
                    if (gap == 0) { Add(begin, end, center, width); break; }
                    for (int i = -1; i <= 1; ++i)
                    {
                        float p = door + i * period;
                        Add(begin, Math.Min(end, p - gap), center, width);
                        begin = Math.Max(begin, p + gap);
                    }
                    Add(begin, end, center, width);
                    break;
                case MyriadMove.Cross:
                    // 合并横向连续的危险格，重合处只画一次。仍问实际判定决定哪格静止。
                    int left = (int)Math.Floor(x / pitch) - 1;
                    int bottom = (int)Math.Floor(z / pitch) - 1;
                    for (int row = bottom; row < bottom + 4; ++row)
                    {
                        int first = left;
                        for (int col = left; col <= left + 4; ++col)
                        {
                            if (col != left + 4 && Strike.Covers(Point(col * pitch, row * pitch))) continue;
                            Add((first - .5f) * pitch, (col - .5f) * pitch, row * pitch, pitch * .5f);
                            first = col + 1;
                        }
                    }
                    break;
                case MyriadMove.Panel:
                    Add(-strike.Reach, strike.Reach, 0, strike.HalfWidth);
                    break;
                case MyriadMove.FirstMallet:
                case MyriadMove.LateMallet:
                    Add(-MyriadStrike.Body, strike.Reach + MyriadStrike.Body, 0, strike.Reach + MyriadStrike.Body, true);
                    break;
                case MyriadMove.Fire:
                case MyriadMove.Poison:
                case MyriadMove.Smoke:
                case MyriadMove.Palm:
                case MyriadMove.Grab:
                    Add(-width, width, 0, width, true);
                    break;
                case MyriadMove.LanternX:
                case MyriadMove.LanternZ:
                    Add(-width, 0, 0, width, true);
                    Add(0, strike.Reach, 0, width);
                    Add(strike.Reach, strike.Reach + width, 0, width, true);
                    break;
                default:
                    Add(0, strike.Reach, 0, width);
                    break;
            }
        }

        private void Add(float a, float b, float z, float r, bool curved = false)
        {
            if (b > a && Strike.Covers(Point((a + b) * .5f, z))) Parts.Add(new Band(a, b, z, r, curved));
        }

        internal MyriadPoint Point(float along, float side)
        {
            return Strike.Origin + Strike.Axis * along + Strike.Axis.Left * side;
        }

        // 从中线向外找最后仍在实际判定中的点，圆弧精度小于 1 毫米。
        internal float Width(Band part, float along)
        {
            if (!part.Curved) return part.Radius;
            float lo = 0, hi = part.Radius;
            for (int i = 0; i < 14; ++i)
            {
                float mid = (lo + hi) * .5f;
                if (Strike.Covers(Point(along, part.Side + mid))) lo = mid;
                else hi = mid;
            }
            return lo;
        }
    }
}
