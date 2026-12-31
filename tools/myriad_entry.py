"""A04 基地纸门与首个落脚地。单位米，原点在门槛地面，-Z 朝玩家。"""
import json
import re
import struct
from math import pi,cos,sin
from pathlib import Path
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_blockout import Block,ROOT
from myriad_machine import box,lathe,torus,LACQUER,PAPER,INK,BLACK,RED,RUB,COPPER,BRASS
from myriad_papercuts import lantern
from myriad_rooms import floor,SLATE,TEA,BARK,BLOOD
from myriad_samples import check

OUT=ROOT/'Build/MyriadA04/input'

def door_arc(side,r,d,c,kind):
    # 弯木整段共用断面顶点。只有两端各自埋入门梃，中途不留斜切漏光缝。
    pos=[];normal=[];tri=[]
    steps,loops=26,7
    for i in range(steps+1):
        a=.098+(pi-.196)*i/steps
        x,y=side*sin(a),cos(a)
        for j in range(loops):
            t=2*pi*j/loops-pi/2
            pos.append(((r+d*cos(t))*x,1.716+(r+d*cos(t))*y,-.162+d*sin(t)))
            normal.append((cos(t)*x,cos(t)*y,sin(t)))
            if not i:continue
            left=i*loops+j
            right=i*loops+(j+1)%loops
            tri.extend(((left-loops,right-loops,right),(left-loops,right,left)))
    m=S.shape(pos,normal,W.tone(c),tri,kind)
    return m._replace(tri=S.outward(m.pos,m.tri,m.normal))

def knocker(side):
    # 铸青铜底盘、嵌亮铜缘，扣环下半的握持面磨得更亮。
    rows=[(0,0),(.084,.004),(.086,.015),(.077,.022),(.071,.022),(.064,.014),
          (.047,.018),(.039,.04),(.028,.052),(.018,.07),(.019,.089),(0,.092)]
    dyes=['462b24','4d3830','725636','cd9254','be8344','43332b',
          '374441','785839','ad7543','382c22','bd8548','d89952']
    base=W.lathe(rows,18,np.stack([W.tone(c) for c in dyes]),S.METAL)
    ring=torus(.08,.0145,'b1804d',sides=24,loops=8)
    polish=np.clip((.03-ring.pos[:,2])/.12,0,1)
    ring=ring._replace(tint=ring.tint*(.57+.74*polish[:,None]))
    return [S.place(base,(.124*side,1.246,-.225),pitch=-pi/2),
            S.place(ring,(.124*side,1.179,-.299),pitch=-1.49)]

def door():
    p=[]
    def block(x,y,z,w,h,d,c,kind=LACQUER,b=0):
        p.append(box((x,y,z),(w,h,d),c,kind,b))
    block(0,1.48,0,2.34,2.96,.07,INK)
    block(0,.068,-.143,2.52,.136,.36,SLATE,S.ROCK,.022)
    block(0,.156,-.154,2.19,.048,.234,COPPER,S.METAL,.009)
    # 透光缝和实木边框分别退台，灯芯藏在纸后。
    block(0,1.42,-.063,.113,2.53,.02,'ffd280',PAPER)
    for s in (-1,1):
        for y,h,w,d,t,c,k in [(.29,.34,.274,.32,-.15,SLATE,S.ROCK),(1.58,2.29,.179,.232,-.109,BARK,LACQUER),
                              (2.71,.12,.253,.31,-.15,RED,LACQUER),(.503,.057,.192,.252,-.12,BRASS,S.METAL)]:
            block(s*1.128,y,t,w,h,d,c,k,.012)
        block(s*1.127,1.58,-.235,.074,2.077,.017,BLOOD)
        x=.522*s
        block(x,1.763,-.083,1.006,1.843,.048,'ffcb86',PAPER)
        block(x,.55,-.106,1.004,.754,.097,BARK)
        block(x,.528,-.171,.794,.462,.037,'623325',S.WOOD,.014)
        for g in (1,-1):
            block(x+g*.46,1.413,-.156,.087,2.457,.118,TEA,LACQUER,.008)
            block(x+g*.371,.529,-.197,.015,.404,.013,COPPER,S.METAL)
        for y,h in ((.243,.109),(.817,.099),(2.578,.113)):
            block(x,y,-.159,1,h,.139,BLOOD,LACQUER,.011)
        for j in range(2):
            block(x,(.342,.72)[j],-.197,.749,.017,.017,COPPER,S.METAL)
        # 两扇共用一个圆窗。窗棂止于圆弧，留一整片纸映灯。
        for i in range(1,6):
            off=.17*i
            t=max(0,.59**2-off**2)**.5
            if not t:
                block(off*s,1.716,-.129,.029,1.754,.033,BLACK)
                continue
            for sign in (-1,1):
                length=.877-t
                block(off*s,1.716+sign*(t+length*.5),-.129,.029,length,.033,BLACK)
        for j in range(9):
            offset=(j-4)*.189
            t=max(.06,max(0,.59**2-offset**2)**.5)
            block(s*(.973+t)*.5,1.716+offset,-.132,.973-t,.033,.042,BLACK)
        for r,d,c,kind in ((.612,.036,TEA,LACQUER),(.553,.012,BRASS,S.METAL)):
            p.append(door_arc(s,r,d,c,kind))
        # 铜环门扣、双叶、檐斗和小灯。
        p.extend(knocker(s))
        p.append(S.place(lantern('common'),(s*1.112,2.061,-.394),scale=.488))
        block(s*1.113,2.55,-.236,.083,.094,.538,TEA,LACQUER,.012)
        for j in range(3):
            block(s*1.093,2.798+j*.089,-.177-j*.026,.28+j*.142,.089,.33+j*.073,
                  [BLACK,RED,BARK][j],LACQUER,.013)
    for y,w,d,c in [(2.71,2.25,.266,INK),(2.84,2.34,.285,BLOOD),(3.065,2.808,.518,BARK),(3.161,2.893,.564,INK)]:
        block(0,y,-d*.45,w,.11,d,c,LACQUER,.017)
    # 青瓦逐条层压，瓦当以黄铜点收尾。
    for i in range(-9,10):
        x=i*.15
        y=3.23+.054*(i/9)**4
        m=lathe([(.052,-.30),(.082,.235),(.073,.306),(.05,.314),(.002,.314)],8,'49434a',S.ROOFTILE)
        p.append(S.place(m,(x,y,-.255),pitch=-1.77))
        p.append(S.place(torus(.039,.009,COPPER,sides=8,loops=4),(x,y-.06,-.568),pitch=-1.77))
    return {'PaperDoor':S.join(p)}

