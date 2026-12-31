"""万间 F05。直接产出游戏使用的 .geom，图标、背架和玩家武器用同一份网格。

python -B -X utf8 tools/myriad_gear.py [--only RoundAgain]
D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/myriad_gear_studio.py -- --only RoundAgain
"""
import argparse
import hashlib
import json
import struct
from math import cos, sin, pi, tau
from pathlib import Path

import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from moonwatch_art4_nature import linear
from myriad_machine import box, torus, lathe, LACQUER, PAPER, RED, BLACK, INK

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'ArtSource/Myriad/Gear'
CHECK = ROOT/'Build/MyriadGear'
BRASS, HONEY, COPPER, PATINA = 'cb8f43', 'e5af62', 'a56634', '65402b'
WOOD, EDGE, WALNUT, EBONY = '924a2b', 'bc7b4b', '633826', '39262a'
STEEL, IRON, DARK, SILVER = '606269', '3d383d', '201c23', 'aeaaa2'
HEMP, CORD, IVORY, LEATHER = 'b99466', '583826', 'ddc79c', '784731'
MOVE = S.place
TUBE = W.tube
ROD = W.rod


def pin(center, radius, color=BRASS, axis='x', sign=1, k=8, depth=.55):
    cap = lathe([(radius*.89,-radius*.18),(radius,0),(radius*.83,radius*.295*depth/.55),
                 (radius*.55,radius*.457*depth/.55),(0,radius*depth)],k,color,
                axis=axis,shade=[.3,.65,1.08,1.11,.98],angle=68)
    return MOVE(cap,center,scale=np.where(np.arange(3)=='xyz'.index(axis),sign,1))


def hoop(r, thick, along, center, color=BRASS, axis='z', n=14, kind=S.METAL):
    bevel = min(.0026,along*.23,thick*.61)
    rows = [(r-thick,-along/2),(r-bevel,-along/2),(r,-along/2+bevel),
            (r,along/2-bevel),(r-bevel,along/2),(r-thick,along/2)]
    return MOVE(lathe(rows,n,color,kind,axis=axis,angle=32,shade=[.27,.85,1.13,.90,1.18,.38]),center)


def barrel(shape, y, n, color, kind=S.METAL, shade=None):
    return MOVE(lathe([(r,z) for z,r in shape],n,color,kind,axis='z',shade=shade,angle=39),(0,y,0))


def section(rows, color, cls=S.WOOD, n=12, power=.63):
    """顺 +Z 走，给每一段独立的高低和宽度。棱线偏暖，端面压暗。"""
    t = np.arange(n)*tau/n
    a,b = [np.sign(v)*abs(v)**power for v in (np.cos(t),np.sin(t))]
    pos = []
    shades = []
    for z, bottom, top, radius, gain in rows:
        p = np.stack([a*radius,(top+bottom)/2 + (top-bottom)*b/2,np.full(n,z)],axis=1)
        pos.append(p)
        shades.append((linear(color)+np.outer((abs(a*b)**2)*.11,[.42,.21,.10]))*gain)
    pos,tri = W.skin(np.stack(pos),True)
    start = np.array([[0,i+1,i] for i in range(1,n-1)],dtype=int)
    end = start[:,::-1]+len(pos)-n
    if np.cross(pos[tri[0,1]]-pos[tri[0,0]],pos[tri[0,2]]-pos[tri[0,0]])[0]<0:
        tri = tri[:,::-1]
    return W.crease(pos,np.concatenate([tri,start,end]),np.concatenate(shades),cls,angle=54)


def eye_stock():
    """乌木同料连成椭圆枪托。环内有整圈侧壁，前缘向握部牵出。"""
    n=36
    t=np.arange(n)*tau/n
    c,s=np.cos(t),np.sin(t)
    rows=[]
    col=[]
    # 曲面从内壁过渡到外沿，闭合前后两面。沿弧长留磨痕，不遮掉内孔。
    profile=[(.0,.0,.34),(.0,.72,.5),(.09,.91,.93),(.25,1.,1.12),
             (.72,1.,.96),(.92,.89,1.14),(1.,.56,.88),(1.,0.,.68)]
    for f,x,light in profile+[(f,-x,v) for f,x,v in profile[-2::-1]]:
        taper=np.maximum(c,0)**8
        z=-.228+(.047+f*.037)*c+f*.047*taper
        y=-.023+(.043+f*.036)*s+f*.013*taper
        half=.027+.0032*taper
        rows.append(np.stack([x*half,y,z],1))
        attr=linear(EBONY)+linear('804b2b')*.20*np.maximum(s,0)[:,None]
        if .04<f<.14 or .87<f<.95:
            attr=attr+linear(EDGE)*(.047+.052*np.square(np.sin(3*t+.6)))[:,None]
        col.append(attr*light)
    pos,tri=W.skin(np.stack(rows),True)
    face=np.cross(pos[tri[0,1]]-pos[tri[0,0]],pos[tri[0,2]]-pos[tri[0,0]])
    if face[2]>0: tri=tri[:,::-1]
    return W.crease(pos,tri,np.concatenate(col),LACQUER,angle=67)


