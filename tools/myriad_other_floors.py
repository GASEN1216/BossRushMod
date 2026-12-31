"""万间檐上、井底和鼓楼。统一对接原点和通道，按有效掩体布置物件。"""
from math import sin,cos,pi,tau
import numpy as np
from dataclasses import replace
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_machine import lathe,ring,gear,torus,box,BLACK,RED,RUB,BRASS,IRON,COPPER,LACQUER,PAPER,INK
from myriad_rooms import (HANGING_LAMPS,lantern_beam,BARK,TEA,BLOOD,SLATE,BONE,RUSSET,TILE,DIRECTIONS,port_wall,half_bridge,furnish,floor,
                          wellhead,boxes,forge,tile_rect)
from myriad_interiors import (JADE,MILK,MOSS,GOLD,CELADON,BLUE,INDIGO,rod,tuck,jar,tabletop,tea,gong,combat_rack,
                              mirror,shelf,gate,writing)
from myriad_papercuts import lantern
from myriad_trim import flake,stone,mat,spill
from myriad_blockout import Block
from myriad_span import balcony,landings
from myriad_city import opening,WIDTH,cutouts

def railing(name,cut=None):
    p=[]
    for side in (-1,1):
        if cut and side in cut:
            near,far=cut[side]
            for a,b in ((2.8,near),(far,9.87)):
                if b<=a:continue
                for y in (.208,.717,1.04):
                    p.append(box((side*(a+b)*.5,y,9.776),(b-a,.147 if y>1 else .09,.184),BLOOD if y>1 else BARK))
                for x in ([a+.13] if b-a<.57 else np.linspace(a+.13,b-.13,3)):
                    p.extend([box((side*x,.562,9.77),(.19,1.124,.229),RED),
                              box((side*x,1.162,9.77),(.232,.094,.253),COPPER,S.METAL)])
            continue
        bars=[]
        for y in (.208,.717,1.04):
            bars.append(box((side*5.733,y,9.776),(8.278,.147 if y>1 else .09,.184),BLOOD if y>1 else BARK))
        for i in range(5):
            x=side*(1.71+i*2.014)
            bars.extend([box((x,.572,9.77),(.212,1.144,.252),RED),
                      box((x,.171,9.77),(.354,.342,.366),SLATE,S.ROCK),
                      box((x,1.16,9.77),(.318,.101,.307),COPPER,S.METAL)])
            if i==4:continue
            x+=side*1.007
            bars.append(box((x,.464,9.77),(.275,.275,.132),COPPER,S.METAL,roll=pi/4))
            for j in (-.61,.61):bars.append(box((x+j,.498,9.77),(.071,.996,.089),TEA))
        p.append(opening(S.join(bars),WIDTH['roof']))
    # 灯保持原世界位置，门外立柱后移，铜铰横臂接住灯钩。
    post=2.93 if cut and 1 in cut else 3.529
    p.extend([box((post,1.524,9.77),(.164,3.048,.194),BLOOD,b=.026),
              box((post,2.995,9.374),(.169,.198,1.555),INK,b=.018),
              box(((post+2.374)*.5,2.983,8.914),(post-2.124,.168,.173),BLOOD),
              box((2.374,2.985,8.916),(.141,.221,.212),BRASS,S.METAL),
              box((post,3.153,9.78),(.294,.174,.383),COPPER,S.METAL)])
    return S.join(p)

def ridge(beast=False):
    p=[box((0,.296,0),(5.99,.585,.916),TILE,S.ROOFTILE,.056),
       box((0,.628,0),(5.98,.168,1.076),'4c5159',S.ROOFTILE,.028)]
    for j in range(15):
        x=(j-7)*.397
        p.append(box((x,.725,0),(.386,.247,.544),'51484d' if j%2 else '443e45',S.ROOFTILE,.095))
        for s in (-1,1):
            p.append(box((x,.312,s*.468),(.226,.217,.066),BARK,S.ROOFTILE,roll=pi/4))
    for s in (-1,1):
        for j in range(3):
            p.append(box((s*(2.52+j*.176),.893+j*.079,0),(.235,.209,.47),COPPER if j==2 else INK,S.METAL,.041,roll=s*.196))
    return S.join(p)

def finial():
    # 屋脊蹲兽。张开的喙，两翼向后卷。
    p=[box((0,.12,0),(1.59,.24,1.538),INK,S.ROOFTILE,.044),
       lathe([(.62,.231),(.55,.48),(.64,.759),(.329,1.16),(.14,1.18)],12,'77604a',S.METAL),
       S.place(lathe([(.294,0),(.503,.301),(.378,.69),(.06,.779)],12,BRASS),(0,.942,-.179)),
       box((0,1.279,-.683),(.626,.125,.486),COPPER,S.METAL,.049,pitch=.157),
       box((0,1.133,-.667),(.554,.095,.368),COPPER,S.METAL,.026,pitch=-.064)]
    for s in (-1,1):
        p+= [box((s*.287,1.403,-.55),(.13,.149,.074),INK,S.GLASS,.027),
             rod((s*.19,1.56,0),(s*.329,1.957,.297),.082,BRASS,S.METAL)]
        for j in range(4):
            p.append(box((s*(.51+.062*j),.766+.105*j,.019+.191*j),(.169,.631,.37),BRASS if not j%2 else COPPER,S.METAL,.071,pitch=.456))
    return S.join(p)

def banner(index):
    p=[box((0,.164,0),(1.018,.328,1),SLATE,S.ROCK,.047),
       rod((0,.28,0),(0,4.36,0),.101,BARK),
       rod((-.207,3.993,0),(1.47,3.993,0),.055,COPPER,S.METAL),
       S.place(lathe([(.16,0),(.161,.191),(.001,.53)],8,GOLD),(0,4.191,0))]
    for j in range(9):
        x=.155+j*.146
        z=.134*sin(j*.847)
        h=2.119-.467*abs(j-4)/4
        p.extend([box((x,3.99-h/2,z),(.156,h,.102),[BLOOD,RED,RUB,RED][j%4] if not index else [BLUE,JADE,INDIGO,BLUE][j%4],S.FABRIC),
                  box((x,4.041-h,z),(.157,.063,.118),GOLD,S.FABRIC)])
    return S.join(p)

