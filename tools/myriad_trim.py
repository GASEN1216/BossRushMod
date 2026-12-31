"""依据屋内用途区分窗格、地面、水迹和工作留下的痕迹，全部并回原网格。"""
from math import pi,sin,cos,tau
from functools import lru_cache
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from moonwatch_art4_nature import linear
from myriad_rooms import tile_rect as flat,box,BARK,TEA,BLOOD,SLATE,BONE,INK,COPPER,RUSSET,RED
from myriad_machine import PAPER,IRON,BRASS,lathe,torus,ribbon
from myriad_interiors import rod,JADE,CELADON,MILK,CINNABAR,BLUE,INDIGO,GOLD,MOSS,jar

# 同一栋楼的窗枋，格心变化跟着用途走。只描原有纸面，弹道和走位不变。
STYLES=[
    ('铁匠铺 炭房 厨房 兵器房 木工房 储物间', 'slat','db884a',(.76,.67,.67)),
    ('水房 染房 横梁天井 天井 照影房','ice','9cbeb2',(.63,.79,.86)),
    ('账房 药房 百斗房 书房 私塾 画室','square','f8d399',(.92,.89,.79)),
    ('花房 鸟房 织房 客栈 茶室 棋室','fan','edb476',(.95,.84,.74)),
    ('牢房 背牢房 倒屋 影戏房 双门厅 更房','bars','bc795b',(.55,.47,.50)),
    ('卧房 矮门屋 青灯屋','slat','edc497',(.79,.85,.82)),
    ('戏台 钟房 背库房 假金库 背神龛间','diamond','f4ad55',(.86,.61,.61))]
def style(name):
    return next(((f,c,t) for names,f,c,t in STYLES if name in names.split()),('diamond','e9aa70',(.76,.72,.65)))

def lattice(cx,key,c):
    p=[]
    def rail(x,y,w,h,angle=0):
        m=box((cx+x,y,9.8),(w,h,.205),TEA,roll=angle)
        if w==1.36 and angle==0:
            # 横档端面卡进两侧立挺内。
            m=m._replace(tri=m.tri[abs(m.normal[m.tri].mean(axis=1)[:,0])<.99])
        p.append(m)
    if key=='diamond':
        rail(0,1.96,.73,.73,pi/4)
        p.append(box((cx,1.96,9.8),(.588,.588,.252),c,PAPER,roll=pi/4))
    elif key=='square':
        for i in (-1,1):
            rail(.296*i,1.96,.062,1.08)
            rail(0,1.96+.216*i,1.37,.057)
        rail(0,1.96,.38,.39)
        p.append(box((cx,1.96,9.8),(.247,.254,.241),c,PAPER))
    elif key=='ice':
        for i in (-1,1):
            rail(.301*i,1.96,.052,1.214,.506*i)
            rail(.314*i,2.209,.051,.533,-.884*i)
            rail(.423*i,1.769,.06,.584,.99*i)
    elif key=='fan':
        for i in range(-2,3):
            a=i*.31
            rail(.543*sin(a),1.468+.474*cos(a),.058,1.031,-a)
        rail(0,1.635,.41,.094)
    elif key=='bars':
        for i in [-.42,-.14,.14,.42]:rail(i,1.966,.111,1.806)
    else:
        for i in range(3):rail(0,1.529+i*.171,1.36,.061)
        rail(0,2.203,.057,.59)
    return p

def worn(deck,name):
    tone=np.array(style(name)[2])
    tint=deck.tint.copy()
    tint[deck.cls==S.PLANKS]*=tone
    return deck._replace(tint=tint)

