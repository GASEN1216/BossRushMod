"""万间 F04。把脚本网格、烘焙遮蔽和材质图集写成正式陈列格式。

python -B -X utf8 tools/myriad_showcase_pack.py
python -B -X utf8 tools/myriad_showcase_pack.py --check
不重复生成图标。B09 与戏幕取同一 F07 剪影轮廓。
"""
import argparse
import hashlib
import json
from math import pi,sin,cos,ceil,sqrt
from pathlib import Path
import re
import struct

import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image

from myriad_showcase import MODELS, GLASS_LAYER, S, LACQUER, PAPER
from myriad_preview import raster
from collectible_showcase_pack import quantize_mesh,build_texture,TEX_BY_QUALITY,DEFAULT_TEX
from verify_collectible_showcase_models import check

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/Collectibles/Models'
AUTHOR=ROOT/'ArtSource/Myriad/Collectibles'
HERE=ROOT/'Build/MyriadShowcase'
SIZES=(.22,.21,.25,.2,.23,.18,.23,.32,.32,.31,.3,.26,.22,.25,.28,.37,.42,.53)


def definitions():
    source=(ROOT/'Integration/Collectibles/CollectibleCatalog.cs').read_text(encoding='utf-8-sig')
    rows=re.findall(r'new CollectibleDefinition\(BossRushItemIds\.Myriad\w+, "(myriad_\w+)", CollectibleSeries\.Myriad, (\d+),',source)
    assert len(rows)==len(MODELS)==18
    for i,(key,tier) in enumerate(rows):
        assert key=='myriad_'+MODELS[i].__name__,key
        yield key,int(tier),MODELS[i],SIZES[i]


def prepare(shape,scale,budget):
    t=shape.tri
    assert len(t)<=budget,(len(t),budget)
    assert np.isfinite(np.c_[shape.pos,shape.normal,shape.tint]).all()
    assert np.allclose(np.linalg.norm(shape.normal,axis=1),1)
    assert not np.ptp(shape.cls[t],axis=1).any()
    # 与游戏一致的 UInt16 量化。先排除量化后折叠的极短边，保留薄皮偶关节和双面叶片。
    low=shape.pos.min(0)
    span=np.ptp(shape.pos,axis=0)
    pos=((np.round((shape.pos-low)/span*65535)/65535)-[.5,0,.5])*span*scale/max(span)
    area=np.cross(pos[t[:,1]]-pos[t[:,0]],pos[t[:,2]]-pos[t[:,0]])
    keep=(np.linalg.norm(area,axis=1)>1e-12) & (abs(np.sum(area*shape.normal[t].sum(1),axis=1))>1e-12)
    assert keep.mean()>.995
    t=S.outward(pos,t[keep],shape.normal)
    use,inv=np.unique(t,return_inverse=True)
    return S.Shape(pos[use],shape.normal[use],shape.tint[use],inv.reshape(-1,3),shape.cls[use])


def ambient(m):
    count=26
    center=(m.pos.max(0)+m.pos.min(0))/2
    points=(m.pos-center)/max(np.ptp(m.pos,axis=0))
    occluders=m.tri[m.cls[m.tri[:,0]]!=GLASS_LAYER]
    n=352
    energy=np.zeros(len(points))
    visible=np.zeros_like(energy)
    for i in range(count):
        y=(i+.5)*2/count-1
        r=sqrt(1-y*y)
        v=i*pi*(3-sqrt(5))
        axis=np.array([cos(v)*r,y,sin(v)*r])
        side=S.unit(np.cross(axis,[0,1,0]))
        screen=points@np.stack([side,np.cross(axis,side),axis],1)
        screen[:,:2]=screen[:,:2]*(n*.585)+n*.5
        _,z=raster(screen,occluders,m.tint,n,n)
        xy=np.clip(np.rint(screen[:,:2]).astype(int),0,n-1)
        facing=np.maximum(0,m.normal@axis)
        delta=z[xy[:,1],xy[:,0]]-screen[:,2]
        blocked=np.clip((delta-.004)*180,0,1)*np.clip(1.2-delta*1.4,.15,1)
        energy+=facing
        visible+=facing*(1-blocked)
    return np.clip(visible/np.maximum(energy,.01),0,1)


