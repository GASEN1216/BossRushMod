"""复核生产数据的连续走面及多层视线。离线像素统计不含游戏里的动态遮挡、敌人和后处理。"""
import os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import hashlib
import io
import json
import re
import struct
from functools import lru_cache
from pathlib import Path

import numpy as np
import shapely as sh
import shapely.affinity
import moonwatch_art4_shapes as S
from myriad_blockout import ROOT,FRONT,SIDES,rooms
from myriad_city import WIDTH,COURTS
from myriad_kits import DEST,block_set,label,packwalk,eave_case
from myriad_studio import basis,camera,raster

OUT=ROOT/'Build'/'MyriadArt'/'City22'
WALK={i['key']:i for i in json.loads((DEST/'walk.json').read_bytes())}
INDEX=json.loads((DEST/'shapes.json').read_bytes())
SHAPES={}
ROOMS={r[0]:r for r in rooms()}


def read():
    hashes={}
    SHAPES.clear()
    with (DEST/'shapes.dat').open('rb') as f:
        while b:=f.read(1):
            key=f.read(b[0]).decode('ascii')
            n,t=struct.unpack('<ii',f.read(8))
            a=np.fromfile(f,'<f4',count=n*10).reshape(n,10)
            tri=np.fromfile(f,'<i4',count=t).reshape(-1,3)
            digest=hashlib.sha256(a.tobytes())
            digest.update(tri.tobytes())
            assert key not in hashes and n and t and tri.min()>=0 and tri.max()<n and np.isfinite(a).all(),key
            # 同向、三个角相同的面即使换起点、材质和索引也算重复。另查半桥的不同轮廓共面。
            vertices=a[tri,:3]
            corner=np.argmin(vertices@np.array([113.,23.,1.]),axis=1)
            faces=vertices[np.arange(len(tri))[:,None],(corner[:,None]+np.arange(3))%3]
            stamps=np.ascontiguousarray(faces.reshape(-1,9)).view('V36')
            assert len(np.unique(stamps))==len(tri),(key,'重复三角面')
            hashes[key]=digest.hexdigest()
            SHAPES[key]=S.Shape(a[:,:3],a[:,3:6],a[:,6:9],tri,a[:,9].astype('i4'))
    assert all(i['sha256']==hashes[i['id']] for i in INDEX.values())
    assert set(hashes)=={i['id'] for i in INDEX.values()}
    prices=json.loads((DEST/'budget.json').read_bytes())
    assert len(prices)==len(WALK)==88 and {r['model'] for r in prices}==set(WALK)
    assert all(0<r['worstCase']<=r['withRig']<=25000 for r in prices)
    # 用导出的 walk、哈希表逐字节还原 MYR3。确保离线测的是即将发布的碰撞和实际桥面索引。
    table=io.BytesIO()
    table.write(b'MYR3'+struct.pack('<i',len(WALK)))
    for room in WALK.values():packwalk(table,room)
    table.write(struct.pack('<i',len(INDEX)))
    for key,row in INDEX.items():
        label(table,key)
        label(table,row['id'])
    assert table.getvalue()==(DEST/'table.bytes').read_bytes(),'table.bytes 与离线支持面或装配索引不一致'
    print('verified',len(SHAPES),'meshes',len(INDEX),'names',len(WALK),'layouts, no duplicate faces')


def shape(k):
    return SHAPES[INDEX[k]['id']]


