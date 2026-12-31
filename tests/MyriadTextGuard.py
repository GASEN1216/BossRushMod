"""已审双语稿、运行时物品名和效果，保留依赖项目中英文参数与禁用词检查。"""
import json
import os
import re
import sys
from functools import lru_cache
from myriad_audit import ROOT, run, require, DESIGN
from cs_source_util import clean_source

TABLE = DESIGN + '文本总表.md'
WIKI = DESIGN + '百科提纲.md'
ITEMS = 'Integration/Myriad/MyriadItems.cs'
MAP = 'Myriad/MyriadRaidScene.cs'
NEWS = 'Myriad/MyriadNews.cs'
ROSTER = 'Myriad/MyriadRoster.cs'
LINES = 'Myriad/MyriadLines.cs'
ARCH = 'Integration/Archaeologist/ArchaeologistText.cs'
CHAT = 'Integration/Archaeologist/ArchaeologistTalk.cs'
DRUMMER = 'Myriad/MyriadDrummer.cs'
STORY = 'Myriad/MyriadWorld.Story.cs'
CONTRACTS = 'Myriad/MyriadContracts.cs'
QUESTS = 'Integration/NpcQuests/NpcQuestRuntimeModule.cs'
ENTRY = 'Myriad/MyriadEntry.cs'
EXIT = 'Myriad/MyriadWorld.Extraction.cs'
PERSIST = 'Myriad/MyriadPersistence.cs'
RESIDENTS = 'Myriad/MyriadWorld.Residents.cs'
WHOLE = 'Myriad/MyriadWorld.Whole.cs'
CONTENT_REG = 'Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs'
ACTIVE_GEAR = 'Integration/Myriad/MyriadActiveGear.cs'
TOOLS = 'Integration/Myriad/MyriadTools.cs'
SIGNPOST = 'ModMapTravel/ModMapTravelSignpost.cs'
CURTAIN = 'Utilities/Curtains/BossRushCurtainCatalog.cs'
ACHIEVE = 'Achievement/BossRushAchievementManager.cs'
PLOT = DESIGN+'恐怖氛围与多线剧情规划.md'
WIKI_ZH = 'WikiContent/zh/map__myriad_rooms.md'
WIKI_EN = 'WikiContent/en/map__myriad_rooms.md'

# review() 还会读内容规划和画师说明。纯源码签出不导入私有脚本，公开的运行时文案、委托和接线仍逐项检查。
SOURCE_ONLY = os.environ.get('BOSSRUSH_GUARD_SOURCE_ONLY') == '1' and '--release' not in sys.argv
REVIEW_INPUTS = (TABLE, WIKI, DESIGN+'checks/text_check.py', DESIGN+'内容规划.md',
                 'docs/guides/images/myriad-rooms/画师说明.md')
MISSING = [name for name in (*REVIEW_INPUTS, PLOT) if not (ROOT/name).exists()]
PARTIAL = SOURCE_ONLY and bool(MISSING)
HAS_TABLE = not PARTIAL or not any(name in MISSING for name in REVIEW_INPUTS)

SCENES = tuple(path.relative_to(ROOT).as_posix() for path in sorted((ROOT/'Myriad').glob('*.cs')))


@lru_cache(maxsize=160)
def direct_keys(source):
    # MyriadLines 遇到未登记键会抛错。连同条件表达式两支与地图延迟查表一起查，拼接键另作专题校验。
    results = set()
    source = clean_source(source)
    for call, hint in re.findall(r'(?:MyriadLines\.(?:Text|Pair)|CallOutKey|Narrate)\(([^;\n]+?)\)|mapData\.HintKey\s*=\s*([^;]+)', source):
        results.update(re.findall(r'"([A-Za-z0-9_]+\.[A-Za-z0-9._]+)"(?!\s*\+)', call or hint))
    # 交互名登记的第二个参数是总表键，第一个是官方本地化键。
    results.update(re.findall(r'(?:Sign|BindLine|RenameLine)\([^,;\n]+,\s*"([A-Za-z0-9_]+\.[A-Za-z0-9._]+)"(?!\s*\+)', source))
    return results


