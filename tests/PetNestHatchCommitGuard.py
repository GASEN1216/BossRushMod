#!/usr/bin/env python3
"""
PetNestHatchCommitGuard — 遗种巢孵化 commit-before-reveal 守卫（实施计划 步骤 5）。

不变式：
- **commit-before-reveal**：孵化结果必须先落档再交给演出层。HatchService 因此
  不得 import 任何 View / UI 符号；演出层只读已 commit 的结果；
- **fail-closed 不消耗蛋**：血脉 KV 损坏、或已有血脉不在目录里时返回失败且不销毁蛋
  （官方 preset 改名会让老蛋血脉漂移，绝不能把玩家的蛋吞掉）；
- 先可逆摘蛋，候选包接管后销毁；原容器与新崽同批落盘后才揭晓；
- 凝蛋是单个候选包事务：扣遗魂、入巢与统计一次提交，拒绝时整体不变；
- roll 三层（天赋 ×2 / 性格 ×1 / 异色）走 PetNestTuning 常量，孵化即锁定；
- 天赋里的 PetCapcity 必须是常量加（格子数），不能按百分比。
"""
import os
import re
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(REPO_ROOT, "tests"))

from petnest_guard_util import read_petnest, report, strip_cs_comments  # noqa: E402

GUARD = "PetNestHatchCommitGuard"

# 演出 / UI 符号：HatchService 出现任何一个都说明 reveal 侵入了 commit 路径
FORBIDDEN_VIEW_SYMBOLS = [
    "PetNestHatchRevealView",
    "PetNestExpeditionRevealView",
    "PetNestCompanionHudView",
    "PetNestUI",
    "BossRushUI",
    "ZombieModeUIHelper",
    "UnityEngine.UI",
    "TMPro",
    "Canvas",
    "LotteryBox",
    "ItemPicker",
]


