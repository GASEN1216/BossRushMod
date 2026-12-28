"""Build or verify independent UnityFS stream-layout experiments for Moonwatch."""

if not __debug__:
    raise SystemExit('望月川流送工具要求启用断言。请移除 -O、-OO 或 PYTHONOPTIMIZE 后重试。')

from argparse import ArgumentParser
from hashlib import file_digest, sha256
from pathlib import Path
from struct import Struct, pack, pack_into
import csv
import gc
import json
import re
from tempfile import NamedTemporaryFile

import UnityPy
from UnityPy.helpers.ResourceReader import get_resource_data
from UnityPy.streams import EndianBinaryWriter

from moonwatch_mesh_streams import EMPTY_STREAM, PREFIXES, object_key, select_static_meshes


UNITY_VERSION = '2022.3.62f3'
UNITYPY_VERSION = '1.25.3'
SCENE = 'BuildPlayer-MoonwatchRaid'
SHARED = SCENE + '.sharedAssets'
RESOURCE = SHARED + '.resS'
RESOURCE_PATH = f'archive:/{SCENE}/{RESOURCE}'
SCENE_PATH = 'Assets/Moonwatch/MoonwatchRaid.unity'
PROP_NAME = re.compile(r'Prop_(256|512|1024)_(p\d{3}|gap\d{3}|capsized_boat_b|driftwood_log|driftwood_pile|driftwood_stump|karst_boulder|karst_column|karst_ledge|karst_stalagmites|karst_wall_slab|oil_drum_raft)')
OBJECT_ROW = Struct('<qqIi')
READ_SIZE = 1 << 20
ZERO_LENGTH = bytes(4)
ZERO_STREAM = bytes(16)


def digest(data):
    return sha256(data).hexdigest()


def bundle_facts(path):
    with path.open('rb') as stream:
        return {'path': str(path), 'bytes': path.stat().st_size, 'sha256': file_digest(stream, 'sha256').hexdigest()}


def load_bundle(path, has_resource):
    env = UnityPy.load(str(path))
    [bundle] = env.files.values()
    layout = bundle.signature, bundle.version, bundle.version_engine, int(bundle.dataflags)
    assert layout == ('UnityFS', 8, UNITY_VERSION, 579), (path, layout)
    assert (bundle._block_info_flags & 63) in (2, 3), '归档没有使用预期的 LZ4 块'
    assert list(bundle.files) == [SHARED, SCENE] + ([RESOURCE] if has_resource else []), list(bundle.files)
    assert list(bundle.container) == [SCENE_PATH]
    assert [bundle.files[name].flags for name in (SHARED, SCENE)] == [4, 4]
    assert f'archive:/{SCENE}/{SHARED}' in {entry.path for entry in bundle.files[SCENE].externals}
    if has_resource:
        assert bundle.files[RESOURCE].flags == 0
    return bundle


def transfer(reader, start, end, consume):
    assert 0 <= start <= end <= reader.Length, (start, end, reader.Length)
    reader.Position = start
    while start < end:
        amount = min(end - start, READ_SIZE)
        chunk = reader.read_bytes(amount)
        assert len(chunk) == amount
        consume(chunk)
        start += amount


def hash_range(reader, end):
    hashed = sha256()
    transfer(reader, 0, end, hashed.update)
    return hashed.hexdigest()


def object_row(obj):
    return OBJECT_ROW.pack(obj.path_id, obj.byte_start - obj.assets_file.header.data_offset, obj.byte_size, obj.type_id)


def serialized_metadata(member):
    assert member.header.version == 22 and member.header.endian == '<', member.name
    member.reader.Position = 0
    header = bytearray(member.reader.read_bytes(member.header.data_offset))
    objects = list(member.objects.values())
    anchor = b''.join(object_row(obj) for obj in objects[:6])
    table = header.find(anchor)
    assert table != -1 and header.find(anchor, table + 1) == -1, member.name
    for i, obj in enumerate(objects):
        position = table + i * OBJECT_ROW.size
        assert header[position:position + OBJECT_ROW.size] == object_row(obj), (member.name, obj.path_id)
    return header, table


