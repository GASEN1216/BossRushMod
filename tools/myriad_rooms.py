"""万间。M02 的铁匠铺与方栏天井，几何和导出用与白模一致的局部米制。"""
from math import pi,tau,sin,cos
from functools import lru_cache
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_kinds as K
import moonwatch_art4_wares as W
from moonwatch_art4_nature import linear
from moonwatch_art4_farm import tab, board
from myriad_machine import (lathe,box,torus,ring,LACQUER,PAPER,INK,BLACK,RED,RUB,IRON,COPPER)
from myriad_blockout import rooms,build

TILE='34333b'
TEA='6d3827'
BLOOD='852f22'
RUSSET='a24b2e'
SLATE='615451'
BONE='debc91'
BARK='45262a'
DIRECTIONS=(0,pi/2,pi,-pi/2)

def furnish(name,size,seed,at,tint=None):
    fn=K.BUILD[name]
    if name in ('煤球垛','麻袋垛'):
        fn=W.lean(fn,.67)
    m=fn(np.array(size,dtype=float),seed)
    # 旧托盘的碎煤贴地裁切后可能留下零面积面。只在本屋引用的几何上清掉。
    a,b,c=m.pos[m.tri].transpose(1,0,2)
    area=np.linalg.norm(np.cross(b-a,c-a),axis=1)
    m=m._replace(tri=m.tri[area>1.e-9])
    lo,hi=m.pos.min(0),m.pos.max(0)
    scale=np.array(size)/(hi-lo)
    return S.place(m,np.array(at)-np.array([(lo[0]+hi[0])*.5,lo[1],(lo[2]+hi[2])*.5])*scale,
                   scale,tint=tint)

def tile_rect(x,y,z,w,d,c,kind=S.PLANKS):
    return W.plate([(x-w*.5,y,z-d*.5),(x-w*.5,y,z+d*.5),(x+w*.5,y,z+d*.5),(x+w*.5,y,z-d*.5)],c,kind)

def footing(blocks,axis,fixed,width):
    # 固定坐标处，完整肩宽都落在有效屋面的区间，按连接处合并。
    segments=[]
    for b in blocks:
        if b.kind!='floor':continue
        a,c,d,e=b.bounds()
        if axis:a,c,d,e=c,a,e,d
        if c+width/2<=fixed<=e-width/2:segments.append((a,d))
    merged=[]
    for a,d in sorted(segments):
        if merged and a<=merged[-1][1]+.0001:merged[-1]=(merged[-1][0],max(d,merged[-1][1]))
        else:merged.append((a,d))
    return merged

def floor(blocks,rng):
    p=[]
    for b in blocks:
        if b.kind!='floor':continue
        p.append(box((b.x,-.23,b.z),(b.w,.44,b.d),INK,S.WOOD))
        x0,z0,x1,z1=b.bounds()
        n=max(1,round(b.d/.415))
        d=b.d/n
        for j in range(n):
            z=z0+d*(j+.5)
            x=x0
            while x<x1-.001:
                dx=rng.uniform(3.5,5.7) if x>x0 else rng.uniform(1.4,5.7)
                dx=x1-x if x1-x<dx+.95 else dx
                c=W.tone(rng.choice(['805039','82523c','8b5940','794833','87573e']),rng,.064)
                p.append(tile_rect(x+.5*dx,0,z,dx-.017,d-.012,c))
                if rng.random()<.74:
                    p.append(tile_rect(x+dx*.48,.001,z+rng.uniform(-.12,.12)*min(1,d/.26),dx*rng.uniform(.32,.79),.013,c*.75))
                x+=dx
    for i,d in enumerate(DIRECTIONS):
        s=1 if i<2 else -1
        for edge in [6.72,6.88]:
            thick=.067 if edge<6.8 else .021
            for a,b in footing(blocks,i%2,s*edge,thick):
                a,b=max(-edge,a),min(edge,b)
                if a>=b:continue
                args=((a+b)/2,s*edge,b-a,thick) if not i%2 else (s*edge,(a+b)/2,thick,b-a)
                p.append(tile_rect(args[0],.004,args[1],args[2],args[3],'40262a'))
    return S.join(p)