def bundle(path):
    """在独立美术工作区核验入口。只读仓库内候选包，不连接 Unity 编辑器或游戏。"""
    import UnityPy
    scene=UnityPy.load(str(path))
    verified=set()
    tables=[]
    for obj in scene.objects:
        if obj.type.name=='TextAsset':
            tables.append(obj.read().m_Script.encode('utf8','surrogateescape'))
        if obj.type.name!='Mesh':continue
        mesh=obj.read()
        k=mesh.m_Name
        assert k in SHAPES and k not in verified,k
        expected=SHAPES[k]
        data=mesh.m_VertexData
        assert data.m_VertexCount==len(expected.pos) and mesh.m_IsReadable,k
        vert=np.frombuffer(data.m_DataSize,dtype='<f4').reshape(len(expected.pos),-1)
        assert set((c.offset,c.dimension) for c in data.m_Channels if c.dimension and c.format==0 and c.stream==0)>={
            (0,3),(12,3),(24,4)},k
        tri=np.frombuffer(bytes(mesh.m_IndexBuffer),'<u2' if mesh.m_IndexFormat==0 else '<u4').reshape(-1,3)
        assert np.array_equal(tri,expected.tri),(k,'tri')
        assert np.array_equal(vert[:,:3],expected.pos) and np.array_equal(vert[:,3:6],expected.normal),(k,'shape')
        assert np.array_equal(vert[:,6:9],expected.tint) and np.allclose(vert[:,9]*255,expected.cls,atol=.0001),(k,'color')
        if len(vert)>3000:
            assert vert.shape[1]==12 and np.isin(vert[:,10:],[-1,0,1]).all(),(k,'join')
        verified.add(k)
    assert verified==set(SHAPES)
    assert tables==[(DEST/'table.bytes').read_bytes()],'候选包中缺少本次生成的布局'
    print('bundle',path.name,'sha256',hashlib.sha256(path.read_bytes()).hexdigest(),len(verified),'meshes + table')


def support(name):
    slab=[]
    obstacle=[]
    for k,x,y,z,w,h,d in WALK[name]['solids']:
        rect=sh.box(x-w/2,z-d/2,x+w/2,z+d/2)
        if k==1:
            assert abs(y+h/2)<.0001
            slab.append(rect)
        elif y-h/2<1.7 and y+h/2>0:
            obstacle.append(rect)
    return sh.union_all(slab,grid_size=.0001),sh.union_all(obstacle,grid_size=.0001)


