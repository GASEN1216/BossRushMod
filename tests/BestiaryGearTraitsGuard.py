"""BestiaryGearTraitsGuard: 百兽志群系武器特性、两件套条件效果与武器打击感的接线不变式（2026-12-01 PC3）。

数值与判式（9 把的特性、秒伤上限、Boss 吃不吃控制、18 套的条件位）由执行回归 BestiaryItems 的 TraitTests 执行；
本守卫钉它测不到的接点与纪律：

1. 进编译、进夹具：BestiaryItemCatalogTraits.cs、BestiaryWeaponTraits.cs 与 PC3 的全自动用例在 compile_official.bat 里；
   纯判据 BestiaryItemCatalogTraits.cs 与 TraitTests.cs 在夹具 BestiaryItems 里，Program 调了 TraitTests()。
2. 不新开订阅与补丁（计划 13.4）：受击只走 ModeHFriendlyFireReceiverPatch（DamageReceiver.Hurt 前缀）里的一行
   「if (BestiaryWeaponTraits.ShouldApply(damageInfo.fromWeaponItemID)) BestiaryWeaponTraits.Apply(__instance, ref damageInfo);」，排在 Mode H 屏障判断之前；
   武器特性与两件套效果检查全局订阅与受击入口，缓降只在穿戴者 ECM2.Move 消费速度前夹住下落分量。
3. 关着时每帧 O(1)（§4.12）：BestiaryWeaponTraits.Frame 在没有待处理 / 减速 / 推动 / 击杀记录 / 标记时一句返回，
   手里不是百兽志武器时 PollHeld 一句返回；BestiaryGearSetEffects.Frame 第一句「没穿齐就返回」。
4. 归属与清理：BestiaryRuntimeModule.OnUpdate 每帧调 BestiaryWeaponTraits.Frame、OnDestroy 调 ResetStaticCaches；
   套装模块 SetBonusRuntimeModule 的 OnUpdate 只调 bestiarySetEffects.Frame 与月岚套 moonsquall.Frame，停用 / 进图 / 角色无效三处都 Clear。
5. 热路径（受击前缀里的 Apply）：不 new 引用类型（只许定长队列的 new Pending 结构体）、try 里不写日志、不调 Hurt。
6. 官方强制移动 SetForceMoveVelocity 在 Integration/Bestiary/ 里只许 BestiaryWeaponTraits.cs 用（拉近与击退共用一处）；
   玩家这边的电（岚染触电、连锁）不借百兽志招式（不引用 BestiaryAbility / BestiaryAbilityKind：PC1 的避雷桩按招式认雷）。
7. Dev 开关 DevForceRolls 只出现在 #if BOSSRUSH_DEV 区块里（正式构建不含，check_dll_identifiers 在 DLL 上再核一次）。
8. 特性表钉序：TraitIds 是 bleed / pin / ignite / pierce / pull / mark / frost / chain / burst（下标 = 群系下标）。
9. 打击感登记（计划 6.14）：Assets/Data/BestiaryFxManifest.json 的 weaponFeel 正好 27 行，按「群系 × 开火 / 命中 / 击杀」排，
   id 是 <群系前缀>_<场合>（前缀取 BestiaryItemIds.BiomePrefixes，场合取 BestiaryHitFeel.WeaponOccasionIds），
   档位与 BestiaryHitFeel.WeaponFeelTiers 逐条同档（Light 轻 / Medium 中）；开火一律轻、击杀一律中、命中轻或中；
   场合是 hitFeel 的 biome_weapons（草叉 melee_pitchfork）；列的特效都在 fx 里，开火的那撮是 weapon_muzzle；owner P3。

反向检查在内存里逐条破坏，必须转红。
"""

from pathlib import Path
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import strip_comments  # noqa: E402

BAT = "compile_official.bat"
FIXTURE = "tests/fixtures/BestiaryItems/BestiaryItems.csproj"
PROGRAM = "tests/fixtures/BestiaryItems/Program.cs"
TRAITS = "Integration/Bestiary/BestiaryWeaponTraits.cs"
CATALOG_TRAITS = "Integration/Bestiary/BestiaryItemCatalogTraits.cs"
SET_EFFECTS = "Integration/Bestiary/BestiaryGearSetEffects.cs"
PATCH = "Patches/Combat/ModeHFriendlyFireReceiverPatch.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
SET_BONUS = "Integration/Bonus/SetBonusManager.cs"
HIT_FEEL = "Bestiary/BestiaryHitFeel.cs"
ITEM_IDS = "Integration/Bestiary/BestiaryItemIds.cs"
DEV = "DebugAndTools/F3GameplayValidationAutotestBestiaryPC3.cs"
MANIFEST = "Assets/Data/BestiaryFxManifest.json"
INTEGRATION_DIR = "Integration/Bestiary"

