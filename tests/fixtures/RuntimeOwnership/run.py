"""Extract current production methods, then run the host-independent regressions."""
from pathlib import Path
import re
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def member(source, marker):
    start = source.index(marker)
    opening = source.index("{", start)
    # Braces in strings/comments are not C# block delimiters.
    masked = re.sub(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\])*"',
                    lambda m: " " * len(m.group()), source, flags=re.S)
    depth = 0
    for i in range(opening, len(source)):
        if masked[i] == "{":
            depth += 1
        elif masked[i] == "}":
            depth -= 1
            if depth == 0:
                return source[start:i + 1]
    raise ValueError("Unclosed production member: " + marker)


def generate():
    drops = (ROOT / "ZombieMode/ZombieModeDropsAndPerformance.cs").read_text(encoding="utf-8-sig")
    enemies = (ROOT / "ZombieMode/ZombieModeRuntimeModule_EnemyRuntime.cs").read_text(encoding="utf-8-sig")
    bridge = (ROOT / "Integration/Wedding/WeddingModBehaviourBridge.cs").read_text(encoding="utf-8-sig")
    wedding_runtime = (ROOT / "Integration/Wedding/WeddingRuntimeModule.cs").read_text(encoding="utf-8-sig")
    module = (ROOT / "Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcModule.cs").read_text(encoding="utf-8-sig")
    distance_method = member(enemies, "private float GetZombieModeNearestParticipantHorizontalDistanceSquared(")
    grants = (ROOT / "ZombieMode/ZombieModeRewardItemGrants.cs").read_text(encoding="utf-8-sig")
    drop_methods = [
        *re.findall(r"^        private int zombieModeProtectedDropCount;", drops, re.M),
        member(drops, "internal void CleanupZombieModeExpiredDropCandidates(bool forceWaveCleanup)"),
        member(drops, "private void EnforceZombieModeEliteLootboxCap("),
        member(drops, "private void ConvertZombieModeEliteLootboxToStars("),
        member(grants, "private static int CalculateZombieModeLootboxStarValue("),
    ]
    assert "private ModBehaviour _owner;" in wedding_runtime
    wedding_members = ["private ModBehaviour _owner;"]
    for name in ("permanentSpouseRestoreGeneration", "permanentSpouseRestoreRequest"):
        found = re.findall(r"^\s*private [^\n]*\b" + name + r"\b[^\n]*;", bridge, re.M)
        assert len(found) == 1, name
        wedding_members.extend(found)
    for marker in ["private sealed class PermanentSpouseRestoreRequest", "private void InvalidatePermanentSpouseRestore()",
                   "private void RequestPermanentSpouseRestore(", "private bool IsPermanentSpouseRestoreCurrent(",
                   "private async UniTaskVoid RestorePermanentSpouseAsync("]:
        wedding_members.append(member(bridge, marker))
    # Only async return type is adapted; bodies and call sites remain production code.
    body = "\n".join(wedding_members).replace("async UniTaskVoid", "async Task")
    force = member(module, "internal static async UniTask<CharacterMainControl> ForceSpawnAtAsync(")
    force = force.replace("async UniTask<CharacterMainControl>", "async Task<CharacterMainControl>")
    generated = ("using System; using System.Collections.Generic; using System.Threading.Tasks;\ninternal sealed partial class ZombieModeRuntimeModule {\n" + distance_method + "\n" + "\n".join(drop_methods)
                 + "\n}\ninternal sealed partial class WeddingRuntimeModule {\n" + body
                 + "\n}\npublic partial class PermanentDuckNpcModule {\n" + force + "\n}\n")
    target = ROOT / "Build/runtime-ownership-fixture"
    target.mkdir(parents=True, exist_ok=True)
    (target / "Production.cs").write_text(generated, encoding="utf-8")
    return target


if __name__ == "__main__":
    target = generate()
    result = subprocess.call([
        "dotnet", "build", str(HERE / "RuntimeOwnership.csproj"), "--configuration", "Release", "--nologo",
        "-p:BaseIntermediateOutputPath=" + str(target / "obj") + "/",
        "-p:BaseOutputPath=" + str(target / "bin") + "/",
    ], cwd=ROOT)
    if result:
        raise SystemExit(result)
    raise SystemExit(subprocess.call(["dotnet", str(target / "bin/Release/net8.0/RuntimeOwnership.dll")], cwd=ROOT))