@lru_cache(None)
def ridge_tile():
    # 瓦垄下缘埋入瓦板，两坡和滴水端头连续，不另封不可见的底。
    v=np.array([(-.053,-.049,-.938),(.053,-.049,-.938),(0,.056,-.938),
                (-.053,-.049,.938),(.053,-.049,.938),(0,.056,.938)])
    faces=np.array([(0,2,3),(3,2,5),(2,1,4),(4,5,2),(0,1,2),(4,3,5)])
    n=np.tile([0.,1.,0.],(6,1))
    n[:,0]=v[:,0]*15
    n[:,2]=v[:,2]*.066
    faces=S.outward(v,faces,S.unit(n))
    faces[-2:]=[(2,1,0),(3,4,5)]
    return W.crease(v,faces,W.tone('535059'),S.ROOFTILE,light=False)

@lru_cache(None)
def port_wall(key='diamond',paper='f4ad55',exposure=1.):
    from myriad_trim import lattice
    glow=W.tone(paper)*exposure
    p=[]
    for sign in (-1,1):
        x=5.65*sign
        p += [box((x,.53,9.8),(8.30,1.06,.4),BLACK),
              box((x,.18,9.78),(8.28,.27,.56),SLATE,S.ROCK),
              box((x,1,9.79),(8.30,.16,.51),RUSSET),
              box((x,1.97,9.80),(8.27,1.82,.107),glow,PAPER),
              box((x,2.99,9.80),(8.25,.35,.4),BLOOD)]
        for index in [-5,-2]:
            # 下裙墙顶封在窗台内。纸的上下端、左右端完全藏进框中。
            a=p[index]
            n=a.normal[a.tri].mean(axis=1)
            mask=n[:,1]>.99 if index==-5 else abs(n[:,2])<.99
            p[index]=a._replace(tri=a.tri[~mask])
        for k in range(4):
            cx=sign*(2.77+k*1.90)
            for side in (-1,1):
                p += [box((cx+side*.67,1.96,9.80),(.062,1.79,.236),TEA),
                      box((cx,1.96+side*.53,9.80),(1.78,.068,.23),TEA)]
            p.extend(lattice(cx,key,glow))
            p.extend((tab(1.64,.44,'523334',LACQUER,(cx,.621,9.594)),
                      tab(1.64,.44,'523334',LACQUER,(cx,.621,10.006),pi)))
        for x0 in (1.7,3.72,5.62,7.52):
            cx=sign*x0
            p.append(box((cx,1.7,9.76),(.40 if x0==1.7 else .24,3.4,.52),BARK,b=.033 if x0==1.7 else 0))
            p.append(box((cx,.22,9.73),(.4,.44,.59),SLATE,S.ROCK))
            p.append(box((cx,2.98,9.65),(.40,.23,.85),BLOOD))
            p.append(box((cx,3.19,9.66),(1.02,.19,1.14),RUSSET))
            p.append(box((cx,3.33,9.69),(1.28,.13,.96),INK))
        p += [box((sign*9.72,1.74,9.72),(.49,3.48,.48),BLACK,b=.048)]
    p += [box((0,3.34,9.73),(19.8,.32,.65),BLACK),box((0,3.11,9.78),(3.04,.22,.44),BLOOD)]
    # 檐外探出 1.04 米，开口朝里，四角收翘。
    eave=[]
    for j in range(10):
        x=(j-4.5)*2.
        rise=0
        roll=0
        eave.append(box((x,3.53+rise,10.02),(2.03,.184,1.94),TILE,S.ROOFTILE,pitch=.195,roll=roll))
        for a in range(5):
            dx=(a-2)*.4
            eave.append(S.place(ridge_tile(),(x+dx,3.64+rise+roll*dx,10.041),pitch=.195,roll=roll))
        eave.append(box((x,3.775+rise,9.13),(2.03,.174,.204),INK,S.ROOFTILE,roll=roll))
    cap=S.join(eave)
    v=cap.pos.copy()
    v[:,1]+=.041*np.maximum(abs(v[:,0])-6,0)**2
    p.append(S.settle(cap,v))
    return S.join(p)

