"""Read the *shipped* scene bundles; compare indoor volumes, roof membership and layout (L2, no game/slot)."""
import argparse
import hashlib
import itertools
import json
import math
from pathlib import Path

import UnityPy
import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler

ROOT = Path(__file__).resolve().parents[1]
DRESSING = ('Creeper_', 'Greens_', 'Skylight_', 'Landmark_')


class Scene:
    def __init__(self, path):
        self.env = UnityPy.load(str(path))
        self.nodes, self.named = {}, {}
        for obj in self.env.objects:
            if obj.type.name != "Transform":
                continue
            t = obj.read()
            g = t.m_GameObject.read()
            self.nodes[obj.path_id] = (g, t)
            self.named.setdefault(g.m_Name, []).append(obj.path_id)

    def children(self, root):
        return [p.path_id for p in self.nodes[root][1].m_Children]

    def descendants(self, root):
        yield root
        for t in self.children(root):
            yield from self.descendants(t)

    def components(self, root, kind):
        return [c.component for t in self.descendants(root) for c in self.nodes[t][0].m_Component
                if c.component.type.name == kind]

    def unique(self, name):
        vals = self.named[name]
        assert len(vals) == 1, (name, vals)
        return vals[0]

    def indexed(self, name):
        children = self.children(self.unique(name))
        result = {self.nodes[t][0].m_Name: t for t in children}
        assert len(result) == len(children)
        return result


def close(left, right):
    return all(math.isclose(x, y, abs_tol=.002) for x, y in zip(left, right))


def xyz(v):
    return (v.x, v.y, v.z)


def footprint(s, node, center, size):
    g, t = s.nodes[node]
    colliders = [r.component for r in g.m_Component if r.component.type.name == 'BoxCollider']
    assert len(colliders) == 1, g.m_Name
    box = colliders[0].read()
    assert (g.m_Layer == 2 and box.m_Enabled and box.m_IsTrigger and close(xyz(box.m_Center), (0, 0, 0))
            and close(xyz(box.m_Size), size) and close(xyz(t.m_LocalPosition), center)), (g.m_Name, center, size)


def world_matrix(scene, node):
    t = scene.nodes[node][1]
    q = t.m_LocalRotation
    x, y, z, w = q.x, q.y, q.z, q.w
    rotation = np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                         [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                         [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])
    matrix = np.eye(4)
    matrix[:3, :3] = rotation @ np.diag(xyz(t.m_LocalScale))
    matrix[:3, 3] = xyz(t.m_LocalPosition)
    return world_matrix(scene, t.m_Father.path_id) @ matrix if t.m_Father.path_id else matrix


def clipped_polygon(triangle, height, above):
    output = []
    for i, a in enumerate(triangle):
        b = triangle[(i + 1) % 3]
        keep_a = a[1] >= height if above else a[1] <= height
        keep_b = b[1] >= height if above else b[1] <= height
        if keep_a:
            output.append(a)
        if keep_a != keep_b:
            output.append(a + (b-a) * ((height-a[1]) / (b[1]-a[1])))
    return np.asarray(output)


def area_moment(polygon):
    area, moment = 0.0, np.zeros(3)
    for i in range(1, len(polygon)-1):
        tri = polygon[[0, i, i+1]]
        part = np.linalg.norm(np.cross(tri[1]-tri[0], tri[2]-tri[0])) / 2
        area += part
        moment += part * tri.mean(axis=0)
    return area, moment


def dressed(scene, node):
    """分好组以后另加的挂件：外墙爬藤、屋顶和柜上的盆栽、驾驶楼顶的船用件。它们不在原模型里，单独核对归属。"""
    name = scene.nodes[node][0].m_Name
    return 'halo' if name.startswith('LampHalo') else name.startswith(DRESSING)


