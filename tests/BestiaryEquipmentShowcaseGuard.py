"""百兽志招牌与陈列的跨目录接线不变式。真实掉箱、画面和命中仍由实机验收。"""
from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def main():
    actors = source("Bestiary/BestiaryActors.cs")
    kit = source("Utilities/EnemyOutfitKit.cs")
    props = source("Bestiary/Body/BestiaryProps.cs")
    preview = source("DebugAndTools/BestiaryShowcase.cs")
    rules = source("Bestiary/BestiaryAbilityRules.cs")
    errors = []
    if "EnemyOutfitKit.EquipFixedWeapon(" not in actors or "slot.Plug(weapon" not in kit:
        errors.append("固定武器须从家族认领进入公开装备槽")
    if re.search(r"\b(GetField|GetProperty|WeaponKind|GetComponentsInChildren)\s*\(", kit) or "itemsToGenerate" in kit:
        errors.append("共享武器助手重新引入私有预设或运行时识别随机池")
    if "visuals.AddRenderer(renderer)" not in props or re.search(r"\.SetRenderers\s*\(", props):
        errors.append("招牌只登记已知网格，不走官方层级扫描")
    if "item.AgentUtilities.ActiveAgent" not in props or "agent.Item == item" not in props:
        errors.append("顶替外观须按官方槽物品取装备代理，避免隐藏同挂点耳机")
    kinds = set(re.findall(r"Kind\s*=\s*BestiaryAbilityKind\.(\w+)", rules))
    dispatched = set(re.findall(r"(?:case\s+|==\s*)BestiaryAbilityKind\.(\w+)", preview))
    if kinds - dispatched:
        errors.append("陈列未处理现用招式 " + ", ".join(sorted(kinds - dispatched)))
    if not re.search(r"if\s*\(hadDemos\)\s*performNextAt\s*=\s*now\s*\+\s*PerformGap", preview):
        errors.append("空闲帧不得不断延后下一只出招")
    for error in errors:
        print("FAIL: " + error)
    if not errors:
        print("PASS: BestiaryEquipmentShowcaseGuard (%d 种招式)" % len(kinds))
    return bool(errors)


if __name__ == "__main__":
    sys.exit(main())