def normalized_metadata(member):
    header, table = serialized_metadata(member)
    header[24:32] = bytes(8)  # SerializedFile 长度。
    for i in range(len(member.objects)):
        position = table + i * OBJECT_ROW.size + 8
        header[position:position + 12] = bytes(12)  # 对象数据偏移和长度。
    return digest(header)


def splice_member(shared, replaced):
    header, table = serialized_metadata(shared)
    rows = {path_id: table + i * OBJECT_ROW.size for i, path_id in enumerate(shared.objects)}
    output = EndianBinaryWriter()
    output.flags = shared.flags
    output.write_bytes(header)
    position = shared.header.data_offset
    for obj in sorted(shared.objects.values(), key=lambda item: item.byte_start):
        transfer(shared.reader, position, obj.byte_start, output.write_bytes)
        position = obj.byte_start + obj.byte_size
        offset = output.Position - shared.header.data_offset
        data = replaced.get(obj.path_id)
        if data is None:
            count = obj.byte_size
            transfer(shared.reader, obj.byte_start, position, output.write_bytes)
        else:
            count = len(data)
            output.write_bytes(data)
            output.write_bytes(bytes((obj.byte_size - count) % 8))
        pack_into('<qI', header, rows[obj.path_id] + 8, offset, count)
    transfer(shared.reader, position, shared.reader.Length, output.write_bytes)

    end = output.Position
    pack_into('>Q', header, 24, end)
    output.Position = 0
    output.write_bytes(header)
    output.Position = end
    return output


def choose_textures(bundle, expected_count):
    selected = {}
    names = set()
    for name in (SHARED, SCENE):
        for obj in bundle.files[name].objects.values():
            if obj.type.name != 'Texture2D':
                continue
            texture_name = obj.peek_name()
            if not texture_name.startswith('Prop_'):
                continue
            assert name == SHARED and PROP_NAME.fullmatch(texture_name), (name, texture_name)
            assert texture_name not in names, texture_name
            names.add(texture_name)
            selected[obj.path_id] = {'name': texture_name}
    assert len(selected) == expected_count, (f'预期 {expected_count} 张 Prop 纹理', len(selected))
    return selected, {}


def choose_targets(bundle, meshes, expected_count):
    if meshes:
        return select_static_meshes(bundle.files[SHARED], bundle.files[SCENE])
    return choose_textures(bundle, expected_count)