TEXT_FILES = (BAT, FIXTURE, PROGRAM, TRAITS, CATALOG_TRAITS, SET_EFFECTS, PATCH, MODULE, SET_BONUS, HIT_FEEL, ITEM_IDS, DEV)
PREFIX_LINE = "if (BestiaryWeaponTraits.ShouldApply(damageInfo.fromWeaponItemID)) BestiaryWeaponTraits.Apply(__instance, ref damageInfo);"
BARRIER_LINE = "if (!ModeHFriendlyFireBarrier.IsArmed) return true;"
TRAIT_IDS = ["bleed", "pin", "ignite", "pierce", "pull", "mark", "frost", "chain", "burst"]
TIER_NAMES = {"Light": "轻", "Medium": "中", "Heavy": "重"}
SUBSCRIBE = re.compile(r"\b\w*(?:On[A-Z]\w*|Event|Changed)\s*\+=")


def method_body(code, name):
    """方法体（含花括号）；找不到返回 None。只认声明（前面是类型名、后面是参数表与左花括号）。"""
    m = re.search(r"(?:void|bool|int|float|string|IEnumerator|[\w<>\[\]]+)\s+" + re.escape(name) + r"\s*\([^)]*\)\s*\{", code)
    if not m:
        return None
    i = m.end() - 1
    depth = 0
    for j in range(i, len(code)):
        if code[j] == "{":
            depth += 1
        elif code[j] == "}":
            depth -= 1
            if depth == 0:
                return code[i:j + 1]
    return None


def string_array(code, name):
    m = re.search(re.escape(name) + r"\s*=\s*\{([^}]*)\}", code)
    return re.findall(r'"(\w+)"', m.group(1)) if m else None


def outside_dev_blocks(code):
    """去掉 #if BOSSRUSH_DEV … #endif 区块后的源码（区块不嵌套）。"""
    return re.sub(r"#if BOSSRUSH_DEV\b.*?#endif", "", code, flags=re.S)


def load():
    src = {}
    for rel in TEXT_FILES:
        path = ROOT / rel
        src[rel] = path.read_text(encoding="utf-8-sig", errors="replace") if path.is_file() else ""
    integration = {}
    for path in sorted((ROOT / INTEGRATION_DIR).glob("*.cs")):
        integration[path.relative_to(ROOT).as_posix()] = strip_comments(path.read_text(encoding="utf-8-sig", errors="replace"))
    manifest = json.loads((ROOT / MANIFEST).read_text(encoding="utf-8"))
    return src, integration, manifest


