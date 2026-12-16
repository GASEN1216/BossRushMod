"""Prepare and attach the six approved Moonwatch display overlays."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

from moonwatch_geometry import batches, expand, read_manifest

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/"Build/mw55/gaps"
STAGE6 = ROOT/"ArtSource/Moonwatch/props-stage6"
EXPECTED = {54:2,55:3,56:24,57:3,58:2,59:3}
STREAM = "Data/Source~/"
PHYSICS = ("Data/states.json", "Data/mechanisms.json", "Data/navigation.json", "Data/print.bytes",
           "Data/collision_boxes.json", "Data/collision_detail.bytes")


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def read(file):
    return json.loads(file.read_bytes())


def dump(file, value):
    file.write_text(json.dumps(value,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8",newline="\n")


def bounds(xyz):
    return np.array([xyz.min(axis=0),xyz.max(axis=0)])


def target_parts(asset, meta, world):
    if asset==55:
        parts=np.flatnonzero(np.isclose(np.linalg.norm(world[:,:3,0],axis=1),.97,atol=.001)).tolist()
        require(len(parts)==11,(meta["tree"],"阶肩岩片数",parts))
        return parts
    index={"T051_M311":0,"T051_M312":2}[meta["label"]]
    size=np.linalg.norm(world[index,:3,:3],axis=0)
    require(np.allclose(sorted(size),[.20,.32,1.47],atol=.005),(meta["label"],size.tolist()))
    return [index]


def fit_tripo(number, meta, reduced, matrix, convert):
    record=read(reduced/f"gap{number:03}.json")
    source=reduced/f"gap{number:03}.bin"
    raw=source.read_bytes()
    require(record["sha256"]==sha(raw),(number,"减面摘要"))
    p=np.frombuffer(raw,"<f4").reshape(-1,3,5)
    require(len(p)==record["triangles"] and len(p)<=(3000 if number==55 else 1500),number)
    w,h,d=record["size"]
    unit=(p[...,:3]-[0,0,h/2])/[w,d,h]
    local=(unit[...,[1,2,0]] if meta["label"]=="T051_M312" else unit[...,[0,2,1]]*[1,1,-1])
    original=local@matrix[:3,:3].T+matrix[:3,3]
    corners=p[...,3:]
    if np.linalg.det(matrix[:3,:3])<0:
        original=original[:,[0,2,1]]
        corners=corners[:,[0,2,1]]
    xyz=convert(original)
    return np.concatenate((xyz,corners[:,[0,2,1]]),axis=2)


def plan(export, out):
    sys.path.insert(0,str(STAGE6))
    from build_overlay import select, replace, tree_to_unity, validate
    assets=out/"assets"
    reduced=out/"reduced"
    assets.mkdir(parents=True,exist_ok=True)
    state=read(export/"states.json")
    lookup={row["path"]:row for g in state["groups"] for row in g["states"]}
    lookup.update((row["path"],row) for row in state["movers"])
    manifest=dict(read_manifest(export),groups={})
    entries={}
    for group,meta,mat,attr,faces,world,tint in batches(export,manifest):
        tree=meta["tree"]
        old_type=None
        if tree=="States/outer.log_01/cut":
            sizes=np.linalg.norm(world[:,:3,:3],axis=1)
            if len(world)==2 and np.allclose(sizes,[2.49,.12,.83],atol=.001):
                old_type="T061_M2733"
            elif np.count_nonzero(np.all(np.isclose(sizes,[.42,.03,.42],atol=.001),axis=1))==18:
                old_type="T061_M2734"
            asset=54 if old_type else None
        elif (tree in {"States/outer.teahouse/open","States/outer.teahouse/shut","Movers/teahouse_board_22"}
              and meta.get("board")=="teahouse_board_22"):
            asset=59
        else:
            asset=select(meta,world)
        if asset is None:
            continue
        label,tree=meta["label"],meta["tree"]
        require(not mat.get("map") and not mat.get("blend") and label not in entries,(label, "选中对象非纯顶点色"))
        orig_xyz, orig_faces=expand(attr,faces,world)
        old_bounds=bounds(orig_xyz[:,[0,2,1]])
        base={"asset":asset,"tree":tree,"path":meta["path"],"group":group,"region":meta["region"],
              "sourceVertices":len(orig_xyz),"sourceTriangles":len(orig_faces),"branchGeometrySha256":lookup[tree]["geometrySha256"],
              "branchSolidsSha256":sha(json.dumps(lookup[tree]["solids"],separators=(",",":")).encode()),
              "sourceBounds_m":old_bounds.tolist()}
        if asset in {55,58}:
            require(len(orig_faces)==len(faces)*len(world),(label,"原面流分段"))
            parts=target_parts(asset,meta,world)
            pieces=[]
            records=[]
            for part in parts:
                source, _=expand(attr,faces,world[part:part+1])
                fitted=fit_tripo(asset,meta,reduced,world[part],tree_to_unity)
                shape=bounds(fitted[...,:3].reshape(-1,3))
                original=bounds(source[:,[0,2,1]])
                beyond=np.maximum(original[0]-shape[0],shape[1]-original[1]).max()
                require(beyond<=.1,(label,part,"越界",beyond))
                records.append({"part":part,"sourceBounds_m":original.tolist(),"visualBounds_m":shape.tolist(),
                                "excess_m":float(max(0,beyond)),"matrix":world[part].tolist()})
                pieces.append(fitted)
            data=np.concatenate(pieces)
            cap=512 if asset==55 else 256
            map_name=f"Prop_{cap}_gap{asset:03}.png"
            require((reduced/map_name).is_file(),map_name)
            (assets/map_name).write_bytes((reduced/map_name).read_bytes())
            base["mapSha256"]=sha((assets/map_name).read_bytes())
            base["parts"]=records
            base["gapDisplay"]={"id":f"gap{asset:03}","cap":cap,"map":"Textures/Materials/"+map_name,
                                   "cuts":[[i*len(faces),len(faces)] for i in parts]}
        else:
            data=replace(asset,dict(meta,label=old_type) if old_type else meta,mat,attr,faces,world,tint)
            validate(data,label)
            base["detail"]={"object":label,"pivot":None,"gapAsset":asset}
        shape=bounds(data[...,:3].reshape(-1,3))
        excess=np.maximum(np.maximum(old_bounds[0]-shape[0],shape[1]-old_bounds[1]),0)
        require(excess.max()<=.1 and np.isfinite(data).all(),(label,"组合越界",excess.tolist()))
        raw=np.ascontiguousarray(data,dtype="<f4").tobytes()
        filename=f"mw55_gap_{asset}_{label}.bin"
        (assets/filename).write_bytes(raw)
        entry=base.get("gapDisplay",base.get("detail"))
        entry.update(file=filename,vertices=len(data)*3)
        base.update(sha256=sha(raw),visualTriangles=len(data),visualBounds_m=shape.tolist(),excess_m=excess.tolist())
        entries[label]=base
    actual=Counter(r["asset"] for r in entries.values())
    require(actual==EXPECTED,("目标数",actual))
    moved={row["path"]:row for row in state["movers"] if any(e["tree"]==row["path"] for e in entries.values())}
    dump(out/"plan.json",{"exportManifestSha256":sha((export/"manifest.json").read_bytes()),
                          "exportStatesSha256":sha((export/"states.json").read_bytes()),
                          "targets":entries,"movers":moved,"counts":actual,
                          "reduced":{str(n):read(reduced/f"gap{n:03}.json") for n in (55,58)}})
    print("MOONWATCH_GAPS_PLAN_OK",len(entries),dict(actual),sum(e["visualTriangles"] for e in entries.values()),flush=True)


def sync(author, out):
    plan=read(out/"plan.json")
    target=author/"Data/sync.json"
    index=read(target)
    original=target.read_bytes()
    require(sha((author/"Data/manifest.json").read_bytes())==plan["exportManifestSha256"],"作者 manifest 与补件输入不一致")
    require(sha((author/"Data/states.json").read_bytes())==plan["exportStatesSha256"],"作者状态与补件输入不一致")
    core={label:entry["replacement"] for label,entry in index["objects"].items() if entry.get("replacement")}
    kinds={entry["id"] for entry in core.values()}
    require(len(kinds)==817,"核心换模数量")
    evidence={k:sha((author/k).read_bytes()) for k in PHYSICS}
    require(all(index["files"][k]==v for k,v in evidence.items()),"碰撞或导航输入摘要变动")
    payload={}
    for label,row in plan["targets"].items():
        entry=index["objects"][label]
        require((entry["group"],entry["tree"],entry["path"],entry["vertices"],entry["triangles"])==
                (row["group"],row["tree"],row["path"],row["sourceVertices"],row["sourceTriangles"]),(label,"作者对象不符"))
        require(index["trees"][entry["tree"]]["geometry"]==row["branchGeometrySha256"],(label,"分支几何漂移"))
        require(not entry.get("replacement"),label)
        field="gapDisplay" if "gapDisplay" in row else "detail"
        spec=row[field]
        require(field not in entry or entry[field]==spec,(label,"和原显示修饰冲突"))
        file=spec["file"]
        raw=(out/"assets"/file).read_bytes()
        require(sha(raw)==row["sha256"],file)
        payload[STREAM+file]=raw
        if field=="gapDisplay":
            tex=spec["map"]
            albedo=(out/"assets"/Path(tex).name).read_bytes()
            require(sha(albedo)==row["mapSha256"],tex)
            payload[tex]=albedo
        entry[field]=spec
    for name,raw in sorted(payload.items()):
        file=author/name
        file.parent.mkdir(parents=True,exist_ok=True)
        if not file.is_file() or file.read_bytes()!=raw:
            file.write_bytes(raw)
        index["files"][name]=sha(raw)
    require(target.read_bytes()==original,"同步期间作者输入被改动")
    updated=json.dumps(index,ensure_ascii=False,separators=(",",":")).encode()
    target.write_bytes(updated)
    require(all(sha((author/name).read_bytes())==d for name,d in evidence.items()),"硬面/导航被改写")
    require({label:entry["replacement"] for label,entry in index["objects"].items() if entry.get("replacement")}==core,
            "核心换模数据被改写")
    dump(out/"synced.json",{"sourceSyncSha256":sha(original),"finalSyncSha256":sha(updated),
         "files":{k:sha(v) for k,v in payload.items()},"samePhysics":evidence,"core":len(kinds),"coreInstances":len(core)})
    print("MOONWATCH_GAPS_SYNC_OK",len(plan["targets"]),len(payload),len(kinds),len(core),flush=True)


def apply_blender(rows, mesh_data, material, folder=OUT):
    """Update review meshes after exporting the author proxies and collision input."""
    import bpy
    plan=read(folder/"plan.json")
    objects={obj.name:obj for name in ("States","Movers") for obj in rows[name]}
    materials={}
    for label,row in plan["targets"].items():
        obj=objects[label]
        old=obj.data
        require(len(old.vertices)==row["sourceVertices"] and len(old.polygons)==row["sourceTriangles"],
                (label,"Blender 原对象漂移"))
        obj["originalMesh"]=old
        if "gapDisplay" in row:
            spec=row["gapDisplay"]
            keep=np.ones(len(old.polygons),dtype=bool)
            for first,length in spec["cuts"]:
                keep[first:first+length]=False
            vertices=np.empty((len(old.vertices),3),"f4")
            old.vertices.foreach_get("co",vertices.ravel())
            tris=np.empty((len(old.polygons),3),dtype="i4")
            old.polygons.foreach_get("vertices",tris.ravel())
            color=np.empty((len(old.loops),4),"f4")
            old.color_attributes[0].data.foreach_get("color",color.ravel())
            retained=mesh_data(label+"_retained",vertices,tris[keep],color[np.repeat(keep,3)])
            retained.materials.append(old.materials[0])
            obj.data=retained
            mat=materials.get(row["asset"])
            if mat is None:
                tex=Path(spec["map"]).name
                mat=material(dict(name=spec["id"],map=tex,blend=False,double=False,rgb=[1,1,1],alpha=1),folder/"assets",False)
                materials[row["asset"]]=mat
            data=np.fromfile(folder/"assets"/spec["file"],"<f4").reshape(-1,3,5)[:,[0,2,1]].reshape(-1,5)
            points,indices=np.unique(data,axis=0,return_inverse=True)
            mesh=mesh_data("Gap_"+label,points[:,[0,2,1]],indices.reshape(-1,3),None,data[:,3:])
            mesh.polygons.foreach_set("use_smooth",np.ones(len(mesh.polygons),dtype=bool))
            new=bpy.data.objects.new("Gap_"+label,mesh)
            obj.users_collection[0].objects.link(new)
            new.parent=obj.parent
            new.matrix_parent_inverse=obj.matrix_parent_inverse.copy()
            new.matrix_basis=obj.matrix_basis.copy()
            new.hide_viewport=obj.hide_viewport
            new.hide_render=obj.hide_render
            for key in ("region","semantic","active","tree"):
                new[key]=obj[key]
        else:
            spec=row["detail"]
            data=np.fromfile(folder/"assets"/spec["file"],"<f4").reshape(-1,3,7)[:,[0,2,1]].reshape(-1,7)
            mesh=mesh_data("Gap_"+label,data[:,[0,2,1]],np.arange(len(data)).reshape(-1,3),data[:,3:])
            new=obj
            mat=old.materials[0]
        mesh.materials.append(mat)
        new.data=mesh
        new["gapAsset"]=row["asset"]
        new["gapSource"]=label
    bpy.context.scene["moonwatchGapManifest"]=plan["exportManifestSha256"]
    return plan["counts"]


def check_blender(objects, export, folder=OUT):
    """Verify the reloaded review meshes without replacing the standard source or collision checks."""
    import bpy
    require("moonwatchGapManifest" in bpy.context.scene,"缺 5.4 补件场景标记")
    plan=read(folder/"plan.json")
    require(bpy.context.scene["moonwatchGapManifest"]==plan["exportManifestSha256"]==
            sha((export/"manifest.json").read_bytes()),"补件 Blender/白模版本")
    actual={obj["gapSource"]:obj for obj in objects.values() if "gapSource" in obj}
    require(actual.keys()==plan["targets"].keys(),"补件显示对象数量或标签")
    maps=set()
    for label,row in plan["targets"].items():
        obj=actual[label]
        mesh=obj.data
        textured="gapDisplay" in row
        spec=row["gapDisplay"] if textured else row["detail"]
        original=objects[label]
        require("originalMesh" in original and obj["gapAsset"]==row["asset"] and
                obj.parent==original.parent and obj["tree"]==row["tree"],(label,"源代理或姿态挂点"))
        stride=5 if textured else 7
        raw=(folder/"assets"/spec["file"]).read_bytes()
        require(sha(raw)==row["sha256"],label)
        expected=np.frombuffer(raw,"<f4").reshape(-1,3,stride)[:,[0,2,1]].reshape(-1,stride)
        require(len(mesh.polygons)*3==spec["vertices"],(label,"显示面数"))
        verts=np.empty((len(mesh.vertices),3),"f4")
        ids=np.empty(len(mesh.loops),"i4")
        mesh.vertices.foreach_get("co",verts.ravel())
        mesh.loops.foreach_get("vertex_index",ids)
        require(np.array_equal(verts[ids],expected[:,[0,2,1]]),(label,"显示面角位置"))
        if textured:
            uv=np.empty((len(ids),2),"f4")
            mesh.uv_layers.active.data.foreach_get("uv",uv.ravel())
            require(np.array_equal(uv,expected[:,3:]),(label,"Tripo UV"))
            image=next(node.image for node in mesh.materials[0].node_tree.nodes if node.type=="TEX_IMAGE")
            require(image.name==Path(spec["map"]).name and bool(image.packed_file),(label,"Tripo 图"))
            maps.add(mesh.materials[0].name)
            retained=original.data
            old=original["originalMesh"]
            keep=np.ones(len(old.polygons),bool)
            for start,length in spec["cuts"]:
                keep[start:start+length]=False
            old_loops=np.empty(len(old.loops),"i4")
            old.loops.foreach_get("vertex_index",old_loops)
            indices=np.empty(len(retained.loops),"i4")
            retained.loops.foreach_get("vertex_index",indices)
            require(np.array_equal(indices,old_loops[np.repeat(keep,3)]),(label,"剩余面序"))
        else:
            rgba=np.empty((len(ids),4),"f4")
            mesh.color_attributes["Color"].data.foreach_get("color",rgba.ravel())
            require(np.array_equal(rgba,expected[:,3:]),(label,"程序件颜色"))
    return maps


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action",choices=["plan","sync"])
    parser.add_argument("--export",type=Path,default=ROOT/"Build/mw054/export")
    parser.add_argument("--out",type=Path,default=OUT)
    parser.add_argument("--author",type=Path,default=ROOT.parent/"duckov_modding-main/UnityFiles/BossRush/Assets/Moonwatch")
    args=parser.parse_args()
    if args.action=="plan":
        plan(args.export,args.out)
    else:
        sync(args.author,args.out)


if __name__=="__main__":
    main()
