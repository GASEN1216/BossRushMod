"""矮门居室和镜后线索。前三件与床同向同原点，粉笔原点在地面。"""
from math import cos, sin, pi
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_machine import box, lathe, torus, ribbon, BRASS, COPPER, RED, INK, PAPER


def screen():
    # 东侧推门，靠南滑到床尾。木皮和纸面均有背面，开口时也能从里面看。
    p = []
    for s in (-1, 1):
        p += [box((0, 0, s*.856), (.082, 1.84, .108), '713522', b=.009),
              box((0, .864*s, 0), (.081, .112, 1.604), '73341f', b=.009),
              box((0, -.935, s*.782), (.078, .049, .183), INK, S.WOOD, .008),
              S.place(lathe([(0, -.035), (.05, -.034), (.05, .034), (0, .035)], 12,
                            COPPER, axis='x'), (0, -.93, s*.782))]
        for j in (-1, 1):
            z, y = s*.855, j*.86
            p += [box((0, y, z), (.091, .116, .123), COPPER, S.METAL, .007),
                  box((0, j*.773, z), (.086, .014, .112), BRASS, S.METAL),
                  box((.043, y, s*.721), (.007, .041, .158), BRASS, S.METAL)]
    for i in range(9):
        z = (i-4)*.178
        p.append(box((0, -.528, z), (.037, .564, .175),
                     ['662922', '733322', '813823'][i%3], S.WOOD))
    p += [box((0, -.225, 0), (.073, .079, 1.607), '582822', b=.006),
          box((0, .308, 0), (.019, .995, 1.61), 'c78f5d', PAPER)]
    for side in (-1, 1):
        # 上格为薄纸，透出几道细竹篾。下部深漆镶板上加一道低矮铜护脚。
        for j in range(9):
            p.append(box((side*.019, .309, (j-4)*.196), (.018, .987, .029), '672e21'))
        for y in (-.16, .019, .607, .774):
            p.append(box((side*.029, y, 0), (.015, .035, 1.602), '4c2722'))
        for y in (-.761, -.313):
            p.append(box((side*.022, y, 0), (.008, .018, 1.542), BRASS, S.METAL))
        for z in (-.69, -.515, .515, .69):
            p.append(box((side*.022, -.537, z), (.007, .146, .146),
                         '9e5031', S.METAL, pitch=pi/4))
    p += [box((.047, -.222, .707), (.03, .173, .173), COPPER, S.METAL, .009, pitch=pi/4),
          S.place(lathe([(0, 0), (.044, .007), (.035, .077), (0, .089)], 10, BRASS, axis='x'),
                  (.055, -.22, .707)),
          S.place(torus(.089, .014, BRASS, sides=14, loops=5), (.118, -.304, .707), roll=pi/2)]
    return S.place(S.join(p), (-3.94, .98, -2.49))


def clothes():
    # 西床沿悬着新缝的对襟袍，支架压在床的投影内，衣摆和枕套分开。
    p = []
    for z in (-3.13, -1.29):
        p += [box((0, 1.405, z), (.084, 1.95, .084), '50302b', S.WOOD, .009),
              box((0, 2.328, z), (.101, .144, .096), BRASS, S.METAL)]
    p.append(W.rod((0, 2.378, -3.254), (0, 2.378, -1.166), .042, '9c5730', S.WOOD, 8))
    p.append(S.place(torus(.067, .012, BRASS, sides=12, loops=5), (0, 2.369, -2.21), pitch=pi/2))
    p.append(W.rod((0, 2.34, -2.21), (0, 2.186, -2.21), .017, BRASS, S.METAL))
    for side in (-1, 1):
        p += [W.rod((0, 2.223, -2.21), (0, 2.095, -2.21+side*.585), .025,
                    '8e4c38', S.WOOD, 7),
              box((0, 1.953, -2.21+side*.511), (.143, .406, .352), '345860',
                  S.FABRIC, .034, pitch=side*.31),
              box((0, 1.918, -2.21+side*.64), (.153, .415, .068), 'cd9e59',
                  S.FABRIC, .01, pitch=side*.31)]
    rows = [(1.116, .413, 'bf874e'), (1.152, .411, '223940'),
            (1.215, .402, '3d6267'), (1.73, .318, '466769'),
            (2.088, .387, '45676b'), (2.184, .184, '365561')]
    # 前后衣片沿相同的褶线缝合。边缘包起来，避免斜视时看见薄壳。
    def vertex(front, i, j):
        y, width, _ = rows[i]
        t = (j-6)/6
        return (front*(.074+.019*cos(t*5*pi+i*.125)), y+.013*sin(t*6)*max(1-i/3, 0),
                -2.21+t*width)
    for i, (_, _, c) in enumerate(rows[:-1]):
        for side in (-1, 1):
            for j in range(12):
                p.append(W.plate([vertex(side, k, l) for k, l in
                                  ((i,j), (i,j+1), (i+1,j+1), (i+1,j))],
                                 c, S.FABRIC, up=(side, 0, 0)))
            j = 0 if side < 0 else 12
            p.append(W.plate([vertex(k, l, j) for k, l in
                              ((-1,i), (1,i), (1,i+1), (-1,i+1))],
                             c, S.FABRIC, up=(0, 0, side)))
    for i, dy in ((0, -1), (len(rows)-1, 1)):
        for j in range(12):
            p.append(W.plate([vertex(k, i, l) for k,l in
                              ((-1,j), (1,j), (1,j+1), (-1,j+1))],
                             rows[i][2], S.FABRIC, up=(0, dy, 0)))
    for side in (-1, 1):
        p.append(box((.096+side*.009, 2.035, -2.21+side*.067),
                     (.017, .35, .072), 'e5c18a', S.FABRIC, pitch=side*.478))
    p += [box((.097, 1.536, -2.21), (.023, .724, .036), 'cfab71', S.FABRIC),
          box((.01, 1.706, -2.21), (.214, .092, .689), '8b362f', S.FABRIC, .018)]
    for y in (1.405, 1.578, 1.829):
        p += [box((.114, y, -2.21), (.017, .013, .107), 'dfbb86', S.FABRIC),
              box((.125, y, -2.212), (.025, .033, .039), BRASS, S.METAL, .006)]
    return S.place(S.join(p), (-5.865, 0, 0))