def check_contracts(text, source, runtime):
    # 这些字符串是带逗号、英文引号的构造参数。逐行按真实委托编号、居民、字段和语言匹配，
    # 不把另一个委托、另一个参数或其他类里出现过相同的文字当成已接入。
    source = clean_source(source)
    fields = ('title', 'desc', 'goal', 'offer', 'wait', 'turn', 'reward')
    rows = re.findall(r'\bnew\s+MyriadCommission\s*\(\s*(\d+)\s*,\s*(\d+)\s*,\s*\d+\s*,\s*[\w.]+\s*,'
                      r'\s*((?:"(?:\\.|[^"\\])*"\s*,?\s*)+)\)', source)
    require(len(rows) == 14, '实际委托数不等于 14')
    for index, (qid, role, values) in enumerate(rows, 1):
        prefix = f'Q{index:02d}'
        # Find/ForFact 都按数组下标取行，因此还要检查声明顺序。
        require(int(qid) == 590399 + index and 0 <= int(role) < 10, f'{prefix} 委托编号、次序或居民索引有误')
        args = json.loads('[' + values + ']')
        require(len(args) == 2*len(fields), f'{prefix} 缺少中英文构造参数')
        require(all(x.strip() for x in args), f'{prefix} 委托中英文不得留空')
        if text is None:
            continue
        owner = text[f'R{int(role)+1:02d}.name'][0]
        for j, field in enumerate(fields):
            key = f'{prefix}.{field}'
            zh, en, note = text[key][:3]
            require(qid in note and owner in note, f'{key} 交付居民或任务号不符 {qid} {owner}')
            require(args[2*j:2*j+2] == [zh, en], f'{key} 委托文案、字段或语种错位')
    code = re.sub(r'\s+', '', source)
    for field in fields:
        for lang in ('Zh', 'En'):
            member = field.title()+lang
            require(f'{member}={field}{lang};' in code, f'委托字段 {member} 接错构造参数')
    for lang in ('Zh', 'En'):
        for ui, field in [('Name','Title'), ('Goal','Goal'), ('Accept','Offer'), ('Finish','Turn')]:
            require(f'{ui}{lang}=row.{field}{lang},' in code, f'{ui}{lang} 未接到委托目录')
        require(f'Body{lang}=row.Desc{lang}+"\\n\\n"+row.Reward{lang},' in code,
                f'委托详情 {lang} 缺介绍或报酬')
    host = re.sub(r'\s+', '', clean_source(runtime))
    for name in ('Later', 'NotYet'):
        require(f'string{name}(intchain){{vartask=CurrentMyriad(chain);if(task!=null)returnL10n.T(task.WaitZh,task.WaitEn);' in host,
                f'万间委托 {name} 漏接等待对白')
    for action in ('Accept','Finish'):
        require(f'message=L10n.T(q.{action}Zh,q.{action}En);' in host, f'万间委托 {action} 漏接反馈')


def dynamic_keys():
    keys = {'ACT.' + k for k in ('well','up','down','go','out','rail','book','shrine','mat','closet','back','chair','stand')}
    keys.update(f'MB{i:02d}.{f}' for i in range(1, 15) for f in ('title','goal'))
    keys.update(f'B{i:02d}.{f}' for i in range(1, 13) for f in ('name','sign','note'))
    keys.add('B01.note2')
    keys.update(f'D0{i}.{f}' for i in range(1, 5) for f in ('name','ear','shift','after'))
    keys.update(f'E.{i:02d}' for i in range(1, 42))
    keys.update(f'W.{i:02d}' for i in range(1, 25))
    keys.update(f'TOUCH.{i:02d}' for i in (2,3,4,5,6,7,8,9,10,12))
    keys.update(f'CHAT0{i}.{n}{c}' for i in range(1, 7) for n in (1,2,3) for c in 'ab')
    keys.update(f'P0{i}.action' for i in range(1, 9))
    keys.update(f'R{i:02d}.{f}' for i in range(1, 11) for f in ('name','hello','idle','after1','after2','landlord','whole'))
    keys.update(f'R{i:02d}.{f}' for i in range(1, 10) for f in ('menu','ask','ok','fail'))
    keys.update('R07.' + f for f in ('sun','gear','court'))
    keys.update(('R10.free', 'R10.know'))
    keys.update(f'N{i:02d}.{f}' for i in range(1, 17) for f in ('title','body'))
    keys.update('S.' + f for f in ('plaque','debt','wall','ink','wheel','mirror'))
    keys.update(f'ST.{i:02d}{c}' for i in range(1, 15) for c in 'ab')
    keys.update(f'F.0{i}' for i in range(1, 7))
    return keys


