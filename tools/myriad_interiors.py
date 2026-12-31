"""万间廊间家具。每件在局部坐标造型，最后将外接盒对准 M01 的掩体。"""
import math
from math import sin,cos,tau,pi
from functools import lru_cache
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_machine import box,lathe,torus,gear,LACQUER,PAPER,INK,BLACK,RED,RUB,IRON,COPPER,BRASS
from myriad_rooms import BARK,BLOOD,TEA,SLATE,BONE,TILE,RUSSET,forge,anvil,rack,lamp,furnish,wellhead
from myriad_blockout import Block,HALL,build

JADE='457875'
CELADON='98b8a2'
MILK='efd5a4'
CINNABAR='c23c26'
BLUE='32496d'
INDIGO='292741'
GOLD='efb957'
MOSS='637249'
PAL=[RED,BLUE,JADE,CINNABAR,MILK,INDIGO]
def rod(a,b,r,t,k=S.WOOD):
    return W.rod(a,b,r,t,k,6,False)

def tuck(m,b,yaw=0,flip=False):
    if yaw or flip:m=S.place(m,yaw=yaw,pitch=pi if flip else 0)
    lo,hi=m.pos.min(0),m.pos.max(0)
    mid=(hi+lo)/2
    scale=np.array((b.w,b.h,b.d))/(hi-lo)
    return S.place(m,np.array((b.x,b.y+b.h*.5,b.z))-mid*scale,scale)

def jar(radius,h,c,liquid=None,n=12):
    r=radius
    p=[lathe([(r*.57,0),(r*.92,h*.33),(r,h*.84),(r*.96,h*.94),(r,h),(r*.861,h),(r*.85,h*.78),(r*.47,.09*h),(.001,.09*h)],n,c,S.TILE)]
    p.append(S.place(torus(.975*r,.035*r,BRASS,sides=n,loops=4),(0,h*.94,0)))
    if liquid:p.append(lathe([(.855*r,.888*h),(.001,.889*h)],n,liquid,S.GLASS))
    return S.join(p)

def tabletop(w=3,d=1.5,h=1,planks=True):
    p=[]
    for x in (-1,1):
        for z in (-1,1):
            p += [box((x*(w*.5-.21),h*.46,z*(d*.5-.19)),(.142,h*.92,.142),TEA),
                  box((x*(w*.5-.21),h*.152,z*(d*.5-.19)),(.165,.082,.165),COPPER,S.METAL)]
    p += [box((0,h*.82,0),(w-.22,h*.19,d-.22),BARK),box((0,h-.08,0),(w,.16,d),RUSSET,S.WOOD,.025)]
    if planks:
        for off in (-d*.18,d*.18):p.append(box((0,h+.001,off),(w-.074,.003,.013),BARK))
    return p

def shelf(case,c,rng,opened=False):
    # 家具宽高为局部设计值。正面朝南，东西两排在放置时旋转。
    rows,cols={'drawer':(5,8),'cubby':(4,6),'hundred':(10,10),'rack':(4,5),'book':(4,6),'herb':(4,5)}[case]
    w,h=4.4,2.44
    p=[box((0,h*.5,.16),(w,h,.71),BARK,S.WOOD,.042)]
    for y in (.08,h):p.append(box((0,y,.07),(w+.24,.15,.95),c,LACQUER,.018))
    for s in (-1,1):p.append(box((s*2.16,h*.5,-.211),(.102,h,.157),c))
    dx,dy=4.18/cols,2.22/rows
    for j in range(rows):
        y=.165+dy*(j+.5)
        p.append(box((0,y-dy*.5,-.25),(w-.07,.045,.255),TEA,S.WOOD))
        for i in range(cols):
            x=dx*(i-(cols-1)*.5)
            if case in ('hundred','drawer'):
                out=opened and (3*i+j*11)%13==1
                z=-.28-(.255 if out else 0)
                p.append(box((x,y,z),(dx-.023,dy-.025,.143),[TEA,RUSSET,'73432d'][int(rng.integers(3))],S.WOOD))
                p.append(box((x,y,z-.096),(dx*.29,.043,.05),BRASS,S.METAL))
                if out:
                    p.append(box((x,y-dy*.36,z+.146),(dx-.063,.037,.344),BONE,S.WOOD))
                    for sign in (-1,1):p.append(box((x+sign*(dx*.5-.039),y,z+.14),(.038,dy*.71,.35),BARK))
            elif case=='book':
                for k in range(3):
                    bh=dy*rng.uniform(.57,.914)
                    xx=x+dx*(k-1)*.305
                    p.extend((box((xx,y-.5*dy+bh*.5,-.275),(dx*.27,bh,.25),rng.choice(PAL),S.FABRIC),
                              box((xx,y-.5*dy+bh*.71,-.402),(dx*.239,.049,.01),BONE,S.PAINT)))
            elif case=='herb':
                p.append(S.place(jar(.17,.38,[CELADON,'d9a063',BONE][(i+j)%3],n=7),(x,y-.22,-.325)))
            else:
                p.append(box((x,y-.05,-.27),(dx*.8,dy*.67,.32),BONE if i%2 else c,S.FABRIC))
                p.append(box((x,y,-.28),(.056,dy*.61,.39),BRASS,S.METAL))
    return S.join(p)