def packed_triangles(scene, root, origin, dressing=False):
    for node in scene.descendants(root):
        if dressed(scene, node) != dressing:
            continue
        for ref in scene.nodes[node][0].m_Component:
            if ref.component.type.name != 'MeshFilter':
                continue
            mesh = MeshHandler(ref.component.read().m_Mesh.read())
            mesh.process()
            matrix = world_matrix(scene, node)
            vertices = np.asarray(mesh.m_Vertices) @ matrix[:3, :3].T + matrix[:3, 3]
            vertices[:, 2] *= -1
            vertices -= origin
            for indices in mesh.get_triangles():
                yield from vertices[np.asarray(indices, dtype=int)]


def lamp_halos(scene, layout):
    """夜灯的光晕归对组。挂在楼上、塔上的灯，人进屋会跟着屋顶一起收走，光也得一起收，不然就悬在半空。

    布局里挨着楼的灯（6.6 米高的是街上的灯杆，不算）逐盏查：光在自己那栋的屋顶组里，街上那一整份里没有它。"""
    light = layout['lighthouse']
    homes = [(b['id'], *b['footprint']) for b in layout['buildings']]
    homes.append(('lighthouse', light['x']-1, light['z']-1, light['x']+1, light['z']+1))
    middle = lambda root: np.asarray([t.mean(0) for t in packed_triangles(scene, root, np.zeros(3), 'halo')]).reshape(-1, 3)
    near = lambda faces, at: len(faces) and np.linalg.norm(faces-at, axis=1).min() < .3
    street, lamps, lit = middle(scene.unique('LampHalos')), 0, 0
    for name, x0, z0, x1, z1 in homes:
        glow = middle(scene.unique('BLD_' + name + '_Roof'))
        for suffix in ('LowWalls', 'Contents'):
            assert not len(middle(scene.unique('BLD_' + name + '_' + suffix))), (name, suffix, 'lamp glow left floating indoors')
        own = [np.array([x, y-.04, z]) for x, y, z in layout['nightLamps'] if abs(y-6.6) > .02 and x0-.8 < x < x1+.8 and z0-.8 < z < z1+.8]
        for at in own:
            assert not near(street, at), (name, 'lamp glow left floating indoors', at.tolist())
            assert near(glow, at), (name, 'lamp lost its glow', at.tolist())
        lamps, lit = lamps+len(own), lit+bool(own)
    assert lit >= 23 and len(street), ('lamp glow missing', lit, len(street))
    return lamps, lit


def replaced_goods(path):
    """构建报告里写明的「原位换新」小件：每栋楼每组换掉了哪几块、各多少面。报告必须就是这个包的。"""
    for report in (path.parent / 'tidegate_build_report.json', ROOT / 'ArtSource/Tidegate/tidegate_unity_build_report.json'):
        if not report.exists():
            continue
        raw = json.loads(report.read_text('utf-8'))
        if raw.get('bundleSHA256', '').lower() == hashlib.sha256(path.read_bytes()).hexdigest():
            replaced = raw.get('smallGoods', {}).get('replaced', {})
            replaced.setdefault('tide', {}).setdefault('LowWalls', []).append(doorstep())
            return replaced
    raise AssertionError(('No build report matches this bundle', str(path)))


def doorstep():
    """潮位站西门口那块十厘米厚的悬空薄板换成了石阶（TidegateStoop.cs），不在小件报告里，尺寸认 fit_colliders.json 的 plan.stoop。"""
    s = json.loads((ROOT / 'ArtSource/Tidegate/fit_colliders.json').read_text('utf-8'))['plan']['stoop']
    return dict(min=[s['wall']-.45, s['top'], s['z']-s['half']], max=[s['wall'], s['top']+.1, s['z']+s['half']], triangles=12)


