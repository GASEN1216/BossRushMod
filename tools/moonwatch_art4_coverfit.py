"""望月川围挡和轿车。按原实心碰撞收外形，射孔和轮拱保留通道。"""
import numpy as np
from moonwatch_art4_wares import box, chip, tone
import moonwatch_art4_shapes as S

def fit_cover(job, original):
    _,kind,m,_,zone=job
    if zone not in ('铁皮营区围挡/铁皮营区围挡','小轿车/小轿车'):
        return original
    size = np.linalg.norm(m[:3, :3], axis=0)
    local = lambda p: (p - m[:3, 3]) @ np.linalg.inv(m[:3, :3] / size).T + [0, size[1] / 2, 0]
    rot=m[:3,:3]/size
    q=original._replace(pos=local(original.pos),normal=S.unit(original.normal@rot))
    if kind=='铁皮营区围挡':
        parts=[]
        x,y,z=size
        def metal(w,h,d,at,color,mat=S.PAINT,r=.006):
            # 柱脚、板边留倒角。压条只宽三厘米，铆钉和锈片不用再切八个角。
            if r <= .002:
                parts.append(chip(w, h, d, color, mat, at, floor=False))
            else:
                parts.append(box(w, h, d, color, mat, at, r, floor=False))
        base=np.percentile(q.tint,60,axis=0)
        rust=tone('743f26')
        # 原碰撞是两道横梁和七根立板。板间的 35 厘米射孔必须开出来。
        for side in [-1,1]:
            metal(.15,2,.28,(side*(x*.5-.08),1,0),base*.78,S.METAL,.012)
            metal(.21,.17,.28,(side*(x*.5-.105),.085,0),tone('7d7766'),S.CONCRETE,.015)
        metal(x-.31,.64,.088,(0,.36,0),base*.84)
        metal(x-.30,.16,.098,(0,1.69,0),base*1.16)
        for k in range(-3,4):
            cx=x*.14*k
            steel=base*(1+.09*np.cos(m[0,3]+2*k))
            metal(.204,.93,.160,(cx,1.145,0),steel)
            for side in [-1,1]:
                metal(.030,.93,.018,(cx-.065,1.145,side*.087),steel*1.2,S.METAL,.002)
                for h in [.755,1.53]:
                    parts.append(chip(.033,.033,.012,'71614c',S.RUST,(cx+.012,h,side*.085),floor=False))
        for k in range(-13,14):
            cx=k*(x-.54)/26
            for side in [-1,1]:
                metal(.034,.622,.018,(cx,.36,.053*side),base*(.72+.13*np.cos(k*.5)),S.PAINT,.002)
                if (k+1)%3==0:
                    h=.038+.08*(.5+.5*np.cos(k*7))
                    parts.append(chip(.018,h,.007,'804429',S.RUST,(cx,.05+h/2,.065*side),floor=False))
        for h in [.063,.652,1.742]:
            metal(x-.29,.046,.131,(0,h,0),rust if h<.1 else base*.78,S.METAL)
        q=S.join(parts)
    else:
        p=q.pos.copy()
        x,y,z=p.T.copy()
        # 两轮间的门槛向内折入底梁，不改轮胎。上沿另抬至原有实心碰撞的车窗高度。
        sill=np.clip((.61-y)/.19,0,1)
        tyre=np.minimum(np.hypot(x-1.40,y-.36),np.hypot(x+1.26,y-.36))
        p[:,2]*=1-.162*sill*np.clip((tyre-.34)/.056,0,1)
        # 车顶向前后延伸，降低车顶反光面，把原来过度倾斜的挡风玻璃扶正。
        top=np.clip((y-.942)/.555,0,1)
        p[:,0]+=top*np.interp(x,[-1.26,-.82,.14,.78],[-.35,-.45,.65,.47])
        p[:,2]*=1+.205*top
        p[:,1]-=top*.16
        a,b,c=p[q.tri].transpose(1,0,2)
        faces=S.unit(np.cross(b-a,c-a))
        pts=np.zeros_like(q.normal)
        for face in range(3):
            np.add.at(pts,q.tri[:,face],faces)
        q=q._replace(pos=p,normal=S.unit(np.where((np.linalg.norm(pts,axis=1)>.0001)[:,None],pts,q.normal)))
    return q._replace(pos=(q.pos-[0,size[1]/2,0])@rot.T+m[:3,3],normal=S.unit(q.normal@np.linalg.inv(rot)))
