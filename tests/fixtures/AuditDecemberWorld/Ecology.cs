using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    enum BestiaryPointSource { None, Haunt, Ring, Official, Garrison }
    class BestiaryPoint { public Vector3 Position; public int Scene, Fails; public bool Verified, Sampled; public float RetryAt; }
    // 只模拟楼层与脚下支撑；选点、预算和缓存仍执行从 BestiaryRaid 提取的生产方法。
    static class MyriadWorld
    {
        public static bool OnRoof, Supported;
        public static bool RoofPoint(Vector3 at, float tolerance, out Vector3 output)
        {
            output=at;
            return Supported;
        }
    }
    class BiomeData { public string Id; public bool Official=true; public float RingMin=10, RingMax=60; }
    class Roster
    {
        public List<BestiaryPoint> Points=new List<BestiaryPoint>();
        public void AddSampled(Vector3 at,int scene) { Points.Add(new BestiaryPoint {Position=at,Scene=scene,Sampled=true}); }
    }
    static partial class BestiaryRules
    {
        public const int MaxPointTriesPerTick=8,MaxSamplesPerTick=2,RouteRetrySeconds=20;
        public const float SampleSnap=1.5f;
        public static bool InRing(BiomeData b,float d) { return d>=b.RingMin*b.RingMin && d<=b.RingMax*b.RingMax; }
        public static bool RouteRetryReady(int fails,float retry,float now) { return now>=retry; }
        public static void RingOffset(int seed,int attempt,int i,float min,float max,out float dx,out float dz) { dx=20+i;dz=0; }
    }
    static class SpawnPositionHelper
    {
        public static int ConfigQueries, RingQueries;
        public static bool RejectRing;
        public static bool IsReachableAnchor(Vector3 at) { return true; }
        public static bool TryResolveReachableFrom(Vector3 p,Vector3 a,float snap,float lift,out Vector3 result)
        {
            result=p;
            if(p.x<=21) { RingQueries++;return !RejectRing; }
            ConfigQueries++;
            return true;
        }
    }
    static class FieldAdventureRoute
    {
        public static int Calls;
        public static bool Allow;
        public static bool IsWalkable(Vector3 a,Vector3 b) { Calls++;return Allow; }
    }
    static class GameplayDataSettings { public static class Layers { public const int groundLayerMask=1; } }
    enum QueryTriggerInteraction { Ignore }
    struct RaycastHit { public Vector3 point; }
    static class Physics
    {
        public static int Rays;
        public static bool Raycast(Vector3 top,Vector3 dir,out RaycastHit hit,float dist,int mask,QueryTriggerInteraction how)
        { Rays++;hit=new RaycastHit {point=new Vector3(top.x,0,top.z)};return true; }
    }
    static class Mathf { public static float Abs(float x) { return Math.Abs(x); } }
    partial class RaidProbe
    {
        private const int Seed=17, attempts=1, SampleRayHeight=20;
        private readonly Roster roster=new Roster();
        private readonly List<int> candidates=new List<int>();
        private List<BestiaryPoint> haunts;
        private BiomeData Biome=new BiomeData();
        private int unreachable;
        private bool SameScene(int a,int b) { return a==b; }
        private bool NearAnyAlive(Vector3 p) { return false; }
        internal void Probe()
        {
            var bad=new BestiaryPoint {Position=new Vector3(40,0,0)};
            roster.Points.Add(bad);
            FieldAdventureRoute.Allow=false; SpawnPositionHelper.RejectRing=true;
            Vector3 point;int scene;BestiaryPointSource source;
            bool ok=TryPickPoint(Vector3.zero,0,1,out point,out scene,out source);
            Program.Check(!ok && bad.Fails==1 && Physics.Rays==0 && SpawnPositionHelper.RingQueries==0 && unreachable==1,
                "budget: candidateFails="+bad.Fails+" unreachable="+unreachable+" rays="+Physics.Rays+
                " ringNav="+SpawnPositionHelper.RingQueries+" fullRoutes="+FieldAdventureRoute.Calls);
            roster.Points.Clear();bad.RetryAt=0;
            roster.Points.Add(new BestiaryPoint {Position=new Vector3(50,0,0),Verified=true});
            roster.Points.Add(bad);
            ok=TryPickPoint(Vector3.zero,0,2,out point,out scene,out source);
            Program.Check(ok && point.x==50 && source==BestiaryPointSource.Official && bad.Fails==2,"verified point remains available after failed route");
            roster.Points.Clear();FieldAdventureRoute.Allow=true;SpawnPositionHelper.RejectRing=false;
            ok=TryPickPoint(Vector3.zero,0,3,out point,out scene,out source);
            Program.Check(ok && source==BestiaryPointSource.Ring && roster.Points.Count==1,"unused route budget still yields ring point");

            Biome.Id="Myriad";
            haunts=new List<BestiaryPoint> { new BestiaryPoint {Position=new Vector3(32,0,0),Verified=true} };
            var queries=SpawnPositionHelper.ConfigQueries;
            ok=TryPickPoint(Vector3.zero,0,4,out point,out scene,out source);
            Program.Check(!ok && SpawnPositionHelper.ConfigQueries==queries,"indoors must skip roof haunts before routing");
            MyriadWorld.OnRoof=true;
            ok=TryPickPoint(Vector3.zero,0,5,out point,out scene,out source);
            Program.Check(!ok && SpawnPositionHelper.ConfigQueries==queries+1,"cached point no longer supported after a roof shift");
            MyriadWorld.Supported=true;
            ok=TryPickPoint(Vector3.zero,0,6,out point,out scene,out source);
            Program.Check(ok && source==BestiaryPointSource.Haunt && point.x==32,"same haunt valid when supported again");
        }
    }
    class Item { public float BuffChance=.5f;public float GetStatValue(int hash) {return BuffChance;} }
    class ItemSetting_Gun { public int TargetBulletID=648; public Item Item=new Item(); }
    struct ProjectileContext { public int fromWeaponItemID; public ItemSetting_Gun fromGunItemSetting; public object buff;
        public CharacterMainControl realFromCharacter;public float buffChance; }
    partial class BestiarySlingshot
    {
        private const int TypeId=500448;
        internal static void Probe()
        {
            var shot=new ProjectileContext { fromWeaponItemID=TypeId,fromGunItemSetting=new ItemSetting_Gun(),buff=new object(),
                realFromCharacter=new CharacterMainControl {IsMainCharacter=true},buffChance=.6f*.5f };
            ShotInit.Prefix(ref shot);
            Program.Check(shot.buffChance==.5f,"player wooden bolt="+shot.buffChance);
            shot.fromGunItemSetting.Item.BuffChance=.7f;
            shot.buffChance=.42f;
            ShotInit.Prefix(ref shot);
            Program.Check(shot.buffChance==.7f,"modified wooden bolt uses the actual gun stat");
            shot.fromGunItemSetting.TargetBulletID=649;
            shot.buffChance=.42f;
            ShotInit.Prefix(ref shot);
            Program.Check(shot.buffChance==.42f,"other ammunition retains its multiplier");
            shot.fromGunItemSetting.TargetBulletID=648;
            shot.realFromCharacter.IsMainCharacter=false;shot.buff=null;shot.buffChance=.3f;
            ShotInit.Prefix(ref shot);
            Program.Check(shot.buff==null && shot.buffChance==.3f,"enemy projectile keeps no Cold");
        }
    }
    enum Teams { source,foe }
    class CharacterMainControl
    {
        public GameObject gameObject=new GameObject("unit");
        public Transform transform {get{return gameObject.transform;}}
        public bool IsMainCharacter;
        public int Hits;
    }
    enum BestiaryAbilityKind {Field,Command,Lob,Flare}
    enum BestiaryLobThen {Field}
    class BestiaryAbility { public BestiaryAbilityKind Kind;public BestiaryLobThen Then;public float Radius=4,Duration=4,Tick=1;public int Style; }
    class BestiaryBody { public bool EndBreach(bool finish) {return true;} }
    class BestiaryMember
    {
        public float LairRadius; public BestiaryMember LairLeader; public object Body, Ecology, Aura;
        public CharacterMainControl Character;public bool Down,Dormant,Alive=true;
    }
    class Fx {public void Cancel(){} public void Land(){} public void Fire(){} public void Pulse(){} public void SetPosition(Vector3 p){}}
    struct BestiaryMight {}
    class BestiaryAbilityCast
    {
        public BestiaryAbility A; public bool FromDeath,TravelBreach;
        public BestiaryMember Owner; public CharacterMainControl Source,Target;
        public Teams Team; public BestiaryMight Might; public Vector3 To;
        public Fx Lob,Telegraph;
    }
    class BestiaryAbilityArea
    {
        public bool Live,Effects; public float NextTick,Until,Radius; public BestiaryMight Might;
        public BestiaryMember Follow;public CharacterMainControl LairVictim,Source;public Teams Team;
        public Vector3 Center;public Fx Fx;public BestiaryAbility A;
    }
    static class BestiaryAbilityRules {public static float CastRadius(BestiaryAbility a){return a.Radius;} public const int FlareRally=1;}
    static class BestiaryAbilityFx {public static void Impact(Vector3 p,int s,float r){}}
    static class BestiaryMechanicJudge {public static BestiaryAbility ExplodeStrike;}
    enum BestiaryHitScene {SplitExplodeDeath} enum BestiaryHitTier {Medium} enum BestiaryHitMaterial {Flesh}
    static class BestiaryHitFeel {public static void Play(params object[] p){}}
    partial class TapeProbe
    {
        private CharacterMainControl player=new CharacterMainControl();
        private List<BestiaryMember> members=new List<BestiaryMember>();
        private BestiaryAbilityArea[] areas=new BestiaryAbilityArea[1];
        private BestiaryAbilityArea CreateArea(BestiaryAbility a,Teams team,CharacterMainControl src,BestiaryMight dmg,Vector3 p,float r,BestiaryMember follow,float until,bool quiet,float now)
        { return areas[0]=new BestiaryAbilityArea{A=a,Source=src,Team=team,Center=p,Radius=r,Live=true,Effects=true,Until=until}; }
        private bool Hittable(CharacterMainControl c,Teams team,Vector3 p,float r2) {return (c.transform.position-p).sqrMagnitude<=r2;}
        private bool HitOne(BestiaryAbility a,CharacterMainControl c,bool main,CharacterMainControl src,BestiaryMight dmg,Vector3 p,bool dodge,float now) {c.Hits++;return true;}
        private void RetireArea(BestiaryAbilityArea a,float fade) {a.Live=false;}
        private void BigBodyStrike(BestiaryAbilityCast c,bool impact,float now){}
        private void Rally(params object[] args){}
        private void WarnOnce(string s,Exception ex){throw ex;}
        internal void Probe()
        {
            var official=new CharacterMainControl();
            var member=new CharacterMainControl();
            members.Add(new BestiaryMember {Character=member});
            var cast=new BestiaryAbilityCast {A=new BestiaryAbility {Kind=BestiaryAbilityKind.Lob},Owner=new BestiaryMember{LairLeader=new BestiaryMember{LairRadius=10}}};
            foreach(var target in new[]{official,member,player})
            {
                official.Hits=member.Hits=player.Hits=0;
                cast.Target=target;ResolveCast(cast,0);FrameAreas(1);
                Program.Check(official.Hits==(target==official?1:0) && member.Hits==1 && player.Hits==1,
                    "guard tape official/member/player="+official.Hits+"/"+member.Hits+"/"+player.Hits);
            }
        }
    }
}
