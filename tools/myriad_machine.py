"""万间的机械。各部件保持局部坐标，转轴与固定架分开。"""
from math import cos,sin,pi,tau
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from moonwatch_art4_farm import board,ring as ring_mesh
from moonwatch_art4_nature import linear

LACQUER=26
PAPER=27
INK='231b24'
BLACK='34252b'
RED='993323'
RUB='c85532'
IRON='46454c'
COPPER='a9693a'
BRASS='d69c46'

def lathe(rows,n,c,kind=S.METAL,**kw):
    return W.lathe(rows,n,W.tone(c),kind,**kw)

def box(at,size,c,kind=LACQUER,b=0,**kw):
    if b:
        return W.box(*size,c,kind,at=at,b=b,floor=False,**kw)
    return W.chip(*size,c,kind,at=at,floor=False,**kw)

def ring(r,w,k,c,kind,n,axis):
    return ring_mesh(r,w,k,W.tone(c),kind,n,axis)

def torus(r,t,c,kind=S.METAL,sides=24,loops=6):
    return lathe([(r+t*cos(a),t*sin(a)) for a in np.linspace(0,tau,loops+1)],sides,c,kind)

def point(r,a,h):
    return (r*cos(a),h,r*sin(a))

def band(r1,r2,y,c,n=48):
    return lathe([(r2,y),(r1,y)],n,c,S.PAINT)

def ribbon(points,widths,c,y):
    p=np.array(points)
    tangent=np.gradient(p,axis=0)
    delta=S.unit(tangent[:,::-1]*[-1,1])*np.broadcast_to(widths,(len(p),))[:,None]*.5
    q=np.stack([p+delta,p-delta],axis=1).reshape(-1,2)
    pos=np.column_stack([q[:,0],np.full(len(q),y),q[:,1]])
    tri=np.array([(j,j+1,j+2) for j in range(len(q)-2)])
    nor=np.tile(S.UP,(len(q),1))
    return S.shape(pos,nor,linear(c),S.outward(pos,tri,nor),S.PAINT)

def skin_paint():
    # 鼓皮上的卷云绕中心三转，最外一圈四向回纹对应四方循环。
    p=[]
    for i,(a,b,c) in enumerate([(0,.39,'8e261f'),(.43,.47,'b54b34'),(1.52,1.55,'892e23'),
                                  (1.60,1.685,'9b3727'),(1.93,1.965,'9d4227'),(2.00,2.03,'7a402e')]):
        p.append(band(a,b,1.258+i*.0003,c,64))
    for j in range(3):
        a=j*tau/3
        for k in range(2):
            t=np.linspace(0,1,35)
            th=-t*2.98*pi+.5
            r=(.56-.53*t)*(1 if not k else .75)
            x=.926+r*np.cos(th)
            z=.08+r*np.sin(th)
            rot=a-k*.10
            pts=np.column_stack([x*cos(rot)-z*sin(rot),z*cos(rot)+x*sin(rot)])
            # 裁掉最内圈外的尾笔尖，让三条弧之间透出皮色。
            w=(.019+.127*(1-t)**.74)*(1 if not k else .36)
            p.append(ribbon(pts,w,'963323' if not k else 'b25735',1.263+.0008*(2*j+k)))
    for i in range(24):
        a=i*tau/24
        pts=[(r*cos(a+v),r*sin(a+v)) for r,v in [(1.72,0),(1.90,0),(1.90,.18),(1.73,.18),(1.73,.067),(1.805,.067),(1.805,.124)]]
        p.append(ribbon(pts,.042,'963826',1.260))
    return S.join(p)

