using System;
using System.Collections.Generic;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private readonly HashSet<Transform> litLamps = new HashSet<Transform>();
        private bool itemsInstalled, striking;
        private bool leftApproach;
        private float readingUntil;
        private int introA, introB, introC;
        private bool OnApproach(int room) { return room==introA || room==introB || room==introC; }

        // 首访南檐的抬镜和三间教学屋都留出观察时间。主动离开或读完地图后按正常距离发岗。
        internal bool ReadingRoute(Vector3 feet)
        {
            if(!First || leftApproach)return false;
            if(Current==MyriadDeck.Eaves)return !tutorialBeat && CellAt(Current,feet)==0;
            if(Current!=MyriadDeck.Gallery)return false;
            var room=Find(Current,feet);
            return room!=null && OnApproach(room.Id);
        }

        private void CheckApproach(Vector3 at)
        {
            if(!First || leftApproach || Traveling)return;
            if(ReadingRoute(at) && (!drumLesson || map.IsOpen || Time.time<readingUntil))return;
            leftApproach=true;
            lessonWatch=null;
            if(!tutorialBeat)
            {
                tutorialBeat=true;
                ResetBeat(false,0);
            }
        }

        private bool ClearApproach(MyriadGrid before,MyriadGrid afterMove)
        {
            if(!First || drumLesson || leftApproach)return true;
            return afterMove.CellOf(0)==before.CellOf(0) && afterMove.CellOf(1)==before.CellOf(1) &&
                afterMove.CellOf(introA)==before.CellOf(introA) && afterMove.CellOf(introB)==before.CellOf(introB) &&
                afterMove.CellOf(introC)==before.CellOf(introC);
        }
        private Func<bool> pendingBeat;
        private CharacterMainControl drummer;
        private Transform tokenSource;
        private MyriadDeck tokenDeck;
        private MyriadHouse tokenHome;
        private MyriadGrid tokenBoard;
        private float windUp;

        internal bool TokenBusy { get { return pendingBeat != null; } }

        internal void InstallItems()
        {
            if (disposed || itemsInstalled) return;
            itemsInstalled = true;
            lowWasSunlit = Gallery.SunRoom == MyriadGrid.LowDoor;

            if (First)
            {
                introA=Gallery.RoomAt(0,0);
                introB=Gallery.RoomAt(0,1);
                introC=Gallery.RoomAt(0,2);
                Loot.SetLessonRoom(introA);
                lessonWatch = AtCell(MyriadDeck.Gallery, MyriadGrid.Cell(0, 1));
                lessonFloor = AtCell(MyriadDeck.Gallery, MyriadGrid.Cell(0, 2));
            }
            if (Story.Blank) awardPlaque = true;
            if (Story.Rested || Story.Ending == 4 || awardPlaque) InstallLintel();
        }

        private bool CanUseSite()
        {
            return itemsInstalled && !disposed && !SceneLoader.IsSceneLoading;
        }

        // 在檐上确认的是下方的廊间。手动鼓只复核所见布局，不套用自然鼓的通路保底。
        private MyriadGrid TokenGrid { get { return Current == MyriadDeck.Well ? Well : Gallery; } }

        internal bool BeginToken(Func<bool> commit)
        {
            if (commit == null || Traveling || !CanUseSite() || TokenBusy || striking || Current == MyriadDeck.Tower ||
                MyriadItemRuntime.Count(BossRushItemIds.MyriadDrumToken) == 0) return false;
            var who = CharacterMainControl.Main;
            if (!who) return false;
            var point = who.transform;
            var home = Find(Current, point.position);
            if (home == null || Mathf.Abs(point.position.y - Height(Current)) >= 6f) return false;
            tokenHome = home;
            tokenDeck = Current;
            tokenBoard = TokenGrid.Copy();
            drummer = who;
            tokenSource = point;
            pendingBeat = commit;
            windUp = 2f;
            sounds?.Play("D12", point);
            return true;
        }

        internal void CancelToken()
        {
            if (!TokenBusy) return;
            var source = tokenSource;
            pendingBeat = null;
            tokenBoard = null;
            tokenHome = null;
            drummer = null;
            tokenSource = null;
            windUp = 0;
            sounds?.Stop("D12", source);
        }

        private bool SameLayout()
        {
            var board = TokenGrid;
            for (int i = 0; i < MyriadGrid.Count; ++i)
                if (board.RoomAt(i) != tokenBoard.RoomAt(i) || board.Doors(i) != tokenBoard.Doors(i)) return false;
            return true;
        }

        internal void TickItems(float dt)
        {
            if (lessonWatch != null || lessonFloor != null || awardPlaque) TickDelivery();
            if (!TokenBusy) return;
            if (!CanUseSite() || Current != tokenDeck || !drummer || drummer != CharacterMainControl.Main ||
                !drummer.Health || drummer.Health.IsDead || !tokenSource)
            {
                CancelToken();
                return;
            }
            if (dt <= 0f || (windUp -= dt) > 0f) return;
            Vector3 at = tokenSource.position;
            var commit = pendingBeat;
            bool current = Mathf.Abs(at.y - Height(Current)) < 6f &&
                Find(Current, at) == tokenHome && SameLayout();
            CancelToken();
            if (!current) return;

            // 提交方可在此重查自然鼓和桥的状态。先解除预览锁，但同步回调不能再次起手。
            striking = true;
            try
            {
                if (!MyriadItemRuntime.TrySpend(BossRushItemIds.MyriadDrumToken, commit)) return;
                usedToken = true;
                MyriadHonors.Award("my_beat");
                sounds?.Play("D13", at);
                try
                {
                    AIMainBrain.MakeSound(new AISound { pos = at, radius = 40f, fromTeam = Teams.player,
                        soundType = SoundTypes.unknowNoise, fromCharacter = null, fromObject = null });
                }
                catch (Exception e) { ModBehaviour.DevLog("[Myriad] 鼓声未送达守卫 " + e.Message); }
            }
            finally { striking = false; }
        }

        internal bool OpenDrawer(Func<bool> unlock)
        {
            return CanUseSite() && MyriadItemRuntime.TrySpend(BossRushItemIds.MyriadDrawerKey, unlock);
        }

        internal bool LightLamp(Transform lamp, Func<bool> ignite)
        {
            if (!CanUseSite() || !lamp || Current != MyriadDeck.Eaves || litLamps.Contains(lamp) ||
                !MyriadItemRuntime.TrySpend(BossRushItemIds.MyriadLampOil, ignite)) return false;
            litLamps.Add(lamp);
            sounds?.Play("H01", lamp);
            sounds?.Play("H02", lamp);
            return true;
        }

        internal bool HangPlaque(Func<bool> finish)
        {
            return CanUseSite() && MyriadItemRuntime.TrySpend(BossRushItemIds.MyriadKuangPlaque, finish);
        }

        internal void DisposeItems()
        {
            itemsInstalled = false;
            pharmacyParcel = null;
            InteractablePickup.OnPickupSuccess -= OnLessonPickup;
            floorToken = null;
            awardPlaque = false;
            lessonWatch = lessonFloor = null;
            PlaqueHung = null;
            if (lintel) lintel.World = null;
            lintel = null;
            CancelToken();
            foreach (var lamp in litLamps) sounds?.Stop("H02", lamp);
            litLamps.Clear();
        }

        // ST-04 只有翻柜时才有散货。沿用普通地面拾取及随屋搬运，取走后不再生成。
        private InteractablePickup pharmacyParcel;
        private void InstallPharmacyParcel()
        {
            if (states.Current(MyriadSite.Pharmacy).Baseline) return;
            var room=Hall(6);
            if (room.Key!="hall06_b") throw new InvalidOperationException("Myriad pharmacy state");
            var parcel=ItemAssetsCollection.InstantiateSync(Loot.ParcelContents());
            if (!parcel) throw new InvalidOperationException("Myriad parcel item");
            try
            {
                Vector3 at=room.Position+new Vector3(-4.38f,.018f,-1.57f);
                var agent=parcel.Drop(at,false,Vector3.zero,0);
                var pickup=agent?agent.GetComponent<InteractablePickup>():null;
                if (!pickup || agent.Item!=parcel) throw new InvalidOperationException("Myriad parcel pickup");
                // 仅在地面包好，背包图、捡起后再扔下的原物与同型物品一概不改。
                foreach (var graphic in pickup.GetComponentsInChildren<ItemGraphicInfo>(true))
                    if (graphic.transform!=pickup.transform) graphic.gameObject.SetActive(false);
                var visual=MyriadHouse.Child(pickup.transform,"MyriadPharmacyParcel");
                visual.localRotation=Quaternion.Euler(0,26,0);
                visual.gameObject.AddComponent<MeshFilter>().sharedMesh=Library.MeshFor("pharmacy_parcel");
                visual.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Library.Material;
                pickup.interactMarkerOffset=Vector3.up*.31f;
                Tenants.Register(pickup.transform);
                pharmacyParcel=pickup;
            }
            finally
            {
                if (!pharmacyParcel && parcel && !parcel.IsBeingDestroyed && !parcel.InInventory)
                {
                    parcel.AgentUtilities?.ReleaseActiveAgent();
                    parcel.DestroyTree();
                }
            }
        }

        private MyriadHouse lessonWatch, lessonFloor;
        private InteractablePickup floorToken;
        private bool awardPlaque, keeperDown;
        private MyriadPlaqueInteractable lintel;
        private float supplyRetry;
        internal event Action<MyriadHouse> PlaqueHung;

        // 同一件实物只尝试一个归宿。首访令始终在地上，剧情门牌优先放入背包；满包时保留在入场处。
        private bool Deliver(int id, CharacterMainControl who, Transform floor, Vector3 position)
        {
            var bag = who.CharacterItem.Inventory;
            if (!floor && MyriadItemRuntime.Count(id) > 0) return true;
            Item item = ItemAssetsCollection.InstantiateSync(id);
            if (!item) return false;
            bool delivered = false;
            try
            {
                if (!floor)
                {
                    int slot = bag.GetFirstEmptyPosition();
                    if (slot >= 0)
                    {
                        try { bag.AddAt(item, slot); }
                        catch (Exception e) { Debug.LogWarning("[Myriad] 门牌入包 " + e.Message); }
                        if (item && item.InInventory == bag) return delivered = true;
                    }
                }
                if (!item || item.IsBeingDestroyed || item.InInventory) return false;
                CollectibleShowcaseModels.EnsureGraphic(item);
                if (!item.ItemGraphic) return false;
                item.useSpriteForPickup = false;
                item.Drop(position + Vector3.up * .34f, true, Vector3.forward, 0f);
                var agent = item.AgentUtilities == null ? null : item.AgentUtilities.ActiveAgent;
                var pickup = agent && agent.Item == item ? agent.GetComponent<InteractablePickup>() : null;
                if (!pickup || !pickup.isActiveAndEnabled) return false;
                Tenants.Register(pickup.transform);
                if (floor)
                {
                    floorToken = pickup;
                    InteractablePickup.OnPickupSuccess += OnLessonPickup;
                }
                return delivered = true;
            }
            finally
            {
                if (!delivered && item && !item.IsBeingDestroyed && !item.InInventory)
                {
                    item.AgentUtilities?.ReleaseActiveAgent();
                    item.DestroyTree();
                }
            }
        }

        private void TickDelivery()
        {
            if (!CanUseSite()) return;
            var who = CharacterMainControl.Main;
            if (!who || !who.Health || who.Health.IsDead || !who.CharacterItem || !who.CharacterItem.Inventory) return;
            Vector3 at = who.transform.position;
            if (lessonWatch != null && Current == MyriadDeck.Gallery && !shifting)
            {
                var offset = at - lessonWatch.Position;
                if (Mathf.Abs(offset.y) < 4f && Mathf.Abs(offset.x) < 9f && Mathf.Abs(offset.z) < 4f)
                {
                    lessonWatch = null;
                    FirstDrum();
                }
            }
            if (Time.time < supplyRetry || lessonFloor == null && !awardPlaque) return;
            supplyRetry = Time.time + 2f;
            if (awardPlaque && (!Story.Blank || MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0 ||
                Deliver(BossRushItemIds.MyriadKuangPlaque, who, null, at))) awardPlaque = false;
            if (lessonFloor != null && Deliver(BossRushItemIds.MyriadDrumToken, who, lessonFloor.Root,
                lessonFloor.Position + Vector3.back * 7.64f)) lessonFloor = null;
        }

        private void OnLessonPickup(InteractablePickup pickup, CharacterMainControl who)
        {
            if (!ReferenceEquals(pickup, floorToken) || who != CharacterMainControl.Main) return;
            InteractablePickup.OnPickupSuccess -= OnLessonPickup;
            floorToken = null;
            readingUntil=Time.time+6f;
            if (CanUseSite()) MapDrumLesson();
        }

        private MyriadHouse LowHome { get { return ById[(int)MyriadDeck.Gallery, MyriadGrid.LowDoor]; } }

        private void InstallLintel()
        {
            if (Story.Rested || Story.Ending == 4) { ShowPlaque(); return; }
            Sign(MyriadPlaqueInteractable.Key, "S.hang");
            lintel = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadPlaqueInteractable>(
                LowHome.Root, "HangDoorplate", new Vector3(0f, .83f, -8.62f), x =>
                {
                    x.World = this;
                    var sensor = x.GetComponent<SphereCollider>();
                    if (sensor) { sensor.radius = 1.65f; sensor.isTrigger = true; }
                });
            if (!lintel) throw new InvalidOperationException("Myriad lintel");
        }

        internal void DrumkeeperDown() { keeperDown = true; }

        internal void ItemsShifted(bool manual)
        {
            if (!manual && natural && moving == MyriadDeck.Gallery)
                MyriadRuntimeModule.Persistence?.Stage(lights: 1 << (14 + (int)Pattern));
            if (moving != MyriadDeck.Gallery) return;
            walkedFromOutside = false;
            ReadRow(manual);
            bool now = Gallery.SunRoom == MyriadGrid.LowDoor;
            if (!now) movedToSun = false;
            else if (!lowWasSunlit) movedToSun = keeperDown && manual;
            lowWasSunlit = now;
        }

        // 只在条件满足后把当前目标交给 M 图。移动中的房号随格位移动，文字不挂到世界里。
        private void FindErrand()
        {
            mapData.HintRow = mapData.HintMet = false;
            mapData.HintRooms = 0;
            mapData.HintKey = null;
            mapData.HintDeck = MyriadDeck.Gallery;
            if (!Story.BranchOpen || WholeUnmasked || BranchCinematic) return;
            if (Story.Carved)
            {
                mapData.HintRow = true;
                mapData.HintRooms = (1UL << MyriadGrid.LowDoor) | (1UL << 11) | 1UL;
                mapData.HintMet = arranged;
                // 三间碰巧先对齐了也不算数，得说清楚，不然看着齐了却走不进去。
                mapData.HintKey = mapData.HintMet ? "MAP.deed_enter" :
                    MyriadMapPlan.DeedRow(Gallery) ? "MAP.deed_again" : "MAP.deed_row";
            }
            else if (Story.Mercy || Story.Burnt)
            {
                mapData.HintDeck = MyriadDeck.Well;
                mapData.HintRooms = seamRooms;
                mapData.HintKey = "MAP.seam";
            }
            else if (MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0)
            {
                if (keeperDown) mapData.HintRooms = 1UL << MyriadGrid.LowDoor;
                mapData.HintMet = keeperDown && PlateInSun;
                mapData.HintKey = !keeperDown ? Current == MyriadDeck.Tower ? "S.win" : "S.start" :
                    PlateInSun ? "S.hang" : lowWasSunlit ? "S.again" : "S.move";
            }
        }

        // 内容规划 §7 的鼓令必须来自玩家，曲柄和自然鼓只改变实际受光。
        private bool lowWasSunlit, movedToSun;
        private bool PlateInSun { get { return movedToSun && Gallery.SunRoom == MyriadGrid.LowDoor; } }

        internal bool CanHang() { return AtLintel() && keeperDown && PlateInSun; }

        // 带着空白牌站到门框下就能试着挂。还差哪一步，由门框自己给出动静。
        internal bool AtLintel()
        {
            if (!CanUseSite() || !Story.Blank || BranchCinematic || WholeUnmasked ||
                Current != MyriadDeck.Gallery || shifting || TokenBusy) return false;
            var who = CharacterMainControl.Main;
            return who && lintel && (who.transform.position - lintel.transform.position).sqrMagnitude < 6.25f &&
                MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0;
        }

        internal void PutUpPlaque()
        {
            if (!AtLintel()) return;
            if (!CanHang())
            {
                sounds.Play(keeperDown ? "P10" : "D16", LowHome.Root);
                Narrate(!keeperDown ? "S.spot" : lowWasSunlit ? "S.again" : "S.light");
                return;
            }
            if (!HangPlaque(() => MyriadRuntimeModule.Persistence?.HangPlaque() == true)) return;
            AdoptEnding(1);
            lintel.gameObject.SetActive(false);
            ShowPlaque();
            if (sunBeam != 0) { fx.Cancel(sunBeam); sunBeam = 0; }
            dawnBeam = fx.Play(MyriadFx.Sunrise, LowHome.Root, LowHome.Position + Vector3.up * .055f, Vector3.forward, float.PositiveInfinity);
            MyriadRuntimeModule.Persistence?.Stage(lights: 1 << 21);
            PlaqueHung?.Invoke(LowHome);
        }

        private static readonly Vector3 Doorpost = new Vector3(-2.383f, .72f, -10.02f);

        private void ShowPlaque()
        {
            var glow = MyriadHouse.Child(LowHome.Root, "WarmWindow");
            glow.localPosition = new Vector3(-4.09f, 2.24f, -2.06f);
            var light = doorLight = glow.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .58f, .28f);
            light.intensity = 1.58f;
            light.range = 5.5f;
            light.shadows = LightShadows.None;
            var source = ItemAssetsCollection.GetPrefab(BossRushItemIds.MyriadKuangPlaque);
            if (source) CollectibleShowcaseModels.EnsureGraphic(source);
            var shape = source && source.ItemGraphic ? source.ItemGraphic.transform.Find("Model") : null;
            if (!shape) { Debug.LogError("[Myriad] 缺门牌陈列模型"); return; }
            var face = UnityEngine.Object.Instantiate(shape, LowHome.Root, false);
            face.name = "KuangDoorplate";
            // 南门西柱前面 z=-10.02。取木柱中线，把双股绳挂在铜钩上。
            // 牌、背托和钩均低于近景剔顶线，门楣让位时不会留下悬空的牌。
            var foot = Doorpost;
            face.localPosition = foot + Vector3.back * .074f;
            face.localRotation = Quaternion.Euler(0,180,0);
            face.localScale = Vector3.one * 1.64f;
            Utensil(LowHome.Root, "PlaqueBracket", foot, g =>
            {
                g.Rail(0,.144f,-.016f,.694f,.363f,.044f,MyriadJoinery.Walnut);
                g.Rail(0,-.017f,-.038f,.684f,.018f,.009f,MyriadJoinery.Brass,1);
                g.Rail(0,.404f,-.058f,.038f,.037f,.138f,MyriadJoinery.Brass,1);
                g.Rail(0,.428f,-.116f,.063f,.068f,.032f,MyriadJoinery.Brass,1);
            });
        }
    }

    public sealed class MyriadPlaqueInteractable : BossRushBuildingInteractableBase
    {
        internal const string Key = "BossRush_Myriad_S.hang";
        internal MyriadWorld World;
        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World != null && World.AtLintel(); }
        protected override void OnInteractCompleted() { World?.PutUpPlaque(); }
    }
}
