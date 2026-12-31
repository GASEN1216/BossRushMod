"""万间离线审模。三角网格实时投影、灯光与阴影，渲染结果仅供样板造型检查。"""
from pathlib import Path
import math
from math import sin,cos,pi
import numpy as np
from PIL import Image
from numba import njit
from scipy.ndimage import gaussian_filter
import moonwatch_art4_shapes as S
from myriad_preview import raster

def basis(yaw,pitch):
    a,b=map(math.radians,(yaw,pitch))
    right=np.array([cos(a),0,-sin(a)])
    eye=np.array([-sin(a)*cos(b),sin(b),-cos(a)*cos(b)])
    return np.stack((right,np.cross(eye,right),eye),axis=1)

@njit(cache=True)
def shadows(z,sm,inv,light,scale,arm,aim,focus,ratio):
    # 从相机空间还原每个可见采样点，按灯光空间深度查遮挡。
    h,w=z.shape
    f=sm.shape[0]*.5
    buf=np.zeros_like(z)
    for y in range(h):
        for x in range(w):
            d=z[y,x]
            if d<-1.e6:continue
            a=(1-d/arm)/scale
            u=(x-w/2)*a
            v=(y-h/2)*a
            xx=u*inv[0,0]+v*inv[0,1]+d*inv[0,2]+aim[0]-focus[0]
            yy=u*inv[1,0]+v*inv[1,1]+d*inv[1,2]+aim[1]-focus[1]
            zz=u*inv[2,0]+v*inv[2,1]+d*inv[2,2]+aim[2]-focus[2]
            i=round(f+(xx*light[0,0]+yy*light[1,0]+zz*light[2,0])*ratio)
            j=round(f+(xx*light[0,1]+yy*light[1,1]+zz*light[2,1])*ratio)
            depth=xx*light[0,2]+yy*light[1,2]+zz*light[2,2]
            if i<2 or j<2 or i>=2*f-2 or j>=2*f-2:continue
            for b in range(-1,2):
                for c in range(-1,2):
                    if sm[j+b,i+c]>depth+.033:buf[y,x]+=1/9
            grain=sin(zz*96+1.7*sin(xx*1.1+sin(zz*1.9))+3.3*sin(xx*.34+zz*21))
            if -.02<yy<.021:
                buf[y,x]+=grain*.063+sin(zz*179+sin(xx*2.8+zz*44))*.041
    return buf

def camera(mesh,path,yaw,pitch,aim,arm,span,width,height,room=True,ss=1):
    axes=basis(yaw,pitch)
    eye=axes[:,2]
    w,h=width*ss,height*ss
    scale=h/span
    pos=(mesh.pos-aim)@axes
    # 剖面机位只看目标物，近裁面之前不允许投影翻折。
    tri=mesh.tri[np.max(pos[mesh.tri,2],axis=1)<arm-.12]
    pos*=(arm/np.maximum(.1,arm-pos[:,2]))[:,None]
    pos[:,:2]=pos[:,:2]*scale+[w/2,h/2]
    lamp=basis(35,57)
    n=mesh.normal
    key=np.maximum(0,n@lamp[:,2])
    gloss=np.clip(n@S.unit(eye+lamp[:,2]),0,1)**22
    rim=np.maximum(0,n@np.array([.6,.4,.68]))
    metal=mesh.cls==S.METAL
    shade=np.zeros_like(n)+[.28,.29,.40]
    shade+=rim[:,None]*[.32,.28,.3]
    shade+=key[:,None]*[1.35,1.02,.72]
    add=gloss[:,None]*np.where(metal,.228,.023)[:,None]
    if room:
        wall=np.max(np.abs(mesh.pos[:,[0,2]]),axis=1)
        glow=(np.exp(-abs(9.55-wall)*.75)*np.exp(-abs(1.8-mesh.pos[:,1])*.43))[:,None]
        shade+=glow*[1.69,.64,.12]
    colors=mesh.tint*shade+add
    warm=mesh.cls==27
    colors[warm]=mesh.tint[warm]*1.44
    rgb,z=raster(pos,tri,colors,w,h)
    visible=z>-1.e6
    z[visible]=arm*z[visible]/(arm+z[visible])
    dim=1500
    focus=np.array([0.,.5,0.]) if room else np.array([0.,2.,0.])
    ratio=dim/(32 if room else 10)
    p=(mesh.pos-focus)@lamp
    p[:,:2]=p[:,:2]*ratio+dim/2
    _,sm=raster(p,mesh.tri,mesh.tint,dim,dim)
    penumbra=shadows(z,sm,axes,lamp,scale,arm,np.asarray(aim,dtype=float),focus,ratio)
    mask=z>-1.e6
    ao=np.ones((h,w),np.float32)
    for step in (2*ss,6*ss,16*ss,32*ss):
        for dy,dx in ((0,1),(1,0),(0,-1),(-1,0)):
            dz=(np.roll(z,(dy*step,dx*step),axis=(0,1))-z)*scale/step
            ao-=.108*np.clip(dz-.23,0,1)*np.clip(3.52-dz*.09,0,1)
    weight=.63*np.clip(1-(rgb.max(axis=2)-.64)*2,0,1)
    shade=1-(.5*penumbra+.5*gaussian_filter(penumbra,ss*1.42))*weight
    rgb*=(shade*np.maximum(.26,ao))[:,:,None]
    rgb[~mask]=[.011,.011,.019]
    if not room:rgb*=.73
    bright=np.maximum(rgb-.58,0)
    rgb+=.19*gaussian_filter(bright,(ss*5,ss*5,0))
    rgb+=.11*gaussian_filter(bright,(ss*15,ss*15,0))
    if ss>1:rgb=rgb.reshape(height,ss,width,ss,3).mean(axis=(1,3))
    out=Image.fromarray((np.clip(rgb,0,1)**(1/2.2)*255+.5).astype('uint8'))
    out.save(path)
