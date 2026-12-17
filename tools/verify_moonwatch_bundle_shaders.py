"""望月川导出实包。校验 Shader、渲染网格、场景导航与室内组，不依赖发布清单。"""
import argparse
import gc
import hashlib
import json
from zlib import crc32
from pathlib import Path

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
from unity_project_path import find_unity_project
from verify_sky_island_bundle_shaders import inspect
from verify_raid_indoor_roofs import Scene, footprint, world_matrix
import verify_unity_resource_release as release

REQUIRED = {"BossRush/Moonwatch/Environment": {"UniversalGBuffer", "UniversalForward", "DepthOnly", "ShadowCaster"}}
ART = Path(__file__).resolve().parents[1]/'ArtSource/Moonwatch'


def check(condition, message):
    if not condition:
        raise ValueError(message)


def negative(action, label):
    try:
        action()
    except (AssertionError, ValueError, KeyError):
        print('NEGATIVE_OK',label)
        return
    raise ValueError('未拒绝 '+label)


def marker_positions(scene):
    """按完整路径查场景树，避免同名标记或分区根变换把世界坐标带偏。"""
    locations = {}
    def visit(parent, prefix):
        for node in scene.children(parent):
            key = prefix + scene.nodes[node][0].m_Name
            check(key not in locations, '重复标记 ' + key)
            locations[key] = node
            visit(node, key + '/')
    visit(scene.indexed('MoonwatchWorld')['Markers'], '')
    expected = json.loads((ART/'markers.json').read_bytes())
    error = 0
    for item in expected:
        pos = world_matrix(scene, locations[item['key']])[:3, 3]
        diff = float(np.max(np.abs(pos-item['world'])))
        check(diff < .001, item['key'] + ' 世界位置偏移')
        error = max(error, diff)
    print('MARKERS', len(expected), 'max_m', error, flush=True)


def entry_geometry(env):
    """实包三角形顶点按 0.01 mm 排序，允许索引重排，禁止用占地整盒取代实物。"""
    def triangles(mesh):
        points, indices = mesh
        xyz = np.rint(points[indices]*100000).astype(np.int32)
        order = np.lexsort(xyz.transpose(2, 0, 1), axis=-1)
        faces = np.take_along_axis(xyz, order[:, :, None], axis=1).reshape(-1, 9)
        return faces[np.lexsort(faces.T)]
    parts = {}
    shapes = set()
    for o in env.objects:
        if o.type.name == 'Mesh':
            data = o.read()
            mesh = MeshHandler(data)
            mesh.process()
            parts[data.m_Name] = np.asarray(mesh.m_Vertices), np.concatenate(mesh.get_triangles())
        elif o.type.name == 'MeshCollider':
            c = o.read()
            check(c.m_Enabled and not c.m_IsTrigger and not c.m_Convex, '入口碰撞体状态')
            shapes.add(c.m_Mesh.read().m_Name)
    check(shapes == {'COL_Prop_O_Coach','COL_Prop_O_Stop'}, '入口碰撞缺件')
    for name in ['Coach', 'Stop']:
        visual = parts['VIS_Entry_'+name]
        solid = parts['COL_Prop_O_'+name]
        check(np.array_equal(triangles(visual), triangles(solid)), name+' 碰撞面不一致')
    gap = parts['VIS_Entry_Stop'][0][:, 2].min()-parts['VIS_Entry_Coach'][0][:, 2].max()
    check(gap > 0, '车尾与站牌占地相交')
    visual = np.concatenate([parts['VIS_Entry_'+key][0] for key in ('Coach','Stop','SignFace')])
    entry = json.loads((ART/'entry/entry.json').read_bytes())
    check(np.allclose(visual.min(axis=0), entry['min'], atol=.002) and
          np.allclose(visual.max(axis=0), entry['max'], atol=.002), '入口包围盒漂移')
    print('ENTRY_GEOMETRY_PASS gap_m',gap,flush=True)


