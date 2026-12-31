"""望月川搜刮圈层（2026-12-17）：普通箱按离地区中心的远近抽件数与品质，特殊箱保底格不变、其余格不低于同圈普通格。

品质表、件数与中心点的数值由执行回归 tests/fixtures/MoonwatchRules 核对；本守卫钉 Fill 的调用点、保底顺序、
子弹堆数、单件上限与读条预热，挡住「规则函数还在、Fill 不再用它」和「圈层把保底格覆盖掉」。
"""
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
LOOT = "Moonwatch/MoonwatchLoot.cs"
SESSION = "Moonwatch/MoonwatchSession.cs"


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def once(code, piece, why):
    assert code.count(piece) == 1, why + "：" + piece


def check_fill():
    fill = body(LOOT, "private bool Fill(Cabinet box, InteractableLootbox loot)")
    ring = "int ring = MoonwatchLootRules.Ring(box.Id, box.Position.x, box.Position.z);"
    once(fill, ring, "Fill 须按箱子自己的位置取圈层")
    once(fill, "bool plain = !rear && (kit || k == Kind.Outer || k == Kind.Supply || k == Kind.Pile);", "普通箱范围")
    once(fill, "bool raised = !plain && k != Kind.Swept && k != Kind.Shards && k != Kind.Convoy;", "事件箱不吃圈层")
    once(fill, "if (plain) count = roll.Next(MoonwatchLootRules.MinCount(shape, ring), MoonwatchLootRules.MaxCount(shape, ring) + 1);",
         "普通箱件数按圈层")
    plain = "if (plain) grade = MoonwatchLootRules.Grade(k == Kind.Pile ? ring - 1 : ring, roll.Next(100));"
    kit = "grade = MoonwatchLootRules.Kit(ring, roll.Next(7));"
    lucky = "if (i == 0 && roll.Next(100) < MoonwatchLootRules.Lucky(ring)) grade = Math.Max(grade, 4);"
    red = "if (box.Red || k == Kind.Vault) grade = MoonwatchRules.Red(roll.Next(100));"
    floor = "else if (premium || k == Kind.Risk || k == Kind.Crew) grade = 4;"
    rear = "if (rear) grade = i == 0 ? MoonwatchRules.Red(roll.Next(100)) : MoonwatchRules.Voyage(roll.Next(100));"
    raised = "if (raised && i > 0) grade = Math.Max(grade, MoonwatchLootRules.Grade(ring, roll.Next(100)));"
    pick = "int id = clinic && i < 2 ? (i == 0 ? 10 : 17) : PickGood(cat, grade, roll, used);"
    for piece in (plain, kit, lucky, red, floor, rear, raised, pick):
        once(fill, piece, "Fill 缺少或重复")
    order = [fill.index(p) for p in (ring, plain, kit, red, rear, raised, pick)]
    assert order == sorted(order), "Fill 次序须为：取圈层 → 普通格 → 成套格 → 头格保底 → 当铺后库 → 特殊箱抬档 → 抽物品"
    once(fill, "int amount = id != 0 && Rounds(id) ? roll.Next(MoonwatchLootRules.RoundsMin, MoonwatchLootRules.RoundsMax + 1) : 1;",
         "子弹一格一堆")
    once(fill, "if (id == 0 || !SkyIslandRewardCrate.AddOfficialStack(loot, id, amount, log, box.Id)) return false;", "按堆数装箱")
    assert 'return prefab && prefab.Tags != null && prefab.Tags.Contains("Bullet");' in body(LOOT, "internal static bool Rounds(int id)"), (
        "Rounds 须按官方 Bullet 标签判断")
    good = body(LOOT, "internal static int PickGood(Cat kind, int grade, System.Random stream, HashSet<int> used)")
    for piece in ("prefab.Quality != grade || prefab.Value > 100000",
                  'prefab.Tags.Contains("Key") || prefab.Tags.Contains("SpecialKey")'):
        assert piece in good, "PickGood 须保留单件上限与钥匙排除：" + piece
    for path in sorted((ROOT / "Moonwatch").glob("*.cs")):
        code = source(path.relative_to(ROOT).as_posix())
        for old in ("MoonwatchRules.OldStreet", "MoonwatchFieldRules.Ordinary"):
            assert old not in code, path.name + " 仍在用旧的不分圈层品质表 " + old


def check_rules():
    rules = source("Moonwatch/MoonwatchRules.cs")
    cls = method_body(rules, "internal static class MoonwatchLootRules")
    assert cls, "MoonwatchRules.cs 缺少 MoonwatchLootRules"
    rows = re.findall(r"(-?\d+), (-?\d+), (\d+), (\d+),", method_body(cls, "internal static readonly float[] Hearts =") or "")
    assert len(rows) == 7 and all(int(r0) < int(r1) for _, _, r0, r1 in rows), "中心点须为七行，每行中心半径小于腹地半径"


def check_prewarm():
    warm = body(LOOT, "internal static IEnumerator WarmLoot()")
    for piece in ("IEnumerator sky = SkyIslandLootPools.Prewarm();", "while (sky.MoveNext()) yield return sky.Current;",
                  "if (SkyIslandLootPools.IsCategoryCached(kind, grade, grade)) continue;",
                  "SkyIslandLootPools.GetCategoryBand(kind, grade, grade); yield return null;", "grade <= 6"):
        assert piece in warm, "WarmLoot 须先透传天空岛预热、再逐帧建单档类别池：" + piece
    once(body(SESSION, "private IEnumerator Build("), 'Safe("loot_prewarm", delegate { warm = WarmLoot(); });',
         "会话读条须走 WarmLoot")


def main():
    check_fill()
    check_rules()
    check_prewarm()
    print("MoonwatchLootRingGuard: PASS (ring-based counts and grades, guarantees kept, rounds stacked, pools prewarmed)")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchLootRingGuard: FAIL - " + str(error))
        sys.exit(1)
