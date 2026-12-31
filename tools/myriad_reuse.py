"""M00 按资产清单 §0 打开已有几何，再用同一套机位核对。需另外放入隔离实机拍摄的 props/。"""
from pathlib import Path
import csv
import json
import numpy as np
import moonwatch_art4_shapes as S
import moonwatch_art4_kinds as K
import moonwatch_art4_covers as C
from myriad_preview import draw

OUT=Path(__file__).resolve().parents[1]/'Build/MyriadM00'
ITEMS='煤堆 煤球垛 柴火垛 柴堆 水缸 腌菜缸 菜筐摞 晒菜竹匾架 磨锯台 原木垛 锯末堆 板材垛 木工具箱 搬出来的课桌堆 黑板报架 石桌石凳 竹椅一摞 竹席 木条长凳 花坛 荒了的花坛 灌木球 竹篱段 鸡笼 空兽笼 戏服箱 集市摊棚 木箱 托盘摞 麻袋垛 器材箱 带轮器材柜 田边土地庙 观景木栈台 步道栏杆段 晒面架 大电缆盘 线缆卷 废钢丝绳卷 木地板 地板格 石棉瓦'.split()
SIZES={'煤堆':(3,1.4,3),'花坛':(4,.8,1.5),'荒了的花坛':(4,.8,1.5),'灌木球':(1.5,1.2,1.5),'木条长凳':(1.8,.55,.44),'柴堆':(2,.8,1),'木工具箱':(.85,.48,.46),'木箱':(1,.9,.85),'锯末堆':(2,.76,1.8),'原木垛':(2.5,1.2,1.2)}
PROPS={'1636':'草帽','27':'滑雪镜','96':'锤子','railway_hand_lamp':'铁路手提灯','kerosene_lantern':'煤油灯','drifter_rag_poncho':'破布斗篷','rancher_leather_vest':'皮背心','leaky_sparky_tool_pouch':'工具腰包','sluice_handwheel':'闸门手轮','fisher_pole_lantern':'挑灯杆','sparky_cable_coil':'线圈','sniper_binoculars':'望远镜','mw_abacus':'厂长的算盘','mw_storyteller_block':'茶馆的醒木'}


def deck(name,seed):
    top=C.Top(np.eye(4),np.array([-2,-.1,-1.6]),np.array([2,0,1.6]),seed)
    if name=='木地板':
        C.boards(top,C.OAK)
    elif name=='地板格':
        C.raised(top)
    else:
        C.asbestos(top)
    parts=[p for p,_ in top.parts]
    for pos,nor,color,kind,*_ in top.quads:
        parts.append(S.shape(pos,np.tile(nor,(4,1)),color,[[0,1,2],[0,2,3]],kind))
    return S.join(parts)


def make():
    entries=[]
    for j,name in enumerate(ITEMS,1):
        seed=1227+j
        size=K.SIZES.get(name,SIZES.get(name,(2,1.2,1.6)))
        geom=K.BUILD[name](np.array(size,dtype=float),seed) if name in K.BUILD else deck(name,seed)
        assert np.isfinite(geom.pos).all() and geom.tri.max()<len(geom.pos)
        key=f'geometry/m{j:02d}'
        for angle in [-28,152]:
            draw(geom,OUT/f'{key}_{angle}.png',384,320,yaw=angle)
        entries.append(dict(name=name,key=key,seed=seed,tri=int(len(geom.tri)),size=np.ptp(geom.pos,axis=0).round(3).tolist()))
        print(name,len(geom.tri),flush=True)
    with (OUT/'props/models.csv').open(encoding='utf-8-sig') as src:
        for row in csv.DictReader(src):
            key=row['model']
            entries.append(dict(name=PROPS[key],key='props/'+key,vertices=int(row['vertices']),size=[round(float(row[k]),3) for k in ('dx','dy','dz')]))
    assert len(entries)==len(ITEMS)+len(PROPS)
    (OUT/'models.json').write_text(json.dumps(entries,indent=2,ensure_ascii=False),encoding='utf-8')


if __name__=='__main__':
    make()