def rooms(path, negative_check):
    scene = Scene(path)
    marker_positions(scene)
    check(not scene.nodes[scene.unique('Detail')][0].m_IsActive,'细件必须分帧启用')
    detail=scene.components(scene.unique('Detail'),'MeshCollider')
    check(len(detail)==len(json.loads((ART/'collision_boxes.json').read_bytes())['staticMesh']['chunks']) and all(not ref.read().m_Convex for ref in detail),'细件不允许凸包')
    check(not scene.nodes[scene.unique('culvert_wet')][0].m_IsActive,'涵洞湿态')
    regions = {'tunnel','G','T','D','air_raid','archive','observatory','obs2','obs3','obs4','conveyor','soundstage'}
    check(set(scene.indexed('Regions'))==regions,'副图分组')
    layout = json.loads((ART/'export/moonwatch_layout.json').read_bytes())
    volumes = scene.indexed('MoonwatchIndoorRooms')
    check(set(volumes)=={b['id'] for b in layout['buildings']},'房间清单')
    check(scene.nodes[scene.unique('MoonwatchWorld')][0].m_IsActive and
          not scene.nodes[scene.unique('MoonwatchLevel')][0].m_IsActive, '场景激活位')
    totals = dict(Roof=0,LowWalls=0,Contents=0)
    def room(b, expand=0):
        label = b['id']
        x,z,u,v = b['rect']
        footprint(scene,volumes[label],((x+u)/2,b['y']+1.5,(z+v)/2),(u-x+expand,4,v-z))
        parent = scene.indexed('BLD_'+label)
        groups = {}
        for role in totals:
            root = parent['BLD_'+label+'_'+role]
            groups[role] = scene.components(root,'MeshFilter')
        check(groups['Roof'],label+' 无屋顶')
        return groups

    def geometry(groups,b):
        for role,components in groups.items():
            for ref in components:
                m = ref.read().m_Mesh.read()
                check(not m.m_IsReadable and m.m_Name.startswith(('VIS_','Picture_moonwatch_')),m.m_Name)
                if role=='LowWalls':
                    bb = m.m_LocalAABB
                    check(bb.m_Center.y+bb.m_Extent.y<=b['y']+.902,b['id']+' 高墙未切')
                totals[role]+=1
    for b in layout['buildings']:
        geometry(room(b),b)
    table=json.loads((ART/'export/states.json').read_bytes())
    built={r['path']:r for r in json.loads((path.parent/'trees.json').read_bytes())}
    def find(key):
        node=scene.unique('MoonwatchWorld')
        for name in key.split('/'):
            matches=[i for i in scene.children(node) if scene.nodes[i][0].m_Name==name]
            check(len(matches)==1,key+' 缺失或重名')
            node=matches[0]
        return node
    def branch(row):
        key=row['path']
        root=find(key)
        counts=built[key]
        active=bool(scene.nodes[root][0].m_IsActive)
        check(counts['sha256']==row['sha256'] and counts['active']==active,key)
        check(active==row.get('default',not row.get('source') and row['id'] not in ('moon','gantry_box','ferry')),key+' 默认位')
        check(len(scene.components(root,'MeshRenderer'))==counts['renderers'],key+' 渲染器')
        check(sum(len(scene.components(root,t)) for t in ('MeshCollider','BoxCollider','CapsuleCollider'))==counts['colliders'],key+' 实体')
        if 'poses' in row:
            check(bool(counts['colliders'])==row['followCollision'],key+' 碰撞跟随')
        return active
    for group in table['groups']:
        check(sum(branch(row) for row in group['states'])==1,group['id'])
    for row in table['movers']:
        branch(row)
    for n in range(1,4):
        key='Movers/spillway_'+str(n)
        check(len(scene.components(find(key),'BoxCollider'))==6,key+' 闸叶合计')
    report=json.loads((path.parent/'build.json').read_bytes())
    check(len(report['pictures'])==54,'场景图面数')
    for key in report['pictures']+['Movers/projector/reel_'+n for n in ('front','back')]:
        obj=find(key)
        check(len(scene.components(obj,'MeshFilter'))==1,key)
        if key in report['pictures']:
            mat=scene.components(obj,'MeshRenderer')[0].read().m_Materials[0].read()
            tex=dict(mat.m_SavedProperties.m_TexEnvs)['_BaseMap'].m_Texture.read()
            check(tex.m_Name==mat.m_Name==key.split('/')[-1],key)
    check([scene.nodes[k][0].m_Name for k in scene.children(find('Markers/PowerLine'))]==
          ['pole_%02d'%i for i in range(1,10)],'杆顶顺序')
    instances=json.loads((ART/'fbx/moonwatch_props.json').read_bytes())
    src=json.loads((Path(find_unity_project())/'Assets/Moonwatch/Data/sync.json').read_bytes())
    shared,assets,consumed={},{},set()
    for label,r in instances.items():
        key='VIS_Prop_'+r['id']
        tree=src['objects'][label].get('tree')
        nodes=scene.named.get(key,[])
        if tree:
            nodes=set(nodes).intersection(scene.descendants(find(tree)))
        # 不同槽允许同名，用父树和三维落点消歧。用过的节点不能再次匹配。
        nodes=set(nodes)-consumed
        if len(nodes)>1:
            nodes=[o for o in nodes if np.max(abs(world_matrix(scene,o)[:3,3]-r['origin']))<.001]
        check(len(nodes)==1,(label,key,tree,nodes))
        consumed.update(nodes)
        obj=next(iter(nodes))
        mesh=scene.components(obj,'MeshFilter')[0].read().m_Mesh
        check(mesh.read().m_Name==key and mesh.path_id==shared.setdefault(key,mesh.path_id),key+' 网格未共享')
        mat=scene.components(obj,'MeshRenderer')[0].read().m_Materials[0]
        m=mat.read()
        ptr=(mesh.path_id,mat.path_id,dict(m.m_SavedProperties.m_TexEnvs)['_BaseMap'].m_Texture.path_id)
        check(ptr==assets.setdefault(key,ptr),key+' 资源重复')
        check(m.m_Name==key[4:] and dict(m.m_SavedProperties.m_TexEnvs)['_BaseMap'].m_Texture.read().m_Name==
              'Prop_%d_%s'%(r['cap'],r['id']),key+' 材质')
        matrix=world_matrix(scene,obj)
        if tree and tree.startswith('Movers/'):
            h=next(h for h in table['hierarchy'] if h['path']==tree)
            matrix[:3,3]+=np.subtract(h['bind'],h['origin'])
        c,s=np.cos(r['yaw']),np.sin(r['yaw'])
        check(np.max(abs(matrix[:3,3]-r['origin']))<.001 and
              np.max(abs(matrix[:3,:3]-r.get('linear',[[c,0,-s],[0,1,0],[s,0,c]])))<.00001,key+' 姿态漂移')
    check(len(shared)==report['kinds']==817 and len(instances)==report['placed'],'种类或实例数')
    check(len(consumed)==sum(len(scene.named[k])for k in shared),'实例遗漏')
    lines=['kind\tinstances\tmesh\tmaterial\ttexture']
    for key,(mesh,material,tex) in sorted(assets.items()):
        lines.append(f'{key[9:]}\t{len(scene.named[key])}\t{mesh}\t{material}\t{tex}')
    (path.parent/'review/55/shared.tsv').write_text('\n'.join(lines)+'\n',encoding='utf8')
    print('KIND_PASS',len(shared),len(instances),'pictures',len(report['pictures']))
    print('BRANCHES',len(built),'states and movers')
    print('INDOOR_SHELL_PASS' ,len(volumes),totals)
    if negative_check:
        b = layout['buildings'][0]
        negative(lambda:room(b,9),'占地侵入邻屋')
        g = room(b)
        g['LowWalls'] = g['Roof']
        negative(lambda:geometry(g,b),'屋顶留在低墙')
        parent = scene.nodes[scene.unique('BLD_'+b['id'])][1]
        parent.m_Children.clear()
        negative(lambda:room(b),'屋顶与室内组丢失')


