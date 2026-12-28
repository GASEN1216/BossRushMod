"""把末班、望月川、潮闸镇和天空岛出击包里的贴图和显示网格顶点搬进包内的流式成员（.resS），别的一个字节不动，再逐件核对。

Unity 打场景包时把这些数据塞在主文件里，进图要在普通内存里整份过一遍，这块池子进图后也不还给系统。
放进 .resS 就直接上传显卡。画面数据不变，文件还是一个。做法照 tools/moonwatch_streams.py（望月川 2026-12-15 实测）。

    python -X utf8 tools/lastshift_streams.py deliver [Unity 打出来的包]      # 出包后的固定一步：改成流式、核对，过了才换进 Assets/arenas
    python -X utf8 tools/lastshift_streams.py build  <Unity 打出来的包> <新包>
    python -X utf8 tools/lastshift_streams.py verify <Unity 打出来的包> <新包> [--report 清单.tsv]

用 --map tidegate / sky_island / moonwatch 选择其他地图，默认 lastshift。其他地图需显式传入源包。
末班 deliver 不写包路径就用作者工程的 LastShiftRaidExport/lastshift_raid。三个动作最后都会逐件核对，成功标记 LASTSHIFT_STREAM_OK。
build 遇到新包已存在时不覆盖。忘了跑这一步，画面和玩法都看不出来，只是进图多占内存，所以判包工具和 tests/LastShiftBundleStreamGuard.py 都会查。
"""
if not __debug__:
    raise SystemExit('改包工具要求启用断言，去掉 -O / PYTHONOPTIMIZE 再跑')

import argparse
import csv
import gc
import os
from collections import Counter
from pathlib import Path

import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
from UnityPy.helpers.ResourceReader import get_resource_data
from UnityPy.streams import EndianBinaryWriter

from moonwatch_mesh_streams import EMPTY_STREAM, find_mesh_users, has_eligible_buffers, object_key
from moonwatch_streams import (UNITYPY_VERSION, ZERO_LENGTH, ZERO_STREAM, bundle_facts, digest, hash_range,
                               inline_record, normalized_metadata, splice_member, stream_record, transfer)
from unity_project_path import find_unity_project

TEXTURES = 'Texture2D', 'Texture2DArray', 'Texture3D'
ROOT = Path(__file__).resolve().parents[1]


class Layout:
    def __init__(self, name, folder):
        self.name = name
        self.scene = 'BuildPlayer-' + folder + 'Raid'
        self.shared = self.scene + '.sharedAssets'
        self.resource = self.shared + '.resS'
        self.resource_path = 'archive:/' + self.scene + '/' + self.resource
        self.scene_path = 'Assets/' + folder + '/' + folder + 'Raid.unity'
        self.released = ROOT / 'Assets/arenas' / (name + '_raid')
        self.staging = ROOT / 'Build' / (name + '-streams') / self.released.name


LAYOUTS = {name: Layout(name, folder) for name, folder in (
    ('lastshift', 'LastShiftYard'), ('tidegate', 'Tidegate'),
    ('sky_island', 'SkyIsland'), ('moonwatch', 'Moonwatch'))}
DEFAULT = LAYOUTS['lastshift']


def load(path, streamed, layout=DEFAULT):
    [bundle] = UnityPy.load(str(path)).files.values()
    assert bundle.signature == 'UnityFS' and (bundle._block_info_flags & 63) in (2, 3), '不是 LZ4 分块的 UnityFS 包'
    assert list(bundle.files) == [layout.shared, layout.scene] + [layout.resource] * (streamed or layout.name == 'moonwatch'), list(bundle.files)
    assert [p.lower() for p in bundle.container] == [layout.scene_path.lower()], list(bundle.container)
    return bundle


def payload(tree, kind):
    return bytes(tree['image data'] if kind in TEXTURES else tree['m_VertexData']['m_DataSize'])


def movable(bundle, layout=DEFAULT):
    """能搬、还没搬的：不留内存副本的贴图；只给显示用、不留内存副本的网格。碰撞、粒子、会合批的小网格不动。"""
    shared, skipped, rows = bundle.files[layout.shared], Counter(), {}
    users, excluded, drawn = find_mesh_users((shared, bundle.files[layout.scene]))
    for path_id, obj in shared.objects.items():
        kind = obj.type.name
        if kind in TEXTURES:
            tree = obj.read_typetree()
            ok = not tree['m_IsReadable'] and tree['m_StreamData'] == EMPTY_STREAM and len(tree['image data']) > 0
        elif kind == 'Mesh':
            tree, key = obj.read_typetree(), object_key(obj)
            ok = key not in excluded and has_eligible_buffers(tree) and users[key] and all(go is not None and object_key(go) in drawn for go in users[key])
        else:
            continue
        if ok:
            rows[path_id] = kind
        else:
            skipped[kind] += 1
    return rows, skipped


