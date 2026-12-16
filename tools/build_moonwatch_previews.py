"""从 Unity StateViewsAndExit 的实拍图生成望月川副图、状态对照和动件联图。"""
from argparse import ArgumentParser
import importlib.util
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from unity_project_path import find_unity_project


ART = Path(__file__).resolve().parents[1] / 'ArtSource/Moonwatch'
LAYERS = ('air_raid', 'archive', 'observatory', 'obs2', 'obs3', 'obs4', 'conveyor', 'soundstage', 'tower')


def read_picture(source, key):
    with Image.open(source / (key+'.png')) as image:
        if image.size != (960, 540):
            raise ValueError(('预览大小', key, image.size))
        return image.convert('RGB')


def check_state_framing(groups, positions):
    """主图实体的落位点至少有一个入镜。像素有变化也可能只是原件消失。"""
    missed = []
    for group in groups:
        if group['region'] != 'main':
            continue
        for option in group['states']:
            if option['default'] or not option['solids']:
                continue
            key = 'state_'+group['id']+'_'+option['id']
            center, arm, tilt, yaw = positions[key+'_1']
            # 与 MoonwatchStateViews 的 Unity 世界坐标、20° 垂直视角、960 × 540 一致。
            points = np.array([[s[0], s[2], s[1]] for s in option['solids']]) - center
            pitch, heading = np.radians([tilt, yaw])
            right = np.array([np.cos(heading), 0, -np.sin(heading)])
            up = np.array([np.sin(heading)*np.sin(pitch), np.cos(pitch), np.cos(heading)*np.sin(pitch)])
            depth = arm + points @ np.cross(right, up)
            half_height = depth * np.tan(np.radians(10))
            inside = ((depth > .04) & (depth < arm+max(80, arm))
                      & (abs(points @ right) < half_height*16/9)
                      & (abs(points @ up) < half_height))
            if not inside.any():
                missed.append(key)
    if missed:
        raise ValueError(('主图切换态落位点均在画外', missed))