def indexed_extents():
    """按原始索引取面，单独核实没有被三角形引用的点。"""
    p=Path(find_unity_project())/'Assets/Moonwatch/Data'
    src=json.loads((p/'sync.json').read_bytes())
    for g,expected in src['bounds'].items():
        lo=np.full(3,np.inf)
        hi=-lo
        src_min=lo.copy()
        src_max=hi.copy()
        cnt=0
        key='Source~/'+g+'.bin'
        with (p/key).open('rb') as reader:
            check(hashlib.file_digest(reader,'sha256').hexdigest()==src['files']['Data/'+key],g+' 面流摘要')
        raw=np.memmap(p/'Source~'/(g+'.bin'),mode='r',dtype='u1')
        for name,r in src['objects'].items():
            if r['group']!=g:continue
            nv=r['vertices']
            pos=np.ndarray((nv,9),'<f4',raw,r['offset'])[:,:3]
            tri=np.ndarray(r['triangles']*3,'<u4',raw,r['offset']+nv*36)
            src_min=np.minimum(src_min,pos.min(0))
            src_max=np.maximum(src_max,pos.max(0))
            used=np.zeros(nv,bool)
            used[tri]=True
            cnt+=nv-used.sum()
            if not used.any():continue
            if 'replacement' in r:
                # 局部实例不进世界批次，每个实例在 rooms 中核对姿态及同一网格引用。
                continue
            if 'gapDisplay' in r:
                # 替换的面保留为硬面。纹理件另按作者面流核，每组的普通显示范围不含这段。
                keep=np.ones(r['triangles'],bool)
                for offset,length in r['gapDisplay']['cuts']:
                    check(offset>=0 and length>0 and offset+length<=len(keep) and
                          keep[offset:offset+length].all(),name+' 补件遮罩错误')
                    keep[offset:offset+length]=False
                if not keep.any():continue
                used[:]=False
                used[tri.reshape(-1,3)[keep]]=True
            pts=pos[used]
            if 'gapAsset' in r.get('detail',{}):continue
            if 'detail' in r:
                pts=np.fromfile(p/'Source~'/r['detail']['file'],'<f4').reshape(-1,7)[:,:3]
            lo=np.minimum(lo,pts.min(0));hi=np.maximum(hi,pts.max(0))
        diff=np.max(abs(np.array([lo,hi])-expected))
        check(np.max(abs(np.array([src_min,src_max])-expected))<.001,'原始组包围盒不一致 '+g)
        if diff>=.001 and cnt:
            print('UNREFERENCED',g,int(cnt),'extrema delta',float(diff))
        yield g, np.array([lo,hi])
        del raw


