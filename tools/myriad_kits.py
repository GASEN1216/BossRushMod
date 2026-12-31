"""万间成品屋型。由同一份离线几何产出遮挡、行走、掉落和移动时使用的数据。"""
from pathlib import Path
from dataclasses import replace
import hashlib,struct,json,io
import numpy as np
import shapely as sh
from scipy.spatial.distance import cdist
from scipy.sparse.csgraph import connected_components
from scipy.sparse import csr_matrix
from myriad_blockout import ROOT,Block,rooms,SIDES
from myriad_city import WIDTH, layout, gate_frame, bridge_surface
from myriad_generate import OUT,VARIANTS
from myriad_interiors import wall_furnishings
from myriad_rooms import half_bridge,box,furnish,TEA,INK,BARK,SLATE,RED,COPPER
from myriad_papercuts import COLOURS,lantern
from myriad_machine import BRASS,IRON,PAPER,lathe
from myriad_span import fixtures,landings
import moonwatch_art4_shapes as S
from myriad_samples import check
from math import pi

DEST=OUT/'production'
PIVOTS=((-8.15,-7.95),(8.15,7.95),(-8.15,7.95),(8.15,-7.95))
EAVE_PIVOTS=tuple((3.91 if x>0 else -3.91,z) for x,z in PIVOTS)

def eave_case(key):
    return key.startswith('roof') and key[:6] not in ('roof10','roof12')

SILL=.54   # 正式角色长枪口离楼面约 .70 米。碰撞与窗裙按同一条腰线落位。

