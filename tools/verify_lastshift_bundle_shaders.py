#!/usr/bin/env python3
"""校验末班编组站资源包里的自研着色器真的带编译产物（口径同 verify_tidegate_bundle_shaders.py）。

作者工程没指定 URP 资产时，URP 会把 `RenderPipeline=UniversalPipeline` 的变体全部剥掉：包能构建、能读回场景，
玩家一进图 `Shader.isSupported == false`。编译和守卫都证明不了这件事，重打包之后、部署之前必须跑一次。

用法：
    python tools/verify_lastshift_bundle_shaders.py              # 查仓库副本 Assets/arenas/lastshift_raid、lastshift_entry、lastshift_curtain
    python tools/verify_lastshift_bundle_shaders.py <包路径>...

出击包还必须是流式的（贴图和大块网格放在包内的 .resS 里）：Unity 打出来的包要先过 `tools/lastshift_streams.py deliver`，直接拿来查会报 NOT STREAMED。

场景包（2026-12-24 重做美术）里实物、地坪、草木三个不透明着色器必须带 UniversalGBuffer（鸭科夫是 URP Deferred），灯晕与烟是透明件、走 UniversalForward；
仓库区剪票处 lastshift_entry、切图过场小景 lastshift_curtain 两个小包只用 Stand（同一套质感，光照取当前场景的）。
退出码：0 = 全部可用；1 = 有着色器被剥光、缺 pass、混进未登记的着色器、出击包没改成流式，或包读不出来。
"""

from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from lastshift_streams import problems  # noqa: E402
from verify_sky_island_bundle_shaders import inspect  # noqa: E402

BUNDLE_RELATIVE = "Assets/arenas/lastshift_raid"
ENTRY_RELATIVE = "Assets/arenas/lastshift_entry"
CURTAIN_RELATIVE = "Assets/arenas/lastshift_curtain"
# 场景包：与运行时 `LastShiftWorld.WorldShaders` 逐条一致（LastShiftRaidGuard 核对）。
REQUIRED = {
    "BossRush/LastShift/Surface": "UniversalGBuffer",
    "BossRush/LastShift/SurfaceCut": "UniversalGBuffer",
    "BossRush/LastShift/Ground": "UniversalGBuffer",
    "BossRush/LastShift/Plant": "UniversalGBuffer",
    "BossRush/LastShift/Glow": "UniversalForward",
    "BossRush/LastShift/Smoke": "UniversalForward",
}
# 入口小包：与 `LastShiftEntry.EntryShader` 一致。
ENTRY_SHADERS = {
    "BossRush/LastShift/Stand": "UniversalGBuffer",
}


def expected(path):
    """按包名认是哪一包：带 entry 或 curtain 的是单个预制体的小包，其余按场景包查。"""
    name = Path(path).name.lower()
    return ENTRY_SHADERS if "entry" in name or "curtain" in name else REQUIRED


def check(path):
    print("== " + str(path))
    wanted = expected(path)
    if not Path(path).exists():
        print("   MISSING")
        return False
    try:
        passes, materials, lightmodes = inspect(path)
    except Exception as error:  # UnityPy 版本/包格式问题也算失败
        print("   READ FAILED: " + str(error))
        return False
    ok = True
    for name, mode in wanted.items():
        count = passes.get(name)
        used = materials.get(name, 0)
        tags = lightmodes.get(name) or set()
        if count is None:
            print("   MISSING SHADER " + name)
            ok = False
        elif count == 0:
            print("   STRIPPED  " + name + "（0 pass，材质 " + str(used) + " 个引用它 → 进图必失败）")
            ok = False
        elif mode not in tags:
            print("   NO-" + mode + " " + name + "（passes=" + str(count) + "）")
            ok = False
        else:
            print("   OK        " + name + "  passes=" + str(count) + " materials=" + str(used) + " lightModes=" + ",".join(sorted(tags)))
    unknown = sorted(n for n in materials if n not in wanted and not n.startswith("Hidden/"))
    if unknown:
        print("   UNREGISTERED SHADERS " + ", ".join(unknown) + "（运行时会拒绝）")
        ok = False
    if wanted is REQUIRED:
        for error in problems(path):
            print("   NOT STREAMED " + error)
            ok = False
    return ok


def main():
    targets = sys.argv[1:] or [ROOT / BUNDLE_RELATIVE, ROOT / ENTRY_RELATIVE, ROOT / CURTAIN_RELATIVE]
    results = [check(target) for target in targets]
    if all(results):
        print("LastShiftBundleShaders: PASS")
        return 0
    print("LastShiftBundleShaders: FAIL")
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
