"""用当前的血猎补丁源文件和官方 DLL 检查 Harmony 的指令匹配。"""
import os
from pathlib import Path
import re
import subprocess

here = Path(__file__).resolve().parent
root = here.parents[2]
out = root / 'Build/runtime-regressions' / here.name
out.mkdir(parents=True, exist_ok=True)

rsp = root / 'Build/BossRush.rsp'
text = rsp.read_text(encoding='utf-8-sig') if rsp.exists() else ''
lib = re.search(r'/lib:"([^"]+)"', text)
ref = re.search(r'/reference:"([^"]*0Harmony\.dll)"', text)
game = os.environ.get('GAME_PATH')
managed = Path(os.environ.get('BOSSRUSH_GAME_MANAGED') or
               (Path(game) / 'Duckov_Data/Managed' if game else lib[1] if lib else ''))
harmony = Path(os.environ.get('BOSSRUSH_HARMONY_DLL') or (ref[1] if ref else ''))
if not (managed / 'TeamSoda.Duckov.Core.dll').is_file() or not harmony.is_file():
    raise SystemExit('请设置 BOSSRUSH_GAME_MANAGED 和 BOSSRUSH_HARMONY_DLL，或先编译生成 Build/BossRush.rsp')

sdk = subprocess.check_output(['dotnet', '--list-sdks'], text=True).strip().splitlines()[-1]
compiler = Path(sdk.split('[')[1].rstrip(']')) / sdk.split()[0] / 'Roslyn/bincore/csc.dll'
framework = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319'
refs = [framework / name for name in ('mscorlib.dll', 'System.dll', 'System.Core.dll')]
refs += [managed / name for name in ('netstandard.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll',
                                     'UnityEngine.UI.dll', 'UnityEngine.PhysicsModule.dll',
                                     'TeamSoda.Duckov.Core.dll', 'PackageTools.dll',
                                     'Drawing.dll', 'AstarPathfindingProject.dll')]
exe = out / 'ModeFOfficialContract.exe'
sources = [here / 'Program.cs', root / 'ModeF/ModeFPathRequests.cs', root / 'ModeF/ModeFBleedAnimation.cs',
           root / 'ModeF/ModeFProjectileBuffers.cs', root / 'ModeF/ModeFSoundBroadcast.cs',
           root / 'ModeF/ModeFPathFollow.cs', root / 'ModeF/ModeFSearch.cs',
           root / 'Common/Packs/BossRushPackAttributes.cs']
subprocess.run(['dotnet', str(compiler), '/noconfig', '/nologo', '/nostdlib+', '/langversion:7.3',
                '/target:exe', '/platform:x64', '/out:' + str(exe)] +
               ['/reference:' + str(r) for r in refs + [harmony]] + list(map(str, sources)), cwd=root, check=True)
raise SystemExit(subprocess.call([str(exe), str(managed), str(harmony)], cwd=out))