DYNAMIC_KEYS = dynamic_keys()


def check_plot(files, pairs):
    # §7 是终稿。导出代码和主表同时误改时也应报错。
    approved = files[PLOT].split('## 7. 全量',1)[1].split('## 8. 工程',1)[0]
    final = set()
    for row in approved.splitlines():
        if not row.startswith('| '):
            continue
        cells = [part.strip() for part in row.strip('|').split('|')]
        if len(cells)==5 and cells[1].startswith(chr(96)):
            cells = cells[1:]
        if not cells[0].startswith(chr(96)):
            continue
        name = cells[0].split(chr(96))[1]
        if name.startswith('WikiContent'):
            require(cells[1] in files[WIKI_ZH] and cells[2] in files[WIKI_EN], '百科尾段偏离终稿')
            continue
        if re.fullmatch('R[01][0-9]',name):
            name += '.landlord'
        require(name not in final and pairs.get(name)==tuple(c.replace('<br>','\n') for c in cells[1:3]),
                '异象与分支偏离终稿 '+name)
        final.add(name)
    require(len(final) == 119, '剧情终稿应为 119 对')


def inspect(files):
    text = None
    if HAS_TABLE:
        from text_check import review
        text, sections, pages = review(files[TABLE],files[WIKI])
        require(len(text) == 1181 and len(sections) == 13, '双语主表条数或分节变动')
    # 对照审核表验证生成的运行时双语。逐对比较能抓出语种错位、漏译和变体串行。
    pairs = {}
    for key, body in re.findall(r'case "([A-Za-z0-9._]+)": return new\[\] \{ (.+) \};', clean_source(files[LINES])):
        require(key not in pairs, '双语文案键重复 '+key)
        pair = tuple(json.loads('[' + body + ']'))
        require(len(pair)==2 and all(isinstance(x,str) and x.strip() for x in pair), '双语文案缺失 '+key)
        if text is not None:
            require(key in text, '双语文案键未审 '+key)
            require(pair == tuple(x.replace('<br>', '\n') for x in text[key][:2]), '运行时双语偏离审校表 '+key)
        pairs[key] = pair
    scene_sources = '\n'.join(clean_source(files[path]) for path in SCENES if path != LINES)
    for path in SCENES:
        missing = direct_keys(files[path]) - pairs.keys()
        require(not missing, f'{path} 引用未导出双语键 {sorted(missing)}')
    dead = sorted(k for k in pairs if k not in DYNAMIC_KEYS and f'"{k}"' not in scene_sources)
    require(not dead, f'MyriadLines 存在零引用死键 {dead}')
    if PLOT in files:
        check_plot(files, pairs)
    approved = text if text is not None else pairs
    calls = {key for key in approved if key.startswith('CALL.')}
    require(len(calls) == 13, '交战短句应有 13 组')
    required = calls | {f'ST.{i:02d}{face}' for i in range(1, 15) for face in 'ab'}
    required.update(f'B{i:02d}.{part}' for i in range(2, 13) for part in ('call', 'hurt'))
    required.update(('TOUCH.11', 'ACT.jar', 'B06.echo'))
    keeper_calls = ('open','pushCall','guestCall','floorCall','swingCall','half','fall','lost','hit','down','rest')
    keeper_keys = {f'B01.{k}' for k in keeper_calls} | {'B01.grab'}
    required.update(keeper_keys)
    required.update(('M3.fake_cd_a','M4C.carve_warn','N16.body'))
    if text is not None:
        required.update(k for k in text if k.startswith(('M1.','M2.','M3.','M4.','M4B.','M4C.','N15.','N16.')) or k.endswith(('.landlord','.whole')))
    require(sum(k.startswith(('M1.','M2.','M3.','M4.','M4B.','M4C.')) for k in pairs)==93, '新增异象与分支文案必须完整')
    require(required <= pairs.keys(), '缺失现场、交互或交战文案 '+str(sorted(required - pairs.keys())))
    drummer = clean_source(files[DRUMMER])
    for key in keeper_calls:
        require(f'CallOutKey("B01.{key}")' in drummer, '掌鼓人未走导出文案键 B01.'+key)
    require('MyriadLines.Text("B01.grab")' in drummer, '抢鼓槌提示未走导出文案键 B01.grab')
    story = clean_source(files[STORY])
    require('MyriadLines.Pair("N14.last")' in story, '结局笔记漏接 N14.last')
    require('d.Rested && (now & 8192) != 0' in story and 'paid == signed' in story, 'N02 笔记页未按当前 Rested 同步')
    check_contracts(text, files[CONTRACTS], files[QUESTS])
    entry = clean_source(files[ENTRY])
    require('SetSurprise(banish, true)' in entry and 'SpawnHuang(' in entry and 'ClearDoppel()' in entry,
            '基地黄先生惊喜开关或假你清理缺失')
    for key in ('M1.huang_was_c0', 'M1.huang_was_c1', 'M1.huang_keep_off', 'M4C.huang_base'):
        require(f'"{key}"' in entry, '基地黄先生分支文案缺失 ' + key)
    require('"M4B.mercy_noplate"' in clean_source(files[WHOLE]), '掌鼓人无牌收手告别句缺失')
    require('if (MyriadRaidScene.Enabled) MyriadRaidScene.InjectLocalization();' in clean_source(files[CONTENT_REG]),
            '切语言漏挂 MyriadRaidScene.InjectLocalization')
    exit_code = clean_source(files[EXIT])
    require('LoopTeleport(here)' in exit_code and 'fakeExitId' in exit_code, '假出口轮回传送缺失')
    persist = clean_source(files[PERSIST])
    require('internal bool SetSurprise(' in persist and 'internal bool Haunted' in persist, '惊喜开关持久化缺失')
    residents = clean_source(files[RESIDENTS])
    require('MyriadSurpriseToggle' in residents and 'SetSurprise(banish, !early)' in residents and 'M1.huang_late_early' in residents and
            'if (banish) DisposeNight();' in residents and 'else InitNight();' in residents, '戏台黄先生惊喜开关缺失')
    for key in ('M1.stage_off', 'M1.stage_on'):
        require(f'"{key}"' in residents, '戏台非 A 线惊喜切换提示缺失 ' + key)
    source = clean_source(files[ITEMS])
    require('BossRush_Myriad_Return' not in clean_source(files[MAP]), '临时返回键重新接线')
    if text is not None:
        for key in ('M.name','M.enter'):
            zh,en = text[key][:2]
            require(f'L10n.T("{zh}", "{en}")' in clean_source(files[MAP]), '入口不同 '+key)
        check_copy(files, text, source)
    names={'POST.'+key: 'MyriadPost.'+key for key in
           'Guard Artisan Ranger Watchman Marksman Puppet Mover Pusher Drummer Escort'.split()}
    for i,key in enumerate('Drum Mirror Shadow Drawers Beam Gates NightWatch Lanterns Abacus BackGunner InkLine Strings'.split(),1):
        names[f'B{i:02}.name']='MyriadChief.'+key
    # 角色和物品都使用 BossRush_Myriad_ 前缀。入图名册注入时不能覆盖原有的物品名称。
    item_keys=re.findall(r'new Definition\(BossRushItemIds\.\w+,\s*"([^"]+)"',source)
    require(len(set(item_keys)) == len(item_keys) == 24, '物品本地化键缺失或重复')
    overlap=set(item_keys) & {member.rsplit('.',1)[1] for member in names.values()}
    require(not overlap, '入图时角色名覆盖物品名 '+str(sorted(overlap)))
    roster=clean_source(files[ROSTER])
    for key,member in names.items():
        if text is None:
            require(f'case {member}: return L10n.T(' in roster, '岗位或头目名未接入 '+key)
            continue
        zh,en=text[key][:2]
        require(f'case {member}: return L10n.T("{zh}", "{en}");' in roster,'岗位或头目名不匹配 '+key)
    chat=clean_source(files[CHAT])
    require('story.Hidden == 7' in chat and 'ArchaeologistText.MyriadSurvey' in chat,
            '考古学家须在三张手记齐全后回答')
    if PARTIAL:
        return f'{len(pairs)} 组运行时双语与调用键、14 项委托接线、24 件物品键', MISSING
    return f'{len(text)} 组中英、{len(pairs)} 组运行时文案与 {sum(pages.values())} 条百科提纲，14 项委托 98 组双语与交付居民，24 件装备、配方和随身物', []