def check_replaced(name, suffix, polygons, used_area, boxes, origin):
    """没找到的面只能是报告里换掉的那几块，一面不多一面不少；换掉以后不许留半截。返回还在的面。

    网堆里的浮球挨得很紧，一块的方盒里会有邻球的几面，所以逐块只查「不少」，合起来查「恰好」。
    球的两极有零面积的三角形，两边都不计。"""
    gone = set()
    for box in boxes:
        # 报告里是 Unity 世界坐标，布局是 three.js 坐标（z 反号）
        lo, hi = np.asarray(box['min'], dtype=float), np.asarray(box['max'], dtype=float)
        lo[2], hi[2] = -hi[2], -lo[2]
        lo, hi = lo-origin-.004, hi-origin+.004
        hits = {i for i, tri in enumerate(polygons) if used_area[i] == 0 and area_moment(tri)[0] > 1e-7
                and (tri >= lo).all() and (tri <= hi).all()}
        assert len(hits) >= box['triangles'], (name, suffix, 'replaced goods do not match the report', box, len(hits))
        gone |= hits
    wanted = sum(box['triangles'] for box in boxes)
    assert len(gone) == wanted, (name, suffix, 'replaced goods do not match the report', len(gone), wanted)
    kept = np.ones(len(polygons), dtype=bool)
    kept[list(gone)] = False
    return kept


def check_dressing(scene, name, suffix, root, origin, half, cut):
    """挂件要归对组：贴着这栋楼，矮墙上的不高过切口（进屋后不会悬在半空）。"""
    count = 0
    for tri in packed_triangles(scene, root, origin, True):
        count += 1
        assert (np.abs(tri[:, [0, 2]]) <= half + 1.3).all(), (name, suffix, 'dressing far from its building', tri.tolist())
        if suffix == 'LowWalls':
            assert tri[:, 1].max() <= cut + .2, (name, 'creeper left floating indoors', float(tri[:, 1].max()))
    return count


