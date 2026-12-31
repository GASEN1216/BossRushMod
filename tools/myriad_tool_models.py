"""万间的剧情门牌和鼓令，复用陈列模型的材质、量化和校验。长度单位厘米。
python -B -X utf8 tools/myriad_tool_models.py [--check]
"""
import argparse
import hashlib
import json
from math import cos, pi, sin, tau

import numpy as np
from scipy.interpolate import CubicSpline
from shapely import Point, Polygon, constrained_delaunay_triangles
from shapely.geometry import box as rect

from myriad_showcase import S, W, MOVE, TUBE, ROD, box, pin, circle, slab, ball, linear, LACQUER, RED, OX
from myriad_showcase_pack import AUTHOR, OUT, pack, prepare, check


def braid(points, r, count=2):
    """红绳沿路径扭成两股，绳结包住交接处。"""
    path=np.asarray(points)
    d=np.gradient(path,axis=0)
    d/=np.linalg.norm(d,axis=1,keepdims=True)
    a=np.cross(d,[0,0,1])
    a/=np.linalg.norm(a,axis=1,keepdims=True)
    b=np.cross(d,a)
    distance=np.r_[0,np.cumsum(np.linalg.norm(np.diff(path,axis=0),axis=1))]
    phase=distance[:,None]*(tau/(7*r))
    result=[TUBE(path,r*.64,'7a1b0f',S.FABRIC,5)]
    for i in range(count):
        t=phase+i*tau/count
        q=path+r*.42*(a*np.sin(t)+b*np.cos(t))
        result.append(TUBE(q,r*.634,'af2119' if i else 'de3724',S.FABRIC,5))
    return S.join(result)


def kuang_plaque():
    # 木牌两孔贯穿。两枚钉子在背面水平绑好，门上仍能看见金属护角和两股绳结。
    wood=rect(-9.8,-4.1,9.8,4.1).buffer(.37,quad_segs=4)
    p=[]
    for side in (-1,1):
        x=5.76*side
        wood=wood.difference(Point(x,3.04).buffer(.56,quad_segs=5))
        p.extend([circle(x,3.04,.75,.599,.083,'bc8442',n=22),
                  box((9.14*side,0,0),(2.22,9.11,1.68),'352621',S.METAL,.128),
                  box((9.94*side,0,0),(.37,9.12,1.714),'645144',S.METAL,.074)])
        for y in (-2.8,0,2.8):
            p.extend([box((7.89*side,y,0),(.93,1.06,1.59),'4e3d31',S.METAL,.07),
                      pin((7.82*side,y,.794),.19,'9a764b',axis='z')])
        p.extend([TUBE([(x,3.04,-.22),(x,3.04,.87),(x,3.17,1.05),(x,4.25,1.06),(x,4.98,.43)],
                     .366,RED,S.FABRIC,7),ball((x,4.78,.56),(.59,.61,.52),OX,S.FABRIC,9,5)])
        for j in (-1,0,1):
            p.append(MOVE(circle(0,0,0,.466,.196,'b32214',axis='y',n=10,kind=S.FABRIC),
                          (x,4.82+j*.216,.58-j*.092),roll=side*.38,pitch=-.19))
        y=2.5*side
        p.extend([ROD((-3.8,y,-.91),(3.83,y,-.91),.19,'604738',S.METAL,8,taper=.46),
                  ROD((-3.8,y,-.91),(-3.91,y,-.91),.405,'82624a',S.METAL,9)])
        for i in (-1,1):
            p.append(TUBE([(i*2,y-.5,-.62),(i*2,y-.25,-1.11),(i*2,y+.21,-1.11),
                           (i*2,y+.5,-.62)],.081,'dca362',S.FABRIC,5))
    p.extend([slab(wood,0,1.5,'d79751',S.WOOD),
              braid([(5.78*cos(t),4.81+4.37*sin(t),.56-.95*sin(t))
                     for t in np.linspace(0,pi,69)],.369)])
    return S.join(p)


