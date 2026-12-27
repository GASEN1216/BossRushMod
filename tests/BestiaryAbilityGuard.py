"""BestiaryAbilityGuard: 百兽志家族专属招式（2026-11-30）的结构不变式。

招式表、校验、伤害 / 几何 / 减速合并 / 触发判据与 07i 判据由执行回归 BestiaryRules 的 AbilityRulesTests 执行；
本守卫钉它测不到的接点与执行路径（Bestiary/BestiaryEcologyAbilities.cs 与 BestiaryEcologyAbilityEffects.cs 是 BestiaryEcology 的 partial，
官方 AI 字段、感知还原、订阅与运行时查找的通用规则在 BestiaryEcologyGuard）。文本守卫防不住「保留 token、杀掉执行路径」，
手感与表现要靠实机 F3 07i。

A. 招式表绑定：数据表 ability 由 BestiaryCatalog 读、TryParse 经 ValidateAbilities 交叉校验（整表 ValidateCatalog、一家一条、
   号令 / 照明弹只给精英、精英不伏击）；习性层构造时按家族下标 AbilitiesOf 一次查好，成员登记时取 abilityOf[m.FamilyIndex]。
   BestiaryAbilityRules.cs 是纯判据：不引用 Unity。
B. 接线：BestiaryEcology.cs 里 AbilitySpawned / AbilityRelease / AbilityDown / AbilityHurt / AbilityStruck / AbilityDispose /
   WatchPlayer / TickAbility 各只有一个调用点、在规定的方法里、规定的先后；出击按群系档位建习性层、每秒先交时段再 Tick。
C. 每帧成本（§4.12）：Frame 只在池子有活的、或有成员在冲撞 / 现身 / 护盾 / 限时加成时才扫；伏击的定身不让它每帧扫成员。
   机制库（P5）在 Frame 末尾挂一个布尔：mechFrame 为真（有高跳、缩壳、吸附、糊泥或要转向的成员）才进 FrameMechanics，其结构由 BestiaryEcologyGuard G 钉。
   招式文件不用 foreach、lambda、LINQ、字符串格式化；new 只许值类型、命中时的官方 DamageInfo / ElementFactor、
   池子与招式下标表（构造时）和成员加成记录（第一次挂加成时）。池子按 MaxCasts / MaxFields / MaxSlows 定长。
   落招占用直到伤害回调结束才释放，落招与区域按分配 / 释放计数，帧内新增的亡语继续参与后续结算。
D. 公平与范围：只有离玩家 ActiveRadius 内的成员放招；伤害只经 BestiaryAbilityRules.DamageFor 算、只在 Hurt 里写进官方
   DamageInfo（无视护甲、标成效果伤害），应用共享防护减伤后只调一次官方 Health.Hurt（联机队友是代理角色，改经它的受击体转给本人）；
   可躲的招翻滚中不吃；打到谁只看 Tick 交来的玩家与登记成员（联机房主再加圈里的队友，按打玩家的口径算），
   按官方 Team.IsEnemy、伏击潜伏中的不挨打。落招一律先建预警（BestiaryFxTelegraph），结算只在 ResolveCast、区域结算、
   冲撞贴身与警报减速四处。
E. 还原：减速经 MergeSlow 合并、比例变了先摘再挂，到点 / 对象没了摘掉；加成同理；正面减伤 / 护盾只经 RegisterGuard 登记、
   UnregisterGuard 撤销（BestiaryMember.OnDestroy 兜底）；AbilityRelease 取消预警、收光环、升回模型、摘加成、撤减伤、收护盾；
   AbilityDispose 取消全部预警与抛物、收掉区域、摘掉全部减速、逐个 AbilityRelease、退订玩家挨打。
F. 伏击不碰官方显隐：不 SetActive / Hide / Show / 关渲染器；只改成员自己官方模型根的 localPosition（沉下去、升回 Vector3.zero）；
   挪角色的 SetPosition 全目录只两处：闪现（对成员自己），以及 P11 骑乘里骑手下坐骑（BestiaryMounts.Alight，照官方下车
   CA_ControlOtherCharacter.OnStop 的做法，把骑手自己放到坐骑侧边再打开移动）。
G. 表现与玩法分开：特效库 Bestiary/Fx/*.cs 不伤人、不加状态、不挪角色、不改官方 AI、不登记减伤（2026-12-01 搬库后按目录认，不再按文件名前缀）。
H. F3 读数：DevAbilityKinds 只在 #if BOSSRUSH_DEV 里，DevObserve 填 AbilityKinds / AbilityUses。
I. 每张图的招式够杂（owner：不能只是改名换样子；执行回归 AbilityVariety 用兜底同样判一遍）：按 Assets/Data/Bestiary.json 与招式表
   每个群系至少 5 类招式，三个普通家族彼此不同类。天空岛单列一条（计划 6.7，2026-12-01 P7）：它只有一种普通家族（岚雀群）、
   没有精英，「三个普通家族」对它不成立，只要求 5 类；别的群系不放宽。
"""

