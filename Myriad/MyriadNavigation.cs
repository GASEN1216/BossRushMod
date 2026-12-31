using System;
using System.Collections.Generic;
using System.Reflection;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 每层一张 PointGraph。屋内按烘焙的无向边走，只有同层同高、两门都开且在世界里相邻才接桥。
    /// 单间换边排进 A* 的正常工作队列，物理和节点在一个工作项里变更。整批只用于装配和开关门。
    /// </summary>
    internal sealed class MyriadNavigation : IDisposable
    {
        private static readonly Vector2Int[] Step = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        private static readonly Vector3 Extent = new Vector3(MyriadGrid.Pitch, 4, MyriadGrid.Pitch);

        // 同一房型的局部数据只读，翻面后由装配端换一套数组。保留上次成功发布的引用以便整批退回。
        private struct Layout
        {
            internal Vector3 Position;
            internal Vector2Int Cell;
            internal int Doors;
            internal Vector2[] Walk;
            internal float[] Surface;
            internal int[] Edges, Ports;

            internal bool SameShape(Layout other)
            {
                return Walk == other.Walk && Surface == other.Surface && Edges == other.Edges && Ports == other.Ports;
            }

            internal Vector3 Point(int i) { return Position + new Vector3(Walk[i].x, Surface==null ? 0 : Surface[i], Walk[i].y); }
        }

        private sealed class Floor
        {
            internal PointGraph Graph;
            internal readonly Vector3 Origin;
            internal readonly List<Room> Rooms = new List<Room>(48);
            internal readonly Dictionary<Vector2Int,Room> Cells = new Dictionary<Vector2Int,Room>(48);
            internal readonly HashSet<Vector2Int> Planned = new HashSet<Vector2Int>();
            internal int Links;
            internal bool Dirty;
            internal Floor(Vector3 origin) { Origin = origin; }

            internal Vector2Int Cell(Vector3 at)
            {
                Vector3 delta = at - Origin;
                var cell = Vector2Int.RoundToInt(new Vector2(delta.x,delta.z) / MyriadGrid.Pitch);
                var error = delta - new Vector3(cell.x,0,cell.y) * MyriadGrid.Pitch;
                if (!(error.sqrMagnitude < .0001f)) throw new InvalidOperationException("Myriad floor or cell mismatch: " + at);
                return cell;
            }
        }

        private sealed class Room
        {
            internal readonly Floor Layer;
            internal readonly MyriadHouse Home;
            internal readonly Room[] Neighbor = new Room[4];
            internal Layout Published, Next;
            internal PointNode[] Nodes;
            internal Pathfinding.Connection[][] Indoor;

            internal Room(Floor layer, MyriadHouse home) { Layer = layer; Home = home; }
            internal PointNode Port(int d) { return Nodes[Next.Ports[d]]; }

            internal void Read()
            {
                var at = Home.Position;
                Next = new Layout { Position=at, Cell=Layer.Cell(at), Doors=Home.Doors,
                    Walk=Home.Walk, Surface=Home.Surface, Ports=Home.Ports, Edges=Home.Edges };
                if (!Layer.Planned.Add(Next.Cell)) throw new InvalidOperationException("Two Myriad rooms at "+at);
                if ((uint)Next.Doors > 15 || Next.Ports == null || Next.Ports.Length != 4 ||
                    Next.Walk == null || Next.Walk.Length == 0 || Next.Edges == null || (Next.Edges.Length & 1) != 0)
                    throw new InvalidOperationException("Missing Myriad navigation data "+Home.Deck+"/"+Home.Id);
                for (int d=0; d<4; ++d)
                {
                    int index=Next.Ports[d];
                    if (index == -1 && (Next.Doors & (1 << d)) == 0) continue;
                    if ((uint)index >= Next.Walk.Length || (Next.Walk[index] - (Vector2)Step[d]*10.5f).sqrMagnitude > .01f)
                        throw new InvalidOperationException("Bad Myriad port "+Home.Deck+"/"+Home.Id+"/"+d);
                }
                if (Next.SameShape(Published)) return;
                for (int i=0; i<Next.Walk.Length; ++i)
                {
                    Vector2 p=Next.Walk[i];
                    if (!(Mathf.Abs(p.x)<12 && Mathf.Abs(p.y)<12) ||
                        Next.Surface!=null && !(Mathf.Abs(Next.Surface[i])<6))
                        throw new InvalidOperationException("Myriad point outside cell "+Home.Id);
                }
                for (int i=0; i<Next.Edges.Length; i+=2)
                {
                    int a=Next.Edges[i], b=Next.Edges[i+1];
                    if ((uint)a>=Next.Walk.Length || (uint)b>=Next.Walk.Length || a==b)
                        throw new InvalidOperationException("Bad Myriad navigation edge "+Home.Id);
                }
            }

            internal void Create()
            {
                Nodes = new PointNode[Next.Walk.Length];
                for (int i=0; i<Nodes.Length; ++i) Nodes[i]=Layer.Graph.AddNode((Int3)Next.Point(i));
                for (int i=0; i<Next.Edges.Length; i+=2)
                    Link(Nodes[Next.Edges[i]],Nodes[Next.Edges[i+1]]);
                // 此刻仅有双向屋内边，尚未搭桥。只记数组身份，翻面和回滚均随 Create 重建。
                Indoor=new Pathfinding.Connection[Nodes.Length][];
                for (int i=0; i<Nodes.Length; ++i) Indoor[i]=Nodes[i].connections;
                // 门点每次都核验实际连接，包括断桥后重新接回同一邻居的情况。
                for (int d=0; d<4; ++d)
                    if (Next.Ports[d]>=0)
                    {
                        Indoor[Next.Ports[d]]=null;
                        Port(d).Walkable=false;
                    }
            }

            internal void Shift()
            {
                for (int i=0; i<Nodes.Length; ++i) Nodes[i].position=(Int3)Next.Point(i);
            }

            internal void Detach()
            {
                for (int d=0; d<4; ++d)
                {
                    Room other=Neighbor[d];
                    if (other==null) continue;
                    int back=(d+2)%4;
                    // 批量翻面时 Next 可能已经指向新门，拆边必须用旧面的节点。
                    var a=Nodes[Published.Ports[d]];
                    var b=other.Nodes[other.Published.Ports[back]];
                    GraphNode.Disconnect(a,b);
                    a.Walkable=b.Walkable=false;
                    Neighbor[d]=other.Neighbor[back]=null;
                    --Layer.Links;
                }
            }

            internal void Attach()
            {
                for (int d=0; d<4; ++d)
                {
                    Room other;
                    if ((Next.Doors & (1<<d))==0 || Neighbor[d]!=null ||
                        !Layer.Cells.TryGetValue(Next.Cell+Step[d],out other)) continue;
                    int back=(d+2)%4;
                    if ((other.Next.Doors & (1<<back))==0) continue;
                    if (other.Neighbor[back]!=null) throw new InvalidOperationException("Occupied Myriad port");
                    PointNode a=Port(d), b=other.Port(back);
                    a.Walkable=b.Walkable=true;
                    Link(a,b);
                    Neighbor[d]=other;
                    other.Neighbor[back]=this;
                    ++Layer.Links;
                }
            }
        }

        private readonly Floor[] layers=new Floor[4];
        private readonly Room[,] homes=new Room[4,48];
        private readonly Action<IWorkItemContext> dispatch;
        private AstarPath owner;
        private Room pending;
        internal Func<MyriadHouse,Vector3,bool> CanPublish;
        // 同一只单调钟，写入顺序与总计时一致。无回调、无逐帧分配，保留所有等待和抢占。
        internal struct PublishTrace
        {
            internal long Start,Checked,Moved,Settled,Detached,Shifted,Attached,Marked,Filled;
        }
        internal PublishTrace LastTrace;
        internal double LastPublishMs { get; private set; }
        internal int LocalRebuilds { get; private set; }
        internal int FullRebuilds { get; private set; }
        internal int LastDirtyBlocks { get; private set; }
        internal int LastTotalBlocks { get; private set; }
        private Action<MyriadHouse,Vector3> relocate;
        private Exception fault;
        private bool built, disposed, broken;

        // 与 MyriadSounds 一样，只让 Mono 准备托管方法，不调用入口或保存函数指针。
        internal static void PrimeMethods(Type type, params string[] names)
        {
            const BindingFlags flags=BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic|
                BindingFlags.Instance|BindingFlags.Static;
            try
            {
                foreach (var name in names)
                {
                    var method=type.GetMethod(name,flags);
                    if (method!=null && !method.ContainsGenericParameters) method.MethodHandle.GetFunctionPointer();
                }
            }
            catch (Exception error) { Debug.LogWarning("[Myriad] Move code preparation "+type.Name+": "+error.Message); }
        }

        internal static void PrimeRemove<TKey,TValue>(Dictionary<TKey,TValue> cells)
        {
            // 当前宿主有两个 Remove 重载，直接绑定实际使用的那个，不改字典。
            try
            {
                Func<TKey,bool> remove=cells.Remove;
                remove.Method.MethodHandle.GetFunctionPointer();
            }
            catch (Exception error) { Debug.LogWarning("[Myriad] Cell removal preparation: "+error.Message); }
        }

        internal static void PrimeMove()
        {
            PrimeMethods(typeof(MyriadNavigation),nameof(Queue),nameof(MoveOne),nameof(MarkMove),nameof(MarkFloor),
                nameof(MarkLocal),nameof(MarkBlocks),nameof(PopCount),nameof(ChangesSlab),nameof(ShrinkBytes));
            PrimeMethods(typeof(Room),nameof(Room.Detach),nameof(Room.Shift));
            if (!KnownSlab) return;
            // 初装已经实际接过桥，拆桥要等到第一次换边。
            PrimeMethods(typeof(GraphNode),nameof(GraphNode.Disconnect),nameof(GraphNode.SetConnectivityDirty));
            PrimeMethods(typeof(PointNode),nameof(PointNode.RemovePartialConnection));
            PrimeMethods(typeof(MyriadNavigation),nameof(ReadNativeBlocks),nameof(FitsNativeRemoval),nameof(FitsReusedSlabs));
        }

        internal MyriadNavigation(MyriadHouse[] houses)
        {
            if (houses==null) throw new ArgumentNullException(nameof(houses));
            dispatch=MoveOne;
            foreach (var home in houses)
            {
                if (home==null) continue;
                int d=(int)home.Deck;
                if ((uint)d>=4 || (uint)home.Id>=(d==3?16u:48u) || homes[d,home.Id]!=null)
                    throw new ArgumentException("Invalid Myriad room id");
                var layer=layers[d] ?? (layers[d]=new Floor(home.Position));
                var room=new Room(layer,home);
                homes[d,home.Id]=room;
                layer.Rooms.Add(room);
            }
            for (int i=0; i<layers.Length; ++i)
            {
                if (layers[i]==null) throw new ArgumentException("Missing Myriad deck "+i);
                for (int j=0; j<i; ++j)
                    if (Mathf.Abs(layers[i].Origin.y-layers[j].Origin.y)<11.99f)
                        throw new ArgumentException("Myriad decks too close");
            }
        }

        internal bool Ready
        {
            get
            {
                if (fault!=null)
                {
                    var error=fault;
                    fault=null;
                    throw new InvalidOperationException("Myriad navigation update failed",error);
                }
                return built && !disposed && !broken && pending==null && owner && owner==AstarPath.active && !owner.isScanning;
            }
        }

        // 仅在鼓楼反打已越过普通队列的提前量时使用。先让这一层之前的请求完成或取消，
        // 才能把新镜头中必须一起到位的几间合并发布。主楼常规换边保持异步。
        internal bool PrepareTower()
        {
            if(pending!=null && pending.Home.Deck==MyriadDeck.Tower && !disposed && owner &&
                owner==AstarPath.active && !owner.isScanning)owner.FlushWorkItems();
            return Ready;
        }

        private static void Link(PointNode a, PointNode b)
        {
            GraphNode.Connect(a,b,(uint)(a.position-b.position).costMagnitude);
        }

        internal void Build()
        {
            if (owner || disposed) throw new InvalidOperationException("Myriad navigation already initialized");
            owner=AstarPath.active;
            if (!owner || owner.data==null || owner.isScanning) throw new InvalidOperationException("A* not ready");
            try
            {
                Plan();
                for (int i=0; i<layers.Length; ++i)
                {
                    var layer=layers[i];
                    var graph=layer.Graph=owner.data.AddGraph<PointGraph>();
                    if (graph.graphIndex>=32) throw new InvalidOperationException("No free A* graph mask");
                    graph.name="BossRush_Myriad_"+(MyriadDeck)i;
                    graph.maxDistance=-1;
                    graph.raycast=false;
                    // 本机 PointGraph 在此设置下直接遍历 nodes[0..nodeCount)。移位后不存在旧位置的 KD 索引。
                    graph.optimizeForSparseGraph=false;
                    graph.nearestNodeDistanceMode=PointGraph.NodeDistanceMode.Node;
                }
                CommitBatch();
                PrimeRemove(layers[0].Cells);
                CheckBuiltBlocks();
                built=true;
            }
            catch { Dispose(); throw; }
        }

        private void Plan()
        {
            foreach (var layer in layers)
            {
                layer.Planned.Clear();
                layer.Dirty=false;
                foreach (var r in layer.Rooms)
                {
                    r.Read();
                    if (!r.Next.SameShape(r.Published) || r.Next.Cell!=r.Published.Cell || r.Next.Doors!=r.Published.Doors)
                        layer.Dirty=true;
                }
            }
        }

        internal void Refresh()
        {
            if (!Ready) throw new InvalidOperationException("Myriad navigation busy");
            try { Plan(); }
            catch
            {
                foreach (var layer in layers) foreach (var r in layer.Rooms) r.Next=r.Published;
                throw;
            }
            foreach (var layer in layers)
                if (layer.Dirty) { CommitBatch(); break; }
        }

        private void CommitBatch()
        {
            owner.AddWorkItem(WriteBatch);
            owner.FlushWorkItems();
            if (fault==null) return;
            var error=fault;
            fault=null;
            throw new InvalidOperationException("Cannot publish Myriad navigation",error);
        }

        // 全批、未知版本和超出暂存容量的图都交给 A* 整层重算，包含无门的局部区块。
        private static void MarkFloor(Floor layer)
        {
            var graph=layer.Graph;
            for (int i=0; i<graph.nodeCount; ++i) graph.nodes[i].SetConnectivityDirty();
        }

        // 仅在已核对的本机版本解释公开 Flags。区块编号在原生连通域重算时更新。
        // 断、接桥会自动标记两端，所以改过的边只连两个已脏区块或新开放的点（旧编号 0）。
        // 据此，从现有连接读取的每个未脏区块的旧邻接仍完整。只读，不保存跨工作项的编号。
        private static readonly bool KnownHierarchy=typeof(GraphNode).Module.ModuleVersionId==
            new Guid("3bcd6900-af5c-455b-a2ba-6e66a8c0ac6b");
        // 两个依赖共同决定 SlabAllocator 的容量档与底层字节数组的扩容策略。
        private static readonly bool KnownSlab=KnownHierarchy && KnownSlabDependencies();
        private static bool KnownSlabDependencies()
        {
            try
            {
                return Type.GetType("Unity.Collections.CollectionHelper, Unity.Collections",false)?.Module.ModuleVersionId==
                        new Guid("08fca49f-d4b1-40c6-8ec0-f12c48941bf5") &&
                    Type.GetType("Unity.Mathematics.math, Unity.Mathematics",false)?.Module.ModuleVersionId==
                        new Guid("b292f980-f201-4578-b0dd-79ec44fcb690");
            }
            catch { return false; }
        }

        private const uint BlockMask=0x3fffeu, DirtyBit=0x40000u;
        private readonly byte[] slots=new byte[4096];
        private readonly PointNode[] samples=new PointNode[64];
        private readonly PointNode[] edgeSources=new PointNode[4096];
        private readonly int[] sizes=new int[64];
        private readonly ulong[] adjacent=new ulong[64];

        private static int PopCount(ulong mask)
        {
            int count=0;
            while (mask!=0) { mask&=mask-1; ++count; }
            return count;
        }

        // RemoveHierarchicalNode 遍历的是旧内存上的 span。删邻区回边若使其长度从
        // 2^k+1 降到 2^k，SlabAllocator.Realloc 可更换整块内存，遍历中的 span 会失效。
        // 一次可能丢掉多条回边，逐一检查所有经过的容量分界。1 和 0 使用同一档。
        private static int ShrinkBytes(ulong before, ulong remaining)
        {
            int bytes=0, after=PopCount(remaining);
            for (int n=PopCount(before)-1; n>0 && n>=after; --n)
                if ((n & (n-1))==0) bytes+=(1+n)*sizeof(int); // 一个 uint 头和 n 个区块号
            return bytes;
        }

        private static bool ChangesSlab(ulong before, ulong remaining)
        {
            return ShrinkBytes(before,remaining)!=0;
        }

        // 层级图公开了旧邻接表；当前版本的子节点表和脏位表只在图内可见。
        // 只缓存字段描述。Grow 会替换这两张托管表，每次都在同一把 A* 读锁内重新取引用。
        private static class BlockFields
        {
            private const BindingFlags Member=BindingFlags.Instance|BindingFlags.NonPublic;
            internal static readonly FieldInfo Graph=typeof(AstarPath).GetField("hierarchicalGraph",Member);
            internal static readonly FieldInfo Children=typeof(HierarchicalGraph).GetField("children",Member);
            internal static readonly FieldInfo Dirty=typeof(HierarchicalGraph).GetField("dirty",Member);
        }

        // 首批装图已经提交。此处不在写入工作项内，先取整图读锁，再沿正常路径取层级图读锁。
        // 一次检查四层实际点归属和连通表，只报告当时余量。换边时仍须按当帧的表重新判断。
        private bool nativeReadFailed;
        private void CheckBuiltBlocks()
        {
            if (!KnownSlab || owner.isScanning || owner.IsAnyWorkItemInProgress) return;
            int checkedLayers=0, blocks=0, free=int.MaxValue;
            try
            {
                var graph=owner.LockGraphDataForReading();
                try
                {
                    graph.dependency.Complete();
                    foreach (var layer in layers)
                    {
                        if (!ReadNativeBlocks(layer,out int count,out _,out int headroom,true)) continue;
                        ++checkedLayers;
                        blocks+=count;
                        free=Math.Min(free,headroom);
                    }
                }
                finally
                {
                    graph.UnlockAfter(default(Unity.Jobs.JobHandle));
                    Array.Clear(samples,0,samples.Length);
                }
                Debug.Log("[Myriad] NAV_READY checked="+checkedLayers+"/"+layers.Length+" blocks="+blocks+
                    " slabHeadroom="+(checkedLayers==0 ? -1 : free));
            }
            catch (Exception error)
            {
                nativeReadFailed=true;
                Debug.LogWarning("[Myriad] Navigation block read unavailable, using whole floors: "+error);
            }
        }

        private bool ReadNativeBlocks(Floor layer, out int count, out ulong dirty, out int headroom, bool initial=false)
        {
            count=headroom=0;
            dirty=0;
            if (nativeReadFailed) return false;
            int nodes=0;
            foreach (var room in layer.Rooms) nodes+=room.Nodes.Length;
            if (nodes!=layer.Graph.nodeCount) return false;
            var data=owner.GetNavmeshBorderData(out var read);
            try
            {
                read.dependency.Complete();
                var hierarchy=BlockFields.Graph?.GetValue(owner) as HierarchicalGraph;
                if (hierarchy==null) return false;
                var children=BlockFields.Children?.GetValue(hierarchy) as List<GraphNode>[];
                var marks=BlockFields.Dirty?.GetValue(hierarchy) as byte[];
                var blocks=data.hierarhicalNodeData;
                var allocator=blocks.connectionAllocator;
                var indices=blocks.connectionAllocations;
                if (children==null || marks==null || !allocator.IsCreated || allocator.IsDebugAllocator ||
                    !indices.IsCreated || children.Length!=indices.Length || marks.Length!=children.Length ||
                    children.Length>slots.Length) return false;
                int used=allocator.ByteSize;
                if ((uint)used>(1u<<30) || (used&3)!=0) return false;
                // 本机分配器从 1024 字节起步，UnsafeList<byte>.SetCapacity 向上取 2 的幂。
                // 已用量的上取整是实际容量下界，空闲链表全部按未命中计算。
                int capacity=1024;
                while (capacity<used) capacity<<=1;
                headroom=capacity-used;

                // FindHierarchicalNodeChildren 只收同一 GraphIndex 的点。一个代表点即可辨认
                // 整个旧块。前序工作项已结清，当前桥的断、接尚未改写层级邻接与分组。
                Array.Clear(slots,0,children.Length);
                for (int id=1; id<children.Length; ++id)
                {
                    var group=children[id];
                    if (group==null || marks[id]>1) return false;
                    if (group.Count==0 || group[0].GraphIndex!=layer.Graph.graphIndex)
                    {
                        if (marks[id]!=0) return false;
                        continue;
                    }
                    var node=group[0] as PointNode;
                    if (node==null || node.Destroyed || ((node.Flags & BlockMask)>>1)!=id ||
                        ++count>=samples.Length) return false;
                    slots[id]=(byte)count;
                    samples[count]=node;
                    sizes[count]=group.Count;
                    adjacent[count]=0;
                    if (marks[id]==1) dirty|=1UL<<count;
                }
                if (count==0 || (initial ? dirty!=0 : dirty==0)) return false;

                // 旧表即将交给 RemoveHierarchicalNode，直接读这份表可包含已拆桥的回边。
                // -1 是空表，-2 是已释放的槽。先核头部、对齐和有效长度，再索引 span。
                for (int i=1; i<=count; ++i)
                {
                    int id=(int)((samples[i].Flags & BlockMask)>>1);
                    int index=indices[id];
                    if (index!=-1 && (index<4 || index>used-4 || (index&3)!=0)) return false;
                    var span=allocator.GetSpan(index);
                    if ((uint)span.Length>=count || (index!=-1 && span.Length>(used-index)/4)) return false;
                    ulong neighbors=0, bit=1UL<<i;
                    for (int j=0; j<span.Length; ++j)
                    {
                        int other=span[j];
                        if ((uint)other>=children.Length) return false;
                        int slot=slots[other];
                        if (slot==0 || slot==i || (neighbors & (1UL<<slot))!=0) return false;
                        neighbors|=1UL<<slot;
                        // 较小编号先登记期望的回边，读到另一端时一次核对全部较小编号。
                        if (slot>i) adjacent[slot]|=bit;
                    }
                    if ((neighbors & (bit-1))!=adjacent[i]) return false;
                    adjacent[i]=neighbors;
                }
                if (initial)
                {
                    // 装图后可行走的点都应有区号。逐块核对点数，校验完弃用本次暂存。
                    foreach (var room in layer.Rooms)
                        foreach (var node in room.Nodes)
                        {
                            if (node.Destroyed || node.GraphIndex!=layer.Graph.graphIndex) return false;
                            uint flags=node.Flags, id=(flags & BlockMask)>>1;
                            if ((flags & DirtyBit)!=0 || id>=children.Length || node.Walkable!=(id!=0)) return false;
                            if (id!=0 && (slots[id]==0 || --sizes[slots[id]]<0)) return false;
                        }
                    for (int i=1; i<=count; ++i) if (sizes[i]!=0) return false;
                }
                return true;
            }
            finally { read.UnlockAfter(default(Unity.Jobs.JobHandle)); }
        }

        private bool FitsNativeRemoval(int count, ulong dirty, int headroom, out ulong removed)
        {
            // RemoveHierarchicalNode 只在顶层递归一次。递归拆下的小区块不会再带走下一圈。
            removed=dirty;
            for (int i=1; i<=count; ++i)
                if (sizes[i]<128 && (adjacent[i] & dirty)!=0) removed|=1UL<<i;

            int bytes=0;
            for (int i=1; i<=count; ++i)
            {
                // 初始脏区块会被跳过。其余区块（包括尚未轮到的小邻区）都可能先丢多条回边。
                if ((dirty & (1UL<<i))!=0 || (adjacent[i] & removed)==0) continue;
                bytes+=ShrinkBytes(adjacent[i],adjacent[i] & ~removed);
            }
            if (bytes<=headroom) return true;
            return FitsReusedSlabs(count,dirty,removed,headroom,bytes);
        }

        private bool FitsReusedSlabs(int count, ulong dirty, ulong removed, int headroom, int bytes)
        {
            // 仅在尾部余量不够时再取一次读锁。整个 MoveOne 仍持有图写锁，期间没有
            // 其他工作项或层级重算。原生分配器、span 和数组引用都不带出读锁。
            const int limit=8192;
            var data=owner.GetNavmeshBorderData(out var read);
            try
            {
                read.dependency.Complete();
                var source=data.hierarhicalNodeData.connectionAllocator;
                if (!source.IsCreated || source.IsDebugAllocator) return false;
                int used=source.ByteSize;
                if ((uint)used>limit || used+bytes>limit) return false;
                int capacity=1024;
                while (capacity<used) capacity<<=1;
                if (capacity-used!=headroom) return false;

                // 已核版本的 CopyTo 深拷贝已用字节和 13 条空闲链，保留目标自己的分配句柄。
                // 一次容纳所有缩容需求。只消耗副本已有的空位，不计原生拆区还会释放的槽。
                var copy=new Pathfinding.Collections.SlabAllocator<int>(used+bytes,Unity.Collections.Allocator.Temp);
                try
                {
                    source.CopyTo(copy);
                    if (copy.ByteSize!=used) return false;
                    for (int i=1; i<=count; ++i)
                    {
                        if ((dirty & (1UL<<i))!=0 || (adjacent[i] & removed)==0) continue;
                        int after=PopCount(adjacent[i] & ~removed);
                        for (int n=PopCount(adjacent[i])-1; n>0 && n>=after; --n)
                            if ((n & (n-1))==0) copy.Allocate(n);
                    }
                    return copy.ByteSize<=capacity;
                }
                finally { copy.Dispose(); }
            }
            finally { read.UnlockAfter(default(Unity.Jobs.JobHandle)); }
        }

        private bool MarkLocal(Floor layer)
        {
            int nodes=layer.Graph.nodeCount;
            if ((uint)nodes>edgeSources.Length) return false;
            if (KnownSlab)
            {
                if (!ReadNativeBlocks(layer,out int count,out ulong dirty,out int headroom)) return false;
                return MarkBlocks(count,dirty,headroom);
            }
            // 只识别 A*、无法确认 Unity 分配器时，沿用逐点还原与完整缩容闭包。
            try { return MarkFromPoints(layer,nodes); }
            finally { Array.Clear(edgeSources,0,edgeSources.Length); }
        }

        private bool MarkFromPoints(Floor layer, int nodes)
        {
            int count=0, seen=0, sourceCount=0;
            ulong dirty=0;
            Array.Clear(slots,0,slots.Length);
            foreach (var room in layer.Rooms)
            {
                var points=room.Nodes;
                var indoor=room.Indoor;
                if (points.Length>nodes-seen || indoor.Length!=points.Length) return false;
                seen+=points.Length;
                int start=sourceCount;
                ulong groups=0;
                for (int i=0; i<points.Length; ++i)
                {
                    var node=points[i];
                    uint flags=node.Flags;
                    uint id=(flags & BlockMask)>>1;
                    if (id==0) continue;
                    if (id>=slots.Length) return false;
                    int block=slots[id];
                    if (block==0)
                    {
                        if (++count>=samples.Length) return false;
                        block=slots[id]=(byte)count;
                        samples[block]=node;
                        sizes[block]=0;
                        adjacent[block]=0;
                    }
                    ++sizes[block];
                    ulong bit=1UL<<block;
                    groups|=bit;
                    if ((flags & DirtyBit)!=0) dirty|=bit;
                    // 已核对的 PointNode 增删邻点会换数组，改边代价不改变邻点身份。
                    if (node.connections!=indoor[i]) edgeSources[sourceCount++]=node;
                }
                // 同区屋没换数组的点只连本屋同区或编号 0 的点。跨区屋仍逐边读实际连接。
                if (groups!=0 && (groups & (groups-1))!=0)
                {
                    Array.Copy(points,0,edgeSources,start,points.Length);
                    sourceCount=start+points.Length;
                }
            }
            if (seen!=nodes || count==0 || dirty==0) return false;
            for (int i=0; i<sourceCount; ++i)
            {
                var node=edgeSources[i];
                uint id=(node.Flags & BlockMask)>>1;
                var edges=node.connections;
                if (id==0 || edges==null) continue;
                int block=slots[id];
                ulong neighbors=adjacent[block];
                for (int j=0; j<edges.Length; ++j)
                {
                    uint other=(edges[j].node.Flags & BlockMask)>>1;
                    if (other==id || other==0) continue;
                    if (other>=slots.Length || slots[other]==0) return false;
                    neighbors|=1UL<<slots[other];
                }
                adjacent[block]=neighbors;
            }
            return MarkBlocks(count,dirty,0);
        }

        private bool MarkBlocks(int count, ulong dirty, int headroom)
        {
            // 原生一圈的最坏分配仍不会移动底层字节数组时，无需人为扩大重算范围。
            if (KnownSlab && FitsNativeRemoval(count,dirty,headroom,out var removed))
            {
                LastTotalBlocks=count;
                LastDirtyBlocks=PopCount(removed);
                return true;
            }

            // 未能证明有足够空间时，显式标记所有递归邻区和可能缩容的邻区，直到外圈稳定。
            ulong previous;
            do
            {
                previous=dirty;
                for (int i=1; i<=count; ++i)
                {
                    if ((dirty & (1UL<<i))!=0 || (adjacent[i] & dirty)==0) continue;
                    if (sizes[i]<128 || ChangesSlab(adjacent[i],adjacent[i] & ~dirty))
                        dirty|=1UL<<i;
                }
            } while (previous!=dirty);

            for (int i=1; i<=count; ++i)
                if ((dirty & (1UL<<i))!=0) samples[i].SetConnectivityDirty();
            LastTotalBlocks=count;
            LastDirtyBlocks=PopCount(dirty);
            return true;
        }

        private void MarkMove(Room room)
        {
            LastDirtyBlocks=LastTotalBlocks=0;
            // 移位也会改变无桥区块的空间范围。新开门点由 Walkable 及 Connect 自动标记。
            foreach (var node in room.Nodes) node.SetConnectivityDirty();
            if (!KnownHierarchy || !MarkLocal(room.Layer)) MarkFloor(room.Layer);
            Array.Clear(samples,0,samples.Length);
        }

        private void WriteBatch(IWorkItemContext context)
        {
            if (disposed) return;
            try
            {
                // 全图首次填充不经过增量拆区与邻接重算。幕布内先建各层，再接上鼓楼入口的桥。
                // 两步在同一图写锁内，外部寻路只能读到最终图。未知版本、无鼓楼和回滚仍一次成图。
                var entrance = !built && KnownSlab ? homes[(int)MyriadDeck.Tower,0] : null;
                foreach (var layer in layers)
                {
                    if (!layer.Dirty) continue;
                    if (!built) { Rebuild(layer,context,entrance!=null && entrance.Layer==layer ? entrance : null); continue; }
                    foreach (var r in layer.Rooms) r.Detach();
                    layer.Cells.Clear();
                    foreach (var r in layer.Rooms)
                    {
                        if (!r.Next.SameShape(r.Published))
                        {
                            foreach (var node in r.Nodes) layer.Graph.RemoveNode(node);
                            r.Create();
                        }
                        else if (r.Next.Cell!=r.Published.Cell) r.Shift();
                        layer.Cells.Add(r.Next.Cell,r);
                    }
                    foreach (var r in layer.Rooms) r.Attach();
                    MarkFloor(layer);
                    context.SetGraphDirty(layer.Graph);
                }
                if (entrance!=null)
                {
                    var layer=entrance.Layer;
                    context.EnsureValidFloodFill();
                    int links=layer.Links;
                    layer.Cells.Add(entrance.Next.Cell,entrance);
                    entrance.Attach();
                    MarkMove(entrance);
                    context.DirtyBounds(new Bounds(entrance.Next.Position,Extent));
                    context.EnsureValidFloodFill();
                    int joined=0;
                    for (int d=0; d<4; ++d)
                    {
                        var other=entrance.Neighbor[d];
                        int back=(d+2)%4;
                        bool expected=(entrance.Next.Doors & (1<<d))!=0 &&
                            layer.Cells.TryGetValue(entrance.Next.Cell+Step[d],out var adjacentRoom) &&
                            (adjacentRoom.Next.Doors & (1<<back))!=0;
                        if (expected!=(other!=null) || other!=null &&
                            (other.Neighbor[back]!=entrance || !entrance.Port(d).Walkable ||
                             !other.Port(back).Walkable || entrance.Port(d).Area!=other.Port(back).Area))
                            throw new InvalidOperationException("Myriad tower entrance bridge incomplete");
                        if (other!=null) ++joined;
                    }
                    if (layer.Links!=links+joined) throw new InvalidOperationException("Myriad tower link count");
                    Debug.Log("[Myriad] NAV_ENTRANCE links="+joined+" blocks="+LastDirtyBlocks+"/"+LastTotalBlocks);
                }
                foreach (var layer in layers) foreach (var r in layer.Rooms) r.Published=r.Next;
            }
            catch (Exception ex)
            {
                fault=ex;
                if (!built) return;
                foreach (var layer in layers)
                    if (layer.Dirty) Rollback(layer,context);
            }
        }

        private static void Rebuild(Floor layer, IWorkItemContext context, Room entrance=null)
        {
            layer.Cells.Clear();
            layer.Links=0;
            var graph=layer.Graph;
            while (graph.nodeCount>0) graph.RemoveNode(graph.nodes[graph.nodeCount-1]);
            int count=0;
            foreach (var r in layer.Rooms) count+=r.Next.Walk.Length;
            graph.nodes=new PointNode[count];
            foreach (var r in layer.Rooms)
            {
                Array.Clear(r.Neighbor,0,4);
                if (r!=entrance) layer.Cells.Add(r.Next.Cell,r);
                r.Create();
            }
            foreach (var r in layer.Rooms)
                if (r!=entrance) r.Attach();
            graph.RebuildNodeLookup();
            if (graph.nodeCount!=count) throw new InvalidOperationException("Myriad node count mismatch");
            context.SetGraphDirty(graph);
        }

        private void Rollback(Floor layer, IWorkItemContext context)
        {
            try
            {
                foreach (var r in layer.Rooms) r.Next=r.Published;
                Rebuild(layer,context);
            }
            catch (Exception secondary)
            {
                broken=true;
                fault=new AggregateException(fault,secondary);
            }
        }

        internal bool Queue(MyriadHouse room, Vector3 to, Action<MyriadHouse,Vector3> move)
        {
            if (!Ready || room==null || move==null || (uint)room.Deck>=4 || (uint)room.Id>=48) return false;
            var r=homes[(int)room.Deck,room.Id];
            if (r==null || r.Home!=room || (r.Published.Position-room.Position).sqrMagnitude>.0001f ||
                r.Published.Doors!=room.Doors || r.Published.Walk!=room.Walk || r.Published.Edges!=room.Edges ||
                r.Published.Ports!=room.Ports || r.Published.Surface!=room.Surface) return false;
            var cell=r.Layer.Cell(to);
            if (r.Layer.Cells.ContainsKey(cell)) return false;
            r.Next=r.Published;
            r.Next.Position=to;
            r.Next.Cell=cell;
            pending=r;
            relocate=move;
            try { owner.AddWorkItem(dispatch); }
            catch { r.Next=r.Published; pending=null; relocate=null; throw; }
            return true;
        }

        private void MoveOne(IWorkItemContext context)
        {
            var r=pending;
            long timer=System.Diagnostics.Stopwatch.GetTimestamp();
            LastTrace.Start=timer;
            bool started=false, writing=false;
            try
            {
                if (disposed || r==null) return;
                if ((r.Published.Position-r.Home.Position).sqrMagnitude>.0001f || r.Published.Doors!=r.Home.Doors)
                    throw new InvalidOperationException("Stale Myriad navigation request");
                // 从排队到 A* 可写之间，玩家可能已经跑过半米。尚未触碰节点时可以无损取消。
                if(CanPublish!=null && !CanPublish(r.Home,r.Next.Position))
                {
                    r.Next=r.Published;
                    return;
                }
                started=true;
                LastTrace.Checked=System.Diagnostics.Stopwatch.GetTimestamp();
                relocate(r.Home,r.Next.Position);
                if ((r.Next.Position-r.Home.Position).sqrMagnitude>.0001f)
                    throw new InvalidOperationException("Myriad body did not move");
                LastTrace.Moved=System.Diagnostics.Stopwatch.GetTimestamp();
                // 原生分配器由所有图共享。先结清排在我们之前的改动，再独立重算本次移位，
                // 防止后续工作项或离网连接刷新在同一轮拆区中耗用我们核算的空间。
                // EnsureValidFloodFill 只完成连通域及障碍作业，不会重新调度工作队列。
                if (KnownSlab) context.EnsureValidFloodFill();
                writing=true;
                LastTrace.Settled=System.Diagnostics.Stopwatch.GetTimestamp();
                r.Detach();
                r.Layer.Cells.Remove(r.Published.Cell);
                context.DirtyBounds(new Bounds(r.Published.Position,Extent));
                LastTrace.Detached=System.Diagnostics.Stopwatch.GetTimestamp();
                r.Shift();
                r.Layer.Cells.Add(r.Next.Cell,r);
                LastTrace.Shifted=System.Diagnostics.Stopwatch.GetTimestamp();
                r.Attach();
                LastTrace.Attached=System.Diagnostics.Stopwatch.GetTimestamp();
                MarkMove(r);
                context.DirtyBounds(new Bounds(r.Next.Position,Extent));
                LastTrace.Marked=System.Diagnostics.Stopwatch.GetTimestamp();
                if (KnownSlab) context.EnsureValidFloodFill();
                r.Published=r.Next;
                LastTrace.Filled=System.Diagnostics.Stopwatch.GetTimestamp();
                if (LastDirtyBlocks<LastTotalBlocks) ++LocalRebuilds;
                else ++FullRebuilds;
            }
            catch (Exception ex)
            {
                fault=ex;
                if (started)
                {
                    try
                    {
                        if ((r.Home.Position-r.Published.Position).sqrMagnitude>.0001f) relocate(r.Home,r.Published.Position);
                    }
                    catch (Exception secondary) { broken=true; fault=new AggregateException(fault,secondary); }
                    if (writing) Rollback(r.Layer,context);
                    else r.Next=r.Published;
                }
                else if (r!=null) r.Next=r.Published;
            }
            finally
            {
                LastPublishMs=(System.Diagnostics.Stopwatch.GetTimestamp()-timer)*1000d/System.Diagnostics.Stopwatch.Frequency;
                pending=null; relocate=null;
            }
        }

        internal GraphMask Mask(MyriadDeck deck) { return GraphMask.FromGraph(layers[(int)deck].Graph); }

        // 无图时提交失败的请求还处于 Created。此时没有 A* 所有者的 Claim，不能额外回收到池。
        // 已入队的请求由原有 A* 返回队列释放，跨层切图只标记取消。
        internal static void Cancel(Seeker seeker)
        {
            if (!seeker || seeker.IsDone()) return;
            var previous=seeker.GetCurrentPath();
            if (previous!=null && !previous.error) seeker.CancelCurrentPathRequest(false);
        }

        internal void Bind(MyriadDeck deck, Component actor)
        {
            if (!actor || !built || disposed) return;
            var mask=Mask(deck);
            foreach (var seeker in actor.GetComponentsInChildren<Seeker>(true))
            {
                if (seeker.graphMask.Equals(mask)) continue;
                Cancel(seeker);
                seeker.graphMask=mask;
            }
        }

        private GraphNode Nearest(MyriadDeck deck, Vector3 position, float radius)
        {
            if (!Ready || (uint)deck>=4 || !(radius>0)) return null;
            var layer=layers[(int)deck];
            if (Mathf.Abs(position.y-layer.Origin.y)>=6f) return null;
            var constraint=NNConstraint.Walkable;
            constraint.graphMask=Mask(deck);
            var node=layer.Graph.GetNearest(position,constraint,radius*radius).node;
            return node!=null && node.Walkable && node.GraphIndex==layer.Graph.graphIndex ? node : null;
        }

        internal bool TryNearest(MyriadDeck deck, Vector3 position, float radius, out Vector3 point)
        {
            var node=Nearest(deck,position,radius);
            point=node==null ? position : (Vector3)node.position;
            return node!=null;
        }

        // 只给装配验收和隔离探针用。A* 可能把不可达终点吸回起点的连通域，须核对真实首尾节点。
        internal bool Probe(MyriadDeck deck, Vector3 from, Vector3 to, float radius)
        {
            var a=Nearest(deck,from,radius);
            var b=Nearest(deck,to,radius);
            if (a==null || b==null || a.Area!=b.Area) return false;
            var path=ABPath.Construct((Vector3)a.position,(Vector3)b.position,null);
            path.Claim(this);
            try
            {
                path.nnConstraint.graphMask=Mask(deck);
                AstarPath.StartPath(path);
                path.BlockUntilCalculated();
                var nodes=path.path;
                if (path.error || path.CompleteState!=PathCompleteState.Complete || nodes==null || nodes.Count==0 ||
                    nodes[0]!=a || nodes[nodes.Count-1]!=b) return false;
                foreach (var node in nodes)
                    if (!node.Walkable || node.GraphIndex!=a.GraphIndex) return false;
                return true;
            }
            finally { path.Release(this); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed=true;
            try
            {
                if (pending!=null && owner && owner==AstarPath.active) owner.FlushWorkItems();
            }
            finally
            {
                pending=null;
                relocate=null;
                foreach (var layer in layers)
                {
                    if (layer.Graph==null) continue;
                    if (owner && owner.data!=null && owner==AstarPath.active) owner.data.RemoveGraph(layer.Graph);
                    layer.Graph=null;
                    layer.Cells.Clear();
                }
            }
        }
    }
}