def navigation_refs(env, raw, negative_check):
    """场景打包把 PropertyName 序列化为有符号 32 位字符串。校验引用目标，防止只放入同名资源。"""
    from UnityPy.classes import PPtr
    directors = [o for o in env.objects if o.type.name == 'PlayableDirector'
                 and o.read().m_GameObject.read().m_Name == 'Navigation']
    check(len(directors)==1,'Navigation 引用表数量')
    obj = directors[0]
    table = obj.read_typetree()
    check(not table['m_Enabled'] and not table['m_InitialState'],'导航 PlayableDirector 必须停用')
    props = table['m_ExposedReferences']['m_References']
    refs = {int(key)&0xffffffff:PPtr(assetsfile=obj.assets_file,**ptr) for key,ptr in props}
    check(len(refs)==len(props),'引用键重复')
    expected = {'navigation':raw,'states':(ART/'export/states.json').read_bytes(),
                'mechanisms':(ART/'export/mechanisms.json').read_bytes(),'print':(ART/'export/grid_print.u8').read_bytes()}
    maps = ('air_raid','archive','observatory','obs2','obs3','obs4','conveyor','soundstage','tower')

    def check_refs(items):
        for key,data in expected.items():
            ptr = items[crc32(key.encode())]
            target = ptr.read()
            check(ptr.type.name=='TextAsset' and target.m_Name==key and
                  target.m_Script.encode('utf8')==data,'引用错误 '+key)
        for layer in maps:
            ptr = items[crc32(('map/'+layer).encode())]
            check(ptr.type.name=='Sprite' and ptr.read().m_Name=='moonwatch_map_'+layer,'M 图引用 '+layer)

    check_refs(refs)
    print('DIRECTOR_PASS',len(expected),len(maps))
    if negative_check:
        changed = refs.copy()
        changed[crc32(b'print')]=refs[crc32(b'states')]
        negative(lambda:check_refs(changed),'留印格误接状态表')
        changed=refs.copy()
        changed[crc32(b'states')] = refs[crc32(b'mechanisms')]
        negative(lambda:check_refs(changed),'状态表误接机制表')


