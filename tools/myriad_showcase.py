"""万间 18 件陈列品。坐标以厘米计，朝 +Z，脚本按实物尺寸缩进陈列柜。
python -B -X utf8 tools/myriad_showcase_pack.py
"""
from math import cos,sin,tau,pi
import numpy as np
from shapely import Polygon,Point,constrained_delaunay_triangles
from shapely.geometry import box as rectangle
from myriad_gear import (S,W,MOVE,TUBE,ROD,pin,lathe,box,hoop,circle,panel,linear,
                         LACQUER,PAPER,BRASS,WALNUT,EBONY,IVORY,COPPER,WOOD,EDGE,HONEY,HEMP,CORD)
from myriad_machine import gear
from myriad_papercuts import cutout

RED,OX,SEAL,INK,GOLD,DULL='bc2723','63191d','973325','241d25','edb84c','825529'
PALE,TAN,TEA='f7e0ac','d6994b','96462a'
sides=(-1,1)


def ball(at,r,c,kind=S.METAL,n=12,steps=7,**kw):
    unit=lathe([(sin(a),-cos(a)) for a in np.linspace(0,pi,steps+1)],n,c,kind,angle=74)
    return MOVE(unit,at,scale=r,**kw)


def rivet(p,r,c=GOLD,axis='z',n=10):
    return pin(p,r,c,axis=axis,k=n,depth=.7)


def slab(outline,z,depth,c,kind):
    """有孔的薄板。保留前后面和每个孔眼的内壁。"""
    shape=outline if not isinstance(outline,list) else Polygon(outline)
    raw=constrained_delaunay_triangles(shape)
    p=np.array([list(g.exterior.coords)[:3] for g in raw.geoms]).reshape(-1,2)
    layers=[]
    for sign in sides:
        q=np.c_[p,np.full(len(p),z+sign*depth*.5)]
        tri=np.arange(len(p)).reshape(-1,3)
        normals=np.tile([0,0,sign],(len(p),1))
        layers.append(S.shape(q,normals,linear(c)*(.92+.08*sign),S.outward(q,tri,normals),kind))
    for line in [shape.exterior,*shape.interiors]:
        xy=np.array(line.coords)[:-1]
        p=np.stack([np.c_[xy,np.full(len(xy),z+s*depth*.5)] for s in sides])
        v,t=W.skin(p,True)
        if (not line.is_ccw and line==shape.exterior) or (line.is_ccw and line!=shape.exterior): t=t[:,::-1]
        layers.append(W.crease(v,t,linear(c)*.57,kind,angle=46))
    return S.join(layers)


def door_stud():
    profile=[(0,-1.02),(5.23,-1.02),(5.62,-.96),(5.8,-.55),(5.79,-.34),(5.66,-.23),
             (5.47,-.15),(5.38,-.07),(5.47,.11),(5.4,.75),(5.26,1.38),(4.95,2.10),
             (4.51,2.73),(3.99,3.33),(3.25,3.84),(2.47,4.25),(1.62,4.55),(.77,4.73),(0,4.78)]
    head=lathe(profile,64,'714820',S.PAINT,
               shade=[.34,.41,.45,.58,.96,.83,.39,.29,.62,.78,.93,1.01,1.02,1.03,1.10,1.17,1.21,1.24,1.25])
    x,y,z=head.pos.T
    # 磨亮处接近金白，凹边仍是深褐氧化层。用非周期斑点打散光斑边缘。
    first=np.maximum(0,head.normal@S.unit(np.array([-.54,.67,.52])))
    second=np.maximum(0,head.normal@S.unit(np.array([.16,.84,.51])))
    mottling=1+.036*np.sin(8.9*x+4.19*z)*np.sin(6.2*z-4.17*x)+.029*np.cos(13.7*z-7.41*x)
    shadow=1-.21*np.exp(-((y-.35)/.51)**2)
    reflection=(.13*first**5+.25*first**15+1.18*first**42+.48*second**44)*mottling
    head=head._replace(tint=head.tint*(mottling*shadow)[:,None]+reflection[:,None]*linear('fff4ba'))
    nail=box((0,-5.02,0),(2.83,8.28,2.68),'4d3b32',S.RUST,.265)
    points=nail.pos.copy()
    points[:,[0,2]]*=1+np.minimum(points[:,1:2]+1.3,0)*.009
    points[:,1]+=np.where(points[:,1]<-7,.22*points[:,0]-.13*points[:,2],0)
    nail=S.settle(nail,points)
    p=[head,nail]
    chips=[([(-2.7,-1.6),(-2.73,-2.99),(-1.12,-3.63),(-.84,-5.19),(.13,-3.83),(2.24,-4.09),
             (3.57,-3.07),(2.95,-1.91),(2.34,.92),(.67,1.92),(-1.62,1.46)],'4d2b19',.47),
           ([(-2.36,-2.32),(-1.7,-3.31),(-.84,-4.83),(-.48,-3.13),(.69,-3.61),(2.18,-4.13),
             (3.30,-3.21),(2.14,-2.53),(1.99,-.46),(-1.72,-.59)],'815034',.29),
           ([(-1.7,-2.57),(-1.03,-3.95),(-.79,-4.71),(-.57,-3.07),(.95,-3.29),(2.37,-4.06),
             (2.92,-3.4),(1.88,-2.67),(.71,-1.16),(-.96,-1.54)],'b37648',.18)]
    for n,(outline,color,thickness) in enumerate(chips):
        sliver=slab(outline,0,thickness,color,S.BARK)
        p.append(MOVE(sliver,(.54+n*.12,-1.32-n*.27,.31-.14*n),pitch=1.56,roll=.04*n))
    for x,y,z in [(-1.06,-2.25,-2.42),(-.61,-2.34,-3.43),(2.16,-2.37,-2.63)]:
        p.append(TUBE([(x,y,z),(x+.22,y-.03,z-.52),(x+.43,y-.14,z-1.01)],.048,'bd8552',S.BARK,5))
    for a in (1.50,1.73,2.81,3.22,3.32,3.37,4.19,5.18,5.22):
        p.append(ball((5.69*sin(a),-.34,5.69*cos(a)),(.31,.103,.16),'426853',S.RUST,7,4,yaw=a))
    for a in (1.22,2.97,4.03,4.86):
        patina=[(5.70*sin(t),-.51+.035*sin(25*t),5.70*cos(t)) for t in np.linspace(a,a+.15,9)]
        p.append(TUBE(patina,.053,'375d50',S.RUST,5))
    for j in range(6):
        a=.28*j+3.12
        p.append(TUBE([(5.795*sin(t),-.39+.017*sin(13*t),5.795*cos(t)) for t in np.linspace(a,a+.19,6)],
                      .035,'d9934e',S.METAL,4))
    return MOVE(S.join(p),roll=-1.11,pitch=-.07,yaw=-.28)


