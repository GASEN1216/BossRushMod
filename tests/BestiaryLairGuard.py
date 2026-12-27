"""BestiaryLairGuard: 百兽志 P2（地图图钉、巢穴与巢穴主、自制身体、打击感入口）的结构不变式（2026-12-01，计划 6.2 / 6.12 / 6.14 / 第 7 节）。

核：

1. 打击感入口 Bestiary/BestiaryHitFeel.cs 和登记表 Assets/Data/BestiaryFxManifest.json 的 hitFeel 逐条对上：
   BestiaryHitScene 枚举、SceneIds、SceneMeans 都是 16 项且同序；SceneIds 与登记表 id 同序；
   每个场合的手段位（MeanNames 的九个中文名）和登记表 means 是同一个集合。
2. 巢穴规则钉成计划 6.2 的值：在家 40% / 翻转后 60%、风暴区必在、刷怪距离带 25–75 m、
   各档生命 1500 / 2000 / 2500 / 3000 / 4000，岚化的不低于 StormBossRules.LairHealth（10000，2026-12-22）。
3. 巢穴主硬失败：BestiaryLairs.OnBossCreated 先停官方 AI（EclipseBloomBoss.StopVanillaAI）再装身体（BestiaryBody.Attach），
   身体为空时 return false；BestiaryRaid.Spawn 在 OnBossCreated 失败时 return（finally 里销毁这只），不退回鸭子外形。
   Bestiary/Body/ 不 CreatePrimitive（没有拿方块凑的替身）。
4. 藏壳只有两处：CharacterShellVisuals.Hide( 在全仓库（定义文件除外）只在两份自制身体的构造函数里各出现一次——
   BestiaryBody（巢穴主）与 StormLordBody（岚君，2026-12-22 起，那条龙不是 BestiaryBody）。
5. 移动只走官方：Bestiary/ 下 SetForceMoveVelocity 只在 Lair/BestiaryLairs.cs 与 BestiaryHitFeel.cs（击退）；
   BestiaryLairs 不 SetPosition / 不直接写 transform.position。
6. 图钉只有一处：Bestiary/ 下 SimplePointOfInterest 只在 Lair/BestiaryMapPins.cs；场景归关卡主场景，巢穴按活句柄恢复。
7. 生命周期：BestiaryRuntimeModule.OnDestroy 里调 BestiaryBodyAssets.ResetStaticCaches()；BestiaryRaid.Dispose 先 lairs.Dispose() 再 pins.Dispose()。
8. 身体资源走 .brcm（2026-12-01 改，不打 AssetBundle）：BestiaryBodyAssets 用 CollectibleShowcaseModels.Parse 读部件、
   复制 CollectibleShowcaseModels.MaterialTemplate()（官方奖杯 SodaLit），Bestiary/Body/ 不碰 AssetBundle / Shader.Find / Resources.Load；
   分节摆法经 BestiaryBodyGaits.SegmentZ，切节长度 tools/bestiary_body_mesh.py 的 SEGMENT_SPACING 等于 C# 的 SegmentSpacing；
   切块脚本 BODIES 的家族与运动原型和 Assets/Data/Bestiary.json 里写了 body 的家族（巢穴主与 P8 的事件家族）
   加上特效库群飞身体（BestiaryFxSwarm.SwarmAsset，养蜂鸭的蜂群）逐只一致；
   compile_official.bat 校验资产部件清单并逐份核对目标 SHA-256。
   Assets/Bestiary/Bodies 在本机时（不进公开仓库，干净签出跳过这一小项）再逐只核文件：部件连号、块数合运动原型
   （弹跳 / 悬浮 / 钻地 / 群飞恰好 1 块，分节 5 块、叠罗汉 3 块），每个文件头是 BRCM v1、贴图段长度自洽且正好读到末尾，
   part_00 带 ≥256 的整张贴图、其余部件是 4×4 占位贴图（共用 part_00 的材质）。
9. 巢穴主在每秒 Tick 选同层敌对角色，Frame 只验证并追击；手下离巢经官方 AI 返巢；巢穴招式会结算锁定的场景角色。
10. 淤泥鳗要抵达锁定落点才兑现落招，冰虫在真实出土位置播冰屑，浮石巨像抛出实际身体部件且每条收尾都归还。
11. 巢穴记忆在存档里（2026-12-01 合并 P1 后）：BestiaryLairMemory 不建集合、不留字段、没有 Clear，发现过的巢穴点经
   BestiaryLedger.MarkLairDiscovered、巢穴信物经 SetLairTokenPending(false) 用掉、岚潮读 StormSurgeState.AfterFlip（P6 开图快照）；模块不再清记忆；
   BestiaryLairs 开图经 memory.ConsumeToken() 用掉信物。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"
HITFEEL = DIR / "BestiaryHitFeel.cs"
RULES = DIR / "Lair" / "BestiaryLairRules.cs"
LAIRS = DIR / "Lair" / "BestiaryLairs.cs"
PINS = DIR / "Lair" / "BestiaryMapPins.cs"
BODY = DIR / "Body" / "BestiaryBody.cs"
BODY_DIR = DIR / "Body"
RAID = DIR / "BestiaryRaid.cs"
MODULE = DIR / "BestiaryRuntimeModule.cs"
SHELL = ROOT / "Utilities" / "CharacterShellVisuals.cs"
LORD_BODY = ROOT / "Integration" / "BossSignature" / "Storm" / "StormLordBody.cs"
ENVOY_BODY = ROOT / "Integration" / "BossSignature" / "Storm" / "StormEnvoyBody.cs"
MANIFEST = ROOT / "Assets" / "Data" / "BestiaryFxManifest.json"
ASSETS = BODY_DIR / "BestiaryBodyAssets.cs"
GAITS = BODY_DIR / "BestiaryBodyGaits.cs"
DATA = ROOT / "Assets" / "Data" / "Bestiary.json"
MESH_TOOL = ROOT / "tools" / "bestiary_body_mesh.py"
BAT = ROOT / "compile_official.bat"
BODIES = ROOT / "Assets" / "Bestiary" / "Bodies"
SWARM_FX = ROOT / "Bestiary" / "Fx" / "BestiaryFxSwarm.cs"

MEAN_NAMES = ["受击闪", "受击抖动", "命中粒子", "局部顿帧", "击退与硬直", "震屏", "声音", "地面留痕", "伤害数字"]
MEAN_CONSTS = ["MeanFlash", "MeanBodyShake", "MeanParticles", "MeanHitStop", "MeanKnock",
               "MeanCameraShake", "MeanSound", "MeanGroundMark", "MeanDamageNumber"]
SCAN_DIRS = ["Bestiary", "Utilities", "Integration", "DebugAndTools", "Common", "ZombieMode", "SkyIsland", "Patches"]

errors = []


def err(msg):
    errors.append(msg)


def read(p):
    return clean_source(p.read_text(encoding="utf-8-sig"))


def block_after(src, head):
    """head 之后第一个 { 到配对 } 之间的正文；找不到返回 None。"""
    i = src.find(head)
    if i < 0:
        return None
    j = src.find("{", i)
    if j < 0:
        return None
    depth = 0
    for k in range(j, len(src)):
        if src[k] == "{":
            depth += 1
        elif src[k] == "}":
            depth -= 1
            if depth == 0:
                return src[j + 1:k]
    return None


def camel_to_snake(name):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def check_hitfeel():
    raw = HITFEEL.read_text(encoding="utf-8-sig")
    src = clean_source(raw)
    enum = block_after(src, "enum BestiaryHitScene")
    names = [re.sub(r"\s*=.*$", "", x.strip()) for x in (enum or "").split(",") if x.strip()]
    m = re.search(r"MeanNames\s*=\s*\{([^}]*)\}", raw)
    mean_names = re.findall(r'"([^"]+)"', m.group(1)) if m else []
    if mean_names != MEAN_NAMES:
        err("BestiaryHitFeel.MeanNames 应是 6.14 的九种、按位序：%s" % mean_names)
    consts = {}
    for c in MEAN_CONSTS:
        mm = re.search(r"\b%s\s*=\s*(\d+)" % c, src)
        if not mm:
            err("BestiaryHitFeel 缺手段常量 %s" % c)
            continue
        consts[c] = int(mm.group(1))
    for i, c in enumerate(MEAN_CONSTS):
        if c in consts and consts[c] != 1 << i:
            err("手段常量 %s 应是 1 << %d（和 MeanNames 第 %d 个对上）" % (c, i, i + 1))
    m = re.search(r"SceneIds\s*=\s*\{([^}]*)\}", raw)
    ids = re.findall(r'"([^"]+)"', m.group(1)) if m else []
    body = block_after(src, "int[] SceneMeans")
    rows = [x.strip() for x in (body or "").split(",") if x.strip()]
    means = []
    for r in rows:
        parts = [p.strip() for p in r.split("|")]
        bad = [p for p in parts if p not in consts]
        if bad:
            err("SceneMeans 里有不认识的手段 %s" % bad)
            means.append(None)
            continue
        means.append(sum(consts[p] for p in parts))
    if not (len(names) == len(ids) == len(means) == 16):
        err("BestiaryHitScene / SceneIds / SceneMeans 应各 16 项：%d / %d / %d" % (len(names), len(ids), len(means)))
    for n, i in zip(names, ids):
        if camel_to_snake(n) != i:
            err("BestiaryHitScene.%s 与 SceneIds 的 %s 不同序" % (n, i))
    man = json.loads(MANIFEST.read_text(encoding="utf-8"))
    hit = man.get("hitFeel") or []
    man_ids = [h.get("id") for h in hit]
    if man_ids != ids:
        err("登记表 hitFeel 的 id 顺序要和 SceneIds 一样：登记表 %s，代码 %s" % (man_ids, ids))
    by_id = {h.get("id"): h for h in hit}
    for i, sid in enumerate(ids):
        h = by_id.get(sid)
        if h is None or i >= len(means) or means[i] is None:
            continue
        code = {MEAN_NAMES[b] for b in range(len(MEAN_NAMES)) if means[i] & (1 << b)}
        want = set(h.get("means") or [])
        if code != want:
            err("打击感场合 %s 的手段代码是 %s、登记表是 %s" % (sid, sorted(code), sorted(want)))
    return len(ids)


def num(src, name):
    m = re.search(r"\b%s\s*=\s*([0-9.]+)f?\b" % re.escape(name), src)
    return float(m.group(1)) if m else None


def check_rules():
    src = read(RULES)
    want = {"HomeChance": 0.4, "HomeChanceFlipped": 0.6, "TriggerMin": 25, "TriggerMax": 75}
    for k, v in want.items():
        got = num(src, k)
        if got is None or abs(got - v) > 1e-6:
            err("BestiaryLairRules.%s 应是 %s（计划 6.2），现在 %s" % (k, v, got))
    if "Math.Max(h, StormBossRules.LairHealth) * (surgeFactor > 0f ? surgeFactor : 1f)" not in " ".join(src.split()):
        err("BestiaryLairRules.HealthOf：岚化的不低于 StormBossRules.LairHealth，再乘岚潮生命系数")
    if not re.search(r'AlwaysHomeBiome\s*=\s*"StormZone"', src):
        err("BestiaryLairRules.AlwaysHomeBiome 应是 \"StormZone\"（风暴区巢穴主必在）")
    m = re.search(r"HealthByTier\s*=\s*\{([^}]*)\}", src)
    tiers = [float(x.strip().rstrip("f")) for x in m.group(1).split(",") if x.strip()] if m else []
    # 2026-12-18 owner 转玩家「像打木桩」反馈后拍板整体下调（原 6.2 表 6000 / 7500 / 9000 / 11000 / 14000）。
    if tiers != [1500, 2000, 2500, 3000, 4000]:
        err("BestiaryLairRules.HealthByTier 应是 1500 / 2000 / 2500 / 3000 / 4000，现在 %s" % tiers)


def check_hard_fail():
    src = read(LAIRS)
    created = block_after(src, "internal bool OnBossCreated(")
    if created is None:
        err("BestiaryLairs 缺 OnBossCreated")
    else:
        a = created.find("EclipseBloomBoss.StopVanillaAI(")
        b = created.find("BestiaryBody.Attach(")
        if a < 0 or b < 0 or a > b:
            err("OnBossCreated 要先 EclipseBloomBoss.StopVanillaAI 再 BestiaryBody.Attach")
        null_block = block_after(created, "if (body == null)")
        if null_block is None or "return false;" not in null_block:
            err("OnBossCreated 身体为空时要 return false（硬失败，这只不刷）")
    if re.search(r"\.SetPosition\s*\(|transform\.position\s*=(?!=)", src):
        err("BestiaryLairs 不许 SetPosition / 直接写 transform.position（移动只走官方 SetForceMoveVelocity）")
    raid = read(RAID)
    prepare = block_after(src, "internal bool PrepareBody(") or ""
    due = block_after(src, "internal int Due(") or ""
    failure = block_after(src, "internal void SpawnFailed(") or ""
    request = block_after(raid, "private void TrySpawnLair(") or ""
    if ("BestiaryBodyAssets.Acquire(" not in prepare or "bodyUnavailable = e is" not in prepare
            or "bodyUnavailable || Time.time < retryAt" not in due or "retryAt = Time.time +" not in failure
            or not 0 <= request.find("!lairs.PrepareBody()") < request.find("RecallOneForCeiling(")):
        err("巢穴要在回收名额和创建角色前预检资源，永久故障放弃本趟，临时故障退避")
    dispose = block_after(src, "public void Dispose(") or ""
    if ("l.Member.Alive" not in dispose or "Destroy(livingBoss.gameObject)" not in dispose
            or "ReleasePreparedBody()" not in dispose):
        err("卸载要收回停用官方 AI 的活巢穴主，并释放预检租约")
    field = read(DIR / "Fx" / "BestiaryFxField.cs")
    fade = block_after(field, "internal void FadeGroundMark(") or ""
    if ("mark.FadeGroundMark(MarkSeconds)" not in read(DIR / "Fx" / "BestiaryHitFx.cs")
            or not 0 <= fade.find("Tint(wash, washColor, washAlpha)") < fade.find("Retire(seconds)")
            or not 0 <= fade.find("Tint(edge, edgeColor, edgeAlpha)") < fade.find("Retire(seconds)")):
        err("重击墨迹在同帧退场前必须写入墨面和边缘透明度")
    if "boss = family.Slot == BestiarySlot.Lair && brood.Kind == BestiaryBroodKind.None;" not in raid \
            or not re.search(r"if\s*\(boss\s*&&\s*!lairs\.OnBossCreated\([^;]*\)\)\s*return;", raid):
        err("BestiaryRaid.Spawn 要在 lairs.OnBossCreated 失败时 return（finally 销毁这只）")
    fin = block_after(raid, "finally")
    if fin is None or "lairs.SpawnFailed()" not in fin or "Destroy(created.gameObject)" not in fin:
        err("BestiaryRaid.Spawn 的 finally 要 lairs.SpawnFailed() 并销毁没留下的那只")
    for p in sorted(BODY_DIR.rglob("*.cs")):
        if re.search(r"\bCreatePrimitive\s*\(", read(p)):
            err("%s 用 CreatePrimitive 凑替身；缺身体资源必须硬失败" % p.relative_to(ROOT).as_posix())


def check_lair_combat():
    src = read(LAIRS)
    tick = block_after(src, "internal void Tick(") or ""
    target = block_after(src, "private CharacterMainControl FindTarget(") or ""
    can_target = block_after(src, "internal static bool CanTarget(") or ""
    drive = block_after(src, "private void Drive(") or ""
    if ("member.LairTarget = FindTarget(member, player);" not in tick
            or "Physics.OverlapSphereNonAlloc(" not in target or "receiver.health.TryGetCharacter()" not in target
            or "CanTarget(member, candidate, false)" not in target or "BestiaryLairRules.CanFocus(" not in can_target
            or "Team.IsEnemy(guard.Team, target.Team)" not in can_target
            or "CanTarget(l.Member, target, true)" not in drive or "FindTarget(" in drive):
        err("巢穴主须每秒寻找同层敌对角色，逐帧只核旧目标并按巢圈移动")
    fire = block_after(src, "private static void TickHaystackFire(") or ""
    if ("if (boss.Id == BestiaryLairRules.HaystackId) TickHaystackFire(lair);" not in tick
            or "GameplayDataSettings.Buffs.Burn" not in fire or "c.HasBuff(burn.ID)" not in fire
            or "lair.Burning = hasBurn;" not in fire or "BestiaryLairRules.MoveSpeedFactor(l.Burning)" not in drive):
        err("仅麦垛怪在官方点燃存在时加快运动，并在熄灭后恢复")
    eco = read(DIR / "BestiaryEcology.cs")
    follower = block_after(eco, "private bool HoldLairFollower(") or ""
    if ("m.LairLeader" not in follower or "ai.MoveToPos(guard.LairCenter);" not in follower
            or "RestorePerception(m, ai);" not in follower or "Engage(m, target);" not in follower):
        err("活巢穴主的手下须经官方 AI 返巢、还原或接战")
    ability = read(DIR / "BestiaryEcologyAbilities.cs")
    effects = read(DIR / "BestiaryEcologyAbilityEffects.cs")
    cast = block_after(ability, "private void ResolveCast(") or ""
    areas = block_after(ability, "private void FrameAreas(") or ""
    hit = block_after(effects, "private int HitArea(") or ""
    if ("!c.FromDeath && c.Owner != null && (c.Owner.LairRadius > 0f || c.Owner.LairLeader != null) ? c.Target : null" not in cast or "field.LairVictim = lairVictim;" not in cast
            or "now, lairVictim)" not in cast or "now, s.LairVictim, s.Shown)" not in areas
            or "MemberOf(lairVictim) == null" not in hit or "HitOne(a, lairVictim, false," not in hit):
        err("巢穴招式锁定的场景角色须走落点与持续区域的同一伤害结算，并避开已有的成员结算")


def check_lair_specials():
    body = read(BODY)
    ability = read(DIR / "BestiaryEcologyAbilities.cs")
    lairs = read(LAIRS)
    strike = block_after(ability, "private bool CastStrike(") or ""
    start = block_after(ability, "private bool StartStrike(") or ""
    resolve = block_after(ability, "private void ResolveCast(") or ""
    cancel = block_after(ability, "private void CancelCast(") or ""
    drive = block_after(lairs, "private void Drive(") or ""
    breach = block_after(body, "internal bool EndBreach(") or ""
    surge = block_after(read(DIR / "BestiaryEcologyAbilityEffects.cs"), "private bool Surge(") or ""
    if ("return Surge(m, a, target, pos, tp, now);" not in strike
            or "SpawnPositionHelper.TryResolveReachableFrom(tp, pos, 0.5f, 0f, out center)" not in surge
            or "body.BeginBreach(center)" not in start or "body.EndBreach(false)" not in cancel
            or "BestiaryLairRules.BreachArrived(" not in breach or "l.Body.BreachGoal" not in drive
            or not 0 <= resolve.find("!body.EndBreach(true)") < resolve.find("HitArea(")):
        err("淤泥鳗要沿同一个预警点移动，抵达检查通过才结算，取消也要解除运动")
    frame = block_after(body, "internal float Frame(") or ""
    ice = block_after(read(DIR / "Fx" / "BestiaryFxGaitShots.cs"), "internal static void GaitBurrow(") or ""
    if (not re.search(r"if\s*\(underground\s*&&\s*!next\).*?GaitBurrow\(shell\.transform\.position,\s*"
                      r"shell\.transform\.forward,\s*true,\s*familyId\s*==\s*BestiaryLairRules\.IcewormId\)", frame, re.S)
            or "ice ? Flakes(shards, 8, 0.45f)" not in ice):
        err("冰虫实际出土的这一帧要在受击壳坐标播冰屑")
    lob = block_after(ability, "private bool CastLob(") or ""
    borrow = block_after(body, "internal GameObject BorrowPumice(") or ""
    restore = block_after(body, "internal void ReturnPumice(") or ""
    projectile = read(DIR / "Fx" / "BestiaryFxLob.cs")
    finish = block_after(projectile, "private void Finish(") or ""
    destroy = block_after(projectile, "private void OnDestroy(") or ""
    if ("body.TryPumiceOrigin(out from)" not in lob or "throwsStone ? body : null" not in lob
            or "BestiaryBodyAssets.Acquire(familyId, Kind)" not in borrow
            or "UnityEngine.Object.Instantiate(part.gameObject, parent, false)" not in borrow
            or "part.gameObject.SetActive(false)" not in borrow or "part.gameObject.SetActive(true)" not in restore
            or "finally { BestiaryBodyAssets.Release(); }" not in restore
            or "ReturnStone();" not in finish or "ReturnStone();" not in destroy):
        err("浮石投掷要借实际身体网格，归还部件和租约覆盖正常结算、取消与场景销毁")


def check_single_sites():
    hide_hits = []
    for d in SCAN_DIRS:
        base = ROOT / d
        if not base.exists():
            continue
        for p in sorted(base.rglob("*.cs")):
            if p == SHELL:
                continue
            n = len(re.findall(r"\bCharacterShellVisuals\.Hide\s*\(", read(p)))
            if n:
                hide_hits.append((p, n))
    if sorted(hide_hits) != sorted([(BODY, 1), (LORD_BODY, 1), (ENVOY_BODY, 1)]):
        err("CharacterShellVisuals.Hide( 只许在 BestiaryBody、StormLordBody 与 StormEnvoyBody 的构造函数里各调一次：%s" % [(p.relative_to(ROOT).as_posix(), n) for p, n in hide_hits])
    else:
        for path, signature in ((BODY, "private BestiaryBody("), (LORD_BODY, "internal StormLordBody("), (ENVOY_BODY, "private StormEnvoyBody(")):
            ctor = block_after(read(path), signature)
            if ctor is None or "CharacterShellVisuals.Hide(" not in ctor:
                err("CharacterShellVisuals.Hide( 要在 %s 的构造函数里" % path.stem)
    for p in sorted(DIR.rglob("*.cs")):
        s = read(p)
        rel = p.relative_to(ROOT).as_posix()
        if re.search(r"\bSetForceMoveVelocity\s*\(", s) and p not in (LAIRS, HITFEEL):
            err("%s 调了 SetForceMoveVelocity；百兽志只有巢穴主移动与打击感击退用它" % rel)
        if re.search(r"\bSimplePointOfInterest\b", s) and p != PINS:
            err("%s 用了 SimplePointOfInterest；图钉统一走 BestiaryMapPins" % rel)
    pins = read(PINS)
    create = block_after(pins, "private int Create(") or ""
    if "MultiSceneCore.MainScene" not in create or "SceneManager.MoveGameObjectToScene(root, main.Value)" not in create:
        err("图钉根必须迁到关卡主场景，切换官方子场景不丢失")
    has = block_after(pins, "internal bool Has(int id)") or ""
    if "pin.Root != null" not in has:
        err("图钉句柄必须验证 Unity 根对象仍然存活")
    tick = block_after(read(LAIRS), "internal void Tick(") or ""
    if "if (pins.Has(s.Pin)) pins.Restyle(s.Pin, style);" not in tick or "s.Pin = pins.PinAt(" not in tick:
        err("巢穴每秒验证当前句柄，失效图钉可在目标子场景重建")


def check_lifecycle():
    mod = read(MODULE)
    od = block_after(mod, "void OnDestroy(")
    if od is None or "BestiaryBodyAssets.ResetStaticCaches()" not in od:
        err("BestiaryRuntimeModule.OnDestroy 要调 BestiaryBodyAssets.ResetStaticCaches()（卸身体包）")
    raid = read(RAID)
    disp = block_after(raid, "public void Dispose(")
    if disp is None:
        err("BestiaryRaid 缺 Dispose")
    else:
        a, b = disp.find("lairs.Dispose()"), disp.find("pins.Dispose()")
        if a < 0 or b < 0 or a > b:
            err("BestiaryRaid.Dispose 要先 lairs.Dispose() 再 pins.Dispose()")


def check_lair_memory():
    """巢穴记忆不存状态：发现过的巢穴点、巢穴信物待生效、岚潮翻转都读写本槽存档（P1 的 BestiaryLedger）。"""
    lairs = read(LAIRS)
    mem = block_after(lairs, "class BestiaryLairMemory")
    if mem is None:
        err("Lair/BestiaryLairs.cs 缺 BestiaryLairMemory")
        return
    if re.search(r"HashSet<|\bnew\s|\bClear\s*\(|^\s*(?:internal|private|public)?\s*(?:static\s+)?(?:readonly\s+)?(?:bool|int|string)\s+\w+\s*;",
                 mem, re.M):
        err("BestiaryLairMemory 不存状态（不建集合、不留字段、没有 Clear）：读写都经 BestiaryLedger")
    for token in ("BestiaryLedger.MarkLairDiscovered(", "BestiaryLedger.SetLairTokenPending(false)", "StormSurgeState.AfterFlip"):
        if token not in mem:
            err("BestiaryLairMemory 要经 " + token)
    if "lairMemory.Clear()" in read(MODULE):
        err("BestiaryRuntimeModule 不再清巢穴记忆（记忆在存档里，换槽由存档门面处理）")
    if "memory.ConsumeToken()" not in lairs:
        err("BestiaryLairs 开图时要经 memory.ConsumeToken() 用掉巢穴信物")


def brcm_texture_width(raw):
    """按 tools/collectible_showcase_pack.py 的布局走到贴图段，返回贴图边长；任何一处不自洽返回 None。"""
    import struct
    if len(raw) < 64 or raw[:4] != b"BRCM" or struct.unpack_from("<i", raw, 4)[0] != 1:
        return None
    vc, ic, bits = struct.unpack_from("<iii", raw, 8)
    if vc < 3 or ic < 3 or ic % 3 or bits not in (16, 32):
        return None
    p = 8 + 12 + 24 + vc * 14 + ic * (bits // 8)
    if bits == 16 and ic % 2:
        p += 2
    if p + 20 > len(raw):
        return None
    width, height, mips, fmt, size = struct.unpack_from("<iiiii", raw, p)
    expect, w = 0, width
    for _ in range(max(mips, 0)):
        expect += max(1, (w + 3) // 4) ** 2 * 8
        w = max(1, w // 2)
    if fmt != 1 or width != height or width < 4 or not 1 <= mips <= 12 or size != expect or p + 20 + size != len(raw):
        return None
    return width


def check_body_color():
    """官方 SodaLit 列着 _Tint 却不用它（2026-12-22 隔离实机：写纯黑都没变化），真正的主颜色是 _MaskTint；受击那一下走 _EmissionColor。"""
    for path in (BODY, DIR / "Critters" / "BestiaryCritters.cs"):
        source = read(path)
        if 'PropertyToID("_MaskTint")' not in source or 'PropertyToID("_Tint")' in source:
            err("%s 给官方 SodaLit 换色要写 _MaskTint，不能写 _Tint（写了没有任何变化）" % path.relative_to(ROOT).as_posix())
    if not re.search(r"SetColor\(EmissionId,", read(BODY)):
        err("BestiaryBody 受击闪要写 _EmissionColor：主颜色是乘法，本来就是白的，提不亮")


def check_body_assets():
    assets = read(ASSETS)
    if "CollectibleShowcaseModels.Parse(" not in assets or "CollectibleShowcaseModels.MaterialTemplate()" not in assets:
        err("BestiaryBodyAssets 要用 CollectibleShowcaseModels.Parse 读部件、复制 CollectibleShowcaseModels.MaterialTemplate()")
    if "BestiaryBodyGaits.SegmentZ(" not in assets:
        err("BestiaryBodyAssets 的分节摆法要经 BestiaryBodyGaits.SegmentZ（与切块脚本同一个公式）")
    for p in sorted(BODY_DIR.rglob("*.cs")):
        if re.search(r"\bAssetBundle\b|\bLoadFromFile\s*\(|\bShader\.Find\s*\(|\bResources\.Load", read(p)):
            err("%s 碰了 AssetBundle / Shader.Find / Resources.Load；巢穴主身体只走 .brcm 与官方摆件材质" % p.relative_to(ROOT).as_posix())
    m = re.search(r"\bSegmentSpacing\s*=\s*([0-9.]+)f", read(GAITS))
    tool = MESH_TOOL.read_text(encoding="utf-8") if MESH_TOOL.exists() else ""
    t = re.search(r"^SEGMENT_SPACING\s*=\s*([0-9.]+)", tool, re.M)
    if not m or not t or float(m.group(1)) != float(t.group(1)):
        err("切节长度不一致：BestiaryBodyGaits.SegmentSpacing=%s，tools/bestiary_body_mesh.py SEGMENT_SPACING=%s"
            % (m and m.group(1), t and t.group(1)))
    families = json.loads(DATA.read_text(encoding="utf-8-sig"))["families"]
    lairs = {f["id"]: f.get("body") for f in families if f.get("slot") == "lair" or (f.get("body") or "none") != "none"}
    if any(f.get("slot") == "lair" and (f.get("body") or "none") == "none" for f in families):
        err("Bestiary.json 有巢穴主没写 body")
    # 特效库的群飞身体（养蜂鸭放出的蜂群）不是数据表家族，按 BestiaryFxSwarm.SwarmAsset 的家族 id 取 .brcm。
    swarm = re.search(r'\bSwarmAsset\s*=\s*"(\w+)"', read(SWARM_FX)) if SWARM_FX.exists() else None
    if not swarm:
        err("Bestiary/Fx/BestiaryFxSwarm.cs 要写 SwarmAsset（群飞身体取哪只家族的 .brcm）")
    else:
        lairs[swarm.group(1)] = "swarm"
    tool_bodies = dict(re.findall(r"^\s*'(\w+)':\s*\('[^']+',\s*'(\w+)'", tool, re.M))
    if not lairs or tool_bodies != lairs:
        err("tools/bestiary_body_mesh.py 的 BODIES 与 Bestiary.json 写了 body 的家族（加群飞身体）对不上：脚本 %s，数据表 %s" % (sorted(tool_bodies.items()), sorted(lairs.items())))
    bat = BAT.read_bytes().decode("utf-8", "replace")
    if not re.search(r'Deploy-BestiaryBodies\.ps1"[^\n]+\n\s*if errorlevel 1 set "BUILD_EXIT_CODE=1"', bat):
        err("身体部署缺失或哈希不符时，正式编译部署命令要返回失败")
    deployment = (ROOT / "tools" / "Deploy-BestiaryBodies.ps1").read_text(encoding="utf-8-sig")
    part_counts = {}
    for kind, constant in (("segmented", "SEGMENTS"), ("stack", "LAYERS")):
        authored = re.search(rf"^{constant}\s*=\s*(\d+)", tool, re.M)
        count = int(authored[1]) if authored else 0
        part_counts[kind] = count
        if (not count or not re.search(rf"BestiaryBodyKind\.{kind.title()}\)\s*return count == {count};", assets)
                or not re.search(rf"'{kind}'\s*\{{\s*{count}\s*\}}", deployment)):
            err(f"{kind} 的运行时、部署与切块源部件数必须一致")
    if not BODIES.exists():
        return "未在本机，跳过逐只核文件"
    checked = 0
    for fid, kind in sorted(lairs.items()):
        n = 0
        while (BODIES / fid / ("part_%02d.brcm" % n)).exists():
            n += 1
        expected = part_counts.get(kind, 1)
        if n != expected:
            err("Assets/Bestiary/Bodies/%s 有 %d 块连号部件，%s 要 %d 块" % (fid, n, kind, expected))
            continue
        for i in range(n):
            w = brcm_texture_width((BODIES / fid / ("part_%02d.brcm" % i)).read_bytes())
            if w is None:
                err("Assets/Bestiary/Bodies/%s/part_%02d.brcm 格式不对（文件头 / 网格段 / 贴图段不自洽）" % (fid, i))
            elif (i == 0 and w < 256) or (i > 0 and w != 4):
                err("Assets/Bestiary/Bodies/%s/part_%02d.brcm 贴图边长 %d：part_00 带整张贴图（≥256），其余部件是 4×4 占位" % (fid, i, w))
        checked += 1
    return "本机身体文件 %d 只已核" % checked


def main():
    for p in (HITFEEL, RULES, LAIRS, PINS, BODY, RAID, MODULE, SHELL, MANIFEST, ASSETS, GAITS, DATA, BAT):
        if not p.exists():
            print("BestiaryLairGuard: FAIL - 缺文件 %s" % p.relative_to(ROOT).as_posix())
            return 1
    n = check_hitfeel()
    check_rules()
    check_hard_fail()
    check_lair_combat()
    check_lair_specials()
    check_single_sites()
    check_lifecycle()
    check_lair_memory()
    check_body_color()
    files = check_body_assets()
    if errors:
        for e in errors:
            print("BestiaryLairGuard: FAIL - " + e)
        return 1
    print("BestiaryLairGuard: PASS（打击感场合 %d 条与登记表一致；巢穴规则、硬失败、单一入口、生命周期、身体走 .brcm 都在；%s）" % (n, files))
    return 0


if __name__ == "__main__":
    sys.exit(main())
