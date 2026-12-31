using System;
using System.IO;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 每张图持有一次。可视网格、碰撞和寻路由同一份屋型数据生成。
    internal sealed partial class MyriadKits : IDisposable
    {
        internal const string Path = "Assets/Myriad/myriad_rooms";
        internal readonly Material Material;
        private AssetBundle bundle;
        private readonly Dictionary<string, Kit> rooms = new Dictionary<string, Kit>();
        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Mesh> assembled = new Dictionary<string, Mesh>();
        private readonly Mesh[,] spans=new Mesh[4,16], gates=new Mesh[4,16];
        internal readonly bool EaveChestSet;

        internal struct Solid
        {
            internal byte Kind;
            internal Vector3 Center, Size;
        }

        internal sealed class Kit
        {
            internal readonly string Key;
            internal readonly Solid[] Shapes;
            private readonly Solid[] floor;
            internal readonly Vector2[] Walk;
            internal readonly float[] Surface;
            internal readonly int[] Edges, Ports;
            internal readonly int Chests;
            internal readonly int Mask;
            internal Mesh Wicks;

            internal Kit(BinaryReader input)
            {
                Key = input.ReadString();
                Chests = input.ReadByte();
                Shapes = new Solid[input.ReadByte()];
                Ports = new int[4];
                for (int i = 0; i < 4; ++i)
                {
                    Ports[i] = input.ReadInt32();
                    if (Ports[i] >= 0) Mask |= 1 << i;
                }
                for (int i = 0; i < Shapes.Length; ++i)
                {
                    byte k = input.ReadByte();
                    var center = ReadPoint(input);
                    var size = ReadPoint(input);
                    if (k > 3 || !(size.x > 0 && size.y > 0 && size.z > 0) || size.sqrMagnitude > 900f)
                        throw new InvalidDataException("Myriad collision " + Key);
                    Shapes[i] = new Solid { Kind = k, Center = center, Size = size };
                }
                // 普通实心屋无需再测楼板。开井和栈道只在 AI 想抄近路时查这一小组导出碰撞。
                bool full=false;
                foreach (var s in Shapes)
                    if (s.Kind==1 && s.Size.x*.5f-Mathf.Abs(s.Center.x)>=9.999f &&
                        s.Size.z*.5f-Mathf.Abs(s.Center.z)>=9.999f) full=true;
                if (!full) floor=Array.FindAll(Shapes,s=>s.Kind==1);
                int n = input.ReadInt32(), m = input.ReadInt32();
                if (n <= 0 || n > 512 || m < 2 || m > 8192 || (m & 1) != 0)
                    throw new InvalidDataException("Myriad walk " + Key);
                Walk = new Vector2[n];
                Surface = new float[n];
                for (int i = 0; i < n; ++i)
                {
                    var p = Walk[i] = new Vector2(input.ReadSingle(), input.ReadSingle());
                    // 半桥独立装配，端点以屋根为准。屋内按建模导出的楼板碰撞上表面取高。
                    if (Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y)) > 10f) continue;
                    float top = float.NegativeInfinity;
                    foreach (var shape in Shapes)
                        if (shape.Kind == 1 && Mathf.Abs(p.x-shape.Center.x) <= shape.Size.x*.5f+.0001f &&
                            Mathf.Abs(p.y-shape.Center.z) <= shape.Size.z*.5f+.0001f)
                            top=Mathf.Max(top,shape.Center.y+shape.Size.y*.5f);
                    if (float.IsNegativeInfinity(top)) throw new InvalidDataException("Myriad unsupported node "+Key+" #"+i);
                    Surface[i]=top;
                }
                Edges = new int[m];
                for (int i = 0; i < m; ++i) Edges[i] = input.ReadInt32();
            }

            internal bool Supports(Vector3 from,Vector3 to)
            {
                if (floor==null) return true;
                // 从短线的屋内部分逐块延长连续支承区间，遇到空隙立即拒绝，窄缝也不会漏。
                var delta=to-from;
                float start=0, end=1;
                if (!Intersect(from.x,delta.x,10,ref start,ref end) ||
                    !Intersect(from.z,delta.z,10,ref start,ref end)) return true;
                for (int n=0;n<floor.Length;++n)
                {
                    float best=start;
                    foreach (var box in floor)
                    {
                        float a=start,b=end;
                        if (Intersect(from.x-box.Center.x,delta.x,box.Size.x*.5f+.0005f,ref a,ref b) &&
                            Intersect(from.z-box.Center.z,delta.z,box.Size.z*.5f+.0005f,ref a,ref b) && a<=start)
                        {
                            if (b>=end) return true;
                            best=Mathf.Max(best,b);
                        }
                    }
                    if (best<=start) return false;
                    start=best;
                }
                return false;
            }

            private static bool Intersect(float from,float d,float half,ref float a,ref float b)
            {
                if (Mathf.Abs(d)<.00001f) return Mathf.Abs(from)<=half;
                float one=(-half-from)/d, two=(half-from)/d;
                a=Mathf.Max(a,Mathf.Min(one,two));
                b=Mathf.Min(b,Mathf.Max(one,two));
                return a<=b;
            }
        }

        private static Vector3 ReadPoint(BinaryReader input)
        {
            return new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
        }

        internal MyriadKits(Material material)
        {
            Material = material ? new Material(material) { name = "MyriadRoomSurface" } : null;
            try
            {
                bundle = ResourceBundleLoader.LoadFromFile(BossRushPacks.AssetPath(Path));
                if (!bundle || !Material) throw new InvalidDataException("Myriad kits");
                var table = bundle.LoadAsset<TextAsset>("Assets/Myriad/Kits/table.bytes");
                if (!table) throw new InvalidDataException("Myriad room layout");
                var unique = new Dictionary<string, Mesh>();
                foreach (var mesh in bundle.LoadAllAssets<Mesh>()) unique.Add(mesh.name, mesh);
                using (var input = new BinaryReader(new MemoryStream(table.bytes, false)))
                {
                    if (input.ReadInt32() != 0x3352594D) throw new InvalidDataException("Myriad layout header");
                    int count = input.ReadInt32();
                    if (count < 72 || count > 192) throw new InvalidDataException("Myriad kit count");
                    for (int i = 0; i < count; ++i)
                    {
                        var info = new Kit(input);
                        rooms.Add(info.Key, info);
                    }
                    count = input.ReadInt32();
                    if (count < 1 || count > 4096) throw new InvalidDataException("Myriad mesh count");
                    for (int i = 0; i < count; ++i)
                    {
                        string id = input.ReadString(), name = input.ReadString();
                        meshes.Add(id, unique[name]);
                    }
                    if (input.BaseStream.Position != input.BaseStream.Length) throw new InvalidDataException("Trailing room data");
                }
                // 每个方向的组合只解析一次。装配阶段即发现缺少门面，换排时直接取完整网格。
                foreach (MyriadDeck layer in new[]{MyriadDeck.Eaves,MyriadDeck.Gallery,MyriadDeck.Well,MyriadDeck.Tower})
                {
                    string prefix=layer==MyriadDeck.Eaves?"roof":layer==MyriadDeck.Gallery?"hall":layer==MyriadDeck.Well?"well":"";
                    string span=prefix=="" ? "bridge" : prefix+"Bridge";
                    string gate=prefix=="" ? "seal" : prefix+"Seal";
                    for(int mask=1;mask<16;++mask)
                    {
                        spans[(int)layer,mask]=MeshFor(span+mask);
                        gates[(int)layer,mask]=MeshFor(gate+mask);
                    }
                }
                // 旧廊仍用外排箱体。开天井的版本改用一整套内排箱体，不能混装。
                int inset=0;
                for(int mask=1;mask<16;++mask)if(meshes.ContainsKey("eaveChests"+mask))++inset;
                if(inset!=0 && inset!=15)throw new InvalidDataException("Incomplete Myriad eave chest set");
                EaveChestSet=inset==15;
                BindLanterns();
                Debug.Log("[Myriad] KIT_READY " + rooms.Count + " shapes=" + unique.Count);
            }
            catch { Dispose(); throw; }
        }

        // 出发前只解一次，延迟到首次接近鸟房再上传 GPU。关卡取消时同屋型数据一起释放。
        private CollectibleShowcaseModels.DecodedModel guide;
        internal void PrepareGuide()
        {
            var path = BossRushPacks.AssetPath(MyriadRaidScene.GuideModel);
            guide = CollectibleShowcaseModels.Decode(File.ReadAllBytes(path));
            if (guide == null || guide.Indices.Length != 26394 || guide.Vertices.Length != 6153)
                throw new InvalidDataException("Myriad bird topology");
        }

        internal CollectibleShowcaseModels.DecodedModel TakeGuide()
        {
            if (guide == null) PrepareGuide();
            var data = guide;
            guide = null;
            return data;
        }

        internal Kit Get(string name) { return rooms[name]; }
        internal Mesh MeshFor(string id) { return meshes[id]; }
        internal Mesh Bridge(MyriadDeck layer,int mask) { return spans[(int)layer,mask]; }
        internal Mesh Shutter(MyriadDeck layer,int mask) { return gates[(int)layer,mask]; }

        private Mesh[] distantParts;
        // 分片为独立网格重排顶点之前，保留每组三角形在原瓦片中的索引。
        internal ushort[][] EaveGroups { get; private set; }
        private static int EaveCell(Vector3 p)
        {
            int x = Mathf.FloorToInt((p.x + 36f) / 18f), z = Mathf.FloorToInt((p.z + 36f) / 18f);
            return (uint)x < 4 && (uint)z < 4 ? x + 4 * z : 16;
        }

        // 九片远景共用一次拆分。底板、跨格及越界的三角形完整保留，剔除范围按实际顶点计算。
        internal Mesh[] DistantEaves()
        {
            if (distantParts != null) return distantParts;
            var source = MeshFor("distant_eaves");
            if (!source.isReadable || source.subMeshCount != 1 || source.GetTopology(0) != MeshTopology.Triangles ||
                source.vertexAttributeCount != 4 || !source.HasVertexAttribute(VertexAttribute.Normal) ||
                !source.HasVertexAttribute(VertexAttribute.Color) || !source.HasVertexAttribute(VertexAttribute.TexCoord1) ||
                source.GetVertexAttributeDimension(VertexAttribute.TexCoord1) != 2)
                return distantParts = new[] { source };

            var v = source.vertices;
            var n = source.normals;
            var tint = source.colors;
            var seam = source.uv2;
            var triangles = source.triangles;
            var groups = new List<int>[17];
            for (int i = 0; i < groups.Length; ++i) groups[i] = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                int cell = EaveCell(v[a]);
                if (cell != EaveCell(v[b]) || cell != EaveCell(v[c])) cell = 16;
                var faces = groups[cell];
                faces.Add(a); faces.Add(b); faces.Add(c);
            }

            if (v.Length <= ushort.MaxValue && triangles.Length <= 65536)
            {
                var original = new ushort[groups.Length][];
                for (int i = 0; i < groups.Length; ++i)
                {
                    var face = groups[i];
                    if (face.Count == 0) { original = null; break; }
                    var ids = original[i] = new ushort[face.Count];
                    for (int j = 0; j < face.Count; ++j) ids[j] = checked((ushort)face[j]);
                }
                EaveGroups = original;
            }
            var parts = new List<Mesh>(groups.Length);
            var remap = new int[v.Length];
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var seams = new List<Vector2>();
            foreach (var indices in groups)
            {
                if (indices.Count == 0) continue;
                Array.Clear(remap, 0, remap.Length);
                points.Clear(); normals.Clear(); colors.Clear(); seams.Clear();
                for (int i = 0; i < indices.Count; ++i)
                {
                    int old = indices[i];
                    if (remap[old] == 0)
                    {
                        points.Add(v[old]); normals.Add(n[old]); colors.Add(tint[old]); seams.Add(seam[old]);
                        remap[old] = points.Count;
                    }
                    indices[i] = remap[old] - 1;
                }
                var part = new Mesh { name = "MyriadDeepEaves_" + parts.Count };
                assembled.Add(part.name, part);
                if (points.Count >= 65535) part.indexFormat = IndexFormat.UInt32;
                part.SetVertices(points); part.SetNormals(normals); part.SetColors(colors); part.SetUVs(1, seams);
                part.SetTriangles(indices, 0, true);
                part.UploadMeshData(true);
                parts.Add(part);
            }
            return distantParts = parts.ToArray();
        }

        internal GameObject EavesMarker(Transform sign)
        {
            const string key = "Myriad_Eaves_Marker";
            if (!assembled.TryGetValue(key, out var mesh))
                assembled.Add(key, mesh = MyriadJoinery.EavesMarker(key));
            var model = MyriadHouse.Child(sign,key).gameObject;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = model.AddComponent<MeshRenderer>();
            draw.sharedMaterial = Material;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            draw.lightProbeUsage = LightProbeUsage.Off;
            var solid = MyriadHouse.Child(model.transform,"MarkerFrame",6).gameObject;
            var post = solid.AddComponent<BoxCollider>();
            post.center = Vector3.up*.54f;
            post.size = new Vector3(.412f,1.08f,.412f);
            var panel = solid.AddComponent<BoxCollider>();
            panel.center = Vector3.up*1.823f;
            panel.size = new Vector3(1.644f,1.486f,.352f);
            return model;
        }

        internal Mesh HoistDrum()
        {
            const string key="Myriad_Hoist_Drum";
            if(!assembled.TryGetValue(key,out var mesh))
                assembled.Add(key,mesh=MyriadModel.MakeDrumShell(key));
            return mesh;
        }

        // 鼓楼开桥时，半桥和楼板共用同一局部坐标、阴影、灯态和退让。
        // 门闩、窗框、灯纸各有独立状态。只在装配时取一次原网格，交叉挪排只换引用。
        internal Mesh TowerSpan(Kit kit)
        {
            var key=kit.Key+"_linked";
            if (assembled.TryGetValue(key,out var cached)) return cached;
            var deck=meshes[kit.Key+"_deck"];
            var bridge=Bridge(MyriadDeck.Tower,kit.Mask);
            if (!bridge) return null;
            meshes.TryGetValue(kit.Key+"_furniture",out var furniture);
            var parts=new CombineInstance[furniture ? 3 : 2];
            parts[0].mesh=deck;
            if (furniture) parts[1].mesh=furniture;
            parts[parts.Length-1].mesh=bridge;
            var result=new Mesh { name=key };
            if (deck.vertexCount+bridge.vertexCount+(furniture ? furniture.vertexCount : 0)>=65535)
                result.indexFormat=IndexFormat.UInt32;
            assembled.Add(key,result);
            result.CombineMeshes(parts,true,false);
            result.UploadMeshData(true);
            return result;
        }

        // 不在换边回调里拼网格。只在会话加载或整屋换面时合一次地板和陈设。
        // 从上一层俯看时，封闭的井底屋只向阴影图提交一次。沿用原家具和实地板轮廓，
        // 把窗格、瓦垄合成有厚度的纸墙和挑檐。露天传动台没有纸窗，保留原件投影。
        internal Mesh WellShade(Kit kit)
        {
            string key=kit.Key+"_wellShade";
            if (assembled.TryGetValue(key,out var cached)) return cached;
            var g=new MyriadJoinery();
            bool hasWall=false;
            foreach (var s in kit.Shapes)
            {
                var c=s.Center;
                var d=s.Size;
                if (s.Kind==2) hasWall=true;
                if (s.Kind!=1 && Mathf.Max(Mathf.Abs(c.x),Mathf.Abs(c.z))<9.5f) continue;
                g.Rail(c.x,c.y,c.z,d.x,d.y,d.z,MyriadJoinery.Slate);
            }
            if (!hasWall) return null;
            g.WellCornice();
            var shell=g.Complete(key);
            var result=shell;
            if (meshes.TryGetValue(kit.Key+"_furniture",out var contents))
            {
                result=new Mesh { name=key };
                if (shell.vertexCount+contents.vertexCount>=65535) result.indexFormat=IndexFormat.UInt32;
                result.CombineMeshes(new[]{new CombineInstance { mesh=shell },new CombineInstance { mesh=contents }},true,false);
                Object.Destroy(shell);
            }
            assembled.Add(key,result);
            return result;
        }

        private bool castsReady;
        internal void FinishCasts()
        {
            castsReady = true;
            foreach (var pair in assembled)
                if ((pair.Key.EndsWith("_wellShade",StringComparison.Ordinal) ||
                     pair.Value.name.EndsWith("_inside",StringComparison.Ordinal)) && pair.Value.isReadable)
                    pair.Value.UploadMeshData(true);
        }

        internal Mesh Interior(Kit kit)
        {
            Mesh result, furniture;
            if (assembled.TryGetValue(kit.Key, out result)) return result;
            var deck = meshes[kit.Key + "_deck"];
            if (!meshes.TryGetValue(kit.Key + "_furniture", out furniture)) return deck;
            result = new Mesh { name = kit.Key + "_inside" };
            if (deck.vertexCount + furniture.vertexCount >= 65535) result.indexFormat = IndexFormat.UInt32;
            assembled.Add(kit.Key, result);
            result.CombineMeshes(new[] { new CombineInstance { mesh=deck }, new CombineInstance { mesh=furniture } }, true, false);
            // 仅在投影合成成功后由 PrepareCast 建视图。备用面和带活动件的屋子不占第二份几何。
            if (castsReady || !(kit.Key.StartsWith("hall", StringComparison.Ordinal) || kit.Key.StartsWith("well", StringComparison.Ordinal)))
                result.UploadMeshData(true);
            return result;
        }

        public void Dispose()
        {
            guide = null;
            ReleaseLanterns();
            foreach (var mesh in assembled.Values) if (mesh) Object.Destroy(mesh);
            assembled.Clear();
            views.Clear();
            sunRanges.Clear();
            ends.Clear();
            ViewScratch=null;
            Array.Clear(spans,0,spans.Length);
            Array.Clear(gates,0,gates.Length);
            distantParts = null;
            EaveGroups = null;
            meshes.Clear();
            rooms.Clear();
            if (Material) Object.Destroy(Material);
            if (bundle) bundle.Unload(true);
            bundle = null;
        }
    }
}
