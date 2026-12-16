"""望月川阶段四。Blender 5.2 后台生成正式文件，live 默认仅新建核图场景。"""
import argparse
from collections import Counter, defaultdict
import json
import math
import os
from pathlib import Path
import subprocess
import sys

import bpy
from mathutils import Matrix, Vector
import numpy as np

TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS))
from moonwatch_geometry import AXIS, batches, expand, write, read_manifest


def collection(name, parent):
    c = bpy.data.collections.new(name)
    parent.children.link(c)
    return c


def add(name, data, coll):
    obj = bpy.data.objects.new(name, data)
    coll.objects.link(obj)
    return obj


def read(file):
    return json.loads(file.read_bytes())


def mesh_data(name, vertices, triangles, colors=None, uv=None):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(vertices))
    me.vertices.foreach_set('co', np.ascontiguousarray(vertices, 'f4').ravel())
    me.loops.add(triangles.size)
    me.loops.foreach_set('vertex_index', np.ascontiguousarray(triangles, 'i4').ravel())
    me.polygons.add(len(triangles))
    me.polygons.foreach_set('loop_start', np.arange(0, triangles.size, 3, dtype='i4'))
    me.update(calc_edges=True)
    if colors is not None:
        layer = me.color_attributes.new(name='Color', type='FLOAT_COLOR', domain='CORNER')
        layer.data.foreach_set('color', np.ascontiguousarray(colors, 'f4').ravel())
    if uv is not None:
        layer = me.uv_layers.new(name='UVMap')
        layer.data.foreach_set('uv', np.ascontiguousarray(uv, 'f4').ravel())
    return me


def material(m, src, instance):
    mat = bpy.data.materials.new(m['name']+('_inst' if instance else ''))
    mat.use_nodes = True
    nt = mat.node_tree
    shader = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value = .86
    vertex = nt.nodes.new('ShaderNodeVertexColor')
    vertex.layer_name = 'Color'
    link = nt.links.new
    rgb = vertex.outputs['Color']
    if m.get('map'):
        image = nt.nodes.new('ShaderNodeTexImage')
        image.image = bpy.data.images.load(str(src/m['map']), check_existing=True)
        rgb = image.outputs['Color']
        if m['blend']:
            link(image.outputs['Alpha'], shader.inputs['Alpha'])
    elif m['blend']:
        link(vertex.outputs['Alpha'], shader.inputs['Alpha'])
    if instance:
        mult = nt.nodes.new('ShaderNodeMixRGB')
        mult.blend_type = 'MULTIPLY'
        mult.inputs[0].default_value = 1
        link(rgb, mult.inputs[1])
        link(nt.nodes.new('ShaderNodeObjectInfo').outputs['Color'], mult.inputs[2])
        rgb = mult.outputs[0]
    link(rgb, shader.inputs['Base Color'])
    if m.get('emission') and any(m['emission']):
        shader.inputs['Emission Color'].default_value = (*m['emission'], 1)
        shader.inputs['Emission Strength'].default_value = .6
    mat.use_backface_culling = not m['double']
    mat.diffuse_color = (*m['rgb'], m['alpha'])
    mat['decal'] = m['blend']
    return mat


def geometry(m, mat, attr, face, world, tint, layers, offset, prototype=False):
    xyz, faces = expand(attr, face, world)
    indices = faces.ravel()
    rgb = np.ones((len(attr['POSITION']), 4), 'f4')
    if mat['vertex'] and 'COLOR_0' in attr:
        color = attr['COLOR_0']
        rgb[:, :color.shape[1]] = color
    if '_SURFACE' in attr:
        weights = attr['_SURFACE']
        # 保留原四通道，预览烘道路底色。动态印记与夜灯由原型 shader 另算。
        palette = np.array([[.23, .19, .15], [.43, .32, .21], [.48, .31, .15], [.38, .34, .29]])
        coverage = np.minimum(1., weights.sum(axis=1, keepdims=True))
        rgb[:, :3] = rgb[:, :3]*(1-coverage)+weights @ palette
    rgb[:, :3] *= mat['rgb']
    rgb[:, 3] *= mat['alpha']
    full = np.tile(rgb, (len(world), 1))
    full[:, :3] *= np.repeat(tint, len(rgb), axis=0)
    corners = full[indices]
    if offset is not None and not prototype:
        corners[:, 3] = 1-np.repeat(layers[offset:offset+len(faces)], 3)/8.
    tex = attr.get('TEXCOORD_0')
    uv = None if tex is None or not mat.get('map') else tex[indices % len(tex)]
    me = mesh_data(m['label'], xyz, faces, corners, uv)
    if '界外坡岸' in m['path']:
        # 原坡岸按边界每米向外连到 520 m。远端相邻横断面高差经长三角
        # 放大成扇形明暗带。只在远景使用纵坡方向的平滑法线，不动顶点。
        pos = xyz.reshape(-1,2,3)
        tangent = pos[:,1]-pos[:,0]
        normal = np.column_stack((tangent[:,:2]*tangent[:,2,None],
                                  -np.sum(tangent[:,:2]**2,axis=1)))
        normal /= np.linalg.norm(normal,axis=1,keepdims=True)
        me.polygons.foreach_set('use_smooth',np.ones(len(faces),bool))
        me.normals_split_custom_set_from_vertices(np.repeat(normal,2,axis=0).tolist())
    for key in ('_SURFACE', '_LANE'):
        if key in attr:
            values = me.attributes.new(name=key, type='FLOAT_COLOR', domain='POINT')
            values.data.foreach_set('color', attr[key].ravel())
    return me, xyz, faces


