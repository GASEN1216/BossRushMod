"""在已保存的 Moonwatch.blend 中量世界坐标、网格交叠、承托、分层和标记。"""
from collections import Counter, defaultdict
from pathlib import Path
import hashlib
import json
import sys
import subprocess

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from moonwatch_geometry import AXIS, batches, detail_batch, expand, write, read_manifest


def read(path):
    return json.loads(path.read_bytes())


def vertices(me):
    pos = np.empty((len(me.vertices), 3), 'f4')
    me.vertices.foreach_get('co', pos.ravel())
    f = np.empty((len(me.polygons), 3), 'i4')
    me.loops.foreach_get('vertex_index', f.ravel())
    return pos, f


def tree(xyz, faces):
    return BVHTree.FromPolygons(xyz.tolist(), faces.tolist(), all_triangles=True)


def cells(lo, hi, step):
    for i in range(int(lo[0]//step), int(hi[0]//step)+1):
        for j in range(int(lo[1]//step), int(hi[1]//step)+1):
            yield i, j


def pad_owner(xyz, tris, solids, lookup, details):
    """只承认与独立实心盒和上方摆件底面均重合的可见垫木。"""
    corners = np.unique(xyz, axis=0)
    assert corners.shape == (8, 3) and len(tris) == 12
    x,y,z = corners.mean(axis=0, dtype='f8')
    bottom, top = corners[:,2].min(), corners[:,2].max()
    owners = [b for b in lookup[int(x),int(y)] if b[14]=='main'
              and np.allclose(b[:3], (x,y,top), atol=.0001, rtol=0)]
    assert len(owners)==1, (corners, owners)
    b = owners[0]
    matches = [i for i,r in enumerate(solids) if r[12]==-1 and r[14]=='main'
               and r[:2]==b[:2] and r[3:5]==b[3:5] and r[6]==b[6]
               and r[7:12]==[0,0,0,3,3] and abs(r[2]-bottom)<.0001
               and abs(r[2]+r[5]-top)<.0001]
    assert len(matches)==1
    index = matches[0]
    assert any([index] in chunk['sources'] for chunk in details['chunks'])
    shell, _ = detail_batch([solids[index]])
    assert np.allclose(corners, shell, atol=.0001, rtol=0)
    lid = tris[(xyz[tris,2]==top).all(axis=1)]
    assert len(lid)==2
    return b[12], tree(xyz,lid), corners[corners[:,2]==bottom], float(top)


def check(out):
    src = out/'export'
    manifest = read_manifest(src)
    for path, expected in manifest['sources'].items():
        assert hashlib.sha256(Path(path).read_bytes()).hexdigest() == expected, path
    layout = read(src/'moonwatch_layout.json')
    rows = layout['props']+layout['trees']
    objects = {o.name:o for o in bpy.data.objects}
    details = read(out/'collision_boxes.json')['staticMesh']
    binary = out/details['file']
    assert hashlib.sha256(binary.read_bytes()).hexdigest()==details['sha256']
    with binary.open('rb') as stream:
        for chunk in details['chunks']:
            key = 'Solid_%s_%d_%d'%(chunk['zone'],chunk['x'],chunk['z'])
            xyz,faces = vertices(objects[key].data)
            assert stream.tell()==chunk['offset']
            assert xyz.tobytes()==stream.read(xyz.nbytes) and faces.tobytes()==stream.read(faces.nbytes)
        assert not stream.read(1)
    instances = read(out/'fbx/moonwatch_instances.json')
    layers = np.fromfile(out/'layers.u8', 'u1')
    offsets = read(out/'layers.json')['offsets']
    by_id = {o['layoutIndex']:o for o in objects.values() if 'layoutIndex' in o}
    assert set(by_id) == set(range(len(rows)))-set(layout['skipped'])
    marks = {o['key']:o for o in objects.values() if 'key' in o}
    assert len(marks) == len(layout['markers'])
    err = 0.
    for p in layout['markers']:
        assert marks[p['key']].parent is None
        x, y, z = p['world']
        err = max(err, np.max(np.abs(np.array(marks[p['key']].location)-[x,z,y])))
    print('标记误差',err,flush=True)
    transform = np.eye(4)
    transform[:3, :3] = AXIS
    # 找平台的中心与部件盒同轴，脚底高程也相同。按原件编号归回，
    # 不把附近的石头、箱子当作支承地表。
    footings = defaultdict(list)
    lookup = defaultdict(list)
    pads = {}
    solids = read(src/'solids.json')['data']
    for b in solids:
        if isinstance(b[12],int) and b[12] >= 0:
            lookup[int(b[0]),int(b[1])].append(b)
    data = {}
    layer_rows = defaultdict(list)
    for inst in instances['instances']:
        obj = objects[inst['id']]
        assert obj.data == objects[inst['prototype']].data
        layer_rows[obj.parent.name.split('.')[0]].append(inst)
        matrix = transform @ np.array(inst['matrix']).reshape(4,4).T @ transform.T
        err = max(err, np.max(abs(matrix-np.array(obj.matrix_world))))
        if obj.data.name not in data:
            data[obj.data.name] = vertices(obj.data)
        if inst['source'] is None:
            pts = data[obj.data.name][0]
            mat = np.asarray(obj.matrix_world)
            local = pts[pts[:,2] < pts[:,2].min()+.00001]
            xyz = local @ mat[:3,:3].T + mat[:3,3]
            x, y, z = mat[:3,3]-.5*mat[:3,2]
            owners = {b[12] for u in {-1,0,1} for v in {-1,0,1}
                      for b in lookup[int(x)+u,int(y)+v]
                      if abs(b[0]-x)+abs(b[1]-y)+abs(b[2]-z)<.0001}
            assert len(owners)==1, (obj.name,x,y,z,owners)
            footings[owners.pop()].append(xyz)
    assert err < .0001, err
    ground, category, alpha, faces_checked = defaultdict(list), Counter(), [], 0
    boundary = Counter()
    bank = Counter()
    for group, meta, mat, attr, faces, world, tint in batches(src, manifest):
        if meta['kind']:
            label = meta['label']
            group_rows = layer_rows[label]
            assert len(group_rows) == len(world)
            if label in offsets:
                start = offsets[label]
                for i, inst in enumerate(group_rows):
                    source = layers[start+i*len(faces):start+(i+1)*len(faces)]
                    stored = inst['faceLayers'] or inst['layer']
                    assert np.all(source == stored)
            continue
        o = objects[meta['label']]
        surface = o.get('originalMesh',o.data)
        xyz, tris = vertices(surface)
        src_xyz, src_tris = expand(attr, faces, world)
        assert np.array_equal(src_xyz, xyz) and np.array_equal(tris, src_tris)
        if '界外坡岸' in meta['path']:
            uv = np.empty((len(tris)*3,2),'f4')
            surface.uv_layers.active.data.foreach_get('uv',uv.ravel())
            assert np.array_equal(uv,attr['TEXCOORD_0'][tris.ravel()])
            assert np.all((uv>0)&(uv<1))
            image = next(n.image for n in surface.materials[0].node_tree.nodes if n.type=='TEX_IMAGE')
            rate = np.ptp(uv,axis=0)*np.array(image.size)/np.ptp(xyz[:,:2],axis=0)
            assert np.all(rate>=1.999) and 'vale_' in mat['map']
            bank[round(float(rate.min()))] += 1
        faces_checked += len(tris)
        assert surface.materials[0].use_backface_culling != mat['double']
        rgb = np.empty((len(tris)*3, 4), 'f4')
        surface.color_attributes['Color'].data.foreach_get('color', rgb.ravel())
        if o.name in offsets:
            i = offsets[o.name]
            assert np.all(rgb[:, 3].reshape(-1, 3) == (1.-layers[i:i+len(tris)]/8.)[:, None])
        if mat['blend']:
            alpha.append([float(rgb[:,3].min()),float(rgb[:,3].max())])
            assert surface.materials[0]['decal']
            if not mat['vertex'] or 'COLOR_0' not in attr or attr['COLOR_0'].shape[1] == 3:
                assert np.allclose(rgb[:,3], mat['alpha'])
        if meta['category'] == 'boundary':
            boundary[meta['zone']] += len(world)
        category[meta['semantic']] += 1
        if meta['region']=='main' and meta['path'].endswith('垫木.box'):
            assert surface == o.data and 'layoutIndex' not in o
            points = xyz @ np.array(o.matrix_world)[:3,:3].T + np.array(o.matrix_world)[:3,3]
            owner, lid, feet, height = pad_owner(points, tris, solids, lookup, details)
            assert owner not in pads and owner in by_id
            pads[owner] = lid, feet, height
        if (meta['category']=='ground' or '/GravityDam/' in meta['path']) and meta['region']=='main':
            bvh = tree(xyz, tris)
            top = float(xyz[:,2].max())
            for key in cells(xyz.min(0), xyz.max(0), 16):
                ground[key].append((bvh, top))
    print('实读网格', faces_checked, '边界部件', boundary, flush=True)
    # 用真实底面顶点量支承。多脚构件另核对找平基脚。树冠也进首轮相交筛查。
    buckets, pieces = defaultdict(list), {}
    overlaps, gaps, candidates = [], [], 0
    support, pad_support = {}, {}
    for ident, (_, feet, height) in pads.items():
        # 逐角检查垫木下缘入土、顶面露出。上方摆件另向垫木顶面投射。
        assert len(feet)==4
        depths = []
        for x,y,z in feet:
            hits = [tile.ray_cast((x,y,top+.01),(0,0,-1))[0]
                    for tile,top in ground[int(x//16),int(y//16)]]
            land = max(hit.z for hit in hits if hit is not None)
            assert z<=land<height, (ident, x,y,z,land,height)
            depths.append(round(float(land-z),6))
        pad_support[ident] = dict(height=height, depths=depths)
    for ident, obj in sorted(by_id.items()):
        if obj.data.name not in data:
            data[obj.data.name] = vertices(obj.data)
        pts, tri = data[obj.data.name]
        mat = np.asarray(obj.matrix_world)
        xyz = pts @ mat[:3,:3].T + mat[:3,3]
        lo, hi = xyz.min(0), xyz.max(0)
        indices = list(cells(lo, hi, 4))
        close = {other for i in indices for other in buckets[i]}
        geo = None
        for other in close:
            a, b, geom = pieces[other]
            if (hi < a).any() or (lo > b).any():
                continue
            candidates += 1
            if geo is None:
                geo = tree(xyz,tri)
            hits = geo.overlap(geom)
            if hits:
                overlaps.append([other, ident, rows[other]['k'], rows[ident]['k'],len(hits)])
        if geo is None:
            geo = tree(xyz,tri)
        pieces[ident] = lo, hi, geo
        for key in indices:
            buckets[key].append(ident)
        bottom = xyz[pts[:,2] < pts[:,2].min()+.00001]
        # 减面后底缘不一定共面。坡面上当地面升高，支承点可能高于模型的绝对最低点。
        # 对替换网格逐顶点投影，仍采用同样的 35 mm 门槛。
        replaced = 'originalMesh' in obj
        if replaced:
            bottom = xyz
        if ident in footings:
            bottom = np.concatenate([bottom]+footings[ident])
        best = 1000.
        for x,y,z in np.unique(bottom.round(5),axis=0):
            for tile, top in ground[int(x//16),int(y//16)]:
                # 换模顶点可能比坡面低逾 1.5 m。起点越过该地表的最高点，
                # 终点仍是顶点下方 4.5 m，保持原有支承搜索下界。
                start = max(z+1.5, top+.01) if replaced else z+1.5
                hit = tile.ray_cast((x,y,start),(0,0,-1),start-z+4.5)[0]
                if hit is not None:
                    best = min(best,z-hit.z)
            if ident in pads:
                lid, _, height = pads[ident]
                hit = lid.ray_cast((x,y,height+.01),(0,0,-1),.02)[0]
                if hit is not None:
                    best = min(best,z-hit.z)
            if best < .01 and not replaced:
                break
        if replaced:
            support[ident] = round(float(best),6)
        if best > .035:
            gaps.append([ident,rows[ident]['k'],round(float(best),5)])
    report = dict(bankPxPerMeter=bank,solidMeshes=len(details['chunks']),footings=sum(map(len,footings.values())), objects=len(by_id), shared=len(data), markers=len(marks), maxError=float(err),
                  packed=sum(bool(im.packed_file) for im in bpy.data.images), triangles=faces_checked,
                  semantic=category, boundary=boundary, alphaObjects=len(alpha), alphaRange=[min(x[0] for x in alpha),max(x[1] for x in alpha)],
                  neighboring=candidates, intersections=len(overlaps), gaps=len(gaps))
    print('MOONWATCH_BVH',report, '交叠',overlaps[:10], '间隙',gaps[:10], flush=True)
    write(out/'moonwatch_review.json',dict(report=report,overlaps=overlaps,gaps=gaps,support=support,padSupport=pad_support))
    from moonwatch_gaps import check_blender
    gap_materials = check_blender(objects,src)
    core_materials = {o.data.materials[0].name for o in objects.values() if 'originalMesh' in o and
                      any(n.type=='TEX_IMAGE' for n in o.data.materials[0].node_tree.nodes)}
    if overlaps or gaps or report['packed'] != manifest['textures']+len(core_materials | gap_materials):
        raise ValueError('复查实体或贴图')
    print('MOONWATCH_REVIEW_OK',flush=True)


def views(out):
    """从已保存的视口另拍设计地标、界外厂房和边界，辅助集合不进镜头。"""
    from build_moonwatch_blend import camera, pictures
    scene = bpy.context.scene
    scene.cycles.samples = 2
    source = read(out/'export/moonwatch_layout.json')
    cams = {}
    def pose(name, region, target):
        cams[name] = (camera(scene.collection,name,target),region,target)
    named = {'field-19':'W','field-54':'SW','field-87':'S','field-116':'SE','field-136':'E'}
    for m in source['markers']:
        if m['id'] in named:
            x,y,z = m['world']
            pose('landmark_'+named[m['id']], 'main', [x,z,y+1.2])
    for area, x, y, level in [('G',535,18,2.5),('T',615,18,-2.5),('D',695,18,-8)]:
        pose('plant_'+area,area,[x,y,level+1.])
    for i, target in enumerate(source['edges']):
        pose('edge_'+str(i), 'main', target)
    # proto/gallery.shot('vale') 的正北巡览，对照原型 1680×720 全景。
    import math
    st,ct = math.sin(math.radians(84)),math.cos(math.radians(84))
    half = math.tan(math.radians(20.5))
    distance = 1.07*max(n*ct+y*st+max(360/(1680/720),abs(y*ct-n*st))/half
                       for y in (-9,22) for n in (-300,300))
    center = [112,-110,6]
    cams['atlas'] = (camera(scene.collection,'Atlas',center,distance,84,0,41),'main',center)
    records = []
    for o in bpy.data.objects:
        if o.type != 'MESH' or 'semantic' not in o and not o.parent:
            continue
        mat = np.asarray(o.matrix_world)
        pts = np.array(o.bound_box) @ mat[:3,:3].T + mat[:3,3]
        records.append((o, o.get('region','main'), o.get('semantic',''), pts.min(0), pts.max(0)))
    write(out/'previews/review_cameras.json',{k:[area,target] for k,(_,area,target) in cams.items()})
    pictures(scene,cams,records,out)
    # 垂直 FOV 固定，竖屏只缩小水平视野。等距提取 375:720，保持相同的可见高度。
    crop = """
from pathlib import Path
from PIL import Image
import sys,os
root=Path(sys.argv[1])
ref=os.environ.get('MOONWATCH_VIEWS')
def pair(name,images):
    a,b = images
    canvas=Image.new('RGB',(a.width+b.width,max(a.height,b.height)))
    canvas.paste(a);canvas.paste(b,(a.width,0))
    canvas.save(root/('compare_'+name+'.png'))
if ref:
    ref=Path(ref)
    pair('overview',[Image.open(ref/'wide-overview.png'),Image.open(root/'moonwatch_atlas.png')])
for i in range(8):
    with Image.open(root/('moonwatch_edge_%d.png'%i)) as image:
        narrow=image.transform((375,720),Image.Transform.EXTENT,(652.5,0,1027.5,720),Image.Resampling.BICUBIC)
        narrow.save(root/('moonwatch_narrow_%d.png'%i))
        if ref:
            wide0=Image.open(ref/('wide-edge-%d.png'%i))
            narrow0=Image.open(ref/('narrow-edge-%d.png'%i))
            sheet=Image.new('RGB',(2055,1440))
            for y,left,right in ((0,wide0,narrow0),(720,image,narrow)):
                assert left.size==(1680,720) and right.size==(375,720)
                sheet.paste(left,(0,y));sheet.paste(right,(1680,y))
            sheet.save(root/('compare_edge_%d.png'%i))
"""
    subprocess.run(['python','-c',crop,str(out/'previews')],check=True,
                   creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
    print('MOONWATCH_VIEWS_OK',len(cams),flush=True)



if __name__ == '__main__' and bpy.app.background:
    root = Path(bpy.data.filepath).parent
    if '--views' in sys.argv:
        views(root)
    else:
        check(root)

