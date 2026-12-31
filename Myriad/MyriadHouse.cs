using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 刚体与可视根同级，箱位和交互挂在可视根，静态碰撞由同一个运动学刚体承载。
    internal sealed partial class MyriadHouse
    {
        internal readonly MyriadDeck Deck;
        internal readonly int Id;
        internal readonly string Front;
        internal readonly Transform Root;
        internal Transform Visual { get { return visible; } }
        private BoxCollider[] frameHits;
        private static readonly int JoinId=Shader.PropertyToID("_MyriadJoin");
        private MaterialPropertyBlock property;
        private int join;
        private float raise;
        internal readonly Rigidbody Body;
        internal Vector3 Position { get; private set; }
        internal int Doors { get; private set; }
        internal int Mask { get { return kit.Mask; } }
        internal int RaisedSide { get { return join; } }

        // 套件只在翻面时更换。不能在投影的每次采样里给 48 间屋拼资源名。
        private MyriadKits.Kit paneKit;
        private Mesh plainPane;
        private MyriadKits.Kit wickKit;
        private int wickMask;

        // 与 myriad_kits.reflectors 一样从本面实有的窗纸取灯盏。换面时旧窗的灯位不沿用。
        internal int PaperWicks
        {
            get
            {
                if (wickKit == kit) return wickMask;
                wickKit = kit;
                wickMask = 0;
                if (kit.Wicks)
                    foreach (var shape in kit.Shapes)
                    {
                        if (shape.Kind != 2) continue;
                        var c = shape.Center;
                        int side = Mathf.Abs(c.z) > Mathf.Abs(c.x) ? (c.z > 0 ? 0 : 2) : (c.x > 0 ? 1 : 3);
                        wickMask |= 1 << side;
                    }
                return wickMask;
            }
        }

        internal Mesh WholePaneSource()
        {
            if (paneKit != kit)
            {
                plainPane = library.MeshFor(kit.Key + "_structure");
                paneKit = kit;
            }
            return plainPane;
        }

        internal void UseWholePane(Mesh mesh)
        {
            if (shell && shell.sharedMesh!=mesh) shell.sharedMesh=mesh;
        }

        internal bool HasPane(int index)
        {
            return frameHits!=null && index>=0 && index<frameHits.Length &&
                frameHits[index] && frameHits[index].enabled && frameHits[index].gameObject.activeInHierarchy;
        }
        internal float LaneHalf { get { return Deck==MyriadDeck.Tower ? 1.5f : Deck==MyriadDeck.Gallery ? 2.2f : 2.8f; } }
        internal bool InsetChests { get { return Deck==MyriadDeck.Eaves && Front!="roof10" && Front!="roof12" && library.EaveChestSet; } }
        private float GateHeight { get { return Deck==MyriadDeck.Eaves || Deck==MyriadDeck.Well ? 1.22f : 3f; } }
        internal float WidthAt(int side) { return side!=0 && side==join ? 9.2f : LaneHalf; }
        internal bool FloorBetween(Vector3 from,Vector3 to) { return kit.Supports(from-Position,to-Position); }
        internal int ObstacleLayers { get { return (1<<6)|(1<<paper.gameObject.layer); } }
        internal Mesh ShutterFor(int mask) { return library.Shutter(Deck,mask); }
        internal string Key { get { return kit.Key; } }
        internal Vector2[] Walk { get { return lockedWalk ?? kit.Walk; } }
        internal float[] Surface { get { return lockedSurface ?? kit.Surface; } }
        internal int[] Edges { get { return lockedEdges ?? kit.Edges; } }
        internal int[] Ports { get { return lockedPorts ?? kit.Ports; } }

        private readonly MyriadKits library;
        private MyriadKits.Kit kit;
        private readonly MeshFilter floor, shell, lights, bridges, shutter, boxes;
        private Mesh towerFloor, towerSpan;
        private MeshFilter wellShade;
        private MeshRenderer shadeCaster;

        private bool lowerShadow, castActive, shaftOpen;
        private int castDoors, castBoxes;
        private MyriadKits.Kit castKit;
        private MeshRenderer roomCast, cabinetCast, doorCast;
        private MyriadKits.SunRange castRange;
        internal void GuardSun(Vector3 direction)
        {
            library.GuardSun(castRange,roomCast,direction);
        }
        internal MeshFilter InsideMesh { get { return floor; } }
        internal MeshFilter WindowMesh { get { return shell; } }
        internal bool FixedShell { get { return castActive && join==0 && latchMask==0 && !shaftOpen; } }

        internal void CullEnds(MyriadWorld world)
        {
            world.CullEnd(bridges,Crossing);
            world.CullEnd(shutter,doorCast);
            world.CullEnd(boxes,cabinetCast);
        }

        // 只合投影。同一间屋内的可见件仍分别剔除，纸窗、灯和设备保留各自属性。
        // 入场装好桥与箱位后记录这一套。移排期间只换投影来源，不读回也不生成网格。
        internal void PrepareCast()
        {
            if (Deck!=MyriadDeck.Gallery && Deck!=MyriadDeck.Well) return;
            if (Front=="hall08" || Front=="hall26" || Front=="well10") return;
            var mesh=library.RoomCast(kit,Doors,chestMask,wellShade ? wellShade.sharedMesh : null,
                bridges.sharedMesh,shutter.sharedMesh,boxes.sharedMesh);
            if (!mesh) return;
            library.PrepareView(floor.sharedMesh);
            library.PrepareView(shell.sharedMesh);
            library.PrepareEnd(bridges.sharedMesh);
            library.PrepareEnd(shutter.sharedMesh);
            library.PrepareEnd(boxes.sharedMesh);
            var filter=Part("RoomCast");
            filter.sharedMesh=mesh;
            roomCast=filter.GetComponent<MeshRenderer>();
            castRange=library.CastFor(mesh);
            roomCast.enabled=false;
            roomCast.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            roomCast.receiveShadows=false;
            cabinetCast=boxes.GetComponent<MeshRenderer>();
            doorCast=shutter.GetComponent<MeshRenderer>();
            castKit=kit;
            castBoxes=chestMask;
            castDoors=Doors;
            RefreshCast();
        }

        internal void UseLowerShadow(bool lower)
        {
            lowerShadow=lower;
            RefreshCast(true);
        }

        private void RefreshCast(bool force=false)
        {
            if (castKit==null && !force) return;
            bool full=castKit==kit && join==0 && latchMask==0 && !shaftOpen &&
                castDoors==Doors && castBoxes==chestMask && (Deck!=MyriadDeck.Well || lowerShadow);
            if (!force && full==castActive) return;
            bool shellOnly=!full && lowerShadow && shadeCaster && wellShade && wellShade.sharedMesh;
            if (full) roomCast.enabled=true;
            if (shellOnly) shadeCaster.enabled=true;
            var mode=full || shellOnly ? ShadowCastingMode.Off : ShadowCastingMode.On;
            Windows.shadowCastingMode=mode;
            Interior.shadowCastingMode=mode;
            if (castActive!=full)
            {
                mode=full ? ShadowCastingMode.Off : ShadowCastingMode.On;
                Crossing.shadowCastingMode=mode;
                cabinetCast.shadowCastingMode=mode;
                doorCast.shadowCastingMode=mode;
                if (!full) roomCast.enabled=false;
                castActive=full;
            }
            if (!shellOnly && shadeCaster) shadeCaster.enabled=false;
        }
        private readonly Transform[] slots = new Transform[4];
        private readonly BoxCollider[] half = new BoxCollider[4], seal = new BoxCollider[4];
        private readonly BoxCollider[] chests = new BoxCollider[4];
        private readonly Transform hard, ground, paper;
        private Transform layout;
        private int chestMask = -1;
        private readonly Transform visible;
        internal MeshRenderer Lamps { get; private set; }
        internal MeshRenderer Windows { get; private set; }
        internal MeshRenderer Interior { get; private set; }
        internal MeshRenderer Crossing { get; private set; }

        internal static Transform Child(Transform parent, string name, int layer = 0)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = layer;
            t.SetParent(parent, false);
            return t;
        }

        private MeshFilter Part(string name)
        {
            var go = Child(visible, name).gameObject;
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = library.Material;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return filter;
        }

        private static readonly int CradleId=Shader.PropertyToID("_MyriadCradle");
        private MeshRenderer quietBoards,quietCradle;

        // 静止的玩家屋保留实板。移屋用同尺承台在格心交接，托住随屋角色的脚下画面。
        // 承台略低于实板。桥叶向下收进梁架，两侧榫座仍停在原来接桥的位置。
        private void PrepareQuietBoards()
        {
            var plate=Part("UnderDeck");
            plate.sharedMesh=library.MeshFor("tower03_deck");
            plate.transform.localPosition=Vector3.down*.037f;
            quietBoards=plate.GetComponent<MeshRenderer>();
            quietBoards.shadowCastingMode=ShadowCastingMode.Off;

            var cradle=Part("TowerCradle");
            cradle.sharedMesh=library.TowerCradle();
            quietCradle=cradle.GetComponent<MeshRenderer>();
            quietCradle.shadowCastingMode=ShadowCastingMode.Off;
            if(property==null)property=new MaterialPropertyBlock();
            quietCradle.GetPropertyBlock(property);
            property.SetFloat(CradleId,1f);
            quietCradle.SetPropertyBlock(property);
            QuietBoards(false);
        }

        internal MeshRenderer QuietBoards(bool show)
        {
            if(quietBoards)quietBoards.enabled=show;
            if(quietCradle)quietCradle.enabled=show;
            return quietBoards;
        }

        private static BoxCollider Shape(Transform root, Vector3 center, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        internal MyriadHouse(Transform parent, MyriadKits assets, MyriadDeck deck, int id,
            string front, string variant, Vector3 at, int paperLayer)
        {
            Deck=deck; Id=id; Front=front; library=assets;
            Root=Child(parent, deck+"_"+id.ToString("D2")+"_"+front);
            visible=Child(Root,"Visual");
            var colliderRoot=Child(parent,"Collision_"+deck+"_"+id);
            Root.position=colliderRoot.position=Position=at;
            Body=colliderRoot.gameObject.AddComponent<Rigidbody>();
            Body.useGravity=false;
            Body.isKinematic=true;
            Body.interpolation=RigidbodyInterpolation.None;
            hard=Child(colliderRoot,"Frame",6);
            ground=Child(colliderRoot,"Walk",7);
            paper=Child(colliderRoot,"Paper",paperLayer);
            floor=Part("Interior");shell=Part("Windows");lights=Part("Lamps");
            bridges=Part("Bridge");shutter=Part("Door");boxes=Part("Cabinets");
            Lamps=lights.GetComponent<MeshRenderer>();
            Windows=shell.GetComponent<MeshRenderer>();
            Interior=floor.GetComponent<MeshRenderer>();
            Crossing=bridges.GetComponent<MeshRenderer>();
            Lamps.shadowCastingMode=ShadowCastingMode.Off;
            // 用灯心和门楼的梁柱位置判断遮挡。只标记本屋的对应渲染器，不改变共享材质。
            var cover=Shader.PropertyToID("_MyriadCover");
            if(property==null)property=new MaterialPropertyBlock();
            Lamps.GetPropertyBlock(property);
            property.SetFloat(cover,RailLamps?1f:2f);
            Lamps.SetPropertyBlock(property);
            // 支撑灯笼的挑杆与钩在墙壳，灯纸在另一张合批网格。两者共用同一盏灯的视线。
            Windows.GetPropertyBlock(property);
            property.SetFloat(cover,RailLamps?4f:5f);
            Windows.SetPropertyBlock(property);
            // 屋顶独立物件按整件退让。编号与 MyriadSurface.assemblyFade 一致。
            int group=front=="roof08"?3:front=="roof02"?6:front=="roof11"?7:front=="roof07"?8:0;
            if(group!=0){
                Interior.GetPropertyBlock(property);
                property.SetFloat(cover,group);
                Interior.SetPropertyBlock(property);
            }
            SetKit(variant);
            if(deck==MyriadDeck.Tower)PrepareQuietBoards();
            if(front=="hall36" || front=="hall37")
            {
                // 下落时只在天井的地板让出看清玩家和绳结的范围。保留同块内的灯光和动效。
                if(property==null)property=new MaterialPropertyBlock();
                Interior.GetPropertyBlock(property);
                property.SetFloat("ViewRange",1.6f);
                Interior.SetPropertyBlock(property);
            }
            for(int i=0; i<4; ++i)
            {
                if ((kit.Chests & (1<<i))!=0)
                {
                    var slot=slots[i]=Child(Root,"Chest"+i);
                    float x=InsetChests?3.91f:8.15f;
                    var pt=new Vector3(i==0||i==2 ? -x:x,0f,i==0||i==3 ? -7.95f:7.95f);
                    slot.localPosition=pt;
                    slot.gameObject.SetActive(false);
                    var shape=chests[i]=Shape(hard,pt+Vector3.up*.43f,new Vector3(1.1f,.86f,.85f));
                    shape.enabled=false;
                }
                var axis=Quaternion.Euler(0,i*90,0);
                float width=LaneHalf*2, height=GateHeight;
                half[i]=Shape(ground,axis*new Vector3(0,-.125f,11),i%2==0?new Vector3(width,.25f,2):new Vector3(2,.25f,width));
                seal[i]=Shape(hard,axis*new Vector3(0,height*.5f,9.8f),
                    i%2==0?new Vector3(width,height,.4f):new Vector3(.4f,height,width));
            }
            Doors=-1;
            Link(0);
        }

        // 仅六间翻面屋持有两组索引。相同的实体始终启用，差异部分在轴停的那一帧交接。
        private sealed class FlipFace
        {
            internal MyriadKits.Kit Kit;
            internal BoxCollider[] Hits;
            internal readonly List<BoxCollider> Unique=new List<BoxCollider>();
        }

        private FlipFace shownFace, otherFace;

        internal void PrepareFlip(string back)
        {
            if(shownFace!=null || Deck!=MyriadDeck.Gallery || Id<24 || Id>=30)return;
            var next=library.Get(back);
            // 倾斜的桥叶由独立轴承持有，若日后翻面屋也有桥叶，仍走完整装配路径。
            foreach(var part in kit.Shapes)if(part.Kind>2)return;
            foreach(var part in next.Shapes)if(part.Kind>2)return;
            var front=new FlipFace{Kit=kit,Hits=frameHits};
            var reverse=new FlipFace{Kit=next,Hits=new BoxCollider[next.Shapes.Length]};
            var taken=new bool[kit.Shapes.Length];
            var stone=layout.Find("Frame");
            var deck=layout.Find("Deck");
            var shade=layout.Find("Paper");
            for(int i=0;i<next.Shapes.Length;i++)
            {
                var s=next.Shapes[i];
                // 两面形体顺序不同。逐个精确匹配，同位置的多个实例也保持一对一。
                for(int j=0;j<kit.Shapes.Length;j++)
                {
                    var old=kit.Shapes[j];
                    if(taken[j] || s.Kind!=old.Kind || !s.Center.Equals(old.Center) || !s.Size.Equals(old.Size))continue;
                    reverse.Hits[i]=frameHits[j];
                    taken[j]=true;
                    break;
                }
                if(reverse.Hits[i])continue;
                var hit=Shape(s.Kind==1?deck:s.Kind==2?shade:stone,s.Center,s.Size);
                hit.enabled=false;
                reverse.Hits[i]=hit;
                reverse.Unique.Add(hit);
            }
            for(int j=0;j<taken.Length;j++)if(!taken[j])front.Unique.Add(frameHits[j]);
            shownFace=front;
            otherFace=reverse;
        }

        internal void SetKit(string key)
        {
            var next=library.Get(key);
            if(kit==next)return;
            if(otherFace!=null && next==otherFace.Kit)
            {
                foreach(var hit in shownFace.Unique)hit.enabled=false;
                foreach(var hit in otherFace.Unique)hit.enabled=true;
                var old=shownFace;
                shownFace=otherFace;
                otherFace=old;
                kit=next;
                frameHits=shownFace.Hits;
            }
            else InstallLayout(next);
            floor.sharedMesh=library.Interior(kit);
            if (Deck==MyriadDeck.Tower)
            {
                towerFloor=floor.sharedMesh;
                towerSpan=library.TowerSpan(kit);
            }
            if (Deck==MyriadDeck.Well)
            {
                var shade=library.WellShade(kit);
                if (shade && !wellShade)
                {
                    wellShade=Part("WellShade");
                    shadeCaster=wellShade.GetComponent<MeshRenderer>();
                    shadeCaster.enabled=false;
                    shadeCaster.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                    shadeCaster.receiveShadows=false;
                }
                if (wellShade)
                {
                    wellShade.sharedMesh=shade;
                    if (!shade) UseLowerShadow(false);
                }
            }
            shell.sharedMesh=library.MeshFor(key+"_structure");
            lights.sharedMesh=library.MeshFor(key+"_lights");
            RefreshCast();
        }

        private void InstallLayout(MyriadKits.Kit next)
        {
            shownFace=otherFace=null;
            if(layout)
            {
                layout.gameObject.SetActive(false);
                Object.Destroy(layout.gameObject);
            }
            kit=next;
            layout=Child(Body.transform,"Layout");
            var stone=Child(layout,"Frame",hard.gameObject.layer);
            var deck=Child(layout,"Deck",ground.gameObject.layer);
            var shade=Child(layout,"Paper",paper.gameObject.layer);
            frameHits=new BoxCollider[kit.Shapes.Length];
            int current=0;
            foreach(var s in kit.Shapes)
            {
                var hit=Shape(s.Kind==1?deck:s.Kind==2?shade:stone,s.Center,s.Size);
                frameHits[current++]=hit;
                // FowBlock 挡角色胶囊和视野，官方子弹射线不含此层。实体纸窗封住低窗台上方的缺口。
                if(s.Kind==3)
                {
                    // 吊桥叶片的碰撞也按铰链方向倾斜。
                    hit.enabled=false;
                    var leaf=Child(layout,"Bascule",6);
                    leaf.localPosition=s.Center;
                    leaf.localRotation=Quaternion.Euler(-Mathf.Sign(s.Center.z)*28.865f,0,0);
                    Shape(leaf,Vector3.zero,s.Size);
                }
            }
            if(kit.Key=="roof09")HangQuilts();
        }

        // 晾架原有的 Wall 挡弹，不在官方 AI 的视野掩码内。被面只补普通视线，
        // 避开纸窗用的 FowBlock，防止误记穿纸。与 Layout 一同换面、搬运和回收。
        private void HangQuilts()
        {
            int layer=LayerMask.NameToLayer("FowDontBlockThermal");
            var masks=Duckov.Utilities.GameplayDataSettings.Layers;
            if(layer<0 || (masks.fowBlockLayers.value & (1<<layer))==0 ||
                ((masks.wallLayerMask.value | masks.blockBulletLayers.value) & (1<<layer))!=0)
                throw new InvalidOperationException("Myriad quilt visibility layer");
            var cloth=Child(layout,"Quilts",layer);
            foreach(var rack in kit.Shapes)
            {
                if(rack.Kind!=0 || rack.Size!=new Vector3(1f,2.2f,9f))continue;
                // 与 myriad_other_floors.py 的 drying 一致。布间留 22.5 厘米，底边离地 39.1 厘米。
                for(int i=-1;i<=1;i++)
                    Shape(cloth,new Vector3(rack.Center.x,1.359f,rack.Center.z+2.677f*i),new Vector3(.207f,1.936f,2.452f));
            }
        }

        internal void Join(int side,bool open)
        {
            if(!open && join!=side || open && join==side)return;
            if(join!=0 && open)Join(join,false);
            join=open?side:0;
            int idx=side==1?0:side==2?1:side==4?2:3;
            float width=WidthAt(side)*2;
            half[idx].size=idx%2==0?new Vector3(width,.25f,2):new Vector3(2,.25f,width);
            for(int i=0;i<kit.Shapes.Length;i++)
            {
                var shape=kit.Shapes[i];
                var c=shape.Center;
                float axis=side==1?c.z:side==2?c.x:side==4?-c.z:-c.x;
                float tangent=idx%2==0?c.x:c.z;
                if(shape.Kind!=1 && axis>=9.45f && Mathf.Abs(tangent)<9.61f && c.y<2.98f)
                    frameHits[i].enabled=!open;
            }
            raise=open?Time.time:-1;
            RenderJoin(side,open?.001f:0);
            RefreshCast();
        }

        internal void LiftWall()
        {
            if(join==0 || raise<0)return;
            float t=Mathf.Clamp01((Time.time-raise)/1.37f);
            RenderJoin(join,t);
            if(t>=1)raise=-1;
        }

        private void RenderJoin(int side,float amount)
        {
            var u=side==1?Vector2.up:side==2?Vector2.right:side==4?Vector2.down:Vector2.left;
            if(property==null)property=new MaterialPropertyBlock();
            Windows.GetPropertyBlock(property);
            property.SetVector(JoinId,new Vector4(u.x,u.y,amount,0));
            Windows.SetPropertyBlock(property);
            var span=bridges.GetComponent<MeshRenderer>();
            span.GetPropertyBlock(property);
            property.SetVector(JoinId,new Vector4(u.x,u.y,amount>0?WidthAt(side)/LaneHalf:0,1));
            span.SetPropertyBlock(property);
            span.localBounds=amount>0?new Bounds(Vector3.zero,new Vector3(24.1f,1,24.1f)):
                (bridges.sharedMesh?bridges.sharedMesh.bounds:new Bounds(Vector3.zero,Vector3.one*24.1f));
        }

        internal void Link(int requested)
        {
            int open=requested&kit.Mask;
            if(open==Doors)return;
            Doors=open;
            int closed=kit.Mask&~open;
            if (towerSpan && open==kit.Mask)
            {
                floor.sharedMesh=towerSpan;
                bridges.sharedMesh=null;
            }
            else
            {
                if (towerFloor) floor.sharedMesh=towerFloor;
                bridges.sharedMesh=library.Bridge(Deck,open);
            }
            shutter.sharedMesh=ShutterFor(closed);
            RefreshCast();
            bridges.GetComponent<MeshRenderer>().ResetLocalBounds();
            for(int i=0;i<4;++i)
            {
                half[i].enabled=(open & (1<<i))!=0;
                seal[i].enabled=(closed & (1<<i))!=0;
            }
        }

        // 库存和交互使用四个独立标记，模型始终只有一份网格。
        internal void CheckChests()
        {
            int active=0;
            for(int i=0;i<4;++i)
                if(slots[i] && slots[i].gameObject.activeSelf)active|=1<<i;
            if(active==chestMask)return;
            chestMask=active;
            boxes.sharedMesh=active==0?null:library.MeshFor((InsetChests?"eaveChests":"chests")+active);
            RefreshCast();
            for(int i=0;i<4;++i)if(chests[i])chests[i].enabled=(active&(1<<i))!=0;
        }

        internal void Visible(bool show)
        {
            if(visible.gameObject.activeSelf!=show)visible.gameObject.SetActive(show);
        }

        internal void Relocate(Vector3 destination)
        {
            Root.position=destination;
            Body.position=destination;
            Position=destination;
        }
    }

    internal sealed partial class MyriadKits
    {
        internal Mesh RoomCast(Kit kit,int open,int chests,Mesh lower,Mesh bridge,Mesh shutter,Mesh boxes)
        {
            string name=kit.Key+"_cast_"+open+"_"+chests;
            if (assembled.TryGetValue(name,out var known)) return known;
            var pieces=new System.Collections.Generic.List<CombineInstance>(6);
            int vertices=0;
            void Add(Mesh piece)
            {
                if (!piece) return;
                pieces.Add(new CombineInstance { mesh=piece });
                vertices+=piece.vertexCount;
            }
            if (lower) Add(lower);
            else
            {
                Add(MeshFor(kit.Key+"_deck"));
                Add(MeshFor(kit.Key+"_structure"));
                if (meshes.TryGetValue(kit.Key+"_furniture",out var furniture)) Add(furniture);
            }
            Add(bridge);
            Add(shutter);
            Add(boxes);
            foreach (var part in pieces)
                if (!part.mesh.isReadable || part.mesh.subMeshCount!=1) return null;
            var cast=new Mesh { name=name };
            if (vertices>=65535) cast.indexFormat=IndexFormat.UInt32;
            assembled.Add(name,cast);
            cast.CombineMeshes(pieces.ToArray(),true,false);
            PrepareSunCast(cast);
            return cast;
        }

        private static Mesh TowerCradleSide(bool lower)
        {
            const int timber=0x674937, lacquer=0x593122, iron=0x57535B, rim=0x736A64, bronze=0x805B3E;
            const float railAxis=10.47f, post=7.68f, postAxis=9.75f;
            // 两向轨道错一层穿过转角。轨头在格子接缝前留隙，收拢的桥叶在轨道之上。
            float rail=lower?-3.49f:-2.64f;
            float sill=lower?-6.24f:-5.71f;
            var frame=new MyriadJoinery();
            frame.Rail(0,-.675f,9.72f,19.32f,.51f,.59f,timber);
            frame.Rail(0,-.661f,10.011f,19.32f,.112f,.122f,lacquer,26);
            frame.Rail(0,rail+.12f,9.66f,18.56f,.39f,.72f,timber);
            frame.Rail(0,sill,postAxis,18.76f,.44f,.71f,timber);
            frame.Rail(0,rail,railAxis,23.68f,.49f,.53f,iron,1);
            frame.Rail(0,rail+.213f,railAxis,23.62f,.121f,.71f,rim,1);
            frame.Rail(0,rail-.221f,railAxis,23.63f,.108f,.69f,iron,1);
            for(int side=-1;side<=1;side+=2)
            {
                frame.Rail(side*1.35f,-.475f,10.001f,.39f,.46f,.43f,lacquer,26);
                frame.Rail(side*1.35f,-.404f,10.15f,.421f,.183f,.185f,iron,1);
                frame.Rail(side*post,(sill-.45f)*.5f,postAxis,.61f,-.45f-sill+.23f,.61f,timber);
                frame.Rail(side*post,sill-.19f,postAxis,.76f,.36f,.79f,iron,1);
                frame.Rail(side*post,rail,10.09f,.73f,.39f,1.14f,iron,1);
                // 斜撑下端入柱脚，上端顶住内枕木。外箍扣住托座和轨末，避免把窄轨画成桥面。
                float rise=rail+.12f-sill;
                float angle=Mathf.Atan2(2f,rise)*Mathf.Rad2Deg*side;
                frame.Rail(side*(post-1f),(rail+.12f+sill)*.5f,postAxis,.46f,
                    Mathf.Sqrt(rise*rise+4f)+.16f,.43f,timber,3,0,angle);
                frame.Rail(side*(post+(side>0?.12f:-.19f)),rail,railAxis,.32f,.616f,.775f,bronze,1);
                frame.Rail(side*(side>0?11.38f:11.56f),rail,railAxis,.22f,.584f,.751f,bronze,1);
            }
            return frame.Complete("TowerCradleSide");
        }

        internal Mesh TowerCradle()
        {
            const string key="Myriad_Tower_Cradle";
            if(assembled.TryGetValue(key,out var cached))return cached;
            var upper=TowerCradleSide(false);
            var lower=TowerCradleSide(true);
            var bridge=Bridge(MyriadDeck.Tower,1);
            var hinge=new Vector3(0,-.156f,10.12f);
            var fold=Quaternion.Euler(81f,0,0);
            var offset=hinge-fold*hinge+Vector3.down*.18f;
            var parts=new CombineInstance[8];
            for(int side=0;side<4;++side)
            {
                var turn=Quaternion.Euler(0,90f*side,0);
                parts[side*2]=new CombineInstance{mesh=(side&1)==0?upper:lower,transform=Matrix4x4.Rotate(turn)};
                parts[side*2+1]=new CombineInstance{mesh=bridge,transform=Matrix4x4.TRS(turn*offset,turn*fold,Vector3.one)};
            }
            var mesh=new Mesh{name=key};
            mesh.CombineMeshes(parts);
            Object.Destroy(upper);
            Object.Destroy(lower);
            mesh.UploadMeshData(true);
            assembled.Add(key,mesh);
            return mesh;
        }
    }
}
