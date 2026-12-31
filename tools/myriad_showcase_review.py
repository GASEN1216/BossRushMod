"""从陈列柜 .brcm 回读网格、DXT1 色图与玻璃，渲染后拼合库存图标。

D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/myriad_showcase_review.py -- --output Build/MyriadDetail31/Collectibles --skip-play
python -B -X utf8 tools/myriad_showcase_review.py --compose --output Build/MyriadDetail31/Collectibles
"""
import argparse
import hashlib
import json
import re
import struct
import sys
from math import radians
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
BASE=ROOT/'Assets/Collectibles/Models'
CATALOG=ROOT/'ArtSource/Myriad/Collectibles'
CELL=360

# 偏航和俯仰以陈列正面为基准，薄件与机关调整到能看到关键的厚度和净空。
FRAMING={
    'myriad_door_stud': ((-12,17),(216,8)),
    'myriad_window_paper': ((-22,24),(158,23)),
    'myriad_burr_puzzle': ((-20,23),(158,21)),
    'myriad_bamboo_copter': ((-16,24),(155,16)),
    'myriad_inkstick': ((-21,-24),(151,-16)),
    'myriad_eight_rings': ((-15,13),(165,13)),
    'myriad_lantern_core': ((-15,32),(156,29)),
    'myriad_extra_drawer': ((-28,30),(146,28)),
    'myriad_gilt_cage': ((9,13),(161,15)),
    'myriad_house_scroll': ((-14,18),(162,12)),
}


def rgb(v):
    return np.stack([(v>>11)/31,((v>>5)&63)/63,(v&31)/31],axis=-1).astype('f4')


