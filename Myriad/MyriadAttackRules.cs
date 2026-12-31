using System;
using System.Collections.Generic;

namespace BossRush
{
    // 坐标取同一份连续的地面投影。画面换边时平移原点，不能把近端和远端各自吸到最近的一间。
    internal readonly struct MyriadPoint
    {
        internal readonly float X, Z;
        internal MyriadPoint(float x, float z) { X = x; Z = z; }
        public static MyriadPoint operator +(MyriadPoint a, MyriadPoint b) { return new MyriadPoint(a.X + b.X, a.Z + b.Z); }
        public static MyriadPoint operator -(MyriadPoint a, MyriadPoint b) { return new MyriadPoint(a.X - b.X, a.Z - b.Z); }
        public static MyriadPoint operator *(MyriadPoint a, float b) { return new MyriadPoint(a.X * b, a.Z * b); }
        internal float Dot(MyriadPoint v) { return X * v.X + Z * v.Z; }
        internal float Length { get { return (float)Math.Sqrt(Dot(this)); } }
        internal MyriadPoint Normal
        {
            get
            {
                float length = Length;
                if (!(length > .0001f) || float.IsInfinity(length)) throw new ArgumentException("Myriad direction");
                return this * (1f / length);
            }
        }
        internal MyriadPoint Left { get { return new MyriadPoint(-Z, X); } }
    }

    // 枪口到画面两端的裁剪，Exit / Return 同时用于闪光与重生。两点不做关于屏幕中心的翻转。
    internal readonly struct MyriadSeamShot
    {
        internal readonly MyriadPoint Muzzle, Direction, Exit, Return;
        private MyriadSeamShot(MyriadPoint muzzle, MyriadPoint direction, MyriadPoint exit, MyriadPoint entry)
        {
            Muzzle = muzzle;
            Direction = direction;
            Exit = exit;
            Return = entry;
        }

        private static float Limit(float low, float high, float start, float speed)
        {
            return speed == 0f ? float.PositiveInfinity : ((speed > 0f ? high : low) - start) / speed;
        }

        internal static bool TryTrace(MyriadPoint min, MyriadPoint max, MyriadPoint muzzle,
            MyriadPoint heading, out MyriadSeamShot ray)
        {
            ray = default;
            if (!(muzzle.X > min.X && muzzle.X < max.X && muzzle.Z > min.Z && muzzle.Z < max.Z) ||
                !(heading.Length > .0001f) || float.IsInfinity(heading.Length)) return false;
            var d = heading.Normal;
            float forward = Math.Min(Limit(min.X, max.X, muzzle.X, d.X), Limit(min.Z, max.Z, muzzle.Z, d.Z));
            float backward = Math.Min(Limit(min.X, max.X, muzzle.X, -d.X), Limit(min.Z, max.Z, muzzle.Z, -d.Z));
            ray = new MyriadSeamShot(muzzle, d, muzzle + d * forward, muzzle - d * backward);
            return true;
        }

        // 一发只绕一次。照影反打用发射者自己作目标，背枪客要先在画面里背对目标。
        internal MyriadStrike Returning(bool mirror)
        {
            return MyriadStrike.Aim(mirror ? MyriadMove.Ricochet : MyriadMove.BackShot, Return, Direction, (Exit - Return).Length);
        }
    }

    internal enum MyriadMove
    {
        Push, Visitors, Cannon, Panel, FirstMallet, LateMallet, Cross,
        Ricochet, Palm, Fire, Poison, Needles, Smoke, BeamShot, GateShot,
        Charge, LanternX, LanternZ, AbacusShot, BackShot, Cut, StringsShot, Grab
    }

    /// <summary>鼓楼每列 4 间。三格安全只需一条静止的列和三条静止的行，或反过来。</summary>
    internal readonly struct MyriadCross
    {
        internal readonly int Rows, Cols;
        internal MyriadCross(int stillLine, int movingLine, bool transpose)
        {
            if ((uint)stillLine >= 4 || (uint)movingLine >= 4) throw new ArgumentOutOfRangeException();
            int three = 15 ^ (1 << stillLine), one = 1 << movingLine;
            Rows = transpose ? three : one;
            Cols = transpose ? one : three;
        }
        private static int Cell(float coordinate)
        {
            return ((int)Math.Floor(coordinate / MyriadGrid.Pitch + .5f)) & 3;
        }
        internal bool Hit(float x, float z)
        {
            return ((Rows >> Cell(z)) & 1) != 0 || ((Cols >> Cell(x)) & 1) != 0;
        }
    }

