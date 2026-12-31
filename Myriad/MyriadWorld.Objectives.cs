using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        internal MyriadQuestRun Quests { get { return NpcQuestRuntimeModule.MyriadVisit; } }
        private ulong darkRooms = 0;
        private bool seized, cage = false;
        private int puppetsFallen, jumpCount, lords, silentChiefs;
        private int roomOfLastBeat = -1, waitingBeats;
        private MyriadHouse lastWalk;
        private Vector3 watchPoint;
        private int recentBeat = -1;
        private readonly int[] straight = new int[4];
        private int lapFlags;
        internal bool DarkRoom(int id) { return (uint)id < 48 && (darkRooms & (1UL << id)) != 0; }

        internal void Stamp(int number)
        {
            if (!disposed && number >= 1 && number <= 14) MyriadRuntimeModule.Persistence?.Stage(book: 1 << (number - 1));
        }

        internal void PapermanGrab()
        {
            seized = true;
            Quests?.Grabbed();
        }

        partial void WellJumped(bool withChai)
        {
            Quests?.JumpLanded(true, true, withChai);
            MyriadHonors.Award("special_delivery");
            if (++jumpCount == 3) Stamp(14);
        }

        internal void BindQuestKills()
        {
            Enemies.Died += Defeated;
            Enemies.Spawned += KeeperImage;
            Loot.Opened += Searched;
            GateLit += QuestLamp;
            GateRevisited += BackAtGate;
            PairJoined += PairObjective;
            SunReached += SunObjective;
            ShowOver += ShowObjective;
            PaperLampOut += LampDown;
            ThroughPaperKill += PaperKill;
            watchPoint = CharacterMainControl.Main.transform.position;
        }

        private void UnbindObjectives()
        {
            if (Enemies != null) { Enemies.Died -= Defeated; Enemies.Spawned -= KeeperImage; }
            Loot.Opened -= Searched;
            GateLit -= QuestLamp;
            GateRevisited -= BackAtGate;
            PairJoined -= PairObjective;
            SunReached -= SunObjective;
            ShowOver -= ShowObjective;
            PaperLampOut -= LampDown;
            ThroughPaperKill -= PaperKill;
        }

        private void Defeated(MyriadRoster.Post p, DamageInfo hit)
        {
            if (disposed) return;
            // 井底的木头人一样会伸手抓人，放倒了也一样算。
            if (p.Slot.Post == MyriadPost.Puppet)
            {
                Quests?.PuppetFell(p.Slot.Id);
                if (++puppetsFallen == 3 && !seized) Stamp(7);
            }
            var chief = p.Slot.Chief;
            if (chief == MyriadChief.Drum)
            {
                RememberKeeper(p);
                MyriadHonors.Award("take_a_break");
                MyriadRuntimeModule.Persistence?.Stage(lights: 1 << 18);
            }
            if ((int)chief < (int)MyriadChief.Mirror || (int)chief > (int)MyriadChief.Gates) return;
            if (chief == MyriadChief.Gates)
                foreach (var other in Enemies.Posts)
                    if (other != p && other.Slot.Chief == MyriadChief.Gates && !other.Dead) return;
            lords |= 1 << ((int)chief - (int)MyriadChief.Mirror);
            MyriadRuntimeModule.Persistence?.Stage(masters: lords);
            if (Pattern == MyriadPattern.Silent && ++silentChiefs == 2) Stamp(13);
        }

        private void LampDown(int id) { Quests?.ShotOutLamp(id); DousedLamp(id); }
        private void PaperKill(int id) { Quests?.WindowKill(id, true); }
        private void QuestLamp(int id) { ObserveGate(id); Quests?.LightAtGate(id); }
        private void BackAtGate(int id) { Circuit(id); Quests?.ReturnToLight(id, true); }
        private void Searched(MyriadDeck d, int id, int cabinet)
        {
            if (d == MyriadDeck.Gallery && Showing != -1 && Loot.AllVisibleOpened(d, id))
                Quests?.Searched(Gallery, id, Showing);
        }
        private void PairObjective(MyriadPair pair, bool manual) { Quests?.Joined(pair, manual, Gallery, Showing); }
        private void ShowObjective() { Quests?.EndShow(); }
        private void SunObjective(int id, bool manual) { Quests?.ReachedSun(id, manual); }

        // 守点按第一次听到更夫的脚点算。衣柜、落井、移屋中的离位同样算走开。
        // 巡逻早于 QuestFeet 更新，必须在判定第二圈之前先核脚点。
        private void CheckWatchSpot(Vector3 at)
        {
            if ((at - watchPoint).sqrMagnitude <= 1.96f) return;
            watchPoint = at;
            Quests?.LeftWatchSpot();
        }

        private void QuestFeet()
        {
            var who = CharacterMainControl.Main;
            if (!who || disposed) return;
            var at = who.transform.position;
            CheckWatchSpot(at);
            var home = Find(Current, at);
            if (home == null || Mathf.Abs(at.y - home.Position.y) > 2) return;
            // 只暂缓被移排带走或收桥保护可能推回的那一步。异层和同层未挪的通道仍可走。
            bool movingStep = moving == Current && planCount > 0 &&
                (held[home.Id] || (lastWalk != null && lastWalk.Deck == Current && held[lastWalk.Id]));
            if (shifting && movingStep) return;
            if (lastWalk != home) Quests?.Entered(home.Deck, home.Id);
            if (recentBeat != beatIndex)
            {
                if (recentBeat >= 0 && moving == Current && natural)
                {
                    if (roomOfLastBeat != home.Id) waitingBeats = 0;
                    if (++waitingBeats == 3) Stamp(2);
                    roomOfLastBeat = home.Id;
                }
                // 听鼓和过门分别记。空响及无关排的落锁不覆盖上一个脚点。
                if (recentBeat < 0 || movingStep) lastWalk = home;
                recentBeat = beatIndex;
            }
            if (lastWalk == home) return;
            if (lastWalk != null && lastWalk.Deck == Current && Current != MyriadDeck.Tower)
            {
                int a = CellOf(Current, lastWalk.Id), b = CellOf(Current, home.Id);
                if (Current == MyriadDeck.Eaves) ObserveStep(a, b);
                Quests?.WalkAcross(a, b, Current == MyriadDeck.Eaves, cage);
                for (int i = 0; i < straight.Length; ++i)
                {
                    if (MyriadGrid.Neighbor(a, 1 << i) != b) straight[i] = 0;
                    else if (++straight[i] == ((i & 1) == 0 ? MyriadGrid.Rows : MyriadGrid.Cols))
                    {
                        lapFlags |= 1 << i;
                        if (lapFlags == 15) Stamp(1);
                    }
                }
            }
            else
            {
                observing = 0;
                Quests?.WalkAcross(-1, -1, false, cage);
                Array.Clear(straight, 0, straight.Length);
            }
            lastWalk = home;
            waitingBeats = 0;
            roomOfLastBeat = -1;
        }
    }
}
