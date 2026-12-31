using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private sealed class Departure
        {
            internal int Route;
            internal float Hold;
            internal MyriadHouse Room;
            internal Transform Point;
            internal LineRenderer Ring;
            internal SpriteRenderer Fill;
            internal SkyIslandExtractionCountdown Bar;
            internal MyriadExitChoice Request;
        }

        private const float ExitRadius = 1.65f;
        private readonly List<Departure> departures = new List<Departure>(5);
        private readonly List<MyriadExitChoice> lampChoices = new List<MyriadExitChoice>(4);
        private Departure countdown, selectedLift;
        private int gateOfArrival = -1, departed, lastSecond = -1, fakeExitId = -1, loopCount;
        private float timeInside;
        private MyriadHouse walkingOut;
        private bool ropeCaught, checkedOut, usedToken, fakeExitExposed, loopWarned;
        internal bool InnPaid { get { return checkedOut; } }
        internal int LampCount { get { return litLamps.Count; } }
        internal event Action<int> GateLit;
        internal event Action<int> GateRevisited;
        internal int ExitLights { get { return departed == 0 ? 0 : 1 << (departed - 1); } }
        internal int ExitStamps { get; private set; }

        private MyriadExitChoice AddExitChoice(MyriadHouse room, string key, Vector3 position, int mode)
        {
            var site = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadExitChoice>(
                room.Root, "MyriadExit_" + key, position, marker =>
                {
                    marker.World = this;
                    marker.Key = "BossRush_Myriad_" + key;
                    marker.Room = room;
                    marker.Mode = mode;
                    var hit = marker.GetComponent<SphereCollider>();
                    hit.radius = 1.66f;
                    hit.isTrigger = true;
                });
            if (!site) throw new InvalidOperationException("Myriad " + key);
            return site;
        }

        private void AddDeparture(int route, MyriadHouse room, Vector3 at, float seconds)
        {
            var point = MyriadHouse.Child(room.Root, "Departure_" + route);
            point.localPosition = at;
            var ring = SkyIslandGroundRing.Create(point, Vector3.up * SkyIslandGroundRing.GroundLift);
            var color = new Color(.60f, .84f, .86f, .78f);
            SkyIslandGroundRing.SetShape(ring, ExitRadius, .24f, color);
            var fill = SkyIslandGroundRing.AddFill(ring, ExitRadius, new Color(color.r, color.g, color.b, 0));
            SkyIslandGroundRingPulse.Attach(ring, .24f, color, fill, .16f);
            ring.gameObject.SetActive(false);
            var area = new Departure { Room = room, Point = point, Route = route, Hold = seconds,
                Ring = ring, Fill = fill, Bar = new SkyIslandExtractionCountdown(point, seconds) };
            if (route == 5)
                area.Request = AddExitChoice(room, "EX05.action", at + .58f * Vector3.up, 5);
            departures.Add(area);
        }

        private void AddLoopGate(MyriadHouse room)
        {
            var point = MyriadHouse.Child(room.Root, "Departure_Loop");
            point.localPosition = Vector3.forward * 4f;
            var ring = SkyIslandGroundRing.Create(point, Vector3.up * SkyIslandGroundRing.GroundLift);
            var color = new Color(.60f, .84f, .86f, .78f);
            SkyIslandGroundRing.SetShape(ring, ExitRadius, .24f, color);
            var fill = SkyIslandGroundRing.AddFill(ring, ExitRadius, new Color(color.r, color.g, color.b, 0));
            SkyIslandGroundRingPulse.Attach(ring, .24f, color, fill, .16f);
            ring.gameObject.SetActive(false);
            departures.Add(new Departure { Room = room, Point = point, Route = -2, Hold = 8f,
                Ring = ring, Fill = fill, Bar = new SkyIslandExtractionCountdown(point, 8f) });
        }

        internal bool IsTrueExitRoom(int roomId)
        {
            return GalleryExits.LeadsOut(roomId, Gallery.SunRoom);
        }

        private void InstallDepartures()
        {
            var who = CharacterMainControl.Main;
            var gate = Find(MyriadDeck.Eaves, who.transform.position);
            if (gate == null || gate.Front != "roof08")
                throw new InvalidOperationException("Myriad arrival gate");
            gateOfArrival = gate.Id;
            fakeExitId = Rng.Next(2) == 0 ? MyriadGrid.ExitA : MyriadGrid.ExitB;
            fakeExitExposed = false;
            Sign("BossRush_Myriad_TOUCH.01", "TOUCH.01");
            Sign("BossRush_Myriad_EX05.action", "EX05.action");
            foreach (var home in Rooms)
            {
                if (home.Front != "roof08") continue;
                lampChoices.Add(AddExitChoice(home, "TOUCH.01", new Vector3(1.94f, .84f, 3.33f), 2));
                if (home.Id != gateOfArrival) AddLoopGate(home);
            }
            AddDeparture(1, ById[(int)MyriadDeck.Gallery, MyriadGrid.ExitA], Vector3.back * 6.14f, 10f);
            AddDeparture(1, ById[(int)MyriadDeck.Gallery, MyriadGrid.ExitB], Vector3.back * 6.14f, 10f);
            AddDeparture(2, gate, Vector3.forward * 4f, 8f);
            AddDeparture(3, ById[(int)MyriadDeck.Gallery, 11], Vector3.forward * 7.53f, 5f);
            AddDeparture(5, ById[(int)MyriadDeck.Well, CentralHoist], Vector3.zero, 12f);
        }


        private bool Illuminate(MyriadExitChoice lamp)
        {
            if (!lamp || !lamp.isActiveAndEnabled || lamp.Glow) return false;
            var wick = MyriadHouse.Child(lamp.Room.Visual, "EavesFlame");
            wick.localPosition = new Vector3(1.938f, 2.65f, 3.6f);
            var fire = wick.gameObject.AddComponent<Light>();
            fire.type = LightType.Point;
            fire.color = new Color(1f, .58f, .202f);
            fire.shadows = LightShadows.None;
            fire.intensity = 2.8f;
            fire.range = 5.4f;
            lamp.Glow = fire;
            return true;
        }

        internal bool CanChooseExit(MyriadExitChoice site)
        {
            if (!CanUseSite() || !site || Current != site.Room.Deck || FloorMoving || departed != 0 || TokenBusy ||
                !Session || !Session.Ready) return false;
            return site.Mode == 2 ? !site.Glow : selectedLift == null;
        }

        internal void ChooseExit(MyriadExitChoice site)
        {
            if (!CanChooseExit(site)) return;
            Vector3 at = CharacterMainControl.Main.transform.position;
            if ((site.transform.position - at).sqrMagnitude > 6.25f) return;
            if (site.Mode == 5)
            {
                if (pausedUntil <= Time.time)
                {
                    Duckov.UI.NotificationText.Push(MyriadLines.Text("EX05.fail"));
                    return;
                }
                foreach (var d in departures)
                    if (d.Request == site && (d.Point.position - at).sqrMagnitude <= ExitRadius * ExitRadius)
                    {
                        selectedLift = d;
                        sounds.Play("W04", d.Point);
                        break;
                    }
                return;
            }
            if (!LightLamp(site.transform, () => Illuminate(site)))
            {
                Duckov.UI.NotificationText.Push(MyriadLines.Text("EX02.need"));
                return;
            }
            GateLit?.Invoke(site.Room.Id);
            if (LampCount <= 3)
                Duckov.UI.NotificationText.Push(string.Format(MyriadLines.Text("EX02.count"), LampCount));
        }

        // 东家的后门已经放行。退房只卖这次放行，保留实际付款记录给撤离圈判断。
        private bool CanCheckOut { get { return !LandlordExit && !checkedOut; } }

        // 只有秋娘确认结账后调用。离开后门再回来不重复收钱。
        internal bool CheckOut()
        {
            if (!CanCheckOut || !Session || !Session.Ready || disposed || Current != MyriadDeck.Gallery ||
                Find(Current, CharacterMainControl.Main.transform.position) != ById[(int)MyriadDeck.Gallery, 11]) return false;
            if (!BossRushMoneyTransfer.TryDebit(3000L, true, true, "Myriad")) return false;
            checkedOut = true;
            sounds.Play("R18", ById[(int)MyriadDeck.Gallery, 11].Root);
            return true;
        }

        // 空中抓住、升至绳顶后由天井再次核对。不能从普通交互调用。
        internal bool RopeExtract()
        {
            if (disposed || !Session || !Session.Ready || departed != 0 || ropeCaught || TellingEnding || WholeFarewell) return false;
            var who = CharacterMainControl.Main;
            if (!who || !who.CharacterItem || who.MaxWeight <= 0 ||
                !(who.CharacterItem.TotalWeight <= .70f * who.MaxWeight)) return false;
            ropeCaught = true;
            return true;
        }

        private bool LandlordExit { get { return !First && Story.LandlordPass; } }

        private bool OpenExit(Departure area)
        {
            if (Current != area.Room.Deck) return false;
            if (LandlordExit && WouldLoop(area)) return true;
            switch (area.Route)
            {
                case 1: return Gallery.SunRoom != area.Room.Id;
                case 2: return LampCount >= 3 && gateOfArrival == area.Room.Id;
                case 3: return checkedOut;
                case 5: return pausedUntil > Time.time;
                default: return false;
            }
        }

        private bool IsLoopTrap(Departure area)
        {
            return !LandlordExit && WouldLoop(area);
        }

        private bool WouldLoop(Departure area)
        {
            switch (area.Route)
            {
                case 1: return area.Room.Id == fakeExitId && Gallery.SunRoom != area.Room.Id;
                case 2: return LampCount < 3;
                case -2: return true;
                case 3: return !checkedOut;
                default: return false;
            }
        }

        private bool RingVisible(Departure area)
        {
            if (Current != area.Room.Deck) return false;
            if (LandlordExit && WouldLoop(area)) return true;
            if (area.Route == 1) return Gallery.SunRoom != area.Room.Id;
            if (area.Route == 2 || area.Route == -2) return LampCount > 0;
            if (area.Route == 3) return checkedOut || !First;
            return OpenExit(area);
        }

        private void RecognizeLandlord()
        {
            if (!LandlordExit) return;
            fakeExitExposed = false;
            foreach (var gate in departures)
            {
                if (gate.Route != 1 || gate.Room.Id != fakeExitId) continue;
                var jade = new Color(.60f, .84f, .86f, .78f);
                SkyIslandGroundRing.SetShape(gate.Ring, ExitRadius, .24f, jade);
                SkyIslandGroundRingPulse.Attach(gate.Ring, .24f, jade, gate.Fill, .16f);
            }
            LeaveCountdown();
        }

        private void LoopTeleport(Departure area)
        {
            if (disposed || !Session || !Session.Ready || departed != 0 || shifting || Traveling || InCloset || !Navigation.Ready) return;
            var who = CharacterMainControl.Main;
            if (!who || !who.Health || who.Health.IsDead) return;
            LeaveCountdown();
            CancelToken();
            Vector3 origin = who.transform.position;
            var safePool = new List<Vector3>(16);
            var linkedFallback = new List<Vector3>(44);
            int skip = area != null && area.Room != null && area.Room.Deck == MyriadDeck.Gallery ? area.Room.Id : -1;
            for (int id = 0; id < 48; ++id)
            {
                if (id == skip || id == MyriadGrid.FalseVault || id == MyriadGrid.ExitA ||
                    id == MyriadGrid.ExitB || id == MyriadGrid.LowDoor) continue;
                var room = ById[(int)MyriadDeck.Gallery, id];
                if (room == null || room.Walk == null || room.Walk.Length == 0) continue;
                Vector3 free = NearFree(room, Vector3.zero);
                Vector3 hit;
                if (!Navigation.TryNearest(MyriadDeck.Gallery, free, 4f, out hit)) continue;
                hit.y = Height(MyriadDeck.Gallery) + .04f;
                bool linked = LandingLinked(hit, true);
                if (linked) linkedFallback.Add(hit);
                if (linked || (Mathf.Abs(room.Position.x - origin.x) <= 48f && Mathf.Abs(room.Position.z - origin.z) <= 24f))
                    safePool.Add(hit);
            }
            var pool = safePool.Count > 0 ? safePool : linkedFallback;
            if (pool.Count == 0) return;
            Vector3 dest = pool[Rng.Next(pool.Count)];
            if (!BeginLoop(area, dest)) return;
            foreach (var d in departures)
                if (d.Ring && d.Ring.gameObject.activeSelf) d.Ring.gameObject.SetActive(false);
        }

        private void CompleteLoopLanding(Departure area, MyriadHouse target)
        {
            var who = CharacterMainControl.Main;
            Vector3 at = who ? who.transform.position : Vector3.zero;
            sounds.Play("D13", at);
            sounds.Play("P14", at);
            if (area != null && area.Route == 1 && !fakeExitExposed)
            {
                fakeExitExposed = true;
                var crimson = new Color(.88f, .18f, .16f, .82f);
                SkyIslandGroundRing.SetShape(area.Ring, ExitRadius, .24f, crimson);
                SkyIslandGroundRingPulse.Attach(area.Ring, .24f, crimson, area.Fill, .16f);
            }
            if (area != null && target != null && who && who.Health && !who.Health.IsDead &&
                MyriadRuntimeModule.Persistence?.RecordLoopHit() == true && Story.FakeLoopHits < int.MaxValue)
                Story.FakeLoopHits++;
            ++loopCount;
            int route = area != null ? area.Route : 0;
            if (route == 1) Narrate("EX01.loop");
            else if (route == 2) Narrate("EX02.few");
            else if (route == -2) Narrate("EX02.wrong");
            else Narrate("EX03.unpaid");
            Debug.Log("[Myriad] LOOP_EXIT route=" + route + " room=" + (target != null ? target.Id : -1) + " count=" + loopCount);
        }

        private bool IntoSunlight(Vector3 at)
        {
            int id = Gallery.SunRoom;
            if (Current != MyriadDeck.Gallery || FloorMoving || id != MyriadGrid.ExitA && id != MyriadGrid.ExitB)
            {
                walkingOut = null;
                return false;
            }
            var room = ById[(int)MyriadDeck.Gallery, id];
            Vector3 local = at - room.Position;
            float x = Mathf.Abs(local.x), z = Mathf.Abs(local.z);
            if (Mathf.Abs(local.y) > 2f || x > 12f || z > 12f)
            {
                walkingOut = null;
                return false;
            }
            // 进门时先走入屋内，出门跨过门槛才算。相邻屋滑过、沿桥经过均不算。
            if (Mathf.Max(x, z) < 8.74f)
            {
                // 跨出去就算撤离，没有读秒可以反悔。进屋先说一声。
                if (walkingOut != room) Narrate("EX06.near");
                walkingOut = room;
            }
            return walkingOut == room && Mathf.Max(x,z) >= 9.93f && Mathf.Min(x,z) < room.LaneHalf+.07f;
        }

        private MyriadCaption exitCaption;
        private bool wrongWords, exitChinese;

        // 官方条只有进度和数字。真假门始终共用同一行文字，半程只换词，秒数仍由同一只钟给出。
        private void ShowExitCaption(Departure here, int left)
        {
            if (left <= 0) { HideExitCaption(); return; }
            bool wrong = IsLoopTrap(here) && ShowWrongExit(timeInside, here.Hold);
            if (exitCaption == null)
            {
                exitCaption = new MyriadCaption("MyriadDeparture");
                // 东家放行时还有一句剧情字幕，读秒另占其下方一行。
                exitCaption.Rest(.61f);
            }
            if (exitCaption.Speaking && lastSecond == left && wrongWords == wrong && exitChinese == L10n.IsChinese) return;
            lastSecond = left;
            wrongWords = wrong;
            exitChinese = L10n.IsChinese;
            var template = MyriadLines.Text(wrong ? "M3.fake_cd_a" : "EXIT.time");
            exitCaption.Say(string.Format(template, left), float.PositiveInfinity, true);
        }

        private void HideExitCaption()
        {
            if (exitCaption != null && exitCaption.Speaking) exitCaption.Clear();
            wrongWords = false;
        }

        private void LeaveCountdown()
        {
            HideExitCaption();
            if (countdown != null) countdown.Bar.Hide();
            countdown = null;
            timeInside = 0;
            lastSecond = -1;
            loopWarned = false;
        }

        // 所有章与灯由同一笔撤离事务提交。写入失败后仍可换出口，不得留下失败一趟的灯。
        private void Depart(int route)
        {
            if (disposed || !Session || !Session.Ready || departed != 0) return;
            LeaveCountdown();
            selectedLift = null;
            ropeCaught = false;
            departed = route;
            ExitStamps = route == 4 ? 1 << 7 : route == 6 ? 1 << 8 : 0;
            if (!usedToken && MyriadItemRuntime.Count(BossRushItemIds.MyriadDrumToken) >= 3)
                ExitStamps |= 1 << 11;
            Debug.Log("[Myriad] EX0" + route + " exit=" + ExitLights + " book=" + ExitStamps);
            Session.Return();
            // 离开后会话不再就绪。仍就绪说明没写成，松开绳子回井边，可以再试或换个出口。
            if (disposed || !Session.Ready) return;
            departed = 0;
            ExitStamps = 0;
            if (ride == Ride.Pulled) { MoveRider(shaft + Vector3.back * 3.83f); EndRide(); }
        }

        private void TickLanterns(Vector3 at)
        {
            foreach (var site in lampChoices)
            {
                if (!site || !site.Glow) continue;
                bool near = Current == MyriadDeck.Eaves && (at - site.transform.position).sqrMagnitude < 5.3f;
                if (near && site.Outside) GateRevisited?.Invoke(site.Room.Id);
                if (near) site.Outside = false;
                else if ((at - site.transform.position).sqrMagnitude > 36f) site.Outside = true;
                site.Glow.intensity = 2.77f + .21f * Mathf.Sin(Time.time * 8.12f + site.Room.Id) +
                    .10f * Mathf.Sin(Time.time * 17.6f);
            }
        }

        internal void TickExtraction()
        {
            if (disposed || !Session || !Session.Ready || departed != 0) return;
            if (TellingEnding || WholeFarewell) { LeaveCountdown(); return; }
            if (ropeCaught) { Depart(4); return; }
            if (Traveling || InCloset) { LeaveCountdown(); return; }
            var at = CharacterMainControl.Main.transform.position;
            TickLanterns(at);
            bool ui = Duckov.UI.View.ActiveView != null || map != null && map.IsOpen ||
                DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active || TokenBusy;
            if (!ui && IntoSunlight(at)) { Depart(6); return; }
            Departure here = null;
            foreach (var area in departures)
            {
                bool open = RingVisible(area);
                if (area.Ring.gameObject.activeSelf != open) area.Ring.gameObject.SetActive(open);
                if (!open || area.Route == 5 && selectedLift != area) continue;
                if ((at - area.Point.position).sqrMagnitude <= ExitRadius * ExitRadius) here = area;
            }
            if (selectedLift != null && here != selectedLift) selectedLift = null;
            if (here != countdown)
            {
                LeaveCountdown();
                countdown = here;
                // 东家站进假圈，门自己先认了人。这句要赶在黑幕落下之前说完。
                if (here != null && LandlordExit && WouldLoop(here)) Narrate("M4C.exit_obey");
            }
            if (here == null) return;
            if (ui) { HideExitCaption(); here.Bar.Hide(); return; }
            timeInside += Mathf.Max(0, Time.deltaTime);
            if (IsLoopTrap(here) && !loopWarned && timeInside >= here.Hold * .5f)
            {
                loopWarned = true;
                sounds.Play("P14", here.Point);
                if (here.Route == 1)
                {
                    sounds.Play("P10", here.Point);
                    FlickerRoom(here.Room, .55f);
                }
            }
            here.Bar.Show(timeInside);
            ShowExitCaption(here, Mathf.CeilToInt(here.Hold - timeInside));
            if (timeInside >= here.Hold && Time.deltaTime > 0)
            {
                if (OpenExit(here) && !IsLoopTrap(here))
                    Depart(here.Route == -2 ? 2 : here.Route);
                else if (IsLoopTrap(here)) LoopTeleport(here);
            }
        }

        private void DisposeDepartures()
        {
            LeaveCountdown();
            exitCaption?.Dispose();
            exitCaption = null;
            GateLit = GateRevisited = null;
            foreach (var area in departures)
            {
                if (area.Request) area.Request.World = null;
                area.Bar.Dispose();
            }
            departures.Clear();
            foreach (var site in lampChoices) if (site) site.World = null;
            lampChoices.Clear();
        }
    }

    public sealed class MyriadExitChoice : BossRushBuildingInteractableBase
    {
        internal MyriadWorld World;
        internal MyriadHouse Room;
        internal string Key;
        internal int Mode;
        internal Light Glow;
        internal bool Outside;
        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World != null && World.CanChooseExit(this); }
        protected override void OnInteractCompleted() { World?.ChooseExit(this); }
    }
}
