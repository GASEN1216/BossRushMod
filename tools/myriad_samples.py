"""M02 三件样板造型检查。导出源网格，逐相机直接渲染。"""
import sys,json
from math import tan,pi
import numpy as np
import moonwatch_art4_shapes as S
from myriad_blockout import ROOT,rooms,build
from myriad_machine import drum
from myriad_rooms import sample
from myriad_studio import camera

OUT=ROOT/'Build/MyriadM02'
FOCUS={'smith':((-5.5,1.29,4.75),-18,24), 'shaft':((0,.37,-1.02),-31,31),'drum':((.17,3.91,-.22),-18,42)}
NAMES={'smith':'铁匠铺','shaft':'天井','drum':'大鼓'}

def check(model):
    assert 1<=len(model)<=6
    for k,m in model.items():
        assert np.isfinite(m.pos).all() and np.isfinite(m.normal).all()
        assert np.allclose(np.linalg.norm(m.normal,axis=1),1)
        assert m.tri.min()>=0 and m.tri.max()<len(m.pos)
        a,b,c=m.pos[m.tri].transpose(1,0,2)
        face=np.cross(b-a,c-a)
        assert np.all(np.linalg.norm(face,axis=1)>1.e-9),(k,'退化')
        assert m.cls.max()<28
        assert not np.ptp(m.cls[m.tri],axis=1).any()
    return {k:len(m.tri) for k,m in model.items()}

def clearance(m,key):
    if key=='drum':
        gear=m['drive']
        fixed=m['frame'];xyz=fixed.pos
        bound=gear.pos[:,1].min(),gear.pos[:,1].max()
        assert np.min(np.linalg.norm(gear.pos[:,[0,2]],axis=-1))>.264
        assert bound[0]>.103 and bound[1]<.33
        assert m['skin'].pos[:,1].min()>bound[1]
        return dict(y=bound,under=bound[0]-.103,over=.33-bound[1])
    v=m['structure'].pos
    assert abs(v[:,[0,2]]).max()<=12.0001
    cap=(m['structure'].cls==S.METAL)&(np.abs(v[:,1]-.024)<.00001)&(np.abs(v[:,[0,2]]).max(1)>=10)
    assert np.sum(cap)==4*24
    assert abs(v[(v[:,1]>0)&~cap][:,[0,2]]).max()<=11.5
    for i in [0,2]:
        select=(abs(v[:,2-i])<1.4999)&(abs(v[:,i])>9.2)&(v[:,1]>.01)&~cap
        assert v[select,1].min()>=3-1.e-5,(key,i,v[select,1].min())
    return dict(eave=float(abs(v[(v[:,1]>.01)&~cap][:,[0,2]]).max()-10),pitch=24)

def render(key,quick):
    name=NAMES[key]
    room=key!='drum'
    parts=sample(name) if room else drum()
    mesh=S.join(list(parts.values()))
    report={'parts':check(parts),'total':len(mesh.tri),'clearance':clearance(parts,key)}
    print(key,report,flush=True)
    assert report['total']<=(25000 if room else 20000)
    np.savez_compressed(OUT/(key+'.npz'),**{k+'_'+a:v for k,m in parts.items() for a,v in m._asdict().items()})
    (OUT/(key+'.json')).write_text(json.dumps(report,indent=2))
    aim,yaw,pitch=FOCUS[key]
    def shot(file,model,az,el,center,d,span,w=1080,h=810,ss=1):
        camera(model,OUT/f'{key}_{file}.png',az,el,center,d,span,w,h,room,ss)
    shot('overall',mesh,0 if room else -24,55 if room else 25,(0,0,0) if room else (0,2.27,0),45,24 if room else 7,900,720)
    if quick:return
    shot('game',mesh,0,55,(0,0,0) if room else (0,2.42,0),45,90*tan(pi/18),1440,810)
    shot('rear',mesh,149,36,(0,.3,0) if room else (0,2.34,0),42,24.8 if room else 7,1240,870)
    shot('detail',mesh,yaw,pitch,aim,3,3.65 if key!='shaft' else 4.35,1200,840,2)
    if room:
        # 南面做剖视，另留一张完整模型的游戏机位。
        tri=mesh.tri
        mid=mesh.pos[tri].mean(axis=1)
        cut=(mesh.pos[tri,1].max(axis=1)>1.1)&(mid[:,2]<-8.40)&(np.abs(mid[:,0])<9.22)
        shot('open',mesh._replace(tri=tri[~cut]),-16,53,(0,0,0),50,26,1360,1020,2)
        if key=='smith':
            shot('hammer',mesh,-18,36,(-3,1,1.8),3,2.43,960,650)
    else:shot('skin',mesh,-21,58,(0,2.67,0),15,6.7,1200,960)

if __name__=='__main__':
    OUT.mkdir(exist_ok=True,parents=True)
    for k in NAMES:
        if not (set(sys.argv[1:])&NAMES.keys()) or k in sys.argv:
            render(k,'--quick' in sys.argv)