def main():
    errors = []

    text = read_petnest("PetNestHatchService.cs")
    if text is None:
        return report(GUARD, ["[File] 缺少 PetNest/PetNestHatchService.cs"])
    code = strip_cs_comments(text)

    # 1. commit-before-reveal：不得引用任何 View 符号
    for symbol in FORBIDDEN_VIEW_SYMBOLS:
        if symbol in code:
            errors.append("[commit-before-reveal] 孵化服务不得引用演出/UI 符号: " + symbol)

    # 2. fail-closed 不消耗蛋
    # 单枚入口只转发到核心（flush=true）；全部孵化走同一核心、flush=false，循环后整批落一次盘。
    entry = re.search(r"internal static bool TryHatchEgg\(Item egg, out PetNestHatchResult result, out string failureReasonId\)\s*\{\s*"
                      r"return TryHatchEggCore\(egg, true, out result, out failureReasonId\);\s*\}", code)
    if entry is None:
        errors.append("[入口] TryHatchEgg(Item, out PetNestHatchResult, out string) 必须只转发 TryHatchEggCore(egg, true, ...)")
    batch = re.search(r"internal static List<PetNestHatchResult> TryHatchAll\([\s\S]*?\n        \}", code)
    batch_body = batch.group(0) if batch else ""
    loop_pos = batch_body.find("TryHatchEggCore(eggs[i], false, out result, out reason)")
    batch_flush_pos = batch_body.find("PetNestSaveCoordinator.RequestAssetFlush(out flushError)")
    if loop_pos < 0 or batch_flush_pos < loop_pos or batch_body.count("RequestAssetFlush(") != 1 or "TryHatchEgg(" in batch_body:
        errors.append("[落盘] 全部孵化必须逐枚走 TryHatchEggCore(…, false, …)，循环后只落一次盘（CR-2026-10-18-006）")
    hatch = re.search(r"private static bool TryHatchEggCore\([\s\S]*?\n        \}", code)
    if hatch is None:
        errors.append("[入口] 缺少 TryHatchEggCore(Item, bool, out PetNestHatchResult, out string)")
    else:
        body = hatch.group(0)
        if 'failureReasonId = "lineage_unknown";' not in body:
            errors.append("[fail-closed] 血脉不可识别时必须给出 lineage_unknown 并保留蛋")
        # 血脉判定必须发生在消耗蛋之前
        resolver = re.search(r"internal static bool TryResolveEgg\([\s\S]*?\n        \}", code)
        if not resolver or not all(s in resolver.group(0) for s in (
                "RelicEggConfig.ReadLineage(egg)", "GetEntry(RelicEggConfig.VAR_LINEAGE)",
                "PetNestLineageCatalog.TryGet(key, out lineage)")):
            errors.append("[血脉] 只兼容确实缺键的旧任务蛋，已有血脉须查目录")
        lineage_pos = body.find("TryResolveEgg(egg, out lineageKey, out lineage)")
        consume_pos = body.find("TryConsumeEgg(egg)")
        if lineage_pos < 0 or consume_pos < 0:
            errors.append("[顺序] 无法定位血脉判定与消耗蛋的位置")
        elif lineage_pos > consume_pos:
            errors.append("[fail-closed] 血脉判定必须发生在消耗蛋之前")
        # 新崽入队前摘蛋，候选包暂不触发物理写盘。
        add_pos = body.find("PetNestService.TryCommitHatch(pet, 0, out failureReasonId, false)")
        if add_pos < 0:
            errors.append("[顺序] 孵化必须经 PetNestService.TryCommitHatch 入巢")
        elif add_pos > consume_pos:
            errors.append("[commit-before-reveal] 必须先入巢落档，成功后才消耗蛋")
        detach_pos = body.find("origin.RemoveAt(position, out removed)")
        flush_pos = body.find("flush && !PetNestSaveCoordinator.RequestAssetFlush(out failureReasonId)")
        if not 0 <= detach_pos < add_pos < consume_pos < flush_pos:
            errors.append("[原子性] 必须按摘蛋、候选接管、销毁、联合落盘顺序执行")
        if "origin.AddAt(egg, position)" not in body:
            errors.append("[回滚] 候选包拒绝时必须把蛋放回原容器")

    # 3. 凝蛋事务：同一候选包扣遗魂、入巢与统计，禁止两个独立提交。
    condense = re.search(r"internal static bool TryCondenseAndHatch\([\s\S]{0,2200}?\n        \}", code)
    if condense is None:
        errors.append("[入口] 缺少 TryCondenseAndHatch 入口")
    else:
        body = condense.group(0)
        if body.count("PetNestService.TryCommitHatch(pet, PetNestTuning.SoulsPerCondensedEgg,") != 1:
            errors.append("[事务] 凝蛋必须用含魂成本的单次孵化候选提交")
        for forbidden in ("TrySpendSouls(", "AddSouls(", "RecordHatch("):
            if forbidden in body:
                errors.append("[事务] 凝蛋不得拆分扣魂、退款或统计提交: " + forbidden)
    service = strip_cs_comments(read_petnest("PetNestService.cs") or "")
    transaction = re.search(r"internal static bool TryCommitHatch\([\s\S]*?\n        \}", service)
    if transaction is None:
        errors.append("[事务] 缺少 TryCommitHatch")
    else:
        body = transaction.group(0)
        positions = [body.find(token) for token in (
            "BeginCandidate(out failureReasonId)", "balance.souls -= soulCost;",
            "nest.pets.Add(pet);", "PetNestMuseumStats.TryStageHatch(pet)",
            "CommitCandidate(out failureReasonId, requestFlush)")]
        if min(positions) < 0 or positions != sorted(positions):
            errors.append("[事务] 扣魂、入巢、孵化统计必须在单候选包提交之前")

    # 4. roll 走常量且孵化即锁定
    for const in ["PetNestTuning.ShinyChance", "PetNestTuning.TalentRollCount",
                  "PetNestTuning.AllPersonalityIds", "PetNestTuning.SoulsPerCondensedEgg"]:
        if const not in code:
            errors.append("[数值归位] roll 必须走常量: " + const)

    # 5. PetCapcity 天赋必须是常量加（格子数）
    cap = re.search(r'MakeTalent\("[\w]+", "PetCapcity", [0-9.]+f, (true|false)\)', code)
    if cap is None:
        errors.append("[天赋] 天赋池缺少 PetCapcity 条目")
    elif cap.group(1) != "false":
        errors.append("[天赋] PetCapcity 是格子数，必须常量加而不是百分比")

    # 6. 天赋不重复抽
    if "indices.RemoveAt(slot);" not in code:
        errors.append("[roll] 出身天赋必须不重复抽取")

    return report(GUARD, errors)


if __name__ == "__main__":
    sys.exit(main())