def check(src, integration, manifest):
    errors = []
    err = errors.append
    code = {rel: strip_comments(text) for rel, text in src.items()}

    # 1. 编译清单与夹具
    for rel in (CATALOG_TRAITS, TRAITS, DEV):
        if ("echo(" + rel.replace("/", "\\")) not in src[BAT]:
            err("%s 没登记进 %s" % (rel, BAT))
    for inc in ("TraitTests.cs", "../../../" + CATALOG_TRAITS):
        if '<Compile Include="%s" />' % inc not in src[FIXTURE]:
            err("夹具 BestiaryItems 没编 %s" % inc)
    if not re.search(r"\bTraitTests\(\);", code[PROGRAM]):
        err("夹具 BestiaryItems 的 Program 没调 TraitTests()")

    # 2. 只走受击前缀那一行；不订阅、不补丁
    patch = code[PATCH]
    if patch.count(PREFIX_LINE) != 1:
        err("%s 里要正好一行「%s」" % (PATCH, PREFIX_LINE))
    elif BARRIER_LINE not in patch or patch.index(PREFIX_LINE) > patch.index(BARRIER_LINE):
        err("武器特性的前缀要排在 Mode H 屏障判断（%s）之前：屏障拦下的伤害也要先过特性门" % BARRIER_LINE)
    should_apply = method_body(code[TRAITS], "ShouldApply") or ""
    if "BestiaryItemCatalog.TraitOf(weaponTypeId) >= 0" not in should_apply or re.search(r"\bheld\w+", should_apply):
        err("命中门控要看发射武器 TypeID，切枪不能关闭在途弹的特性")
    for rel in (TRAITS, SET_EFFECTS):
        if SUBSCRIBE.search(code[rel]):
            err("%s 有事件订阅（%s）：受击只走前缀那一行，开火看弹匣与攻击动作，不新开订阅" % (rel, SUBSCRIBE.search(code[rel]).group(0)))
        move_patch = '[HarmonyLib.HarmonyPatch(typeof(ECM2.CharacterMovement), "Move", new[] { typeof(Vector3), typeof(float) })]'
        allowed = code[rel].replace(move_patch, "", 1) if rel == SET_EFFECTS else code[rel]
        if "HarmonyPatch" in allowed:
            err("%s 不许新开 Harmony 补丁" % rel)
    fall = method_body(code[SET_EFFECTS], "ClampWornFall") or ""
    if (move_patch not in code[SET_EFFECTS] or not re.match(r"\{\s*if \(!ReferenceEquals\(__instance, fallOwner\)\)\s*\{\s*BestiaryConsumableRuntime\.ClampPumiceFall\(__instance, ref newVelocity\);\s*return;\s*\}", fall)
            or "ClampFall(__instance.isGrounded, newVelocity.y, out clamped)" not in fall or "newVelocity.y = clamped;" not in fall
            or "fallOwner = player.GetComponent<ECM2.CharacterMovement>();" not in (method_body(code[SET_EFFECTS], "Refresh") or "")
            or "fallOwner = null;" not in (method_body(code[SET_EFFECTS], "Clear") or "")):
        err("缓降需要穿戴者绑定、脱装清除和 ECM2 实际位移入口的纵向限速")
    for rel, text in integration.items():
        if rel.endswith("BestiaryWeaponTraits.cs"):
            continue
        if re.search(r"\bBestiaryWeaponTraits\.Apply\s*\(", text):
            err("%s 调了 BestiaryWeaponTraits.Apply：只许受击前缀调" % rel)

    # 次级伤害必须保留具体受击器，装备加速只接官方生命组件确认后的实例事件。
    hurt = method_body(code[TRAITS], "Hurt") or ""
    if "receiver.Hurt(info);" not in hurt or ".health.Hurt(" in hurt:
        err("次级伤害必须经过所选受击器")
    for name, token in (("Chain", "Hurt(next, main,"), ("Burst", "Hurt(receiver, main,")):
        if token not in (method_body(code[TRAITS], name) or ""):
            err(name + " 未传递所选受击器")
    if ("hurtOwner.OnHurtEvent.AddListener(OnMainHurt)" not in (method_body(code[SET_EFFECTS], "Refresh") or "")
            or "hurtOwner.OnHurtEvent.RemoveListener(OnMainHurt)" not in (method_body(code[SET_EFFECTS], "Clear") or "")
            or "OnMainHurt(" in (method_body(code[TRAITS], "Apply") or "")):
        err("受击加速必须绑定、解除穿戴者的实际受伤事件")
    # 3. 关着时 O(1)
    frame = method_body(code[TRAITS], "Frame")
    if frame is None or "if (pendingCount == 0 && slowCount == 0 && shoveCount == 0 && recentCount == 0 && markCount == 0) return;" not in frame:
        err("BestiaryWeaponTraits.Frame 要在没有待处理 / 减速 / 推动 / 击杀记录 / 标记时一句返回")
    poll = method_body(code[TRAITS], "PollHeld")
    if poll is None or "if (heldTrait < 0 || agent == null) return;" not in poll or poll.index("if (heldTrait < 0 || agent == null) return;") > poll.index("try"):
        err("BestiaryWeaponTraits.PollHeld 手里不是百兽志武器时要在做事之前返回")
    set_frame = method_body(code[SET_EFFECTS], "Frame")
    if set_frame is None or not re.match(r"\{\s*if \(activeSet < 0\) return;", set_frame):
        err("BestiaryGearSetEffects.Frame 第一句要是「if (activeSet < 0) return;」（没穿齐时 O(1)）")

    # 4. 归属与清理
    on_update = method_body(code[MODULE], "OnUpdate")
    if on_update is None or on_update.count("BestiaryWeaponTraits.Frame(Time.time);") != 1:
        err("BestiaryRuntimeModule.OnUpdate 要每帧调一次 BestiaryWeaponTraits.Frame(Time.time)")
    on_destroy = method_body(code[MODULE], "OnDestroy")
    if on_destroy is None or "BestiaryWeaponTraits.ResetStaticCaches();" not in on_destroy:
        err("BestiaryRuntimeModule.OnDestroy 要调 BestiaryWeaponTraits.ResetStaticCaches()（模组卸载时摘掉减速、收住推动）")
    set_update = method_body(code[SET_BONUS], "OnUpdate")
    if set_update is None or re.sub(r"\s+", "", set_update) != "{bestiarySetEffects.Frame(Time.time);moonsquall.Frame(deltaTime);}":
        err("SetBonusRuntimeModule.OnUpdate 只许 bestiarySetEffects.Frame(Time.time) 与 moonsquall.Frame(deltaTime) 两行（没穿齐都是第一句返回）")
    if code[SET_BONUS].count("bestiarySetEffects.Clear();") < 3:
        err("套装模块要在停用、进图重建、角色无效三处 bestiarySetEffects.Clear()")

    # 5. 热路径
    apply = method_body(code[TRAITS], "Apply")
    if apply is None:
        err("找不到 BestiaryWeaponTraits.Apply")
    else:
        body_try = apply.split("catch", 1)[0]
        news = [n for n in re.findall(r"\bnew\s+(\w+)", body_try) if n != "Pending"]
        if news:
            err("Apply（受击前缀热路径）里 new 了 %s：只许定长队列的 new Pending 结构体" % sorted(set(news)))
        if "DevLog(" in body_try or "Debug.Log" in body_try:
            err("Apply（受击前缀热路径）的 try 里写了日志")
        if re.search(r"\.Hurt\s*\(", apply):
            err("Apply 里调了 Hurt：别人的受击里不再结算受击，连锁 / 溅射放到 Frame")

    # 6. 强制移动与招式
    for rel, text in integration.items():
        if "SetForceMoveVelocity" in text and not rel.endswith("BestiaryWeaponTraits.cs"):
            err("%s 用了官方 SetForceMoveVelocity：Integration/Bestiary/ 里只许 BestiaryWeaponTraits 用（StartShove）" % rel)
    for rel in (TRAITS, SET_EFFECTS):
        if re.search(r"\bBestiaryAbility(?:Kind)?\b", code[rel]):
            err("%s 引用了 BestiaryAbility / BestiaryAbilityKind：玩家的电走官方触电，不借百兽志招式" % rel)

    # 7. Dev 开关
    if "DevForceRolls" not in code[TRAITS]:
        err("BestiaryWeaponTraits 里找不到 DevForceRolls")
    for rel in (TRAITS, CATALOG_TRAITS, SET_EFFECTS):
        if "DevForceRolls" in outside_dev_blocks(code[rel]):
            err("%s 的 DevForceRolls 出现在 #if BOSSRUSH_DEV 之外" % rel)

    # 8. 特性表
    ids = string_array(code[CATALOG_TRAITS], "TraitIds")
    if ids != TRAIT_IDS:
        err("TraitIds 应钉成 %s（下标 = 群系下标），实际 %s" % (TRAIT_IDS, ids))

    # 9. 打击感登记
    prefixes = string_array(code[ITEM_IDS], "BiomePrefixes") or []
    occasions = string_array(code[HIT_FEEL], "WeaponOccasionIds") or []
    m = re.search(r"WeaponFeelTiers\s*=\s*\{([^}]*)\}", code[HIT_FEEL])
    tiers = [TIER_NAMES.get(t) for t in re.findall(r"BestiaryHitTier\.(\w+)", m.group(1))] if m else []
    if len(prefixes) != 9 or occasions != ["fire", "hit", "kill"] or len(tiers) != 27:
        err("读不出群系前缀 / 场合 / 档位表（%d / %s / %d）" % (len(prefixes), occasions, len(tiers)))
        return errors
    rows = manifest.get("weaponFeel") or []
    fx_ids = {e.get("id") for e in manifest.get("fx") or []}
    hit_ids = {h.get("id") for h in manifest.get("hitFeel") or []}
    if len(rows) != 27:
        err("weaponFeel 要正好 27 行（9 把 × 开火 / 命中 / 击杀），实际 %d" % len(rows))
    for i, row in enumerate(rows[:27]):
        b, k = divmod(i, 3)
        want_id = prefixes[b] + "_" + occasions[k]
        tag = "weaponFeel 第 %d 行 %s" % (i + 1, row.get("id"))
        if row.get("id") != want_id or row.get("occasion") != occasions[k]:
            err("%s 应为 %s（按群系 × 开火 / 命中 / 击杀排）" % (tag, want_id))
        if row.get("tier") != tiers[i]:
            err("%s 的档位「%s」与 BestiaryHitFeel.WeaponFeelTiers 的「%s」不一致" % (tag, row.get("tier"), tiers[i]))
        rule = {"fire": ("轻",), "hit": ("轻", "中"), "kill": ("中",)}[occasions[k]]
        if tiers[i] not in rule:
            err("%s：6.14 开火轻、命中轻或中、击杀中，代码里是「%s」" % (tag, tiers[i]))
        want_scene = "melee_pitchfork" if b == 3 else "biome_weapons"
        if row.get("scene") != want_scene or want_scene not in hit_ids:
            err("%s 的场合应为 hitFeel 的 %s" % (tag, want_scene))
        fx = row.get("fx")
        if not isinstance(fx, list) or any(f not in fx_ids for f in fx):
            err("%s 列的特效都要在 fx 里：%s" % (tag, fx))
        elif occasions[k] == "fire" and fx != ["weapon_muzzle"]:
            err("%s 开火的那撮登记成 weapon_muzzle" % tag)
        if row.get("owner") != "P3" or row.get("status") not in ("review", "passed"):
            err("%s 的 owner 是 P3、状态 review / passed" % tag)
    return errors


