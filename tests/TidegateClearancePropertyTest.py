# -*- coding: utf-8 -*-
"""潮闸镇「看得见的模型」和「挡人的碰撞」两边对得上（2026-12-25）。

第二十版以前有整道没有模型的院墙、能直接穿过去的输水管和码头岸壁，都是玩家自己撞出来才知道。
`tools/audit_tidegate_clearance.py` 把最终包里的两边都撒成 0.1 米的格子，按人的尺寸走遍全图去比；这里：
1. 用一小块造出来的场地验判据本身：两边齐全时一处不报；少一块碰撞、少一块模型、地面高出来、低下去、缺一块、箱子关在屋里、门前的台阶迈不上去，
   导航面从箱子里、陡坡上、迈不上去的坎上、挤不过去的窄缝里穿过去，敌人的点位吸到箱子里头的寻路面上，水面上浮着的东西游得进去，各自都要报出来；薄板底下、岸壁肚子里本来就进不去，岸壁边沿往下跳也不算空气墙，都不许误报；
2. 出包以后留下的结果 `ArtSource/Tidegate/tidegate_clearance.json` 必须是现在这一版包的（按 sha256 认），每一项不超过下面的上限。
重算整个包要好几分钟、一个多 GB 内存，所以守卫只认结果，不重算；换了包没重跑核对就会红。
证据（ArtSource/Tidegate、Assets/arenas）不进公开仓库：缺了只验判据，退出码 2。
"""
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / 'tools'))
BUNDLE = ROOT / 'Assets/arenas/tidegate_raid'
REPORT = ROOT / 'ArtSource/Tidegate/tidegate_clearance.json'
# 每一项：（总面积上限, 单处上限），平方米。剩下的都逐处看过，见 docs/design/tidegate-town/audit.md
LIMITS = {
    'through': (4.6, .20),      # 看得见却能穿过去：剩下的全是窗台、线脚、板条这类贴着墙的薄边，最深三十厘米
    'airWalls': (22.5, 1.95),   # 看不见却挡人：最长几条是地图边界给渡船和公路留的口子，还有挖沙船船尾
    'hover': (1.3, 1.3),        # 脚底悬空：暗渠口石阶边上一处
    'noFloor': (4.4, .35),      # 脚下没有面：木板缝、石头缝
    'sink': (0, 0),             # 脚陷进地里
    'swim': (0, 0),             # 游着的人钻进实物里
    'navigation': (0, 0),       # 寻路面从实物、陡坡、窄缝里穿过去
}
# 碰撞比看得见的外沿最多宽出这么多米。超过的逐件看过才列在 KNOWN 里：最多到多少、为什么
WIDE = .30
KNOWN = {
    'COL_Wall_44': (8.6, '南边界。两条船道口没立木桩，好让船进出，口子两边各有一只浮标'),
    'COL_Wall_0': (2.6, '北边界。公路出口六米半之内不立木桩'),
    'COL_Wall_1': (1.9, '西边界。海里的木桩四米一根，中间只拉着浮绳'),
    'COL_Wall_2': (1.7, '东边界，同上'),
    'COL_Wall_Fit_Stair_ctrl': (.75, '控制楼外楼梯低的那一截：梯底离地不到两米三，进去头会穿出踏步，照旧挡住'),
    'COL_Prop_Fit_DredgerHull': (.9, '挖沙船船尾：船壳往里收，碰撞用一整块'),
    'COL_Prop_Fit_Snug_B_vault_furniture_4': (.75, '金库墙角的保险箱架，架子中间是空的'),
    'COL_Prop_O_B_vault_furniture_2': (.45, '金库北墙的保险箱架，同上'),
    'COL_Prop_O_B_ctrl_furniture_5': (.45, '控制楼的控制台，台面底下是空的'),
    'COL_Prop_Fit_all_68_tetrapods_001_Node_50_Mesh_35_054_196': (.45, '海堤上一只四脚锥，按凸包算，脚和脚之间是空的'),
    'COL_Prop_O_GP_valve_0': (.4, '阀门：方盒包着圆轮'),
    'COL_Prop_O_GP_valve_2': (.4, '阀门：方盒包着圆轮'),
}


