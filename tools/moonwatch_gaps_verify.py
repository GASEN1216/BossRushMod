"""Read the six gap meshes, their hard colliders and the four TextAssets from the actual bundles."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw
import UnityPy

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"Build/mw55/gaps"
DEFAULT=ROOT.parent/"duckov_modding-main/UnityFiles/BossRush/MoonwatchRaidExport"


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def digest(raw):
    return hashlib.sha256(raw).hexdigest()


def file_digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream,"sha256").hexdigest()


def read_json(path):
    return json.loads(path.read_bytes())


def objtype(ptr):
    return ptr.deref().type.name


def xyzw(value):
    return tuple(float(getattr(value,k)) for k in ("x","y","z","w") if hasattr(value,k))


def tip(go):
    return next(pair.component.read() for pair in go.m_Component if objtype(pair.component)=="Transform")


def sons(transform):
    for ptr in transform.m_Children:
        child=ptr.read()
        yield child.m_GameObject.read(),child


def locate(transform,path):
    for component in path.split("/"):
        transform=next((child for go,child in sons(transform) if go.m_Name==component),None)
        if transform is None:
            return None
    return transform


def component(go,kind):
    return next((item.component.read() for item in go.m_Component if objtype(item.component)==kind),None)


def root(env):
    objs=[o for o in env.objects if o.type.name=="GameObject" and o.peek_name()=="MoonwatchWorld"]
    require(len(objs)==1,("实际场景根",len(objs)))
    return tip(objs[0].read())


def signature_tree(transform,path):
    result=Counter()
    if transform is None:
        return result
    def visit(t,spaces):
        pose=tuple(round(x,6) for block in [t.m_LocalPosition,t.m_LocalRotation,t.m_LocalScale] for x in xyzw(block))
        spaces=(*spaces,pose)
        go=t.m_GameObject.read()
        for part in go.m_Component:
            kind=objtype(part.component)
            if not kind.endswith("Collider"):
                continue
            obj=part.component.read()
            if kind=="BoxCollider":
                shape=(*xyzw(obj.m_Center),*xyzw(obj.m_Size))
            elif kind=="MeshCollider":
                m=obj.m_Mesh.read()
                shape=(bool(obj.m_Convex),m.m_VertexData.m_VertexCount,
                       digest(bytes(m.m_VertexData.m_DataSize)+bytes(m.m_IndexBuffer)))
            elif kind=="SphereCollider":
                shape=(*xyzw(obj.m_Center),float(obj.m_Radius))
            elif kind=="CapsuleCollider":
                shape=(*xyzw(obj.m_Center),float(obj.m_Radius),float(obj.m_Height),int(obj.m_Direction))
            else:
                raise ValueError((path,go.m_Name,kind))
            result[(kind,bool(obj.m_IsTrigger),bool(obj.m_Enabled),int(go.m_Layer),spaces,shape)]+=1
        for _,child in sons(t):
            visit(child,spaces)
    visit(transform,())
    return result


def textures(env):
    maps={}
    for obj in env.objects:
        if obj.type.name!="Texture2D":
            continue
        name=obj.peek_name()
        if name not in {"Prop_512_gap055","Prop_256_gap058"}:
            continue
        tex=obj.read()
        edge=int(name.split("_")[1])
        require((tex.m_Width,tex.m_Height)==(edge,edge) and tex.m_TextureFormat==10 and
                tex.m_StreamingMipmaps and tex.m_MipCount==edge.bit_length(), name)
        maps[name]={"size":[tex.m_Width,tex.m_Height],"format":"BC1","streaming":True,"mips":tex.m_MipCount}
    require(len(maps)==2,("实包 Tripo 补件贴图数",list(maps)))
    return maps


def verify_mesh(transform,label,row,out):
    textured="gapDisplay" in row
    prefix="VIS_Gap_" if textured else "VIS_GapDetail_"
    spec=row["gapDisplay"] if textured else row["detail"]
    t=locate(transform,f'{row["tree"]}/Visual/{row["region"]}/{prefix}{label}')
    require(t is not None,(label,"实包显示节点"))
    go=t.m_GameObject.read()
    require(not any(objtype(p.component).endswith("Collider") for p in go.m_Component), (label,"显示网格带额外实体"))
    mesh=component(go,"MeshFilter").m_Mesh.read()
    channels=mesh.m_VertexData.m_Channels
    require([(i,v.offset,v.dimension&15,v.format) for i,v in enumerate(channels) if v.dimension&15]==
            [(0,0,3,0),(1,12,4,3),(3,16,4,2),(4,20,2,1)],(label,"成品顶点通道"))
    vt=mesh.m_VertexData.m_VertexCount
    vb=bytes(mesh.m_VertexData.m_DataSize)
    require(len(vb)==24*vt and mesh.m_IndexFormat==(0 if vt<=65535 else 1),(label,"成品通道/索引字节"))
    sub,=mesh.m_SubMeshes
    indices=np.frombuffer(bytes(mesh.m_IndexBuffer),"<u2" if mesh.m_IndexFormat==0 else "<u4",
                          offset=sub.firstByte,count=sub.indexCount)+sub.baseVertex
    xyz=np.ndarray((vt,3),dtype="<f4",buffer=vb,strides=(24,4))
    expected=np.fromfile(out/"assets"/spec["file"],"<f4").reshape(-1,5 if textured else 7)
    require(len(expected)==sub.indexCount==row["visualTriangles"]*3,(label,"成品三角计数"))
    require(np.max(np.abs(xyz[indices]-expected[:,:3]))<.00003,(label,"成品位置"))
    uv_error=None
    if textured:
        uv=np.ndarray((vt,2),dtype="<f2",buffer=vb,offset=20,strides=(24,2))[indices]
        difference=np.abs(uv.astype("<f4")-expected[:,3:])
        # Unity writes ties toward the upper sample. Both nearest half values meet the format's error bound.
        require(np.all(difference<=np.abs(np.spacing(uv)).astype("<f4")*.5+1e-7),(label,"成品 UV"))
        uv_error=float(difference.max())
    else:
        rgb=np.ndarray((vt,4),dtype="u1",buffer=vb,offset=16,strides=(24,1))
        require(np.max(np.abs(rgb[indices]/255-expected[:,3:]))<=1.001/255,(label,"成品顶点颜色"))
    lo,hi=xyz.min(0),xyz.max(0)
    old_lo,old_hi=np.array(row["sourceBounds_m"])
    beyond=float(np.maximum(np.maximum(old_lo-lo,hi-old_hi),0).max())
    require(beyond<=.1,(label,"成品越界",beyond))
    return {"path":row["tree"],"name":go.m_Name,"vertices":vt,"triangles":row["visualTriangles"],"type":"Tripo" if textured else "procedural",
            "maxExcess_m":beyond,"vertexStride":24,"uvFormat":"Float16","maxUVQuantization":uv_error,"meshChannels":["Position","Normal","Color","TexCoord0"]}


def textassets(env, author):
    wanted={k:(author/"Data"/filename) for k,filename in
            {"states":"states.json","navigation":"navigation.json","mechanisms":"mechanisms.json","print":"print.bytes"}.items()}
    observed={}
    for obj in env.objects:
        if obj.type.name!="TextAsset" or obj.peek_name() not in wanted:
            continue
        a=obj.read()
        data=a.m_Script
        if isinstance(data,str):
            data=data.encode("utf-8","surrogateescape")
        observed[a.m_Name]=digest(data)
    require(observed=={k:file_digest(f) for k,f in wanted.items()},("实际四份 TextAsset",observed))
    return observed


def bundle(out, current, previous, author):
    plan=read_json(out/"plan.json")
    paths=sorted({r["tree"] for r in plan["targets"].values()})
    old=UnityPy.load(str(previous))
    old_root=root(old)
    prior={key:signature_tree(locate(old_root,key+"/Collision"),key) for key in paths}
    del old_root,old
    new=UnityPy.load(str(current))
    current_root=root(new)
    branches={}
    for key in paths:
        before=prior[key]
        after=signature_tree(locate(current_root,key+"/Collision"),key)
        require(before==after,(key,"硬碰撞配置变动",sum((before-after).values()),sum((after-before).values())))
        branches[key]=sum(after.values())
    maps=textures(new)
    checks={label:verify_mesh(current_root,label,row,out) for label,row in plan["targets"].items()}
    payload={"bundleSha256":file_digest(current),"previousBundleSha256":file_digest(previous),
             "sameCollisionComponents":branches,"models":checks,"textures":maps,"textAssets":textassets(new,author)}
    (out/"bundle-audit.json").write_text(json.dumps(payload,ensure_ascii=False,indent=2)+"\n",encoding="utf-8",newline="\n")
    print("MOONWATCH_GAPS_BUNDLE_OK",len(checks),len(branches),sum(branches.values()),len(maps),flush=True)


def sheets(out):
    source=out/"views"
    camera=read_json(source/"camera-audit.json")
    require(sorted(v["asset"] for v in camera["views"])==list(range(54,60)),"六件机位报告")
    font=ImageDraw.ImageDraw(Image.new("RGB",(1,1))).getfont()
    measures={}
    for n in range(54,60):
        a=Image.open(source/f"{n}_before.png").convert("RGB")
        b=Image.open(source/f"{n}_after.png").convert("RGB")
        require(a.size==b.size==(1280,720),n)
        delta=ImageChops.difference(a,b)
        extent=delta.getbbox()
        changed=int(np.count_nonzero(np.max(np.asarray(delta),axis=2)>3))
        require(extent and changed>=10,(n,"未见模型变化",changed))
        canvas=Image.new("RGB",(2560,752),(27,30,35))
        draw=ImageDraw.Draw(canvas)
        draw.text((14,10),f"{n} / Whitebox",font=font,fill=(242,239,234))
        draw.text((1294,10),f"{n} / 5.4 replacement",font=font,fill=(242,239,234))
        canvas.paste(a,(0,32))
        canvas.paste(b,(1280,32))
        canvas.save(out/f"{n}-compare.png")
        measures[n]={"pixelsChangedAbove3":changed,"differenceBox":extent}
    (out/"view-comparison.json").write_text(json.dumps(measures,indent=2)+"\n",encoding="utf-8",newline="\n")
    print("MOONWATCH_GAPS_SHEETS_OK",len(measures),flush=True)


if __name__=="__main__":
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("action",choices=["bundle","sheets"])
    cli.add_argument("--out",type=Path,default=OUT)
    cli.add_argument("--bundle",type=Path,default=DEFAULT/"moonwatch_raid")
    cli.add_argument("--previous",type=Path,default=DEFAULT/"pre55/moonwatch_raid")
    cli.add_argument("--author",type=Path,default=DEFAULT.parent/"Assets/Moonwatch")
    args=cli.parse_args()
    if args.action=="bundle":
        bundle(args.out,args.bundle,args.previous,args.author)
    else:
        sheets(args.out)
