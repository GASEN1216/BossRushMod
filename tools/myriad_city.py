"""檐廊、井廊和上下看得见的挑空。模型、实地承托、栏杆和寻路只读这一份尺寸。"""
from dataclasses import replace
from math import ceil, pi, hypot, atan2

import numpy as np
import moonwatch_art4_shapes as S
from myriad_blockout import Block, build
from myriad_machine import box, BRASS, COPPER, INK, IRON, PAPER
from myriad_rooms import BARK, BLOOD, RUSSET, TEA

WIDTH = dict(roof=5.6, hall=4.4, well=5.6)
# 屋号是布景编号，不是首次发牌的位置。开口按落地端和中庭分布，保留投箱角、屋内活动物和四向门。
# 端点用米，按 xmin,zmin,xmax,zmax。天桥、四角院与带井套件沿用各自的落桥、围栏和真实缺角。
COURTS = {
    # 檐门到天桥的四条大缺角在共用的桥轴左右接起来。每段留一侧可供绕行的深台。
    'roof00': [(-10,-10,-5.53,-3.86),(3.19,-10,10,-5.37),(4.99,3.07,10,10)],
    'roof01': [(-10,3.15,-3.31,10),(3.68,-10,10,-3.18)],
    'roof02': [(-10,-10,-5.29,-3.31),(3.37,-10,10,-3.13),(5.07,4.77,10,10)],
    'roof03': [(-10,4.57,-3.15,10),(3.42,-10,10,-4.49)],
    'roof04': [(-10,-10,-5.83,-3.07),(5.67,-10,10,-3.16)],
    'roof05': [(-10,3.09,-3.17,10),(3.17,-10,10,-3.09)],
    'roof06': [(-10,3.16,-6.36,10),(-10,-10,-6.12,-3.16),(6.82,-10,10,-3.16),(6.34,3.17,10,10)],
    'roof07': [(5.11,3.07,10,10),(-10,-10,-5.44,-3.07),(-10,3.33,-5.92,10)],
    'roof08': [(-10,3.09,-4.96,10),(5.21,3.09,10,10),(7.11,-10,10,-3.23)],
    'roof09': [(-10,-10,-6.47,-3.1),(6.4,-10,10,-3.1),(-10,3.1,-6.83,10)],
    'roof11': [(-10,3.21,-3.1,10),(3.35,-10,10,-3.21)],
    'hall01': [(1.85,-5.98,4.27,-1.85)],
    'hall02': [(1.86,1.8,6.58,4.43)],
    'hall03': [(1.83,1.79,6.55,5.97)],
    'hall05': [(1.78,-6.07,4.45,-1.85)],
    'hall11': [(-3.83,2.22,1.75,6.09)],
    'hall12': [(-6.35,-6.29,-1.66,-1.74)],
    'hall13': [(1.62,-2.44,5.14,.84)],
    'hall14': [(1.73,1.74,6.32,3.67),(-6.32,-3.67,-1.73,-1.74)],
    'hall15': [(1.68,-2.01,6.28,2.01)],
    'hall16': [(3.24,-10,10,-6.96)],
    'hall17': [(-10,6.52,-3.68,10),(6.86,-10,10,-3.12)],
    'hall21': [(-10,6.12,-4.16,10)],
    'hall28': [(4.14,1.39,7.29,4.76),(-7.29,-4.76,-4.14,-1.39)],
    'hall34': [(3.12,-10,10,-6.42)],
    'hall38': [(3.57,-10,10,-3.12)],
}


def intervals(lo, hi, removed):
    for a,b in sorted(removed):
        if a>lo+.0001:
            yield lo,min(a,hi)
        lo=max(lo,b)
        if lo>=hi:
            return
    if hi>lo+.0001:
        yield lo,hi


def slabs(courts):
    edges=sorted({-10,10,*[z for c in courts for z in c[1::2]]})
    columns={}
    for bottom,top in zip(edges,edges[1:]):
        for a,b in intervals(-10,10,((l,r) for l,z,r,t in courts if z<top and t>bottom)):
            column=columns.setdefault((a,b),[])
            if column and column[-1][1]==bottom:column[-1][1]=top
            else:column.append([bottom,top])
    for (a,b),column in columns.items():
        for z,t in column:
            yield Block('floor',(a+b)*.5,(z+t)*.5,b-a,t-z,.4,-.4)


