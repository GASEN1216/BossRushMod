"""望月川成片植被与藏身（2026-12-22）：表格式、选位约束、接线与释放。

植被只有外观和「高秆格」两样东西：没有碰撞、不动导航。选位由 tools/build_moonwatch_greens.py 离线算好写成
Assets/Moonwatch/moonwatch_greens.bytes，运行时 MoonwatchGreens 按块拼网格。这里盯住：
  1. 生成器的 KINDS 与 C# 的 Kind 同序；部署清单带上这份表；
  2. 表在场时逐株核对（本机才有设计导出）：不长在水里、路上、走不到的地方，不挡箱子、机关和人，头目空场没有高秆；
  3. 高秆格与高秆株对得上：标了能藏的地方，跟前一定看得见高秆；
  4. 没有碰撞体、每帧最多补一块、退图销毁网格与材质；
  5. 藏身只挂主角自己的 VisableDistanceFactor，跑动、开枪、出丛子就摘，退图摘掉并退订。
"""
import json
import re
import struct
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
GREENS, MESH = "Moonwatch/MoonwatchGreens.cs", "Moonwatch/MoonwatchGreensMesh.cs"
HIDE, COUNTRY = "Moonwatch/MoonwatchHide.cs", "Moonwatch/MoonwatchCountryside.cs"
TABLE = ROOT / "Assets/Moonwatch/moonwatch_greens.bytes"
EXPORT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
MARKERS = ROOT / "ArtSource/Moonwatch/markers.json"
TALL = {"Corn", "Rape", "Reed", "Tea"}


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def kinds():
    tool = (ROOT / "tools/build_moonwatch_greens.py").read_text(encoding="utf-8")
    listed = re.findall(r'"(\w+)"', re.search(r"^KINDS = \((.+?)\)$", tool, re.M).group(1))
    enum = [n.strip() for n in re.search(r"internal enum Kind \{([^}]+)\}", source(GREENS)).group(1).split(",")]
    assert listed == enum, "生成器 KINDS 与 MoonwatchGreens.Kind 不同序：%s / %s" % (listed, enum)
    tall = set(re.findall(r'"(\w+)"', re.search(r"^TALL = \{(.+?)\}$", tool, re.M).group(1)))
    show = body(GREENS, "private void Show(Vector2Int key)")
    high = set(re.findall(r"kind == Kind\.(\w+)", re.search(r"bool high = ([^;]+);", show).group(1)))
    assert tall == high == TALL, "高秆种类两边不一致：%s / %s" % (sorted(tall), sorted(high))
    return enum


def check_code():
    code = source(GREENS) + source(MESH)
    for banned in ("Collider", "FindObjectsOfType", "Resources.", "MonoBehaviour"):
        assert banned not in code, "植被不建碰撞、不做全场查找、不挂组件回调：" + banned
    ctor = body(GREENS, "internal MoonwatchGreens(Transform world, MoonwatchSurface surface)")
    assert "if (!File.Exists(file)) throw new InvalidOperationException(" in ctor, GREENS + " 缺表须当场失败"
    assert 'material = surface.Make("MoonwatchGreens", MoonwatchSurface.Leaves);' in ctor and 'material.SetFloat("_Packed", 1f);' in ctor, \
        GREENS + " 植被和场景用同一个着色器（缺着色器由 MoonwatchSurface 当场失败）"
    tick = body(GREENS, "internal void Tick(Vector3 focus, bool visible)")
    assert "if (complete && moved < 1f) return;" in tick, GREENS + " 站着不动须 O(1) 早返"
    assert "if (!complete) Show(next); } while (jumped && !complete);" in tick, GREENS + " 平时每帧最多补一块，传送当帧补齐"
    dispose = body(GREENS, "public void Dispose()")
    for piece in ("foreach (var tile in shown.Values) Release(tile);", "foreach (var tile in spare) Release(tile);",
                  "UnityEngine.Object.Destroy(root)", "UnityEngine.Object.Destroy(material)"):
        assert piece in dispose, GREENS + " Dispose 须销毁网格、根和材质：" + piece
    hide = body(HIDE, "internal bool Tick(bool covered)")
    assert "bool hidden = covered && !player.Running && Time.time >= ready;" in hide, HIDE + " 藏身条件"
    assert 'sight.Apply(player.CharacterItem, "VisableDistanceFactor", Seen - 1f, hidden);' in hide, HIDE + " 只挂主角自己的可见距离"
    text = source(HIDE)
    assert text.count("player.OnShootEvent += Fired;") == 1 and "if (player) player.OnShootEvent -= Fired;" in body(
        HIDE, "public void Dispose()") and "sight.Remove();" in body(HIDE, "public void Dispose()"), HIDE + " 退图须摘修饰并退订"
    seen = float(re.search(r"internal const float Seen = ([\d.]+)f;", text).group(1))
    assert .3 <= seen <= .6, HIDE + " 藏身后的可见距离系数越界：%s" % seen


