using System;
using System.Collections.Generic;
using Duckov;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    // 官方负责物品树、遗物数量及摸取。万间只保存、复原相对于原房间的位置。
    internal sealed partial class MyriadSession
    {
        internal static MyriadSession RecoveryScope;
        private readonly List<KeyValuePair<InteractableLootbox,DeadBodyManager.DeathInfo>> tombs=new List<KeyValuePair<InteractableLootbox,DeadBodyManager.DeathInfo>>();
        private readonly List<KeyValuePair<InteractableLootbox,Action>> mourners=new List<KeyValuePair<InteractableLootbox,Action>>();
        private DeadBodyManager.DeathInfo newest;
        private bool hasPlaced, primaryPlaced;

        // 官方按阵亡先后逐份请求，造箱却是异步的。两次阵亡可以同坐标，按记录本身区分。
        internal void ExpectTomb(DeadBodyManager.DeathInfo info)
        {
            if(!closed && started && info!=null)newest=info;
        }

        // 原版在等待物品树完成后，把本条记录追加到 spawnedBodies，随即同步调用 CreateFromItem。
        // 必须在造箱回调里取，等下一帧另一只箱也可能已经造好了。
        internal static DeadBodyManager.DeathInfo CreatingTomb(Vector3 made)
        {
            var scope=RecoveryScope;
            if(!scope || scope.closed || !scope.started || !DeadBodyManager.Instance)return null;
            try
            {
                var spawned=AccessTools.Field(typeof(DeadBodyManager),"spawnedBodies")?.GetValue(DeadBodyManager.Instance)
                    as List<DeadBodyManager.DeathInfo>;
                if(spawned==null || spawned.Count==0)return null;
                var info=spawned[spawned.Count-1];
                if(info!=null && info.subSceneID==MyriadRaidScene.SceneId && info.worldPosition.Equals(made))return info;
            }
            catch(Exception ex) { ModBehaviour.DevLog("[Myriad] tomb identity "+ex.Message); }
            return null;
        }

        internal void FoundTomb(InteractableLootbox body,Vector3 made)
        {
            if(closed || !started || !body || tombs.Exists(t=>t.Key==body))return;
            var info=CreatingTomb(made);
            // 旧版宿主无法给出记录时只匹配原坐标，且整趟最多认一份主件。
            if(info==null && newest!=null && newest.worldPosition.Equals(made))info=newest;
            tombs.Add(new KeyValuePair<InteractableLootbox,DeadBodyManager.DeathInfo>(body,info));
        }

        private void PlaceTombs()
        {
            if(tombs.Count==0 || !houses.Navigation.Ready)return;
            // 主件先归原屋，其余的再找空位。认不出主件时沿用先后顺序。
            for(int pass=0;pass<2;pass++)
                for(int i=tombs.Count-1;i>=0;i--)
                {
                    var body=tombs[i].Key;
                    bool latest=!primaryPlaced && (newest==null || ReferenceEquals(tombs[i].Value,newest));
                    if(!body || houses.HasTomb(body) || (pass==0)!=latest)continue;
                    houses.PlaceTomb(body,latest);
                    if(latest)primaryPlaced=true;
                    hasPlaced=true;
                }
            tombs.Clear();
            // 遗物都落定了，亡魂才按新位置出来。
            var spawn=mourners.ToArray();
            mourners.Clear();
            foreach(var pair in spawn)if(pair.Key)pair.Value();
        }

        // 亡魂守着遗物。楼没搭好之前遗物还在旧坐标上，抢着生成会落到别的楼层去。
        internal static void WhenTombSettles(InteractableLootbox tomb,Action spawn)
        {
            var scope=RecoveryScope;
            if(!scope || scope.closed || !scope.started || scope.ready && !scope.tombs.Exists(t=>t.Key==tomb) && scope.houses.HasTomb(tomb))
            {
                spawn();
                return;
            }
            scope.mourners.Add(new KeyValuePair<InteractableLootbox,Action>(tomb,spawn));
        }

        internal void KeepWraith(CharacterMainControl wraith)
        {
            if(!closed)houses?.KeepWraith(wraith);
        }

        internal void RecordAnchor(DeadBodyManager.DeathInfo info)
        {
            if(!ready || closed || !MyriadRaidScene.IsActiveScene || houses==null || info==null)return;
            var anchor=houses.Address(info.worldPosition);
            bool written=MyriadRuntimeModule.Persistence.RecordDeath(anchor);
            Debug.Log("[Myriad] TOMB_DEATH sub="+info.subSceneID+" saved="+written+" room="+
                (anchor.HasValue ? anchor.Value.Deck+"/"+anchor.Value.Room : "fallback"));
        }

        internal void Recovered(DeadBodyManager.DeathInfo info)
        {
            if(!ready || closed || !hasPlaced || info==null || !info.touched ||
                info.subSceneID!=MyriadRaidScene.SceneId || !MyriadRaidScene.IsActiveScene)return;
            if(houses.MapRecovered(houses.TouchedTomb()) && MyriadRuntimeModule.Persistence.Recovered())
                Debug.Log("[Myriad] TOMB_RECOVERED "+info.subSceneID);
        }
    }

    internal sealed partial class MyriadTenants
    {
        // 人在半空断气，官方当场在那个高度造箱。箱子接着走完同一段下落，落进原定的那间屋。
        internal void CatchCorpse(Item body,Transform box)
        {
            if (disposed || !body || !box || tracked.ContainsKey(box)) return;
            foreach (var g in guests)
            {
                if (g.Drop==null || !g.Actor || g.Actor.CharacterItem!=body) continue;
                var fall=g.Drop;
                var corpse=new Guest { Target=box, Body=box.GetComponent<Rigidbody>(), FindBody=true };
                corpse.Drop=new Fall { Landing=fall.Landing,From=fall.From,Started=fall.Started,Loop=fall.Loop,
                    Local=fall.Local+Vector3.up*.09f };
                guests.Add(corpse);
                tracked.Add(box,corpse);
                return;
            }
        }
    }

    internal sealed partial class MyriadWorld
    {
        // 存档只给出上一次的定位。其它地图的死亡可能已经淘汰它，只有本趟生成的实物才能上图。
        private readonly List<InteractableLootbox> placedTombs=new List<InteractableLootbox>(1);
        private InteractableLootbox primaryTomb;
        internal bool HasTomb(InteractableLootbox body) { return placedTombs.Contains(body); }

        // 亡魂由亡魂系统造出来，简单难度会同时留两份遗物，也就有两只。这里只管三件事：跟着脚下的屋子走，换层时收放，上 M 图。
        private readonly List<CharacterMainControl> wraiths=new List<CharacterMainControl>(2);
        internal void KeepWraith(CharacterMainControl actor)
        {
            if(disposed || !actor || wraiths.Contains(actor))return;
            wraiths.Add(actor);
            actor.transform.SetParent(Root,true);
            Tenants.Register(actor);
            TendWraith(actor);
        }

        private void TendWraiths() { foreach(var actor in wraiths)TendWraith(actor); }

        // 它守着自己那一层。人不在那层就先收起来，血量和位置都留着，免得隔着楼板追人。
        private void TendWraith(CharacterMainControl wraith)
        {
            if(!wraith || !wraith.Health || wraith.Health.IsDead)return;
            var home=Tenants.TombHome(wraith.transform);
            if(home==null)return;
            bool here=home.Deck==Current;
            if(wraith.gameObject.activeSelf==here)return;
            wraith.gameObject.SetActive(here);
            if(!here)return;
            Tenants.Register(wraith);
            Navigation.Bind(home.Deck,wraith);
        }

        private ulong WraithRooms
        {
            get
            {
                ulong rooms=0;
                foreach(var actor in wraiths)
                {
                    int room=actor && actor.Health && !actor.Health.IsDead ? MarkedRoom(actor.transform) : -1;
                    if(room>=0)rooms|=1UL<<room;
                }
                return rooms;
            }
        }

        private ulong LostRoomsOn(MyriadDeck deck)
        {
            ulong rooms=0;
            foreach(var body in placedTombs)
            {
                if(!body || !body.isActiveAndEnabled || body.Looted)continue;
                var home=Tenants.TombHome(body.transform);
                if(home!=null && home.Deck==deck)rooms|=1UL<<home.Id;
            }
            return rooms;
        }

        // 官方回调只给死亡记录。用当下正在翻的那只箱子识别主件，避免摸次件时抹去主件位置。
        internal InteractableLootbox TouchedTomb()
        {
            var view=Duckov.UI.LootView.Instance;
            var opened=view ? view.TargetInventory : null;
            InteractableLootbox inspected=null;
            bool ambiguous=false;
            foreach(var body in placedTombs)
            {
                if(!body)continue;
                if(opened ? body.Inventory==opened : body.Interacting)return body;
                if(!opened && body.Looted)
                {
                    if(inspected)ambiguous=true;
                    inspected=body;
                }
            }
            return ambiguous ? null : inspected;
        }

        internal bool MapRecovered(InteractableLootbox body)
        {
            if(!body || !placedTombs.Remove(body) || body!=primaryTomb)return false;
            primaryTomb=null;
            return true;
        }

        // 踏板在 (-5, .74)，红结在 (-5, -.65) 附近。两处共留四米，给开箱和掀帘各留站位。
        private static bool BlocksLoom(MyriadHouse room, float x, float z)
        {
            if (room.Deck != MyriadDeck.Gallery || room.Id != MyriadLoom.Weaver) return false;
            float dx = x + 5f;
            return dx * dx + z * z <= 16f;
        }

        private static MyriadCorpse WeaverTomb(MyriadHouse weaver)
        {
            var offset = LoomFoot(weaver, new Vector2(-2.4f, -4.8f)) - weaver.Position;
            return new MyriadCorpse((int)MyriadDeck.Gallery, MyriadLoom.Weaver, offset.x, 0, offset.z);
        }

        internal MyriadCorpse? Address(Vector3 feet)
        {
            // 布廊仅当趟存在。若在里面阵亡，遗失物仍锚在永久可达的织房一端。
            if (inLoom && loomHall && Mathf.Abs(feet.y - loomHall.position.y) < 12f)
                return WeaverTomb(Hall(MyriadLoom.Weaver));
            var home=Find(Current,feet);
            if(home==null)return null;
            var delta=feet-home.Position;
            var c=new MyriadCorpse((int)Current,home.Id,delta.x,delta.y,delta.z);
            if(!c.Valid)return null;
            return BlocksLoom(home,c.X,c.Z) ? WeaverTomb(home) : c;
        }

        private bool TombSpace(InteractableLootbox body,Vector3 point)
        {
            foreach(var other in placedTombs)
                if(other && other!=body && (other.transform.position-point).sqrMagnitude<2.25f)return false;
            return true;
        }

        private bool InteriorTombNode(MyriadHouse room,InteractableLootbox body,Vector3 anchor,out Vector3 target)
        {
            // 包含收桥后失效的端点。图上没找到同屋落点或青灯屋已有遗物时，只取有空位的内侧节点。
            target=room.Position;
            float best=float.MaxValue;
            for(int i=0;i<room.Walk.Length;i++)
            {
                var node=room.Walk[i];
                if(Mathf.Max(Mathf.Abs(node.x),Mathf.Abs(node.y))>8.75f || BlocksLoom(room,node.x,node.y))continue;
                var point=room.Position+new Vector3(node.x,room.Surface[i],node.y);
                var dist=(point-anchor).sqrMagnitude;
                if(dist>=best || !TombSpace(body,point))continue;
                best=dist;
                target=point;
            }
            return best<float.MaxValue;
        }

        internal void PlaceTomb(InteractableLootbox body,bool primary)
        {
            MyriadHouse room=null;
            var record=Story.Corpse;
            Vector3 target=default(Vector3);
            if(primary && record.HasValue && record.Value.Valid)
            {
                var c=record.Value;
                room=ById[c.Deck,c.Room];
                if(room!=null)
                {
                    // 旧档仍可能直接记录了踏板上的死点。只挪本趟落点，不改官方遗物记录。
                    if(BlocksLoom(room,c.X,c.Z))c=WeaverTomb(room);
                    var p=room.Position+new Vector3(c.X,0,c.Z);
                    // 遗物可能在翻面屋或已收回的桥上。当前屋内实测可站的节点优先。
                    if(!Navigation.TryNearest(room.Deck,p,6,out target) || Find(room.Deck,target)!=room ||
                        BlocksLoom(room,target.x-room.Position.x,target.z-room.Position.z))
                    {
                        if(!InteriorTombNode(room,body,p,out target))room=null;
                    }
                    else if(Mathf.Abs(c.X)<9.25f && Mathf.Abs(c.Z)<9.25f &&
                        !Physics.CheckCapsule(p+Vector3.up*.33f,p+Vector3.up*1.55f,.29f,1<<6,QueryTriggerInteraction.Ignore) &&
                        Physics.Raycast(p+Vector3.up*.22f,Vector3.down,out var hit,.42f,1<<7,QueryTriggerInteraction.Ignore))target=hit.point;
                    // 旧箱可能早一帧落在青灯屋，原屋也在这里时两份必须能分开拾取。
                    if(room!=null && !TombSpace(body,target) && !InteriorTombNode(room,body,p,out target))room=null;
                }
            }
            bool fallback=room==null;
            if(fallback)
            {
                room=ById[(int)MyriadDeck.Gallery,MyriadGrid.ExitA];
                if(!Navigation.TryNearest(room.Deck,room.Position,6,out target) || !TombSpace(body,target))
                    InteriorTombNode(room,body,room.Position,out target);
            }
            target.y+=.085f;
            body.transform.position=target;
            var rigid=body.GetComponent<Rigidbody>();
            if(rigid)rigid.position=target;
            Tenants.AnchorTomb(body.transform,room);
            if(!placedTombs.Contains(body))placedTombs.Add(body);
            if(primary)primaryTomb=body;
            Debug.Log("[Myriad] TOMB_PLACED "+room.Deck+"/"+room.Id+" local="+(target-room.Position)+" fallback="+fallback);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(DeadBodyManager),"AppendDeathInfo",new Type[]{typeof(DeadBodyManager.DeathInfo)})]
    internal static class MyriadRecordTomb
    {
        [HarmonyPostfix]
        private static void Postfix(DeadBodyManager.DeathInfo __0)
        {
            MyriadSession.RecoveryScope?.RecordAnchor(__0);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(InteractableLootbox),nameof(InteractableLootbox.CreateFromItem),
        new Type[]{typeof(Item),typeof(Vector3),typeof(Quaternion),typeof(bool),typeof(InteractableLootbox),typeof(bool)})]
    internal static class MyriadPlaceTomb
    {
        [HarmonyPostfix]
        private static void Postfix(Item __0,Vector3 __1,InteractableLootbox __4,InteractableLootbox __result)
        {
            var owner=MyriadSession.RecoveryScope;
            if(!owner || !__result)return;
            if(__4 && __4==GameplayDataSettings.Prefabs.LootBoxPrefab_Tomb)owner.FoundTomb(__result,__1);
            else MyriadTenants.Current?.CatchCorpse(__0,__result.transform);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(DeadBodyManager),"SpawnDeadBody",new Type[]{typeof(DeadBodyManager.DeathInfo)})]
    internal static class MyriadExpectTomb
    {
        [HarmonyPrefix]
        private static void Prefix(DeadBodyManager.DeathInfo __0)
        {
            MyriadSession.RecoveryScope?.ExpectTomb(__0);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(DeadBodyManager),"NotifyDeadbodyTouched",new Type[]{typeof(DeadBodyManager.DeathInfo)})]
    internal static class MyriadTouchTomb
    {
        [HarmonyPostfix]
        private static void Postfix(DeadBodyManager.DeathInfo __0)
        {
            MyriadSession.RecoveryScope?.Recovered(__0);
        }
    }
}
