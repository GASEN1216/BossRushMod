"""复算旧潮闸镇发布包的实体修复与受影响搜集点的入口通路（L2）。"""
from collections import deque
import hashlib
import json
import math
import os
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from tidegate_collision_boxes import box_distance_sq, blocks_player, verify_standing_markers

SOURCE = ROOT / 'Tidegate/TidegateBuildingCollision.cs'
ART = ROOT / 'ArtSource/Tidegate'
BUNDLE = ROOT / 'Assets/arenas/tidegate_raid'
FIT = ART / 'fit_colliders.json'
KIT = ART / 'fbx/tidegate_building_colliders.json'
LEDGER = ART / 'collision_boxes.json'
LAYOUT = ART / 'export/tidegate_layout.json'
SCATTER = ART / 'export/tidegate_scatter.glb'
STEP = .1
# CA_Interact.SearchInteractableAround，按脚点向上、朝向偏移后对原版交互层做 OverlapSphere。
PROBE_Y, PROBE_FORWARD, PROBE_RADIUS = .5, .2, .3
# GameplayDataSettings.Prefabs.LootBoxPrefab 的根 BoxCollider 实测（原版 resources.assets）。
LOOT_CENTER = (.007711, -.174147, .173611)
LOOT_SIZE = (1.114452, 3.520267, 1.245769)


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8'))


def source_check():
    source = SOURCE.read_text(encoding='utf-8')
    world = (ROOT / 'Tidegate/TidegateWorld.cs').read_text(encoding='utf-8')
    assert source.count('node.gameObject.AddComponent<BoxCollider>().size = part.Size;') == 1
    assert world.count('TidegateBuildingCollision.RestoreMissingParts(Root.transform);') == 1
    assert world.index('TidegateBuildingCollision.RestoreMissingParts(Root.transform);') < world.index('foreach (Collider collider')
    box = dict(center=(0, .5, 0), size=(1, 1, 1), yaw=0.0, id='test')
    assert blocks_player(box, (0, 0, 0))
    assert not blocks_player(dict(box, center=(0, 1.75, 0)), (0, 0, 0)), '上方门楣不可当成地面障碍'
    assert not blocks_player(box, (.72, 0, .72)), '胶囊不可按方形脚印判断转角'
    ramps = re.findall(r'AlignRamp\(fit, "([^"]+)", ([\d.-]+)f, ([\d.-]+)f\);', source)
    defs = {name: (float(foot), float(top)) for name, foot, top in ramps}
    assert len(ramps) == len(defs) and defs.keys() == {
        'COL_Wall_Fit_Flight0_Ramp', 'COL_Wall_Fit_Flight1_Ramp',
        'COL_Prop_Fit_MouthRamp', 'COL_Wall_Fit_StoopRamp',
    }, '生产恢复必须登记四处斜面，各一次'
    assert all(foot < top for foot, top in defs.values()), '坡顶必须高于坡脚'
    return defs


def ramp_check(defs, data):
    """用实际发布的凸体和平台标高复核四处斜面。新包齐平，旧包在运行时只调整纵轴。"""
    plan = data['plan']
    targets = {
        'COL_Wall_Fit_StoopRamp': (plan['stoop'], 0),
        'COL_Prop_Fit_MouthRamp': (plan['mouth'], 2),
        **{f'COL_Wall_Fit_Flight{i}_Ramp': (plan['quay'], 2) for i in range(len(plan['quay']['flights']))},
    }
    assert defs.keys() == targets.keys()
    for name, (item, axis) in targets.items():
        points = next(r['points'] for r in data['solids'] if r['name'] == name)
        foot, head = sorted({y for _, y, _ in points})[-2:]
        top = item['top']
        assert defs[name] == (foot, top), name
        assert abs(top - head) < .001 or abs(top - head - .08) < .001, name
        run = max(p[axis] for p in points) - min(p[axis] for p in points)
        assert 0 < top - foot < run, f'{name} 坡度不得达到 45 度'
        lip = item['z'] if item is plan['mouth'] else item['head'] - (item['tread'] if item is plan['quay'] else 0)
        assert [p[axis] for p in points if p[1] == head] == [lip, lip], f'{name} 坡顶未接上平台'