def audit():
    # 量化旧的按像素高度裁切在生产几何上的截口数。主体和翻面副本应整片退出，远处下一层须完整保留。
    for deck in ('roof','hall'):
        sets=[shape(k) for k in INDEX if k.startswith(deck) and k.endswith(('_deck','_furniture'))]
        sliced=left=0
        for m in sets:
            y=m.pos[m.tri,1]
            sliced+=np.sum((y.min(1)<-3.6)&(y.max(1)>-3.6))
            left+=np.sum(y.max(1)<-3.6)
        print(deck,'lower extent',round(min(float(m.pos[:,1].min()) for m in sets),3),
              'm, old clipped / detached triangles',sliced,left)
    counts=0
    for side,width in {**WIDTH,'tower':3}.items():
        for mask in range(1,16):
            bridge=shape(('bridge' if side=='tower' else side+'Bridge')+str(mask))
            barrier=shape(('seal' if side=='tower' else side+'Seal')+str(mask))
            for i,(u,v) in enumerate(SIDES):
                for m,base,h in ((bridge,10,.024),(barrier,9.8,3 if side in ('hall','tower') else 1.22)):
                    x,y,z=m.pos.T
                    tangent=x*v-z*u
                    front=z*v+x*u
                    lane=front>9.5
                    assert bool(lane.any())==bool(mask&(1<<i))
                    if not lane.any():continue
                    d=abs(tangent[lane]).max()
                    assert width*.5-.013<d<width*.5+.091 and abs(y[lane].max()-h)<.014,(side,mask,d,h)
                    if base==10:
                        assert abs(y[lane&(m.cls==S.WOOD)].max())<.0001
                        caps=m.tri[np.all((lane&(m.cls==S.METAL)&(y>-.04))[m.tri],axis=1)]
                        assert len(caps)==4 and np.all(abs(y[caps]-.024)<.0001),(side,mask,y[caps])
                        assert abs(front[lane].max()-12)<.002
                        # 轴心在 10.12，铜铰半径 .156，埋入底梁 36 mm。顶面只留板缝。
                        assert abs(front[lane&(y>-.001)].min()-10)<.01 and front[lane].min()>9.96
                counts+=1
    print('bridge / seal directions',counts)
    ports=0
    for code,item in WALK.items():
        name=code.split('_')[0]
        base,solid=support(code)
        half=WIDTH.get(name[:4],3)/2
        for d,id in enumerate(item['ports']):
            if id<0:continue
            x,z=SIDES[d]
            probe=sh.box(-half,6.5 if name.startswith(('roof','well')) else 8.5,half,10)
            if d:probe=sh.affinity.rotate(probe,-90*d,origin=(0,0))
            assert base.buffer(.00001).covers(probe) and solid.intersection(probe).area<1.e-5,(code,d)
            ports+=1
        if name not in COURTS:continue
        holes=sh.union_all([sh.box(*c) for c in COURTS[name]])
        assert holes.intersection(base).area<.0001 and abs(base.area+holes.area-400)<.001
        assert solid.buffer(.001).covers(holes.boundary.intersection(sh.box(-9.98,-9.98,9.98,9.98))),code
        for b in block_set(ROOMS[name],code.endswith('_b')):
            if b.kind!='floor':
                footprint=sh.box(*b.bounds())
                if b.kind in ('wall','paper','apron') or b.kind=='post' and max(abs(b.x),abs(b.z))>9.59:
                    assert holes.intersection(footprint).area<1e-6,(code,b)
                else:assert holes.distance(footprint)>=.249,(code,b)
        # 检查实际发布网格的三角形足迹。只查向上看见的走面、压边之内的装饰和台脚。
        inner=holes.buffer(-.096)
        for part in ('deck','furniture'):
            m=shape(code+'_'+part)
            tri=m.pos[m.tri]
            tri=tri[(tri[:,:,1].max(axis=1)<.087)&(tri[:,:,1].min(axis=1)>-.057)]
            if not len(tri):continue
            polys=sh.polygons(tri[:,:,[0,2]])
            overlapping=polys[(sh.area(polys)>1.e-7)&sh.intersects(polys,inner)]
            assert len(overlapping)==0,(code,part,len(overlapping),overlapping[:1])
        print(code,'court area',round(holes.area,2),'m2 /',len(COURTS[name]),'openings')
    print('full-width interfaces',ports)
    # 门楼的路牌、居民、首访落脚与直达台，以及 L02 的实际转角。吊起时单独验两个不相通的翼台。
    for key,points,r in (
        ('roof08',[(-6,-5.5),(3.45,-3.45),(0,0),(0,3.48),(1.43,3.33)],.37),
        ('roof11',[(2.26,4)],.37), ('roof09',[(-3,1)],.34)):
        base,solid=support(key)
        for p in points:
            a=sh.Point(*p)
            assert base.covers(a.buffer(r)) and solid.distance(a)>r,(key,p)
    # 灯拉绳是互动点，挂在 x=2.20 柱脚内侧 26 厘米；玩家站在半米外伸手。
    base,solid=support('roof08')
    reach=sh.LineString([(1.43,3.33),(1.94,3.33)])
    assert base.covers(reach) and not solid.intersects(reach)
    for key,pts,r in (
        ('roof00',[(0,-8.5),(-2.7,-5.4),(-5.4,-2.7),(-8.5,0)],.6),
        ('roof06',[(8.5,0),(-8.5,0)],1.2),
        ('roof09',[(8.5,0),(8.1,2.7),(5.4,5.4),(2.7,8.1),(0,8.5)],.5),
        ('roof10_b',[(0,-9.9),(0,9.9)],2.799),
        ('roof10',[(0,-8.28),(-6.18,-8.28),(-6.18,0)],1.25),
        ('roof10',[(0,8.28),(6.18,8.28),(6.18,0)],1.25)):
        base,solid=support(key)
        road=sh.LineString(pts).buffer(r,cap_style='flat',join_style='mitre')
        assert base.covers(road) and not road.intersects(solid),(key,road.difference(base).area,road.intersection(solid).area)
    print('anchor and route checks passed')


# 首访发牌由种子 1227 回读。门点按双向约束配对，断头的实际遮板也投影到画面里。
DEAL=[(int(i),int(m,16)) for i,m in (s.split('/') for s in '''
26/F 20/F 05/F 25/F 43/C 41/E 09/F 29/F
11/F 33/E 04/F 32/E 30/D 02/F 17/F 15/F
18/F 28/F 00/F 07/F 37/7 24/F 36/D 45/A
44/9 27/F 46/6 01/F 13/F 23/F 34/7 39/D
08/F 38/B 35/B 31/B 16/F 22/F 47/C 19/F
21/F 14/F 10/F 03/F 12/F 06/F 40/E 42/5
'''.split())]