def semantic_roof_faces(scene, layout, replaced):
    """Validate the visible indoor result: low structural walls, whole furniture, no floating upper shell."""
    raw = json.loads((ROOT / 'ArtSource/Tidegate/fbx/tidegate_roof_faces.json').read_text('utf-8'))
    source = ROOT / 'docs/design/tidegate-town/v2/js/kit-buildings.js'
    assert raw['schema'] == 2 and raw['lowWallHeight'] == .9, 'Stale indoor ownership data'
    if source.exists():
        assert hashlib.sha256(source.read_bytes()).hexdigest() == raw['sourceSha256'], 'Indoor ownership source changed; regenerate semantic data'
    cut = raw['lowWallHeight']
    totals = dict(Roof=0, LowWalls=0, Contents=0)
    dressing = 0
    for b in layout['buildings']:
        name = b['id']
        source_groups = raw['buildings'][name]
        polygons = dict(Roof=[], LowWalls=[], Contents=[])
        polygons['Roof'].extend(np.asarray(t).reshape(3, 3) for t in source_groups['upper'])
        polygons['Contents'].extend(np.asarray(t).reshape(3, 3) for t in source_groups['contents'])
        for t in source_groups['structure']:
            tri = np.asarray(t).reshape(3, 3)
            if tri[:, 1].max() <= cut + .00001:
                polygons['LowWalls'].append(tri)
            elif tri[:, 1].min() >= cut - .00001:
                polygons['Roof'].append(tri)
            else:
                polygons['LowWalls'].append(clipped_polygon(tri, cut, False))
                polygons['Roof'].append(clipped_polygon(tri, cut, True))
        x0, z0, x1, z1 = b['footprint']
        origin = np.array([(x0+x1)/2, b['floorY'], (z0+z1)/2])
        covered_renderers = set()
        for suffix, expected in polygons.items():
            root = scene.unique('BLD_' + name + '_' + suffix)
            covered_renderers.update(p.path_id for p in scene.components(root, 'MeshRenderer'))
            buckets, candidates, targets = {}, [], []
            for source_id, polygon in enumerate(expected):
                area, moment = area_moment(polygon)
                targets.append((area, moment))
                # A clipped quad may use either diagonal after the FBX importer changes triangle winding.
                for indices in itertools.combinations(range(len(polygon)), 3):
                    tri = polygon[list(indices)]
                    if area_moment(tri)[0] < 1e-12:
                        continue
                    candidate_id = len(candidates)
                    candidates.append((source_id, tri))
                    buckets.setdefault(tuple(np.floor(tri.mean(0)*20).astype(int)), []).append(candidate_id)
            used_area = np.zeros(len(expected)); used_moment = np.zeros((len(expected), 3))
            count, max_height = 0, -float('inf')
            for triangle in packed_triangles(scene, root, origin):
                count += 1
                max_height = max(max_height, triangle[:, 1].max())
                if suffix == 'LowWalls':
                    assert max_height <= cut + .001, (name, 'high wall remains visible indoors', max_height)
                area, moment = area_moment(triangle)
                if area < 1e-12:
                    continue
                center = triangle.mean(0)
                lo = np.floor((center-.0003)*20).astype(int)
                hi = np.floor((center+.0003)*20).astype(int)
                matched = None
                for cell in itertools.product(*(range(lo[k], hi[k]+1) for k in range(3))):
                    for candidate_id in buckets.get(cell, ()):
                        source_id, wanted = candidates[candidate_id]
                        if used_area[source_id] + area > targets[source_id][0] + .0002:
                            continue
                        distances = np.abs(triangle[:, None, :] - wanted[None, :, :]).max(axis=2)
                        if distances.min(axis=0).max() < .0003 and distances.min(axis=1).max() < .0003:
                            matched = source_id
                            break
                    if matched is not None:
                        break
                assert matched is not None, (name, suffix, 'unexpected or duplicated indoor geometry', triangle.tolist())
                used_area[matched] += area; used_moment[matched] += moment
            kept = check_replaced(name, suffix, expected, used_area, replaced.get(name, {}).get(suffix, []), origin)
            used_area, used_moment = used_area[kept], used_moment[kept]
            target_area = np.asarray([t[0] for t in targets])[kept]
            target_moment = np.asarray([t[1] for t in targets])[kept]
            assert np.allclose(used_area, target_area, atol=.0002, rtol=.0002), (name, suffix, 'missing surfaces', float(np.abs(used_area-target_area).max()))
            # Compare centroids in metres: an absolute first-moment epsilon incorrectly tightens
            # positional precision with face area (e.g. the bank's 40.5 m2 floor triangles).
            nonzero = target_area > 1e-12
            assert (used_area[nonzero] > 0).all(), (name, suffix, 'missing small surface')
            used_centroid = used_moment[nonzero] / used_area[nonzero, None]
            target_centroid = target_moment[nonzero] / target_area[nonzero, None]
            assert np.allclose(used_centroid, target_centroid, atol=.0003, rtol=0), (name, suffix, 'surface coverage differs')
            if suffix == 'LowWalls':
                assert max_height >= cut - .002, (name, 'low wall lost')
            if suffix == 'Contents':
                expected_max = max(tri[:, 1].max() for tri, keep in zip(expected, kept) if keep)
                assert abs(max_height-expected_max) < .001, (name, 'furniture clipped', max_height, expected_max)
                assert count == kept.sum(), (name, 'furniture triangle count changed', count, int(kept.sum()))
            assert count > 0, (name, suffix, 'missing indoor group')
            totals[suffix] += count
            dressing += check_dressing(scene, name, suffix, root, origin, np.array([(x1-x0)/2, (z1-z0)/2]), cut)
        parent = scene.unique('BLD_' + name + '_' + b['style'])
        all_renderers = {p.path_id for p in scene.components(parent, 'MeshRenderer')}
        assert covered_renderers == all_renderers, (name, 'unowned renderer may float indoors')
    print(f"Tidegate indoor geometry: {totals['Roof']} hidden upper faces; {totals['LowWalls']} low-wall faces <= {cut} m; {totals['Contents']} original floor/furniture faces intact; {dressing} dressing faces in the right group")