def mat(x,z,w,d,c,border,y=.013):
    p=[flat(x,y,z,w,d,c,S.FABRIC)]
    for sign in (-1,1):
        for off,a in ((.076,.062),(.162,.019)):
            p.extend([flat(x+sign*(w*.5-off),y+.001,z,a,d-2*off,border,S.FABRIC),
                      flat(x,y+.001,z+sign*(d*.5-off),w-2*off+.03,a,border,S.FABRIC)])
        for i in range(16):
            p.append(flat(x+(i-7.5)*w*.061,y,z+sign*(d*.5+.055),.045,.122,border,S.FABRIC))
    return p

def stone(x,z,n,k,wet,rng):
    p=[flat(x,.009,z,n*1.28,k*1.05,'393331',S.ROCK)]
    for i in range(n):
        for j in range(k):
            cx=x+(i-(n-1)*.5)*1.28
            cz=z+(j-(k-1)*.5)*1.05
            color=W.tone(rng.choice(['536060','51565c','535457','4d5353'] if wet else ['695448','665950','625047']),rng,.09)
            p.append(flat(cx,.011,cz,1.259,1.031,color,S.PAVING))
    return p

def spill(x,z,c,rng,w=1.6,d=1,wood=False):
    p=[]
    for i in range(17):
        r=1 if i==0 else rng.uniform(.042,.51)
        u,v=(0,0) if not i else rng.uniform(-1,1,2)
        # 泼洒痕沿原木纹或石纹渗开。外沿向衬底收色，避免整块玻璃镜面在灯下闪白。
        m=lathe([(1,0),(.001,.00001)],11,W.tone(c,rng,.124),S.PLANKS if wood else S.PAVING)
        rim=np.linalg.norm(m.pos[:,[0,2]],axis=1)>.5
        ground=linear('613e2f' if wood else '485055')
        m.tint[rim]=m.tint[rim]*.26+ground*.69
        t=m.pos.copy()
        t*=np.maximum(.66,1+.216*np.sin(5*np.arctan2(t[:,0],t[:,2])+.41*i))[:,None]
        p.append(S.place(S.settle(m,t),(x+w*u,.014+i*.00026,z+d*v),scale=(w*r,1,d*r)))
    return p

def flake(x,z,c,rng,n,r=1.7):
    p=[]
    for i in range(n):
        u,v=rng.normal(0,.51,2).clip(-1.2,1.2)*r
        a=rng.uniform(.052,.184)
        m=W.plate([(-a,0,0),(-.011,.006,.54*a),(a,0,0),(.014,0,-.38*a)],rng.choice(c),S.RUBBLE,up=S.UP)
        p.append(S.place(m,(x+u,.023+rng.random()*.005,z+v),yaw=rng.random()*tau))
    return p

def books(x,y,z,rng,count):
    p=[]
    for i in range(count):
        c=rng.choice([INDIGO,BLUE,'843623','4a5242'])
        q=[box((0,.068,0),(.713,.092,.56),BONE,S.FABRIC),
           box((-.341,.062,0),(.065,.124,.593),c,S.FABRIC),
           box((0,.119,0),(.754,.018,.598),c,S.FABRIC),
           box((.168,.132,.067),(.116,.01,.374),MILK,S.PAINT)]
        for j in range(4):q.append(box((-.327,.129,.177-.119*j),(.082,.013,.021),BONE,S.FABRIC))
        p.append(S.place(S.join(q),(x+.027*i,y+.124*i,z),yaw=rng.uniform(-.155,.213)))
    return p

def ledger(x,y,z,amount,rng):
    p=[flat(x,y+.004,z,amount,.924,MILK,S.FABRIC)]
    for s in (-1,1):p.append(rod((x+s*amount*.5,y+.091,z-.528),(x+s*amount*.5,y+.091,z+.528),.095,'c8a475',S.FABRIC))
    for i in range(1,4):
        cx=x-amount*.5+amount*.25*i
        p.append(flat(cx,y+.006,z,.012,.907,'ccb182',S.FABRIC))
    for sign in (-1,1):
        p.append(flat(x,y+.007,z+sign*.393,amount-.174,.018,RED,S.PAINT))
    p.append(flat(x-amount*.36,y+.009,z-.265,.139,.147,CINNABAR,S.PAINT))
    return p