def drying(packed,index):
    p=[rod((-4.568,2.262,0),(4.568,2.262,0),.088,TEA)]
    for s in (-1,1):
        p.extend([rod((s*4.237,.184,-.457),(s*4.237,2.303,.041),.079,BARK),
                  rod((s*4.237,.184,.457),(s*4.237,2.303,-.041),.079,BARK),
                  box((s*4.237,.147,0),(.354,.294,1.075),SLATE,S.ROCK,.038)])
    if not packed:
        for j in range(3):
            x=(j-1)*2.677
            c=[BLOOD,JADE,'ab6f45',INDIGO,BONE][j+index*2]
            p.append(box((x,1.359,0),(2.452,1.936,.207),c,S.FABRIC,.067))
            for sign in (-1,1):
                p.append(box((x,1.388,sign*.11),(1.167,1.167,.018),BONE,S.FABRIC,roll=pi/4))
                p.append(box((x,1.388,sign*.127),(.97,.97,.026),c,S.FABRIC,roll=pi/4))
                for y in (.518,.604,2.18):p.append(box((x,y,sign*.119),(2.42,.049,.024),MILK,S.FABRIC))
    # N01 的四十七块牌，挂在第一副架上方。
    if index==0:
        p.append(rod((-4.239,2.858,0),(4.239,2.858,0),.054,TEA))
        for s in [-1,1]:p.append(rod((s*4.237,2.198,0),(s*4.237,2.916,0),.069,BARK))
        for j in range(47):
            x=(j-23)*.167
            p.extend([box((x,2.632,0),(.134,.409,.064),BONE if j%3 else RUSSET),
                      box((x,2.652,0),(.035,.179,.071),TEA)])
    return S.join(p)

def lookout():
    p=[box((0,.136,0),(1.623,.272,1.656),SLATE,S.ROCK,.049)]
    for j in range(3):
        a=j*tau/3
        p.append(rod((.693*cos(a),.246,.693*sin(a)),(0,1.263,0),.074,TEA))
    p.extend([S.place(gear(.332,.118,13),(0,1.104,0)),
              rod((0,1.19,0),(0,1.417,0),.137,COPPER,S.METAL)])
    for s in (-1,1):
        p.append(box((0,1.514,.255*s),(1.537,.362,.386),INK,S.METAL,.075))
        for j in range(3):
            x=j*.494-.546
            p.append(S.place(lathe([(.186,-.083),(.223,-.06),(.223,.058),(.185,.077)],12,BRASS,axis='x'),(x,1.51,s*.255)))
        p.append(S.place(lathe([(.185,.768),(.001,.772)],12,'436978',S.GLASS,axis='x'),(0,1.513,s*.255)))
    return S.join(p)

def roof(name,blocks,seed,alt):
    p=[];covers=[b for b in blocks if b.kind=='cover']
    for i,b in enumerate(covers):
        wide=b.w>=b.d
        if name in ('东瓦','西瓦','回脊顶'):
            m=ridge()
            v=m.pos.copy()
            v[:,1]+=.226*np.maximum(np.abs(v[:,0])-1.631,0)**2
            m=S.settle(m,v)
            if name=='回脊顶':m=S.join([m,*[S.place(lathe([(.19,0),(.246,.17),(.041,.568)],8,BRASS),(s*2.64,1.146,0)) for s in [-1,1]]])
        elif name=='脊兽顶':m=finial() if i<2 else ridge()
        elif name=='垂花顶':
            m=S.join([ridge(),*[S.place(lathe([(.062,0),(.302,.103),(.218,.249),(.321,.367),(.041,.561)],8,BRASS),(x,.806,0)) for x in (-2,-1,0,1,2)],
                      *[S.place(torus(.272,.063,COPPER,sides=8,loops=3),(x,1.102,0)) for x in (-2,-1,0,1,2)]])
        elif name=='水槽顶':m=furnish('老石槽',(8,.94,1.36),seed+i,(0,0,0))
        elif name=='烟囱顶':
            m=S.join([box((0,.82,0),(1.28,1.64,1.28),'684e42',S.BRICK,.042),
                      box((0,1.635,0),(1.48,.187,1.48),SLATE,S.ROCK),
                      box((0,1.735,0),(1.116,.044,1.116),INK),
                      *[box((.234*j,1.784,0),(.081,.083,1.221),IRON,S.METAL) for j in range(-2,3)]])
        elif name=='风旗顶':
            p.append(S.place(banner(i),(b.x-.639,0,b.z)));continue
        elif name=='檐门':
            if i==2:m=furnish('木条长凳',(3,1,1.5),seed,(0,0,0))
            else:
                p.extend([box((b.x,.356,b.z),(1.501,.713,1.702),SLATE,S.ROCK,.093),
                          box((b.x,2.289,b.z),(.703,3.77,.678),RED,b=.063)])
                for y in [.781,1,3.403,3.841]:p.append(box((b.x,y,b.z),(.887,.144,.869),BRASS,S.METAL,.018))
                continue
        elif name=='晒台':
            p.append(S.place(drying(alt,i),(b.x,0,b.z),yaw=-pi/2));continue
        elif name=='天桥':
            m=S.join([box((0,.54,0),(.51,1.08,.51),RED),box((0,1.13,0),(.658,.16,.66),BRASS,S.METAL)])
        elif name=='千里镜':m=lookout() if not i else furnish('木条长凳',(3,1,1),seed,(0,0,0))
        elif name=='四角院':m=furnish(['花坛','花坛','竹篱菜畦','开花灌木'][i],(3,1,3),seed+i,(0,0,0))
        else:raise KeyError(name)
        if (name=='脊兽顶' and i<2) or (name=='千里镜' and i==0):
            p.append(S.place(tuck(m,b),(0,.539,0)))
            p.append(box((b.x,.286,b.z),(b.w,.574,b.d),SLATE,S.ROCK,.048))
            for a in (0,pi/2,pi,pi*1.5):
                p.append(S.place(box((0,.437,.974),(1.861,.103,.181),BRASS,S.METAL),(b.x,0,b.z),yaw=a))
            continue
        p.append(tuck(m,b,0 if wide else -pi/2))
    if name=='檐门':
        p.extend([box((0,3.85,4),(8.101,.414,.849),BLOOD,b=.05),box((0,3.622,4),(6.942,.142,.881),COPPER,S.METAL),
                  box((0,3.387,4),(2.783,.64,.658),INK,b=.05)])
        for i in (-1,1):
            p.append(S.place(lantern('exit'),(i*1.938,2.62,4)))
            for j in range(2):
                p.append(box((i*3,4.069+j*.217,4),(2.618,.227,1.444+j*.566),TEA))
        m=S.join([box(((j-11.5)*.406,4.56,4),(.402,.219,2.92),TILE,S.ROCK) for j in range(24)])
        v=m.pos.copy();v[:,1]+=.145*np.maximum(abs(v[:,0])-2.49,0)**2
        p.append(S.settle(m,v))
    if name=='天桥':
        p.extend(bascule(not alt))
        p.extend(balcony())
    return S.join(p)