def block_set(room,alt):
    key,name,_=room
    result=[]
    if name=='倒屋':
        result.append(Block('post',0,0,19.591,.251,.218,3.706))
        for x in (-2.664,2.664):
            result.append(Block('post',x,0,.84,.84,.662,2.228))
            for s in (-1,1):result.append(Block('post',x+s*.223,0,.062,.062,.835,2.876))
    if name=='齿轮台':
        for s in (-1,1):
            result.append(Block('post',s*2.38,.81,.441,.852,1.15))
        if not alt:result.append(Block('post',0,.81,4.404,.72,.728,.258))
    for b in layout(room):
        k=b.kind
        if k=='bridge':continue
        if name=='天桥':
            if k=='floor':
                result.extend(landings())
                result.extend(fixtures())
                if alt:result.append(Block('floor',0,0,5.6,9.86,.239,-.239))
                else:
                    for s in [-1,1]:result.append(Block('lifted',0,s*3.76,5.6,.326,4.907,0))
                continue
            if k=='wall' and b.edge in [2,8]:continue
        if k=='cover':
            if name in ('北库','南库') and alt:b=replace(b,x=-b.x)
            if name=='倒屋':
                b=replace(b,y=3.52-min(b.h,1.472),h=min(b.h,1.472))
            if name=='牢房' and b.x<0 and b.z>0:
                # 第一只笼子的北、南、西栅始终固定。东侧两只门匣收起左右门扇。
                result.append(Block('post',b.x-1.885,b.z,.23,5,2.846))
                result.append(Block('post',b.x+1.82,b.z,.257,4.96,.44,2.41))
                for sign in (-1,1):
                    result.append(Block('post',b.x,b.z+sign*2.385,4,.23,2.833))
                    result.append(Block('post',b.x+1.82,b.z+sign*1.79,.36,1.42,2.41))
                    if not alt:
                        result.append(Block('post',b.x+1.841,b.z+sign*.54,.22,1.08,2.4))
                continue
            if name=='晒台' and alt:
                for s in [-1,1]:result.append(Block('post',b.x,b.z+s*4.237,.989,.347,2.343))
                result.append(replace(b,h=.152,y=2.161,w=.159))
                continue
            if name in ('檐门','天桥') and b.h>=1.18:b=replace(b,h=3.64)
            if (name=='脊兽顶' and b.h>1) or (name=='千里镜' and b.w==2):b=replace(b,h=b.h+.539)
            if name=='鸟房' and b.z>0:b=replace(b,h=3.164)
            if name=='戏台' and b.z>0:
                # 同 playhouse。台面一直在，卷幕只留上方横杆和两侧帷幔，不封中路射线。
                for side in (-1,1):
                    result.append(Block('post',b.x+side*2.153,b.z+.54,.199,.204,2.726,.854))
                    result.append(Block('post',b.x+side*2.153,b.z+.54,.292,.281,.406,.881))
                    result.append(Block('post',b.x+side*2.153,b.z+.54,.677,.365,.18,3.305))
                    result.append(Block('post',b.x+side*2.02,b.z+.168,.344,.264,2.356,1.042))
                result.append(Block('post',b.x,b.z+.54,4.923,.341,.192,3.484))
                result.append(Block('post',b.x,b.z+.416,4.694,.092,.092,3.335))
                if alt:
                    result.append(Block('screen',b.x,b.z+.532,4,.314,.314,3.034))
                    result.append(Block('cover',b.x+.4,b.z-.56,2.21,1.15,.824,.89))
                else:
                    result.append(Block('screen',b.x,b.z+.655,4.163,.049,2.435,.9495))
        if k=='wall' and b.h>2:
            # 纸面独立触发体，下沿和外框仍为实心。0.4 米墙厚内置 0.11 米纸。
            barrier=name.startswith('鼓楼') and alt and b.edge in (1,4)
            if not barrier:
                result.append(replace(b,h=SILL))
                result.append(replace(b,h=.652,y=2.848))
                result.append(replace(b,kind='paper',h=2.848-SILL,y=SILL,
                                      w=b.w if b.w>.5 else .106,d=b.d if b.d>.5 else .106))
                for s in (.027,.268,.521,.756,.967):
                    # 短窗的立条和窗纸一起缩窄，不能让柱脚越过挑空端头或挤进门侧。
                    post=min(.183,.048*max(b.w,b.d))
                    if b.w>.5:result.append(Block('post',b.x+(s-.5)*b.w,b.z,post,b.d,2.857-SILL,SILL-.005))
                    else:result.append(Block('post',b.x,b.z+(s-.5)*b.d,b.w,post,2.857-SILL,SILL-.005))
                continue
        if k=='lintel' and name=='矮门屋':b=replace(b,y=2.042,h=1.458)
        result.append(b)
    for furnishing in wall_furnishings(name):
        result.extend(furnishing.solids)
    return result

