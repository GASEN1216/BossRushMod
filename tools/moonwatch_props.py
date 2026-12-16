"""按 kind 或唯一节点路径替换显示网格。源 GLB、硬面、实体表和条件格不参与换模。"""
import hashlib
import json
from pathlib import Path

import numpy as np


# 场景件的目录、成品包围盒（东向、向上、北向），与溶洞和河滩槽共用。
SCENERY = {
    'karst_boulder': ('15_karst_rocks', [2.071461, 2.2007148, 1.8504297]),
    'karst_column': ('15_karst_rocks', [3.9808962, 4.5002547, 3.9337217]),
    'karst_ledge': ('15_karst_rocks', [2.8247865, 1.7337085, 3.0040469]),
    'karst_stalagmites': ('15_karst_rocks', [2.2073144, 2.5030568, 2.2370986]),
    'karst_wall_slab': ('15_karst_rocks', [3.7516829, 4.0009855, 3.8757106]),
    'driftwood_log': ('16_driftwood', [4.001224, 1.1404703, 1.6735358]),
    'driftwood_pile': ('16_driftwood', [3.504866, 2.4542756, 3.0675582]),
    'driftwood_stump': ('16_driftwood', [2.1970884, 1.188076, 2.1735047]),
    'capsized_boat_b': ('17_capsized_boat', [4.1989751, 1.1409364, 2.1386741]),
    'oil_drum_raft': ('45_oil_drum_raft', [2.9963239, 1.6831451, 2.9909414]),
}


def prop_catalog(root):
    catalog = json.loads((root/'tripo/map_props/map_props_record.json').read_bytes())
    for key,(name,dimensions) in SCENERY.items():
        catalog['scenery/'+key] = dict(
            id=key,status='accepted',unitySize_xyz_m=dimensions,
            fit=dict(scale=1.,turned90=False),
            files=dict(fbx=key+'.fbx',albedo=key+'_Albedo.png'),folder='../'+name)
    return catalog


def generate_mapping(root):
    slots = json.loads((root/'export/prop_kinds.json').read_bytes())
    catalog = prop_catalog(root)
    accepted = {row['id'] for row in catalog.values() if row.get('status')=='accepted'}
    pairs = {'kind:'+k:v for k,v in sorted(slots['kinds'].items())}
    if pairs != {'kind:tp_'+key:key for key in accepted}:
        raise ValueError('种类表与已验收记录不一致')
    (root/'prop_models.json').write_text(json.dumps(pairs,indent=2)+'\n',encoding='utf8')


def mapping(root):
    f = root/'prop_models.json'
    data = json.loads(f.read_bytes()) if f.exists() else {}
    if not isinstance(data,dict) or not all(isinstance(v,str) for v in data.values()):
        raise ValueError('prop_models.json 应为节点路径到 p 编号的对象')
    return data


def shape(fbx, row):
    import bpy
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(fbx),use_image_search=False)
    imported = set(bpy.data.objects)-before
    try:
        arrays = []
        for obj in sorted(imported,key=lambda x:x.name):
            if obj.type!='MESH':
                continue
            mesh = obj.data
            mesh.calc_loop_triangles()
            loops = np.array([i for tri in mesh.loop_triangles for i in tri.loops])
            mat = np.asarray(obj.matrix_world)
            xyz = np.array([v.co[:] for v in mesh.vertices])@mat[:3,:3].T+mat[:3,3]
            uv = np.array([v.uv[:] for v in mesh.uv_layers.active.data])
            arrays.append(np.column_stack((xyz[[c.vertex_index for c in mesh.loops]],uv))[loops])
        data = np.concatenate(arrays)
        fit = row['fit']
        expected = np.array(row['unitySize_xyz_m'])[[0,2,1]]
        xyz = data[:,:3]
        # 已验收 FBX 通常已烘入 fit。按成品尺寸验证，原始尺度的 FBX 才再套一次。
        baked = np.allclose(np.ptp(xyz,axis=0),expected,atol=.003,rtol=.001)
        if not baked:
            xyz *= fit['scale']
            if fit['turned90']:
                xyz[:,:2] = xyz[:,[1,0]]*[-1,1]
        if not np.allclose(np.ptp(xyz,axis=0),expected,atol=.003,rtol=.001):
            raise ValueError(('FBX 与 fit 不符',row['id'],np.ptp(xyz,axis=0),expected))
        return data,baked
    finally:
        for obj in imported:
            bpy.data.objects.remove(obj,do_unlink=True)