    /// <summary>一次锁定只存几何和时钟。每次重击、每名鼓手、每块板各持一份；采样不分配。</summary>
    internal readonly struct MyriadStrike
    {
        internal const float Beat = .5f, Body = .45f, PanelPitch = 3f; // M1 每分钟 120 拍
        internal readonly MyriadMove Move;
        internal readonly MyriadPoint Origin, Axis;
        internal readonly float Delay, Reach, HalfWidth;
        internal readonly MyriadCross Cross;
        internal readonly float doorCenter, doorHalf;

        private MyriadStrike(MyriadMove move, MyriadPoint origin, MyriadPoint axis, float delay, float reach,
            float halfWidth, float door = 0f, float gap = 0f, MyriadCross cross = default)
        {
            bool light = move == MyriadMove.LanternX || move == MyriadMove.LanternZ;
            if (!(reach >= 0f) || (!light && reach == 0f) || !(delay > 0f) || !(halfWidth >= 0f))
                throw new ArgumentOutOfRangeException();
            Move = move;
            Origin = origin;
            Axis = axis.Normal;
            Delay = delay;
            Reach = reach;
            HalfWidth = halfWidth;
            doorCenter = door;
            doorHalf = gap;
            Cross = cross;
        }

        internal static MyriadStrike Push(MyriadPoint row, MyriadPoint axis, float door, float halfGap)
        {
            if (halfGap < 0) throw new ArgumentOutOfRangeException(nameof(halfGap));
            return new MyriadStrike(MyriadMove.Push, row, axis, 4 * Beat, 2 * MyriadGrid.Pitch,
                .5f * MyriadGrid.Pitch, door, halfGap);
        }

        internal static MyriadStrike Both(MyriadPoint origin, MyriadCross cross)
        {
            if (cross.Rows == 0 || cross.Cols == 0) throw new ArgumentException("Missing cross");
            return new MyriadStrike(MyriadMove.Cross, origin, new MyriadPoint(1, 0), 2f, 2 * MyriadGrid.Pitch, 0f, cross: cross);
        }

        // 九宫格用板中心判脚下，边界归正方向，不能在接缝双判。
        internal static int PanelAt(MyriadPoint delta)
        {
            int x = (int)Math.Floor(delta.X / PanelPitch + 1.5f), z = (int)Math.Floor(delta.Z / PanelPitch + 1.5f);
            return (uint)x < 3 && (uint)z < 3 ? x + z * 3 : -1;
        }

        internal static MyriadStrike Pull(MyriadPoint center, int panel, int order)
        {
            if ((uint)panel > 8 || (uint)order > 8) throw new ArgumentOutOfRangeException();
            var delta = new MyriadPoint(panel % 3 - 1, panel / 3 - 1);
            return new MyriadStrike(MyriadMove.Panel, center + delta * PanelPitch, new MyriadPoint(1, 0),
                (3 + order) * Beat, PanelPitch / 2, PanelPitch / 2);
        }

        internal static MyriadStrike Palm(MyriadPoint shadow, float lampDistance)
        {
            if (!(lampDistance >= 0f)) throw new ArgumentOutOfRangeException(nameof(lampDistance));
            return new MyriadStrike(MyriadMove.Palm, shadow, new MyriadPoint(1, 0), 1.5f, 1f,
                1.4f + 1.6f / (1f + lampDistance));
        }

        // 红灯来的两人分别从自己的位置锁定，灭灯的炮沿炮管锁定。手的方向和第二槌锁在起手坐标系。
        internal static MyriadStrike Aim(MyriadMove move, MyriadPoint origin, MyriadPoint axis, float length = 24f)
        {
            switch (move)
            {
                case MyriadMove.FirstMallet:
                case MyriadMove.LateMallet:
                    return new MyriadStrike(move, origin, axis, (move == MyriadMove.FirstMallet ? 2f : 3.5f) * Beat, 3.6f, 0f);
                case MyriadMove.Fire:
                case MyriadMove.Poison:
                case MyriadMove.Smoke: return new MyriadStrike(move, origin, axis, 1.5f, 1f, 2.4f);
                case MyriadMove.Needles:
                case MyriadMove.Cut: return new MyriadStrike(move, origin, axis, 1.5f, length, .5f);
                case MyriadMove.Charge: return new MyriadStrike(move, origin, axis, 1.25f, length, 1.1f);
                case MyriadMove.LanternX:
                case MyriadMove.LanternZ: return new MyriadStrike(move, origin, axis, 1.5f, length, 1f);
                case MyriadMove.Cannon: return new MyriadStrike(move, origin, axis, 3 * Beat, length, 1.2f);
                case MyriadMove.Grab: return new MyriadStrike(move, origin, axis, 1f, 1f, .65f);
                case MyriadMove.Visitors:
                case MyriadMove.Ricochet:
                case MyriadMove.BackShot:
                case MyriadMove.AbacusShot:
                case MyriadMove.StringsShot:
                case MyriadMove.BeamShot:
                case MyriadMove.GateShot: return new MyriadStrike(move, origin, axis, 1f, length, .18f);
                default: throw new ArgumentOutOfRangeException(nameof(move));
            }
        }

        // 墙挡住的那一截既不打也不画，地上看到多长就是多长。
        internal MyriadStrike Until(float reach)
        {
            return new MyriadStrike(Move, Origin, Axis, Delay, Math.Max(.5f, Math.Min(Reach, reach)), HalfWidth, doorCenter, doorHalf, Cross);
        }

        internal int Side(MyriadPoint point)
        {
            return Math.Sign((point - Origin).Dot(Axis.Left));
        }

        // 一整排的纵向坐标按 96 米回绕，门洞只开在对应那间。传入脚下站位，不对描边和判定各加一次身位。
        internal bool Covers(MyriadPoint point)
        {
            MyriadPoint d = point - Origin;
            float x = d.Dot(Axis), z = d.Dot(Axis.Left);
            switch (Move)
            {
                case MyriadMove.Push:
                    float period = 4 * MyriadGrid.Pitch;
                    float gap = Math.Abs((x - doorCenter) % period);
                    float row = Math.Abs(z % period);
                    return Math.Min(row, period - row) <= HalfWidth + Body &&
                        Math.Min(gap, period - gap) + Body >= doorHalf;
                case MyriadMove.Cross: return Cross.Hit(x, z);
                case MyriadMove.Panel: return PanelAt(d) == 4;
                case MyriadMove.LanternX:
                case MyriadMove.LanternZ:
                    float along = Math.Max(0f, Math.Min(x, Reach));
                    return (d - Axis * along).Length <= HalfWidth + Body;
                case MyriadMove.FirstMallet:
                case MyriadMove.LateMallet: return x >= -Body && d.Length <= Reach + Body;
                case MyriadMove.Fire:
                case MyriadMove.Poison:
                case MyriadMove.Smoke:
                case MyriadMove.Palm:
                case MyriadMove.Grab: return d.Length <= HalfWidth + Body;
                default: return x >= 0f && x <= Reach && Math.Abs(z) <= HalfWidth + Body;
            }
        }

        // 送客、弹线等有特殊结算；挡墙、翻滚与重击间隔先由接入层统一检查。
        internal float HeavyDamage
        {
            get
            {
                switch (Move)
                {
                    case MyriadMove.Smoke:
                    case MyriadMove.Panel:
                    case MyriadMove.Grab:
                    case MyriadMove.Ricochet:
                    case MyriadMove.BackShot:
                    case MyriadMove.AbacusShot:
                    case MyriadMove.StringsShot:
                    case MyriadMove.BeamShot:
                    case MyriadMove.GateShot:
                    case MyriadMove.Visitors: return 0f; // 状态、跌落和实际子弹不再补一记重击。
                    default: return BestiaryAbilityRules.Geared(.16f, 3, 0f);
                }
            }
        }

        // 传进来的是导航已确认通畅、能走到的路线长度；若没有出口则本次不能开招。
        internal bool CanArm(MyriadPoint target, MyriadPoint safe, float pathLength, bool blocked)
        {
            const float speed = 4.6f, accel = 70f, reaction = .45f;
            return !blocked && Delay > 0f && Covers(target) && !Covers(safe) &&
                pathLength >= (safe - target).Length - .0001f &&
                pathLength <= speed * (Delay - reaction - speed / (2f * accel));
        }
    }

