using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 照影房同一角色的八份映像共用一帧骨骼与材质。按原子网格把平移后的八份合成一次绘制。
    // 真身投射阴影，镜影保留原有轮廓、照明和遮挡。不可读的静态装备只在换装时从 GPU 取一次。
    internal sealed class MyriadMirrors
    {
        private const int Count=8;
        private readonly Transform group,body;
        private readonly CharacterModel model;
        private readonly DuckovItemAgent held;
        private readonly List<Part> parts=new List<Part>(24);
        private readonly Vector3[] offsets=new Vector3[Count];
        private readonly CombineInstance[][] batches=new CombineInstance[Count+1][];
        private readonly MaterialPropertyBlock look=new MaterialPropertyBlock();
        private readonly MyriadPaper projections;
        private readonly Dictionary<Material,Material> colors=new Dictionary<Material,Material>();
        private int shown;
        private long placement;
        private MeshRenderer figure;
        private int firstFrame;
        internal bool Drawn { get { return shown>0 && figure && figure.enabled && !figure.forceRenderingOff && figure.gameObject.activeInHierarchy; } }
        internal bool Presented { get; private set; }

        private sealed class Part
        {
            internal Renderer Original;
            internal SkinnedMeshRenderer Skin;
            internal Mesh Source;
            internal bool Seen, Figure;
            internal MeshRenderer[] Draws;
            internal Mesh[] Sheets;
            internal Material[] Waiting;
            internal bool Snapshot;
            internal long Placement;
            internal int Images;
            internal Quaternion Rotation;
            internal Vector3 Scale;
        }

        internal MyriadMirrors(Transform parent,CharacterMainControl actor,MyriadPaper paper)
        {
            projections=paper;
            group=parent;
            body=actor.transform;
            model=actor.characterModel;
            held=actor.agentHolder?actor.CurrentHoldItemAgent:null;
            for(int i=1;i<=Count;++i)batches[i]=new CombineInstance[i];
            try
            {
                foreach(var r in actor.characterModel.GetComponentsInChildren<Renderer>(true))
                {
                    if(!r || !r.enabled && !r.gameObject.activeInHierarchy || !BossSignatureFx.IsBody(r,true))continue;
                    var skin=r as SkinnedMeshRenderer;
                    var filter=r is MeshRenderer ? r.GetComponent<MeshFilter>() : null;
                    var mesh=skin ? skin.sharedMesh : filter ? filter.sharedMesh : null;
                    if(!mesh || mesh.vertexCount==0 || mesh.subMeshCount==0)continue;
                    var materials=r.sharedMaterials;
                    // 角色最后一层 CharacterShowBack 是隔墙红网格，并非身体材质。
                    // 让柱子挡住镜影，保留真身自身的遮挡提示，不重复叠画 16 次隔墙轮廓。
                    int solid=materials.Length;
                    while(solid>0 && materials[solid-1] && materials[solid-1].shader &&
                          materials[solid-1].shader.name=="CharacterShowBack")--solid;
                    if(solid==0)continue;
                    if(solid<materials.Length)System.Array.Resize(ref materials,solid);
                    var original=mesh;
                    if(!skin && !mesh.isReadable && projections!=null)mesh=projections.ReadAccessory(mesh);
                    for(int s=0;s<materials.Length;++s)materials[s]=MirrorMaterial(materials[s]);
                    // 头盔、背包和手持件（包括有蒙皮的弓）不能单独充当人物。
                    var part=new Part { Original=r,Skin=skin,Source=mesh,Snapshot=mesh!=original,
                        Figure=skin && !r.GetComponentInParent<DuckovItemAgent>() };
                    parts.Add(part);
                    if(skin)
                    {
                        part.Source=new Mesh {name="MyriadPose"};
                        part.Source.MarkDynamic();
                    }
                    if(skin || mesh.isReadable)Batch(part,materials,mesh.vertexCount);
                    else
                    {
                        // 新装上身到异步数据就绪之间，八个镜位仍能看清每一件装备。
                        if(projections!=null && SystemInfo.supportsAsyncGPUReadback)part.Waiting=materials;
                        part.Draws=new MeshRenderer[Count];
                        for(int i=0;i<Count;++i)
                        {
                            part.Draws[i]=Draw(mesh);
                            part.Draws[i].sharedMaterials=materials;
                        }
                    }
                }
            }
            catch { Release(); throw; }
        }

        // 原角色仍负责投影和额外深度通道。镜影自身保留不透明材质的 Forward / GBuffer 深度写入。
        // 只改镜影副本，同一件装备的八个位置共用一份材质。透明的 ZeroPoint 等效果按原样绘制。
        private Material MirrorMaterial(Material from)
        {
            if(!from || !from.shader || from.FindPass("DepthOnly")<0)return from;
            Material mat;
            if(colors.TryGetValue(from,out mat))return mat;
            mat=new Material(from);
            colors.Add(from,mat);
            mat.SetShaderPassEnabled("DepthOnly",false);
            mat.SetShaderPassEnabled("DepthNormals",false);
            mat.SetShaderPassEnabled("DepthNormalsOnly",false);
            mat.SetShaderPassEnabled("MotionVectors",false);
            return mat;
        }

        // 同一件装备在纸窗和镜中共用一次取回。镜位合并只替换对应的网格，
        // 不重建分身，不打断身体的首显、反击判定和受击胶囊。
        private void Batch(Part part, Material[] materials, int vertices)
        {
            var separate=part.Draws;
            part.Draws=new MeshRenderer[materials.Length];
            part.Sheets=new Mesh[materials.Length];
            for(int s=0;s<materials.Length;++s)
            {
                var sheet=part.Sheets[s]=new Mesh {name="MyriadReflections"};
                if(vertices*Count>=65535)sheet.indexFormat=IndexFormat.UInt32;
                sheet.MarkDynamic();
                part.Draws[s]=Draw(sheet);
                part.Draws[s].sharedMaterial=materials[s];
            }
            if(separate==null)return;
            foreach(var old in separate)
            {
                old.enabled=false;
                Object.Destroy(old.gameObject);
            }
            part.Waiting=null;
        }

        private MeshRenderer Draw(Mesh source)
        {
            var t=MyriadHouse.Child(group,"MirrorPart",BossSignatureFx.CharacterLayer);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source;
            var draw=t.gameObject.AddComponent<MeshRenderer>();
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.enabled=false;
            return draw;
        }

        // 角色改拿枪、切投掷物或重新装配模型时，旧手持件对象会被销毁。只在变化时重取部件。
        internal bool Matches(CharacterMainControl actor)
        {
            return model==actor.characterModel && ReferenceEquals(held,actor.agentHolder?actor.CurrentHoldItemAgent:null);
        }

        internal void Begin()
        {
            // isVisible 只用来确认已经呈现过首帧，不按屏幕边沿遮挡真身或切换受击范围。
            if (!Presented && Drawn && firstFrame<Time.frameCount && figure.isVisible) Presented=true;
            shown=0;
            figure=null;
        }
        internal void Place(Vector3 point)
        {
            var offset=point-body.position;
            // 逐分量精确比较。即使镜位数未变，绕回房间另一侧或换了可见点也必须重合批。
            if(!offsets[shown].Equals(offset))++placement;
            offsets[shown++]=offset;
        }

        internal void Bake()
        {
            var batch=batches[shown];
            foreach(var part in parts)
            {
                var r=part.Original;
                if(r && r.enabled && r.gameObject.activeInHierarchy)part.Seen=true;
                bool on=shown!=0 && part.Seen && r && r.gameObject.activeInHierarchy;
                if(!on)
                {
                    foreach(var draw in part.Draws)draw.enabled=false;
                    continue;
                }
                if(part.Waiting!=null && part.Source)
                {
                    var copy=projections.ReadAccessory(part.Source);
                    if(copy!=part.Source)
                    {
                        part.Source=copy;
                        part.Snapshot=true;
                        Batch(part,part.Waiting,copy.vertexCount);
                    }
                }
                var source=r.transform;
                var block=r.HasPropertyBlock()?look:null;
                if(block!=null)r.GetPropertyBlock(block);
                var scale=part.Skin?Vector3.one:source.lossyScale;
                var position=source.position;
                var rotation=source.rotation;
                if(part.Sheets==null)
                {
                    for(int i=0;i<Count;++i)
                    {
                        var draw=part.Draws[i];
                        draw.enabled=i<shown;
                        if(i>=shown)continue;
                        draw.transform.SetPositionAndRotation(position+offsets[i],rotation);
                        draw.transform.localScale=scale;
                        draw.SetPropertyBlock(block);
                    }
                    continue;
                }
                // 此版本实测 false 保留骨骼的实际米制尺寸，后续仅旋转和平移。true 则需再乘
                // 渲染器缩放，复合弓为 0.00175，直接合批会把它放大约 571 倍。
                if(part.Skin)part.Skin.BakeMesh(part.Source,false);
                // 只有纸窗异步取回后不再写入的附件副本可复用。蒙皮和外部可读网格始终重算。
                // 平移由下方的渲染器承担，每帧仍更新材质块与显隐。
                bool reuse=part.Snapshot && part.Images==shown && part.Placement==placement &&
                    part.Rotation.Equals(rotation) && part.Scale.Equals(scale);
                if(!reuse)
                {
                    part.Images=0;
                    var matrix=Matrix4x4.TRS(Vector3.zero,rotation,scale);
                    for(int i=0;i<shown;++i)
                    {
                        matrix.m03=offsets[i].x;matrix.m13=offsets[i].y;matrix.m23=offsets[i].z;
                        batch[i].mesh=part.Source;
                        batch[i].transform=matrix;
                    }
                }
                for(int s=0;s<part.Draws.Length;++s)
                {
                    var sheet=part.Sheets[s];
                    if(!reuse)
                    {
                        int sub=Mathf.Min(s,part.Source.subMeshCount-1);
                        for(int i=0;i<shown;++i)batch[i].subMeshIndex=sub;
                        sheet.Clear();
                        sheet.CombineMeshes(batch,true,true,false);
                    }
                    var draw=part.Draws[s];
                    draw.transform.position=position;
                    draw.SetPropertyBlock(block);
                    draw.enabled=true;
                    if(!figure && part.Figure && draw && !draw.forceRenderingOff && draw.gameObject.activeInHierarchy &&
                       draw.sharedMaterial && sheet.vertexCount>0 && sheet.GetIndexCount(0)>0)figure=draw;
                }
                if(!reuse && part.Snapshot)
                {
                    part.Rotation=rotation;
                    part.Scale=scale;
                    part.Placement=placement;
                    part.Images=shown;
                }
            }
            if (figure)
            {
                if(firstFrame==0)firstFrame=Time.frameCount;
                return;
            }
            // 迷雾还未揭开或角色尚未装配。没有身体时，地上不能只剩枪和可受击的空气。
            if(shown!=0)
                foreach(var part in parts)foreach(var draw in part.Draws)draw.enabled=false;
            shown=firstFrame=0;
            Presented=false;
        }

        internal void Release()
        {
            foreach(var part in parts)
            {
                if(!ReferenceEquals(part.Skin,null) && part.Source)Object.Destroy(part.Source);
                if(part.Sheets!=null)foreach(var mesh in part.Sheets)if(mesh)Object.Destroy(mesh);
            }
            parts.Clear();
            foreach(var color in colors.Values)if(color)Object.Destroy(color);
            colors.Clear();
        }
    }
}
