"""重出网格时的暂存架：几个会话共用这棵工作树，网格一张张换、清点结果又没跟上，别人跑守卫就是红的。

用法：
  python -X utf8 work.py begin       把 out/ 整套搬一份到 Build/sky_surface/work（网格只建硬链接，不多占盘）
  export SKY_OUT=<打印出来的目录>     之后各脚本都写进暂存
  python -X utf8 work.py commit      在暂存里清点旧件（leftover.py），过了才连同清点结果一步换进 out/
重画贴图、地图（paint、leaves、ground、sheets、chart）不走这里：它们原地写大图。
"""
import filecmp
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REAL, WORK = ROOT / "ArtSource/SkyIsland/surface/out", ROOT / "Build/sky_surface/work"
LINKED = ("mesh", "layers", "map", "masks")                    # geo.save 先写旁边再换名，不会改到链接的另一头


def files(folder):
    return {p.relative_to(folder).as_posix(): p for p in folder.rglob("*") if p.is_file() and p.suffix != ".new"}


def begin():
    shutil.rmtree(WORK, ignore_errors=True)
    for name, path in files(REAL).items():
        target = WORK / name
        target.parent.mkdir(parents=True, exist_ok=True)
        if name.split("/")[0] in LINKED:
            os.link(path, target)
        else:
            shutil.copy2(path, target)
    print(WORK.as_posix())


def commit():
    if subprocess.run([sys.executable, "-X", "utf8", str(Path(__file__).with_name("leftover.py"))], env=dict(os.environ, SKY_OUT=str(WORK))).returncode:
        return 1
    new, old = files(WORK), files(REAL)
    fresh = [n for n, p in new.items() if n not in old or not os.path.samefile(p, old[n]) and not filecmp.cmp(p, old[n], False)]
    gone = [n for n in old if n not in new]
    for name in fresh:
        (REAL / name).parent.mkdir(parents=True, exist_ok=True)
        os.replace(new[name], REAL / name)
    for name in gone:
        old[name].unlink()
    shutil.rmtree(WORK, ignore_errors=True)
    print("换进去 %d 个文件，撤掉 %d 个" % (len(fresh), len(gone)))
    return 0


if __name__ == "__main__":
    sys.exit(begin() if sys.argv[1] == "begin" else commit())
