"""BestiaryFxManifestGuard: 百兽志特效登记表与特效库的结构不变式（2026-12-01 F 包搬库，计划 6.13 / 6.14）。

登记表 Assets/Data/BestiaryFxManifest.json，特效库 Bestiary/Fx/。核：

1. 色板与预算钉成计划 6.13 的值：12 种色名；杂兵一招 60、头目一招 200、同屏 600 颗、灯 2 盏、地面区域 6 个、单帧 2 毫秒。
2. styles 与 BestiaryFxStyle 枚举逐项同序；每种风格要么写色板里的主色，要么写 issue（不在色板里的原因与处理），二选一。
3. fx（库里已有的特效）：id 唯一；owner 是计划 13.2 的包名；状态 review / passed；档位 minion / boss，峰值粒子不超过本档预算，
   灯不超过 2；形质光声四层、起承收三段都有键；声音键都在特效库源码里以 BossRushInkSkin.<键> 出现；
   code 指向库里真实的入口（BestiaryAbilityFx.<方法> 或 BestiaryFx<类>），而且库里每个一次性入口、每个持续对象类都登记了一条。
   一次性入口 = Bestiary/Fx/ 下所有 BestiaryFx*Shots.cs（BestiaryFxOneShots.cs 与各类别拆出去的 BestiaryFxGaitShots.cs 等）里的
   internal static void 方法与按坐标播放并返回 bool 回执的入口。按字符串 id 选择其它演出的 bool 分派方法不单独登记。
   review 必须写 todo（还差什么）；passed 必须四层都不写「无」、有声音键、起承收都是秒数、todo 清空，
   且用到它的招式的风格都有色板主色（带 issue 的风格不能出现在 passed 里）。
4. kinds：BestiaryAbilityKind 除 None 外每种都有，外加 Lob+Field；列的特效都在 fx 里。
5. abilities：和 Bestiary/BestiaryAbilityRules.cs 的 Catalog 逐条对上（id 集合、类型〔落地变区域的抛物记 Lob+Field〕、风格）。
6. planned（还没做的）：每种走法（步兵除外）、每条被动词条、BestiaryLocalization 里每个 Event 键、三只 Boss 的登场、岚染贴身，
   以及数据表里 slot 为 lair 的每个家族（巢穴主）各有一条；不许有指向代码里已不存在的走法 / 词条 / 事件的条目；id 在整张表里唯一。
   做好了的挪进 fx 并带上原来的 for（2026-12-01 起：P11 拟态现形 gait:mimic、吸附遮视野 affix:latch；PC2 岚潮外溢 surge_sky、岚染贴身 storm_taint_body），
   fx 的 for 与 planned 一起算覆盖；同一个 for 在 fx 与 planned 合起来只许出现一次。
7. hitFeel：6.14「哪里要」那张表的 16 个场合齐全；档位在表的取值里；手段是表里的九种之一且不空；
   轻档不许有顿帧、震屏、击退硬直、地面留痕；怪打怪只有命中粒子。
   状态是 planned / review / passed；review / passed 的场合在 Bestiary/ 与 Integration/Bestiary/ 源码（去注释）里真有调用：
   BestiaryHitScene.<场合> 出现过（页签点亮这一类认 BestiaryHitFeel.PlayUi( 在 BestiaryHitFeel.cs 以外出现过），
   免得登记成「做好了」而游戏里一次都不演（2026-12-01 特效复审轮收尾，16 个场合全部接上）。
8. 源码扫描（Bestiary/ 与 Integration/Bestiary/ 全部 .cs，去注释与禁用区块）：没有 Color.red / blue / green / cyan / magenta / yellow
   这类纯色常量；不引用官方默认粒子材质（Default-Particle*）；缓动不用回弹 / 弹跳 / 弹性曲线；不写 Time.timeScale；
   特效库里不 new Material（材质取 BossRushFxKit 共享工厂）。
9. 库外不现画：Bestiary/Fx/ 以外不 AddComponent 粒子 / 线 / 灯 / 精灵，不直接调 BossRushFxKit、ArenaTrialsFx、CameraShaker（计划 6.13「各包只调库」）。
10. 全自动的特效预算表（2026-12-01 PC2；特效复审轮起各包各写一张）：DebugAndTools/F3GameplayValidationAutotestBestiary*.cs 里每条
   new Bestiary<包>FxBudget("<id>", 粒子, 灯) 都是 fx 里的特效，粒子与灯数和登记表同数（游戏里按它判「不超过登记表」）；
   同一个 id 只在一张表里出现；PC2 那张必须还在。
11. 手绘特效图集（2026-12-01 特效复审轮）：Bestiary/Fx/BestiaryFxAtlas.cs 的名字表与 BestiaryFxTex 枚举同数同序（枚举按名字转大驼峰）；
   每个名字在 tools/production_icon_manifest.json 的 icons 里有 Assets/ui/BestiaryFx/bestiary_fx_<名>.png 一行，
   清单里这个目录下也没有名字表外的图（多了说明画师交了图代码没接，少了游戏里那个特效不画）。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source, strip_comments

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"
FX_DIR = DIR / "Fx"
MANIFEST = ROOT / "Assets" / "Data" / "BestiaryFxManifest.json"
DATA = ROOT / "Assets" / "Data" / "Bestiary.json"
RULES = DIR / "BestiaryAbilityRules.cs"
MECH = DIR / "BestiaryMechanicRules.cs"
LOC = ROOT / "Localization" / "BestiaryLocalization.cs"
ONESHOTS = FX_DIR / "BestiaryFxOneShots.cs"
OUTSIDE_EXTRA = ROOT / "Integration" / "Bestiary"
ATLAS = FX_DIR / "BestiaryFxAtlas.cs"
ICON_MANIFEST = ROOT / "tools" / "production_icon_manifest.json"
ATLAS_DIR = "Assets/ui/BestiaryFx/"
AUTOTEST_PC2 = ROOT / "DebugAndTools" / "F3GameplayValidationAutotestBestiaryPC2.cs"
HITFEEL = DIR / "BestiaryHitFeel.cs"
HITFEEL_SRC = strip_comments(HITFEEL.read_text(encoding="utf-8-sig")) if HITFEEL.exists() else ""

PALETTE = ["暖灰", "墨", "宣纸米", "暖琥珀", "余烬金", "朱砂", "金白", "月白", "青灰", "苔绿", "鎏金", "压暗朱砂"]
BUDGET = {"minionParticles": 60, "bossParticles": 200, "screenParticles": 600, "screenLights": 2, "groundFields": 6, "frameMs": 2.0}
PACKAGES = {"P0", "P1", "P2", "P3", "P4", "P5", "P6", "P7", "P8", "P9", "P10", "P11", "F", "T", "A", "Z"}
TIERS = {"minion": "minionParticles", "boss": "bossParticles"}
LAYERS = ["形", "质", "光", "声"]
PHASES = ["起", "承", "收"]
BOSS_ENTRANCES = {"boss:dragon_descendant", "boss:dragon_king", "boss:phantom_witch"}
HIT_IDS = {
    "player_hits_minion", "headshot_kill", "break_interrupt", "kill_elite_rare", "kill_lair_boss", "split_explode_death",
    "minion_hits_player", "heavy_hits_player", "status_on_player", "biome_weapons", "melee_pitchfork", "consumable_effect",
    "signature_moves", "world_nodes", "codex_stamp", "monster_vs_monster",
}
HIT_TIERS = {"轻", "中", "重", "轻到中", "开火轻，命中轻，击杀中", "界面", "仅粒子"}
HIT_MEANS = {"受击闪", "受击抖动", "命中粒子", "局部顿帧", "击退与硬直", "震屏", "声音", "地面留痕", "伤害数字"}
LIGHT_FORBIDDEN = {"局部顿帧", "震屏", "击退与硬直", "地面留痕"}


def is_num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


def main():
    errors = []
    err = errors.append

    try:
        man = json.loads(MANIFEST.read_text(encoding="utf-8"))
    except Exception as e:  # noqa: BLE001
        print("BestiaryFxManifestGuard: FAIL - 读不了登记表 %s：%s" % (MANIFEST.relative_to(ROOT), e))
        return 1

    # 1. 色板与预算
    if man.get("schemaVersion") != 1:
        err("schemaVersion 应为 1")
    if man.get("palette") != PALETTE:
        err("palette 应钉成计划 6.13 的 12 种色名 %s" % PALETTE)
    if man.get("budget") != BUDGET:
        err("budget 应钉成计划 6.13 的预算 %s" % BUDGET)
    palette = set(PALETTE)

    rules = clean_source(RULES.read_text(encoding="utf-8-sig"))

    # 2. 风格主色
    m = re.search(r"enum\s+BestiaryFxStyle\s*\{([^}]*)\}", rules)
    enum_styles = [s.strip() for s in m.group(1).split(",") if s.strip()] if m else []
    styles = man.get("styles") or {}
    if list(styles) != enum_styles:
        err("styles 应与 BestiaryFxStyle 枚举逐项同序：%s，实际 %s" % (enum_styles, list(styles)))
    issue_styles = set()
    for name, s in styles.items():
        color, issue = s.get("color"), s.get("issue")
        if (color is None) == (issue is None):
            err("风格 %s 要么写 color 要么写 issue，二选一" % name)
        elif color is not None and color not in palette:
            err("风格 %s 的主色「%s」不在色板里；不在色板里就写 issue" % (name, color))
        elif issue is not None:
            if not isinstance(issue, str) or not issue.strip():
                err("风格 %s 的 issue 不能为空" % name)
            issue_styles.add(name)

    # 特效库源码
    fx_paths = sorted(FX_DIR.glob("*.cs"))
    fx_src = {p.name: clean_source(p.read_text(encoding="utf-8-sig")) for p in fx_paths}
    fx_all = "\n".join(fx_src.values())
    shot_files = sorted(n for n in fx_src if re.fullmatch(r"BestiaryFx\w*Shots\.cs", n))
    if ONESHOTS.name not in shot_files:
        err("找不到 %s（一次性入口的主文件）" % ONESHOTS.relative_to(ROOT).as_posix())
    lib_methods = set()
    for n in shot_files:
        for returns, m_name, first_type in re.findall(r"internal\s+static\s+(void|bool)\s+(\w+)\s*\(\s*(\w*)", fx_src[n]):
            if returns == "bool" and first_type == "string":
                continue
            if m_name in lib_methods:
                err("一次性入口 %s 在 %s 里又定义了一次（各类别文件不许重名）" % (m_name, n))
            lib_methods.add(m_name)
    lib_classes = set(re.findall(r"class\s+(BestiaryFx\w+)\s*:\s*MonoBehaviour", fx_all))
    if not lib_methods or not lib_classes:
        err("没在特效库里认出一次性入口或持续对象类（%s / %s）" % (sorted(lib_methods), sorted(lib_classes)))

    # 3. fx
    fx = man.get("fx") or []
    fx_ids = [e.get("id") for e in fx]
    if len(set(fx_ids)) != len(fx_ids):
        err("fx 的 id 有重复")
    fx_by_id = {e.get("id"): e for e in fx}
    registered = set()
    for e in fx:
        fid = e.get("id")
        tag = "特效 %s" % fid
        if e.get("owner") not in PACKAGES:
            err("%s 的 owner 不是计划 13.2 的包名" % tag)
        status = e.get("status")
        if status not in ("review", "passed"):
            err("%s 的状态应为 review / passed（还没做的放 planned）" % tag)
        tier = e.get("tier")
        if tier not in TIERS:
            err("%s 的档位应为 minion / boss" % tag)
        else:
            p = e.get("particles")
            if not isinstance(p, int) or p < 0 or p > BUDGET[TIERS[tier]]:
                err("%s 的峰值粒子 %r 超出 %s 档预算 %d" % (tag, p, tier, BUDGET[TIERS[tier]]))
        lights = e.get("lights")
        if not isinstance(lights, int) or lights < 0 or lights > BUDGET["screenLights"]:
            err("%s 的灯数 %r 不在 0–%d" % (tag, lights, BUDGET["screenLights"]))
        layers = e.get("layers") or {}
        phases = e.get("phases") or {}
        if list(layers) != LAYERS:
            err("%s 要有形质光声四层（按序）" % tag)
        if list(phases) != PHASES:
            err("%s 要有起承收三段（按序）" % tag)
        sounds = e.get("sound")
        if not isinstance(sounds, list):
            err("%s 的 sound 应为声音键列表" % tag)
            sounds = []
        for k in sounds:
            if k.endswith(".wav"):
                # 真实录音：登记的是 Assets/Sounds 下的相对路径，源码里要真的放它；资源目录在时文件也要在（公开仓库不带资源）。
                if '"%s"' % k not in fx_all:
                    err("%s 的录音 %s 没在特效库源码里出现" % (tag, k))
                elif (ROOT / "Assets" / "Sounds" / k.split("/")[0]).is_dir() and not (ROOT / "Assets" / "Sounds" / k).is_file():
                    err("%s 的录音 %s 不在 Assets/Sounds 下" % (tag, k))
            elif "/" in k:
                # 官方音效：登记的是 FMOD 事件名（不带 event:/），源码里要真的放它。
                if '"%s"' % k not in fx_all:
                    err("%s 的官方音效 %s 没在特效库源码里出现" % (tag, k))
            elif not re.search(r"BossRushInkSkin\.%s\b" % re.escape(k), fx_all):
                err("%s 的声音键 %s 没在特效库源码里出现" % (tag, k))
        code = e.get("code") or ""
        mm = re.fullmatch(r"BestiaryAbilityFx\.(\w+)", code)
        if mm:
            if mm.group(1) not in lib_methods:
                err("%s 的入口 %s 不在 Bestiary/Fx/BestiaryFx*Shots.cs 的一次性入口里" % (tag, code))
        elif code not in lib_classes:
            err("%s 的入口 %s 不是特效库里的持续对象类" % (tag, code))
        if code in registered:
            err("%s 的入口 %s 登记了两次" % (tag, code))
        registered.add(code)
        todo = e.get("todo")
        if status == "review" and (not isinstance(todo, list) or not todo):
            err("%s 是 review，要写 todo（还差什么）" % tag)
        if status == "passed":
            if todo:
                err("%s 是 passed，todo 要清空" % tag)
            if any(not isinstance(layers.get(k), str) or not layers.get(k).strip() or layers.get(k).strip().startswith("无") for k in LAYERS):
                err("%s 是 passed，形质光声四层都要有实物（不能写「无」）" % tag)
            if not sounds:
                err("%s 是 passed，要有声音键" % tag)
            if any(not is_num(phases.get(k)) or phases.get(k) < 0 for k in PHASES) or not (is_num(phases.get("收")) and phases.get("收") > 0):
                err("%s 是 passed，起承收要写秒数（收尾大于 0）" % tag)
    want = {"BestiaryAbilityFx." + n for n in lib_methods} | lib_classes
    if want - registered:
        err("特效库里这些入口没登记：%s" % sorted(want - registered))

    # 4. kinds
    km = re.search(r"enum\s+BestiaryAbilityKind\s*\{([^}]*)\}", rules)
    kinds_enum = [re.sub(r"=.*", "", k).strip() for k in km.group(1).split(",")] if km else []
    kinds_enum = [k for k in kinds_enum if k and k != "None"]
    kinds = man.get("kinds") or {}
    if set(kinds) != set(kinds_enum) | {"Lob+Field"}:
        err("kinds 应正好是 BestiaryAbilityKind（除 None）加 Lob+Field：缺 %s，多 %s" % (
            sorted(set(kinds_enum) | {"Lob+Field"} - set(kinds)), sorted(set(kinds) - set(kinds_enum) - {"Lob+Field"})))
    for k, ids in kinds.items():
        if not ids or any(i not in fx_by_id for i in ids):
            err("kinds.%s 列的特效要非空且都在 fx 里：%s" % (k, ids))

    # 5. abilities
    code_abilities = {}
    for am in re.finditer(r"new\s+BestiaryAbility\s*\{(.*?)\}", rules, re.S):
        body = am.group(1)
        aid = re.search(r'Id\s*=\s*"([a-z_]+)"', body)
        kind = re.search(r"Kind\s*=\s*BestiaryAbilityKind\.(\w+)", body)
        style = re.search(r"Style\s*=\s*BestiaryFxStyle\.(\w+)", body)
        then = re.search(r"Then\s*=\s*BestiaryLobThen\.(\w+)", body)
        if not (aid and kind and style):
            err("Catalog 里有一条招式认不出 id / Kind / Style")
            continue
        k = kind.group(1) + ("+Field" if kind.group(1) == "Lob" and then and then.group(1) == "Field" else "")
        code_abilities[aid.group(1)] = (k, style.group(1))
    man_abilities = man.get("abilities") or {}
    if set(code_abilities) != set(man_abilities):
        err("abilities 应与招式表一一对应：缺 %s，多 %s" % (
            sorted(set(code_abilities) - set(man_abilities)), sorted(set(man_abilities) - set(code_abilities))))
    ability_styles_by_fx = {}
    for aid, (k, s) in code_abilities.items():
        e = man_abilities.get(aid)
        if e is None:
            continue
        if e.get("kind") != k or e.get("style") != s:
            err("招式 %s 在登记表里是 %s / %s，代码里是 %s / %s" % (aid, e.get("kind"), e.get("style"), k, s))
        for fid in kinds.get(k, []):
            ability_styles_by_fx.setdefault(fid, set()).add(s)
    for fid, e in fx_by_id.items():
        if e.get("status") == "passed":
            bad = sorted(ability_styles_by_fx.get(fid, set()) & issue_styles)
            if bad:
                err("特效 %s 标了 passed，但用到它的招式风格 %s 主色还不在色板里" % (fid, bad))

    # 6. planned
    planned = man.get("planned") or []
    all_ids = fx_ids + [e.get("id") for e in planned]
    if len(set(all_ids)) != len(all_ids):
        err("fx 与 planned 的 id 在整张表里要唯一")
    targets = {}
    for e in fx:
        t = e.get("for")
        if t is None:
            continue
        if not isinstance(t, str) or ":" not in t:
            err("特效 %s 的 for 要写成「类别:对象」" % e.get("id"))
            continue
        if t in targets:
            err("特效 %s 与 %s 指向同一个 %s" % (e.get("id"), targets[t], t))
        targets[t] = e.get("id")
    for e in planned:
        tag = "待做特效 %s" % e.get("id")
        if e.get("status") != "planned":
            err("%s 的状态应为 planned（做好后挪进 fx）" % tag)
        if e.get("owner") not in PACKAGES:
            err("%s 的 owner 不是计划 13.2 的包名" % tag)
        if e.get("tier") not in TIERS:
            err("%s 的档位应为 minion / boss" % tag)
        if not isinstance(e.get("what"), str) or not e.get("what").strip():
            err("%s 要写一句看到什么" % tag)
        t = e.get("for")
        if t in targets:
            err("%s 与 %s 指向同一个 %s" % (tag, targets[t], t))
        targets[t] = e.get("id")
    mech = clean_source(MECH.read_text(encoding="utf-8-sig"))
    gaits = re.findall(r'new\s+BestiaryGait\s*\{\s*Id\s*=\s*"([a-z_]+)"', mech)
    affixes = re.findall(r'new\s+BestiaryAffix\s*\{\s*Id\s*=\s*"([a-z_]+)"', mech)
    loc = clean_source(LOC.read_text(encoding="utf-8-sig"))
    events = re.findall(r"internal\s+const\s+string\s+(Event\w+)\s*=", loc)
    if not gaits or not affixes or not events:
        err("没从代码里认出走法 / 词条 / 事件键（%d / %d / %d）" % (len(gaits), len(affixes), len(events)))
    data = json.loads(DATA.read_text(encoding="utf-8"))
    lairs = [f["id"] for f in data.get("families", []) if f.get("slot") == "lair"]
    need = {"gait:" + g for g in gaits if g != "infantry"} | {"affix:" + a for a in affixes} | \
        {"event:" + ev for ev in events} | BOSS_ENTRANCES | {"storm:taint"} | {"lair:" + f for f in lairs}
    covered = set(targets)  # 上面已把 fx 的 for 与 planned 一起登记、查过重复（P11 与 PC2 各写过一份，合并时留一份）
    if need - covered:
        err("这些走法 / 词条 / 事件 / Boss 登场 / 巢穴主还没有特效条目：%s" % sorted(need - covered))
    stale = sorted(t for t in covered - need if t and t.split(":")[0] in ("gait", "affix", "event", "lair", "boss"))
    if stale:
        err("这些条目指向代码 / 数据表里已不存在的对象：%s" % stale)

    # 7. hitFeel
    hit = man.get("hitFeel") or []
    hit_ids = [h.get("id") for h in hit]
    if len(set(hit_ids)) != len(hit_ids) or set(hit_ids) != HIT_IDS:
        err("hitFeel 应正好是 6.14 的 16 个场合：缺 %s，多 %s" % (sorted(HIT_IDS - set(hit_ids)), sorted(set(hit_ids) - HIT_IDS)))
    for h in hit:
        tag = "打击感场合 %s" % h.get("id")
        tier, means = h.get("tier"), h.get("means")
        if tier not in HIT_TIERS:
            err("%s 的档位「%s」不在 6.14 的取值里" % (tag, tier))
        if not isinstance(means, list) or not means or any(x not in HIT_MEANS for x in means) or len(set(means)) != len(means):
            err("%s 的手段要非空、不重复、都在 6.14 的九种里：%s" % (tag, means))
            means = []
        if tier == "轻" and LIGHT_FORBIDDEN & set(means):
            err("%s 是轻档，不许有 %s" % (tag, sorted(LIGHT_FORBIDDEN & set(means))))
        if tier == "仅粒子" and means != ["命中粒子"]:
            err("%s 只给命中粒子" % tag)
        if h.get("owner") not in PACKAGES:
            err("%s 的 owner 不是计划 13.2 的包名" % tag)
        if not isinstance(h.get("scene"), str) or not h.get("scene").strip():
            err("%s 要写场合" % tag)

    # 7（续）. review / passed 的打击感场合真有调用点
    scene_names = {}
    m_enum = re.search(r"enum\s+BestiaryHitScene\s*\{([^}]*)\}", HITFEEL_SRC)
    if not m_enum:
        err("Bestiary/BestiaryHitFeel.cs 里找不到 enum BestiaryHitScene")
    else:
        names = [re.sub(r"\s*=.*", "", x).strip() for x in m_enum.group(1).split(",")]
        names = [x for x in names if x]
        ids = [h.get("id") for h in hit]
        if len(names) != len(ids):
            err("BestiaryHitScene 有 %d 项，登记表 hitFeel 有 %d 条" % (len(names), len(ids)))
        else:
            # 场合 id 是枚举名转蛇形（PlayerHitsMinion → player_hits_minion），顺序一致
            for name, hid in zip(names, ids):
                snake = re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()
                if snake != hid:
                    err("BestiaryHitScene.%s 与登记表 hitFeel 第 %d 条 %s 顺序或名字对不上" % (name, ids.index(hid) + 1, hid))
                scene_names[hid] = name
    callers = []
    for p in sorted(DIR.rglob("*.cs")) + (sorted(OUTSIDE_EXTRA.rglob("*.cs")) if OUTSIDE_EXTRA.exists() else []):
        callers.append((p, clean_source(p.read_text(encoding="utf-8-sig"))))
    for h in hit:
        st = h.get("status")
        if st not in ("planned", "review", "passed"):
            err("打击感场合 %s 的状态应为 planned / review / passed" % h.get("id"))
            continue
        if st == "planned":
            continue
        if h.get("id") == "codex_stamp":
            used = any("BestiaryHitFeel.PlayUi(" in src for p, src in callers if p.name != "BestiaryHitFeel.cs")
        else:
            name = scene_names.get(h.get("id"))
            used = bool(name) and any(re.search(r"\bBestiaryHitScene\." + name + r"\b", src) for p, src in callers)
        if not used:
            err("打击感场合 %s 登记为 %s，源码里却没有一处调用（BestiaryHitScene.%s）" % (h.get("id"), st, scene_names.get(h.get("id"), "?")))

    # 8 / 9. 源码扫描
    scan = sorted(DIR.rglob("*.cs")) + (sorted(OUTSIDE_EXTRA.rglob("*.cs")) if OUTSIDE_EXTRA.exists() else [])
    for p in scan:
        rel = p.relative_to(ROOT).as_posix()
        s = clean_source(p.read_text(encoding="utf-8-sig"))
        if re.search(r"\bColor\.(red|blue|green|cyan|magenta|yellow)\b", s):
            err("%s 用了纯色常量 Color.red / blue / …（6.13 不许纯红纯蓝纯紫）" % rel)
        if re.search(r"Default-Particle", s):
            err("%s 引用了官方默认粒子材质" % rel)
        if re.search(r"\b(?:Ease)?(?:In|Out|InOut)(?:Back|Bounce|Elastic)\b|\bEase\.\w*(?:Back|Bounce|Elastic)\b", s):
            err("%s 用了回弹 / 弹跳 / 弹性缓动" % rel)
        if re.search(r"\btimeScale\s*(?:[-+*/]?=)(?!=)", s):
            err("%s 写了 Time.timeScale（6.14 顿帧只停两只角色的动作）" % rel)
        in_lib = p.parent == FX_DIR
        if in_lib and re.search(r"\bnew\s+Material\s*\(", s):
            err("%s 在特效库里 new Material（材质取 BossRushFxKit 共享工厂）" % rel)
        if not in_lib:
            hits = re.findall(r"AddComponent<(?:ParticleSystem|LineRenderer|Light|SpriteRenderer)>|\b(?:BossRushFxKit|ArenaTrialsFx|CameraShaker)\.", s)
            if hits:
                err("%s 在特效库外现画（%s）；特效进 Bestiary/Fx/ 并登记" % (rel, sorted(set(hits))))

    # 10. 全自动的特效预算表（整份在 #if BOSSRUSH_DEV 里，只去注释，不去禁用区块）
    if not AUTOTEST_PC2.exists():
        err("找不到 %s（PC2 全自动的特效预算表）" % AUTOTEST_PC2.relative_to(ROOT).as_posix())
    else:
        rows = []
        seen_budget = {}
        for path in sorted(AUTOTEST_PC2.parent.glob("F3GameplayValidationAutotestBestiary*.cs")):
            found = re.findall(r'new\s+Bestiary\w*FxBudget\(\s*"(\w+)"\s*,\s*(\d+)\s*,\s*(\d+)\s*\)',
                               strip_comments(path.read_text(encoding="utf-8-sig")))
            if path == AUTOTEST_PC2 and not found:
                err("%s 里没认出 BestiaryPC2FxBudget 预算行" % AUTOTEST_PC2.name)
            for row in found:
                if row[0] in seen_budget:
                    err("全自动预算表的 %s 在 %s 与 %s 里各写了一次" % (row[0], seen_budget[row[0]], path.name))
                seen_budget[row[0]] = path.name
                rows.append(row)
        for fid, p, lights in rows:
            e = fx_by_id.get(fid)
            if e is None:
                err("全自动预算表的 %s 不在登记表 fx 里" % fid)
            elif e.get("particles") != int(p) or e.get("lights") != int(lights):
                err("全自动预算表的 %s 写 粒子 %s / 灯 %s，登记表是 %r / %r（两边同数）" % (fid, p, lights, e.get("particles"), e.get("lights")))

    # 11. 手绘特效图集与图标清单
    if not ATLAS.exists():
        err("找不到 %s（手绘特效图集入口）" % ATLAS.relative_to(ROOT).as_posix())
    else:
        atlas_src = strip_comments(ATLAS.read_text(encoding="utf-8-sig"))
        m = re.search(r"names\s*=\s*\{(.*?)\};", atlas_src, re.S)
        atlas_names = re.findall(r'"(\w+)"', m.group(1)) if m else []
        em = re.search(r"enum\s+BestiaryFxTex\s*\{(.*?)\}", atlas_src, re.S)
        members = [x for x in re.findall(r"\b([A-Z]\w*)\b(?:\s*=\s*\d+)?\s*,", em.group(1) + ",")] if em else []
        if not atlas_names or not members or members[0] != "None":
            err("BestiaryFxAtlas.cs 里没认出名字表或 BestiaryFxTex 枚举（第一项要是 None）")
        else:
            camel = ["".join(w[:1].upper() + w[1:] for w in n.split("_")) for n in atlas_names]
            if members[1:] != camel:
                err("BestiaryFxTex 枚举 %s 与名字表 %s 不同序同数" % (members[1:], atlas_names))
            try:
                icons = json.loads(ICON_MANIFEST.read_text(encoding="utf-8-sig")).get("icons", [])
            except Exception as e:
                icons = []
                err("读不了 %s：%s" % (ICON_MANIFEST.relative_to(ROOT).as_posix(), e))
            listed = {str(i.get("path", "")) for i in icons if isinstance(i, dict) and str(i.get("path", "")).startswith(ATLAS_DIR)}
            wanted = {ATLAS_DIR + "bestiary_fx_" + n + ".png" for n in atlas_names}
            for path in sorted(wanted - listed):
                err("手绘特效图 %s 没登记进 production_icon_manifest.json（游戏里那个特效不画）" % path)
            for path in sorted(listed - wanted):
                err("production_icon_manifest.json 登记了 %s，BestiaryFxAtlas 的名字表里没有（交了图代码没接）" % path)

    if errors:
        for e in errors:
            print("BestiaryFxManifestGuard: FAIL - " + e)
        return 1
    n_review = sum(1 for e in fx if e.get("status") == "review")
    print("BestiaryFxManifestGuard: PASS（库特效 %d 条，其中待复审 %d；招式 %d；待做 %d；打击感场合 %d）" % (
        len(fx), n_review, len(code_abilities), len(planned), len(hit)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