def drum_body(seed):
    # 鼓钉与花纹绕圆周等距，跨种子不偏移。
    p=[]
    shell=lathe([(2.08,-1.14),(2.28,-.88),(2.41,-.42),(2.46,0),(2.41,.42),(2.28,.88),(2.08,1.14)],64,'a63122',LACQUER,
                 shade=[.55,.81,1.0,1.03,1.0,.82,.6])
    p.append(shell)
    for i in range(32):
        a=i*tau/32
        p.append(W.tube([point(r,a,y) for y,r in [(-.91,2.275),(-.42,2.412),(0,2.46),(.42,2.412),(.91,2.275)]],.014,'692122',LACQUER,4))
    for s in (-1,1):
        lid=lathe([(2.21,.92),(2.26,1.12),(2.21,1.219),(2.13,1.25),(1.95,1.25),(1.67,1.25),(.95,1.25),(.55,1.25),(0,1.25)],64,
                  'e3bd81',S.FABRIC,shade=[.43,.55,.73,.82,.97,1.06,1.02,.90,.64])
        # 以顶点坐标作轻微皮色深浅，接缝两侧同色。
        lid=W.tinted(lid,lambda v:1+.033*np.sin(v[:,0]*18+v[:,2]*29))
        p.append(S.place(lid,scale=(1,s,1)))
        p.append(S.place(ring(2.34,.105,.935,INK,S.METAL,48,'y'),(0,.91*s,0)))
        for y,r,c in [(.79,2.33,COPPER),(.51,2.405,'6d2521'),(.34,2.431,'ce6135')]:
            p.append(S.place(torus(r,.028,c,sides=48,loops=4),(0,s*y,0)))
        nail=lathe([(.056,-.025),(.067,.011),(.043,.043),(0,.057)],7,'c08755',S.METAL)
        for i in range(40):
            a=i*tau/40
            p.append(S.place(nail,point(2.144,a,1.237*s),scale=(1,s,1)))
            p.append(S.place(nail,point(2.331,a,.906*s),yaw=-a,roll=-pi/2))
    for i in range(4):
        a=i*tau/4
        esc=box((0,0,-2.45),(.46,.48,.08),INK,S.METAL,.04,roll=pi/4)
        loop=S.place(torus(.235,.051,'ab7546',sides=18),(0,-.22,-2.568),pitch=pi/2)
        knob=W.rod((0,.05,-2.43),(0,.05,-2.6),.115,'b27447',sides=10)
        p.append(S.place(S.join([esc,loop,knob]),yaw=a))
    p.append(skin_paint())
    return S.join(p)

def gear(radius,depth,n,c=BRASS):
    p=[ring(radius*.90,depth*.48,.76,c,S.METAL,2*n,'y'),
       ring(radius*.25,depth*.67,.46,c,S.METAL,16,'y')]
    for i in range(n):
        a=tau*i/n
        p.append(box(point(radius*.926,a,0),(radius*.149,depth,radius*2.34/n),c,S.METAL,yaw=-a))
    for i in range(8):
        a=tau*i/8
        p.append(box(point(radius*.459,a,0),(radius*.522,depth*.67,radius*.107),c,S.METAL,yaw=-a))
    return S.join(p)

def drum_stand():
    p=[]
    for s in (-1,1):
        x=s*1.72
        p += [box((x,.20,0),(.69,.4,4.35),BLACK,b=.085),box((x,.44,0),(.50,.18,4.08),RED,b=.05)]
        for t in (-1,1):
            p += [box((x,.23,t*1.93),(.78,.41,.48),IRON,S.METAL,.055),
                  box((x,.38,t*1.69),(.67,.12,.12),COPPER,S.METAL),
                  board((x,.46,t*1.77),(x,1.46+t*.44,t*.96),.38,.38,RED,LACQUER),
                  board((x,.46,t*.43),(x,1.40+t*.44,t*.99),.33,.33,BLACK,LACQUER),
                  box((x,1.42+t*.44,t*.985),(.64,.24,.54),INK,b=.05,pitch=-.39)]
        p += [box((0,.31,s*1.2),(3.41,.35,.34),RED,b=.034),
              box((0,.32,s*1.382),(3.4,.074,.036),RUB)]
        # 挂穗，随着鼓面朝下自然垂落。
        for i in range(3):
            u=x+(i-1)*.147
            p.append(W.rod((u,.56,-1.52),(u,.15,-1.6),.039,'b63420',S.FABRIC,taper=1.89))
        p.append(box((x,.58,-1.53),(.46,.12,.2),COPPER,S.METAL,.018))
    return S.join(p)