def walk(room,blocks,alt):
    key,name,_=room
    def rect(b):
        return sh.box(*b.bounds())
    valid=[0,2] if name=='天桥' else list(range(4))
    floor=sh.union_all([rect(b) for b in blocks if b.kind=='floor'],grid_size=.0001)
    obstacles=[rect(b) for b in blocks if b.kind not in ('paper','floor') and b.y<1.69 and b.y+b.h>.03]
    # 囚室内仍有实体地板，关门时只禁寻路和动态落位，开门后从东面进入。
    if name=='牢房' and not alt:obstacles.append(sh.box(-7,1.5,-3,6.5))
    free=floor.buffer(-.54,join_style='mitre').difference(sh.union_all(obstacles,grid_size=.0001).buffer(.537,quad_segs=4))
    sh.prepare(free)
    # 先布 2.7 米的骨干网，再从剩余空地中按最远点补到 2.25 米覆盖。
    doors=np.array(SIDES,dtype=float)[valid]*8.5
    assert sh.contains_xy(free,*doors.T).all(),(key,'blocked mouth')
    def sample(step,r):
        grid=np.stack(np.mgrid[-r:r+.001:step,-r:r+.001:step],axis=-1).reshape(-1,2)
        return grid[sh.contains_xy(free,*grid.T)]
    def edges(v):
        dist=cdist(v,v)
        pairs=np.transpose(np.where(np.triu((dist>0)&(dist<=5.21),1)))
        pairs=pairs[sh.covers(free,sh.linestrings(v[pairs]))]
        assert len(pairs)>0,key
        a=csr_matrix((np.ones(len(pairs)),pairs.T),shape=dist.shape)
        n,labels=connected_components(a,directed=False)
        return pairs,n,labels
    def scatter(step):
        pts=list(doors)
        if name=='牢房' and alt:
            pts.extend([np.array([-4.5,4.]),np.array([-2.,4.])])
        grid=sample(2.7,8.1)
        for v in grid:
            if np.linalg.norm(doors-v,axis=1).min()>1.23:pts.append(v)
        dense=sample(.5,8.5)
        if len(dense):
            dist=cdist(dense,pts).min(axis=1)
            while dist.max()>step:
                p=dense[dist.argmax()]
                pts.append(p)
                dist=np.minimum(dist,np.linalg.norm(dense-p,axis=1))
        return np.asarray(pts)
    for step in (2.14,1.71,1.4,1.12,.86):
        points=scatter(step)
        pairs,n,labels=edges(points)
        if n==(2 if name=='天桥' and not alt else 1):break
    else:raise ValueError((key,'disconnected',labels,np.bincount(labels)))
    # 稀疏连接，保留对角线。门口只有一个邻居，撤桥即完全断开。
    keep=np.ones(len(pairs),bool)
    dist=cdist(points,points)
    mask=np.zeros((len(points),len(points)),bool)
    a,b=pairs.T
    mask[a,b]=mask[b,a]=True
    for q,(a,b) in enumerate(pairs):
        candidates=mask[a]&mask[b]
        if np.any((dist[a]+dist[b])[candidates] < dist[a,b]*1.057):keep[q]=False
    pairs=pairs[keep]
    ports=[-1]*4
    for i,d in enumerate(valid):ports[d]=len(points)+i
    points=np.vstack([points,np.array(SIDES)[valid]*10.5])
    pairs=np.vstack([pairs,[[i,ports[d]] for i,d in enumerate(valid)]])
    for a,b in pairs[:-len(valid)]:
        assert free.covers(sh.LineString(points[[a,b]])),key
    ncheck=connected_components(csr_matrix((np.ones(len(pairs)),pairs.T),shape=(len(points),)*2),directed=False)[0]
    assert ncheck==n,key
    return points,pairs,ports

def produce_paths():
    DEST.mkdir(exist_ok=True,parents=True)
    allrooms=[]
    for room in rooms():
        key,name,_=room
        for alt in ([False,True] if name in VARIANTS else [False]):
            code=key+('_b' if alt else '')
            boxes=block_set(room,alt)
            pts,edges,ports=walk(room,boxes,alt)
            solids=[];anchors=[]
            for b in boxes:
                if b.kind=='chest':
                    anchors.append((EAVE_PIVOTS if eave_case(key) else PIVOTS).index((b.x,b.z)))
                    continue
                kind=1 if b.kind=='floor' else 2 if b.kind=='paper' else 3 if b.kind=='lifted' else 0
                solids.append((kind,b.x,b.y+b.h*.5,b.z,b.w,b.h,b.d))
            allrooms.append(dict(key=code,solids=solids,anchors=anchors,ports=ports,points=pts.tolist(),edges=edges.tolist()))
            print(code,len(pts),len(edges),len(solids),flush=True)
    (DEST/'walk.json').write_text(json.dumps(allrooms,ensure_ascii=False),encoding='utf8')
    return allrooms

def keep(m,mask):
    tri=m.tri[mask]
    if not len(tri):return None
    ix,reindex=np.unique(tri,return_inverse=True)
    return S.shape(m.pos[ix],m.normal[ix],m.tint[ix],reindex.reshape(-1,3),m.cls[ix])