def lamp_room(s, node):
    """潮闸镇灯塔底屋，后加的第 24 间：不在布局的楼表里，也没有原始语义面，尺寸认 fit_colliders.json 的 plan.light。

    收掉上半截以后，留在眼前的墙不许高过切口，陈设不许高过一个人半头（靠最里面那堵墙的柜子连顶上的东西放宽到一米七五），塔身一件都不许漏在外面。"""
    plan = json.loads((ROOT / 'ArtSource/Tidegate/fit_colliders.json').read_text('utf-8'))['plan']['light']
    footprint(s, node, (plan['x'], plan['floor']+1.5, plan['z']), (plan['room'], 4, plan['room']))
    parent = s.unique('BLD_lighthouse')
    owned, reach = set(), {}
    for suffix in ('Roof', 'LowWalls', 'Contents'):
        root = s.unique('BLD_lighthouse_' + suffix)
        refs = s.components(root, 'MeshRenderer')
        assert refs, ('lighthouse', suffix, 'missing indoor group')
        assert suffix != 'Roof' or all(r.read().m_CastShadows for r in refs), 'lighthouse roof stops casting its shadow'
        owned.update(r.path_id for r in refs)
        faces = np.asarray(list(packed_triangles(s, root, np.zeros(3))) + list(packed_triangles(s, root, np.zeros(3), True)))
        away = np.hypot(faces[:, :, 0] - plan['x'], faces[:, :, 2] + plan['z'])
        reach[suffix] = float(faces[:, :, 1].min()), float(faces[:, :, 1].max()), float(away.max())
        # 镜头从南往北看：靠北墙的柜子挡不住人，别处的高东西会
        front = faces[-faces[:, :, 2].mean(1) < plan['z'] + 1.5]
        reach[suffix + 'Front'] = float(front[:, :, 1].max())
    assert owned == {r.path_id for r in s.components(parent, 'MeshRenderer')}, 'lighthouse: unowned renderer may float indoors'
    assert reach['LowWalls'][1] <= plan['low'] + .02, ('lighthouse', 'high wall remains visible indoors', reach['LowWalls'])
    assert reach['ContentsFront'] <= plan['floor'] + 1.45, ('lighthouse', 'furniture sticks out of the open room', reach['ContentsFront'])
    assert reach['Contents'][1] <= plan['floor'] + 1.75, ('lighthouse', 'locker goods stand taller than a person', reach['Contents'])
    # 平背的柜子靠着圆墙，两个后角会嵌进墙里十几厘米；只要没从外面那一面穿出来就行
    assert reach['Contents'][2] <= plan['outer'] - .05, ('lighthouse', 'furniture pokes through the wall', reach['Contents'])
    assert reach['Roof'][1] > 10, ('lighthouse', 'tower shaft is not in the hidden group', reach['Roof'])
    return len(s.components(s.unique('BLD_lighthouse_Roof'), 'MeshRenderer'))


def tide(layout, path):
    s = Scene(path)
    rooms = s.indexed("TidegateIndoorRooms")
    assert set(rooms) == {b['id'] for b in layout['buildings']} | {'lighthouse'}
    renderers = lamp_room(s, rooms['lighthouse'])
    for b in layout['buildings']:
        name = b['id']
        x0, z0, x1, z1 = b['footprint']
        footprint(s, rooms[name], ((x1+x0)/2, b['floorY']+1.5, -(z1+z0)/2), (x1-x0, 4, z1-z0))
        roof = s.unique('BLD_'+name+'_Roof')
        refs = s.components(roof, 'MeshRenderer')
        assert refs, 'Indoor upper shell missing '+name
        assert all(r.read().m_CastShadows for r in refs), name
        renderers += len(refs)
    # Runtime now only switches the roof renderers with official ShadowOnly. Reject a stale shader
    # bundle that can still dither exterior buildings, cut ground-floor walls, or fade a roof outdoors.
    shaders = [o.read().m_ParsedForm for o in s.env.objects if o.type.name == 'Shader']
    env = [shader for shader in shaders if shader.m_Name == 'BossRush/Tidegate/Environment']
    assert len(env) == 1, 'Environment shader missing/duplicated'
    properties = {prop.m_Name for prop in env[0].m_PropInfo.m_Props}
    obsolete = properties & {'_TidegateExterior', '_TidegateRuin', '_TidegateRoofBackAt'}
    assert not obsolete, ('Stale indoor shader: rebuild tidegate_raid', sorted(obsolete))
    semantic_roof_faces(s, layout, replaced_goods(path))
    lamps, lit = lamp_halos(s, layout)
    print(f'Tidegate lamps: {lamps} glows on {lit} buildings leave with their roof')
    print(f'Tidegate: {len(rooms)} indoor footprints (lighthouse ground floor included), {renderers} upper-building renderers, low walls/furniture checked')


