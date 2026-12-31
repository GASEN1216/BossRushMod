"""万间的瓦垄、翘檐、铜兽和望远镜。直接调用 make(room, blocks, seed, variant)。
单独运行只产出 Build/MyriadRoofline 下的离线审模和预算，不改生产库。
"""
from functools import lru_cache
from math import cos, sin, pi, tau
import json
import struct

import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
import myriad_other_floors as floor
from myriad_blockout import ROOT, rooms
from myriad_city import layout, WIDTH, opening, balcony,cutouts,bridge_surface
from myriad_interiors import GOLD, JADE, rod, tuck
from myriad_machine import BRASS, COPPER, INK, IRON, PAPER, RED, RUB, box, gear, lathe
from myriad_papercuts import lantern
from myriad_rooms import BARK, BLOOD, DIRECTIONS, RUSSET, SLATE, TEA, TILE, boxes, furnish, half_bridge

OUT = ROOT / 'Build/MyriadRoofline'


def strip(rows, color, kind=S.ROOFTILE, flip=False):
    pos, tri = W.skin(np.asarray(rows, float), flip=flip)
    return W.crease(pos, tri, W.tone(color), kind, light=False)


def course(rng,blocks,turn):
    # 板瓦用细砂青灰胎，雨光留在窄筒瓦上。整面湿釉的横线会和瓦缝叠成格栅。
    beds = [b.rotate(3) if turn else b for b in blocks if b.kind=='floor']
    p = [box((b.x,-.231,b.z),(b.w,.442,b.d),INK,S.WOOD) for b in beds]
    areas=[b.bounds() for b in beds]
    n=26
    steps=np.linspace(-10,10,n+1)
    steps[1:-1]+=rng.uniform(-.029,.029,n-1)
    palette=['474e5a','484f5a','49505e','45535c','4c515d','4b535c']
    for i,(x,right) in enumerate(zip(steps,steps[1:])):
        c=W.tone(palette[int(rng.integers(len(palette)))],rng,.056)
        for sign in (-1,1):
            # 两坡从正脊向外搭瓦。每一瓦陇错开约半片，断茬和新补瓦各自吃光。
            run=np.arange(0,10.001,1.25)
            run[1:-1]+=rng.uniform(-.12,.12,len(run)-2)+(.32 if i%2 else -.28)
            face=c*(.90 if sign<0 else 1.14)
            for j,(near,far) in enumerate(zip(run,run[1:])):
                base=face*rng.uniform(.91,1.08)*(1-.035*j)
                if rng.random()<.039:base*=np.array([1.29,1.14,.90])
                for l,b,r,t in areas:
                    x0,x1=max(l,x),min(r,right)
                    z0,z1=(max(b,near),min(t,far-.026)) if sign>0 else (min(t,-near),max(b,-far+.026))
                    if x1<x0+.008 or sign*(z1-z0)<.009:continue
                    tile=strip([[(x0,-.006,z0),(x1,-.006,z0)],[(x0,.012,z1),(x1,.012,z1)]],
                               base,S.ROCK,flip=sign>0)
                    # 从盖瓦背阴处向受光侧渐亮。板瓦的浅凹弧用顶点法线过渡，避免多切一道纵沟。
                    u=(tile.pos[:,0]-x)/(right-x)
                    normal=tile.normal.copy()
                    normal[:,0]+=.20-.38*u
                    tint=tile.tint*(.64+.65*u[:,None])
                    tint[tile.pos[:,2]==z0]*=.76
                    p.append(tile._replace(tint=tint,normal=S.unit(normal)))
            if not i:continue
            for l,b,r,t in areas:
                if x-.102<l or x+.113>r:continue
                z0,z1=(max(b,.275),min(t,9.995)) if sign>0 else (min(t,-.275),max(b,-9.995))
                if (z1-z0)*sign<.016:continue
                # 暗侧为脊泥，受光的弧面才上釉。两道锐利亮边在远距会闪。
                profile=((-.102,-.008),(-.032,.033),(.043,.039),(.113,-.008))
                line=[[(x+u,y,z) for u,y in profile] for z in (z0,z1)]
                pos,tri=W.skin(np.asarray(line),flip=sign>0)
                kind=np.array([S.ROCK,S.ROOFTILE,S.ROCK]*2)
                tint=face*np.tile([.66,1.39,1.17],2)[:,None]
                p.append(W.crease(pos,tri,tint,kind,angle=24,light=False))
    # 过脊石齐脚，沿走向通铺。两侧燕尾榫用旧铜锁住，亮部只到两颗钉帽。
    joins=[-9.99,-8.52,-6.97,-5.48,-3.95,-2.38,-.913,.913,2.38,3.95,5.48,6.97,8.52,9.99]
    for a,b in zip(joins,joins[1:]):
        row=[(-.277,.014),(-.196,.024),(-.109,.031),(.109,.031),(.196,.024),(.277,.014)]
        cap=strip([[(x,y,z) for x in (a+.009,b-.009)] for z,y in row],
                  W.tone('484b50',rng,.09),S.ROCK,flip=True)
        p.append(W.tinted(cap,lambda v:np.interp(abs(v[:,2]),[0,.109,.196,.277],[1.16,1.15,.89,.51])))
    for x in (-8.52,-3.95,3.95,8.52):
        p.append(strip([[(x-u,.036,z),(x+u,.036,z)] for z,u in
                        ((-.105,.147),(0,.086),(.105,.147))],'76563d',S.METAL,True))
        for sign in (-1,1):
            p.append(S.place(lathe([(.051,0),(0,.008)],6,'b88954'),(x+sign*.079,.036,0)))
    return S.join(p)