def slips():
    # 一份从床头滑落的凭条，双联错开。留白交给交互文本，纸张上只有边框和朱印。
    p = []
    for i, yaw in enumerate((-.37, .22)):
        face = [box((0, .004, 0), (.419, .007, .258), 'd6b278' if not i else 'efd6a3', PAPER)]
        for s in (-1, 1):
            face += [box((0, .008, .103*s), (.379, .0009, .004), 'a55735', S.PAINT),
                     box((s*.19, .008, 0), (.004, .0009, .209), 'a55735', S.PAINT)]
        face.append(box((-.121, .008, 0), (.004, .0009, .198), 'a55735', S.PAINT))
        for z in (-.062, 0, .062):
            face.append(S.place(lathe([(.009, 0), (0, .0001)], 7, INK, S.PAINT), (-.16, .0085, z)))
        face += [S.place(torus(.038, .004, RED, S.PAINT, 12, 4), (.12, .01, -.041)),
                 box((.12, .009, -.041), (.032, .001, .032), 'af4934', S.PAINT, yaw=.55)]
        p.append(S.place(S.join(face), (.059*i, .004+.009*i, -.072*i), yaw=yaw))
    # 原矮门地毯比木板高 13 毫米，绣边再高 1 毫米。双联都要露出。
    return S.place(S.join(p), (-3.69, .011, -2.21), (.8, 1, .8))


def chalk():
    p = []
    # 两截粉笔的断茬以斜切面相对。每截有独立的磨圆端、灰底、露白芯。
    for side, centre, length in [(-1, -.071, .158), (1, .082, .092)]:
        h = length*.5
        v = lathe([(0, -h), (.026, -h+.0007), (.027, -h+.011), (.025, h-.006),
                   (.022, h-.001), (0, h)], 10, 'faf1cd', S.ROCK, axis='x')
        cut = v.pos[:,0] < -h+.017
        v.pos[cut,0] += v.pos[cut,2]*.279
        p.append(S.place(v, (centre, .032, -.026*side), yaw=.21 if side>0 else pi+.274))
    for i in range(13):
        s = .005+.0016*(i%5)
        p.append(box((.029+.041*cos(i*2.19), .006+s/2, .012+.073*sin(i*2.19)),
                     (s*1.43, s, s*.91), ('e6e4d0','eddbac','fff3dc')[i%3], S.ROCK, yaw=i*.7))
    for i in range(3):
        path = [(.034+.252*cos(t), .138*sin(t)) for t in (.97, 1.19, 1.5, 1.9, 2.26, 2.42)]
        p.append(ribbon([(x-.008*i,z+.014*i) for x,z in path],
                        [.002,.013,.021,.016,.008,.001], ['c7ba9e','e5dbb5','c9bb92'][i], .003+.0005*i))
    for i, (x,z,angle) in enumerate(((-.19,-.065,-.23), (.164,.051,-.755), (.176,-.076,.84))):
        k = 1 if i else -1
        scrap = [W.plate([(-.058, .004, -.027), (.016, .004, -.032), (.027, .004, .028),
                          (-.031, .004, .034)], 'cb985f', PAPER, up=(0,1,0)),
                 W.plate([(.016, .004, -.032), (.027, .004, .028), (.059, .018, .023*k)],
                         'f0cf8e', PAPER, up=(0,1,0))]
        p.append(S.place(S.join(scrap), (x, 0, z), yaw=angle))
    return S.join(p)


def low_props():
    return dict(low_screen=screen(), low_clothes=clothes(), low_slips=slips(), low_chalk=chalk())