def decompress(buf,off,w):
    count=w*w//16
    d=np.frombuffer(buf,'<u4',2*count,off).reshape(-1,2)
    a,b=rgb(d[:,0]&65535),rgb(d[:,0]>>16)
    table=np.stack([a,b,(a*2+b)/3,(a+b*2)/3],1)
    pick=(d[:,1:2]>>(np.arange(16,dtype='u4')*2))&3
    img=table[np.arange(count)[:,None],pick].reshape(w//4,w//4,4,4,3).transpose(0,2,1,3,4).reshape(w*w,3)
    return np.c_[np.clip(img,0,1)**2.2,np.ones(w*w,'f4')].astype('f4')


def mat(name):
    mat=bpy.data.materials.new(name)
    if bpy.app.version<(5,0,0): mat.use_nodes=True
    return mat,mat.node_tree,mat.node_tree.nodes.get('Principled BSDF')


def read(row):
    key=row['key']
    data=(BASE/(key+'.brcm')).read_bytes()
    assert hashlib.sha256(data).hexdigest()==row['sha256']
    n,count,bits=struct.unpack_from('<iii',data,8)
    assert bits==16 and count==row['triangles']*3
    mn,mx=np.frombuffer(data,'<f4',6,20).reshape(2,3)
    p=np.frombuffer(data,'<u2',3*n,44).reshape(n,3)*(mx-mn)/65535+mn
    normal=np.frombuffer(data,'i1',4*n,44+n*6).reshape(n,4)[:,:3]/127
    uv=np.frombuffer(data,'<u2',2*n,44+n*10).reshape(n,2)/65535
    idx=np.frombuffer(data,'<u2',count,44+14*n).reshape(-1,3)
    tp=44+14*n+2*count+(count%2)*2
    w,h,mips,fmt,length=struct.unpack_from('<iiiii',data,tp)
    assert fmt==1 and len(data)==tp+20+length and w==h
    marker=uv[:,0]==1
    assert np.all(marker[idx]==marker[idx[:,0:1]]) and marker[idx[:,0]].sum()==row['glass']
    if marker.any():
        assert np.all(np.diff(marker[idx[:,0]].astype(int))>=0)
        assert np.all((uv[marker,1]>.07)&(uv[marker,1]<.75))
    p=(p-(mn+mx)*.5)/(mx-mn).max()
    mesh=bpy.data.meshes.new(key)
    mesh.from_pydata((p*[-1,1,1]).tolist(),[],idx[:,::-1].tolist())
    mesh.update()
    mesh.polygons.foreach_set('use_smooth',np.ones(len(idx),dtype='bool'))
    mesh.normals_split_custom_set_from_vertices((normal*[-1,1,1]).tolist())
    uvtex=mesh.uv_layers.new()
    uvtex.data.foreach_set('uv',uv[idx[:,::-1].ravel()].astype('f4').ravel())
    image=bpy.data.images.new(key,w,h,alpha=True,float_buffer=True)
    image.pixels.foreach_set(decompress(data,tp+20,w).ravel())
    image.update()
    material,nt,bsdf=mat(key)
    image_node=nt.nodes.new('ShaderNodeTexImage')
    image_node.image=image
    image_node.extension='EXTEND'
    nt.links.new(image_node.outputs[0],bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value=.71
    mesh.materials.append(material)
    if marker.any():
        glass,nt,glass_bsdf=mat(key+'_glass')
        c=mesh.color_attributes.new(name='transmission',type='FLOAT_COLOR',domain='POINT')
        light=uv[:,1]
        c.data.foreach_set('color',np.c_[.38+.82*light,.81+.24*light,.78+.30*light,light].astype('f4').ravel())
        color=nt.nodes.new('ShaderNodeAttribute')
        color.attribute_name='transmission'
        geom=nt.nodes.new('ShaderNodeNewGeometry')
        mix=nt.nodes.new('ShaderNodeMath')
        mix.operation='SUBTRACT'
        nt.links.new(color.outputs['Alpha'],mix.inputs[0])
        nt.links.new(geom.outputs['Backfacing'],mix.inputs[1])
        nt.links.new(mix.outputs[0],glass_bsdf.inputs['Alpha'])
        nt.links.new(color.outputs['Color'],glass_bsdf.inputs['Base Color'])
        glass_bsdf.inputs['Roughness'].default_value=.18
        mesh.materials.append(glass)
        mesh.polygons.foreach_set('material_index',marker[idx[:,0]].astype('i4'))
    obj=bpy.data.objects.new(key,mesh)
    scene.collection.objects.link(obj)
    return obj,p*[-1,1,1]


def render(args):
    global bpy,np,scene
    import bpy
    import numpy as np
    from mathutils import Matrix

    sys.path.insert(0,str(Path(__file__).resolve().parent))
    import myriad_gear_studio as studio

    scene=bpy.context.scene
    args.output.mkdir(exist_ok=True,parents=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    scene.render.engine='CYCLES'
    scene.cycles.max_bounces=3
    scene.cycles.samples=args.samples
    scene.cycles.use_denoising=True
    scene.cycles.seed=411
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    if bpy.app.version<(5,0,0): scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=(.127,.124,.121,1)
    bg.inputs[1].default_value=.48
    scene.camera=bpy.data.objects.new('Lens',bpy.data.cameras.new('Lens'))
    scene.collection.objects.link(scene.camera)
    scene.camera.data.type='ORTHO'

    scene.camera.data.ortho_scale=2 if args.tools else 6
    scene.camera.location=(0,0,12)
    studio.lamp((-4,5,8),955,5,(1,.90,.78))
    studio.lamp((4,2,7),530,5,(1,.95,.87))
    studio.lamp((1,-5,2),340,4,(.68,.76,.95))
    studio.lamp((0,1,-4),498,4,(.98,.83,.70))
    source='tools.json' if args.tools else 'catalog.json'
    rows=json.loads((CATALOG/source).read_text(encoding='utf8'))
    models=[read(row) for row in rows]
    hashes={row['key']:row['sha256'] for row in rows}
    stamp=args.output/('tools-rendered-models.json' if args.tools else 'rendered-models.json')
    tiles={i:row['key'] for i,row in enumerate(rows) if row['key'] in args.tiles}
    if args.tiles:
        assert len(tiles)==len(args.tiles) and args.skip_play and not args.tools
        old=json.loads(stamp.read_text(encoding='utf8'))
        assert all(old[key]==digest for key,digest in hashes.items() if key not in args.tiles)
    camera_angles=[('front',-21,18),('back',158,17)]
    if not args.skip_play:
        camera_angles.append(('play',18,55))
    for view_index,(view,yaw,pitch) in enumerate(camera_angles):
        for i,(obj,p) in enumerate(models):
            angles=FRAMING.get(rows[i]['key'])
            article_yaw,article_pitch=angles[view_index] if angles and view_index<2 else (yaw,pitch)
            rot=Matrix.Rotation(radians(article_pitch),3,'X')@Matrix.Rotation(radians(article_yaw),3,'Y')
            q=p@np.asarray(rot).T
            offset=(q.max(0)+q.min(0))*.5
            scale=.855/max(np.ptp(q[:,:2],axis=0))
            obj.rotation_euler=rot.to_euler()
            obj.scale=(scale,)*3
            center=[i-.5,0,0] if args.tools else [i%6-2.5,1-i//6,0]
            obj.location=np.array(center)-offset*scale
        scene.render.resolution_x=CELL*(2 if args.tools else 6)
        scene.render.resolution_y=CELL*(1 if args.tools else 3)
        scene.render.use_border=bool(tiles)
        scene.render.use_crop_to_border=bool(tiles)
        if tiles:
            for i,key in tiles.items():
                scene.render.border_min_x=(i%6)/6
                scene.render.border_max_x=(i%6+1)/6
                scene.render.border_min_y=(2-i//6)/3
                scene.render.border_max_y=(3-i//6)/3
                scene.render.filepath=str(args.output/f'tile-{view}-{key}.png')
                bpy.ops.render.render(write_still=True)
                print('TILE_OK',view,key,flush=True)
        else:
            scene.render.filepath=str(args.output/(('tools-' if args.tools else '')+view+'.png'))
            bpy.ops.render.render(write_still=True)
            print('VIEW_OK',view,len(models),flush=True)
    stamp.write_text(json.dumps(hashes,indent=2)+'\n',encoding='utf8')


def compose(output,tiles):
    from PIL import Image,ImageDraw,ImageFont

    rows=json.loads((CATALOG/'catalog.json').read_text(encoding='utf8'))
    hashes={row['key']:row['sha256'] for row in rows}
    assert json.loads((output/'rendered-models.json').read_text(encoding='utf8'))==hashes
    localization=(ROOT/'Localization/CollectiblesLocalization.cs').read_text(encoding='utf-8-sig')
    names=dict(re.findall(r'new Text\("(myriad_\w+)", "([^"]+)"',localization))
    sheets=[Image.open(output/f'{view}.png').convert('RGB') for view in ('front','back')]
    assert all(sheet.size==(CELL*6,CELL*3) for sheet in sheets)
    if tiles:
        for i,row in enumerate(rows):
            key=row['key']
            if key not in tiles:
                continue
            for view,sheet in zip(('front','back'),sheets):
                tile=Image.open(output/f'tile-{view}-{key}.png').convert('RGB')
                assert tile.size==(CELL,CELL),tile.size
                sheet.paste(tile,(i%6*CELL,i//6*CELL))
        for view,sheet in zip(('front','back'),sheets):
            sheet.save(output/f'{view}.png')
    title_font=ImageFont.truetype('msyh.ttc',26)
    label_font=ImageFont.truetype('msyh.ttc',18)
    cards=[]
    for i,row in enumerate(rows):
        key=row['key']
        path=output/f'{i+1:02d}-{key.removeprefix("myriad_")}.png'
        if tiles and key not in tiles:
            with Image.open(path) as existing:
                cards.append(existing.convert('RGB'))
            continue
        icon=Image.open(ROOT/'Assets/Items'/f'collectible_{key}.png').convert('RGBA')
        icon=icon.crop(icon.getbbox())
        icon.thumbnail((308,308),Image.Resampling.LANCZOS)
        card=Image.new('RGB',(3*CELL+48,CELL+91),'#242424')
        draw=ImageDraw.Draw(card)
        draw.text((14,9),names[key],font=title_font,fill='#fff2dc')
        draw.text((14,48),key,font=label_font,fill='#aeaaa5')
        x,y=i%6*CELL,i//6*CELL
        bounds=(x,y,x+CELL,y+CELL)
        for j,label in enumerate(('库存图标','模型正面','模型背面')):
            left=12+j*(CELL+12)
            top=78
            draw.text((left+CELL-88,top-27),label,font=label_font,fill='#e4dac7')
            if j==0:
                draw.rectangle((left,top,left+CELL-1,top+CELL-1),fill=sheets[0].getpixel((x,y)))
                card.paste(icon,(left+(CELL-icon.width)//2,top+(CELL-icon.height)//2),icon)
            else:
                card.paste(sheets[j-1].crop(bounds),(left,top))
        card.save(path)
        cards.append(card)
    width,height=564,226
    for first in range(0,len(cards),6):
        if tiles and not any(row['key'] in tiles for row in rows[first:first+6]):
            continue
        overview=Image.new('RGB',(2*width,3*height),'#242424')
        for j,card in enumerate(cards[first:first+6]):
            overview.paste(card.resize((width,height),Image.Resampling.LANCZOS),(j%2*width,j//2*height))
        overview.save(output/f'overview-{first//6+1}.png')
    print('COMPARISONS_OK',len(cards),flush=True)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--output',type=Path,default=ROOT/'Build/MyriadShowcase')
    parser.add_argument('--tools',action='store_true')
    parser.add_argument('--skip-play',action='store_true')
    parser.add_argument('--tiles',nargs='+',default=[])
    parser.add_argument('--samples',type=int,default=15)
    parser.add_argument('--compose',action='store_true')
    argv=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:]
    args=parser.parse_args(argv if '--python' not in argv else [])
    args.output=args.output.resolve()
    if args.compose:
        compose(args.output,args.tiles)
    else:
        render(args)


if __name__=='__main__':
    main()
