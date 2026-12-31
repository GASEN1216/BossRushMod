"""逐个造 72 种格子 × 11 种门态，比对占地、门、桥、箱位与成品源网格。"""
import ast
from collections import Counter
from dataclasses import replace
from functools import lru_cache
import json
import os
import re
import types
import sys
import zipfile
import numpy as np
import shapely as sh
from cs_source_util import clean_source
from myriad_audit import ROOT,require,run

KIT='tools/myriad_blockout.py'
GEN='tools/myriad_samples.py'
WINDOW='Myriad/MyriadPaper.cs'
CITY='tools/myriad_city.py'
HOUSE='Myriad/MyriadHouse.cs'
LIBRARY='Myriad/MyriadKits.cs'
SURFACE='ArtSource/Myriad/Surface/MyriadSurface.shader'
LAMPS='Myriad/MyriadLanterns.cs'
ROOMS='tools/myriad_rooms.py'
FILES=[KIT,GEN,CITY,HOUSE,LIBRARY,SURFACE,LAMPS,ROOMS,WINDOW]
SOURCE_ONLY = os.environ.get('BOSSRUSH_GUARD_SOURCE_ONLY') == '1' and '--release' not in sys.argv


def lantern_contract(lanterns,rooms,surface):
    """源码守卫和离线成品核验读取同一套运行时参数。此处不读 Build 或作者工程。"""
    src=re.sub(r'\s+','',clean_source(lanterns))
    def vectors(body,count):
        values=[tuple(float(x.rstrip('fF')) for x in seq.split(','))
                for seq in re.findall(r'newVector3\(([^()]+)\)',body)]
        require(len(values)==count and all(len(v)==3 for v in values),LAMPS+' 坐标个数')
        return np.array(values)
    def positions(name):
        part=re.search(r'Vector3\[\]'+name+r'=\{([^{}]+)\};',src)
        require(part,LAMPS+' 缺少 '+name)
        return vectors(part[1],4)
    hanging,rail=positions('HangingLamps'),positions('RailLights')
    authored=[ast.literal_eval(n.value) for n in ast.parse(rooms,ROOMS).body if isinstance(n,ast.Assign)
              and any(getattr(t,'id',None)=='HANGING_LAMPS' for t in n.targets)]
    require(len(authored)==1 and np.array_equal(authored[0],hanging),ROOMS+' 和 '+LAMPS+' 四面挂点不一致')
    require(np.array_equal(hanging,[(2.54,2.22,7.45),(7.45,2.22,2.54),(-2.54,2.22,-7.05),(-7.45,2.22,2.54)]) and
            np.array_equal(rail,[(2.374,2,8.914),(8.914,2,-2.374),(-2.374,2,-8.914),(-8.914,2,2.374)]),
            LAMPS+' 东灯应挂北柱，南灯避深檐，栏灯保留原位')
    for mark in (
        'Vector3LanternPoint(boolrail,intside){return(rail?RailLights:HangingLamps)[side];}',
        'Matrix4x4LanternPlacement(boolrail,intside){returnMatrix4x4.Translate(LanternPoint(rail,side));}',
        'parts[n++]=newCombineInstance{mesh=signs[index],transform=LanternPlacement(rail,i)};',
        'result.CombineMeshes(parts,true,true);',
        'lights.sharedMesh=library.DoorSet(kit,RailLamps,next);'):
        require(src.count(mark)==1,LAMPS+' 剪纸随实灯平移、保留正反朝向 '+mark)
    boxes=[]
    for i,side in enumerate(('North','East','South','West')):
        part=re.search(side+r'Lantern=newBounds\(([^;]+)\);',src)
        require(part and src.count('GeometryUtility.TestPlanesAABB(lampLocal,'+side+'Lantern)')==1,
                LAMPS+' 缺少局部剔除盒或调用 '+side)
        c,size=vectors(part[1],2)
        # 三类实物全在本侧，东吊灯与东铜盏分在门的两边。逐面余量由 lamp_bounds.py 用网格核验。
        axis=[(0,1),(1,0),(0,-1),(-1,0)][i]
        for x in (2.54,3.24):
            dx,dz=axis
            low=(dx*9.337+dz*x,.38,dz*9.337-dx*x)
            delta=np.abs(np.array([hanging[i],rail[i],low])-c)
            require(np.all(np.isfinite(size)) and np.all(delta<size/2),LAMPS+' '+side+' 剔除盒漏灯或低火')
        boxes.append((c,size))
    if surface is None:
        return np.array(boxes), (hanging,rail)
    shader=re.sub(r'\s+','',re.sub(r'//[^\n]*|/\*.*?\*/','',surface,flags=re.S))
    # 这里只有横臂两端的顶点能送出 2。只认固定 X 会把南北斜杆漏掉，按长条取样会误切横梁。
    for mark in (
        'bool eastWest=abs(pos.x)>abs(pos.y);',
        'if(rail)return eastWest?float2(8.914,-2.374)*sign(pos.x):float2(2.374,8.914)*sign(pos.y);',
        'if(eastWest)return float2(7.45*sign(pos.x),2.54);',
        'return pos.y>0?float2(2.54,7.45):float2(-2.54,-7.05);',
        'float2 bulb=doorBulb(p.xz,rail);float3 center=float3(bulb.x,rail?2:2.22,bulb.y);',
        'float2 mount=ew?float2(9.6635*sign(p.x),2.54):float2(3.60,9.6635)*sign(p.z);',
        'float3 root=TransformObjectToWorld(float3(mount.x,3.173,mount.y))-OC_CharacterPos.xyz;',
        'shade=max(shade,smoothstep(-.54,-.1,edge));',
        'if(_MyriadCover>4.5&&_MyriadCover<5.5&&abs(p.y-3.173)<.067){bool ew=abs(p.x)>abs(p.z);'
        'float2 q=ew?float2(p.z,abs(p.x)):float2(p.x*sign(p.z),abs(p.z));'
        'float z=ew||p.z>0?7.45:7.05;'
        'float beamX=ew?2.54:2.54+1.06*(q.y-z)/(9.6635-z);'
        'if(abs(q.x-beamX)<.06&&min(abs(q.y-9.6635),abs(q.y-z+.1395))<.002)return 2;}',
        'if(_MyriadLamp.w<0)delta.xz=f.local.xz-doorBulb(f.local.xz,_MyriadLamp.z>8.5);',
        'toLight.xz=doorBulb(f.local.xz,_MyriadLamp.z>8.5)-f.local.xz;'):
        require(shader.count(mark.replace(' ',''))==1,SURFACE+' 灯心、挂点或挑杆端点 '+mark)
    return np.array(boxes), (hanging,rail)