def guide(variant):
    # 所有导轨的内沿都留出半桥和门框，车板顶面 y=.08；柱心与抱杆判定共用 (2.28,10.61)。
    tint=[RED,INK,'285355'][variant]
    p=[box((5.63,-.05,10.55),(8.1,.19,.74),IRON,S.METAL),
       box((5.63,.05,10.55),(8.02,.06,.54),tint),
       box((5.63,.016,10.24),(8.1,.126,.121),BRASS,S.METAL),
       box((5.63,.016,10.86),(8.1,.126,.121),BRASS,S.METAL),
       W.rod((2.28,.072,10.61),(2.28,1.55,10.61),.079,BRASS,S.METAL,8,False),
       box((2.28,.152,10.61),(.252,.152,.252),BLACK),
       box((2.28,1.54,10.61),(.206,.117,.206),BRASS,S.METAL),
       box((2.28,.692,10.516),(.068,.087,.212),COPPER,S.METAL),
       box((2.28,.692,10.431),(.55,.061,.065),BRASS,S.METAL)]
    for j in range(4):
        angle=0 if variant==0 else (1 if variant==1 or j%2 else -1)*.49
        p.append(box((3.487+j*1.748,-.071,10.55),(.118,.223,.936),COPPER,S.METAL,yaw=angle))
    return S.join(p)

def turn_axle():
    p=[W.rod((-11.225,-.27,0),(11.225,-.27,0),.173,BRASS,S.METAL,12)]
    for s in (-1,1):
        for t,r,w,c in [(9.854,.259,.282,INK),(10.04,.243,.104,COPPER),
                        (10.25,.235,.118,BRASS),(10.953,.21,.114,COPPER),
                        (11.144,.238,.201,BRASS)]:
            p.append(W.rod((s*(t-w/2),-.27,0),(s*(t+w/2),-.27,0),r,c,S.METAL,12))
        for i in range(8):
            a=i*pi/4
            p.append(box((10.6*s,-.27+.174*cos(a),.174*sin(a)),(.554,.034,.063),COPPER,S.METAL,pitch=a))
    return S.join(p)

def drum_sling():
    # 下托在传动轮以下，四绳都在齿尖的回转半径之外。上梁留空，让鼓面朝南可见。
    p=[]
    for s in (-1,1):
        x=s*2.34
        p.extend([box((x,-.15,0),(.32,.30,5.17),BLACK),
                  box((0,-.29,x),(5.18,.26,.31),RED),
                  box((0,-.115,s*1.11),(4.53,.23,.29),RED),
                  box((0,-.115,s*1.26),(4.53,.065,.025),COPPER,S.METAL),
                  box((x,6.58,0),(.34,.33,5.45),BLACK),
                  box((0,6.82,x),(5.54,.29,.34),RED)])
        for t in (-1,1):
            z=t*2.34
            p.append(W.rod((x,.04,z),(x,6.46,z),.055,'885532',S.FABRIC,6,False))
            for y,d in [(-.04,1),(6.52,-1)]:
                p.append(S.place(torus(.143,.036,BRASS,sides=8,loops=4),(x,y,z),pitch=pi/2))
                p.append(W.rod((x,y+d*.095,z),(x,y+d*.355,z),.095,COPPER,S.METAL,6))
                p.append(W.rod((x,y+d*.28,z),(x,y+d*.33,z),.11,BRASS,S.METAL,6))
                p.append(box((x,y-.145*d,z),(.40,.28,.40),INK,S.METAL))
            p.append(box((2.55*s,-.29,z),(.14,.29,.34),BRASS,S.METAL))
            p.append(box((2.71*s,6.82,z),(.17,.32,.37),BRASS,S.METAL))
    return S.join(p)

def drum(seed=1227):
    return {'skin':S.place(drum_body(seed),(0,3.08,0),pitch=-.41),
            'frame':S.join([S.place(drum_stand(),(0,.4,0)),
                            lathe([(2.33,0),(2.36,.055),(2.34,.08),(2.10,.103)],48,INK,LACQUER),
                            lathe([(2.28,.33),(2.36,.368),(2.31,.40),(0,.40)],48,BLACK,LACQUER),
                            W.rod((0,.06,0),(0,.34,0),.264,IRON,sides=12)]),
            'drive':S.place(gear(2.88,.15,32),(0,.214,0))}