def serialized_boxes(scene):
    from verify_raid_indoor_roofs import world_matrix, xyz

    def active(node):
        while node:
            g, t = scene.nodes[node]
            if not g.m_IsActive:
                return False
            node = t.m_Father.path_id
        return True

    for node in scene.descendants(scene.unique('Collision')):
        go, _ = scene.nodes[node]
        if not active(node) or not go.m_Name.startswith(('COL_Prop', 'COL_Wall')):
            continue
        for c in go.m_Component:
            if c.component.type.name != 'BoxCollider':
                continue
            box = c.component.read()
            if not box.m_Enabled or box.m_IsTrigger:
                continue
            m = world_matrix(scene, node)
            center = m[:3, :3] @ xyz(box.m_Center) + m[:3, 3]
            size = [s * math.sqrt(sum(m[r, i] ** 2 for r in range(3))) for i, s in enumerate(xyz(box.m_Size))]
            yield dict(id=go.m_Name, center=(center[0], center[1], -center[2]), size=size,
                       yaw=-math.atan2(m[0, 2], m[2, 2]),
                       turn=[[m[r, i] / math.sqrt(sum(m[k, i] ** 2 for k in range(3))) * (-1 if (r == 2) != (i == 2) else 1)
                              for i in range(3)] for r in range(3)])


def door_routes(building, boxes):
    """房内 .1 m 网格，边的中点也要能容纳胶囊。种子为真实门洞内的落脚带。"""
    x0, z0, x1, z1 = building['footprint']
    floor = building['floorY']
    nearby = [b for b in boxes if x0 - 3 <= b['center'][0] <= x1 + 3 and z0 - 3 <= b['center'][2] <= z1 + 3]
    nx, nz = round((x1 - x0) / STEP), round((z1 - z0) / STEP)

    def foot(ix, iz):
        return x0 + ix * STEP, floor, z0 + iz * STEP

    def clear(at):
        return not any(blocks_player(b, at) for b in nearby)

    free = {(ix, iz) for ix in range(nx + 1) for iz in range(nz + 1) if clear(foot(ix, iz))}
    seeds = set()
    for side, pos, *width in building['doors']:
        for ix, iz in free:
            x, _, z = foot(ix, iz)
            edge = {'n': iz == 0, 's': iz == nz, 'w': ix == 0, 'e': ix == nx}[side]
            if edge and abs((x if side in ('n', 's') else z) - pos) <= (width[0] if width else 2) * .5 - .3:
                seeds.add((ix, iz))
    assert seeds, f'{building["id"]} 门口没有胶囊净空'
    seen, queue = set(seeds), deque(seeds)
    while queue:
        x, z = queue.popleft()
        for dx, dz in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            p = x + dx, z + dz
            if p in free and p not in seen and clear(foot(x + .5 * dx, z + .5 * dz)):
                seen.add(p)
                queue.append(p)
    return [foot(*point) for point in seen]


def can_interact(foot, anchor, yaw, valve):
    x, y, z = anchor
    dx, dz = x - foot[0], z - foot[2]
    reach = math.hypot(dx, dz)
    if reach > 1.65:
        return False
    direction = PROBE_FORWARD / max(.001, reach)
    query = foot[0] + dx * direction, foot[1] + PROBE_Y, foot[2] + dz * direction
    if valve:
        return math.dist(query, anchor) <= 1.1 + PROBE_RADIUS
    ox, oy, oz = LOOT_CENTER
    c, s = math.cos(yaw), math.sin(yaw)
    center = x + ox*c - oz*s, y + oy, z + ox*s - oz*c
    trigger = dict(center=center, size=LOOT_SIZE, yaw=yaw)
    return box_distance_sq(trigger, query) <= PROBE_RADIUS**2


def verify_door_openings(buildings, before, added):
    """量每栋真门洞的进出短线，不将架空横梁的整个水平投影当成墙。"""
    verified = 0
    for building in buildings:
        x0, z0, x1, z1 = building['footprint']
        floor = building['floorY']
        for side, center, *width in building['doors']:
            edge = {'n': z0, 's': z1, 'w': x0, 'e': x1}[side]
            horizontal = side in ('n', 's')
            doorway = (center, edge) if horizontal else (edge, center)
            def neighbors(boxes):
                return [b for b in boxes if math.dist(doorway, (b['center'][0], b['center'][2]))
                        <= math.hypot(b['size'][0], b['size'][2]) * .5 + 1.7]
            old, new = neighbors(before), neighbors(added)
            alternatives = []
            half = (width[0] if width else 2) * .5 - .3
            for i in range(-int(half / STEP), int(half / STEP) + 1):
                cross = center + i * STEP
                path = [(cross, floor, edge + depth * STEP) if horizontal else
                        (edge + depth * STEP, floor, cross) for depth in range(-5, 6)]
                if not any(blocks_player(b, foot) for foot in path for b in old):
                    alternatives.append(path)
            if alternatives:
                assert any(not any(blocks_player(b, foot) for foot in path for b in new) for path in alternatives), (
                    f'{building["id"]} 原有 {side} 门被新增实体封住'
                )
                verified += 1
    assert verified > 0
    return verified