def peel(source):
    # 按屋根认层。测试使用实测两面翻轴、井筒、瓦端、升闸和相邻层位置，留出挪排蹲落量。
    shader=re.sub(r'\s+','',re.sub(r'//[^\n]*','',source))
    function=re.search(r'boolcrossing\(\)\{([^{}]+)\}',shader)
    require(function,SURFACE+' 越层判定不应依赖像素高度')
    body=function[1]
    require('_MyriadPeel.w<.5||_MyriadSight<=0||_MyriadHaze!=0' in body and
            'floatanchorY=TransformObjectToWorld(float3(0,0,0)).y;' in body,SURFACE+' 淡出层与独立道具归属')
    band=re.search(r'returnanchorY>_MyriadPeel.x-([\d.]+)&&anchorY<_MyriadPeel.x\+([\d.]+);',body)
    require(band,SURFACE+' 越层范围')
    low,high=-float(band[1]),float(band[2])
    for origin,include in [(-12+4.53,False),(-.54-.095,True),(0,True),(3.28,True),(12-.54,False)]:
        require((low<origin<high)==include,SURFACE+' 越层原点 '+str(origin))
    require('boolupper=crossing();' in shader and 'if(upper)cut=max(cut,peel(world));' in shader and
            'clip(noise*.98+.01-cut);' in shader and 'depthHaze=occlude(f.world,f.pos,f.local.xyz,f.tint.a);' in shader and
            'occlude(f.world,f.pos,f.local.xyz,f.local.w);return0;' in shader, SURFACE+' 可见与深度通道未同步')
    require('floatpiece=assemblyFade(local,v,part);' in shader and
            'elseif(part<1.5)return-1;' in shader and
            'floatradius=length(d-along*v);' in shader and
            'floatradial=lever.x;' in shader and 'if(!normal)lever.x-=_MyriadLatch.z;' in shader and
            'v.xz+=axis*(swung.x-radial);' in shader and
            'keep=max(abs(p.x),abs(p.z))-_MyriadLatch.z-slot;' in shader,
            SURFACE+' 灯和门楼按整件退让，半桥的槽内收纳不能在坐标复原时被抵消')
    # 投影和颜色都要用同一越层范围与过渡噪声，且静止换位遮蔽必须保留。
    require('floatfade=max(farRoom(ws,unused),_MyriadMoving*_MyriadStill);' in shader and
            'if(crossing())fade=max(fade,peel(ws));' in shader and
            'if(fade>0)clip(LOAD_TEXTURE2D(FadeNoiseTexture,uint2(screen.xy)&63u).r*.98+.01-fade);' in shader,
            SURFACE+' 投影未同步越层或整排淡出')
    require('keep=_MyriadLatch.w-(_MyriadLatch.z+p.y)-lip;' in shader and
            'floatlip=_MyriadLatch.y*across;' in shader and
            'floatacross=saturate((max(abs(p.x),abs(p.z))-9.603)/.394);' in shader and
            'half4(v.c.rgb,wickVisibility(v))' in shader and shader.count('float4(v.p.xyz,wickVisibility(v))')==2 and
            all('clip('+varying+');' in shader for varying in ('f.tint.a','f.local.w','local.w')),
            SURFACE+' 门闸越过门楣时颜色、深度、阴影必须同时裁掉')