def edit(rel, old, new):
    def mutate(src, integration, manifest):
        if src[rel].count(old) < 1:
            raise KeyError("反向检查的锚点找不到：%s %s" % (rel, old))
        src[rel] = src[rel].replace(old, new, 1)
        if rel.startswith(INTEGRATION_DIR + "/"):
            integration[rel] = strip_comments(src[rel])
    return mutate


def edit_integration(rel, extra):
    def mutate(src, integration, manifest):
        integration[rel] = integration.get(rel, "") + "\n" + extra + "\n"
    return mutate


def edit_manifest(fn):
    def mutate(src, integration, manifest):
        fn(manifest)
    return mutate


PROBES = [
    ("离地首帧误用缓存接地标志", edit(SET_EFFECTS, "ClampFall(__instance.isGrounded", "ClampFall(main.IsOnGround")),
    ("武器特性没进编译清单", edit(BAT, "echo(Integration\\Bestiary\\BestiaryWeaponTraits.cs", "echo(Integration\\Bestiary\\BestiaryWeaponTraitz.cs")),
    ("夹具没调 TraitTests", edit(PROGRAM, "TraitTests();", "// TraitTests();")),
    ("受击前缀那一行没了", edit(PATCH, PREFIX_LINE, "BestiaryWeaponTraits.Apply(__instance, ref damageInfo);")),
    ("误按当前武器门控在途弹", edit(TRAITS, "BestiaryItemCatalog.TraitOf(weaponTypeId) >= 0;", "heldTrait >= 0;")),
    ("前缀排到屏障之后", edit(PATCH, BARRIER_LINE, BARRIER_LINE + "\n            " + PREFIX_LINE)),
    ("次级伤害绕过受击器", edit(TRAITS, "receiver.Hurt(info);", "receiver.health.Hurt(info);")),
    ("溅射丢失受击器", edit(TRAITS, "Hurt(receiver, main, BestiaryItemCatalog.BurstDamage", "Hurt(other, main, BestiaryItemCatalog.BurstDamage")),
    ("连锁丢失受击器", edit(TRAITS, "Hurt(next, main, BestiaryItemCatalog.ChainDamage", "Hurt(other, main, BestiaryItemCatalog.ChainDamage")),
    ("加速在受击前触发", edit(TRAITS, "if (!ReferenceEquals(from, main)) return;", "if (!ReferenceEquals(from, main)) { OnMainHurt(info); return; }")),
    ("卸装仍监听受击", edit(SET_EFFECTS, "hurtOwner.OnHurtEvent.RemoveListener(OnMainHurt);", "hurtOwner = null;")),
    ("缓降丢失归属门", edit(SET_EFFECTS, "if (!ReferenceEquals(__instance, fallOwner))", "if (true)")),
    ("浮石粉脱离本帧位移", edit(SET_EFFECTS, "BestiaryConsumableRuntime.ClampPumiceFall(__instance, ref newVelocity);", "")),
    ("缓降没有作用于实际位移", edit(SET_EFFECTS, "newVelocity.y = clamped;", "")),
    ("卸装仍限速", edit(SET_EFFECTS, "fallOwner = null;", "")),
    ("武器特性另开订阅", edit(TRAITS, "internal static void Apply(", "static void Hook() { Health.OnDead += Noop; }\n        internal static void Apply(")),
    ("关着时不早返", edit(TRAITS, "if (pendingCount == 0 && slowCount == 0 && shoveCount == 0 && recentCount == 0 && markCount == 0) return;", "")),
    ("套装没穿齐不早返", edit(SET_EFFECTS, "if (activeSet < 0) return;", "")),
    ("模块不调每帧", edit(MODULE, "BestiaryWeaponTraits.Frame(Time.time);", "")),
    ("卸载不清", edit(MODULE, "BestiaryWeaponTraits.ResetStaticCaches();", "")),
    ("套装模块每帧多做事", edit(SET_BONUS, "bestiarySetEffects.Frame(Time.time);", "bestiarySetEffects.Frame(Time.time); CheckSetBonusStatus(CharacterMainControl.Main, false);")),
    ("热路径 new 引用类型", edit(TRAITS, "CharacterMainControl from = info.fromCharacter;", "var tmp = new List<int>(); CharacterMainControl from = info.fromCharacter;")),
    ("热路径写日志", edit(TRAITS, "CharacterMainControl from = info.fromCharacter;", "ModBehaviour.DevLog(\"x\"); CharacterMainControl from = info.fromCharacter;")),
    ("热路径结算受击", edit(TRAITS, "CharacterMainControl from = info.fromCharacter;", "receiver.health.Hurt(info); CharacterMainControl from = info.fromCharacter;")),
    ("别处用强制移动", edit_integration("Integration/Bestiary/BestiaryGearSetEffects.cs", "void X(CharacterMainControl c) { c.SetForceMoveVelocity(Vector3.zero); }")),
    ("借百兽志招式放电", edit(TRAITS, "Duckov.Buffs.Buff electric = GameplayDataSettings.Buffs.Electric;", "BestiaryAbilityKind k = BestiaryAbilityKind.Strike; Duckov.Buffs.Buff electric = GameplayDataSettings.Buffs.Electric;")),
    ("Dev 开关漏到正式构建", edit(TRAITS, "        private static float Roll()", "        internal static bool DevForceRollsLeak;\n        private static float Roll()")),
    ("特性表换序", edit(CATALOG_TRAITS, '"bleed", "pin"', '"pin", "bleed"')),
    ("打击感档位不一致", edit(HIT_FEEL, "BestiaryHitTier.Light, BestiaryHitTier.Medium, BestiaryHitTier.Medium,   // 锈钉霰弹枪",
                         "BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,   // 锈钉霰弹枪")),
    ("开火给了中档", edit(HIT_FEEL, "BestiaryHitTier.Light, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 钉枪",
                       "BestiaryHitTier.Medium, BestiaryHitTier.Light, BestiaryHitTier.Medium,    // 钉枪")),
    ("登记表少一行", edit_manifest(lambda m: m["weaponFeel"].pop())),
    ("登记表特效写错", edit_manifest(lambda m: m["weaponFeel"][1].__setitem__("fx", ["hit_poof"]))),
    ("草叉不走近战场合", edit_manifest(lambda m: m["weaponFeel"][10].__setitem__("scene", "biome_weapons"))),
]


def main():
    src, integration, manifest = load()
    errors = check(src, integration, manifest)
    probes_ok = 0
    if not errors:
        for label, mutate in PROBES:
            s, i, m = dict(src), dict(integration), json.loads(json.dumps(manifest))
            try:
                mutate(s, i, m)
            except KeyError as e:
                errors.append("反向检查「%s」没法施加：%s" % (label, e))
                continue
            if check(s, i, m):
                probes_ok += 1
            else:
                errors.append("反向检查失效，破坏之后仍然全绿：" + label)
    if errors:
        print("BestiaryGearTraitsGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("BestiaryGearTraitsGuard: PASS（受击前缀一行、受击单入口、缓降前缀归属、关着时 O(1)、清理与热路径、打击感登记 27 行与代码同档；%d 条反向检查全部转红）" % probes_ok)
    return 0


if __name__ == "__main__":
    sys.exit(main())
