#!/usr/bin/env python3
"""DonorItemsGuard — 捐赠物品（照泰拉瑞亚灾厄 Mod 的 Dedicated content）三处对账。

1. 登记表只有一处：Integration/Items/DonorItems.cs 的 Entries，每条是 BossRushItemIds 常量 + 献给对象 + 中英理由；
   常量在 Config/ConfigItemIds.cs 有号、不重复。标签文字钉死「— 捐赠物品 —」/「- Donor Item -」，颜色是 #RRGGBB。
2. 物品说明：每件登记物品的 Config（引用该常量、声明 DisplayNameCN / DisplayNameEN 的那份）的中英说明
   都经 DonorItems.WithTagCN / WithTagEN 包裹，标签落在说明最后一行。
3. Wiki：游戏内 WikiContent 与在线 wiki-site 的「捐赠物品」专页（中英各一）逐条列出物品名与献给对象，条数与登记表一致；
   catalog.tsv 把专页登记在独立的 donor 类目（owner 2026-11-29：冒险者日志里单独一类、排在更新日志上面一格），
   entry-map.mjs 把它映射到站点顶层 donor-items.md；每件物品自己的装备页写明献给对象并指回专页。
4. 不写金额（owner 2026-11-27 拍板，同灾厄）：专页与物品页里不得出现「数字 + 元 / 块 / RMB」或「¥ / $ + 数字」一类金额。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REGISTRY = "Integration/Items/DonorItems.cs"
PAGES = {
    "zh": ["WikiContent/zh/system__donor_items.md", "wiki-site/docs/donor-items.md"],
    "en": ["WikiContent/en/system__donor_items.md", "wiki-site/docs/en/donor-items.md"],
}
LIST_HEADING = {"zh": "物品清单", "en": "Item list"}
DEDICATED = {"zh": "献给「{donor}」", "en": "Dedicated to 「{donor}」"}
MONEY = re.compile(r"\d+(?:\.\d+)?\s*(?:元|块钱|块|RMB|CNY|USD|美元|刀)|[¥￥$]\s*\d")


def read(path, clean=True):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return None
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        text = fh.read()
    return clean_source(text) if clean and full.endswith(".cs") else text


def compact(text):
    return re.sub(r"\s+", "", text or "")


def section(markdown, heading):
    """取 `#+ heading` 到下一个同级或更高级标题之间的正文。"""
    lines = markdown.replace("\r\n", "\n").split("\n")
    out, level = None, 0
    for line in lines:
        m = re.match(r"^(#+)\s+(.*?)\s*$", line)
        if m and out is None and m.group(2) == heading:
            out, level = [], len(m.group(1))
            continue
        if m and out is not None and len(m.group(1)) <= level:
            break
        if out is not None:
            out.append(line)
    return "\n".join(out) if out is not None else None


def item_configs(const_name):
    """引用该常量、同时声明 DisplayNameCN 的 Config 源码（物品自己的配置）。"""
    hits = []
    for base, _dirs, files in os.walk(os.path.join(ROOT, "Integration")):
        for name in files:
            if not name.endswith(".cs"):
                continue
            rel = os.path.relpath(os.path.join(base, name), ROOT).replace("\\", "/")
            if rel == REGISTRY:
                continue
            source = read(rel)
            if (source and re.search(r"\bBossRushItemIds\." + const_name + r"\b", source)
                    and re.search(r"\bconst\s+string\s+DisplayNameCN\s*=", source)):
                hits.append((rel, source))
    return hits


def string_const(source, name):
    m = re.search(r"\bconst\s+string\s+" + name + r'\s*=\s*"([^"]*)"\s*;', source)
    return m.group(1) if m else None


def property_body(source, name):
    at = source.find("static string " + name)
    if at < 0:
        return ""
    brace = source.find("{", at)
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                body = compact(source[brace + 1:i])
                return body[len("get{"):] if body.startswith("get{") else body
    return ""


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    registry = read(REGISTRY)
    if registry is None:
        print("FAIL DonorItemsGuard\n  [File] 缺少 " + REGISTRY)
        return 1
    reg = compact(registry)
    require('internalconststringTagCN="—捐赠物品—";' in reg, "[标签] TagCN 必须是「— 捐赠物品 —」")
    require('internalconststringTagEN="-DonorItem-";' in reg, "[标签] TagEN 必须是「- Donor Item -」")
    color = re.search(r'internal\s+const\s+string\s+TagColor\s*=\s*"([^"]*)"', registry)
    require(color is not None and re.fullmatch(r"#[0-9A-Fa-f]{6}", color.group(1)) is not None, "[标签] TagColor 必须是 #RRGGBB")
    require('returndescription+"\\n<color="+TagColor+">"+TagCN+"</color>";' in reg, "[标签] WithTagCN 把暗红标签接在说明最后一行")
    require('returndescription+"\\n<color="+TagColor+">"+TagEN+"</color>";' in reg, "[标签] WithTagEN 把暗红标签接在说明最后一行")

    entry_re = re.compile(r'new\s+DonorItemEntry\(\s*BossRushItemIds\.(\w+)\s*,\s*"([^"]+)"\s*,\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\)')
    entries = entry_re.findall(registry)
    require(len(entries) >= 1, "[登记] DonorItems.Entries 里一条也解析不到")
    require(len(entries) == registry.count("new DonorItemEntry("), "[登记] 有 DonorItemEntry 写法解析不到（只认 BossRushItemIds 常量 + 三个字符串字面量）")
    ids_source = read("Config/ConfigItemIds.cs") or ""
    seen = set()
    resolved = []
    for const_name, donor, reason_cn, reason_en in entries:
        require(const_name not in seen, "[登记] 重复登记 " + const_name)
        seen.add(const_name)
        m = re.search(r"\bpublic\s+const\s+int\s+" + const_name + r"\s*=\s*(5\d{5})\s*;", ids_source)
        require(m is not None, "[登记] Config/ConfigItemIds.cs 缺少 " + const_name + " 的 500xxx 编号")
        configs = item_configs(const_name)
        require(len(configs) == 1, "[说明] " + const_name + " 应恰有一份声明 DisplayNameCN 的物品 Config，实际 " + str(len(configs)))
        if len(configs) != 1:
            continue
        rel, source = configs[0]
        name_cn, name_en = string_const(source, "DisplayNameCN"), string_const(source, "DisplayNameEN")
        require(name_cn and name_en, "[说明] " + rel + " 缺少 DisplayNameCN / DisplayNameEN 字面量")
        require(property_body(source, "DescriptionCN").startswith("returnDonorItems.WithTagCN("),
                "[说明] " + rel + " 的 DescriptionCN 必须整体经 DonorItems.WithTagCN 包裹")
        require(property_body(source, "DescriptionEN").startswith("returnDonorItems.WithTagEN("),
                "[说明] " + rel + " 的 DescriptionEN 必须整体经 DonorItems.WithTagEN 包裹")
        resolved.append((const_name, donor, name_cn or "", name_en or ""))

    names = {"zh": [r[2] for r in resolved], "en": [r[3] for r in resolved]}
    for lang, paths in PAGES.items():
        for path in paths:
            page = read(path, clean=False)
            require(page is not None, "[Wiki] 缺少专页 " + path)
            if page is None:
                continue
            require(MONEY.search(page) is None, "[金额] " + path + " 出现了金额写法：" + (MONEY.search(page).group(0) if MONEY.search(page) else ""))
            body = section(page, LIST_HEADING[lang])
            require(body is not None, "[Wiki] " + path + " 缺少「" + LIST_HEADING[lang] + "」小节")
            if body is None:
                continue
            bullets = [line for line in body.split("\n") if line.startswith("- **")]
            require(len(bullets) == len(resolved), "[Wiki] " + path + " 清单 " + str(len(bullets)) + " 条，登记表 " + str(len(resolved)) + " 条")
            for const_name, donor, name_cn, name_en in resolved:
                item = name_cn if lang == "zh" else name_en
                line = next((b for b in bullets if b.startswith("- **" + item + "** — ")), None)
                require(line is not None, "[Wiki] " + path + " 清单缺少 " + item)
                if line is not None:
                    require(DEDICATED[lang].format(donor=donor) in line, "[Wiki] " + path + " 的 " + item + " 没写献给「" + donor + "」")

    catalog = read("WikiContent/catalog.tsv", clean=False) or ""
    require(re.search(r"^donor\tsystem__donor_items\t捐赠物品\tDonor Items\t\d+\r?$", catalog, re.M) is not None,
            "[Wiki] catalog.tsv 缺少 donor 类目的 system__donor_items 行")
    # 冒险者日志的类目按 catalog.tsv 里首次出现的顺序排：donor 必须紧挨在 changelog 前面。
    cats = []
    for row in catalog.splitlines()[1:]:
        cat = row.split("\t", 1)[0].strip()
        if cat and (not cats or cats[-1] != cat):
            cats.append(cat)
    require(cats.count("donor") == 1 and "changelog" in cats and cats.index("donor") + 1 == cats.index("changelog"),
            "[Wiki] catalog.tsv 里 donor 类目要连成一段、紧挨在 changelog 前面")
    require(re.search(r"'system__donor_items':\s*'donor-items\.md'", read("wiki-site/scripts/entry-map.mjs", clean=False) or "") is not None,
            "[Wiki] entry-map.mjs 要把 system__donor_items 映射到站点顶层 donor-items.md")

    # 物品自己的页：首行标题是物品名，正文写明献给谁、指回专页，也不写金额。
    for const_name, donor, name_cn, name_en in resolved:
        for lang, item, link in (("zh", name_cn, "捐赠物品"), ("en", name_en, "Donor Item")):
            pages = []
            for base, _dirs, files in os.walk(os.path.join(ROOT, "WikiContent", lang)):
                for name in files:
                    if name.endswith(".md") and not name.startswith("changelog__") and name != "system__donor_items.md":
                        full = os.path.join(base, name)
                        with io.open(full, "r", encoding="utf-8-sig") as fh:
                            text = fh.read()
                        if text.split("\n", 1)[0].strip() == "## " + item:
                            pages.append((os.path.relpath(full, ROOT).replace("\\", "/"), text))
            require(len(pages) == 1, "[Wiki] " + lang + " 应恰有一页以「## " + item + "」开头，实际 " + str(len(pages)))
            if lang == "zh" and len(pages) == 1:
                # 冒险家日志的「捐赠物品」类下也要列出这件物品自己的那一篇（owner 2026-11-29）。
                page_id = os.path.splitext(os.path.basename(pages[0][0]))[0]
                require(re.search(r"^donor\t" + re.escape(page_id) + r"\t", catalog, re.M) is not None,
                        "[Wiki] catalog.tsv 的 donor 类目没有列出 " + page_id)
            for rel, text in pages:
                require("「" + donor + "」" in text, "[Wiki] " + rel + " 没写献给「" + donor + "」")
                require(link in text, "[Wiki] " + rel + " 没有指回「" + link + "」")
                require(MONEY.search(text) is None, "[金额] " + rel + " 出现了金额写法")

    if errors:
        print("FAIL DonorItemsGuard")
        for error in errors:
            print("  - " + error)
        return 1
    print("PASS DonorItemsGuard (" + str(len(resolved)) + " 件捐赠物品)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