def live_contract(files):
    house,library=(re.sub(r'\s+','',clean_source(files[k])) for k in (HOUSE,LIBRARY))
    for mark,why in (
        ('property.SetFloat(cover,RailLamps?1f:2f);Lamps.SetPropertyBlock(property);','吊灯退让分组'),
        ('property.SetFloat(cover,RailLamps?4f:5f);Windows.SetPropertyBlock(property);','挑杆退让分组'),
        ('floatLaneHalf{get{returnDeck==MyriadDeck.Tower?1.5f:Deck==MyriadDeck.Gallery?2.2f:2.8f;}}','半宽'),
        ('floatGateHeight{get{returnDeck==MyriadDeck.Eaves||Deck==MyriadDeck.Well?1.22f:3f;}}','闸高'),
        ('floatwidth=LaneHalf*2,height=GateHeight;','门桥胶囊宽度'),
        ('half[i]=Shape(ground,axis*newVector3(0,-.125f,11),i%2==0?newVector3(width,.25f,2):newVector3(2,.25f,width));','半桥落脚面'),
        ('seal[i]=Shape(hard,axis*newVector3(0,height*.5f,9.8f),i%2==0?newVector3(width,height,.4f):newVector3(.4f,height,width));','落闸面'),
        ('property.SetVector(JoinId,newVector4(u.x,u.y,amount>0?WidthAt(side)/LaneHalf:0,1));','合屋张幅'),
        ('bridges.sharedMesh=library.Bridge(Deck,open);','开桥'),
        ('shutter.sharedMesh=ShutterFor(closed);','封门'),
        ('half[i].enabled=(open&(1<<i))!=0;','脚板掩码'),
        ('seal[i].enabled=(closed&(1<<i))!=0;','闭门掩码')):
        require(house.count(mark)==1,HOUSE+' '+why)
    for mark in (
        'stringprefix=layer==MyriadDeck.Eaves?"roof":layer==MyriadDeck.Gallery?"hall":layer==MyriadDeck.Well?"well":"";',
        'stringspan=prefix==""?"bridge":prefix+"Bridge";',
        'stringgate=prefix==""?"seal":prefix+"Seal";',
        'for(intmask=1;mask<16;++mask){spans[(int)layer,mask]=MeshFor(span+mask);gates[(int)layer,mask]=MeshFor(gate+mask);}',
        'for(intmask=1;mask<16;++mask)if(meshes.ContainsKey("eaveChests"+mask))++inset;',
        'if(inset!=0&&inset!=15)thrownewInvalidDataException(','EaveChestSet=inset==15;'):
        require(library.count(mark)==1,LIBRARY+' 门桥预载 '+mark)


