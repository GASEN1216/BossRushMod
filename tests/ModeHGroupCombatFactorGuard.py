"""
ModeHGroupCombatFactorGuard — 鸭王杯群战里自定义 Boss 的 AI 互打系数（2026-12-09）。

官方 Health.Hurt 对 AI 打 AI 的伤害乘「攻击方 ÷ 受击方」的 aiCombatFactor。鸭王杯的官方 Boss 在生成桥里统一是 1，
龙王、龙裔从官方 Boss_Red 克隆来是 30：隔离副本实测龙王单只 16 秒打光 25 只官方 Boss，龙王那边押注必赢。

本守卫钉住：
  - 自定义 Boss 准备好、加进单位表之前先按 ModeHGroupConfig.CustomAiCombatFactor 改系数；
  - 龙王「孩儿护我」召唤的龙裔在登记进单位表之前同样改；
  - 只改 nameKey 是三只自定义 Boss 的 preset（托管工厂每只单独克隆），女巫的幽灵随从用的官方共享 preset 不碰。
另钉一条（2026-12-10 复审）：建池后「官方 Boss 进了池才缓存」那道门只数宿主预设表来的条目——小明与百兽志物种不靠这张表，
算进去的话门恒为真，表没就绪时会把没有官方 Boss 的池子缓存一整局。
抽队规则（1% 龙王局、平时不出龙王）由回归 tests/fixtures/ModeHGroupRoster 跑真实代码覆盖，这里不重复。
每条断言都有内置变异探针，探针必须让 check() 转红，否则本守卫自己判失败。
"""
import os
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(REPO_ROOT, "tests"))

from cs_source_util import clean_source  # noqa: E402
from ModeHOneClickFlowGuard import method_body  # noqa: E402

FLOW = "ModeH/ModeHRuntimeModule_GroupFlow.cs"


def read(path):
    with open(path, "r", encoding="utf-8-sig") as handle:
        return handle.read().replace("\r\n", "\n")


def check(source):
    errors = []
    src = clean_source(source)

    def body(signature):
        text = method_body(src, signature)
        if text is None:
            errors.append("[%s] 找不到唯一的方法 %s" % (FLOW, signature))
            return ""
        return text

    prepare = body("private async UniTask PrepareGroupCustomUnitAsync(")
    add = prepare.find("battle.AddUnit(unit)")
    apply_primary = prepare.find("ApplyGroupCustomCombatFactor(character)")
    if apply_primary < 0 or add < 0 or apply_primary > add:
        errors.append("自定义 Boss 加进单位表之前要先 ApplyGroupCustomCombatFactor(character)")

    register = prepare.find("battle.RegisterAuxiliary(child")
    apply_child = prepare.find("ApplyGroupCustomCombatFactor(child)")
    if apply_child < 0 or register < 0 or apply_child > register:
        errors.append("召唤物登记进单位表之前要先 ApplyGroupCustomCombatFactor(child)（龙王召唤的龙裔也是系数 30）")

    apply = body("private static void ApplyGroupCustomCombatFactor(CharacterMainControl character)")
    if "ModeHGroupPool.IsCustomKey(preset.nameKey)" not in apply:
        errors.append("只改三只自定义 Boss 的 preset：女巫的幽灵随从用官方共享 preset，改了会污染全局")
    if "preset.aiCombatFactor = ModeHGroupConfig.CustomAiCombatFactor(preset.nameKey)" not in apply:
        errors.append("系数取 ModeHGroupConfig.CustomAiCombatFactor，不在调用点写死")

    official = body("private static int CountOfficial(List<ModeHGroupEntry> pool)")
    for need, why in (("!pool[i].IsCustom", "自定义三只"), ("!pool[i].IsBeast", "百兽志物种"),
                      ("pool[i].Key != ModeHGroupConfig.XiaoMingKey", "小明")):
        if need not in official:
            errors.append("CountOfficial 要排除%s（%s）：它不靠宿主预设表，算进去「表没就绪就重建」那道门恒为真" % (why, need))
    if "CountOfficial(_groupPool) > 0" not in body("private List<ModeHGroupEntry> EnsureGroupPool()"):
        errors.append("EnsureGroupPool 只在池里有宿主表来的官方 Boss 时才复用缓存")
    return errors


PROBES = [
    ("                ApplyGroupCustomCombatFactor(character);\n", ""),
    ("                    ApplyGroupCustomCombatFactor(child); // 龙王「孩儿护我」召唤的龙裔\n", ""),
    ("if (preset != null && ModeHGroupPool.IsCustomKey(preset.nameKey))", "if (preset != null)"),
    ("preset.aiCombatFactor = ModeHGroupConfig.CustomAiCombatFactor(preset.nameKey);", "preset.aiCombatFactor = 1f;"),
    (" && !pool[i].IsBeast", ""),
    (" && pool[i].Key != ModeHGroupConfig.XiaoMingKey", ""),
    ("CountOfficial(_groupPool) > 0) return _groupPool;", "true) return _groupPool;"),
]


def main():
    source = read(os.path.join(REPO_ROOT, FLOW))
    errors = check(source)
    for before, after in PROBES:
        if source.count(before) != 1:
            errors.append("[probe] 变异锚点不唯一或失效: %r" % before[:70])
            continue
        if not check(source.replace(before, after, 1)):
            errors.append("[probe] 变异没被抓住: %r" % before[:70])
    if errors:
        print("ModeHGroupCombatFactorGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("ModeHGroupCombatFactorGuard: PASS (%d probes)" % len(PROBES))
    return 0


if __name__ == "__main__":
    sys.exit(main())