def lamp_cord():
    # 下端系在灯顶，两股红绳结和铜扣随断绳倒下。所有顶点对齐 .24 米命中盒。
    p=[rod((0,0,0),(0,.349,0),.036,CINNABAR,S.FABRIC)]
    for sign in [-1,1]:
        p += [rod((0,.101,0),(sign*.081,.196,0),.024,RED,S.FABRIC),
              rod((sign*.081,.196,0),(0,.298,0),.024,CINNABAR,S.FABRIC)]
    for y in [.083,.309]:
        p.append(rod((0,y,0),(0,y+.033,0),.058,GOLD,S.METAL))
    p.append(box((0,.196,0),(.102,.102,.097),GOLD,S.METAL,roll=pi/4))
    return S.join(p)

def hanging_lamp():
    # 低沿 2.228 米。灯壳借两侧弓形铜提梁承重，中央红绳断开时灯还挂在梁上。
    p=[lathe([(.291,2.267),(.436,2.396),(.456,2.623),(.361,2.811),(.24,2.881)],12,'ffc36e',PAPER),
       lathe([(.001,2.228),(.29,2.228),(.321,2.29),(.273,2.298)],12,COPPER),
       lathe([(.384,2.801),(.404,2.841),(.228,2.923),(.199,2.957),(.001,2.957)],12,TEA),
       S.place(torus(.377,.023,BRASS,sides=12,loops=4),(0,2.829,0)),
       S.place(torus(.439,.017,RED,S.FABRIC,sides=12,loops=4),(0,2.407,0)),
       rod((0,3.305,0),(0,3.755,0),.038,RED,S.FABRIC),
       rod((0,3.48,0),(0,3.598,0),.047,GOLD,S.METAL),
       box((0,3.796,0),(.164,.272,.288),BRASS,S.METAL)]
    for j in range(6):
        a=j*tau/6
        points=[(r*cos(a),h,r*sin(a)) for r,h in [(.296,2.264),(.451,2.395),(.464,2.624),(.367,2.817)]]
        for u,v in zip(points,points[1:]):p.append(rod(u,v,.017,TEA))
    for s in [-1,1]:
        p.extend([rod((s*.223,2.873,0),(s*.223,3.813,0),.023,IRON,S.METAL),
                  rod((s*.223,3.024,0),(s*.223,3.143,0),.035,COPPER,S.METAL),
                  box((s*.223,3.818,0),(.071,.258,.269),COPPER,S.METAL)])
    return S.join(p)