def marker_data(scene, ids):
    from verify_raid_indoor_roofs import world_matrix
    nodes = scene.indexed('Loot') | scene.indexed('Interact')
    for name in ids:
        m = world_matrix(scene, nodes[name])
        x, y, z = m[:3, 3]
        yield name, ((x, y, -z), -math.atan2(m[0, 2], m[2, 2]))


def verify_visuals(scene, parts):
    """代理每块须实际命中同楼或同种散布包网格，防止打包坐标翻转或网格已移走。"""
    import numpy as np
    from verify_raid_indoor_roofs import world_matrix
    from UnityPy.helpers.MeshHelper import MeshHandler
    vertices = {}
    for row in parts:
        fields = row['id'].split('_')
        if fields[0] == 'B':
            building = fields[1]
            nodes = tuple(scene.unique(f'BLD_{building}_{suffix}') for suffix in ('Contents', 'LowWalls', 'Roof'))
        else:
            # 单块礁石由作者工程 TidegateRocks.cs 按原位重做，三种合在 Reef_Loose 一张网格里
            prefix = 'Reef_Loose' if fields[0] in ('rock1', 'rock2', 'rock3') else f'Scatter_{fields[0]}_'
            nodes = tuple(node for name in scene.named if name.startswith(prefix) for node in scene.named[name])
        if nodes not in vertices:
            points = []
            for node in nodes:
                for ref in scene.components(node, 'MeshFilter'):
                    filt = ref.read()
                    mesh = MeshHandler(filt.m_Mesh.read())
                    mesh.process()
                    obj = filt.m_GameObject.read()
                    owner = next(c.component.path_id for c in obj.m_Component if c.component.type.name == 'Transform')
                    matrix = world_matrix(scene, owner)
                    world = np.asarray(mesh.m_Vertices) @ matrix[:3, :3].T + matrix[:3, 3]
                    world[:, 2] *= -1
                    points.append(world)
            vertices[nodes] = np.concatenate(points)
        points = vertices[nodes] - row['center']
        c, s = math.cos(row['yaw']), math.sin(row['yaw'])
        local = np.column_stack((points[:, 0]*c - points[:, 2]*s, points[:, 1], points[:, 0]*s + points[:, 2]*c))
        assert np.any(np.all(np.abs(local) <= np.asarray(row['size']) * .5 + .012, axis=1)), (
            f'{row["id"]} 没有对到发布包可见模型'
        )


# 两头翘出去的枝杈盒子包不住，另有贴身碰撞兜着（COL_Prop_Fit_Driftwood*）
LOOSE = {'driftwood': .6}


def snug(row, points):
    """这只盒子和它那一件模型贴不贴：盒子外 0.3 米以内看得见的顶点，有几成落在盒子里（放宽 3 厘米）。"""
    import numpy as np
    c, s = math.cos(row['yaw']), math.sin(row['yaw'])
    local = (points - row['center']) @ np.array(row.get('turn') or [[c, 0, s], [0, 1, 0], [-s, 0, c]])
    half = np.asarray(row['size']) * .5
    near = np.all(np.abs(local) <= half + .3, axis=1)
    return np.count_nonzero(np.all(np.abs(local) <= half + .03, axis=1)) / max(1, np.count_nonzero(near))


