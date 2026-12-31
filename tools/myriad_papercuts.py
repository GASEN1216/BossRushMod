"""用审定 F01–10 黑白剪纸轮廓直接裁出灯纸和戏幕上的墨面。"""
from functools import lru_cache
from math import pi,sin,cos
import cv2
import numpy as np
from shapely import Polygon,GeometryCollection,constrained_delaunay_triangles
import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear
from myriad_machine import box,lathe,torus,PAPER,RED,COPPER,INK,LACQUER
from myriad_blockout import ROOT
from myriad_rooms import lamp
from moonwatch_art4_wares import rod

@lru_cache(None)
def cutout(name):
    src=ROOT/'docs/guides/images/myriad-rooms'/('myriad_'+name+'.png')
    grey=cv2.imdecode(np.fromfile(src,dtype=np.uint8),0)
    assert grey.shape==(512,512),src
    contours,_=cv2.findContours(np.uint8(grey<128),cv2.RETR_LIST,cv2.CHAIN_APPROX_SIMPLE)
    ink=GeometryCollection()
    for coord in contours:
        if cv2.contourArea(coord)<18:continue
        r=cv2.approxPolyDP(coord,2.8 if 'lamp' in name else 1.32,True)
        if len(r)>2:ink=ink.symmetric_difference(Polygon(r.reshape(-1,2)).buffer(0))
    x,y,x1,y1=ink.bounds
    ink=ink.simplify(.4)
    t=constrained_delaunay_triangles(ink)
    xy=np.asarray([list(g.exterior.coords)[:3] for g in t.geoms]).reshape(-1,2)
    xy=(xy-[(x+x1)*.5,(y+y1)*.5])/max(x1-x,y1-y)
    v=np.c_[xy[:,0],-xy[:,1],np.zeros(len(xy))]
    n=np.tile((0.,0.,-1.),(len(v),1))
    tri=S.outward(v,np.arange(len(v)).reshape(-1,3),n)
    return S.shape(v,n,linear('241821'),tri,S.PAINT)

COLOURS=dict(common='ffe6bc',pair='7dc9ff',treasure='ffb23a',exit='55efc1',chief='fb5033',empty='5c4940')
@lru_cache(None)
def lantern(kind,shared_rim=False,rolling=False):
    # 八方灯笼，灯面两侧对门缝，纸面展开印刷，边框比剪纸略高。
    c=COLOURS[kind]
    p=[lathe([(.24,-.48),(.39,-.329),(.39,.329),(.24,.48)],8,c,PAPER if kind!='empty' else S.FABRIC,phase=pi/8)]
    if not rolling:p.append(rod((0,.462,0),(0,1.01,0),.027,INK,S.WOOD,5))
    for s in (-1,1):
        if rolling:
            # 横滚灯的两面均为实心轮毂。内圈收成铜钉，轮肩贴紧纸壳，去掉悬杆和流苏。
            def rim(profile,tone,material):
                rows=[(r,s*h) for r,h in profile]
                p.append(lathe(rows if s==1 else rows[::-1],8,tone,material,phase=pi/8))
            rim([(.296,.401),(.32,.407),(.31,.445),(.262,.491),(.19,.491)],RED,LACQUER)
            rim([(.19,.491),(.178,.503),(.147,.503),(.137,.49)],COPPER,S.METAL)
            rim([(.137,.49),(.073,.49)],'62241c',LACQUER)
            rim([(.073,.49),(.063,.515),(.043,.522),(0,.522)],COPPER,S.METAL)
            p.append(S.place(torus(.315,.016,COPPER,sides=8,loops=4),(0,s*.43,0),yaw=pi/8))
        elif shared_rim:
            # 批量报信灯共用同一圈折边。铜箍咬住红漆端盖，无藏在端盖里的内壁。
            h=s*.442
            p.append(lathe([(.23,h-.063),(.308,h)],8,RED,LACQUER,phase=pi/8))
            p.append(lathe([(.308,h),(.246,h+.063)],8,COPPER,phase=pi/8,shade=[1.28,.59]))
        else:
            p.append(lathe([(.23,s*.442-.063),(.307,s*.442),(.246,s*.442+.063)],8,RED,LACQUER,phase=pi/8))
            p.append(S.place(torus(.29,.018,COPPER,sides=8,loops=3),(0,s*.442,0),yaw=pi/8))
    for j in range(8):
        a=pi/8+j*pi/4
        x,z=.391*cos(a),.391*sin(a)
        if abs(z)>.30:continue
        p.append(rod((x,-.33,z),(x,.33,z),.017,'532a23',S.WOOD,4,False))
    if not rolling:p.append(rod((0,-.44,0),(0,-.81,0),.028,RED,S.FABRIC,6,taper=2.32))
    m=S.place(cutout('lamp_'+kind),scale=.503)
    # 把字印在正反两面，沿八边壳贴合。跨折角的三角形先切开，避免中间埋进纸面。
    from shapely.geometry import box as rect
    for i,(l,r) in enumerate(((-1,-.14925),(-.14925,.14925),(.14925,1))):
        region=rect(l,-1,r,1)
        fragments=[]
        for t in m.pos[m.tri]:
            part=Polygon(t[:,:2]).intersection(region)
            if part.area<1.e-8:continue
            poly=np.array(part.exterior.coords)[:-1]
            for j in range(1,len(poly)-1):
                tri=poly[[0,j,j+1]]
                if Polygon(tri).area>1.e-8:fragments.append(tri)
        if not fragments:continue
        xy=np.asarray(fragments).reshape(-1,2)
        v=np.c_[xy,-.363+np.maximum(np.abs(xy[:,0])-.14925,0.)]
        n=np.tile(S.unit(np.array([i-1.,0.,-1.])),(len(v),1))
        face=S.shape(v,n,linear('211720'),S.outward(v,np.arange(len(v)).reshape(-1,3),n),S.PAINT)
        p.extend((face,S.place(face,yaw=pi)))
    return S.join(p)