    // 宿主每名玩家一份。单次翻滚、遮挡或同帧两招命中，不会留下下一帧的补判。
    internal struct MyriadImpactGate
    {
        internal const float Grace = .45f;
        private float next;
        internal bool Accept(float now)
        {
            if (now < next) return false;
            next = now + Grace;
            return true;
        }
    }

    internal struct MyriadTell
    {
        internal readonly MyriadStrike Strike;
        private readonly float impact;
        internal bool Pending { get; private set; }

        internal MyriadTell(MyriadStrike strike, float now, MyriadPoint target, MyriadPoint safe, float pathLength, bool blocked)
        {
            Strike = strike;
            impact = now + strike.Delay;
            Pending = strike.CanArm(target, safe, pathLength, blocked);
        }

        internal void Cancel() { Pending = false; }
        internal bool Resolve(float now, MyriadPoint feet, bool wall, bool rolling, ref MyriadImpactGate gate)
        {
            if (!Pending || now < impact) return false;
            Pending = false;
            return !wall && !rolling && Strike.Covers(feet) && gate.Accept(now);
        }
    }

    // 鼓楼不使用廊间 8 × 6 的 MyriadShift.Destination。
    internal readonly struct MyriadTowerShift
    {
        internal readonly bool Row;
        internal readonly int Line, Step;
        internal MyriadTowerShift(bool row, int line, int step)
        {
            if ((uint)line >= 4 || Math.Abs(step) != 1) throw new ArgumentOutOfRangeException();
            Row = row;
            Line = line;
            Step = step;
        }

        internal int Destination(int cell)
        {
            if ((uint)cell > 15) throw new ArgumentOutOfRangeException(nameof(cell));
            int x = cell % 4, z = cell / 4;
            if (Row && z == Line) x = (x + Step) & 3;
            if (!Row && x == Line) z = (z + Step) & 3;
            return x + z * 4;
        }
    }