def sheets(source, code, name, entries, cols, rows, width, stats):
    font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 18)
    title = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', 28)
    height = width*9//16
    for page, start in enumerate(range(0, len(entries), cols*rows), 1):
        part = entries[start:start+cols*rows]
        size = (cols*(width+10)+10, 72+((len(part)+cols-1)//cols)*(height+41))
        sheet = Image.new('RGB', size, '#15252f')
        draw = ImageDraw.Draw(sheet)
        draw.text((14,10), f'望月川    /    {name}    ·    {page:02d}', font=title, fill='#f4cc88')
        for j, (key, label) in enumerate(part):
            x = 10+j%cols*(width+10)
            y = 63+j//cols*(height+41)
            picture = read_picture(source, key)
            text_size = min(18, int(17*(width-6)/draw.textlength(label, font=font)))
            draw.text((x+3,y), label, font=font.font_variant(size=text_size), fill='#e7ebf0')
            sheet.paste(picture.resize((width,height), Image.Resampling.LANCZOS), (x,y+31))
            data = np.asarray(picture, dtype='f4')
            stats[key] = [float(data.mean()), float(data.std())]
        sheet.save(ART/'previews'/f'mw54_{code}_{page:02d}.jpg', quality=94, subsampling=0)


def main():
    source = Path(find_unity_project())/'MoonwatchRaidExport/previews/54'
    state_data = json.loads((ART/'export/states.json').read_bytes())
    cameras = json.loads((source/'cameras.json').read_bytes())
    poses = []
    states = []
    differences = {}
    positions = {item[0]: item[1:] for item in cameras}
    check_state_framing(state_data['groups'], positions)
    areas = [(kind+'_'+layer, layer+'    /    '+name) for layer in LAYERS
             for kind, name in [('area','角色机位'), ('plan','俯视')]]
    for group in state_data['groups']:
        default, = (s for s in group['states'] if s['default'])
        for option in group['states']:
            if option['default']:
                continue
            key = 'state_'+group['id']+'_'+option['id']
            if positions[key+'_0'] != positions[key+'_1']:
                raise ValueError('机位有差异 '+key)
            for i, variant in enumerate((default, option)):
                states.append((key+'_'+str(i), group['id']+'    /    '+variant['id']))
            before, after = (np.asarray(read_picture(source, key+'_'+str(i)), dtype='i2') for i in range(2))
            differences[key] = int(np.count_nonzero(np.max(abs(before-after), axis=2)>10))
    for mover in state_data['movers']:
        for pose in mover['poses']:
            point = ', '.join(str(round(q,2)) for q in pose['position'])
            poses.append((f"move_{mover['id']}_{pose['id']}", f"{mover['id']} / {pose['id']}   ({point})"))
    entries = areas + states + poses
    if len(positions)!=len(cameras) or len(entries)!=len(cameras) or {k for k,_ in entries}!=positions.keys():
        raise ValueError('实拍机位不齐')
    stats = {}
    (ART/'previews').mkdir(exist_ok=True)
    sheets(source, 'areas', '副图与塔台    ·    角色机位与俯视', areas, 4, 5, 520, stats)
    sheets(source, 'states', '现场对照    ·    左默认    右切换', states, 4, 8, 480, stats)
    sheets(source, 'poses', '动件姿态    ·    世界坐标（东、高、北）m', poses, 5, 5, 424, stats)
    pairs=json.loads((source/'comparisons.json').read_bytes())
    by_name={k:(at,ident) for k,at,ident in pairs}
    zones=json.loads((ART/'export/prop_kinds.json').read_bytes())['zones']
    comparisons=[]
    for zone in sorted(zones):
        keys=['zone_'+zone+'_'+str(i) for i in range(2)]
        if by_name[keys[0]]!=by_name[keys[1]]:
            raise ValueError('换模前后机位不符 '+zone)
        images=[np.asarray(read_picture(source,k),dtype='i2') for k in keys]
        differences[zone]=int(np.count_nonzero(np.max(abs(images[0]-images[1]),axis=2)>10))
        for k,state in zip(keys,['白模','换模']):
            comparisons.append((k,zone+'   '+by_name[k][1][9:]+'   '+state))
    sheets(source,'zones','同机位    ·    左白模    右换模',comparisons,4,7,480,stats)
    details=[('detail_'+k,label) for k,label in (
        ('poster','坝史馆宣传画'),('bus','游客中心站'),('drill','放映厅'),('dock','祠堂老照片'),
        ('exhibit','第一展厅'),('flat','夜景景片'),('reels','放映机双盘'),('gauge','闸边水尺'),
        ('ring','检修环道剖面'),('tread','弧形踏板'))]
    sheets(source,'details','场景贴图与程序构件',details,2,5,640,stats)
    dome=[('detail_dome%02d'%i, '圆顶    %d°    /    '%(15*i)+('开' if i%2 else '闭')) for i in range(24)]
    sheets(source,'dome','圆顶每十五度与交替开合',dome,4,6,420,stats)
    report = dict(delta=differences, pictures=stats)
    (source/'shotstats.json').write_text(json.dumps(report,indent=1), encoding='utf8')
    identical = [key for key, count in differences.items() if not count]
    if identical:
        raise ValueError(('检查遮挡或重复画面', identical))
    print('MOONWATCH_SHEETS_OK', len(areas), len(states), len(poses), 'min_delta', min(differences.values()))


if __name__ == '__main__':
    cli=ArgumentParser(description=__doc__)
    cli.add_argument('--phase55',choices=('all','paired','legacy'))
    cli.add_argument('--export-root',type=Path,help='可选作者导出路径')
    args=cli.parse_args()
    if args.phase55:
        review=ART.parents[1]/'Build/mw55/views/review55.py'
        spec=importlib.util.spec_from_file_location('moonwatch_review55',review)
        module=importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        module.run(args.export_root or Path(find_unity_project())/'MoonwatchRaidExport',mode=args.phase55)
    elif args.export_root:
        cli.error('--export-root 只适用于 --phase55')
    else:
        main()
