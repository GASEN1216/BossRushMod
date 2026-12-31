using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;
using Object=UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 岗位先登记，靠近才创建。名额用稳定编号占用，移动、翻面、切层均不重掷属性、装备或死亡状态。
    /// </summary>
    internal sealed partial class MyriadRoster : IDisposable
    {
        internal sealed class Post
        {
            internal MyriadSlot Slot;
            internal MyriadHouse Home;
            internal Vector2 Local;
            internal int Seat = -1;
            internal CharacterMainControl Actor;
            internal AICharacterController AI;
            internal bool Issued, Dead, Waiting, Away, OnPatrol, Tracking, Below;
            internal Action<DamageInfo> Handler;
            internal float Retry;
            internal Vector3 Position { get { return Home.Position+new Vector3(Local.x,0,Local.y); } }
            internal bool Alive { get { return !Dead && Actor && Actor.Health && !Actor.Health.IsDead; } }
            internal void Unhook()
            {
                if (Handler!=null && Actor) Actor.BeforeCharacterSpawnLootOnDead-=Handler;
                Handler=null;
            }
        }

        private static readonly int[] Watchmen={1,6,9,16,20,25,37,41};
        private static readonly int[] Windows={0,3,7,10,12,18,21,23};
        private static readonly int[] Movers={17,35,38};
        private static readonly int[] Pushers={8,36,40};
        private static readonly int[] Drummers={6,8,9,10};
        private readonly MyriadWorld world;
        private readonly List<MyriadHouse> watchRoofs=new List<MyriadHouse>(24);
        private readonly Dictionary<AICharacterController,Post> known = new Dictionary<AICharacterController,Post>();
        private readonly Plane[] planes=new Plane[6];
        private static MyriadRoster current;
        internal static MyriadWorld Live { get { return current!=null && !current.closed ? current.world : null; } }
        internal readonly List<Post> Posts=new List<Post>(111);
        internal int Active { get; private set; }
        internal int Outstanding { get; private set; }
        internal event Action<Post> Spawned;
        internal event Action<Post,DamageInfo> Died;
        private bool closed, vault;
        private static bool VaultGuard(Post p)
        {
            return p.Slot.VaultGuard;
        }

        internal void OpenVault()
        {
            if (closed || vault) return;
            vault=true;
            tickAt=0;
        }

        // 两位门神在同一间屋时合用标记。去重依据是屋号和头目身份，语言切换只影响标签。
        private readonly HashSet<(int room, MyriadChief chief, MyriadTurf turf)> markedBosses =
            new HashSet<(int, MyriadChief, MyriadTurf)>();

        internal void MarkPosts(MyriadDeck deck,Dictionary<int,string> marks)
        {
            markedBosses.Clear();
            foreach (var p in Posts)
            {
                if (p.Dead || (p.Slot.Post!=MyriadPost.Turf && p.Slot.Post!=MyriadPost.Named)) continue;
                int id;
                if (p.Issued)
                {
                    if (!p.Actor || !p.Actor.Health || p.Actor.Health.IsDead) continue;
                    id=world.MarkedRoom(p.Actor.transform);
                    if (id<0) continue;
                }
                else
                {
                    if (p.Home.Deck!=deck) continue;
                    id=p.Home.Id;
                }
                string name;
                if (p.Slot.Post==MyriadPost.Turf)
                {
                    var preset=BestiaryData.OfficialPreset(p.Slot.Preset);
                    if (!preset) continue;
                    name=preset.DisplayName;
                }
                else name=Name(p.Slot);
                if (!markedBosses.Add((id,p.Slot.Chief,p.Slot.Turf))) continue;
                string prior;
                marks[id]=marks.TryGetValue(id,out prior) ? prior+"  "+name : name;
            }
        }
        private float tickAt;
        private MyriadDeck previous;
        private int cameraFrame=-1;

        internal MyriadRoster(MyriadWorld owner)
        {
            if (current!=null) throw new InvalidOperationException("Two Myriad enemy rosters");
            world=owner;
            foreach(var r in owner.Rooms)
                if(r.Deck==MyriadDeck.Eaves && r.Front!="roof08" && r.Front!="roof10" && r.Front!="roof12")
                    watchRoofs.Add(r);
            // 首趟保留固定岗位，随后按局发巡檐岗。
            if(!owner.First)
                for(int i=watchRoofs.Count-1;i>0;--i)
                {
                    int pick=owner.Rng.Next(i+1);
                    var temp=watchRoofs[pick];
                    watchRoofs[pick]=watchRoofs[i];
                    watchRoofs[i]=temp;
                }
            // 两个晒台各有相邻的檐客守望。仍用原抽中的十个名额，只把漏掉的晒台补到前排。
            int reserved=0;
            foreach(var terrace in owner.Rooms)
            {
                if(terrace.Deck!=MyriadDeck.Eaves || terrace.Front!="roof09")continue;
                int anchor=watchRoofs.IndexOf(terrace);
                if(anchor<reserved)continue;
                var prior=watchRoofs[reserved];
                watchRoofs[reserved++]=terrace;
                watchRoofs[anchor]=prior;
                int peer=-1;
                for(int j=reserved;j<watchRoofs.Count;j++)
                {
                    var h=watchRoofs[j];
                    if(h.Front=="roof09" || !MyriadGrid.Touching(terrace.Id,h.Id))continue;
                    peer=j;break;
                }
                if(peer<0)continue;
                prior=watchRoofs[reserved];
                watchRoofs[reserved++]=watchRoofs[peer];
                watchRoofs[peer]=prior;
            }
            previous=world.Current;
            Label();
            foreach (var slot in MyriadCombatTuning.Roster)
            {
                if (slot.Id!=Posts.Count) throw new InvalidOperationException("Myriad duplicate slot");
                int seat=-1;
                var room=slot.Post==MyriadPost.Guard && slot.Deck==MyriadDeck.Gallery
                    ? owner.GuardRoom(slot.Member,out seat) : Station(slot);
                if (room==null || room.Deck!=slot.Deck) throw new InvalidOperationException("Missing Myriad station "+slot.Id);
                var post=new Post{Slot=slot, Home=room, Seat=seat};
                post.Local=seat>=0 ? GuardPoint(room.Id,seat) : StationPoint(post);
                Posts.Add(post);
            }
            if (Posts.Count!=111) throw new InvalidOperationException("Myriad roster count");
        }

        internal void Publish()
        {
            if(current!=null || closed)throw new InvalidOperationException("Myriad roster already active");
            foreach (var p in Posts) BestiaryRuntimeModule.RegisterModGarrisonSlot(p.Position,-1);
            current=this;
        }

        // 血条与名牌都按键取字。换语言时整册重写一遍。
        internal static void Label()
        {
            var labels=new HashSet<string>();
            foreach (var slot in MyriadCombatTuning.Roster)
                if (!string.IsNullOrEmpty(slot.NameKey) && labels.Add(slot.NameKey))
                    LocalizationHelper.InjectLocalization(slot.NameKey,Name(slot));
        }

        // 血条和即时战斗提示首次排版会同步烘字。和实际显示共用当趟名册、当前语言及原文。
        // 只借装房帧，每次最多请求一个缺字。已有回退字形照常交给 TMP，静态字体不动。
        internal static System.Collections.IEnumerator PrepareCombatText(bool greet)
        {
            var font=BossRushUIKit.GetGameFont();
            if (!font || font.atlasPopulationMode!=TMPro.AtlasPopulationMode.Dynamic || !font.sourceFontFile) yield break;
            bool chinese=L10n.IsChinese;
            var lines=new List<string>();
            var labels=new HashSet<string>();
            foreach (var slot in MyriadCombatTuning.Roster)
                if (!string.IsNullOrEmpty(slot.NameKey) && labels.Add(slot.NameKey))
                    lines.Add(Name(slot));

            // 跟队、开场和掉槌都可能贴着动作发生，只取字幕用字，不触发剧情或登记已听。
            lines.Add(MyriadLines.Text("R10.name"));
            lines.Add(MyriadLines.Text("R10.ok"));
            if (greet) lines.Add(MyriadLines.Text("B01.open"));
            lines.Add(MyriadLines.Text("B01.lost"));
            var seen=new HashSet<char>();
            foreach (string line in lines)
            {
                if (string.IsNullOrEmpty(line)) continue;
                foreach (char c in line)
                {
                    if (!char.IsLetter(c) || !seen.Add(c) || font.HasCharacter(c,true,false)) continue;
                    font.HasCharacter(c,false,true);
                    yield return null;
                    if (!font || L10n.IsChinese!=chinese) yield break;
                }
            }
        }

        internal static string Name(MyriadSlot slot)
        {
            if (slot.Post==MyriadPost.Named)
            {
                switch (slot.Chief)
                {
                    case MyriadChief.Drum: return L10n.T("掌鼓人", "The Drumkeeper");
                    case MyriadChief.Mirror: return L10n.T("照影", "The Reflection");
                    case MyriadChief.Shadow: return L10n.T("影班主", "The Shadow Master");
                    case MyriadChief.Drawers: return L10n.T("百斗先生", "The Cabinet Master");
                    case MyriadChief.Beam: return L10n.T("梁上客", "The Rafter Guest");
                    case MyriadChief.Gates: return L10n.T("门神", "The Gate Guardians");
                    case MyriadChief.NightWatch: return L10n.T("三更", "Third Watch");
                    case MyriadChief.Lanterns: return L10n.T("滚地灯", "Rolling Light");
                    case MyriadChief.Abacus: return L10n.T("铁算盘", "Iron Abacus");
                    case MyriadChief.BackGunner: return L10n.T("背枪客", "The Backshot");
                    case MyriadChief.InkLine: return L10n.T("弹线的", "The Linesman");
                    case MyriadChief.Strings: return L10n.T("牵木头的", "The Puppeteer");
                }
            }
            switch (slot.Post)
            {
                case MyriadPost.Guard: return L10n.T("守屋人", "House Guard");
                case MyriadPost.Artisan: return L10n.T("匠兵", "Workshop Guard");
                case MyriadPost.Ranger: return L10n.T("檐客", "Roof Ranger");
                case MyriadPost.Watchman: return L10n.T("更夫", "Watchman");
                case MyriadPost.Marksman: return L10n.T("隔窗手", "Window Gunner");
                case MyriadPost.Puppet: return L10n.T("木头人", "Wooden Figure");
                case MyriadPost.Mover: return L10n.T("搬屋匠", "House Mover");
                case MyriadPost.Pusher: return L10n.T("滚灯匠", "Lantern Roller");
                case MyriadPost.Drummer: return L10n.T("鼓手", "Drummer");
                case MyriadPost.Escort: return L10n.T("随从", "Escort");
                default: return null;
            }
        }

        internal static string BossId(MyriadSlot slot)
        {
            if (slot.Post==MyriadPost.Turf) return "myriad_turf";
            return slot.Post==MyriadPost.Named ? "myriad_"+slot.Chief.ToString().ToLowerInvariant() : null;
        }

        private MyriadHouse Kit(MyriadDeck deck,string key)
        {
            // 同一房型重复出现时避开出生点一侧。护卫和头目总选到同一间。
            MyriadHouse result=null;
            foreach (var room in world.Rooms)
            {
                if (room.Deck!=deck || room.Front!=key) continue;
                if (result==null || room.Position.sqrMagnitude>result.Position.sqrMagnitude) result=room;
            }
            return result;
        }

        private MyriadHouse Station(MyriadSlot slot)
        {
            int i=slot.Member;
            var deck=slot.Deck;
            switch (slot.Turf)
            {
                case MyriadTurf.EastTiles: return Kit(deck,"roof00");
                case MyriadTurf.WestTiles: return Kit(deck,"roof01");
                case MyriadTurf.SunDeck: return Kit(deck,"roof09");
                case MyriadTurf.Weaving: return Kit(deck,"hall17");
                case MyriadTurf.Dyeing: return Kit(deck,"hall18");
                case MyriadTurf.School: return Kit(deck,"hall23");
                case MyriadTurf.SouthStore: return Kit(deck,"well00");
                case MyriadTurf.NorthStore: return Kit(deck,"well01");
            }
            switch (slot.Chief)
            {
                case MyriadChief.Drum: return world.ById[(int)deck,5];
                case MyriadChief.Mirror: return Kit(deck,"hall24");
                case MyriadChief.Shadow: return Kit(deck,"hall25");
                case MyriadChief.Drawers: return Kit(deck,"hall26");
                case MyriadChief.Beam: return Kit(deck,"hall27");
                case MyriadChief.Gates: return Kit(deck,"hall28");
                case MyriadChief.NightWatch: return world.ById[(int)deck,9];
                case MyriadChief.Lanterns: return world.ById[(int)deck,39];
                case MyriadChief.Abacus:
                    for (int side=1;side<=8;side<<=1)
                    {
                        int other=world.Gallery.LinkedRoom(5,side);
                        if (other>=0) return world.ById[(int)deck,other];
                    }
                    return world.AtCell(deck,MyriadGrid.Neighbor(world.Gallery.CellOf(5),MyriadGrid.North));
                case MyriadChief.BackGunner: return Kit(deck,"roof11");
                case MyriadChief.InkLine: return Kit(deck,"well08");
                case MyriadChief.Strings: return Kit(deck,"well09");
            }
            switch (slot.Post)
            {
                case MyriadPost.Guard: return world.ById[(int)deck,i+2];
                case MyriadPost.Artisan: return world.ById[(int)deck,i+10];
                case MyriadPost.Ranger: return watchRoofs[i];
                case MyriadPost.Watchman: return world.ById[(int)deck,Watchmen[i]];
                case MyriadPost.Marksman: return world.ById[(int)deck,Windows[i]];
                case MyriadPost.Puppet: return Kit(deck,deck==MyriadDeck.Well ? "well09" : "hall40");
                case MyriadPost.Mover: return world.ById[(int)deck,deck==MyriadDeck.Gallery ? Movers[i] : 22+i];
                case MyriadPost.Pusher: return world.ById[(int)deck,Pushers[i]];
                case MyriadPost.Drummer: return world.ById[(int)deck,Drummers[i]];
            }
            return null;
        }

        private Vector2 StationPoint(Post post)
        {
            // 只使用实际烘焙的屋内可走点，优先房间内部，与已经布下的人留足间距。
            var home=post.Home;
            float best=float.NegativeInfinity;
            Vector2 selected=default(Vector2);
            foreach (var local in home.Walk)
            {
                if (Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.y))>8.5f) continue;
                float distance=100;
                foreach (var previousPost in Posts)
                    if (previousPost.Home==home) distance=Mathf.Min(distance,(previousPost.Local-local).sqrMagnitude);
                if (distance<2.25f) continue;
                float weight=Mathf.Min(distance,36)-.12f*local.sqrMagnitude;
                if (weight<=best) continue;
                selected=local;
                best=weight;
            }
            if (float.IsNegativeInfinity(best)) throw new InvalidOperationException("Myriad crowded post "+post.Slot.Id);
            return selected;
        }

        private bool OnCamera(Vector3 at)
        {
            if (cameraFrame!=Time.frameCount)
            {
                if (!GameCamera.Instance || !GameCamera.Instance.renderCamera) return true;
                GeometryUtility.CalculateFrustumPlanes(GameCamera.Instance.renderCamera,planes);
                cameraFrame=Time.frameCount;
            }
            return GeometryUtility.TestPlanesAABB(planes,new Bounds(at+Vector3.up,Vector3.one*2.6f));
        }

        private static bool Clear(Vector3 at)
        {
            var masks=GameplayDataSettings.Layers;
            return Physics.Raycast(at+Vector3.up*.55f,Vector3.down,.9f,masks.groundLayerMask,QueryTriggerInteraction.Ignore) &&
                !Physics.CheckCapsule(at+Vector3.up*.38f,at+Vector3.up*1.38f,.34f,masks.wallLayerMask,QueryTriggerInteraction.Ignore);
        }

        private bool Landing(Post post,Vector3 player,out Vector3 at)
        {
            // 换面时家具可能换过，不把旧点硬塞回墙内。离玩家太近时暂缓生成。
            at=post.Position;
            float best=float.MaxValue;
            var walk=post.Home.Walk;
            var elevations=post.Home.Surface;
            // 只调整受检候选点的先后。入镜、占用、楼板、墙面和导航条件仍逐一执行。
            var preferred=world.TerraceWalk(post,out var near,out _) ? new Vector2(near.x,near.z) : post.Local;
            for(int index=0;index<walk.Length;index++)
            {
                var p=walk[index];
                if (Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y))>8.5f) continue;
                float score=(p-preferred).sqrMagnitude;
                if (post.Seat>=0 && score>.01f) continue;
                Vector3 worldPoint=post.Home.Position+new Vector3(p.x,elevations==null?0:elevations[index],p.y);
                if (score>=best || (worldPoint-player).sqrMagnitude<36 ||
                    (!VaultGuard(post) && OnCamera(worldPoint)) || !Clear(worldPoint)) continue;
                bool occupied=false;
                foreach (var other in Posts)
                    if (other.Alive && !other.Away && (other.Actor.transform.position-worldPoint).sqrMagnitude<2.25f)
                    { occupied=true; break; }
                if (occupied) continue;
                Vector3 point;
                if (!world.Navigation.TryNearest(post.Slot.Deck,worldPoint,.55f,out point)) continue;
                if (post.Slot.Chief==MyriadChief.Beam && !world.ClearRafter(post.Home,point,point)) continue;
                best=score;
                at=point;
                if (score<.001f) break;
            }
            return best<float.MaxValue;
        }

        private bool NextFloorWatch(Post p)
        {
            if(p.Seat>=0 || p.Slot.Post!=MyriadPost.Guard || p.Slot.Deck!=p.Home.Deck)return false;
            return world.Current==MyriadDeck.Eaves && p.Home.Deck==MyriadDeck.Gallery ||
                world.Current==MyriadDeck.Gallery && p.Home.Deck==MyriadDeck.Well;
        }

        // 受击到锁敌之间仍在交战。AI 在 OnHurt 里先更新警觉时间，下一次搜索才设置目标。
        private static bool Engaged(Post p)
        {
            return p.OnPatrol || p.AI && (p.AI.searchedEnemy || p.AI.aimTarget || p.AI.isNoticing(3f));
        }

        // 双门厅有两个人。常规的四十米线内若已满岗，只能换走隔一间以上、
        // 离屏且没接敌的普通守卫。不能把正在巡逻的人、头目、茶客或木头人挤掉。
        private Post GateRelief(Vector3 player,out float far)
        {
            Post found=null;
            far=24f;
            foreach (var p in Posts)
            {
                if (p.Home.Deck!=world.Current || p.Away || p.Below || !p.Issued || !p.Alive ||
                    p.Slot.Post!=MyriadPost.Guard || p.Seat>=0 || !p.AI || Engaged(p) ||
                    world.Tenants.Frozen(p.Home)) continue;
                var point=p.Actor.transform.position;
                float distance=Vector3.Distance(point,player);
                if (distance<=far || OnCamera(point)) continue;
                found=p;
                far=distance;
            }
            return found;
        }

        internal void Tick(Vector3 player)
        {
            if (closed || (previous==world.Current && Time.time<tickAt)) return;
            previous=world.Current;
            tickAt=Time.time+.18f;
            bool tutorial=world.ReadingRoute(player);
            int active=0,pendingVault=0,pendingGates=0;
            Post candidate=null, spare=null, gate=null;
            float nearest=float.MaxValue,far=0,gateWeight=float.MaxValue;
            int views=0;
            Post lower=null,distantView=null;
            float nearLower=float.PositiveInfinity, lowerRange=0, farView=30*30;
            bool looking=!tutorial && (world.Current==MyriadDeck.Eaves || world.Current==MyriadDeck.Gallery);
            foreach (var p in Posts)
            {
                if (p.Dead || p.Waiting) continue;
                if (p.Issued && !p.Alive) { p.Dead=true; EndView(p); p.Unhook(); continue; }
                bool here=p.Home.Deck==world.Current;
                if (here && VaultGuard(p))
                {
                    if (!p.Issued || p.Away) ++pendingVault;
                    if (!vault) continue;
                }
                Vector3 at=p.Issued ? p.Actor.transform.position : p.Position;
                float distance=(player-at).sqrMagnitude;
                if (looking && !here && NextFloorWatch(p) && distance<(p.Below?59*59:48*48))
                {
                    if (p.Below)
                    {
                        ++views;
                        ++active;
                        world.UnderBridge(p,true);
                        // 向下看得见的人不能因楼上补岗忽然消失。只借回离屏的空闲名额。
                        if (!world.Tenants.Frozen(p.Home) && !OnCamera(at) && !Engaged(p))
                        {
                            if (!world.First && world.Current==MyriadDeck.Eaves && distance>farView)
                            {
                                distantView=p;
                                farView=distance;
                            }
                            if (spare==null || !spare.Below || distance>(player-spare.Actor.transform.position).sqrMagnitude)
                            {
                                spare=p;
                                far=float.PositiveInfinity;
                            }
                        }
                        continue;
                    }
                    // 下层只在本层无需补岗时借用名额，先选能从开口看见的那一班。
                    float rank=world.TerraceWalk(p,out _,out _) ? distance-(world.First?48*48:18*18) : distance;
                    if ((!p.Issued || p.Away) && Time.time>=p.Retry && !world.Tenants.Frozen(p.Home) &&
                        rank<nearLower && (!p.Issued || !OnCamera(at)))
                    {
                        lower=p;
                        nearLower=rank;
                        lowerRange=distance;
                    }
                }
                if (p.Issued && !p.Away)
                {
                    if (here && distance<=18*18) world.NoticePost(p);
                    else p.Tracking=false;
                    bool busy=Engaged(p);
                    if (!here || (distance>65*65 && !busy && !OnCamera(at)))
                    {
                        StandDown(p);
                        if (here && VaultGuard(p)) ++pendingVault;
                        continue;
                    }
                    ++active;
                    if (!busy && !VaultGuard(p) && distance>40*40 && !OnCamera(at))
                    {
                        // 同一双门厅的两人不能轮流抢同一个席位。
                        if (p.Slot.Chief==MyriadChief.Gates && distance<=55*55) continue;
                        // 喝茶者作为候补和在岗者要用相同权重，避免两张相邻茶凳每次刷新互换名额。
                        float offer=Mathf.Sqrt(distance);
                        if (p.Seat>=0 && world.FetchingGun(p.Actor)) offer-=18;
                        if (offer>far) { far=offer; spare=p; }
                    }
                    continue;
                }
                if (tutorial || !here || distance>55*55) continue;
                bool guardian=p.Slot.Chief==MyriadChief.Gates;
                if (guardian) ++pendingGates;
                if (Time.time<p.Retry || world.Tenants.Frozen(p.Home)) continue;
                // 同层旧实例按原位醒来。跨层折返时玩家可能就站在旧岗位旁，新生成的离屏检查仍由 Landing 负责。
                float weight=Mathf.Sqrt(distance)-(p.Slot.Post==MyriadPost.Named || p.Slot.Post==MyriadPost.Turf ? 12 : 0);
                if (guardian)
                {
                    weight-=12;
                    if (weight<gateWeight) { gate=p; gateWeight=weight; }
                }
                // 已揭穿的假库先兑现预留席位。不能被附近普通岗或门神抢走候选后一直空着。
                if (vault && VaultGuard(p)) weight-=36;
                bool vaultFirst=VaultGuard(p) && (candidate==null || !VaultGuard(candidate));
                if (p.Seat>=0 && (!p.Issued || world.FetchingGun(p.Actor))) weight-=18;
                if (vaultFirst || (weight<nearest && (candidate==null || VaultGuard(p)==VaultGuard(candidate))))
                {
                    candidate=p;
                    nearest=weight;
                }
            }
            Active=active;
            // 只在较远一岗已经离屏，且能由更近的岗接替时交换名额。先核实落脚点，
            // 避免站位受阻、门洞刚封或脚下仍在挪动时把原有守卫提前撤下。
            bool exchange=candidate==null && views==2 && lower!=null && distantView!=null &&
                lowerRange<24*24 && active<MyriadCombatTuning.ActiveLimit-2;
            if (candidate==null && (views<2 || exchange) && active<MyriadCombatTuning.ActiveLimit-2) candidate=lower;
            if (candidate==null || Outstanding!=0 || !world.Navigation.Ready) return;
            int limit=MyriadCombatTuning.Available(world.Current,pendingVault,candidate.Slot);
            // 接近满岗时先让门神使用自己的预留。否则近处普通岗可能每轮抢到首选却进不了场。
            if (gate!=null && !VaultGuard(candidate) && active>=limit-pendingGates)
            {
                candidate=gate;
                nearest=gateWeight;
            }
            // 木头人的预留优先，双门神各占一席。只在玩家走近对应楼层时保留缺的席位。
            if (candidate.Slot.Chief==MyriadChief.Gates)
            {
                if (active>=limit && spare==null) spare=GateRelief(player,out far);
            }
            else if (!VaultGuard(candidate)) limit-=pendingGates;
            if (candidate==lower && active>=limit) return;
            if (active>=limit && (spare==null || nearest>=far-8)) return;
            Vector3 spawn=default(Vector3);
            if (!candidate.Issued && !Landing(candidate,player,out spawn)) { candidate.Retry=Time.time+.8f; return; }
            if (exchange) { StandDown(distantView); --Active; }
            else if (active>=limit) { StandDown(spare); --Active; }
            if (candidate.Issued)
            {
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(candidate.Actor);
                candidate.Actor.gameObject.SetActive(true);
                world.Tenants.Register(candidate.Actor);
                candidate.Away=false;
                if (candidate.Home.Deck!=world.Current)
                {
                    candidate.Below=true;
                    world.UnderBridge(candidate,true);
                }
                if (candidate.Seat>=0) world.TeaAttendance(candidate,true);
                ++Active;
            }
            else Spawn(candidate,spawn);
        }

        internal void LeaveFloor(MyriadDeck destination)
        {
            foreach (var p in Posts)
            {
                EndView(p);
                if (p.Home.Deck==destination || p.Away || !p.Alive) continue;
                StandDown(p);
                if (Active>0) --Active;
            }
            tickAt=0;
        }

        // 只移动本次出击中正在使用的岗位。不写跨局共享的初始名册。
        internal void ChangeFloor(CharacterMainControl actor,MyriadHouse landing)
        {
            if (closed || !actor || landing==null) return;
            foreach (var p in Posts)
            {
                if (p.Actor!=actor || !p.Alive) continue;
                EndView(p);
                p.Home=landing;
                var relative=actor.transform.position-landing.Position;
                p.Local=new Vector2(relative.x,relative.z);
                p.AI.patrolPosition=actor.transform.position;
                p.AI.searchedEnemy=null;
                p.AI.aimTarget=null;
                if (!p.Away && landing.Deck!=world.Current)
                {
                    StandDown(p);
                    if (Active>0) --Active;
                }
                return;
            }
            // 分支战的两位有独立岗位，落地同样需要切换图层与寻路图。
            world.LandedFighter(actor,landing);
        }

        private void EndView(Post p)
        {
            if (!p.Below) return;
            p.Below=false;
            world.UnderBridge(p,false);
        }

        private void StandDown(Post p)
        {
            EndView(p);
            if (p.Seat>=0) world.TeaAttendance(p,false);
            p.AI.StopMove();
            p.Actor.gameObject.SetActive(false);
            p.Away=true;
        }

        private async void Spawn(Post p,Vector3 at)
        {
            CharacterRandomPreset clone=null;
            CharacterMainControl actor=null;
            bool keep=false;
            ++Outstanding;
            p.Waiting=true;
            try
            {
                var slot=p.Slot;
                var source=BestiaryData.OfficialPreset(slot.Preset);
                var host=world.Session ? world.Session.Host : null;
                if (!source) throw new InvalidOperationException("Missing "+slot.Preset);
                if (!host) throw new InvalidOperationException("Missing raid host");
                clone=Object.Instantiate(source);
                clone.name=source.name+"(Clone) BossRush_Myriad_"+slot.Id;
                MyriadCombatTuning.Tune(clone,source,slot,host.GetBossHealthMultiplier());
                // 猎人底模每 5–8 秒额外扔 5 枚常驻地雷。檐客和梁上客只用各自的招式；
                // 修改本次生成的独立副本，不碰官方底模、玩家投掷物或其他岗位的技能。
                if ((slot.Post==MyriadPost.Ranger || slot.Chief==MyriadChief.Beam) &&
                    clone.skillPfb is Skill_Grenade thrower && thrower.isLandmine)
                {
                    clone.hasSkill=false;
                    clone.skillPfb=null;
                }
                // 原版预设混有 usec 和 scav。守同一座楼的岗位不能在玩家到来前互相击杀。
                clone.team=Team.IsEnemy(Teams.scav,Teams.player) ? Teams.scav : Teams.wolf;
                Vector3 start=p.Home.Position;
                bool below=NextFloorWatch(p);
                actor=await clone.CreateCharacterAsync(at,Vector3.forward,-1,null,false);
                if (closed || p.Dead || !world.Root || world.Tenants.Frozen(p.Home)) return;
                if (below ? !NextFloorWatch(p) || Active>=MyriadCombatTuning.ActiveLimit-2 :
                    world.Current!=slot.Deck) return;
                if (!actor || !actor.Health || !actor.CharacterItem) throw new InvalidOperationException("Invalid actor "+slot.Preset);
                var ai=actor.GetComponentInChildren<AICharacterController>(true);
                var seekers=actor.GetComponentsInChildren<Seeker>(true);
                if (!ai || seekers.Length==0) throw new InvalidOperationException("Missing Myriad seeker "+slot.Preset);
                var placed=at+(p.Home.Position-start);
                if (!Clear(placed) || (!VaultGuard(p) && OnCamera(placed))) return;
                if ((actor.transform.position-placed).sqrMagnitude>.001f) actor.SetPosition(placed);
                actor.transform.SetParent(world.Root,true);
                actor.gameObject.AddComponent<TidegatePresetOwner>().Preset=clone;
                actor.SetTeam(clone.team);
                clone=null;
                if (!Team.IsEnemy(actor.Team,Teams.player)) actor.SetTeam(Teams.wolf);
                if (!Team.IsEnemy(actor.Team,Teams.player)) throw new InvalidOperationException("Friendly Myriad guard "+slot.Preset);
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(actor);
                SkyIslandEnemyArmory.Arm(actor,slot.Tier);
                MyriadSight.Equip(actor,slot);
                if (p.Seat>=0) DrawPrimary(actor);
                if (!(slot.Post<=MyriadPost.Pusher ? MyriadPostLook.Apply(actor,slot.Post) : MyriadChiefLook.Apply(actor,slot)))
                    Debug.LogWarning("[Myriad] missing uniform "+slot.Post+" "+slot.Chief);
                ai.patrolPosition=placed;
                world.Tenants.Register(actor);
                world.Navigation.Bind(slot.Deck,actor);
                var mask=world.Navigation.Mask(slot.Deck);
                foreach (var seeker in seekers)
                    if (!seeker.graphMask.Equals(mask)) throw new InvalidOperationException("Myriad layer mask mismatch");
                p.Actor=actor;
                p.AI=ai;
                p.Handler=damage=>BeforeLoot(p,damage);
                actor.BeforeCharacterSpawnLootOnDead+=p.Handler;
                known.Add(ai,p);
                p.Issued=keep=true;
                ++Active;
                if (below)
                {
                    p.Below=true;
                    world.UnderBridge(p,true);
                }
                string bossId=BossId(slot);
                BestiaryRuntimeModule.RegisterModGarrisonCharacter(actor);
                StormSurgeMapBuff.OnModGarrison(actor,bossId);
                RaidTierEnemyScaling.OnModGarrison(actor,bossId);
                Spawned?.Invoke(p);
                ModBehaviour.DevLog("[Myriad] POST "+slot.Id+" "+slot.Preset+" "+actor.Team+" "+slot.Deck+" "+p.Home.Id);
            }
            catch (Exception ex)
            {
                if (!closed) Debug.LogWarning("[Myriad] enemy "+p.Slot.Id+" "+ex);
                p.Retry=Time.time+5;
            }
            finally
            {
                if (!keep && actor) { actor.gameObject.SetActive(false); Object.Destroy(actor.gameObject); }
                if (clone) Object.Destroy(clone);
                p.Waiting=false;
                --Outstanding;
            }
        }

        private void BeforeLoot(Post p,DamageInfo info)
        {
            if (closed || p.Dead) return;
            p.Dead=true;
            EndView(p);
            p.Unhook();
            if (p.AI) known.Remove(p.AI);
            if (!p.Away && Active>0) --Active;
            try
            {
                int id=0;
                if (p.Slot.Post==MyriadPost.Guard && world.Rng.Next(10)==0) id=BossRushItemIds.MyriadDrawerKey;
                if (p.Slot.Post==MyriadPost.Watchman && world.Rng.Next(5)==0 || p.Slot.Post==MyriadPost.Turf)
                    id=BossRushItemIds.MyriadDrumToken;
                if (id!=0 && !Give(p,id)) Debug.LogWarning("[Myriad] missing guard drop "+id);
                if (p.Slot.Chief==MyriadChief.Drum) world.DrumkeeperDown();
                Died?.Invoke(p,info);
            }
            catch (Exception ex) { Debug.LogWarning("[Myriad] guard loot "+p.Slot.Id+" "+ex); }
        }

        internal static bool Give(Post post,int id)
        {
            if (!post.Actor || !post.Actor.CharacterItem || !post.Actor.CharacterItem.Inventory ||
                !ItemAssetsCollection.GetPrefab(id)) return false;
            var item=ItemAssetsCollection.InstantiateSync(id);
            if (!item) return false;
            try
            {
                return item.TypeID==id && InteractableLootboxInventoryHelper.TryAddExtraItem(post.Actor.CharacterItem.Inventory,item);
            }
            finally { if (item && !item.InInventory && item.PluggedIntoSlot==null) item.DestroyTree(); }
        }

        internal static bool CanHear(AICharacterController listener,AISound noise)
        {
            var host=current;
            Post p;
            if (host==null || !host.known.TryGetValue(listener,out p)) return true;
            if (!p.Alive || p.Away || p.Below || Mathf.Abs(noise.pos.y-listener.transform.position.y)>=6) return false;
            var deck=p.Home.Deck;
            return MyriadRules.CarriesFightNoise(host.world.Pattern,
                host.world.CellAt(deck,noise.pos)==host.world.CellAt(deck,listener.transform.position));
        }

        public void Dispose()
        {
            if (closed) return;
            closed=true;
            if (current==this) current=null;
            Spawned=null;
            Died=null;
            foreach (var p in Posts)
            {
                EndView(p);
                p.Unhook();
                if (p.Actor) { p.Actor.gameObject.SetActive(false); Object.Destroy(p.Actor.gameObject); }
            }
            known.Clear();
            Posts.Clear();
            Active=0;
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(CharacterModel),"OnHelmatSlotContentChange",new Type[] { typeof(ItemStatsSystem.Items.Slot) })]
    internal static class MyriadHelmetHook
    {
        // 某些官方头饰的布尔值有键却没有数据。只补本图敌人与新建住客的穿戴实例，保留 GetBool 异常回落的 false。
        internal static void Normalize(CharacterModel model,ItemStatsSystem.Items.Slot slot)
        {
            if (MyriadTenants.Current==null || !model || !model.characterMainControl ||
                model.characterMainControl.IsMainCharacter || slot==null || !slot.Content) return;
            var preset=model.characterMainControl.characterPreset;
            if (!MyriadRaidScene.IsActiveScene) return;
            // 百兽志按图生成的访客也会在官方造人期间装备同一款头盔。住客蓝图可能没有 preset。
            if ((!preset || preset.name.IndexOf(" BossRush_Myriad_",StringComparison.Ordinal)<0 &&
                 preset.name.IndexOf(" BossRush_Bestiary_",StringComparison.Ordinal)<0) &&
                MyriadWorld.Visit?.DressingLodger(model.characterMainControl)!=true) return;
            EmptyFlag(slot.Content,"ShowHair");
            EmptyFlag(slot.Content,"ShowMouth");
        }
        private static void EmptyFlag(Item item,string key)
        {
            var entry=item.Constants.GetEntry(key);
            if (entry==null || entry.DataType!=CustomDataType.Bool || entry.GetRawCopied().Length!=0) return;
            var source=ItemAssetsCollection.GetPrefab(item.TypeID);
            if (source && (source==item || ReferenceEquals(source.Constants.GetEntry(key),entry))) return;
            entry.SetBool(false);
        }
        [HarmonyPrefix]
        private static void Prefix(CharacterModel __instance,ItemStatsSystem.Items.Slot __0) { Normalize(__instance,__0); }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(CharacterModel),"OnFaceMaskSlotContentChange",new Type[] { typeof(ItemStatsSystem.Items.Slot) })]
    internal static class MyriadMaskHook
    {
        [HarmonyPrefix]
        private static void Prefix(CharacterModel __instance,ItemStatsSystem.Items.Slot __0) { MyriadHelmetHook.Normalize(__instance,__0); }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(AICharacterController),"OnSound",new Type[] {typeof(AISound)})]
    internal static class MyriadAlarmHook
    {
        [HarmonyPrefix]
        private static bool Prefix(AICharacterController __instance,AISound __0)
        {
            return MyriadRoster.CanHear(__instance,__0);
        }
    }
}