    /// <summary>掌鼓人。单次抽板序列用 9 个独立时点，越过多拍时每格仍只撤一次。</summary>
    internal sealed class MyriadDrummerRules
    {
        internal const float DropTime = 10f, StunTime = 4f;
        private int lost, claimed, taken, removed, orders;
        private readonly float[] expires = new float[3];
        private float start;
        private bool pulling, jumped;
        internal bool Double { get { return lost >= 2; } }
        internal int Removed { get { return removed; } }
        internal float StunnedUntil { get; private set; }

        // 跨过两道血线时不吞槌；回血再过同一道线不重发。每次打击只消费一次。
        internal int UpdateLife(float life, float maxLife, float now)
        {
            if (!(maxLife > 0) || !(life > 0))
            {
                claimed = lost;
                taken = 0;
                return 0;
            }
            int count = 0;
            while (lost < 3 && life <= maxLife * (3 - lost) * .25f)
            {
                expires[lost++] = now + DropTime;
                count++;
            }
            return count;
        }

        internal bool PickUp(float now)
        {
            while (claimed < lost && now >= expires[claimed]) claimed++;
            if (claimed == lost) return false;
            claimed++;
            taken++;
            return true;
        }

        internal bool StrikeBack(bool row, int line, int sign, out MyriadTowerShift shift)
        {
            shift = default;
            if (taken == 0 || (uint)line >= 4 || (sign != -1 && sign != 1)) return false;
            taken--;
            shift = new MyriadTowerShift(row, line, sign);
            return true;
        }

