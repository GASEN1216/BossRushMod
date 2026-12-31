"""万间头目和守卫的穿戴：专用模型建了就要真穿上。只钉接线，合不合身要进隔离游戏里看。

2026-12-31 前有 8 件头目外观打进了包却没有一处挂上去（MY-046），这里逐件核对：包里每件都有人用，头目用的每件包里都有。
"""
import json
import re
from pathlib import Path
from cs_source_util import clean_source
from myriad_audit import require, run

LOOK='Myriad/MyriadChiefLook.cs'
POSTS='Myriad/MyriadPostLook.cs'
ROSTER='Myriad/MyriadRoster.cs'
WHOLE='Myriad/MyriadWorld.WholeFight.cs'
MODELS='Integration/Myriad/MyriadEquipmentModels.cs'
MOVES='Myriad/MyriadAnimation.cs'
TUNING='Myriad/MyriadCombatTuning.cs'
FILES=[LOOK,POSTS,ROSTER,WHOLE,MODELS,MOVES,TUNING]
SOURCE=Path(__file__).resolve().parents[1]/'ArtSource/Myriad/Gear/catalog.json'
# 作者源不进公开仓库，干净签出时只查代码两头是否对得上。
CATALOG=[row['name'] for row in json.loads(SOURCE.read_bytes())] if SOURCE.is_file() else None


def inspect(files):
    code={k:re.sub(r'\s+','',clean_source(v)) for k,v in files.items()}
    look,posts,models=code[LOOK],code[POSTS],code[MODELS]
    require('slot.Post<=MyriadPost.Pusher?MyriadPostLook.Apply(actor,slot.Post):MyriadChiefLook.Apply(actor,slot)' in code[ROSTER],
            '刷怪时岗位和头目都要换装')
    require('if(!enemy)MyriadChiefLook.Apply(actor,slot);' in code[WHOLE],'联手的掌鼓人也要穿那身衣服')

    chiefs=re.search(r'enumMyriadChief\{None,([^}]*)\}',code[TUNING]).group(1).split(',')
    kit=look[look.index('privatestaticPiece[]Kit('):]
    missing=[c for c in chiefs if 'caseMyriadChief.'+c+':returnnew[]' not in kit]
    require(not missing,'这些头目没有行头 '+str(missing))
    listed=set(re.findall(r'"([A-Za-z_]+)"',models[models.index('VerifyRaidModels()'):models.index('if(!gear.Contains(')]))
    require(CATALOG is None or {n.replace('_Helmet','') for n in listed}==set(CATALOG),'进图核对的名单和建模目录不一致 '+
            str(sorted({n.replace('_Helmet','') for n in listed}^set(CATALOG or []))))
    worn=set(re.findall(r'newPiece\("([A-Za-z_]+)"',kit))
    require(worn<=listed,'头目穿的件包里没有 '+str(sorted(worn-listed)))
    # BackRack 自带一支绕梁；其余没人用的件就是白做。
    used=worn|set(re.findall(r'Add\(actor,[^;]*?"([A-Za-z]+)"',posts))|set(re.findall(r'Tool\(ref\w+,"([A-Za-z]+)"',code[MOVES]))
    used|={n.replace('Myriad','',1) for n in re.findall(r'return"(Myriad[A-Za-z_]+)"',models)}
    require(listed<=used,'模型打了包却没人穿 '+str(sorted(listed-used)))

    apply=look[look.index('internalstaticboolApply('):look.index('privatestaticTransformSocket(')]
    order=[apply.find(t) for t in ('BestiaryAppearance.ApplyFace(','Brows(','MyriadPostLook.Strip(actor);','MyriadPostLook.Add(actor,')]
    require(min(order)>=0 and order==sorted(order),'先换脸、再收官方装备、最后挂衣帽')
    require('finally{model.SyncHiddenToMainCharacter();}' in apply,'换完要按主角视野重算显隐')
    strip=posts[posts.index('internalstaticvoidStrip('):posts.index('internalstaticvoidWear(')]
    require(all('BestiaryProps.HideOfficial(actor,'+s+');' in strip for s in ('Chest','Back','Head','Face')) and
            'headsetHash' in strip and 'Unplug' not in strip and 'EnemyOutfitKit' not in look+strip,
            '只关官方装备的模型，不能把物品摘下来，护甲和掉落要不变')
    require('if(mallet)ShortenGrip();' in models and 'newVector3(0,0,-.26f)' in models,'定音槌要握在柄中段，否则垂手时戳进地面')
    return f'头目 {len(chiefs)} 位、随身件 {len(worn)} 种、包内 {len(listed)} 件',[]


if __name__=='__main__':
    run('MyriadWardrobe',FILES,inspect,[
        (ROSTER,': MyriadChiefLook.Apply(actor,slot)',': true'),
        (WHOLE,'if (!enemy) MyriadChiefLook.Apply(actor,slot);',''),
        (LOOK,'case MyriadChief.Beam: return new[]','case MyriadChief.None: return new[]'),
        (LOOK,'new Piece("MirrorMask", At.Face, -.01f, 0, -.03f),',''),
        (LOOK,'new Piece("OperaHat", At.Head)','new Piece("TopHat", At.Head)'),
        (MODELS,'"Abacus", "HexLantern"','"HexLantern"'),
        (LOOK,'MyriadPostLook.Strip(actor);',''),
        (LOOK,'finally { model.SyncHiddenToMainCharacter(); }','finally { }'),
        (POSTS,'BestiaryProps.HideOfficial(actor, Back);',''),
        (MODELS,'if (mallet) ShortenGrip();','')])
