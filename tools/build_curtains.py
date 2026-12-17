# -*- coding: utf-8 -*-
"""切图幕布包 `bossrush_curtains` 的一条龙：同步远景画 → Unity 批处理构建 → 判包 → 拷回仓库。

1. 远景画：画师交到 `docs/guides/images/curtain-backdrops/curtain_backdrop_<键>_<go|back>.png`
   （说明见同目录 `画师说明.md`），按 sha256 同步进作者工程 `Assets/BossRushCurtains/Backdrops/`。
2. 构建：作者工程 `BossRush.BossRushCurtainBuilder.BuildAndExit`（小景参数在 `Assets/BossRushCurtains/curtain_sets.json`）。
   日志里要有 `[CurtainBuilder] PASS`，且包的修改时间晚于本次开跑（Unity 被别的实例占着会静默退出）。
3. 判包：UnityPy 读包，核对每个主题的小景预制体与两张远景都在，自研着色器带 pass（URP 剥光变体会让 pass 数为 0）。
4. 拷到 `Assets/arenas/bossrush_curtains`，部署交给 compile_official.bat。

用法：
    python tools/build_curtains.py              # 全流程
    python tools/build_curtains.py --sync-only  # 只同步远景画
"""
import argparse
import hashlib
import os
import shutil
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools"))
from unity_project_path import find_unity_project  # noqa: E402

ART_DIR = os.path.join(ROOT, "docs", "guides", "images", "curtain-backdrops")
BUNDLE_OUT = os.path.join(ROOT, "Assets", "arenas", "bossrush_curtains")
UNITY = os.environ.get("BOSSRUSH_UNITY_EXE", r"C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe")
THEMES = ("skyisland", "tidegate", "lastshift", "arena", "zombie")


def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def themes_in_spec(project):
    import json
    with open(os.path.join(project, "Assets", "BossRushCurtains", "curtain_sets.json"), encoding="utf-8") as f:
        return [s["key"] for s in json.load(f)]


def sync(project):
    dst_dir = os.path.join(project, "Assets", "BossRushCurtains", "Backdrops")
    os.makedirs(dst_dir, exist_ok=True)
    copied = 0
    for theme in THEMES:
        for variant in ("go", "back"):
            name = "curtain_backdrop_%s_%s.png" % (theme, variant)
            src = os.path.join(ART_DIR, name)
            if not os.path.exists(src):
                print("缺远景：" + name)
                continue
            dst = os.path.join(dst_dir, name)
            if os.path.exists(dst) and sha(dst) == sha(src):
                continue
            shutil.copyfile(src, dst)
            copied += 1
    print("远景同步：复制 %d 张" % copied)


def build(project):
    export = os.path.join(project, "CurtainExport")
    os.makedirs(export, exist_ok=True)
    log = os.path.join(export, "build.log")
    started = time.time()
    cmd = [UNITY, "-batchmode", "-force-d3d11", "-projectPath", project,
           "-executeMethod", "BossRush.BossRushCurtainBuilder.BuildAndExit", "-logFile", log]
    code = subprocess.call(cmd)
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    bundle = os.path.join(export, "bossrush_curtains")
    if code != 0 or "[CurtainBuilder] PASS" not in text:
        tail = [l for l in text.splitlines() if "CurtainBuilder" in l or "error CS" in l or "Exception" in l][-15:]
        print("\n".join(tail))
        raise SystemExit("Unity 构建失败，退出码 %s，日志 %s" % (code, log))
    if not os.path.exists(bundle) or os.path.getmtime(bundle) < started:
        raise SystemExit("包没有在本次构建里更新（Unity 可能被别的实例占着）：" + bundle)
    return bundle


def verify(bundle, keys):
    import UnityPy
    env = UnityPy.load(bundle)
    names = {}
    shader_passes = {}
    for obj in env.objects:
        t = obj.type.name
        if t in ("GameObject", "Texture2D"):
            try:
                names.setdefault(t, set()).add(obj.read().m_Name)
            except Exception:
                pass
        elif t == "Shader":
            try:
                data = obj.read()
                parsed = getattr(data, "m_ParsedForm", None)
                name = parsed.m_Name if parsed is not None else "?"
                passes = sum(len(s.m_Passes) for s in parsed.m_SubShaders) if parsed is not None else -1
                shader_passes[name] = passes
            except Exception as e:
                shader_passes[str(obj.path_id)] = "unreadable: %s" % e
    missing = []
    for key in keys:
        if "curtain_set_" + key not in names.get("GameObject", set()):
            missing.append("curtain_set_" + key)
        for variant in ("go", "back"):
            if "curtain_backdrop_%s_%s" % (key, variant) not in names.get("Texture2D", set()):
                missing.append("curtain_backdrop_%s_%s" % (key, variant))
    if missing:
        raise SystemExit("包里缺：" + ", ".join(missing))
    empty = [n for n, p in shader_passes.items() if isinstance(p, int) and p <= 0]
    print("着色器 pass 数：" + ", ".join("%s=%s" % kv for kv in sorted(shader_passes.items())))
    if empty:
        raise SystemExit("着色器没有 pass（URP 剥光了变体）：" + ", ".join(empty))
    print("判包通过：%s（%.1f MB）" % (", ".join(keys), os.path.getsize(bundle) / 1048576.0))


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--sync-only", action="store_true")
    args = p.parse_args()
    project = find_unity_project()
    if project is None:
        raise SystemExit("找不到作者工程")
    sync(project)
    if args.sync_only:
        return 0
    keys = themes_in_spec(project)
    bundle = build(project)
    verify(bundle, keys)
    os.makedirs(os.path.dirname(BUNDLE_OUT), exist_ok=True)
    shutil.copyfile(bundle, BUNDLE_OUT)
    print("CURTAINS_OK " + BUNDLE_OUT + " sha256=" + sha(BUNDLE_OUT)[:16])
    return 0


if __name__ == "__main__":
    sys.exit(main())
