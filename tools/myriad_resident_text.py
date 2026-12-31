"""从已审文本总表导出住客、阅读和门房簿。运行时不读设计文档。"""
from pathlib import Path
import argparse
import json
import re

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'docs/design/myriad-rooms/文本总表.md'
OUT = ROOT / 'Myriad/MyriadLines.cs'
KEEP = re.compile(r'(M[1234][BC]?\.|R\d\d\.|N\d\d\.|S\.|M\.|D0[1-4]\.|UI\.|MAP\.|E\.|F\.|L\.|BOOK\.|MB\d\d|W\.|MOD\.|TOUCH\.|CHAT0[1-6]\.|ST\.|ACT\.|HAUNT\.|CROSS\.|EXIT\.|EX0[1-6]\.|P0[1-8]\.(?:action|fail|info)$|Q05\.(?:carry|release)$|I500578\.name$|CALL\.|B\d\d\.(?:name|sign|note2?|call|hurt|echo|empty)$|B01\.(?:open|again|pushCall|guestCall|floorCall|swingCall|half|fall|lost|grab|hit|down|rest)$)')
SKIP = {
    'M.name', 'M.seal', 'M.tag', 'M.door', 'M.enter', 'M.pick', 'M.prints', 'M.awen',
    'M.post', 'M.fix', 'M.fixed', 'M.fast', 'M.free', 'M.return',
    'L.rig', 'L.reverse', 'L.corners', 'L.cell', 'L.pass', 'L.lamp',
    'MAP.you', 'MAP.legend', 'MAP.max', 'MAP.locked', 'MAP.hold', 'MAP.mark', 'MAP.ink',
    'ACT.chalk', 'ACT.scope', 'ACT.post', 'ACT.leave', 'ACT.left', 'ACT.loot', 'ACT.gear',
    'ACT.sun', 'ACT.open', 'ACT.joined', 'ACT.used', 'ACT.same', 'ACT.sn', 'ACT.ss', 'ACT.sw', 'ACT.se',
    'P02.info', 'P03.info', 'P05.info', 'P06.info', 'P07.info', 'P08.info',
    'EX01.name', 'EX01.action', 'EX01.info', 'EX02.name', 'EX02.action', 'EX02.info', 'EX02.shut',
    'EX03.name', 'EX03.action', 'EX03.info', 'EX04.name', 'EX04.info',
    'EX05.name', 'EX05.info', 'EX06.name', 'EX06.action', 'EX06.info',
    'EXIT.live', 'EXIT.shut', 'EXIT.stop',
    'S.name', 'S.secret', 'S.read', 'S.copy', 'S.turn', 'S.owed',
    'UI.talk', 'UI.job', 'UI.yes', 'UI.bye', 'UI.pick', 'UI.choose',
    'UI.ask', 'UI.account', 'UI.gone', 'UI.confirm', 'UI.back', 'UI.paid',
    'R02.info', 'R03.same', 'R06.choose', 'R06.dark', 'R07.again', 'R08.info', 'R09.info',
    'MOD.lit', 'BOOK.name', 'BOOK.stamp', 'BOOK.give', 'CROSS.witch',
}


def export():
    rows = {}
    for line in SOURCE.read_text(encoding='utf-8-sig').splitlines():
        if not line.startswith('| '):
            continue
        cells = [part.strip().replace('<br>', '\n') for part in line.strip('|').split('|')]
        key = cells[0]
        if not KEEP.match(key) or key in SKIP:
            continue
        if key in rows or len(cells) != 4:
            raise ValueError((line, cells))
        rows[key] = cells[1:3]
    quote = lambda s: json.dumps(s, ensure_ascii=False)
    assert all(f'R{i:02d}.menu' in rows for i in range(1, 11))
    assert all(f'N{i:02d}.body' in rows for i in range(1, 17))
    assert all(f'B{i:02d}.{field}' in rows for i in range(1,13) for field in ('name','sign','note')) and 'B01.note2' in rows
    assert all(f'ST.{i:02d}{face}' in rows for i in range(1, 15) for face in 'ab') and 'ACT.jar' in rows
    assert all(f'B{i:02d}.{field}' in rows for i in range(2, 13) for field in ('call','hurt')) and 'B06.echo' in rows
    assert all(f'B01.{field}' in rows for field in ('open','pushCall','guestCall','floorCall','swingCall','half','fall','lost','grab','hit','down','rest'))
    assert sum(key.startswith('CALL.') for key in rows) == 13
    lines = [
        '// 来源 docs/design/myriad-rooms/文本总表.md，运行 tools/myriad_resident_text.py 更新。',
        'namespace BossRush', '{', '    internal static class MyriadLines', '    {',
        '        internal static string Text(string key)',
        '        {', '            var line = Pair(key);',
        '            return L10n.T(line[0], line[1]);', '        }', '',
        '        internal static string[] Pair(string key)', '        {',
        '            switch (key)', '            {']
    for key, (zh, en) in rows.items():
        lines.append('                case %s: return new[] { %s, %s };' % (quote(key), quote(zh), quote(en)))
    lines += ['                default: throw new System.ArgumentException(key);',
              '            }', '        }', '    }', '}', '']
    return '\n'.join(lines)


if __name__ == '__main__':
    cli = argparse.ArgumentParser()
    cli.add_argument('--check', action='store_true')
    source = export()
    if cli.parse_args().check:
        assert OUT.read_text(encoding='utf-8-sig') == source, '住客文本与审校表不一致'
    else:
        OUT.write_bytes(source.encode('utf-8'))
    print('MyriadLines', source.count('case '), 'bilingual lines')
