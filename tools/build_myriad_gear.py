"""从 ArtSource/Myriad/Gear 的网格烘焙万间穿戴包。Surface 单独交给场景作者更新。
python -B -X utf8 tools/myriad_gear.py
python -B -X utf8 tools/build_myriad_gear.py --bake
python -B -X utf8 tools/build_myriad_gear.py
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
from pathlib import Path

import UnityPy
from unity_project_path import find_unity_editor,find_unity_project
from item_bundle_inventory import inspect_prefab_roots


ROOT=Path(__file__).resolve().parents[1]
WORK=ROOT/'Build/MyriadGear'
GEAR=ROOT/'ArtSource/Myriad/Gear'
PACK='Assets/Myriad/myriad_gear'
LIB='Assets/Myriad/myriad_surface'


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def audit(path):
    spec=json.loads((GEAR/'catalog.json').read_bytes())
    models=[]
    for row in spec:
        name=row['name']
        assert sha(GEAR/(name+'.geom'))==row['sha256'],name
        models.append('Myriad'+name+('_Helmet' if name=='StuddedHelm' else '')+'_Model')
    env=UnityPy.load(str(path))
    rec=dict(sha256=sha(path),**inspect_prefab_roots(env))
    assert not rec['items'] and sorted(models)==sorted(rec['models']),rec
    print('MYRIAD_GEAR_MODELS',len(models),rec['sha256'])
    (WORK/'inventory.json').write_text(json.dumps(rec,indent=2)+'\n',encoding='utf8')
    return rec


def bake():
    project=Path(find_unity_project())
    unity=Path(find_unity_editor())
    palette=ROOT/'Build/MyriadA04/input'
    assert palette.is_dir() and (project/'Assets/Editor/MyriadBuilder.cs').is_file()
    lock=ROOT/'Build/unity.lock'
    lock.mkdir()
    try:
        (lock/'owner.txt').write_text('Myriad Gear',encoding='utf8')
        processes=subprocess.check_output(['tasklist','/fi','imagename eq Unity.exe','/fo','csv','/nh'])
        if b'unity.exe' in processes.lower():
            raise RuntimeError('Unity already in use')
        shutil.copy2(ROOT/'ArtSource/Myriad/Editor/MyriadGearBuilder.cs.txt',project/'Assets/Editor/MyriadGearBuilder.cs')
        log=WORK/'unity-gear.log'
        args=[str(unity),'-batchmode','-nographics','-projectPath',str(project),'-buildTarget','StandaloneWindows64',
              '-executeMethod','BossRush.MyriadGearBuilder.BakeAndExit','-logFile',str(log)]
        code=subprocess.call(args,env=dict(os.environ,MYRIAD_INPUT=str(palette),MYRIAD_GEAR_INPUT=str(GEAR)))
        messages=log.read_text(encoding='utf8',errors='replace')
        for ln in messages.splitlines():
            if 'MYRIAD_GEAR_' in ln or 'error CS' in ln:print(ln)
        assert code==0 and 'MYRIAD_GEAR_PASS' in messages,log
        out=project/'MyriadExport/Gear'
        package=out/'myriad_gear'
        audit(package)
        print('SHARED_SURFACE',sha(out/'myriad_surface'),'EXISTING',sha(ROOT/LIB))
        shutil.copy2(package,ROOT/PACK)
    finally:
        (lock/'owner.txt').unlink(missing_ok=True)
        lock.rmdir()


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--bake',action='store_true')
    args=parser.parse_args()
    WORK.mkdir(parents=True,exist_ok=True)
    if args.bake:
        bake()
    else:
        rec=audit(ROOT/PACK)
        assert json.loads((ROOT/'tools/item_bundle_inventory.json').read_bytes())['bundles'][PACK]==rec
        print('MYRIAD_GEAR_INVENTORY_PASS')