def verify(path, negative_check):
    print('==',path,flush=True)
    shaders,materials,modes = inspect(path)
    check(set(shaders)==set(REQUIRED),str(shaders))
    for name,tags in REQUIRED.items():
        check(shaders[name]>0 and materials.get(name,0)>0 and {p.casefold() for p in tags}<={p.casefold() for p in modes[name]},name+' pass 或引用缺失')
        print('SHADER',name,shaders[name],materials[name],sorted(modes[name]),flush=True)
    gc.collect()
    row = release.inspect(path)
    errors = release.validate(row,path.name)
    check(not errors,errors)
    gc.collect()
    raid = path.name=='moonwatch_raid'
    maps = [t for t in row['textures'] if t['name'].startswith('moonwatch_map_')]
    if raid:
        check(len(maps)==9 and all(t['format'] in ('DXT5','BC7') for t in maps),'M 图 '+str(maps))
    colors = [t for t in row['textures'] if t['name'] != 'moonwatch_minimap' and t not in maps]
    tripo={t['name'].split('_',2)[-1]:t for t in colors if t['name'].startswith('Prop_')}
    colors=[t for t in colors if not t['name'].startswith('Prop_')]
    check(colors and all(t['format']=='BC7' for t in colors),
          [(t['name'],t['format']) for t in colors if t['format']!='BC7'])
    print('BC7',len(colors),'RGB24/RGBA32',0,flush=True)
    env = UnityPy.load(str(path))
    sizes,transparent,nav,details,channels = [],0,0,0,0
    # 材质编号来自本次遍历。按渲染属性区分四种透明面，避免编号漂移带来误报。
    if raid:
        materials=json.loads((ART/'export/manifest.json').read_bytes())['materials']
        blends=[m for m in materials if m['blend']]
        transparent_names={(m['alpha'],m['double'],m['vertex']):m['name'] for m in blends}
        # v0.5.6 起坝下尾水 MW31、西溪 MW33 改为不透明（渡口色界：透明水走前向、外河走 GBuffer，两种水在 z = 0 拼出直线），
        # 只剩两种透明面。导出里两者必须不透明；包里它们并进带顶点色的不透明材质，由下面「透明材质清单」只剩 2 个来核对。
        opaque_water={m['name']:m for m in materials if m['name'] in ('MW31','MW33')}
        check(len(opaque_water)==2 and not any(m['blend'] for m in opaque_water.values()),'尾水与西溪应不透明')
        check(len(blends)==len(transparent_names)==2 and all(not v['depthWrite'] for v in blends),'透明材质定义')
        panel=transparent_names[1,True,False]
        water=transparent_names[.73,True,False]
        alpha_prefixes=tuple('VIS_'+s+'_' for s in transparent_names.values())
    alpha = {}
    packed_bounds = {}
    report = json.loads((path.parent/'build.json').read_bytes())
    raw = (ART/'navigation.json').read_bytes()
    if raid:
        navigation_refs(env,raw,negative_check)
    tiles = {'MoonwatchNavigation_'+g['id']+'_'+str(t['x'])+'_'+str(t['z']):t
             for g in json.loads(raw)['graphs'] for t in g['tiles']} if raid else {}
    texts = {}
    type_sizes = {}
    prop_meshes={}
    if raid:
        prop_rows=json.loads((ART/'fbx/moonwatch_props.json').read_bytes())
        kinds={r['id']:r for r in prop_rows.values()}
        check(len(kinds)==817 and tripo.keys()==kinds.keys()|{'gap055','gap058'},'贴图遗漏')
        check(sum(t['name'].startswith('Prop_') for t in row['textures'])==819,'道具纹理重名')
        root=Path(find_unity_project())/'Assets/Moonwatch/Data'
        sync=json.loads((root/'sync.json').read_bytes())
        gap_parts={'VIS_Gap_'+name:r['gapDisplay'] for name,r in sync['objects'].items() if 'gapDisplay' in r}
        detail_parts={'VIS_GapDetail_'+name:r['detail'] for name,r in sync['objects'].items()
                      if 'gapAsset' in r.get('detail',{})}
        check(len(detail_parts)==32,'程序化补件网格数量')
        check(len(gap_parts)==5,'状态补件网格数量')
        for gid,limit in [('gap055',512),('gap058',256)]:
            t=tripo[gid]
            check(t['format']=='DXT1' and t['width']==t['height']==limit and
                  t['mips']==limit.bit_length() and not t['readable'],gid+' 压缩或尺寸')
        streamed=set()
    matched = 0
    missing = set()
    material_shaders = {}
    for o in env.objects:
        if o.type.name != 'MeshRenderer':
            continue
        r=o.read()
        check(r.m_Materials,'renderer 缺材质')
        for ref in r.m_Materials:
            material=ref.read()
            key=(id(material.object_reader.assets_file),material.object_reader.path_id)
            if key not in material_shaders:
                material_shaders[key]=material.m_Shader.read().m_ParsedForm.m_Name
            if material_shaders[key] not in REQUIRED:
                missing.add(o.path_id)
            else:
                matched+=1
    check(not missing,missing)
    print("MATERIALS",matched,"unmatched",len(missing),flush=True)
    for o in env.objects:
        typ = o.type.name
        if typ not in ('Material','TextAsset','Mesh','Texture2D','Shader'):
            continue
        d = o.read()
        name = d.m_Name
        size = o.byte_size
        if typ=='Texture2D':
            size += d.m_StreamData.size
            if raid and name.startswith('Prop_'):
                check(d.m_StreamingMipmaps,name+' 没有启用流送')
                # 场景包可能保留开关却把整条 mip 链内嵌，实机登记会为零。
                check(d.m_StreamData.path.endswith('.resS') and not d.image_data and
                      d.m_StreamData.size == d.m_CompleteImageSize > 0, name+' 缺少完整的外置 mip 链')
                streamed.add(name)
        if typ=='TextAsset':
            texts[name] = d.m_Script.encode('utf8')
        if typ=='Material':
            props = dict(d.m_SavedProperties.m_Floats)
            if d.m_CustomRenderQueue>=3000:
                check(props['_ZWrite']==0 and props['_Decal']==1 and props['_SrcBlend']==5 and props['_DstBlend']==10,name)
                transparent+=1
        if typ=='Mesh':
            size += d.m_StreamData.size
            if name.startswith('MoonwatchNavigation_'):
                check(d.m_IsReadable and d.m_VertexData.m_VertexCount<=4095,name)
                tile=tiles.pop(name)
                check(len(tile['triangles'])==3*len(tile['conditions'])==sum(s.indexCount for s in d.m_SubMeshes),name+' 面数')
                mesh=MeshHandler(d)
                mesh.process()
                check(np.array_equal(np.rint(np.array(mesh.m_Vertices)*1000),np.array(tile['vertices'])),name+' 顶点')
                check(np.array_equal(np.asarray(mesh.get_triangles()[0]).flatten(),tile['triangles']),name+' 面序')
                nav+=1
            elif name.startswith('COL_'):
                check(d.m_IsReadable,name+' 碰撞不可读')
                details+=int(name.startswith('COL_Prop_O_Detail_'))
            else:
                check(not d.m_IsReadable,name+' 渲染网格可读')
                ch = d.m_VertexData.m_Channels
                check(not ch[2].dimension,name+' 含切线')
                if raid:
                    check(ch[3].dimension==4,name+' 顶点 alpha')
                    channels+=1
                    bb=d.m_LocalAABB
                    center=np.array([bb.m_Center.x,bb.m_Center.y,bb.m_Center.z])
                    extent=np.array([bb.m_Extent.x,bb.m_Extent.y,bb.m_Extent.z])
                    if name.startswith('VIS_Prop_'):
                        key=name[9:]
                        check(key not in prop_meshes,name+' 重复网格')
                        info=kinds[key]
                        mesh=MeshHandler(d)
                        mesh.process()
                        tri=np.asarray(mesh.get_triangles()[0]).reshape(-1)
                        pts=np.asarray(mesh.m_Vertices)[tri]
                        stream=np.fromfile(ART/'fbx'/info['file'],'<f4').reshape(-1,5)
                        check(np.allclose(stream[:,:3],pts,atol=.00001,rtol=0),name+' 面序或尺寸')
                        check(np.allclose(pts.min(0),center-extent,atol=.00001) and
                              np.allclose(pts.max(0),center+extent,atol=.00001),name+' 裁剪范围')
                        prop_meshes[key]=(size,len(tri)//3)
                    elif name.startswith(('VIS_Gap_', 'VIS_GapDetail_')):
                        table,n=(detail_parts,7) if name.startswith('VIS_GapDetail_') else (gap_parts,5)
                        check(name in table,name+' 额外或重名的补件')
                        spec=table.pop(name)
                        stream=np.fromfile(root/'Source~'/spec['file'],'<f4').reshape(-1,n)
                        mesh=MeshHandler(d)
                        mesh.process()
                        tri=np.asarray(mesh.get_triangles()[0]).reshape(-1)
                        check(len(tri)==spec['vertices']==len(stream),name+' 补件面数')
                        check(np.allclose(np.asarray(mesh.m_Vertices)[tri],stream[:,:3],atol=.00001,rtol=0),name+' 补件面序或尺寸')
                    elif name.startswith('VIS_'):
                        packed_bounds[int(name.rsplit('_',1)[1])]=(center-extent,center+extent)
                    else:
                        check(name.startswith(('Picture_moonwatch_','Detail_reel_')),name+' 未归类')
                    if name.startswith(alpha_prefixes):
                        mesh = MeshHandler(d)
                        mesh.process()
                        values=np.asarray(mesh.m_Colors)[:,3]
                        if np.issubdtype(values.dtype,np.floating):
                            values=np.rint(255*values).astype(int)
                        alpha.setdefault(name.split('_')[1],set()).update(np.unique(values).tolist())
        sizes.append((size,typ,name))
        type_sizes[typ]=type_sizes.get(typ,0)+size
    if raid:
        check(len(streamed)==819 and not gap_parts and not detail_parts,'贴图流送标记或状态替换网格遗漏')
        print('STREAMING_FLAGS',len(streamed),'GAP_MESHES',37,flush=True)
        # 2026-12-16 owner：「超出上限也没事，质量第一」。包体只作预警，硬线是实机内存和帧时（阶段 6 实测）。
        if path.stat().st_size>458000000: print('WARN_RAID_SIZE',path.stat().st_size,'超过预警线 458 MB',flush=True)
        check(texts.get('print')==(ART/'export/grid_print.u8').read_bytes(),'留印格')
        from moonwatch_props import budget, prop_catalog
        catalog={r['id']:r for r in prop_catalog(ART).values()
                 if r['status']=='accepted'}
        check(prop_meshes.keys()==kinds.keys()==catalog.keys(),'模型遗漏')
        lines=['id\tinstances\ttriangles\tmax_triangles\twidth\theight\tmips\tformat\tmax_pixels\texcess_m\tmesh_bytes\ttexture_bytes']
        def validate(k,excess):
            size,n=prop_meshes[k]
            cap,limit=budget(catalog[k])
            tex=tripo[k]
            w,h=tex['width'],tex['height']
            check(0<n==kinds[k]['triangles']<=cap and max(w,h)<=limit and tex['format']=='DXT1' and
                  tex['mips']==max(w,h).bit_length() and not tex['readable'] and excess<=.1,k+' 换模超限')
            count=sum(r['id']==k for r in prop_rows.values())
            lines.append('\t'.join(map(str,(k,count,n,cap,w,h,tex['mips'],tex['format'],limit,round(excess,7),size,tex['payload_bytes']))))
        for k in sorted(kinds):
            validate(k,max(0,max(max(r['excess']) for r in prop_rows.values() if r['id']==k)))
        if negative_check:negative(lambda:validate(k,.1001),'摆件超过十厘米')
        (path.parent/'prop-audit.tsv').write_text('\n'.join(lines)+'\n',encoding='utf8')
        print('PROP_BUDGET',len(prop_meshes),sum(t[0] for t in prop_meshes.values()),sum(t['payload_bytes'] for t in tripo.values()))
        check(not tiles,'导航块遗漏')
        indexed=dict(indexed_extents())
        check(indexed.keys()==report['meshRanges'].keys(),'包围盒分组遗漏')
        for group,(start,end) in report['meshRanges'].items():
            bounds=[packed_bounds[i] for i in range(start,end) if i in packed_bounds]
            lo=np.min([a for a,b in bounds],axis=0)
            hi=np.max([b for a,b in bounds],axis=0)
            expect=indexed[group]
            delta=float(np.max(np.abs(np.array([lo,hi])-expect)))
            row.setdefault('bounds',{})[group]=[lo.tolist(),hi.tolist(),delta,expect.tolist()]
            check(delta<=.001,(group,lo,hi,expect))
        print("BOUNDS",len(row['bounds']),max(a[2] for a in row['bounds'].values()),flush=True)
        check(texts.get('navigation')==raw,'导航 JSON 与原始字节不同')
        check(texts.get('states')==(ART/'export/states.json').read_bytes(),'状态 JSON')
        check(texts.get('mechanisms')==(ART/'export/mechanisms.json').read_bytes(),'机制 JSON')
        check(nav==json.loads(raw)['summary']['tiles'] and details==len(json.loads((ART/'collision_boxes.json').read_bytes())['staticMesh']['chunks']),'分块数')
        check(transparent==2 and set(alpha)=={panel,water},'透明材质清单')
        check(alpha[water]=={186},'水体或透明面 alpha')
        check(alpha[panel]=={255},'顶点透明度')
        print('READBACK',channels,nav,details,transparent,{k:sorted(v)[:8] for k,v in alpha.items()},hashlib.sha256(raw).hexdigest(),flush=True)
    else:
        check(path.name=='moonwatch_entry', '不支持的包名 ' + path.name)
        entry_geometry(env)
        routes=[t for t in colors if t['name']=='moonwatch_bus_route_board']
        check(len(routes)==1,'入口缺线路图或重复')
        check(report['route']==hashlib.sha256((Path(find_unity_project())/'Assets/Moonwatch/Textures/Materials/moonwatch_bus_route_board.png').read_bytes()).hexdigest(),'入口图像摘要')
    check(row['sha256']==report['sha256'] and row['bytes']==report['bytes'],'导出摘要漂移')
    row['type_sizes']=type_sizes
    row['largest'] = sorted(sizes,reverse=True)[:20]
    (path.parent/'resources.json').write_text(json.dumps(row,indent=2,ensure_ascii=False),encoding='utf8')
    del env, o, d, r, ref, material
    gc.collect()
    if raid:
        del mesh,bb
        gc.collect()
        rooms(path,negative_check)
    print('PASS',path.name,row['bytes'],row['sha256'],flush=True)


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('bundles',type=Path,nargs='*')
    p.add_argument('--negative-check',action='store_true')
    args=p.parse_args()
    targets = args.bundles
    if not targets:
        folder=Path(find_unity_project())/'MoonwatchRaidExport'
        targets=[folder/'moonwatch_raid',folder/'entry/moonwatch_entry']
    for target in targets:
        verify(target,args.negative_check)
        gc.collect()
    print('MoonwatchBundleShaders: PASS')


if __name__=='__main__':
    main()