def drum_token_board(hole_y):
    """朱漆木牌一体成形，窄边和孔口露出磨旧的木色。"""
    crown = np.linspace(-28, 208, 52) * pi / 180
    head = np.c_[4.95*np.cos(crown), 2.77+4.96*np.sin(crown)]
    shaft = [(-3.86, -1.38), (-3.47, -2.92), (-2.63, -8.25),
             (-2.24, -9.17), (2.24, -9.17), (2.63, -8.25),
             (3.47, -2.92), (3.86, -1.38)]
    rim = Polygon([*head, *shaft]).buffer(-.46).buffer(.46, quad_segs=5).exterior
    edge = np.array([rim.interpolate(t, normalized=True).coords[0]
                     for t in np.arange(120)/120])
    tangent = S.unit(np.roll(edge, -1, axis=0)-np.roll(edge, 1, axis=0))
    inward = np.c_[tangent[:, 1], -tangent[:, 0]]
    a = np.arange(36)*tau/36
    eye = np.c_[.91*np.cos(a), hole_y+.98*np.sin(a)]
    radial = np.c_[np.cos(a), np.sin(a)]

    def bevel(loop, inset, profile, color):
        points = []
        gain = []
        u = np.arange(len(loop))*tau/len(loop)
        wear = (.5+.5*np.sin(9*u+1.4*np.cos(3*u)))**4
        wear *= .55+.45*np.sin(2*u-.78)**2
        for shift, z, value, contrast in profile:
            points.append(np.c_[loop+shift*inset, np.full(len(loop), z)])
            gain.append(value+contrast*wear)
        pos, tri = W.skin(np.array(points), around=True, flip=True)
        return W.crease(pos, tri, np.concatenate(gain)[:, None]*linear(color),
                        LACQUER, angle=58, light=False)

    edge_profile = [
        (.25, -.76, .57, .05), (.085, -.71, .69, .13), (0, -.56, .52, .09),
        (0, .49, .66, .14), (.075, .67, .81, .24), (.23, .76, .62, .13),
    ]
    hole_profile = [
        (.24, -.76, .56, .06), (.095, -.66, .75, .20), (0, -.49, .32, .03),
        (0, .49, .43, .08), (.08, .66, .88, .18), (.20, .76, .60, .09),
    ]
    pieces = [
        bevel(edge, inward, edge_profile, 'aa562b'),
        bevel(eye, radial, hole_profile, 'aa562b'),
    ]
    for side, z, outer, aperture, color in [
        (-1, -.76, .25, .24, '792419'),
        (1, .76, .23, .20, '88261c'),
    ]:
        outline = Polygon(edge+outer*inward, [eye+aperture*radial])
        triangles = []
        for face in constrained_delaunay_triangles(outline).geoms:
            corners = np.array(face.exterior.coords)[:3]
            if face.area > .70:
                # 大面加入内部采样点，鼓底的烘焙阴影不沿木牌三角边拉成条。
                center = corners.mean(0)
                triangles.extend([[corners[i], corners[(i+1)%3], center] for i in range(3)])
            else:
                triangles.append(corners)
        xy = np.array(triangles).reshape(-1, 2)
        pos = np.c_[xy, np.full(len(xy), z)]
        tint = .88+.12*(xy[:, 1]+9.17)/16.9
        normals = np.tile([0, 0, side], (len(pos), 1))
        tri = S.outward(pos, np.arange(len(pos)).reshape(-1, 3), normals)
        pieces.append(S.shape(pos, normals, tint[:, None]*linear(color), tri, S.PAINT))
    return S.join(pieces)


def drum_token_relief():
    """鼓皮、包边、鼓钉和弧形鼓腔沿同一鼓轴叠出浮雕。"""
    a = np.arange(72)*tau/72
    # 九块鼓身木板在接缝处略收，形成沿鼓腹走的阴线。
    seams = (.5+.5*np.cos(9*a))**12
    c = np.cos(a)
    s = np.sin(a)
    rows = []
    colors = []
    for radius, y, shade, incision in [
        (2.34, -1.77, .49, .014), (2.55, -1.60, .68, .025),
        (2.74, -1.16, .94, .075), (2.93, -.46, 1.13, .09),
        (2.99, .26, 1.04, .085), (2.93, .97, .93, .064),
        (2.79, 1.39, .68, .018),
    ]:
        r = radius-incision*seams
        rows.append(np.c_[r*c, np.full(len(a), y), r*s])
        colors.append((shade*(1-.44*seams)+.085*np.cos(3*a+.75))[:, None]*linear('a52f1e'))
    pos, tri = W.skin(np.array(rows), around=True, flip=True)
    body = W.crease(pos, tri, np.concatenate(colors), LACQUER, angle=65)

    foot = W.lathe([(0, -1.84), (2.31, -1.84), (2.55, -1.76),
                    (2.68, -1.64), (2.68, -1.53), (2.63, -1.42),
                    (2.48, -1.36)], 36, linear('a64629'), LACQUER,
                   shade=[.30, .48, .74, 1.12, .92, 1.25, .65])
    lip = W.lathe([(2.81, 1.04), (3.035, 1.08), (3.137, 1.23),
                   (3.147, 1.47), (3.088, 1.63), (2.983, 1.69),
                   (2.875, 1.68)], 36, linear('ab6738'), S.WOOD,
                  shade=[.44, .64, .96, 1.08, 1.16, 1.23, .73])
    head = W.lathe([(2.91, 1.53), (3.063, 1.63), (3.058, 1.71),
                    (2.968, 1.8), (2.83, 1.835), (2.52, 1.855),
                    (1.68, 1.866), (.82, 1.876), (0, 1.88)],
                   48, linear('dfbd86'), S.STRAW, angle=67,
                   shade=[.73, .88, 1.09, 1.20, .93, 1.015, 1.037, 1.10, 1.04])
    nails = []
    for theta in np.arange(6)*tau/6:
        nails.append(MOVE(pin((0, 0, 0), .245, 'cb9347', axis='x', k=12, depth=.72),
                          (3.11*cos(theta), 1.32, 3.11*sin(theta)), yaw=-theta))
    tilted = MOVE(S.join([body, foot, lip, head, *nails]), pitch=.50, roll=.073)
    # 把完整鼓形沿令牌厚度压成浮雕，保留鼓皮的椭圆和鼓身的立体轮廓。
    return MOVE(tilted, (0, .36, 1.39), scale=(1, 1, .40))


