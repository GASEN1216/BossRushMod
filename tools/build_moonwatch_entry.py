"""坝区通勤车。后台 Blender 生成，坐标按 Unity 东、高、北录入。"""
from pathlib import Path
import json
import math
import subprocess
import sys

OUT = Path(__file__).resolve().parents[1]/'ArtSource/Moonwatch/entry'


def sign_texture():
    from PIL import Image, ImageFont, ImageDraw
    im = Image.new('RGB',(1024,384),'#456968')
    pen = ImageDraw.Draw(im)
    pen.rounded_rectangle((14,14,1010,370),36,outline='#d09b57',width=12)
    for text,y,size,color in [('坝区通勤车',137,164,'#f1dfbc'),('DAM  •  SHUTTLE',284,65,'#f0b18b')]:
        font = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', size)
        pen.text((512,y),text,font=font,anchor='mm',fill=color)
    im.save(OUT/'station.png')


if __name__=='__main__' and '--sign' in sys.argv:
    sign_texture()
    sys.exit()

import bpy
import bmesh
from mathutils import Vector, Matrix

ivory,cream,teal,blue,coral,brass,ink,rubber,wood = (
    'e4cda6','f1dfbc','456968','8ab3b7','d88870','d09b57','343d3b','392f29','985b38')
parts = []
materials = {}


def point(x,y,z):
    return Vector((-x,-z,y))


def add(name,p,size,color,r=.012,axis=None):
    if axis:
        bpy.ops.mesh.primitive_cylinder_add(vertices=32,radius=size[0],depth=size[1],location=point(*p),
            rotation=(0,math.pi/2,0) if axis=='x' else (math.pi/2,0,0))
    else:
        bpy.ops.mesh.primitive_cube_add(size=1,location=point(*p))
        bpy.context.object.dimensions=(size[0],size[2],size[1])
        bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    obj=bpy.context.object
    if r:
        be=obj.modifiers.new('折边','BEVEL')
        be.width=r
        be.segments=3
        bpy.ops.object.modifier_apply(modifier=be.name)
    if color not in materials:
        c=tuple((v/255/12.92 if v<11 else ((v/255+.055)/1.055)**2.4) for v in bytes.fromhex(color))+(1.,)
        mat=bpy.data.materials.new(color)
        mat.diffuse_color=c
        materials[color]=mat
    mat=materials[color]
    obj.data.materials.append(mat)
    attr=obj.data.color_attributes.new(name='Color',type='FLOAT_COLOR',domain='CORNER')
    for loop in attr.data:
        loop.color=mat.diffuse_color
    obj.name=name
    parts.append(obj)


def finish(name):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    o=bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    o.name=name
    o.data.name=name
    mesh=bmesh.new()
    mesh.from_mesh(o.data)
    bmesh.ops.triangulate(mesh,faces=list(mesh.faces))
    mesh.to_mesh(o.data)
    mesh.free()
    parts.clear()
    return o


