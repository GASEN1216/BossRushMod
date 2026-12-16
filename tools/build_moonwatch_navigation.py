"""望月川离线分块。所有坐标以布局的东/北为 X/Z，NavmeshBase.ReplaceTile 使用块内毫米。"""
import argparse
import hashlib
import json
import math
from pathlib import Path
from collections import Counter, defaultdict
import sys

import numpy as np
from scipy import ndimage as ndi
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components

ROOT = Path(__file__).resolve().parents[1] / 'ArtSource/Moonwatch'
from numba import njit
try:
    import triangle
except ModuleNotFoundError:
    sys.path.insert(0,str(ROOT.parents[1]/'Build/mwd41/vendor'))
    import triangle

TILE = 120
TOLERANCE = .15
from moonwatch_conditions import Conditions
BITS = {2: '泄洪', 4: '涵洞积水', 8: '门关'}
UNITS = ('U1', 'U2', 'U3')
REED = 'soundstage_2:soundstage>main'


def load(src):
    layout = json.loads((src/'moonwatch_layout.json').read_bytes())
    states = json.loads((src/'mechanisms.json').read_bytes())
    layers = {}
    for s in layout['layers']:
        name = s['id']
        base = 'grid' if name == 'main' else 'grid_'+name
        shape = (s['nz'], s['nx'])
        h = np.fromfile(src/(base+'_height.f32'), '<f4').reshape(shape)
        mask = np.fromfile(src/(base+'_flag.u8'), 'u1').reshape(shape)
        assert np.isfinite(h).all() and s['step'] <= .5
        layers[name] = dict(s, mask=mask, h=h)
    line = layout['layout']['zipline']
    start, end = line['start'], line['end']
    states['links'].append(dict(id='zipline',sourceId='zipline',type='zipline',at=start[::2],land=end[::2],
                                to='main',oneWay=True,transferSeconds=line['seconds'],**{'from':'tower'}))
    layout['markers'].append(dict(id='zipline',key='Interact/zipline',type='stair',name='溜索',layer='tower',
                                  x=start[0],z=start[2],standing=False))
    return layers, layout['markers'], states


def near(s, x, z, reach):
    pitch = s['step']
    u, v = (x-s['x'])/pitch-.5, (z-s['z'])/pitch-.5
    r = int(np.ceil(reach/pitch))
    yy, xx = np.mgrid[max(0, int(v)-r):min(s['nz'], int(v)+r+2),
                      max(0, int(u)-r):min(s['nx'], int(u)+r+2)]
    d = (xx-u)**2+(yy-v)**2
    ids = np.flatnonzero((d <= (reach/pitch)**2) & ((s['mask'][yy, xx] & 1) == 0))
    return (yy*s['nx']+xx).ravel()[ids[np.argsort(d.ravel()[ids])]]


def anchors(layers, marks, states):
    targets, hops = {}, []
    for m in marks:
        s = layers[m['layer']]
        if 'approach' in m:
            cells = np.array(m['approach'], dtype=int)
        elif m['standing'] or m['type'] == 'stair':
            cells = near(s, m['x'], m['z'], 1.14 if m['type'] == 'stair' else .4)
            if m['standing']:
                cells = cells[:1]
        else:
            continue
        targets[m['id']] = (m, cells)
    for t in states['transitions']:
        for f, to in [('a', 'b'), ('b', 'a')]:
            src, dst = t['id']+'-'+f, t['id']+'-'+to
            m = targets[dst][0]
            land = near(layers[m['layer']], m['x'], m['z'], .4)
            hops.append((src, m['layer'], land, 0))
    for t in states['links']:
        land = (np.array([t['landingCell']], dtype=int) if 'landingCell' in t else
                near(layers[t['to']], *t['land'], 2.5))
        hops.append((t['id'], t['to'], land, 2 if t.get('blockedOnPeak') else 0))
    return targets, hops


