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
    need(len(used) >= 11, "尸团代码里找到的本地化键太少（%d），抽取规则可能失效" % len(used))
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

    if failures:
        print("ZombieModeHordeFormationGuard: FAIL")
        for failure in failures:
            print("  - " + failure)
        return 1
    print("ZombieModeHordeFormationGuard: PASS (%d keys, %d files)" % (len(used), len(HORDE_FILES)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
