"""委托回话的执行回归：真的回话排队、共享对话管理器与断句，宿主界面和协程用确定性替身。"""
from pathlib import Path
import json
import os
import re
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / 'Build' / 'runtime-regressions' / 'QuestReplies'
sys.path.insert(0, str(ROOT / 'tests'))
from cs_source_util import clean_source  # noqa: E402

TEXT = re.compile(r'"((?:\\.|[^"\\])*)"')


def source(name):
    return clean_source((ROOT / name).read_text(encoding='utf-8-sig'))


def strings(code):
    return [json.loads('"' + value + '"') for value in TEXT.findall(code)]


def rows(code, head, first, count):
    """每个 head 起到下一个 head 止是一条委托，取其中第 first 个起的 count 个字符串。"""
    starts = [m.start() for m in re.finditer(head, code)]
    assert starts, head
    for at, end in zip(starts, starts[1:] + [len(code)]):
        found = strings(code[at:end])
        assert len(found) >= first + count, (head, found[:2])
        yield from found[first:first + count]


def block(code, name):
    body = code.split(name + ' =', 1)[1]
    return strings(body[:body.index('};')])


def lines():
    catalog = source('Integration/NpcQuests/NpcQuestCatalog.cs').split('private static NpcQuestDef[] BuildQuests()', 1)[1]
    yield from rows(catalog.split('private static int[] Submit(params', 1)[0], r'\bAdd\(list, ', 4, 4)
    yield from rows(source('Moonwatch/MoonwatchContracts.cs'), r'\bSide\(entries, \d+,', 6, 4)
    myriad = source('Myriad/MyriadContracts.cs')
    yield from rows(myriad, r'new MyriadCommission\(\d+,', 6, 2)
    yield from rows(myriad, r'new MyriadCommission\(\d+,', 10, 2)
    storm = source('Integration/StormStory/StormStoryText.cs')
    yield from block(storm, 'QuestAccepts')
    yield from block(storm, 'QuestFinishes')
    island = source('SkyIsland/SkyIslandOfficialQuestTable.cs').split('internal static string Reply(', 1)[1]
    yield from strings(island[:island.index('default: return null;')])
    digger = source('Integration/Archaeologist/ArchaeologistText.cs')
    yield from block(digger, 'QuestAccepted')
    yield from block(digger, 'QuestDone')


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    text = OUT / 'lines.txt'
    text.write_text('\n'.join(line.replace('\n', ' ') for line in lines()), encoding='utf-8')
    override = os.environ.get('QUEST_REPLIES_SOURCE')  # 反向验证用：换一份改坏的副本，不动工作区
    target = OUT / ('probe-' + Path(override).stem if override else 'bin')
    build = subprocess.run(['dotnet', 'build', str(HERE / 'Regression.csproj'), '--configuration', 'Release', '--nologo',
                            '--output', str(target), '-p:BaseIntermediateOutputPath=' + str(target) + '-obj/',
                            *(['-p:RepliesSource=' + override] if override else [])], cwd=ROOT)
    if build.returncode:
        return build.returncode
    return subprocess.run(['dotnet', str(target / 'QuestReplies.dll'), str(text)], cwd=ROOT).returncode


if __name__ == '__main__':
    raise SystemExit(main())
