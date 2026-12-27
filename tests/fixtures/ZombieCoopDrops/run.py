"""Execute real enemy drop delivery and run-only registration with recorded inventory/native endpoints."""
from pathlib import Path
import hashlib
import sys
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / 'Build/runtime-regressions/ZombieCoopDrops'


def member(source, signature):
    assert source.count(signature) == 1, signature
    start = source.index(signature)
    opening = source.index('{', start)
    end, depth = opening + 1, 1
    while depth:
        depth += (source[end] == '{') - (source[end] == '}')
        end += 1
    return source[start:end]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    # 2026-12-17 联机版同步单机 v2.8.1：主线尸潮零通货删掉了「普通掉落物品」两个旧方法（落尸体旁 / 落脚下，
    # ZombieModeEnemyDropInventoryGuard 禁止它们回来），敌人掉落改为星点、精英匣与补弹。联机归属断言随之改到现行入口：
    # 掉落结算、掉率、星点生成（含联机个人点数回执）与 run-only 清理登记逐字取自生产。
    drops_path = ROOT / 'ZombieMode/ZombieModeDropsAndPerformance.cs'
    wave_path = ROOT / 'ZombieMode/ZombieModeRuntimeModule_WaveController.cs'
    models_path = ROOT / 'ZombieMode/ZombieModeModels.cs'
    coop_path = ROOT / 'ZombieMode/ZombieModeRuntimeModule_Coop.cs'
    drops = drops_path.read_text(encoding='utf-8-sig')
    wave = wave_path.read_text(encoding='utf-8-sig')
    models = models_path.read_text(encoding='utf-8-sig')
    coop = coop_path.read_text(encoding='utf-8-sig')
    generated = 'using System; using UnityEngine; using ItemStatsSystem; namespace BossRush {\n'
    for name in ('public enum ZombieModeEnemyKind', 'public enum ZombieModeStarterLoadout'):
        generated += member(models, name) + '\n'
    generated += member(coop, 'internal sealed class CoopZombiePersonal') + '\n'
    generated += 'internal sealed partial class ZombieModeRuntimeModule {\n'
    generated += next(line for line in drops.splitlines() if 'private int zombieModeProtectedDropCount;' in line) + '\n'
    for signature in ('internal void TrySpawnZombieModeEnemyDrop(',
                      'private float GetZombieModeEnemyDropChance(',
                      'private void RegisterZombieModeDropCandidate('):
        generated += member(drops, signature) + '\n'
    generated += member(wave, 'internal void SpawnZombieModeDeathStars(') + '\n'
    # 联机补弹（2026-12-17）：房主按逐人回执发给每个活着的参与者，各自收到后合进自己的背包。
    for signature in ('private void DeliverCoopZombieAmmo(', 'private bool ApplyCoopZombieAmmo('):
        generated += member(coop, signature) + '\n'
    production = OUT / 'Production.cs'
    production.write_text(generated + '}}', encoding='utf-8')
    (OUT / 'production-sha256.txt').write_text('\n'.join(hashlib.sha256(p.read_bytes()).hexdigest() + ' ' + str(p)
                                                         for p in (drops_path, wave_path, models_path, coop_path)), encoding='utf-8')
    paths = [production, HERE / 'Stubs.cs', HERE / 'Program.cs']
    includes = ''.join('<Compile Include="' + escape(str(p), {'"': '&quot;'}) + '" />' for p in paths)
    project = OUT / 'Regression.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649</NoWarn></PropertyGroup><ItemGroup>' + includes + '</ItemGroup></Project>', encoding='utf-8')
    sys.path.insert(0, str(ROOT / 'tools'))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(project, OUT / 'runs', ROOT)
    print(output)
    return code


if __name__ == '__main__':
    raise SystemExit(main())
