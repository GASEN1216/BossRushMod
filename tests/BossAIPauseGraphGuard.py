#!/usr/bin/env python3
"""头目共用停手（BossAIController.Pause / Resume）要真正停住官方行为树，并且按角色计数。

2026-12-18 之前 Pause 按 AICharacterController 上 BehaviourTree 类型的字段找「组件」去关，
可那些字段是图资源（ScriptableObject），`as Component` 永远是 null：一棵树都没停，
官方 FSM 照跑，头目边放招边开枪（望月川合龙班实机：收波途中端着 RPK 连开）。
owner 拍板「修，全部头目一起」。同日复审：同一角色可能有两个控制器（头目出招 + 望月川道具震晕），
各记各的会互相提前放开；暂停中倒下时静态事件订阅没人退。不变式：

1. 停手状态挂在角色上（BossAIPauseLease）：Pause 先记账（Holders++、IsPaused=true），第一个才真停——
   暂停 AI 子物体上的 NodeCanvas GraphOwner（只暂停不停用，只暂停正在跑、没被别人暂停的）、记下原状、订阅图的启停；
2. Resume 先减一层，别人还按着就返回；最后一个才真恢复：先退订再让自己暂停的图 StartBehaviour、清空记录；
   Cleanup 只减一层，最后一层 Release（退订、清记录，不恢复）；
3. 官方 SetPosition 会把角色关一下再开，GraphOwner.OnEnable 会重新 StartBehaviour：暂停期间订阅
   GraphOwner.onOwnerBehaviourStateChange，被重新启动的立刻再暂停；宿主销毁就 Release、倒下就退订，
   这两条判断写在名单过滤之前（倒下后它自己的图不一定再触发事件）；租约 OnDestroy 也 Release；
4. 不再回到「按字段找 BehaviourTree 组件」的旧写法。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
HELPERS = "Integration/DragonKing/DragonKingAbilityHelpers.cs"


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def strip_comments(code):
    code = re.sub(r"/\*[\s\S]*?\*/", "", code)
    return re.sub(r"//[^\n]*", "", code)


def body_of(code, signature):
    i = code.find(signature)
    if i < 0:
        return ""
    j = code.find("{", i)
    depth = 0
    for k in range(j, len(code)):
        if code[k] == "{":
            depth += 1
        elif code[k] == "}":
            depth -= 1
            if depth == 0:
                return code[j:k + 1]
    return ""


def main():
    errors = []
    code = strip_comments(read(HELPERS))
    cls = body_of(code, "public class BossAIController")
    lease = body_of(code, "internal sealed class BossAIPauseLease : MonoBehaviour")
    if not cls or not lease:
        print("BossAIPauseGraphGuard FAIL: 找不到 BossAIController 或 BossAIPauseLease")
        return 1

    pause = body_of(cls, "public void Pause()")
    resume = body_of(cls, "public void Resume(")
    pause_graphs = body_of(cls, "private void PauseGraphs()")
    resume_graphs = body_of(cls, "private void ResumeGraphs()")
    cleanup = body_of(cls, "public void Cleanup()")
    watch = body_of(lease, "internal void Watch(")
    release = body_of(lease, "internal void Release()")
    on_change = body_of(lease, "private void OnGraphStateChanged(")
    on_destroy = body_of(lease, "private void OnDestroy()")

    p_count, p_flag, p_first = pause.find("bool first = lease.Holders++ == 0;"), pause.find("IsPaused = true;"), pause.find("if (!first)")
    if p_count < 0 or p_flag < 0 or p_first < 0 or not (p_count < p_flag < p_first):
        errors.append("Pause 要先记账（lease.Holders++、IsPaused = true）再动手，只有第一个才真停")
    if "PauseGraphs();" not in pause or "lease.Watch(bossCharacter, true);" not in pause:
        errors.append("Pause（第一个）要暂停官方行为树并订阅图的启停")
    if "lease.SavedDefaultWeaponOut = cachedAI.defaultWeaponOut;" not in pause or "savedDefaultWeaponOut" in cls:
        errors.append("defaultWeaponOut 原值只记在角色的租约上，只记一次")
    if "--lease.Holders > 0" not in resume:
        errors.append("Resume 要先减一层，别处还按着就不恢复")
    if "ResumeGraphs();" not in resume:
        errors.append("Resume（最后一个）要调用 ResumeGraphs() 让行为树接着跑")
    r_unwatch, r_resume = resume.find("lease.Watch(bossCharacter, false);"), resume.find("ResumeGraphs();")
    if r_unwatch < 0 or r_resume < 0 or r_unwatch > r_resume:
        errors.append("Resume 要先退订再恢复，否则自己的 StartBehaviour 会被拦回暂停")
    if "GetComponentsInChildren<NodeCanvas.Framework.GraphOwner>(true)" not in pause_graphs \
            or ".PauseBehaviour()" not in pause_graphs or "lease.PausedGraphs.Add(owner)" not in pause_graphs:
        errors.append("PauseGraphs 要暂停 AI 子物体上的 GraphOwner 并记在租约上")
    if "!owner.isRunning || owner.isPaused" not in pause_graphs:
        errors.append("PauseGraphs 只暂停正在跑、还没被别人暂停的图（别人暂停的不归我们恢复）")
    if ".StartBehaviour()" not in resume_graphs or "lease.PausedGraphs.Clear()" not in resume_graphs:
        errors.append("ResumeGraphs 要对暂停过的图 StartBehaviour 并清空记录")
    if ".StopBehaviour(" in pause_graphs:
        errors.append("出招只暂停行为树，不能 StopBehaviour（那会重置官方状态机）")
    if "--lease.Holders <= 0) lease.Release();" not in cleanup:
        errors.append("Cleanup 只松一层，最后一层 Release（退订、清记录）")
    if "if (on == watching) return;" not in watch or "onOwnerBehaviourStateChange += OnGraphStateChanged" not in watch \
            or "onOwnerBehaviourStateChange -= OnGraphStateChanged" not in watch:
        errors.append("Watch 要幂等订阅 / 退订 GraphOwner.onOwnerBehaviourStateChange")
    if "Watch(character, false);" not in release or "PausedGraphs.Clear();" not in release:
        errors.append("Release 要退订并清空记录")
    if "Release();" not in on_destroy:
        errors.append("租约销毁时要 Release（静态事件不能挂着已销毁的角色）")
    c_gone = on_change.find("if (this == null || character == null) { Release(); return; }")
    c_dead = on_change.find("character.Health.IsDead) { Watch(character, false); return; }")
    c_filter = on_change.find("PausedGraphs.Contains(owner)")
    if c_gone < 0 or c_dead < 0 or c_filter < 0 or not (c_gone < c_filter and c_dead < c_filter):
        errors.append("宿主销毁就 Release、倒下就退订，这两条判断要写在名单过滤之前")
    if "owner.isRunning && !owner.isPaused) owner.PauseBehaviour()" not in on_change:
        errors.append("被重新启动的、我们暂停过的图要立刻再暂停")
    if "behaviourTrees" in cls or "as Component" in cls:
        errors.append("不要回到按 BehaviourTree 字段找组件的旧写法（图资源不是组件，永远找不到）")

    if errors:
        print("BossAIPauseGraphGuard FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("BossAIPauseGraphGuard PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