def lower_sills(m):
    # 仅在成品墙片上压矮木裙和窗下板，窗纸和花格补齐空隙，檐梁、门洞、交接的桥与落脚点不变。
    v=m.pos.copy()
    radius=np.abs(v[:,(0,2)])
    mask=(radius.max(1)>9.36)&(radius.min(1)>1.36)&(v[:,1]>0)&(v[:,1]<2.848)
    v[mask,1]=np.interp(v[mask,1],[0,1.067,2.848],[0,SILL,2.848])
    result=S.settle(m,v)
    assert len(result.tri)==len(m.tri)
    return result

def door():
    # 两面门钉只保留可见的方帽，门板之间由深色衬板挡光。
    import moonwatch_art4_wares as W
    p=[box((0,1.496,9.808),(3.029,2.993,.278),BARK)]
    for i in range(8):
        x=(i-3.5)*.371
        for sign in (-1,1):
            z=9.807+sign*.163
            p.append(W.plate([(x+u,y,z) for u,y in [(-.177,.029),(-.177,2.96),(.177,2.96),(.177,.029)]],
                             RED if i%3 else TEA,S.WOOD,up=(0,0,sign)))
    for y in (.187,1.484,2.739):
        p.append(box((0,y,9.807),(3.038,.19,.399),IRON,S.METAL))
        for j in range(6):
            x=(j-2.5)*.489
            for sign in (-1,1):
                z=9.807+sign*.202
                p.append(W.plate([(x+u,y+v,z) for u,v in [(-.054,0),(0,.054),(.054,0),(0,-.054)]],
                                 BRASS,S.METAL,up=(0,0,sign)))
    result=S.join(p)
    assert len(result.tri)<=len(half_bridge().tri)
    return result

def label(out,key):
    raw=key.encode('ascii')
    out.write(struct.pack('B',len(raw))+raw)

def reflectors(item):
    # 只在真实窗纸内侧加同色吊灯的低灯盏。鸭子比吊灯矮，需由低火将头肩投到窗台以上。
    # 铜碟背托嵌进墙裙，底端不占走格。四面与灯笼同时熄灭，缺窗的那一面不点火。
    sides=set()
    for shape in item['solids']:
        if shape[0]!=2:continue
        _,x,_,z,*_=shape
        sides.add((0 if z>0 else 2) if abs(z)>abs(x) else (1 if x>0 else 3))
    if not sides:return None
    if item['key']=='hall37':
        # 横梁井还悬着三股救生绳。用平口碟，铜托和灯芯都收进碟里。
        pieces=[lathe([(0,.208),(.185,.288),(.185,.31),(0,.29)],5,COPPER,
                      phase=pi/10,shade=[.36,.87,1.35,.54]),
                box((0,.24,.159),(.115,.069,.243),IRON,S.METAL)]
        flame=lathe([(0,.27),(.064,.367),(0,.536)],6,'ffdc87',PAPER,shade=[.84,1.88,.75])
    else:
        pieces=[lathe([(0,.209),(.081,.209),(.182,.286),(.184,.308),(.156,.306),(.064,.254),(0,.254)],
                      8,COPPER,phase=pi/8,shade=[.33,.46,.88,1.28,1.17,.56,.36]),
                lathe([(.045,.251),(.042,.31),(.024,.325)],6,INK),
                box((0,.212,.178),(.114,.082,.235),IRON,S.METAL),
                box((0,.23,.264),(.18,.241,.053),BRASS,S.METAL)]
        flame=lathe([(0,.308),(.062,.370),(.043,.432),(0,.536)],6,'ffdc87',PAPER,
                    shade=[.84,1.88,1.39,.75])
    # 火舌稍朝屋内偏，灯芯下的硬铜托直抵墙体。
    v=flame.pos.copy()
    v[:,0]-=.096*np.maximum(v[:,1]-.402,0)
    v[:,2]-=.41*np.maximum(v[:,1]-.402,0)
    offset=3.24 if item['key'].startswith('well') else 2.54
    cup=S.place(S.join([*pieces,S.settle(flame,v)]),(offset,0,9.337))
    assert np.min(cup.pos[:,0])>1.5 and np.min(cup.pos[:,2])>9.12
    return S.join([S.place(cup,yaw=s*pi/2) for s in sorted(sides)])

