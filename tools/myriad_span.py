"""首访天桥。从南岸出西挑台，从北岸出东挑台，吊起后两侧互不连通。"""
from math import ceil, pi
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_blockout import Block
from myriad_machine import box, lathe, BRASS, COPPER, RED, INK, PAPER
from myriad_rooms import BARK, BLOOD, RUSSET, TEA, TILE


def landings():
    for s in (-1, 1):
        yield Block('floor', 0, 7.46*s, 20, 5.08, .4, -.4)
        yield Block('floor', 6.6*s, 1.5*s, 4.4, 6.84, .4, -.4)


def rails():
    # 杆件和碰撞同源。西口不立横枋，留 1.6 米从挑台落到廊间。
    for s in (-1, 1):
        yield Block('rail', -6.416*s, 5.07*s, 6.91, .2, 1.08)
        yield Block('rail', 3.73*s, 5.07*s, 1.54, .2, 1.08)
        yield Block('rail', 9.28*s, 5.07*s, 1.22, .2, 1.08)
        for t in (-1, 1):
            yield Block('rail', 9.86*t, 7.37*s, .2, 4.80, 1.08)
        yield Block('rail', 4.5*s, 1.58*s, .2, 6.79, 1.08)
        yield Block('rail', 6.6*s, -1.814*s, 4.4, .2, 1.08)
    yield Block('rail', 8.7, 1.58, .2, 6.79, 1.08)
    yield Block('rail', -8.7, -2.8875, .2, 4.175, 1.08)
    yield Block('rail', -8.7, 1.3075, .2, 1.015, 1.08)


def fixtures():
    yield from rails()
    # 斜撑脚在铰柱后，不能让角色从立柱旁直接穿过斜杆和铜脚。
    for s in (-1, 1):
        for x in (-3.55, 3.55):
            yield Block('post', x, 6.716*s, .491, .491, .376)
            for j in range(4):
                yield Block('post', x, s*(6.532-.384*j), .273, .483, .696, .093+.607*j)


def guard(b):
    along = b.w > b.d
    length = max(b.w, b.d)
    n = int(ceil((length-.2)/2.04))
    gap = (length-.2)/n
    p = [box((0,.991,0), (length,.129,.183), BLOOD),
         box((0,.886,0), (length,.073,.144), 'bb713f'),
         box((0,.274,0), (length,.081,.137), BARK, S.WOOD)]
    for j in range(n+1):
        x = (j-n*.5)*gap
        p += [box((x,.51,0), (.154,1.08,.16), RED),
              box((x,.108,0), (.19,.216,.188), TEA, S.WOOD),
              box((x,1.04,0), (.196,.08,.199), COPPER, S.METAL)]
        if j<n:
            mid = x+gap/2
            for side in (-1, 1):
                p.append(box((mid+.24*side*gap,.581,0), (.048,.607,.061), BARK, S.WOOD))
            p += [box((mid,.581,0), (.318,.318,.079), RUSSET, roll=pi/4),
                  box((mid,.581,0), (.216,.216,.084), BRASS, S.METAL, roll=pi/4)]
    return S.place(S.join(p), (b.x,0,b.z), yaw=0 if along else pi/2)


def truss():
    # 自重由通长榫梁、半榀斜撑和穿枋传回岸下。不把木架伸入下一层的净空。
    p = []
    for t in (-1, 1):
        x = -6.6+t*1.655
        p += [box((x,-.61,-2.31), (.305,.455,8.893), BLOOD, S.WOOD),
              box((x,-1.863,-5.274), (.412,3.346,.425), BARK, S.WOOD),
              box((x,-3.153,-5.274), (.453,.159,.47), COPPER, S.METAL),
              box((x,-.613,2.129), (.311,.46,.187), COPPER, S.METAL),
              box((x,-1.951,-1.926), (.276,.378,7.124), TEA, S.WOOD, pitch=-.369),
              box((x,-1.552,-3.976), (.227,.244,3.258), RUSSET, S.WOOD, pitch=-.517)]
        for z in (-4.136,-2.261,-.377):
            drop=(1.178-z)*.386
            p.append(box((x,-.73-drop/2,z), (.196,drop+.162,.211), RUSSET, S.WOOD))
    for z in (-4.745, -1.379, 1.596):
        p.append(box((-6.6,-.604,z), (4.72,.413,.32), BARK, S.WOOD))
    for side in (-1, 1):
        x = -6.6+side*2.134
        p += [box((x,-.238,-1.5), (.239,.283,6.826), TILE, S.ROOFTILE),
              box((x,-.418,-1.5), (.183,.062,6.826), RUSSET)]
        for i in range(13):
            z = -4.598+.517*i
            p.append(box((x,-.184,z), (.314,.198,.133), '4b4848', S.ROOFTILE, roll=-side*.43))
    # 檐下露一对小灯，挑台上看见其反面，廊间仰视能辨识东西两翼。
    for x in (-8.255, -4.945):
        p += [W.rod((x,-.741,1.796), (x,-1.443,1.796), .029, COPPER, S.METAL),
              S.place(lathe([(.11,-.293), (.24,-.167), (.247,.13), (.125,.286)],
                            10, 'ffb562', PAPER), (x,-1.603,1.796))]
        for s in (-1, 1):
            p.append(box((x,-1.603+s*.277,1.796), (.285,.096,.285), RED))
    return S.join(p)


def balcony():
    support=truss()
    p=[support, S.place(support, yaw=pi)]
    p.extend(guard(b) for b in rails())
    # 西口两端用铜箍、红丝结和顺木纹的磨亮黄铜踏边指示可下落的缺口。
    p.append(box((-8.687,.006,0), (.214,.023,1.598), COPPER, S.METAL))
    for side in (-1, 1):
        z=side*.906
        p += [box((-8.7,.809,z), (.208,.097,.197), BRASS, S.METAL),
              box((-8.79,.72,z), (.091,.179,.178), 'bd392b', S.FABRIC, pitch=pi/4)]
        for i in range(2):
            p.append(box((-8.857-i*.071,.31,z+side*.075*i), (.047,.789-i*.129,.093),
                         'ba3829' if not i else RED, S.FABRIC, pitch=.122*side, roll=-.17-i*.18))
        for x in (-8.742,-8.626):
            p.append(box((x,.018,z*.764), (.031,.009,.091), BRASS, S.METAL))
    return p