def check_wiring():
    session = "Moonwatch/MoonwatchSession.cs"
    build = body(session, "private IEnumerator Build(")
    assert build.count("BindCountryside();") == 1 and build.index("BindCountryside();") < build.index("foreach (object step in FitReaches())"), (
        "田野内容须在够得着校正之前绑定")
    update = body(session, "private void Update()")
    focus = update.index("world.Focus(player.transform.position")
    assert update.count("TickCountryside(advance);") == 1 and update.index("TickCountryside(advance);") > focus, "植被须在换层之后推进"
    clean = body(session, "private void Cleanup(string reason)")
    assert clean.count('Safe("countryside", EndCountryside);') == 1, "退图须释放田野内容"
    assert clean.index('Safe("countryside", EndCountryside);') < clean.index("world.Dispose()"), "植被须先于世界释放"
    end = body(COUNTRY, "private void EndCountryside()")
    assert "hide.Dispose();" in end and "greens.Dispose();" in end, COUNTRY + " 退图须释放藏身与植被"
    watch = body("Moonwatch/MoonwatchWatch.cs", "private void WatchPost(Post p, float distance)")
    assert "Mathf.Max(6, p.AI.sightDistance) * (hide != null ? hide.Factor : 1f)" in watch, "岗哨目视须吃藏身系数"
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    for name in ("MoonwatchGreens", "MoonwatchGreensMesh", "MoonwatchHide", "MoonwatchCountryside"):
        assert len(re.findall(r"^echo\(Moonwatch\\%s\.cs\s*$" % name, bat, re.M)) == 1, "compile_official.bat 须登记 " + name
    assert "moonwatch_greens.bytes) do (" in bat, "compile_official.bat 须部署植被表"
    # 独立联机版保留 BossRush.dll 的程序集名。部署路径必须跟随联机入口。
    assert re.findall(r"(?im)^set MOD_FOLDER=([^\r\n]+)$", bat) == ["BossRushCoop"], "联机目录须唯一且明确"
    destination = r"%GAME_PATH%\Duckov_Data\Mods\%MOD_FOLDER%\Assets\Moonwatch"
    assert (r'copy /Y "Assets\Moonwatch\%%F" "' + destination + r'\%%F"') in bat, "植被表须复制到联机目录"
    check = r'fc /b "Assets\Moonwatch\moonwatch_greens.bytes" "' + destination + r'\moonwatch_greens.bytes"'
    after = bat.split("moonwatch_greens.bytes) do (", 1)[1].partition(check)[2]
    assert re.match(r'\s*>nul\s+if errorlevel 1 \(\s+echo [^\n]+\s+set "BUILD_EXIT_CODE=1"', after), \
        "植被表是进图必需文件，部署后缺失或内容不一致须返回失败"