def city(files,m,rooms):
    # 独立重放生产侧尺寸和分板函数。只装入这五个函数，源码守卫无需美术工作站的渲染器。
    tree=ast.parse(files[CITY],CITY)
    tree.body=[n for n in tree.body if
               isinstance(n,ast.Assign) and any(getattr(s,'id','') in ('WIDTH','COURTS') for s in n.targets)
               or isinstance(n,ast.FunctionDef) and n.name in ('layout','slabs','handrails','intervals','cutouts')]
    env=dict(build=m.build,Block=m.Block,np=np,replace=replace)
    exec(compile(tree,CITY,'exec'),env)
    widths=env['WIDTH']
    require(widths==dict(roof=5.6,well=5.6,hall=4.4),CITY+' 三层门桥宽度')
    courts=env['COURTS']
    require(set(courts).issubset({r[0] for r in rooms}) and 'roof08' in courts and
            sum(k.startswith('roof') for k in courts)>=11 and sum(k.startswith('hall') for k in courts)>=15,
            CITY+' 采光井分布')
    for room in rooms:
        name=room[0]
        blocks=env['layout'](room)
        width=widths.get(name[:4],3.)
        for i,(dx,dz) in enumerate(m.SIDES):
            edge=[b for b in blocks if b.edge==1<<i]
            span=[b for b in edge if b.kind=='bridge']
            require(len(span)==1 and (span[0].w if dz else span[0].d)==width and
                    (span[0].x,span[0].z)==(11*dx,11*dz),name+' 宽桥对接')
            walls=[(b.x*dz-b.z*dx,(b.w if dz else b.d)/2) for b in edge if b.kind=='wall']
            for s in (-1,1):
                near=min((s*c-h for c,h in walls if c*s>0),default=-1)
                require(abs(near-width/2)<1.e-5,name+' 门框未与桥齐平')
        if name not in courts:continue
        for b in blocks:
            require(min(b.d,b.w,b.h)>0,name+' 新布景存在倒置尺寸')
        slots={(b.x,b.z) for b in blocks if b.kind=='chest'}
        if name.startswith('roof'):
            required={(3.91,7.95),(-3.91,7.95) if name=='roof08' else (-3.91,-7.95)}
            require(slots==required,name+' 檐廊投箱落点')
        else:
            minimum=3 if int(name[-2:])<=16 or name=='hall34' else 4 if name=='hall28' else 2
            require(set([(-8.15,-7.95),(8.15,7.95),(-8.15,7.95),(8.15,-7.95)][:minimum])<=slots,name+' 廊间投箱落点')
        holes=sh.union_all([sh.box(*c) for c in courts[name]])
        slab=[sh.box(*b.bounds()) for b in blocks if b.kind=='floor']
        deck=sh.union_all(slab,grid_size=.0001)
        rims=[sh.box(*b.bounds()) for b in blocks if b.kind=='apron' and b.h>=1 and b.y==0]
        lip=holes.boundary.intersection(sh.box(-9.98,-9.98,9.98,9.98))
        require(holes.area>6 and deck.intersection(holes).area<.0001 and
                abs(holes.area+sum(r.area for r in slab)-400)<1.e-5,name+' 采光井封死或楼板缺口')
        require(rims and sh.union_all(rims).buffer(.001).covers(lip),name+' 孔边无栏杆')
        hard=sh.union_all([sh.box(*b.bounds()) for b in blocks if b.kind not in ('floor','bridge') and b.y<1.7])
        require(holes.intersection(hard).area<1.e-5,name+' 开口内悬空实物')
        for b in blocks:
            if b.kind in ('apron','wall','chest'):require(deck.buffer(.0001).covers(sh.box(*b.bounds())),name+' 悬空围栏或箱位')
        if name.startswith('roof'):
            require(holes.area>=55 and all(max(abs(x0),abs(x1))==10 and max(abs(z0),abs(z1))==10
                                          for x0,z0,x1,z1 in courts[name]),name+' 大开口没有贯通两侧檐口')
            lanes=sh.union_all([sh.box(-2.8,6.5,2.8,10),sh.box(-2.8,-10,2.8,-6.5),
                                sh.box(6.5,-2.8,10,2.8),sh.box(-10,-2.8,-6.5,2.8)])
            require(deck.buffer(.00001).covers(lanes) and hard.intersection(lanes).area<1.e-5,name+' 檐口内侧净空')
    return len(courts)


@lru_cache(maxsize=1)
def baked():
    # 本地发布核验只读一次，负例走上面的隔离源码。CI 不导入 UnityPy 也不依赖作者目录。
    import myriad_city_review as review
    review.read()
    review.audit()
    review.bundle(ROOT/'Assets/Myriad/myriad_rooms')