def tassel():
    p=[TUBE([(.8*sin(a),4.34+2.37*cos(a),.4*sin(2*a)) for a in np.arange(30)*tau/30],.22,SEAL,S.FABRIC,7,True),
       ball((0,1.34,0),(1.19,1.32,1.19),OX,S.FABRIC)]
    for j in range(3):
        p.append(TUBE([(1.14*sin(a),1.32+1.16*cos(a),.26*sin(4*a+j)) for a in np.arange(25)*tau/25],
                      .23,('d33926',RED,'922021')[j],S.FABRIC,6,True))
        p[-1]=MOVE(p[-1],yaw=j*1.047)
    for side in sides:
        for j,(cy,spread) in enumerate(((1.65,1.94),(.73,1.76))):
            path=[(side*(.63+spread*sin(a)**2),cy+.61*sin(2*a),(.57+j*.25)*cos(a))
                  for a in np.arange(24)*tau/48]
            p.append(TUBE(path,.174,'a61f18' if j else 'd32e1e',S.FABRIC,6))
    for j in range(2):
        p.append(TUBE([((.82+.09*cos(12*a+j))*sin(a),4.34+2.37*cos(a),.4*sin(2*a)+.146*sin(12*a+j*pi))
                       for a in np.arange(64)*tau/64],.085,('df3725','891e18')[j],S.FABRIC,4,True))
    p.append(ROD((0,.43,0),(0,-1.02,0),.758,OX,S.FABRIC,12))
    for j in range(5): p.append(circle(0,-.07-j*.21,0,.78+.12*sin(j*.7),.17,'e43c24','y',16,S.FABRIC))
    for j in range(38):
        a=2.399963*j
        r=(.15+.85*(j/37)**.5)
        x,z=sin(a)*r,cos(a)*r
        end=8.6+2.14*x+.38*sin(j*6.7)+.32*cos(2*j)
        for k,(start,finish,color) in enumerate(((0,.88,('cb251d','ed3922','ad191d','d53624')[j%4]),(.88,.966,'7a2b1d'),(.966,1,'372424'))):
            def path(f):
                return (x*(.57+1.94*f)+.84*f*f-.40*sin(5*f),-.71-f*end,z*(.56+1.29*f)+.15*sin(4*f+j))
            p.append(TUBE([path(f) for f in np.linspace(start,finish,6 if not k else 2)],.28-.018*k,color,S.FABRIC,5))
    return MOVE(S.join(p),roll=-.28)


def sheet(x,y,z,c,height=1.35,flip=1):
    """本地平面 XY，正面 +Z。右下角向前卷回露出另一面。"""
    rows=[]
    for v in np.linspace(-.5,.5,12):
        strip=[]
        for u in np.linspace(-.5,.5,13):
            k=max(0,(u-v-.56)/.44)
            strip.append([flip*(x*u-k**3*x*.085),y*v+k**3*y*.087,z+height*k*k])
        rows.append(strip)
    p=np.asarray(rows)
    v,t=W.skin(p,False)
    t=S.outward(v,t,np.tile((0,0,1),(len(v),1)))
    back=v.copy()
    back[:,2]-=.082
    strip=np.concatenate([p[0,:-1],p[:-1,-1],p[-1,::-1][:-1],p[::-1,0][:-1]])
    edge=panel([strip,strip-[0,0,.082]],'c6924e',PAPER,outward=flip<0,closed=True)
    return S.join([W.crease(v,t,linear(c),PAPER,75),W.crease(back,t[:,::-1],linear('deb475'),PAPER,75),edge])


def window_paper():
    p=[]
    for j in range(16):
        paper=box((.045*sin(j*3),0,j*.2),(19.02+.14*sin(3*j),15.32+.12*cos(2*j),.217),
                  ('dcc197','e9ca98','b99a6d')[j%3],PAPER,.044,roll=.009*sin(j*3.78))
        x,y,z=paper.pos.T
        pos=np.c_[x+.043*np.sin(2*y+j),y+.041*np.cos(x*3+j),z+.033*np.sin(x+y+2*j)]
        p.append(S.settle(paper,pos))
    p.append(sheet(19.13,15.4,3.24,IVORY,2.63,-1))
    for j in range(8):
        x=-7+j*1.25
        p.append(ROD((x,5,3.235),(x+.83,6.81,3.244),.015,'c4a56e',S.STRAW,4))
    for j in (-1,0,1):
        x=2.3+j*.17
        p.append(TUBE([(x,-7.73,-.08),(x,7.73,-.08),(x,7.73,3.35),(x,-7.73,3.35)],.105,HEMP,S.STRAW,6,True))
    for s in sides:
        p.append(TUBE([(2.3,-1.93,3.4),(2.3+1.44*s,-1.4,3.55),(2.3+2.06*s,-.82,3.47),
                       (2.3+1.62*s,-.59,3.39),(2.3,-1.88,3.63),(2.3-.91*s,-2.54,3.27)],.124,'a9814f',S.STRAW,6))
    p.append(ball((2.3,-1.8,3.57),.397,HEMP,S.STRAW))
    return MOVE(S.join(p),pitch=-.73,yaw=.21)


def burr_puzzle():
    p=[]
    # 六根木条的内侧都有阶梯槽。浅木条向外抽出一截，正面露出两道台阶。
    cols=(('d8a257','a35c34'),('623b28','69402d'),('a35230','8d4429'))
    for axis in range(3):
        for side in range(2):
            c=cols[axis][side]
            bars=[]
            for s in sides:
                y=(side-.5)*3.7
                bars.extend([box((s*5.47,y,0),(4.03,3.65,3.65),c,S.WOOD,.16),
                             box((s*3.47,y+.92*s,0),(1.84,1.79,3.61),c,S.WOOD,.094)])
            bars.append(box((0,y,.925),(6.92,3.63,1.78),c,S.WOOD,.083))
            bars.append(box((-.29,y+.923,-.89),(2.92,1.77,1.87),c,S.WOOD,.097))
            part=MOVE(S.join(bars),(-2.69 if axis==side==0 else 0,0,0))
            x,y,z=part.pos.T
            end=np.abs(part.normal[:,0])
            fine=1+.12*np.sin(y*4.36+z*3.25+x*.37)+.075*np.cos(y*14+z*8-x*.1)
            part=part._replace(tint=part.tint*(fine*(1-.20*end))[:,None])
            perm=np.roll([0,1,2],axis)
            p.append(part._replace(pos=part.pos[:,perm],normal=part.normal[:,perm]))
    return MOVE(S.join(p),yaw=.64,pitch=.22)


def bamboo_copter():
    p=[lathe([(0,-15.8),(.4,-15.8),(.54,-15.62),(.47,-9.1),(.51,-4),(.47,0),(.61,.55),(0,.62)],16,
             'd5a35a',S.WOOD,shade=[.35,.72,1.11,1.05,.91,.78,1,.81])]
    for s in sides:
        sections=[]
        for k,w in [(0,.67),(.06,.69),(.27,1.18),(.62,1.73),(.91,1.65),(.97,1.46),(1,1.21)]:
            a=(.40+.71*k)*s
            sections.append([(s*k*10.2,z*sin(a)+d*cos(a),z*cos(a)-d*sin(a)) for z,d in
                             [(-w,-.11),(-.91*w,-.25),(0,-.32),(.86*w,-.19),(w,-.08),(.87*w,.078),(0,.19),(-.83*w,.076)]])
        p.append(panel(sections,'d89e49',S.WOOD,[.53,.72,.88,1.11,1.1,.83,.51],s==1,True))
        p.append(panel([np.asarray(q)*[1,sf,sf] for q,sf in zip(sections[-3:],(.98,1.042,1.036))],'879043',S.STRAW,None,s==1,True))
        p.append(panel([sections[-1],np.asarray(sections[-1])*[1.008,.005,.005]],'6b7f3a',S.STRAW,None,s==1,True))
    for j in range(6):
        p.append(circle(0,-.36-j*.17,0,.54,.105,RED,'y',15,S.FABRIC))
    p.append(TUBE([(-.9,-.08,.8),(-.61,.31,.28),(-.4,.41,-.76),(.44,.48,-.76),(.8,.09,.6),(.67,-.37,.54),(-.6,-.54,.37)],.087,RED,S.FABRIC,5))
    return MOVE(S.join(p),roll=-.28,pitch=-.16)