def judge(audit):
    """造一块 12 × 12 米的平地，每次弄坏一样，返回没报出来或报错了的。"""
    import numpy as np
    audit.X0, audit.Z0, audit.NX, audit.NZ = -6., -6., 120, 120

    def box(x, y, z, w, h, d):
        return (audit.BOX * [w, h, d] + [x, y, z])[audit.FACES].astype('f8')

    def wall(tri):
        return '/TidegateWorld/Collision/COL_Prop_test', tri

    def look(tri):
        return '/TidegateWorld/Visual/VIS_props/test', 'TG_Stone', 'BossRush/TidegateEnvironment', tri
    ground = box(0, -.5, 0, 12, 1, 12)
    crate, slab = box(2, .8, 0, 1, 1.6, 1), box(-1, .1, 2, 2, .2, 2)
    room = np.concatenate([box(3, 1, 1.4, 3.2, 2, .2), box(3, 1, 4.6, 3.2, 2, .2), box(1.4, 1, 3, .2, 2, 3.2), box(4.6, 1, 3, .2, 2, 3.2)])
    base_solids, base_looks = [('/TidegateWorld/Collision/COL_Ground_test', ground)], [('/TidegateWorld/Visual/VIS_floor', 'TG_Stone', 'BossRush/TidegateEnvironment', ground)]
    hole = np.concatenate([box(-3.5, -.5, 0, 5, 1, 12), box(3.5, -.5, 0, 5, 1, 12), box(0, -.5, -3.5, 2, 1, 5), box(0, -.5, 3.5, 2, 1, 5)])
    layout = {'spawn': {'x': -4, 'z': 4}, 'containers': [{'id': 'LOOT_test', 'position': [3, 0, -3]}], 'buildings': [{'id': 'hut', 'footprint': [1.4, -4.6, 4.6, -1.4], 'doors': [['w', -3]]}]}
    hut = np.concatenate([box(3, 1, 1.4, 3.2, 2, .2), box(3, 1, 4.6, 3.2, 2, .2), box(1.4, 1, 1.85, .2, 2, .9), box(1.4, 1, 4.15, .2, 2, .9), box(4.6, 1, 3, .2, 2, 3.2)])   # 西面留一道 1.4 米宽的门
    low, high = box(.9, .11, 3, .8, .22, 2), box(.9, .2, 3, .8, .4, 2)   # 主角一步 0.25 米
    heap = np.array([[[2 - .48, 0, -.48], [2, 1.5, 0], [2 + .48, 0, -.48]], [[2 + .48, 0, -.48], [2, 1.5, 0], [2 + .48, 0, .48]], [[2 + .48, 0, .48], [2, 1.5, 0], [2 - .48, 0, .48]], [[2 - .48, 0, .48], [2, 1.5, 0], [2 - .48, 0, -.48]]], float)   # 锥形的一堆，离方盒侧面都不止 0.15 米
    deck = np.array([[[2, .41, -6], [2, .41, -1], [6, .41, -1]], [[2, .41, -6], [6, .41, -1], [6, .41, -6]]], float)   # 只有一层面的台子，高过一步
    # 四级踏步上到八十厘米高的台子；斜面比踏步的棱低八厘米，和 build_tidegate_solids.wedge 一样
    steps = np.concatenate([box(3.5, .4, 0, 5, .8, 6)] + [box(1 - .25 * i + .125, .4 - .1 * i, 0, .25, .8 - .2 * i, 6) for i in (1, 2, 3)])
    wedge = np.array([[.25, -.2, -3], [.25, .12, -3], [1, .72, -3], [1, -.2, -3], [.25, -.2, 3], [.25, .12, 3], [1, .72, 3], [1, -.2, 3]], float)
    tilt = wedge[np.array([[1, 5, 6], [1, 6, 2], [0, 1, 2], [0, 2, 3], [4, 6, 5], [4, 7, 6], [0, 4, 5], [0, 5, 1]])]
    slope = np.concatenate([box(3.5, .4, 0, 5, .8, 6), tilt])
    cases = (('两边齐全', [wall(crate)], [look(crate)], base_looks, None),
             ('少一块碰撞', [], [look(crate)], base_looks, 'through'),
             ('少一块模型', [wall(crate)], [], base_looks, 'airWalls'),
             ('少一块模型，逐件看', [wall(crate)], [], base_looks, 'blind'),
             ('少一块模型，碰撞扎进地里', [wall(box(2, .7, 0, 1, 1.8, 1))], [], base_looks, 'blind'),
             ('方盒里头是锥形的一堆', [wall(crate)], [look(heap)], base_looks, None),
             ('大方盒当中只有一根细杆', [wall(box(2, .8, 0, 1.4, 1.6, 1.4))], [look(box(2, .8, 0, .2, 1.6, .2))], base_looks, ('wide', 'blind')),   # 只算太胖，不算凭空挡人
             ('方盒比模型宽出一截', [wall(box(2, .8, 0, 1.8, 1.6, 1))], [look(crate)], base_looks, 'wide'),
             ('一级一级的踏步', [wall(steps)], [look(steps)], base_looks, 'steps'),
             ('踏步上铺斜面', [wall(slope)], [look(steps)], base_looks, None),
             ('斜面的三角形朝里', [wall(box(3.5, .4, 0, 5, .8, 6)), wall(audit.outward(tilt[:, ::-1]))], [look(steps)], base_looks, None),   # 包里的凸包就是这样存的，读包时要摆正
             ('头顶的薄板，碰撞和模型差一层', [wall(box(2, 1.265, 0, 2, .01, 2))], [look(box(2, 1.285, 0, 2, .01, 2))], base_looks, None),
             ('头顶的薄板，模型上没有', [wall(box(2, 1.265, 0, 2, .01, 2))], [], base_looks, 'blind'),
             ('地面高出来', [], [look(slab)], base_looks, 'sink'),
             ('地面低下去', [wall(slab)], [], base_looks, 'hover'),
             ('缺一块地面', [], [], [base_looks[0][:3] + (hole,)], 'noFloor'),
             ('薄板台子底下钻不进去', [wall(deck)], [look(box(4, -.05, -3.5, 4, .92, 5))], base_looks, None),
             ('箱子关在屋里', [wall(room)], [look(room)], base_looks, 'unreachable'),
             ('门前一级矮台阶', [wall(hut), wall(low)], [look(hut), look(low)], base_looks, None),
             ('门前的台阶迈不上去', [wall(hut), wall(high)], [look(hut), look(high)], base_looks, 'doors'))
    rects = lambda *boxes: dict(vertices=[[x, 0, z] for x0, x1, z0, z1 in boxes for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))],
                                triangles=[t for k in range(len(boxes)) for t in ((k * 4, k * 4 + 1, k * 4 + 2), (k * 4, k * 4 + 2, k * 4 + 3))])
    whole = rects((-5.4, 5.4, -5.4, 5.4))
    around = rects((-5.4, 1.1, -5.4, 5.4), (2.9, 5.4, -5.4, 5.4), (1.1, 2.9, -5.4, -.9), (1.1, 2.9, .9, 5.4))
    # 左低右高差一米的坡：一个 52 度，一个 40 度
    bank = lambda run: np.concatenate([box(-3, -.5, 0, 6, 1, 12), box(3 + run / 2, 0, 0, 6 - run, 2, 12), np.array([[[0, 0, -6], [0, 0, 6], [run, 1, 6]], [[0, 0, -6], [run, 1, 6], [run, 1, -6]]], float)])
    floor_of = lambda tri: [base_looks[0][:3] + (tri,)]
    fence = lambda gap: np.concatenate([box(2, .8, z * (3 + gap / 4), .4, 1.6, 6 - gap / 2) for z in (-1, 1)])
    neck = rects((-5.4, 1.5, -5.4, 5.4), (2.5, 5.4, -5.4, 5.4), (1.5, 2.5, -.2, .2))
    steep, gentle, tight, loose = bank(.78), bank(1.2), fence(.5), fence(1.1)
    # 一道坎横在当中，北头有缓坡能绕上去，坎和坡之间一只大箱子把两条路隔开
    sill = lambda h: np.concatenate([box(-2, -.5, 0, 8, 1, 12), box(4, h - .5, 0, 4, 1, 12), np.array([[[.2, 0, 4.2], [.2, 0, 6], [2, h, 6]], [[.2, 0, 4.2], [2, h, 6], [2, h, 4.2]]], float)])
    trunk, bypass = box(2, .8, 3.3, 2, 1.6, 1.4), rects((-5.4, 5.4, -5.4, 2.2), (-5.4, .6, 2.2, 4.4), (3.4, 5.4, 2.2, 4.4), (-5.4, 5.4, 4.4, 5.4))
    far = dict(layout, containers=[], buildings=[])
    walks = (('导航绕开箱子', base_solids + [wall(crate)], base_looks + [look(crate)], around, None),
             ('导航从箱子里穿过去', base_solids + [wall(crate)], base_looks + [look(crate)], whole, 'navigation'),
             ('导航翻过 40 度的坡', [(base_solids[0][0], gentle)], floor_of(gentle), whole, None),
             ('导航翻过 52 度的坡', [(base_solids[0][0], steep)], floor_of(steep), whole, 'navigation'),
             ('导航穿过一米宽的口子', base_solids + [wall(loose)], base_looks + [look(loose)], neck, None),
             ('导航穿过半米宽的缝', base_solids + [wall(tight)], base_looks + [look(tight)], neck, 'navigation'),
             ('导航翻过二十厘米的坎', [(base_solids[0][0], sill(.2)), wall(trunk)], floor_of(sill(.2)) + [look(trunk)], bypass, None),
             ('导航翻过四十厘米的坎', [(base_solids[0][0], sill(.4)), wall(trunk)], floor_of(sill(.4)) + [look(trunk)], bypass, 'navigation'))
    # 敌人的点位正好在箱子当中：他会先吸到最近的寻路面上，寻路面绕开箱子就没事，有一小条留在箱子里他就一直往里顶
    guard = dict(far, enemies=[{'id': 'SPAWN_test', 'position': [2, 0, 0]}])
    scrap = rects((-5.4, 1.1, -5.4, 5.4), (2.9, 5.4, -5.4, 5.4), (1.1, 2.9, -5.4, -.9), (1.1, 2.9, .9, 5.4), (1.9, 2.1, -.1, .1))
    posts = (('敌人点位在箱子当中，寻路面绕开了', around, None), ('敌人点位吸到箱子里头的一小条寻路面', scrap, 'unreachable'))
    # 左边平地、右边两米半深的水池，水面上浮着一只箱子：走在池底碰不到它，游着才碰得到
    pool = np.concatenate([box(-4.5, -.5, 0, 3, 1, 12), box(3.5, -3, 0, 5, 1, 12), np.array([[[-3, 0, -6], [-3, 0, 6], [1, -2.5, 6]], [[-3, 0, -6], [1, -2.5, 6], [1, -2.5, -6]]], float)])
    raft = box(3.5, .4, 0, 1.2, 1.4, 1.2)
    shore = np.concatenate([box(-3, -.5, 0, 6, 1, 12), box(4, -1.5, 0, 4, 1, 12), np.array([[[0, 0, -6], [0, 0, 6], [2, -1, 6]], [[0, 0, -6], [2, -1, 6], [2, -1, -6]]], float)])
    dock, stone = box(.1, -.6, -3, 2.2, 1.2, 6), box(.1, -.58, -3, 2.2, 1.22, 6)   # 岸壁顶和岸上的地齐平，滩坡从它肚子里穿过去，人从侧面的坡上过来；压顶石比碰撞高三厘米
    swims = (('浮箱挡得住游泳的人', [(base_solids[0][0], pool), wall(raft)], floor_of(pool) + [look(raft)], None),
             ('岸壁肚子里走不进去', [(base_solids[0][0], shore), wall(dock)], floor_of(shore) + [look(stone)], None),
             ('浮箱能游进去', [(base_solids[0][0], pool)], floor_of(pool) + [look(raft)], 'swim'))
    wrong = []
    for name, solids, looks, place, mesh, expected in ([(n, base_solids + c, f + v, layout, None, e) for n, c, v, f, e in cases] + [(n, a, b, far, m, e) for n, a, b, m, e in walks]
                                                       + [(n, base_solids + [wall(crate)], base_looks + [look(crate)], guard, m, e) for n, m, e in posts]
                                                       + [(n, a, b, far, None, e) for n, a, b, e in swims]):
        result, _ = audit.examine(solids, looks, place, mesh)
        found = {key for key in ('through', 'airWalls', 'sink', 'hover', 'noFloor', 'unreachable', 'navigation', 'blind', 'doors', 'swim', 'wide', 'steps') if result.get(key)}
        want, never = expected if isinstance(expected, tuple) else (expected, None)
        if ((want not in found) if want else found) or never in found:
            wrong.append('%s：该报 %s，报了 %s' % (name, want or '无', sorted(found) or '无'))
    return wrong


