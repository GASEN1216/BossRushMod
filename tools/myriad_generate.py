"""同一套网格给实机、走格和三机位审图。命令可只重建一间。"""
import os
os.environ['OPENBLAS_NUM_THREADS']='1'
os.environ['OMP_NUM_THREADS']='1'
import argparse,json,sys,traceback
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import numpy as np
import moonwatch_art4_shapes as S
from myriad_blockout import ROOT,rooms,HALL
from myriad_city import layout, WIDTH, balcony, opening, cutouts
from myriad_rooms import (HANGING_LAMPS,lantern_beam,wellhead,smithy,courtyard,port_wall,half_bridge,box,lamp,floor,boxes,inlay,
                          DIRECTIONS,BARK,BLOOD,TEA,SLATE,INK,RED,COPPER,PAPER,LACQUER)
from myriad_interiors import interior
from myriad_trim import style,worn,marks
from myriad_samples import check
from myriad_studio import camera

OUT=ROOT/'Build/MyriadRooms'
PAIRS=set(list(HALL)[:16])
VARIANTS={'厨房','水房','戏台','药房','兵器房','花房','牢房','棋室','茶室','天桥','晒台','齿轮台','南库','北库','鼓楼双屏','鼓楼四柱'}

def onwall(room,i):
    key,name,contents=room
    keytype,paper,_=style(name)
    side=(i+int(key[-2:]))%4
    base=opening(port_wall(keytype,paper,[1.,.49,.773,.315][side]),WIDTH['hall'])
    if not name.startswith('四角'):
        for sign,(end,_) in cutouts(key,i).items():
            v=base.pos.copy()
            jamb=WIDTH['hall']/2
            mask=sign*v[:,0]>jamb
            v[mask,0]=sign*jamb+(v[mask,0]-sign*jamb)*(end-jamb)/(9.8-jamb)
            base=S.settle(base,v)
        return S.place(base,yaw=DIRECTIONS[i])
    sx,sz={'西南':(1,1),'东南':(-1,1),'西北':(1,-1),'东北':(-1,-1)}[name[-2:]]
    wall=S.place(base,yaw=DIRECTIONS[i])
    v=wall.pos.copy()
    signed=v[:,[0,2]]*[sx,sz]
    if (signed[:,0 if i%2 else 1]<0).all():return wall
    direction=0 if i%2==0 else 2
    k=signed[:,direction//2]
    jamb=WIDTH['hall']/2
    idx=k>jamb
    v[idx,direction]=np.sign(v[idx,direction])*(jamb+(k[idx]-jamb)*(6-jamb)/(9.8-jamb))
    return S.settle(wall,v)

def hall(room,blocks,seed,state):
    key,name,contents=room
    rng=np.random.default_rng(seed)
    structure=[]
    from myriad_papercuts import lantern
    lights=[]
    kind='pair' if name in PAIRS else 'common'
    if name in ('照影房','影戏房','百斗房','倒屋','双门厅'):kind='chief'
    if name=='青灯屋':kind='exit'
    if name=='假金库':kind='treasure'
    for i,d in enumerate(DIRECTIONS):
        structure.extend([onwall(room,i),S.place(half_bridge(),yaw=d)])
        structure.append(lantern_beam(i))
        lights.append(S.place(lantern(kind),HANGING_LAMPS[i]))
    if name.startswith('四角'):
        for b in (b for b in blocks if b.kind=='rail'):
            for y in (.22,1.018):
                structure.append(box((b.x,y,b.z),(b.w,.171,b.d),BLOOD))
            for offset in (-.47,0,.47):
                structure.append(box((b.x+offset*b.w,.533,b.z+offset*b.d),(.173,1.066,.173),TEA))
    if name=='矮门屋':
        for d in DIRECTIONS:
            structure.append(S.place(box((0,2.56,9.57),(WIDTH['hall']+.09,1.036,.38),BLOOD),yaw=d))
    deck=worn(floor(blocks,rng),name)
    if name in ('天井','铁匠铺'):deck=S.join([deck,inlay(name=='天井',rng)])
    if name=='天井':objects=courtyard(seed,blocks)
    elif name=='铁匠铺':objects=smithy(seed,blocks)
    else:objects=interior(room,blocks,seed,state)
    objects=S.join([objects,*marks(name,blocks,rng,state)])
    return {'deck':deck,'structure':S.join(structure),'lights':S.join(lights),'furniture':objects,'containers':boxes(blocks,seed)}

def process(job):
    key,variant,do_views=job
    try:
        room=next(x for x in rooms() if x[0]==key)
        name=room[1];blocks=layout(room)
        seed=1227+int(key[-2:])*19
        if key.startswith('hall'):model=hall(room,blocks,seed,variant)
        elif key.startswith('roof'):
            from myriad_roofline import make
            model=make(room,blocks,seed,variant)
        else:
            from myriad_other_floors import make
            model=make(room,blocks,seed,variant)
        rims=balcony(blocks,key)
        if rims:model['deck']=S.join([model['deck'],*rims])
        uid=key+('_b' if variant else '')
        dest=OUT/uid
        dest.mkdir(exist_ok=True,parents=True)
        stats=check(model)
        if sum(stats.values())>25000:raise ValueError(('整间超过 25000 三角面',name,variant,sum(stats.values()),stats))
        state={'id':key,'name':name,'alt':variant,'triangles':stats,'kind':{}}
        for k,m in model.items():
            assert np.max(np.abs(m.pos[:,(0,2)]))<12.025,(k,m.pos.min(0),m.pos.max(0))
            state['kind'][k]=[int(x) for x in np.unique(m.cls)]
            np.savez_compressed(dest/(k+'.npz'),**m._asdict())
        (dest/'index.json').write_text(json.dumps(state,ensure_ascii=False,indent=2),encoding='utf8')
        if do_views:
            mesh=S.join(list(model.values()))
            camera(mesh,dest/'top.png',0,89.91,(0,.8,0),105,26.4,640,640,True)
            camera(mesh,dest/'game.png',-30,55,(0,1.32,0),45,28,920,680,True)
            camera(mesh,dest/'rear.png',152,28,(0,1.27,0),42,23.71,840,568,True)
            camera(mesh,dest/'inside.png',-18,31,(0,1.43,1.248),22,15.9,950,620,True)
        return ('OK '+uid+' '+name+' '+str(sum(stats.values())))
    except Exception:return ('FAIL '+key+' '+traceback.format_exc())

if __name__=='__main__':
    a=argparse.ArgumentParser()
    a.add_argument('names',nargs='+')
    a.add_argument('--workers',type=int,default=3)
    a.add_argument('--quick',action='store_true')
    opts=a.parse_args()
    jobs=[(k,v,not opts.quick) for k,name,_ in rooms() if any(k.startswith(t) or name==t for t in opts.names)
          for v in ([False,True] if name in VARIANTS else [False])]
    assert jobs
    failures=0
    with ProcessPoolExecutor(opts.workers) as pool:
        for result in pool.map(process,jobs):
            print(result,flush=True)
            failures+=int(result.startswith('FAIL'))
    sys.exit(int(failures>0))
