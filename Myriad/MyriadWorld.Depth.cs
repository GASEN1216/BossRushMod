using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed partial class MyriadKits
    {
        // 投影仍使用原来的顶点、材质、包围盒和偏移。仅把必定背向平行光的面移至索引末尾。
        // 同一平面三个法线完全相同，ShadowCaster 的法线偏移才是平移。圆角和薄件保留原拓扑。
        internal sealed class SunRange
        {
            internal Mesh Mesh;
            internal SubMeshDescriptor All;
            internal int Prefix;
            internal bool Full,Short;
        }
        private readonly System.Collections.Generic.List<SunRange> sunRanges=new System.Collections.Generic.List<SunRange>();
        private Vector3 castAxis;
        private float castMargin;

        private void PrepareSunCast(Mesh mesh)
        {
            if (!GraphicsSettings.currentRenderPipeline || mesh.subMeshCount!=1 || mesh.GetTopology(0)!=MeshTopology.Triangles)
            { mesh.UploadMeshData(true); return; }
            if (castMargin==0f)
            {
                var sun=RenderSettings.sun;
                castAxis=sun ? sun.transform.forward : Vector3.down;
                castMargin=sun ? .21f : .67f;
            }
            var p=mesh.vertices;
            var normals=mesh.normals;
            if (p.Length!=normals.Length) { mesh.UploadMeshData(true); return; }
            var src=mesh.GetTriangles(0);
            var order=new int[src.Length];
            int end=src.Length,front=0;
            for (int i=0;i<src.Length;i+=3)
            {
                int a=src[i], b=src[i+1], c=src[i+2];
                bool back=false;
                if (normals[a].Equals(normals[b]) && normals[a].Equals(normals[c]))
                {
                    var n=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
                    back=n.sqrMagnitude>1e-12f && Vector3.Dot(n,castAxis)>castMargin*n.magnitude;
                }
                int at=back ? (end-=3) : front;
                if (!back) front+=3;
                order[at]=a; order[at+1]=b; order[at+2]=c;
            }
            if (front==0 || front==src.Length) { mesh.UploadMeshData(true); return; }
            mesh.SetTriangles(order,0,false);
            sunRanges.Add(new SunRange {Mesh=mesh,All=mesh.GetSubMesh(0),Prefix=front});
            mesh.UploadMeshData(false);
        }

        // 只投射到局部的手电不应使整片楼同时退回完整索引。
        // 聚光也按整个球算，外扩一米。同一个网格只要一处实例可能受光，就保留全部面。
        private readonly System.Collections.Generic.List<Vector4> shadowVolumes=new System.Collections.Generic.List<Vector4>();
        private bool ExtraShadow(LightType type,Light sun)
        {
            // 此版本的按层枚举仍由原生光照管理器提供，避免在相机回调遍历全场物体。
            foreach (var light in Light.GetLights(type,0))
            {
                if (!light || light==sun || !light.isActiveAndEnabled || (light.cullingMask&1)==0 ||
                    light.shadows==LightShadows.None || light.shadowStrength<=0f) continue;
                if (light.type!=LightType.Spot && light.type!=LightType.Point) return true;
                var p=light.transform.position;
                float r=light.range+1f;
                shadowVolumes.Add(new Vector4(p.x,p.y,p.z,r*r));
            }
            return false;
        }
        internal SunRange CastFor(Mesh mesh)
        {
            foreach (var range in sunRanges) if (range.Mesh==mesh) return range;
            return null;
        }
        internal bool BeginSun(out Vector3 direction)
        {
            direction=Vector3.zero;
            if (sunRanges.Count==0 || GL.invertCulling || !GraphicsSettings.currentRenderPipeline) return false;
            var sun=RenderSettings.sun;
            if (!sun || !sun.isActiveAndEnabled || sun.type!=LightType.Directional || (sun.cullingMask&1)==0 ||
                sun.shadows==LightShadows.None || sun.shadowStrength<=0) return false;
            direction=sun.transform.forward;
            shadowVolumes.Clear();
            if (ExtraShadow(LightType.Directional,sun) || ExtraShadow(LightType.Point,sun) || ExtraShadow(LightType.Spot,sun)) return false;
            foreach (var range in sunRanges) range.Full=false;
            return true;
        }
        internal void GuardSun(SunRange range,MeshRenderer caster,Vector3 direction)
        {
            if (range==null || range.Full) return;
            var local=caster.worldToLocalMatrix;
            var delta=local.MultiplyVector(direction).normalized-castAxis;
            if (local.determinant<=0f || delta.sqrMagnitude>=(castMargin-.025f)*(castMargin-.025f))
            { range.Full=true; return; }
            if (shadowVolumes.Count==0) return;
            var bounds=caster.bounds;
            foreach (var sphere in shadowVolumes)
                if (bounds.SqrDistance(new Vector3(sphere.x,sphere.y,sphere.z))<=sphere.w)
                { range.Full=true; return; }
        }
        internal int SelectSun(bool trim)
        {
            int saved=0;
            foreach (var part in sunRanges)
            {
                bool use=trim && !part.Full;
                if (use) saved+=(part.All.indexCount-part.Prefix)/3;
                if (!part.Mesh || part.Short==use) continue;
                var sub=part.All;
                if (use) sub.indexCount=part.Prefix;
                try
                {
                    part.Mesh.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
                    part.Short=use;
                }
                catch(System.Exception e) when(!trim)
                {
                    // 单个部件失效不能打断同组还原、相机解绑和整局释放。
                    Debug.LogWarning("[Myriad] shadow restore "+part.Mesh.name+" "+e.Message);
                }
            }
            return saved;
        }

        // 按原索引划成小块，保证不越过材质边界。用实际顶点求盒，不能只取三角形中心。
        private const int BlockSize=16;
        internal static Bounds[] Blocks(Vector3[] p,int[] index,float padding)
        {
            int step=BlockSize*3;
            var boxes=new Bounds[(index.Length+step-1)/step];
            for(int i=0;i<boxes.Length;i++)
            {
                int start=i*step,stop=Mathf.Min(index.Length,start+step);
                var box=new Bounds(p[index[start]],Vector3.zero);
                for(int j=start+1;j<stop;j++) box.Encapsulate(p[index[j]]);
                box.Expand(padding*2);
                boxes[i]=box;
            }
            return boxes;
        }

        internal readonly Dictionary<Mesh,Bounds[]> ends=new Dictionary<Mesh,Bounds[]>();
        internal void PrepareEnd(Mesh source)
        {
            if(!source || !source.isReadable || source.subMeshCount!=1 || source.GetTopology(0)!=MeshTopology.Triangles ||
               ends.ContainsKey(source)) return;
            ends.Add(source,Blocks(source.vertices,source.GetTriangles(0),.14f));
        }

        // 原模型保留完整索引。只有主相机看静态屋时换用此副本，灯光和碰撞始终用原件。
        internal sealed class Facing
        {
            internal readonly Mesh Original, Reduced;
            internal MeshFilter Bound;
            internal Facing Next;
            internal int Saved;
            private const float Margin=1.1f;
            private readonly Plane[] prior=new Plane[6];
            private readonly Bounds[] blocks;
            private readonly Vector4[] planes;
            private readonly int[] triangles;
            private Vector3 eye;
            private bool ready;

            internal Facing(Mesh source,Mesh copy)
            {
                Original=source;
                Reduced=copy;
                var p=source.vertices;
                triangles=source.GetTriangles(0);
                blocks=Blocks(p,triangles,Margin);
                planes=new Vector4[triangles.Length/3];
                for(int t=0,i=0;t<planes.Length;++t,i+=3)
                {
                    var a=p[triangles[i]];
                    var n=Vector3.Cross(p[triangles[i+1]]-a,p[triangles[i+2]]-a);
                    if(n.sqrMagnitude<1e-12f)continue;
                    // 眼点只要仍在这一球内，整个三角形都背向眼点。额外保留十厘米误差。
                    planes[t]=new Vector4(n.x,n.y,n.z,Vector3.Dot(n,a)-4.1f*n.magnitude);
                }
                copy.MarkDynamic();
            }

            internal Facing(Facing first,Mesh copy)
            {
                Original=first.Original;
                Reduced=copy;
                planes=first.planes;
                triangles=first.triangles;
                blocks=first.blocks;
                copy.MarkDynamic();
            }

            internal float Distance(Vector3 point)
            {
                return ready ? (eye-point).sqrMagnitude : float.PositiveInfinity;
            }

            internal bool Current(Vector3 point,Plane[] clip)
            {
                if(Distance(point)>16)return false;
                // 新平面在整个原件包围盒里向外多收的最大距离，不得吃光上次留的余量。
                // 这样原先已剔除的片仍在同一面外。开镜、转身或翻面超过余量时重算或用原件。
                var b=Original.bounds;
                var c=b.center;
                var e=b.extents;
                for(int i=0;i<6;i++)
                {
                    var n=clip[i].normal-prior[i].normal;
                    var max=Vector3.Dot(n,c)+clip[i].distance-prior[i].distance+
                        Mathf.Abs(n.x)*e.x+Mathf.Abs(n.y)*e.y+Mathf.Abs(n.z)*e.z;
                    if(!(max<Margin-.12f))return false;
                }
                return true;
            }

            internal void SetEye(Vector3 point,Plane[] clip,int[] scratch)
            {
                System.Array.Copy(clip,prior,6);
                int count=0;
                for(int t=0,i=0;t<planes.Length;++t,i+=3)
                {
                    if((t%BlockSize)==0 && !GeometryUtility.TestPlanesAABB(clip,blocks[t/BlockSize]))
                    {
                        t+=BlockSize-1;
                        i+=(BlockSize-1)*3;
                        continue;
                    }
                    var n=planes[t];
                    if(n.x*point.x+n.y*point.y+n.z*point.z<n.w)continue;
                    scratch[count++]=triangles[i];
                    scratch[count++]=triangles[i+1];
                    scratch[count++]=triangles[i+2];
                }
                Saved=(triangles.Length-count)/3;
                Reduced.SetIndices(scratch,0,count,MeshTopology.Triangles,0,false);
                Reduced.bounds=Original.bounds;
                eye=point;
                ready=true;
            }
        }

        internal readonly System.Collections.Generic.Dictionary<Mesh,Facing> views=new System.Collections.Generic.Dictionary<Mesh,Facing>();
        internal int[] ViewScratch;

        // 窗格、地板在不同楼里可共用原网格。同一帧内不能重写前一间正在使用的索引。
        // 仅在相机确实同时看见时扩充，重用同一份平面和原三角形，随房包一起归还。
        internal Facing RentView(Facing first,Vector3 eye,bool canGrow)
        {
            Facing free=null, last=null;
            float far=-1;
            for(var f=first;f!=null;f=f.Next)
            {
                last=f;
                if(f.Bound)continue;
                float distance=f.Distance(eye);
                if(distance<=16)return f;
                if(distance>far){free=f;far=distance;}
            }
            if(free!=null || !canGrow)return free;
            var copy=Object.Instantiate(first.Reduced);
            copy.name=first.Reduced.name+"_"+copy.GetInstanceID();
            assembled.Add(copy.name,copy);
            return last.Next=new Facing(first,copy);
        }
        internal void PrepareView(Mesh mesh)
        {
            if(!mesh || !mesh.isReadable || mesh.subMeshCount!=1 || mesh.GetTopology(0)!=MeshTopology.Triangles ||
               mesh.GetIndexCount(0)<1200 || views.ContainsKey(mesh) || !GraphicsSettings.currentRenderPipeline)return;
            var copy=Object.Instantiate(mesh);
            copy.name="MyriadFacing_"+mesh.name+"_"+mesh.GetInstanceID();
            assembled.Add(copy.name,copy);
            views.Add(mesh,new Facing(mesh,copy));
            int count=(int)mesh.GetIndexCount(0);
            if(ViewScratch==null || ViewScratch.Length<count)ViewScratch=new int[count];
        }
    }

    internal sealed partial class MyriadWorld
    {
        private readonly MyriadKits.Facing[] roomViews=new MyriadKits.Facing[280];
        private int viewCount,viewFrame=-1,viewBudget;
        internal int viewChanges,viewUsed,viewSaved;
        internal bool skipRoomViews=false;

        internal int castSaved;
        private void SelectCasts()
        {
            // 共享同一组合网格的房屋可能在翻面。任一启用实例转到安全锥外即还原其共用索引。
            if (!skipRoomViews && Library.BeginSun(out var direction))
            {
                foreach (var house in Rooms)
                    if (house!=null && house.FixedShell) house.GuardSun(direction);
                castSaved=Library.SelectSun(true);
            }
            else castSaved=Library.SelectSun(false);
        }

        private readonly Plane[] localClip=new Plane[6];
        private readonly MeshRenderer[] offEnds=new MeshRenderer[3*140];
        private int endCount;

        internal void CullEnd(MeshFilter part,MeshRenderer draw)
        {
            if(!draw || !draw.enabled || draw.forceRenderingOff || draw.shadowCastingMode!=ShadowCastingMode.Off ||
                draw.isPartOfStaticBatch || !GeometryUtility.TestPlanesAABB(eavePlanes,draw.bounds))return;
            var mesh=part.sharedMesh;
            if(!mesh || !Library.ends.TryGetValue(mesh,out var boxes))return;
            for(int i=0;i<boxes.Length;i++)if(GeometryUtility.TestPlanesAABB(localClip,boxes[i]))return;
            if(endCount==offEnds.Length)return;
            offEnds[endCount++]=draw;
            draw.forceRenderingOff=true;
        }

        private void RestoreRoomViews()
        {
            while(endCount>0)
            {
                var draw=offEnds[--endCount];
                offEnds[endCount]=null;
                if(draw)draw.forceRenderingOff=false;
            }
            while(viewCount>0)
            {
                var face=roomViews[--viewCount];
                var filter=face.Bound;
                if(filter && filter.sharedMesh==face.Reduced)filter.sharedMesh=face.Original;
                face.Bound=null;
                roomViews[viewCount]=null;
            }
        }

        private void BeginRoomViews(Camera camera)
        {
            viewChanges=viewUsed=viewSaved=0;
            if(skipRoomViews || camera.orthographic || GL.invertCulling || camera.worldToCameraMatrix.determinant>=0 ||
               camera.projectionMatrix.m00<=0 || camera.projectionMatrix.m11<=0)return;
            var eye=camera.cameraToWorldMatrix.MultiplyPoint3x4(Vector3.zero);
            if(viewFrame!=Time.frameCount){viewFrame=Time.frameCount;viewBudget=2;}
            GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix,eavePlanes);
            foreach(var house in Rooms)
            {
                if(house==null || !house.FixedShell || !house.Visual.gameObject.activeInHierarchy)continue;
                if((house.Visual.position-eye).sqrMagnitude>115f*115f)continue;
                GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix*house.Visual.localToWorldMatrix,localClip);
                house.CullEnds(this);
                ReadFace(house.InsideMesh,house.Interior,eye);
                ReadFace(house.WindowMesh,house.Windows,eye);
            }
        }

        private void ReadFace(MeshFilter filter,MeshRenderer renderer,Vector3 eye)
        {
            if(!renderer || !renderer.enabled || renderer.forceRenderingOff || renderer.shadowCastingMode!=ShadowCastingMode.Off ||
                !renderer.gameObject.activeInHierarchy || renderer.isPartOfStaticBatch || !GeometryUtility.TestPlanesAABB(eavePlanes,renderer.bounds))return;
            var mesh=filter.sharedMesh;
            if(!mesh || !Library.views.TryGetValue(mesh,out var first))return;
            var local=renderer.worldToLocalMatrix;
            if(local.determinant<=0)return;
            var at=local.MultiplyPoint3x4(eye);
            var face=Library.RentView(first,at,viewBudget>0);
            if(face==null)return;
            if(!face.Current(at,localClip))
            {
                if(viewBudget==0)return;
                --viewBudget;
                face.SetEye(at,localClip,Library.ViewScratch);
                ++viewChanges;
            }
            if(face.Saved==0)return;
            viewSaved+=face.Saved;
            ++viewUsed;
            roomViews[viewCount++]=face;
            face.Bound=filter;
            filter.sharedMesh=face.Reduced;
        }

        // 离玩家至少一整层。只按 72 米的模数移动背后的那一列，前景不会随镜头游动。
        private readonly Transform[] distant=new Transform[9];
        private int farX=int.MinValue,farZ=int.MinValue;
        private MyriadDeck farLayer;
        private Renderer fogOverlay;
        private MaterialPropertyBlock originalFog, roomFog;
        private static readonly int FogSun = Shader.PropertyToID("SunFogSunColor");
        // 官方 SunFogTD 的全局名沿用 Aplha 拼写。
        private static readonly int FogGain = Shader.PropertyToID("SunFogSunAplhaGain");
        private CameraArm vistaArm;
        private float vistaAt, initialViewDistance, initialViewPitch;
        private bool vistaPlayed, initialInfluence;

        private void RevealSkyline(Vector3 at)
        {
            if(!First || vistaPlayed && !vistaArm)return;
            if(!vistaPlayed)
            {
                if(Current!=MyriadDeck.Eaves || leftApproach){vistaPlayed=true;return;}
                if(at.x*at.x+at.z*at.z<.64f || Traveling)return;
                var game=GameCamera.Instance;
                if(!game || !game.mianCameraArm || mapData==null || mapData.ReducedMotion)return;
                vistaPlayed=true;
                vistaArm=game.mianCameraArm;
                initialInfluence=vistaArm.volumeInfluence;
                initialViewPitch=vistaArm.pitch;
                initialViewDistance=vistaArm.distance;
                vistaArm.volumeInfluence=false;
                vistaAt=Time.time;
            }
            float t=Time.time-vistaAt;
            if(t>=3f || mapData.ReducedMotion)
            {
                if(t>=3f && Current==MyriadDeck.Eaves)sounds.Play("D15",at);
                EndVista();
                return;
            }
            // 不移相机跟随点。拉开时稍稍降低俯角，远檐出现在上方，回落时保持落井的方向。
            float v=Mathf.SmoothStep(0f,1f,Mathf.Min(t/1.35f,(3f-t)/1.25f));
            vistaArm.distance=initialViewDistance+Mathf.Sign(initialViewDistance)*8.4f*v;
            vistaArm.pitch=initialViewPitch-Mathf.Min(6.5f,Mathf.Max(0,initialViewPitch-47f))*v;
        }

        private void EndVista()
        {
            if(!vistaArm)return;
            vistaArm.distance=initialViewDistance;
            vistaArm.pitch=initialViewPitch;
            vistaArm.volumeInfluence=initialInfluence;
            vistaArm=null;
        }

        private CameraArm doorArm;
        private Light doorLight;
        private float doorDistance,doorPitch,doorViewUntil;
        private Vector3 doorViewer;
        private float doorOutside;
        private bool doorInfluence;

        // 取景点从门槛向床沿缓移。只暂借出击相机的本地摇臂，走开、瞄准、换层和拆场都立即归还。
        private void OpenDoorView()
        {
            var game=GameCamera.Instance;
            var who=CharacterMainControl.Main;
            if(!who || !game || !game.mianCameraArm || mapData==null || mapData.ReducedMotion)return;
            EndVista();
            doorArm=game.mianCameraArm;
            doorDistance=doorArm.distance;
            doorPitch=doorArm.pitch;
            doorInfluence=doorArm.volumeInfluence;
            doorArm.volumeInfluence=false;
            doorViewer=who.transform.position-LowHome.Position;
            doorOutside=Mathf.InverseLerp(-8.15f,-10.97f,doorViewer.z);
            doorViewUntil=MyriadEcho.Asleep+6.8f;
            GameCamera.OnCameraPosUpdate+=FrameDoor;
        }

        private void FrameDoor(GameCamera game,CharacterMainControl actor)
        {
            if(disposed || !doorArm || !actor || actor!=CharacterMainControl.Main || !game ||
               game.mianCameraArm!=doorArm || Current!=MyriadDeck.Gallery || restAt<=0)
            {
                CloseDoorView();
                return;
            }
            float t=Time.time-restAt;
            Vector3 local=actor.transform.position-LowHome.Position;
            if(actor.IsInAdsInput || Traveling || mapData.ReducedMotion || map.IsOpen ||
                (local-doorViewer).sqrMagnitude>6.25f)
                doorViewUntil=Mathf.Min(doorViewUntil,t+.56f);
            if(t>=doorViewUntil){CloseDoorView();return;}
            float v=Mathf.SmoothStep(0f,1f,Mathf.Min(t/2.15f,(doorViewUntil-t)/(doorViewUntil<14f?.56f:2f)));
            float walk=Mathf.SmoothStep(0f,1f,(t-1.5f)/6.3f);
            // 外侧挂牌时稍退镜，给门柱、玩家和床头同时留白。镜头不跟着匡大的每一步摆动。
            var center=LowHome.Position+Vector3.Lerp(new Vector3(-1.68f,.56f,-6.4f),new Vector3(-3.02f,.68f,-4.73f),walk);
            center+=new Vector3(.14f*doorViewer.x,0,-.67f*doorOutside);
            game.transform.position=Vector3.Lerp(game.transform.position,center,v);
            doorArm.distance=doorDistance*(1f-(.28f+.084f*walk-.087f*doorOutside)*v);
            doorArm.pitch=Mathf.Lerp(doorPitch,Mathf.Clamp(doorPitch,49f,54f),v);
        }

        private void CloseDoorView()
        {
            GameCamera.OnCameraPosUpdate-=FrameDoor;
            if(!doorArm)return;
            doorArm.distance=doorDistance;
            doorArm.pitch=doorPitch;
            doorArm.volumeInfluence=doorInfluence;
            doorArm=null;
        }

        private void BindHaze()
        {
            var cam=GameCamera.Instance?GameCamera.Instance.renderCamera:null;
            var effect=cam?cam.GetComponentInChildren<SunFogEntry>(true):null;
            fogOverlay=effect?effect.GetComponent<Renderer>():null;
            if(!fogOverlay)return;
            originalFog=new MaterialPropertyBlock();
            fogOverlay.GetPropertyBlock(originalFog);
            roomFog=new MaterialPropertyBlock();
            RefreshHaze();
        }

        private void RefreshHaze()
        {
            if(!fogOverlay || roomFog==null)return;
            // 井下底板在约 87 米处。压低逆光增益，保留暗瓦、远楼和井壁之间的雾深。
            // 从官方天气读取太阳色，不回写全局参数，不把上一轮的缩放再乘一次。
            fogOverlay.GetPropertyBlock(roomFog);
            roomFog.SetFloat("SunFogNearDistance",43.5f);
            roomFog.SetFloat("SunFogFarDistance",129f);
            // 灯暗下去时远处的雾一起压黑，只留一点楼影。
            float glow=Sight==null?1f:Mathf.Lerp(1f,.24f,Sight.Level);
            roomFog.SetVector("SunFogColor",new Vector4(.112f*glow,.158f*glow,.211f*glow,.54f));
            roomFog.SetVector(FogSun,Shader.GetGlobalVector(FogSun)*.68f*glow);
            roomFog.SetFloat(FogGain,Shader.GetGlobalFloat(FogGain)*.44f*glow);
            fogOverlay.SetPropertyBlock(roomFog);
        }

        private void RestoreHaze()
        {
            if(fogOverlay && originalFog!=null)fogOverlay.SetPropertyBlock(originalFog);
            fogOverlay=null;
            originalFog=roomFog=null;
        }

        // 原来的 17 个渲染器始终保留。只在玩家相机这一遍接管确定入画的片，
        // 边缘片、其他相机、未完成上传的瓦片都交给 Unity 逐件剔除。
        private sealed class DistantPage
        {
            internal readonly MeshRenderer[] Parts = new MeshRenderer[17];
            internal MeshRenderer Draw;
            internal Mesh Mesh;
            internal int Mask;
        }

        private DistantPage[] distantPages;
        private Bounds[] eaveBounds;
        private Plane[] eavePlanes;
        private ushort[] eaveScratch;
        private MeshRenderer[] eaveHidden;
        private int eaveHiddenCount, eaveDrawing, eaveFrame=-1, eaveBudget;
        private bool listeningEaves;
        private const MeshUpdateFlags EaveFlags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;

        private MeshRenderer PlaceEaves(Transform tile,string name,Mesh mesh,MaterialPropertyBlock props)
        {
            var piece=MyriadHouse.Child(tile,name);
            piece.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=piece.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=Library.Material;
            r.SetPropertyBlock(props);
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            return r;
        }

        private void BuildDistance()
        {
            var parts=Library.DistantEaves();
            var props=new MaterialPropertyBlock();
            props.SetFloat("_MyriadHaze",1f);
            props.SetFloat("_LightBehind",.61f);
            if(parts.Length==17 && Library.EaveGroups!=null && GraphicsSettings.currentRenderPipeline)
                distantPages=new DistantPage[distant.Length];
            for(int i=0;i<distant.Length;i++)
            {
                var tile=distant[i]=MyriadHouse.Child(Root,"DeepEavesTile");
                var page=distantPages==null ? null : (distantPages[i]=new DistantPage());
                for(int j=0;j<parts.Length;j++)
                {
                    var r=PlaceEaves(tile,"DeepEaves",parts[j],props);
                    if(page!=null)page.Parts[j]=r;
                }
            }
            UpdateDistance(Vector3.zero);
            if(distantPages==null)return;
            try
            {
                var source=Library.MeshFor("distant_eaves");
                int total=0;
                eaveBounds=new Bounds[parts.Length];
                var bounds=parts[0].bounds;
                for(int j=0;j<parts.Length;j++)
                {
                    eaveBounds[j]=parts[j].bounds;
                    bounds.Encapsulate(eaveBounds[j]);
                    total+=Library.EaveGroups[j].Length;
                }
                eavePlanes=new Plane[6];
                eaveScratch=new ushort[total];
                eaveHidden=new MeshRenderer[parts.Length*distant.Length];
                for(int i=0;i<distant.Length;i++)
                {
                    var page=distantPages[i];
                    var mesh=page.Mesh=Object.Instantiate(source);
                    mesh.name="MyriadFarTile_"+i;
                    mesh.MarkDynamic();
                    mesh.SetIndexBufferParams(total,IndexFormat.UInt16);
                    mesh.subMeshCount=1;
                    // 首次交给 Renderer 前也保有有效索引。启用前会按本相机的掩码覆盖。
                    mesh.SetIndexBufferData(Library.EaveGroups[0],0,0,3,EaveFlags);
                    mesh.SetSubMesh(0,new SubMeshDescriptor(0,3){bounds=bounds,vertexCount=mesh.vertexCount},EaveFlags);
                    mesh.bounds=bounds;
                    page.Draw=PlaceEaves(distant[i],"DeepEavesBatch",mesh,props);
                    page.Draw.forceRenderingOff=true;
                }
                listeningEaves=true;
                RenderPipelineManager.beginCameraRendering+=BeginDistantBatches;
                RenderPipelineManager.endCameraRendering+=EndDistantBatches;
            }
            catch(System.Exception e){DisableDistantBatches(e);}
        }

        private void DisableDistantBatches(System.Exception e)
        {
            ReleaseDistantBatches();
            Debug.LogWarning("[Myriad] distant tile fallback: "+e.Message);
        }

        private void ReleaseDistantBatches()
        {
            if(listeningEaves)
            {
                listeningEaves=false;
                RenderPipelineManager.beginCameraRendering-=BeginDistantBatches;
                RenderPipelineManager.endCameraRendering-=EndDistantBatches;
            }
            if(Library!=null)castSaved=Library.SelectSun(false);
            RestoreDistantPieces();
            if(distantPages==null)return;
            foreach(var page in distantPages)
            {
                if(page==null)continue;
                if(page.Draw)
                {
                    page.Draw.forceRenderingOff=true;
                    Object.Destroy(page.Draw.gameObject);
                }
                if(page.Mesh)Object.Destroy(page.Mesh);
            }
            distantPages=null;
            eaveHidden=null;
            eaveScratch=null;
            eavePlanes=null;
            eaveBounds=null;
        }

        private void RestoreDistantPieces()
        {
            RestoreRoomViews();
            if(eaveDrawing!=0)
            {
                for(int i=0;i<distantPages.Length;++i)
                    if((eaveDrawing&(1<<i))!=0 && distantPages[i].Draw)distantPages[i].Draw.forceRenderingOff=true;
                eaveDrawing=0;
            }
            while(eaveHiddenCount>0)
            {
                var piece=eaveHidden[--eaveHiddenCount];
                eaveHidden[eaveHiddenCount]=null;
                if(piece)piece.forceRenderingOff=false;
            }
        }

        private void EndDistantBatches(ScriptableRenderContext context,Camera camera)
        {
            RestoreDistantPieces();
        }

        // 以旧片的局部盒判定。新入合批的片比已在合批中的片多留 20 厘米，
        // 避免边沿抖动引发重复上传。未通过此判定的片仍由自己的 Renderer 绘制。
        private bool InsideEaves(Bounds bounds,float margin)
        {
            var c=bounds.center;
            var e=bounds.extents;
            for(int i=0;i<6;++i)
            {
                var plane=eavePlanes[i];
                var n=plane.normal;
                float reach=plane.GetDistanceToPoint(c)+Mathf.Abs(n.x)*e.x+Mathf.Abs(n.y)*e.y+Mathf.Abs(n.z)*e.z;
                if(!(reach>margin))return false;
            }
            return true;
        }

        private void BeginDistantBatches(ScriptableRenderContext context,Camera camera)
        {
            // 嵌套绘制、先前相机中断或切换回调顺序均先归还旧片。
            if(!disposed && listeningEaves && camera && (camera.cullingMask&1)!=0)
            {
                try { SelectCasts(); }
                catch(System.Exception e) { DisableDistantBatches(e); return; }
            }
            if(eaveDrawing!=0 || viewCount!=0 || endCount!=0){RestoreDistantPieces();return;}
            if(disposed || !listeningEaves || !camera || !GameCamera.Instance ||
                camera!=GameCamera.Instance.renderCamera || camera.stereoEnabled || (camera.cullingMask&1)==0)return;
            try
            {
                BeginRoomViews(camera);
                var clip=camera.cullingMatrix;
                if(eaveFrame!=Time.frameCount)
                {
                    eaveFrame=Time.frameCount;
                    eaveBudget=65536; // 整帧至多 128 KiB 索引，其余瓦片沿用独立绘制。
                }
                for(int i=0;i<distantPages.Length;++i)
                {
                    var page=distantPages[i];
                    if(!page.Draw || !page.Mesh || !page.Draw.enabled || !page.Draw.gameObject.activeInHierarchy)continue;
                    GeometryUtility.CalculateFrustumPlanes(clip*distant[i].localToWorldMatrix,eavePlanes);
                    int mask=0,count=0;
                    var groups=Library.EaveGroups;
                    for(int j=0;j<page.Parts.Length;++j)
                    {
                        int bit=1<<j;
                        if(!InsideEaves(eaveBounds[j],(page.Mask&bit)!=0 ? .12f : .32f))continue;
                        var piece=page.Parts[j];
                        if(!piece || !piece.enabled || piece.forceRenderingOff || !piece.gameObject.activeInHierarchy)continue;
                        mask|=bit;
                        count+=groups[j].Length;
                    }
                    if((mask&(mask-1))==0)continue;
                    if(mask!=page.Mask)
                    {
                        if(count>eaveBudget)continue;
                        int at=0;
                        for(int j=0;j<groups.Length;++j)
                        {
                            if((mask&(1<<j))==0)continue;
                            var indices=groups[j];
                            System.Array.Copy(indices,0,eaveScratch,at,indices.Length);
                            at+=indices.Length;
                        }
                        var mesh=page.Mesh;
                        mesh.SetIndexBufferData(eaveScratch,0,0,count,EaveFlags);
                        mesh.SetSubMesh(0,new SubMeshDescriptor(0,count){bounds=mesh.bounds,vertexCount=mesh.vertexCount},EaveFlags);
                        eaveBudget-=count;
                        page.Mask=mask;
                    }
                    eaveDrawing|=1<<i;
                    page.Draw.forceRenderingOff=false;
                    for(int j=0;j<page.Parts.Length;++j)
                    {
                        if((mask&(1<<j))==0)continue;
                        var piece=page.Parts[j];
                        eaveHidden[eaveHiddenCount++]=piece;
                        piece.forceRenderingOff=true;
                    }
                }
            }
            catch(System.Exception e){DisableDistantBatches(e);}
        }

        private void UpdateDistance(Vector3 p)
        {
            if(eaveDrawing!=0 || viewCount!=0 || endCount!=0)RestoreDistantPieces();
            int x=Mathf.RoundToInt(p.x/72f), z=Mathf.RoundToInt(p.z/72f);
            if(farLayer==Current && farX==x && farZ==z)return;
            farLayer=Current;
            farX=x;
            farZ=z;
            float y=Height(Current)-(Current==MyriadDeck.Eaves ? 34.6f : Current==MyriadDeck.Gallery ? 22.6f:13.85f);
            for(int i=-1;i<=1;i++)
                for(int j=-1;j<=1;j++)
                {
                    int id=MyriadGrid.Wrap(x+i,3)+3*MyriadGrid.Wrap(z+j,3);
                    distant[id].position=new Vector3((x+i)*72f,y,(z+j)*72f);
                }
        }
    }
}