@lru_cache(None)
def half_bridge():
    p=[]
    for i in range(6):
        z=10+(i+.5)/3
        plank=box((0,-.12,z),(2.98,.24,.32),'73523c' if i%2 else '896046',S.WOOD)
        # 上口留缝，板底合榫，斜看板缝有深度又不透天光。
        pos=plank.pos.copy()
        under=pos[:,1]<-.12
        pos[under,2]=z+(pos[under,2]-z)/.96
        p.append(S.settle(plank,pos))
    for s in [-1,1]:
        # 踩面为零，铰链中心保持在 -.156。铜护条高出板面 24 mm，避免整段与木板共面。
        p += [box((s*1.29,-.026,11),(.14,.1,2),'c98a42',S.METAL),
              W.rod((s*1.06,-.156,10.12),(s*1.48,-.156,10.12),.156,'daa449',sides=8)]
    return S.join(p)

@lru_cache(None)
def lamp(pair):
    c='79c8e9' if pair else 'ffdeb0'
    p=[W.rod((0,.388,0),(0,.98,0),.031,INK,sides=5),
       lathe([(.21,-.44),(.346,-.26),(.346,.26),(.21,.44)],8,c,PAPER,phase=pi/8)]
    for s in (-1,1):
        p.append(lathe([(.22,s*.36-.054),(.28,s*.36),(.244,s*.36+.065)],8,RED,LACQUER,phase=pi/8))
    for j in range(8):
        a=pi/8+j*pi/4
        x,z=.347*cos(a),.347*sin(a)
        p.append(W.rod((x,-.266,z),(x,.266,z),.014,TEA,S.WOOD,4,False))
    p.append(W.rod((0,-.39,0),(0,-.704,0),.027,RED,S.FABRIC,5,taper=2.64))
    if pair:
        for s in (-1,1):
            for k in range(8):
                a,b=k*pi/4,(k+1)*pi/4
                p.append(W.plate([(s*.067+r*cos(t),s*.06+r*sin(t),-.326) for t,r in [(a,.135),(b,.135),(b,.091),(a,.091)]],INK,S.PAINT,up=(0,0,-1)))
    else:
        for a in [-.81,0,.81]:
            p.append(box((sin(a)*.1,cos(a)*.09-.01,-.324),(.117,.27,.013),BARK,S.PAINT,roll=-a))
        p.append(box((0,-.105,-.324),(.033,.22,.014),BARK))
    return S.join(p)

# 门灯面朝玩家。东灯换到北门柱，南北挑杆斜向落梁，避开贴门时退让的檐角。
# 铜盏仍钉在门框下，其位置单独用于低光投影。与 MyriadKits.LanternPoint 配套。
HANGING_LAMPS=((2.54,2.22,7.45),(7.45,2.22,2.54),(-2.54,2.22,-7.05),(-7.45,2.22,2.54))

def lantern_beam(side):
    sign=-1 if side==1 else 1
    x=sign*2.54
    z=7.05 if side==2 else 7.45
    mount=x if side%2 else 3.60
    end,tip=9.6635,z-.1395
    arm=box((x,3.173,(tip+end)*.5),(.116,.13,end-tip),BARK)
    if x!=mount:
        v=arm.pos.copy()
        v[:,0]+=(v[:,2]-z)*(mount-x)/(end-z)
        arm=S.settle(arm,v)
    return S.place(arm,yaw=DIRECTIONS[side])