def drum_token_cord(hole_y):
    """用一条闭合的三股绳穿眼，绳结在令牌顶端收紧。"""
    guide = np.array([
        (-.20, hole_y-.17, 0), (-.23, hole_y-.12, .73),
        (-.24, hole_y+.18, 1.15), (-.27, hole_y+1.07, 1.23),
        (-.32, 8.53, 1.11), (-.67, 8.91, 1.02),
        (-.87, 9.25, .57), (-.69, 9.61, .15),
        (-.26, 9.68, -.07), (.25, 9.56, .01), (.65, 9.34, .40),
        (.54, 9.14, .83), (.09, 9.01, .99), (-.38, 8.98, .81),
        (-.64, 9.15, .17), (-.49, 9.55, -.44), (-.01, 9.62, -.65),
        (.44, 9.32, -.79), (.36, 8.77, -1.09), (.13, 8.16, -1.24),
        (.12, hole_y+.79, -1.18), (.04, hole_y+.16, -1.03),
        (-.13, hole_y-.11, -.71), (-.20, hole_y-.17, 0),
    ])
    distance = np.r_[0, np.cumsum(np.linalg.norm(np.diff(guide, axis=0), axis=1))]
    spline = CubicSpline(distance, guide, bc_type='periodic')
    steps = np.linspace(0, distance[-1], 113)
    center = spline(steps)
    direction = S.unit(spline(steps, 1))
    along = S.unit(np.cross(direction, [1., .23, -.37]))
    across = np.cross(direction, along)
    theta = np.arange(12)*tau/12
    turns = round(distance[-1]/1.22)
    twist = theta[None, :]-tau*turns*steps[:, None]/distance[-1]
    rib = .5+.5*np.cos(3*twist)
    radius = .355+.117*rib**.75
    circular = np.cos(theta)[None, :, None]*along[:, None, :]
    circular += np.sin(theta)[None, :, None]*across[:, None, :]
    vertices, tri = W.skin(center[:, None, :]+radius[:, :, None]*circular, around=True)
    first = vertices[tri[0]]
    if np.cross(first[1]-first[0], first[2]-first[0]) @ (first.mean(0)-center[0]) < 0:
        tri = tri[:, ::-1]
    color = (.59+.45*rib**.68)[:, :, None]*linear('b82f20')
    return W.crease(vertices, tri, color.reshape(-1, 3), S.FABRIC, angle=113)


def drum_token():
    hole_y = 5.92
    parts = [drum_token_board(hole_y), drum_token_relief(), drum_token_cord(hole_y)]
    # 令牌平放，带鼓的一面朝上。
    return MOVE(S.join(parts), pitch=-pi*.5)


def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--check',action='store_true')
    opts=ap.parse_args()
    rows=[]
    for shape,tier,width in [(drum_token,4,.296),(kuang_plaque,5,.38)]:
        name='myriad_'+shape.__name__
        m=prepare(shape(),width,8000)
        data,n,size,glass=pack(m,tier)
        target=OUT/(name+'.brcm')
        if opts.check: assert target.read_bytes()==data,name
        else: target.write_bytes(data)
        assert not glass and not check(target),name
        rows.append(dict(key=name,tier=tier,vertices=n,triangles=len(m.tri),texture=size,glass=0,
                         bytes=len(data),sha256=hashlib.sha256(data).hexdigest()))
        print('BRCM_OK',name,n,len(m.tri),size,len(data),rows[-1]['sha256'])
    catalog=AUTHOR/'tools.json'
    blob=(json.dumps(rows,indent=2)+'\n').encode()
    if opts.check: assert catalog.read_bytes()==blob
    else: catalog.write_bytes(blob)
    print('MYRIAD_TOOL_MODELS_PASS',len(rows))


if __name__=='__main__':main()