def decks():
    world=(ROOT/'Myriad'/'MyriadWorld.cs').read_text(encoding='utf-8-sig')
    numbers=re.findall(r'-?\d+',world.split('int[] Roof = {',1)[1].split('}',1)[0])
    roof={}
    for i in range(48):
        k=int(numbers[(i%8+3)%8+8*(i//8)])
        if k>=0:roof[i]=('roof10_b' if k==10 else 'roof%02d'%k,5 if k==10 else 15)
    gallery={i:('hall%02d'%FRONT[n],m) for i,(n,m) in enumerate(DEAL)}
    well={i:('well%02d'%(i%10 if i<24 else 10+(i-24)%4),15) for i in range(48)}
    return roof,gallery,well


def at(x,z):
    return x%8+8*(z%6)


@lru_cache(54)
def assemble(key,mask,openings):
    parts=[key+'_'+k for k in ('deck','furniture','lights','structure')]
    if mask:parts.append(key[:4]+'Bridge'+str(mask))
    if openings&~mask:parts.append(key[:4]+'Seal'+str(openings&~mask))
    chest=sum(1<<a for a in WALK[key]['anchors'])
    if chest:parts.append(('eaveChests' if eave_case(key) else 'chests')+str(chest))
    return S.join([shape(p) for p in parts])


def preview(name,origin,top=0,point=(0,.1,0),render=True):
    from myriad_preview import raster
    groups=[]
    for level,rooms in enumerate(decks()[top:]):
        parts=[]
        for dx in range(-1,2):
            for dz in range(-1,3 if level else 2):
                u,v=origin%8+dx,origin//8+dz
                i=at(u,v)
                if i not in rooms:continue
                key,doors=rooms[i]
                mask=sum(1<<j for j,(x,z) in enumerate(SIDES) if doors&(1<<j) and
                         rooms.get(at(u+x,v+z),('',0))[1]&(1<<((j+2)%4)))
                openings=sum(1<<s for s,k in enumerate(WALK[key]['ports']) if k>=0)
                m=assemble(key,mask,openings)
                parts.append(S.place(m,(dx*24,-level*12,dz*24)))
        groups.append(S.join(parts))
    meshes=S.join(groups)
    arm=45.5
    span=2*arm*np.tan(np.deg2rad(23.5)/2)
    if top!=2:
        # 同一镜头按实际投影深度竞争，读取中间一半宽高的像素比例。
        v=(meshes.pos-point)@basis(-30,55)
        tri=meshes.tri[v[meshes.tri,2].max(1)<arm-.12]
        v*=(arm/np.maximum(.1,arm-v[:,2]))[:,None]
        colors=np.repeat(np.eye(3)[:len(groups)], [len(m.pos) for m in groups],axis=0)
        for w,h in [(640,360),(840,360)]:
            q=v.copy()
            q[:,:2]=q[:,:2]*h/span+[w/2,h/2]
            rgb,_=raster(q,tri,colors,w,h)
            center=rgb[h//4:3*h//4,w//4:3*w//4]
            print(name,w,'full',np.round(rgb.mean((0,1))*100,2),'middle',np.round(center.mean((0,1))*100,2),flush=True)
    if render:camera(meshes,OUT/(name+'.png'),-30,55,point,arm,span,1120,630,True)


if __name__=='__main__':
    import sys
    OUT.mkdir(exist_ok=True,parents=True)
    read()
    if '--route-preview' in sys.argv:
        # L02 行进区间的几何视点，单位是本屋局部米。相机俯角、距离、长宽比与正式预览一致。
        for name,room,x,z in [('gate-threshold',0,.2,9.14),('east-turn',8,-4.1,-4.5),
                              ('water',15,1.05,.17),('water-west',15,-7.03,.07),
                              ('cloth',14,7.97,1.97),('cross',22,0,-6.1)]:
            preview(name,room,0,(x,.1,z))
    elif '--preview' in sys.argv:
        for key,i in [('gate',0),('east',8),('flags',16),('north',24),('long',29),('drying',14)]:
            preview(key,i,render=key!='long')
        preview('west',22,0,(-7.3,.1,0))
        preview('hall',0,1)
        preview('well',22,2)
        preview('motors',29,2)
    else:
        audit()
        if '--bundle' in sys.argv:bundle(ROOT/'Assets'/'Myriad'/'myriad_rooms')
