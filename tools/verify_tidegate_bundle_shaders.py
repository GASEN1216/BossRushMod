#!/usr/bin/env python3
"""校验潮闸镇资源包里的自研着色器真的带编译产物（口径同 verify_sky_island_bundle_shaders.py）。

作者工程没指定 URP 资产时，URP 会把 `RenderPipeline=UniversalPipeline` 的变体全部剥掉：包能构建、能读回场景，
玩家一进图 `Shader.isSupported == false`，`TidegateWorld.ApplyLayers` 当场失败。编译和守卫都证明不了这件事，
重打包之后、部署之前必须跑一次。

用法：
    python tools/verify_tidegate_bundle_shaders.py              # 查仓库副本 Assets/arenas/ 下的 tidegate_raid、tidegate_entry、tidegate_curtain
    python tools/verify_tidegate_bundle_shaders.py <包路径>...

不透明的环境 / 地形着色器必须带 UniversalGBuffer（鸭科夫是 URP Deferred）；水面、灯塔光束、大闸水舌是透明物体，只要有 UniversalForward。
基地入口竹筏小包 tidegate_entry 只带环境着色器，切图过场小景 tidegate_curtain 再加一个灯晕（都按文件名认）。
另查一遍空网格：节点和材质都在、网格没存进包的物体，游戏里什么都没有，也不报错。
退出码：0 = 全部可用；1 = 有着色器被剥光、缺 pass、有空网格或包读不出来。
"""

from pathlib import Path
import struct
import sys

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from verify_sky_island_bundle_shaders import inspect  # noqa: E402

BUNDLE_RELATIVE = "Assets/arenas/tidegate_raid"
ENTRY_RELATIVE = "Assets/arenas/tidegate_entry"
CURTAIN_RELATIVE = "Assets/arenas/tidegate_curtain"
# 运行时 `TidegateWorld.WorldShaders` 只认这五个名字，必须与生产代码一致。
REQUIRED = {
    "BossRush/Tidegate/Environment": "UniversalGBuffer",
    "BossRush/Tidegate/Terrain": "UniversalGBuffer",
    "BossRush/Tidegate/Water": "UniversalForward",
    "BossRush/Tidegate/Beam": "UniversalForward",  # 灯塔光束 Visual/VIS_Fx/LighthouseBeam：透明加色，只有前向 pass
    "BossRush/Tidegate/Spill": "UniversalForward",  # 大闸泄水的水舌 Visual/VIS_Fx/SluiceSpill：透明，只有前向 pass
}
# 竹筏 prefab 与马灯玻璃都用环境着色器。
ENTRY_REQUIRED = {
    "BossRush/Tidegate/Environment": "UniversalGBuffer",
}
# 幕布小景：木板、铁件、缆绳用环境着色器，风灯的光晕用灯塔光束那一个。
CURTAIN_REQUIRED = {
    "BossRush/Tidegate/Environment": "UniversalGBuffer",
    "BossRush/Tidegate/Beam": "UniversalForward",
}
SMALL = {"tidegate_entry": ENTRY_REQUIRED, "tidegate_curtain": CURTAIN_REQUIRED}


def empty_meshes(env):
    """网格引用为空的 MeshFilter。作者工程烘焙只存开着的物体，默认关着的那件漏存，进包就是看不见的空壳，运行时也不报错。"""
    names = []
    for obj in env.objects:
        if obj.type.name == "MeshFilter" and struct.unpack_from("<iqiq", obj.get_raw_data())[3] == 0:
            names.append(obj.read().m_GameObject.read().m_Name)
    return sorted(names)


def missing_variants(env):
    """材质开着的自研关键字（TG_ 开头：叶片、真镂空），着色器每条 pass 都要有对应的编译产物。

    URP 剥掉某个变体时着色器照样「可用」，只是退回实心那一份：渔网、树叶变成整块方片，前面几项查不出来。
    """
    shaders, problems = {}, set()
    for obj in env.objects:
        if obj.type.name != "Shader":
            continue
        form = obj.read_typetree().get("m_ParsedForm", {})
        names = form.get("m_KeywordNames") or []
        passes = {}
        for sub in form.get("m_SubShaders", []):
            for entry in sub.get("m_Passes", []):
                program = entry.get("progFragment") or {}
                built = list(program.get("m_SubPrograms") or [])
                for tier in program.get("m_PlayerSubPrograms") or []:
                    built.extend(tier)
                have = {names[i] for one in built for i in one.get("m_KeywordIndices") or [] if i < len(names)}
                passes[(entry.get("m_State") or {}).get("m_Name", "")] = have
        shaders[(id(obj.assets_file), obj.path_id)] = (form.get("m_Name"), passes)
    for obj in env.objects:
        if obj.type.name != "Material":
            continue
        data = obj.read_typetree()
        name, passes = shaders.get((id(obj.assets_file), data.get("m_Shader", {}).get("m_PathID")), (None, {}))
        for word in data.get("m_ValidKeywords") or []:
            if word.startswith("TG_"):
                problems.update(name + " / " + label + " / " + word for label, have in passes.items() if word not in have)
        problems.update(str(name) + " 不认识关键字 " + word + "（材质 " + data["m_Name"] + "）" for word in data.get("m_InvalidKeywords") or [] if word.startswith("TG_"))
    return sorted(problems)


def check(path):
    print("== " + str(path))
    required = SMALL.get(Path(path).name, REQUIRED)
    if not Path(path).exists():
        print("   MISSING")
        return False
    try:
        passes, materials, lightmodes = inspect(path)
    except Exception as error:  # UnityPy 版本/包格式问题也算失败
        print("   READ FAILED: " + str(error))
        return False
    ok = True
    for name, mode in required.items():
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
    import UnityPy

    env = UnityPy.load(str(path))
    lost = missing_variants(env)
    if lost:
        print("   MISSING VARIANTS " + "；".join(lost))
        ok = False
    empty = empty_meshes(env)
    if empty:
        print("   EMPTY MESH " + "、".join(empty[:20]) + "（共 " + str(len(empty)) + " 件，游戏里看不见）")
        ok = False
    unknown = sorted(n for n in materials if n not in required and not n.startswith("Hidden/"))
    if unknown:
        print("   UNREGISTERED SHADERS " + ", ".join(unknown) + "（运行时会拒绝）")
        ok = False
    return ok


def main():
    targets = sys.argv[1:] or [ROOT / BUNDLE_RELATIVE, ROOT / ENTRY_RELATIVE, ROOT / CURTAIN_RELATIVE]
    results = [check(target) for target in targets]
    if all(results):
        print("TidegateBundleShaders: PASS")
        return 0
    print("TidegateBundleShaders: FAIL")
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