def inkstick():
    # 沿用两块大片墨身，底部三条凹凸断层和两侧毛口与主体共边。
    width, height, depth=6.42,13.22,2.1
    n=23
    xx=np.linspace(-width/2,width/2,n)
    zz=np.linspace(-depth/2,depth/2,8)
    def lower(x,z):
        return -.5*height+.21*sin(5*x+3.7*z)+.14*cos(13*x-7*z)+.23*sin(2*x-.4)*cos(4*z)
    def skin_grid(rows, color, hint):
        vertices,triangles=W.skin(np.array(rows),False)
        facing=np.tile(hint,(len(vertices),1))
        triangles=S.outward(vertices,triangles,facing)
        mesh=W.crease(vertices,triangles,linear(color),S.ROCK,angle=44)
        x,y,z=mesh.pos.T
        grain=1+.073*np.cos(x*13+z*3)*np.sin(y*17.3)+.064*np.cos(8.6*y-14*z+x)
        return mesh._replace(tint=mesh.tint*grain[:,None])
    p=[]
    for side in sides:
        z=side*depth/2
        face=[[(x,-.5*height+u*height+(lower(x,z)+.5*height)*(1-u)**22,z) for x in xx]
              for u in np.linspace(0,1,24)]
        p.append(skin_grid(face,'28252b',(0,0,side)))
        for fringe in sides:
            x=fringe*width/2
            edge=[[(x,lower(x,v)+(height/2-lower(x,v))*u,v) for v in zz] for u in np.linspace(0,1,20)]
            if side==1:
                p.append(skin_grid(edge,'2d282a',(fringe,0,0)))
    p.append(skin_grid([[(x,lower(x,z),z) for x in xx] for z in zz],'3b3639',(0,-1,0)))
    p.append(skin_grid([[(x,height/2,z) for x in xx] for z in zz],'30292b',(0,1,0)))
    for side in sides:
        z=side*(depth/2+.018)
        for fringe in sides:
            x=fringe*(width/2-.06)
            for j,(a,b) in enumerate(((-6.08,-4.88),(-4.80,-2.07),(-1.83,1.30),(1.48,3.24),(3.32,6.42))):
                path=[(x-fringe*.049*(1+sin(k*4.4+j)),y,z) for k,y in enumerate(np.linspace(a,b,10))]
                p.append(TUBE(path,.037,('6d543d','9b7146','80644a')[j%3],S.METAL,4))
        p.append(TUBE([(x,6.53+.022*sin(9*x),z) for x in xx],.045,'8e6848',S.METAL,4))
        p.append(TUBE([(x,lower(x,z)+.065,z) for x in xx[1:-1]],.045,'695142',S.ROCK,5))
    # 浅浮雕如意，收笔朝右拖长，边角的露铜沿墨身磨损断开。
    for x,y,r in ((-1.88,4.52,.92),(-.46,4.91,1.16),(1.11,4.23,.74)):
        p.append(TUBE([(x+cos(t)*r*(1-.108*t),y+sin(t)*r*(1-.108*t),1.096) for t in np.linspace(-1.20,6.97,27)],
                      .117,'b79558',S.METAL,6))
    p.append(TUBE([(-2.66,3.55,1.075),(-1.78,3.39,1.093),(-.65,3.72,1.095),(.31,3.55,1.093),
                   (1.10,3.58,1.091),(2.20,4.06,1.074),(2.77,3.78,1.074)],.071,'9d7c45',S.METAL,5))
    return MOVE(S.join(p),pitch=-.43,roll=.34)


def tea_toad():
    p=[ball((0,4.12,-1),(6.55,4.35,6.23),'994f32',S.ROCK,23,12),
       ball((0,5.17,2.42),(6,3.87,4.34),TEA,S.ROCK,22,11),
       ball((0,3.61,3.38),(5.57,2.99,3.77),'a75632',S.ROCK,21,10),
       TUBE([(5.37*sin(a),4.32+.86*(1-cos(a)),3.31+3.78*cos(a)) for a in np.linspace(-1.24,1.24,27)],
            .13,'522421',S.ROCK,6)]
    for s in sides:
        p.extend([ball((3.24*s,8,3.1),(2.04,2.43,2.11),'823f28',S.ROCK,14,9),
                  ball((3.32*s,8.24,4.44),(1.35,1.5,.86),'b2663d',S.ROCK,13,7),
                  ball((3.41*s,8.57,4.98),(.77,.84,.48),'58251d',S.ROCK),
                  ball((3.22*s,8.86,5.31),.20,'d68d55',S.ROCK,9,5),
                  ball((s*1.29,6.77,6.28),(.34,.21,.27),'693322',S.ROCK,8,4),
                  ball((s*5.92,2.68,-2.21),(2.12,2.77,4.16),'783d29',S.ROCK,14,8,yaw=-.36*s),
                  ball((s*5.36,1.32,.19),(2.04,1.31,3.42),'a9522d',S.ROCK,13,7,yaw=.28*s),
                  TUBE([(s*4.81,4.54,2.49),(s*6.07,3.38,2.89),(s*5.95,2.18,3.54),(s*4.42,1,5.27)],1.08,TEA,S.ROCK,10)])
        for j in (-1,0,1):
            p.append(ball((s*4.47+s*.62*j,.77,5.67),(.48,.68,1.39),'ae5e3a',S.ROCK,11,6,yaw=s*(j*.26-.16)))
    for i in range(17):
        a=i*2.39996
        x=4.98*sin(a)*(i/17)**.5
        z=-1.06-4.89*abs(cos(a))*(i/17)**.5
        y=4.12+4.35*max(.01,1-(x/6.55)**2-((z+1)/6.23)**2)**.5
        p.append(ball((x,y,z),(.58,.39,.59),'873d26',S.ROCK,8,5))
    m=S.join(p)
    x,y,z=m.pos.T
    slip=1.01-.24*np.clip(y*.1,0,1)+.048*np.cos(x*5.7-y*3.2)*np.sin(z*8.1)
    return m._replace(tint=m.tint*slip[:,None])


def eight_rings():
    # 九个榫座，末座空着。
    p=[box((0,3.4,0),(31.78,1.1,1.02),BRASS,S.METAL,.16),
       TUBE([(-15,3.56,0),(-15.72,4.89,0),(-15.74,6.27,0),(-15.36,7.01,0),(-14.66,7.38,0),
             (-11,7.59,0),(8,7.7,0),(11.7,7.53,0),(13.39,7.18,0),(14.54,6.59,0),(15.21,5.34,0),(15,3.56,0)],
            .38,'bb8035',S.METAL,9)]
    for i in range(9):
        x=(i-4)*3.44
        p.append(MOVE(hoop(.61,.27,.32,(0,0,0),GOLD,'y',12),(x,2.8,0)))
        p.append(ball((x,2.84,0),.31,DULL,S.METAL,9,5))
        if i==8: continue
        p.extend([ROD((x,3.11,0),(x,2.11,0),.166,DULL,S.METAL,8),
                  circle(x,1.8,0,.47,.136,BRASS,'x',12),
                  MOVE(circle(0,0,0,1.37,.237,'c57638','z',24),(x,.08,0),yaw=.12*(-1)**i)])
    for side in sides:
        x=14.47*side
        p.append(MOVE(slab(Point(0,0).buffer(1.24,quad_segs=8),0,.93,'925926',S.METAL),(x,3.72,0)))
        for z in sides:
            p.append(TUBE([(x+(.98-.118*a)*cos(a),3.72+(.98-.118*a)*sin(a),z*.54)
                           for a in np.linspace(0,6.01,25)],.153,'e0a94d',S.METAL,5))
        p.append(circle(x+1.18*side,3.36,0,.67,.17,HONEY,'z',15))
    return MOVE(S.join(p),roll=-.08)