def fbx_export(path, objs):
    if not objs:
        return
    with bpy.context.temp_override(selected_objects=objs):
        status = bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'},
                    axis_forward='-Z', axis_up='Y', bake_anim=False, use_mesh_modifiers=False,
                    colors_type='LINEAR', embed_textures=True, path_mode='COPY', use_custom_props=True)
    if 'FINISHED' not in status or path.stat().st_size < 1024:
        raise ValueError(str(path))
    print('FBX', path.name, len(objs), flush=True)


def camera(coll, name, target, dist=45, tilt=55, yaw=30, fov=20):
    d = bpy.data.cameras.new(name)
    d.sensor_fit = 'VERTICAL'
    d.lens = d.sensor_height/(2*math.tan(math.radians(fov)/2))
    d.clip_start = .35
    d.clip_end = 3000
    obj = add(name, d, coll)
    a, b = math.radians(tilt), math.radians(yaw)
    obj.location = Vector(target)+dist*Vector((math.sin(b)*math.cos(a), -math.cos(b)*math.cos(a), math.sin(a)))
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z', 'Y').to_euler()
    return obj


def lighting(scene, coll):
    world = bpy.data.worlds.new('MW.Daylight')
    scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (.7, .8, .92, 1)
    bg.inputs[1].default_value = .75
    data = bpy.data.lights.new('MW.Sun', 'SUN')
    data.energy = 3.25
    data.color = (1., .91, .77)
    data.angle = math.radians(2)
    sun = add('MW.Sun', data, coll)
    sun.rotation_euler = Vector((-46, -42, 76)).to_track_quat('Z', 'Y').to_euler()
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 3
    scene.cycles.max_bounces = 1
    scene.cycles.use_denoising = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'