def authored_transfers(layers, targets, states, logic):
    """Validate exact approach and landing cells in their respective state and water level."""
    links = [link for link in states['links'] if 'landingCell' in link]
    report = []
    for link in links:
        key, unit = link['id'], link.get('variant')
        marker, approach = targets[key]
        if unit in UNITS and (marker.get('variant') != unit or link['sourceCell'] not in approach):
            raise ValueError(('检修通道原交互站位', key, unit))
        feet = [(link['to'], link['landingCell'], link['land'])]
        if 'sourceCell' in link:
            feet.append((link['from'], link['sourceCell'], link['at']))
        distances = []
        for layer, cell, point in feet:
            f = layers[layer]
            if not 0 <= cell < f['nx']*f['nz']:
                raise ValueError(('通道脚点越界', key, layer, cell))
            v,u = divmod(cell,f['nx'])
            distance = math.hypot(f['x']+(u+.5)*f['step']-point[0], f['z']+(v+.5)*f['step']-point[1])
            if distance > 1.5:
                raise ValueError(('通道脚点距锚过远', key, layer, cell, distance))
            distances.append(distance)
            cells = [cell]
            if key == REED:
                if layer != 'main' or cell == 5009848 or distance > 1e-5 or not (0<u<f['nx']-1 and 0<v<f['nz']-1):
                    raise ValueError(('涵管落脚格', key, cell))
                cells.extend([cell-1,cell+1,cell-f['nx'],cell+f['nx']])
            codes = f['mask'].ravel()[cells]
            for selection in (logic.default, logic.pressure):
                choice = dict(selection,maint=unit) if unit in UNITS else selection
                if np.any((codes==1) | ~logic.flags(choice)[codes//2]):
                    raise ValueError(('通道脚点状态封闭', key, layer, cells, choice['maint'], choice['flood']))
        report.append(dict(id=key,variant=unit,landingCell=link['landingCell'],
                           sourceCell=link.get('sourceCell'),maxAnchorDistance=max(distances),
                           water=['base','peak'],walkableLandingCells=5 if key==REED else 1))
    if any(row['variant'] in UNITS for row in report):
        for i, unit in enumerate(UNITS,1):
            actual = Counter((t['sourceId'],t['from'],t['to']) for t in links if t.get('variant')==unit)
            expected = Counter([(f'pit{i}','G','T'),(f'pit{i}','T','G'),(f'cone{i}','T','D'),
                                (f'cone{i}','D','T'),('tail','D','main')])
            if actual != expected:
                raise ValueError(('机组通道缺漏', unit, actual, expected))
        if not any(row['id']==REED for row in report):
            raise ValueError('缺芦苇涵管导出落脚')
    return report


def reachability(layers, targets, hops, flags, triangle_maps=None, maint='U1'):
    labels = {k: ndi.label((s['mask'] & (flags | 1)) == 0)[0].ravel()
              for k, s in layers.items()} if triangle_maps is None else triangle_maps

    def ids(name, cells):
        return {(name, int(i)) for i in np.unique(labels[name][cells]) if i}

    positions = {key: ids(m['layer'], cells) for key, (m, cells) in targets.items()
                 if m['type']!='link' or m.get('variant') not in UNITS or m['variant']==maint}
    starts = {key: pts for key, pts in positions.items() if targets[key][0]['type'] == 'spawn'}
    if len(starts) != 8 or any(len(pts) != 1 for pts in starts.values()):
        raise ValueError('出生点 '+str(starts))
    graph = defaultdict(set)
    for key, dest, cells, blocked in hops:
        if blocked & flags or key not in positions:
            continue
        end = labels[dest][cells]
        end = end[end != 0]
        if not len(end):
            if not flags:
                raise ValueError('落脚点 '+key)
            continue
        for node in positions[key]:
            graph[node].add((dest, int(end[0])))
    results, seen = {}, set()
    for spawn, begin in starts.items():
        arrived = set(begin)
        stack = list(begin)
        while stack:
            for n in graph[stack.pop()] - arrived:
                stack.append(n)
                arrived.add(n)
        missing = set()
        for key, pts in positions.items():
            m = targets[key][0]
            if not pts & arrived or (flags & 2 and (key == 'ferry' or key.startswith('outlet:'))):
                missing.add(m['key'])
        results[spawn] = sorted(missing)
        seen |= arrived
    return results


def reduce_chain(path, level, tol, step):
    """等状态分界线的 Douglas–Peucker。交汇点固定，竖向起伏也能触发保点。"""
    if len(path)<3:
        return path
    ids = {0,len(path)-1}
    todo = [(0,len(path)-1)]
    while todo:
        lo,hi = todo.pop()
        if hi<=lo+1:
            continue
        x,z = path[lo]
        u,v = path[hi][0]-x,path[hi][1]-z
        den = u*u+v*v
        if den==0:
            pivot = max(range(lo+1,hi),key=lambda i:(path[i][0]-x)**2+(path[i][1]-z)**2)
        else:
            first = level[z,x]
            dy = level[z+v,x+u]-first
            pivot, score = -1,1.
            for i in range(lo+1,hi):
                px,pz = path[i]
                dx,dz = px-x,pz-z
                t = min(1,max(0,(dx*u+dz*v)/den))
                error = max(((dx-t*u)**2+(dz-t*v)**2)*(step/tol)**2,
                            ((level[pz,px]-first-dy*t)/.105)**2)
                if error>score:
                    pivot,score = i,error
        if pivot!=-1:
            ids.add(pivot)
            todo.extend(((lo,pivot),(pivot,hi)))
    if path[0]==path[-1] and len(ids)<4:
        return path
    return [path[i] for i in sorted(ids)]


def contours(field,level,step,tol):
    # field 含一圈邻块。每条内边只描一次，两侧状态均随边保留。
    import shapely as sh
    n = TILE
    mask = field[1:-1,1:-1]
    adj = defaultdict(list)
    def edge(a,b,l,r):
        adj[a].append((b,l,r))
        adj[b].append((a,r,l))
    for j,i in zip(*np.where(mask[1:]!=mask[:-1])):
        x,z = int(i),int(j)+1
        edge((x,z),(x+1,z),int(mask[z,x]),int(mask[z-1,x]))
    for j,i in zip(*np.where(mask[:,1:]!=mask[:,:-1])):
        x,z = int(i)+1,int(j)
        edge((x,z),(x,z+1),int(mask[z,x-1]),int(mask[z,x]))
    paths = []
    border = lambda p: p[0] in (0,n) or p[1] in (0,n)
    used = set()
    nodes = [p for p,v in adj.items() if len(v)!=2 or border(p)]
    stops = set(nodes)
    for p in nodes+list(adj):
        for q,l,r in adj[p]:
            if (p,q) in used:
                continue
            line = [p]
            a,b = p,q
            while True:
                used.add((a,b))
                used.add((b,a))
                line.append(b)
                if b in stops or b==p:
                    break
                (c,left,right),(d,ll,rr) = adj[b]
                if c==a:
                    c,left,right = d,ll,rr
                assert (left,right)==(l,r)
                a,b = b,c
            paths.append((line,l,r))
    # 接缝的两侧都读同两行格子，合并条件跳变点。固定同一方向和高差容差。
    rim = []
    for flip in (False,True):
        f = field.T if flip else field
        for j in (0,n):
            left,right = f[j+1,1:-1], f[j,1:-1]
            changes = np.flatnonzero((left[1:]!=left[:-1])|(right[1:]!=right[:-1]))+1
            spans = [0,*changes,n]
            for a,b in zip(spans,spans[1:]):
                line = [(j,i) if flip else (i,j) for i in range(a,b+1)]
                line = reduce_chain(line,level,tol,step)
                l,r = (int(right[a]),int(left[a])) if flip else (int(left[a]),int(right[a]))
                rim.extend((p,q,l,r) for p,q in zip(line,line[1:]))
    # 端点在另一条边内部、重复边和穿越均须退回对应弧段原轮廓。
    raw = set()
    while True:
        arcs,owners = list(rim),[-1]*len(rim)
        for i,(line,l,r) in enumerate(paths):
            chain = line if i in raw else reduce_chain(line,level,tol,step)
            arcs.extend((a,b,l,r) for a,b in zip(chain,chain[1:]))
            owners.extend([i]*(len(chain)-1))
        lines = sh.linestrings([[a,b] for a,b,l,r in arcs])
        if sh.is_simple(sh.multilinestrings(lines)):
            return arcs
        i,j = sh.STRtree(lines).query(lines,predicate='intersects')
        bad = (i<j)&~sh.relate_pattern(lines[i],lines[j],'FF*F*****')
        revert = {owners[k] for k in np.r_[i[bad],j[bad]]}-{ -1 }-raw
        if not revert:
            raise ValueError('约束边自交')
        raw.update(revert)


@njit
def locate(xz,y,tri,state,field,h,step,tol):
    """栅格中心逐个重投影。轮廓内用重心坐标，边缘只准投到同状态的最近边。"""
    n = len(field)
    dist = np.full((n,n),1e6)
    intrusions = 0
    err = np.zeros((n,n))
    owner = np.full((n,n),-1,np.int32)
    for index,row in enumerate(tri):
        if state[index]&1:
            continue
        a,b,c = row
        x,z = xz[a]
        u,v = xz[b]
        p,q = xz[c]
        den = (u-x)*(q-z)-(p-x)*(v-z)
        assert den>0
        lo = max(0,int((min(x,u,p)-tol)/step-.5))
        hi = min(n,int((max(x,u,p)+tol)/step+.5)+1)
        for j in range(max(0,int((min(z,v,q)-tol)/step-.5)),min(n,int((max(z,v,q)+tol)/step+.5)+1)):
            for i in range(lo,hi):
                if state[index]==field[j,i] and dist[j,i]==0:
                    continue
                xx,zz = (i+.5)*step,(j+.5)*step
                r = ((xx-x)*(q-z)-(zz-z)*(p-x))/den
                t = ((u-x)*(zz-z)-(v-z)*(xx-x))/den
                if state[index]!=field[j,i]:
                    if r>1e-9 and t>1e-9 and r+t<1-1e-9:
                        intrusions += 1
                    continue
                d = 0.
                if r>=-1e-9 and t>=-1e-9 and r+t<=1+1e-9:
                    yy = y[a]+r*(y[b]-y[a])+t*(y[c]-y[a])
                else:
                    d = dist[j,i]
                    yy = 0.
                    for k in range(3):
                        aa,bb = row[k],row[(k+1)%3]
                        ax,az = xz[aa]
                        dx,dz = xz[bb,0]-ax,xz[bb,1]-az
                        s = min(1.,max(0.,((xx-ax)*dx+(zz-az)*dz)/(dx*dx+dz*dz)))
                        dd = (xx-ax-s*dx)**2+(zz-az-s*dz)**2
                        if dd<d:
                            d = dd
                            yy = y[aa]+s*(y[bb]-y[aa])
                if d<dist[j,i]:
                    dist[j,i] = d
                    err[j,i] = abs(h[j,i]-yy)
                    owner[j,i] = index
    assert intrusions==0,'轮廓吞入异状态格心'
    return owner,err,np.sqrt(dist)


def tile_mesh(field, level, height, step, tol):
    """每块一次 PSLG。阻挡区也参与剖分，沿有方向的约束边给两侧面赋条件，再剔除阻挡。"""
    arcs = contours(field,level,step,tol)
    xy = sorted({p for a,b,l,r in arcs for p in (a,b)})
    index = {p:i for i,p in enumerate(xy)}
    edges = np.array([(index[a],index[b]) for a,b,l,r in arcs],dtype='i4')
    codes = np.array([(l,r) for a,b,l,r in arcs],dtype='i4')
    y = np.rint([level[z,x]*100 for x,z in xy]).astype(int).tolist()
    dots = np.rint(np.array(xy)*step*100).astype(int).tolist()
    mask = field[1:-1,1:-1]
    free = mask!=1
    for generation in range(32):
        q = triangle.triangulate(dict(vertices=dots,segments=edges),'pQn')
        assert len(q['vertices'])==len(dots) and len(q['segments'])==len(edges),'约束边分裂'
        tri,nb = q['triangles'],q['neighbors']
        # Triangle 的邻面 i 位于顶点 i 的对边。
        a,b = tri[:,[1,2,0]],tri[:,[2,0,1]]
        keys = (edges*len(dots)+edges[:,::-1]).ravel()
        order = np.argsort(keys)
        test = a*len(dots)+b
        idx = order[np.searchsorted(keys[order],test).clip(0,len(keys)-1)]
        constrained = keys[idx]==test
        assert np.all(constrained | (nb>=0)), '外框断边'
        from_id,to_id = np.where(~constrained)
        graph = csr_matrix((np.ones(len(from_id),'u1'),(from_id,nb[from_id,to_id])),shape=(len(tri),)*2)
        size, regions = connected_components(graph,directed=False)
        state = np.full(size,-1,'i4')
        rows = np.where(constrained)[0]
        assign = codes.ravel()[idx[constrained]]
        state[regions[rows]] = assign
        flags = state[regions]
        assert np.all(flags>=0) and np.array_equal(flags[rows],assign),'面状态冲突'
        xz,yy = q['vertices']*.01,np.asarray(y)*.01
        own,err,distance = locate(xz,yy,tri,flags,mask,height,step,tol+.01)
        assert np.all(own[free]>=0) and distance[free].max()<1e-7,'轮廓偏差'
        # 每个高差超限的三角面只加最坏的一个格心。只在轮廓内部增加点。
        candidates = (err>.145)&free&(distance==0)
        pixels = np.flatnonzero(candidates)
        if not len(pixels) or err[free].max()<=.35 and np.count_nonzero(err>.148)<free.sum()*.04:
            break
        ids = own.ravel()[pixels]
        sequence = np.lexsort((-err.ravel()[pixels],ids))
        target = pixels[sequence[np.r_[True,np.diff(ids[sequence])!=0]]]
        old = set(map(tuple,dots))
        for cell in target:
            j,i = divmod(int(cell),TILE)
            point = (round((i+.5)*step*100),round((j+.5)*step*100))
            if point in old:
                continue
            dots.append(point)
            y.append(round(float(height[j,i])*100))
        if len(old)==len(dots):
            break
    if err[free].max()>.4:
        j,i = np.unravel_index(err.argmax(),err.shape)
        raise ValueError(('高差',err[j,i],j,i,distance[j,i],xz[tri[own[j,i]]],yy[tri[own[j,i]]],height[j,i]))
    keep = flags!=1
    used,indices = np.unique(tri[keep,::-1].ravel(),return_inverse=True)
    indices = indices.reshape(-1,3)
    xyz = np.column_stack((np.asarray(dots)[:,0],y,np.asarray(dots)[:,1]))[used]*10
    samples = np.full(mask.shape,-1,np.int32)
    samples[free] = (np.cumsum(keep)-1)[own[free]]
    assert np.array_equal(flags[keep][samples[free]],mask[free])
    # 所有可走与不可走之间的单边都必须在剖分的约束里，接缝上的状态取邻块真实值。
    outer = {(tuple(dots[index[a]]),tuple(dots[index[b]])) if l==1 else
             (tuple(dots[index[b]]),tuple(dots[index[a]])) for a,b,l,r in arcs if (l==1)!=(r==1)}
    return xyz,indices,flags[keep],samples,err[free],distance[free],outer


def triangulate(s,logic):
    h,mask = s['h'],s['mask']
    nz,nx = mask.shape
    step = s['step']
    pad = ((0,-nz%TILE),(0,-nx%TILE))
    field = np.pad(np.where(mask&1,1,mask),pad,constant_values=1)
    height = np.pad(h,pad)
    allowed = field!=1
    rows,cols = field.shape
    level = np.zeros((rows+1,cols+1),'f8')
    weight = np.zeros_like(level)
    for dz,dx in ((0,0),(0,1),(1,0),(1,1)):
        span = np.s_[dz:dz+rows,dx:dx+cols]
        level[span] += height*allowed
        weight[span] += allowed
    level /= np.maximum(1,weight)
    padded = np.pad(field,1,constant_values=1)
    out,errors,offsets,states,tiles,mesh = [],[],[],[],[],[]
    samples = np.full(field.shape,-1,'i4')
    expected = set()
    count = 0
    pitch = int(round(TILE*step*100))
    stride = cols*100+1
    choices = Counter()
    seam_y = {}
    for j in range(0,rows,TILE):
        for i in range(0,cols,TILE):
            span = np.s_[j:j+TILE,i:i+TILE]
            if not allowed[span].any():
                continue
            tx,tz = i//TILE,j//TILE
            # 从细轮廓起试。需要回细时只收紧本块的内部弧，接缝与容差无关。
            for tol in ((TOLERANCE,.125,.06) if step==.25 else (.06,.035)):
                try:
                    result = tile_mesh(padded[j:j+TILE+2,i:i+TILE+2],
                        level[j:j+TILE+1,i:i+TILE+1],height[span],step,tol)
                    break
                except (AssertionError,ValueError) as exc:
                    if tol==(.06 if step==.25 else .035):
                        raise ValueError((s['id'],tx,tz,exc)) from exc
            choices[tol] += 1
            xyz,indices,state,owner,err,dist,outer = result
            if len(xyz)>4095:
                raise ValueError(('顶点溢出',s['id'],tx,tz,len(xyz)))
            out.append(dict(x=tx,z=tz,vertices=xyz.tolist(),triangles=indices.ravel().tolist(),conditions=(state//2).tolist()))
            rec = out[-1]
            body = json.dumps([rec[k] for k in ('vertices','triangles','conditions')],separators=(',',':'))
            rec.update(faces=len(indices),sha256=hashlib.sha256(body.encode()).hexdigest())
            errors.append(err)
            offsets.append(dist)
            samples[span][owner>=0] = owner[owner>=0]+count
            count += len(indices)
            states.append(state)
            tiles.append(np.full(len(state),len(out),'i4'))
            shift = (tz*stride+tx)*pitch
            ids = (xyz[:,2]//10)*stride+xyz[:,0]//10+shift
            mesh.append(ids[indices])
            on_rim = np.isin(xyz[:,[0,2]],(0,pitch*10)).any(axis=1)
            for vid,y in zip(ids[on_rim],xyz[on_rim,1]):
                assert seam_y.setdefault(vid,y)==y,'接缝高程不同'
            expected.update((a[1]*stride+a[0]+shift,b[1]*stride+b[0]+shift) for a,b in outer)
    tri,state,tiles = map(np.concatenate,(mesh,states,tiles))
    # 顺时针三角形。所有非约束边（含跨块边）须完整反配，且高程同源。
    sides,ends = tri.ravel(),tri[:,[1,2,0]].ravel()
    base = np.int64(stride*(rows*100+1))
    line = np.minimum(sides,ends)*base+np.maximum(sides,ends)
    order = np.argsort(line)
    paired = np.diff(line[order])==0
    assert not np.any(paired[:-1]&paired[1:]),'非流形'
    a,b = order[:-1][paired],order[1:][paired]
    assert np.all(sides[a]==ends[b]),'绕序错误'
    outside = order[~(np.r_[paired,False]|np.r_[False,paired])]
    assert set(zip(sides[outside],ends[outside]))==expected,'裂缝或 T 接点'
    z,x = np.divmod(tri,stride)
    cross = (z[:,1]-z[:,0])*(x[:,2]-x[:,0])-(z[:,2]-z[:,0])*(x[:,1]-x[:,0])
    assert cross.min()>0
    src,dst = a//3,b//3
    labels = {}
    logic.check(s,samples[:nz,:nx],state,out)
    for f,selection in ((0,logic.default),(14,logic.pressure)):
        enabled = logic.flags(selection)
        active = enabled[state//2]
        edges = active[src]&active[dst]
        graph = csr_matrix((np.ones(edges.sum(),'u1'),(src[edges],dst[edges])),shape=(count,)*2)
        _,ids = connected_components(graph,directed=False)
        grid = np.where(active[samples]&(samples>=0),ids[samples]+1,0)
        truth,num = ndi.label((field!=1)&enabled[field//2])
        assert np.array_equal(truth!=0,grid!=0),'可走格不一致'
        # 逐格双射，既不能将两个独立区域误接，也不能把一个连通区域撕开。
        component = np.zeros(num+1,'i4')
        component[truth] = grid
        assert np.array_equal(component[truth],grid) and len(np.unique(component))==num+1,'连通分量不同'
        assert len(np.unique(ids[active]))==num,'存在没有栅格支撑的三角孤岛'
        labels[f] = grid[:nz,:nx].ravel()
    errors,offsets = np.concatenate(errors),np.concatenate(offsets)
    stats = dict(vertices=sum(len(t['vertices']) for t in out),triangles=count,tiles=len(out),
                 maxVertices=max(len(t['vertices']) for t in out),seamEdges=int((tiles[src]!=tiles[dst]).sum()),
                 area=float(allowed.sum()*step**2),meshArea=float(cross.sum()/20000),pruned=s['pruned'],
                 heightP95=float(np.percentile(errors,95)),heightMax=float(errors.max()),
                 projectionMax=float(offsets.max()),projected=int((offsets>1e-7).sum()),
                 cells=len(errors),toleranceTiles=dict(choices))
    print(s['id'],stats,flush=True)
    assert stats['heightP95']<=.15 and stats['heightMax']<=.4
    return dict(id=s['id'],origin=[s['x']+s['offset'][0],s['offset'][1],s['z']+s['offset'][2]],
                tileSizeMM=pitch*10,dimensions=[cols//TILE,rows//TILE],stats=stats,tiles=out),labels


def bake(src, check):
    manifest = json.loads((src/'manifest.json').read_bytes())
    for file, record in manifest['files'].items():
        if file.startswith('grid') or file in ('mechanisms.json', 'moonwatch_layout.json', 'solids.json','states.json'):
            if hashlib.sha256((src/file).read_bytes()).hexdigest() != record['sha256']:
                raise ValueError('输入摘要失配 '+file)
    collision = json.loads((src.parent/'collision_boxes.json').read_bytes())
    if collision['gridHash'] != manifest['dataHash'] or collision['collisionPolicy'] != 'solid-geometry':
        raise ValueError('碰撞、白模栅格版本不一致')
    layers, marks, states = load(src)
    # 先独立跑白模，随后以读回的代理和真实静态网格复算足圈。
    from moonwatch_geometry import raster, verified_shells
    actors = [m for m in marks if m['standing']]
    rows = verified_shells(src,collision)
    main = layers['main']
    delta,changed,hits = raster(rows,main,src,actors)
    assert not hits, hits
    zones = np.fromfile(src/'grid_zone.u8','u1').reshape(delta.shape)
    counts = {k:int(np.sum(delta & (zones==i+1))) for i,k in enumerate(manifest['zones'])}
    assert counts==collision['stats']['addedCells']
    audit = dict(addedCells=counts,addedArea={k:v*main['step']**2 for k,v in counts.items()},
                 changedSolids=[rows[i] for i in changed],standing=len(actors),hits=hits)
    # 代理足圈与原型边界的差异独立列出，不能用代理覆盖设计侧的默认格。
    audit['extraIndices'] = np.flatnonzero(delta).tolist()
    print('MOONWATCH_COLLISION_OK',audit,flush=True)
    logic = Conditions(json.loads((src/'states.json').read_bytes()),states)
    for layer in layers.values():
        logic.compile(layer)
    print('局部条件',len(logic.conditions),logic.pairs,logic.max_height,flush=True)
    def selected(choice):
        enabled = logic.flags(choice)
        return {k:dict(s,mask=np.uint8((s['mask']==1)|~enabled[s['mask']//2])) for k,s in layers.items()}
    default, pressure = selected(logic.default),selected(logic.pressure)
    targets, hops = anchors(default, marks, states)
    authored = authored_transfers(layers,targets,states,logic)
    maint = logic.default['maint']
    opened = reachability(default,targets,hops,0,maint=maint)
    strict = reachability(pressure,targets,hops,14,maint=maint)
    differences = {}
    for bit,label in BITS.items():
        choice = dict(logic.default)
        for group,r in logic.pressure.items():
            if bit==(2 if group in ('flood','seep') else 4 if group=='outer.culvert' else 8):
                choice[group]=r
        differences[label] = reachability(selected(choice),targets,hops,bit,maint=maint)
    graphs, mapped = [], {0: {}, 14: {}}
    for name, s in layers.items():
        graph, labels = triangulate(s,logic)
        graphs.append(graph)
        for state in mapped:
            mapped[state][name] = labels[state]
    if check:
        for f, expected in ((0, opened), (14, strict)):
            result = reachability(layers, targets, hops, f, mapped[f],maint=maint)
            if expected != result:
                raise ValueError(('网格与三角面可达性不一致', f, result))
    unique = sorted(set().union(*strict.values()))
    by_key = {m['key']: m for m in marks}
    blocked = [{'key': k, 'name': by_key[k]['name'], 'layer': by_key[k]['layer'],
                'reasons': [label for label, rows in differences.items() if any(k in r for r in rows.values())] or ['组合封锁']}
               for k in unique]
    summary = dict(vertices=sum(g['stats']['vertices'] for g in graphs), triangles=sum(g['stats']['triangles'] for g in graphs),
                   maxVertices=max(g['stats']['maxVertices'] for g in graphs), tiles=sum(len(g['tiles']) for g in graphs),
                   seamEdges=sum(g['stats']['seamEdges'] for g in graphs), starts=len(opened), targets=len(targets),
                   open={k: len(v) for k, v in opened.items()}, strict={k: len(v) for k, v in strict.items()},
                   isolatedByCause=dict(Counter(r for p in blocked for r in p['reasons'])))
    links = {r['id']:r for r in states['links']}
    transitions = {r['id']:r for r in states['transitions']}
    transfers = []
    for k,d,c,flags in hops:
        m = targets[k][0]
        t = links.get(k)
        if not t:
            st = transitions[k[:-2]]
            dest = st['b' if k.endswith('-a') else 'a']
            t = dict(land=[dest['x'],dest['z']],type='transition',transferSeconds=st.get('seconds',0))
        transfers.append(dict(source=k,layer=m['layer'],at=[m['x'],m['z']],dest=d,land=t['land'],landingCell=int(c[0]),
                              oneWay=bool(t.get('oneWay')),lockMode=t.get('lockMode'),kind=t['type'],
                              seconds=t.get('transferSeconds'),blockedOnPeak=bool(flags)))
        transfers[-1].update({key:t[key] for key in ('sourceId','variant','sourceCell') if key in t})
    assert logic.pairs=={('drift','flood'),('seep','trolley'),('flood','moon_drop')}
    for hop in states['hops']:
        matches = [r for r in transfers if r['layer']==hop['from'] and r['dest']==hop['to']
                   and np.allclose(r['at'],hop['at']) and np.allclose(r['land'],hop['landing'])]
        assert len(matches)==1, hop
        r = matches[0]
        f = default[r['dest']]
        cell = hop['landingCell']
        assert f['mask'].flat[cell] == 0 and cell in near(f,*hop['landing'],.4), hop
        r['landingCell'] = cell
    summary.update(conditions=len(logic.conditions),tileRefs=sum(map(len,logic.tiles.values())),
                   maxGroups=logic.max_groups,maxCombinations=logic.max_product,
                   splitHeights=0,maxHeightDelta=logic.max_height,replays=logic.results)
    summary['authoredTransfers'] = len(authored)
    return dict(summary=summary,collisionCheck=audit,transferCheck=authored,gridHash=manifest['dataHash'],strict=strict,isolated=blocked,
                graphs=graphs,hops=transfers,conditionSets=logic.conditions,groupTiles=logic.tiles)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--src', type=Path, default=ROOT/'export')
    ap.add_argument('--out', type=Path, default=ROOT/'navigation.json')
    ap.add_argument('--check', action='store_true')
    args = ap.parse_args()
    try:
        data = bake(args.src, args.check)
        if args.check and data['summary']['triangles']>250000:
            print('超阶段 4.1 目标，按图报告',[(g['id'],g['stats']['triangles']) for g in data['graphs']])
        blob = json.dumps(data, ensure_ascii=False, separators=(',', ':'))
        temp = args.out.with_suffix('.tmp')
        temp.write_text(blob,encoding='utf8')
        temp.replace(args.out)
        print('MOONWATCH_NAV_OK', json.dumps(data['summary'], ensure_ascii=False))
    except Exception as err:
        print('MOONWATCH_NAV_FAIL', err, file=sys.stderr)
        raise


if __name__ == '__main__':
    main()