def architecture(name,blocks,rng):
    from myriad_papercuts import lantern
    trim=[];lamps=[]
    for i,d in enumerate(DIRECTIONS):
        trim.extend([S.place(port_wall(),yaw=d),S.place(half_bridge(),yaw=d),lantern_beam(i)])
        lamps.append(S.place(lantern('pair' if name=='铁匠铺' else 'common'),HANGING_LAMPS[i]))
    return dict(deck=floor(blocks,rng),structure=S.join(trim),lights=S.join(lamps))

def boxes(blocks,seed):
    parts=[]
    for i,b in enumerate(blocks):
        if b.kind=='chest':
            parts.append(furnish('木箱',(b.w,b.h,b.d),seed+i,(b.x,0,b.z),(.79,.61,.54)))
    return S.join(parts)

def forge(seed):
    # 炉门向南。冷炉仍看得见焦炭和冷灰，配对后单独点亮炉心。
    p=[box((0,.29,0),(4.35,.58,3.68),'53413c',S.BRICK,.09),
       box((0,.63,.02),(4.13,.17,3.68),'99816a',S.ROCK,.034),
       box((0,1.31,.58),(3.89,1.2,2.34),'653c30',S.BRICK,.045),
       box((0,1.4,-.59),(2.12,1.25,.13),'251a1b',S.RUST)]
    for s in [-1,1]:
        p.append(box((s*1.55,1.32,-.97),(.91,1.20,1.53),'674136',S.BRICK,.045))
        for i in range(4):
            for j in range(2):
                p.append(box((s*(1.306+.473*j),.878+i*.285,-1.765),(.455,.265,.15),
                             ['704635','85503a','8f5640'][(i+j)%3],S.BRICK,.014))
    p.extend([box((0,2.11,0),(3.97,.59,3.46),'874a36',S.BRICK,.066),
              box((0,2.4,0),(4.14,.185,3.57),'6b574e',S.ROCK,.042),
              box((0,2.635,.31),(2.61,.36,2.11),'794334',S.BRICK,.045)])
    for i in range(9):
        # 拱券内窄外宽，沿椭圆等角度砌，留灰缝。
        a=(i-4)*pi/9
        brick=box((0,0,0),(1,1,.17),'af8662' if i==4 else '9e7252',S.ROCK,.041)
        v=brick.pos.copy()
        t=a+v[:,0]*.333
        v[:,0]=(1.274+.313*v[:,1])*np.sin(t)
        v[:,1]=1.35+(.637+.321*v[:,1])*np.cos(t)
        v[:,2]-=1.833
        p.append(S.settle(brick,v))
    for x in [-1.31,1.31]:
        p.append(box((x,1.041,-1.816),(.121,.708,.16),IRON,S.METAL,.014))
    p.append(box((0,2.90,.31),(2.05,.44,1.85),TEA,S.BRICK,.02))
    p.append(box((0,3.148,.31),(2.29,.12,2.03),SLATE,S.ROCK,.044))
    p.append(box((0,3.214,.31),(1.88,.024,1.61),INK,S.ROCK))
    for i in range(-3,4):
        p.append(box((i*.277,3.25,.31),(.09,.084,1.85),IRON,S.METAL))
    # 进气格栅和灰槽。
    p.append(box((0,.28,-1.839),(1.62,.35,.025),INK,S.METAL))
    for i in range(-5,6):p.append(box((i*.127,.28,-1.863),(.064,.38,.055),IRON,S.METAL))
    coal=furnish('煤堆',(2,.51,1.13),seed,(0,.721,-1.18),(.6,.52,.43))
    coal=coal._replace(tri=coal.tri[coal.pos[coal.tri,2].min(axis=1)<-.706])
    p.append(coal)
    for i in range(-4,5):
        p.append(box((.22*i,.756,-1.28),(.069,.095,1.032),IRON,S.METAL))
    return S.join(p)