def rake(u, t, main):
    # x 从过门右端到角点，外缘与邻边沿对角线共用顶点。翼尖长在走面外。
    k = max(0, (u-.5)*2)
    z = 9.83 + 1.473*t
    x = 1.528 + (9.83-1.528)*u + 1.473*t*u*u
    lift = (.7 if main else .51+.19*k) * k**2.85
    y = -.05 - .79*t + .336*t*t + lift*(.15 + 2.57*t)
    return x, y, z


@lru_cache(None)
def half_eave(main):
    p = []
    n = 14
    for j in range(n):
        # 瓦陇分成两段，出挑时瓦垄扇开。前口压低，滴水端头包住筒瓦。
        verts = []
        for t in (0, .49, 1):
            row = []
            for q, rise in ((0, 0), (.324, .015), (.505, .157), (.686, .018), (1, 0)):
                x, y, z = rake((j+q)/n, t, main)
                row.append((x, y + rise, z))
            verts.append(row)
        tile = strip(verts, ('424453', '484e5b', '414451', '4b5162')[j%4],S.ROCK,flip=True)
        p.append(W.tinted(tile, lambda v: np.where(v[:, 1] > rake((j+.5)/n,1,main)[1]+.09, 1.35, .78)))
        c = verts[-1][2]
        p.append(strip([verts[-1], [(x,y-.19,z) for x,y,z in verts[-1]]], '302b34', flip=True))
        p.append(S.place(lathe([(.118,0),(0,.046)], 6, COPPER if j%4 else BRASS, axis='z'),
                         (c[0],c[1]-.127,c[2]+.006)))
    # 檐枋、滴水下沿、檐底一排细亮窗，门边不封。
    for row, color, kind, flip in (
        (((1,-.185),(0,-.229)), '3e3136', S.WOOD, True),
        (((.962,-.145),(.962,-.294)), BLOOD, S.WOOD, True),
        (((.952,-.284),(.952,-.321)), COPPER, S.METAL, True),
        (((.08,-.14),(.08,-2.18)), BARK, S.WOOD, True)):
        p.append(strip([[tuple(np.array(rake(j/n,t,main))+(0,h,0)) for j in range(n+1)] for t,h in row],
                       color, kind, flip))
    for j in range(6):
        x = 2.206 + j*1.375
        p.extend([box((x,-.791,10.235),(.41,.367,1.02),BLOOD),
                  box((x,-1.053,10.104),(.272,.182,.627),RUSSET),
                  box((x,-1.535,10.005),(.96,.694,.037), 'eea764' if j%3 else 'b97651',PAPER),
                  box((x,-1.533,10.003),(.085,.779,.044),BARK)])
    return S.join(p)


