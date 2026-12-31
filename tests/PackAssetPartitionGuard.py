#!/usr/bin/env python3
"""
PackAssetPartitionGuard：创意工坊拆分版的出包（阶段 3，tools/stage_workshop_items.py）。

出包脚本把一次正式部署得到的合集布局分进 19 个条目：合集、核心、17 个内容包。本守卫钉住：

1. 归属规则：packs.json 的每条 packAssets 都写了 files（出包时真正搬进包的文件），路径都在 Assets/ 下；
   assetOwners 的每条显式归属都有同包的 files 认领（盘点脚本和出包脚本不能各说各话）；
   用样本路径核对 assign：assetCore 与 carveOut 先留核心，files 进对应的包，其余留核心，
   根目录文件与 WikiContent 留核心。
2. 与 C# 的约定一致：edition.json 的文件名和内容能被 BossRushPacks 认成拆分版核心，pack.json
   的文件名与字段能被它读出包 id 与资源版本；空壳 info.ini 的 name 与包表的 infoName 相同。
3. 出包目录还在（Build/workshop-items/_report/manifest.json）且是按当前 packs.json 出的时，重做目录核对：
   每个文件恰好属于一个条目，核心加全部包与合集逐字节一致，包里的文件都由该包的 files 认领，
   各条目该有的 info.ini / preview.png / edition.json / pack.json / 空壳 DLL 都在，不带 Cache/。
   没出过包或 packs.json 改过之后，这一项跳过（Build/ 不进 git，也会被别的会话清掉）。
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
import stage_workshop_items as stage  # noqa: E402
import workshop_pack_stub as stub  # noqa: E402

PACKS_CS = ROOT / "Common" / "Packs" / "BossRushPacks.cs"
errors = []


def fail(message):
    errors.append(message)


def sample(pattern):
    """把 files / assetCore 的写法变成一个它会命中的具体路径。"""
    if not any(ch in pattern for ch in "*?["):
        return pattern + "/probe.bin" if "." not in pattern.rsplit("/", 1)[-1] else pattern
    return pattern.replace("**", "probe/x.bin").replace("*", "probe").replace("?", "p")


def check_rules(cfg, rules):
    pack_ids = {p["id"] for p in cfg["packs"]}
    files_by_pack = {}
    for entry in cfg.get("packAssets", []):
        unit = entry.get("unit", "?")
        if entry.get("pack") not in pack_ids or entry.get("pack") == "core":
            fail("packAssets " + unit + ": pack 必须是内容包")
            continue
        files = entry.get("files")
        if not files:
            fail("packAssets " + unit + ": 缺 files（出包时搬进包的文件）")
            continue
        for pattern in files:
            if not pattern.startswith("Assets/"):
                fail("packAssets " + unit + ": files 只能是 Assets/ 下的路径：" + pattern)
            files_by_pack.setdefault(entry["pack"], []).append(pattern)
            probe = sample(pattern)
            try:
                got = stage.assign(probe, rules)
            except stage.PartitionError as error:
                fail(str(error))
                continue
            if got != entry["pack"] and not any(rx.match(probe) for _, rx in rules[0]):
                fail("assign(" + probe + ") 应进 " + entry["pack"] + "，实际是 " + got)

    for item in cfg.get("assetOwners", []):
        covered = any(stage.glob_regex(pattern).match(sample(item["glob"]))
                      for pattern in files_by_pack.get(item["pack"], []))
        if not covered:
            fail("assetOwners " + item["glob"] + " 归 " + item["pack"] + "，但这个包的 packAssets files 没认领它")

    for item in cfg.get("assetCore", []):
        probe = sample(item["glob"])
        if stage.assign(probe, rules) != "core":
            fail("assetCore " + item["glob"] + " 的样本 " + probe + " 没留在核心")
    for path in cfg.get("carveOut", []):
        if stage.assign(path, rules) != "core":
            fail("carveOut " + path + " 没留在核心")

    fixed = {
        "BossRush.dll": "core",
        "WikiContent/catalog.tsv": "core",
        "Assets/Items/probe.png": "core",
        "Assets/Data/probe.json": "core",
        "Assets/arenas/moonwatch_raid": "moonwatch",
        "Assets/arenas/myriad_entry": "myriad-rooms",
        "Assets/arenas/myriad_raid": "myriad-rooms",
        "Assets/Myriad/myriad_gear": "core",
        "Assets/Myriad/myriad_surface": "core",
        "Assets/Sounds/Myriad/e03_imprint.wav": "core",
        "Assets/Sounds/Myriad/e04_stagger.wav": "core",
        "Assets/Sounds/Myriad/e05_exchange.wav": "core",
        "Assets/Sounds/Myriad/e06_bell.wav": "core",
        "Assets/Sounds/Myriad/p13_paper_hole.wav": "core",
        "Assets/Sounds/Myriad/p13_paper_hole_2.wav": "myriad-rooms",
        "Assets/Sounds/Myriad/p14_paper_shake.wav": "core",
        "Assets/Sounds/Myriad/b07_shadow_strike.wav": "core",
        "Assets/Sounds/Myriad/b15_abacus_seven.wav": "core",
        "Assets/Sounds/Myriad/probe.wav": "myriad-rooms",
        "Assets/Moonwatch/Models/mw_paper_moon.brcm": "core",
        "Assets/Moonwatch/Models/mw_probe.brcm": "moonwatch",
        "Assets/Sounds/Tidegate/sea_waves.wav": "core",
        "Assets/Collectibles/Models/myriad_gilt_cage.brcm": "core",
        "Assets/Collectibles/Models/myriad_drum_token.brcm": "core",
        "Assets/Collectibles/Models/myriad_kuang_plaque.brcm": "core",
        "Assets/Collectibles/Models/myriad_blank_plaque.brcm": "collectibles",
        "Assets/Collectibles/Models/mw_probe.brcm": "core",
        "Assets/Collectibles/Models/rare_dragon_pearl.brcm": "collectibles",
        "Assets/Sounds/BGM/probe.ogg": "core",
    }
    for rel, want in fixed.items():
        got = stage.assign(rel, rules)
        if got != want:
            fail("assign(" + rel + ") 应是 " + want + "，实际是 " + got)


def csharp_regex(name, text):
    m = re.search(name + r'\s*=\s*new Regex\("((?:[^"\\]|\\.)*)"\)', text)
    if not m:
        fail("BossRushPacks.cs: 找不到 " + name)
        return None
    return re.compile(m.group(1).replace('\\"', '"').replace("\\\\", "\\"))


def csharp_const(name, text):
    m = re.search(r"const string " + name + r'\s*=\s*"([^"]*)"', text)
    if not m:
        fail("BossRushPacks.cs: 找不到常量 " + name)
        return None
    return m.group(1)


def check_contract(cfg):
    text = PACKS_CS.read_text(encoding="utf-8")
    if csharp_const("EditionFileName", text) != stage.EDITION_FILE:
        fail("出包脚本的 EDITION_FILE 与 BossRushPacks.EditionFileName 不同")
    if csharp_const("PackFileName", text) != stage.PACK_FILE:
        fail("出包脚本的 PACK_FILE 与 BossRushPacks.PackFileName 不同")
    edition = csharp_regex("EditionField", text)
    if edition:
        m = edition.search(stage.EDITION_TEXT)
        if not m or m.group(1) != "core":
            fail("出包写的 edition.json 内容不会被 BossRushPacks 认成拆分版核心")
    id_field = csharp_regex("IdField", text)
    version_field = csharp_regex("VersionField", text)
    for pack in cfg["packs"]:
        if pack["id"] == "core":
            continue
        body = stub.pack_json_text(pack)
        if id_field and (not id_field.search(body) or id_field.search(body).group(1) != pack["id"]):
            fail(pack["id"] + ": pack.json 读不出包 id")
        if version_field and (not version_field.search(body) or int(version_field.search(body).group(1)) != pack["assetVersion"]):
            fail(pack["id"] + ": pack.json 读不出资源版本")
        ini = stub.info_ini_text(pack, cfg["packs"], "0.0.0", 1)
        values = dict(line.split(" = ", 1) for line in ini.splitlines() if " = " in line)
        if values.get("name") != pack["infoName"]:
            fail(pack["id"] + ": 空壳 info.ini 的 name 不是 " + pack["infoName"])
        for key in ("displayName", "description", "version", "tags"):
            if not values.get(key):
                fail(pack["id"] + ": 空壳 info.ini 缺 " + key + "（官方 ModManager 缺这几项就不认这个 Mod）")
        if values.get("publishedFileId") != "1":
            fail(pack["id"] + ": 给了工坊 ID 时 info.ini 要写 publishedFileId")
    core_ini = stage.CORE_INFO_INI.format(name=stage.CORE_NAME, zh="x", version="0", tags="t")
    if "name = BossRush\n" not in core_ini:
        fail("拆分版核心的 info.ini 必须与合集同名 BossRush（官方按 name 只加载一个、存档键相同）")


def check_staged(cfg, rules):
    manifest_path = stage.ITEMS / stage.REPORT / stage.MANIFEST
    if not manifest_path.is_file():
        print("  （没有出包目录，跳过目录核对）")
        return
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if manifest.get("packsJsonSha256") != stage.sha256(stage.PACKS_JSON):
        print("  （出包目录是按旧的 packs.json 出的，跳过目录核对；重新出包后再核）")
        return
    problems = stage.verify(stage.ITEMS, cfg, rules)
    for line in problems[:30]:
        fail("出包目录：" + line)
    if len(problems) > 30:
        fail("出包目录：另有 {} 处".format(len(problems) - 30))
    recorded = manifest.get("files", {})
    actual = {}
    for key, folder, inner, pack in stage.item_layout(cfg):
        if key == "merged":
            continue
        generated = stage.generated_names(key, pack)
        for rel in stage.walk(stage.ITEMS / folder / inner):
            if rel not in generated:
                actual[rel] = key
    if recorded != actual:
        fail("出包目录与 manifest.json 的文件清单不一致（出包后有人改过目录？重新出包）")


def main():
    cfg = stage.load_config()
    rules = stage.load_rules(cfg)
    check_rules(cfg, rules)
    check_contract(cfg)
    check_staged(cfg, rules)
    if errors:
        print("PackAssetPartitionGuard FAIL（" + str(len(errors)) + " 处）")
        for e in errors:
            print("  - " + e)
        return 1
    print("PackAssetPartitionGuard PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