def anvil():
    # 铁砧的收腰，向左的砧角和方锤。
    p=[lathe([(0,0),(.641,0),(.599,.45),(.54,.51),(0,.51)],14,'61412c',S.BARK),
       box((.07,.554,0),(1.34,.12,.776),'514d4c',S.METAL,.047),
       box((.07,.758,0),(.706,.33,.55),'514b4a',S.METAL,.06),
       box((.20,.93,0),(1.47,.215,.73),'6b6663',S.METAL,.047),
       box((.20,1.041,0),(1.54,.096,.75),'9c9590',S.METAL,.032),
       S.place(lathe([(0,-1.17),(.078,-1.121),(.199,-.644),(.184,-.44)],10,'777072',S.METAL,axis='x'),(0,.937,0)),
       box((.63,1.09,0),(.142,.011,.135),INK,S.METAL)]
    for y in [.10,.39]:
        p.append(S.place(ring(.647-y*.07,.049,.906,IRON,S.METAL,14,'y'),(0,y,0)))
    p.append(W.rod((.28,1.226,-.05),(-.681,1.132,-.612),.057,'aa7041',S.WOOD,8,taper=1.28))
    p.append(box((.201,1.23,-.062),(.275,.281,.61),IRON,S.METAL,.033,yaw=-.52))
    return S.join(p)

def rack(seed):
    p=[]
    for x in (-2.08,2.08):
        p.append(box((x,1.13,.498),(.26,2.26,.267),BARK,b=.018))
        p.append(box((x,.58,-.458),(.22,1.16,.24),TEA,b=.016))
    for y in [.251,1.14]:
        p.append(box((0,y,0),(4.54,.18,1.48),'8f5c39',S.WOOD,.038))
    for y in [1.67,2.074]:
        p.append(box((0,y,.48),(4.25,.26,.133),TEA))
    p.append(furnish('木工具箱',(1.29,.74,.95),seed,(1.343,1.23,-.142)))
    for i in range(4):
        x=i*.521-1.72
        p.append(W.rod((x,1.34,.163),(x,2.16,.163),.052,'995c35',S.WOOD))
        p.append(box((x,1.95,.171),(.351,.169,.232),IRON,S.METAL,.029))
        p.append(box((x,1.73,.287),(.134,.089,.308),COPPER,S.METAL))
    for i in range(5):
        p.append(box((-1.724+i*.397,.421,-.121),(.366,.16,.946),'504c4b',S.METAL,.024))
    return S.join(p)

def smithy(seed,blocks):
    p=[]
    for b in blocks:
        method={'炉':lambda:forge(seed),'砧':anvil,'工具架':lambda:rack(seed),
                '水缸':lambda:furnish('水缸',(b.w,b.h,b.d),seed,(0,0,0)),
                '炭筐':lambda:furnish('煤球垛',(b.w,b.h,b.d),seed,(0,0,0))}.get(b.kind)
        if method:p.append(S.place(method(),(b.x,0,b.z)))
    return S.join(p)

def wellhead():
    p=[]
    # 井沿内侧向下延伸一层。下层的落脚面必须留空。
    for d in DIRECTIONS:
        w,r=(3.8,2.9) if abs(sin(d))<.5 else (5.8,1.9)
        parts=[box((0,.11,r),(w,.22,.24),SLATE,S.ROCK,.032),
               box((0,.411,r),(w,.112,.153),BARK,b=.021),
               box((0,.943,r),(w,.19,.216),RED,b=.032),
               box((0,1.03,r),(w,.032,.166),RUB),
               box((0,-.31,r),(w,.35,.25),BLACK),
               box((0,-.48,r),(w,.097,.273),BLOOD)]
        n=round(w/.47)
        for i in range(1,n):
            x=(i/n-.5)*w
            parts.append(box((x,.55,r),(.095,.76,.095),BARK))
            if i%2:
                parts.append(box((x,.66,r),(.218,.218,.132),BLOOD,roll=pi/4))
        for y in (-1.84,-3.45,-5.14,-6.82):
            parts.append(box((0,y,r),(w,.203,.21),BARK))
        p.append(S.place(S.join(parts),yaw=d))
    for x in (-1.9,1.9):
        for z in (-2.9,2.9):
            p.append(box((x,-2.96,z),(.286,8.39,.286),BLACK,b=.026))
            p.append(box((x,.245,z),(.42,.49,.42),SLATE,S.ROCK,.026))
            p.append(box((x,1.19,z),(.40,.144,.40),RED,b=.024))
            p.append(S.place(lathe([(.18,0),(.195,.049),(.137,.14),(.065,.23),(0,.269)],8,'775843',S.ROCK),(x,1.26,z)))
            p.append(board((x,-1.84,z),(x*.94,-2.037,z*.94),.084,.13,BARK))
            p.append(S.place(lamp(False),(x*.94,-2.81,z*.94),scale=.83))
    return S.join(p)

