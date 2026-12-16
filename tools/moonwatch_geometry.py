"""GLB 的无损批次展开，供分层、碰撞核验和 Blender 共同读取。"""
from pathlib import Path
from collections import defaultdict
import hashlib
import json
import math
import struct
import sys

import numpy as np

# Three (x,y,z) -> Blender (x,-z,y)
AXIS = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], 'f4')


def write(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, allow_nan=False, separators=(',', ':')), encoding='utf8')


def read_manifest(src):
    manifest = json.loads((src/'manifest.json').read_bytes())
    if 'sourceSha256' not in manifest:
        # 页面单独保存时无法枚举本机文件。组装时按 Node 命令相同的顺序补来源，
        # 不回写浏览器清单，也不为浏览器单端导出伪造 Node 核验结果。
        root = Path(__file__).resolve().parents[1]
        design = root/'docs/design/moonwatch-dam'
        files = [design/'layout.js']+[p for d in ('kit','proto','sketch') for p in (design/d).iterdir()
                                     if p.suffix in ('.js','.mjs')]
        sources = {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in files}
        raw = json.dumps(sources, ensure_ascii=False, sort_keys=True, separators=(',', ':')).encode()
        manifest.update(sources=sources, sourceSha256=hashlib.sha256(raw).hexdigest())
    return manifest