@lru_cache(None)
def porch(edge):
    # 收在悬廊端头的短檐。瓦沟确实中止，不在原有大挑空上另撑出飞檐与栏杆。
    a=WIDTH['roof']*.5+.021
    width=edge-a
    mid=(a+edge)/2
    p=[box((mid,-.371,10.087),(width,.318,.604),BLOOD),
       box((mid,-.57,10.082),(width,.11,.652),RUSSET),
       box((mid,-.244,10.239),(width,.142,.903),TILE,S.ROOFTILE,pitch=.357)]
    count=max(1,round(width/.461))
    for j in range(count):
        u=a+(j+.5)*width/count
        p.append(box((u,-.168,10.243),(.126,.113,.898),'51525c',S.ROOFTILE,pitch=.357))
        p.append(box((u,-.372,10.667),(.136,.122,.046),COPPER,S.METAL))
    return S.join(p)


@lru_cache(None)
def flying_corner():
    # 抹角脊沿屋角连到瓦尖，下面垂铃，向外翘起的鱼吻尾端用铜箍收住。
    p = []
    arc = [(-.55,.024,.263),(-.26,.218,.248),(.154,.62,.211),(.74,1.199,.196),
           (1.28,1.882,.174),(1.55,2.4,.106),(1.62,2.78,.019)]
    for i, ((z,y,r),(z1,y1,r1)) in enumerate(zip(arc,arc[1:])):
        tube = [[(w*u,h+w*v,d) for u,v in ((-1,-.74),(-1,.42),(0,1.01),(1,.42),(1,-.74),(-1,-.74))]
                for d,h,w in ((z,y,r),(z1,y1,r1))]
        p.append(strip(tube, [TILE,'414651','4f555d','486664','678076','c58a4b'][i],
                       S.METAL if i>=3 else S.ROCK,True))
    for side in (-1,1):
        p.extend([W.rod((side*.173,1.43,.918),(side*.158,1.995,1.47),.048,'c48b49',S.METAL,5,True,.029),
                  W.rod((side*.142,1.84,1.29),(side*.196,2.27,1.16),.078,'6a8072',S.METAL,5,True,.024)])
    p.extend([rod((0,2.361,1.547),(0,1.977,1.832),.036,COPPER,S.METAL),
              rod((0,1.977,1.832),(0,1.037,1.832),.029,BARK),
              S.place(lathe([(.126,-.124),(.087,.118),(.043,.178)],7,BRASS),(0,.995,1.832)),
              S.place(lathe([(.021,-.199),(.064,.136)],5,RED,S.FABRIC),(0,.711,1.832))])
    return S.place(S.join(p),(10.113,0,10.113),yaw=pi/4)