def choose(bundle, layout=DEFAULT):
    rows, skipped = movable(bundle, layout)
    assert rows, '没有能搬的数据'
    return rows, skipped


def problems(path, layout=DEFAULT):
    """给判包工具和守卫用：这个出击包是不是流式的，不是就说清楚差在哪。约 1 秒。"""
    [bundle] = UnityPy.load(str(path)).files.values()
    if layout.shared not in bundle.files or layout.scene not in bundle.files:
        return [layout.name + ' 出击包成员不符：' + ', '.join(bundle.files)]
    rows, _ = movable(bundle, layout)
    objects = bundle.files[layout.shared].objects
    size = sum(len(payload(objects[i].read_typetree(), kind)) for i, kind in rows.items())
    errors = []
    resource = bundle.files.get(layout.resource)
    if resource is None or not resource.Length:
        errors.append('包里没有有效流式成员 ' + layout.resource)
    else:
        for obj in objects.values():
            if obj.type.name not in TEXTURES + ('Mesh',):
                continue
            st = obj.read_typetree()['m_StreamData']
            if st['size'] and (st['path'] != layout.resource_path or st['offset'] < 0 or
                               st['offset'] + st['size'] > resource.Length):
                errors.append('流式引用不在包内 ' + str(obj.path_id))
    if rows:
        names = sorted((objects[i].peek_name() or '无名') for i in rows)
        errors.append('还有 %d 件贴图和网格塞在主文件里，共 %.1f MB：%s' % (len(rows), size / 1e6, '、'.join(names[:4])))
    return errors


def build(source, target, layout=DEFAULT):
    bundle = load(source, False, layout)
    shared, scene = bundle.files[layout.shared], bundle.files[layout.scene]
    rows, skipped = choose(bundle, layout)
    resource, replaced, total = EndianBinaryWriter(), {}, Counter()
    resource.flags = 0
    if layout.resource in bundle.files:
        prefix = bundle.files[layout.resource]
        resource.flags = prefix.flags
        transfer(prefix, 0, prefix.Length, resource.write_bytes)
    for path_id, kind in sorted(rows.items(), key=lambda r: (r[1] == 'Mesh', r[0])):        # 贴图在前，网格在后
        obj = shared.objects[path_id]
        data, raw = payload(obj.read_typetree(), kind), obj.get_raw_data()
        position, record = inline_record(raw, data)
        resource.align_stream(16)
        offset = resource.Position
        resource.write_bytes(data)
        replaced[path_id] = raw[:position] + ZERO_LENGTH + raw[position + len(record):-len(ZERO_STREAM)] + stream_record(layout.resource_path, offset, len(data))
        total[kind] += len(data)
    bundle.files[layout.shared] = splice_member(shared, replaced)
    scene.reader.flags = scene.flags
    bundle.files[layout.scene] = scene.reader
    bundle.files[layout.resource] = resource
    packed = bundle.save(packer='original')
    target.parent.mkdir(parents=True, exist_ok=True)
    with target.open('xb') as f:
        f.write(packed)
    print('搬走', dict(Counter(rows.values())), {k: '%.1f MB' % (v / 1e6) for k, v in total.items()}, '留在原处', dict(skipped), flush=True)


def looks(obj, kind):
    """解出来的样子：贴图是压缩块原文，网格是解码后的位置、法线、颜色、四组坐标和三角形。"""
    item = obj.read()
    if kind in TEXTURES:
        sd = item.m_StreamData
        data = get_resource_data(sd.path, obj.assets_file, sd.offset, sd.size) if sd is not None and sd.size else payload(obj.read_typetree(), kind)
        return digest(bytes(data)), len(data)
    handler = MeshHandler(item)
    handler.process()
    parts = [handler.m_Vertices, handler.m_Normals, handler.m_Tangents, handler.m_Colors, handler.m_UV0, handler.m_UV1, handler.m_UV2, handler.m_UV3, handler.m_IndexBuffer]
    return digest(repr(parts).encode()), handler.m_VertexCount