        internal void BeginPanels(float now)
        {
            orders = removed = 0;
            start = now;
            pulling = true;
            jumped = false;
        }

        internal bool Withdraw(int panel, int order, float now)
        {
            if (!pulling || (uint)panel > 8 || (uint)order > 8 || (removed & (1 << panel)) != 0 ||
                (orders & (1 << order)) != 0 ||
                now < start + MyriadStrike.Pull(default, panel, order).Delay) return false;
            removed |= 1 << panel;
            orders |= 1 << order;
            return true;
        }

        // 主动从亮板跃下后，这一块立即让出落点；不会提前消费任何一拍的撤板次序。
        internal bool OpenForDive(int panel)
        {
            if (!pulling || (uint)panel > 8 || (removed & (1 << panel)) != 0) return false;
            removed |= 1 << panel;
            return true;
        }

        internal void EndPanels() { pulling = false; }
        internal bool Land(bool choseJump, float now)
        {
            if (!pulling || jumped || !choseJump) return false;
            jumped = true;
            StunnedUntil = now + StunTime;
            return true;
        }
    }

    // 本轮送客只借存活鼓手，炮屋离开原线时取消旧预警。
    internal struct MyriadGuest
    {
        internal readonly int DrummerMask;
        internal bool Red { get { return DrummerMask != 0; } }
        internal bool Armed { get; private set; }
        internal MyriadGuest(bool red, int aliveMask)
        {
            int first = (aliveMask & 15) & -aliveMask;
            int rest = (aliveMask & 15) ^ first;
            int pair = first | (rest & -rest);
            if (red && rest == 0) throw new ArgumentException("Two drummers required");
            DrummerMask = red ? pair : 0;
            Armed = true;
        }
        internal void ShiftAway() { if (!Red) Armed = false; }
    }

    /// <summary>照影屋。一次出膛或一刀的结算对象，子弹或挥刀结束即丢弃，同一目标九个接收器只领一次。</summary>
    internal struct MyriadMirrorHit
    {
        private bool returned, resolved;
        internal bool TryReturn(bool hitWall)
        {
            if (hitWall) resolved = true;
            if (returned || resolved) return false;
            returned = true;
            return true;
        }
        internal bool Hit(int image)
        {
            if (resolved || (uint)image > 8) return false;
            resolved = true;
            return true;
        }
    }

    /// <summary>影班主每 15 秒点回一盏。灯位 0 至 3 与四面幕共用编号。</summary>
    internal struct MyriadScreens
    {
        private int dark;
        private float next;
        internal bool Lit(int lamp) { return (uint)lamp < 4 && (dark & (1 << lamp)) == 0; }

        internal void Extinguish(int lamp, float now)
        {
            if (!Lit(lamp)) return;
            if (dark == 0) next = now + 15f;
            dark |= 1 << lamp;
        }

        internal void Relight(float now)
        {
            while (dark != 0 && now >= next)
            {
                dark &= dark - 1;
                next += 15f;
            }
        }
    }

    /// <summary>百斗先生。预告锁定编号和内容，抢到与出招互斥。</summary>
    internal struct MyriadDrawer
    {
        internal readonly int Index;
        internal readonly MyriadStrike Tell;
        private readonly float started;
        private bool pending;
        internal MyriadDrawer(int index, MyriadMove contents, MyriadPoint at, MyriadPoint axis, float now)
        {
            if ((uint)index >= 100 || contents < MyriadMove.Fire || contents > MyriadMove.Smoke)
                throw new ArgumentOutOfRangeException();
            Index = index;
            Tell = MyriadStrike.Aim(contents, at, axis);
            started = now;
            pending = true;
        }
        internal bool Open(int index, bool player, float now)
        {
            if (!pending || index != Index || now < started || player != (now < started + Tell.Delay)) return false;
            pending = false;
            return true;
        }
    }

    internal struct MyriadBeam
    {
        private float groundedUntil;
        internal bool CutRope(float now)
        {
            if (now < groundedUntil) return false;
            groundedUntil = now + 8f;
            return true;
        }
        internal bool Grounded(float now) { return now < groundedUntil; }
    }

