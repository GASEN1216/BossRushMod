using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadKits
    {
        internal bool HasCourtTable { get { return meshes.ContainsKey("court_tea"); } }
    }

    internal sealed partial class MyriadHouse
    {
        // 桌边 0.90，凳外沿 1.58，加制图时采用的 .54 米通行净空。
        // 走点之间最长约五米，还要剔除两端都在外面、中途会穿桌的连线。
        private static bool ThroughTable(Vector2 a, Vector2 b)
        {
            const float x = 1.44f, z = 2.12f;
            if (Mathf.Min(a.x,b.x)>x || Mathf.Max(a.x,b.x)<-x ||
                Mathf.Min(a.y,b.y)>z || Mathf.Max(a.y,b.y)<-z) return false;
            return Mathf.Abs(a.x*b.y - a.y*b.x) <= x*Mathf.Abs(b.y-a.y) + z*Mathf.Abs(b.x-a.x);
        }

        internal void PlaceTable()
        {
            ConstrainWalk(p => ThroughTable(p,p), ThroughTable);
            Shape(hard, new Vector3(0,.407f,0), new Vector3(1.8f,.814f,1.8f));
            Shape(hard, new Vector3(0,.985f,0), new Vector3(.5f,.342f,.5f));
            for (int side = -1; side <= 1; side += 2)
                Shape(hard, new Vector3(0,.22f,side*1.36f), new Vector3(.82f,.44f,.44f));
        }
    }

    internal sealed partial class MyriadWorld
    {
        private MyriadHouse courtyard;
        private MyriadPassage teaStool, oppositeStool, sittingOn;
        private float nextTable, tablePlaced;
        private bool protectTable;
        private int pendingSeams;
        private bool exposed, seated;
        private Transform seatedModel;
        private Vector3 beforeSeat, seatedAt;
        private Quaternion upright;
        private float nextSeam;
        private readonly List<MyriadPassage> passages = new List<MyriadPassage>(16);
        private readonly MyriadHouse[] closets = new MyriadHouse[2];
        private int innerId;

        private MyriadHouse Hall(int id) { return ById[(int)MyriadDeck.Gallery, id]; }
        private MyriadPassage AddPassage(MyriadHouse room, Vector3 where, string key,
            int to = -1, int side = 0, string face = null)
        {
            string label = "BossRush_Myriad_ACT." + key;
            Sign(label, "ACT." + key);
            var site = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadPassage>(
                room.Root, "Door_" + key + "_" + to, where, marker =>
                {
                    marker.World = this;
                    marker.Key = label;
                    marker.Room = room;
                    marker.To = to;
                    marker.Side = side;
                    marker.Face = face;
                    var sensor = marker.GetComponent<SphereCollider>();
                    sensor.radius = 1.48f;
                    sensor.isTrigger = true;
                });
            if (!site) throw new InvalidOperationException("Myriad passage " + label);
            passages.Add(site);
            return site;
        }

        private void InstallPassages()
        {
            foreach (var h in Rooms) if (h.Front == "roof12") courtyard = h;
            if (courtyard == null) throw new InvalidOperationException("Myriad courtyard missing");
            if (!rewards.CourtyardOpen)
            {
                courtyard.SetKit("roof00");
                Connect(courtyard);
                mapNames[(int)MyriadDeck.Eaves][courtyard.Id] = "L.roof";
                Navigation.Refresh();
            }
            Sign(MyriadPassage.Stand, "ACT.stand");
            AddPassage(Hall(12), new Vector3(-4.06f, .81f, 3f), "book", 13, MyriadGrid.West);
            AddPassage(Hall(23), new Vector3(-3.41f, .81f, 4f), "book", 22, MyriadGrid.North);
            AddPassage(Hall(26), new Vector3(0, .82f, 2.52f), "shrine", 8, MyriadGrid.North, "hall35");
            AddPassage(Hall(29), new Vector3(0, .82f, 2.52f), "shrine", 14, MyriadGrid.North, "hall35");
            AddPassage(Hall(16), new Vector3(-2.67f, .61f, 4.22f), "mat", 19, MyriadGrid.West);
            AddPassage(Hall(24), new Vector3(-2.67f, .61f, 4.22f), "mat", 9, MyriadGrid.West, "hall16");

            // 每面衣柜有自己的绘景和实心墙。在背后可选原路返回或走另一扇柜门。
            for (int i = 0; i < 2; ++i)
            {
                string key = i == 0 ? "hall12" : "hall34";
                var hidden = new MyriadHouse(Root, Library, MyriadDeck.Gallery, 48 + i, key, key,
                    new Vector3(0, 232 + 46 * i, 0), paperLayer);
                closets[i] = hidden;
                var scale = new Vector3(1.42f, 1.12f, 1.42f);
                hidden.Visual.localScale = hidden.Body.transform.localScale = scale;
                hidden.Body.gameObject.SetActive(false);
                hidden.Root.gameObject.SetActive(false);
                AddPassage(Hall(i == 0 ? 16 : 22), new Vector3(4.03f, .85f, -2.53f),
                    "closet", i, -1);
                AddPassage(hidden, new Vector3(0, .74f, -12.8f), "back", i, -2);
                AddPassage(hidden, new Vector3(0, .74f, 12.8f), "back", 1 - i, -2);
            }
            if (states.Current(MyriadSite.Gear).Baseline == false) Loot.OnGearStopped();
        }

        private void CornersShifted()
        {
            pendingSeams |= Gallery.Seams & ~rewards.Seams;
            ClaimSeams();
        }

        private void ClaimSeams()
        {
            if (disposed) return;
            nextSeam = Time.time + 1f;
            for (int i = 0; i < 4; ++i)
            {
                int bit = 1 << i;
                if ((pendingSeams & bit) == 0 || MyriadRuntimeModule.Persistence?.JoinSeam(i) != true) continue;
                pendingSeams &= ~bit;
                rewards.AcceptSeam(i);
                var a = Hall(i == 0 ? 40 : i == 1 ? 42 : i == 2 ? 40 : 41);
                var axis = i < 2 ? Vector3.right : Vector3.forward;
                fx.Play(MyriadFx.Corner, a.Root, a.Position + axis * 9.2f, axis, 1.5f);
                // 归位时整排已按距离放过咬锁声。四条缝在这一帧可以同时合上，只添合缝光。
                Duckov.UI.NotificationText.Push(string.Format(MyriadLines.Text("ACT.seam"),
                    MyriadStoryData.Bits(rewards.Seams)));
            }
            if (!rewards.CourtyardOpen || rewards.CourtyardTaken || !Settled) return;
            if (courtyard.Key != "roof12")
            {
                // 人正踩在这格瓦上就先不换面，走开再开院子。屋里的客人按桌席的办法让开新墙。
                var who = CharacterMainControl.Main;
                if (Current == MyriadDeck.Eaves && who && Find(Current, who.transform.position) == courtyard) return;
                courtyard.SetKit("roof12");
                Connect(courtyard);
                Navigation.Refresh();
                tablePlaced = Time.fixedTime;
                protectTable = true;
                mapNames[(int)MyriadDeck.Eaves][courtyard.Id] = "L.court";
                MapReveal(MyriadDeck.Eaves, courtyard.Id);
                Narrate("ACT.court");
            }
            if (Loot.OnCourtyard()) rewards.TakeCourtyard();
            courtyard.CheckChests();
            Quests?.CornerJoined(rewards.Seams);
            MyriadRuntimeModule.Persistence?.Stage(lights: 1 << 20);
        }

        // 合完四条缝可先开院子。Q12 真正交付后，本趟或下次来才摆席。
        private void CheckCourtTable(Vector3 at)
        {
            if (protectTable && Time.fixedTime > tablePlaced)
            {
                Tenants.ProtectTurns(courtyard);
                protectTable = false;
            }
            if (teaStool || !rewards.CourtyardTaken || Time.time < nextTable || !Settled) return;
            nextTable = Time.time + .84f;
            if (!NpcQuestRuntimeModule.Finished(590411) || !Library.HasCourtTable ||
                (at-courtyard.Position).sqrMagnitude < 9f) return;
            MechanismMesh(courtyard.Visual, "court_tea");
            courtyard.PlaceTable();
            teaStool = AddPassage(courtyard, new Vector3(0,.57f,-1.36f), "chair");
            oppositeStool = AddPassage(courtyard, new Vector3(0,.57f,1.36f), "chair", 1);
            tablePlaced = Time.fixedTime;
            protectTable = true;
            Navigation.Refresh();
        }

        internal bool Seated { get { return seated; } }

        private Vector3 ClosetExit(int index)
        {
            return NearFree(Hall(index==0 ? 16 : 22),new Vector3(3.6f,0,-2.53f));
        }

        private bool ExitLinked(int index)
        {
            // 扫房屋的实体位置。只有逻辑格相连时，门外仍可能只有半座桥。
            return LandingLinked(ClosetExit(index));
        }

        // 目标中心周围左右各三格、前后各两格，另留 6 米落脚偏移。
        private static bool LandingNeighbor(double x,double z,Vector3 feet)
        {
            return Math.Abs(x-feet.x)<=3*24+6 && Math.Abs(z-feet.z)<=2*24+6;
        }

        private bool LandingLinked(Vector3 feet,bool well=false)
        {
            foreach(var room in Rooms)
            {
                if(room.Deck==MyriadDeck.Tower)continue;
                var actual=room.Position;
                var nearest=NearestCopy(actual,feet);
                if((actual-nearest).sqrMagnitude<1f)continue;
                if(well ? LandingNeighbor(nearest.x,nearest.z,feet) :
                    MyriadGrid.Gap(nearest.x,nearest.z,feet.x,feet.z)<51)return false;
            }
            return true;
        }

        internal bool CanPass(MyriadPassage site)
        {
            if (!site || !CanUseSite() || !Session || !Session.Ready || Traveling || TokenBusy || shifting ||
                !Navigation.Ready || Current != site.Room.Deck || !site.isActiveAndEnabled) return false;
            if (site == teaStool || site == oppositeStool) return rewards.CourtyardTaken && (!seated || site == sittingOn);
            if (site.Side == -2) return InCloset && closets[innerId] == site.Room && ExitLinked(site.To);
            if (InCloset || site.Face != null && site.Face != site.Room.Key) return false;
            if (site.Side == -1) return true;
            if (Gallery.CellOf(site.To) != MyriadGrid.Neighbor(Gallery.CellOf(site.Room.Id), site.Side)) return false;
            var next = Hall(site.To);
            var direction = site.Side == MyriadGrid.North ? Vector3.forward : Vector3.left;
            if ((next.Position - site.Room.Position - direction * MyriadGrid.Pitch).sqrMagnitude > .01f) return false;
            // 北向佛龛和书架一跨就越过 9 米换边窗口。玩家已在屋心以北，原队列会继续补齐三层。
            // 等落点近邻的实体就位再开放，避免只凭 A* 两次发布之间的空档把人送进缺板区。
            return site.Side != MyriadGrid.North || LandingLinked(SecretExit(site));
        }

        private Vector3 SecretExit(MyriadPassage site)
        {
            return NearFree(Hall(site.To), site.Side == MyriadGrid.West ?
                new Vector3(7.6f, 0, 3) : new Vector3(2.2f, 0, -7.6f));
        }

        private static Vector3 NearFree(MyriadHouse home, Vector3 desired)
        {
            float best = float.PositiveInfinity;
            Vector3 landing = Vector3.zero;
            foreach (var p in home.Walk)
            {
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > 8.5f) continue;
                var point = new Vector3(p.x, .061f, p.y);
                float d = (point - desired).sqrMagnitude;
                if (d < best) { best = d; landing = point; }
            }
            return home.Position + landing;
        }

        private void StandUp()
        {
            if (!seated) return;
            seated = false;
            if (seatedModel)
            {
                seatedModel.localPosition = beforeSeat;
                seatedModel.localRotation = upright;
            }
            if (sittingOn) sittingOn.RefreshKey();
            sittingOn = null;
        }

        private void FaceTable()
        {
            if (!seatedModel || !sittingOn) return;
            seatedModel.SetPositionAndRotation(sittingOn.transform.position - Vector3.up*.31f,
                Quaternion.Euler(9f, sittingOn == teaStool ? 0f : 180f, 0f));
        }

        internal void TakePassage(MyriadPassage site)
        {
            if (!CanPass(site)) return;
            var who = CharacterMainControl.Main;
            if (!who || (who.transform.position - site.transform.position).sqrMagnitude > 5.76f) return;
            if (site == teaStool || site == oppositeStool)
            {
                if (seated) { StandUp(); return; }
                if (!who.modelRoot) return;
                seated = true;
                seatedAt = who.transform.position;
                seatedModel = who.modelRoot;
                upright = seatedModel.localRotation;
                beforeSeat = seatedModel.localPosition;
                sittingOn = site;
                FaceTable();
                sittingOn.RefreshKey();
                sounds.Play("H11", sittingOn.transform);
                return;
            }
            sounds.Play("R18", site.transform);
            if (site.Side == -1)
            {
                var hidden = closets[site.To];
                hidden.Root.gameObject.SetActive(true);
                hidden.Body.gameObject.SetActive(true);
                innerId = site.To;
                InCloset = true;
                lastWalk = null;
                who.SetPosition(hidden.Position + new Vector3(0, .06f, -11.25f));
                return;
            }
            Vector3 landing;
            if (site.Side == -2)
            {
                var hidden = closets[innerId];
                landing = ClosetExit(site.To);
                InCloset = false;
                hidden.Root.gameObject.SetActive(false);
                hidden.Body.gameObject.SetActive(false);
            }
            else landing = SecretExit(site);
            lastWalk = null;
            who.SetPosition(landing);
        }

        private void TickPassages()
        {
            if (disposed) return;
            var who = CharacterMainControl.Main;
            if (!who) { StandUp(); return; }
            var at = who.transform.position;
            if (seated && (!seatedModel || !who.Health || who.Health.IsDead || Traveling ||
                Current != MyriadDeck.Eaves || (at - seatedAt).sqrMagnitude > .09f))
                StandUp();
            if (shifting) return;
            CheckCourtTable(at);
            if (Time.time >= nextSeam && (pendingSeams != 0 || rewards.CourtyardOpen && !rewards.CourtyardTaken)) ClaimSeams();
            if (exposed || InCloset || Current != MyriadDeck.Gallery || Enemies == null) return;
            var p = at - Hall(MyriadGrid.FalseVault).Position;
            if (Mathf.Abs(p.y) >= 2 || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) >= 9.39f) return;
            exposed = true;
            MapExposedVault();
            Enemies.OpenVault();
        }

        private void DisposePassages()
        {
            StandUp();
            foreach (var passage in passages) if (passage) passage.World = null;
            passages.Clear();
        }
    }

    public sealed class MyriadPassage : BossRushBuildingInteractableBase
    {
        internal const string Stand = "BossRush_Myriad_ACT.stand";
        internal MyriadWorld World;
        internal MyriadHouse Room;
        internal string Key, Face;
        internal int To, Side;
        protected override string InteractNameKey { get { return Side == 0 && World != null && World.Seated ? Stand : Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World != null && World.CanPass(this); }
        protected override void OnInteractCompleted() { World?.TakePassage(this); }
        internal void RefreshKey() { ApplyInteractName("passage"); }
    }
}