def inspect(files):
    live_contract(files)
    pending=[]
    if SOURCE_ONLY and SURFACE not in files:
        pending.append(SURFACE)
    else:
        peel(files[SURFACE])
    lantern_contract(files[LAMPS],files[ROOMS],files.get(SURFACE))
    # 仅在内存重放本仓库无写入的建块函数，反例也从同一个入口验证。
    name='_myriad_kit'
    m=types.ModuleType(name)
    m.__file__=str(ROOT/KIT)
    sys.modules[name]=m
    try: exec(compile(files[KIT],m.__file__,'exec'),m.__dict__)
    finally: del sys.modules[name]
    rooms=list(m.rooms())
    require(Counter(key[:-2] for key,_,_ in rooms)==dict(hall=41,well=14,roof=13,tower=4),'72 格分类')
    require(m.PITCH==24 and len(m.FRONT)==48 and set(m.BACK)==set(range(24,30)),'格距或翻面')
    require('assert 1<=len(model)<=6' in files[GEN],'网格数上限')
    for room in rooms:
        key=room[0]
        for mask in range(16):
            if bin(mask).count('1')<2: continue
            blocks=m.build(room,mask)
            floor=0
            for b in blocks:
                require(min(b.w,b.d,b.h)>0 and max(map(abs,b.bounds())) <= (12 if b.kind=='bridge' else 10)+1e-6,key+' 越界')
                if b.kind=='floor':
                    require(abs(b.y+b.h)<1e-6,key+' 地面')
                    floor+=b.w*b.d
                if b.kind=='chest': require((b.w,b.d,b.h)==(1.1,.85,.86), key+' 箱占地')
            require(379<=floor<=400.00001,key+' 走格地板不足或重叠')
            for i,(x,z) in enumerate([(0,1),(1,0),(0,-1),(-1,0)]):
                edge=[b for b in blocks if b.edge==1<<i]
                bridges=[b for b in edge if b.kind=='bridge']
                seals=[b for b in edge if b.kind=='seal']
                walls=[b for b in edge if b.kind=='wall']
                require(len(walls)==2 and all(abs(abs(b.x*z-b.z*x)-(b.w if z else b.d)/2-1.5)<1e-6 for b in walls),key+' 门不居中或窄于 3 米')
                if mask & (1<<i):
                    require(len(bridges)==1 and not seals,key+' 桥缺失')
                    b=bridges[0]
                    require((b.x,b.z)==(11*x,11*z) and (b.w,b.d)==((3,2) if z else (2,3)) and abs(b.y+b.h)<1e-6,key+' 半桥高度或宽度')
                    require(all(b.y>=3 for b in edge if b.kind=='lintel'),key+' 门楣过低')
                else:
                    require(not bridges and len(seals)==1 and seals[0].h>=3 and (seals[0].w if z else seals[0].d)==3,key+' 封门')
    openings=city(files,m,rooms)
    found=set()
    for key,name,_ in rooms:
        path=ROOT/'Build/MyriadRooms'/key/'index.json'
        if not path.is_file(): continue
        info=json.loads(path.read_text(encoding='utf-8-sig'))
        require(info['id']==key and info['name']==name and 1<=len(info['triangles'])<=6,key+' 源网格数或身份')
        require(sum(info['triangles'].values())<=25000,key+' 单间三角面超 25000')
        for part,n in info['triangles'].items():
            require(n>0 and (path.parent/(part+'.npz')).is_file(),key+' 空网格')
            with zipfile.ZipFile(path.parent/(part+'.npz')) as z:
                require({'pos.npy','normal.npy','tri.npy'}<=set(z.namelist()),key+' 网格无法读取')
        found.add(key)
    if len(found)!=72: pending.append('M03–05 缺少的成品网格 '+str(72-len(found)))
    source=files[WINDOW]
    require('fowBlockLayers' in source and 'blockBulletLayers' in source,'纸窗层检查')
    if '--release' in sys.argv and not pending:baked()
    return f'72 种屋 × 11 个旧门态，{openings} 套新开口，{len(found)} 种成品源网格',pending