def shadow_general():
    # 取原版获批 F07 剪影的关节孔、翎毛和手旗作为实体皮片的外沿。
    outline=cutout('shadow_general')
    from shapely import unary_union
    contour=unary_union([Polygon(x[:,:2]*30) for x in outline.pos[outline.tri]])
    if contour.geom_type=='MultiPolygon': contour=max(contour.geoms,key=lambda q:q.area)
    p=[slab(contour,0,.59,'8c2719',LACQUER)]
    def patch(shape,z,c):
        part=contour.intersection(shape)
        for poly in ([part] if part.geom_type=='Polygon' else part.geoms):
            if poly.geom_type=='Polygon' and poly.area>.015:p.append(slab(poly,z,.14,c,LACQUER))
    patch(Point(-1.29,3.66).buffer(4,quad_segs=13),.34,'e29538')
    patch(Point(-6.99,.52).buffer(3.06,quad_segs=10),.34,TAN)
    patch(Point(4.14,-1.16).buffer(2.45,quad_segs=10),.34,TAN)
    patch(Point(-2.27,-7.7).buffer(4.25,quad_segs=10),.34,'c48430')
    patch(rectangle(-15,-15,15,-10.99),.35,'d76423')
    patch(rectangle(-12.2,6.9,-3.6,13.61),.35,RED)
    patch(rectangle(-8.1,2.31,-3.92,6.9),.45,'dc6319')
    patch(Point(1.17,6.64).buffer(3.85,quad_segs=14),.49,'972415')
    p.append(ROD((.16,6.29,-.36),(.16,6.29,.627),.293,BRASS,S.METAL,9))
    patch(rectangle(-7.3,-6.5,1.1,-.37),.51,'ae2c16')
    p.extend([ROD((-.12,7.5,-.43),(9.17,-14.47,-.43),.46,WALNUT,S.WOOD,10),
              TUBE([(-3.64,6.98,.64),(-1.18,7.63,.65),(.11,7.47,.66),(2.75,5.38,.62)],.145,GOLD,S.METAL,6),
              TUBE([(-4.92,-5.29,.61),(-2.42,-5.63,.61),(-.4,-5.48,.61),(1.19,-5.14,.61)],.2,HONEY,S.METAL,5)])
    for x,y in [(-6.35,.03),(1.49,-.82),(-4.9,-9.64),(.98,-9.64),(-10.62,2.46)]:
        p.append(ROD((x,y,-.52),(x,y,.58),.48,DULL,S.METAL,10))
        p.append(rivet((x,y,.59),.44))
    for j in range(6):
        t=.76+j*.0112
        p.append(MOVE(circle(0,0,0,.498,.128,INK,'y',11,S.FABRIC),(-.12+9.29*t,7.5-21.97*t,-.43),roll=.40))
    for j in range(5):
        a=j*tau/5
        p.append(ball((-2.32+sin(a)*.96,-3.03+cos(a)*.96,.62),(.253,.611,.129),HONEY,S.METAL,8,4,roll=-a))
    # 盔缘、花押、翅肘的金线跟随 F07 的头部与节片。
    p.append(TUBE([(-1.94,7.79,.58),(-.72,8.5,.57),(.65,8.67,.59),(2.32,8.1,.56),(3.39,6.52,.56),(3.14,4.77,.56)],
                  .114,HONEY,S.METAL,6))
    p.append(TUBE([(1.69+(.94-.069*a)*cos(a),6.69+(.89-.078*a)*sin(a),.575) for a in np.linspace(.2,7.91,23)],
                  .092,HONEY,S.METAL,6))
    p.append(TUBE([(-5.42,-.01,.53),(-4.42,-1.39,.59),(-2.86,-.63,.6),(-1.26,-1.39,.59),(.01,-.28,.61)],
                  .115,GOLD,S.METAL,6))
    p.append(TUBE([(-9.53,7.76,.427),(-8.51,11.24,.43),(-4.7,8.62,.43),(-9.53,7.76,.427)],
                  .106,GOLD,S.METAL,6))
    for x,y in ((-8.17,8.91),(-.09,-7.01),(-4.71,4.35)):
        p.append(ball((x,y,.49),(.39,.43,.134),'cd5724',S.PAINT,7,4))
    inset=contour.buffer(-.12)
    for cx,cy,spread in ((-2.25,-7.59,2.42),(-6.70,.12,1.53),(4.12,-1.08,1.33),(1.05,6.47,1.28)):
        for sign in sides:
            for phase in range(3):
                a=phase*tau/3
                path=[]
                for t in np.linspace(.03,1,17):
                    radius=spread*(.21+.79*t)
                    x,y=cx+radius*cos(a+1.62*t),cy+radius*.71*sin(a+1.62*t)
                    if not inset.contains(Point(x,y)): continue
                    path.append((x,y,.607 if sign==1 else -.326))
                if len(path)>2:
                    p.append(TUBE(path,.074,'c78839' if sign==1 else 'a65329',S.PAINT,4))
    return MOVE(S.join(p), scale=(-1,1,1))


def tiffin():
    p=[]
    for i in range(3):
        p.append(MOVE(lathe([(0,0),(7.16,0),(7.3,.24),(7.75,.27),(7.95,.54),(7.95,4.67),(7.8,4.82),
                             (7.26,4.82),(7.17,4.58),(7.17,.62),(0,.62)],30,'4e1919',LACQUER,
                            shade=[.61,.63,.81,.86,1.33,.94,1.17,.92,.63,.53,.66]),
                      (0,i*4.72,2.64 if i==0 else 0)))
        for y in (1.05,4.48):
            p.append(circle(0,i*4.72+y,2.64 if i==0 else 0,7.91,.096,GOLD,'y',36))
    p.append(MOVE(lathe([(0,0),(7.91,0),(8.11,.21),(8.16,.63),(8.08,.89),(7.71,1.17),
                         (4,1.48),(0,1.51)],34,'6e2220',LACQUER),(0,14.14,0)))
    for s in sides:
        p.append(ROD((-5.71,4.58,8.12+s*.31),(5.69,4.58,8.12+s*.31),.18,EDGE,S.WOOD,8,taper=.69))
        p.append(box((s*8.1,9,0),(1.04,14,1.63),EBONY,LACQUER,.16))
        p.append(pin((s*8.54,11,0),.72,BRASS,sign=s))
    arc=[(8.11*cos(a),15.77+7.84*sin(a),0) for a in np.linspace(0,pi,24)]
    p.append(TUBE(arc,.744,'58291f',LACQUER,10))
    for s in sides:
        p.append(box((s*8.1,14.48,0),(1.27,1.74,1.89),BRASS,S.METAL,.15))
        p.append(TUBE([(8.08*cos(a),15.77+7.84*sin(a),s*.61) for a in np.linspace(.04,pi-.04,33)],
                      .069,'c17c35',S.METAL,5))
    return S.join(p)