def texture_count(tree):
    width, height, mipmaps = tree['m_Width'], tree['m_Height'], tree['m_MipCount']
    [cap, _asset_id] = PROP_NAME.fullmatch(tree['m_Name']).groups()
    assert 0 < min(width, height) <= max(width, height) <= int(cap), tree['m_Name']
    assert tree['m_TextureFormat'] == 10 and tree['m_ImageCount'] == 1 and tree['m_TextureDimension'] == 2
    assert not tree['m_IsReadable'] and tree['m_StreamingMipmaps'] and not tree['m_MipsStripped']
    assert mipmaps == max(width, height).bit_length() and mipmaps > 1
    size = 0
    for level in range(mipmaps):
        x, y = max(1, width >> level), max(1, height >> level)
        size += ((x + 3) // 4) * ((y + 3) // 4) * 8  # BC1，4×4 压缩块占 8 字节。
    assert size == tree['m_CompleteImageSize']
    return size


def inline_payload(tree, meshes):
    if meshes:
        return tree['m_VertexData']['m_DataSize']
    return tree['image data']


def inline_record(raw, payload):
    assert len(payload) > 0 and raw.endswith(ZERO_STREAM)
    # Unity 把内嵌字节数组补齐到四字节边界。潮闸镇的单通道水面遮罩有一个尾垫字节，
    # 它只属于序列化记录，写进流式成员的大小仍是有效数据的长度。
    record = pack('<I', len(payload)) + payload + bytes(-len(payload) % 4)
    position = raw.find(record)
    assert position >= 0 and raw.find(record, position + 1) == -1, '无法唯一定位原始内嵌数据字段'
    assert position + len(record) <= len(raw) - len(ZERO_STREAM)
    return position, record


def stream_record(path, offset, size):
    path_data = path.encode('utf-8')
    return pack('<QII', offset, size, len(path_data)) + path_data + bytes(-len(path_data) % 4)


def build_candidate(source, output, meshes, expected_count):
    bundle = load_bundle(source, has_resource=meshes)
    selected, reasons = choose_targets(bundle, meshes, expected_count)
    shared, scene = bundle.files[SHARED], bundle.files[SCENE]
    resource = EndianBinaryWriter()
    resource.flags = 0
    if meshes:
        prefix = bundle.files[RESOURCE]
        transfer(prefix, 0, prefix.Length, resource.write_bytes)

    replacements = {}
    total = 0
    for path_id in sorted(selected):
        obj = shared.objects[path_id]
        tree = obj.read_typetree()
        payload = inline_payload(tree, meshes)
        assert tree['m_StreamData'] == EMPTY_STREAM
        if not meshes:
            assert len(payload) == texture_count(tree)
        raw = obj.get_raw_data()
        position, record = inline_record(raw, payload)

        resource.align_stream(16)
        offset = resource.Position
        resource.write_bytes(payload)
        suffix = stream_record(RESOURCE_PATH, offset, len(payload))
        replacements[path_id] = raw[:position] + ZERO_LENGTH + raw[position + len(record):-len(ZERO_STREAM)] + suffix
        total += len(payload)

    bundle.files[SHARED] = splice_member(shared, replacements)
    scene.reader.flags = scene.flags
    bundle.files[SCENE] = scene.reader
    bundle.files[RESOURCE] = resource
    print('MOONWATCH_STREAM_REPACK', output.parent.name, len(selected), total, reasons, flush=True)

    packed = bundle.save(packer='original')
    with output.open('xb') as stream:
        stream.write(packed)
    print('MOONWATCH_STREAM_WRITTEN', bundle_facts(output), flush=True)


def unchanged_records(bundle, moved, baseline=None):
    rows = {}
    for member in (bundle.files[SHARED], bundle.files[SCENE]):
        for obj in member.objects.values():
            if member.name == SHARED and obj.path_id in moved:
                continue
            key = object_key(obj)
            record = (obj.type_id, obj.byte_size, digest(obj.get_raw_data()))
            if baseline is not None:
                assert baseline[key] == record, key
            rows[key] = record
    return rows


def fixed_member_data(shared, rows, candidate=False):
    """Hash all bytes outside moved records and the added alignment padding."""
    hashed = sha256()
    position = shared.header.data_offset
    for path_id in sorted(rows, key=lambda index: shared.objects[index].byte_start):
        obj = shared.objects[path_id]
        transfer(shared.reader, position, obj.byte_start, hashed.update)
        position = obj.byte_start + obj.byte_size
        if candidate:
            padding = (rows[path_id]['serializedBefore'] - obj.byte_size) % 8
            shared.reader.Position = position
            assert shared.reader.read_bytes(padding) == bytes(padding)
            position += padding
    transfer(shared.reader, position, shared.reader.Length, hashed.update)
    return hashed.hexdigest()


def snapshot(source, meshes, expected_count):
    bundle = load_bundle(source, has_resource=meshes)
    shared, scene = bundle.files[SHARED], bundle.files[SCENE]
    rows, reasons = choose_targets(bundle, meshes, expected_count)
    for path_id, row in rows.items():
        obj = shared.objects[path_id]
        tree = obj.read_typetree()
        data = inline_payload(tree, meshes)
        assert tree['m_StreamData'] == EMPTY_STREAM
        if not meshes:
            assert len(data) == texture_count(tree)
        raw = obj.get_raw_data()
        field, _record = inline_record(raw, data)
        row.update(pathId=path_id, payloadBytes=len(data), payloadSHA256=digest(data), typeId=obj.type_id,
                   serializedBefore=obj.byte_size, rawBeforeSHA256=digest(raw), fieldOffset=field)
        if meshes:
            indices = bytes(tree['m_IndexBuffer'])
            row.update(vertexCount=tree['m_VertexData']['m_VertexCount'], indexBytes=len(indices), indexSHA256=digest(indices))
        else:
            row.update(width=tree['m_Width'], height=tree['m_Height'], mips=tree['m_MipCount'])

    resource = bundle.files.get(RESOURCE)
    resource_size = resource.Length if resource is not None else 0
    resource_sha = hash_range(resource, resource_size) if resource is not None else digest(b'')
    return (rows, reasons, unchanged_records(bundle, rows), normalized_metadata(shared), fixed_member_data(shared, rows),
            hash_range(scene.reader, scene.reader.Length), resource_size, resource_sha)


def verify_payload(obj, resource, row, meshes):
    tree = obj.read_typetree()
    assert not inline_payload(tree, meshes) and obj.type_id == row['typeId']
    stream = tree['m_StreamData']
    path, offset, count = stream['path'], stream['offset'], stream['size']
    assert path == RESOURCE_PATH and offset % 16 == 0 and count == row['payloadBytes']
    resource.Position = offset
    data = resource.read_bytes(count)
    assert len(data) == count and digest(data) == row['payloadSHA256'], row['name']

    if meshes:
        independent = get_resource_data(path, obj.assets_file, offset, count)
        assert digest(bytes(tree['m_IndexBuffer'])) == row['indexSHA256']
    else:
        assert count == texture_count(tree)
        independent = obj.read().get_image_data()
    assert independent == data

    raw = obj.get_raw_data()
    tail = stream_record(path, offset, count)
    position = row['fieldOffset']
    assert raw.endswith(tail) and raw[position:position + 4] == ZERO_LENGTH
    restored = raw[:position] + pack('<I', count) + data + raw[position + 4:-len(tail)] + ZERO_STREAM
    assert len(restored) == row['serializedBefore'] and digest(restored) == row['rawBeforeSHA256'], row['name']
    row.update(offset=offset, serializedAfter=obj.byte_size)
    return offset, offset + count


def write_report(path, write):
    # 将内容写入新文件后替换报告路径，避免跟随输出目录内的现有链接。
    stream = NamedTemporaryFile('w', encoding='utf-8', newline='', dir=path.parent, delete=False)
    temp = Path(stream.name)
    try:
        with stream:
            write(stream)
        temp.replace(path)
    finally:
        temp.unlink(missing_ok=True)


def verify_candidate(source, candidate, meshes, expected_count):
    source_facts = bundle_facts(source)
    rows, reasons, before, meta, fixed_data, scene_sha, prefix_size, prefix_sha = snapshot(source, meshes, expected_count)
    gc.collect()
    bundle = load_bundle(candidate, has_resource=True)
    shared, scene, resource = (bundle.files[name] for name in (SHARED, SCENE, RESOURCE))
    assert hash_range(scene.reader, scene.reader.Length) == scene_sha
    assert normalized_metadata(shared) == meta and fixed_member_data(shared, rows, candidate=True) == fixed_data
    assert hash_range(resource, prefix_size) == prefix_sha, '原资源前缀有变化'
    assert unchanged_records(bundle, rows, before) == before

    spans = [verify_payload(shared.objects[path_id], resource, row, meshes) for path_id, row in rows.items()]
    end = prefix_size
    for start, stop in sorted(spans):
        assert 0 <= start - end < 16 and start < stop <= resource.Length
        resource.Position = end
        assert resource.read_bytes(start - end) == bytes(start - end)
        end = stop
    assert end == resource.Length

    ordered = sorted(rows.values(), key=lambda row: (row['name'], row['pathId']))
    total = sum(row['payloadBytes'] for row in ordered)
    result = {'source': source_facts, 'candidate': bundle_facts(candidate), 'relocatedObjects': len(rows),
              'relocatedPayloadBytes': total, 'originalObjectRecordsReconstructed': len(rows),
              'untouchedObjectRecords': len(before), 'resourcePrefixBytes': prefix_size,
              'resourcePrefixSHA256': prefix_sha, 'resourceBytes': resource.Length,
              'addedResourcePaddingBytes': resource.Length - prefix_size - total, 'resourcePath': RESOURCE_PATH,
              'sceneSHA256': scene_sha, 'sharedNormalizedMetadataSHA256': meta, 'sharedUnmovedDataSHA256': fixed_data,
              'compression': {'archiveFlags': int(bundle.dataflags), 'firstBlock': bundle._block_info_flags & 63}}
    if meshes:
        result.update(originalIndexBytes=sum(row['indexBytes'] for row in ordered), excluded=reasons,
                      groups={prefix: sum(row['name'].startswith(prefix) for row in ordered) for prefix in PREFIXES})
    report_dir = candidate.parent
    def write_payloads(stream):
        writer = csv.DictWriter(stream, ordered[0].keys(), delimiter='\t', lineterminator='\n')
        writer.writeheader()
        for row in ordered:
            writer.writerow(dict(row, paths=' | '.join(row['paths'])) if meshes else row)

    write_report(report_dir / 'payloads.tsv', write_payloads)
    write_report(report_dir / 'proof.json', lambda stream: stream.write(json.dumps(result, indent=2, ensure_ascii=False) + '\n'))
    print('MOONWATCH_STREAM_OK', report_dir.name, len(before), len(rows), total, result['candidate']['sha256'], flush=True)


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=('build', 'verify'), help='build 写出，再逐项验证；verify 只写验证报告')
    parser.add_argument('--source', type=Path, required=True, help='作者导出的原始出击包')
    parser.add_argument('--expected-sha', required=True, help='已审定的原包 SHA-256')
    parser.add_argument('--output-dir', type=Path, required=True, help='独立的候选与报告目录')
    parser.add_argument('--expected-textures', type=int, default=809, help='预期 Prop 纹理数，默认 809')
    parser.add_argument('--mesh', action='store_true', help='在通过纹理验证后追加静态显示网格阶段')
    args = parser.parse_args()
    assert UnityPy.__version__ == UNITYPY_VERSION, f'需要 UnityPy {UNITYPY_VERSION}'
    source, root = args.source.resolve(strict=True), args.output_dir.resolve()
    expected = args.expected_sha.lower()
    assert re.fullmatch(r'[0-9a-f]{64}', expected) and args.expected_textures > 0
    assert root != source.parent, '请为候选指定独立输出目录'
    actual = bundle_facts(source)
    assert actual['sha256'] == expected, (f'原包 SHA-256 与预期 {expected} 不符', actual)

    texture = root / 'texture' / 'moonwatch_raid'
    mesh = root / 'mesh' / 'moonwatch_raid'
    stages = [(source, texture, False)]
    if args.mesh:
        stages.append((texture, mesh, True))
    for _input, output, _meshes in stages:
        assert output.parent.resolve().is_relative_to(root), output.parent
        assert output.resolve().is_relative_to(root) and output.resolve() != source, output
        if args.action == 'build':
            assert not output.exists() and not output.is_symlink(), f'候选已存在 {output}'
        else:
            assert output.is_file(), f'找不到候选 {output}'

    for input_path, output, meshes in stages:
        if args.action == 'build':
            output.parent.mkdir(parents=True, exist_ok=True)
            build_candidate(input_path, output, meshes, args.expected_textures)
            gc.collect()
        verify_candidate(input_path, output, meshes, args.expected_textures)
        gc.collect()
    assert bundle_facts(source) == actual, '原始输入在操作期间发生变化'


if __name__ == '__main__':
    main()