def bascule(raised):
    p=[]
    angle=1.067 if raised else 0
    for s in (-1,1):
        leaf=[]
        for j in range(12):
            z=-s*(j+.5)*.41
            leaf.append(box((0,-.119,z),(5.6,.238,.4),TEA if j%2 else RUSSET,S.WOOD,.017))
            for side in (-1,1):leaf.append(box((side*2.416,-.003,z),(.096,.019,.088),BRASS,S.METAL))
        for side in (-1,1):
            x=side*3.55
            leaf.extend([box((side*2.675,-.112,-s*2.46),(.098,.242,4.942),BRASS,S.METAL),
                         box((side*1.291,-.347,-s*2.45),(.264,.257,4.912),BARK,S.WOOD,.021),
                         box((side*1.262,-.26,-s*4.717),(.479,.491,.385),COPPER,S.METAL,.032)])
            for j in range(3):
                leaf.append(rod((side*1.3,-.466,-s*(j*1.54+.186)),(-side*1.3,-.466,-s*(j*1.54+1.723)),.074,IRON,S.METAL))
            p.extend([box((x,1.797,s*5.128),(.432,3.659,.61),BLOOD,b=.027),
                      box((x,3.651,s*5.128),(.762,.165,.859),INK,b=.036),
                      box((x,3.799,s*5.128),(.462,.148,.562),BRASS,S.METAL),
                      rod((x,2.622,s*5.16),(x,.19,s*6.716),.138,TEA),
                      S.place(gear(.45,.219,13),(x+side*.299,3.095,s*5.02),roll=pi/2),
                      S.place(gear(.431,.233,14),(x+side*.312,.423,s*5.128),roll=pi/2),
                      box((x,.19,s*6.716),(.491,.371,.491),COPPER,S.METAL)])
            for dx in (.23,.315):
                p.append(rod((x+side*dx,3.166,s*4.916),(side*2.711,4.334*sin(angle)-.058,s*(4.925-4.334*cos(angle))),.034,IRON,S.METAL))
            for j in range(3):
                p.append(box((x,1.103+j*.76,s*5.128),(.46,.104,.689),BRASS,S.METAL))
        p.append(rod((-3.754,-.133,s*4.931),(3.754,-.133,s*4.931),.199,IRON,S.METAL))
        for j in range(9):
            x=(j-4)*.731
            p.append(rod((x-.274,-.136,s*4.931),(x+.274,-.136,s*4.931),.225,BRASS if j%2 else COPPER,S.METAL))
        p.append(S.place(S.join(leaf),(0,0,s*4.925),pitch=s*angle))
    return p

def eave_trim(name,d,i):
    # 瓦垄跨越底枋，外缘的翼角斜出，留整条门轴净空。
    p=[]
    main=(i%2==0 if name=='东瓦' else i%2==1 if name=='西瓦' else True)
    for sign in (-1,1):
        for j in range(6):
            x=sign*(2.181+j*1.371)
            lift=max(abs(x)-6.216,0)**2*.156
            p.extend([box((x,-.921+.61*lift,9.854),(.86,.291,1.08),BLOOD),
                      box((x,-.639+.67*lift,10.08),(1.377,.245,1.309),RUSSET),
                      box((x,-1.79+.38*lift,9.543),(1.376,1.722,.381),TEA),
                      box((x,-1.546+.38*lift,9.747),(.784,.673,.045),'e09a4c' if j%3 else 'a8683e',PAPER)])
        # 脊端及嘲风，正脊方向较高，沿翘角长出，正面可判断走向。
        x=sign*9.216
        y=1.295 if main else .626
        p.extend([box((x,.486,9.866),(.381,1.662,.528),BARK),
                  box((x,1.023,10.332),(.291,.41,1.975),INK,S.ROOFTILE,pitch=-.59)])
        for j in range(4):
            p.append(box((x+sign*j*.104,y+j*.216,10.163+j*.238),(.387,.345,.603),BRASS if j==3 else TILE,S.ROOFTILE,pitch=-.423))
        for j in range(3):
            p.append(box((x-sign*.372*j,-1.316+.219*j,9.975),(.332,.292,.822),BARK))
    return S.place(S.join(p),yaw=d)