def handrails(courts):
    for left,bottom,right,top in courts:
        a,b=max(-9.99,left-.182),min(9.99,right+.182)
        for z in (bottom-.091,top+.091):
            if abs(z)<10:yield Block('apron',(a+b)*.5,z,b-a,.182,1.012)
        for x in (left-.091,right+.091):
            if abs(x)<10:yield Block('apron',x,(bottom+top)*.5,.182,top-bottom,1.012)


def cutouts(key,i):
    # 外挑口将侧面瓦檐、栏杆和阻挡同时断开。沿门外朝向取左右正负号。
    result={}
    for left,bottom,right,top in COURTS.get(key,()):
        if (top,right,-bottom,-left)[i]!=10:continue
        a,b=((left,right),(-top,-bottom),(-right,-left),(bottom,top))[i]
        assert a*b>0
        result[1 if a>0 else -1]=sorted((abs(a),abs(b)))
    return result


def layout(room):
    key,name,_=room
    width=WIDTH.get(key[:4],3.)
    courts=COURTS.get(key)
    out=[]
    for b in build(room):
        if b.kind=='chest' and courts:
            # 檐门给路牌让出西南角。常规檐屋给檐道留整片天光，箱子仍按原角号取放。
            if key.startswith('roof'):
                if (b.z<0 if key=='roof08' else b.x*b.z<0):continue
                b=replace(b,x=3.91*np.sign(b.x))
            elif any(l<b.x<r and z<b.z<t for l,z,r,t in courts):
                assert b.x>0>b.z or (b.z>0>b.x and key in ('hall17','hall21'))
                continue
        if b.kind=='floor' and courts:
            assert b.w==20 and b.d==20
            out.extend(slabs(courts))
            out.extend(handrails(courts))
            continue
        if b.kind=='cover' and name=='天桥':
            b=replace(b,x=3.55*np.sign(b.x),z=5.128*np.sign(b.z))
        if b.kind=='cover' and key.startswith('well'):
            # 仓廊的机台、烘料架和放索绞盘保持可走边不变，把高低掩体与可见轮廓一起交付。
            if name=='轴库':b=replace(b,h=2.82 if b.x<0 else 1.77 if b.x>0 else 1.08)
            if name=='索库':b=replace(b,h=(1.07 if b.x>0 else 1.55)+(.58 if b.z>0 else -.24 if b.z< -2 else 0))
            if name=='钉库':b=replace(b,h=2.62 if b.x==0 else (1.8 if b.x*b.z>0 else 1.08))
            if name=='绞坊':b=replace(b,h=2.51 if b.x<0 else 1.32 if b.x>0 else 1.74)
            if name=='落井台':b=replace(b,h=1.11 if b.x>0 else 2.37)
        if b.kind=='wall':
            shift=(width-3)*.25
            if b.w>b.d:b=replace(b,x=b.x+np.sign(b.x)*shift,w=b.w-2*shift)
            else:b=replace(b,z=b.z+np.sign(b.z)*shift,d=b.d-2*shift)
            i=b.edge.bit_length()-1
            sign=np.sign((b.x,-b.z,-b.x,b.z)[i])
            cut=cutouts(key,i).get(sign)
            if cut:
                a,t=cut
                assert t==10 and a>width*.5
                b=Block('wall',sign*(a+width*.5)*.5,9.8,a-width*.5,.4,b.h).rotate(i)
        if b.kind in ('lintel','bridge'):
            b=replace(b,w=width) if b.edge in (1,4) else replace(b,d=width)
        out.append(b)
    return out


def opening(mesh,width):
    if width==3:return mesh
    v=mesh.pos.copy()
    x=v[:,0]
    v[:,0]=np.sign(x)*np.interp(abs(x),[0,1.5,9.8,20],[0,width*.5,9.8,20])
    return S.settle(mesh,v)