def check_copy(files, text, source):
    for n in range(500555,500579):
        for lang in (0,1):
            lines = [text[f'I{n}.{field}'][lang] for field in ['name','desc','effect','source']
                     if f'I{n}.{field}' in text]
            def string(value):
                return '"' + value.replace('"', '\\"') + '"'
            require(string(lines[0]) in source and string('\\n'.join(lines[1:])) in source, f'{n} 物品文案漏接或与送审版不同')
    hooks={NEWS:['M.awen'] + [f'NW.{i:02}' for i in range(1,6)] +
           [f'NEWS{i:02}.{part}' for i in range(1,7) for part in ('title','body')],
           ARCH:['AR.seen','AR.more','AR.reply'],
           ACTIVE_GEAR:['I500564.use','I500564.fail','I500570.use','I500570.fail'],
           TOOLS:['I500558.use','I500559.use','I500560.use'],
           SIGNPOST:['M.post','M.fix']}
    for path,keys in hooks.items():
        code=clean_source(files[path])
        for key in keys:
            zh,en=text[key][:2]
            ezh = zh.replace('"', '\\"')
            een = en.replace('"', '\\"')
            require(f'("{ezh}", "{een}")' in code,'硬编码双语不匹配 '+key)
    bare_hooks={CURTAIN:['C.go','C.subgo','C.home','C.subhome','C.down','C.subdown'],
                ACHIEVE:[f'ACH{i:02d}.{part}' for i in range(1,7) for part in ('title','goal')]}
    for path,keys in bare_hooks.items():
        code=clean_source(files[path])
        for key in keys:
            zh,en=text[key][:2]
            ezh = zh.replace('"', '\\"')
            een = en.replace('"', '\\"')
            require(f'"{ezh}", "{een}"' in code,'硬编码双语不匹配 '+key)


