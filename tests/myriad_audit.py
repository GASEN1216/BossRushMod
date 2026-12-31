"""万间守卫共用的只读快照和负例。负例先写隔离临时文件，复用同一判据，最后逐字节还原。"""
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
DESIGN = 'docs/design/myriad-rooms/'
sys.path.insert(0, str(ROOT/'tools'))
sys.path.insert(0, str(ROOT/DESIGN/'checks'))


def require(value, message):
    if not value:
        raise ValueError(message)


def run(label, files, inspect, mutations):
    raw = {name:(ROOT/name).read_bytes() for name in files}
    def check(version):
        return inspect({k:v.decode('utf-8-sig') for k,v in version.items()})
    report, pending = check(raw)
    with TemporaryDirectory(prefix='myriad-probe-') as folder:
        for name, good, bad in mutations:
            sample = Path(folder)/Path(name).name
            sample.write_bytes(raw[name])
            original = sample.read_bytes()
            require(good.encode() in original, f'{label} 反例定位失效 {good}')
            try:
                sample.write_bytes(original.replace(good.encode(), bad.encode(), 1))
                try:
                    check({**raw, name:sample.read_bytes()})
                except ValueError as error:
                    print('  rejected', good, '=>', bad, str(error)[:110])
                else:
                    raise AssertionError(f'{label} 漏过反例 {good} => {bad}')
            finally:
                sample.write_bytes(original)
                require(sample.read_bytes() == raw[name], '隔离副本没有还原')
    print(f'{label} 检查 {report}，反例 {len(mutations)} 项')
    if pending:
        print('  尚待实装核验', ' / '.join(pending))
        if '--release' in sys.argv:
            raise ValueError('缺少发布核验项')
    else:
        print(label, 'PASS')