def lantern_core():
    p=[lathe([(8,1.26),(8,13.63),(7.81,13.63),(7.81,1.26)],48,'efd39c',PAPER),
       ROD((0,.11,0),(0,21,0),.34,EDGE,S.WOOD,12)]
    for i in range(10):
        a=tau*i/10+pi*.1
        x,z=8*sin(a),8*cos(a)
        p.append(ROD((x,.82,z),(x,14.2,z),.174,TAN,S.WOOD,7))
        blade=[]
        for t in np.linspace(.09,1,9):
            row=[]
            for u in np.linspace(-1,1,8):
                b=.64*t*t+(.08+.36*sin(pi*t)**.65)*u
                r=9.2*t*(1-.126*u*u)
                row.append((r*sin(a+b),17.81+1.22*t*u+1.18*t*t, r*cos(a+b)))
            blade.append(row)
        skin=panel(blade,'d3a060',PAPER)
        p.extend([skin,skin._replace(pos=skin.pos-[0,.068,0],tri=skin.tri[:,::-1],normal=-skin.normal)])
        p.append(TUBE([q[0] for q in blade],.098,'9c6b41',S.WOOD,5))
    for i in range(4):
        a=tau*i/4
        p.append(ROD((0,1.2,0),(8*sin(a),1.2,8*cos(a)),.22,WALNUT,S.WOOD,6))
    for y in (1.31,13.84):
        p.append(MOVE(hoop(8.29,.72,.8,(0,0,0),EDGE,'y',32,S.WOOD),(0,y,0)))
        p.append(circle(0,y,0,8.31,.122,RED,'y',36,S.FABRIC))
    p.append(ball((0,18,0),(1.11,1,1.11),RED,LACQUER))
    # 纸筒上是一只回头追尾巴的小鸭。剪影的笔画以圆筒参数包上。
    bird=Point(.0,.12).buffer(2.64,quad_segs=12)
    bird=bird.union(Point(1.05,2.02).buffer(1.51,quad_segs=10))
    bird=bird.union(Polygon([(.89,2.60),(-.88,2.32),(-.53,1.90),(.63,1.75)]))
    bird=bird.union(Polygon([(-3.36,1.61),(-1.91,1.33),(-1.05,-.65),(-1.48,-1.69)]))
    bird=bird.difference(Point(.48,2.56).buffer(.22,quad_segs=6))
    bird=bird.difference(Polygon([(-1.56,.83),(-1.12,.02),(.32,-.60),(1.39,-.38),(.47,-.89),(-.81,-.77),(-1.59,-.37)]))
    bird=bird.union(Polygon([(-.62,-2.04),(-.62,-2.76),(-1.47,-2.98),(.77,-3.02),(.44,-2.66),(.11,-2.18)]))
    if bird.geom_type=='MultiPolygon': bird=bird.buffer(.06).buffer(-.06)
    # 曲面须有中间支撑，避免大三角穿进筒里。
    parts=[]
    for j in range(-9,8):
        section=bird.intersection(rectangle(.46*j,-8,.46*(j+1),8))
        for poly in ([section] if section.geom_type=='Polygon' else section.geoms):
            if poly.geom_type!='Polygon' or poly.area<.004:continue
            q=slab(poly,.01,.08,'4c2e20',S.PAINT)
            x,y,z=q.pos.T
            a=x/8
            u,v,w=q.normal.T
            parts.append(q._replace(pos=np.c_[(8.077+z)*np.sin(a),y+6.86,(8.077+z)*np.cos(a)],
                                    normal=np.c_[u*np.cos(a)+w*np.sin(a),v,w*np.cos(a)-u*np.sin(a)]))
    return S.join(p+parts)


def kaleidoscope():
    p=[lathe([(0,-10),(4.42,-10),(4.69,-9.8),(4.72,-9.41),(4.72,4.16),
              (4.92,4.4),(4.94,9.61),(4.79,9.82),(4.37,9.8),(4.3,8.9),(0,8.9)],32,TAN,S.WOOD,axis='z',
             shade=[.5,.72,1.19,1,.95,.74,1,1.2,.78,.28,.84]),
       circle(0,0,9.58,4.63,.32,HONEY,'z',33),
       circle(0,0,4.42,4.97,.21,BRASS,'z',33),
       circle(0,0,-9.54,4.68,.16,WALNUT,'z',33)]
    # 红漆套环装在眼端，物镜端的几道铜箍在正面可见。
    p.append(MOVE(hoop(5.07,.45,3.78,(0,0,0),'702619','z',32,LACQUER),(0,0,-7.86)))
    for z,r in [(-9.62,5.05),(-6.14,5.05),(2.1,4.79),(5.29,5.02),(8.07,5.02),(9.59,5.02)]:
        p.append(circle(0,0,z,r,.139,'ca8640','z',32))
    for i in range(14):
        a=i*tau/14
        p.append(ROD((5.07*cos(a),5.07*sin(a),-9.52),(5.07*cos(a),5.07*sin(a),-6.19),.070,'a95431',S.METAL,5))
    p.append(lathe([(0,-10.043),(.98,-10.04),(1.39,-10.11),(1.71,-10.07),(2.09,-9.94)],
                   21,'332423',S.GLASS,axis='z'))
    for i in range(6):
        q=[slab([(0,0),(-2.08,3.65),(0,4.24),(2.08,3.65)],9.02,.112,
               ('61414c','705045')[i%2],S.GLASS),
           box((0,1.95,9.13),(1.61,1.42,.11),'a34323',S.WOOD),
           slab([(-1.62,2.66),(-1.51,2.43),(-1.23,2.34),(.0,2.46),(1.23,2.34),(1.51,2.43),
                 (1.62,2.66),(.81,2.71),(0,3.32),(-.81,2.71)],9.23,.117,INK,S.ROOFTILE),
           ROD((0,0,9.27),(2.17,3.73,9.27),.053,BRASS,S.METAL,6),
           slab([(0,2.02),(-.94,2.95),(0,3.76),(.94,2.95)],9.25,.105,'a74824',S.GLASS)]
        for x in (-.45,0,.45):
            q.append(box((x,1.95,9.23),(.30,.64,.12),GOLD,S.GLASS))
        p.append(MOVE(S.join(q),roll=tau*i/6))
    return MOVE(S.join(p),pitch=-.33,yaw=.62)