def apply(root, out, objects, mesh_data, material):
    pairs = mapping(root)
    if not pairs:
        return {}
    names = {p:v for p,v in pairs.items() if p.startswith('kind:')}
    entries = apply_kinds(root,out,objects,mesh_data,material,names) if names else {}
    pairs = {k:v for k,v in pairs.items() if k not in names}
    root = root/'tripo/map_props'
    catalog = json.loads((root/'map_props_record.json').read_bytes())
    by_id = {v['id']:(k,v) for k,v in catalog.items() if v.get('status')=='accepted'}
    errors = []
    for path,key in pairs.items():
        targets = [o for o in objects if path in (o.get('path'),o.get('path','')+'/'+o.name)]
        if len(targets)!=1 or key not in by_id:
            errors.append((path,key,'目标数量',len(targets),'已验收',key in by_id))
            continue
        obj = targets[0]
        folder,rec = by_id[key]
        fbx = root/folder/rec['files']['fbx']
        tex = root/folder/rec['files']['albedo']
        points,baked = shape(fbx,rec)
        xyz = points[:,:3]
        old = np.array([p.co[:] for p in obj.data.vertices])
        def heel(v):
            p = (v.min(0)+v.max(0))*.5
            p[2] = v[:,2].min()
            return p
        xyz += heel(old)-heel(xyz)
        excess = np.maximum(old.min(0)-xyz.min(0),xyz.max(0)-old.max(0))
        if excess.max()>.1:
            errors.append((path,key,'越界 m',excess.tolist()))
            continue
        if obj.name in entries:
            raise ValueError('重复替换 '+path)
        count = len(xyz)
        cap = max(rec['texture'])
        if cap not in (512,1024,2048):
            raise ValueError(('贴图上限',key,cap))
        obj['originalMesh'] = obj.data
        face = np.arange(count,dtype='i4').reshape(-1,3)
        obj.data = mesh_data(key,xyz,face,np.ones((count,4)),points[:,3:])
        obj.data.materials.append(material(dict(name='Prop_'+key,map=tex.name,blend=False,double=False,
                                               rgb=[1,1,1],alpha=1),tex.parent,False))
        file = 'prop_'+obj.name+'.bin'
        raw = points[:,[0,2,1,3,4]].reshape(-1,3,5)[:,[0,2,1]].astype('<f4').tobytes()
        (out/'fbx'/file).write_bytes(raw)
        entries[obj.name] = dict(path=path,id=key,file=file,vertices=count,cap=cap,baked=baked,origin=[0,0,0],yaw=0,triangles=count//3,
            texture=tex.relative_to(root).as_posix(),sha256=hashlib.sha256(raw).hexdigest(),
            albedoSha256=hashlib.sha256(tex.read_bytes()).hexdigest(),excess=excess.tolist(),
            sourceBox=np.ptp(old,axis=0).tolist(),resultBox=np.ptp(xyz,axis=0).tolist())
    if errors:
        raise ValueError(('换模 FAIL',errors))
    (out/'fbx/moonwatch_props.json').write_text(json.dumps(entries,ensure_ascii=False,indent=2),encoding='utf8')
    return entries