def backshot():
    # 枪把上端为原点，+Z 枪口，+Y 向上。按 C10：乌木闭环、细铜卷云、枪口双箍。
    p=[eye_stock(), section([
        (-.168,-.053,.019,.023,.59),(-.147,-.051,.020,.028,.88),
        (-.116,-.039,.025,.029,1),(-.079,-.030,.03,.027,1.05),
        (-.033,-.027,.034,.027,.91),(.006,-.032,.04,.032,.86),
        (.063,-.037,.041,.034,.98),(.128,-.034,.038,.034,1.12),
        (.170,-.03,.032,.033,.98),(.235,-.021,.029,.032,1),
        (.329,-.015,.024,.029,.95),(.350,-.008,.020,.026,.6),
    ], EBONY,LACQUER,16),
    # 蓝黑铁管和枪口内壁、膛口的浅金磨边。枪口留在 58 cm 处。
    barrel([(.007,0),(.007,.029),(.017,.032),(.134,.032),(.154,.029),(.336,.028),
            (.341,.0265),(.566,.0265),(.575,.029),(.579,.029),(.58,.0275),(.58,.020),
            (.577,.0185),(.529,.018),(.526,0)],.05,20,IRON,
           shade=[.19,.57,1.10,.9,.71,.93,.84,.97,1.45,1,1.8,1.96,.36,.08,.04]),
    barrel([(.007,0),(.008,.028),(.017,.034),(.032,.034),(.034,.031)],.05,12,PATINA),
    hoop(.032,.005,.013,(0,.05,.345),PATINA,n=16),
    # 铜条下托和细杆。
    barrel([(.141,.009),(.153,.011),(.333,.009),(.412,.008),(.419,.006),(.42,0)],.008,10,WALNUT,S.WOOD),
    hoop(.012,.005,.025,(0,.008,.395),COPPER,n=10),
    box((0,.022,.396),(.012,.022,.018),PATINA,S.METAL,.002)]
    for z in (.427,.514):
        p.append(hoop(.034,.009,.035,(0,.05,z),BRASS,n=18))
        for s in (-1,1):
            p.append(pin((s*.033,.05,z),.006,HONEY,sign=s,k=7))
    # 前段的托木、侧面细嵌条。背带和三只扣环另归架子，手持不悬空。
    for sign in (-1,1):
        p += [
            TUBE([(sign*x,y,z) for z,y,x in [(.134,.025,.031),(.200,.020,.031),(.292,.015,.029),(.332,.014,.024)]],.0035,PATINA,S.METAL,6),
            TUBE([(sign*x,y,z) for z,y,x in [(-.283,-.065,.027),(-.263,-.076,.028),(-.231,-.083,.028),(-.198,-.076,.028),(-.172,-.057,.027)]],.00156,'855637',S.WOOD,4),
            # 闭环前的如意包角。主弧有三个分叉和两头铜钉。
            TUBE([(sign*.028,y,z) for y,z in [(-.049,-.158),(-.035,-.166),(-.02,-.172),(.001,-.171),(.012,-.17),(.018,-.161)]],.0085,BRASS,S.METAL,7),
            TUBE([(sign*.028,y,z) for y,z in [(-.027,-.168),(-.023,-.146),(-.006,-.128),(.008,-.139),(.0,-.147)]],.0075,BRASS,S.METAL,7),
            pin((sign*.034,-.040,-.165),.0063,PATINA,sign=sign,k=7),
            pin((sign*.034,.011,-.168),.0063,PATINA,sign=sign,k=7),
            pin((sign*.034,-.012,-.142),.0056,HONEY,sign=sign,k=7),
            # 枪机底板。压暗衔接面，露出铜色边缘。
            MOVE(section([(-.042,-.005,.006,.004,.52),(-.019,-.012,.016,.008,.83),
                          (.042,-.014,.020,.007,1.17),(.103,-.006,.019,.006,.84),
                          (.122,.002,.013,.004,.5)],'916038',S.METAL,8), (sign*.032,.009,0)),
            pin((sign*.039,.013,.095),.009,PATINA,sign=sign,k=7),
            pin((sign*.039,.013,.095),.005,HONEY,sign=sign,k=6),
        ]
    # 簧片与弯臂，扣住扁圆轴帽。
    p += [
        pin((.042,.014,.012),.020,PATINA,depth=.47,k=12),
        pin((.049,.014,.012),.0125,HONEY,depth=.38,k=10),
        TUBE([(.045,y,z) for y,z in [(.011,.022),(.039,.021),(.058,.015),(.072,.002),(.074,-.01),(.064,-.016),(.055,-.009)]],
             .009,BRASS,S.METAL,8),
        TUBE([(.045,y,z) for y,z in [(.02,.021),(.04,.041),(.043,.064),(.063,.074),(.073,.067)]],
             .006,HONEY,S.METAL,7),
        TUBE([(.036,.022,.045),(.041,.027,.073),(.034,.022,.114)],.004,COPPER,S.METAL,6),
        pin((.044,.039,.04),.006,PATINA,k=7),
        # 扳机和弧形护圈，掌心落在零点一侧。
        TUBE([(0,y,z) for y,z in [(-.027,-.015),(-.034,.001),(-.064,.011),(-.079,.03),
                                   (-.083,.060),(-.077,.079),(-.055,.094),(-.036,.097),(-.03,.127)]],
             .0055,COPPER,S.METAL,7),
        TUBE([(0,y,z) for y,z in [(-.024,.054),(-.04,.041),(-.056,.04),(-.064,.047)]],.0055,IRON,S.METAL,7),
    ]
    return MOVE(S.join(p),scale=(-1,1,1))


BUILDERS={'RoundAgain':backshot}
ANCHORS={'RoundAgain':('hand',{'muzzle':[0,.05,.58],'support':[0,-.01,.238]})}


def panel(points, color, kind, gain=None, outward=True, closed=False, angle=58):
    p=np.array(points,dtype=float)
    v,t=W.skin(p,closed,not outward)
    shades=linear(color) if gain is None else np.repeat(gain,p.shape[1])[:,None]*linear(color)
    return W.crease(v,t,shades,kind,angle)


def orbit(rad,y,start=0,end=tau,n=24,stretch=1):
    return [(sin(t)*rad,y,cos(t)*rad*stretch) for t in np.linspace(start,end,n+1)]


def circle(x,y,z,r,thick,color=BRASS,axis='z',n=12,kind=S.METAL):
    return MOVE(torus(r,thick,color,kind,sides=n,loops=5),(x,y,z),
                pitch=pi/2 if axis=='z' else 0,roll=pi/2 if axis=='x' else 0)


def wood_mark():
    # 额头的卷纹随表面走，每段楔入木面。孔眼保留整圈内沿。
    xy=[(-.204,.133),(-.183,.146),(-.161,.157),(-.132,.16),(-.10,.158),(-.05,.14),
        (0,.123),(.05,.118),(.092,.123),(.129,.136),(.144,.152),(.143,.174),
        (.133,.188),(.111,.196),(.08,.193),(.065,.18),(.064,.161),(.075,.151),(.088,.161)]
    pts=[]
    for x,y in xy:
        pts.append((x,y,face_z(x,y)+.0035))
    return TUBE(pts,.0085,'69331c',LACQUER,6)


def face_z(x,y):
    return .297-.125*(x/.268)**2-.117*(y/.273)**2


def face_half(n=36,x0=.105,eye=.043):
    # 按眼孔到外沿的射线作曲面。沿 X=0 两半对接。
    y0=.036
    rx,ry=.266,.27
    t=np.sort(np.r_[np.arange(n)*tau/n,np.mod(np.arctan2(np.array([-ry,ry])-y0,-x0),tau)])
    a,b=np.cos(t),np.sin(t)
    aa=(a/rx)**2+(b/ry)**2
    bb=2*(a*x0/rx**2 + b*y0/ry**2)
    cc=(x0/rx)**2+(y0/ry)**2-1
    outer=(-bb+np.sqrt(bb*bb-4*aa*cc))/(2*aa)
    reach=np.minimum(outer,x0/np.maximum(-a,1e-6))
    rows=[]
    shades=[]
    for f,z,shade in [(0,-.029,.28),(0,-.006,.53),(.055,.001,1.14),(.29,0,.96),
                      (.61,0,1),(.91,0,1.10),(1,-.01,.75),(1,-.046,.42),(.68,-.047,.48),
                      (.32,-.034,.46),(0,-.029,.28)]:
        r=eye+(reach-eye)*f
        x=x0+a*r
        y=y0+b*r
        h=np.where(np.logical_and(abs(x)<1e-6,abs(y)<.266),0,z) if f==1 and z>-.04 else z
        rows.append(np.stack([x,y,face_z(x,y)+h],axis=1))
        shades.append(shade)
    half=panel(rows,'b47331',S.WOOD,shades,False,True)
    center=(abs(half.pos[:,0])<1e-6) & (abs(half.pos[:,1])<.266) & (half.pos[:,2]>face_z(half.pos[:,0],half.pos[:,1])-.001)
    half.tint[center]=linear('b47331')
    # 接缝处外表面使用共同法线。去掉恰在对称面内部的贴合壁。
    tris=half.tri[np.any(abs(half.pos[half.tri,0])>1e-6,axis=1)]
    half.normal[center]=S.unit(np.stack([np.zeros(center.sum()),half.pos[center,1]*2.95,np.ones(center.sum())],1))
    return half._replace(tri=tris)


