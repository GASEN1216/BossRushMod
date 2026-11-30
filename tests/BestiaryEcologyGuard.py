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
      猎物、来帮忙的同伴与招式打到的人都从登记的 members 与 Tick 交来的玩家里挑。
B. 改过的字段在结束与 Dispose 时还原：
   1. 三个感知字段在习性层里各只写两次：SuppressPerception 先保存原值（只在没保存过时）再写逃跑值，
      RestorePerception 原样写回并清标志。
   2. SuppressPerception 只在 StartFlee 与 StartAmbush（伏击潜伏）调；RestorePerception 只在 EndFlee、Emerge（现身）与 RestoreMember 调；
      EndFlee 在逃跑到点时调；RestoreMember 在 Forget 与 Dispose 调。
   3. 官方 leader / leaderAI 只在 Link（先保存原值）与 Unlink（写回原值）里写。
   4. Dispose 先置 disposed、先关招式（AbilityDispose）、对活着的成员 RestoreMember、逐个退订并清引用，再清空登记与尸体；不销毁任何东西。
C. 不做运行时查找、不用反射、不加 Harmony Prefix（整个 Bestiary/）；习性层三个文件、纯判据与成员里不 GetComponent。
D. 事件订阅幂等且有退订：只订阅成员自己的官方 Health 实例事件 OnHurtEvent / OnDeadEvent，AddListener / RemoveListener
   全目录各三处：两处在 BestiaryMember，一处是招式层看玩家挨打（WatchPlayer / UnwatchPlayer，只在这一趟有命中附带的家族时订阅，
   换了玩家先退旧的、AbilityDispose 退订）；订阅先判已订阅、委托缓存在字段；退订先取出并清字段（幂等）；
   BestiaryMember.OnDestroy、BestiaryEcology 的 Forget / Sweep / Dispose 退订；只有 OnSpawned 订阅；
   Bestiary/ 里没有任何事件 += / -=；转发方法判空后转给习性层，习性层的挨打 / 倒下处理整体 try/catch。
E. 每秒 Tick 稳态不分配：BestiaryEcology.cs 除构造函数外只 new Vector3，不用 foreach、lambda、LINQ、字符串格式化；
   尸体缓冲只在字段初始化时分配数组；成员的事件委托在字段为空时才建。
F. 习性接线：Tick 倒序逐个 try、倒下的出列；TickMember 的先后（领队兜底 → 血量兜底 → 招式（只给醒着的）→ 逃跑 / 拾尸计时 →
   隐藏 / 伏击潜伏不起新习性 → 逃跑判定 → 捕猎 → 拾尸）；逃跑、呼救、捕猎、拾尸、溃散、倒下记尸体与 F3 计数的关键语句。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"