def apply_kinds(root,out,objects,mesh_data,material,pairs):
    from mathutils import Matrix
    cache = root/'fbx/reduced'
    catalog = prop_catalog(root)
    accepted = {v['id']:(k,v) for k,v in catalog.items() if v.get('status')=='accepted'}
    shared, entries = {}, {}
    for obj in objects:
        path = 'kind:'+obj.get('modelKind','')
        if path not in pairs:
            continue
        key = pairs[path]
        folder,row = accepted[key]
        if key not in shared:
            stamp = json.loads((cache/(key+'.json')).read_bytes())
            binary = cache/(key+'.bin')
            assert stamp['source']==signature(root/'tripo/map_props'/row.get('folder',folder)/row['files']['fbx'])
            assert stamp['sha256']==signature(binary)
            points = np.fromfile(binary,'<f4').reshape(-1,5)
            xyz = points[:,:3]
            assert len(points)//3<=budget(row)[0]
            # 面角 UV 与顶点分别存，焊回同位置同 UV，Blender 和 Unity 均按 kind 共享。
            unique,indices = np.unique(points,axis=0,return_inverse=True)
            face = indices.reshape(-1,3).astype('i4')
            me = mesh_data('Prop_'+key,unique[:,:3],face,None,points[:,3:])
            tex = cache/(key+'.png')
            me.materials.append(material(dict(name='Prop_'+key,map=tex.name,blend=False,double=False,
                                                rgb=[1,1,1],alpha=1),cache,False))
            file = 'prop_'+key+'.bin'
            raw = points[:,[0,2,1,3,4]].reshape(-1,3,5)[:,[0,2,1]].astype('<f4').tobytes()
            (out/'fbx'/file).write_bytes(raw)
            rec = dict(path=path,id=key,file=file,vertices=len(xyz),triangles=len(face),
                       cap=budget(row)[1],baked=stamp['baked'],texture='fbx/reduced/'+tex.name,
                       sha256=hashlib.sha256(raw).hexdigest(),albedoSha256=signature(tex),
                       resultBox=np.ptp(xyz,axis=0).tolist(),unique=len(unique))
            shared[key] = me,rec,xyz
        me,rec,xyz = shared[key]
        old = np.array([p.co[:] for p in obj.data.vertices])
        yaw = obj['modelYaw']
        rot = Matrix.Rotation(yaw,4,'Z')
        axes = np.array(rot)[:3,:3]
        # 只对保留旧轮廓的替换件缩放。先反变换到原代理局部系，再以底中心落位。
        profile = 'profileSize' in obj
        slope = float(obj.get('slope',0))
        if slope:
            axes[2,1 if obj['across'] else 0] = slope
        aligned = old @ np.linalg.inv(axes).T if slope else old @ axes
        center = (aligned.min(0)+aligned.max(0))*.5
        center[2] = aligned[:,2].min()
        origin = axes @ center
        size = np.ptp(aligned,axis=0)
        target = np.array(obj['profileSize'])[[0,2,1]] if profile else np.ptp(xyz,axis=0)
        scale = target/np.ptp(xyz,axis=0) if profile else np.ones(3)
        shape = xyz*scale
        excess = np.maximum(aligned.min(0)-center-shape.min(0),shape.max(0)+center-aligned.max(0))
        if excess.max()>.001 or not np.allclose(size,target,atol=.002):
            raise ValueError(('换模越界',key,excess,size,target))
        obj['originalMesh'] = obj.data
        obj.data = me
        # 斜坡保持垂直的立柱。Blender 父逆矩阵可保留剪切，Unity 用两级正交旋转夹缩放。
        pose = {}
        if profile:
            tr = axes @ np.diag(scale)
            local = tr[[0,2,1]][:,[0,2,1]]
            pose['linear'] = local.tolist()
            if slope:
                import bpy
                assert obj.parent is None and np.linalg.det(local)>0
                frame = bpy.data.objects.new('Crest_'+obj['slotId'],None)
                obj.users_collection[0].objects.link(frame)
                obj.parent = frame
                obj.matrix_parent_inverse = Matrix.Translation(origin) @ Matrix(tr).to_4x4()
                u,sc,v = np.linalg.svd(local)
                if np.linalg.det(u)<0:
                    u[:,-1]*=-1
                    v[-1]*=-1
                def rotation(m):
                    q = Matrix(m).to_quaternion()
                    return [q.x,q.y,q.z,q.w]
                pose.update(frame=rotation(u),scale=sc.tolist(),turn=rotation(v))
            else:
                pose['scale']=scale[[0,2,1]].tolist()
                obj.matrix_basis = Matrix.Translation(origin) @ Matrix(tr).to_4x4()
        else:
            obj.matrix_basis = Matrix.Translation(origin) @ rot
        entries[obj.name] = dict(rec,origin=origin[[0,2,1]].tolist(),yaw=yaw,slotId=obj['slotId'],
                                 excess=excess.tolist(),sourceBox=size.tolist(),**pose)
    assert {v['path'] for v in entries.values()}==set(pairs), '没有匹配全部 kind'
    return entries