def marks(name,blocks,rng,state):
    p=[]
    slots=[b for b in blocks if b.kind=='cover']
    if name=='水房':
        for x,z,n,k in [(-3.5,4.45,6,5),(4.8,-3.06,4,6),(-4.1,-3.9,5,4)]:
            p+=stone(x,z,n,k,True,rng)
        for x,z in [(-4.3,3.84),(4.1,-4.2),(-3,-3.15)]:p+=spill(x,z,'304349',rng,1.23,.77)
        for j in range(19):p.append(flat(-4.32+j*.253,.022,-2.318,.164,.281,IRON,S.METAL))
    if name=='铁匠铺':
        p+=stone(5.46,-3.41,3,4,True,rng)+spill(5.21,-3.2,'374141',rng,1.22,1.28)
        p+=flake(-2.92,1.974,['252328','777574','4d4543'],rng,68)
    if name=='炭房':
        for b in slots[:3]:
            p+=stone(b.x,b.z,round(b.w*.88)+1,int(b.d)+1,False,rng)
            p+=flake(b.x,b.z-.77,['292425','392c2b','51423b'],rng,68,2.23)
    if name=='厨房':
        p+=stone(-4.72,4.56,5,6,False,rng)+flake(3.1,-2.45,['737044','ac723d','a04c2b'],rng,33)
    if name=='药房':
        for j in range(5):
            x=-2.4+j*1.69
            p.append(S.place(jar(.592,.184,TEA,rng.choice([MOSS,'bb773c','d2b38b','885043'])),(x,2.5,6)))
            for _ in range(16):
                u,v=rng.uniform(-.339,.339,2)
                p.append(S.place(box((0,0,0),(.204,.037,.063),rng.choice([BONE,MOSS,RED]),S.FABRIC),(x+u,2.688,6+v),yaw=tau*rng.random()))
        p+=flake(-4.92,2.12,[MOSS,'aa754e',BONE],rng,39)
        if state:p+=flake(-4.877,-1.323,['b37442','885043',BONE],rng,47,.78)
    if name=='账房':
        p+=ledger(3.517,1.2,4,3.18,rng)+books(6.21,1.2,4,rng,3)+books(1.486,1.2,4,rng,2)
        p+=mat(-3.88,-3.816,5.52,3.47,'644037','ca9860')
    if name=='书房':
        for x in [-5,-2]:
            for z in [.61,1.811,4.077,5.516]:p+=books(x,2.7,z,rng,int(rng.integers(1,5)))
        p+=mat(4.109,-3.61,6.08,3.873,'af8250','573a2f')
        p+=books(4.629,1.2,4.79,rng,5)+books(5.448,1.2,3.808,rng,3)
    if name=='画室':
        p+=spill(-2.177,3.13,'222938',rng,.71,.49)+ledger(-5.566,.021,2.298,1.755,rng)
    if name in ['卧房','客栈','织房','矮门屋']:
        if name=='卧房':p+=mat(-4.212,3.37,5.571,6.834,'73413b','c39d64')
        if name=='客栈':
            p+=ledger(-6,1.4,2,1.487,rng)
            for z in (5,-4):p+=mat(5,z,4.359,3.771,'675443','cca066')
        if name=='织房':
            for i in range(6):p.append(rod((-5.73+i*.64,1.713,-4.517),(-5.73+i*.64,1.713,-3.529),.211,[RED,MILK,MOSS,JADE,BLUE,INDIGO][i],S.FABRIC))
        if name=='矮门屋':p+=mat(-4.165,-3.103,1.472,3.921,'997851','664c3e')
    if name=='染房':
        for b,c in zip(slots[:3],[JADE,CINNABAR,BLUE]):
            p+=spill(b.x,b.z-.41,c,rng,1.963,1.411,wood=True)
            for j in range(9):p+=spill(b.x+.06*j,b.z-.8-j*.173,c,rng,.092,.136,wood=True)[:2]
    if name=='花房':
        for b in slots:p+=flake(b.x,b.z,['d7924b','b96943','74402c'] if state else ['dc7c69','e4bc83','a2b87a'],rng,61,2.23)
    if name=='私塾':
        for b in slots:
            p+=mat(b.x,b.z-.876,1.435,.933,'a88554','665037')
    if name=='鸟房':
        for b in slots[:3]:p+=flake(b.x,b.z-.12,['bdb09a','70593d','528180'],rng,31,1.41)
    if name=='茶室':
        for b in slots:p+=mat(b.x,b.z,4.287,4.267,'746036','b99866')
    if name=='棋室':
        p+=mat(0,0,5.311,5.311,'42514a','bda56d')
    if name=='更房':
        p+=mat(-4,4.6,6.072,3.497,'66372c','a88356')
    if name=='木工房':
        p+=flake(-4,3.01,['ac8051','d29a5b','d9ac70'],rng,133,2.66)
    if name in ('背牢房','牢房'):
        for b in slots[:2]:p+=stone(b.x,b.z,int(b.w*.84)+1,int(b.d)+1,False,rng)
    if name in ('背神龛间','戏台','影戏房','双门厅','背库房','假金库'):
        p+=mat(0,0,3.138 if name!='影戏房' else 6.783,8.976,'572a29' if name!='影戏房' else '352634','c09256')
    if name=='钟房':
        for b in slots[:2]:p+=stone(b.x,b.z,4,5,False,rng)
    if name=='照影房':
        for b in slots:p+=mat(b.x,b.z,2.482,2.468,'2b3b47','9d905f')
    if name=='百斗房':
        p+=mat(-4.686,3.97,6.952,3.015,'5a2b28','cb9a4a')
    if name in ('兵器房','更房'):
        # 顶格的枪横着收，斜对角露出枪托与枪管。少的半架不另放武器。
        for i,b in enumerate(slots[:2]):
            if b.d<b.w:continue
            p.append(box((b.x,b.h-.042,b.z),(b.w,.093,b.d),BARK,S.WOOD))
            for j in range(2):
                if state and not i and j:continue
                x,z=b.x,b.z+(j-.5)*b.d*.474
                y=b.h
                for hand in (-1,1):
                    px=x+hand*.181
                    p.extend([box((px,y+.089,z-.797),(.235,.164,.738),'986140',S.WOOD,.029),
                              box((px,y+.12,z-.156),(.197,.181,.758),IRON,S.METAL,.029),
                              rod((px,y+.137,z+.18),(px,y+.137,z+1.259),.063,INK,S.METAL),
                              box((px,y+.24,z+.03),(.218,.101,.28),COPPER,S.METAL)])
        if name=='更房':
            for j in range(3):
                x=-5.87+j*.422
                p.append(rod((x,1.314,4.371),(x+.241,1.314,5.683),.095,'a24d28' if j else BONE))
                p.append(S.place(torus(.147,.026,BRASS,sides=10),(x+.233,1.344,5.642)))
            p+=mat(-4.787,-4,3.238,3.416,'41373e','a56d3d')
        else:
            p+=mat(0,-4.993,9.196,2.694,'3a343c','aa7b45')
    if name=='百斗房':
        # 柜冠的一百格榫眼和下方抽屉一一相对。药撒在其中三只浅碟内。
        for i in range(10):
            for j in range(10):
                x,z=-7.8+i*.49,4.063+j*.117
                p.append(flat(x,3.153,z,.389,.084,'512525' if j!=i else 'ad7946',S.WOOD))
        for j in range(3):
            x=-6.98+j*1.437
            p.append(S.place(jar(.493,.178,BRASS,('b7894f','912e23','cebe9c')[j]),(x,3.154,4.615)))
    if name=='青灯屋':
        p+=mat(0,0,2.966,12.82,'315551','b89f6d')
        for z in [-5.211,5.211]:
            p.append(S.place(torus(.629,.021,BRASS,sides=18,loops=4),(0,.031,z)))
    if name=='背神龛间':
        for i in [-1,1]:
            for j in range(3):
                x=i*(1.439+j*.226)
                p.append(rod((x,.022,2.72),(x,.921-j*.129,2.72),.076,RED,S.FABRIC))
                p.append(rod((x,.907-j*.129,2.72),(x,1.035-j*.129,2.72),.041,GOLD,PAPER))
    if name=='倒屋':
        p.append(box((0,3.815,0),(19.591,.218,.251),BARK))
        lamp=hanging_lamp()
        for x in [-2.664,2.664]:p.append(S.place(lamp,(x,0,0)))
    if name.startswith('四角'):
        sx,sz={'西南':(1,1),'东南':(-1,1),'西北':(1,-1),'东北':(-1,-1)}[name[-2:]]
        # 四段铜嵌条在缺角处相接，尖端始终指向缺口。
        for i in range(3):
            n=5.764-i*.203
            for w,d in ((3.921,.052),(.052,3.921)):
                p.append(flat(sx*(n+w*.5),.014,sz*(n+d*.5),w,d,'bb8146',S.METAL))
    return p
