"""用正式 .geom 离线审模并拍透明图标。不开编辑器，不碰材质包或玩家文件。"""
import argparse
import json
import sys
import struct
from math import radians, sin, cos
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector, Matrix

ROOT=Path(__file__).resolve().parents[1]
SRC=ROOT/'ArtSource/Myriad/Gear'
OUT=ROOT/'Build/MyriadGear'
SC=bpy.context.scene


def material(cls):
    # 局部坐标，沿枪管和木柄拉长纹理。压暗接缝，高处铜件磨亮，铁管有纵向细纹。
    mat=bpy.data.materials.new('Layer%02d'%cls)
    if bpy.app.version<(5,0,0): mat.use_nodes=True
    nt=mat.node_tree
    nt.nodes.clear()
    def node(name):
        return nt.nodes.new('ShaderNode'+name)
    def put(slot,arg):
        if isinstance(arg,bpy.types.NodeSocket): nt.links.new(arg,slot)
        else: slot.default_value=arg
    def math(op,a,b):
        n=node('Math')
        n.operation=op
        put(n.inputs[0],a)
        put(n.inputs[1],b)
        return n.outputs[0]
    def mix(a,b,k=1,op='MULTIPLY'):
        n=node('MixRGB')
        n.blend_type=op
        put(n.inputs[0],k)
        put(n.inputs[1],a)
        put(n.inputs[2],b)
        return n.outputs[0]
    def scale(a,gain):
        n=node('VectorMath')
        n.operation='SCALE'
        put(n.inputs[0],a)
        put(n.inputs['Scale'],gain)
        return n.outputs[0]
    xyz=node('TexCoord').outputs['Object']
    def texture(freq,stretch,detail,distort=0.):
        mul=node('VectorMath')
        mul.operation='MULTIPLY'
        put(mul.inputs[0],xyz)
        put(mul.inputs[1],stretch)
        noise=node('TexNoise')
        put(noise.inputs['Vector'],mul.outputs[0])
        put(noise.inputs['Scale'],freq)
        put(noise.inputs['Detail'],detail)
        put(noise.inputs['Roughness'],.71)
        put(noise.inputs['Distortion'],distort)
        return noise.outputs[0]
    wood=cls in (3,4,11,26)
    metal=cls in (1,2)
    base=node('Attribute')
    base.attribute_name='worn'
    rgb=base.outputs['Color']
    ao=node('AmbientOcclusion')
    ao.samples=5
    put(ao.inputs['Distance'],.041)
    if wood:
        grain=texture(38,(.32,3.7,2.9),4.2,.12)
        fine=texture(65,(.63,10,9),2.6,.19)
    elif metal:
        grain=texture(103,(1,1.4,1.7),4)
        fine=texture(87,(.8,14,11),2,.065)
    else:
        grain=texture(46,(1.8,2,2.3),3)
        fine=texture(463,(1,1.3,1),2)
    broad=texture(12,(1,1,1),3)
    sparkle=math('POWER',math('MULTIPLY',fine,1.46),5)
    variation=math('ADD',math('MULTIPLY',math('SUBTRACT',grain,.5),2.96 if wood else 1.27),
                   math('ADD',math('MULTIPLY',broad,.6),.65))
    tint=scale(rgb,variation)
    bevel=node('Bevel')
    bevel.samples=4
    put(bevel.inputs['Radius'],.00165)
    dot=node('VectorMath')
    dot.operation='DOT_PRODUCT'
    put(dot.inputs[0],bevel.outputs['Normal'])
    put(dot.inputs[1],node('NewGeometry').outputs['Normal'])
    edge=math('MULTIPLY',math('SUBTRACT',1,dot.outputs['Value']),2.85)
    tint=mix(tint,(.46,.24,.105,1) if wood else (.72,.58,.37,1),math('MULTIPLY',edge,math('ADD',sparkle,.21)),'MIX')
    tint=scale(tint,math('ADD',.37,math('MULTIPLY',ao.outputs['AO'],.64)))
    tint=mix(tint,(.047,.031,.025,1) if wood else (.05,.047,.039,1),math('MULTIPLY',sparkle,.58),'ADD')
    lit=node('BsdfPrincipled')
    put(lit.inputs['Base Color'],tint)
    put(lit.inputs['Metallic'],.76 if metal else .01)
    rough=.39 if metal else .43 if wood else .71
    put(lit.inputs['Roughness'],math('ADD',rough,math('MULTIPLY',math('SUBTRACT',broad,.53),.45)))
    bump=node('Bump')
    put(bump.inputs['Strength'],.45 if wood else .34)
    put(bump.inputs['Distance'],.0008 if wood else .00048)
    put(bump.inputs['Height'],math('ADD',grain,math('MULTIPLY',.36,fine)))
    put(bump.inputs['Normal'],bevel.outputs['Normal'])
    put(lit.inputs['Normal'],bump.outputs[0])
    put(node('OutputMaterial').inputs['Surface'],lit.outputs[0])
    return mat