def cascade(span,deep,slope):
    # 暗层藏在栏底。高低两根立桩间挽一根斜梁，腰眼打入铜抱箍，立桩下端接横枋。
    x=span*.5-.31
    y=-deep
    leg=.84
    edge=BLOOD if slope>0 else '74422f'
    q=[box((0,y,0),(span-.164,.273,.286),BARK),
       box((0,y-.162,0),(span-.118,.068,.353),COPPER,S.METAL)]
    for sign in (-1,1):
        q.extend([box((sign*x,y*.5-.166,0),(.294,deep+.279,.279),edge),
                  box((sign*x,-.631,0),(.52,.384,.434),RUSSET),
                  box((sign*x,y+.267,0),(.386,.172,.341),COPPER,S.METAL),
                  box((sign*x,y-.247,0),(.361,.124,.349),TEA)])
    q.append(box((0,(y-leg)/2,0),(hypot(deep-leg,2*x),.247,.236),
                 TEA,roll=atan2(slope*(deep-leg),2*x)))
    # 下挑的纸灯格亮度逐渐归于暗部。空心下半部能看到真实走动的下一层。
    if span>4.39 and slope>0:
        for end in (-1,1):
            u=end*(x-.429)
            q.extend([box((u,-1.249,0),(.537,1.421,.109),'ab6535',PAPER),
                      box((u,-1.249,0),(.057,1.545,.162),BARK),
                      box((u,-1.963,0),(.718,.13,.179),INK)])
    return q


def balcony(blocks,key):
    # 栏端只在仍有地板的两侧交接。深挑台有斜撑，房内的短栏与矮窗同高。
    pieces=[]
    for b in blocks:
        if b.kind!='apron':continue
        length=max(b.w,b.d)
        along=b.w>b.d
        inside=length-.18
        n=ceil(inside/2.34)
        outside=max(abs(b.x)+b.w/2,abs(b.z)+b.d/2)>9.98
        motif=(int(key[-2:])+int(along))%3 if outside else 0
        p=[box((0,.913,0),(length,.123,.149),(BLOOD,'773c29','405657')[motif]),
           box((0,.315,0),(length,.077,.087),TEA if motif!=2 else IRON),
           box((0,-.173,0),(length,.371,.217),BARK),
           box((0,-.416,0),(length,.111,.266),RUSSET),
           box((0,.019,0),(length,.037,.206),COPPER,S.METAL)]
        if outside and length>=2.24:
            depth=4.1+.67*((int(key[-2:])+2*int(along))%4)
            p.extend(cascade(length,depth,1 if (b.x<0)==(b.z<0) else -1))
        for i in range(n+1):
            x=(i/n-.5)*inside
            if i<n:
                u=x+inside/(2*n)
                if motif==1:
                    p.append(box((u,.59,0),(.198,.198,.062),COPPER,S.METAL,roll=pi/4))
                    for s in (-1,1):p.append(box((u+s*.207,.59,0),(.062,.552,.088),TEA))
                elif motif==2:
                    for sign in (-1,1):
                        p.append(box((u+sign*.214,.589,0),(.047,.703,.058),RUSSET,roll=sign*.704))
                else:p.append(box((u,.579,0),(.044,.572,.051),BARK))
            if not along and (i==0 or i==n) and not outside:continue
            p.extend([box((x,.233,0),(.119,1.497,.118),RUSSET),
                      box((x,.979,0),(.174,.066,.17),BRASS if motif!=2 else COPPER,S.METAL)])
            if i>0 and i<n and not outside:
                p.extend([box((x,-.55,0),(.4,.237,.35),BLOOD),
                          box((x,-.773,0),(.172,.252,.189),TEA)])
        pieces.append(S.place(S.join(p),(b.x,0,b.z),yaw=0 if along else pi/2))
    return pieces


def gate_frame():
    # 关闭的路口与实栏同高。板芯不透，顶缘、铜箍与上下红枋可以从两面辨认。
    p=[box((0,.564,9.804),(5.6,1.118,.226),BARK)]
    for j in range(8):
        x=(j-3.5)*.694
        p.append(box((x,.612,9.804),(.624,.847,.257),TEA if j%2 else RUSSET))
    for y in (.145,1.086):
        p.append(box((0,y,9.8),(5.609,.213,.394),BLOOD))
    for x in (-2.636,0,2.636):
        p.append(box((x,.611,9.799),(.143,1.218,.373),COPPER,S.METAL))
    return S.join(p)


def bridge_surface(bridge,side):
    width=WIDTH[side]
    # 所有桥片沿原折页线收回，面宽和地碰相同。最外一片木缘宽度只给合榫留 6 毫米。
    m=S.place(bridge,scale=((width-.012)/2.98,1,1))
    colors=m.tint.copy()
    if side=='well':
        colors[m.cls==S.WOOD]*=[.56,.72,.8]
        colors[m.cls==S.METAL]*=[.74,.93,1.04]
    if side=='roof':colors[m.cls==S.WOOD]*=[.90,.87,.86]
    return m._replace(tint=colors)
