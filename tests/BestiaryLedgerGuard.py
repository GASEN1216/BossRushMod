"""BestiaryLedgerGuard: 鸭科夫百兽志 P1「存档与页签」的结构不变式（2026-12-01，计划第 7 节、6.5、13.4）。

编解码往返、旧档默认值、未知 schema 只读与记账规则由执行回归 tests/fixtures/BestiaryRules（LedgerTests.cs）实跑；
本守卫钉那些夹具编不到的接线（共享存档层、死亡订阅、面板只读、立绘硬失败）：

1. 存档键：BossRush_Bestiary_v1 / BossRush_StormSurge_v1 只在 BestiarySaveData.cs 定义一次，编译清单里别处不写字面量；
   两个键都以 BossRush_ 开头（不写官方键），schemaVersion = 1。
2. 共享存档层：BestiaryLedger 恰有两个 BossRushSlotJsonStore（键、schema、Encode / ReadSchemaVersion / Decode / CreateDefault
   都指向 BestiarySaveCodec 与两个 StorageKey）、两个 BossRushSaveCoordinatorEngine（deferOutsideBaseScene=true）；
   Bestiary/ 与图鉴百兽志文件里不出现 SaveFile( / SaveGlobal( / SavesSystem.Save，SavesSystem 的键只用两个 StorageKey。
3. codec 字段：两个数据类的每个 Field* 常量 JSON 名互不相同、是小驼峰，并且在 Encode / EncodeSurge 与 Decode / DecodeSurge
   的方法体里各出现一次以上（加字段忘了编码或解码就红）。
4. 单一死亡订阅：百兽志复用鸭皇图鉴那一个全局死亡订阅（计划 6.5 / 13.3）——全编译清单里不出现 += / -= BestiaryRuntimeModule.OnGlobalDead，
   BestiaryRuntimeModule.OnGlobalDead(target, info) 恰一处、是 CodexKillCollector.OnGlobalDead 的第一句（在图鉴开关门之前），
   Utilities/PlayerLifecycleRuntimeHooks.cs 里 Health.OnDead += / -= CodexKillCollector.OnGlobalDead 各恰一处；Bestiary/ 里不订任何死亡 / 受伤事件；OnGlobalDead 只转 BestiaryLedger.CollectKill；CollectKill 只有这一个调用点，
   并保留击杀口径（主角或伙伴打倒，或打中过后被补刀；2026-12-09）、敌对、非基地、Mode H、遗种巢随从与实例去重这几道过滤；收回（BestiaryRaid.Recall）只销毁、不经伤害与死亡。
5. 页签只读：CodexView_Bestiary.cs 与 CodexBestiaryText.cs 只读 BestiaryLedger 的只读成员、只用 BestiaryLedgerRules 的纯查询，
   不碰 Store / Commit / RequestFlush / FlushPending / DevAutotestLedger* / SavesSystem，不原地改存档缓存。
6. 立绘硬失败：GetBestiaryPortrait 只走 bundle（LoadBundleSprite），不回落官方图标、别的立绘或散图；页签不调 GetPortrait /
   GetOfficialIcon，也不画首字占位。
7. 破法：招式表里每个 id 在 CodexBestiaryText.Counter 里都有 case。
8. 接线：新文件在编译清单里；BestiaryRuntimeModule 的 OnAwake / 每秒 / OnDestroy 调 EnsureSubscribed / Tick / ShutdownOnHostDestroy；
   CodexView 的 RefreshAll 先让页签接管、头部建页签按钮；实际生成的家族掉落进入账本。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Bestiary" / "Save" / "BestiarySaveData.cs"
CODEC = ROOT / "Bestiary" / "Save" / "BestiarySaveCodec.cs"
RULES = ROOT / "Bestiary" / "Save" / "BestiaryLedgerRules.cs"
LEDGER = ROOT / "Bestiary" / "Save" / "BestiaryLedger.cs"
MODULE = ROOT / "Bestiary" / "BestiaryRuntimeModule.cs"
RAID = ROOT / "Bestiary" / "BestiaryRaid.cs"
ABILITIES = ROOT / "Bestiary" / "BestiaryAbilityRules.cs"
HOOKS = ROOT / "Utilities" / "PlayerLifecycleRuntimeHooks.cs"
COLLECTOR = ROOT / "Integration" / "Codex" / "CodexKillCollector.cs"
TAB = ROOT / "Integration" / "Codex" / "CodexView_Bestiary.cs"
TEXT = ROOT / "Integration" / "Codex" / "CodexBestiaryText.cs"
VIEW = ROOT / "Integration" / "Codex" / "CodexView.cs"
PORTRAITS = ROOT / "Integration" / "Codex" / "CodexPortraitCache.cs"

sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

KEYS = {"BestiarySaveData": "BossRush_Bestiary_v1", "StormSurgeSaveData": "BossRush_StormSurge_v1"}
NEW_FILES = [
    "Bestiary/Save/BestiarySaveData.cs", "Bestiary/Save/BestiarySaveCodec.cs", "Bestiary/Save/BestiaryLedgerRules.cs",
    "Bestiary/Save/BestiaryLedger.cs", "Integration/Codex/CodexBestiaryText.cs", "Integration/Codex/CodexView_Bestiary.cs",
]
# 页签可以读的 BestiaryLedger 成员（都是只读属性或纯查询）
TAB_READS = {"Data", "Surge", "WorldStage", "HasWriteBarrier", "IsStoreFaulted", "SurgeHasWriteBarrier", "LastError",
             "Kills", "StormKills", "KilledFirst", "CurrentDay"}
# 页签可以用的记账规则（纯查询，不改数据）
TAB_RULE_READS = {"Kills", "StormKills", "FirstKillKey", "YesterdayTally", "MapBossRewardedOn"}
TAB_FORBIDDEN = ["SavesSystem", ".Store(", "Commit(", "RequestFlush", "FlushPending", "DevAutotestLedger",
                 "BestiarySaveCodec.Encode"]

errors = []


def err(msg):
    errors.append(msg)


def read(path):
    if not path.exists():
        err("缺文件 " + path.relative_to(ROOT).as_posix())
        return ""
    return clean_source(path.read_text(encoding="utf-8"))


def body_after(code, pattern, label):
    """返回 pattern 命中处之后第一个 { 到配对 } 之间的正文（跳过字符串与字符字面量）。"""
    m = re.search(pattern, code)
    if not m:
        err("找不到 " + label)
        return ""
    i = code.find("{", m.end())
    if i < 0:
        err(label + " 没有方法体")
        return ""
    depth = 0
    j = i
    n = len(code)
    while j < n:
        c = code[j]
        if c == '"':
            verbatim = j > 0 and code[j - 1] == "@"
            j += 1
            while j < n:
                if code[j] == "\\" and not verbatim:
                    j += 2
                    continue
                if code[j] == '"':
                    if verbatim and j + 1 < n and code[j + 1] == '"':
                        j += 2
                        continue
                    break
                j += 1
        elif c == "'":
            j += 1
            while j < n and code[j] != "'":
                j += 2 if code[j] == "\\" else 1
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return code[i + 1:j]
        j += 1
    err(label + " 的大括号不配对")
    return ""


def main():
    data = read(DATA)
    codec = read(CODEC)
    rules = read(RULES)
    ledger = read(LEDGER)
    module = read(MODULE)
    raid = read(RAID)
    abilities = read(ABILITIES)
    hooks = read(HOOKS)
    collector = read(COLLECTOR)
    tab = read(TAB)
    text = read(TEXT)
    view = read(VIEW)
    portraits = read(PORTRAITS)
    if errors:
        return report()

    sources = read_compile_sources()
    for f in NEW_FILES:
        if f not in sources:
            err("编译清单缺 " + f)

    # ---- 1. 存档键 ----
    for cls, key in KEYS.items():
        cls_body = body_after(data, r"class\s+" + cls + r"\b", "数据类 " + cls)
        if len(re.findall(r'StorageKey\s*=\s*"' + re.escape(key) + '"', cls_body)) != 1:
            err(cls + ".StorageKey 必须恰好写成 \"" + key + "\"")
        if not key.startswith("BossRush_"):
            err("存档键必须以 BossRush_ 开头（不写官方键）: " + key)
        if not re.search(r"const\s+int\s+SchemaVersion\s*=\s*1\s*;", cls_body):
            err(cls + ".SchemaVersion 必须是 1（只加字段不升版本，旧档按默认值读）")
    other_hits = []
    for rel in sources:
        if rel == "Bestiary/Save/BestiarySaveData.cs":
            continue
        p = ROOT / rel
        if not p.exists():
            continue
        src = clean_source(p.read_text(encoding="utf-8", errors="replace"))
        for key in KEYS.values():
            if '"' + key + '"' in src:
                other_hits.append(rel + " → " + key)
    if other_hits:
        err("存档键字面量只能在 BestiarySaveData.cs 出现，其它地方用 StorageKey 常量：" + "; ".join(other_hits))

    # ---- 2. 共享存档层 ----
    if len(re.findall(r"new\s+BossRushSlotJsonStore\s*<", ledger)) != 2:
        err("BestiaryLedger 必须恰有两个 BossRushSlotJsonStore（统计、世界阶段）")
    for cls, enc, dec, dflt in (("BestiarySaveData", "Encode", "Decode", "CreateDefault"),
                                ("StormSurgeSaveData", "EncodeSurge", "DecodeSurge", "CreateDefaultSurge")):
        spec = body_after(ledger, r"new\s+BossRushSlotJsonStore\s*<\s*" + cls + r"\s*>\s*\(\s*new\s+BossRushSlotJsonStoreSpec\s*<\s*" + cls + r"\s*>",
                          cls + " 的 store spec")
        for need in ("StorageKey = " + cls + ".StorageKey", "SchemaVersion = " + cls + ".SchemaVersion",
                     "Encode = BestiarySaveCodec." + enc, "ReadSchemaVersion = BestiarySaveCodec.ReadSchemaVersion",
                     "Decode = BestiarySaveCodec." + dec, "CreateDefault = BestiarySaveCodec." + dflt):
            if need not in spec:
                err(cls + " 的 store spec 缺 `" + need + "`")
    for source in ("LedgerSource", "SurgeSource"):
        if "new BossRushSaveCoordinatorEngine(new " + source + "(), true)" not in ledger:
            err("BestiaryLedger 必须持有 new BossRushSaveCoordinatorEngine(new " + source + "(), true)（基地外推迟物理落盘）")
    save_scope = {}
    for p in sorted((ROOT / "Bestiary").rglob("*.cs")):
        save_scope[p.relative_to(ROOT).as_posix()] = clean_source(p.read_text(encoding="utf-8"))
    save_scope[TAB.relative_to(ROOT).as_posix()] = tab
    save_scope[TEXT.relative_to(ROOT).as_posix()] = text
    # 专用测试档的原文恢复只准动这两个 Mod 键，正式写入仍走共享 store。
    dev_snapshot = re.search(r"(?ms)^#if BOSSRUSH_DEV\s*\n(.*?)^#endif", ledger)
    dev_source = dev_snapshot.group(1) if dev_snapshot is not None else ""
    key_gate = body_after(dev_source, r"private static bool IsBestiaryAutotestKey\(", "专用测试档的两键白名单")
    if key_gate.strip() != "return key == BestiarySaveData.StorageKey || key == StormSurgeSaveData.StorageKey;":
        err("测试快照必须只读写百兽志统计、世界阶段这两个 StorageKey")
    snapshot_read = body_after(dev_source, r"private static string ReadAutotestRaw\(", "专用测试档原文读取")
    snapshot_write = body_after(dev_source, r"private static bool RestoreAutotestRaw\(string key,", "专用测试档原文恢复")
    if not snapshot_read.strip().startswith('if (!IsBestiaryAutotestKey(key)) throw'):
        err("测试档原文读取必须在第一句验证两键白名单")
    if not re.match(r'\s*string reason;\s*if \(!F3GameplayValidationRunner\.AutotestWriteAllowed\(out reason\) '
                    r'\|\| !IsBestiaryAutotestKey\(key\)\) return false;', snapshot_write):
        err("测试档原文恢复必须先验证测试槽写入门与两键白名单")
    snapshot_calls = (
        (snapshot_read, ("SavesSystem.KeyExisits(key)", "SavesSystem.Load<string>(key)")),
        (snapshot_write, ("if (SavesSystem.KeyExisits(key))", "return !SavesSystem.KeyExisits(key);",
             "SavesSystem.Save<string>(key, raw)", "ES3.DeleteKey(key, new ES3Settings(SavesSystem.CurrentFilePath, ES3.Location.Cache))")),
    )
    for body, permitted in snapshot_calls:
        residual = body
        for call in permitted:
            if residual.count(call) != 1:
                err("测试档原文恢复读写必须按白名单调用：" + call)
            residual = residual.replace(call, "", 1)
        if re.search(r"\b(?:SavesSystem|ES3)\.", residual):
            err("测试档原文恢复出现额外的存档 API 调用")
    for rel, src in save_scope.items():
        if rel == "Bestiary/Save/BestiaryLedger.cs":
            src = src.replace(snapshot_read, "", 1).replace(snapshot_write, "", 1)
        for bad in ("SaveFile(", "SaveGlobal(", "SavesSystem.Save", "ES3.DeleteKey"):
            if bad in src:
                err(rel + " 不得出现 " + bad + "：落盘只经共享 store 与引擎")
        for m in re.finditer(r"SavesSystem\.(?:Load<[^>]*>|KeyExisits|Remove|LoadGlobal<[^>]*>)\s*\(\s*([^,)]+)", src):
            if m.group(1).strip() not in ("BestiarySaveData.StorageKey", "StormSurgeSaveData.StorageKey"):
                err(rel + " 读存档的键必须是两个 StorageKey 常量，实际：" + m.group(1).strip())

    # ---- 3. codec 字段 ----
    enc_body = body_after(codec, r"internal\s+static\s+string\s+Encode\s*\(\s*BestiarySaveData\b", "BestiarySaveCodec.Encode")
    dec_body = body_after(codec, r"internal\s+static\s+BestiarySaveData\s+Decode\s*\(", "BestiarySaveCodec.Decode")
    enc_surge = body_after(codec, r"internal\s+static\s+string\s+EncodeSurge\s*\(", "BestiarySaveCodec.EncodeSurge")
    dec_surge = body_after(codec, r"internal\s+static\s+StormSurgeSaveData\s+DecodeSurge\s*\(", "BestiarySaveCodec.DecodeSurge")
    for cls, enc, dec in (("BestiarySaveData", enc_body, dec_body), ("StormSurgeSaveData", enc_surge, dec_surge)):
        cls_body = body_after(data, r"class\s+" + cls + r"\b", "数据类 " + cls)
        fields = re.findall(r"const\s+string\s+(Field\w+)\s*=\s*\"([^\"]*)\"", cls_body)
        if not fields:
            err(cls + " 没有 Field* 常量")
        names = [v for _, v in fields]
        if len(set(names)) != len(names):
            err(cls + " 的 Field* JSON 名有重复：" + ", ".join(names))
        for const, value in fields:
            if not re.fullmatch(r"[a-z][A-Za-z0-9]*", value) or value == "schemaVersion":
                err(cls + "." + const + " 的 JSON 名必须是小驼峰且不叫 schemaVersion：" + value)
            ref = cls + "." + const
            if ref not in enc:
                err(ref + " 没在编码方法里写出（加了字段忘了编码）")
            if ref not in dec:
                err(ref + " 没在解码方法里读入（加了字段忘了解码，旧档默认值靠解码缺字段时保留默认）")
    if "FieldSchemaVersion" not in enc_body or "FieldSchemaVersion" not in enc_surge:
        err("两个编码方法都要写 schemaVersion")
    if not re.search(r"Validate\s*\(\s*d\s*\)", enc_body) or not re.search(r"Validate\s*\(\s*s\s*\)", enc_surge):
        err("编码前必须过 Validate（不写出读不回的档）")
    if not re.search(r"Validate\s*\(\s*d\s*\)", dec_body) or not re.search(r"Validate\s*\(\s*s\s*\)", dec_surge):
        err("解码后必须过 Validate（坏档整份返回 null → 写屏障）")

    # ---- 4. 单一死亡订阅：复用鸭皇图鉴那一个 ----
    forward_re = re.compile(r"\bBestiaryRuntimeModule\s*\.\s*OnGlobalDead\s*\(\s*target\s*,\s*info\s*\)\s*;")
    own_sub_re = re.compile(r"[+-]=\s*(?:BossRush\s*\.\s*)?BestiaryRuntimeModule\s*\.\s*OnGlobalDead\b")
    forwards, own_subs = [], []
    for rel in sources:
        p = ROOT / rel
        if not p.exists():
            continue
        src = clean_source(p.read_text(encoding="utf-8", errors="replace"))
        forwards += [rel] * len(forward_re.findall(src))
        own_subs += [rel] * len(own_sub_re.findall(src))
    hooks_rel = HOOKS.relative_to(ROOT).as_posix()
    collector_rel = COLLECTOR.relative_to(ROOT).as_posix()
    if own_subs:
        err("百兽志不另订死亡事件（计划 6.5：复用鸭皇图鉴那一个全局死亡订阅），出现了 += / -= BestiaryRuntimeModule.OnGlobalDead：" + repr(own_subs))
    if forwards != [collector_rel]:
        err("BestiaryRuntimeModule.OnGlobalDead(target, info) 必须恰一处、在 " + collector_rel + " 里转发，实际：" + repr(forwards))
    collector_dead = " ".join(body_after(collector, r"internal\s+static\s+void\s+OnGlobalDead\s*\(", "CodexKillCollector.OnGlobalDead").split())
    if not collector_dead.startswith("BestiaryRuntimeModule.OnGlobalDead(target, info); if (!IsActive()) return;"):
        err("CodexKillCollector.OnGlobalDead 第一句转发百兽志、紧跟着才是图鉴开关门（图鉴关了百兽志照记，图鉴自己的过滤不动），实际：" + collector_dead[:120])
    for op in ("+=", "-="):
        n = len(re.findall(r"Health\s*\.\s*OnDead\s*" + re.escape(op) + r"\s*CodexKillCollector\s*\.\s*OnGlobalDead\s*;", hooks))
        if n != 1:
            err(hooks_rel + " 里 Health.OnDead " + op + " CodexKillCollector.OnGlobalDead 必须恰一处（百兽志击杀靠这一个订阅），实际 " + str(n))
    for rel, src in save_scope.items():
        if not rel.startswith("Bestiary/"):
            continue
        if re.search(r"Health\s*\.\s*On\w+\s*[+-]=", src) or re.search(r"\.\s*On(?:Dead|Hurt)Event\s*\+=", src):
            err(rel + " 不得自己订死亡 / 受伤事件：百兽志复用 " + hooks_rel + " 挂的图鉴死亡订阅")
    on_dead = body_after(module, r"internal\s+static\s+void\s+OnGlobalDead\s*\(", "BestiaryRuntimeModule.OnGlobalDead")
    if "BestiaryLedger.CollectKill(target, info);" not in on_dead:
        err("OnGlobalDead 必须转 BestiaryLedger.CollectKill(target, info)")
    collect_calls = []
    for rel in sources:
        p = ROOT / rel
        if p.exists():
            src = clean_source(p.read_text(encoding="utf-8", errors="replace"))
            collect_calls += [rel] * len(re.findall(r"\bBestiaryLedger\s*\.\s*CollectKill\s*\(", src))
    if collect_calls != ["Bestiary/BestiaryRuntimeModule.cs"]:
        err("BestiaryLedger.CollectKill 只能由 BestiaryRuntimeModule.OnGlobalDead 调，实际：" + repr(collect_calls))
    collect = body_after(ledger, r"internal\s+static\s+void\s+CollectKill\s*\(", "BestiaryLedger.CollectKill")
    for need, why in (("IsMainCharacterHealth", "主角自己倒下不算"),
                      ("IsModeHRunInProgressSafe()", "Mode H 互换期间来源会被改写成主角"),
                      ("killer.IsMainCharacter", "主角打倒的算"),
                      ("PetNestCompanionAgent.IsCompanionHealth(killer.Health)", "伙伴打倒的算（2026-12-09 口径）"),
                      ("member.PlayerTouched", "主角或伙伴打中过的，被补刀也算（2026-12-09 口径）"),
                      ("if (!byPlayerSide && !touched) return;", "从头到尾没被主角或伙伴碰过的不算"),
                      ("GetComponent<BestiaryMember>", "只算百兽志成员"),
                      ("PetNestCompanionAgent.IsCompanionHealth(target)", "遗种巢随从不算"),
                      ("Team.IsEnemy(byPlayerSide ? killer.Team : Teams.player, victim.Team)", "只算敌对的；补刀的按主角阵营判"),
                      ("IsBaseLevel()", "基地里不算"),
                      ("countedInstances.Add(", "同一个实例只记一次"),
                      ("member.Storm", "岚染另记")):
        if need not in collect:
            err("CollectKill 缺过滤 `" + need + "`（" + why + "）")
    if not re.search(r"catch\s*\(\s*Exception\s*\)", collect):
        err("CollectKill 必须整段 try/catch：死亡派发链上不许抛")
    recall = body_after(raid, r"private\s+void\s+Recall\s*\(\s*int\b", "BestiaryRaid.Recall")
    for bad in ("Hurt(", "Kill", "OnDead", "SetHealth", "CurrentHealth", "BestiaryLedger"):
        if bad in recall:
            err("BestiaryRaid.Recall 不得含 " + bad + "：收回直接销毁、不经伤害与死亡（被收回的不算击杀）")
    if "Destroy(" not in recall:
        err("BestiaryRaid.Recall 应直接销毁成员")

    # ---- 5. 页签只读 ----
    for rel, src in ((TAB.relative_to(ROOT).as_posix(), tab), (TEXT.relative_to(ROOT).as_posix(), text)):
        for m in re.finditer(r"\bBestiaryLedger\s*\.\s*(\w+)", src):
            if m.group(1) not in TAB_READS:
                err(rel + " 只能读 BestiaryLedger 的只读成员，出现了 BestiaryLedger." + m.group(1))
        for m in re.finditer(r"\bBestiaryLedgerRules\s*\.\s*(\w+)", src):
            if m.group(1) not in TAB_RULE_READS:
                err(rel + " 只能用 BestiaryLedgerRules 的纯查询，出现了 BestiaryLedgerRules." + m.group(1))
        for bad in TAB_FORBIDDEN:
            if bad in src:
                err(rel + " 是只读页签，不得出现 " + bad)
    if re.search(r"\b(?:Data|Surge)\s*\.\s*(?:Kills|StormKills|FirstKills|SeenDrops|BannersIssued|DiscoveredLairs|SeenMaterials|RecordedBlueprints|MapBossRewardDay|SeenCritters)\s*(?:\[[^\]]*\]\s*=(?!=)|\.\s*(?:Add|Remove|Clear)\s*\()", tab) \
            or re.search(r"\bledger\s*\.\s*\w+\s*(?:\[[^\]]*\]\s*)?=(?!=)|\bledger\s*\.\s*\w+\s*\.\s*(?:Add|Remove|Clear)\s*\(", tab):
        err("CodexView_Bestiary.cs 不得原地改存档缓存（缓存引用由共享 store 持有）")

    # ---- 6. 立绘硬失败 ----
    getter = body_after(portraits, r"internal\s+static\s+Sprite\s+GetBestiaryPortrait\s*\(", "CodexPortraitCache.GetBestiaryPortrait")
    if "LoadBundleSprite(" not in getter:
        err("GetBestiaryPortrait 必须只从 bundle 取（LoadBundleSprite）")
    for bad in ("GetOfficialIcon", "GetPortrait(", "_portraits", "Resources.", "ObjectCache", "LoadImage", "File.", "Texture2D"):
        if bad in getter:
            err("GetBestiaryPortrait 不得回落 / 冒充：出现 " + bad + "（计划 13.4 资源不对就硬失败）")
    if "CriticalLog(" not in getter:
        err("GetBestiaryPortrait 缺图时必须记一次 [ERROR]（CriticalLog）")
    for bad in ("CodexPortraitCache.GetPortrait(", "CodexPortraitCache.GetOfficialIcon(", "ResolveInitial(", "CreatePortraitBlock("):
        if bad in tab:
            err("百兽志页签不得用 Boss 立绘的回落链或首字占位：出现 " + bad)
    if "CodexPortraitCache.GetBestiaryPortrait(" not in tab:
        err("百兽志页签必须经 CodexPortraitCache.GetBestiaryPortrait 取立绘")

    # ---- 7. 破法 ----
    ids = re.findall(r'new\s+BestiaryAbility\s*\{\s*Id\s*=\s*"([^"]+)"', abilities)
    counter = body_after(text, r"internal\s+static\s+string\s+Counter\s*\(", "CodexBestiaryText.Counter")
    cases = set(re.findall(r'case\s+"([^"]+)"\s*:', counter))
    missing = [i for i in ids if i not in cases]
    extra = sorted(cases - set(ids))
    if not ids:
        err("招式表里没读到 id")
    if missing:
        err("这些招式没有破法：" + ", ".join(missing))
    if extra:
        err("破法里有招式表没有的 id：" + ", ".join(extra))

    # ---- 8. 接线 ----
    awake = body_after(module, r"override\s+void\s+OnAwake\s*\(", "BestiaryRuntimeModule.OnAwake")
    if "BestiaryLedger.EnsureSubscribed();" not in awake:
        err("BestiaryRuntimeModule.OnAwake 要调 BestiaryLedger.EnsureSubscribed()")
    module_tick = " ".join(body_after(module, r"private\s+void\s+Tick\s*\(\s*\)", "BestiaryRuntimeModule.Tick").split())
    if not module_tick.startswith("BestiaryLedger.Tick();"):
        err("BestiaryRuntimeModule.Tick（每秒一次）第一句要调 BestiaryLedger.Tick()，在出击判断前面（回基地补写被推迟的落盘）")
    destroy = body_after(module, r"override\s+void\s+OnDestroy\s*\(", "BestiaryRuntimeModule.OnDestroy")
    if "BestiaryLedger.ShutdownOnHostDestroy();" not in destroy:
        err("BestiaryRuntimeModule.OnDestroy 要调 BestiaryLedger.ShutdownOnHostDestroy()")
    shutdown = body_after(ledger, r"internal\s+static\s+void\s+ShutdownOnHostDestroy\s*\(", "BestiaryLedger.ShutdownOnHostDestroy")
    flush_at = shutdown.find("TryFlushOnHostDestroy")
    reset_at = shutdown.find("ResetStaticCaches()")
    if flush_at < 0 or reset_at < 0 or flush_at > reset_at:
        err("ShutdownOnHostDestroy 必须先 TryFlushOnHostDestroy 再 ResetStaticCaches（反过来会丢最后一批）")
    refresh = body_after(view, r"(?:public|private|internal)\s+void\s+RefreshAll\s*\(", "CodexView.RefreshAll")
    if "if (RefreshBestiaryTab()) return;" not in refresh:
        err("CodexView.RefreshAll 要先让百兽志页签接管（if (RefreshBestiaryTab()) return;）")
    if "CreateBestiaryTabs(" not in view:
        err("CodexView 头部要建 Boss / 百兽志页签按钮")

    drops = read(ROOT / "Integration/Bestiary/BestiaryDrops.cs")
    member_down = body_after(drops, r"internal\s+static\s+void\s+OnMemberDown\s*\(", "BestiaryDrops.OnMemberDown")
    member_down = " ".join(member_down.split())
    context = "BestiaryDropContext context = ContextFor(family.Id, (int)family.Slot, headshot, member.Storm);"
    deliver = "Grant(context, at, family.Id, member, inventory);"
    settlement = " ".join(body_after(raid, r"internal\s+void\s+SettleMemberLoot\s*\(", "BestiaryRaid.SettleMemberLoot").split())
    if member_down.count(context) != 1 or member_down.count(deliver) != 1 or member_down.find(context) >= member_down.find(deliver) \
            or "BestiaryDrops.OnMemberDown(families[live[i].Family], character, info, member);" not in settlement:
        err("家族掉落必须取本趟已登记成员的 Family.Id，先读取本体/岚化首杀与蓝图状态，再带同一 Family.Id 和库存交付")
    facts = " ".join(body_after(drops, r"internal\s+static\s+BestiaryDropContext\s+ContextFor\s*\(", "BestiaryDrops.ContextFor").split())
    required = ("BestiaryLedgerRules.FirstKillKey(familyId, storm)", "c.FirstKill = !BestiaryItemFacts.HasKilled(killKey);",
                "c.FirstStormLairKill = c.Source == BestiaryDropSource.StormLair && c.FirstKill;",
                "BestiaryItemFacts.IsBlueprintRecorded(BestiaryItemIds.Blueprint(c.Biome, false))",
                "BestiaryItemFacts.IsBlueprintRecorded(BestiaryItemIds.Blueprint(c.Biome, true))")
    if any(token not in facts for token in required):
        err("死亡配额交付要用当场本体/岚化首杀与两张蓝图各自的录入事实")
    grant = " ".join(body_after(drops, r"internal\s+static\s+int\s+Grant\s*\(", "BestiaryDrops.Grant").split())
    calls = [grant.find(text) for text in ("int n = DropStack(", "if (n <= 0) continue;", "seen.Add(typeId);",
                                             "if (seen != null) BestiaryLedger.RecordSeenDrops(familyId, seen);")]
    if -1 in calls or calls != sorted(calls):
        err("掉落成功后按家族与 TypeID 一次写入图鉴")

    return report()


def report():
    if errors:
        for e in errors:
            print("BestiaryLedgerGuard: FAIL - " + e)
        return 1
    print("BestiaryLedgerGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