def wood_face():
    half=face_half(x0=.142,eye=.052)
    p=[half,MOVE(half,scale=(-1,1,1)),wood_mark(),
       section([(.246,-.096,-.014,.078,.55),(.281,-.103,-.012,.14,.83),
                (.32,-.099,-.016,.165,1.06),(.359,-.089,-.03,.161,1),
                (.405,-.077,-.052,.127,1.1),(.417,-.074,-.063,.096,1.08)],'bc5723',S.WOOD,16),
       section([(.231,-.131,-.084,.083,.6),(.3,-.142,-.094,.12,.8),(.336,-.137,-.093,.117,1),
                (.382,-.112,-.095,.082,1.22)],'a7461d',S.WOOD),
       TUBE(orbit(.248,.024,1.06,tau-1.06,24,1.06),.017,LEATHER,S.FABRIC,7),
       TUBE(orbit(.248,.055,1.06,tau-1.06,24,1.06),.017,LEATHER,S.FABRIC,7)]
    for sign in (-1,1):
        p += [MOVE(pin((0,0,0),.024,HONEY,'z',k=12),(sign*.208,-.057,.215),yaw=sign*.59),
              MOVE(pin((0,0,0),.010,'532514','z'),(sign*.058,-.026,.347),scale=(.86,1.42,.75),pitch=-1.13),
              TUBE([(sign*.22,.039,.154),(sign*.225,.04,.102)],.025,CORD,S.FABRIC,6),
              TUBE([(sign*.235,.04,-.08),(sign*.254,-.047,-.104),(sign*.256,-.129,-.119),
                    (sign*.277,-.193,-.098)],.015,LEATHER,S.FABRIC,6)]
    # 面部插槽在双眼之间。眼孔由同一插槽定位，留够眼珠和下颌的净空。
    m=S.join(p)
    # 绑带贴着耳后，避开眉心。上缘沿额头收，下缘越过鸭喙下方身体的最宽处。
    z=m.pos[:,2]
    face=np.clip((z-.094)/.075,0,1)
    lip=np.clip((-m.pos[:,1]-.105)/.145,0,1)
    m.pos[:,2] += face*(.031+lip*.057)
    return MOVE(m,(0,-.039,0),scale=(1.045,1,1))


def helm():
    p=[lathe([(.232,.008),(.283,.012),(.302,.021),(.309,.03),(.296,.038),(.267,.055),(.255,.082),
              (.240,.118),(.207,.163),(.153,.21),(.095,.236),(.044,.247),(0,.25)],
             28,'a63223',LACQUER,shade=[.25,.56,.76,1.33,1.08,.86,.84,1,1.11,.98,1,.98,.92]),
       lathe([(.25,-.044),(.258,-.035),(.261,.016),(.25,.022),(.245,-.043)],22,'44272a',S.FABRIC),
       circle(0,.034,0,.304,.005,'c87336','y',28),
       circle(0,.068,0,.264,.004,'d57d43','y',28)]
    # 拱脊和两条亮边，正中五颗大铜钉。
    arc=np.linspace(.067,2.63,22)
    def ridge(x,extra,t):
        return x,(.244+extra)*sin(t)+.018,(.273+extra)*cos(t)
    p.append(panel([[ridge(x,h,t) for x,h in [(-.058,-.012),(-.055,.006),(-.046,.014),
            (.046,.014),(.055,.006),(.058,-.012)]] for t in arc],'862b21',LACQUER))
    for s in (-1,1):
        p.append(TUBE([ridge(.05*s,.012,t) for t in arc],.005,'c77539',S.METAL,5))
    for t in (.184,.514,.844,1.174,1.484):
        p.append(MOVE(pin((0,0,0),.036,BRASS,'z',k=13,depth=.72),ridge(0,.013,t),pitch=-t))
    # 肩下留门缝，半盔两侧各一对铰链。
    for s in (-1,1):
        side=[]
        for r,y,low in [(.251,-.188,1.12),(.277,-.187,1.12),(.285,-.177,1.12),(.267,-.065,1.12),
                        (.264,-.035,1.14),(.268,.010,1.18),(.264,.042,1.22),(.244,.025,1.22),(.251,-.188,1.12)]:
            side.append(orbit(r,y,low,pi,14))
        cheek=[panel(side,'982f20',LACQUER,[.46,.8,1.17,.94,1.02,1,.8,.39,.35]),
               TUBE(orbit(.28,-.176,1.12,pi,14),.006,'cd6735',S.METAL,5),
               TUBE(orbit(.268,-.042,1.14,pi,14),.006,'d37b42',S.METAL,5),
               TUBE([row[0] for row in side[1:7]],.007,'bd5830',LACQUER,5)]
        for y in (-.075,-.113):
            cheek+=[box((.260,y,.082),(.058,.036,.014),COPPER,S.METAL,.003,yaw=1.265),
                    MOVE(lathe([(.009,-.019),(.013,-.016),(.013,.016),(.009,.019)],9,BRASS),(.249,y,.112)),
                    MOVE(pin((0,0,0),.007,HONEY,'z'),(.273,y,.069),yaw=1.265)]
        p.append(MOVE(S.join(cheek),scale=(s,1,1)))
    # 护颊让到眼角后面，盔檐抬到眉毛以上。
    return MOVE(S.join(p),(0,.03,0))


def eave_bells():
    # 头顶弧箍是实心皮革，端部压到铜轴上。两只铃刻意留不同舌长。
    arc=np.linspace(-1.46,1.46,27)
    def arch(r,t,z): return (r*sin(t),.029+r*.71*cos(t),z)
    p=[TUBE([arch(.315,t,0) for t in arc],.025,WOOD,S.WOOD,9),
       TUBE([arch(.314,t,0) for t in arc[4:-4]],.042,'4d3027',S.FABRIC,10)]
    for z in (-.041,.041):
        p.append(TUBE([arch(.314,t,z) for t in arc[4:-4]],.003,'ad7952',S.FABRIC,4))
    for sign in (-1,1):
        p += [pin((sign*.313,.052,.019),.026,HONEY,'z'),circle(sign*.318,.012,0,.027,.008,n=14),
              ROD((sign*.313,.052,-.022),(sign*.313,.052,.020),.019,PATINA,sides=12)]
        bell=[lathe([(.092,-.142),(.104,-.15),(.116,-.15),(.121,-.143),(.113,-.136),
                     (.098,-.071),(.092,-.023),(.083,0),(.059,.026),(.023,.039),(.0,.039)],20,
                    'bd8547',shade=[.22,.43,.91,1.18,.91,.92,1,.89,1.14,.80,.39]),
              lathe([(.092,-.143),(.078,-.067),(.059,-.04),(.0,-.036)],16,PATINA),
              circle(0,-.129,0,.113,.004,HONEY,'y',20),
              circle(0,-.103,0,.107,.004,PATINA,'y',20),
              circle(0,-.014,0,.091,.004,HONEY,'y',20),
              circle(0,.041,0,.021,.008,'9e291c','y',12,S.FABRIC)]
        # 内胆朝内。
        bell[1]=bell[1]._replace(normal=-bell[1].normal,tri=bell[1].tri[:,::-1])
        end=-.174 if sign>0 else -.197
        bell += [ROD((0,end,0),(0,-.029,0),.008,PATINA,sides=7),
                 MOVE(lathe([(0,-.023),(.019,-.015),(.024,0),(.017,.017),(0,.024)],9,BRASS),(0,end,0))]
        for a in np.arange(5)*tau/5:
            line=[((.102-v*.025)*sin(t+a),-.063+.016*v,(.102-v*.025)*cos(t+a)) for t,v in
                  [(-.56,.2),(-.42,.65),(-.23,.64),(-.10,.15),(.045,-.35),(.21,-.45),(.38,.08),(.36,.75),(.24,.92),(.19,.48)]]
            # 花纹紧贴铃身，脊边接收灯光。
            line=[(x*(.0987-.003*v)/(.102-.025*v),y,z*(.0987-.003*v)/(.102-.025*v))
                  for (x,y,z),v in zip(line,[.2,.65,.64,.15,-.35,-.45,.08,.75,.92,.48])]
            bell.append(TUBE(line,.0045,HONEY,S.METAL,5))
        p.append(MOVE(S.join(bell),(sign*.315,-.053,0),roll=sign*.257))
    # 头半宽 0.249、顶高 0.246：弧箍内沿压住头顶，两只铃收到脸侧。
    return MOVE(S.join(p),(0,.022,0),scale=(.93,1,1))


