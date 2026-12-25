"""百兽厅展品照的是图鉴哪一版样子：采集时给每只的外观记一份摘要，图鉴改了外观就对不上。

  python -X utf8 tools/beast_hall_looks.py        列出要重采的（退出码 1 = 有）
  重采：python -X utf8 docs/design/beast-hall/live/capture.py，再 python -X utf8 tools/beast_hall_pack.py --layout

采集把摘要写进 ArtSource/BeastHall/exhibits/looks.json，打包时抄到 tools/beast_hall_looks.json（进仓库），
tests/BeastHollowGuard.py 拿后者和 Assets/Data/Bestiary.json 的现值比。
每只两个摘要：外观字段；它用到的 Mod 模型文件。模型不进公开仓库，本机没有那几个文件时第二个跳过。
"""
import hashlib, json, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RECORD = ROOT / 'tools/beast_hall_looks.json'
CAPTURED = ROOT / 'ArtSource/BeastHall/exhibits/looks.json'
# 只看样子的字段。数值、招式、词条、名字改了不用重采；拟态怪不戴头盔，所以槽位只看是不是拟态怪。
FIELDS = ('bases', 'body', 'face', 'fur', 'outfit', 'props', 'tint', 'weapon', 'scale')


def fields(row):
    look = {k: row[k] for k in FIELDS if row.get(k) not in (None, [], {})}
    look['mimic'] = row.get('slot') == 'mimic'
    return hashlib.sha1(json.dumps(look, sort_keys=True, ensure_ascii=False, separators=(',', ':')).encode('utf-8')).hexdigest()[:12]


def models(row, root):
    """用到的模型文件的摘要；有一件不在本机就返回 None。"""
    folders = [row['id']] if row.get('body') else []
    files = []
    for p in row.get('props') or []:
        source = p.get('src', 'tripo')
        if source == 'tripo': folders.append('prop_' + p['model'])
        elif source == 'body': folders.append(p['model'])
        elif source == 'collectible': files.append(root / 'Assets/Collectibles/Models' / (p['model'] + '.brcm'))
    for name in folders: files += sorted((root / 'Assets/Bestiary/Bodies' / name).glob('*.brcm')) or [root / 'missing']
    if not all(f.is_file() for f in files): return None
    h = hashlib.sha1()
    for f in files: h.update(f.name.encode()); h.update(f.read_bytes())
    return h.hexdigest()[:12]


def take(root, ids=None):
    """root 下现在的样子：{id: [字段摘要, 模型摘要]}。采集时 root 是副本里的 Mod 目录，因为画面照的是那一份。"""
    rows = json.loads((Path(root) / 'Assets/Data/Bestiary.json').read_text(encoding='utf-8-sig'))['families']
    return {r['id']: [fields(r), models(r, Path(root))] for r in rows if ids is None or r['id'] in ids}


def stale(root, record):
    """要重采的 {id: 原因}。"""
    now, out = take(root), {}
    for ident, (look, mesh) in now.items():
        old = record.get(ident)
        if old is None: out[ident] = '没采过'
        elif old[0] != look: out[ident] = '图鉴改了外观'
        elif mesh and old[1] and old[1] != mesh: out[ident] = '换了模型文件'
    out.update({ident: '图鉴里已经没有' for ident in record if ident not in now})
    return out


def read(path): return json.loads(path.read_text(encoding='utf-8')) if path.exists() else {}


def write(path, record): path.write_text('{\n' + ',\n'.join('  %s: %s' % (json.dumps(k), json.dumps(record[k])) for k in sorted(record)) + '\n}\n', encoding='utf-8', newline='\n')


if __name__ == '__main__':
    left = stale(ROOT, read(RECORD))
    print('要重采 %d 只' % len(left)); [print('  %s  %s' % r) for r in left.items()]
    sys.exit(1 if left else 0)