def pictures(scene, cams, records, out):
    """游戏镜头保留 45 m 视锥余量。全景和正射只排除界外室内区。"""
    # 视锥按块挑选。改几万个对象的 hide_render 会反复使依赖图失效。
    # 临时场景只链接实际对象，保存的主场景和各对象世界变换均不变。
    tiles = {}
    for model, region, semantic, lo, hi in records:
        if model.hide_render or semantic == 'peak' or region == 'tunnel' and semantic == 'roof':
            continue
        key = (region, *(int(x//48) for x in (lo[0],lo[1],hi[0],hi[1])))
        if key not in tiles:
            tiles[key] = bpy.data.collections.new('Preview')
        tiles[key].objects.link(model)
    for name, (obj, area, target) in cams.items():
        ortho = name == 'ortho'
        overview = ortho or name in ('overview','atlas')
        frame = bpy.data.scenes.new('Shot')
        frame.camera = obj
        frame.collection.objects.link(obj)
        frame.collection.objects.link(bpy.data.objects['MW.Sun'])
        frame.world = scene.world
        frame.render.engine = scene.render.engine
        frame.cycles.samples = scene.cycles.samples
        frame.cycles.max_bounces = scene.cycles.max_bounces
        # 全图同时加载所有分区。按瓦片输出并避免 OIDN 另分配一份全图工作集。
        frame.cycles.use_denoising = not overview
        if overview:
            frame.cycles.use_auto_tile = True
            frame.cycles.tile_size = 384
            frame.cycles.samples = max(4, scene.cycles.samples)
        frame.view_settings.view_transform = scene.view_settings.view_transform
        for (region, x, y, u, v), group in tiles.items():
            if area != region or not overview and (target[0]+45 < x*48 or target[0]-45 > (u+1)*48 or
                    target[1]+45 < y*48 or target[1]-45 > (v+1)*48):
                continue
            frame.collection.children.link(group)
        frame.render.resolution_percentage = 100
        frame.render.resolution_x, frame.render.resolution_y = (2880, 2400) if ortho else (1600, 900) if overview else (1024, 576)
        if name.startswith('edge_') or name=='atlas':
            frame.render.resolution_x, frame.render.resolution_y = 1680, 720
        path = out/('minimap' if ortho else 'previews')/('moonwatch_'+name+'.png')
        frame.render.filepath = str(path)
        status = bpy.ops.render.render(write_still=True,scene=frame.name)
        if 'FINISHED' not in status or not path.is_file():
            raise RuntimeError(str(path))
        bpy.data.scenes.remove(frame)
    if 'ortho' not in cams:
        return
    write(out/'minimap/moonwatch_minimap.json', dict(mapWorldCenter=[112, 0, -110], imageWorldSize=[720, 600],
        width=2880, height=2400, north='+Z', origin='top-left', pixelToWorld=['-248+(u+.5)/4','190-(v+.5)/4']))


def collision_wire(out, coll):
    boxes = read(out/'collision_boxes.json')
    rows = boxes['Obb']
    # 视口只建线框，避免数十万个空物体。圆柱和带坡度的侧边均保留实际顶点。
    by_sides = defaultdict(list)
    for row in rows:
        by_sides[int(row[7])].append(row[:9])
    for sides, entries in by_sides.items():
        n = sides or 4
        arc = 2*np.pi*np.arange(n)/n
        u, v = (np.cos(arc), np.sin(arc)) if sides else (np.array([-1, 1, 1, -1]), np.array([-1, -1, 1, 1]))
        edges = [(i, (i+1) % n) for i in range(n)]
        edges += [(i+n, j+n) for i, j in edges]+[(i, i+n) for i in range(n)]
        for j in range(0, len(entries), 30000):
            batch = np.array(entries[j:j+30000])[:, :, None]
            x, z, base, w, d, h, yaw, _, slope = batch.transpose(1, 0, 2)
            c, sn = np.cos(yaw), np.sin(yaw)
            a, b = w*u*.5, d*v*.5
            pts = np.stack([x+a*c-b*sn, z+a*sn+b*c, base+a*slope], axis=2)
            top = pts.copy()
            top[:, :, 2] += h
            verts = np.concatenate([pts, top], axis=1).reshape(-1, 3)
            lines = np.array(edges)[None]+np.arange(len(batch))[:, None, None]*2*n
            name = 'OBB_%d_%d' % (sides, j)
            me = bpy.data.meshes.new(name)
            me.vertices.add(len(verts))
            me.vertices.foreach_set('co', verts.astype('f4').ravel())
            me.edges.add(lines.size//2)
            me.edges.foreach_set('vertices', lines.astype('i4').ravel())
            me.update()
            obj = add(name, me, coll)
            obj.display_type = 'WIRE'
            obj.color = (1., .25, .03, 1.)
    # 静态细件只按 48 m 块建碰撞网格。索引为块内序号，点已经是 Blender 世界轴。
    data = boxes['staticMesh']
    with (out/data['file']).open('rb') as f:
        for chunk in data['chunks']:
            assert f.tell() == chunk['offset']
            xyz = np.fromfile(f,'<f4',chunk['vertices']*3).reshape(-1,3)
            tri = np.fromfile(f,'<u4',chunk['triangles']*3).reshape(-1,3)
            name = 'Solid_%s_%d_%d'%(chunk['zone'],chunk['x'],chunk['z'])
            obj = add(name,mesh_data(name,xyz,tri.astype('i4')),coll)
            obj.display_type = 'WIRE'
            obj.color = (.1,.75,.85,1.)
        assert not f.read(1)
    return boxes['stats']


def markers(layout, marker_coll):
    counts = Counter()
    for m in layout['markers']:
        o = add(m['key'], None, marker_coll)
        x, y, z = m['world']
        o.location = (x, z, y)
        o.empty_display_type = 'SPHERE' if m['type'] == 'exit' else 'ARROWS'
        o.empty_display_size = m.get('radius', .35)
        o.rotation_euler.z = math.radians(m['yaw'])
        for k in ('key', 'name', 'type', 'kind', 'region', 'layer', 'seconds', 'fixed', 'yaw', 'zone'):
            if m.get(k) is not None:
                o[k] = m[k]
        counts[m['type']] += 1
    return counts


def build_details(roots, rows, out, records):
    """用环道原中心和滑罩原球心建面，碰撞仍由原分段体承担。"""
    from math import sin, cos, pi
    info = {}
    def emit(name, obj, xyz, faces, colors, pivot=None):
        xyz = np.array(xyz)
        faces = np.array(faces,'i4')
        rgba = np.array(colors)[faces.ravel()]
        me = mesh_data(name,xyz,faces,rgba)
        me.materials.append(material(dict(name=name,blend=False,double=True,rgb=[1,1,1],alpha=1),out,False))
        if obj is not None:
            obj['originalMesh'] = obj.data
            obj.data = me
        else:
            root = roots['Movers/projector']
            obj = add(name,me,root.users_collection[0])
            obj.parent = root
            obj.location = Vector(pivot)-Vector((166,33,3.10775))
            records.append((obj,'main','structure',np.array(pivot)-1,np.array(pivot)+1))
        packed = np.column_stack((xyz[:,[0,2,1]],colors))[faces[:,[0,2,1]].ravel()].astype('<f4')
        file = 'detail_'+name+'.bin'
        (out/'fbx'/file).write_bytes(packed.tobytes())
        info[name] = dict(file=file,object=obj.name,vertices=len(packed),
                          pivot=[pivot[i] for i in (0,2,1)] if pivot else None)
        points.clear()
        tris.clear()
        inks.clear()
    points,tris,inks = [],[],[]
    dark = (.065,.095,.11,1)
    steel = (.28,.39,.42,1)
    brass = (.77,.44,.09,1)
    def quad(a,b,c,d,color):
        n = len(points)
        points.extend([a,b,c,d])
        tris.extend([(n,n+1,n+2),(n,n+2,n+3)])
        inks.extend([color]*4)
    def read(obj,skip=None):
        mesh = obj.data
        v = np.empty((len(mesh.vertices),3),'f4')
        mesh.vertices.foreach_get('co',v.ravel())
        rgb = np.empty((len(mesh.loops),4),'f4')
        mesh.color_attributes['Color'].data.foreach_get('color',rgb.ravel())
        keep = 0
        for i,face in enumerate(mesh.polygons):
            coords = v[list(face.vertices)]
            if skip and skip(v[(i//12)*24:(i//12+1)*24]):
                keep += 1
                continue
            n = len(points)
            points.extend(coords)
            tris.append((n,n+1,n+2))
            inks.extend(rgb[3*i:3*i+3])
        return keep
    objects = [obj for items in rows.values() for obj in items]
    ring, = [obj for obj in objects if '/dome_ring/' in obj['path']]
    assert read(ring,lambda p: abs(p[:,2].min()-16.935)<.001 and abs(p[:,2].max()-17.075)<.001) == 64*12
    # 每段共用前一段的端点，内外侧折边另出面，沿边交错压纹。
    def polar(r,i,h):
        theta = ((i-.5)%64)*pi/32
        return (360+r*cos(theta),114+r*sin(theta),17.075+h)
    for i in range(64):
        profile = [(4.72,-.14),(4.72,.014),(4.8,.014),(4.81,0),(6.43,0),
                   (6.44,.014),(6.52,.014),(6.52,-.14),(4.72,-.14)]
        for k,((r,h),(s,y)) in enumerate(zip(profile,profile[1:])):
            quad(polar(r,i,h),polar(s,i,y),polar(s,i+1,y),polar(r,i+1,h),
                 brass if k in (1,5) else steel if k==3 and i%4 else dark)
        for j in (1,2,3):
            a = i+j/4
            quad(polar(4.85,a,.003),polar(6.38,a,.003),polar(6.38,a+.034,.003),polar(4.85,a+.034,.003),dark)
    emit('dome_walk',ring,points,tris,inks)
    slit, = [obj for obj in objects if obj.get('tree')=='Movers/dome_slit']
    read(slit)
    bearing = math.atan2(-84,-150)
    def skin(a,t,r):
        u,v = r*cos(a)*cos(t),r*sin(a)
        return (360+cos(bearing)*u-sin(bearing)*v,114+sin(bearing)*u+cos(bearing)*v,20.235001+r*cos(a)*sin(t))
    # 沿原蒙皮的两条经边做压条，保留转轴余隙。
    for side in (-1,1):
        profile = [(.177,7.21),(.177,7.305),(.185,7.322),(.222,7.322),(.23,7.305),(.23,7.21)]
        for j in range(18):
            t,u = j*pi/28,(j+1)*pi/28
            for k,((a,r),(b,s)) in enumerate(zip(profile,profile[1:])):
                quad(skin(a*side,t,r),skin(b*side,t,s),skin(b*side,u,s),skin(a*side,u,r),
                     brass if k==2 and j%3==0 else dark if k in (0,4) else steel)
            for angle in ([0] if j==0 else [u] if j==17 else []):
                for k in (0,1):
                    quad(*(skin(profile[n][0]*side,angle,profile[n][1]) for n in (k,k+1,4-k,5-k)),dark)
    emit('slit_lips',slit,points,tris,inks)
    # 两盘沿机身长边排列，轴平行放映方向（运行端围绕本地 Z 转动）。双环法兰、胶片筒和六条辐条均围绕各自的局部原点。
    for sign,name in ((1,'reel_front'),(-1,'reel_back')):
        def wheel(x,r,i):
            return (-r*sin(i*pi/24),x,r*cos(i*pi/24))
        for i in range(48):
            for r,width,col in [(.144,.102,dark),(.046,.15,brass)]:
                quad(wheel(-width/2,r,i),wheel(width/2,r,i),wheel(width/2,r,i+1),wheel(-width/2,r,i+1),col)
            for side in (-1,1):
                x = side*.06
                for r,s,col in [(0.001,.046,brass),(.046,.144,dark),(.166,.207,steel)]:
                    quad(wheel(x,r,i),wheel(x,s,i),wheel(x,s,i+1),wheel(x,r,i+1),col)
                if not i%8:
                    quad(wheel(x*1.02,.043,i),wheel(x*1.02,.19,i),wheel(x*1.02,.19,i+2),wheel(x*1.02,.043,i+2),brass)
        # p324 已有一对铸造盘体。独立转盘贴原盘面，局部筒轴插入轮毂。
        emit(name,None,points,tris,inks,(166.326 if sign==1 else 165.705,32.99,3.445))
    write(out/'fbx/moonwatch_details.json',info)


def assemble(scene, root, src, out, man, layout, fbx, render):
    transitions = read(src/'mechanisms.json')['transitions']
    flights = [t for t in transitions if t['id'] in ('control_stairs', 'ext_stair_2f', 'dorm2_stairs')]
    zones = {z: collection('MW_'+z, root) for z in man['zones']}
    aux = collection('MW_helpers', root)
    marker_coll = collection('MW_markers', aux)
    collision = collection('MW_collision', aux)
    prototypes = collection('MW_scatter_prototypes', aux)
    cameras = collection('MW_cameras', root)
    peak = collection('MW_flood_peak', aux)
    semantic = defaultdict(list)
    materials, catalog, entries, records, expected = {}, {}, [], [], []
    groups, chunks, rows, counts = {}, {}, defaultdict(list), defaultdict(Counter)
    counts_by_zone = defaultdict(Counter)
    info = read(out/'layers.json')
    layers = np.fromfile(out/'layers.u8', 'u1')
    source_rows = layout['props'] + layout['trees']
    book = read(src/'prop_kinds.json')['slots']
    slots = {s['path']:s for s in book}
    assert len(slots)==len(book)
    found, houses = set(), set()
    to_blender = np.eye(4)
    to_blender[:3, :3] = AXIS
    states = read(src/'states.json')
    roots, chains = {}, {h['path']:h for h in states['hierarchy']}
    for name in ('States','Movers'):
        groups[name] = collection('MW_'+name, root)
        roots[name] = add(name,None,groups[name])
    def branch(r, parent):
        key = r['path']
        obj = add(key,None,groups[key.split('/')[0]])
        obj['path'] = key
        obj['sha256'] = r['sha256']
        obj['solids'] = json.dumps(r['solids'], separators=(',',':'))
        obj.parent = roots[parent]
        if key in chains:
            item = chains[key]
            obj['poses'] = json.dumps(r['poses'])
            obj['bind'] = item['bind']
            base = chains[parent]['origin'] if parent in chains else (0,0,0)
            obj.location = (np.array(item['origin'])-base)[[0,2,1]]
        roots[key] = obj
    for g in states['groups']:
        path = 'States/'+g['id']
        roots[path] = add(path,None,groups['States'])
        roots[path].parent = roots['States']
        for r in g['states']:
            branch(r,path)
    for r in states['movers']:
        branch(r,chains[r['path']]['parent'] or 'Movers')
    bpy.context.view_layer.update()
    for group, m, mat, attr, face, world, tint in batches(src, man):
        zone, cat, kind, label = m['zone'], m['category'], m['kind'], m['label']
        if group not in groups:
            groups[group] = collection('MW_'+group, zones[zone])
        col = groups[group]
        building, sem = m.get('building'), m['semantic']
        if building:
            houses.add(building)
        if building or m['region'] != 'main' or 'Gallery.' in m['path']:
            sub = (group, building or m['region'], sem)
            if sub not in chunks:
                chunks[sub] = collection('.'.join(sub), col)
            col = chunks[sub]
        if sem == 'peak' and not m.get('tree'):
            col = peak
        offset = info['offsets'].get(label)
        n = len(world)
        counts[zone][cat] += n
        material_key = mat['name'], bool(kind)
        if material_key not in materials:
            materials[material_key] = material(mat, src, bool(kind))
        shader = materials[material_key]
        if kind:
            if kind not in catalog:
                me, xyz, faces = geometry(m, mat, attr, face, np.eye(4)[None], np.ones((1, 3)), layers, None, True)
                me.materials.append(shader)
                obj = add('MWP_%03d' % len(catalog), me, prototypes)
                obj['source'] = kind
                catalog[kind] = obj, xyz, faces
            proto, xyz, faces = catalog[kind]
            assert len(face) == len(faces)
            parent = add(label+'.batch', None, col)
            parent.empty_display_size = .01
            matrices = to_blender @ world @ to_blender.T
            for i, transform in enumerate(matrices):
                ident = None if m['footing'] else m['sources'][i]
                if ident is not None:
                    assert ident not in found
                    found.add(ident)
                    p = source_rows[ident]
                    assert p['k'] == kind and p['zone'] == zone
                    counts_by_zone[zone]['trees' if p.get('tree') else 'props'] += 1
                    if p.get('loot'):
                        counts_by_zone[zone]['outdoor'] += 1
                obj = add(label+'.%04d' % i, proto.data, col)
                obj.parent = parent
                # Blender 对象 TRS 会正交化斜切矩阵。父逆矩阵保留完整仿射变换。
                obj.matrix_parent_inverse = Matrix(transform.tolist())
                obj.color = (*tint[i], 1.)
                start = offset+i*len(face) if offset is not None else None
                ls = layers[start:start+len(face)] if start is not None else np.zeros(1, 'u1')
                obj['layer'] = int(ls[0])
                obj['source'] = kind
                if ident is not None:
                    obj['layoutIndex'] = ident
                entries.append(dict(id=obj.name, prototype=proto.name, source=ident, group=group, batch=m['path'],
                    matrix=world[i].T.flatten().tolist(), color=tint[i].tolist(), layer=int(ls[0]),
                    faceLayers=ls.tolist() if np.any(ls != ls[0]) else None))
                pos = transform[:3, 3]
                records.append((obj, 'main', sem, pos-30, pos+30))
                if ident is not None:
                    expected.append((obj, transform, ident, xyz, faces))
            continue
        me, xyz, faces = geometry(m, mat, attr, face, world, tint, layers, offset)
        me.materials.append(shader)
        obj = add(label, me, col)
        obj['path'] = m['path']
        if 'modelKind' in m:
            # 车辆的在场分支与行驶动件共用一条原始槽记录。
            alias = {'Movers/van/tp_p007':'States/outer.van/van_in/tp_p007',
                     'Movers/bus/tp_p008':'States/outer.bus/bus_on/tp_p008'}
            slot = slots[alias.get(m['path'],m['path'])]
            assert slot['kind']==m['modelKind']
            obj['slotId'] = slot.get('slotId',slot['kind'])
            if slot.get('scenery'):
                obj['profileSize'] = slot['size']
                obj['slope'] = float(slot.get('grade',0))
                obj['across'] = bool(slot.get('across'))
            obj['modelKind'] = slot['kind']
            obj['modelYaw'] = slot['yaw']
            if slot.get('layoutIndex') is not None:
                ident = slot['layoutIndex']
                assert m['sources']==[ident] and ident not in found
                obj['layoutIndex'] = ident
                found.add(ident)
                counts_by_zone[zone]['props'] += 1
                if source_rows[ident].get('loot'):
                    counts_by_zone[zone]['outdoor'] += 1
        obj['semantic'] = sem
        obj['building'] = building or ''
        obj['region'] = m['region']
        obj['parts'] = n
        obj['gameplay'] = m.get('pin') or m['tag']
        if m.get('tree'):
            key = m['tree']
            obj['tree'] = key
            obj['active'] = m['active']
            obj['hard'] = m['hard']
            obj.parent = roots[key]
            if key in chains:
                obj.matrix_parent_inverse = Matrix.Translation(-Vector([chains[key]['bind'][j] for j in (0,2,1)]))
        rows[group].append(obj)
        records.append((obj, m['region'], sem, xyz.min(axis=0), xyz.max(axis=0)))
        ref = dict(object=label, group=group, owner=building or m['region'], path=m['path'],
                   firstTriangle=0, count=len(faces), semantic=sem)
        if building or m['region'] != 'main' or 'Gallery.' in m['path']:
            semantic['roof_faces'].append(ref)
            if sem in ('wall', 'front', 'structure', 'breakaway'):
                semantic['wall_faces'].append(ref)
        if m['hard']:
            semantic['indoor_collision'].append(ref)
        if sem == 'stair' or '栈道' in m['path'] or '西街屋顶' in m['path'] or 'Bridges' in m['path']:
            semantic['stair_rails'].append(ref)
        # 可进楼的梯梁和扶手由原工厂在 shell 的 box 批里按同一个坡度、同一侧向偏移生成。
        # 用实际踏步中心线、局部横轴和截面逐实例登记对应的三角区间。
        for t in flights:
            if building != t.get('building') or not m['path'].endswith('/'+building+'.box'):
                continue
            start, end = t['a'], t['b']
            axis = np.array([end['x']-start['x'], end['z']-start['z']])
            if t['id'] == 'ext_stair_2f':
                axis[1] = 0
            length = np.linalg.norm(axis)
            axis /= length
            for index, tr in enumerate(world):
                delta = tr[[0, 2], 3]*[1, -1]-[start['x'], start['z']]
                side = abs(delta @ np.array([-axis[1], axis[0]]))
                if abs(side-.54)<.001 and 0 < delta @ axis < length and np.linalg.norm(tr[:, 2]) < .07:
                    semantic['stair_rails'].append(dict(ref, firstTriangle=index*len(face), count=len(face),
                                                        semantic='rail', flight=t['id']))
    assert found == set(range(len(source_rows)))-set(layout['skipped'])
    assert houses == {b['id'] for b in layout['buildings']}, {b['id'] for b in layout['buildings']}-houses
    for b in layout['buildings']:
        counts_by_zone[b['zone']]['buildings'] += 1
    marker_counts = markers(layout, marker_coll)
    for m in layout['markers']:
        counts_by_zone[m['zone']]['markers'] += 1
    assert marker_counts['box'] == sum(m['type'] == 'box' for m in layout['markers'])
    bpy.context.view_layer.update()
    errors = []
    for i in np.linspace(0, len(expected)-1, 50, dtype=int):
        obj, transform, ident, _, _ = expected[i]
        matrix = np.array(obj.matrix_world)
        p = source_rows[ident]
        errors.append(max(abs(matrix[0, 3]-p['x']), abs(matrix[1, 3]-p['z']), np.max(abs(matrix-transform))))
        if obj.data != catalog[p['k']][0].data:
            raise ValueError('共享失效')
    if max(errors) > .0001:
        raise ValueError(('坐标换算', max(errors)))
    print('实例核对', len(found), max(errors), flush=True)
    stats = dict(counts=counts_by_zone, markers=marker_counts, groups=counts, sources=len(found),
                 scatterPrototypes=len(catalog), scatterIncludingFeet=len(entries), coplanar=info['stats'],
                 samples=len(errors), maxError=float(max(errors)), semantic={k:len(v) for k, v in semantic.items()})
    aux.hide_render = True
    from moonwatch_props import apply
    props = apply(src.parent,out,[o for row in rows.values() for o in row],mesh_data,material)
    if props:
        stats['propModels'] = props
        bpy.context.view_layer.update()
    build_details(roots,rows,out,records)
    if fbx:
        for group, objs in rows.items():
            fbx_export(out/'fbx'/('Moonwatch_'+group+'.fbx'), objs)
        fbx_export(out/'fbx/Moonwatch_scatter_prototypes.fbx', [v[0] for v in catalog.values()])
        for key, values in semantic.items():
            write(out/'fbx'/('moonwatch_'+key+'.json'), dict(sourceSha256=man['sourceSha256'], objects=values))
        write(out/'fbx/moonwatch_instances.json', dict(prototypes={k:o.name for k,(o,_,_) in catalog.items()}, instances=entries))
        write(out/'markers.json', [{k:v for k,v in m.items() if k != 'approach'} for m in layout['markers']])
        write(out/'fbx/moonwatch_materials.json', man['materials'])
        print('MOONWATCH_SEMANTICS_OK', stats['semantic'], flush=True)
        stats['fbx'] = len(rows)+1
    for name in ('States','Movers'):
        for obj in rows[name]:
            obj.hide_render = obj.hide_viewport = not obj['active']
    stats['trees'] = len(chains)+sum(len(g['states']) for g in states['groups'])
    stats['collision'] = collision_wire(out, collision)
    from moonwatch_gaps import apply_blender
    stats['gapModels'] = apply_blender(rows,mesh_data,material)
    for c in bpy.context.view_layer.layer_collection.children:
        if c.collection == root:
            c.children[aux.name].exclude = True
    lighting(scene, cameras)
    cams = {}
    for shot in layout['shots']:
        target_pos = shot['target']
        cams[shot['id']] = (camera(cameras, shot['id'], target_pos), shot['area'], target_pos)
    mid = [112, -110, 0]
    cams['overview'] = (camera(cameras, 'Overview', mid, 1370, 68, 10, 32), 'main', mid)
    ortho = camera(cameras, 'North', mid, 800, 90, 0)
    ortho.rotation_euler = (0, 0, 0)
    ortho.data.type = 'ORTHO'
    ortho.data.sensor_fit = 'HORIZONTAL'
    ortho.data.ortho_scale = 720
    cams['ortho'] = (ortho, 'main', mid)
    scene.camera = cams['overview'][0]
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    if bpy.app.background:
        bpy.ops.file.pack_all()
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'Moonwatch.blend'), compress=True)
        if render:
            pictures(scene, cams, records, out)
            stats['renders'] = list(cams)
    return stats


def build(src, out, fbx=True, render=True, prepared=False):
    src, out = Path(src).resolve(), Path(out).resolve()
    man = read_manifest(src)
    if not bpy.app.background:
        # live 只做旁路核图，不清空当前场景，不导出、不关进程。
        fbx = render = False
        prepared = True
        scene = bpy.data.scenes.new('Moonwatch Review')
        bpy.context.window.scene = scene
    else:
        for sub in ('fbx', 'previews', 'minimap'):
            (out/sub).mkdir(parents=True, exist_ok=True)
        if not prepared:
            result = subprocess.run(['python', '-u', '-X', 'utf8', str(TOOLS/'moonwatch_geometry.py'), str(src), str(out)],
                           stdout=subprocess.PIPE, stderr=subprocess.STDOUT, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
            print(result.stdout.decode('utf8','replace'), flush=True)
            result.check_returncode()
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.name = 'Moonwatch'
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    root = collection('Moonwatch', scene.collection)
    report = assemble(scene, root, src, out, man, read(src/'moonwatch_layout.json'), fbx, render)
    if bpy.app.background:
        write(out/'moonwatch_blend_report.json', report)
    return report


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--src', default='ArtSource/Moonwatch/export')
    p.add_argument('--out', default='ArtSource/Moonwatch')
    p.add_argument('--fbx', action='store_true')
    p.add_argument('--skip-render', action='store_true')
    p.add_argument('--prepared', action='store_true', help='复用同一导出刚生成的分层与碰撞')
    args = p.parse_args(sys.argv[sys.argv.index('--')+1:])
    stats = build(args.src, args.out, args.fbx, not args.skip_render, args.prepared)
    print('MOONWATCH_BLEND_OK '+json.dumps(stats, ensure_ascii=False), flush=True)
    if bpy.app.background:
        os._exit(0)


if __name__ == '__main__' and bpy.app.background:
    main()