def texture(m,ao,size):
    # 每种底色一块材质样本。横向读物件的木纹、拉丝和竹丝，纵向还原顶点上的磨边、焦痕与投影。
    t=m.tri
    sample=m.tint[t].mean(1)
    tint=np.round(sample/np.maximum(.0001,sample.max(1,keepdims=True))*30).astype(int)
    groups,which=np.unique(np.c_[m.cls[t[:,0]],tint],axis=0,return_inverse=True)
    which=which.ravel()
    side=ceil(sqrt(len(groups)))
    stride=(size-4)//(4*side)*4
    assert stride>=52
    rng=np.random.default_rng(57)
    tex=np.zeros((size,size,3),np.uint8)
    uv=np.empty((len(t),3,2))
    pos=m.pos/np.ptp(m.pos,axis=0).max()
    x,y=np.meshgrid(np.arange(stride)/stride,np.arange(stride)/stride)
    def noise(a,b):
        w=gaussian_filter(rng.standard_normal(x.shape),(a,b),mode='wrap')
        return w/max(w.std(),.001)
    for j,(kind,*_) in enumerate(groups):
        chosen=which==j
        v=t[chosen]
        base=m.tint[v].reshape(-1,3)
        c=np.maximum(.00005,base.max(0))
        value=base.max(1)/c.max()
        primary=c/c.max()
        c=primary*max(.002,c.max())
        q=pos[v].reshape(-1,3)
        normals=m.normal[v].reshape(-1,3)
        light=.44+.56*ao[v].ravel()
        patina=.022*noise(.45,.56)+.018*noise(3,6)
        u=q@np.array([.47,.71,.49])
        if kind in (S.WOOD,S.BARK,LACQUER):
            strength=.064 if kind!=LACQUER else .039
            patina+=strength*(noise(1.1,8)+.71*noise(.22,5))
            patina+=.036*np.sin(310*y+5*np.cos(x*7)+3*np.cos(17*y))
            light*=1+.07*np.cos(q@np.array([16,154,78])+1.1*np.sin(q[:,0]*44))
        elif kind in (S.METAL,S.RUST,S.GLASS):
            patina+=.043*noise(6,.55)+.035*noise(.13,.16)
            spec=np.clip(normals@S.unit(np.array([.42,.72,.55])),0,1)
            light*=.92+.34*spec**3+.65*spec**17+.27*np.abs(normals[:,0])**12
        elif kind in (S.FABRIC,S.STRAW,PAPER):
            patina+=.024*noise(.12,1.6)+.024*noise(1.6,.12)+.034*np.sin(x*stride*1.5)*np.sin(y*stride*1.57)
        elif kind==S.ROCK:
            patina+=.058*noise(.25,.25)+.031*noise(1.8,1.8)
        col=(j%side)*stride
        row=(j//side)*stride
        # 上下各留 8% 边界，避开 DXT 与缩略 mip 的相邻色块。
        r=np.clip((y-.06)/.88,0,1)
        gain=.09+1.52*r
        rgb=np.clip((gain[...,None]*c)*np.clip(1+patina[...,None],.44,1.81),0,1)
        tex[row:row+stride,col:col+stride]=np.rint(255*rgb**(1/2.2)).astype('u1')
        coords=uv[chosen].reshape(-1,2)
        coords[:,0]=(col+stride*(.5+.39*(u-u.mean())/max(.2,np.abs(u-u.mean()).max())))/size
        coords[:,1]=(row+stride*(.06+.88*np.clip((value*light-.09)/1.52,.03,.97)))/size
        if kind==GLASS_LAYER:
            # 最右一列是瓶壳网格的标志。V 是烧制玻璃两侧的薄反光，透明材质另外读取。
            coords[:,0]=1
            stripe=np.abs(normals[:,0]+.16*normals[:,1]-.13*normals[:,2])
            coords[:,1]=np.clip(.095+.17*stripe**5+.39*np.exp(-((stripe-.713)/.049)**2)+
                                .22*np.abs(normals[:,1])**3,.08,.73)
        else: assert (coords[:,0]<.999).all()
        uv[chosen]=coords.reshape(-1,3,2)
    return Image.fromarray(tex[::-1].copy()),uv


def pack(m,quality):
    ao=ambient(m)
    size=TEX_BY_QUALITY.get(quality,DEFAULT_TEX)
    atlas,uv=texture(m,ao,size)
    flat=np.c_[m.tri.ravel(),np.round(uv.reshape(-1,2)*65535).astype(int)]
    points,rev=np.unique(flat,axis=0,return_inverse=True)
    idx=points[:,0]
    tri=rev.reshape(-1,3)
    n=len(idx)
    assert n<=65535
    bits=16
    # B16 的玻璃占最后一段三角形，不和木楼共用顶点。
    glass=points[:,1][tri]==65535
    assert np.all(glass==glass[:,:1])
    if glass.any(): assert np.all(np.diff(glass[:,0].astype(int))>=0)
    raw=b'BRMS'+struct.pack('<iiii6f',1,n,tri.size,bits,*m.pos.min(0),*m.pos.max(0))
    raw+=m.pos[idx].astype('<f4').tobytes()+m.normal[idx].astype('<f4').tobytes()
    raw+=(points[:,1:]/65535).astype('<f4').tobytes()+tri.astype('<u2').tobytes()
    levels=build_texture(atlas,size)
    image=b''.join(levels)
    data=b'BRCM'+struct.pack('<i',1)+quantize_mesh(raw)+struct.pack('<iiiii',size,size,len(levels),1,len(image))+image
    return data,n,size,int(glass[:,0].sum())


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--check',action='store_true')
    parser.add_argument('--only',nargs='+')
    args=parser.parse_args()
    rows=[]
    for key,tier,shape,span in definitions():
        if args.only and key[7:] not in args.only: continue
        mesh=prepare(shape(),span,16000 if tier>=6 else 8000)
        data,n,size,glass=pack(mesh,tier)
        target=OUT/(key+'.brcm')
        if args.check: assert target.read_bytes()==data,key
        else: target.write_bytes(data)
        reason=check(target)
        assert not reason,(key,reason)
        assert bool(glass)==(key=='myriad_house_bottle')
        row=dict(key=key,tier=tier,vertices=n,triangles=len(mesh.tri),glass=glass,texture=size,
                 bytes=len(data),sha256=hashlib.sha256(data).hexdigest())
        rows.append(row)
        print('BRCM_OK',key,n,len(mesh.tri),glass,size,len(data),row['sha256'][:12],flush=True)
    if args.only: assert len(rows)==len(args.only)
    else:
        assert len(rows)==len(MODELS)==18
        catalog=AUTHOR/'catalog.json'
        blob=(json.dumps(rows,indent=2)+'\n').encode()
        if args.check: assert catalog.read_bytes()==blob
        else:
            AUTHOR.mkdir(exist_ok=True,parents=True)
            catalog.write_bytes(blob)
    print('MYRIAD_SHOWCASE_PASS',len(rows),sum(x['bytes'] for x in rows))


if __name__=='__main__': main()