def deck():
    p=[floor([Block('floor',0,0,20,20,.45)],np.random.default_rng(19031))]
    for side in range(4):
        q=[box((0,.18,9.802),(19.61,.36,.39),BLACK),
           box((0,1.02,9.802),(19.61,.143,.218),RED,LACQUER,.027)]
        for ix in range(-5,6):
            x=ix*1.96
            q += [box((x,.615,9.8),(.235,1.23,.235),BARK,LACQUER,.015),
                  box((x,1.234,9.8),(.268,.09,.268),COPPER,S.METAL,.019)]
            if ix%2==0:
                q.append(S.place(lantern('common'),(x,1.62,9.8),scale=.57))
        for x in np.linspace(-9.54,9.54,40):
            q.append(box((x,.657,9.8),(.061,.619,.071),TEA))
        p.append(S.place(S.join(q),yaw=side*pi/2))
    return {'Threshold':S.join(p)}

def mesh(model):
    stats=check(model)
    for k,m in model.items():
        data=np.c_[m.pos,m.normal,m.tint,m.cls].astype('<f4')
        tri=S.outward(m.pos,m.tri,m.normal)
        with (OUT/(k+'.geom')).open('wb') as f:
            f.write(struct.pack('<II',len(m.pos),tri.size))
            f.write(data.tobytes());f.write(tri.astype('<i4').tobytes())
        stats[k]={'tri':stats[k],'v':len(m.pos),'lo':m.pos.min(0).tolist(),'hi':m.pos.max(0).tolist(),
                  'layers':np.unique(m.cls).tolist()}
    return stats

def palette():
    import build_moonwatch_materials as M
    ring,fibre,crack=M.grain(271,.81)
    stain=M.band(214,5,14,(7,1))
    lacquer=M.pack(.03*ring+.018*fibre-.044*crack+.018*stain,.3*ring+.12*fibre-crack,.087,.078*stain-.11*crack,1.09)
    fibres=M.band(311,31,150,(.8,7))+.75*M.band(439,27,103,(5,1))
    body=M.band(34,5,33)
    paper=M.pack(.026*body+.028*fibres,.62*fibres+.14*body,.073,.017*fibres,1.1)
    for i,data in [(26,lacquer),(27,paper)]:
        (OUT/f'{i}.rgba').write_bytes(data.tobytes())
    src=(ROOT/'Moonwatch/MoonwatchSurface.cs').read_text(encoding='utf-8-sig')
    args=re.findall(r'new Kind\("[^"]+", ([^)]+)\)',src)
    table=[[float(x.strip().rstrip('f')) for x in row.split(',')] for row in args]
    assert [row[-1] for row in table]==list(range(26))
    table += [[.64,1,.67,.279,.24,.175,.47,.0,.08,.1,.12,26],[.59,1,.7,.078,.11,.0,.12,.0,.07,0,.05,27]]
    (OUT/'layers.dat').write_bytes(np.array(table,'<f4').tobytes())
    (OUT/'materials.txt').write_text(str(M.OUT.resolve()),encoding='utf8')

if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    palette()
    report={**mesh(door()),**mesh(deck())}
    (OUT.parent/'mesh.json').write_text(json.dumps(report,indent=2))
    print(report)