def drawdeck(name,blocks,rng):
    # 屋面留出瓦沟和四面檐口，走面统一为 0。
    initial=floor(blocks,rng)
    if name in ('晒台','四角院','天桥'):return initial
    trim=initial._replace(tri=initial.tri[~np.all(initial.cls[initial.tri]==S.PLANKS,axis=1)])
    p=[trim]
    for i in range(40):
        x=(i-19.5)*.5
        c=W.tone(['393a42','3c3b43','41424b','444550'][i%4],rng,.06)
        p.append(tile_rect(x,-.006,0,.498,20,c,S.ROOFTILE))
        p.append(box((x-.201,-.004,0),(.072,.063,19.951),'56545a',S.ROOFTILE))
        for j in range(12):
            p.append(tile_rect(x,-.003,j*1.67-9.55,.466,.024,'23232c',S.ROOFTILE))
    for d in DIRECTIONS:
        e=[]
        for s in [-1,1]:
            e.extend([box((s*5.781,-.213,10.374),(8.675,.158,1.135),TILE,S.ROOFTILE,pitch=.389),
                      box((s*5.616,-.491,10.194),(8.251,.303,.35),BLOOD)])
            for i in range(21):
                x=s*(1.741+i*.401)
                e.append(box((x,-.144,10.414),(.132,.155,1.198),'57525a',S.ROOFTILE,pitch=.389))
                e.append(S.place(lathe([(.106,.014),(.017,.072)],6,COPPER,S.METAL),(x,-.372,10.946),pitch=pi/2))
        e=S.join(e);v=e.pos.copy()
        v[:,1]+=.156*np.maximum(np.abs(v[:,0])-6.216,0)**2
        p.append(S.place(S.settle(e,v),yaw=d))
        p.append(eave_trim(name,d,DIRECTIONS.index(d)))
    base=S.join(p)
    if name=='西瓦':
        # 东西两坡瓦沟相互垂直。
        return S.join([p[0],S.place(S.join(p[1:]),yaw=pi/2)])
    return base

def make(room,blocks,seed,variant):
    key,name,contents=room
    rng=np.random.default_rng(seed)
    eaves=key.startswith('roof')
    tower=key.startswith('tower')
    fence=eaves or name.endswith('台') and not tower
    bridge=name=='天桥'
    if bridge:
        # 中段由左右两片悬桥承担。固定落脚面只到铰链。
        blocks=[b for b in blocks if b.kind!='floor']+list(landings())
    if eaves:
        deck=drawdeck(name,blocks,rng)
        furniture=roof(name,blocks,seed,variant)
    else:
        deck=industrial(name,blocks,rng,tower)
        furniture=works(name,blocks,seed,variant,tower)
    structure=[];lights=[]
    for i,d in enumerate(DIRECTIONS):
        if bridge and i%2:continue
        if fence:
            wall=railing(name,cutouts(key,i))
            spot=(2.374,2,8.914)
        else:
            wall=port_wall('square' if tower else 'bars','ffc86c' if tower else '84b4bf',[.69,.262,.432,.887][i])
            if not tower:wall=opening(wall,WIDTH['well'])
            spot=HANGING_LAMPS[i]
            structure.append(lantern_beam(i))
        structure.extend([S.place(wall,yaw=d),S.place(half_bridge(),yaw=d)])
        label='exit' if name=='檐门' else 'chief' if tower else 'treasure' if name in ('四角院','南库','北库') else 'common'
        lights.append(S.place(S.place(lantern(label),spot),yaw=d) if fence else S.place(lantern(label),spot))
    result={'deck':deck,'structure':S.join(structure),'lights':S.join(lights)}
    if furniture is not None:result['furniture']=furniture
    if name!='空屋':result['containers']=boxes(blocks,seed)
    return result

def industrial(name,blocks,rng,tower):
    # 井底由铁夹板、大铆钉、冷光的深缝和铜轨构成。鼓楼保留四方鼓钉图样。
    base=floor(blocks,rng)
    if tower:
        p=[base]
        for d in DIRECTIONS:
            for i in range(16):
                x=(i-7.5)*.811
                p.append(S.place(box((x,.009,6.271),(.14,.015,.14),BRASS,S.METAL,roll=0,yaw=pi/4),yaw=d))
            p.append(S.place(tile_rect(0,.011,6.462,12.966,.064,BRASS,S.METAL),yaw=d))
        return S.join(p)
    mat=base.tint.copy();mat[base.cls==S.PLANKS]*=[.36,.55,.65]
    p=[base._replace(tint=mat)]
    for b in blocks:
        if b.kind!='floor':continue
        n,k=round(b.w/1.621),round(b.d/1.35)
        w,h=b.w/n,b.d/k
        for i in range(n):
            for j in range(k):
                x=b.x+(i-(n-1)/2)*w
                z=b.z+(j-(k-1)/2)*h
                c=W.tone(rng.choice(['484148','3c3940','43424b','504948']),rng,.085)
                p.append(tile_rect(x,.002,z,w-.036,h-.023,c,S.METAL))
                if (i+j)%3==0:
                    p.append(tile_rect(x+w*.451,.003,z+h*.438,.094,.096,COPPER,S.METAL))
    # 铜轨在井口两侧收住。
    for d in DIRECTIONS:
        for s in (-1,1):
            p.append(S.place(box((s*4.51,.012,7.25),(5.101,.019,.158),COPPER,S.METAL),yaw=d))
            p.append(S.place(box((s*4.51,.017,7.468),(5.102,.018,.064),'619fa3',PAPER),yaw=d))
            for i in range(7):
                p.append(S.place(box((s*(2.3+.703*i),.029,7.304),(.127,.041,.327),BRASS,S.METAL),yaw=d))
            if name.endswith('台'):
                # 滑道沿桥两侧连续穿过整排台面，留出中央升斗与抽轴的活动范围。
                x=s*1.29*(WIDTH['well']-.012)/2.98
                p.append(S.place(box((x,.011,8.737),(.242,.021,2.526),COPPER,S.METAL),yaw=d))
                p.append(S.place(box((x,.024,8.737),(.063,.009,2.519),IRON,S.METAL),yaw=d))
                for z in (7.774,9.248):
                    p.append(S.place(box((x,.029,z),(.341,.038,.125),BRASS,S.METAL),yaw=d))
    return S.join(p)