    internal static class MyriadGatePair
    {
        internal static float Damage(float incoming, int room, int otherRoom, bool otherAlive)
        {
            return otherAlive && room >= 0 && room == otherRoom ? incoming * .25f : incoming;
        }
    }

    internal struct MyriadNightWatch
    {
        private int knocks;
        private float remaining;
        internal float SpeedFactor { get { return 1f + .25f * knocks; } }
        internal bool Running { get { return remaining > 0f; } }
        internal bool NextCharge(char mark)
        {
            int required = mark == '一' ? 1 : mark == '二' ? 2 : 3;
            return !Running && knocks + 1 >= required;
        }
        internal bool Knock(bool row, char mark = '三')
        {
            if (Running) return false;
            bool dash = NextCharge(mark);
            ++knocks;
            if (!dash) return false;
            remaining = row ? MyriadGrid.Width : MyriadGrid.Height;
            return true;
        }

        // 行进的实际里程，不能用换边前后世界坐标的跳变。倒退不会抄近道。
        internal void Travel(float along)
        {
            if (!Running || !(along > 0f)) return;
            remaining = Math.Max(0f, remaining - along);
            if (!Running) knocks = 0;
        }
    }

    // 弹丸每发只拦一次。滚灯离开门框后才重新计次。提闸即放，不因再次落闸而续时。
    internal struct MyriadShutter
    {
        internal const float Duration = 1.25f;
        private float until;
        internal bool Holding { get { return until > 0; } }
        internal void Lift() { if (Holding) until = -1; }

        internal bool Hold(float now, bool shut, bool crossing)
        {
            if (until == 0 && shut && crossing) until = now + Duration;
            if (!shut || now >= until) Lift();
            return Holding;
        }

        // 只取本帧行程里最接近门框的一点，快弹也不用按速度逐段采样。
        internal static float Nearest(MyriadPoint toward, MyriadPoint step)
        {
            float square = step.Dot(step);
            return square > 0 ? Math.Min(1f, Math.Max(0f, toward.Dot(step) / square)) : 0f;
        }
    }

    // 未每次落笔停至多一秒半，攒满或擦回木就补追。盯住时连补步也停下，不耗余量。
    // 末按尚能动的同伴排序。最后一只不用等待不存在的前队。
    internal struct MyriadWoodSteps
    {
        private char previous;
        private float elapsed;
        private bool charged;
        internal float Saved { get; private set; }
        internal bool Hurry { get; private set; }

        internal bool Wait(char mark, bool watched, int ahead, float dt)
        {
            if (previous != mark)
            {
                elapsed = 0;
                if (mark != '未' && mark != '木') Saved = 0;
                // 还欠着上次的步子，来回擦写不能让追击者一直停住。
                charged = Saved > 0;
                previous = mark;
            }
            Hurry = false;
            if (mark == '未' && !charged)
            {
                Saved += dt;
                if (Saved >= 1.5f - .0001f) { Saved = 1.5f; charged = true; }
                return true;
            }
            if (watched)
            {
                elapsed = 0;
                return true;
            }
            if (Saved > 0)
            {
                Hurry = true;
                Saved -= dt;
                if (Saved < .0001f) Saved = 0;
            }
            if (mark != '末') return false;
            elapsed += dt;
            return elapsed < ahead * .6f;
        }
    }

    // MB11 只记脚下沿这条通廊前进的净距离。玩家不换坐标，灯的相对位置才按周期展开。
    // 6.9 米/秒跑完横排要 27.83 秒，9.6 米/秒的灯已多走 75 米。起步须看得见灯，
    // 起跑后允许折返躲障和体力耗尽步行。只要还没被套圈，身后的灯越过屋门不算撞人。
    internal struct MyriadLanternTrail
    {
        private MyriadPoint previous;
        private bool following, awarded;
        private float previousLead;
        internal float Travel { get; private set; }