def check_table(names):
    if not TABLE.exists() or not (EXPORT / "grid_flag.u8").exists():
        return "table SKIP (local-only data absent)"
    import numpy as np
    blob = TABLE.read_bytes()
    magic, size, count = struct.unpack_from("<4sHH", blob)
    assert magic == b"MWG1" and size == 16, "植被表头"
    plant = np.dtype([("k", "u1"), ("a", "u1"), ("s", "u1"), ("t", "u1"), ("x", "<u2"), ("z", "<u2"), ("y", "<i2")])
    at, parts, seen = 8, [], set()
    for _ in range(count):
        cx, cz, n = struct.unpack_from("<hhH", blob, at)
        assert (cx, cz) not in seen and 0 < n <= 1600, "块重复或单块过密：%s %s" % ((cx, cz), n)
        seen.add((cx, cz))
        rows = np.frombuffer(blob, plant, n, at + 6)
        parts.append(np.stack([rows["k"].astype(float), (cx + rows["x"] / 65536) * size, (cz + rows["z"] / 65536) * size,
                               rows["y"] / 100], 1))
        at += 6 + n * plant.itemsize
    kind, x, z, y = np.concatenate(parts).T
    tag, x0, z0, wide, deep = struct.unpack_from("<4shhHH", blob, at)
    assert tag == b"COVR" and at + 12 + (wide * deep + 7) // 8 == len(blob), "高秆格尾块"
    cover = np.unpackbits(np.frombuffer(blob, "u1", offset=at + 12), bitorder="little")[:wide * deep].reshape(deep, wide) > 0
    assert set(kind.astype(int)) == set(range(len(names))), "每种植物都要用上"

    def grid(name, dtype="u1"):
        return np.fromfile(EXPORT / name, dtype).reshape(2400, 2880)

    i, j = ((x + 248) * 4).astype(int), ((z + 410) * 4).astype(int)
    flag, water = grid("grid_flag.u8"), grid("water_base.u8")
    road = np.fromfile(EXPORT / "terrain_splat.u8", "u1").reshape(2400, 2880, 4).max(2)
    assert not (flag[j, i] & 3).any(), "有植被长在走不进去的格子上"
    assert not water[j, i].any(), "有植被长在常水位里"
    assert road[j, i].max() <= 24, "有植被长在路面上"
    assert np.abs(grid("grid_height.f32", "<f4")[j, i] - y).max() < .02, "有植被没贴地"
    tall = np.isin(kind, [names.index(n) for n in TALL])
    # 藏身格跟前 1.5 m 内必有高秆，不会空地上突然隐身。
    from scipy.spatial import cKDTree
    cells = np.argwhere(cover)
    near = cKDTree(np.stack([x[tall], z[tall]], 1)).query(np.stack([cells[:, 1] + x0 + .5, cells[:, 0] + z0 + .5], 1))[0]
    assert near.max() < 1.6, "有藏身格离最近的高秆 %.2f m" % near.max()
    room = {"box": 1.4, "pile": 1.2, "device": 1.4, "clue": 1.4, "npc": 2.4, "exit": 4.9}
    marks = [m for m in json.loads(MARKERS.read_text(encoding="utf-8")) if m["layer"] == "main" and m["region"] == "main"]
    every, high = cKDTree(np.stack([x, z], 1)), cKDTree(np.stack([x[tall], z[tall]], 1))
    for m in marks:
        if m["type"] in room:
            assert not every.query_ball_point((m["x"], m["z"]), room[m["type"]]), "植被挡住 " + m["key"]
        if m["type"] in ("boss", "exit"):
            assert not high.query_ball_point((m["x"], m["z"]), 12.5), "头目空场或撤离点里有高秆 " + m["key"]
    return "%d plants, %d chunks, %d m2 cover" % (len(kind), count, cover.sum())


def main():
    names = kinds()
    check_code()
    check_wiring()
    print("MoonwatchGreensGuard: PASS (" + check_table(names) + ")")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchGreensGuard: FAIL - " + str(error))
        sys.exit(1)