def blank_plaque():
    outline=[(-5.09,-7.54),(-4.77,-8.03),(-4.26,-8.20),(4.32,-8.22),(4.87,-8.07),(5.12,-7.55),
             (5.03,4.54),(4.79,5.63),(3.20,7.34),(1.69,8.19),(.63,8.40),(-1.03,8.40),
             (-2.04,8.13),(-3.95,6.75),(-4.84,5.62),(-5.05,4.61)]
    silhouette=Polygon(outline)
    hole=Point(.11,5.88).buffer(.91,quad_segs=13)
    p=[slab(silhouette.difference(hole),0,1.16,'71381e',S.WOOD)]
    grooved=rectangle(-3.68,-6.83,3.61,3.97).buffer(.17,quad_segs=4)
    for side in sides:
        outer=silhouette.buffer(-.33)
        # 包浆有连续的磨边，写字区只保留细薄的压边和木纹。
        p.append(slab(silhouette.buffer(-.07).difference(outer),.58*side,.12,'ac794b',S.BARK))
        p.append(slab(outer.difference(hole.buffer(.135)),.617*side,.125,'774323',S.WOOD))
        p.append(slab(grooved.difference(grooved.buffer(-.10)),.681*side,.017,'b98550',S.WOOD))
        p.append(circle(.11,5.88,.642*side,1.027,.112,'b48654','z',32,S.BARK))
        for j in range(36):
            x=3.78*sin(j*2.39996)
            y=6.81*cos(j*2.39996)
            if y>4.61 and abs(x)<1.49: continue
            size=.12+.54*sin(j*1.61)**4
            line=[(x+.025*sin(i*6+j),y+u*size,.683*side) for i,u in enumerate(np.linspace(0,1,4))]
            p.append(TUBE(line,.011 if j%3 else .024,('5d311d','976840','ba8753')[j%3],S.WOOD,4))
        for x,y,length,lean in [(-3.74,-5.76,2.43,.13),(-3.31,-5.92,1.13,-.10),(-2.57,-6.97,.71,.07),
                                (2.86,-5.52,1.64,-.09),(3.32,-2.91,2.06,.08),(3.46,1.22,.73,-.07),
                                (-2.99,2.05,1.34,.09),(-1.75,3.37,.59,-.15)]:
            path=[(x+lean*u+.035*sin(u*10),y+length*u,.686*side) for u in np.linspace(0,1,12)]
            p.append(TUBE(path,.025,'a57249',S.WOOD,4))
            p.append(TUBE([(px+.039,py,pz) for px,py,pz in path[1:-2]],.018,'5d341f',S.WOOD,4))
        for j,(x,y) in enumerate(((-4.88,-7.31),(-4.83,-4.16),(4.92,-6.6),(4.88,3.21),(-3.80,6.64),(.71,8.13))):
            p.append(TUBE([(x,y,.59*side),(x+.12,y-.07,.66*side),(x+.25,y-.19,.679*side)],
                          .053,('c99a61','d0a477','6c3c25')[j%3],S.BARK,4))
    return MOVE(S.join(p),pitch=-.42,roll=.12)


def almanac():
    p=[box((0,0,-.32),(17.1,19.1,.97),RED,LACQUER,.23),
       box((0,8.21,1.98),(16.89,2.36,3.8),SEAL,LACQUER,.18)]
    crest=Polygon([(-8.22,7.31),(-8.22,8.72),(-7.42,9.47),(-3.38,9.5),(-2.93,10.21),(-2.24,10.52),
                   (-1.60,10.54),(-1.11,11.17),(0,11.41),(1.1,11.18),(1.63,10.54),(2.27,10.52),
                   (2.96,10.19),(3.41,9.51),(7.45,9.49),(8.25,8.74),(8.25,7.31)])
    p.append(slab(crest,2.24,3.32,'8e2821',LACQUER))
    p.append(slab(crest.buffer(-.18).difference(crest.buffer(-.35)),3.92,.038,'be813d',S.METAL))
    p.append(slab(crest.buffer(-.23).difference(crest.buffer(-.36)),.55,.072,'9a5b31',S.METAL))
    for j in range(18):
        p.append(box((0,-.72,.14+j*.18),(16.12-.03*sin(j),16.34+.05*cos(j),.21),
                     ('e5bc81','edd19d','cda574')[j%3],PAPER,.036,roll=.0025*cos(j)))
    p.append(MOVE(sheet(16.12,16.29,3.446,PALE,3.41,-1),(0,-.72,0)))
    for x in (-5.32,5.32):
        p.append(rivet((x,8.06,3.84),.77,BRASS))
    for k in range(6):
        x=k*2.72-6.8
        p.append(ROD((x,1.31,3.465),(x,(-7.09 if k>1 else -4.94 if k==1 else -2.43),3.465),.046,'a24c38',PAPER,5))
    for k in range(5):
        y=1.31-2.10*k
        p.append(ROD((-6.8 if k<2 else -5.62 if k==2 else -3.56 if k==3 else -1.04,y,3.465),(6.8,y,3.465),.042,'b65e48',PAPER,5))
    p.append(ball((4.8,4.21,3.475),(1.07,1.07,.073),'d38637',S.PAINT,16,6))
    for a in np.arange(12)*tau/12:
        p.append(ROD((4.8+1.22*cos(a),4.21+1.22*sin(a),3.47),(4.8+1.80*cos(a),4.21+1.80*sin(a),3.47),
                     .079,HONEY,S.METAL,5))
    return MOVE(S.join(p),pitch=-.53)


def extra_drawer():
    p=[box((0,5.82,11.4),(17,11.69,1.96),WALNUT,S.WOOD,.32),
       box((0,5.91,12.4),(15.61,10.31,.64),'96502e',S.WOOD,.34),
       box((0,1.29,0),(14.34,.93,22),WOOD,S.WOOD,.14),
       box((0,5.18,-10.47),(14.3,8.68,1.04),WALNUT,S.WOOD,.11),
       box((0,5.19,-8.38),(14.28,8.41,.44),EDGE,S.WOOD,.096),
       rivet((0,6.93,12.81),1.32,'ac7634',n=16),
       circle(0,6.82,13.77,.64,.21,BRASS,'x',12),
       circle(0,4.47,13.926,2.17,.236,'c2853c','z',23),
       MOVE(sheet(7.55,6.41,.0,IVORY,1.98),(-2.57,2.22,5.26),pitch=-1.37,yaw=.16)]
    for s in sides:
        p.append(box((s*6.78,5.17,0),(.96,8.61,21.84),WALNUT,S.WOOD,.18))
        p.append(box((s*6.78,9.47,0),(.81,.19,21.57),EDGE,S.WOOD,.07))
        for y in (2.47,5.71,8.95):
            p.append(box((s*8.39,y,11.42),(.29,1.1,1.77),'ac6b3e',S.WOOD,.08))
    inset=[(-7.1,1.87,12.75),(7.1,1.87,12.75),(7.1,10.14,12.75),(-7.1,10.14,12.75)]
    p.append(TUBE(inset,.089,'bc7b4e',S.WOOD,5,True))
    return MOVE(S.join(p),pitch=-.14)


