using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>
    /// 内容规划 §9。一趟一份，只记录接任务以后的行为。达成时通知常驻 NPC 委托写目标位。
    /// 传入稳定的屋号、名册编号和真实过门事件。随屋挪动、换边平移与每帧待在门里均不算走过门。
    /// </summary>
    internal sealed class MyriadQuestRun
    {
        internal const int Start = 590400, Count = 14, All = (1 << Count) - 1;
        private readonly Func<int,bool> tracking;
        private readonly Func<int,bool> finish;
        private int complete;
        private bool released;
        // 沿路点另一盏灯不能抹掉先前那盏。0 未亲自点亮，-1 要回灯前重来，正值为跨门数加一。
        private int[] gateSteps;
        private int south = -1, lastEast = -1, lastSouth = -1;
        private int show = -1, passedLamp = -1, firstDoor = -1, firstRoom = -1;
        private MyriadDeck firstDoorDeck;
        private bool caught;
        private readonly HashSet<int> searched = new HashSet<int>();
        private readonly HashSet<int> entered = new HashSet<int>();
        private readonly HashSet<int> drawers = new HashSet<int>();
        private readonly HashSet<int> window = new HashSet<int>();
        private readonly HashSet<int> puppets = new HashSet<int>();
        private readonly HashSet<int> sunned = new HashSet<int>();
        private readonly Dictionary<int,int> watchLaps = new Dictionary<int,int>();

        internal MyriadQuestRun(Func<int,bool> tracking, Func<int,bool> finish)
        {
            this.tracking = tracking ?? throw new ArgumentNullException(nameof(tracking));
            this.finish = finish ?? throw new ArgumentNullException(nameof(finish));
        }

        internal void Release() { released = true; }

        private bool Watching(int q)
        {
            return !released && (complete & (1 << (q-1))) == 0 && tracking(Start + q - 1);
        }

        private void Mark(int q)
        {
            if (Watching(q) && finish(Start + q - 1)) complete |= 1 << (q - 1);
        }

        private static bool Room(int id) { return (uint)id < MyriadGrid.Count; }

        internal void LightAtGate(int lampId)
        {
            if (!Room(lampId) || !Watching(1)) return;
            if (gateSteps == null) gateSteps = new int[MyriadGrid.Count];
            gateSteps[lampId] = 1;
        }

        internal void TakeCage() { if (Watching(5)) { south = 0; lastSouth = -1; } }

        internal void WalkAcross(int fromCell, int toCell, bool onEaves, bool carryingCage)
        {
            bool valid = Room(fromCell) && Room(toCell);
            if (gateSteps != null)
            {
                bool east = valid && onEaves && (lastEast < 0 || lastEast == fromCell) &&
                    MyriadGrid.Neighbor(fromCell,MyriadGrid.East) == toCell;
                for (int i = 0; i < gateSteps.Length; ++i)
                    if (gateSteps[i] > 0) gateSteps[i] = east ? gateSteps[i] + 1 : -1;
                lastEast = east ? toCell : -1;
            }
            if (south >= 0 && south < MyriadGrid.Rows)
            {
                // 转弯只中断这一段。笼仍在手里就能另起一圈，走足后可绕路或换层回鸟房。
                bool step = valid && carryingCage && MyriadGrid.Neighbor(fromCell,MyriadGrid.South) == toCell;
                south = step ? (lastSouth == fromCell ? south + 1 : 1) : 0;
                lastSouth = step ? toCell : -1;
            }
            if (!carryingCage) south = -1;
        }

        internal void ReturnToLight(int lampId, bool burning)
        {
            if (!burning || gateSteps == null || !Room(lampId)) return;
            if (gateSteps[lampId] < 0) gateSteps[lampId] = 1;
            else if (gateSteps[lampId] > MyriadGrid.Cols)
            {
                Mark(1);
                if ((complete & 1) != 0) gateSteps = null;
            }
        }

        internal void ReleaseBird(bool aviary, bool withCage)
        {
            if (aviary && withCage && south >= MyriadGrid.Rows) Mark(5);
            south = -1;
        }

        internal void Joined(MyriadPair pair, bool movedByPlayer, MyriadGrid grid, int showId = -1)
        {
            if (!movedByPlayer || grid == null || !grid.Joined(pair)) return;
            if (pair == MyriadPair.ForgeCoal) Mark(2);
            // 戏是谁拼出来的先记着。看到一半才接下委托，剩下的屋子照样算数。
            if (pair != MyriadPair.StageInn || showId < 0 || show == showId) return;
            show = showId;
            searched.Clear();
        }

        // 没搜完就散了场，同一趟里再把两间拼上，戏台给接了委托的人加演一场。
        internal bool WantsShow { get { return Watching(3); } }

        // 一场戏有自己的序号。只记邻屋内的搜完事件，散场、拆散或换场不能续上一场的数。
        internal void EndShow() { show = -1; searched.Clear(); }

        internal void Searched(MyriadGrid grid, int room, int showId)
        {
            if (!Watching(3) || show < 0 || show != showId || !Room(room) || grid == null) return;
            if (!grid.Joined(MyriadPair.StageInn)) { EndShow(); return; }
            const int stage = 2 * (int)MyriadPair.StageInn;
            if (room == stage || room == stage + 1) return;
            int cell = grid.CellOf(room);
            if (!MyriadGrid.Touching(cell,grid.CellOf(stage)) && !MyriadGrid.Touching(cell,grid.CellOf(stage+1))) return;
            searched.Add(room);
            if (searched.Count >= 3) Mark(3);
        }

        internal void Entered(MyriadDeck deck, int room)
        {
            if (!Watching(4) || (uint)deck > (uint)MyriadDeck.Tower || !Room(room)
                || (deck == MyriadDeck.Tower && room >= 16)) return;
            // 各层复用同一套屋号。移排、循环都不改变房间身份。
            entered.Add((int)deck * MyriadGrid.Count + room);
            if (entered.Count >= 30) Mark(4);
        }

        internal bool HasWatchSpot { get { return watchLaps.Count != 0; } }
        internal void LeftWatchSpot() { watchLaps.Clear(); }

        internal void WatchmanPassed(int actor, int lap)
        {
            if (!Watching(6) || actor < 0 || lap < 0) return;
            int first;
            if (!watchLaps.TryGetValue(actor,out first)) watchLaps.Add(actor,lap);
            else if (lap > first) Mark(6);
        }

        internal void DrawerClaimed(int index, bool playerFirst)
        {
            if (!Watching(7) || !playerFirst || (uint)index >= 100) return;
            drawers.Add(index);
            if (drawers.Count >= 3) Mark(7);
        }

        internal void ShotOutLamp(int lampId)
        {
            if (Watching(8) && lampId >= 0) passedLamp = lampId;
        }

        internal void WindowKill(int actor, bool throughPaper)
        {
            if (!Watching(8) || actor < 0 || passedLamp < 0 || !throughPaper) return;
            window.Add(actor);
            if (window.Count >= 2) Mark(8);
        }

        // 收桥时门神也可能坠到下一层。每层都有同号房，挪排后仍按楼层和屋号辨认。
        internal void GuardianFell(int member, MyriadDeck deck, int room, MyriadDeck otherDeck, int otherRoom)
        {
            if (!Watching(9) || (uint)member > 1 || !Room(room)) return;
            if (firstDoor == -1)
            {
                if (!Room(otherRoom) || (deck == otherDeck && room == otherRoom)) return;
                firstDoor = member;
                firstDoorDeck = deck;
                firstRoom = room;
            }
            else if (member != firstDoor && (deck != firstDoorDeck || room != firstRoom)) Mark(9);
        }

        internal void Grabbed() { if (Watching(10)) caught = true; }

        internal void PuppetFell(int actor)
        {
            if (!Watching(10) || caught || actor < 0) return;
            puppets.Add(actor);
            if (puppets.Count >= 3) Mark(10);
        }

        internal void JumpLanded(bool fromWell, bool onEaves, bool withChai)
        {
            if (fromWell && onEaves && withChai) Mark(11);
        }

        // 这四条缝可以跨趟合，传入 E03 已保存的四位掩码。
        internal void CornerJoined(int seams) { if (seams == 15) Mark(12); }

        internal void ReachedSun(int room, bool movedByPlayer)
        {
            if (!Watching(13) || !Room(room) || !movedByPlayer) return;
            sunned.Add(room);
            if (sunned.Count >= 3) Mark(13);
        }

        internal bool HeardBeat(bool rested, int family)
        {
            if (!rested || (uint)family >= 47 || !Watching(14)) return false;
            Mark(14);
            return (complete & (1 << 13)) != 0;
        }
    }
}