def budget(row):
    longest = max(row['unitySize_xyz_m'])
    return (1500,256) if longest <= 1.5 else (3000,512) if longest <= 5 else (6000,1024)


def signature(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def reduce_mesh(fbx, row):
    """在独立的后台文件中进行二次误差减面，保留 UV。按每轴复原源件的极值。"""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx),use_image_search=False,use_custom_normals=False)
    objects = [obj for obj in bpy.context.scene.objects if obj.type=='MESH']
    assert objects, fbx
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = obj = objects[0]
    if len(objects)>1:
        bpy.ops.object.join()
    mesh = obj.data
    mesh.calc_loop_triangles()
    # 部分 FBX 在 UV 缝上拆了几何点。只焊接重合点，UV 仍逐面角保留。
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.calc_loop_triangles()
    tri = len(mesh.loop_triangles)
    cap,_ = budget(row)
    mat = np.array(obj.matrix_world)
    def positions(me):
        xyz = np.empty((len(me.vertices),3),'f4')
        me.vertices.foreach_get('co',xyz.ravel())
        return xyz @ mat[:3,:3].T + mat[:3,3]
    extent = np.ptp(positions(mesh),axis=0)
    target = np.array(row['unitySize_xyz_m'])[[0,2,1]]
    baked = np.allclose(extent,target,atol=.003,rtol=.001)
    if not baked:
        size = extent * row['fit']['scale']
        if row['fit']['turned90']:
            size = size[[1,0,2]]
        if not np.allclose(size,target,atol=.003,rtol=.001):
            raise ValueError(('源尺寸',row['id'],extent,target))
    if tri>cap:
        mod = obj.modifiers.new('LOD','DECIMATE')
        mod.use_collapse_triangulate = True
        mod.ratio = (cap-4)/tri
        bpy.context.view_layer.update()
        obj = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = obj.data
        mesh.calc_loop_triangles()
    assert len(mesh.loop_triangles)>0, fbx
    xyz = positions(mesh)
    if not baked and row['fit']['turned90']:
        xyz[:,:2] = xyz[:,[1,0]]*[-1,1]
    xyz -= xyz.min(0)
    xyz *= target/np.ptp(xyz,axis=0)
    xyz[:,:2] -= target[:2]/2
    uv = np.empty((len(mesh.loops),2),'f4')
    mesh.uv_layers.active.data.foreach_get('uv',uv.ravel())
    vertices = np.empty(len(mesh.loops),'i4')
    mesh.loops.foreach_get('vertex_index',vertices)
    loops = np.empty((len(mesh.loop_triangles),3),'i4')
    mesh.loop_triangles.foreach_get('loops',loops.ravel())
    points = np.column_stack((xyz[vertices],uv))[loops.ravel()].astype('<f4')
    if len(points)//3>cap:
        # 非流形的笼网、重叠薄片可能让边折叠提前停下。局部按顶点聚类，
        # 丢弃坍为线的面和同向重面，始终保留幸存三角形各自的 UV。
        chosen = None
        source = points[:,:3].astype('f8')
        for bins in np.geomspace(160,4,84):
            keys = np.floor(source*bins/target.max()+.5).astype('i4')
            _,ix = np.unique(keys,axis=0,return_inverse=True)
            ix = ix.reshape(-1)
            centers = np.column_stack([np.bincount(ix,weights=v)/np.bincount(ix) for v in source.T])
            tri = ix.reshape(-1,3)
            ids = np.flatnonzero(np.all(tri!=np.roll(tri,1,axis=1),axis=1))
            ids = ids[np.unique(np.sort(tri[ids],axis=1),axis=0,return_index=True)[1]]
            if len(ids) <= cap and len(ids)>0:
                chosen = points.reshape(-1,3,5)[ids].copy()
                chosen[:,:,:3] = centers[tri[ids]]
                break
        assert chosen is not None, fbx
        points = chosen.reshape(-1,5)
        coords = points[:,:3]
        coords -= coords.min(0)
        coords *= target/np.ptp(coords,axis=0)
        coords[:,:2] -= target[:2]/2
    assert len(points)//3<=cap and np.isfinite(points).all(), fbx
    return points,baked


