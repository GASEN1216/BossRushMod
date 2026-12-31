"""万间作者预览。直接光栅化望月川 Shape，检查几何和顶点色，不代表 Unity 最终着色。"""
from pathlib import Path
import math
import numpy as np
from numba import njit
from PIL import Image



@njit(cache=True)
def raster(p, triangles, colors, w, h):
    zbuf = np.full((h, w), -1.e8)
    rgb = np.zeros((h, w, 3), np.float32)
    for i, j, k in triangles:
        ax, ay, az = p[i]
        bx, by, bz = p[j]
        cx, cy, cz = p[k]
        det = (bx-ax)*(cy-ay)-(by-ay)*(cx-ax)
        if abs(det) < 1.e-7:
            continue
        for y in range(max(0, math.ceil(min(ay,by,cy))), min(h, 1+math.floor(max(ay,by,cy)))):
            for x in range(max(0, math.ceil(min(ax,bx,cx))), min(w, 1+math.floor(max(ax,bx,cx)))):
                u = ((x-ax)*(cy-ay)-(y-ay)*(cx-ax)) / det
                v = ((y-ay)*(bx-ax)-(x-ax)*(by-ay)) / det
                t = 1 - u - v
                if min(t,u,v) < -.000001:
                    continue
                z = az*t + bz*u + cz*v
                if z > zbuf[y,x]:
                    zbuf[y,x] = z
                    for c in range(3):
                        rgb[y,x,c] = colors[i,c]*t+colors[j,c]*u+colors[k,c]*v
    return rgb,zbuf


def draw(mesh, path, width=480, height=400, yaw=-32, pitch=32, aim=None, span=None, ss=2, bg=(48,47,52), arm=None):
    """相机朝 +z，y 向上。span 是竖直方向米数。arm 非空时用真实透视。"""
    w,h=width*ss,height*ss
    a,b=map(math.radians,(yaw,pitch))
    right=np.array([math.cos(a),0,-math.sin(a)])
    toward=np.array([-math.sin(a)*math.cos(b),math.sin(b),-math.cos(a)*math.cos(b)])
    axes=np.stack([right,np.cross(toward,right),toward],axis=1)
    pos=(mesh.pos-(np.zeros(3) if aim is None else aim)) @ axes
    if arm is not None:
        if np.max(pos[:,2])>=arm:
            raise ValueError("相机在模型内部")
        pos[:,:2]*=(arm/(arm-pos[:,2]))[:,None]
    if aim is None:
        pos[:,:2]-=(pos[:,:2].min(0)+pos[:,:2].max(0))/2
    size=np.ptp(pos,axis=0)
    scale=h/span if span else .85*min(w/max(.001,size[0]),h/max(.001,size[1]))
    pos[:,:2]=pos[:,:2]*scale+[w/2,h/2]
    key=np.clip(mesh.normal@np.array([-.38,.82,-.43]),0,1)
    rim=np.clip(mesh.normal@np.array([.64,.16,.75]),0,1)
    light=np.array([.44,.46,.53])+key[:,None]*[1.14,.99,.83]+rim[:,None]*[.32,.37,.48]
    colors=np.where((mesh.cls==27)[:,None],mesh.tint*1.6,mesh.tint*light)
    rgb,z=raster(pos,mesh.tri,colors,w,h)
    mask=z>-1e7
    if not mask.any():
        raise ValueError(f"模型不可见 {path}")
    # 在局部深度断层补接触阴影，背面预览仍使用同一光源。
    shade=np.ones((h,w),np.float32)
    for step in (ss*2,ss*6,ss*17):
        for dim in (0,1):
            for sign in (-1,1):
                d=(np.roll(z,step*sign,axis=dim)-z)*scale/step
                shade-=.087*np.clip(d-.18,0,1)*np.clip(3.5-d*.27,0,1)
    rgb*=shade[:,:,None]
    bgv=(np.array(bg)/255.)**2.2
    rgb[~mask]=bgv
    if ss>1:
        rgb=rgb.reshape(height,ss,width,ss,3).mean((1,3))
    out=Image.fromarray((np.clip(rgb,0,1)**(1/2.2)*255+.5).astype('uint8'))
    dest=Path(path)
    dest.parent.mkdir(parents=True,exist_ok=True)
    out.save(dest)
    return float(mask.mean())