def final_beat():
    p=[barrel([(-.157,0),(-.157,.023),(-.148,.032),(-.108,.031),(.012,.029),(.123,.028),(.343,.030),(.393,.034)],0,15,WALNUT,S.WOOD),
       barrel([(.316,0),(.319,.097),(.33,.125),(.345,.138),(.37,.142),(.487,.14),
               (.503,.135),(.522,.118),(.53,.077),(.534,.03),(.534,0)],0,22,'814127',S.WOOD,
              shade=[.46,.68,.8,1.25,1.04,.83,1.09,1.32,1.07,.92,.7])]
    # 交叠的麻绳和布结均围在杆上。
    spiral=[(.031*cos(t),.031*sin(t),-.11+.212*t/(28*pi)) for t in np.linspace(0,28*pi,186)]
    p.append(TUBE(spiral,.0092,'835632',S.FABRIC,6))
    for z,c in [(.029,'523322'),(.071,'b38449'),(.28,'a52f27'),(.3,'b33829')]:
        p.append(circle(0,0,z,.036,.006,c,'z',12,S.FABRIC))
    for i in range(5):
        p.append(MOVE(torus(.041,.012,'b52c23' if i%2 else 'c33422',S.FABRIC,sides=15,loops=5),
                       (0,0,.24+i*.016),pitch=pi/2+.18*cos(i),yaw=.11*sin(i)))
    p.append(MOVE(torus(.024,.017,'a82a1e',S.FABRIC,sides=10,loops=6),(.041,.02,.26),roll=.85))
    for i in (0,1):
        rows=[]
        for j in range(7):
            x=.036+.019*j
            y=.011-.013*j+.037*sin(j*.74+i)
            z=.262+.004*j+(.027 if i else -.019)*sin(.68*j)+.018*i
            rows.append([(x,y-.019,z-.008),(x,y-.007,z+.008),(x,y+.016,z+.014),(x,y+.031,z+.009)])
        ribbon=panel(rows,'c43728',S.FABRIC,[.66,.76,.96,1.1,.83,.93,.84])
        p.extend([ribbon,ribbon._replace(pos=ribbon.pos+.0008*ribbon.normal,normal=-ribbon.normal,tri=ribbon.tri[:,::-1])])
    return MOVE(S.join(p),scale=(-1,1,1))


BUILDERS['WoodenFace'] = wood_face
ANCHORS['WoodenFace'] = ('face',{})
BUILDERS['StuddedHelm'] = helm
ANCHORS['StuddedHelm'] = ('head',{})
BUILDERS['EaveBell'] = eave_bells
ANCHORS['EaveBell'] = ('head',{})
BUILDERS['FinalBeat'] = final_beat
ANCHORS['FinalBeat'] = ('hand',{"head":[0,0,0.423]})


def paper_coat():
    # 竹篾束在每层纸鳞的接头。上两层让出翼根，前后错开，突起一片露出折线。
    p=[lathe([(.266,-.24),(.292,-.236),(.296,-.199),(.261,-.06),(.245,.09),(.229,.165),
              (.213,.20),(.191,.196),(.221,.143),(.23,-.073),(.259,-.24)],24,'503027',S.FABRIC),
       circle(0,-.218,0,.296,.019,CORD,'y',28,S.FABRIC),
       circle(0,.19,0,.231,.024,CORD,'y',28,S.FABRIC)]
    center=p[0].pos[p[0].tri].mean(1)
    slots=(np.abs(center[:,0])>.205) & (center[:,1]>-.075) & (center[:,1]<.15)
    p[0]=p[0]._replace(tri=p[0].tri[~slots])
    for row in range(4):
        top=.155-.093*row
        radius=.241+.017*row
        for j in range(14):
            center=(j+.5*(row%2))*tau/14
            if row<2 and abs(sin(center))>.819: continue
            rows=[]
            for d,ext,w in [(.0,-.009,.212),(.038,.009,.232),(.09,.028,.234),(.111,.031,.18),(.118,.032,.122)]:
                pts=[]
                for q in (-1,-.58,0,.58,1):
                    angle=center+w*q
                    lift=.028*(d/.118)**1.6 if row==1 and j==12 else 0
                    r=radius+ext+lift-.010*q*q+.004*q
                    pts.append((r*sin(angle),top-d+.012*q*q,r*cos(angle)))
                rows.append(pts)
            if lift or (row==2 and j==12):
                p.append(ROD(((radius-.058)*sin(center),top-.084,(radius-.058)*cos(center)),rows[1][2],.009,CORD,S.FABRIC,5))
            p.append(panel(rows,('eac686','f5deb0','ecd19f','ead6aa')[j%4],S.FABRIC,[.52,.8,.98,1.11,1.28],False))
        if row in (1,2):
            for offset in (0,pi):
                p.append(TUBE(orbit(radius+.021,top,offset-.97,offset+.97,12),.007,'b87a34',S.WOOD,6))
                p.append(ROD((0,top,.23*cos(offset)),(0,top,(radius+.025)*cos(offset)),.006,CORD,S.FABRIC,5))
        elif row==0: p.append(circle(0,top,0,radius+.005,.009,'b87a34','y',28,S.WOOD))
        else: p.append(circle(0,top,0,radius+.022,.009,'b87a34','y',28,S.WOOD))
    for s in (-1,1):
        edge=[(s*(.246+.010*cos(2*t)),.036+.118*sin(t),.112*cos(t)-.012) for t in np.linspace(0,tau,19)[:-1]]
        p.append(TUBE(edge,.015,'553328',S.FABRIC,7,True))
        p.append(TUBE([(s*.014,y,z) for y,z in [(.184,.243),(.153,.257),(.089,.276),(-.036,.302),(-.206,.33)]],
                      .014,'70391f',S.FABRIC,7))
    for y,z in [(.127,.284),(.034,.302),(-.063,.323)]:
        for s in (-1,1):
            p.append(TUBE([(s*x,y+h,z-.022*x/.093) for x,h in [(0,0),(.043,.018),(.066,.021),(.077,.012),
                           (.075,-.005),(.061,-.014),(.045,-.013),(.021,0)]],.0068,'9f1f17',S.FABRIC,6))
        p.append(MOVE(lathe([(0,-.016),(.016,-.012),(.02,0),(.016,.012),(0,.016)],9,'a5261b',S.FABRIC),(0,y,z)))
    # ArmorSocket 在身体后侧约 3 cm。加宽领口，收住原本合身的下摆。
    m=S.join(p)
    t=np.clip((m.pos[:,1]+.22)/.386,0,1)
    m.pos[:,0]*=1.04+.075*t
    m.pos[:,2]*=1.024+.118*t
    return MOVE(m,(0,0,.032))


