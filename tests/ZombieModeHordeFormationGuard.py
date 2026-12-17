#!/usr/bin/env python3
"""ZombieModeHordeFormationGuard — 丧尸模式尸团（尸墙 / 尸蛇 / 尸球 / 尸山）与四个组合技的接线不变式。

设计稿 docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md。规则数字与纯函数只在
ZombieMode/ZombieModeHordeRules.cs，执行回归 ZombieModeHordeRules 直接编译这份文件。

1. 每帧分发：ZombieModeRuntimeModule.TickZombieMode 在 Boss 控制器之后调 TickZombieModeHorde(deltaTime)；
   TickZombieModeHorde 先看战斗阶段，离开战斗阶段只让尸团化墨散去（EndWave），不往下跑。
2. 接管豁免：恢复监控循环里，尸团接管中的丧尸在卡死传送与叠罗汉拨离之前 continue，
   否则编队摆位会被当成卡死瞬移走。
3. 清理只有一个 owner：整局清理 CleanupZombieModeRunOnlyState 与模块 OnDestroy 都调 ResetZombieModeHorde()。
4. 表现物登记为本局临时物：HordeRegister 走 RegisterZombieModeRunOnlyObject。
5. HUD 与 Boss 联动：HUD 主文本拼尸团行；巨坦砸地通知尸山。
6. 本地化：尸团代码里出现的每个 BossRush_ZombieMode_Horde_ 键、以及四种形态的 Name_ 键，
   都在 Localization/ZombieModeHordeLocalization.cs 注入且中英都非空；注入入口挂在 InjectZombieModeLocalization。
7. 尸团文件没有静态可变字段（只允许 const 与 static readonly 的颜色、哈希、小数组），状态全在 runtime 实例上，
   随模块销毁。
8. 尸团与组合技不往丧尸头顶冒字（PopText）：出手是叫一声加脚下墨晕（owner：游玩里不要 AI 感）。
9. 摆不下不整波放弃：TickSchedule 失败只排下一次重找（不把 eventsLeft 清零）；Boss 召集两种都摆不下时放回队列。
   主角被尸群挤进洼地、林子边时整波没有尸团，是 12-08 实测出来的缺陷。
10. 尸蛇外壳转伤去重（复审 008）：外壳与里面那只被同一下碰到只算一次。转伤只经 Apply（转的时候 forwarding 挡住、
   不记成直接命中）；子弹走 ForwardBulletHit 当场定，近战与横扫 Hold 压着、TickActive 一开头 Flush；
   丧尸模式全局受击回调把直接命中经 horde.NoteMemberHurt 记进账本；收场 / 整局清理清账本。
11. 放大过的不再抽（复审 2026-12-10-012）：大块头 / 蛇头（HordePromoteBrute）与举盾者（HordeScaleModel）放大时立
   marker.HordeEnlarged，Pullable 跳过它；登记 marker 时复位（marker 随角色复用）。不然散团后还能被下一团抽去叠着放大。
12. 成型特效在 OnFormed 之后（复审 2026-12-10-014）：尸球、尸山在 OnFormed 里 BackOff 挪中心，尘浪要落在挪过的位置。
13. 尸堆集结期预合成（复审 2026-12-10-013）：姿势库定下后 PlanPrebuild，之后每帧 StepPrebuild 限时；
   形态只经 TakeMass 取尸堆（不在成型那一帧 ZombieModeHordeMass.Build）；End / Abort 先 ReleasePrebuild 再拆姿势库。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ZM = "ZombieMode"
HORDE_FILES = (
    "ZombieModeHordeRules.cs",
    "ZombieModeHordeMember.cs",
    "ZombieModeHordeCorpse.cs",
    "ZombieModeHordeMass.cs",
    "ZombieModeHordeFx.cs",
    "ZombieModeHordeFormation.cs",
    "ZombieModeHordeRuntime.cs",
    "ZombieModeHordeWall.cs",
    "ZombieModeHordeSnake.cs",
    "ZombieModeHordeBall.cs",
    "ZombieModeHordeMountain.cs",
    "ZombieModeHordeCombos.cs",
    "ZombieModeRuntimeModule_Horde.cs",
)
KINDS = ("Wall", "Snake", "Ball", "Mountain")


def read(*parts, **kwargs):
    path = os.path.join(ROOT, *parts)
    if not os.path.isfile(path):
        return None
    with io.open(path, "r", encoding="utf-8-sig", errors="ignore") as fh:
        text = fh.read()
    if kwargs.get("raw"):
        return text
    return clean_source(text) if path.endswith(".cs") else text


def compact(text):
    return re.sub(r"\s+", "", text or "")


def body_of(source, signature):
    if source is None:
        return None
    at = source.find(signature)
    if at < 0 or source.find(signature, at + 1) >= 0:
        return None
    brace = source.find("{", at)
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[brace + 1:i]
    return None


def ordered(text, tokens):
    at = 0
    for token in tokens:
        found = text.find(token, at)
        if found < 0:
            return False
        at = found + len(token)
    return True


def main():
    failures = []

    def need(cond, message):
        if not cond:
            failures.append(message)

    # 1. 每帧分发与战斗阶段门
    module = read(ZM, "ZombieModeRuntimeModule.cs")
    tick = compact(body_of(module, "internal void TickZombieMode(float deltaTime)"))
    need(tick and ordered(tick, ["owner.TickZombieModeBossControllerForRuntimeModule(deltaTime);", "TickZombieModeHorde(deltaTime);"]),
         "ZombieModeRuntimeModule.TickZombieMode 必须在 Boss 控制器之后调 TickZombieModeHorde(deltaTime);")
    glue = read(ZM, "ZombieModeRuntimeModule_Horde.cs")
    horde_tick = compact(body_of(glue, "private void TickZombieModeHorde(float deltaTime)"))
    need(horde_tick and ordered(horde_tick, [
        "if(!ZombieModePhaseGuards.IsCombatRunning(runState.CombatPhase))",
        "horde.EndWave();",
        "return;",
        "horde.Tick(",
    ]), "TickZombieModeHorde 要先判战斗阶段：不在战斗就 EndWave 并 return，之后才 Tick")

    # 2. 恢复监控豁免排在卡死传送与叠罗汉拨离之前
    recovery = compact(body_of(read(ZM, "ZombieModeRuntimeModule_Recovery.cs"),
                               "internal void MonitorZombieModeEnemyRecovery(CharacterMainControl player)"))
    need(recovery and ordered(recovery, [
        "if(IsZombieModeHordeControlled(enemy))continue;",
        "enemyRecoveryMonitor.MonitorEnemyRecovery(enemy,player,marker);",
        "CheckZombieModeStackedEnemy(enemy,marker);",
    ]), "MonitorZombieModeEnemyRecovery 必须在 MonitorEnemyRecovery / CheckZombieModeStackedEnemy 之前跳过尸团接管的丧尸")
    controlled = compact(body_of(glue, "IsZombieModeHordeControlled(CharacterMainControl"))
    need(controlled and "horde.IsControlled(" in controlled, "IsZombieModeHordeControlled 要问 horde.IsControlled")

    # 3. 清理 owner
    cleanup = compact(body_of(module, "internal void CleanupZombieModeRunOnlyState(ZombieModeFailureReason reason, bool destroyGameObjects)"))
    need(cleanup and "ResetZombieModeHorde();" in cleanup, "CleanupZombieModeRunOnlyState 必须调 ResetZombieModeHorde();")
    destroy = compact(body_of(module, "public override void OnDestroy()"))
    need(destroy and ordered(destroy, ["ResetZombieModeHorde();", "horde=null;"]),
         "ZombieModeRuntimeModule.OnDestroy 必须 ResetZombieModeHorde(); 再 horde = null;")
    reset = compact(body_of(glue, "internal void ResetZombieModeHorde()"))
    need(reset and "horde.Reset();" in reset, "ResetZombieModeHorde 要调 horde.Reset();")

    # 4. 表现物登记为本局临时物
    register = compact(body_of(glue, "internal void HordeRegister(GameObject go)"))
    need(register and "RegisterZombieModeRunOnlyObject(runState.RunId," in register,
         "HordeRegister 必须走 RegisterZombieModeRunOnlyObject")
    runtime = read(ZM, "ZombieModeHordeRuntime.cs")
    track = compact(body_of(runtime, "internal void Track(GameObject go)"))
    need(track and "Host.HordeRegister(go);" in track, "ZombieModeHordeRuntime.Track 要转给 Host.HordeRegister")
    formation = compact(read(ZM, "ZombieModeHordeFormation.cs"))
    need("Runtime.Track(vortex.Root);" in formation, "集结墨涡要登记成本局临时物（Runtime.Track(vortex.Root)）")

    # 5. HUD 与巨坦联动
    hud = compact(body_of(read(ZM, "ZombieModeRuntimeModule_Hud.cs"), "public string GetZombieModeHudMainText(int runId, int shownPurification)"))
    need(hud and ordered(hud, ["stringhordeLine=GetZombieModeHordeHudText();", "result+=", "hordeLine", "GetZombieModeNextBossText()"]),
         "GetZombieModeHudMainText 要在下一 Boss 行之前拼 GetZombieModeHordeHudText()")
    titan = compact(body_of(read(ZM, "ZombieModeRuntimeModule_BossController.cs"),
                            "internal void TickZombieModeTitanState(ZombieModeTitanState titan, ZombieModeBossInstance instance, float now)"))
    need(titan and ordered(titan, ["StartZombieModeTelegraphedAreaDamage(", "NotifyZombieModeHordeShockwave(boss.transform.position,ZombieModeTuning.TitanShockwaveRadius,ZombieModeTuning.TitanShockwaveStartupSeconds);"]),
         "巨坦砸地后要 NotifyZombieModeHordeShockwave(...)，让尸山在冲击落下时塌一层")

    # 6. 本地化
    loc_raw = read("Localization", "ZombieModeHordeLocalization.cs", raw=True) or ""
    loc = read("Localization", "ZombieModeHordeLocalization.cs") or ""
    injected = {}
    for m in re.finditer(r'Add\(map,\s*"(\w+)",\s*"((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)"\)', loc_raw):
        injected["BossRush_ZombieMode_Horde_" + m.group(1)] = (m.group(2), m.group(3))
    need('privateconststringPrefix="BossRush_ZombieMode_Horde_";' in compact(loc), "ZombieModeHordeLocalization 的前缀必须是 BossRush_ZombieMode_Horde_")
    need("LocalizationHelper.InjectLocalizations(map);" in compact(loc), "ZombieModeHordeLocalization.Inject 要调 LocalizationHelper.InjectLocalizations(map)")
    used = set()
    for name in HORDE_FILES:
        text = read(ZM, name, raw=True) or ""
        used.update(re.findall(r'"(BossRush_ZombieMode_Horde_\w+)"', text))
    formation_raw = read(ZM, "ZombieModeHordeFormation.cs", raw=True) or ""
    if '"BossRush_ZombieMode_Horde_Name_" + Kind' in formation_raw:
        used.discard("BossRush_ZombieMode_Horde_Name_")
        used.update("BossRush_ZombieMode_Horde_Name_" + k for k in KINDS)
    else:
        failures.append('ZombieModeHordeFormation.NameKey 应为 "BossRush_ZombieMode_Horde_Name_" + Kind')
    need(len(used) >= 8, "尸团代码里找到的本地化键太少（%d），抽取规则可能失效" % len(used))
    for name in HORDE_FILES:
        text = read(ZM, name) or ""
        need("PopText(" not in text, "%s 里不该再往头顶冒字（PopText），出手用 ZombieModeHordeFx.Bark + Cue" % name)
    for key in sorted(set(injected) - used):
        failures.append("ZombieModeHordeLocalization 注入了尸团代码里没用到的键 %s" % key)
    for key in sorted(used):
        pair = injected.get(key)
        need(pair is not None, "本地化键 %s 没有在 ZombieModeHordeLocalization 注入" % key)
        if pair is not None:
            need(pair[0].strip() and pair[1].strip(), "本地化键 %s 的中文或英文为空" % key)
    gathering = injected.get("BossRush_ZombieMode_Horde_HudGathering")
    need(gathering is not None and "{0}" in gathering[0] and "{0}" in gathering[1], "HudGathering 中英文都要带 {0}（尸团名）")
    inject = compact(body_of(read("Localization", "LocalizationInjector.cs"), "public static void InjectZombieModeLocalization()"))
    need(inject and "ZombieModeHordeLocalization.Inject();" in inject, "InjectZombieModeLocalization 要调 ZombieModeHordeLocalization.Inject();")

    # 7. 没有静态可变字段
    static_field = re.compile(r"\bstatic\s+(?!readonly\b)(?!class\b)(?!void\b)[\w<>\[\],\s\.]+?\s+\w+\s*(=|;)")
    allowed_readonly = re.compile(r"\bstatic\s+readonly\s+(Color|int|float\[\])\s+\w+\s*=")
    for name in HORDE_FILES:
        text = read(ZM, name)
        need(text is not None, "缺少尸团文件 ZombieMode/%s" % name)
        if text is None:
            continue
        for line in text.splitlines():
            stripped = line.strip()
            if not re.search(r"\bstatic\b", stripped) or "(" in stripped.split("=")[0] or " const " in " " + stripped:
                continue
            if re.search(r"\bstatic\s+readonly\b", stripped):
                need(allowed_readonly.search(stripped), "ZombieMode/%s 的静态只读字段只允许颜色 / 哈希 / 小数组：%s" % (name, stripped))
                continue
            if static_field.search(stripped):
                failures.append("ZombieMode/%s 有静态可变字段（状态要放在 runtime 实例上）：%s" % (name, stripped))

    # 9. 摆不下不整波放弃
    schedule = compact(body_of(runtime, "private void TickSchedule()"))
    need(schedule and "eventsLeft=0" not in schedule and "eventsLeft--;" in schedule
         and ordered(schedule, ["failedKind=kind;", "attempts++;", "nextEventAt=now+"]),
         "TickSchedule 摆不下时只能排下一次重找（nextEventAt = now + ...），不许把 eventsLeft 清零整波放弃")
    summon = compact(body_of(runtime, "internal void Tick(float dt, float time)"))
    need(summon and ordered(summon, ["pendingSummons.RemoveAt(0);", "summonsThisWave++;", "else{", "pendingSummons.Add(boss);", "nextSummonAt=now+"]),
         "Boss 召集招牌与备选都摆不下时要 pendingSummons.Add(boss) 放回队列并推迟 nextSummonAt，不能丢掉这次召集")

    # 10. 尸蛇外壳转伤去重
    snake = read(ZM, "ZombieModeHordeSnake.cs")
    forward = compact(body_of(snake, "private void Forward(ZombieModeHordeMember m, DamageInfo info, GameObject shell)"))
    need(forward and ordered(forward, ["ZombieModeHordeShellLedger<GameObject>.ForwardBulletHit(", "Apply(m,info);", "return;", "shellHits.Hold("])
         and "mainDamageReceiver.Hurt(" not in forward,
         "尸蛇 Forward：子弹走 ForwardBulletHit 当场定、近战与横扫 shellHits.Hold 压着，不许直接 Hurt（只经 Apply）")
    apply = compact(body_of(snake, "private void Apply(ZombieModeHordeMember m, DamageInfo info)"))
    need(apply and ordered(apply, ["forwarding=true;", "c.mainDamageReceiver.Hurt(forwarded);", "finally{forwarding=false;}"]),
         "尸蛇 Apply 转伤时要 forwarding = true 挡住全局受击回调，finally 里复位")
    need(compact(snake or "").count("mainDamageReceiver.Hurt(") == 1, "尸蛇文件里转给真丧尸的伤害只能有 Apply 一处")
    note = compact(body_of(snake, "internal override void NoteMemberHurt(CharacterMainControl victim, DamageInfo info)"))
    need(note and note.startswith("if(forwarding") and "shellHits.NoteDirect(" in note,
         "尸蛇 NoteMemberHurt 先挡掉自己转过去的那下，再 shellHits.NoteDirect 记直接命中")
    snake_tick = compact(body_of(snake, "protected override void TickActive(float dt, float now)"))
    need(snake_tick and ordered(snake_tick, ["shellHits.Flush(applyHeld);", "if(now-FormedAt>=ZombieModeHordeTuning.SnakeLifetimeSeconds)"]),
         "尸蛇 TickActive 一开头就 Flush 压着的外壳伤害（收场之前定完）")
    for sig in ("protected override void OnEnd(ZombieModeHordeEndReason reason, float now)", "protected override void OnAbort()"):
        need("shellHits.Clear();" in (compact(body_of(snake, sig)) or ""), "尸蛇 %s 要清账本 shellHits.Clear();" % sig.split("(")[0].split()[-1])
    route = compact(body_of(runtime, "internal void NoteMemberHurt(CharacterMainControl victim, DamageInfo info)"))
    need(route and "active.NoteMemberHurt(victim,info);" in route, "ZombieModeHordeRuntime.NoteMemberHurt 要转给手上的尸团")
    hurt = compact(body_of(read(ZM, "ZombieModeRuntimeModule_WaveController.cs"), "private void HandleZombieModeHealthHurt(int runId, Health health, DamageInfo damageInfo)"))
    need(hurt and ordered(hurt, ["if(marker!=null&&marker.RunId==runId)", "if(horde!=null)horde.NoteMemberHurt(victim,damageInfo);"]),
         "丧尸模式全局受击回调要在本局丧尸分支里 horde.NoteMemberHurt(victim, damageInfo)，尸蛇才知道哪一节被直接打中")

    # 11. 放大过的不再抽
    pullable = compact(body_of(runtime, "internal bool Pullable(ZombieModeEnemyRuntimeMarker m)"))
    need(pullable and "if(m.HordeEnlarged)returnfalse;" in pullable,
         "ZombieModeHordeRuntime.Pullable 要跳过 HordeEnlarged：当过举盾者、蛇头、大块头的再抽会叠着放大")
    horde_module = read(ZM, "ZombieModeRuntimeModule_Horde.cs")
    for sig in ("internal void HordePromoteBrute(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker, float visualScale)",
                "internal void HordeScaleModel(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker, float visualScale)"):
        need("marker.HordeEnlarged=true;" in (compact(body_of(horde_module, sig)) or ""),
             "%s 放大身子时要立 marker.HordeEnlarged" % sig.split("(")[0].split()[-1])
    shell = compact(body_of(read(ZM, "ZombieModeRuntimeModule_EnemyRuntime.cs"), "internal ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell("))
    need(shell and "marker.HordeEnlarged=false;" in shell, "RegisterZombieModeEnemyRuntimeShell 要复位 marker.HordeEnlarged（marker 随角色复用）")

    # 12 / 13. 成型特效在 OnFormed 之后；尸堆集结期预合成
    form_src = read(ZM, "ZombieModeHordeFormation.cs")
    gathering_tick = compact(body_of(form_src, "private void TickGathering(float dt, float now)"))
    need(gathering_tick and ordered(gathering_tick, ["OnFormed(now);", "ZombieModeHordeFx.Formed(Center,FormedRadius);", "ReleasePrebuild();", "Palette.Dispose();"]),
         "成型时先 OnFormed（巨型形态在里面 BackOff 挪中心）再播 Formed 尘浪，之后拆没用上的预合成尸堆、拆姿势库")
    need(gathering_tick and ordered(gathering_tick, ["if(!prebuildPlanned&&!Palette.Full", "PlanPrebuild();", "elseif(prebuilt!=null)StepPrebuild();", "OnFormed(now);"]),
         "集结期姿势库定下后 PlanPrebuild，之后每帧 StepPrebuild（开始预合成后不再烘姿势）")
    for sig in ("internal void End(ZombieModeHordeEndReason reason, float now)", "internal void Abort()"):
        need(ordered(compact(body_of(form_src, sig)) or "", ["ReleasePrebuild();", "Palette.Dispose();"]),
             "ZombieModeHordeFormation.%s 要先 ReleasePrebuild 再拆姿势库" % sig.split("(")[0].split()[-1])
    step = compact(body_of(form_src, "private void StepPrebuild()"))
    need(step and "Stopwatch.GetTimestamp()-started>=budget)return;" in step, "StepPrebuild 每帧按 PrebuildBudgetSeconds 限时")
    mass_step = compact(body_of(read(ZM, "ZombieModeHordeMass.cs"), "internal bool Step(long startedAt, long budget)"))
    need(mass_step and "Stopwatch.GetTimestamp()-startedAt>=budget)break;" in mass_step, "ZombieModeHordeMass.Step 每合完一组看一次表，用满预算就停")
    for kind in KINDS:
        text = read(ZM, "ZombieModeHorde%s.cs" % kind) or ""
        need("ZombieModeHordeMass.Build(" not in text and "TakeMass(" in text,
             "ZombieModeHorde%s 的尸堆要经 TakeMass 取（集结期预合成），不在成型那一帧 ZombieModeHordeMass.Build" % kind)
        need("protected override int PlannedMasses" in text and "protected override List<ZombieModeHordeBody> MassBodies(" in text,
             "ZombieModeHorde%s 要给出 PlannedMasses 与 MassBodies（预合成的身体清单）" % kind)

    if failures:
        print("ZombieModeHordeFormationGuard: FAIL")
        for failure in failures:
            print("  - " + failure)
        return 1
    print("ZombieModeHordeFormationGuard: PASS (%d keys, %d files)" % (len(used), len(HORDE_FILES)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