def verify(source, target, report=None, layout=DEFAULT):
    old, new = load(source, False, layout), load(target, True, layout)
    rows, _ = choose(old, layout)
    a, b, resource = old.files[layout.shared], new.files[layout.shared], new.files[layout.resource]
    # 场景成员、对象表、没搬的对象：逐字节相同
    assert hash_range(old.files[layout.scene].reader, old.files[layout.scene].reader.Length) == hash_range(new.files[layout.scene].reader, new.files[layout.scene].reader.Length), '场景成员变了'
    assert normalized_metadata(a) == normalized_metadata(b), '对象表变了'
    assert list(a.objects) == list(b.objects) and all(a.objects[i].type_id == b.objects[i].type_id for i in a.objects)
    still = [i for i in a.objects if i not in rows]
    assert all(a.objects[i].get_raw_data() == b.objects[i].get_raw_data() for i in still), '没搬的对象变了'
    # 搬走的对象：把流式数据填回去，要和原来的记录一模一样
    spans = []
    for path_id, kind in rows.items():
        raw, tree = b.objects[path_id].get_raw_data(), b.objects[path_id].read_typetree()
        before, st = a.objects[path_id].get_raw_data(), tree['m_StreamData']
        data = payload(a.objects[path_id].read_typetree(), kind)
        assert not payload(tree, kind) and st['path'] == layout.resource_path and st['offset'] % 16 == 0 and st['size'] == len(data), tree['m_Name']
        resource.Position = st['offset']
        assert resource.read_bytes(st['size']) == data, tree['m_Name']
        position, record = inline_record(before, data)
        tail = stream_record(layout.resource_path, st['offset'], st['size'])
        assert raw.endswith(tail) and raw[:position] + record + raw[position + 4:-len(tail)] + ZERO_STREAM == before, tree['m_Name']
        spans.append((st['offset'], st['offset'] + st['size']))
    end = 0
    if layout.resource in old.files:
        prefix = old.files[layout.resource]
        end = prefix.Length
        assert hash_range(prefix, end) == hash_range(resource, end), '原流式数据被改写'
    for start, stop in sorted(spans):
        assert 0 <= start - end < 16, '流式成员里有空洞或重叠'
        end = stop
    assert end == resource.Length
    # 解出来再比一遍：每张贴图、每个网格
    table, differ = [], Counter()
    for path_id, obj in a.objects.items():
        kind = obj.type.name
        if kind not in TEXTURES + ('Mesh',):
            continue
        (h1, n1), (h2, n2) = looks(obj, kind), looks(b.objects[path_id], kind)
        differ[kind] += h1 != h2 or n1 != n2
        table.append((kind, obj.peek_name(), path_id, n1, '搬了' if path_id in rows else '没动', h1[:16], h2[:16]))
    count = Counter(t[0] for t in table)
    print('解出来逐件比：' + '，'.join('%s %d 件、不一致 %d' % (k, count[k], differ[k]) for k in count), '| 没搬的对象', len(still), '个逐字节相同', flush=True)
    assert not sum(differ.values())
    if report:
        with Path(report).open('w', encoding='utf-8', newline='') as f:
            w = csv.writer(f, delimiter='\t', lineterminator='\n')
            w.writerow(('类型', '名字', '编号', '顶点数或字节数', '搬没搬', '原包', '新包'))
            w.writerows(sorted(table))
    for path in (source, target):
        facts = bundle_facts(path)
        print(facts['bytes'], facts['sha256'], path)
    print(layout.name.upper() + '_STREAM_OK', len(rows), '件搬进流式成员，共 %.1f MB' % (sum(b-a for a, b in spans) / 1e6), flush=True)


def deliver(source, layout=DEFAULT):
    if source is None:
        assert layout is DEFAULT, '请明确指定源包路径'
        project = find_unity_project()
        assert project, '找不到作者工程，把 Unity 打出来的包写在命令后面'
        source = Path(project) / 'LastShiftRaidExport/lastshift_raid'
    assert source.resolve() != layout.staging.resolve(), '不能直接以暂存包为源包'
    layout.staging.unlink(missing_ok=True)
    build(source, layout.staging, layout)
    gc.collect()
    verify(source, layout.staging, layout.staging.with_name('逐件比对.tsv'), layout)
    gc.collect()
    os.replace(layout.staging, layout.released)
    print(layout.name.upper() + '_DELIVERED', bundle_facts(layout.released)['sha256'], layout.released, flush=True)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('action', choices=('deliver', 'build', 'verify'))
    p.add_argument('source', type=Path, nargs='?')
    p.add_argument('target', type=Path, nargs='?')
    p.add_argument('--report', help='逐件比对清单写到哪')
    p.add_argument('--map', choices=LAYOUTS, default=DEFAULT.name)
    a = p.parse_args()
    layout = LAYOUTS[a.map]
    assert UnityPy.__version__ == UNITYPY_VERSION, '要 UnityPy ' + UNITYPY_VERSION
    if a.action == 'deliver':
        return deliver(a.source, layout)
    if a.source is None or a.target is None:
        p.error('build 和 verify 要写两个包路径')
    assert a.source.resolve() != a.target.resolve(), '新包不能盖住原包'
    if a.action == 'build':
        build(a.source, a.target, layout)
        gc.collect()
    verify(a.source, a.target, a.report, layout)


if __name__ == '__main__':
    main()