def negative_semantic(layout, path):
    # Modify only decoded scene relationships in memory; never write the packed resource.
    scene = Scene(path)
    replaced = replaced_goods(path)
    # 找一栋墙上有爬藤的，好验证「屋顶那半截爬藤挂错组」也会被抓住
    name = next(b['id'] for b in layout['buildings'] if 'Creeper_'+b['id'] in scene.named)
    root = lambda suffix: scene.nodes[scene.unique('BLD_' + name + '_' + suffix)][1]
    roof, low, contents = root('Roof'), root('LowWalls'), root('Contents')
    original = lambda group: next(p for p in group.m_Children if scene.components(p.path_id, 'MeshFilter') and not dressed(scene, p.path_id))
    upper_child, furniture_child = original(roof), original(contents)
    creeper = next(p for p in roof.m_Children if p.path_id == scene.unique('Creeper_'+name))
    for target, child, expected in ((low, upper_child, 'high wall remains visible indoors'),
                                    (contents, upper_child, 'unexpected or duplicated indoor geometry'),
                                    (roof, furniture_child, 'unexpected or duplicated indoor geometry'),
                                    (low, creeper, 'creeper left floating indoors')):
        target.m_Children.append(child)
        try:
            semantic_roof_faces(scene, layout, replaced)
        except AssertionError as err:
            assert expected in str(err), err
        else:
            raise AssertionError('bad indoor ownership went unnoticed: ' + expected)
        finally:
            target.m_Children.pop()
    # 灯塔底屋没有原始语义面，自己一套判据：塔身漏进矮墙那一组、占地盒放大到塔外都要转红
    lamp = scene.indexed('TidegateIndoorRooms')['lighthouse']
    tower, stub = scene.nodes[scene.unique('BLD_lighthouse_Roof')][1], scene.nodes[scene.unique('BLD_lighthouse_LowWalls')][1]
    stub.m_Children.append(next(p for p in tower.m_Children if scene.components(p.path_id, 'MeshFilter')))
    try:
        lamp_room(scene, lamp)
    except AssertionError as err:
        assert 'high wall remains visible indoors' in str(err), err
    else:
        raise AssertionError('tower left visible in the lighthouse room went unnoticed')
    finally:
        stub.m_Children.pop()
    scene.nodes[lamp][1].m_LocalPosition.x += 1
    try:
        lamp_room(scene, lamp)
    except AssertionError as err:
        assert 'lighthouse' in str(err), err
    else:
        raise AssertionError('shifted lighthouse room went unnoticed')
    finally:
        scene.nodes[lamp][1].m_LocalPosition.x -= 1
    # 陈设高过人（往上抬四成米）、从墙外面穿出来（往北挪四成米）也要转红。这一组的父节点放大一百倍、躺倒着放，局部 z 才朝上
    goods = scene.nodes[scene.unique('BLD_lighthouse_Contents')][1].m_LocalPosition
    for axis, expected in (('z', 'furniture sticks out of the open room'), ('y', 'furniture pokes through the wall')):
        setattr(goods, axis, getattr(goods, axis) + .004)
        try:
            lamp_room(scene, lamp)
        except AssertionError as err:
            assert expected in str(err), err
        else:
            raise AssertionError('misplaced lighthouse furniture went unnoticed: ' + expected)
        finally:
            setattr(goods, axis, getattr(goods, axis) - .004)
    # 楼上的灯晕挂到矮墙那组，或者干脆没了，都要转红
    glow = next(p for p in roof.m_Children if scene.nodes[p.path_id][0].m_Name == 'LampHalo')
    for put, expected in ((low.m_Children, 'lamp glow left floating indoors'), ([], 'lamp lost its glow')):
        roof.m_Children.remove(glow)
        put.append(glow)
        try:
            lamp_halos(scene, layout)
        except AssertionError as err:
            assert expected in str(err), err
        else:
            raise AssertionError('misplaced lamp glow went unnoticed: ' + expected)
        finally:
            put.remove(glow)
            roof.m_Children.append(glow)
    # 报告少写一块换掉的小件，就该当成丢了面
    building = next(b for b in replaced if any(replaced[b].values()))
    suffix = next(k for k, boxes in replaced[building].items() if boxes)
    dropped = replaced[building][suffix].pop()
    try:
        semantic_roof_faces(scene, layout, replaced)
    except AssertionError as err:
        assert building in str(err), err
    else:
        raise AssertionError('missing furniture went unnoticed')
    finally:
        replaced[building][suffix].append(dropped)
    print('Negative: high wall left visible, floating upper equipment, hidden furniture, floating creeper, stray lamp glow, leaking tower, shifted lamp room, tall or protruding lamp room furniture and unreported missing goods correctly rejected')


