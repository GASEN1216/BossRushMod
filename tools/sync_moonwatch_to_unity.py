"""望月川作者工程输入。SHA-256 增量同步，保留语义面顺序和实例剪切。"""
from pathlib import Path
from collections import defaultdict
import hashlib
import io
import json
import sys

import numpy as np
from PIL import Image, ImageFilter

import moonwatch_geometry as geometry
from unity_project_path import find_unity_project, describe_missing

SRC = Path(__file__).resolve().parents[1] / 'ArtSource/Moonwatch'
EX = SRC / 'export'


def load(path):
    return json.loads(path.read_bytes())


def sha(data):
    return hashlib.sha256(data).hexdigest()


def require(ok, what):
    if not ok:
        raise ValueError(what)


def minimap():
    """正北图保持 4 px/m，按可行区外轮廓画边，保留内部水面、建筑。"""
    from scipy import ndimage
    im = Image.open(SRC/'minimap/moonwatch_ortho.png').convert('RGBA')
    walk = np.fromfile(EX/'grid_flag.u8', 'u1').reshape(im.height, im.width)[::-1] & 1 == 0
    land = ndimage.binary_fill_holes(walk)
    ring = land & ~ndimage.binary_erosion(land, iterations=3)
    rgba = np.array(im)
    rgba[ring, :3] = (67, 52, 40)
    alpha = Image.fromarray(np.uint8(land)*255).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(5))
    rgba[:, :, 3] = alpha
    buf = io.BytesIO()
    Image.fromarray(rgba).save(buf, format='PNG')
    return buf.getvalue()


def geometry_streams(man, put):
    """与组装器共用 expand。绕开 FBX SDK 会丢退化面、重排面和量化线性色的问题。
    导入 FBX 仍按对象回查。面流与 FBX 同批，按组落盘，不把它当运行时资源。
    """
    layers = load(SRC/'layers.json')
    raw = np.fromfile(SRC/'layers.u8', 'u1')
    require(np.bincount(raw).tolist() == layers['stats']['layers'], '层号不符')
    instances = load(SRC/'fbx/moonwatch_instances.json')
    by_id = defaultdict(list)
    for r in instances['instances']:
        by_id[r['id'].split('.')[0]].append(r)
    index, bounds, cursor = {}, {}, 0
    streams = {}
    for group, m, material, attr, faces, world, tint in geometry.batches(EX, man):
        name = m['label']
        off = layers['offsets'].get(name)
        if m['kind']:
            rows = by_id.pop(name)
            require(len(rows) == len(world) and all(r['prototype'] == instances['prototypes'][m['kind']]
                                                    and r['group'] == group for r in rows), name)
            matrix = np.array([r['matrix'] for r in rows]).reshape(-1,4,4).transpose(0,2,1)
            colors = np.array([r['color'] for r in rows])
            require(np.allclose(matrix, world, rtol=0, atol=1e-6) and np.allclose(colors, tint), name)
            world, tint = matrix, colors
            for i, row in enumerate(rows):
                start = off+i*len(faces) if off is not None else None
                seq = raw[start:start+len(faces)] if start is not None else np.zeros(len(faces))
                require(np.all(seq == (row.get('faceLayers') or row['layer'])), '实例分层 '+row['id'])
        xyz, tri = geometry.expand(attr, faces, world)
        # Blender 东北高 -> Unity 东高北。反手性，反转三角形。
        xyz = xyz[:, [0,2,1]]
        tri = tri[:, [0,2,1]]
        if off is not None:
            require(off == cursor, name)
            cursor += len(tri)
        region = m['region']
        mn, mx = xyz.min(0), xyz.max(0)
        if group in bounds:
            mn = np.minimum(mn, bounds[group][0])
            mx = np.maximum(mx, bounds[group][1])
        bounds[group] = [mn.tolist(), mx.tolist()]
        # RGB 为线性，alpha 为原透明度。共面层由构建器按 offset 逐三角形注入。
        n = len(attr['POSITION'])
        c = np.ones((n,4),'f4')
        if material['vertex'] and 'COLOR_0' in attr:
            c[:, :attr['COLOR_0'].shape[1]] = attr['COLOR_0']
        # 外区的 vale_* 贴图已烘入路色。跨坝界的地块按材质判定，避免按组名漏掉外区路缘。
        if '_SURFACE' in attr and not (material.get('map') or '').startswith('tex/vale_'):
            weights = attr['_SURFACE']
            c[:,:3] = c[:,:3]*(1-np.minimum(1.,weights.sum(1,keepdims=True))) + weights @ np.array(
                [[.23,.19,.15],[.43,.32,.21],[.48,.31,.15],[.38,.34,.29]])
        c *= [*material['rgb'], material['alpha']]
        c = np.tile(c,(len(world),1))
        c[:,:3] *= np.repeat(tint, n, axis=0)
        uv = np.tile(attr['TEXCOORD_0'], (len(world),1)) if material.get('map') else np.zeros((len(xyz),2))
        data = np.column_stack((xyz,c,uv)).astype('<f4')
        stream = streams.setdefault(group,io.BytesIO())
        index[name] = dict(group=group, region=region, material=material['name'], semantic=m['semantic'],
                           building=m.get('building'), path=m['path'], instances=bool(m['kind']),
                           tree=m.get('tree'), hard=m['hard'], category=m['category'],
                           offset=stream.tell(), vertices=len(xyz), triangles=len(tri), parts=len(world))
        stream.write(data.tobytes())
        stream.write(tri.astype('<i4').tobytes())
    require(not by_id and cursor == len(raw), '未消费的实例或面层')
    for group, stream in streams.items():
        put('Data/Source~/'+group+'.bin',stream.getvalue())
    return dict(objects=index, bounds=bounds)