def writing(theme,rng):
    p=tabletop()
    cloth=theme=='artist'
    p.append(box((0,1.019,0),(1.68,.024,1.063),MILK,S.FABRIC))
    for s in [-1,1]:
        p.append(rod((s*.837,1.084,-.58),(s*.837,1.084,.58),.067,RED if cloth else BARK))
    if theme=='abacus':
        p.append(box((0,1.075,0),(1.73,.14,1.026),INK,b=.025))
        for i in range(10):
            x=(i-4.5)*.157
            p.append(rod((x,1.155,-.466),(x,1.155,.466),.015,BONE))
            for j in range(4):
                z=(j-1.5)*.151+(.141 if j>(i%3) else -.125)
                p.append(box((x,1.17,z),(.127,.093,.107),GOLD if j==3 else RUB,S.WOOD))
    elif cloth:
        for i in range(8):
            x=i*.15-.46
            p.append(rod((x,1.041,-.315),(x+.159,1.041,rng.uniform(-.06,.393)),.042,JADE if i%3 else BLUE,S.PAINT))
        p.append(S.place(lathe([(.115,0),(.001,.001)],12,CINNABAR,S.PAINT),(-.46,1.047,.26)))
    else:
        # 一角洇开的宿墨与纸上两道折痕，不模拟书写。
        for x in (-.43,.31):
            p.append(box((x,1.032,0),(.008,.0019,.977),'ccb690',S.FABRIC))
        for j in range(6):
            u=.109 if j==0 else rng.uniform(.012,.052)
            pos=(-.53+.206*sin(j*4),1.034+.0003*j,.23+.119*cos(j))
            p.append(S.place(lathe([(u,0),(.001,.0002)],9,'4c4141' if j else INK,S.PAINT),pos,scale=(1,1,.71)))
    p.append(S.place(jar(.169,.299,BLUE),(1.14,1,.24)))
    for j in range(4):
        p.append(rod((1.14,1.13,.24),(1.14+(j-1.5)*.115,1.61+.08*cos(j),.22+.15*sin(j)),.028,BONE))
    p.append(box((-1.123,1.09,-.11),(.321,.18,.443),INK,S.ROCK,.033))
    return S.join(p)

def gong(brass=True):
    p=[]
    for i in (-1,1):
        p+= [box((i*1.37,1.61,0),(.193,3.22,.24),BLOOD,b=.019),box((i*1.37,.215,0),(.579,.43,1.81),SLATE,S.ROCK,.04)]
        for sign in (-1,1):
            p.append(rod((i*1.37,.35,sign*.8),(i*1.37,1.32,0),.074,TEA))
    p+=[box((0,3.08,0),(3.342,.235,.32),INK,b=.044),rod((0,2.54,0),(0,3.12,0),.086,RED)]
    if brass:
        p.append(lathe([(1.086,.78),(1,.96),(.789,1.104),(.71,2.12),(.54,2.407),(.32,2.525),(.001,2.531)],20,'807044',S.METAL))
        for y,r in ((.831,1.062),(1.114,.784),(2.091,.71),(2.226,.66)):
            p.append(S.place(torus(r,.052,BRASS,sides=20,loops=4),(0,y,0)))
        for i in range(12):
            p.append(S.place(box((0,1.681,.74),(.114,.564,.107),COPPER,S.METAL),yaw=i*tau/12))
    else:
        p+= [S.place(lathe([(1,0),(1.137,.06),(.93,.145),(.38,.154),(.217,.281),(.001,.289)],20,BRASS), (0,1.65,0),pitch=-pi/2),
             S.place(torus(.914,.041,INK),(0,1.65,-.155),pitch=-pi/2)]
    return S.join(p)