if __name__=='__main__':
    bridge_loop='mask=1;mask<16;++mask)'+('\r\n' if b'\r\n' in (ROOT/LIBRARY).read_bytes() else '\n')
    probes = [(KIT,'PITCH = 24','PITCH = 23'),(KIT,"'bridge',0,11,3","'bridge',0,11,2"),
        (KIT,"'lintel',0,9.8,3,.4,.5,3","'lintel',0,9.8,3,.4,.5,2.5"),(GEN,'len(model)<=6','len(model)<=7'),
        (CITY,'roof=5.6','roof=3.0'),(CITY,'hall=4.4','hall=5.6'),
        (CITY,'out.extend(handrails(courts))','pass'),(CITY,'out.extend(slabs(courts))','out.append(b)'),
        (CITY,'-10,3.09,-4.96','-10,3.09,-4.32'),(CITY,'3.91*np.sign(b.x)','8.15*np.sign(b.x)'),
        (CITY,'if abs(z)<10:yield','if abs(z)<11:yield'),
        (HOUSE,'2.2f : 2.8f','2.2f : 1.5f'),(HOUSE,'WidthAt(side)/LaneHalf','WidthAt(side)/1.5f'),
        (HOUSE,'height=GateHeight','height=3f'),(LIBRARY,'prefix+"Seal"','prefix+"Bridge"'),
        (LIBRARY,bridge_loop,bridge_loop.replace('<16','<15')),
        (LIBRARY,'EaveChestSet=inset==15','EaveChestSet=inset==14'),
        (SURFACE,'TransformObjectToWorld(float3(0,0,0)).y','world.y'),
        (SURFACE,'anchorY>_MyriadPeel.x-3.6','anchorY>_MyriadPeel.x-8.1'),
        (SURFACE,'_MyriadSight<=0','_MyriadSight<0'),(SURFACE,'if(crossing())','if(false)'),
        (LAMPS,'7.45f, 2.22f, 2.54f','7.45f, 2.22f, -2.54f'),
        (LAMPS,'3.26f, 3.80f, 7.50f','3.26f, 3.80f, 2.10f'),
        (LAMPS,'Matrix4x4.Translate(LanternPoint(rail, side))','Matrix4x4.Rotate(Quaternion.Euler(0,side*90,0))'),
        (LAMPS,'transform = LanternPlacement(rail, i)','transform = Matrix4x4.identity'),
        (ROOMS,'(-2.54,2.22,-7.05)','(-2.54,2.22,-7.45)'),
        (HOUSE,'RailLamps?4f:5f','RailLamps?4f:4f'),
        (SURFACE,'float2(7.45*sign(pos.x),2.54)','float2(7.45,-2.54)*sign(pos.x)'),
        (SURFACE,'float2(3.60,9.6635)','float2(2.54,9.6635)'),
        (SURFACE,'1.06*(q.y-z)','0*(q.y-z)'),
        (SURFACE,'abs(q.y-z+.1395)','abs(q.y-z-.1395)'),
        (SURFACE,'abs(q.x-beamX)<.06','abs(q.x-beamX)<.60'),
        (SURFACE,'assemblyFade(local,v,part)','-1'),
        (SURFACE,'else if(part<1.5)return -1;',''),
        (SURFACE,'occlude(f.world,f.pos,f.local.xyz,f.local.w)','occlude(f.world,f.pos,f.local.xyz,1)'),
        (SURFACE,'swung.x-radial','swung.x-lever.x'),
        (SURFACE,'lever.x-=_MyriadLatch.z','lever.x+=_MyriadLatch.z'),
        (SURFACE,'_MyriadLatch.z-slot','_MyriadLatch.z+slot'),
        (SURFACE,'peel(ws)','0'),(SURFACE,'*.98+.01-fade','*.98+.01'),
        (SURFACE,'_MyriadLatch.y*across','0'),(SURFACE,'9.603)/.394','9.603)/.0394'),
        (SURFACE,'_MyriadLatch.z+p.y','p.y'),(SURFACE,'clip(f.tint.a);',''),
        (SURFACE,'clip(local.w);',''),(SURFACE,'clip(f.local.w);','')]
    if SOURCE_ONLY and not (ROOT/SURFACE).exists():
        FILES.remove(SURFACE)
        probes = [p for p in probes if p[0] != SURFACE]
    missing = []
    def check(files):
        report, pending = inspect(files)
        if not missing:
            missing.extend(pending)
        return report, pending
    run('MyriadRoomKitGuard',FILES,check,probes)
    if SOURCE_ONLY and missing:
        print('MyriadRoomKitGuard: PARTIAL', ', '.join(missing))
        sys.exit(2)