from pathlib import Path
import re
import sys

import json

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"
# 天空岛单列的那一条规则（BestiaryCatalog.HauntOnlyBiome）。
SINGLE_RULE_BIOME = "SkyIsland"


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
    if body is None:
        errors.append("%s：找不到方法" % label)
        return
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


def method_signatures(src):
    sigs = []
    for m in re.finditer(r"(?m)^\s*((?:public|internal|private)\s+(?:static\s+)?(?:[\w\[\]<>]+\s+)?\w+\()", src):
        sigs.append(m.group(1).strip())
    return sigs


def callers(src, name, signatures):
    found = []
    for sig in signatures:
        body = method_body(src, sig)
        if body is not None and re.search(r"(?<![\w.])%s\(" % re.escape(name), body):
            found.append(sig)
    return found


def main():
    errors = []
    # 连子目录一起读（特效库在 Bestiary/Fx/，存档字段表在 Bestiary/Save/）；文件名在整棵目录里唯一。
    paths = sorted(DIR.rglob("*.cs"))
    raw = {p.name: p.read_text(encoding="utf-8-sig") for p in paths}
    if len(raw) != len(paths):
        errors.append("Bestiary/ 下有重名的 .cs，按文件名合并会丢文件")
    fx_names = {p.name for p in (DIR / "Fx").glob("*.cs")}
    if "BestiaryAbilityFx.cs" not in fx_names or len(fx_names) < 9:
        errors.append("特效库 Bestiary/Fx/ 缺入口 BestiaryAbilityFx.cs 或文件不全（搬库后应有 9 份）：%s" % sorted(fx_names))
    sources = {name: clean_source(text) for name, text in raw.items()}
    need = ("BestiaryAbilityRules.cs", "BestiaryEcologyAbilities.cs", "BestiaryEcologyAbilityEffects.cs", "BestiaryEcology.cs", "BestiaryCatalog.cs", "BestiaryMember.cs",
            "BestiaryRaid.cs", "BestiaryAbilityFx.cs")
    for name in need:
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)
    if errors:
        return report(errors)
    rules = sources["BestiaryAbilityRules.cs"]
    # 招式的两个 partial 合起来看（按行数预算拆开，方法可能在任一份里）。
    abil = sources["BestiaryEcologyAbilities.cs"] + "\n" + sources["BestiaryEcologyAbilityEffects.cs"]
    eco = sources["BestiaryEcology.cs"]
    catalog = sources["BestiaryCatalog.cs"]
    member = sources["BestiaryMember.cs"]
    raid = sources["BestiaryRaid.cs"]
    both = eco + "\n" + abil
    sigs = method_signatures(both)

    # ---------------- A. 招式表绑定 ----------------
    if 'f.Ability = f.GetString("ability", null);' not in compact(catalog) and not re.search(r'Ability\s*=\s*\w+\.GetString\("ability", null\)', catalog):
        errors.append("A 数据表的 ability 由 BestiaryCatalog 按 \"ability\" 键读")
    validate = compact(method_body(catalog, "private static string ValidateAbilities(BestiaryCatalogData data)"))
    in_order(validate, ["string table = BestiaryAbilityRules.ValidateCatalog(); if (table != null) return table;",
                        "BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);", "if (a == null) return",
                        "if (!used.Add(a.Id)) return", "if (BestiaryAbilityRules.EliteOnly(a.Kind) && f.Slot != BestiarySlot.Elite) return",
                        "if (a.Kind == BestiaryAbilityKind.Ambush && f.Slot == BestiarySlot.Elite) return"],
             "A ValidateAbilities（整表、存在、一家一条、精英限定、精英不伏击）", errors)
    if len(re.findall(r"(?<![\w.])ValidateAbilities\(data\)", catalog)) != 1:
        errors.append("A TryParse 的结构校验必须调一次 ValidateAbilities(data)")
    if "abilityOf = AbilitiesOf(families, out watchPlayerHits);" not in compact(method_body(eco, "internal BestiaryEcology(IList<BestiaryFamily> families, int seed, int tier)")):
        errors.append("A 习性层构造时按家族下标查好招式：abilityOf = AbilitiesOf(families, out watchPlayerHits);")
    in_order(compact(method_body(abil, "private static BestiaryAbility[] AbilitiesOf(")),
             ["var result = new BestiaryAbility[families.Count];", "BestiaryAbility a = BestiaryAbilityRules.Find(families[i].Ability);",
              "result[i] = a;", "if (a != null && a.Kind == BestiaryAbilityKind.OnHit) anyOnHit = true;"], "A AbilitiesOf", errors)
    in_order(compact(method_body(abil, "private void AbilitySpawned(")),
             ["m.Team = m.Character.Team;", "if (IsUnhatchedEgg(m)) return;",
              "BestiaryAbility a = m.Mech != null && m.Mech.Generation > 0 ? null : abilityOf[m.FamilyIndex];", "m.Ability = a;", "m.AbilityReadyAt = now + BestiaryAbilityRules.FirstReadySeconds;",
              "if (a.Kind == BestiaryAbilityKind.Guard) RegisterGuard(m);",
              "else if (a.Kind == BestiaryAbilityKind.Ambush && (m.Mech == null || m.Mech.Brood != BestiaryBroodKind.Egg)) StartAmbush(m, a, now);"],
             "A AbilitySpawned（蛋孵化前、巢穴主裂出来的小块不挂招式；取招式、记阵营、第一招等待、减伤登记、非蛋伏击）", errors)
    if re.search(r"\bUnityEngine\b|\bMathf\b|\bVector3\b|\bTime\.", rules):
        errors.append("A BestiaryAbilityRules.cs 是纯判据（回归夹具直接执行），不许引用 Unity")

    # ---------------- B. 接线 ----------------
    hooks = (
        ("AbilitySpawned", "internal void OnSpawned(", "AbilitySpawned(member, Time.time);", "member.Subscribe()"),
        ("AbilityRelease", "internal void Forget(", "AbilityRelease(member, false);", None),
        ("AbilityDown", "private void MemberDown(", "AbilityDown(m, at, now);", "ReleaseCorpse(m);"),
        ("AbilityHurt", "private void ReactToHurt(", "AbilityHurt(m, attacker, real, now);", "bool real = !fromEffect;"),
        ("AbilityStruck", "internal void OnMemberHurt(", "AbilityStruck(m, info, Time.time);", "ReactToHurt(m, info.fromCharacter"),
        ("AbilityDispose", "public void Dispose(", "AbilityDispose();", "disposed = true;"),
        ("WatchPlayer", "internal void Tick(", "WatchPlayer(player);", "this.player = player;"),
        ("TickAbility", "private void TickMember(", "bool dormant = active && TickAbility(m, ai, pos, hasPlayer, at, now);",
         "bool active = c.gameObject.activeInHierarchy;"),
    )
    eco_sigs = method_signatures(eco)
    for name, where, call, after in hooks:
        # BestiaryEcology.cs 里只许一个接点；招式文件内部的互相调用（如 AbilityDown / AbilityDispose 调 AbilityRelease）不算接点。
        got = callers(eco, name, eco_sigs)
        if got != [where]:
            errors.append("B %s 在 BestiaryEcology.cs 里只许在 %s 调一处，实际 %s" % (name, where, got))
            continue
        body = compact(method_body(both, where))
        if body.count(name + "(") != 1:
            errors.append("B %s 在 %s 里只许调一次" % (name, where))
        if after is not None:
            in_order(body, [after, call], "B %s 接在 %s 里的位置" % (name, where), errors)
        elif call not in body:
            errors.append("B %s 缺少: %s" % (where, call))
    forget = compact(method_body(eco, "internal void Forget("))
    in_order(forget, ["members.RemoveAt(index);", "AbilityRelease(member, false);", "if (member.Alive) RestoreMember(member);"],
             "B Forget（先收招式、再还原官方字段）", errors)
    if "ecology = new BestiaryEcology(families, seed, biome.Tier);" not in compact(raid):
        errors.append("B 出击按群系档位建习性层：new BestiaryEcology(families, seed, biome.Tier)")
    in_order(compact(raid), ["ecology.AtNight = context.AtNight;", "ecology.Tick(player, now);"], "B 出击每秒先交时段再 Tick", errors)

    # ---------------- C. 每帧成本 ----------------
    frame = compact(method_body(abil, "internal void Frame(float now)"))
    if frame != ("if (disposed) return; if (liveCasts > 0) FrameCasts(now); if (liveAreas > 0) FrameAreas(now); "
                 "if (liveSlows > 0) liveSlows = FrameSlows(now); if (frameMembers) frameMembers = FrameMembers(now); "
                 "if (mechFrame) mechFrame = FrameMechanics(now);"):
        errors.append("C Frame 闲着时只许几次整数 / 布尔判断（§4.12），实际: " + frame)
    frame_casts = compact(method_body(abil, "private void FrameCasts("))
    in_order(frame_casts, ["if (now < c.End) continue;", "c.Resolving = true; try { ResolveCast(c, now); }",
                           "finally { c.Resolving = false; } ReleaseCast(c);"], "C 落招结算到死亡回调结束才释放池槽", errors)
    allocate_cast = compact(method_body(abil, "private BestiaryAbilityCast AllocCast("))
    release_cast = compact(method_body(abil, "private void ReleaseCast("))
    cancel_cast = compact(method_body(abil, "private void CancelCast("))
    if "if (casts[i].Live) continue; casts[i].Live = true; liveCasts++; return casts[i];" not in allocate_cast \
            or not release_cast.startswith("c.Live = false; liveCasts--;") \
            or not cancel_cast.startswith("if (!c.Live || c.Resolving) return;") \
            or not cancel_cast.endswith("finally { ReleaseCast(c); }") \
            or len(re.findall(r"\b(?:c|casts\[i\])\.Live\s*=(?!=)", abil)) != 2:
        errors.append("C 落招池只在分配与释放时改变占用，结算中不允许注销回收")
    area_create = compact(method_body(abil, "private BestiaryAbilityArea CreateArea("))
    area_retire = compact(method_body(abil, "private void RetireArea("))
    if "liveAreas++; s.Live = true;" not in area_create or not area_retire.startswith("if (!s.Live) return; s.Live = false; liveAreas--;"):
        errors.append("C 区域池计数按创建与释放变化，帧内死亡回调新增区域时保留占用")
    members_frame = compact(method_body(abil, "private bool FrameMembers(float now)"))
    if "(m.Boosted && m.BoostUntil < float.MaxValue)) busy = true;" not in members_frame:
        errors.append("C FrameMembers：伏击潜伏的定身（截止 MaxValue）不让它每帧扫成员")
    boost = compact(method_body(abil, "private void ApplyBoost("))
    if boost.count("if (until < float.MaxValue) frameMembers = true;") != 2 or re.search(r"(?<!< float\.MaxValue\) )frameMembers = true;", boost):
        errors.append("C ApplyBoost 只在限时加成时打开每帧扫成员")
    for pool, const in (("casts", "MaxCasts"), ("areas", "MaxFields"), ("slows", "MaxSlows")):
        if not re.search(r"private readonly \w+\[\] %s = NewPool<\w+>\(BestiaryAbilityRules\.%s\);" % (pool, const), abil):
            errors.append("C 池子 %s 必须在字段初始化时按 BestiaryAbilityRules.%s 定长建好" % (pool, const))
    for banned in (r"\bforeach\b", r"=>", r"\bdelegate\b", r"\bSystem\.Linq\b", r"\.ToArray\(", r"\.ToList\(", r"\bstring\.Format\b",
                   r"\$\"", r"\bstring\.Concat\b", r"\.Contains\("):
        if re.search(banned, abil):
            errors.append("C BestiaryEcologyAbilities.cs 出现 %s：每秒 / 每帧稳态不分配" % banned)
    allowed_lines = (
        "var pool = new T[size];",
        "for (int i = 0; i < size; i++) pool[i] = new T();",
        "var result = new BestiaryAbility[families.Count];",
        "if (m.BoostRecords == null) m.BoostRecords = new List<BossRushStatModifierRecord>(4);",
        "internal readonly List<BossRushStatModifierRecord> Records = new List<BossRushStatModifierRecord>(2);",
        "private readonly int[] abilityUses = new int[(int)BestiaryAbilityKind.Spill + 1];",
    )
    for m in re.finditer(r"\bnew\s+([\w.]+)", abil):
        line = abil[abil.rfind("\n", 0, m.start()) + 1:abil.find("\n", m.end())].strip()
        if m.group(1) in ("Vector3", "BestiaryMight", "BestiaryTriggerInput", "DamageInfo", "ElementFactor"):
            continue
        if line in allowed_lines or re.match(r"private readonly \w+\[\] \w+ = NewPool<", line):
            continue
        errors.append("C BestiaryEcologyAbilities.cs 多了一处分配: " + line[:120])
    if "BestiaryAbilityKind.Spill + 1" in abil and not re.search(r"Spill,\s*\}", rules):
        errors.append("C abilityUses 按 BestiaryAbilityKind 最后一项 Spill 定长：Spill 必须是枚举最后一项")

    # ---------------- D. 公平与范围 ----------------
    tick_ability = compact(method_body(abil, "private bool TickAbility("))
    if "bool near = hasPlayer && HorizontalD2(pos, at) <= BestiaryAbilityRules.ActiveRadius * BestiaryAbilityRules.ActiveRadius;" not in tick_ability \
            or "if (!near) return false;" not in tick_ability:
        errors.append("D 只有离玩家 ActiveRadius 内的成员放招")
    if len(re.findall(r"BestiaryAbilityRules\.(?:DamageFor|DamageToPlayer)\(", abil)) != 2 or \
            "float damage = isPlayer ? BestiaryAbilityRules.DamageToPlayer(a, tier, might) : BestiaryAbilityRules.DamageFor(a, h.MaxHealth, tier, might.Family, false);" \
            not in compact(method_body(abil, "private bool HitOne(")):
        errors.append("D 伤害只在 HitOne 里算一次：玩家按固定伤害（DamageToPlayer）、怪按生命上限比例（DamageFor）")
    hit_one = compact(method_body(abil, "private bool HitOne("))
    in_order(hit_one, ["if (h == null || h.IsDead) return false;", "if (dodgeable && victim.Dashing) return false;",
                       "if (damage > 0f) Hurt(h, victim, damage, isPlayer, a, source, from);",
                       "if (a.Slow > 0f) ApplySlow(victim, a.Slow, now + a.SlowSeconds, now);"], "D HitOne（翻滚躲得过、伤害、减速）", errors)
    hurt = compact(method_body(abil, "private static void Hurt("))
    in_order(hurt, ["info.damageValue = damage;", "info.ignoreArmor = !armored;", "info.isFromBuffOrEffect = true;",
                    "if (ReceiverDamageScaling.IsArmed) ReceiverDamageScaling.Apply(victim.mainDamageReceiver, ref info);",
                    "if (Teammate(victim)) { DamageReceiver body = victim.mainDamageReceiver; if (body != null) body.Hurt(info); return; }", "h.Hurt(info);"],
              "D Hurt（打玩家吃护甲、标成效果伤害、共用防护减伤；联机队友经受击体转给本人，其余一次官方 Health.Hurt）", errors)
    if len(re.findall(r"\bReceiverDamageScaling\.Apply\(", abil)) != 1:
        errors.append("D 主动招式只在官方 Health.Hurt 之前结算一次减伤")
    # 2026-12-25 联机：队友在房主这头是代理角色，直进它的 Health 会被联机模组吞掉，所以 Hurt 里多一处经受击体的；别处仍不许调。
    if len(re.findall(r"\.damageValue\s*=(?!=)", abil)) != 1 or len(re.findall(r"\.Hurt\(", abil)) != 2 \
            or len(re.findall(r"\.Hurt\(", method_body(abil, "private static void Hurt("))) != 2:
        errors.append("D 招式文件只许在 Hurt 里写一次 damageValue、调官方 Hurt（本机直进 Health 一处、联机队友经受击体一处）")
    in_order(hit_one, ["bool mate = Teammate(victim);", "bool local = isPlayer && !mate;", "isPlayer = isPlayer || mate;",
                       "float damage = isPlayer ? BestiaryAbilityRules.DamageToPlayer(a, tier, might)",
                       "if (local && damage > 0f) PlayerHitFeel("],
             "D HitOne（联机队友按打玩家的口径算；受击手感只给本机主角）", errors)
    teammate = compact(method_body(abil, "private static bool Teammate("))
    if "return BossRushCoop.IsHost && c != null && !c.IsMainCharacter && BossRushCoop.IsPlayer(c);" not in teammate:
        errors.append("D Teammate 只认联机房主眼里别的玩家的代理角色（单机恒为假）")
    hittable = compact(method_body(abil, "private static bool Hittable("))
    if "if (h == null || h.IsDead || !Team.IsEnemy(team, c.Team)) return false;" not in hittable or "Mathf.Abs(at.y - center.y) <= VerticalReach" not in hittable:
        errors.append("D Hittable 按官方 Team.IsEnemy 判敌我、不隔层打")
    hit_area = compact(method_body(abil, "private int HitArea("))
    in_order(hit_area, ["CharacterMainControl p = player;", "for (int i = 0; i < members.Count; i++)",
                        "if (o == null || o.Down || o.Dormant) continue;", "ReferenceEquals(c, source)"],
             "D HitArea（只打 Tick 交来的玩家与登记成员、伏击潜伏中的不挨打、不打自己）", errors)
    hit_sites = sorted(set(callers(abil, "HitArea", sigs) + callers(abil, "HitOne", sigs)))
    expect_sites = sorted(["private void ResolveCast(", "private void FrameAreas(", "private void FrameRush(", "private bool Alarm(", "private int HitArea(",
                           "private int HitTeammates("])
    if hit_sites != expect_sites:
        errors.append("D 结算只在 ResolveCast、区域结算、冲撞贴身与警报减速四处（外加 HitArea 自己和它在联机房主上补的 HitTeammates），实际 %s" % hit_sites)
    # 2026-12-25 联机：圈里的队友只由 HitArea 在房主上补结算一次，跳过已经算过的那一位、施放者和巢穴主锁定的目标。
    if callers(abil, "HitTeammates", sigs) != ["private int HitArea("] \
            or "if (teammates && BossRushCoop.IsHost) hits += HitTeammates(a, team, source, might, center, r2, dodgeable, now, lairVictim);" not in hit_area:
        errors.append("D HitTeammates 只由 HitArea 在联机房主上调一次")
    in_order(compact(method_body(abil, "private int HitTeammates(")),
             ["if (all[i].IsLocal || c == null || ReferenceEquals(c, player) || ReferenceEquals(c, source) || ReferenceEquals(c, lairVictim)",
              "if (Hittable(c, team, center, r2) && HitOne(a, c, false, source, might, center, dodgeable, now)) hits++;"],
             "D HitTeammates（不打本机、不重复打已结算的、照样过 Hittable）", errors)
    start_strike = compact(method_body(abil, "private bool StartStrike("))
    if "c.Telegraph = BestiaryFxTelegraph.Create(center, BestiaryAbilityRules.CastRadius(a), a.Style);" not in start_strike or "c.End = now + Mathf.Max(0.05f, warn);" not in start_strike:
        errors.append("D 落招一律先建地面预警、到 now + warn 才结算")
    cast_lob = compact(method_body(abil, "private bool CastLob("))
    if "c.Telegraph = BestiaryFxTelegraph.Create(c.To, a.Radius, a.Style);" not in cast_lob or "BestiaryAbilityRules.LobFlight(" not in cast_lob \
            or "BestiaryAbilityRules.LeadPoint(" not in cast_lob:
        errors.append("D 抛物按 LeadPoint 定落点、LobFlight 定飞行时间，落点先画预警")

    # ---------------- E. 还原 ----------------
    slow = compact(method_body(abil, "private void ApplySlow("))
    in_order(slow, ["if (BestiaryAbilityRules.MergeSlow(s.Amount, s.Until, now, amount, until, out merged, out mergedUntil))",
                    "RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);",
                    "RuntimeStatModifierTracker.TryAdd(who, StatWalk, -merged, this, s.Records, ModifierContext);",
                    "RuntimeStatModifierTracker.TryAdd(who, StatRun, -merged, this, s.Records, ModifierContext);", "s.Until = mergedUntil;"],
             "E ApplySlow（合并、比例变了先摘再挂）", errors)
    if "if (s.Who == null || now >= s.Until) { ClearSlow(s); continue; }" not in compact(method_body(abil, "private int FrameSlows(")):
        errors.append("E FrameSlows：到点或人没了就摘掉减速")
    if "RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);" not in compact(method_body(abil, "private static void ClearSlow(")):
        errors.append("E ClearSlow 摘掉官方修饰")
    end_boost = compact(method_body(abil, "private static void EndBoost("))
    if end_boost != "if (!m.Boosted) return; m.Boosted = false; m.BoostSpeed = 0f; m.BoostPower = 0f; RuntimeStatModifierTracker.RemoveAll(m.BoostRecords, ModifierContext);":
        errors.append("E EndBoost 幂等地摘掉成员的加成，实际: " + end_boost)
    tracker_adds = len(re.findall(r"RuntimeStatModifierTracker\.TryAdd\(", abil))
    if tracker_adds != 6:
        errors.append("E 官方修饰只在 ApplySlow（2）与 ApplyBoost（4）里挂，实际 %d 处" % tracker_adds)
    reg = [(n, len(re.findall(r"ReceiverDamageScaling\.Register\(", s))) for n, s in sources.items() if "ReceiverDamageScaling.Register(" in s]
    if reg != [("BestiaryEcologyAbilityEffects.cs", 1)] or "ReceiverDamageScaling.Register(r, m.GuardScaler); m.GuardReceiver = r;" not in compact(method_body(abil, "internal static void RegisterGuard(")):
        errors.append("E 减伤只在 RegisterGuard 里登记一处、记下受击体，实际 %s" % reg)
    unreg = sorted((n, len(re.findall(r"ReceiverDamageScaling\.Unregister\(", s))) for n, s in sources.items() if "ReceiverDamageScaling.Unregister(" in s)
    if unreg != [("BestiaryEcologyAbilityEffects.cs", 1), ("BestiaryMember.cs", 1)]:
        errors.append("E 减伤只在 UnregisterGuard 与 BestiaryMember.OnDestroy 撤销，实际 %s" % unreg)
    if compact(method_body(abil, "private static void UnregisterGuard(")) != \
            "DamageReceiver r = m.GuardReceiver; m.GuardReceiver = null; if (!ReferenceEquals(r, null)) ReceiverDamageScaling.Unregister(r);":
        errors.append("E UnregisterGuard 先取出并清字段（幂等）")
    if "return owner != null ? owner.GuardMultiplier(this, info) : 1f;" not in compact(member) and \
            not re.search(r"Ecology\s*;\s*return\s+\w+\s*!=\s*null\s*\?\s*\w+\.GuardMultiplier\(this, info\)\s*:\s*1f;", compact(member)):
        errors.append("E BestiaryMember 的减伤倍率判空后转给登记它的习性层，没有就是 1")
    release = compact(method_body(abil, "private void AbilityRelease("))
    in_order(release, ["CancelCast(c);", "DropAura(m, 0.5f);", "Unsink(m);", "m.Dormant = false;", "EndBoost(m);", "UnregisterGuard(m);",
                       "m.ShieldFx = null;"], "E AbilityRelease（预警、光环、模型、加成、减伤、护盾）", errors)
    dispose = compact(method_body(abil, "private void AbilityDispose("))
    in_order(dispose, ["if (casts[i].Live) CancelCast(casts[i]);", "if (areas[i].Live) RetireArea(areas[i], 0.3f);",
                       "if (!ReferenceEquals(slows[i].Who, null)) ClearSlow(slows[i]);", "try { AbilityRelease(m, false); }",
                       "liveCasts = liveAreas = liveSlows = 0;", "frameMembers = false;", "UnwatchPlayer();"],
             "E AbilityDispose（预警、区域、减速、逐个成员、计数、退订）", errors)

    # ---------------- F. 伏击不碰官方显隐 ----------------
    for name in ("BestiaryEcologyAbilities.cs", "BestiaryEcologyAbilityEffects.cs", "BestiaryEcology.cs", "BestiaryMember.cs"):
        src = sources[name]
        for banned in (r"\.SetActive\(", r"\.Hide\(", r"\.Show\(", r"\.enabled\s*=(?!=)", r"\bRenderer\b"):
            if re.search(banned, src):
                errors.append("F %s 出现 %s：伏击只沉模型根，不碰官方显隐（雾里的 DuckovHider 会把它显出来）" % (name, banned))
    local_writes = re.findall(r"(\w+)\.localPosition\s*=(?!=)\s*([^;]+);", abil)
    # 2026-12-02 闪现前隐身（BlinkOrVanish / FrameVanish）同伏击沉模型根，多两处。
    if sorted(set(r for r, _ in local_writes)) != ["model"] or len(local_writes) != 6:
        errors.append("F 只许改成员模型根（model）的 localPosition：潜伏两处、隐身两处、升起一处、还原一处，实际 %s" % local_writes)
    if "if (model != null) model.localPosition = Vector3.zero;" not in compact(method_body(abil, "private static void Unsink(")):
        errors.append("F Unsink 把模型根升回官方原位 Vector3.zero")
    if "Transform model = c.characterModel.transform;" not in compact(method_body(abil, "private void StartAmbush(")):
        errors.append("F 伏击沉的是成员自己的官方 characterModel")
    set_pos = [(n, len(re.findall(r"\.SetPosition\(", s))) for n, s in sources.items()
               if re.search(r"(?<!Lob)(?<!Fx)\.SetPosition\(", s) and n not in fx_names]
    mounts = sources.get("BestiaryMounts.cs", "")
    if set_pos != [("BestiaryEcologyAbilities.cs", len(re.findall(r"\.SetPosition\(", sources["BestiaryEcologyAbilities.cs"]))),
                   ("BestiaryMounts.cs", 1)] or \
            len(re.findall(r"m\.Character\.SetPosition\(", abil)) != 1 or \
            "m.Character.SetPosition(to);" not in compact(method_body(abil, "private bool Blink(")) or \
            "rider.SetPosition(resolved); rider.movementControl.MovementEnabled = true;" not in \
            compact(method_body(mounts, "internal static void Alight(CharacterMainControl rider, Vector3 steedAt)")):
        errors.append("F 挪角色只有两处：Blink 里的 m.Character.SetPosition(to)、骑手下坐骑 BestiaryMounts.Alight 里的 rider.SetPosition(resolved)，实际 %s"
                      % set_pos)

    # ---------------- G. 表现与玩法分开 ----------------
    for name, src in sources.items():
        if name not in fx_names:
            continue
        for banned in (r"\.Hurt\(", r"\bDamageInfo\b", r"\bAddBuff\(", r"\bReceiverDamageScaling\b",
                       r"\bAICharacterController\b", r"\bRuntimeStatModifierTracker\b", r"\bCharacterMainControl\b", r"\bHealth\b",
                       r"\bFindObjectsOfType\b", r"\bFindObjectOfType\b", r"\bGameObject\.Find", r"\bResources\.Load\b"):
            if re.search(banned, src):
                errors.append("G %s 出现 %s：表现层不碰玩法、不做运行时查找" % (name, banned))

    # ---------------- H. F3 读数 ----------------
    raw_abil = raw["BestiaryEcologyAbilityEffects.cs"]
    dev_at = raw_abil.find("#if BOSSRUSH_DEV")
    if dev_at < 0 or raw_abil.find("private int DevAbilityKinds(out int uses)") < dev_at:
        errors.append("H DevAbilityKinds 只在 #if BOSSRUSH_DEV 里")
    raw_eco = compact(raw["BestiaryEcology.cs"])
    dev = raw_eco[raw_eco.find("#if BOSSRUSH_DEV"):]
    if "s.AbilityKinds = DevAbilityKinds(out abilityUsesTotal);" not in dev or "s.AbilityUses = abilityUsesTotal;" not in dev:
        errors.append("H DevObserve（#if BOSSRUSH_DEV 内）填 AbilityKinds / AbilityUses")
    used = compact(method_body(abil, "private void Used("))
    if "abilityUses[(int)a.Kind]++;" not in used:
        errors.append("H Used 按招式类别计数")

    # ---------------- I. 每张图的招式类别（天空岛单列） ----------------
    kind_of = dict(re.findall(r'Id = "(\w+)"[^\n]*?Kind = BestiaryAbilityKind\.(\w+)', raw["BestiaryAbilityRules.cs"]))
    if len(kind_of) < 60:
        errors.append("I 没能从 BestiaryAbilityRules.Catalog 解析出招式类别（%d 条）" % len(kind_of))
    if 'internal const string HauntOnlyBiome = "%s";' % SINGLE_RULE_BIOME not in sources["BestiaryCatalog.cs"]:
        errors.append("I 单列规则的群系要和 BestiaryCatalog.HauntOnlyBiome 一致")
    table = json.loads((ROOT / "Assets" / "Data" / "Bestiary.json").read_text(encoding="utf-8-sig"))
    for b in table.get("biomes", []):
        if "ambient" not in b:
            continue
        fams = [f for f in table.get("families", []) if f.get("biome") == b["id"]]
        kinds = {kind_of.get(f.get("ability")) for f in fams}
        commons = [kind_of.get(f.get("ability")) for f in fams if f.get("slot") == "common"]
        if len(kinds) < 5:
            errors.append("I 群系 %s 只有 %d 类招式（至少 5 类）" % (b["id"], len(kinds)))
        if b["id"] == SINGLE_RULE_BIOME:
            if len(commons) != 1:
                errors.append("I 天空岛单列：只有一种普通家族，实际 %d 种" % len(commons))
        elif len(commons) < 3 or len(set(commons)) != len(commons):
            errors.append("I 群系 %s 的普通家族要至少 3 种、招式类别互不相同：%s" % (b["id"], commons))

    return report(errors)


def report(errors):
    if errors:
        print("FAIL: BestiaryAbilityGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryAbilityGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