def canopy(theme,rng):
    silk=theme=='silk'
    screen=theme=='screen'
    p=[]
    for s in (-1,1):
        p+=[box((s*1.93,1.237,0),(.115,2.474,.128),BARK),box((s*1.93,.074,0),(.374,.148,.786),COPPER,S.METAL)]
    p.append(box((0,2.4,0),(4.24,.12,.153),INK,b=.018))
    if screen:
        p.append(box((0,1.32,0),(3.82,1.966,.062),'ffd489',PAPER))
        for s in (-1,1):
            p.append(box((0,1.32+s*.951,-.046),(3.82,.092,.11),TEA))
        for i in (-1,1):
            p.append(S.place(lamp(1),(i*1.596,1.875,-.149),scale=.33))
    else:
        for i in range(20):
            x=.192*(i-9.5)
            h=1.94+.095*sin(i*.934)
            color=PAL[i//4] if silk else [RED,BLOOD,'b53720','8d2124'][i%4]
            z=.077*sin(i*1.81)
            p.append(box((x,2.281-h*.5,z),(.209,h,.073),color,S.FABRIC,.014))
            p.append(box((x,2.411-h,z-.031),(.206,.068,.036),BRASS,S.FABRIC))
    return S.join(p)

def stove(heat):
    p=[box((0,.49,0),(3.442,.984,2.762),BARK,S.BRICK,.113),box((0,1,0),(3.577,.146,2.922),'796052',S.ROCK,.041)]
    for x in (-.807,.807):
        p.append(box((x,.438,-1.365),(.968,.543,.14),INK))
        for j in range(5):
            p.append(box((x+(j-2)*.162,.36,-1.444),(.143,.28+.128*cos(j*1.57),.059),'ff8931' if heat else BLACK,PAPER if heat else S.WOOD))
        p.append(S.place(jar(.752,.537,IRON,'be7849' if heat else None),(x,1.06,0)))
        for s in (-1,1):p.append(rod((x,1.343,s*.63),(x,1.555,s*1.23),.056,TEA))
    return S.join(p)

def bed(chair=False):
    p=tabletop(3.2,1.96,.648,False)
    p.append(box((0,.744,0),(3.12,.216,1.924),BONE,S.FABRIC,.095))
    p.append(box((-.163,.886,0),(2.138,.22,1.967),BLUE,S.FABRIC,.096))
    p.append(box((.662,.936,0),(.51,.166,2.013),JADE,S.FABRIC,.072))
    p.append(box((1.245,.946,0),(.462,.276,1.465),'e8c9a3',S.FABRIC,.12))
    for z in (-.92,.92):p.append(box((1.55,1,z),(.124,1.58,.13),TEA))
    p.append(box((1.55,1.41,0),(.104,.367,1.9),RED))
    return S.join(p)

def boardgame(spill):
    p=tabletop(3,3,.88,False)
    p.append(box((0,.91,0),(2.727,.112,2.727),'db9953',S.WOOD,.039))
    for i in range(-5,6):
        for x in (True,False):
            w,d=(2.466,.019) if x else (.019,2.466)
            p.append(box((0 if x else i*.245,.972,i*.245 if x else 0),(w,.009,d),BARK,S.PAINT))
    if not spill:
        for j in range(33):
            x,z=divmod((j*29+10)%121,11)
            p.append(S.place(lathe([(.089,0),(.102,.044),(.078,.088),(.001,.096)],8,MILK if j%2 else INK,S.ROCK),(.245*(x-5),.98,.245*(z-5))))
    return S.join(p)

def loom():
    p=[]
    for z in (-1,1):
        for x in (-1,1):
            p.append(box((x*1.189,1,z*1.59),(.114,2,.128),TEA))
            p.append(rod((x*1.19,1.987,z*1.58),(x*1.19,.617,-z*1.58),.077,RUSSET))
        p.append(rod((-1.29,1.47+z*.46,z*1.53),(1.29,1.47+z*.46,z*1.53),.165,BARK))
    for j in range(26):
        x=(j-12.5)*.0833
        p.append(rod((x,1.141,-1.48),(x,2.086,1.51),.025,PAL[(j//4)%6],S.FABRIC))
    for j in range(5):
        p.append(box((0,1.065+.064*j,-1.533+j*.196),(2.24,.051,.224),[RED,BONE,JADE][j%3],S.FABRIC,pitch=-.305))
    return S.join(p)

def tea(served):
    p=tabletop(2.6,2.6,.77,False)
    p.append(box((0,.782,0),(1.91,.062,1.91),BLOOD))
    p.append(S.place(jar(.353,.447,JADE),(0,.817,0)))
    p.append(S.place(torus(.278,.046,BRASS),(.275,1.14,0),pitch=pi/2))
    p.append(rod((-.237,1.014,0),(-.673,1.303,0),.079,JADE,S.TILE))
    if served:
        for a in np.arange(4)*pi/2:
            p.append(S.place(jar(.132,.241,BONE,'9d4125',8),(.728*cos(a),.814,.728*sin(a))))
    return S.join(p)
def combat_rack(half):
    p=[box((0,.164,0),(4.14,.324,1.156),BARK,S.WOOD,.051)]
    for s in (-1,1):p.append(box((s*1.957,1.203,.218),(.181,2.406,.213),BLOOD))
    for y in [.61,1.565,2.25]:p.append(box((0,y,.213),(4.28,.138,.182),TEA))
    for j in range(3 if half else 7):
        x=(j-3)*.53
        p+=[box((x,.548,-.129),(.207,.633,.394),RUSSET,S.WOOD,.046),
            box((x,1.25,-.071),(.152,.86,.313),IRON,S.METAL,.028),
            rod((x,1.44,-.071),(x,2.36,-.071),.064,INK,S.METAL),
            box((x,.981,-.211),(.156,.111,.39),COPPER,S.METAL)]
    return S.join(p)

def gold():
    p=[box((0,.48,0),(3,.96,2),BARK,b=.068)]
    for j in range(3):
        for i in range(6-j):
            for k in range(2):
                p.append(box(((i+.5*j-2.5)*.466,1.08+j*.241,k-.5),(.439,.228,.9),GOLD if (i+k)%3 else BRASS,S.METAL,.064))
    return S.join(p)

def hung_cages(lifts):
    """穿竹笼。空笼门外翻，金丝笼搁杆上留一只青羽雀。"""
    w=3.8 if len(lifts)==2 else 1.78
    p=[]
    for s in (-1,1):
        x=(w*.5-.11)*s
        p.extend([box((x,.18,0),(.31,.36,1.04),SLATE,S.ROCK,.048),
                  rod((x,.35,0),(x,3.14,0),.076,TEA),
                  rod((x,.29,.41),(x,1,0),.053,RUSSET),rod((x,.29,-.41),(x,1,0),.053,RUSSET)])
    p.extend([rod((-w*.54,3.1,0),(w*.54,3.1,0),.092,BARK),
              rod((-w*.48,.49,0),(w*.48,.49,0),.055,RUSSET)])
    for j,h in enumerate(lifts):
        x=(j-.5)*1.62 if len(lifts)>1 else 0
        q=[lathe([(.402,0),(.464,.039),(.453,.112),(.001,.12)],16,'905533',S.WOOD),
           rod((-.42,.419,0),(.42,.419,0),.036,BONE)]
        for y,r in ((.07,.458),(.167,.437),(.826,.436),(1.035,.302)):
            q.append(S.place(torus(r,.026,BRASS,sides=16,loops=4),(0,y,0)))
        for i in range(16):
            a=tau*i/16
            foot=(.434*sin(a),.10,.434*cos(a))
            knee=(foot[0],.837,foot[2])
            if i not in (7,8,9):q.append(rod(foot,knee,.015,'deb872'))
            q+=[rod(knee,(.306*sin(a),1.04,.306*cos(a)),.016,BRASS),
                rod((.306*sin(a),1.04,.306*cos(a)),(0,1.174,0),.014,BRASS)]
        for offset in (0,.113,.227,.34):
            q.append(rod((-.233,.192,-.368-offset),(-.233,.747,-.368-offset),.018,BRASS))
        for y in (.19,.749):q.append(rod((-.233,y,-.368),(-.233,y,-.708),.021,BRASS))
        q.extend([S.place(torus(.091,.021,COPPER,sides=10,loops=4),(0,1.228,0),pitch=pi/2),
                  rod((0,1.29,0),(0,3.105-h,0),.016,INK)])
        if len(lifts)==1:
            q.extend([S.place(lathe([(.045,0),(.116,.093),(.09,.181),(.001,.204)],9,JADE,S.FABRIC),(.03,.45,0)),
                      S.place(lathe([(.048,0),(.09,.088),(.054,.14),(.001,.151)],8,BLUE,S.FABRIC),(.126,.568,0)),
                      rod((.164,.657,0),(.281,.641,0),.021,GOLD),rod((-.02,.53,0),(-.277,.42,0),.042,INDIGO)])
        p.append(S.place(S.join(q),(x,h,0)))
    return S.join(p)

def unoccupied(rng):
    p=tabletop(3.72,1.81,.55,False)
    p.extend([box((0,.628,0),(3.65,.219,1.776),'ebd6b7',S.FABRIC,.076),
              box((-.418,.805,0),(2.81,.197,1.793),'48656a',S.FABRIC,.066),
              box((.681,.893,0),(.618,.104,1.784),'c4ad89',S.FABRIC,.049)])
    for side in (-1,1):
        p.append(box((-.42,.73,side*.87),(2.718,.244,.079),BLUE,S.FABRIC,.036))
        for x in (-1.676,.815):
            p.append(box((x,.791,side*.893),(.274,.081,.055),CELADON,S.FABRIC,roll=.511*side))
        p.append(box((-.66,.907,side*.77),(2.17,.009,.032),GOLD,S.FABRIC))
        p.append(box((1.782,.943,side*.819),(.126,1.108,.131),TEA,b=.014))
    for x in (.4,.473,.885):
        p.append(box((x,.947,0),(.018,.005,1.713),RUSSET,S.FABRIC))
    p.extend([box((1.781,1.189,0),(.091,.347,1.611),TEA,b=.012),
              box((1.345,.879,0),(.549,.294,1.369),'d8c4a8',S.FABRIC,.135)])
    # 一层均匀薄灰，头枕是平整的，既不刻窝也不做睡痕。
    for _ in range(56):
        x=rng.uniform(1.218,1.472);z=rng.uniform(-.53,.53)
        p.append(box((x,1.028,z),(rng.uniform(.01,.045),.002,.016),rng.choice(['bcaf96','ada293','d8c7ae']),S.PAINT))
    return S.join(p)

def playhouse(index,packed,seed):
    from myriad_papercuts import cutout
    p=[box((0,.374,0),(4.94,.748,3.96),BLOOD,b=.038),
       box((0,.755,0),(5,.106,4),COPPER,S.METAL),
       box((0,.847,0),(4.973,.085,3.964),RUSSET,S.WOOD)]
    for i in range(8):
        x=(i-3.5)*.593
        p.extend([box((x,.392,-1.992),(.507,.474,.042),TEA),
                  box((x,.39,-2.02),(.215,.215,.04),COPPER,S.METAL,roll=pi/4)])
    for s in (-1,1):
        p+= [box((s*2.153,2.217,.54),(.199,2.726,.204),RED,b=.026),
             box((s*2.153,1.084,.54),(.292,.406,.281),INK),
             box((s*2.153,3.395,.54),(.677,.18,.365),RUSSET)]
    p.extend([box((0,3.58,.54),(4.923,.192,.341),BARK,b=.017),
              rod((-2.347,3.381,.416),(2.347,3.381,.416),.046,BRASS)])
    if packed:
        p.extend([rod((-2,3.191,.532),(2,3.191,.532),.157,BONE,S.FABRIC),
                  furnish('戏服箱',(2.21,.824,1.15),seed,(.4,.89,-.56))])
    else:
        p.append(box((0,2.167,.655),(4.163,2.435,.049),'ffcd83',PAPER))
        for s in (-1,1):
            token=['general','carpenter','drummer','slap'][index*2+int(s>0)]
            p.append(S.place(cutout('shadow_'+token),(s*.81,2.054,.609),scale=1.425))
            p.append(rod((s*.91,.9,.615),(s*.81,1.579,.615),.022,INK))
        for i in range(18):
            x=(i-8.5)*.225
            h=.213+.25*abs(sin(i*pi/6))
            p.append(box((x,3.383-h*.5,.436),(.229,h,.107),[BLOOD,RED,RUB][i%3],S.FABRIC,.019))
            p.append(box((x,3.366-h,.398),(.228,.052,.115),GOLD,S.FABRIC))
    for s in (-1,1):
        for j in range(6):
            dx=.066 if packed else .125
            x=s*(2.106-j*dx)
            z=.168+.078*sin(j*2.57)
            w=dx+.01
            fold=box((x,2.22,z),(w,2.356,.105),[BLOOD,'bb4024',RED,TEA][j%4],S.FABRIC,.016)
            v=fold.pos.copy()
            v[:,0]+=s*j*dx*np.maximum(0,1-abs(v[:,1]-1.97)/1.45)*.79
            p.append(S.settle(fold,v))
        p.extend([box((s*2.004,1.937,.177),(.41,.102,.329),BRASS,S.FABRIC),
                  rod((s*1.947,1.956,-.01),(s*1.839,1.469,-.121),.047,GOLD,S.FABRIC)])
    return S.join(p)

def mirror():
    p=[box((0,.209,0),(1.6,.418,1.18),BLOOD,b=.048)]
    for s in (-1,1):
        p.append(box((s*.694,1.656,0),(.113,2.519,.12),TEA,b=.025))
    p.extend([box((0,1.693,0),(1.293,2.266,.081),'8ea9ad',S.GLASS,.036),
              box((0,2.879,0),(1.69,.178,.187),COPPER,S.METAL,.029),
              box((-.044,1.802,-.043),(.139,1.839,.012),'bacdc7',S.GLASS,roll=-.39)])
    return S.join(p)

def corner(index):
    p=tabletop(3.5,1.43,.82,False)
    for j in range(4):
        x=(j-1.5)*.742
        p.append(box((x,.954,0),(.704,.27,1.266),BLACK if j!=index else RED,b=.028))
        if j==index:p.append(S.place(jar(.324,.4,BRASS,n=8),(x,1.113,0)))
    return S.join(p)


class WallFurnishing:
    """同一组零件用于网格与实体盒，桌腿和层板分开保留空隙。"""

    def __init__(self, x, z, turn):
        self.x, self.z, self.turn = x, z, turn
        self.meshes = []
        self.solids = []

    def place(self, mesh):
        return S.place(mesh, (self.x, 0, self.z), yaw=self.turn*pi/2)

    def piece(self, mesh):
        placed = self.place(mesh)
        low, high = placed.pos.min(0), placed.pos.max(0)
        x, _, z = (low+high)*.5
        w, h, d = high-low
        self.meshes.append(placed)
        self.solids.append(Block('detail', x, z, w, d, h, low[1]))

    def wood(self, at, size, stain=TEA, bevel=.01):
        self.piece(box(at, size, stain, S.WOOD, bevel))

    def metal(self, at, size, stain=BRASS):
        self.piece(box(at, size, stain, S.METAL))

    def vessel(self, x, y, z, radius, height, color, liquid=None):
        # 器物的外缘采用带足、腹和口沿的低面数轮廓，口内保留可见深度。
        r = radius
        shape = lathe([(.63*r, 0), (.86*r, .18*height), (r, .64*height), (.88*r, height),
                       (.75*r, height), (.73*r, .78*height), (0, .65*height)], 8, color, S.TILE)
        self.piece(S.place(shape, (x, y, z)))
        if liquid:
            fill = lathe([(.775*r, .795*height), (0, .795*height)], 8, liquid, S.PAINT)
            self.meshes.append(self.place(S.place(fill, (x, y, z))))

    def rest(self, width, depth, height, stain=TEA):
        for x in (-width*.42, width*.42):
            for z in (-depth*.37, depth*.37):
                self.wood((x, (height-.148)*.5, z), (.154, height-.148, .154), BARK)
        self.wood((0, height-.074, 0), (width, .148, depth), stain)
        self.wood((0, height*.39, depth*.37), (width*.84, .112, .146), BARK)

    def frame(self, width, depth, height, levels):
        for x in (-width*.465, width*.465):
            for z in (-depth*.42, depth*.42):
                self.wood((x, height*.5, z), (.107, height, .107), BARK)
        for y in levels:
            self.wood((0, y-.044, 0), (width, .088, depth), TEA)
            self.wood((0, y+.054, depth*.45), (width, .108, .072), RUSSET)

    def case(self, x, y, z, width, height, depth, stain=TEA):
        self.wood((x, y+height*.49, z), (width, height*.98, depth), stain, .023)
        self.wood((x, y+height*.96, z), (width+.022, height*.14, depth+.025), RUSSET, .014)
        for side in (-1, 1):
            self.metal((x+side*width*.335, y+height*.88, z-depth*.506),
                       (.11, .13, .027), COPPER)


def corner_furnishings(name):
    # 三处工作堆贴着有地板的屋边。缺口与拼缝不积料。
    index = ('西南', '东南', '西北', '东北').index(name[-2:])
    sx, sz = ((1, 1), (-1, 1), (1, -1), (-1, -1))[index]
    bench = WallFurnishing(-sx*4.5, -sz*8.78, 2 if sz > 0 else 0)
    bench.rest(2.72, 1.02, .92, RUSSET)
    bench.wood((0, 1.014, .188), (2.19, .188, .33), BONE, .018)
    if index == 0:
        # 长短尺臂贴着校直的木样。
        bench.wood((-.83, 1.136, -.074), (.137, .056, .79), BARK)
        bench.wood((-.33, 1.136, -.438), (1.15, .056, .065), BARK)
        for x in (-.84, -.051, .105):
            bench.metal((x, 1.166, -.437), (.037, .012, .046), COPPER)
        bench.wood((.83, 1.012, -.255), (.48, .184, .37), TEA)
    elif index == 1:
        # 夹具咬住长料，前侧露出待修齐的三只榫舌。
        for x in (-.447, .456):
            bench.wood((x, 1.22, .18), (.197, .42, .47), RUSSET)
            bench.metal((x, 1.427, .168), (.231, .056, .475), COPPER)
        for x in (-.22, .084, .326):
            bench.wood((x, 1.203, -.095), (.133, .19, .51), BONE)
    elif index == 2:
        # 配好尺寸的木楔收在有挡边的盒中。
        bench.wood((.419, .99, -.242), (.97, .14, .41), BARK)
        bench.wood((.419, 1.091, -.437), (.97, .127, .032), TEA, 0)
        for x in (.083, .305, .527, .749):
            bench.wood((x, 1.123, -.223), (.109, .127, .285), BONE)
        bench.wood((-.7, 1.184, .182), (.523, .152, .284), TEA)
    else:
        # 铜抱箍扣着露出榫肩的木梁。
        bench.wood((.29, 1.115, -.18), (1.32, .39, .39), TEA, .036)
        for x in (-.131, .667):
            bench.metal((x, 1.314, -.18), (.125, .033, .432), COPPER)
            bench.metal((x, 1.115, -.388), (.125, .39, .037), COPPER)
        bench.wood((-.65, 1.018, -.25), (.42, .197, .18), BONE)

    stock = WallFurnishing(-sx*8.86, sz*4.35, 3 if sx > 0 else 1)
    stock.frame(1.97, .81, 1.78, (.19, .83, 1.47))
    for level, stain in zip((.19, .83, 1.47), (BONE, RUSSET, TEA)):
        for x in (-.39, .35):
            stock.wood((x, level+.098, .036), (.65, .196, .467), stain)
    store = WallFurnishing(sx*8.88, -sz*4.58, 1 if sx > 0 else 3)
    store.case(0, 0, 0, 1.42, .56, .78, BARK)
    store.case((index-1.5)*.104, .577, .04, 1.01, .31, .61)
    return bench, stock, store


def drawer_furnishings():
    # 西北里间保留卷帘口和箱位。百斗柜正面与房心留作交锋。
    supplies = WallFurnishing(-8.83, -4.56, 3)
    supplies.frame(2.09, .85, 1.96, (.19, .87, 1.58))
    for y, colors in ((.19, (BONE, CELADON, RUSSET)),
                      (.87, (CELADON, BLUE, BONE)),
                      (1.58, (RUSSET, BONE, CELADON))):
        for i, color in enumerate(colors):
            supplies.vessel((i-1)*.58, y, .013, .204, .255+.027*i, color)

    counter = WallFurnishing(4.64, -8.78, 2)
    counter.rest(2.57, .96, .93, TEA)
    counter.vessel(-.7, .93, .066, .349, .222, BARK, 'b39c73')
    counter.wood((-.675, 1.072, .01), (.096, .143, .573), BONE, .034)
    counter.metal((.369, .99, .075), (.38, .12, .29), COPPER)
    counter.metal((.369, 1.244, .075), (.054, .399, .054), COPPER)
    counter.metal((.369, 1.451, .078), (.87, .043, .062))
    for x, height in ((.022, .163), (.716, .193)):
        counter.metal((x, 1.447-height*.5, .078), (.022, height, .026))
        counter.vessel(x, 1.405-height, .078, .132, .057, COPPER)

    shipping = WallFurnishing(8.83, 4.57, 1)
    shipping.case(-.45, 0, .017, .81, .46, .865, RUSSET)
    shipping.case(.544, 0, .017, .91, .46, .865, BARK)
    shipping.vessel(-.45, .474, -.027, .271, .519, CELADON)
    shipping.vessel(.548, .474, -.027, .295, .433, BLUE)
    return supplies, counter, shipping


def lodging_furnishings():
    # 西南床沿、推屏、门框和床前取退房单的位置留给原演出。
    wash = WallFurnishing(-8.83, -3.89, 3)
    wash.rest(1.68, .94, .85, TEA)
    wash.vessel(-.385, .85, .005, .346, .228, CELADON)
    wash.vessel(.43, .85, .174, .22, .393, BONE)
    wash.wood((.43, 1.252, .174), (.284, .064, .284), BARK, .029)

    linens = WallFurnishing(-4.68, 8.86, 0)
    linens.frame(2.42, .84, 1.67, (.19, .81, 1.42))
    linens.case(-.537, .19, .028, .87, .353, .666, BARK)
    linens.case(.492, .19, .016, .92, .359, .665, TEA)
    for level in (.81, 1.42):
        for x, stain in ((-.55, BLUE), (.48, BONE)):
            linens.meshes.append(linens.place(box((x, level+.115, .02), (.76, .23, .665),
                                                  stain, S.FABRIC, .044)))

    coffer = WallFurnishing(8.83, -4.4, 1)
    coffer.case(0, 0, .022, 1.87, .605, .87, BARK)
    coffer.wood((0, .669, .025), (1.82, .147, .87), TEA, .021)
    return wash, linens, coffer


@lru_cache(maxsize=6)
def wall_furnishings(name):
    if name.startswith('四角') and name != '四角院':
        return corner_furnishings(name)
    if name == '百斗房':
        return drawer_furnishings()
    if name == '矮门屋':
        return lodging_furnishings()
    return ()

def cell_wing(sign):
    """牢门的一扇。门扇靠铜环的一端朝内，两边滑入固定木匣。"""
    p=[]
    for z in (-.483,-.162,.162,.483):
        p.append(box((0,1.2,z),(.089,2.37,.082),IRON,S.METAL,.012))
    for y in (.097,1.035,2.311):
        p.append(box((0,y,0),(.141,.119,1.076),BLOOD,S.WOOD,.017))
        for z in (-.457,.457):
            p.append(box((.081,y,z),(.035,.05,.05),BRASS,S.METAL,.009))
    p.append(box((.068,1.079,-sign*.363),(.067,.242,.166),COPPER,S.METAL,.02))
    p.append(S.place(torus(.108,.019,GOLD,sides=12,loops=5),(.129,1.022,-sign*.363),roll=pi/2))
    return S.join(p)

def chai_cell(opened):
    # 复用空兽笼的木框、铁条比例。前脸朝东留 2.16 米净口，屋内看得见蹲在门边的阿柴。
    p=[]
    for sign in (-1,1):
        z=sign*2.385
        for y in (.112,2.562):
            p.append(box((0,y,z),(3.999,.193,.225),BARK,b=.016))
            p.append(box((.092,y+.061,z),(.26,.12,.232),COPPER,S.METAL,.016))
        for x in np.linspace(-1.84,1.84,13):
            p.append(box((x,1.335,z),(.094,2.39,.094),IRON,S.METAL))
        for x in (-1.885,1.885):
            p.append(box((x,1.406,z),(.225,2.81,.225),BARK,b=.019))
            for y in (.163,2.539):
                p.append(box((x,y,z),(.23,.131,.23),COPPER,S.METAL,.014))
        # 门匣内藏滑栅，匣面留上下包角和轨槽。
        for j in range(5):
            p.append(box((1.82,1.195,sign*(1.214+.248*j)),(.31,2.39,.243),
                         TEA if j%2 else BARK,b=.012))
        for y in (.156,1.032,2.285):
            p.append(box((1.827,y,sign*1.752),(.345,.101,1.34),IRON,S.METAL,.016))
            for z in (1.174,2.275):
                p.append(box((1.996,y,sign*z),(.008,.057,.057),BRASS,S.METAL))
        p.append(box((1.871,1.244,sign*1.132),(.244,2.486,.098),RUSSET,S.WOOD,.013))
        if not opened:
            p.append(S.place(cell_wing(sign),(1.841,0,sign*.54)))
    for z in np.linspace(-2.125,2.125,15):
        p.append(box((-1.886,1.336,z),(.101,2.513,.102),IRON,S.METAL))
    for x in (-1.883,1.82):
        p.append(box((x,2.635,0),(.219,.409,4.935),BARK,b=.022))
        p.append(box((x,2.469,0),(.234,.065,4.946),COPPER,S.METAL,.011))
    p.append(box((-1.881,.096,0),(.222,.184,4.834),BARK,b=.015))
    for z in (-1.679,0,1.679):
        p.append(box((0,2.743,z),(3.821,.137,.14),BARK,b=.01))
    return S.join(p)

def gate():
    p=[box((0,.18,0),(4.947,.36,.924),BLACK)]
    for x in np.linspace(-2.33,2.33,9):
        p.append(box((x,1.484,0),(.167,2.522,.207),TEA,b=.023))
    for y in (1.062,2.59):p.append(box((0,y,0),(5.112,.159,.381),BLOOD))
    for i in (-1,1):
        p.append(S.place(torus(.172,.034,GOLD,sides=12),(i*.62,1.047,-.219),pitch=-pi/2))
    return S.join(p)

def gallery():
    m=canopy('screen',None)
    p=[m]
    for i in range(3):
        col=[JADE,BLUE,INDIGO][i]
        for j in range(4):
            x=-1.54+j*.83+i*.163
            p.append(box((x,.728+.221*i,-.057-.014*i),(.637,.64+.262*cos(j*1.3+i),.016),col,S.PAINT,roll=.68))
    return S.join(p)

def shrine():
    # 去掉地台，保留原土地庙的瓦檐、木架和香炉。
    m=furnish('田边土地庙',(3,2.6,2),782,(0,0,0))
    tri=m.tri[m.pos[m.tri,1].max(axis=1)>.23]
    ix,faces=np.unique(tri,return_inverse=True)
    return S.shape(m.pos[ix],m.normal[ix],m.tint[ix],faces.reshape(-1,3),m.cls[ix])

def recipe(name,rng,state):
    def seq(*values):return values
    def cabinet(kind,color=RUSSET):return shelf(kind,color,rng,state)
    def ink():return writing('ink',rng)
    def cot():return bed()
    def tea_set():return tea(not state)
    def portrait():return canopy('screen',rng)
    def vat(i):return jar(.902,1.96,PAL[i%6],PAL[(i+1)%6])
    def stock():return cabinet('cubby',TEA)
    def paper():return cabinet('book',BLACK)
    def wall():return canopy('silk',rng)
    recipes={
      '炭房':lambda:seq('煤堆','煤球垛','柴火垛','竹篓摞'),
      '厨房':lambda:seq(stove(not state),'晒菜竹匾架','柴堆','菜筐摞'),
      '水房':lambda:seq(*(jar(1,1,CELADON if i%2 else BLUE,None if state else '65a5ae') for i in range(4)),'老石槽'),
      '兵器房':lambda:seq(combat_rack(state),combat_rack(False),'木工具箱','器材箱'),
      '账房':lambda:seq(stock(),paper(),stock(),writing('abacus',rng)),
      '药房':lambda:seq(cabinet('drawer'),cabinet('herb',JADE),ink(),'竹篓摞'),
      '花房':lambda:seq('花坛' if not state else '荒了的花坛','竹篱菜畦','灌木球','野花丛' if not state else '一丛蒿草','开花灌木' if not state else '杂灌丛'),
      '牢房':lambda:seq(chai_cell(state),'空兽笼','竹席','木箱'),
      '更房':lambda:seq(ink(),combat_rack(True),'木条长凳',gong(False)),
      '戏台':lambda:seq(playhouse(0,state,339),playhouse(1,state,986),'木条长凳','木条长凳'),
      '客栈':lambda:seq(stock(),tea_set(),tea_set(),'木条长凳'),
      '书房':lambda:seq(paper(),paper(),ink(),stock()),
      '画室':lambda:seq(writing('artist',rng),gallery(),gallery(),'竹篓摞'),
      '钟房':lambda:seq(gong(),gong(),'木条长凳','木工具箱'),
      '鸟房':lambda:seq(hung_cages([.94,1.577]),hung_cages([1.661,.85]),hung_cages([1.205]),'竹篓摞'),
      '卧房':lambda:seq(cot(),stock(),ink(),'戏服箱'),
      '织房':lambda:seq(loom(),loom(),wall(),stock()),
      '染房':lambda:seq(vat(1),vat(2),vat(5),wall(),wall()),
      '茶室':lambda:seq(tea_set(),'石桌石凳','石桌石凳',tea_set()),
      '棋室':lambda:seq(boardgame(state),'石桌石凳','竹椅一摞'),
      '木工房':lambda:seq('磨锯台','原木垛','板材垛','锯末堆'),
      '储物间':lambda:seq(stock(),'托盘摞',stock(),'麻袋垛'),
      '私塾':lambda:seq(*[ink() for _ in range(12)]),
      '照影房':lambda:seq(*[mirror() for _ in range(4)]),
      '影戏房':lambda:seq(*[portrait() for _ in range(4)]),
      '百斗房':lambda:seq(cabinet('hundred',RED),'木箱','木工具箱','戏服箱'),
      '倒屋':lambda:seq(ink(),tea_set()),
      '双门厅':lambda:seq(gate(),gate(),'石磨','圆木墩'),
      '背牢房':lambda:seq('空兽笼',gate()),
      '背库房':lambda:seq(gold(),gold(),'木箱'),
      '背神龛间':lambda:seq(shrine(),portrait(),portrait()),
      '横梁天井':lambda:seq('木条长凳','竹篱段'),
      '青灯屋':lambda:seq(ink(),cot(),paper()),
      '矮门屋':lambda:seq(unoccupied(rng),stock()),
      '假金库':lambda:seq(*(gold() for _ in range(4)))
    }
    if name.startswith('四角'):
        index=['西南','东南','西北','东北'].index(name[-2:])
        return seq(corner(index),corner(index))
    return recipes[name]()

def interior(room,blocks,seed,state=False):
    key,name,contents=room
    rng=np.random.default_rng(seed)
    furniture=recipe(name,rng,state)
    slots=[b for b in blocks if b.kind=='cover']
    assert len(slots)==len(furniture),(name,len(slots),len(furniture))
    p=[]
    for i,(b,geom) in enumerate(zip(slots,furniture)):
        if isinstance(geom,str):
            wide=b.w>=b.d
            # 棋室两种陈设共用侧桌。原局的末两子同落 (7, 7)，改取七子各占一处的残局。
            furniture_seed=1609 if name=='棋室' and geom=='石桌石凳' else seed+i
            geom=furnish(geom,(max(b.w,b.d),b.h,min(b.w,b.d)),furniture_seed,(0,0,0))
        turn=-pi/2 if b.d>b.w else 0
        if name=='照影房':turn=math.atan2(b.x,b.z)
        if name=='影戏房':turn=math.atan2(b.x,b.z)
        if name=='牢房' and i==0:
            p.append(S.place(geom,(b.x,0,b.z)))
            continue
        if name=='戏台' and i<2:
            p.append(S.place(geom,(b.x,0,b.z)))
            continue
        if name=='鸟房' and i<3:
            p.append(S.place(geom,(b.x,0,b.z),yaw=turn))
            continue
        if name=='倒屋':
            from dataclasses import replace
            p.append(box((b.x,3.624,0),(.307,.274,19.623),BARK,S.WOOD,.032))
            b=replace(b,y=3.52-min(b.h,1.472),h=min(b.h,1.472))
        p.append(tuck(geom,b,turn,name=='倒屋'))
    if name=='横梁天井':
        p += [wellhead(),box((0,3.275,2.5),(6,.45,.5),BARK,S.WOOD,.034)]
    if name=='棋室' and state:
        for j in range(33):
            a=j*2.33;r=rng.uniform(2.4,4.71)
            p.append(S.place(lathe([(.11,0),(.115,.043),(.089,.079),(.001,.084)],8,INK if j%2 else MILK,S.ROCK),(r*cos(a),.007,r*sin(a))))
    for detail in wall_furnishings(name):
        p.extend(detail.meshes)
    return S.join(p)