def packwalk(out,item):
    label(out,item['key'])
    out.write(struct.pack('<BB4i',sum(1<<i for i in item['anchors']),len(item['solids']),*item['ports']))
    for shape in item['solids']:out.write(struct.pack('<B6f',*shape))
    out.write(struct.pack('<ii',len(item['points']),2*len(item['edges'])))
    for field,dtype in [('points','<f4'),('edges','<i4')]:
        out.write(np.array(item[field],dtype=dtype).tobytes())

class Library:
    def __init__(self):
        self.keys={};self.indices={};self.log={}
        self.raw=(DEST/'shapes.dat').open('wb')
    def emit(self,key,m):
        if m is None:return ''
        check({key:m})
        tri=S.outward(m.pos,m.tri,m.normal)
        data=np.c_[m.pos,m.normal,m.tint,m.cls].astype('<f4')
        assert np.min(m.tint)>=0 and np.max(m.tint)<4,(key,np.min(m.tint),np.max(m.tint))
        buf=data.tobytes()+tri.astype('<i4').tobytes()
        digest=hashlib.sha256(buf).digest()
        name=self.keys.get(digest)
        if name is None:
            name='K%04d'%len(self.keys)
            self.keys[digest]=name
            label(self.raw,name)
            self.raw.write(struct.pack('<ii',len(data),tri.size)+buf)
        self.indices[key]=name
        self.log[key]=dict(id=name,v=len(m.pos),tri=len(tri),sha256=digest.hex())
        return name
    def finish(self,out):
        self.raw.close()
        out.write(struct.pack('<i',len(self.indices)))
        for key,name in self.indices.items():
            label(out,key);label(out,name)
        (DEST/'shapes.json').write_text(json.dumps(self.log,indent=1),encoding='utf8')
        print('MESH_PASS unique',len(self.keys),'mapped',len(self.indices))