@lru_cache(None)
def scope():
    # 复用百兽志镜筒。读原模型压缩坐标和 BC1 色，按 UV 采样保留缠布、皮带和黄铜的区别。
    from PIL import Image
    raw = (ROOT/'Assets/Bestiary/Bodies/prop_sniper_binoculars/part_00.brcm').read_bytes()
    count, indices, bits = struct.unpack_from('<iii', raw, 8)
    assert raw[:4] == b'BRCM' and bits == 16
    lo, hi = np.frombuffer(raw,'<f4',6,20).reshape(2,3)
    xyz = lo + np.frombuffer(raw,'<u2',3*count,44).reshape(-1,3)/65535*(hi-lo)
    nor = np.frombuffer(raw,'i1',4*count,44+6*count).reshape(-1,4)[:,:3].astype(float)
    uv = np.frombuffer(raw,'<u2',2*count,44+10*count).reshape(-1,2)/65535
    tri = np.frombuffer(raw,'<u2',indices,44+14*count).reshape(-1,3).astype('i4')
    offset = 44+14*count+2*(indices+(indices&1))
    w,h,_,fmt,_ = struct.unpack_from('<5i',raw,offset)
    assert fmt == 1
    tex = np.array(Image.frombytes('RGBA',(w,h),raw[offset+20:offset+20+w*h//2],'bcn',1))
    x,y = np.rint(uv*[w-1,h-1]).astype(int).T
    tint = (tex[y,x,:3]/255)**2.2
    body = S.shape(xyz,nor,tint,S.outward(xyz,tri,nor),S.METAL)
    # 正物镜向东，脚架托盘扣住镜筒底部。铜箍和镜面依原始镜筒对齐。
    p = [S.place(body,(0,.929,0),scale=1.72,yaw=pi/2),
         lathe([(.728,0),(.728,.134),(.472,.177)],10,IRON,S.METAL),
         S.place(gear(.358,.107,12),(0,.737,0)),
         box((0,.881,0),(.618,.149,1.12),COPPER,S.METAL,.059)]
    for i in range(3):
        a=tau*i/3
        x,z=.615*cos(a),.615*sin(a)
        p.extend([rod((x,.154,z),(0,.788,0),.087,TEA),
                  rod((x*.82,.268,z*.82),(x,.136,z),.102,BRASS,S.METAL)])
    for sign in (-1,1):
        p.append(S.place(lathe([(.13,-.24),(.13,.033),(.162,.054),(.128,.081),(0,.081)],10,BRASS,axis='z'),
                        (0,.958,sign*.716),yaw=0 if sign==1 else pi))
        z = sign*.345
        y = 1.206 + (.014 if sign==-1 else -.019)
        p.extend([S.place(lathe([(.229,-.031),(.245,-.01),(.232,.023),(.209,.024)],12,BRASS,axis='x'),(.86,y,z)),
                  S.place(lathe([(.216,0),(.145,.022),(0,.028)],12,'39687d',S.GLASS,axis='x',
                                shade=[.43,.78,1.28]),(.868,y,z)),
                  S.place(lathe([(.041,.016),(0,.020)],8,'9ecfd9',S.GLASS,axis='x'),(.878,y+.087,z-.106))])
    return S.join(p)


def guardian():
    # 用原来的铜兽躯干、喙和角。肩上的羽列向后展开，三根尾羽从脊口翻上去。
    p = [floor.finial(), S.place(lathe([(.139,0),(.105,.069),(0,.163)],9,GOLD),(0,1.691,-.179))]
    for s in (-1,1):
        p.append(W.rod((s*.31,1.901,.25),(s*.409,2.079,.272),.091,GOLD,S.METAL,7,True,.14))
        for i in range(3):
            x = (.36+i*.158)*s
            p.append(strip([[(x+s*u*w,y+v*w,z) for u,v in
                            ((-1,-.6),(-.78,.75),(.52,1),(1,-.36),(-1,-.6))]
                            for w,y,z in ((.159,1.014,.121),(.151,1.121,.52),
                                          (.083,1.341+i*.083,.725),(.015,1.493+i*.119,.74))],
                           (COPPER,JADE,BRASS)[i],S.METAL,flip=s>0))
        p.extend([box((s*.269,1.443,-.578),(.089,.063,.091),GOLD,S.METAL,roll=s*.45),
                  box((s*.268,1.579,-.481),(.423,.083,.181),JADE,S.METAL,roll=s*.446)])
    for i in range(-1,2):
        p.append(W.rod((.103*i,.622,.179),(.239*i,1.571-abs(i)*.155,.737),.088,COPPER,S.METAL,7,True,.21))
    return S.join(p)


@lru_cache(None)
def high_ridge(name):
    # 过脊两侧各有一坡风檐，筒瓦从扇面滴水向上合到正脊。铜吻的卷尾、眼和口衔朝向屋角。
    p=[]
    turns=name=='回脊顶'
    flowers=name=='垂花顶'
    def rise(x):
        return (.35 if turns else .24)*max(0,(abs(x)-1.23)/1.64)**2
    def sweep(profile,colour,kind=S.ROCK):
        return strip([[(x,y+rise(x),z) for z,y in profile]
                      for x in (-2.89,-2.51,-2.01,-1.51,0,1.51,2.01,2.51,2.89)],colour,kind)
    p.extend([box((0,.131,0),(5.71,.262,1.045),'343641',S.ROCK,.034),
              box((0,.304,0),(5.66,.110,.971),'404653',S.ROCK),
              sweep([(-.432,.098),(-.409,.414),(0,.677),(.409,.414),(.432,.098)],'343540'),
              sweep([(-.621,.424),(-.616,.512),(0,.761),(.616,.512),(.621,.424)],'924b35',S.WOOD),
              sweep([(-.164,.693),(-.124,.986),(.124,.986),(.164,.693)],'2e4146')])
    slate=['465867','535b66','4f535e','465463','474f58']
    for j in range(12):
        x=(j-5.5)*.474
        for side in (-1,1):
            mesh=strip([[(x+u*scale,y+h+rise(x+u*scale),side*z)
                         for u,h in ((-.236,0),(-.107,.042),(.001,.148),(.107,.042),(.236,0))]
                        for z,y,scale in ((.076,.768,.978),(.418,.647,1),(.664,.546,1.002))],
                       slate[(j+side)%5],S.ROCK,side>0)
            p.append(W.tinted(mesh,lambda v:.76+.67*np.clip((v[:,1]-rise(x)-.55)*3.2,0,1)))
            front=(x,.541+rise(x),side*.669)
            p.append(S.place(lathe([(.112,-.049),(.10,.023),(0,.038)],6,
                                   '526269' if j%3 else '696254',S.ROCK,axis='z'),front,yaw=0 if side>0 else pi))
        z=.157
        p.append(strip([[(q,y+rise(q),a*z) for a,y in
                        ((-1,.828),(-.91,.997),(-.49,1.074),(.49,1.074),(.91,.997),(1,.828))]
                        for q in (x-.233,x+.233)],'597072' if j%3 else '455960',S.ROOFTILE))
    for x in (-2.27,2.27):
        h=rise(x)
        p.append(S.place(lathe([(.181,-.058),(.192,-.034),(.192,.034),(.181,.058)],8,
                               'aa7244',axis='x'),(x,h+.938,0)))
    for side in (-1,1):
        # 两层铜嘴从灰泥座翻起，尾端分作两瓣。内侧留暗色，外缘只露一圈旧金。
        body=[]
        for x,y,sy,sz in ((2.48,.92,.148,.149),(2.74,1.048,.218,.194),(2.98,1.205,.198,.183),
                          (3.13,1.428,.158,.128),(3.17,1.66,.101,.091),(3.025,1.807,.037,.021)):
            body.append([(x,y+sy*u,sz*v) for u,v in ((-1,-.7),(.24,-1),(1,0),(.24,1),(-1,.7),(-1,-.7))])
        item=[strip(body,'58817a',S.METAL),
              box((2.815,.727,0),(.336,.873,.417),'374350',S.ROCK,.047),
              box((2.86,1.001,0),(.471,.154,.472),'9a5731',S.METAL,.035),
              W.rod((2.977,1.176,0),(3.325,1.368,0),.097,BRASS,S.METAL,6,True,.029)]
        for s in (-1,1):
            item.append(S.place(lathe([(.086,-.043),(.079,.046),(.031,.069),(0,.069)],7,BRASS,axis='z'),
                                (2.912,1.225,.149*s),yaw=0 if s==1 else pi))
            item.append(W.rod((2.622,1.07,.154*s),(2.983,1.59,.111*s),.048,'bf8548',S.METAL,5,True,.015))
        p.append(S.place(S.join(item),scale=(side,1,1)))
    if flowers:
        for j in range(-2,3):
            p.append(S.place(lathe([(.112,0),(.264,.119),(.175,.327),(.249,.427),(0,.739)],8,BRASS),
                             (j,1.012+rise(j),0)))
    m=S.join(p)
    v=m.pos.copy()
    v[:,1]=np.interp(v[:,1],[0,1.074,1.844],[0,.776,1.])
    return S.settle(m,v)


@lru_cache(None)
def under_lamp():
    # 挑台下悬一对暖纸格。座榫接住栏底横枋，短撑和灯足留在栏下，不干扰檐口通行。
    p=[box((0,-.604,.189),(1.556,.292,.616),BARK),
       box((0,-.776,.227),(1.574,.074,.477),'a97643',S.METAL),
       box((0,-1.684,.214),(1.494,.125,.441),BLOOD),
       box((0,-1.215,.218),(1.213,.834,.284),'e6a65e',PAPER)]
    for side in (-1,1):
        p.append(box((side*.639,-1.238,.213),(.085,.871,.316),TEA))
    p.extend([box((0,-1.231,.212),(.102,.846,.311),BARK),
              box((0,-1.031,.222),(1.269,.059,.337),RUSSET)])
    return S.join(p)


def roof_objects(name,blocks,seed,alt):
    if name=='檐门':
        # 保留原梁柱、两盏灯及门内净高。岔脊骑在两坡瓦上，外侧滴水与房檐一致。
        portal = floor.roof(name,blocks,seed,alt)
        p = [portal]
        tiles = []
        for j in range(24):
            x = (j-11.5)*.406
            tiles.append(strip([[(x+dx,y+h,z) for dx,h in
                                 ((-.203,0),(-.094,.017),(0,.127),(.094,.017),(.203,0))]
                                for z,y in ((-1.617,4.629),(-.95,4.774),(0,5.254),(.95,4.774),(1.617,4.629))],
                                ['4a5361','414352','515263'][j%3],S.ROCK,flip=True))
            for sign in (-1,1):
                tiles.append(S.place(lathe([(.131,-.018),(0,.054)],7,BRASS if j%4==0 else COPPER,axis='z'),
                                     (x,4.632,sign*1.631),yaw=pi if sign<0 else 0))
            cap=[(.244,-.199),(.247,.142),(.217,.195)]
            if j==0:cap.insert(0,(0,-.199))
            if j==23:cap.append((0,.195))
            tiles.append(S.place(lathe(cap,8,
                          '455059' if j%3 else '3c414b',S.ROOFTILE,axis='x'),(x,5.311,0)))
        for side in (-1,1):
            spine=[[(x*side,y+sy*u,sz*v) for u,v in
                    ((-1,-.81),(.24,-1),(1,0),(.24,1),(-1,.81),(-1,-.81))]
                   for x,y,sy,sz in ((4.166,5.415,.17,.151),(4.43,5.528,.243,.231),
                                     (4.737,5.692,.206,.184),(4.923,5.891,.11,.133),(4.852,6.073,.026,.033))]
            tiles.append(strip(spine,'547972',S.METAL,flip=side<0))
            for sign in (-1,1):
                tiles.append(W.rod((4.23*side,5.421,sign*.195),(4.68*side,5.823,sign*.21),
                                   .074,'b77b3c',S.METAL,6,True,.036))
                tiles.append(S.place(lathe([(.106,-.082),(.085,.059),(0,.081)],7,BRASS,axis='z'),
                                     (4.536*side,5.624,.209*sign),yaw=pi if sign<0 else 0))
            tiles.append(W.rod((4.71*side,5.562,0),(5.035*side,5.698,0),.137,COPPER,S.METAL,6,True,.042))
            p.append(rod((side*3.216,3.004,4),(side*4.098,4.514,4),.148,RUSSET))
        m = S.join(tiles)
        v = m.pos.copy()
        v[:,1] += .145*np.maximum(abs(v[:,0])-2.49,0)**2
        p.append(S.place(S.settle(m,v),(0,0,4)))
        return S.join(p)
    if name not in ('脊兽顶','千里镜','东瓦','西瓦','回脊顶','垂花顶'):
        return floor.roof(name,blocks,seed,alt)
    covers = [b for b in blocks if b.kind=='cover']
    p = []
    for i,b in enumerate(covers):
        if name=='千里镜' and i==1:
            p.append(tuck(furnish('木条长凳',(3,1,1),seed,(0,0,0)), b))
            continue
        if (name=='脊兽顶' and i<2) or name=='千里镜':
            model = guardian() if name=='脊兽顶' else scope()
            p.extend([S.place(tuck(model,b),(0,.539,0)),
                      box((b.x,.286,b.z),(b.w,.574,b.d),SLATE,S.ROCK,.048),
                      box((b.x,.414,b.z),(b.w+.012,.097,b.d+.012),COPPER,S.METAL)])
            continue
        p.append(tuck(high_ridge(name),b,0 if b.w>=b.d else -pi/2))
    return S.join(p)


def make(room, blocks, seed, variant):
    key,name,_ = room
    assert key.startswith('roof')
    if name in ('晒台','四角院','天桥'):
        return floor.make(room, blocks, seed, variant)
    deck = [S.place(course(np.random.default_rng(seed),blocks,name=='西瓦'),yaw=pi/2 if name=='西瓦' else 0)]
    for b in blocks:
        if b.kind!='apron' or max(b.w,b.d)<4.4:continue
        if b.w>b.d and b.z<0 or b.w<b.d and b.x>0:
            deck.append(S.place(under_lamp(),(b.x,0,b.z),yaw=pi if b.w>b.d else pi/2))
    wall, lights = [], []
    for i,d in enumerate(DIRECTIONS):
        main = i%2==(1 if name=='西瓦' else 0)
        cuts=cutouts(key,i)
        for sign in (1,-1):
            if sign in cuts:
                edge=cuts[sign][0]
                e=porch(edge)
            else:
                e=opening(half_eave(main),WIDTH['roof'])
            deck.append(S.place(e,scale=(sign,1,1),yaw=d))
        if 1 not in cuts:deck.append(S.place(flying_corner(),yaw=d))
        wall.extend([S.place(floor.railing(name,cuts),yaw=d),S.place(half_bridge(),yaw=d)])
        kind = 'exit' if name=='檐门' else 'common'
        lights.append(S.place(S.place(lantern(kind),(2.374,2,8.914)),yaw=d))
    return dict(deck=S.join(deck),structure=S.join(wall),lights=S.join(lights),
                furniture=roof_objects(name,blocks,seed,variant),containers=boxes(blocks,seed))

def review(key, alt, views):
    from myriad_samples import check
    from myriad_studio import camera
    room = next(r for r in rooms() if r[0]==key)
    blocks = layout(room)
    seed = 1227+int(key[-2:])*19
    model = make(room,blocks,seed,alt)
    bed=model['deck']
    edges=balcony(blocks,key)
    model['deck']=S.join([bed,*edges])
    uid = key+('_b' if alt else '')
    dest = OUT/uid
    dest.mkdir(exist_ok=True,parents=True)
    stats = check(model)
    print(uid, room[1], sum(stats.values()), stats, flush=True)
    # 成品包装时按方位从 structure 解出旧铰链，单独装上新桥。预览也按装配后的宽度取景。
    structure=model['structure']
    pos=structure.pos[structure.tri]
    span=np.abs(pos[:,:,[0,2]])
    removable=(span.max(2).min(1)>=9.944)&(span.min(2).max(1)<=1.541)&(pos[:,:,1].max(1)<.025)
    count=2 if key=='roof10' else 4
    assert removable.sum()==count*len(half_bridge().tri)
    preview=dict(model)
    preview['structure']=S.join([structure._replace(tri=structure.tri[~removable]),
        *[S.place(bridge_surface(half_bridge(),'roof'),yaw=d) for d in DIRECTIONS[::4//count]]])
    mesh = S.join(list(preview.values()))
    assert len(mesh.tri)<=25000
    assert abs(mesh.pos[:,(0,2)]).max()<=12.0001
    assert np.max(mesh.tint)<4 and np.min(mesh.tint)>=0
    if key not in ('roof09','roof10','roof12'):
        original = floor.make(room,blocks,seed,alt)
        for k in ('structure','lights','containers'):
            assert all(np.array_equal(x,y) for x,y in zip(model[k],original[k])),(key,k)
        # 走面检查不混入平台边缘的实体栏杆。任何高出瓦面的构件必须归属同一实体盒。
        if edges:
            for b,m in zip((b for b in blocks if b.kind=='apron'),edges, strict=True):
                x,y,z=m.pos[m.pos[:,1]>.045].T
                assert abs(x-b.x).max()<=b.w*.5+.004 and abs(z-b.z).max()<=b.d*.5+.004
                assert y.max()<=b.h+.001
        v = bed.pos
        radial = np.abs(v[:,(0,2)])
        assert np.max(v[radial.max(1)<9.6,1])<=.045
        assert not np.any((radial.min(1)<WIDTH['roof']*.5)&(radial.max(1)>10.01))
    state = dict(id=key,name=room[1],alt=alt,triangles=stats,kind={})
    for k,m in model.items():
        state['kind'][k]=[int(x) for x in np.unique(m.cls)]
    (dest/'index.json').write_text(json.dumps(state,ensure_ascii=False,indent=2),encoding='utf8')
    if views:
        camera(mesh,dest/'top.png',0,89.91,(0,.8,0),105,26.4,640,640,True)
        camera(mesh,dest/'game.png',-30,55,(0,1.32,0),45,28,920,680,True)
        camera(mesh,dest/'rear.png',152,28,(0,1.27,0),42,23.71,840,568,True)
        camera(mesh,dest/'inside.png',-18,31,(0,1.43,1.248),22,15.9,950,620,True)
        if key in ('roof00','roof02','roof11'):
            pivot = {'roof00':(10.2,1.18,10.2),'roof02':(5,1.09,3),'roof11':(4,1.4,4)}[key]
            camera(mesh,dest/'detail.png',-63,29,pivot,5,3.7,980,699,True,2)
    return uid


if __name__=='__main__':
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument('keys',nargs='*')
    parser.add_argument('--quick',action='store_true')
    opts = parser.parse_args()
    keys = opts.keys or [k for k,_,_ in rooms() if k.startswith('roof')]
    uids = [review(k,False,not opts.quick) for k in keys]
    uids.extend(review(k,True,not opts.quick) for k in keys if k in ('roof09','roof10'))
    if not opts.quick and not opts.keys:
        import myriad_review
        myriad_review.OUT = OUT
        myriad_review.render(uids,'roof')
