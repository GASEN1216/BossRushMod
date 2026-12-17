#!/usr/bin/env python3
"""
DragonKingChildSpawnCancellationGuard — 龙王孩儿护我生成取消守卫（规格 §20 第 18 条）。

不变式：
- 10 秒超时：龙裔异步生成等待循环 waitTime < 10f，超时不得无限挂起；
- 父失效与 late result 撤销/定点清理：生成失败（spawnedDescendant == null）
  走 TriggerLinkedDeath 联动死亡并 yield break；
- 子亡父随：OnDescendantDeath 触发 TriggerLinkedDeath；
- 仅 Mode G 传播 linked kill credit：契约侧 CreateModeGPrimary 冻结
  PreserveLinkedKillAttribution=true（Mode G 主 Boss 保留联动击杀来源），
  且该开关必须有 Mode G 消费点（把联动击杀来源归因给玩家）。
"""
import os
import re
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CHILD_PROTECTION = os.path.join(REPO_ROOT, "Integration", "DragonKing",
                                "DragonKingAbilityController_ChildProtection.cs")
CONTRACTS = os.path.join(REPO_ROOT, "Utilities", "ManagedBossSpawnContracts.cs")


def read(path, errors):
    if not os.path.exists(path):
        errors.append("文件不存在: " + os.path.relpath(path, REPO_ROOT))
        return ""
    with open(path, "r", encoding="utf-8", errors="replace") as fh:
        return fh.read()


def main():
    errors = []
    from cs_source_util import clean_source
    cp = clean_source(read(CHILD_PROTECTION, errors))
    contracts = read(CONTRACTS, errors)
    attack = read(os.path.join(REPO_ROOT, "Integration", "DragonKing",
                              "DragonKingAbilityController_AttackFlow.cs"), errors)
    hurt_start = attack.find("private void OnBossHurt(")
    protection_start = attack.find("if (isInChildProtection", hurt_start)
    hurt_gate = attack[hurt_start:protection_start] if protection_start > hurt_start >= 0 else ""
    for token in ("!isActiveAndEnabled", "bossCharacter == null", "bossHealth == null",
                  "bossHealth.IsDead", "CurrentPhase == DragonKingPhase.Dead", "return;"):
        if token not in hurt_gate:
            errors.append("[LateHurt] 已死亡/停用龙王不能因迟到 OnHurt 重启技能或回血: " + token)

    if cp:
        for token in ("requestActive = false;", "generation == childSpawnGeneration", "childSpawnGeneration++;", "isActiveCheck: isCurrent", "ReleaseChild(spawnedDescendant);", "handle.CleanupOnce(ManagedBossCleanupReason.OwnerInvalid);", "commit(prepared.Character, ManagedBossRole.PhaseProxy)"):
            if token not in cp:
                errors.append("[RequestOwner] missing cancellation/ownership statement: " + token)
        checks = [
            ("TenSecondTimeout",
             r"while \(!spawnCompleted && waitTime < 10f && isCurrent\(\)\)",
             "异步生成等待 10 秒超时（不得无限挂起）"),
            ("TimeoutIncrement",
             r"waitTime \+= Time\.deltaTime;",
             "超时计时按帧推进"),
            ("FailureLinkedDeath",
             r"if \(spawnedDescendant == null\)[\s\S]{0,300}?TriggerLinkedDeath\(\);"
             r"[\s\S]{0,80}?yield break;",
             "生成失败触发联动死亡并终止协程（late result 撤销路径）"),
            ("ChildDeathLinked",
             r"private void OnDescendantDeath\(DamageInfo damageInfo\)"
             r"[\s\S]{0,300}?TriggerLinkedDeath\(\);",
             "子亡父随：OnDescendantDeath 触发联动死亡"),
            ("LinkedDeathImpl",
             r"private void TriggerLinkedDeath\(\)",
             "TriggerLinkedDeath 实现存在"),
            # 2026-12-11 玩家反馈「不叫儿子出来、自己还无敌、只能退出」：护子序列或发弹循环被截断时的每秒兜底。
            ("WatchdogTicked",
             r"if \(isInChildProtection && Time\.time >= nextChildProtectionWatch\)[\s\S]{0,160}?TickChildProtectionWatchdog\(\);",
             "LateUpdate 每秒跑护子兜底"),
            ("WatchdogRestartsBolts",
             r"Time\.time - childProtectionBoltBeat <= stale\) return;[\s\S]{0,240}?StartCoroutine\(ChildProtectionBoltLoop\(\)\)",
             "龙裔活着但发弹循环停了要重启循环"),
            ("WatchdogNoChild",
             r"spawnedDescendant == null && Time\.time - childProtectionStartedAt < ChildProtectionNoChildSeconds\) return;[\s\S]{0,200}?TriggerLinkedDeath\(\);",
             "护子太久没有活着的龙裔要按召唤失败联动死亡"),
            ("FlyTimeout",
             r"currentY >= targetY \|\| Time\.time >= flyDeadline",
             "飞升要有超时，不能卡在半空"),
        ]
        for name, pattern, desc in checks:
            if not re.search(pattern, cp):
                errors.append("[{}] 不满足: {}".format(name, desc))

    if contracts:
        if not re.search(r"ctx\.PreserveLinkedKillAttribution = true;", contracts):
            errors.append("[AttributionFlag] CreateModeGPrimary 未冻结 PreserveLinkedKillAttribution=true")
        if not re.search(r"public bool PreserveLinkedKillAttribution;", contracts):
            errors.append("[AttributionField] 契约缺少 PreserveLinkedKillAttribution 开关")

    # 仅 Mode G 传播 linked kill credit：开关必须有 Mode G 消费点
    if contracts:
        consumer_found = False
        modeg_dir = os.path.join(REPO_ROOT, "ModeG")
        integration_dir = os.path.join(REPO_ROOT, "Integration")
        for base in (modeg_dir, integration_dir):
            for dirpath, _, filenames in os.walk(base):
                for f in filenames:
                    if not f.endswith(".cs"):
                        continue
                    try:
                        with open(os.path.join(dirpath, f), "r",
                                  encoding="utf-8", errors="replace") as fh:
                            text = fh.read()
                    except OSError:
                        continue
                    if "PreserveLinkedKillAttribution" in text:
                        consumer_found = True
                        break
                if consumer_found:
                    break
            if consumer_found:
                break
        if not consumer_found:
            errors.append("[AttributionConsumed] PreserveLinkedKillAttribution 无 Mode G/adapter 消费点，"
                          "linked kill credit 未传播（联动击杀来源无法归因给玩家）")

    if errors:
        print("DragonKingChildSpawnCancellationGuard: FAIL ({} errors)".format(len(errors)))
        for e in errors:
            print("  - " + e)
        return 1

    print("DragonKingChildSpawnCancellationGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