def belt():
    p=[lathe([(.265,-.029),(.277,-.032),(.283,-.027),(.283,.023),(.279,.031),(.264,.028),(.265,-.029)],26,
             LEATHER,S.FABRIC,shade=[.3,.48,.82,1,1.24,.63,.42])]
    # 47 块独立牌。挂孔在上，前后错一层，腰带遮住绳的两端。
    for i in range(47):
        a=i*tau/47
        drop=.012*(i%2)+.009*sin(2.8*i)
        tag=box((0,-.102-drop,.316),(.037,.098,.012),('cf8d45','b77634','d79348','a65c2a')[i%4],
                S.WOOD,.003,pitch=-.13)
        cord=ROD((0,-.012,.28),(0,-.065-drop,.319),.0052,HEMP,S.FABRIC,5)
        p.append(MOVE(S.join([tag,cord]),yaw=a))
    for y in (-.031,.031): p.append(box((0,y,.287),(.107,.011,.022),BRASS,S.METAL,.003))
    for s in (-1,1): p.append(box((.05*s,0,.289),(.012,.07,.021),BRASS,S.METAL,.003))
    p.append(ROD((0,0,.301),(.05,0,.3),.005,BRASS,sides=7))
    return MOVE(S.join(p),(0,-.038,.009))


def keyring():
    p=[circle(0,0,0,.064,.009,'9b6437','z',20),circle(.015,.059,0,.022,.007,STEEL,'x')]
    for i in range(4):
        z=(i-1.5)*.017
        x=(i-1.5)*.034
        length=.149+.022*sin(5*i)
        key=[circle(0,0,0,.027,.007,'ab8640','z',10),box((0,-length*.5-.018,0),(.017,length,.016),PATINA,S.METAL,.003),
             box((.007,-length-.015,0),(.033,.019,.017),BRASS,S.METAL,.003)]
        for j in range(i%2+1):
            key.append(box((.018,-length+.013+j*.023,0),(.027,.013,.013),BRASS,S.METAL,.002))
        p.append(MOVE(S.join(key),(x,-.077+.007*abs(i-1.5),z),yaw=.9-i*.41,roll=(i-1.5)*.27))
        p.append(circle(x,-.062+.009*abs(i-1.5),z*.5,.025,.0057,PATINA,'x',10))
    p.append(TUBE([(.01,.082,0),(-.025,.112,.017),(.012,.138,.019),(.033,.093,.003),(.01,.073,0)],
                  .008,'9d3122',S.FABRIC,6))
    return S.join(p)


def clapper():
    # 夜巡的竹梆，开声槽、捆扎带和双头敲杆。
    p=[barrel([(-.24,.039),(-.232,.049),(-.206,.048),(.182,.052),(.23,.049),(.237,.043),
               (.235,.034),(.205,.031),(-.233,.031),(-.24,.039)],0,14,'bc7b38',S.WOOD,
              shade=[.51,1.12,.81,1,1.04,1.19,.75,.49,.29,.51]),
       TUBE([(-.044,.009,z) for z in (-.162,-.066,.047,.16)],.008,'341f15',S.WOOD,6),
       ROD((-.055,-.022,-.17),(-.149,-.022,.201),.014,'84512b',S.WOOD,8),
       MOVE(lathe([(0,-.041),(.032,-.023),(.036,.013),(.026,.03),(0,.034)],10,
                  'b56f33',S.WOOD,axis='z'),(-.145,-.02,.212))]
    for s in (-1,1):
        for j in range(3):
            p.append(circle(0,0,s*.18+j*.009,.051,.006,'673922','z',14,S.FABRIC))
        p.append(TUBE([(-.041,.003,-.11+s*.009),(-.078,.01,-.119+s*.009),(-.075,-.03,-.114+s*.009),(-.045,-.016,-.105+s*.009)],
                      .007,HEMP,S.FABRIC,5,True))
    return S.join(p)


def brass_joint():
    p=[lathe([(.074,-.036),(.091,-.028),(.096,-.017),(.094,.021),(.085,.027),(.072,.025),(.074,-.036)],
             14,'7f4623',S.WOOD,shade=[.38,.96,1.13,.85,1.10,.74,.38]),
       circle(0,.012,0,.095,.009,COPPER,'y',14),
       circle(0,-.017,0,.095,.009,COPPER,'y',14),
       pin((.093,0,0),.027,BRASS,k=10),pin((-.093,0,0),.027,BRASS,sign=-1,k=10),
       ROD((.10,0,0),(.11,0,0),.014,PATINA,sides=6)]
    return S.join(p)


def ink_line():
    # 船形乌木槽，线盘位于后端，短线末端接朱红锥针。
    p=[section([(-.201,-.045,-.018,.053,.58),(-.179,-.05,-.008,.089,.92),(-.104,-.054,-.003,.094,1.12),
                (.081,-.047,-.004,.092,.82),(.157,-.041,.005,.054,1.12),(.197,-.021,.004,.018,.94)],EBONY,LACQUER),
       MOVE(lathe([(.071,-.01),(.076,.028),(.07,.052),(.066,.06),(.052,.055),(.05,.035),(.048,.0)],16,
                  WALNUT,S.WOOD,shade=[.39,.75,1,1.18,.8,.55,.2]),(0,0,.083)),
       MOVE(lathe([(0,.037),(.052,.037)],16,'191521',LACQUER),(0,0,.083)),
       ROD((-.079,.079,-.089),(.079,.079,-.089),.061,'23212a',S.FABRIC,14),
       TUBE([(x,.079+.061*cos(a),-.089+.061*sin(a)) for x,a in zip(np.linspace(-.056,.056,121),
              np.linspace(0,tau*11,121))],.0055,'33313a',S.FABRIC,5),
       TUBE([(0,.133,-.087),(.006,.061,.079),(.0,.049,.172),(.012,.029,.232),(-.015,.034,.284)],
            .0035,'19161e',S.FABRIC,6),
       MOVE(barrel([(-.036,0),(-.032,.012),(-.012,.018),(.031,.009),(.031,0)],0,10,'942a1e',LACQUER),(-.015,.034,.284)),
       ROD((-.015,.034,.31),(-.015,.034,.346),.0048,SILVER,sides=7,taper=.15)]
    for s in (-1,1):
        p.append(box((s*.081,.044,-.087),(.026,.131,.119),WALNUT,S.WOOD,.01))
        p.append(MOVE(lathe([(0,-.01),(.082,-.011),(.094,-.007),(.094,.009),(.082,.014),(0,.014)],
                            18,'743c24',S.WOOD,axis='x'),(s*.068,.079,-.089)))
        p.append(pin((s*.094,.079,-.089),.021,COPPER,sign=s))
    p+= [ROD((-.1,.079,-.089),(.122,.079,-.089),.009,BRASS,sides=8),
          ROD((.118,.016,-.052),(.118,.079,-.089),.009,BRASS,sides=7),
         ROD((.11,.016,-.052),(.149,.016,-.052),.014,BRASS,sides=9)]
    return S.join(p)


