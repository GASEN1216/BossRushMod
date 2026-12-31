using System;
using System.Collections.Generic;
using Ring = BossRush.MoonwatchLootRules;

namespace BossRush
{
    internal enum MyriadPrize { Sun, Gear, Courtyard }
    internal enum MyriadLatch { Open, Front, Back, Sun, Gear, Courtyard, Armory, Store }

    /// <summary>屋号和箱位固定一趟。门向、所在格、世界坐标和搜箱先后都不进入随机流。</summary>
    internal sealed class MyriadCabinet
    {
        internal readonly MyriadDeck Deck;
        internal readonly int Room, Corner, RingId, Seed, Tokens;
        internal readonly string Kit;
        internal readonly MyriadLatch Latch;
        internal bool Visible { get; private set; }
        internal bool Prize { get; private set; }
        internal bool Opened { get; private set; }

        internal MyriadCabinet(int seed, MyriadDeck deck, int room, string kit, int corner, int ring, MyriadLatch latch, int tokens)
        {
            Deck = deck;
            Room = room;
            Kit = kit;
            Corner = corner;
            RingId = ring;
            Tokens = tokens;
            Latch = latch;
            Seed = unchecked(seed * 1009 + ((int)deck * 48 + room) * 4 + corner);
            Visible = latch == MyriadLatch.Open || latch == MyriadLatch.Front;
        }

        internal void Flip(bool back)
        {
            if (Latch == MyriadLatch.Front) Visible = !back;
            if (Latch == MyriadLatch.Back) Visible = back;
        }

        internal bool Reveal(bool prize)
        {
            if (Visible || Opened || Latch == MyriadLatch.Front || Latch == MyriadLatch.Back) return false;
            Prize = prize;
            Visible = true;
            return true;
        }

        internal bool TryOpen()
        {
            if (!Visible || Opened) return false;
            Opened = true;
            return true;
        }

        internal int Quality(int slot, int roll, int firstRoom = -1)
        {
            // 首访金灯只保第一间明箱的首件好物。仍计腹地箱，不挤占当趟大奖或日照暗格。
            if (slot == 0 && Deck == MyriadDeck.Gallery && Room == firstRoom && Latch == MyriadLatch.Front)
                return 5;
            return slot == 0 && Prize ? MoonwatchRules.Red(roll) : Ring.Grade(RingId,roll);
        }

        internal int Count(Random stream)
        {
            return stream.Next(Ring.MinCount(Ring.Box.Field,RingId),Ring.MaxCount(Ring.Box.Field,RingId)+1);
        }
    }

    internal sealed class MyriadLootRules
    {
        internal const int MaxValue = 100000, Total = 240;
        internal readonly MyriadPrize Prize;
        internal readonly List<MyriadCabinet> Boxes = new List<MyriadCabinet>(Total);
        private readonly int seed;
        private readonly MyriadPattern beat;
        private readonly bool gearStopped, ransacked;
        private bool prizeGiven;

        internal static bool Allowed(int price) { return price >= 0 && price <= MaxValue; }

        internal MyriadLootRules(int seed, bool courtyardUnlocked, MyriadPattern beat, MyriadStates states)
        {
            this.seed = seed;
            this.beat = beat;
            // 黄先生和暗格查询同一份结果。现场状态先独立抽取，不能为了奖品强行停轮。
            gearStopped = !states.Current(MyriadSite.Gear).Baseline;
            ransacked = !states.Current(MyriadSite.Pharmacy).Baseline;
            var rng = new Random(seed);
            if (gearStopped) Prize = (MyriadPrize)rng.Next(courtyardUnlocked ? 3 : 2);
            else Prize = courtyardUnlocked && rng.Next(2) == 1 ? MyriadPrize.Courtyard : MyriadPrize.Sun;
        }

        // 翻乱的是药房第二只明柜，中心圈原有 3–5 件，取走两件后仍有 1–3 件。暗格不参与。
        internal int Stock(MyriadCabinet box, Random roll)
        {
            int original = box.Count(roll);
            return ransacked && box.Deck == MyriadDeck.Gallery && box.Kit == "hall06" &&
                box.Latch == MyriadLatch.Open && box.Corner == 1 ? original - 2 : original;
        }

        private static bool Chief(int room) { return room >= 30 && room <= 34; }