ECO_FILES = ("BestiaryEcology.cs", "BestiaryEcologyAbilities.cs", "BestiaryEcologyAbilityEffects.cs")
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
    raw = {p.name: p.read_text(encoding="utf-8-sig") for p in sorted(DIR.glob("*.cs"))}
    sources = {name: clean_source(text) for name, text in raw.items()}
    for name in ("BestiaryEcology.cs", "BestiaryEcologyRules.cs", "BestiaryMember.cs"):
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)
    for name in ECO_FILES:
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)
    eco_only = sources.get("BestiaryEcology.cs", "")
    abil = sources.get("BestiaryEcologyAbilities.cs", "") + "\n" + sources.get("BestiaryEcologyAbilityEffects.cs", "")
    # 习性层的三个 partial 合起来看：方法体、调用点与写字段次数都跨文件。
    eco = eco_only + "\n" + abil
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
    expect_takes = ["Blink", "HoldAmbush", "HoldFlee", "RestorePerception", "SuppressPerception", "TargetOf", "TickAbility", "TryCast",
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
    for name, where in (("SuppressPerception", ["private void StartFlee(", "private void StartAmbush("]),
                        ("RestorePerception", ["private void EndFlee(", "private void RestoreMember(", "private void Emerge("]),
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
    for name, src in sources.items():
        for banned in (r"\bFindObjectsOfType\b", r"\bFindObjectOfType\b", r"\bGetComponentsInChildren\b", r"\bGetComponentInChildren\b",
                       r"\bGameObject\.Find", r"\bFindWithTag\b", r"\bResources\.FindObjectsOfTypeAll\b",
                       r"\bSystem\.Reflection\b", r"\bBindingFlags\b", r"\.GetField\(", r"\.GetMethod\(", r"\.GetProperty\(",
                       r"\bActivator\.CreateInstance\b", r"\bAccessTools\b", r"\bTraverse\b", r"\bSetHiddenMember\b", r"\bGetHiddenMember\b",
                       r"\bHarmonyPrefix\b", r"(?<![\w.])Prefix\s*\(", r"\bHarmonyTranspiler\b"):
            if re.search(banned, src):
                errors.append("C %s 出现 %s：百兽志不做运行时查找、不用反射、不加 Harmony Prefix" % (name, banned))
    for name in ECO_FILES + ("BestiaryEcologyRules.cs", "BestiaryMember.cs"):
        if re.search(r"\bGetComponent\b", sources.get(name, "")):
            errors.append("C %s 不许 GetComponent：成员从 raid 交来的 BestiaryMember 认" % name)

    # ---------------- D. 事件订阅幂等且有退订 ----------------
    adds = [(n, m) for n, s in sources.items() for m in re.findall(r"[\w.]+\.AddListener\([^)]*\)", s)]
    if adds != [("BestiaryEcologyAbilities.cs", "h.OnHurtEvent.AddListener(playerHurtHandler)"),
                ("BestiaryMember.cs", "health.OnHurtEvent.AddListener(hurtHandler)"),
                ("BestiaryMember.cs", "health.OnDeadEvent.AddListener(deadHandler)")]:
        errors.append("D1 AddListener 只许 BestiaryMember 订阅自己 Health 的 OnHurtEvent / OnDeadEvent、招式层订阅玩家的 OnHurtEvent"
                      "（缓存的委托字段），实际 %s" % adds)
    removes = [(n, m) for n, s in sources.items() for m in re.findall(r"[\w.]+\.RemoveListener\([^)]*\)", s)]
    if removes != [("BestiaryEcologyAbilities.cs", "h.OnHurtEvent.RemoveListener(playerHurtHandler)"),
                   ("BestiaryMember.cs", "health.OnHurtEvent.RemoveListener(hurtHandler)"),
                   ("BestiaryMember.cs", "health.OnDeadEvent.RemoveListener(deadHandler)")]:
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
        if re.search(r"\bOn[A-Z]\w*\s*[-+]=", src) or re.search(r"[-+]=\s*(?:new\s+(?:Action|UnityAction|EventHandler)\b|On[A-Z]\w*\s*;)", src):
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
    if re.search(r"\bnew\b", member):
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
        "bool dormant = active && TickAbility(m, ai, pos, hasPlayer, at, now);",
        "if (m.Mode == BestiaryEcoMode.Flee)",
        "else if (m.Mode == BestiaryEcoMode.Scavenge) { if (ai.searchedEnemy != null || BestiaryEcologyRules.Over(m.ModeUntil, now)) EndScavenge(m); }",
        "if (!active || dormant) return;",
        "bool spotted = hasPlayer && BestiaryEcologyRules.Spotted((pos - at).sqrMagnitude);",
        "BestiaryEcologyRules.FleeCause(family.Traits, m.Mode == BestiaryEcoMode.Flee, spotted, false, LowHealth(c.Health), m.SkittishUsed);",
        "if (family.Has(BestiaryTrait.Hunter)) TryHunt(m, ai, pos, now);",
        "if (family.Has(BestiaryTrait.Scavenger)) TryScavenge(m, ai, pos, now);",
    ], "F2 TickMember（领队兜底 → 血量兜底 → 招式 → 计时 → 隐藏 / 潜伏不起新习性 → 逃跑 → 捕猎 → 拾尸）", errors)
    # 隐藏与伏击潜伏的成员也要走到点还原：门只许有一道，而且在计时之后；招式只给醒着的成员放、结果只记进 dormant。
    gate_from = tick_member.find("bool active = c.gameObject.activeInHierarchy;")
    gate_to = tick_member.find("if (m.Mode == BestiaryEcoMode.Flee)")
    if tick_member.count("if (!active") != 1 or tick_member.count("TickAbility(") != 1             or (0 <= gate_from < gate_to and "return" in tick_member[gate_from:gate_to]):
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
                    "if (!corpses.Claim(slot, serial)) return;", "m.ModeUntil = now + BestiaryEcologyRules.ScavengeSeconds;",
                    "ai.patrolPosition = corpse;", "scavenges++;"], "F6 TryScavenge（门槛、最近新尸体、认领、转一会儿）", errors)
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

    if errors:
        print("FAIL: BestiaryEcologyGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryEcologyGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