BUILDERS['PaperCoat'] = paper_coat
ANCHORS['PaperCoat'] = ('armor',{})
BUILDERS['FortySevenTags'] = belt
ANCHORS['FortySevenTags'] = ('armor',{"tags":47})
BUILDERS['KeyRing'] = keyring
ANCHORS['KeyRing'] = ('armor',{})
BUILDERS['Clapper'] = clapper
ANCHORS['Clapper'] = ('hand',{})
BUILDERS['BrassJoint'] = brass_joint
ANCHORS['BrassJoint'] = ('hand',{})
BUILDERS['InkLine'] = ink_line
ANCHORS['InkLine'] = ('hand',{})


def mirror_mask():
    # 镜面只遮半边脸。中段向外鼓，边沿回扣，镜面后露出一圈铜胎。
    p=[MOVE(lathe([(0,-.024),(.094,-.019),(.125,-.007),(.135,0),(.128,.009),(.083,.018),(0,.024)],
                  26,'c5d3e6',S.METAL,axis='z',shade=[.24,.31,.46,.71,.96,1.04,1.08]),scale=(.91,1.84,1)),
       MOVE(circle(0,0,0,.13,.010,BRASS,n=28),scale=(.94,1.85,1.07))]
    for s in (-1,1): p += [pin((0,s*.241,.005),.019,HONEY,'z'),
         TUBE([(0,s*.231,0),(-.075,s*.149,-.06),(-.145,s*.031,-.105),(-.150,0,-.114)],.0095,LEATHER,S.FABRIC,6)]
    return MOVE(S.join(p),(-.098,.071,.292),yaw=-.35,pitch=-.51,roll=-.19)


def shadow():
    # F10 三片圆羽连成整掌，一对签子在手边交拢。对称两面都保留支点。
    p=[]
    for i,(slope,dx,dy,r) in enumerate([(-.12,.239,.381,.091),(.317,.265,.49,.085),(.937,.191,.563,.09)]):
        # 裁成圆端的扁木片形，尖根折到同一处。
        feather=barrel([(-.23,0),(-.2,.053),(-.09,.089),(.05,r),(.125,r),(.155,r*.92),
                        (.187,r*.7),(.204,r*.38),(.21,0)],0,12,'2c1b24',S.WOOD)
        p.append(MOVE(MOVE(feather,scale=(.15,1,1),yaw=pi/2),(dx,dy,.006*i),roll=slope))
    p.append(MOVE(lathe([(0,-.013),(.166,-.012),(.18,0),(.173,.009),(0,.010)],18,'251a22',S.WOOD,axis='z'),
                  (.172,.464,0),scale=(1,.76,1)))
    for x,start in [(.048,-.027),(.217,.027)]:
        a,b=(start,-.117,-.002),(x,.41,-.002)
        p.append(ROD(a,b,.011,'c38644',S.WOOD,7))
        p.append(pin((x,.375,.012),.016,BRASS,'z'))
        for y in (.08,.26):
            t=(y+.117)/.527
            p.append(circle(start*(1-t)+t*x,y,0,.012,.005,COPPER,'y',9))
    return S.join(p)


def door_armor():
    p=[lathe([(.242,-.212),(.288,-.216),(.296,-.202),(.287,-.066),(.268,.091),(.264,.165),
              (.256,.222),(.243,.222),(.238,.131),(.251,-.209)],26,'423033',S.FABRIC),
       circle(0,.222,0,.250,.014,'853926','y',22,S.FABRIC),
       lathe([(.262,.055),(.279,.062),(.281,.105),(.276,.150),(.263,.158)],26,'982b20',LACQUER,shade=[.5,.95,1.12,1.05,.6]),
       circle(0,.060,0,.279,.006,HONEY,'y',26),circle(0,.152,0,.274,.006,HONEY,'y',26),
       circle(0,-.193,0,.298,.011,'85412c','y',22,S.FABRIC)]
    # 腰甲沿周向排压板，肩瓦分左右。躯干不挂盾，留手持动画的活动范围。
    for j in range(14):
        a=j*tau/14
        shield=[box((0,-.097,.298),(.126,.21,.022),'482e2b',S.FABRIC,.008,pitch=-.135),
                box((0,-.167,.324),(.116,.059,.024),'5c3731',S.METAL,.005),
                pin((0,-.172,.337),.008,BRASS,'z',k=5)]
        p.append(MOVE(S.join(shield),yaw=a))
    for s in (-1,1):
        rows=[orbit(r,y,.66,2.47,10) for r,y in [(.239,.168),(.281,.171),(.346,.136),(.405,.063),(.398,.056)]]
        arc=[panel(rows,'982b20',LACQUER,[.65,.96,1.08,.85,.52],False),
             TUBE(rows[3],.009,HONEY,S.METAL,6),
             TUBE(rows[1],.007,COPPER,S.METAL,6)]
        for j in (2,5,8):
            arc.append(MOVE(pin((0,0,0),.024,BRASS,'z'),rows[2][j],yaw=.66+1.81*j/10,pitch=-.44))
        p.append(MOVE(S.join(arc),scale=(s,1,1)))
        p.append(ROD((s*.224,.103,0),(s*.288,.17,0),.025,LEATHER,S.FABRIC,7))
    for y,r in [(-.027,.315),(.067,.278)]:
        p.append(hoop(r,.03,.045,(0,y,0),LEATHER,'y',22,S.FABRIC))
        for angle in np.linspace(-1.01,1.01,7):
            p.append(MOVE(pin((0,y,r-.001),.014,BRASS,'z',k=6),yaw=angle))
    for a in (-.34,.34):
        curl=[(.022*(1-k/11)*cos(k*.75),.105+.022*(1-k/11)*sin(k*.75)) for k in range(12)]
        p.append(TUBE([(sin(a+x/.28)*.285,y,cos(a+x/.28)*.285) for x,y in curl],.0055,HONEY,S.METAL,5))
    # 官方胸插槽在身体中心后面 3 厘米。
    return MOVE(S.join(p),(0,0,.030),scale=(1.0,1,1.0))


