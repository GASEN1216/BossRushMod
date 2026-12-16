"""Conservative eligibility checks for the Moonwatch vertex-stream tool."""
from collections import Counter, defaultdict


PREFIXES = ('VIS_Vertex_', 'VIS_Prop_', 'VIS_Gap_')
EMPTY_STREAM = {'offset': 0, 'size': 0, 'path': ''}
PASSIVE = {'Transform', 'MeshFilter', 'MeshRenderer'}
STATE_NODES = {'peak', 'openleaves', 'closedleaves', 'states', 'mechanisms'}
MESH_USERS = {'MeshFilter', 'MeshCollider', 'MeshRenderer', 'SkinnedMeshRenderer', 'ParticleSystemRenderer'}
OTHER_MESH_FIELDS = ('m_AdditionalVertexStreams', 'm_EnlightenVertexStream', 'm_Mesh1', 'm_Mesh2', 'm_Mesh3')


def object_key(obj):
    return obj.assets_file.name, obj.path_id


def dereference(owner, pointer):
    return pointer.deref(owner.assets_file) if pointer is not None and pointer.path_id else None


def static_path(game_object):
    names = []
    seen = set()
    current = game_object
    while current is not None:
        key = object_key(current)
        if key in seen:
            raise ValueError('场景 Transform 父链出现循环')
        seen.add(key)
        game = current.read()
        components = [dereference(current, pair.component) for pair in game.m_Component]
        if any(obj is None or obj.type.name not in PASSIVE for obj in components):
            return None
        [transform] = [obj for obj in components if obj.type.name == 'Transform']
        if current is game_object:
            [renderer] = [obj for obj in components if obj.type.name == 'MeshRenderer']
            if getattr(renderer.read().m_StaticBatchInfo, 'subMeshCount', 0):
                return None
        names.append(game.m_Name)
        parent = dereference(transform, transform.read().m_Father)
        current = dereference(parent, parent.read().m_GameObject) if parent is not None else None

    names.reverse()
    if names[:2] != ['MoonwatchWorld', 'Visual'] or any(name.lower() in STATE_NODES for name in names[2:-1]):
        return None
    return '/'.join(names)


def find_mesh_users(members):
    users = defaultdict(list)
    excluded = set()
    leaf_renderers = set()
    for member in members:
        for obj in member.objects.values():
            kind = obj.type.name
            if kind not in MESH_USERS:
                continue
            component = obj.read()
            target = dereference(obj, getattr(component, 'm_Mesh', None))
            if kind == 'MeshFilter' and target is not None:
                users[object_key(target)].append(dereference(obj, component.m_GameObject))
            elif kind == 'MeshRenderer':
                game_object = dereference(obj, component.m_GameObject)
                if game_object is not None:
                    leaf_renderers.add(object_key(game_object))
            elif target is not None:
                excluded.add(object_key(target))

            for field in OTHER_MESH_FIELDS:
                other = dereference(obj, getattr(component, field, None))
                if other is not None:
                    excluded.add(object_key(other))
    return users, excluded, leaf_renderers


def has_eligible_buffers(tree):
    vertices = tree['m_VertexData']
    return (
        vertices['m_VertexCount'] > 300 and bool(vertices['m_DataSize']) and
        tree['m_StreamData'] == EMPTY_STREAM and not tree['m_IsReadable'] and
        not tree['m_MeshCompression'] and not tree['m_KeepVertices'] and not tree['m_KeepIndices'] and
        not tree['m_MeshUsageFlags'] and not tree['m_BakedConvexCollisionMesh'] and
        not tree['m_BakedTriangleCollisionMesh'] and not tree.get('m_Skin') and not tree.get('m_BindPose') and
        not any(tree.get('m_Shapes', {}).values()) and
        not any(channel['dimension'] & 15 for channel in vertices['m_Channels'][12:14]) and
        bool(tree['m_IndexBuffer']) and all(section['topology'] == 0 for section in tree['m_SubMeshes'])
    )


def select_static_meshes(shared, scene):
    users, excluded, leaf_renderers = find_mesh_users((shared, scene))
    selected = {}
    reasons = Counter()
    for obj in shared.objects.values():
        if obj.type.name != 'Mesh' or not obj.peek_name().startswith(PREFIXES):
            continue
        key = object_key(obj)
        if key in excluded:
            reasons['physics or auxiliary mesh reference'] += 1
            continue
        tree = obj.read_typetree()
        if not has_eligible_buffers(tree):
            reasons['ineligible vertex or index metadata'] += 1
            continue
        refs = users[key]
        if not refs or any(go is None or object_key(go) not in leaf_renderers for go in refs):
            reasons['no exclusive static renderer'] += 1
            continue
        paths = [static_path(go) for go in refs]
        if None in paths:
            reasons['state hierarchy, batching or active parent component'] += 1
            continue
        selected[obj.path_id] = {'name': tree['m_Name'], 'paths': sorted(set(paths))}

    if not selected:
        raise ValueError(f'没有符合限制的静态显示网格，筛除项 {dict(reasons)}')
    return selected, dict(reasons)