def courtyard(seed,blocks):
    p=[wellhead()]
    for b in blocks:
        item={'坛':'花坛','凳':'木条长凳','水缸':'水缸'}.get(b.kind)
        if item:
            p.append(furnish(item,(b.w,b.h,b.d),seed,(b.x,0,b.z)))
    return S.join(p)


def inlay(shaft,rng):
    p=[]
    if shaft:
        for i,d in enumerate(DIRECTIONS):
            w,r=(4.76,3.39) if i%2==0 else (6.76,2.39)
            seg=[]
            seg.append(tile_rect(0,.004,r,2*w/2,.59,BARK))
            for s in [-1,1]:
                seg.append(tile_rect(0,.005,r+s*.236,w,.038,'b06742'))
            for j in range(2*(i%2)+7):
                x=(j-(i%2)-3)*.65
                for k in (-1,1):
                    seg.append(S.place(tile_rect(0,.006,0,.23,.23,'b96843'),(x+k*.084,0,r),yaw=pi/4))
                seg.append(S.place(tile_rect(0,.007,0,.17,.17,'552526'),(x,0,r),yaw=pi/4))
            p.append(S.place(S.join(seg),yaw=d))
        for _ in range(68):
            x,z=rng.normal([-5.66,5.59],[1.22,1.14])
            if x<-7.5 or x>-2.6 or z>7 or z<2.35:continue
            p.append(S.place(W.plate([(-.123,0,0),(-.014,0,.06),(.125,0,0),(-.016,0,-.047)],
                                         rng.choice(['a6553e','b78338','aa4431','694a25']),S.LEAVES,up=S.UP),
                             (x,.006+rng.random()*.01,z),yaw=rng.random()*tau))
    else:
        p.append(tile_rect(-5.1,.003,4.39,6.17,7.6,'382d2b',S.PAVING))
        for i in range(5):
            for j in range(7):
                c=W.tone(rng.choice(['63534a','564742','61504c','705e56']),rng,.08)
                p.append(tile_rect(-5.1+(i-2)*1.23,.005,4.39+(j-3)*1.08,1.213,1.068,c,S.PAVING))
        for i in range(144):
            x,z=rng.normal([-5.4,3.2],[1.15,.721])
            if x<-7.9 or x>-2.3 or z>3.69 or z<.65:continue
            a=rng.uniform(.025,.16)
            p.append(S.place(W.plate([(-a,0,0),(.011,.006,.43*a),(a,0,0),(.009,0,-.5*a)],
                                         rng.choice(['302627','403232','4e3a32','907361']),S.RUBBLE,up=S.UP),
                             (x,.007+rng.random()*.003,z),yaw=rng.random()*tau))
        for i in range(3):
            p.append(S.place(ring(.24,.018,.767,IRON,S.METAL,10,'y'),(-6.65+.31*i,.027+i*.023,2.02+.145*i),pitch=.059*i))
    return S.join(p)

def sample(name,seed=1227):
    room=next(r for r in rooms() if r[1]==name)
    blocks=build(room)
    mesh=architecture(name,blocks,np.random.default_rng(seed))
    mesh['furniture']={'铁匠铺':smithy,'天井':courtyard}[name](seed,blocks)
    mesh['deck']=S.join([mesh['deck'],inlay(name=='天井',np.random.default_rng(seed))])
    mesh['containers']=boxes(blocks,seed)
    return mesh