def house_bottle():
    """瓶内三层木楼，中层半间滑出。真正的透明瓶壳放最后一个图层。"""
    p=[lathe([(0,0),(6.83,0),(8.1,.33),(8.31,.67),(8,.95),(7.62,1.26),(0,1.26)],28,'577b70',S.GLASS),
       lathe([(0,28),(2.52,28),(2.93,31.72),(3.14,34.04),(2.92,34.33),(0,34.33)],20,'b16b3c',S.BARK),
       lathe([(2.6,30.02),(3.2,30.02),(3.64,30.47),(3.61,31.22),(3.45,31.62),(2.85,31.57)],28,'96bbaa',S.GLASS),
       circle(0,1.04,0,7.56,.26,'b1e7cc','y',32)]
    for j in range(4):
        p.append(circle(0,27.13+j*.39,0,3.26+.04*sin(j*pi/2),.32,RED if j%2 else OX,'y',24,S.FABRIC))
    p.append(ball((-3.33,27.79,0),(.91,1.16,1.12),SEAL,S.FABRIC))
    p.append(TUBE([(-3,28,0),(-4.48,28.74,0),(-6.71,28.15,.63),(-7.93,26.66,.94),(-9.14,26.54,1.01)],.46,RED,S.FABRIC,7))
    for j in range(2):
        ribbon=[[(x,y+v*.44,z+v*.53) for v in (-1,1)] for x,y,z in
                [(-3.6,28.01,0),(-5.84,28.24-j*.48,.44),(-7.41,26.72-j*.96,.95),(-9.3+j*.68,26.48-j*.80,1.22)]]
        front=panel(ribbon,'c33a2a' if j else 'a72722',S.FABRIC)
        p.extend([front,front._replace(pos=front.pos-[0,.056,0],tri=front.tri[:,::-1],normal=-front.normal)])
    for j in range(3):
        base=1.35+4.66*j
        p.extend([box((0,base,0),(12.35,.7,8.73),WALNUT,S.WOOD,.15),
                  box((0,base+2.37,0),(10.7,4.63,7.76),WOOD,S.WOOD,.18),
                  MOVE(gear(1.86,.41,9),(-5.47,base+2.44,0),roll=pi/2)])
        for x in (-5.36,-1.87,1.87,5.36):
            for s in sides:
                p.append(ROD((x,base,3.98*s),(x,base+4.71,3.98*s),.29,SEAL,S.WOOD,7))
                p.append(box((x,base+.65,3.98*s),(.86,.51,.86),BRASS,S.METAL))
        for x in (-3.52,0,3.52):
            for s in sides:
                p.append(box((x,base+2.61,s*3.86),(2.42,2.48,.29),GOLD,S.GLASS))
                for dx in (-.54,.54):
                    p.append(box((x+dx,base+2.57,s*4.04),(.127,2.48,.14),WALNUT,S.WOOD))
                p.append(box((x,base+2.76,s*4.04),(2.41,.176,.14),WALNUT,S.WOOD))
    p.extend([box((-7.12,8.27,.49),(4.22,4.61,6.5),WALNUT,S.WOOD,.18),
              box((-7.32,8.41,3.74),(2.72,2.44,.3),GOLD,S.GLASS),
              box((-7.32,8.41,3.93),(.17,2.52,.19),WALNUT,S.WOOD),
              box((-7.32,8.41,3.94),(2.71,.16,.18),WALNUT,S.WOOD),
              box((-7.24,10.52,.54),(4.49,.55,7.29),WOOD,S.WOOD,.13),
              box((0,15.51,0),(12.63,.66,8.98),WALNUT,S.WOOD,.13),
              box((0,16.42,0),(11.43,1.65,8.27),SEAL,S.WOOD,.12),
              box((0,17.26,0),(13.82,.71,9.81),WOOD,S.WOOD,.15),
              box((0,17.74,0),(11.29,.71,6.89),WALNUT,S.WOOD,.12),
              box((0,18.45,0),(10.68,.8,4.34),SEAL,S.WOOD,.1),
              box((0,19.32,0),(9.89,1.04,2.04),WALNUT,S.WOOD,.07),
              box((0,20.06,0),(9.68,.92,.76),WOOD,S.WOOD,.06),
              box((0,20.8,0),(10.32,.76,.8),EDGE,S.ROOFTILE,.15)])
    for x in (-5.36,-1.87,1.87,5.36):
        for s in sides:
            p.append(box((x,16.36,4.21*s),(.74,1.41,.94),WOOD,S.WOOD,.1))
            p.append(box((x,16.79,4.25*s),(1.51,.41,1.19),BRASS,S.METAL,.11))
    for s in sides:
        rows=[]
        for t in np.linspace(0,1,6):
            rows.append([((4.95+t*3.29)*x,20.8-4.94*t+1.54*t*t+1.08*abs(x)**6*t,s*t*5.24)
                        for x in np.linspace(-1,1,15)])
        roof=panel(rows,'52494e',S.ROOFTILE)
        if roof.normal[:,1].mean()<0: roof=roof._replace(tri=roof.tri[:,::-1],normal=-roof.normal)
        p += [roof,roof._replace(pos=roof.pos-[0,.11,0],tri=roof.tri[:,::-1],normal=-roof.normal)]
        for col in range(15): p.append(TUBE([q[col] for q in rows],.142,'483637',S.ROOFTILE,5))
        p.append(TUBE(rows[-1],.25,EDGE,S.WOOD,7))
    shell=lathe([(7.7,.62),(9.78,1.9),(11.52,4.22),(12.38,7.31),(12.71,10.72),(12.4,14.61),
                 (11.44,17.69),(9.93,20.24),(7.92,22.42),(4.29,24.74),(3.38,25.91),
                 (3.15,27.43),(3.03,30.46)],34,'97c8bb',S.GLASS)
    # 外壳自带反光弧，内层不重复画玻璃。材质通透度由运行时控制。
    shell=shell._replace(cls=np.full(len(shell.pos),GLASS_LAYER,dtype=np.uint8))
    p.append(shell)
    return S.join(p)


GLASS_LAYER=28


def gilt_cage():
    """活鸟按原网格索引分离翅膀和笼门，造型和三角顺序须与 w152 一致。"""
    p=[lathe([(0,0),(10.93,0),(11.74,.41),(11.95,.96),(11.37,1.37),(11.05,1.64),(11.32,2.06),
              (11.55,2.79),(11.04,3.06),(9.86,3.15),(9.61,2.22),(0,2.22)],36,'5b2920',LACQUER),
       ROD((-10.54,10.4,.0),(10.54,10.4,0),.47,EDGE,S.WOOD,11),
       lathe([(0,26.8),(3.03,26.8),(3.42,27.16),(3.39,27.72),(2.61,28.23),(1.4,28.71),
              (1.06,29.72),(.72,30.48),(0,30.68)],23,BRASS),
       TUBE([(0,29.9,0),(.08,31.4,0),(1.6,32.73,0),(2.28,34.24,0),(2.02,35.17,0),
             (.46,36.12,0),(-1.39,35.47,0),(-2.03,34.02,0)],.34,HONEY,S.METAL,8)]
    for y,r,t in [(.73,11.86,.22),(2.6,11.49,.24),(3.26,10.46,.26),(21.5,9.45,.22),(26.4,4.48,.31)]:
        p.append(circle(0,y,0,r,t,GOLD,'y',36))
    for i in range(24):
        a=tau*i/24
        z=cos(a)
        row=[(10.48,3.12),(10.5,10.4),(10.29,16.26),(9.45,21.5),(8.53,23.42),(6.74,25.35),(4.48,26.4),(2.42,27.38)]
        if z>.79: row=row[3:]
        p.append(TUBE([(r*sin(a),y,r*z) for r,y in row],.161,GOLD,S.METAL,6))
        p.append(ball((11.32*sin(a),1.86,11.32*z),(.45,.48,.32),HONEY,S.METAL,7,4,yaw=a))
    arc=[(-7.43,3.13,7.45),(-7.43,14.12,7.45)]
    arc.extend([(-7.43*cos(a),14.12+7.38*sin(a),7.45) for a in np.linspace(.11,pi,17)])
    arc.append((7.43,3.14,7.45))
    p.append(TUBE(arc,.324,BRASS,S.METAL,7))
    # 门扇以右边的竖线为铰轴。展开后门沿不穿过鸟或正面净空。
    door=[TUBE([(x+7.43,y,0) for x,y,z in arc],.27,HONEY,S.METAL,7)]
    door.append(ROD((0,3.14,0),(14.86,3.14,0),.31,BRASS,S.METAL,7))
    for i in range(1,6):
        x=i*14.86/6
        door.append(ROD((x,3.18,0),(x,14.12+max(0,7.38**2-(x-7.43)**2)**.5,0),.14,GOLD,S.METAL,6))
    p.append(MOVE(S.join(door),(-7.43,0,7.45),yaw=-2.07))
    # 坚持留在栖木上的小鸟。
    p.extend([ball((0,14.51,-.38),(3.94,4.25,5.04),IVORY,S.FABRIC,18,11,pitch=-.22),
              ball((.49,18.21,2.56),(3.09,3.03,3.06),'e49c38',S.FABRIC,18,11),
              ball((.7,17.83,5.28),(1.5,.63,1.57),'d5601c',LACQUER,12,7)])
    for s in sides:
        p.extend([ball((s*3.03,14.82,-1.29),(1.06,2.43,4.12),HONEY,S.FABRIC,14,8,pitch=-.34,yaw=.31*s),
                  ball((s*1.67+.58,18.98,4.98),.58,INK,S.GLASS),
                  ball((s*1.67+.66,19.18,5.43),.154,IVORY,S.GLASS,7,4),
                  ball((s*1.36,10.74,.09),(1.08,.62,1.1),'c5722b',LACQUER,10,6)])
        for j in range(3): p.append(ball((s*(.94+.44*j),10.49,.51),(.21,.37,.39),COPPER,S.WOOD,7,4))
    cage=S.join(p)
    # 同材质组统一调色，让原索引、UV 和翅膀分段继续对应。
    gain=np.ones(32)
    gain[S.FABRIC]=1.06
    gain[S.METAL]=1.045
    gain[LACQUER]=.96
    return cage._replace(tint=cage.tint*gain[cage.cls,None])