if __name__ == '__main__':
    files = (TABLE,WIKI,ITEMS,MAP,NEWS,ARCH,CHAT,ROSTER,LINES,DRUMMER,STORY,CONTRACTS,QUESTS,ENTRY,EXIT,PERSIST,RESIDENTS,WHOLE,CONTENT_REG,ACTIVE_GEAR,TOOLS,SIGNPOST,CURTAIN,ACHIEVE,PLOT,WIKI_ZH,WIKI_EN,*SCENES)
    probes = [
        (DRUMMER,'CallOutKey("B01.open")','CallOutKey(Story.EndingMask==0 ? "B01.open" : "B01.nosuch")'),
        ('Myriad/MyriadWorld.Items.cs','mapData.HintKey = "MAP.seam"','mapData.HintKey = "MAP.seem"'),
        (WHOLE,'MyriadLines.Pair("M4B.mercy_2")','MyriadLines.Pair("M4B.mercy_22")'),
        (WHOLE,'"M4B.mercy_noplate"','"M4B.mercy_yes"'),
        (CONTENT_REG,'if (MyriadRaidScene.Enabled) MyriadRaidScene.InjectLocalization();',''),
        (ENTRY,'"M1.huang_was_c0"','"M1.huang_late_c0"'),
        (ENTRY,'"M4C.huang_base"','"M4C.huang_show"'),
        (STORY,'bool paid = d.Rested && (now & 8192) != 0;','bool paid = (now & 8192) != 0;'),
        (STORY,'paid == signed','true'),
        (RESIDENTS,'"M1.stage_off"','"M1.huang_off"'),
        (LINES,'default: throw new System.ArgumentException(key);','case "M.name": return new[] { "万间", "The Myriad" };\n                default: throw new System.ArgumentException(key);'),
        (EXIT,'Narrate("EX01.loop")','Narrate("EX01.loops")'),
        ('Myriad/MyriadWorld.Guide.cs','BindLine("Cage", "Q05.carry"','BindLine("Cage", "Q05.lift"'),
        ('Myriad/MyriadWorld.Chai.cs','Sign(MyriadChaiAssist.Help, "R10.help")','Sign(MyriadChaiAssist.Help, "R10.lift")'),
        (RESIDENTS,'else InitNight();',''),
        (RESIDENTS,'SetSurprise(banish, !early)','SetSurprise(banish, true)'),
        (LINES,'case "M3.fake_cd_a"','case "M3.fake_cd_z"'),
        (LINES,'case "M4C.carve_warn"', '// missing'), (LINES,'case "N16.body"', '// missing'),
        (LINES,'case "B06.echo"', '// missing'), (LINES,'case "CALL.alarm"', '// missing'),
        (LINES,'case "ST.02a"', 'case "ST.02b"'),
        (LINES,'case "ACT.jar"', 'case "ACT.dismissed"'),
        (STORY,'MyriadLines.Pair("N14.last")','MyriadLines.Pair("N14.body")'),
        (DRUMMER,'CallOutKey("B01.down")','CallOutKey("B01.open")'),
        (CONTRACTS,'590400, 5, 1500','590401, 5, 1500'),
        (CONTRACTS,'WaitEn = waitEn;','WaitEn = offerEn;'),
        (CONTRACTS,'FinishZh = row.TurnZh','FinishZh = row.WaitZh'),
        (CONTRACTS,'+ row.RewardEn','+ row.RewardZh'),
        (QUESTS,'L10n.T(task.WaitZh, task.WaitEn)','L10n.T(task.TurnZh, task.TurnEn)'),
        (QUESTS,'message = L10n.T(q.AcceptZh, q.AcceptEn);','message = L10n.T(q.FinishZh, q.FinishEn);'),
        (EXIT,'LoopTeleport(here)','Depart(1)'),
        (ENTRY,'SetSurprise(banish, true)','ApplyNoop()'),
        (ITEMS,'"InkLineTool"','"InkLine"'), (ITEMS,'"DrawerKey"','"DrumToken"'),
        (CHAT,'story.Hidden == 7','story.Hidden == 1'),
        (LINES,'"Climb out"','""'), (CONTRACTS,'590400, 5, 1500','590400, 10, 1500')]
    if PARTIAL:
        files = tuple(name for name in files if name not in MISSING)
    if PLOT in files:
        probes.append((PLOT,'一指宽。里头没开灯','两指宽。里头没开灯'))
    if HAS_TABLE:
        probes.extend([
        (LINES,'"Climb out"', '"Hide in the jar"'), (LINES,'四面开窗', '两面关窗'),
        (CONTRACTS,'夜里它要是自己响了一声','夜里它会自己响'),
        (CONTRACTS,'590400, 5, 1500','590400, 2, 1500'),
        (CONTRACTS,'"一直往东", "Due East"','"就差一把火", "A Spark Away"'),
        (CONTRACTS,'keep going east until','keep going west until'),
        (CONTRACTS,'Lamp Oil and cash','Lamp Oil'),
        (TABLE,'| 轮到我了 | My Beat |','| 轮到我了 | |'), (TABLE,'{0} s to go','{1} s to go'),
        (TABLE,'Half an Ink Stick','Half an Ink Stick✓'),(TABLE,'| 西瓦 | West Tiles','| 西瓦 | TODO'),
        (TABLE,'| 西瓦 | West Tiles','| 读条 | West Tiles'),(ITEMS,'Round Again','Round Gone'),
        (ROSTER,'The Puppeteer','The Puppet'),(ROSTER,'Window Gunner','Window Hunter'),
        (NEWS,'Someone Calls Inside the Wall','Drumming in the Floor'),
        (ACTIVE_GEAR,'Swap places','Trade places'),
        (TOOLS,'Drink tea','Sip tea'),
        (SIGNPOST,'Nail up the sign','Post the sign'),
        (CURTAIN,'Door After Door!','Doors Forever!'),
        (ACHIEVE,'Reach any ending in The Myriad.','Reach any ending in the Myriad.')])
    run('MyriadTextGuard', files, inspect, probes)
    if PARTIAL:
        print('MyriadTextGuard: PARTIAL 缺少私有审核材料', ', '.join(MISSING))
        sys.exit(2)