def main():
    import audit_tidegate_clearance as audit
    errors = judge(audit)
    if not (BUNDLE.is_file() and REPORT.is_file()):
        for e in errors:
            print('  [FAIL] ' + e)
        print('TidegateClearancePropertyTest: PARTIAL 缺本地发布包或核对结果，只验了判据')
        return 1 if errors else 2
    report = json.loads(REPORT.read_text(encoding='utf-8'))
    if report['bundle'] != hashlib.sha256(BUNDLE.read_bytes()).hexdigest():
        errors.append('核对结果不是现在这一版包的，先跑 python -X utf8 tools/audit_tidegate_clearance.py Assets/arenas/tidegate_raid --report ArtSource/Tidegate/tidegate_clearance.json')
    for row in report['unreachable']:
        errors.append('到不了：%s' % json.dumps(row, ensure_ascii=False))
    if 'doors' not in report:
        errors.append('核对结果是旧格式的，没有「迎面进门」这一项，重跑一次核对')
    for row in report.get('doors', ()):
        errors.append('迎面走不进门：%s' % json.dumps(row, ensure_ascii=False))
    if 'swim' not in report:
        errors.append('核对结果是旧格式的，没有「游着的人」这一项，重跑一次核对')
    for row in report['blind']:
        errors.append('凭空挡人，身边一点看得见的都没有：%s' % json.dumps(row, ensure_ascii=False))
    for key, what in (('wide', '碰撞比模型胖多少'), ('steps', '一级一级的踏步')):
        if key not in report:
            errors.append('核对结果是旧格式的，没有「%s」这一项，重跑一次核对' % what)
    for row in report.get('wide', ()):
        limit = KNOWN.get(row['name'], (WIDE, ''))[0]
        if row['away'] > limit:
            errors.append('碰撞比模型宽出 %.2f 米，上限 %.2f：%s' % (row['away'], limit, json.dumps(row, ensure_ascii=False)))
    for row in report.get('steps', ()):
        errors.append('碰撞是一级一级的踏步，掉帧时迈不上去，改成斜面：%s' % json.dumps(row, ensure_ascii=False))
    for key, (total, single) in LIMITS.items():
        rows = report.get(key, ())
        area = sum(r['area'] for r in rows)
        worst = max(rows, key=lambda r: r['area'], default=None)
        if area > total:
            errors.append('%s 合计 %.2f 平方米，上限 %.2f' % (key, area, total))
        if worst and worst['area'] > single:
            errors.append('%s 单处 %.2f 平方米，上限 %.2f：%s' % (key, worst['area'], single, json.dumps(worst, ensure_ascii=False)[:200]))
    for e in errors:
        print('  [FAIL] ' + e)
    print('TidegateClearancePropertyTest: ' + ('FAIL' if errors else 'PASS'))
    return 1 if errors else 0


if __name__ == '__main__':
    sys.exit(main())