def gate_shield():
    # 两扇门持握点同高，左手用相对 X 镜像版。半扇盾铰链朝外、门环朝中。
    p=[box((0,0,.102),(.338,.627,.056),WALNUT,S.WOOD,.016),
       box((0,0,.132),(.314,.607,.023),'9b3224',LACQUER,.011),
       TUBE([(-.124,.302,.15),(.124,.302,.15),(.157,.267,.15),(.157,-.267,.15),
             (.124,-.302,.15),(-.124,-.302,.15),(-.157,-.267,.15),(-.157,.267,.15)],.008,BRASS,S.METAL,6,True),
       TUBE([(0,.102,.088),(0,.096,.027),(0,.068,0),(0,-.068,0),(0,-.096,.027),(0,-.102,.088)],.017,CORD,S.WOOD,8)]
    for y in (.226,.081,-.079,-.221):
        for x in (-.087,0,.087):
            p.append(pin((x,y,.144),.025,BRASS,'z',k=9,depth=.79))
    for s in (-1,1):
        for z in (-1,1):
            p.append(TUBE([(z*x,s*y,.154) for x,y in [(.047,.302),(.073,.279),(.128,.279),(.13,.238),(.154,.21)]],.014,COPPER,S.METAL,6))
        p.append(box((.164,.191*s,.134),(.039,.079,.033),PATINA,S.METAL,.007))
        p.append(ROD((.183,.191*s-.047,.15),(.183,.191*s+.047,.15),.016,BRASS,sides=9))
    p += [pin((-.039,.046,.157),.072,PATINA,'z',k=16,depth=.73),
          pin((-.039,.046,.191),.061,BRASS,'z',k=15,depth=.64),
          circle(-.039,-.038,.216,.054,.013,BRASS,n=18),
          pin((-.039,.028,.229),.021,HONEY,'z',k=10)]
    for i in (-1,1):
        p.append(pin((-.039+i*.023,.064,.222),.012,IRON,'z',k=8))
        p.append(TUBE([(-.039+i*x,y,.217) for x,y in [(.008,.063),(.032,.087),(.049,.09),(.059,.078),(.055,.064)]],.009,HONEY,S.METAL,7))
    return S.join(p)


def drawers():
    # 4×4 小药柜。背包插槽位于身体内，背带穿过肩，柜口朝玩家后方。
    p=[box((0,0,0),(.413,.45,.206),'512a1b',S.WOOD,.017),
       box((0,.007,-.109),(.368,.371,.016),'231915',LACQUER,.004)]
    for i in range(4):
        for j in range(4):
            x,y=(i-1.5)*.09,(j-1.5)*.091+.005
            opened=i==1 and j==1
            z=-.141 if not opened else -.23
            c=('713820','813c24','6b341f')[(j+i)%3]
            if opened:
                for s in (-1,1):
                    p.append(box((x+s*.036,y-.005,-.17),(.008,.069,.101),c,S.WOOD,.002))
                p.append(box((x,y-.037,-.165),(.08,.006,.105),'42211a',S.WOOD))
            p.append(box((x,y,z+.012),(.084,.086,.027),c,S.WOOD,.005))
            p.append(MOVE(pin((x,y+.012,z),.009,HONEY,'z',k=5),scale=(1,1,-1),move=(0,0,z*2)))
            p.append(circle(x,y-.004,z-.006,.014,.0034,BRASS,n=8))
    for s in (-1,1):
        p += [box((s*.195,0,-.122),(.035,.44,.041),WALNUT,S.WOOD,.006),
              box((0,s*.206,-.117),(.38,.035,.04),WALNUT,S.WOOD,.006)]
        # 身体在匣子前面：后背在 +0.10，前胸在 +0.63。带子贴着半径 0.27 的躯干走。
        path=[(s*x,y,z) for x,y,z in [(.105,.205,-.02),(.112,.232,.07),(.176,.236,.155),(.254,.226,.262),(.274,.208,.36),
              (.250,.172,.476),(.178,.110,.578),(.125,.010,.628),(.150,-.085,.620),(.214,-.140,.545),(.283,-.162,.435),(.300,-.172,.33),
              (.272,-.180,.205),(.190,-.186,.10),(.110,-.192,.02)]]
        p.append(TUBE(path,.017,LEATHER,S.FABRIC,7))
        for k in (3,10): p.append(box(path[k],(.03,.052,.05),CORD,S.FABRIC,.006,yaw=s*.9))
        for y in (-.202,.202):
            p.append(box((s*.195,y,-.115),(.055,.057,.065),BRASS,S.METAL,.008))
            p.append(ROD((.201,y-.033,-.146),(.201,y+.033,-.146),.008,BRASS,sides=8))
    lid=[box((-.189,0,0),(.384,.39,.024),WOOD,S.WOOD,.013),
         box((-.190,0,.013),(.332,.329,.009),WALNUT,S.WOOD,.004),
         circle(-.19,0,.018,.081,.008,EDGE,n=16,kind=S.WOOD)]
    for s in (-1,1):
        lid.append(box((-.19,s*.155,.023),(.317,.014,.014),EDGE,S.WOOD))
        lid.append(box((-.19+s*.153,0,.023),(.014,.303,.014),EDGE,S.WOOD))
    p.append(MOVE(S.join(lid),(.201,0,-.15),yaw=-1.83))
    return MOVE(S.join(p),(0,.047,-.231))


BUILDERS['MirrorMask'] = mirror_mask
ANCHORS['MirrorMask'] = ('face',{})
BUILDERS['ShadowWing'] = shadow
ANCHORS['ShadowWing'] = ('hand',{})
BUILDERS['GateArmor'] = door_armor
ANCHORS['GateArmor'] = ('armor',{})
BUILDERS['GateShield'] = gate_shield
ANCHORS['GateShield'] = ('hand',{})
BUILDERS['HundredDrawers'] = drawers
ANCHORS['HundredDrawers'] = ('back',{})


def lantern_frame():
    # 灯身 13 片灯纸，骨架与两道滚箍，两只小轮同轴、两边留推动把手。
    p=[]
    pleats=[]
    gain=[]
    for i,t in enumerate(np.linspace(-1.09,1.09,14)):
        y,r=.318*sin(t),.296*cos(t)
        pleats += [(r,y),(r+.005,y+.005)]
        gain += [.62,1.12]
    p.append(lathe(pleats,22,'d43221',S.FABRIC,shade=gain))
    for s in (-1,1):
        p += [hoop(.169,.043,.051,(0,.30*s,0),BRASS,'y',18),
              circle(0,.313*s,0,.168,.007,PATINA,'y',18),
              circle(0,.285*s,0,.166,.007,HONEY,'y',18),
              ROD((0,.31*s,0),(0,.414*s,0),.057,BRASS,sides=10),
              ROD((0,.311*s,0),(0,.274*s,0),.158,PATINA,sides=14),
              circle(0,0,s*.047,.402,.027,'503737',n=36),
              circle(0,0,s*.071,.402,.006,COPPER,n=36)]
        for a in np.linspace(0,tau,13)[:-1]:
            x,y=.405*cos(a),.405*sin(a)
            if s>0:
                p.append(ROD((x,y,-.046),(x,y,.046),.018,PATINA,sides=7))
                p.append(pin((x,y,-.073),.014,BRASS,'z',-1,k=7))
        p += [box((.254*s,-.346,.0),(.047,.181,.046),COPPER,S.METAL,.004,roll=.27*s),
              MOVE(lathe([(.02,-.025),(.066,-.025),(.073,0),(.065,.025),(.02,.025),(.02,-.025)],14,IRON,axis='z'),
                   (.27*s,-.413,.0)),
              ROD((.27*s,-.413,-.036),(.27*s,-.413,.034),.019,BRASS,sides=9)]
        p.append(TUBE([(.384*s,0,.024),(.37*s,-.039,.213),(.26*s,-.108,.312),(.179*s,-.127,.375)],
                      .026,LEATHER,S.FABRIC,7))
    return MOVE(S.join(p),(0,.151,-.468))


