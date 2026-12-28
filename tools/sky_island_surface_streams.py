"""天空岛观感包出包后执行 python -X utf8 tools/sky_island_surface_streams.py <Unity 包> <新包>。
Unity 构建会重设不可读网格的 KeepVertices / KeepIndices。只处理本包只含显示用途的网格。
所有索引保留原位，顶点追加到原流式文件，写后重新解包反向比对每个对象。
"""
import argparse
import gc
import struct
from pathlib import Path

from lastshift_streams import (UnityPy, EndianBinaryWriter, ZERO_LENGTH, ZERO_STREAM, inline_record,
                               stream_record, transfer, splice_member, normalized_metadata, hash_range)


def load(path):
    [bundle] = UnityPy.load(str(path)).files.values()
    main, res = bundle.files
    assert bundle.signature == 'UnityFS' and main.startswith('CAB-') and res == main + '.resS'
    assets = bundle.files[main]
    assert not any(o.type.name in ('MeshCollider', 'SkinnedMeshRenderer', 'ParticleSystemRenderer')
                   for o in assets.objects.values()), '网格用途变了，重新检查'
    return bundle, assets, bundle.files[res], 'archive:/' + main + '/' + res


def check_stream(st, path, limit):
    assert st['path'] == path and st['size'] > 0 and 0 <= st['offset'] <= limit - st['size']


def build(source, target):
    bundle, assets, orig, path = load(source)
    resource = EndianBinaryWriter()
    resource.flags = orig.flags
    transfer(orig, 0, orig.Length, resource.write_bytes)
    replaced = {}
    for i, obj in assets.objects.items():
        if obj.type.name != 'Mesh':
            continue
        tree = obj.read_typetree()
        assert not tree['m_IsReadable'] and not tree['m_MeshCompression']
        if tree['m_StreamData']['size']:
            check_stream(tree['m_StreamData'], path, orig.Length)
            assert not tree['m_KeepVertices'] and not tree['m_KeepIndices']
            continue
        raw = obj.get_raw_data()
        # 此版 Mesh 序列化中 IndexFormat(int32) 紧随保留标记。定位后再用新包类型树独立验算。
        indices = bytes(tree['m_IndexBuffer'])
        record = struct.pack('<BBiI', tree['m_KeepVertices'], tree['m_KeepIndices'],
                             tree['m_IndexFormat'], len(indices)) + indices
        flags = raw.index(record)
        assert indices and raw.count(record) == 1
        data = bytes(tree['m_VertexData']['m_DataSize'])
        pos, inline = inline_record(raw, data)
        assert pos >= flags + len(record) and data
        resource.align_stream(16)
        offset = resource.Position
        resource.write_bytes(data)
        replaced[i] = (raw[:flags] + bytes(2) + raw[flags+2:pos] + ZERO_LENGTH +
                       raw[pos+len(inline):-len(ZERO_STREAM)] + stream_record(path, offset, len(data)))
    assert replaced, '没有需要搬的显示网格'
    main, res = bundle.files
    bundle.files[main] = splice_member(assets, replaced)
    bundle.files[res] = resource
    with target.open('xb') as f:
        f.write(bundle.save(packer='original'))
    print('converted', len(replaced), 'stream delta', resource.Position - orig.Length, flush=True)


def verify(source, target):
    old, a, orig, path = load(source)
    new, b, resource, path2 = load(target)
    assert list(old.files) == list(new.files) and path == path2
    assert normalized_metadata(a) == normalized_metadata(b) and list(a.objects) == list(b.objects)
    assert hash_range(orig, orig.Length) == hash_range(resource, orig.Length)
    end = orig.Length
    meshes = 0
    for i, obj in a.objects.items():
        other = b.objects[i]
        assert obj.type_id == other.type_id
        if obj.type.name != 'Mesh':
            assert obj.get_raw_data() == other.get_raw_data(), i
            continue
        meshes += 1
        before, after = obj.read_typetree(), other.read_typetree()
        st = after['m_StreamData']
        check_stream(st, path, resource.Length)
        assert not any(after[k] for k in ('m_IsReadable', 'm_KeepVertices', 'm_KeepIndices'))
        assert not after['m_VertexData']['m_DataSize']
        if before['m_StreamData']['size']:
            assert obj.get_raw_data() == other.get_raw_data()
            continue
        data = bytes(before['m_VertexData']['m_DataSize'])
        assert st['offset'] == (end + 15) & ~15 and st['size'] == len(data)
        resource.Position = st['offset']
        assert resource.read_bytes(st['size']) == data
        end = st['offset'] + st['size']
        raw, original = other.get_raw_data(), obj.get_raw_data()
        pos, inline = inline_record(original, data)
        tail = stream_record(path, st['offset'], st['size'])
        assert raw.endswith(tail)
        restored = raw[:pos] + inline + raw[pos+4:-len(tail)] + ZERO_STREAM
        # 只允许两个布尔值变化，类型树确认变动的是对应字段。
        for key in ('m_KeepVertices', 'm_KeepIndices', 'm_StreamData', 'm_VertexData'):
            after[key] = before[key] if key != 'm_VertexData' else dict(after[key], **{'m_DataSize': before[key]['m_DataSize']})
        assert before == after, i
        assert len(restored) == len(original)
        assert sum(x != y for x, y in zip(original, restored)) == int(before['m_KeepVertices']) + int(before['m_KeepIndices'])
    assert meshes and end == resource.Length
    print('SKY_SURFACE_STREAM_OK meshes', meshes, 'objects', len(a.objects), 'bytes', target.stat().st_size)


if __name__ == '__main__':
    if not __debug__:
        raise SystemExit('去掉 -O / PYTHONOPTIMIZE，再运行')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('target', type=Path)
    parser.add_argument('--verify-only', action='store_true')
    args = parser.parse_args()
    if not args.verify_only:
        build(args.source, args.target)
        gc.collect()
    verify(args.source, args.target)