def spindle(index,packed=False):
    p=[lathe([(.99,0),(.99,.18),(.69,.19),(.69,1.57),(.971,1.59),(.963,1.739),(.226,1.74),(.221,1.463)],14 if packed else 16,TEA,S.WOOD),
       S.place(gear(.834,.151,14),(0,1.76,0))]
    for j in range(6):
        p.append(S.place(torus(.716,.113,IRON if index%2 else COPPER,sides=8 if packed else 9,loops=3),(0,.313+j*.217,0)))
    return S.join(p)


def line_shaft(index):
    # 轴库。两座长床沿主轴排布，一座收线，一座放线，正北是低矮的换向卷筒。
    # 轮立在轴端，铜齿只落在啮合的外圈，铁芯和刹带保持低明度。
    if index==1:
        p=[box((0,.094,0),(4,.188,1.896),BARK),
           W.rod((-1.96,.576,0),(1.96,.576,0),.221,IRON,S.METAL,10)]
        for t in (-1,1):
            x=t*1.712
            p.extend([box((x,.383,0),(.324,.663,1.387),BLACK),
                      box((x,.672,0),(.398,.157,1.178),COPPER,S.METAL),
                      W.rod((x,.576,0),(x+t*.347,.576,0),.153,BRASS,S.METAL,9)])
            p.append(W.rod((t*1.247,.576,0),(t*1.395,.576,0),.443,IRON,S.METAL,12))
        p.append(W.rod((-1.22,.576,0),(1.22,.576,0),.333,INK,S.METAL,12))
        for j in range(13):
            x=(j-6)*.188
            p.append(W.rod((x-.087,.576,0),(x+.087,.576,0),.374,TEA if j%4 else COPPER,S.METAL,9,False))
        return S.join(p)
    sign=-1 if index==0 else 1
    p=[]
    for t in (-1,1):
        p.extend([box((0,.093,t*.793),(8.986,.186,.384),BLACK),
                  box((0,.209,t*.793),(8.993,.052,.279),COPPER,S.METAL)])
        for x in (-4.13,-2.13,.083,2.62,4.127):
            p.append(box((x,.249,t*.793),(.178,.052,.366),IRON,S.METAL))
    h=.965
    # 轴瓦、环箍和立柱。大轮与小轮同模数，齿间留咬入量。
    for x,r,num,phase in [(-3.52,.855,18,0),(-2.131,.6175,13,pi/13)]:
        p.extend([box((x,.198,0),(.829,.152,1.834),IRON,S.METAL),
                  box((x,.61,-.27),(.44,.941,.681),RED),
                  box((x,1.07,-.27),(.53,.149,.795),COPPER,S.METAL),
                  W.rod((x,h,-.851),(x,h,.909),.126,IRON,S.METAL,9),
                  S.place(gear(r,.159,num,COPPER if phase else 'c99a56'),(x,h,.657),pitch=pi/2,roll=phase),
                  W.rod((x,h,.748),(x,h,.939),.177,BRASS,S.METAL,8)])
    # 卷线轴横向贯穿两座分体鞍架，末端是刀口向内的垂直大轮。
    p.append(W.rod((-1.81,h,0),(4.443,h,0),.167,IRON,S.METAL,12))
    for x in (-.76,3.095):
        p.extend([box((x,.311,0),(.56,.302,1.985),IRON,S.METAL),
                  box((x,.615,0),(.41,.634,.746),BLOOD),
                  W.rod((x-.233,h,0),(x+.233,h,0),.314,'477076',S.METAL,12)])
        for side in (-1,1):
            p.append(W.rod((x,.332,side*.778),(x,1.017,side*.192),.103,COPPER,S.METAL))
            p.append(W.rod((x+side*.224,h,0),(x+side*.29,h,0),.285,BRASS,S.METAL,12))
    # 这端只配刹车箍和交叉辐条。轮箍内外各一条铜线，高光和主动铜齿分开。
    rim=lathe([(.598,-.116),(.79,-.116),(.79,.116),(.598,.116),(.598,-.116)],16,'966644',axis='x')
    p.append(S.place(rim,(4.071,h,0)))
    for j in range(4):
        p.append(box((4.071,h,0),(.149,1.32,.106),IRON,S.METAL,pitch=j*pi/4))
    p.append(W.rod((3.953,h,0),(4.223,h,0),.221,COPPER,S.METAL,10))
    for j in range(2):
        x=.247+1.675*j
        r=.548 if j==index//2 else .381
        p.append(W.rod((x-.704,h,0),(x+.704,h,0),r-.015,INK,S.METAL,12))
        for t in (-1,1):
            p.append(W.rod((x+t*.692,h,0),(x+t*.766,h,0),.648,'3f555d',S.METAL,12))
            p.append(W.rod((x+t*.726,h,0),(x+t*.758,h,0),.662,COPPER,S.METAL,12,False))
        for k in range(10):
            q=x+(k-4.5)*.137
            p.append(W.rod((q-.064,h,0),(q+.064,h,0),r,'975936' if j else '947252',S.METAL,10,False))
    # 交错轴在内侧衔接。小轮的末端榫头与右侧长轴同高。
    p.append(W.rod((-2.225,h,0),(-1.593,h,0),.249,BRASS,S.METAL,9))
    if index==0:
        # 提索机的上轴和双皮带共用下方的卷筒，远看是一个大轮廓，近看仍能看清咬合的轮对。
        for x in (-.76,3.095):
            p.extend([box((x,1.515,-.55),(.234,2.363,.24),BLOOD),
                      box((x,2.417,-.189),(.362,.26,1.336),BARK),
                      box((x,2.194,-.196),(.163,.17,.982),COPPER,S.METAL,pitch=-.638)])
        p.append(W.rod((-1.082,2.429,0),(3.42,2.429,0),.119,IRON,S.METAL,9))
        for x in (-.261,2.398):
            p.append(W.rod((x-.163,2.429,0),(x+.163,2.429,0),.35,'956141',S.METAL,12))
            for s in (-1,1):
                p.extend([W.rod((x+s*.156,2.429,0),(x+s*.19,2.429,0),.371,BRASS,S.METAL,10),
                          box((x,1.699,s*.498),(.242,1.48,.044),'312528',S.WOOD,pitch=-s*.204)])
    return S.place(S.join(p),yaw=pi if sign<0 else 0)