def main():
    project = find_unity_project()
    if not project:
        sys.exit(describe_missing())
    dst = Path(project)/'Assets/Moonwatch'
    files, changed = {}, []

    def put(name, data):
        if isinstance(data, Path):
            data = data.read_bytes()
        out = dst/name
        digest = sha(data)
        if not out.is_file() or sha(out.read_bytes()) != digest:
            out.parent.mkdir(parents=True,exist_ok=True)
            out.write_bytes(data)
            require(sha(out.read_bytes()) == digest, name)
            changed.append(name)
        files[name] = digest

    entry = [SRC/'entry'/name for name in ('MoonwatchEntry.fbx','entry.json','station.png')]
    for f in entry:
        require(f.is_file() and f.stat().st_size > 0, '入口资源缺失，请先运行 build_moonwatch_entry.py ' + str(f))
    man = load(EX/'manifest.json')
    for name, info in man['files'].items():
        require(sha((EX/name).read_bytes()) == info['sha256'], name)
    boxes = load(SRC/'collision_boxes.json')
    nav = load(SRC/'navigation.json')
    require(nav['gridHash'] == boxes['gridHash'] == man['dataHash'], '导航输入漂移')
    require(sha((SRC/'collision_detail.bin').read_bytes()) == boxes['staticMesh']['sha256'], '细件摘要')
    require(load(SRC/'fbx/moonwatch_materials.json') == man['materials'], '材质表')
    for name in [*man['groups'],'States','Movers','scatter_prototypes']:
        put('Models/Moonwatch_'+name+'.fbx',SRC/f'fbx/Moonwatch_{name}.fbx')
    for folder, prefix in [(EX/'tex','Materials'),(SRC/'textures','Terrain')]:
        for f in sorted(folder.glob('*.png')):
            name = 'Textures/'+prefix+'/'+f.name
            if prefix == 'Materials':
                # 1 像素渐变条无法形成 BC7 的 4×4 块。重复单列，UV 和纵向样本不变。
                with Image.open(f) as image:
                    if image.width == 1:
                        buf = io.BytesIO()
                        image.resize((4, image.height), Image.Resampling.NEAREST).save(buf, format='PNG')
                        put(name, buf.getvalue())
                        continue
            put(name, f)
    for f in [*sorted(p for p in (SRC/'fbx').glob('*.json') if p.name!='moonwatch_props.json'),EX/'manifest.json',EX/'states.json',EX/'mechanisms.json',EX/'moonwatch_layout.json',
              SRC/'markers.json',SRC/'navigation.json',SRC/'collision_boxes.json',SRC/'layers.json',
              SRC/'previews/review_cameras.json']:
        put('Data/'+f.name,f)
    for f in [*sorted(EX.glob('*.u8')),*sorted(EX.glob('*.f32')),SRC/'collision_detail.bin',SRC/'layers.u8']:
        put('Data/'+f.stem+'.bytes',f)
    put('Minimap/moonwatch_minimap.json',SRC/'minimap/moonwatch_minimap.json')
    img = minimap()
    put('Minimap/moonwatch_minimap.png',img)
    if not (SRC/'minimap/moonwatch_minimap.png').exists() or sha((SRC/'minimap/moonwatch_minimap.png').read_bytes()) != sha(img):
        (SRC/'minimap/moonwatch_minimap.png').write_bytes(img)
    for f in entry:
        put('Entry/'+f.name,f)
    index = geometry_streams(man,put)
    # 语义清单与基底共用逐文件摘要检查。Unity 再按每个分支的 GLB 与差格验算。
    table = load(EX/'states.json')
    index['trees'] = {r['path']:dict(geometry=r['geometrySha256'],tree=r['sha256'],delta=r.get('deltaSha256'),
                                  nodes=r['nodes']) for r in geometry.branches(EX)}
    for row in geometry.branches(EX):
        put('Data/Source~/'+row['file'],EX/row['file'])
    layout = load(EX/'moonwatch_layout.json')
    lights = {item['id']:item for item in layout['layout']['subMaps'] if item.get('light')}
    index['maps'] = {}
    for level in layout['layers']:
        key = level['id']
        plan = lights.get('observatory' if key.startswith('obs') else key)
        if not plan and key!='tower':
            continue
        shape = level['nz'],level['nx']
        free = np.fromfile(EX/('grid_'+key+'_flag.u8'),'u1').reshape(shape)&1==0
        rgba = np.zeros((*shape,4),'u1')
        rgba[free] = (215,204,163,255)
        from scipy.ndimage import binary_dilation
        rgba[binary_dilation(free,iterations=3)&~free] = (59,58,51,255)
        buf = io.BytesIO()
        Image.fromarray(rgba[::-1]).save(buf,format='PNG')
        name = 'Minimap/moonwatch_map_'+key+'.png'
        put(name,buf.getvalue())
        (SRC/'minimap'/Path(name).name).write_bytes(buf.getvalue())
        index['maps'][key] = dict(file=name,light=plan['light'] if plan else 'daylight',
                                 grade=['observatory','obs2','obs3','obs4'].index(key)+1 if key.startswith('obs') else 0,
                                 showMap=plan.get('showMap',True) if plan else True,
                                 intensity=next((x['light'] for x in plan['floors'] if x['id']==key),None) if key.startswith('obs') else None,
                                 lights=plan.get('lights',[]) if plan else [])
    from moonwatch_props import mapping
    pairs = mapping(SRC)
    if pairs:
        models = load(SRC/'fbx/moonwatch_props.json')
        require({p['path']:p['id'] for p in models.values()}==pairs,'换模映射变动，需要重新组装')
        for label,r in models.items():
            stream = (SRC/'fbx'/r['file']).read_bytes()
            folder = SRC if r['path'].startswith('kind:') else SRC/'tripo/map_props'
            albedo = (folder/r['texture']).read_bytes()
            require(sha(stream)==r['sha256'] and sha(albedo)==r['albedoSha256'],label+' 换模摘要')
            put('Data/Source~/'+r['file'],stream)
            r['map'] = 'Textures/Materials/Prop_'+str(r['cap'])+'_'+r['id']+'.png'
            put(r['map'],albedo)
            index['objects'][label]['replacement'] = r
    details = load(SRC/'fbx/moonwatch_details.json')
    for name,r in details.items():
        put('Data/Source~/'+r['file'],SRC/'fbx'/r['file'])
        if r['pivot'] is None:
            index['objects'][r['object']]['detail'] = r
    put('Data/print.bytes',EX/'grid_print.u8')
    images = SRC.parents[1]/'docs/guides/images/moonwatch'
    for key in ('poster_dam_drill','poster_moon_tour','bus_route_board','exhibit_moon_photo',
                'photo_old_town_dock','flat_dam_crest','flat_night_valley','flat_old_street','flat_storm_sky'):
        name = 'moonwatch_'+key+'.png'
        put('Textures/Materials/'+name,images/name)
    # 正面 4 m，底部 25 cm 在上游基准面以下。每 10 cm 一划，半米、整米加长。
    from PIL import ImageDraw,ImageFont
    image = Image.new('RGB',(96,2048),'#e4dfbd')
    draw = ImageDraw.Draw(image)
    for i in range(-2,38):
        y = round(2047-(.25+i*.1)*512)
        draw.rectangle((0,y-5,93 if i%5==0 else 46,y+5),fill='#a32d20' if i%5==0 else '#193433')
        if not i%10:
            draw.text((64,y-36),str(i//10),font=ImageFont.load_default(48),anchor='mm',fill='#a32d20')
    buf = io.BytesIO()
    image.save(buf,format='PNG')
    put('Textures/Materials/moonwatch_water_gauge.png',buf.getvalue())
    index['files'] = files.copy()
    put('Data/sync.json',json.dumps(index,ensure_ascii=False,separators=(',',':')).encode())
    print('MOONWATCH_SYNC_OK',dst,'files',len(files),'updated',len(changed),'skipped',len(files)-len(changed))


if __name__ == '__main__':
    main()