        // 每间一个日照暗格。头目屋三只明箱，翻面屋各面一只明箱，配对屋共用兵器柜。
        // 43 + 43 + 6 + 8 = 100 腹地。5 + 15 + 10 = 30 中心。角屋缺口不放箱。
        private void Gallery(int room, string kit)
        {
            bool chief = Chief(room);
            bool flip = room >= 24 && room < 30;
            int ring = chief ? Ring.Heart : Ring.Inner;
            // hall29..32 缺角顺序东北、西北、东南、西南。
            int skip = room >= 40 && room <= 43 ? (room - 39) % 4 : -1;
            int ordinal = 0;
            void Add(int tier, MyriadLatch latch, int tokens = 0)
            {
                if (ordinal == skip) ++ordinal;
                Boxes.Add(new MyriadCabinet(seed, MyriadDeck.Gallery, room, kit, ordinal++, tier, latch, tokens));
            }
            int ticket = room == 1 || room == 5 || room == 9 || room == 13 ? room / 4 : -1;
            int count = MyriadRules.FixedBoxTokens(beat);
            Add(ring,flip ? MyriadLatch.Front : MyriadLatch.Open,ticket < 0 ? 0 : count / 4 + (ticket < count % 4 ? 1 : 0));
            if (flip) Add(Ring.Inner,MyriadLatch.Back);
            if (chief) { Add(ring,MyriadLatch.Open); Add(ring,kit=="hall26"?MyriadLatch.Store:MyriadLatch.Open); }
            if (room < 16 || room == 22 || room == 23)
                Add(room % 2 == 1 && room < 16 ? Ring.Inner : Ring.Heart, room == 4 ? MyriadLatch.Armory : MyriadLatch.Open);
            Add(ring,MyriadLatch.Sun);
        }

        // 同层按稳定房号传入。檐上空格不计，鼓楼空屋无箱。院子只在四缝齐的档案中开放。
        internal void Plan(MyriadDeck deck, SortedDictionary<int,string> rooms)
        {
            int layer = (int)deck;
            if ((uint)layer >= 4 || rooms.Count != (layer==0 ? 28 : layer==3 ? 16 : 48))
                throw new ArgumentException("Myriad deck count");
            int expected = deck == MyriadDeck.Eaves ? 40 : deck == MyriadDeck.Gallery ? 130 : deck == MyriadDeck.Well ? 60 : 10;
            int before = Boxes.Count;
            bool gear = false, court = false;
            int candidates = 0;
            foreach (var pair in rooms)
            {
                if ((uint)pair.Key >= (deck == MyriadDeck.Tower ? 16u : 48u)) throw new ArgumentException("Myriad room number");
                if (pair.Value != "tower03") ++candidates;
            }
            if (candidates == 0 || 4*candidates < expected) throw new ArgumentException("Myriad chest capacity");
            int ordinal = 0;
            foreach (var pair in rooms)
            {
                int room = pair.Key;
                string kit = pair.Value;
                if (deck == MyriadDeck.Gallery) { Gallery(room,kit); continue; }
                if (kit == "tower03") continue;
                int count = expected / candidates + (ordinal++ < expected % candidates ? 1 : 0);
                bool courtyard = deck == MyriadDeck.Eaves && kit=="roof12" && !court;
                bool wheel = deck == MyriadDeck.Well && kit=="well10" && !gear;
                court |= courtyard;
                gear |= wheel;
                for (int i=0; i<count; ++i)
                {
                    var latch = courtyard && i==0 ? MyriadLatch.Courtyard : wheel && i==0 ? MyriadLatch.Gear : MyriadLatch.Open;
                    int ring = deck==MyriadDeck.Eaves && latch!=MyriadLatch.Courtyard ? Ring.Edge : Ring.Heart;
                    // 檐门西南角留给移动路牌，齿轮台第一箱在北侧。
                    int corner = (i + (kit=="roof08" || wheel ? 1 : 0)) % 4;
                    Boxes.Add(new MyriadCabinet(seed,deck,room,kit,corner,ring,latch,0));
                }
            }
            if (Boxes.Count-before != expected || (deck==MyriadDeck.Well && !gear) ||
                (deck==MyriadDeck.Eaves && !court && Prize==MyriadPrize.Courtyard)) throw new ArgumentException("Myriad missing cabinet");
        }

        internal bool Reveal(MyriadLatch latch, int room)
        {
            if (latch == MyriadLatch.Gear && !gearStopped) return false;
            if (latch!=MyriadLatch.Sun && latch!=MyriadLatch.Gear && latch!=MyriadLatch.Courtyard && latch!=MyriadLatch.Armory && latch!=MyriadLatch.Store)
                return false;
            foreach (var box in Boxes)
            {
                if (box.Latch != latch || (latch == MyriadLatch.Sun && box.Room != room)) continue;
                bool award = !prizeGiven && ((latch == MyriadLatch.Sun && Chief(box.Room) && Prize == MyriadPrize.Sun) ||
                    (latch == MyriadLatch.Gear && Prize == MyriadPrize.Gear) ||
                    (latch == MyriadLatch.Courtyard && Prize == MyriadPrize.Courtyard));
                if (!box.Reveal(award)) return false;
                prizeGiven |= award;
                return true;
            }
            return false;
        }
    }
}