def swage(index):
    # 钉库中央的落锤，周围有未整形的铁胚、冷却架、成束的长钉。钢色只在刃口和钉帽上提亮。
    p=[box((0,.128,0),(1.993,.256,1.974),IRON,S.METAL),
       box((0,.297,0),(1.938,.129,1.938),BARK)]
    if index==4:
        for s in (-1,1):
            x=s*.747
            p.extend([box((x,1.332,0),(.239,2.398,.439),BLOOD),
                      box((x,.543,0),(.423,.368,.938),INK),
                      box((x-s*.128,1.476,0),(.092,1.818,.51),COPPER,S.METAL),
                      W.rod((x,.368,-.797),(x,1.728,-.033),.066,IRON,S.METAL,6)])
        p.extend([box((0,2.438,0),(1.916,.239,.744),TEA),
                  box((0,2.579,0),(1.976,.092,.812),BRASS,S.METAL),
                  box((0,.589,0),(.886,.473,.887),INK),
                  box((0,.853,0),(.995,.124,.971),IRON,S.METAL),
                  box((0,.945,0),(.584,.081,.512),'cb5f27',PAPER),
                  box((0,1.647,0),(1.179,.697,.751),IRON,S.METAL),
                  box((0,1.464,0),(1.203,.105,.793),COPPER,S.METAL),
                  box((0,1.276,0),(.743,.119,.712),INK),
                  W.rod((0,1.85,0),(0,2.393,0),.099,BRASS,S.METAL,8)])
    elif index in (0,3):
        for s in (-1,1):
            p.extend([box((s*.812,.861,0),(.181,1.427,1.723),TEA),
                      box((s*.812,1.536,0),(.201,.115,1.811),COPPER,S.METAL)])
        for j in range(8):
            u=.514 if j>4 else .362
            y=.51+.294*(j//5)
            z=((j if j<5 else j-4)-2)*.354
            p.extend([W.rod((-u-.26,y,z),(.71,y,z),.124,IRON,S.METAL,7),
                      W.rod((.519,y,z),(.68,y,z),.165,COPPER if j%3==0 else INK,S.METAL,7)])
        for s in (-1,1):
            p.append(box((s*.39,1.021,0),(.12,.105,1.875),BRASS,S.METAL))
    else:
        for s in (-1,1):p.append(box((0,.823,s*.669),(1.813,.323,.184),TEA))
        for j in range(7):
            x=(j%4-1.5)*.42+(.202 if j>3 else 0)
            z=.264 if j%2==0 else -.265
            h=1.213-.379*((j+index)%4)/3
            head=lathe([(.101,0),(.106,h),(.181,h+.027),(.179,h+.165),(.001,h+.177)],7,
                       BRASS if j in (1,5) else '676875')
            p.append(S.place(head,(x,.337,z),roll=(1-j%3)*.058))
    return S.place(S.join(p),yaw=pi/2 if index in (1,3) else 0)

def puppet():
    p=[box((0,2.13,0),(3.714,.134,.274),BARK),
       box((0,.121,0),(3.714,.242,1.564),TEA,b=.037)]
    for s in (-1,1):p.append(box((s*1.71,1.14,0),(.134,2.169,.146),BLOOD))
    for i in [-1,0,1]:
        p.extend([S.place(lathe([(.124,0),(.313,.307),(.261,.567),(.145,.649)],9,'996441',S.WOOD),(i,.643,0)),
                  S.place(lathe([(.134,0),(.307,.137),(.314,.379),(.153,.491)],9,BONE,S.WOOD),(i,1.312,0)),
                  box((i,1.486,-.286),(.388,.09,.241),BRASS,S.METAL),
                  rod((i,1.79,0),(i,2.122,0),.026,INK)])
        for s in (-1,1):
            p.extend([rod((i+s*.188,1.143,0),(i+s*.394,.822,-.148),.078,BONE),
                      rod((i+s*.128,.793,0),(i+s*.184,.349,0),.096,BONE),
                      box((i+s*.135,1.622,-.267),(.063,.081,.044),INK),
                      rod((i+s*.381,.872,-.108),(i+s*.384,2.09,0),.021,IRON,S.METAL)])
    return S.join(p)

def well_gear(j):
    return gear(1.268 if j else 1.416,.37,17 if j else 19,BRASS if j else COPPER)

def gear_latch():
    # 以右侧固定短轴为原点。左侧绕 Y 转半周，轴本身的 X 比例表示尚未收回的行程。
    p=[W.rod((-2.14,0,0),(-.002,0,0),.228,IRON,S.METAL,12),
       W.rod((-2.14,0,0),(-1.99,0,0),.359,BRASS,S.METAL,12)]
    for i in range(5):
        a=i*tau/5
        p.append(box((-1.035,.251*cos(a),.251*sin(a)),(1.937,.062,.108),COPPER,S.METAL,pitch=a))
    for x in [-1.69,-.193]:
        p.append(W.rod((x,0,0),(x+.115,0,0),.303,BRASS,S.METAL,12))
    return S.join(p)

def biggear(stop,i):
    p=[box((0,.193,0),(3.16,.386,5.55),INK,S.METAL,.043)]
    for j in range(2):
        x=0
        z=1.307*(-1 if j else 1)
        # 转动时四只轮的轴心独立，停转时则合进原家具减批。
        if stop:p.append(S.place(well_gear(j),(x,.938,z)))
        p.append(S.place(lathe([(.257,0),(.257,1.14),(.317,1.187),(.317,1.227),(.001,1.237)],12,IRON),(x,0,z)))
    return S.join(p)

def gun(level=False):
    p=[box((0,.288,0),(1.784,.551,2.717),BARK,S.WOOD,.084)]
    for s in (-1,1):
        p.append(S.place(gear(.717,.235,15,COPPER),(s*.932,.726,.307),roll=pi/2))
        p.append(box((s*.633,.73,.298),(.206,.821,1.771),RUSSET))
    barrel=lathe([(.171,-1.413),(.53,-1.297),(.566,-.924),(.482,-.256),(.415,1.363),(.51,1.452),(.51,1.604),
                  (.328,1.62),(.302,.798),(.001,.796)],20,'414048',S.METAL)
    angle=pi*.5 if level else 1.369
    p.append(S.place(barrel,(0,1.227,0),pitch=-angle))
    for j in range(4):
        t=j*.794-.942
        p.append(S.place(torus(.552-.032*j,.056,BRASS,sides=16,loops=4),(0,1.227+t*cos(angle),-t*sin(angle)),pitch=-angle))
    p.append(rod((0,1.644,1.118),(.249,1.937,1.30),.062,BONE,S.FABRIC))
    return S.join(p)

def court_tea():
    # 秋娘给四角院的两人席。沿用客栈的榫脚和茶盏，四角金线照应合缝。
    p=tabletop(1.8,1.8,.77,False)
    p.append(box((0,.792,0),(1.582,.044,1.582),BLOOD))
    seat=furnish('木条长凳',(.82,.44,.44),1212,(0,0,0))
    for s in (-1,1):
        p.append(tuck(seat,Block('cover',0,s*1.36,.82,.44,.44),0 if s==1 else pi))
        p.append(S.place(jar(.146,.139,BONE,'a6472c',12),(-s*.245,.814,s*.529)))
        for j in range(2):
            p.append(box((s*(.105+j*.052),.824,s*.563),(.023,.019,.397),BONE))
        for t in (-1,1):
            p.append(box((s*.58,.816,t*.745),(.36,.006,.024),GOLD,S.METAL))
            p.append(box((s*.745,.816,t*.568),(.024,.006,.33),GOLD,S.METAL))
    p.append(S.place(jar(.251,.247,JADE,'ad4e2b',16),(.015,.814,0)))
    p.append(S.place(torus(.132,.026,BRASS,sides=12,loops=4),(.224,1.018,0),pitch=pi/2))
    p.append(rod((-.172,.943,0),(-.48,1.155,0),.048,JADE,S.TILE))
    return S.join(p)

def guest_tools():
    # 原炮屋铜箍炮旋向门内，炮膛拉直。炮口沿本地正 Z，中心高 1.1，前沿 .96。
    base=1.1-1.227*.70
    gunport=S.join([S.place(gun(True),(0,base,0),yaw=pi,scale=(.70,.70,.96/1.62)),
                    box((0,.129,0),(1.33,.258,1.596),IRON,S.METAL,.04),
                    box((0,.13,0),(1.355,.064,1.604),COPPER,S.METAL)])
    # 沿用百斗柜的赤木、暗木内膛、黄铜拉手，内腔打开时可见底板与挡条。
    p=[box((0,0,.134),(.434,.246,.054),RUSSET,S.WOOD,.009),
       box((0,-.099,-.052),(.383,.024,.318),BONE,S.WOOD),
       box((0,-.008,-.201),(.389,.188,.02),TEA,S.WOOD),
       box((0,.006,.194),(.128,.043,.034),BRASS,S.METAL,.005)]
    for side in (-1,1):
        p.append(box((side*.189,-.015,-.042),(.017,.179,.299),BARK,S.WOOD))
        p.append(box((side*.048,.006,.171),(.021,.038,.026),COPPER,S.METAL))
    return {'gunport':gunport,'drawer':S.join(p),'court_tea':court_tea()}

def screen():
    # 双屏两面均露金边，远山在两道框中连续。
    p=[box((0,.795,0),(3.92,1.213,.139),RED,LACQUER)]
    for sign in (-1,1):
        x=1.85*sign
        p.extend([box((x,.114,0),(.28,.208,1.1),BARK,b=.031),
                  box((x,.749,0),(.187,1.498,.235),INK,LACQUER),
                  box((0,.841,sign*.076),(3.438,.945,.022),BLOOD,LACQUER)])
        for j in range(14):
            x=(j-6.5)*.238
            h=.419+.259*cos(x*1.73)+.154*sin(x*5.66+1.59)
            p.append(box((x,.382+h*.5,sign*.103),(.234,h,.03),'b56835' if j%2 else 'c88544',S.PAINT))
        for y in (.323,1.356):
            p.append(box((0,y,sign*.131),(3.591,.051,.047),BRASS,S.METAL))
        p.append(S.place(lathe([(.194,.001),(.001,.003)],18,GOLD,S.METAL),(1.167,1.046,sign*.126),pitch=sign*pi/2))
    p+= [box((0,y,0),(4.043,.108,.293),BARK,LACQUER) for y in (.211,1.477)]
    return S.join(p)

def lift():
    # 可见的卷链和错层铜斗，背板只在承重槽底，俯视能看见斗内。
    p=[box((0,.114,0),(4.573,.228,.866),INK,S.METAL)]
    for s in (-1,1):
        x=s*1.831
        p.append(box((x,1.353,.257),(.201,2.676,.239),BLOOD))
        for k in (.309,2.27):
            p.append(S.place(gear(.479,.128,13),(x,k,-.133),pitch=pi/2))
        for t in (-1,1):
            p.append(rod((x+t*.314,.272,-.209),(x+t*.314,2.286,-.209),.044,IRON,S.METAL))
        for j in range(3):
            cx=s*(.659+j*.123)
            cy=.307+.661*j+.264*(s>0)
            p.extend([box((cx,cy,0),(1.303,.113,.617),BARK),
                      box((cx,cy+.175,.299),(1.319,.367,.069),RUSSET),
                      box((cx,cy+.177,-.327),(1.293,.347,.096),COPPER,S.METAL,pitch=-.293),
                      box((cx,cy+.357,-.381),(1.382,.058,.126),BRASS,S.METAL)])
            for t in (-1,1):
                p.append(box((cx+t*.628,cy+.19,-.03),(.063,.36,.694),TEA))
    p.append(rod((-1.839,2.282,.067),(1.839,2.282,.067),.087,IRON,S.METAL))
    return S.join(p)

def works(name,blocks,seed,alt,tower):
    slots=[b for b in blocks if b.kind=='cover']
    p=[]
    if name=='落井台':p.append(wellhead())
    if name=='齿轮台':
        # 传动轴合上时挡住两组轮之间的南北近道。歇止时铜牙退回两端，西侧留出纸页。
        for s in (-1,1):
            tip=2.16 if alt else .02
            p += [W.rod((s*tip,.622,.81),(s*2.481,.622,.81),.228,IRON,S.METAL,12),
                  W.rod((s*tip,.622,.81),(s*(tip+.15),.622,.81),.359,BRASS,S.METAL,12),
                  box((s*2.411,.563,.81),(.193,1.124,.849),BLACK),
                  box((s*2.411,1.126,.81),(.216,.045,.863),COPPER,S.METAL)]
            if not alt:
                for i in range(5):
                    a=i*tau/5
                    y,z=.622+.251*cos(a),.81+.251*sin(a)
                    p.append(box((s*1.228,y,z),(2.126,.062,.108),COPPER,S.METAL,pitch=a))
                for x in [.47,1.967]:
                    p.append(W.rod((s*x,.622,.81),(s*(x+.115),.622,.81),.303,BRASS,S.METAL,12))
    if name=='空屋':return None
    if name=='鼓楼双屏' or name=='鼓楼四柱':
        for side in (-1,1):
            if alt:
                for sign in (-1,1):
                    p.append(box((sign*5.65,1.98,side*9.584),(8.28,1.936,.221),IRON,S.METAL))
                    for i in range(10):
                        p.append(box((sign*(1.936+i*.813),1.98,side*9.461),(.134,2.013,.134),BRASS,S.METAL))
            else:
                for i in (-1,1):
                    p.append(box((i*8.96,2.011,side*9.471),(.641,1.936,.316),BLOOD))
    for i,b in enumerate(slots):
        turn=-pi/2 if b.d>b.w else 0
        wide=(max(b.w,b.d),b.h,min(b.w,b.d))
        if name in ('南库','北库'):
            if alt:b=replace(b,x=-b.x)
            m=furnish(('托盘摞' if name=='南库' else '麻袋垛') if not i else '木工具箱',np.asarray(wide)*(.846 if name=='北库' and i==0 else 1),seed+i,(0,0,0))
        elif name=='轴库':m=line_shaft(i)
        elif name=='索库':m=furnish(['线缆卷','废钢丝绳卷','线缆盘'][i%3],wide,seed+i,(0,0,0))
        elif name=='板库':m=furnish(['板材垛','钢模板垛','带轮器材柜'][i],wide,seed+i,(0,0,0))
        elif name=='钉库':m=swage(i)
        elif name=='铸坊':
            if i==0:
                turn=0
                m=S.join([forge(seed),box((0,1.036,-1.37),(1.73,.291,.489),'f57432',PAPER)])
            elif i==1:
                m=S.join([jar(.86,1.6,IRON),lathe([(.721,1.44),(.53,1.47),(.001,1.462)],15,'fa8931',PAPER)])
            else:m=furnish('钢管捆',wide,seed,(0,0,0))
        elif name=='绞坊':m=spindle(i)
        elif name=='墨坊':
            m=furnish('老石槽',wide,seed+i,(0,0,0)) if i<2 else writing('artist',np.random.default_rng(seed+i))
            if i<2:p.append(tile_rect(b.x,.994,b.z,.762,7.427,'171827',S.GLASS))
        elif name=='木偶坊':
            m=puppet() if i!=1 else S.join([S.place(puppet(),(x,0,0)) for x in (-1.957,1.957)])
        elif name=='齿轮台':
            p.append(S.place(biggear(alt,i),(b.x,0,b.z)));continue
        elif name=='轨台':
            m=S.join([box((0,.156,0),(9.98,.312,.732),IRON,S.METAL),
                      *[box((0,.445,s*.232),(9.95,.282,.163),BRASS,S.METAL) for s in [-1,1]],
                      *[box(((j-6)*.774,.26,0),(.192,.52,.796),BARK) for j in range(13)]]) if not i else spindle(i)
        elif name=='斗台':m=lift()
        elif name=='落井台':m=spindle(i)
        elif name=='鼓楼双屏':m=screen()
        elif name=='鼓楼四柱':
            m=S.join([lathe([(.647,0),(.647,.421),(.454,.548),(.428,3.311),(.611,3.369),(.624,3.47)],12,RED,LACQUER),
                      *[S.place(torus(.461,.072,BRASS,sides=12,loops=4),(0,y,0)) for y in [.643,1.185,2.672,3.197]]])
        elif name=='炮屋':m=gun();turn=0
        else:raise KeyError(name)
        p.append(tuck(m,b,turn))
    return S.join(p)