        internal bool Step(bool row, MyriadPoint feet, MyriadPoint lantern, float dt, float speed, bool hit)
        {
            if (awarded) return false;
            int length = row ? MyriadGrid.Width : MyriadGrid.Height;
            var gap = lantern - feet;
            float lead = row ? gap.X : gap.Z;
            lead -= length * (float)Math.Floor(lead / length);
            float side = row ? gap.Z : gap.X;
            var step = feet - previous;
            bool continuous = !following || step.Length <= .3f + 1.7f * Math.Max(0f, speed) * dt;
            previous = feet;
            // 轴向相对距离绕过零点才发生反超或套圈。只看一帧的绝对距离会把慢跑者误判成撞灯。
            bool passed = following && Math.Abs(lead - previousLead) > length * .5f;
            previousLead = lead;
            if (hit || !continuous || passed || Math.Abs(side) >= MyriadGrid.Pitch * .5f || lead < 1)
            {
                following = false;
                Travel = 0;
                return false;
            }
            if (!following)
            {
                following = lead <= 17;
                return false;
            }
            Travel += row ? step.X : step.Z;
            if (Travel < length) return false;
            awarded = true;
            return true;
        }
    }

    internal static class MyriadRollingLights
    {
        internal const float Lap = 20f;
        private static float Period(bool row) { return row ? MyriadGrid.Width : MyriadGrid.Height; }
        internal static MyriadPoint Position(bool row, MyriadPoint crossing, float seconds)
        {
            float progress = seconds / Lap;
            float offset = Period(row) * (progress - (float)Math.Floor(progress + .5f));
            return crossing + (row ? new MyriadPoint(offset, 0) : new MyriadPoint(0, offset));
        }

        // 检测一帧里的扫过区间。先在展开的轴上取最接近的那份，避免换边那帧把整条街扫一遍。
        internal static MyriadStrike Sweep(bool row, MyriadPoint crossing, float from, float until, MyriadPoint near)
        {
            if (until < from) throw new ArgumentOutOfRangeException(nameof(until));
            float length = Period(row);
            float travel = (until - from) * length / Lap;
            var axis = row ? new MyriadPoint(1, 0) : new MyriadPoint(0, 1);
            var mid = Position(row, crossing, (from + until) * .5f);
            float k = (float)Math.Round((near - mid).Dot(axis) / length);
            var start = mid + axis * (length * k - travel * .5f);
            var move = row ? MyriadMove.LanternX : MyriadMove.LanternZ;
            return MyriadStrike.Aim(move, start, axis, travel);
        }

        internal static bool Swept(bool row, MyriadPoint crossing, float from, float until, MyriadPoint feet)
        {
            return until >= from && Sweep(row, crossing, from, until, feet).Covers(feet);
        }
    }

    // 同一个世界共用一条战斗提示通道。撞上预告、对白或别人的喊声就放弃这次机会，不排队补喊。
    internal sealed class MyriadCalls
    {
        private readonly HashSet<string> heard = new HashSet<string>(StringComparer.Ordinal);
        private float next, nextPost;
        internal bool Quiet(float now) { return now >= next; }
        internal void Hold(float now) { next = now + 3.35f; }
        internal bool MaySpeak(float now, string key)
        {
            return Quiet(now) && (key[0] != 'C' || now >= nextPost) && !heard.Contains(key);
        }
        internal void Spoke(float now, string key)
        {
            heard.Add(key);
            if (key[0] == 'C') nextPost = now + 14f;
            Hold(now);
        }
    }

    internal struct MyriadAbacus
    {
        private int count;
        private long last;
        private bool fired, dodged;
        internal bool CountingAloud { get { return count == 5 || count == 6; } }
        // 传同一玩家单调递增的开火编号，霰弹的多枚弹丸及伤害回调不再拨第二次。
        internal bool OnShot(long shot)
        {
            if (fired && shot <= last) return shot == last && dodged;
            fired = true;
            last = shot;
            count = (count + 1) % 7;
            dodged = count == 0;
            return dodged;
        }
        internal void Reload() { count = 0; }
    }

    internal static class MyriadStrings
    {
        internal const float Bind = 2f;
        internal static bool Shoots(int seenMask) { return (seenMask & 7) != 0; }
        internal static bool Advances(int puppet, int seenMask)
        {
            return (uint)puppet < 3 && ((seenMask >> puppet) & 1) == 0;
        }
    }
}