def prepare_models(root, shard=0, workers=1):
    root = Path(root)
    src = root/'tripo/map_props'
    cache = root/'fbx/reduced'
    cache.mkdir(exist_ok=True,parents=True)
    selected = set(mapping(root).values())
    catalog = prop_catalog(root)
    required = []
    failed = []
    for i,(name,row) in enumerate(sorted(catalog.items())):
        key = row['id']
        if key not in selected or i%workers != shard:
            continue
        assert row['status']=='accepted'
        path = src/row.get('folder',name)/row['files']['fbx']
        token = signature(path)
        stamp = cache/(key+'.json')
        required.append(stamp)
        mesh = cache/(key+'.bin')
        if stamp.exists() and mesh.is_file():
            old = json.loads(stamp.read_bytes())
            if old['source'] == token and old['sha256']==signature(mesh) and old['budget']==list(budget(row)):
                continue
        try:
            points,baked = reduce_mesh(path,row)
        except Exception as exc:
            failed.append(key)
            print('FAILED',key,repr(exc),flush=True)
            continue
        mesh.write_bytes(points.tobytes())
        stamp.write_text(json.dumps(dict(source=token,sha256=signature(mesh),budget=budget(row),
                                         triangles=len(points)//3,baked=baked)),encoding='utf8')
        print(key,len(points)//3,flush=True)


    assert not failed, failed
    assert all(p.is_file() for p in required), [p.stem for p in required if not p.is_file()]


def prepare_textures(root):
    from PIL import Image
    root = Path(root)
    src = root/'tripo/map_props'
    cache = root/'fbx/reduced'
    cache.mkdir(exist_ok=True,parents=True)
    selected = set(mapping(root).values())
    for name,row in sorted(prop_catalog(root).items()):
        key = row['id']
        if key not in selected:
            continue
        assert row['status']=='accepted'
        path = src/row.get('folder',name)/row['files']['albedo']
        _,limit = budget(row)
        with Image.open(path) as image:
            if 'A' in image.getbands() and image.getextrema()[-1][0]<255:
                raise ValueError(('透明贴图',key))
            tex = image.convert('RGB')
            tex.thumbnail((limit,limit),Image.Resampling.LANCZOS)
            tex.save(cache/(key+'.png'),compress_level=2)
            print(key,tex.size,flush=True)


if __name__ == '__main__':
    import sys
    if '--' in sys.argv:
        args = sys.argv[sys.argv.index('--')+1:]
        prepare_models(args[0],*map(int,args[1:]))
    elif '--mapping' in sys.argv:
        generate_mapping(Path(sys.argv[1]))
    else:
        prepare_textures(sys.argv[1])
