"""副机小地图区域查找的「没找到」缓存：只挂 NativeAreaPrefabs，随传输层装卸，换场景清空。

联机 Mod 的 NativeAreaPrefabs 查不到预设时不缓存，副机每帧每个敌人全量扫描资源（天空岛实测 1–2 帧）。
ResolveCharacterPreset 还被生成与换外观使用，不能在那里缓存失败结果。
"""
from pathlib import Path
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def main():
    lookup = read("Common/Coop/BossRushCoopAreaLookup.cs")
    assert '"NativeAreaPrefabs"' in lookup, "patch the per-frame area lookup"
    assert '"ResolveCharacterPreset"' not in lookup, "never cache failures of the preset resolver used by spawning"
    assert "SceneManager.sceneLoaded += OnSceneLoaded" in lookup and "SceneManager.sceneLoaded -= OnSceneLoaded" in lookup, "scene subscription is released"
    assert "misses.Clear(); nextRetry = 0f;" in lookup, "new scenes look presets up again"
    assert "harmony.UnpatchAll(PatchOwner)" in lookup, "patch removed with its owner"
    # 房主运行时克隆的预设（名字带「(Clone)」）在副机上永远找不到：本场景内不重查，换场景照常清空。
    assert ("current.misses[__0] = __0.IndexOf(RuntimeCloneMark, StringComparison.Ordinal) >= 0 ? float.PositiveInfinity : Time.unscaledTime + RetrySeconds;"
            in " ".join(lookup.split())) and 'private const string RuntimeCloneMark = "(Clone)";' in lookup, "runtime clones are not rescanned within a scene"
    transport = read("Common/Coop/BossRushCoopTransport.cs")
    assert "areaLookup.Install(serviceType.Assembly);" in transport, "installed once the native API is bound"
    assert "if (areaLookup != null) { areaLookup.Dispose(); areaLookup = null; }" in transport, "disposed with the transport"
    print("CoopAreaLookupGuard: PASS")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("CoopAreaLookupGuard: FAIL -", error)
        raise SystemExit(1)