def house_scroll():
    p=[]
    for s in sides:
        x=s*23
        p.extend([MOVE(lathe([(0,-18),(1.39,-18),(1.86,-17.64),(1.92,-16.02),(1.84,16.12),
                             (1.93,17.65),(1.3,18),(0,18)],28,EBONY,LACQUER),(x,0,0)),
                  MOVE(hoop(2.16,.42,30.21,(0,0,0),'4f2c24','y',27,LACQUER),(x,0,0))])
        for y in (-10,0,10):
            band=lathe([(2.15,-.19),(2.23,-.08),(2.23,.08),(2.15,.19)],16,'a96b32',S.METAL)
            p.append(MOVE(band,(x,y,0)))
            for angle in (0,pi):
                motif=[(x+2.24*sin(angle+.31*sin(t)),y+.76*cos(t),2.24*cos(angle+.31*sin(t)))
                       for t in np.arange(8)*tau/8]
                p.append(TUBE(motif,.078,'b87b37',S.METAL,3,True))
        for t in sides:
            p.extend([ball((x,t*18.23,0),(1.31,1.55,1.31),GOLD,S.METAL,14,8),
                      MOVE(hoop(2.19,.42,1.34,(0,0,0),BRASS,'y',26),(x,t*16.28,0)),
                      circle(x,t*17.09,0,1.95,.21,HONEY,'y',24),
                      circle(x,t*15.51,0,2.07,.15,GOLD,'y',24)])
    p.append(box((0,0,-.46),(45.4,30,.49),'cf985d',PAPER,.133))
    for s in sides:
        p.append(box((0,s*14.01,-.18),(45.4,1.78,.124),SEAL,LACQUER))
        for x in np.linspace(-18,18,7):
            p.append(TUBE([(x+1.72*sin(a),s*14+.46*sin(2*a),-.079) for a in np.arange(17)*tau/17],
                          .06,HONEY,S.METAL,4,True))
    # 两条贯穿廊桥，屋檐逐排重复。中间只画一间受光的房。
    for x in (-8.4,8.4):
        p.append(box((x,0,-.118),(2.36,26.21,.26),'e5b576',PAPER))
        for s in sides:p.append(box((x+s*1.08,0,.04),(.18,26.18,.16),WALNUT,S.WOOD))
        for y in (-7.9,-2.61,2.61,7.9): p.append(box((x,y,.16),(2.56,.43,.27),WOOD,S.WOOD))
    for i in range(-4,5):
        x=4.56*i+np.sign(i)*(2.22 if abs(i)>=2 else 0)
        for j in range(-2,3):
            y=j*5.23
            lit=i==j==0
            p.append(box((x,y-.39,-.01),(4.08,3.62,.47),'ffd31f' if lit else '9e603c',S.WOOD))
            for s in sides:
                p.append(box((x+s*1.85,y-.29,.25),(.26,3.89,.3),WALNUT,S.WOOD))
                p.append(box((x+s*.84,y-.78,.25),(1.34,1.97,.24),'ffe818' if lit else '985e39',S.GLASS))
                p.append(box((x+s*.84,y-.78,.45),(.126,1.97,.18),HONEY if lit else WOOD,S.WOOD))
            p.append(box((x,y-.6,.42),(3.64,.122,.18),WALNUT,S.WOOD))
            p.append(box((x,y-2.17,.31),(4.11,.24,.24),WOOD,S.WOOD))
            roof=slab([(-2.37,.75),(-1.9,.47),(1.88,.47),(2.37,.75),(2.09,1.02),(1.42,2.05),
                       (1.45,2.27),(-1.42,2.27),(-1.42,2.05),(-2.12,1.02)],.44,.43,'904e22' if lit else '75432b',S.ROOFTILE)
            p.append(MOVE(roof,(x,y,0)))
            if lit:
                for s in sides:
                    p.append(box((s*2.01,0,.766),(.25,4.82,.128),'ffca0d',S.METAL))
                    p.append(box((0,s*2.25,.771),(3.95,.22,.132),'ffb011',S.METAL))
            for k in ((-1,0,1) if lit else (-1,1) if j%2==0 else (0,)):
                p.append(box((x+k*.8,y+1.42,.68),(.14,1.45,.12),'c88b47' if lit else '9d6036',S.ROOFTILE))
    # 背面的床像纸背的淡墨平面图，保留床头、枕头和被褥的层次。
    bed=rectangle(-2.15,-3.5,2.15,3.5).buffer(.23,quad_segs=3)
    p.append(slab(bed.difference(bed.buffer(-.16)),-.73,.047,'8a5839',PAPER))
    p.append(slab(rectangle(-1.91,2.29,1.91,3.15).buffer(.12,quad_segs=2),-.724,.038,'af784d',PAPER))
    p.append(slab(rectangle(-1.78,.71,1.78,1.93).buffer(.16,quad_segs=2),-.727,.037,'b38858',PAPER))
    p.append(slab(rectangle(-1.86,-3.11,1.86,.29),-.729,.036,'a16d45',PAPER))
    for x in (-1.52,-.76,0,.76,1.52):
        p.append(ROD((x,-2.89,-.752),(x+.09,-.04,-.752),.034,'be8e5c',PAPER,4))
    return MOVE(S.join(p),pitch=-.33)


MODELS=[door_stud,tassel,window_paper,burr_puzzle,bamboo_copter,inkstick,tea_toad,eight_rings,
        shadow_general,tiffin,lantern_core,kaleidoscope,blank_plaque,almanac,extra_drawer,
        house_bottle,gilt_cage,house_scroll]