def build():
    # 班车南向，右侧门朝站牌。腰线、窗框、窗帘、车头灯与圆牌沿用 outer-coach。
    # 车尾与站牌底座沿 Z 留 18.5 cm 净距，整件仍在基地空地内。
    cx,cz=-1.11,-2.51
    def box(x,y,z,w,h,d,c,r=.01):
        add('CoachPart',(x+cx,y,z+cz),(w,h,d),c,r)
    box(0,.74,0,1.46,.74,4.16,ivory,.115)
    box(0,.61,0,1.486,.27,4.185,teal,.072)
    box(0,.836,0,1.47,.082,4.173,coral,.032)
    box(0,1.363,0,1.425,.75,4.105,ink,.086)
    box(0,1.801,0,1.476,.221,4.16,cream,.096)
    box(0,1.913,.28,1.24,.046,3.14,teal,.021)
    for z in [-1.01,-.85,-.69,-.53,.7,.86,1.02,1.18,1.34,1.5]:
        box(0,1.951,z,1.2,.034,.057,blue)
    box(0,1.99,.1,.94,.11,.69,ivory,.048)
    for i in range(8):
        box((i-3.5)*.09,2.05,.1,.046,.014,.47,ink,.004)
    for s in [-1,1]:
        for z in [-1.31,1.29]:
            for x,r,d,c in [(.695,.296,.14,rubber),(.772,.169,.024,brass),(.788,.126,.018,teal),(.802,.059,.023,cream)]:
                add('轮毂',(cx+s*x,.296,cz+z),(r,d),c,.009,'x')
        for i in range(5):
            z=-1.568+i*.785
            box(s*.716,1.394,z,.032,.521,.702,'53767c' if i%2 else '608488',.014)
            box(s*.735,1.585,z,.012,.066,.673,blue,.002)
            if i in [2,4]:
                box(s*.74,1.355,z+.245,.015,.424,.117,'b49778',.004)
        box(s*.733,1.085,0,.034,.038,3.96,brass)
        box(s*.336,1.38,-2.056,.634,.535,.039,'56787a')
        box(s*.333,1.38,2.055,.611,.509,.036,blue)
        box(s*.494,.755,-2.093,.24,.151,.062,cream,.029)
        box(s*.49,.756,2.095,.175,.199,.072,coral,.026)
        box(s*.673,1.764,-2.034,.065,.037,.058,coral)
        box(s*.757,1.507,-1.862,.156,.031,.042,brass)
        box(s*.823,1.431,-1.859,.062,.191,.123,ink,.021)
        box(0,.443,s*2.085,1.345,.137,.11,ink,.045)
    for i in range(4):
        box(0,.67+i*.055,-2.1,.542,.029,.026,ink)
    box(0,.485,-2.15,.308,.085,.03,brass)
    for z in [-.99,-.61,-.23]:
        box(.754,1.03,z,.036,1.243,.034,ink)
    for z in [-.804,-.425]:
        box(.75,.746,z,.025,.544,.323,teal)
        box(.775,.891,z,.028,.034,.13,brass)
    box(.753,.382,-.62,.14,.06,.792,brass)
    coach=finish('Coach')
    add('底座',(0,.085,0),(.37,.17,.37),teal,.03)
    add('立柱',(0,1.045,0),(.084,1.78,.084),ink)
    add('铜箍',(0,.257,0),(.114,.13,.114),brass)
    for z,r,d,c in [(0,.357,.115,ivory),(-.066,.303,.03,teal)]:
        add('站徽',(0,2.147,z),(r,d),c,.009,'z')
    add('小车',(0,2.161,-.096),(.38,.241,.036),cream)
    add('车窗',(0,2.198,-.126),(.302,.104,.029),blue)
    for s in [-1,1]:
        add('车灯',(s*.116,2.092,-.122),(.051,.035,.021),coral)
        add('车轮',(s*.103,2.022,-.097),(.067,.058,.032),rubber)
    add('站名板',(0,1.552,-.052),(.884,.342,.065),brass,.021)
    sign=finish('Stop')
    # 线性顶点色写进 FBX，导入时允许清除材质槽。
    for obj in [coach,sign]:
        obj.data.materials.clear()
        mat=bpy.data.materials.new(obj.name+'Paint')
        mat.use_nodes=True
        n=mat.node_tree.nodes.new('ShaderNodeVertexColor')
        n.layer_name='Color'
        mat.node_tree.links.new(n.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
        obj.data.materials.append(mat)
    mesh=bpy.data.meshes.new('SignFace')
    mesh.from_pydata([point(x,1.552+y,-.086) for x,y in
                      [(-.423,-.158),(.423,-.158),(.423,.158),(-.423,.158)]],[],[(0,3,2,1)])
    uv=mesh.uv_layers.new()
    for item,xy in zip(uv.data,[(0,0),(0,1),(1,1),(1,0)]):
        item.uv=xy
    mat=bpy.data.materials.new('Station')
    mat.use_nodes=True
    image=mat.node_tree.nodes.new('ShaderNodeTexImage')
    image.image=bpy.data.images.load(str(OUT/'station.png'))
    image.image.pack()
    mat.node_tree.links.new(image.outputs[0],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
    mesh.materials.append(mat)
    face=bpy.data.objects.new('SignFace',mesh)
    bpy.context.collection.objects.link(face)
    return coach,sign,face


def main():
    OUT.mkdir(exist_ok=True)
    subprocess.run(['python','-X','utf8',__file__,'--sign'],check=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    objs=build()
    xyz=[(-v.co.x,v.co.z,-v.co.y) for o in objs for v in o.data.vertices]
    info=dict(min=[round(min(a),5) for a in zip(*xyz)],max=[round(max(a),5) for a in zip(*xyz)],
              triangles=sum(len(p.vertices)-2 for o in objs for p in o.data.polygons),
              Interact=[0,1.55,-.12],ZhongYi=[1.58,0,-1.19])
    (OUT/'entry.json').write_text(json.dumps(info,indent=2),encoding='utf8')
    bpy.ops.export_scene.fbx(filepath=str(OUT/'MoonwatchEntry.fbx'),object_types={'MESH'},axis_forward='-Z',
        axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
        colors_type='LINEAR',bake_anim=False,use_tspace=False,path_mode='COPY',embed_textures=True)
    scene.render.engine='CYCLES'
    scene.cycles.samples=8
    scene.world=bpy.data.worlds.new('Day')
    scene.world.color=(.53,.58,.66)
    bpy.ops.object.light_add(type='AREA',location=point(3,6,-6))
    lamp=bpy.context.object
    lamp.data.energy=740
    lamp.data.shape='DISK'
    lamp.data.size=5
    lamp.rotation_euler=(point(-.6,1,-2)-lamp.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add(location=point(6,4,-6))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(point(-.78,1.05,-2.32)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO'
    cam.data.ortho_scale=6.28
    scene.render.resolution_x=1200
    scene.render.resolution_y=860
    scene.render.resolution_percentage=100
    scene.render.filepath=str(OUT/'entry.png')
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'MoonwatchEntry.blend'),compress=True)
    bpy.ops.render.render(write_still=True)
    print('MOONWATCH_ENTRY_OK',info,flush=True)


if __name__=='__main__':
    main()