def branches(src):
    table = json.loads((src/'states.json').read_bytes())
    digest = lambda obj: hashlib.sha256(json.dumps(obj, ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()
    for group in table['groups']:
        assert sum(r['default'] for r in group['states']) == 1
        for r in group['states']:
            assert digest(r['delta']) == r['deltaSha256'], r['path']
            yield r
    for r in table['movers']:
        yield r


def sources(src, manifest):
    for name, group in manifest['groups'].items():
        yield name, group, None
    for i, row in enumerate(branches(src)):
        # JSON 数值按导出端微米精度固定。科学计数的 0.000001 按 JS 的十进制拼写。
        import re
        payload = json.dumps([row['path'], row['geometrySha256'], row['solids']], separators=(',', ':'))
        payload = re.sub(r'-?\d+(?:\.\d+)?e-0[56]', lambda m: format(float(m[0]), '.6f').rstrip('0'), payload)
        if hashlib.sha256(payload.encode()).hexdigest() != row['sha256']:
            raise ValueError('子树摘要 '+row['path'])
        yield row['path'].split('/')[0], row, i


def batches(src, manifest):
    for name, group, index in sources(src, manifest):
        blob = (src/group['file']).read_bytes()
        if index is not None:
            assert hashlib.sha256(blob).hexdigest() == group['geometrySha256'], group['path']
        length = struct.unpack_from('<I', blob, 12)[0]
        doc = json.loads(blob[20:20+length])

        def read(index):
            item = doc['accessors'][index]
            view = doc['bufferViews'][item['bufferView']]
            kind = '<u4' if item['componentType'] == 5125 else '<f4'
            return np.frombuffer(blob, kind, view['byteLength']//4, 28+length+view['byteOffset']).reshape(item['count'], -1)

        for node in doc['nodes']:
            m = node['extras']
            # Tripo 槽有自己的硬代理、树节点和按 kind 的显示网格，不是普通散布批次。
            if m['kind'].startswith('tp_'):
                m['modelKind'] = m['kind']
                m['kind'] = ''
            if index is not None:
                assert m['path'] == group['path']+'/'+m.get('modelKind',m['label'])
                m.update(tree=group['path'], label='T%03d_'%index+m['label'],
                         active=group.get('default', not group.get('source') and group['id'] not in ('moon','gantry_box','ferry')),
                         solid=group.get('followCollision',True) and bool(group['solids']))
            else:
                assert not m['path'].startswith(('States/', 'Movers/'))
            p = doc['meshes'][node['mesh']]['primitives'][0]
            mat = manifest['materials'][int(doc['materials'][p['material']]['name'][2:])]
            attr = {k: read(i) for k, i in p['attributes'].items()}
            face = read(p['indices']).reshape(-1, 3).astype('i4')
            world = np.array(node['matrix']).reshape(4, 4).T
            if 'transforms' in m:
                world = world @ read(m['transforms']).reshape(-1, 4, 4).transpose(0, 2, 1)
            else:
                world = world[None]
            tint = read(m['tints']) if 'tints' in m else np.ones((len(world), 3), 'f4')
            yield name, m, mat, attr, face, world, tint


def expand(attr, face, world):
    vertices = (world[:, :3, :3] @ attr['POSITION'].T + world[:, :3, 3:4]).transpose(0, 2, 1)
    indices = face[None] + np.arange(len(world), dtype='i4')[:, None, None]*vertices.shape[1]
    # outer-keepsakes.ring 的黄铜鸟环是 3 mm 弦片。相邻弦片夹层中完全埋住的
    # 矩形端盖删掉，保留孔壁、外露台阶与全部顶底面。只认标准 BoxGeometry。
    if len(face) == 12 and vertices.shape[1] == 24:
        strips = np.flatnonzero((abs(world[:, 0, 0]-.003) < 1e-7) & (abs(world[:, 1, 1]-.022) < 1e-7))
        if len(strips) > 1:
            low, high = vertices.min(axis=1), vertices.max(axis=1)
            keep = np.ones(indices.shape[:2], dtype=bool)
            for i in strips:
                for j in strips:
                    if i == j or not (np.all(low[i, 1:] >= low[j, 1:]-1e-7) and
                                      np.all(high[i, 1:] <= high[j, 1:]+1e-7)):
                        continue
                    for side, x, neighbor in [(0, high[i, 0], low[j, 0]), (2, low[i, 0], high[j, 0])]:
                        if abs(x-neighbor) < .00001:
                            assert np.all(abs(vertices[i, face[side:side+2], 0]-x) < 1e-7)
                            keep[i, side:side+2] = False
            indices = indices[keep]
    return (vertices.reshape(-1, 3) @ AXIS.T).astype('f4'), indices.reshape(-1, 3)


def raster(boxes, layer, src, actors):
    """按 surface-forms.hit 裁斜面，再求足圈到矩形或裁后 8/16 棱柱的距离。"""
    from numba import njit

    @njit
    def touches(r, x, z, base):
        cx, cz, y, w, d, h, yaw, n, slope, walk = r
        w *= .5
        d *= .5
        u = (x-cx)*math.cos(yaw)+(z-cz)*math.sin(yaw)
        v = abs((z-cz)*math.cos(yaw)-(x-cx)*math.sin(yaw))
        if abs(u) > w+.32 or v > d+.32:
            return False
        low, high = base+.035-y, base+1.65-y
        if walk and h+slope*min(w, max(-w,u)) <= low:
            return False
        left, right = -w, w
        if slope:
            a, b = (low-h)/slope, high/slope
            left, right = max(left,min(a,b)), min(right,max(a,b))
            if left >= right:
                return False
        elif h <= low or high <= 0:
            return False
        if not n:
            return max(0.,left-u,u-right)**2+max(0.,v-d)**2 <= .32**2
        # 将每条弧边下的实心截面裁到人物高度，再取最近点。
        for sign in (-1,1):
            q = sign*u
            a, b = w, 0.
            for k in range(1, int(n)//4+1):
                theta = k*math.tau/n
                xx, zz = w*math.cos(theta), d*math.sin(theta)
                lo = max(xx, left if sign==1 else -right)
                hi = min(a, right if sign==1 else -left)
                if hi >= lo:
                    du, dv = xx-a, zz-b
                    near = min(hi, max(lo, q))
                    if abs(q-near) <= .32 and v <= b+dv*(near-a)/du:
                        return True
                    t = min((lo-a)/du, max((hi-a)/du, ((q-a)*du+(v-b)*dv)/(du*du+dv*dv)))
                    if (q-a-t*du)**2+(v-b-t*dv)**2 <= .32**2:
                        return True
                a, b = xx, zz
        return False

    @njit
    def scan(rows, main, xyz, same, heights, free, x0, z0, step):
        blocked = np.zeros_like(free)
        adds = np.zeros(len(rows), np.bool_)
        hits = np.zeros(len(xyz), np.bool_)
        nz, nx = free.shape
        for k, r in enumerate(rows):
            x, z = r[0], r[1]
            span = .5*math.hypot(r[3],r[4])+.32
            for i in range(len(xyz)):
                a, h, b = xyz[i]
                if abs(a-x)<=span and abs(b-z)<=span and same[k]==xyz_region[i] and touches(r,a,b,h):
                    hits[i] = True
                    adds[k] = True
            if not main[k]:
                continue
            for j in range(max(0,int((z-z0-span)/step)), min(nz,int((z-z0+span)/step)+1)):
                for i in range(max(0,int((x-x0-span)/step)), min(nx,int((x-x0+span)/step)+1)):
                    if free[j,i] and touches(r,x0+(i+.5)*step,z0+(j+.5)*step,heights[j,i]):
                        blocked[j,i] = True
                        adds[k] = True
        return blocked, adds, hits

    shape = layer['nz'],layer['nx']
    heights = np.fromfile(src/'grid_height.f32','<f4').reshape(shape)
    free = (np.fromfile(src/'grid_flag.u8','u1').reshape(shape)&1)==0
    regions = ['main'] + sorted(({m['region'] for m in actors} | {r[14] for r in boxes}) - {'main'})
    xyz_region = np.array([regions.index(m['region']) for m in actors])
    active = [i for i,r in enumerate(boxes) if r[10]&1]
    rows = np.array([boxes[i][:10] for i in active], 'f8')
    ids = np.array([regions.index(boxes[i][14]) for i in active])
    blocked, adds, hits = scan(rows, ids==0, np.array([m['world'] for m in actors]), ids,
                               heights, free, layer['x'],layer['z'],layer['step'])
    return blocked, np.array(active)[adds], [m['key'] for m,b in zip(actors,hits) if b]


def compact(boxes, terrain, layer):
    """同一局部坐标系内合并相接的墙段与饰条。保留原件索引，便于逐件撤销。
    每一步都对原始实体总外扩计费。相接端在两个横轴上的边差或附着厚度至多 5 cm。
    不用一个宽盒跨空档，也不把两个不同掩体接成长墙。
    """
    groups = defaultdict(list)
    for i, b in enumerate(boxes):
        x,z,y,w,d,h,a,n,slope,walk,op,closed,owner,part,area = b
        if not isinstance(owner,int) or area!='main' or op!=3 or closed!=3:
            continue
        # 未登记物件索引的墙段按邻近空间再分桶。
        key = (owner, a, slope, walk, op, closed)
        groups[key].append(i)
    nz,nx = terrain.shape
    def half(b):
        x,z,y,w,d,h = b[:6]
        i,j = int((x-layer['x'])/layer['step']), int((z-layer['z'])/layer['step'])
        return (0<=i<nx and 0<=j<nz and max(w,d)<=8 and
                (.8 <= y+h-float(terrain[j,i]) <= 1.4 or cover(b,float(terrain[j,i]))))
    def registered(b):
        i,j = int((b[0]-layer['x'])/layer['step']), int((b[1]-layer['z'])/layer['step'])
        return cover(b,float(terrain[max(0,min(j,nz-1)),max(0,min(i,nx-1))]))
    proxies = list(boxes)
    sources = [[i] for i in range(len(boxes))]
    for (owner,angle,slope,*flags),indices in groups.items():
        if len(indices)<2:
            continue
        co,sn = math.cos(angle),math.sin(angle)
        # 斜段先消去共同的线性高程。共线且首尾相接才可跨原墙段。
        bounds, bins, spent = {},defaultdict(set),{}
        for i in indices:
            x,z,y,w,d,h = boxes[i][:6]
            u,v = x*co+z*sn, z*co-x*sn
            y -= u*slope
            bounds[i] = (u-w/2,v-d/2,y,u+w/2,v+d/2,y+h)
            spent[i] = 0.
        def keys(b):
            if owner!=-1:
                yield 0
                return
            for u in range(math.floor((b[0]-.001)/2),math.floor((b[3]+.001)/2)+1):
                for v in range(math.floor((b[1]-.001)/2),math.floor((b[4]+.001)/2)+1):
                    yield u,v
        # 承载件优先。同一行墙体重复扫到相邻段都耗尽。
        for i in sorted(indices,key=lambda j: -math.prod(boxes[j][3:6])):
            if not sources[i]:
                continue
            changed = True
            while changed:
                changed = False
                a = bounds[i]
                others = set().union(*(bins[k] for k in keys(a)))
                for j in sorted(others):
                    if not sources[j]:
                        continue
                    b = bounds[j]
                    if (a[3]+.000003<b[0] or b[3]+.000003<a[0] or a[4]+.000003<b[1] or
                        b[4]+.000003<a[1] or a[5]+.000003<b[2] or b[5]+.000003<a[2]):
                        continue
                    union = tuple(min(a[t],b[t]) for t in range(3))+tuple(max(a[t],b[t]) for t in range(3,6))
                    # 棱柱不得变为包住圆角的方盒。小件只可被矩形承载面吸收。
                    ca,cb = proxies[i],proxies[j]
                    ea = max(abs(t-u) for t,u in zip(a,union)) if not ca[7] else math.inf
                    eb = max(abs(t-u) for t,u in zip(b,union)) if not cb[7] else math.inf
                    err = min(ea+spent[i], eb+spent[j])
                    if not (ca[7] or cb[7]):
                        dif = sorted(max(abs(a[k]-b[k]),abs(a[k+3]-b[k+3])) for k in range(3))
                        err = min(err, dif[1]+max(spent[i],spent[j]))
                    if err*(1+abs(slope)) > .050001:
                        continue
                    l,m,base,r,n,top = union
                    u,v = (l+r)/2,(m+n)/2
                    merged = [u*co-v*sn,u*sn+v*co,base+u*slope,r-l,n-m,top-base,angle,0,*ca[8:]]
                    if (half(ca) or half(cb)) and not half(merged):
                        continue
                    if (registered(ca) or registered(cb)) and not registered(merged):
                        continue
                    if owner==-1 and half(ca) and half(cb) and min(ea,eb)>.05:
                        continue
                    spent[i] = err
                    bounds[i] = union
                    proxies[i] = merged
                    sources[i].extend(sources[j])
                    sources[j] = []
                    changed = True
                    break
            for key in keys(bounds[i]):
                bins[key].add(i)
    return [(b,g) for b,g in zip(proxies,sources) if g]


def cover(b, y):
    """RaidHalfCover.Register 看世界 bounds 和 max(地表, bounds.min.y)。"""
    x,z,base,w,d,h,a,n,slope = b[:9]
    c,s = abs(math.cos(a)),abs(math.sin(a))
    rise = abs(slope*w)*.5
    return (max(c*w+s*d,s*w+c*d)<=8 and .8<=base+h+rise-max(y,base-rise)<=1.4)


def detail_batch(rows):
    """输出封闭实体。每个壳先在局部 U / V 面内逆时针，底面朝下，顶面朝上。"""
    points, faces = [], []
    start = 0
    for b in rows:
        x,z,y,w,d,h,a,n,slope = b[:9]
        co,sn = math.cos(a),math.sin(a)
        ring = [(math.cos(i*math.tau/n),math.sin(i*math.tau/n)) for i in range(n)] if n else [
            (-1,-1),(1,-1),(1,1),(-1,1)]
        n = len(ring)
        for height in (y,y+h):
            for u,v in ring:
                u,v = u*w*.5,v*d*.5
                points.append((x+co*u-sn*v,z+sn*u+co*v,height+slope*u))
        for i in range(n):
            j,k = start+i,start+(i+1)%n
            faces.extend(((j,k,k+n),(j,k+n,j+n)))
            if 0<i<n-1:
                faces.extend(((start,k,j),(start+n,j+n,k+n)))
        start += 2*n
    # 输入有毫米及以下的薄片。按双精度坐标焊接共顶点，去除相接处同面反向的内盖。
    xyz, remap = np.unique(np.array(points).round(9), axis=0,return_inverse=True)
    tri = remap.reshape(-1)[np.array(faces)]
    assert not np.any(np.diff(np.sort(tri,axis=1),axis=1)==0)
    keys = np.sort(tri,axis=1)
    order = np.lexsort(keys.T)
    same = np.all(keys[order[1:]]==keys[order[:-1]],axis=1)
    keep = np.ones(len(tri),bool)
    if same.any():
        # 重复壳只留一份外表面，正反向均有的共面内盖全部去掉。
        groups = np.r_[0,np.cumsum(~same)]
        orient = ((tri[:,0]>tri[:,1])^(tri[:,1]>tri[:,2])^(tri[:,2]>tri[:,0]))[order]
        both = np.bincount(groups,weights=orient)>0
        both &= np.bincount(groups,weights=~orient)>0
        keep[order] = np.r_[True,~same] & ~both[groups]
    return xyz.astype('<f4'),tri[keep].astype('<u4')


def rebuild_shell(rows, source):
    # source 为 solids.json.data 的原行号。按同一偏航、坡度的局部支承面求包络。
    first = rows[source[0]]
    if len(source)==1:
        return first
    a,slope = first[6],first[8]
    c,s = math.cos(a),math.sin(a)
    limits = []
    for i in source:
        b = rows[i]
        assert b[6]==a and b[8:13]==first[8:13]
        x,z,y,w,d,h = b[:6]
        u,v = c*x+s*z,c*z-s*x
        y -= u*slope
        limits.append((u-w/2,v-d/2,y,u+w/2,v+d/2,y+h))
    lo,near,y,hi,far,top = (fn(v) for fn,v in zip((min,min,min,max,max,max),zip(*limits)))
    u,v = (lo+hi)/2,(near+far)/2
    return [u*c-v*s,u*s+v*c,y+u*slope,hi-lo,far-near,top-y,a,0,*first[8:]]


def verified_shells(src,collision):
    """用源部件重新生成静态壳，逐字节比对交付网格，再用这些实体做脚圈检查。"""
    data = collision['staticMesh']
    raw = json.loads((src/'solids.json').read_bytes())['data']
    content = (src.parent/data['file']).read_bytes()
    assert hashlib.sha256(content).hexdigest()==data['sha256']
    rows = list(collision['Obb'])
    offset = 0
    for item in data['chunks']:
        assert offset==item['offset']
        group = [rebuild_shell(raw,ids) for ids in item['sources']]
        points,tri = detail_batch(group)
        assert (len(points),len(tri))==(item['vertices'],item['triangles'])
        for array in (points,tri):
            assert content[offset:offset+array.nbytes]==array.tobytes()
            offset += array.nbytes
        rows.extend(group)
    assert offset==len(content)
    return rows



def collision_output(src,out,layout,boxes,actors,raw):
    layer = layout['layers'][0]
    shape = layer['nz'],layer['nx']
    heights = np.fromfile(src/'grid_height.f32','<f4').reshape(shape)
    zones = np.fromfile(src/'grid_zone.u8','u1').reshape(shape)
    names = ['CORE','W','SW','S','SE','E']
    props = layout['props']+layout['trees']
    def cell(b):
        return (min(shape[0]-1,max(0,int((b[1]-layer['z'])/layer['step']))),
                min(shape[1]-1,max(0,int((b[0]-layer['x'])/layer['step']))))
    def scatter(b):
        return isinstance(b[12],int) and b[12]>=0
    def group(b):
        if b[14]!='main':
            return b[14],'indoor'
        if scatter(b):
            p = props[b[12]]
            return p['zone'],'trees' if p.get('tree') else 'props'
        zone = names[int(zones[cell(b)])-1]
        return zone, ('doors' if str(b[12]).startswith('door/') else
                      'stair' if b[12]=='ext_stair_2f' else 'interaction' if b[12]!=-1 else
                      'surface' if b[9] else 'structure')

    original = {id(b):i for i,b in enumerate(raw)}
    source = [original.get(id(b),-1) for b in boxes]
    pairs = compact(boxes,heights,layer)
    _, refused, _ = raster([r for r,g in pairs],layer,src,actors)
    rejected = {i for i in refused if len(pairs[i][1])>1}
    pairs = [(boxes[j],[j]) if i in rejected else (b,g) for i,(b,g) in enumerate(pairs)
             for j in (g if i in rejected else [-1])]
    assert sorted(j for b,g in pairs for j in g)==list(range(len(boxes)))
    # 每件至少保留主要受力体。可登记掩体、状态件、墙段和楼梯单独出盒。
    lead = {}
    for i,(b,g) in enumerate(pairs):
        if scatter(b):
            y = float(heights[cell(b)])
            top = b[2]+b[5]-y
            rank = (.8<=top<=1.4 and max(b[3:5])<=8, math.prod(b[3:6]))
            key = b[12]
            if key not in lead or rank>lead[key][0]:
                lead[key] = rank,i
    main = {i for _,i in lead.values()}
    obb, refs, clusters, summary = [],[],defaultdict(list),defaultdict(lambda:[0,0,0])
    covers = 0
    for i,(b,g) in enumerate(pairs):
        zone,kind = group(b)
        y = float(heights[cell(b)])
        half = cover(b,y) or any(cover(boxes[j],float(heights[cell(boxes[j])])) for j in g)
        # 保留承力截面、独立柱墙、可交互件和所有会换态的实体。
        independent = (i in main or half or b[12]!=-1 and not scatter(b) or b[10:12]!=[3,3]
                       or b[9] or (not scatter(b) and (b[5]>=.8 or
                          not b[7] and b[5]>=.32 and min(b[3:5])>=.16 and max(b[3:5])>=.64)))
        if independent:
            obb.append(b)
            refs.append([source[j] for j in g])
            covers += int(half)
            summary[zone,kind][int(bool(b[8]))]+=1
        else:
            ids = [source[j] for j in g]
            assert min(ids)>=0
            shell = rebuild_shell(raw,ids)
            assert np.allclose(shell[:12],b[:12],atol=1e-7,rtol=0)
            clusters[zone,math.floor(b[0]/48),math.floor(b[1]/48)].append((shell,ids))
            summary[zone,kind][2]+=1
    assert all(cover(b,float(heights[cell(b)])) for b,g in pairs
               if len(g)>1 and any(cover(boxes[j],float(heights[cell(boxes[j])])) for j in g))
    # 细件是静态、非凸、分块三角网格，交付真实面索引。记录源部件用于复算，
    # 读取方每块只建一个网格碰撞体，绝不按各片再发 BoxCollider。
    detail, index, ntri, nverts = [],[],0,0
    file = out/'collision_detail.bin'
    with file.open('wb') as f:
        for (zone,x,z),data in sorted(clusters.items()):
            rows = [b for b,g in data]
            xyz,tri = detail_batch(rows)
            index.append(dict(zone=zone,x=x,z=z,offset=f.tell(),vertices=len(xyz),triangles=len(tri),
                              sources=[g for b,g in data]))
            f.write(xyz.tobytes())
            f.write(tri.tobytes())
            detail.extend(rows)
            ntri += len(tri)
            nverts += len(xyz)
    all_rows = obb+detail
    delta, _, hits = raster(all_rows,layer,src,actors)
    counts = {k:int(np.sum(delta & (zones==i+1))) for i,k in enumerate(names)}
    stats = dict(raw=len(boxes),merged=len(all_rows),reverted=len(rejected),covers=covers,
                 boxes=len(obb),sloped=sum(bool(b[8]) for b in obb),extraSegments=0,
                 meshBatches=len(index),meshShells=len(detail),meshVertices=nverts,meshTriangles=ntri,
                 groups={'/'.join(k):v for k,v in sorted(summary.items())},
                 addedCells=counts,standingHits=hits)
    if hits:
        raise ValueError(('站位相交',hits))
    meshes = dict(file=file.name,sha256=hashlib.sha256(file.read_bytes()).hexdigest(),chunks=index)
    return obb,refs,meshes,all_rows,stats



def audit_collision(src, out, layout, manifest):
    """部件由 createForms.collider 登记，保留斜切与多边柱。水平盒只用来粗筛。"""
    tables = json.loads((src/'solids.json').read_bytes())
    by_id, boxes = defaultdict(list), []
    discarded = 0
    for row in tables['data']:
        x, z, y, w, d, h, a, sides, slope, walk, op, shut, owner, part, area = row
        if min(w, d, h) <= 0:
            discarded += 1
            continue
        boxes.append(row)
    mechanisms = json.loads((src/'mechanisms.json').read_bytes())
    stair = next(t for t in mechanisms['transitions'] if t['id'] == 'ext_stair_2f')
    x0, x1 = sorted([stair[s]['x'] for s in ('a', 'b')])
    z0 = stair['a']['z']
    steps = [r for r in boxes if x0 < r[0] < x1 and abs(r[1]-z0) < .001 and r[4] == 1.02]
    assert len(steps) >= 2
    lo, hi = min(r[0]-r[3]/2 for r in steps), max(r[0]+r[3]/2 for r in steps)
    # 宿舍外梯下方是可通行空间。保留逐级踏板和原始行号，禁止合成封底的大盒。
    for index, step in enumerate(steps):
        step[12:14] = [stair['id'], index]
    # workshop.box 使用原点居中的单位立方体，柱、曲面和带孔洞壁仍走原三角形。
    # 有独立实体行的 Tripo 槽只取一次碰撞。显示占位立方体尤其不能覆盖洞柱的十六边截面。
    slot_rows = {r[12]: r for r in boxes if isinstance(r[12], str) and r[14] != 'main'}
    represented = set()
    indoor, mesh = [], []
    for group, meta, mat, attr, face, world, tint in batches(src, manifest):
        if meta.get('tree') or meta['region'] == 'main' or not meta['hard']:
            continue
        p = attr['POSITION']
        if len(face) != 12 or len(p) != 24 or not np.all(np.abs(p) == .5):
            mesh.append(meta['label'])
            continue
        for t in world:
            if not np.allclose(t[1, [0, 2]], 0) or not np.allclose(t[[0, 2], 1], 0):
                mesh.append(meta['label'])
                continue
            x, y, south = t[:3, 3]
            w, h, d = np.linalg.norm(t[:3, :3], axis=0)
            angle = math.atan2(-t[2, 0], t[0, 0])
            slot = meta['path'].removeprefix('Props/')
            if meta.get('modelKind') and slot in slot_rows:
                source = slot_rows[slot]
                if (source[14] != meta['region'] or source[10:12] != [3, 3]
                        or not np.allclose(source[:6], [x, -south, y-h/2, w, d, h], atol=.0001, rtol=0)
                        or not source[7] and abs(source[6]-angle) > .0001):
                    raise ValueError(('槽实体和显示占位不一致', slot))
                represented.add(slot)
                continue
            boxes.append([x, -south, y-h/2, w, d, h, angle, 0, 0, 0, 3, 3, meta['label'], 0, meta['region']])
            indoor.append(meta['label'])
    actors = [m for m in layout['markers'] if m['standing']]
    boxes, refs, details, rows, stats = collision_output(src,out,layout,boxes,actors,tables['data'])
    # 闸坝 #636 西侧的抬升踏面会从西边挡住前一格。保留中心高度和东沿，按原胶囊实测内收西缘。
    fitted_treads = []
    for obb, ids in zip(boxes, refs):
        if (obb[14] == 'main' and obb[9] and obb[12] == -1
                and obb[:5] == [203.125, 104.875, 5.802075, .25, .25] and obb[5:9] == [.326534, 0, 0, 0]):
            if len(ids) != 1 or ids[0] < 0:
                raise ValueError('闸坝踏面应有单独的实体来源')
            obb[0] += .0125
            obb[3] -= .025
            fitted_treads.append(ids[0])
    stats.update(slotSolids=len(represented), westTreadInset=fitted_treads)
    print('MOONWATCH_SLOT_SOLIDS', len(represented), fitted_treads, flush=True)
    for b in rows:
        if b[12]!=-1:
            by_id[b[12]].append(b)
    assert (set(range(len(layout['props'])+len(layout['trees']))) - set(layout['skipped'])) == {i for i in by_id if isinstance(i, int)}
    # 射线样本来自可见网格。按坡度与规则多边形复算窄相。
    def inside(b, x, z, y):
        dx, dz, a = x-b[0], z-b[1], b[6]
        u, v = math.cos(a)*dx+math.sin(a)*dz, -math.sin(a)*dx+math.cos(a)*dz
        dy = y-b[2]-u*b[8]
        if dy < -.01 or dy > b[5]+.01:
            return False
        u, v = abs(u)*2/b[3], abs(v)*2/b[4]
        if max(u, v) > 1.0001:
            return False
        return not b[7] or all(u*math.cos(t)+v*math.sin(t) <= math.cos(math.pi/b[7])+.0001
                               for t in [(2*i+1)*math.pi/b[7] for i in range(b[7]//4)])

    probes = json.loads((src/'probe.json').read_bytes())
    footing = json.loads((src/'footing_probe.json').read_bytes())
    leaks = [i for i, x, z, y, hit in probes+footing if not hit or not any(inside(b, x, z, y) for b in by_id[i])]
    stats.update(indoorBoxes=len(indoor), indoorMeshes=len(mesh),
                 softLeaves=tables['leaves'], degenerate=discarded,
                 exteriorStair=[lo, z0-steps[0][4]/2, hi, z0+steps[0][4]/2], steps=len(steps),
                 probes=len(probes), allProbes=len(probes)+len(footing), leaks=leaks, standing=sum(m['standing'] for m in layout['markers']))
    print('碰撞', stats, flush=True)
    if len(probes)!=manifest['probes'] or len(footing)!=manifest['footingProbes']:
        raise ValueError('抽样数量不符')
    if leaks:
        raise ValueError('实体抽点差异')
    write(out/'collision_boxes.json', dict(collisionPolicy='solid-geometry', columns=tables['cols'], Obb=boxes,
          ObbSources=refs, staticMesh=details,
          stats=stats, indoorMeshes=mesh, sourceSha256=manifest['sourceSha256'], gridHash=manifest['dataHash']))
    return stats


def layer_coplanar(src, manifest, out):
    """沿用末班 1 cm / 1e-8 m²。用 Morton 包围盒树取候选，逐三角形双向投影裁剪。"""
    from numba import njit

    @njit
    def components(faces, size):
        parents = np.arange(size, dtype=np.int32)
        for face in faces:
            for k in range(2):
                i, j = face[k], face[k+1]
                while i != parents[i]:
                    i = parents[i]
                while j != parents[j]:
                    j = parents[j]
                parents[max(i, j)] = min(i, j)
        for i in range(size):
            parents[i] = parents[parents[i]]
        return parents[faces[:, 0]]

    @njit
    def clip(p, q, n):
        axis = 0 if abs(n[0]) >= max(abs(n[1]), abs(n[2])) else 1 if abs(n[1]) >= abs(n[2]) else 2
        u, v = (axis+1) % 3, (axis+2) % 3
        poly = np.empty((10, 2), np.float64)
        buf = np.empty_like(poly)
        for i in range(3):
            poly[i, 0], poly[i, 1] = p[i, u], p[i, v]
        count = 3
        for i in range(3):
            x, y = float(q[i, u]), float(q[i, v])
            dx, dy = q[(i+1) % 3, u]-x, q[(i+1) % 3, v]-y
            sign = dx*(q[(i+2) % 3, v]-y)-dy*(q[(i+2) % 3, u]-x)
            new = 0
            for j in range(count):
                k = (j+1) % count
                a = (dx*(poly[j, 1]-y)-dy*(poly[j, 0]-x))*sign
                b = (dx*(poly[k, 1]-y)-dy*(poly[k, 0]-x))*sign
                if a >= 0:
                    buf[new, 0], buf[new, 1] = poly[j, 0], poly[j, 1]
                    new += 1
                if (a >= 0) != (b >= 0):
                    t = a/(a-b)
                    for l in range(2):
                        buf[new, l] = poly[j, l]+t*(poly[k, l]-poly[j, l])
                    new += 1
            poly, buf, count = buf, poly, new
            if count < 3:
                return 0.
        area = 0.
        for j in range(count):
            k = (j+1) % count
            area += poly[j, 0]*poly[k, 1]-poly[j, 1]*poly[k, 0]
        return abs(area)*.5/abs(n[axis])

    @njit
    def spread(x):
        x = (x | (x << 16)) & 0x030000FF
        x = (x | (x << 8)) & 0x0300F00F
        x = (x | (x << 4)) & 0x030C30C3
        return (x | (x << 2)) & 0x09249249

    @njit
    def pairs(points):
        n = len(points)
        normals = np.zeros((n, 3), np.float64)
        codes = np.empty(n, np.uint32)
        m = 1
        while m < n:
            m *= 2
        bounds = np.empty((m*2, 6), np.float32)
        for i in range(n):
            a = points[i]
            code = 0
            for k in range(3):
                j, l = (k+1) % 3, (k+2) % 3
                normals[i, k] = (a[1, j]-a[0, j])*(a[2, l]-a[0, l])-(a[1, l]-a[0, l])*(a[2, j]-a[0, j])
                mid = (a[0, k]+a[1, k]+a[2, k])/3.
                code |= spread(int((mid+500)*(8 if k == 2 else 1)) & 1023) << k
            codes[i] = code
            length = math.sqrt(sum3(normals[i], normals[i]))
            if length > 2e-8:
                for k in range(3):
                    normals[i, k] /= length
            else:
                normals[i, :] = 0
        order = np.argsort(codes)
        for i in range(m):
            for k in range(3):
                if i < n:
                    a = points[order[i]]
                    bounds[i+m, k] = min(a[0, k], a[1, k], a[2, k])
                    bounds[i+m, k+3] = max(a[0, k], a[1, k], a[2, k])
                else:
                    bounds[i+m, k], bounds[i+m, k+3] = 1e6, -1e6
        for i in range(m-1, 0, -1):
            for k in range(3):
                bounds[i, k] = min(bounds[2*i, k], bounds[2*i+1, k])
                bounds[i, k+3] = max(bounds[2*i, k+3], bounds[2*i+1, k+3])
        stack = np.empty(64, np.int32)
        hits = []
        for u in range(n):
            i = order[u]
            stack[0] = 1
            top = 1
            box = bounds[u+m]
            while top:
                top -= 1
                key = stack[top]
                other = bounds[key]
                if (other[0] > box[3]+.01 or other[3] < box[0]-.01 or
                    other[1] > box[4]+.01 or other[4] < box[1]-.01 or
                    other[2] > box[5]+.01 or other[5] < box[2]-.01):
                    continue
                if key < m:
                    stack[top], stack[top+1] = 2*key, 2*key+1
                    top += 2
                    continue
                if key-m <= u:
                    continue
                j = order[key-m]
                dot = sum3(normals[i], normals[j])
                if abs(dot) < .998:
                    continue
                p, q = points[i], points[j]
                if abs(sum3(p[0], normals[i]) - math.copysign(1., dot)*sum3(q[0], normals[j])) > .01:
                    continue
                area = clip(p, q, normals[i])
                if area > 1e-8:
                    hits.append((i, j, area))
        return hits

    @njit
    def sum3(a, b):
        return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]

    triangles, groups, offsets = [], [], {}
    owners = []
    branches_by_path = {r['path']:r for r in branches(src)}
    # 同组的稳态互斥。借用稳态模型的运动替身不与该组任何稳态同显。
    family = {}
    for path, r in branches_by_path.items():
        if path.startswith('States/'):
            family[path] = path.split('/')[1]
        elif r.get('source') or r['id'] in ('moon','gantry_box','ferry'):
            family[path] = r['group']
    next_id = start = translucent = 0
    for name, m, mat, attr, face, world, tint in batches(src, manifest):
        if mat['blend'] or m['category'] == 'water' or m['semantic'] == 'peak':
            translucent += len(world)*len(face)
            continue
        xyz, faces = expand(attr, face, world)
        triangles.append(xyz[faces])
        owners.append((start,m.get('tree','')))
        if m['kind']:
            group = np.repeat(np.arange(len(world), dtype='i4'), len(face))
        else:
            group = components(faces, len(xyz))
        groups.append(group+next_id)
        next_id += int(group.max())+1
        offsets[m['label']] = start
        start += len(faces)
    points, ids = np.concatenate(triangles), np.concatenate(groups)
    del triangles, groups
    print('扫描不透明面', len(points), flush=True)
    edges = pairs(points)
    del points
    starts, paths = zip(*owners)
    ends = np.array(starts)
    def simultaneous(pair):
        a,b = paths[pair[0]],paths[pair[1]]
        return (a==b or not family.get(a) or family[a]!=family.get(b)
                or a.startswith('Movers/') and b.startswith('Movers/'))
    which = np.searchsorted(ends,np.asarray(edges)[:,:2],side='right')-1
    edges = [edge for edge, pair in zip(edges,which) if simultaneous(pair)]
    print('共面候选', len(edges), flush=True)
    # 一个连通块内有相互覆盖的三角面时，将冲突面分离到独立面角，避免整块一起推而无效。
    split = sorted({max(i, j) for i, j, area in edges if ids[i] == ids[j]})
    ids[split] = np.arange(len(split))+next_id
    neighbors = defaultdict(set)
    for i, j, area in edges:
        a, b = int(ids[i]), int(ids[j])
        neighbors[a].add(b)
        neighbors[b].add(a)
    colors = np.zeros(next_id+len(split), 'u1')
    assigned = set()
    for node in sorted(neighbors, key=lambda n: (-len(neighbors[n]), n)):
        used = {int(colors[k]) for k in neighbors[node] if k in assigned}
        colors[node] = next(c for c in range(len(used)+1) if c not in used)
        assigned.add(node)
    result = colors[ids]
    if colors.max() > 7:
        # 高度数节点可能因不同位置的邻居而耗尽层号。仅在这些连通分量上
        # 按饱和度优先重排，始终验证原始的全部配对。
        for seed in np.flatnonzero(colors > 7):
            if colors[seed] <= 7:
                continue
            pending = {int(seed)}
            stack = [int(seed)]
            while stack:
                near = neighbors[stack.pop()]-pending
                pending.update(near)
                stack.extend(near)
            palette = {n: set() for n in pending}
            while pending:
                node = max(pending, key=lambda n: (len(palette[n]), len(neighbors[n]), -n))
                pending.remove(node)
                used = palette[node]
                colors[node] = next(c for c in range(len(used)+1) if c not in used)
                for other in neighbors[node] & pending:
                    palette[other].add(int(colors[node]))
        result = colors[ids]
    capped = np.flatnonzero(result > 7)
    same = sum(area for i, j, area in edges if result[i] == result[j])
    stats = dict(opaque=len(ids), transparentOrState=translucent, pairs=len(edges),
                 splitFaces=len(split), layers=np.bincount(result).tolist(), sameLayerOverlap_m2=same,
                 capped=capped[:12].tolist(), area_m2=round(sum(e[2] for e in edges), 7))
    print('分层', stats, flush=True)
    if len(capped) or same:
        raise ValueError('共面分层未收口')
    (out/'layers.u8').write_bytes(result.tobytes())
    write(out/'layers.json', dict(stats=stats, offsets=offsets))
    return stats


def textures(src, out, layout):
    """按原始字节保存四通道。栅格第一行对应 PNG 底行，北朝上。"""
    from PIL import Image
    folder = out/'textures'
    folder.mkdir(exist_ok=True)
    s = layout['layers'][0]
    for name in ('terrain_splat', 'water_base', 'water_peak', 'water_receded'):
        data = np.fromfile(src/(name+'.u8'), 'u1').reshape(s['nz'], s['nx'], -1)
        if name.startswith('water'):
            data = ((data & np.array([1, 2, 4, 8], 'u1')) != 0).astype('u1')*255
        file = folder/(name+'.png')
        Image.fromarray(data[::-1]).save(file)
        with Image.open(file) as png:
            assert np.array_equal(data, np.asarray(png)[::-1])


def prepare(src, out):
    manifest = read_manifest(src)
    for name, item in manifest['files'].items():
        if hashlib.sha256((src/name).read_bytes()).hexdigest() != item['sha256']:
            raise ValueError('清单与文件不一致 '+name)
    layout = json.loads((src/'moonwatch_layout.json').read_bytes())
    textures(src, out, layout)
    audit_collision(src, out, layout, manifest)
    layer_coplanar(src, manifest, out)


if __name__ == '__main__':
    prepare(*map(Path, sys.argv[1:]))