def sky(layout, path):
    s = Scene(path)
    volumes = s.indexed("SkyPavilionRooms")
    assert set(volumes) == {'pavilion0', 'pavilion1'}
    supports = sorted((b for b in layout['obstacles'] if b['id'].startswith('F_PavilionSupport')), key=lambda b:b['id'])
    assert len(supports) == 8
    for r, label in enumerate(sorted(volumes)):
        bs = supports[4*r:4*r+4]
        xmin, xmax = min(b['center'][0] for b in bs), max(b['center'][0] for b in bs)
        zmin, zmax = min(b['center'][2] for b in bs), max(b['center'][2] for b in bs)
        floor = bs[0]['center'][1]-bs[0]['size'][1]/2
        footprint(s, volumes[label], ((xmin+xmax)/2, floor+1.5, (zmax+zmin)/2), (xmax-xmin+1.2,4,zmax-zmin+1.2))
        roof = s.unique('BLD_'+label+'_Roof')
        assert len(s.components(roof, 'MeshRenderer')) == 2
        bound = {f.read().m_Mesh.read().m_Name for f in s.components(roof, 'MeshFilter')}
        assert bound == {'SkyRoom_VIS_F_Teal_'+str(r+1), 'SkyRoom_VIS_F_Brass_'+str(r+1)}, bound
    print('SkyIsland: both four-column pavilions keep separate tile/brass roofs and their own exact footprints')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--negative-check', action='store_true')
    parser.add_argument('--map', choices=('default','moonwatch'), default='default')
    parser.add_argument('--bundle', type=Path)
    args = parser.parse_args()
    if args.map == 'moonwatch':
        # 望月川独有的门、屋顶语义与反例共用判包实现，默认两张图不加载作者工程。
        from verify_moonwatch_bundle_shaders import rooms
        from unity_project_path import find_unity_project
        path = args.bundle or Path(find_unity_project())/'MoonwatchRaidExport/moonwatch_raid'
        rooms(path, args.negative_check)
        return
    tg = json.loads((ROOT/'ArtSource/Tidegate/export/tidegate_layout.json').read_text('utf-8'))
    path = args.bundle or ROOT/'Assets/arenas/tidegate_raid'
    tide(tg, path)
    if args.negative_check:
        negative_semantic(tg, path)
        # Enlarging the warehouse towards its neighbouring room must be rejected by actual packed geometry.
        next(b for b in tg['buildings'] if b['id']=='wh1')['footprint'][2] += 9
        try:
            tide(tg, path)
        except AssertionError as err:
            assert 'wh1' in str(err), err
        else:
            raise AssertionError('enlarged warehouse went unnoticed')
        print('Negative: 9 m warehouse encroachment correctly rejected')
    sky(json.loads((ROOT/'ArtSource/SkyIsland/layout.json').read_text('utf-8-sig')), ROOT/'Assets/arenas/sky_island_raid')


if __name__ == '__main__':
    main()
