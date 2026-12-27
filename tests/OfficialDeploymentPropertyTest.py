"""Exercise the official batch deploy branch with a tiny game installation."""
from hashlib import sha256
import json
import os
import re
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]


def write(path, data=b'asset'):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


def snapshot(root):
    return {str(p.relative_to(root)): sha256(p.read_bytes()).hexdigest() if p.is_file() else 'dir'
            for p in root.rglob('*')}


def exercise(base):
    src = base / 'build source'
    game = base / 'Steam (x86)'
    mod = game / 'Duckov_Data/Mods/BossRushCoop'
    work = base / 'workshop'
    write(game / 'Duckov_Data/Managed/Assembly-CSharp.dll')
    write(work / '3589088839/0Harmony.dll')
    write(src / 'Build/BossRush.dll', b'new-dll')
    write(src / 'Build/BossRushCoop.dll', b'new-entry')
    write(src / 'Assets/Moonwatch/moonwatch_greens.bytes')
    write(src / 'Assets/Data/Bestiary.json', b'{"families":[{"id":"test","body":"none"}],"critters":[{"id":"test"}]}')
    body = src / 'Assets/Bestiary/Bodies'
    for name in ('test', 'fm_beekeeper', 'deploy_beeswax_candle', 'deploy_spike_trap', 'deploy_storm_cluster', 'zheyue'):
        write(body / name / 'part_00.brcm')
    for family, parts in {
            'stormlord': 'head body tail wing claw limb',
            'tg_envoy_anchor': 'hull boom_hook hook boom_chain chain anchor',
            'ls_envoy_derail': 'engine tender car',
            'si_envoy_longsail': 'body head wing_right wing_left leg_right leg_left'}.items():
        for part in parts.split():
            write(body / family / (part + '.brcm'))
    write(body / 'stormlord/ribbon.png')
    template = src / 'tools/coop_release_info.ini'
    write(template, b'name = BossRushCoop\r\nversion = 1.4.2\r\npublishedFileId = 0')
    # A single-player checkout next to the template must not supply co-op metadata.
    write(src / 'info.ini', b'name = BossRush\r\npublishedFileId = 3612465423')
    solo = game / 'Duckov_Data/Mods/BossRush'
    write(solo / 'info.ini', (src / 'info.ini').read_bytes())
    solo_before = snapshot(solo)
    write(src / 'preview.png')
    for file in ['Deploy-ResourceBundles.ps1', 'Deploy-ModRelease.ps1', 'Prepare-CoopDeployMetadata.ps1', 'Deploy-BestiaryBodies.ps1', 'resource_release_manifest.json']:
        write(src / 'tools' / file, (ROOT / 'tools' / file).read_bytes())
    names = json.loads((src / 'tools/resource_release_manifest.json').read_text(encoding='utf-8-sig'))['bundles']
    for name in names[:-1]:
        write(src / name, b'UnityFS\0' + name.encode())
    # Replace only compiler execution. Disallow fallback game-path detection in this test copy.
    batch = (ROOT / 'compile_official.bat').read_bytes()
    command = rb'dotnet "%DOTNET_SDK%\Roslyn\bincore\csc.dll" @"%OUTPUT_DIR%\bossrush.rsp"'
    assert batch.count(command) == 1
    entry_command = command.replace(b'bossrush.rsp', b'bossrush-coop-entry.rsp')
    assert batch.count(entry_command) == 1
    batch = batch.replace(command, b'ver >nul').replace(entry_command, b'ver >nul')
    # Keep the real detection logic, but point *every* fallback at the isolated game.
    batch, redirects = re.subn(rb'(?m)^call :try_game_path "[^"]+"', b'call :try_game_path "%TEST_GAME%"', batch)
    assert redirects and batch.count(b'call :try_game_path ') == redirects
    entry = src / 'compile_official.bat'
    write(entry, batch)
    env = {**os.environ, 'BOSSRUSH_NO_PAUSE': '1', 'GAME_PATH': str(game), 'TEST_GAME': str(game), 'WORKSHOP_PATH': str(work)}
    for name in ('BOSSRUSH_COMPILE_ONLY', 'BOSSRUSH_STAGE_ROOT', 'BOSSRUSH_NO_DEPLOY', 'BOSSRUSH_BUILD_DIR'):
        env.pop(name, None)

    def run(case, code, message, **settings):
        proc = subprocess.run([str(entry)], cwd=src, env={**env, **settings}, stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT, timeout=60)
        log = proc.stdout.decode('utf-8', errors='replace')
        assert proc.returncode == code and message in log.replace("\r", "").replace("\n", ""), (case, proc.returncode, log[-2400:])
        if case.startswith('missing'):
            assert 'AssetBundle preflight failed.' in log and 'Staged installation failed.' not in log, (case, log[-1000:])
        if case != 'upgrade after interruption':
            assert not list((game / 'Duckov_Data').glob('.br-coop-*')), 'scratch leaked'
        else:
            assert not list((game / 'Duckov_Data').glob('.br-coop-*/previous')), 'previous installation not recovered'
        assert snapshot(solo) == solo_before, case
        print(case, 'exit', code, message, flush=True)

    run('invalid explicit root', 1, 'Invalid explicit release GAME_PATH', GAME_PATH=str(base / 'absent'))
    assert not mod.exists()
    run('compile only', 0, 'Build succeeded!', BOSSRUSH_COMPILE_ONLY='1')
    assert not mod.exists()
    run('missing first install', 1, 'Missing release bundle')
    assert not mod.exists()
    write(src / names[-1], b'UnityFS\0last')
    metadata = template.read_bytes()
    template.unlink()
    run('metadata absent', 1, 'Missing required co-op metadata template.')
    assert not mod.exists()
    write(template, metadata)
    (src / 'Build/BossRushCoop.dll').unlink()
    run('absent independent entry', 1, 'BossRushCoop.dll')
    assert not mod.exists()
    write(src / 'Build/BossRushCoop.dll', b'new-entry')
    run('first install', 0, 'Published BossRush', GAME_PATH=str(game) + os.sep)
    assert (mod / 'BossRush.dll').read_bytes() == b'new-dll'
    assert (mod / 'BossRushCoop.dll').read_bytes() == b'new-entry'
    assert (mod / 'info.ini').read_bytes() == metadata
    write(mod / 'info.ini', metadata.replace(b'Id = 0', b'Id = 3612465423'))
    wrong = snapshot(mod)
    run('foreign id', 1, 'Wrong Workshop item ID for BossRushCoop')
    assert snapshot(mod) == wrong
    metadata = metadata.replace(b'Id = 0', b'Id = 3822961339') + b'\r\ndescription = owner copy'
    write(mod / 'info.ini', metadata.replace(b'1.4.2', b'1.4.1'))
    assert all((mod / path).read_bytes() == (src / path).read_bytes() for path in names)

    sky = 'Assets/arenas/sky_island_raid'
    write(mod / 'BossRush.dll', b'old-dll')
    write(mod / sky, b'old-map')
    write(mod / 'Assets/config/local.dat', b'local settings')
    write(mod / 'Cache/LocalPrefs.txt', b'local preferences')
    write(mod / 'Cache/wish_danmaku_cache.txt', b'prior messages')
    write(src / 'Build/resource-release-backups/existing/prior', b'original backup')
    before = snapshot(mod)
    last = src / names[-1]
    for invalid in (b'', b'not an asset bundle'):
        write(last, invalid)
        run('invalid bundle', 1, 'Invalid release bundle signature')
        assert before == snapshot(mod)
    last.unlink()
    run('missing last bundle', 1, 'Missing release bundle')
    assert before == snapshot(mod)
    write(last, b'UnityFS\0last')
    # An unlisted bundle reaches the staged Items sweep after the DLL, then fails verification.
    extra = src / 'Assets/Items/unlisted_legacy'
    write(extra, b'UnityFS\0foreign')
    run('late inventory failure', 1, 'Unlisted AssetBundle')
    assert before == snapshot(mod)
    extra.unlink()
    # Deterministically fail only the final rename in the private wrapper copy.
    helper = src / 'tools/Deploy-ModRelease.ps1'
    original = helper.read_bytes()
    rename = b'[IO.Directory]::Move($stage, $live)'
    assert original.count(rename) == 1
    try:
        helper.write_bytes(original.replace(rename, b'[IO.Directory]::Move(($stage + ".missing"), $live)'))
        run('directory rename failure', 1, 'Previous installation restored.')
        assert before == snapshot(mod)
    finally:
        helper.write_bytes(original)
    assert helper.read_bytes() == original
    # A user setting written while verifying the stage must survive with the old release.
    checkpoint = b'if ($hadInstall) { [IO.Directory]::Move($live, $previous) }'
    assert original.count(checkpoint) == 1
    try:
        helper.write_bytes(original.replace(checkpoint, checkpoint + b'\n    [IO.File]::WriteAllText((Join-Path $previous "Cache/LocalPrefs.txt"), "updated")'))
        run('concurrent preference change', 1, 'Installation changed during staging')
        assert (mod / 'Cache/LocalPrefs.txt').read_bytes() == b'updated'
        assert (mod / 'BossRush.dll').read_bytes() == b'old-dll'
    finally:
        helper.write_bytes(original)
    assert helper.read_bytes() == original
    # Power loss between directory renames leaves the old tree in its transaction.
    token = 'b' * 32
    interrupted = game / 'Duckov_Data' / ('.br-coop-' + token)
    write(interrupted / '.bossrush-coop-stage', token.encode())
    mod.rename(interrupted / 'previous')
    write(game / 'Duckov_Data/.bossrush-release.lock', b'')
    (src / 'info.ini').unlink()  # the installed co-op identity is preserved through an upgrade
    run('upgrade after interruption', 0, 'Recovered previous installation after an interrupted switch.')
    assert (mod / 'info.ini').read_bytes() == metadata
    assert (mod / sky).read_bytes() == (src / sky).read_bytes()
    assert (mod / 'Assets/config/local.dat').read_bytes() == b'local settings'
    assert (mod / 'Cache/LocalPrefs.txt').read_bytes() == b'updated'
    assert (mod / 'Cache/wish_danmaku_cache.txt').read_bytes() == b'prior messages'
    assert (mod / 'BossRush.dll').read_bytes() == b'new-dll'
    backup = src / 'Build/resource-release-backups'
    assert (backup / 'existing/prior').read_bytes() == b'original backup'
    assert any(p.read_bytes() == b'old-map' for p in backup.glob('*/' + sky))
    assert (mod / 'BossRushCoop.dll').read_bytes() == b'new-entry'
    assert any(p.read_bytes() == b'old-dll' for p in backup.glob('*/BossRush.dll'))


if __name__ == '__main__':
    if os.name != 'nt':
        print('OfficialDeploymentPropertyTest: PARTIAL (Windows PowerShell required)')
    else:
        parent = ROOT / 'Build/rdt'
        parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(prefix='deploy-', dir=parent) as path:
            exercise(Path(path))
        print('OfficialDeploymentPropertyTest: PASS (micro assets, actual batch release path)')
