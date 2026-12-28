"""BestiaryEcologyGuard: 百兽志习性层（Bestiary/BestiaryEcology.cs）的结构不变式。

判据本身（逃跑触发与方向、血少、尸体缓冲、捕猎 / 拾尸 / 呼救 / 溃散的门槛）由执行回归 BestiaryRules 的 EcologyRulesTests 执行；
本守卫钉它测不到的取数与接点。文本守卫防不住「保留 token、杀掉执行路径」，行为正确性要靠实机 F3。

习性层是 partial 的三个文件：BestiaryEcology.cs（逃跑、拾尸、捕猎、呼救、带队）与 BestiaryEcologyAbilities.cs /
BestiaryEcologyAbilityEffects.cs（2026-11-30 起的家族专属招式，按行数预算拆成两份）；下面说「习性层」指这三个文件合起来，
招式自己的结构另由 BestiaryAbilityGuard 钉。

A. 只改百兽志成员自己的官方 AI，不碰官方角色：
   1. Bestiary/ 里对官方 AI 字段（目标、巡逻点、感知、领队、noticed 等）的赋值只在习性层两个文件里、而且只写局部变量 ai；
      别的文件只许改克隆 preset（clone.）。
   2. 习性层里每个 AICharacterController 局部变量都由 AiOf(成员) 取，参数一律叫 ai、所有调用点都传 ai，ai 不另行赋值，
      不存 AICharacterController 字段；AiOf 只从 BestiaryMember.Character 取 aiCharacterController，aiCharacterController 全目录只此一处。
   3. SetRunInput 只对 m.Character；MoveToPos / SetNoticedToTarget / StopMove 只对 ai。
   4. 习性层不读官方角色名单（roster / Officials / LevelManager / CharacterSpawnerRoot / CharacterMainControl.Main）：
      猎物和同伴来自 members；巢穴招式还可结算 BestiaryLairs 锁定的场景角色。
B. 改过的字段在结束与 Dispose 时还原：
   1. 三个感知字段在习性层里各只写两次：SuppressPerception 先保存原值（只在没保存过时）再写逃跑值，
      RestorePerception 原样写回并清标志。
   2. 逃跑、伏击潜伏和巢穴手下返巢复用 SuppressPerception / RestorePerception；
      EndFlee 在逃跑到点时调；RestoreMember 在 Forget 与 Dispose 调。
   3. 官方 leader / leaderAI 只在 Link（先保存原值）与 Unlink（写回原值）里写。
   4. Dispose 先置 disposed、先关招式（AbilityDispose）、对活着的成员 RestoreMember、逐个退订并清引用，再清空登记与尸体；不销毁任何东西。
C. 不做运行时查找、不用反射、不加 Harmony Prefix（整个 Bestiary/）；习性层三个文件、纯判据与成员里不 GetComponent。
   例外两处（P9，计划 6.10，由 tests/BestiaryFishingGuard.py 单独钉）：Fishing/BestiaryFishingPatches.cs 是钓鱼写入点，
   只放行 Prefix；Critters/BestiaryCrownworm.cs 与 StormSurge/StormSurgeCluster.cs 只放行 SetHiddenMember（写官方交互读条私有字段 interactTime 并读回核对）。
D. 事件订阅幂等且有退订：只订阅成员自己的官方 Health 实例事件 OnHurtEvent / OnDeadEvent，AddListener / RemoveListener
   全目录各四处：两处在 BestiaryMember，一处是招式层看玩家挨打（WatchPlayer / UnwatchPlayer，只在这一趟有命中附带的家族时订阅，
   换了玩家先退旧的、AbilityDispose 退订），一处是 P6 岚潮看风暴区那只官方 Boss 自己挨打（StormSurgeRuntime.Watch / Unwatch，
   翻转判据要「之前打伤过」；换关卡与模块销毁退订，细节由 tests/StormSurgeGuard.py 钉）；订阅先判已订阅、委托缓存在字段；退订先取出并清字段（幂等）；
   BestiaryMember.OnDestroy、BestiaryEcology 的 Forget / Sweep / Dispose 退订；只有 OnSpawned 订阅；
   Bestiary/ 里没有任何事件 += / -=；转发方法判空后转给习性层，习性层的挨打 / 倒下处理整体 try/catch。
E. 每秒 Tick 稳态不分配：BestiaryEcology.cs 除构造函数外只 new Vector3，不用 foreach、lambda、LINQ、字符串格式化；
   尸体缓冲只在字段初始化时分配数组；成员的事件委托在字段为空时才建。
F. 习性接线：Tick 倒序逐个 try、倒下的出列；TickMember 的先后（领队兜底 → 血量兜底 → 招式（只给醒着的）→ 逃跑 / 拾尸计时 →
   隐藏 / 伏击潜伏不起新习性 → 逃跑判定 → 捕猎 → 拾尸）；逃跑、呼救、捕猎、拾尸、溃散、倒下记尸体与 F3 计数的关键语句。
G. 机制库 A 档（2026-12-01 P5，Bestiary/Mechanics/BestiaryEcologyMechanics.cs 与 BestiaryEcologyMechanicEffects.cs 也是习性层的 partial，
   上面 A–D 一并管它们；纯判据 BestiaryMechanicJudge.cs 由执行回归 BestiaryRules 的 MechanicTests 执行）：
   1. 唯一新增的全局订阅是官方静态事件 AIMainBrain.OnSoundSpawned：只在 Listen 里 +=（先判私有布尔、委托缓存在字段）、只在 Unlisten 里 -=
      （先清布尔）；Listen 只由构造时的 MechanicsOpen 调、Unlisten 只由 MechanicsDispose 调、MechanicsDispose 只由 Dispose 在关招式之后调；
      回调 OnSound 自己 try/catch，只记下最近一声枪响，不碰官方 AI、不扫成员。
   2. 接点：BestiaryEcology.cs 里 MechanicSpawned / MechanicRelease / MechanicDown / MechanicKilled / MechanicStruck / TickMechanic /
      MechanicsOpen / MechanicsDispose 各在规定的方法、规定的先后；招式文件里玩家挨打转 MechanicPlayerHit、减伤倍率乘 ShellMultiplier、
      放招计数给施法瞬移数招。
   3. 每帧与每秒不分配：机制文件（#if BOSSRUSH_DEV 之外）new 只许 Vector3、值类型的代刷请求与字段初始化里的定长池子 / 数组 / 记录表；
      不用 foreach、lambda、LINQ、字符串格式化；不加 MonoBehaviour、不写 Update、不 AddComponent。
   4. 转向只在 Frame 里按 GaitHz 节流、只给 GaitRadius 内的成员；官方修饰只在定身（2）、入夜（4）、糊泥（1）三处挂，注销 / 倒下 / 关闭摘掉；
      模型根的 localPosition 只在高跳弧线与落地（写回 Vector3.zero）两处写；伤害只经招式管线（StartStrike / CreateArea / StartRush /
      吸附的 HitOne），不自己 Hurt、不 SetPosition。
   5. P11（2026-12-01，拟态 / 骑乘 / 偷东西 / 吸附遮视野，纯判据同样在 BestiaryMechanicJudge.cs、由 MechanicTests 执行）：
      - 拟态登记时换成潜伏招式 MimicLurk 并经招式层 StartAmbush 沉下去、套箱子（BestiaryMimics.Disguise）；现形只在 Reveal 里
        （箱子裂开、换回本家族招式、扑击借 StartRush）；每帧的走近判据是 MimicReveals；箱子在倒下 / 注销时裂开或收走（ReleaseP11）。
      - 封箱胶带：CanTape / Tape 只认 NearestMimic（TapeApplies），定身借 ApplyBoost 的负移速（不另挂官方修饰）。
      - 骑乘：坐骑只经代刷队列（EnqueueBrood 的 BroodKind.Mount）刷、只在 BindSteed 里骑上（BestiaryMounts.Board），每帧 FrameMounts 跟、
        Dismount 落地（BestiaryMounts.Alight）；骑手的减伤乘进 ShellMultiplier（MountScale），不另登记；BestiaryMounts 里模型根的
        localPosition 只在上（抬高 MountHeight）与下（写回 Vector3.zero）两处写，MovementEnabled 只在这两处关 / 开。
      - 偷东西：只经失物账 BestiaryLostItems.Steal 摸、ThiefGone 落地；失物账是 Bestiary/ 里第二对全局订阅（官方静态事件
        LevelManager.OnEvacuated 与 SceneLoader.onStartedLoadingScene，只在 Listen / Unlisten 里各一处、先判私有布尔、委托缓存在字段）；
        主角倒下经 CharacterOnDeadPatch 前缀一行转 BestiaryLostItems.OnCharacterDead（在官方记遗体之前）。
      - 吸附遮视野：ShowVeil 只在吸附咬住主角时调；CloseVeil 在吸附松开（FrameLatch 两处）、注销、关闭、Dev 重置里调。
        任何文件里松开吸附（latchBy = null）都要紧跟 CloseVeil()，含潮苔膏摘状态（Consumables/BestiaryEcologyWards.cs）。
      - 岚染拟态：装着箱子时 PC2 的贴身雾先藏着（Disguise 里 Hold(true)、Reveal 里 Hold(false)），免得箱子上冒雾露馅。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"

ECO_FILES = ("BestiaryEcology.cs", "BestiaryEcologyAbilities.cs", "BestiaryEcologyAbilityEffects.cs",
             "BestiaryEcologyMechanics.cs", "BestiaryEcologyMechanicEffects.cs", "BestiaryEcologyScenes.cs")
MECH_FILES = ("BestiaryEcologyMechanics.cs", "BestiaryEcologyMechanicEffects.cs")
# 机制库唯一的全局订阅（官方静态事件）：这一对之外百兽志不许有任何事件 += / -=（D4）。
SOUND_SUB = "AIMainBrain.OnSoundSpawned += soundHandler;"
SOUND_UNSUB = "AIMainBrain.OnSoundSpawned -= soundHandler;"
# P11 失物账的两对全局订阅（撤离、切图时把没结的失物送回；D4 / G5 各钉一处）。
THEFT_SUBS = (("LevelManager.OnEvacuated += evacHandler;", "LevelManager.OnEvacuated -= evacHandler;"),
              ("SceneLoader.onStartedLoadingScene += loadingHandler;", "SceneLoader.onStartedLoadingScene -= loadingHandler;"))
AI_FIELDS = ("searchedEnemy", "patrolPosition", "patrolRange", "sightDistance", "sightAngle", "forceTracePlayerDistance",
             "hearingAbility", "noticed", "leader", "leaderAI", "group", "aimTarget", "defaultWeaponOut", "lastDamageInfo")
PERCEPTION = (("sightDistance", "FleeSight", "SavedSight"),
              ("forceTracePlayerDistance", "FleeForceTrace", "SavedForceTrace"),
              ("hearingAbility", "FleeHearing", "SavedHearing"))


def compact(text):
    return re.sub(r"\s+", " ", text or "").strip()


def method_body(src, signature):
    i = src.find(signature)
    if i < 0:
        return None
    j = src.find("{", i)
    depth = 0
    for k in range(j, len(src)):
        if src[k] == "{":
            depth += 1
        elif src[k] == "}":
            depth -= 1
            if depth == 0:
                return src[j + 1:k]
    return None


def in_order(body, needles, label, errors):
    """needles 依次出现在 body 里（每个取上一个之后第一次出现的位置）。"""
    at = -1
    prev = None
    for needle in needles:
        pos = body.find(needle, at + 1)
        if pos < 0:
            if needle in body:
                errors.append("%s 顺序不对：「%s」应排在「%s」之后" % (label, needle, prev))
            else:
                errors.append("%s 缺少: %s" % (label, needle))
            return
        at = pos
        prev = needle


def callers(src, name, signatures):
    """name( 的调用出现在哪些方法里（按 signatures 列出的方法体判断；不含定义本身）。"""
    found = []
    for sig in signatures:
        body = method_body(src, sig)
        if body is not None and re.search(r"(?<![\w.])%s\(" % re.escape(name), body):
            found.append(sig)
    return found


def method_signatures(src):
    """BestiaryEcology.cs 里所有方法（与构造函数）的签名开头，形如「private void Foo(」。"""
    sigs = []
    for m in re.finditer(r"(?m)^\s*((?:public|internal|private)\s+(?:static\s+)?(?:[\w\[\]<>]+\s+)?\w+\()", src):
        sigs.append(m.group(1).strip())
    return sigs


def main():
    errors = []
    raw = {p.name: p.read_text(encoding="utf-8-sig") for p in sorted(DIR.rglob("*.cs"))}  # 连 Fx/、Save/ 一起读
    sources = {name: clean_source(text) for name, text in raw.items()}
    for name in ("BestiaryEcology.cs", "BestiaryEcologyRules.cs", "BestiaryMember.cs"):
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)
    for name in ECO_FILES:
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)
    eco_only = sources.get("BestiaryEcology.cs", "")
    abil = sources.get("BestiaryEcologyAbilities.cs", "") + "\n" + sources.get("BestiaryEcologyAbilityEffects.cs", "")
    mech = sources.get("BestiaryEcologyMechanics.cs", "") + "\n" + sources.get("BestiaryEcologyMechanicEffects.cs", "")
    scenes = sources.get("BestiaryEcologyScenes.cs", "")
    # 习性层的六个 partial 合起来看：方法体、调用点与写字段次数都跨文件。
    eco = eco_only + "\n" + abil + "\n" + mech + "\n" + scenes
    rules = sources.get("BestiaryEcologyRules.cs", "")
    member = sources.get("BestiaryMember.cs", "")
    sigs = method_signatures(eco)

    # ---------------- A. 只改百兽志成员自己的官方 AI ----------------
    field_re = re.compile(r"(\w+)\s*\.\s*(%s)\s*([-+*/]?=)(?!=)" % "|".join(AI_FIELDS))
    for name, src in sources.items():
        for m in field_re.finditer(src):
            receiver, field = m.group(1), m.group(2)
            if name in ECO_FILES:
                if receiver != "ai":
                    errors.append("A1 %s 只许经局部变量 ai 改官方 AI 字段，实际 %s.%s" % (name, receiver, field))
            elif receiver != "clone":
                errors.append("A1 %s 改了官方 AI 字段 %s.%s：习性对 AI 的改动只归 BestiaryEcology（别处只许改克隆 preset）" % (name, receiver, field))
    for m in re.finditer(r"AICharacterController\s+(\w+)\s*=\s*([^;]+);", eco):
        if not m.group(2).strip().startswith("AiOf("):
            errors.append("A2 AICharacterController 局部变量 %s 必须由 AiOf(成员) 取，实际 = %s" % (m.group(1), m.group(2).strip()))
    params = re.findall(r"AICharacterController\s+(\w+)\s*[,)]", eco)
    for p in params:
        if p != "ai":
            errors.append("A2 AICharacterController 参数只许叫 ai，实际 %s" % p)
    if re.search(r"(?m)^\s*(?:private|internal|public)\s+(?:static\s+)?(?:readonly\s+)?AICharacterController\s+\w+\s*[;=]", eco):
        errors.append("A2 BestiaryEcology 不许存 AICharacterController 字段（每次都经 AiOf 现取）")
    declared = len(re.findall(r"AICharacterController\s+ai\s*=\s*AiOf\(", eco))
    assigned = len(re.findall(r"(?<![\w.])ai\s*=(?!=)", eco))
    if assigned != declared:
        errors.append("A2 ai 只许在声明时由 AiOf 赋值（声明 %d 处、赋值 %d 处）" % (declared, assigned))
    takes_ai = re.findall(r"(?m)^\s*(?:private|internal)\s+(?:static\s+)?[\w<>\[\]]+\s+(\w+)\([^)]*\bAICharacterController ai\b[^)]*\)", eco)
    # BoltPrey / ShiftOver：2026-12-09 生态演出（追近撒腿、换班），只读 ai 的目标、经 StartFlee 改状态。
    expect_takes = ["Blink", "BlinkOrVanish", "BoltPrey", "Disengage", "GoScavenge", "HoldAmbush", "HoldEgg", "HoldFlank", "HoldFlee", "HoldLairFollower", "RestorePerception",
                    "ShiftOver", "StartLeap", "SteerMember",
                    "SuppressPerception", "TargetOf", "TickAbility", "TickEgg", "TickGait", "TickMechanic", "TryCast", "TryFlank", "TryHeed",
                    "TryHunt", "TryScavenge"]
    if sorted(takes_ai) != expect_takes:
        errors.append("A2 接收 ai 参数的方法应是 %s，实际 %s" % (" / ".join(expect_takes), sorted(takes_ai)))
    for name in takes_ai:
        calls = [args for args in re.findall(r"(?<![\w.])%s\(([^()]*)\)" % name, eco) if "AICharacterController" not in args]
        if not calls:
            errors.append("A2 %s 没有调用点" % name)
        for args in calls:
            if not re.search(r"(?<![\w.])ai\b", args):
                errors.append("A2 %s 的调用点必须把 AiOf 取的 ai 传进去，实际 (%s)" % (name, args))
    aiof = compact(method_body(eco, "private static AICharacterController AiOf(BestiaryMember m)"))
    if aiof != "if (m == null) return null; CharacterMainControl c = m.Character; return c != null ? c.aiCharacterController : null;":
        errors.append("A2 AiOf 只许从 BestiaryMember.Character 取官方 AI，实际: " + aiof)
    ai_token = [(n, len(re.findall(r"\baiCharacterController\b", s))) for n, s in sources.items() if "aiCharacterController" in s]
    # AiOf 的定义在 BestiaryEcology.cs；全目录只这一处碰 aiCharacterController。
    if ai_token != [("BestiaryEcology.cs", 1)]:
        errors.append("A2 aiCharacterController 全目录只许 AiOf 一处，实际 %s" % ai_token)
    for name, src in sources.items():
        for m in re.finditer(r"([\w.]+)\.SetRunInput\(", src):
            if name not in ECO_FILES or m.group(1) != "m.Character":
                errors.append("A3 %s：SetRunInput 只许对登记成员 m.Character 调，实际 %s" % (name, m.group(1)))
        for m in re.finditer(r"([\w.]+)\.(MoveToPos|SetNoticedToTarget|StopMove)\(", src):
            if name not in ECO_FILES or m.group(1) != "ai":
                errors.append("A3 %s：%s 只许对 ai 调，实际 %s" % (name, m.group(2), m.group(1)))
        # 接收者是调用 / 下标表达式（如 AiOf(x).StopMove()）时上面的捕获抓不到：按总次数与「前面紧挨着的是局部变量 ai」的次数对账。
        for method, receiver in (("SetRunInput", r"m\.Character"), ("MoveToPos|SetNoticedToTarget|StopMove", r"ai")):
            total = len(re.findall(r"\.(?:%s)\(" % method, src))
            plain = len(re.findall(r"(?<![\w.)\]])%s\.(?:%s)\(" % (receiver, method), src))
            if total != plain:
                errors.append("A3 %s：%s 有 %d 处不是直接对 %s 调" % (name, method, total - plain, receiver.replace("\\", "")))
    for banned in (r"\broster\b", r"\bOfficials\b", r"\bLevelManager\b", r"\bCharacterSpawnerRoot\b", r"CharacterMainControl\.Main\b",
                   r"\bBestiaryRaid\b"):
        if re.search(banned, eco):
            errors.append("A4 BestiaryEcology 不读官方角色名单与刷怪器（%s）：猎物与同伴只从登记的 members 里挑" % banned)
    for sig, label in (("private void TryHunt(", "捕猎"), ("private void Call(", "呼救")):
        body = compact(method_body(eco, sig))
        if "for (int i = 0; i < members.Count; i++) { BestiaryMember o = members[i];" not in body:
            errors.append("A4 %s只从登记的 members 里挑目标 / 同伴" % label)

    # ---------------- B. 改过的字段在结束与 Dispose 时还原 ----------------
    suppress = compact(method_body(eco, "private static void SuppressPerception(BestiaryMember m, AICharacterController ai)"))
    restore = compact(method_body(eco, "private static void RestorePerception(BestiaryMember m, AICharacterController ai)"))
    save_block = "if (!m.PerceptionSaved) { " + " ".join("m.%s = ai.%s;" % (saved, field) for field, _, saved in PERCEPTION) \
        + " m.PerceptionSaved = true; }"
    expect_suppress = save_block + " " + " ".join("ai.%s = BestiaryEcologyRules.%s;" % (field, const) for field, const, _ in PERCEPTION)
    if suppress != expect_suppress:
        errors.append("B1 SuppressPerception 必须先保存原值（只在没保存过时）再写逃跑值，实际: " + suppress)
    expect_restore = "if (!m.PerceptionSaved) return; " + " ".join("ai.%s = m.%s;" % (field, saved) for field, _, saved in PERCEPTION) \
        + " m.PerceptionSaved = false;"
    if restore != expect_restore:
        errors.append("B1 RestorePerception 必须原样写回保存的感知并清标志，实际: " + restore)
    for field, _, _ in PERCEPTION:
        writes = len(re.findall(r"\bai\.%s\s*=(?!=)" % field, eco))
        if writes != 2:
            errors.append("B1 ai.%s 只许写两次（逃跑值、还原值），实际 %d 次" % (field, writes))
    for name, where in (("SuppressPerception", ["private void StartFlee(", "private void StartAmbush(", "private bool HoldLairFollower("]),
                        ("RestorePerception", ["private void EndFlee(", "private void RestoreMember(", "private void Emerge(", "private bool HoldLairFollower("]),
                        ("EndFlee", ["private void TickMember("]),
                        ("RestoreMember", ["internal void Forget(", "public void Dispose("])):
        got = callers(eco, name, sigs)
        if sorted(got) != sorted(where):
            errors.append("B2 %s 只许在 %s 调，实际 %s" % (name, where, got))
    tick_member = compact(method_body(eco, "private void TickMember("))
    if "if (!BestiaryEcologyRules.Over(m.ModeUntil, now)) { if (active) HoldFlee(m, ai, pos, now); return; } EndFlee(m, pos);" not in tick_member:
        errors.append("B2 逃跑没到点就重压（醒着时）、到点就 EndFlee（还原感知，隐藏时也照样）")
    for field in ("leader", "leaderAI"):
        sites = [s for s in sigs if re.search(r"\bai\.%s\s*=(?!=)" % field, method_body(eco, s) or "")]
        if sites != ["private static void Link(", "private static void Unlink("]:
            errors.append("B3 官方 %s 只许在 Link / Unlink 里写，实际 %s" % (field, sites))
    link = compact(method_body(eco, "private static void Link("))
    in_order(link, ["if (!m.LeaderSaved) { m.SavedLeader = ai.leader; m.SavedLeaderAI = ai.leaderAI; m.LeaderSaved = true; }",
                    "ai.leader = leader.Character;", "ai.leaderAI = lead;", "m.LeaderLinked = true;"], "B3 Link（先保存原值再设领队）", errors)
    unlink = compact(method_body(eco, "private static void Unlink("))
    in_order(unlink, ["m.LeaderLinked = false;", "ai.leader = m.SavedLeader;", "ai.leaderAI = m.SavedLeaderAI;"], "B3 Unlink（写回原值）", errors)
    restore_member = compact(method_body(eco, "private void RestoreMember("))
    in_order(restore_member, ["RestorePerception(m, ai);", "if (m.Mode == BestiaryEcoMode.Flee) { ai.patrolPosition = pos; m.Character.SetRunInput(false); }",
                              "else if (m.Mode == BestiaryEcoMode.Scavenge) { ReleaseCorpse(m); ai.patrolPosition = m.Home; }",
                              "if (m.LeaderLinked) Unlink(m, true);", "m.Mode = BestiaryEcoMode.Normal;"], "B4 RestoreMember（感知、巡逻点、奔跑、领队）", errors)
    dispose = compact(method_body(eco, "public void Dispose()"))
    in_order(dispose, ["if (disposed) return; disposed = true;", "AbilityDispose();", "for (int i = 0; i < members.Count; i++)",
                       "if (m != null && !m.Down && m.Alive) RestoreMember(m);", "m.Unsubscribe();", "m.Ecology = null;",
                       "members.Clear();", "corpses.Clear();"], "B4 Dispose（还原、退订、清登记）", errors)
    if "Destroy(" in dispose:
        errors.append("B4 Dispose 不销毁场上的角色")

    # ---------------- C. 不做运行时查找、不用反射、不加 Prefix ----------------
    # P9 的两处例外按文件名放行（BestiaryFishingGuard 钉它们只出现在该出现的地方、只出现一次）
    exempt = {"BestiaryFishingPatches.cs": {r"\bHarmonyPrefix\b", r"(?<![\w.])Prefix\s*\("},
              "BestiaryCrownworm.cs": {r"\bSetHiddenMember\b"}, "StormSurgeCluster.cs": {r"\bSetHiddenMember\b"}}
    for name, src in sources.items():
        for banned in (r"\bFindObjectsOfType\b", r"\bFindObjectOfType\b", r"\bGetComponentsInChildren\b", r"\bGetComponentInChildren\b",
                       r"\bGameObject\.Find", r"\bFindWithTag\b", r"\bResources\.FindObjectsOfTypeAll\b",
                       r"\bSystem\.Reflection\b", r"\bBindingFlags\b", r"\.GetField\(", r"\.GetMethod\(", r"\.GetProperty\(",
                       r"\bActivator\.CreateInstance\b", r"\bAccessTools\b", r"\bTraverse\b", r"\bSetHiddenMember\b", r"\bGetHiddenMember\b",
                       r"\bHarmonyPrefix\b", r"(?<![\w.])Prefix\s*\(", r"\bHarmonyTranspiler\b"):
            if banned in exempt.get(name, ()):
                continue
            if re.search(banned, src):
                errors.append("C %s 出现 %s：百兽志不做运行时查找、不用反射、不加 Harmony Prefix" % (name, banned))
    for name in ECO_FILES + ("BestiaryEcologyRules.cs", "BestiaryMember.cs"):
        if re.search(r"\bGetComponent\b", sources.get(name, "")):
            errors.append("C %s 不许 GetComponent：成员从 raid 交来的 BestiaryMember 认" % name)

    # ---------------- D. 事件订阅幂等且有退订 ----------------
    adds = [(n, m) for n, s in sources.items() for m in re.findall(r"[\w.]+\.AddListener\([^)]*\)", s)]
    if adds != [("BestiaryEcologyAbilities.cs", "h.OnHurtEvent.AddListener(playerHurtHandler)"),
                ("BestiaryMember.cs", "health.OnHurtEvent.AddListener(hurtHandler)"),
                ("BestiaryMember.cs", "health.OnDeadEvent.AddListener(deadHandler)"),
                ("StormSurgeRuntime.cs", "h.OnHurtEvent.AddListener(w.Handler)")]:
        errors.append("D1 AddListener 只许 BestiaryMember 订阅自己 Health 的 OnHurtEvent / OnDeadEvent、招式层订阅玩家的 OnHurtEvent"
                      "（缓存的委托字段），实际 %s" % adds)
    removes = [(n, m) for n, s in sources.items() for m in re.findall(r"[\w.]+\.RemoveListener\([^)]*\)", s)]
    if removes != [("BestiaryEcologyAbilities.cs", "h.OnHurtEvent.RemoveListener(playerHurtHandler)"),
                   ("BestiaryMember.cs", "health.OnHurtEvent.RemoveListener(hurtHandler)"),
                   ("BestiaryMember.cs", "health.OnDeadEvent.RemoveListener(deadHandler)"),
                   ("StormSurgeRuntime.cs", "w.Health.OnHurtEvent.RemoveListener(w.Handler)")]:
        errors.append("D1 RemoveListener 必须用同一对委托字段退订，实际 %s" % removes)
    subscribe = compact(method_body(member, "internal bool Subscribe()"))
    in_order(subscribe, ["if (Subscribed) return true;", "Health health = Character != null ? Character.Health : null;",
                         "if (hurtHandler == null) hurtHandler = OnOfficialHurt;", "if (deadHandler == null) deadHandler = OnOfficialDead;",
                         "health.OnHurtEvent.AddListener(hurtHandler);", "health.OnDeadEvent.AddListener(deadHandler);",
                         "subscribedHealth = health;"], "D2 Subscribe（先判已订阅、委托缓存、订阅后记下 Health）", errors)
    unsubscribe = compact(method_body(member, "internal void Unsubscribe()"))
    in_order(unsubscribe, ["Health health = subscribedHealth; subscribedHealth = null; if (health == null) return;",
                           "health.OnHurtEvent.RemoveListener(hurtHandler);", "health.OnDeadEvent.RemoveListener(deadHandler);"],
             "D2 Unsubscribe（先取出并清字段，幂等）", errors)
    if "internal bool Subscribed { get { return !ReferenceEquals(subscribedHealth, null); } }" not in compact(member):
        errors.append("D2 Subscribed 必须按引用判断已订阅（Health 被销毁后也认得出）")
    watch = compact(method_body(eco, "private void WatchPlayer(CharacterMainControl p)"))
    in_order(watch, ["if (!watchPlayerHits) return;", "Health h = p != null ? p.Health : null;", "if (ReferenceEquals(h, watchedHealth)) return;",
                     "UnwatchPlayer();", "if (playerHurtHandler == null) playerHurtHandler = OnPlayerHurt;",
                     "h.OnHurtEvent.AddListener(playerHurtHandler);", "watchedHealth = h;"],
             "D2 WatchPlayer（没有命中附带的家族不订阅、同一个玩家不重订、换人先退旧的、委托缓存）", errors)
    unwatch = compact(method_body(eco, "private void UnwatchPlayer()"))
    in_order(unwatch, ["Health h = watchedHealth; watchedHealth = null;", "if (h == null) return;",
                       "h.OnHurtEvent.RemoveListener(playerHurtHandler);"], "D2 UnwatchPlayer（先取出并清字段，幂等）", errors)
    if sorted(callers(eco, "WatchPlayer", sigs)) != ["internal void Tick("] \
            or sorted(callers(eco, "UnwatchPlayer", sigs)) != ["private void AbilityDispose(", "private void WatchPlayer("]:
        errors.append("D3 WatchPlayer 只在 Tick 调；UnwatchPlayer 只在换玩家与 AbilityDispose 调，实际 %s / %s"
                      % (callers(eco, "WatchPlayer", sigs), callers(eco, "UnwatchPlayer", sigs)))
    if "Unsubscribe();" not in compact(method_body(member, "private void OnDestroy()")):
        errors.append("D3 BestiaryMember.OnDestroy 必须退订")
    unsub_sites = callers(eco, "m.Unsubscribe", sigs) + callers(eco, "member.Unsubscribe", sigs)
    if sorted(unsub_sites) != sorted(["internal void Forget(", "private void Sweep(", "public void Dispose("]):
        errors.append("D3 习性层在 Forget / Sweep / Dispose 退订，实际 %s" % unsub_sites)
    sub_sites = [n for n, s in sources.items() if re.search(r"\.Subscribe\(\)", s)]
    if sub_sites != ["BestiaryEcology.cs"] or callers(eco, "member.Subscribe", sigs) != ["internal void OnSpawned("] \
            or len(re.findall(r"\.Subscribe\(\)", eco)) != 1:
        errors.append("D3 只有 BestiaryEcology.OnSpawned 订阅（一处），实际文件 %s" % sub_sites)
    for name, src in sources.items():
        if name == "BestiaryEcologyMechanics.cs":
            if src.count(SOUND_SUB) != 1 or src.count(SOUND_UNSUB) != 1:
                errors.append("D4/G1 BestiaryEcologyMechanics.cs 的枪声订阅 / 退订必须各正好一处：%s / %s" % (SOUND_SUB, SOUND_UNSUB))
            src = src.replace(SOUND_SUB, "").replace(SOUND_UNSUB, "")
        if name == "StormEyeJourney.cs":
            sub = "LevelManager.OnEvacuated += field.Evacuated;"
            unsub = "LevelManager.OnEvacuated -= Evacuated;"
            use = compact(method_body(src, "internal static void Use("))
            consume = compact(method_body(src, "private void Consume("))
            depart = compact(method_body(src, "internal static void BeforeDeparture("))
            finish = compact(method_body(src, "private void EndJourney(bool expired)"))
            if src.count(sub) != 1 or src.count(unsub) != 1 or not (
                    0 <= use.find("if (field.tether == null)") < use.find(sub) < use.find("field.tether = field.Locate(")
                    and 0 <= consume.find("if (tether != null) " + unsub) < consume.find("tether = null;") < consume.find("item.DestroyTree();")
                    and 0 <= depart.find("field.raid.Level != level") < depart.find("field.Consume();")
                    and "EndJourney(false);" in method_body(src, "public void Dispose()")
                    and "EndJourney(true);" in method_body(src, "internal void Tick(")
                    and 0 <= finish.find("active = null;") < finish.find("if (expired) StormEyeIslands.Clear();")
                    < finish.find("else StormEyeIslands.EndRaid();") < finish.find("finally { Consume(); }")):
                errors.append("D4 岚鸢只在系绳时订阅一次撤离，消耗前退订，切图核对本趟关卡，销毁时兜底")
            src = src.replace(sub, "").replace(unsub, "")
        if name == "BestiaryLostItems.cs":
            for sub, unsub in THEFT_SUBS:
                if src.count(sub) != 1 or src.count(unsub) != 1:
                    errors.append("D4/G5 BestiaryLostItems.cs 的失物订阅 / 退订必须各正好一处：%s / %s" % (sub, unsub))
                src = src.replace(sub, "").replace(unsub, "")
        if re.search(r"\b[Oo]n[A-Z]\w*\s*[-+]=", src) or re.search(r"[-+]=\s*(?:new\s+(?:Action|UnityAction|EventHandler)\b|[Oo]n[A-Z]\w*\s*;)", src):
            errors.append("D4 %s 出现事件 += / -=：百兽志只用成员自己 Health 的实例 UnityEvent" % name)
        if re.search(r"\bHealth\.On(Hurt|Dead)\b", src):
            errors.append("D4 %s 碰了官方全局静态事件 Health.OnHurt / Health.OnDead" % name)
    for sig, call in (("private void OnOfficialHurt(DamageInfo info)", "owner.OnMemberHurt(this, info);"),
                      ("private void OnOfficialDead(DamageInfo info)", "owner.OnMemberDead(this, info);")):
        if compact(method_body(member, sig)) != "BestiaryEcology owner = Ecology; if (owner != null) " + call:
            errors.append("D5 %s 只许判空后转给登记它的习性层" % sig)
    for sig in ("internal void OnMemberHurt(BestiaryMember m, DamageInfo info)", "internal void OnMemberDead(BestiaryMember m, DamageInfo info)"):
        body = compact(method_body(eco, sig))
        if not body.startswith("if (disposed || m.Ecology != this || m.Down) return; try {") or "catch (Exception e) { WarnOnce(" not in body:
            errors.append("D5 %s 必须先认登记再整体 try/catch（官方 OnHurtEvent 没有逐订阅者隔离）" % sig)

    # ---------------- E. Tick 稳态不分配 ----------------
    # 只查 BestiaryEcology.cs；招式文件的池子与每帧不分配由 BestiaryAbilityGuard 查。
    ctor = method_body(eco_only, "internal BestiaryEcology(IList<BestiaryFamily> families, int seed, int tier)")
    if ctor is None:
        errors.append("E1 找不到构造函数 BestiaryEcology(IList<BestiaryFamily> families, int seed, int tier)")
    outside = eco_only.replace(ctor, "") if ctor else eco_only
    for m in re.finditer(r"\bnew\s+([\w.]+)", outside):
        line = outside[max(0, outside.rfind("\n", 0, m.start())):outside.find("\n", m.end())].strip()
        allowed = m.group(1) == "Vector3" or (line.startswith("private readonly") and m.group(1) in ("List", "BestiaryCorpses"))
        if not allowed:
            errors.append("E1 BestiaryEcology.cs 构造函数以外只许 new Vector3（字段初始化除外），实际: " + line[:120])
    for banned in (r"\bforeach\b", r"=>", r"\bdelegate\b", r"\bSystem\.Linq\b", r"\.ToArray\(", r"\.ToList\(", r"\bstring\.Format\b",
                   r"\$\"", r"\.Contains\("):
        if re.search(banned, outside):
            errors.append("E1 BestiaryEcology.cs（构造函数以外）出现 %s：每秒 Tick 稳态不分配" % banned)
    for m in re.finditer(r"\bnew\s+([^;]+);", rules):
        line = rules[rules.rfind("\n", 0, m.start()) + 1:m.end()].strip()
        if not re.fullmatch(r"private readonly (float|int)\[\] \w+ = new (float|int)\[BestiaryEcologyRules\.CorpseCapacity\];", line):
            errors.append("E2 BestiaryEcologyRules.cs 只许在尸体缓冲的字段初始化里分配定长数组，实际: " + line[:120])
    for banned in (r"\bforeach\b", r"=>", r"\bSystem\.Linq\b", r"\bUnityEngine\b"):
        if re.search(banned, rules):
            errors.append("E2 BestiaryEcologyRules.cs 出现 %s（纯判据：不分配、不引用 Unity）" % banned)
    # 两个仅 Dev 的固定长观测数组随成员出生初始化，正式版仍不能分配。
    member_allocations = (
        r"(?m)^#if BOSSRUSH_DEV\s+"
        r"private readonly int\[\] devAbilityUses = new int\[\(int\)BestiaryAbilityKind\.Spill \+ 1\];\s+"
        r"private readonly int\[\] devVisibleUses = new int\[\(int\)BestiaryAbilityKind\.Spill \+ 1\];\s+"
        r"private readonly int\[\] devMechanicUses = new int\[\(int\)BestiaryMechanic\.Thief \+ 1\];"
    )
    member_release = re.sub(member_allocations, "", clean_source(raw["BestiaryMember.cs"]), count=1)
    if re.search(r"\bnew\b", member_release):
        errors.append("E3 BestiaryMember.cs 不许 new：事件委托只在字段为空时由方法组建一次")

    # ---------------- F. 习性接线 ----------------
    tick = compact(method_body(eco, "internal void Tick(CharacterMainControl player, float now)"))
    in_order(tick, ["if (disposed) return;", "this.player = player;", "for (int i = members.Count - 1; i >= 0; i--)", "try {",
                    "if (m == null || m.Down || !m.Alive) { Sweep(i, m, now); continue; }", "TickMember(m, hasPlayer, at, now);",
                    "catch (Exception e) { WarnOnce("], "F1 Tick（倒序、逐个 try、倒下的出列）", errors)
    sweep = compact(method_body(eco, "private void Sweep("))
    in_order(sweep, ["members.RemoveAt(index);", "if (!m.Down) MemberDown(m, m.LastSeen, null, now);", "m.Unsubscribe();", "m.Ecology = null;"],
             "F1 Sweep（事件漏了按最后位置记尸体）", errors)
    in_order(tick_member, [
        "m.LastSeen = pos;",
        "if (!ReferenceEquals(m.Leader, null) && (m.Leader.Down || !m.Leader.Alive)) Rout(m, null, now);",
        "if (!m.Subscribed && hp < m.LastHealth - 0.01f)",
        "bool active = c.gameObject.activeInHierarchy;",
        "if (active && HoldLairFollower(m, ai, pos)) return;",
        "bool dormant = active && TickAbility(m, ai, pos, hasPlayer, at, now);",
        "if (m.Mode == BestiaryEcoMode.Flee)",
        "else if (m.Mode == BestiaryEcoMode.Scavenge) { if (ai.searchedEnemy != null || BestiaryEcologyRules.Over(m.ModeUntil, now)) EndScavenge(m); else if (active) TryScoop(m, pos); }",
        "if (!active || dormant) return;",
        "bool spotted = hasPlayer && BestiaryEcologyRules.Spotted((pos - at).sqrMagnitude);",
        "BestiaryEcologyRules.FleeCause(family.Traits, m.Mode == BestiaryEcoMode.Flee, spotted, false, LowHealth(c.Health), m.SkittishUsed);",
        "if (ShiftOver(m, family, ai, pos, hasPlayer, at, now)) return;",
        "if (family.Has(BestiaryTrait.Hunter)) { BoltPrey(m, ai, pos, now); TryHunt(m, ai, pos, now); }",
        "if (family.Has(BestiaryTrait.Scavenger)) TryScavenge(m, ai, pos, now);",
    ], "F2 TickMember（领队兜底 → 血量兜底 → 招式 → 计时（拾尸中翻到尸体叼材料）→ 隐藏 / 潜伏不起新习性 → 逃跑 → 换班 → 追近撒腿 → 捕猎 → 拾尸）", errors)
    # 未孵蛋和正在返巢的可见手下有各自门控；其余隐藏与伏击潜伏成员须经过到点还原后才能早返。
    egg_gate = "if (IsUnhatchedEgg(m) && (!active || TickEgg(m, ai, pos, now))) return;"
    lair_gate = "if (active && HoldLairFollower(m, ai, pos)) return;"
    gate_from = tick_member.find("bool active = c.gameObject.activeInHierarchy;")
    gate_to = tick_member.find("if (m.Mode == BestiaryEcoMode.Flee)")
    before_timers = tick_member[gate_from:gate_to]
    if (tick_member.count("if (!active") != 1 or tick_member.count("TickAbility(") != 1
            or before_timers.count(egg_gate) != 1 or before_timers.count(lair_gate) != 1
            or "return" in before_timers.replace(egg_gate, "", 1).replace(lair_gate, "", 1)):
        errors.append("F2 TickMember 的隐藏 / 潜伏门只许一道 if (!active || dormant) return;，放在逃跑 / 拾尸计时之后（隐藏时到点照样还原感知）")
    hold = compact(method_body(eco, "private void HoldFlee("))
    for needle in ("ai.searchedEnemy = null;", "m.Character.SetRunInput(true);", "ai.patrolPosition = m.Destination;",
                   "BestiaryEcologyRules.ShouldRepick(("):
        if needle not in hold:
            errors.append("F3 HoldFlee 逃跑中每秒重压目标、奔跑与巡逻点，缺少: " + needle)
    start = compact(method_body(eco, "private void StartFlee("))
    in_order(start, ["if (m.LeaderLinked) Unlink(m, false);", "SuppressPerception(m, ai);", "ai.searchedEnemy = null;",
                     "PickDestination(m, pos);", "ai.patrolPosition = m.Destination;",
                     "if (m.Character.gameObject.activeInHierarchy) ai.MoveToPos(m.Destination);",
                     "m.Character.SetRunInput(true);", "fleeStarts++;", "if (families[m.FamilyIndex].Slot == BestiarySlot.Rare) rareFlees++;"],
             "F3 StartFlee（脱队、压感知、清目标、挑目的地、跑、计数）", errors)
    pick = compact(method_body(eco, "private void PickDestination("))
    in_order(pick, ["for (int k = 0; k < BestiaryEcologyRules.FleeTries; k++)", "BestiaryEcologyRules.FleeDirection(ax, az, seed, salt, k, out dx, out dz);",
                    "BestiaryEcologyRules.FleeDistance", "SpawnPositionHelper.TryResolveReachableFrom(raw, pos, BestiaryEcologyRules.FleeSnap, 0f, out resolved)"],
             "F3 PickDestination（候选方向轮换、吸到可走面并连通）", errors)
    react = compact(method_body(eco, "private void ReactToHurt("))
    in_order(react, ["if (real && family.Has(BestiaryTrait.Caller) && !m.Called) { m.Called = true; Call(m, attacker); }",
                     "if (m.Mode == BestiaryEcoMode.Flee)", "ai.searchedEnemy = null;",
                     "BestiaryEcologyRules.FleeCause(family.Traits, false, false, real, LowHealth(m.Character.Health), m.SkittishUsed);",
                     "StartFlee(m, cause, attacker, now);"], "F4 ReactToHurt（第一次挨打喊人、在逃重压、该逃就逃）", errors)
    call = compact(method_body(eco, "private void Call("))
    in_order(call, ["if (source == null || source == caller.Character || source.mainDamageReceiver == null) source = player;",
                    "BestiaryEcologyRules.Answers(", "ai.searchedEnemy = target;", "ai.SetNoticedToTarget(target);", "calls++;"],
             "F4 Call（攻击者拿不到退回玩家、按 Answers 挑同伴、设目标）", errors)
    hunt = compact(method_body(eco, "private void TryHunt("))
    in_order(hunt, ["BestiaryEcologyRules.CanHunt(ai.searchedEnemy != null, m.Mode, m.HuntReadyAt, now)", "IsPrey(prey, o.FamilyIndex)",
                    "oc.Team == own", "BestiaryEcologyRules.InHuntRange(d2)", "ai.searchedEnemy = target;", "ai.SetNoticedToTarget(target);",
                    "m.HuntReadyAt = now + BestiaryEcologyRules.HuntCooldown;", "hunts++;"], "F5 TryHunt（冷却、猎物家族、异阵营、半径、设目标）", errors)
    scav = compact(method_body(eco, "private void TryScavenge("))
    in_order(scav, ["BestiaryEcologyRules.CanScavenge(ai.searchedEnemy != null, m.Mode, following)",
                    "corpses.Find(pos.x, pos.y, pos.z, now, BestiaryEcologyRules.ScavengeRadius, m.LastCorpseSerial);",
                    "GoScavenge(m, ai, slot, 0f, now);"], "F6 TryScavenge（门槛、最近新尸体）", errors)
    in_order(compact(method_body(eco, "private bool GoScavenge(")),
             ["if (!corpses.Claim(slot, serial)) return false;", "m.ModeUntil = now + BestiaryEcologyRules.ScavengeSeconds + travel;",
              "ai.patrolPosition = corpse;", "scavenges++;"], "F6 GoScavenge（认领、转一会儿）", errors)
    # 入镜（BestiaryEcologyScenes）：每秒在成员循环之后看一次；有场数上限与安静门；只挑屏幕外的现成成员，不造怪、不瞬移、不分配。
    if tick.count("TickScenes(hasPlayer, at, now);") != 1 or tick.find("TickScenes(") < tick.find("TickMember(") \
            or callers(eco, "TickScenes", sigs) != ["internal void Tick("]:
        errors.append("F10 TickScenes 只在 Tick 的成员循环之后调一次")
    in_order(compact(method_body(scenes, "private void TickScenes(")),
             ["if (!hasPlayer || scenes >= BestiaryEcologyRules.SceneLimit) return;",
              "if (!BestiaryEcologyRules.SceneDue(scenes, sceneReadyAt, sceneQuietSince, now)) return;", "scenes++;"],
             "F10 TickScenes（场数上限、时机、记一场）", errors)
    if scenes.count("BestiaryEcologyRules.SceneOffscreen(") != 3 \
            or re.search(r"\bforeach\b|=>|\bSetPosition\b|\bInstantiate\b|\bnew\s+(?!Vector3\b)", scenes):
        errors.append("F10 BestiaryEcologyScenes 的演员都要从屏幕外挑（三处），不造怪、不瞬移、不分配")
    if compact(method_body(eco, "private void EndScavenge(")) != \
            "m.Mode = BestiaryEcoMode.Normal; ReleaseCorpse(m); AICharacterController ai = AiOf(m); if (ai != null) ai.patrolPosition = m.Home;":
        errors.append("F6 EndScavenge 退还认领、巡逻点回出生处")
    down = compact(method_body(eco, "private void MemberDown("))
    in_order(down, ["m.Down = true;", "corpses.Add(at.x, at.y, at.z, now);", "ReleaseCorpse(m);", "if (!ReferenceEquals(f, m) && ReferenceEquals(f.Leader, m)) Rout(f, killer, now);"],
             "F7 MemberDown（当场记尸体、手下溃散）", errors)
    if "MemberDown(m, at, info.fromCharacter, Time.time);" not in compact(method_body(eco, "internal void OnMemberDead(")):
        errors.append("F7 倒下事件当场按当时位置记尸体")
    rout = compact(method_body(eco, "private void Rout("))
    in_order(rout, ["BestiaryEcologyRules.RoutDue(", "f.Leader = null;", "f.Routed = true;", "routs++;", "StartFlee(f, BestiaryFleeCause.Rout, killer, now);"],
             "F7 Rout（每个手下一次、清领队、逃）", errors)
    spawned = compact(method_body(eco, "internal void OnSpawned("))
    in_order(spawned, ["member.Ecology == this) return;", "member.Home = ai.patrolPosition;", "members.Add(member);",
                       "leader.Ecology == this && !leader.Down && leader.Alive) Link(member, leader);", "member.Subscribe()"],
             "F8 OnSpawned（幂等、记出生巡逻点、带队、订阅）", errors)
    if compact(method_body(eco, "internal void OnCorpse(Vector3 position, float now)")) != \
            "if (disposed) return; corpses.Add(position.x, position.y, position.z, now);":
        errors.append("F8 OnCorpse 只把官方尸体记进缓冲")
    raw_eco = compact(raw.get("BestiaryEcology.cs", ""))
    dev = raw_eco[raw_eco.find("#if BOSSRUSH_DEV"):]
    for field in ("PackFollowing = following", "FleeStarts = fleeStarts", "RareFlees = rareFlees", "Routs = routs",
                  "Scavenges = scavenges", "Hunts = hunts", "Calls = calls"):
        if "s." + field + ";" not in dev:
            errors.append("F9 DevObserve（#if BOSSRUSH_DEV 内）缺少 s.%s;" % field)
    if "BestiaryEcologyRules.Following(m.Alive, m.LeaderLinked, leaderAlive)" not in dev:
        errors.append("F9 PackFollowing 按 BestiaryEcologyRules.Following 数")

    # ---------------- G. 机制库 A 档 ----------------
    for name in MECH_FILES + ("BestiaryMechanicJudge.cs", "BestiaryRaidBrood.cs"):
        if name not in sources:
            errors.append("G 缺少 Bestiary/Mechanics/%s" % name)
    listen = compact(method_body(eco, "private void Listen()"))
    if listen != "if (hearing) return; if (soundHandler == null) soundHandler = OnSound; " + SOUND_SUB + " hearing = true;":
        errors.append("G1 Listen 必须先判已订阅、委托缓存在字段、订阅后置布尔，实际: " + listen)
    unlisten = compact(method_body(eco, "private void Unlisten()"))
    in_order(unlisten, ["if (!hearing) return;", "hearing = false;", SOUND_UNSUB], "G1 Unlisten（先清布尔再退订，幂等）", errors)
    for name, where in (("Listen", ["private bool MechanicsOpen("]), ("Unlisten", ["private void MechanicsDispose("]),
                        ("MechanicsOpen", ["internal BestiaryEcology("]), ("MechanicsDispose", ["public void Dispose("])):
        got = callers(eco, name, sigs)
        if got != where:
            errors.append("G1 %s 只许在 %s 调，实际 %s" % (name, where, got))
    on_sound = compact(method_body(eco, "private void OnSound(AISound sound)"))
    if not on_sound.startswith("try { if (disposed || sound.soundType != SoundTypes.combatSound) return;") \
            or "catch (Exception e) { WarnOnce(" not in on_sound or re.search(r"\bai\b|\bmembers\b|MoveToPos", on_sound):
        errors.append("G1 OnSound 整体 try/catch、只认枪响、只记下位置与时刻（不碰官方 AI、不扫成员），实际: " + on_sound)
    in_order(compact(method_body(eco, "public void Dispose()")), ["AbilityDispose();", "MechanicsDispose();", "members.Clear();"],
             "G1 Dispose（先关招式，再关机制库：摘修饰、清队列、退订枪声）", errors)
    if "if (MechanicsOpen(families)) watchPlayerHits = true;" not in compact(ctor or ""):
        errors.append("G2 构造时 MechanicsOpen（有命中词条的家族才订阅玩家挨打、有拾荒的才订枪声）")
    hooks = (
        ("MechanicSpawned", "internal void OnSpawned(", ["AbilitySpawned(member, Time.time);", "MechanicSpawned(member, Time.time);"]),
        ("MechanicDown", "private void MemberDown(", ["AbilityDown(m, at, now);", "MechanicDown(m, at, now);"]),
        ("MechanicKilled", "internal void OnMemberDead(", ["MechanicKilled(m, info);", "MemberDown(m, at, info.fromCharacter, Time.time);"]),
        ("MechanicStruck", "internal void OnMemberHurt(", ["AbilityStruck(m, info, Time.time);", "MechanicStruck(m, info, Time.time);"]),
        ("TickMechanic", "private void TickMember(", [egg_gate,
                                                       "bool dormant = active && TickAbility(m, ai, pos, hasPlayer, at, now);",
                                                       "if (active && !dormant) TickMechanic(m, ai, pos, hasPlayer, at, now);",
                                                       "if (m.Mode == BestiaryEcoMode.Flee)"]),
    )
    eco_sigs = method_signatures(eco_only)
    for name, where, needles in hooks:
        got = callers(eco_only, name, eco_sigs)
        if got != [where]:
            errors.append("G2 %s 在 BestiaryEcology.cs 里只许在 %s 调，实际 %s" % (name, where, got))
        in_order(compact(method_body(eco_only, where)), needles, "G2 %s 接在 %s 里的位置" % (name, where), errors)
    in_order(compact(method_body(mech, "private bool TickEgg(")),
             ["if (now < st.HatchAt) { HoldEgg(ai); mechFrame = true; return true; }", "st.Hatched = true;",
              "UpdateRoot(m, st);", "BestiaryFxEggPulse.Hatch(c.transform, pos);", "AbilitySpawned(m, now);", "return false;"],
             "G2 蛋只按到点孵化，孵化后才初始化招式", errors)
    in_order(compact(method_body(eco_only, "private void ReactToHurt(")),
             ["if (IsUnhatchedEgg(m)) return;", "AbilityHurt(m, attacker, real, now);"],
             "G2 未孵化的蛋受击不触发家族行为", errors)
    if sorted(callers(eco_only, "MechanicRelease", eco_sigs)) != sorted(["internal void Forget(", "private void Sweep("]):
        errors.append("G2 MechanicRelease 在 BestiaryEcology.cs 里只许在 Forget 与 Sweep 调，实际 %s" % callers(eco_only, "MechanicRelease", eco_sigs))
    in_order(compact(method_body(eco_only, "private void Sweep(")), ["MemberDown(m, m.LastSeen, null, now);", "MechanicRelease(m);", "m.Unsubscribe();"],
             "G2 Sweep（倒下清点时把机制状态还回池子）", errors)
    if "if (attacker != null) MechanicPlayerHit(attacker, watchedPlayer, Time.time);" not in compact(method_body(abil, "private void OnPlayerHurt(")):
        errors.append("G2 玩家挨打（招式层的订阅）转给 MechanicPlayerHit")
    guard_mul = compact(method_body(abil, "internal float GuardMultiplier("))
    if "float shell = ShellMultiplier(m, info, now); if (a == null || c == null) return shell;" not in guard_mul or "return scale * shell;" not in guard_mul:
        errors.append("G2 缩壳与招式减伤共用一个 ReceiverDamageScaling 登记：GuardMultiplier 乘 ShellMultiplier")
    if "if (m.Mech != null) m.Mech.Casts++;" not in compact(method_body(abil, "private void Used(")):
        errors.append("G2 放招计数给施法瞬移数招（Used 里 m.Mech.Casts++）")
    if "BestiaryAbility a = m.RushAbility != null ? m.RushAbility : m.Ability;" not in compact(method_body(abil, "private void FrameRush(")) \
            or "m.RushAbility = a;" not in compact(method_body(abil, "private bool StartRush(")):
        errors.append("G2 冲锋借扑击管线：StartRush 记下这一次的招式、FrameRush 读它")
    raw_mech = {n: raw.get(n, "") for n in MECH_FILES}
    for name in MECH_FILES:
        src = sources.get(name, "")
        at = src.find("#if BOSSRUSH_DEV")
        body = src if at < 0 else src[:at] + src[src.find("#endif", at):]
        for m_new in re.finditer(r"\bnew\s+([\w.]+)", body):
            line = body[body.rfind("\n", 0, m_new.start()) + 1:body.find("\n", m_new.end())].strip()
            if m_new.group(1) in ("Vector3", "BestiaryBroodRequest"):
                continue
            if re.match(r"(private|internal) readonly [\w<>\[\]]+ \w+ = (NewPool<|new (int|BestiaryBroodRequest)\[|new List<BossRushStatModifierRecord>\()", line):
                continue
            errors.append("G3 %s 多了一处分配: %s" % (name, line[:120]))
        for banned in (r"\bforeach\b", r"=>", r"\bdelegate\b", r"\bSystem\.Linq\b", r"\.ToArray\(", r"\.ToList\(", r"\bstring\.Format\b",
                       r"\$\"", r"\.Contains\(", r"\bMonoBehaviour\b", r"\bvoid Update\(", r"\bAddComponent\b", r"\.SetPosition\(",
                       r"\.Hurt\(", r"\bdamageValue\b", r"\bReceiverDamageScaling\b"):
            if re.search(banned, body):
                errors.append("G3/G4 %s 出现 %s：机制每帧 / 每秒不分配、不挂组件、伤害与减伤只经招式管线" % (name, banned))
    frame_mech = compact(method_body(mech, "private bool FrameMechanics(float now)"))
    if "if (now >= steerAt) { steerAt = now + 1f / BestiaryMechanicRules.GaitHz; steering = Steer(now); }" not in frame_mech:
        errors.append("G4 转向在 Frame 里按 BestiaryMechanicRules.GaitHz 节流")
    steer = compact(method_body(mech, "private bool Steer(float now)"))
    if "float r2 = BestiaryMechanicRules.GaitRadius * BestiaryMechanicRules.GaitRadius;" not in steer or "if (HorizontalD2(pos, at) > r2) continue;" not in steer:
        errors.append("G4 转向只给离玩家 GaitRadius 内的成员")
    adds = re.findall(r"RuntimeStatModifierTracker\.TryAdd\([^;]*?,\s*([\w.]+),\s*ModifierContext\)", mech)
    if sorted(adds) != sorted(["st.RootRecords"] * 2 + ["st.NightRecords"] * 4 + ["mudRecords"]):
        errors.append("G4 官方修饰只在定身（2）、入夜（4）、糊泥（1）挂，实际 %s" % adds)
    release = compact(method_body(mech, "private void MechanicRelease(BestiaryMember m)"))
    for needle in ("RuntimeStatModifierTracker.RemoveAll(st.RootRecords, ModifierContext);", "RuntimeStatModifierTracker.RemoveAll(st.NightRecords, ModifierContext);",
                   "if (st.Leaping) Land(m, st);", "EndShell(st, false);", "st.Clear();"):
        if needle not in release:
            errors.append("G4 MechanicRelease 要摘掉定身与入夜修饰、放下模型、收壳、还回池子，缺少: " + needle)
    if "ClearMud();" not in compact(method_body(mech, "private void MechanicsDispose()")) or \
            "RuntimeStatModifierTracker.RemoveAll(mudRecords, ModifierContext);" not in compact(method_body(mech, "private void ClearMud()")):
        errors.append("G4 关闭时摘掉玩家身上的糊泥")
    local = re.findall(r"(\w+)\.localPosition\s*=(?!=)\s*([^;]+);", mech)
    if local != [("model", "new Vector3(0f, 4f * LeapGait.Height * t * (1f - t), 0f)"), ("model", "Vector3.zero")]:
        errors.append("G4 模型根 localPosition 只在高跳弧线与落地两处写，实际 %s" % local)
    hits = [s for s in method_signatures(mech) if re.search(r"(?<![\w.])Hit(One|Area)\(", method_body(mech, s) or "")]
    if hits != ["private void FrameLatch("]:
        errors.append("G4 机制库自己结算伤害只在吸附一处（HitOne），其余借招式管线，实际 %s" % hits)

    # ---------------- G5. P11 拟态 / 骑乘 / 偷东西 / 吸附遮视野 ----------------
    for name in ("BestiaryLostItems.cs", "BestiaryMimics.cs", "BestiaryMounts.cs", "BestiaryRaidMimic.cs", "BestiaryFxLatchVeil.cs"):
        if name not in sources:
            errors.append("G5 缺少 %s" % name)
    disguise = compact(method_body(mech, "private void Disguise("))
    in_order(disguise, ["BestiaryAbility lurk = BestiaryMechanicJudge.MimicLurk;", "m.Ability = lurk;", "if (!m.Dormant) StartAmbush(m, lurk, now);",
                        "st.Disguised = true;", "st.Box = BestiaryMimics.Disguise(m.Character, families[m.FamilyIndex].Id);"],
             "G5 Disguise（潜伏招式、借伏击沉下去、套箱子）", errors)
    reveal = compact(method_body(mech, "private void Reveal("))
    in_order(reveal, ["st.Disguised = false;", "BestiaryMimics.Crack(box, pos);", "m.Ability = abilityOf[m.FamilyIndex];",
                      "RecordMechanicUse(m, BestiaryMechanic.Mimic);", "BestiaryHitFeel.Play(BestiaryHitScene.SignatureMoves, BestiaryHitTier.Medium,",
                      "StartRush(m, BestiaryMechanicJudge.MimicPounce, p, pos, p.transform.position, now);"],
             "G5 Reveal（箱子裂开、换回本家族招式、中档打击感、借扑击管线扑人）", errors)
    if len(re.findall(r"(?<![\w.])Reveal\(", mech)) != 4 or "BestiaryMechanicJudge.MimicReveals(st.Gait, true," not in compact(method_body(mech, "private int FrameMimics(")):
        errors.append("G5 现形只经 Reveal（FrameMimics 按 MimicReveals 走近判、Tape、Dev 触发三个调用点）")
    tape = compact(method_body(mech, "internal bool Tape(Vector3 at, float now)"))
    in_order(tape, ["BestiaryMember m = NearestMimic(at);", "if (m.Dormant) Emerge(m, BestiaryMechanicJudge.MimicLurk, null, now);",
                    "if (st.Disguised) Reveal(m, st, now, false);", "ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, until);", "tapes++;",
                    "BestiaryHitFeel.Play(BestiaryHitScene.ConsumableEffect, BestiaryHitTier.Medium,"],
             "G5 Tape（最近的拟态、现形不扑、借加成定住、中档打击感）", errors)
    if "if (!BestiaryMechanicJudge.TapeApplies(true, d2) || d2 >= bestD2) continue;" not in compact(method_body(mech, "private BestiaryMember NearestMimic(")):
        errors.append("G5 封箱胶带只认 TapeApplies 半径内最近的拟态")
    bind = compact(method_body(mech, "private void BindSteed("))
    in_order(bind, ["if (rs == null || rider.Ecology != this || rider.Down || !rider.Alive || rs.Mounted) return;",
                    "if (!BestiaryMounts.Board(rider.Character, steed.Character)) return;", "rs.Mounted = true;", "RegisterGuard(rider);",
                    "RecordMechanicUse(rider, BestiaryMechanic.Mount);"], "G5 BindSteed（骑手还在才骑、借同一个减伤登记）", errors)
    if "EnqueueBrood(BestiaryBroodKind.Mount, i, m.Character.transform.position, m, 1f, 1f, now);" not in compact(method_body(mech, "private void CallSteed(")):
        errors.append("G5 坐骑只经代刷队列（BroodKind.Mount，本体是骑手）刷")
    if len(re.findall(r"BestiaryMounts\.Board\(", mech)) != 1 or len(re.findall(r"BestiaryMounts\.Alight\(", mech)) != 1 \
            or len(re.findall(r"BestiaryMounts\.Ride\(", mech)) != 1:
        errors.append("G5 骑上只在 BindSteed、每帧跟只在 FrameMounts、落地只在 Dismount")
    shell = compact(method_body(mech, "private float ShellMultiplier("))
    if "float mount = BestiaryMechanicJudge.MountScale(st.Mounted);" not in shell or shell.count("* mount;") != 2:
        errors.append("G5 骑手减伤乘进 ShellMultiplier（MountScale），不另登记")
    mounts = sources.get("BestiaryMounts.cs", "")
    if re.findall(r"(\w+)\.localPosition\s*=(?!=)\s*([^;]+);", mounts) != [
            ("transform", "new Vector3(0f, BestiaryMechanicJudge.MountHeight, 0f)"), ("transform", "Vector3.zero")] \
            or "rider.characterModel.transform.localPosition = new Vector3(0f, BestiaryMechanicJudge.MountHeight, 0f);" not in compact(method_body(mounts, "internal static bool Board(")) \
            or "rider.characterModel.transform.localPosition = Vector3.zero;" not in compact(method_body(mounts, "internal static void Alight(")):
        errors.append("G5 BestiaryMounts 只改骑手自己官方模型根的 localPosition：骑上抬高、落地写回 Vector3.zero")
    enabled = re.findall(r"MovementEnabled\s*=(?!=)\s*(\w+);", mounts)
    if enabled != ["false", "true"] or "rider.movementControl.MovementEnabled = false;" not in compact(method_body(mounts, "internal static bool Board(")):
        errors.append("G5 骑手的移动只在骑上时关、落地时开（照官方开车），实际 %s" % enabled)
    for banned in (r"\.SetActive\(", r"\.enabled\s*=(?!=)", r"\bRenderer\b", r"\.Hurt\(", r"\bAddComponent\b", r"ridingVehicleType"):
        if re.search(banned, mounts):
            errors.append("G5 BestiaryMounts 出现 %s：骑乘只挪骑手自己、不改官方显隐与载具动画" % banned)
    lost_src = sources.get("BestiaryLostItems.cs", "")
    bridge = clean_source((ROOT / "Utilities/RaidScenes/ModRaidSceneBridge.cs").read_text(encoding="utf-8-sig"))
    in_order(compact(method_body(bridge, "private static bool SaveBeforeLoadPrefix(")),
             ["if (!ShouldSaveBeforeLoad(__instance)) return false;", "BestiaryLostItems.OnBeforeSceneSave(__instance);", "return true;"],
             "G5 切图前缀获准保存后，须在官方角色快照之前归还失物", errors)
    in_order(compact(method_body(lost_src, "internal static void OnBeforeSceneSave(")),
             ["level != LevelManager.Instance", "raid.Level != level", "raid.LostItems.ReturnForDeparture(BestiaryLostEvent.SceneChange);"],
             "G5 只给即将保存的本关卡归还失物", errors)
    listen_lost = compact(method_body(lost_src, "private void Listen()"))
    in_order(listen_lost, ["if (listening || disposed) return;", "if (evacHandler == null) evacHandler = Evacuated;",
                           "if (loadingHandler == null) loadingHandler = LoadingScene;", THEFT_SUBS[0][0], THEFT_SUBS[1][0], "listening = true;"],
             "G5 失物账 Listen（先判布尔、委托缓存、订阅后置布尔）", errors)
    unlisten_lost = compact(method_body(lost_src, "private void Unlisten()"))
    in_order(unlisten_lost, ["if (!listening) return;", "listening = false;", THEFT_SUBS[0][1], THEFT_SUBS[1][1]],
             "G5 失物账 Unlisten（先清布尔再退订，幂等）", errors)
    in_order(compact(method_body(lost_src, "public void Dispose()")), ["closing = true;", "ReturnAll(BestiaryLostEvent.ReturnCall);", "disposed = true;", "Unlisten();", "if (open > 0)"],
             "G5 失物账关闭（先送回没结的再退订）", errors)
    steal = compact(method_body(lost_src, "internal int Steal("))
    in_order(steal, ["int cap = BestiaryMechanicRules.ThiefCap(tier);", "BestiaryMechanicJudge.PickSteal(count, seed, salt);", "item.Detach();",
                     "e.State = BestiaryLostState.Held;", "open++;", "stolen++;", "Listen();", "item.transform.SetParent(null);", "pins.PinOn("], "G5 失物账 Steal（档位上限、散列挑一件、整件摘下、记账、订阅）", errors)
    in_order(compact(method_body(lost_src, "private void Step(")),
             ["BestiaryMechanicJudge.LostStep(e.State, ev, out next);", "case BestiaryLostAction.SendBack:",
              "if (!SendBack(e)) break;", "e.State = next;", "Close(e);"],
             "G5 失物状态只经 LostStep 走，确认交付后才关闭账目", errors)
    in_order(compact(method_body(lost_src, "internal bool ReturnAll(")),
             ["if (sending) return false;", "if (e.State != BestiaryLostState.Held && e.State != BestiaryLostState.Ground) continue;",
              "Step(e, e.State == BestiaryLostState.Ground && PickedUp(e) ? BestiaryLostEvent.PickedUp : cause);",
              "if (open == 0) Unlisten();", "return open == 0;"],
             "G5 归还前重查是否已拾取，投递失败保留账目与订阅", errors)
    in_order(compact(method_body(lost_src, "private bool SendBack(")),
             ["if (sending) return false;", "if (HasInventoryOwner(item)) return true;", "if (item == null || item.IsBeingDestroyed) return false;",
              "sending = true;", "if (!HasInventoryOwner(item)) ItemUtilities.SendToPlayer(item, false, true);",
              "bool owned = HasInventoryOwner(item) || SkyIslandInventoryTransaction.HasBufferReceipt(instanceId, e.TypeId);",
              "e.Count = Math.Max(0, remaining - received);", "if (!TrimRemainder(item, e.Count)) return false;",
              "ok = owned || received >= remaining;", "if (!ok && (leaving || closing) && item != null && !item.IsBeingDestroyed)",
               "PlayerStorage.Push(item, true);", "owned = SkyIslandInventoryTransaction.HasBufferReceipt(instanceId, e.TypeId);",
               "ok = owned || HasInventoryOwner(item);",
              "finally { sending = false; }", "return ok;"],
             "G5 只用官方投递无主原件，按实际交付确认，避免已入包的失物进入自合堆", errors)
    if len(re.findall(r"(?<![\w.])Lost\.Steal\(", mech)) != 1 or len(re.findall(r"(?<![\w.])Lost\.ThiefGone\(", mech)) != 1:
        errors.append("G5 习性层只在 Pickpocket 摸、只在 ReleaseP11 落地")
    # 拾荒叼材料（2026-12-09）：叼只在 TryScoop、放只在 DropCarried（倒下 MemberDown / 收回 Forget 各调一次）；
    # 失物账里这类账先分流给 CarryStep（不进 LostStep），不叼着就销毁、从不送给主角。
    eco_sigs = method_signatures(eco_only)
    in_order(compact(method_body(eco, "private void TryScoop(") or ""),
             ["if (m.CorpseSlot < 0) return;", "if (corpses.SerialAt(m.CorpseSlot) != m.CorpseSerial)",
              "corpses.PositionAt(m.CorpseSlot, out x, out y, out z);", "int slot = Lost.Scoop("],
             "G5 闻声调查没有尸体认领，先跳过空槽再查序号和位置", errors)
    if callers(eco, "Lost.Scoop", method_signatures(eco)) != ["private void TryScoop("] or len(re.findall(r"(?<![\w.])Lost\.Scoop\(", eco)) != 1:
        errors.append("G5 拾荒只在 TryScoop 叼地上的材料（Lost.Scoop 一处）")
    if callers(eco, "Lost.CarrierGone", method_signatures(eco)) != ["private void DropCarried("] \
            or sorted(callers(eco_only, "DropCarried", eco_sigs)) != ["internal void Forget(", "private void MemberDown("]:
        errors.append("G5 叼着的材料只在 DropCarried 放下，且只由倒下（MemberDown）与收回（Forget）调")
    in_order(compact(method_body(lost_src, "private void Step(")),
             ["if (e.FromGround) { CarryStep(e, ev); return; }", "BestiaryMechanicJudge.LostStep(e.State, ev, out next);"],
             "G5 拾荒叼走的地上材料先分流，不进失物状态机", errors)
    carry = compact(method_body(lost_src, "private void CarryStep(") or "")
    in_order(carry, ["bool land = (ev == BestiaryLostEvent.ThiefDown || ev == BestiaryLostEvent.ThiefRecalled) && !leaving && !closing;",
                     "Vector3 at = ev == BestiaryLostEvent.ThiefDown ? e.LastPos : e.Origin;", "SkyIslandInventoryTransaction.DestroyUnowned(item);",
                     "Close(e);", "if (landed) NoteGround(item);"],
             "G5 叼着的材料：倒下落脚下、收回落原处、离图销毁", errors)
    if "SendToPlayer" in carry or "SendBack" in carry or "Notice(" in carry:
        errors.append("G5 拾荒叼走的是地上的材料，不送给主角、不提示")
    death_patch = ROOT / "Patches" / "Combat" / "CharacterOnDeadPatch.cs"
    patch_src = clean_source(death_patch.read_text(encoding="utf-8-sig")) if death_patch.exists() else ""
    in_order(compact(method_body(patch_src, "public static void Prefix(")), ["StormSurgeRuntime.OnCharacterDead(__instance, dmgInfo);",
                                                                            "BestiaryLostItems.OnCharacterDead(__instance);"],
             "G5 主角倒下在官方 OnDead 前缀里先送回失物", errors)
    show = callers(mech, "ShowVeil", method_signatures(mech))
    close = callers(mech, "CloseVeil", method_signatures(mech))
    if show != ["private void ApplyHitAffixes("] or "if (ReferenceEquals(victim, player)) ShowVeil(st.Latch);" not in compact(method_body(mech, "private void ApplyHitAffixes(")):
        errors.append("G5 吸附遮视野只在吸附咬住主角时糊上，实际 %s" % show)
    if sorted(set(close)) != sorted(["private void FrameLatch(", "private void MechanicRelease(", "private void MechanicsDispose(",
                                     "private void ShowVeil(", "internal string DevTrigger("]) \
            or compact(method_body(mech, "private void FrameLatch(")).count("CloseVeil();") != 2:
        errors.append("G5 那片墨在吸附松开（两处）、注销、关闭、Dev 重置时撤掉，实际 %s" % close)
    # 2026-12-01 合并 P11 与 PC1 时补：凡是把吸附松开（latchBy = null）的地方都要同时撤墨，
    # 包括消耗品摘状态 WardClear 与 F3 试吸附前的清场（Consumables/BestiaryEcologyWards.cs，不在上面那两个文件里）。
    for name, src in sorted(sources.items()):
        flat = compact(src)
        for hit in re.finditer(r"(?<![\w.])latchBy = null;", flat):
            if "CloseVeil();" not in flat[hit.end():hit.end() + 60]:
                errors.append("G5 %s 松开吸附（latchBy = null）后没紧跟 CloseVeil()，主角脸上那片墨会一直挂着" % name)
    # 2026-12-01 合并 PC2 时补：岚染拟态装着箱子时贴身雾先藏着（特效在生成时就挂上），现形再放开，否则箱子上冒雾等于提前露馅。
    taint = sources.get("BestiaryFxStormTaint.cs", "")
    if ("if (m.StormFx != null) m.StormFx.Hold(true);" not in compact(method_body(mech, "private void Disguise("))
            or "if (m.StormFx != null) m.StormFx.Hold(false);" not in compact(method_body(mech, "private void Reveal("))
            or "SetShown(!held && Near(at));" not in compact(method_body(taint, "private void LateUpdate("))
            or "held = false;" not in compact(method_body(taint, "private void Bind("))):
        errors.append("G5 岚染拟态：装箱时 StormFx.Hold(true)、现形时 Hold(false)，贴身特效每帧按 held 不画、回池重挂时清掉 held")

    if errors:
        print("FAIL: BestiaryEcologyGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryEcologyGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