def asset(name):
    data=(SRC/(name+'.geom')).read_bytes()
    n,t=struct.unpack_from('<II',data)
    attr=np.frombuffer(data,'<f4',n*10,8).reshape(n,10)
    idx=np.frombuffer(data,'<i4',t,8+40*n).reshape(t//3,3)
    # 从 Unity 的右、上、前换为 Blender 的前、右、上。
    pts=attr[:,[2,0,1]]
    assert len(data)==8+40*n+4*t and np.isfinite(attr).all() and idx.max()<n and idx.min()>=0
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(pts.tolist(),[],idx.tolist())
    mesh.update()
    mesh.polygons.foreach_set('use_smooth',np.ones(len(idx),dtype='bool'))
    mesh.normals_split_custom_set_from_vertices(attr[:,[5,3,4]].tolist())
    c=mesh.color_attributes.new(name='worn',type='FLOAT_COLOR',domain='POINT')
    c.data.foreach_set('color',np.c_[attr[:,6:9],np.ones(n,'f4')].ravel())
    cls,material_index=np.unique(attr[idx[:,0],9],return_inverse=True)
    for key in cls: mesh.materials.append(material(int(key)))
    mesh.polygons.foreach_set('material_index',material_index.astype('i4').ravel())
    obj=bpy.data.objects.new(name,mesh)
    SC.collection.objects.link(obj)
    return obj,pts


def look(obj,center):
    obj.rotation_euler=(Vector(center)-obj.location).to_track_quat('-Z','Y').to_euler()


def lamp(at,power,size,color,ratio=1):
    data=bpy.data.lights.new('softbox','AREA')
    data.energy=power
    data.shape='RECTANGLE'
    data.size=size
    data.size_y=size*ratio
    data.color=color
    obj=bpy.data.objects.new('softbox',data)
    SC.collection.objects.link(obj)
    obj.location=at
    look(obj,(0,0,0))


def camera(pts,eye,angle):
    back=Vector(eye).normalized()
    right=Vector((0,0,1)).cross(back).normalized()
    up=back.cross(right)
    a=radians(angle)
    u=right*cos(a)+up*sin(a)
    v=up*cos(a)-right*sin(a)
    R=Matrix([u,v,back]).transposed()
    local=pts@np.asarray(R)
    center=R@Vector((local.min(0)+local.max(0))*.5)
    SC.camera.location=center+back*3.6
    SC.camera.rotation_euler=R.to_euler()
    SC.camera.data.ortho_scale=max(np.ptp(local,axis=0)[:2])*(512/429)


def picture(label,pts,eye,angle,size,samples):
    camera(pts,eye,angle)
    SC.cycles.samples=samples
    SC.cycles.adaptive_threshold=.006 if samples>=80 else .018
    SC.cycles.use_denoising=samples<22
    SC.render.resolution_x=SC.render.resolution_y=size
    SC.render.filepath=str(OUT/(label+'.png'))
    bpy.ops.render.render(write_still=True)
    print('RENDER_OK',label,size,samples,flush=True)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--only',nargs='+')
    parser.add_argument('--icon',action='store_true')
    parser.add_argument('--fast',action='store_true')
    parser.add_argument('--samples',type=int,default=28)
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    OUT.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    SC.render.engine='CYCLES'
    SC.cycles.max_bounces=4
    SC.cycles.seed=511
    SC.render.film_transparent=True
    SC.render.resolution_percentage=100
    SC.render.image_settings.file_format='PNG'
    SC.render.image_settings.color_mode='RGBA'
    SC.render.image_settings.color_depth='8'
    SC.view_settings.view_transform='AgX'
    SC.view_settings.look='AgX - Medium High Contrast'
    world=SC.world
    if bpy.app.version<(5,0,0): world.use_nodes=True
    bg=world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=(.45,.47,.53,1)
    bg.inputs[1].default_value=.47
    SC.camera=bpy.data.objects.new('Lens',bpy.data.cameras.new('Lens'))
    SC.collection.objects.link(SC.camera)
    SC.camera.data.type='ORTHO'
    lamp((-1.2,-1.3,2.1),120,1.35,(1,.79,.58),.87)
    lamp((1.5,-.6,.5),27,1.1,(1,.94,.9),.55)
    lamp((-.5,1.5,1.0),79,1.65,(1,.86,.64),.32)
    lamp((.8,-1.1,-1.1),30,1.3,(.64,.77,1),.16)
    for name in args.only or [row['name'] for row in json.loads((SRC/'catalog.json').read_text())]:
        obj,pts=asset(name)
        if name=='RoundAgain':
            # +X 侧含枪机。让枪口朝右上，保留膛口和环形枪托的内壁。
            picture(name,pts,(.38,-1,.255),-49,512,args.samples)
            picture(name+'-60',pts,(.38,-1,.255),-49,60,max(12,args.samples))
        if not args.icon:
            front=(.34,-1,.34) if name in ('RoundAgain','FinalBeat','Clapper','InkLine') else (1,-.43,.29)
            if name in ('HundredDrawers','BackRack','LanternFrame'): front=(-1,.67,.37)
            picture(name+'-front',pts,front,0,512,args.samples)
        if not args.icon and not args.fast:
            picture(name+'-reverse',pts,(-front[0],-front[1],.26),0,512,args.samples)
            picture(name+'-play',pts,(.5,-1,1.60),0,324,args.samples)
        bpy.data.objects.remove(obj,do_unlink=True)


if __name__=='__main__': main()