def back_rack():
    p=[box((0,0,-.14),(.327,.3,.051),WALNUT,S.WOOD,.021)]
    for s in (-1,1):
        p += [box((0,.027*s,-.17),(.578,.053,.018),LEATHER,S.FABRIC,.006,roll=.51*s)]
    # 枪身在独立预制件上。以射线局部坐标摆皮扣；卸枪时背架可以随枪同时隐去。
    along=np.array([-.55,.83516,0.])
    base=np.array([.067,-.067,-.236])
    for z in (-.084,.128,.289):
        center=base+along*z
        collar=[hoop(.074,.011,.043,(0,0,0),LEATHER,'z',12,S.FABRIC),
                pin((0,-.074,0),.008,BRASS,'y',-1,k=6)]
        p.append(MOVE(MOVE(S.join(collar),pitch=-pi/2),center,roll=.582))
        p.append(ROD(center+[0,0,.059],center*[.72,.71,0]+[0,0,-.148],.021,LEATHER,S.FABRIC,7))
    for s in (-1,1):
        p += [box((.187*s,.068*s,-.164),(.132,.065,.041),CORD,S.FABRIC,.005),
              box((.181*s,.062*s,-.194),(.106,.067,.026),COPPER,S.METAL,.012,roll=.51),
              pin((.181*s,.058*s,-.206),.011,HONEY,'z',-1,k=7)]
    return S.join(p)


def string_board():
    # 线板三个小脸保留 A11 的真眼孔、扁喙、卷纹，减面后再缩小。
    half=face_half(15)
    face=S.join([half,MOVE(half,scale=(-1,1,1)),wood_mark(),
                 section([(.24,-.126,-.024,.116,.56),(.322,-.114,-.011,.172,1),(.392,-.073,-.056,.142,1.13)],
                         'c25729',S.WOOD,8),
                 pin((-.207,-.059,.211),.027,BRASS,'z',k=6),pin((.207,-.059,.211),.027,BRASS,'z',k=6)])
    p=[box((0,.0,.0),(.522,.064,.067),WOOD,S.WOOD,.015),
       box((0,.0,.003),(.083,.08,.076),EDGE,S.WOOD,.012),
       pin((0,0,.042),.023,HONEY,'z')]
    for i in (-1,0,1):
        x=.175*i
        y=-.454+.133*abs(i)+.023*i
        p += [MOVE(face,(x,y,0),scale=.26,yaw=i*.25,roll=-i*.06),
              ROD((x,.008,.01),(x,y+.034,.052),.0045,'322322',S.FABRIC,6),
              circle(x,0,0,.046,.008,'37231f','x',10,S.FABRIC),
              pin((x,y+.068,.041),.009,BRASS,'y',k=7)]
    return S.join(p)


def lantern_pole():
    # 提杆贴在背甲，弯到左肩外侧。钩尖从实测的百兽志灯头顶环里穿过。
    at=lambda t:np.array([.158-.441*t,-.252+1.154*t,-.103-.057*t])
    p=[ROD(at(0),at(1),.037,WOOD,S.WOOD,12,taper=.86),
       ROD((-.245,.89,-.16),(-.565,.89,-.16),.028,EDGE,S.WOOD,12,taper=.85),
       TUBE([(-.49,.895,-.16),(-.49,.84,-.145),(-.49,.805,-.102),(-.49,.775,-.104),
             (-.49,.772,-.215),(-.49,.809,-.211)],.011,BRASS,S.METAL,7)]
    for s in (0,.12,.37,.77,.965):
        p.append(ROD(at(s),at(s+.045),.045,COPPER if s in (0,.77) else CORD,S.FABRIC if s in (.12,.37) else S.METAL,12))
        p.append(ROD(at(s+.021),at(s+.028),.047,HONEY,S.METAL,12))
    for x in (-.537,-.492,-.303,-.264):
        p.append(ROD((x-.012,.89,-.16),(x+.012,.89,-.16),.034,CORD,S.FABRIC,10))
    for i,(x,y,z) in enumerate((at(.13),at(.382))):
        p += [ROD((x,y,z),(x,y,.031),.04,CORD,S.FABRIC,9),
              box((x,y,.002),(.141,.089,.073),LEATHER,S.FABRIC,.012,roll=.35),
              pin((x+.044,y+.016,-.036),.011,HONEY,'z',-1)]
    return S.join(p)


BUILDERS['LanternPole'] = lantern_pole
ANCHORS['LanternPole'] = ('back',{"hook":[-.49,.772,-.16]})
BUILDERS['LanternFrame'] = lantern_frame
ANCHORS['LanternFrame'] = ('back',{})
BUILDERS['BackRack'] = back_rack
ANCHORS['BackRack'] = ('back',{"grip":[0.067,-0.067,-0.236],"forward":[-0.55,0.83516,0],"up":[0.83516,0.55,0]})
BUILDERS['StringBoard'] = string_board
ANCHORS['StringBoard'] = ('hand',{})


def write(name,m):
    path=OUT/(name+'.geom')
    used,indices=np.unique(m.tri,return_inverse=True)
    m=S.Shape(m.pos[used],m.normal[used],m.tint[used],indices.reshape(-1,3),m.cls[used])
    data=np.c_[m.pos,m.normal,m.tint,m.cls].astype('<f4')
    tri=S.outward(m.pos,m.tri,m.normal).astype('<i4')
    assert np.isfinite(data).all()
    assert np.allclose(np.linalg.norm(m.normal,axis=1),1)
    assert m.cls.max()<28 and not np.ptp(m.cls[tri],axis=1).any()
    assert tri.min()>=0 and tri.max()<len(m.pos)
    a,b,c=data[tri,:3].transpose(1,0,2)
    face=np.cross(b-a,c-a)
    assert np.min(np.linalg.norm(face,axis=1))>1e-10,(name,'zero area')
    assert np.min(np.sum(face*data[tri,3:6].sum(axis=1),axis=1))>0,(name,'winding')
    payload=struct.pack('<II',len(data),tri.size)+data.tobytes()+tri.tobytes()
    path.write_bytes(payload)
    site,anchors=ANCHORS[name]
    report=dict(name=name,site=site,anchors=anchors,triangles=len(tri),vertices=len(data),
                layers=np.unique(m.cls).tolist(),low=m.pos.min(axis=0).round(6).tolist(),
                high=m.pos.max(axis=0).round(6).tolist(),sha256=hashlib.sha256(payload).hexdigest())
    print('GEAR_OK',name,len(data),len(tri),report['sha256'][:12])
    return report


if __name__=='__main__':
    import myriad_chief_wear as chiefs
    BUILDERS.update(chiefs.BUILDERS)
    ANCHORS.update(chiefs.ANCHORS)
    parser=argparse.ArgumentParser()
    parser.add_argument('--only',nargs='+')
    args=parser.parse_args()
    OUT.mkdir(parents=True,exist_ok=True)
    CHECK.mkdir(parents=True,exist_ok=True)
    rows=[write(name,BUILDERS[name]()) for name in (args.only or BUILDERS.keys())]
    target=CHECK/'single.json' if args.only else OUT/'catalog.json'
    target.write_bytes((json.dumps(rows,indent=2)+'\n').encode())