def package():
    from myriad_other_floors import guest_tools,well_gear,gear_latch
    from myriad_trim import lamp_cord
    from myriad_story_props import low_props
    guest=guest_tools()
    guest.update(low_props())
    from myriad_interiors import cell_wing
    guest['chai_wing_north']=cell_wing(1)
    guest['chai_wing_south']=cell_wing(-1)
    # 沿用望月川布包的折角和织物法线。药屑落在袋口旁，双条红棉束带便于在暗处辨认。
    from moonwatch_art4_kinds import sack,paint
    from moonwatch_art4_wares import plate
    parcel=S.place(paint(sack(5,7),'d4aa73'),(0,.144,0),(.795,.294,.466))
    parcel.pos[:,1]-=parcel.pos[:,1].min()
    ties=[]
    for center in (.238,.762):
        def band(t):
            v=parcel.pos[7:11]*(1-t)+parcel.pos[14:18]*t
            return v+np.array([[0,0,.004],[0,.005,.003],[0,.005,0],[0,.003,-.005]])
        a,b=band(center-.037),band(center+.037)
        for i in range(3):
            ties.append(plate([a[i],b[i],b[i+1],a[i+1]],'963b2a',S.FABRIC,up=(0,1,0)))
    guest['pharmacy_parcel']=S.join([parcel]+ties)
    guest['cord_grip']=lamp_cord()
    from myriad_machine import drum,drum_sling,guide,turn_axle
    guides=[guide(j) for j in range(3)]
    tracks=4*max(len(m.tri) for m in guides)
    axle=turn_axle()
    wheels=[well_gear(j) for j in range(2)]
    latch=gear_latch()
    from myriad_transit import transit
    transit_models=transit()
    allrooms=produce_paths()
    lib=Library()
    assert len(allrooms)==88 and len({r['key'].split('_')[0] for r in allrooms})==72
    record=[]
    gate=door()
    bridge=half_bridge()
    flyovers={key:bridge_surface(bridge,key) for key in WIDTH}
    gates={'roof':gate_frame(),'hall':S.place(gate,scale=(WIDTH['hall']/3,1,1))}
    gates['well']=gates['roof']
    notices={name:lantern(name,shared_rim=True) for name in COLOURS}
    max_lamp=max(len(m.tri) for m in notices.values())
    print('LAMP_FACES',{name:len(m.tri) for name,m in notices.items()})
    stamp=furnish('木箱',(1.1,.86,.85),1227,(0,0,0),(.79,.61,.54))
    with (DEST/'table.bytes').open('wb') as out:
        out.write(b'MYR3')
        out.write(struct.pack('<i',len(allrooms)))
        for item in allrooms:
            packwalk(out,item)
            code=item['key']
            d=OUT/code
            source=json.loads((d/'index.json').read_text(encoding='utf8'))
            stats=source['triangles']
            fixed_lights=stats['lights']
            cups=reflectors(item)
            if cups is not None:lib.emit(code+'_wicks',cups)
            if cups is not None:stats['lights']+=len(cups.tri)
            assert sum(stats.values())<=25000 and len(stats)<=6,code
            count=2 if code.startswith('roof10') else 4
            dock=code[:4]
            moving=max(len(flyovers.get(dock,bridge).tri),len(gates.get(dock,gate).tri))
            worst=sum(stats.values())-stats.get('containers',0)+len(stamp.tri)*len(item['anchors'])+count*(moving-len(bridge.tri))
            with_rig=worst+max(0,count*max_lamp-fixed_lights)
            if code=='hall37':with_rig+=len(transit_models['lifeline'].tri)
            # 中央升斗与鼓楼共用的绞盘挂鼓复用 MyriadModel.MakeDrumShell。
            if code=='well12':with_rig+=len(transit_models['hoist'].tri)+12*160+71*12
            if code.startswith('tower'):with_rig+=len(guest['gunport'].tri)
            if code=='hall06_b':with_rig+=len(guest['pharmacy_parcel'].tri)
            if code=='hall24':with_rig+=len(guest['low_chalk'].tri)
            if code=='hall39':with_rig+=sum(len(guest[k].tri) for k in ('low_screen','low_clothes','low_slips'))
            if code=='hall26':with_rig+=len(guest['drawer'].tri)
            if code=='hall27':with_rig+=2*len(guest['cord_grip'].tri)
            # 首访固定门楼与回访选中的门楼均为 roof08，挂 MyriadJoinery.EavesMarker。
            if code=='roof08':with_rig+=74*12
            if code=='roof12':with_rig+=len(guest['court_tea'].tri)
            if code.startswith(('hall','well')):with_rig+=tracks
            if code[:4]=='hall' and int(code[4:6]) in (24,25,26,27,28,29,33,34,35):with_rig+=len(axle.tri)
            if code=='well10':with_rig+=2*sum(len(m.tri) for m in wheels)
            if code=='well10_b':with_rig+=2*len(latch.tri)
            assert with_rig<=25000,(code,with_rig)
            assert worst<=25000,(code,worst)
            record.append({'model':code,'worstCase':worst,'withRig':with_rig,'maxLamps':count*max_lamp,'containers':len(item['anchors']),'sides':count})
            for kind in ('deck','structure','furniture','lights'):
                if kind not in stats:continue
                with np.load(d/(kind+'.npz')) as r:m=S.Shape(**r)
                if kind=='lights' and cups is not None:m=S.join([m,cups])
                assert len(m.tri)==stats[kind]
                if code=='well10_b':
                    if kind=='deck':drive_deck=m
                    if kind=='furniture':
                        # 齿轮初见时暂用原地板与剔出四轮后的同一副轴座，停稳再切回静态内饰。
                        v=m.pos[m.tri]
                        # 齿尖厚 .37，轮毂更厚，按两只成品轮的实际所有高度识别，避免把贴近的轴肩取走。
                        levels=np.unique(np.concatenate([w.pos[:,1]+.938 for w in wheels]).round(5))
                        teeth=((np.abs(v[:,:,0])>2.54)&np.isin(v[:,:,1].round(5),levels)).all(axis=1)
                        assert teeth.sum()==2*sum(len(w.tri) for w in wheels),teeth.sum()
                        lib.emit('gear_base',S.join([drive_deck,keep(m,~teeth)]))
                        lib.emit('gear_latch',latch)
                if kind=='structure':
                    # 把能从门槛收回的桥和左右分墙解出。使用三角形整体，不能把檐口误删。
                    pos=m.pos[m.tri]
                    radial=np.abs(pos[:,:,[0,2]])
                    bridgeFaces=(np.max(radial,axis=2).min(axis=1)>=9.944)&(np.min(radial,axis=2).max(axis=1)<=1.541)&(pos[:,:,1].max(axis=1)<.025)
                    assert int(np.sum(bridgeFaces))==(2 if code.startswith('roof10') else 4)*len(half_bridge().tri),(code,bridgeFaces.sum())
                    m=keep(m,~bridgeFaces)
                    if cups is not None:m=lower_sills(m)
                lib.emit(code+'_'+kind,m)
        great=drum()
        great['sling']=drum_sling()
        faces=sum(len(m.tri) for m in great.values())
        assert faces<=20000,faces
        for key,m in great.items():lib.emit('drum_'+key,m)
        print('GREAT_DRUM_PASS',faces,'sling',len(great['sling'].tri))
        for i,m in enumerate(guides):lib.emit('track'+str(i),m)
        for i,m in enumerate(wheels):lib.emit('wheel'+str(i),m)
        lib.emit('turn_axle',axle)
        print('DRIVE_PASS',tracks//4,len(axle.tri),[len(m.tri) for m in wheels])
        (DEST/'budget.json').write_text(json.dumps(record,indent=2),encoding='utf8')
        print('BUDGET_PASS',len(record),max(record,key=lambda r:r['worstCase']))
        for n in range(1,16):
            angles=[i*pi/2 for i in range(4) if n&(1<<i)]
            lib.emit('bridge'+str(n),S.join([S.place(bridge,yaw=d) for d in angles]))
            lib.emit('seal'+str(n),S.join([S.place(gate,yaw=d) for d in angles]))
            for layer in WIDTH:
                lib.emit(layer+'Bridge'+str(n),S.join([S.place(flyovers[layer],yaw=d) for d in angles]))
                lib.emit(layer+'Seal'+str(n),S.join([S.place(gates[layer],yaw=d) for d in angles]))
            lib.emit('chests'+str(n),S.join([S.place(stamp,(x,0,z)) for i,(x,z) in enumerate(PIVOTS) if n&(1<<i)]))
            lib.emit('eaveChests'+str(n),S.join([S.place(stamp,(x,0,z)) for i,(x,z) in enumerate(EAVE_PIVOTS) if n&(1<<i)]))
        for name in COLOURS:lib.emit('lamp_'+name,lantern(name,rolling=name=='chief'))
        for name,m in notices.items():lib.emit('notice_'+name,m)
        for key,m in transit_models.items():lib.emit(key,m)
        for key,m in guest.items():lib.emit(key,m)
        from myriad_depth import backdrop
        lib.emit('distant_eaves',backdrop())
        lib.finish(out)
    print('MYRIAD_KITS_SOURCE_PASS',len(allrooms))

if __name__=='__main__':package()