def verify_scatter(scene, original, parts):
    """散件的盒子要跟着模型走：模型挪了、照坡摆歪了，盒子还留在原处，就是一块看不见却挡人的东西。
    包里的、进图时照旧表补的都查。只看「有没有一个点落在盒子里」查不出歪一点、低一截的。"""
    import numpy as np
    import re
    from verify_raid_indoor_roofs import world_matrix
    from UnityPy.helpers.MeshHelper import MeshHandler
    clouds = {}
    for name in scene.named:
        kind = re.match(r'Scatter_([A-Za-z0-9]+)_PROTO', name)
        for node in scene.named[name] if kind else ():
            for ref in scene.components(node, 'MeshFilter'):
                filt = ref.read()
                mesh = MeshHandler(filt.m_Mesh.read())
                mesh.process()
                matrix = world_matrix(scene, node)
                world = np.asarray(mesh.m_Vertices) @ matrix[:3, :3].T + matrix[:3, 3]
                clouds.setdefault(kind.group(1), []).append(world * [1, 1, -1])
    clouds = {kind: np.concatenate(v) for kind, v in clouds.items()}
    checked, wrong = 0, []
    for row in original + parts:
        piece = re.fullmatch(r'(?:COL_Prop_O_)?([A-Za-z0-9]+)_\d+', row['id'])
        if not piece or piece.group(1) not in clouds:
            continue
        checked += 1
        share = snug(row, clouds[piece.group(1)])
        if share < LOOSE.get(piece.group(1), .9):
            wrong.append('%s 只包住 %d%%' % (row['id'], round(share * 100)))
    assert not wrong, '散件的盒子和看得见的模型错开了：' + '，'.join(wrong)
    assert checked >= 50, f'只对到 {checked} 件散件，命名或打包变了'
    return checked


def author_check():
    from tidegate_legacy_collision import legacy_parts, runtime_rows, scatter_bounds

    kit = read_json(KIT)
    kit_source = ROOT / 'docs/design/tidegate-town/v2/js/kit-buildings.js'
    if kit_source.is_file():
        assert hashlib.sha256(kit_source.read_bytes()).hexdigest() == kit['sourceSha256'], '建筑生成器已变，请重算部件'
    ledger = read_json(LEDGER)
    layout = read_json(LAYOUT)
    parts = legacy_parts(kit, ledger, layout, scatter_bounds(SCATTER))
    actual = [line for line in SOURCE.read_text(encoding='utf-8').splitlines() if 'new Part("' in line]
    assert actual == list(runtime_rows(parts)), '生产恢复盒与作者部件尺寸或位置不一致'
    return layout, parts, actual


def artifact_check(layout, parts, actual):
    from tidegate_legacy_collision import legacy_interactions
    from verify_raid_indoor_roofs import Scene, world_matrix

    scene = Scene(BUNDLE)
    original = list(serialized_boxes(scene))
    existing = {row['id'] for row in original}
    parts = [row for row, line in zip(parts, actual) if line.split('"')[1] not in existing]
    verify_visuals(scene, parts)
    scattered = verify_scatter(scene, original, parts)
    boxes = original + parts
    spawn_height = world_matrix(scene, scene.indexed('Markers')['PlayerSpawn'])[1, 3]
    verify_standing_markers(layout, boxes, spawn_height)
    open_doors = verify_door_openings(layout['buildings'], original, parts)
    buildings = {b['id']: b for b in layout['buildings']}
    interactions = legacy_interactions(layout)
    markers = dict(marker_data(scene, (name for _, name in interactions)))
    routes = {}
    for part, name in interactions:
        building = part.split('_')[1]
        if building not in routes:
            routes[building] = door_routes(buildings[building], boxes)
        anchor, yaw = markers[name]
        assert any(can_interact(foot, anchor, yaw, name.startswith('GP_valve_')) for foot in routes[building]), (
            f'{name} 从 {building} 门口到不了官方交互触发范围'
        )
    print(f'实包复算：{len(parts)} 块新增实体、{scattered} 件散件的盒子贴着模型、{len(markers)} 个交互点、{len(routes)} 座建筑入口、{open_doors} 个原有门洞保持可通行')


def main():
    ramps = source_check()
    if FIT.exists():
        ramp_check(ramps, read_json(FIT))
    author_files = (KIT, LEDGER, LAYOUT, SCATTER)
    authored = author_check() if all(path.exists() for path in author_files) else None
    missing = [path.relative_to(ROOT).as_posix() for path in (FIT, *author_files, BUNDLE) if not path.exists()]
    if missing:
        source_only = os.environ.get('BOSSRUSH_GUARD_SOURCE_ONLY') == '1'
        status = 'PARTIAL' if source_only else 'FAIL'
        print(f"TidegateBuildingCollisionPropertyTest: {status} 缺 {', '.join(missing)}。已检查生产接线与几何判据")
        return 2 if source_only else 1
    artifact_check(*authored)
    print('TidegateBuildingCollisionPropertyTest: PASS')
    return 0


if __name__ == '__main__':
    sys.exit(main())
