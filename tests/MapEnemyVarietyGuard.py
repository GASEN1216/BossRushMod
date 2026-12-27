"""我们自己地图里的敌人不能长成同一个拾荒者（2026-12-24 owner「确保不要都是拾荒者啥的」）。

官方拾荒者、USEC、突击手等都是同一个胶囊鸭体，区别只在脸、羽色、帽甲和随身件；所以这里钉七件事：
  1. 四处捏脸表（潮闸镇、末班编组站、望月川头目、百兽志）只用自然的官方部件。爱心眼、花朵眼、竹管嘴、
     畸形巨喙、鲨鱼头大帽这些编号离线按官方网格拼图看过，凑近就是怪脸。
  2. 百兽志换帽子只在同一档护甲里换（BEAST_HEAD）。人最多的岗位（巡道工、检车员、押运员、突击队员、码头游荡者）至少三张不同的脸，帽盔一人一顶，
     望月川补给普通守备的头盔也轮着发；而且只在同一档护甲里换：换外观不许顺带改难度和掉落。护甲值离线读自官方 resources.assets。
  3. 望月川每位具名头目都有自己的外观：有专属衣服（MoonwatchModels.Dress）或整套行头（MoonwatchChiefLook.Kit），
     并且都有自己的脸；卫队长用官方卫队底模，除外。
  4. 末班和潮闸镇各有不是鸭子身形的岗位，用的是核过的官方身体。
  5. 敌人的特效不许靠属性块里的 _BaseMap_ST / _MainTex_ST 裁贴图或滚动花纹：URP 粒子着色器声明了却从不读，
     写了不报错也没效果（押运长封线的斜纹因此一个多月没动过）。要裁要流，写进网格的贴图坐标（BossRushGroundSheet）。
  6. 敌人招式的声音只放官方音效和真录音，不借望月川那批合成音；官方事件名必须是核过的（写错一个字母不报错，只是没声）。
  7. 新岗位的模型和第一遍特效在黑幕底下做完：官方淡完黑幕才算加载完，等到装配敌人时再做，画面刚亮就要顿一两百毫秒。
"""

import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]

HAIR, EYE, BROW, BILL = {0, 1, 2, 3, 4, 7}, {1, 2, 3, 6, 7, 9}, {0, 1, 2, 3, 4, 5, 8, 9}, {1, 2, 20, 22, 23, 27, 28}
KEEP = -1  # 百兽志里没写就是沿用官方原样
HEAD_ARMOR = {1136: 0, 42: 2.0, 43: 3.0, 44: 4.0, 59: 2.0, 104: .5, 138: .5, 1143: 1.5, 1144: 2.2, 1145: 3.2, 1146: 3.1, 1312: .8, 1313: 2.2, 1314: 3.2, 1635: .5, 1636: .5}
SAME_TIER = .35
# 百兽志戴帽子的 27 家，头上护甲照 2.8.3 钉住：换帽子只在同一档里换。2026-12-25 雪球鸭换成 1143，头上硬了两倍，那时这里只查脸。
BEAST_HEAD = {
    .5: "wh_tally_duck ta_snowball_duck ls_signalman fm_rancher ls_platform_haunt gz_lantern_duck wh_night_guard fm_night_farmer tg_lamp_fisher gz_slingshot_brat fm_paddy_duck tg_shell_picker",
    .8: "ta_frostbitten_scav ls_switchman",
    1.5: "wh_porter",
    2.0: "gz_duckling_foreman wh_tally_chief ls_track_captain gz_scav_duckling ls_rain_drifter",
    2.2: "wh_leaky_sparky ta_snow_sentry sz_eye_duck tg_sluice_boss",
    3.0: "jl_containment_captain ta_sniper_lead",
    3.2: "sz_rod_duck",
}
BEAST_SOFTER = {"wh_tally_duck", "ls_signalman"}  # 鸭舌帽 1136 不带护甲，只会变软；换不换回去在 owner 选项题里

# 望月川撞脸的 16 位各多抽几次；这张表是离线逐对比出来的，改一个就要重比。
REDRAWS = {
    "field-122": 3, "field-33": 5, "field-60_2": 5, "watch-20": 7, "watch-50": 7, "watch-51": 8,
    "turf_crest_east_2": 9, "field-144_3": 12, "watch-29": 13, "field-33_1": 16, "field-60_1": 17,
    "field-122_2": 19, "museum_1_0": 20, "turf_sw_tower_1": 21, "field-144_4": 22, "field-148_4": 22
}


def read(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def method(source, head):
    """`head` 那个方法的正文；找不到返回空串。"""
    found = re.search(re.escape(head) + r"\s*\{(.*?)\n        \}", source, re.S)
    return found.group(1) if found else ""


def check_face(errors, where, hair, eye, brow, bill):
    for part, value, allowed in (("头发", hair, HAIR), ("眼睛", eye, EYE), ("眉毛", brow, BROW), ("嘴", bill, BILL)):
        if value != KEEP and value not in allowed:
            errors.append(f"{where}: {part} {value} 不是自然部件，只能用 {sorted(allowed)}")


def looks(source):
    """`X = new Look { Hair = 0, Eye = 1, Brow = 2, Mouth = 3, ... }` -> {X: (hair, eye, brow, mouth, feather)}"""
    found = {}
    for name, body in re.findall(r"Look\s+(\w+)\s*=\s*new Look\s*\{([^}]*)\}", source):
        fields = dict(re.findall(r"(\w+)\s*=\s*(0x[0-9A-Fa-f]+|-?\d+)\b", body))
        found[name] = tuple(int(fields[k], 0) for k in ("Hair", "Eye", "Brow", "Mouth", "Feather"))
    return found


def check_crowd(errors, where, helmets, faces, least=3):
    if len(faces) < least or len(set(faces)) != len(faces):
        errors.append(f"{where}: 至少要 {least} 张不同的脸，现在是 {faces}")
    if helmets is not None:
        check_hats(errors, where, helmets)


def check_hats(errors, where, helmets, least=3):
    if len(helmets) < least:
        errors.append(f"{where}: 帽盔只有 {helmets}，至少要 {least} 顶轮着戴")
        return
    if len(set(helmets)) != len(helmets):
        errors.append(f"{where}: 帽盔有重的 {helmets}，俯视镜头先看见的就是头顶，同岗一人一顶")
    unknown = [h for h in helmets if h not in HEAD_ARMOR]
    if unknown:
        errors.append(f"{where}: 帽盔 {unknown} 没有登记护甲值，先离线读一遍再加")
        return
    values = [HEAD_ARMOR[h] for h in helmets]
    if max(values) - min(values) > SAME_TIER:
        errors.append(f"{where}: 帽盔护甲 {dict(zip(helmets, values))} 不在同一档，换外观不能顺带改难度")


ENEMY_FX = ("Common/Effects", "Bestiary", "LastShiftYard", "Tidegate", "Moonwatch", "WavesArena/Trials")


# 敌人招式放的官方音效（FMOD 事件名，不带 event:/），2026-12-25 从游戏自带的事件表逐条核过。
CUES = {"Char/Footstep/dash", "Char/swim_begin", "SFX/Actions/campfire_ignite", "SFX/Combat/Bullet/fractured", "SFX/Combat/Explosive/StoneFall",
        "SFX/Combat/Explosive/explode_elec", "SFX/Combat/Explosive/explode_snow", "SFX/Combat/Hit/hit_mech_crit", "SFX/Combat/Hit/hit_solid_break",
        "SFX/Combat/Melee/attack_metal_heavy", "SFX/Map/storm_switch", "SFX/Special/MotorBike/motorbike_stop"}
# 循环的只能走 Buzz（到点会停），走 Cue 会一直响到出图。
CUE_LOOPS = {"SFX/Combat/Hit/debuff_elec"}
# Mod 自带的只许这两批真录音；望月川其余 sfx_mw_* 是 tools/gen_moonwatch_sfx.py 纯计算合成的，铁链、砸地用它有塑料味（owner 2026-12-24）。
RECORDINGS = re.compile(r"Tidegate/sand_\w+\.wav|Moonwatch/sfx_mw_lord_\w+\.wav")


def check_effects(errors):
    files = [p for folder in ENEMY_FX for p in sorted((ROOT / folder).rglob("*.cs"))] + sorted((ROOT / "Utilities").glob("Enemy*.cs"))
    if len(files) < 100:
        errors.append(f"特效源码只扫到 {len(files)} 份，目录搬过家就同步这里")
    calls = 0
    for path in files:
        where, code = path.relative_to(ROOT).as_posix(), read(path.relative_to(ROOT))
        if re.search(r'"_(?:BaseMap|MainTex)_ST"', code):
            errors.append(f"{where}: 粒子着色器不认 _ST 属性，裁贴图和流动要写进网格贴图坐标")
        if where.startswith(("LastShiftYard/", "Tidegate/")) and "BestiaryHitFeel.PlayLanding(" in code:
            errors.append(f"{where}: 重家伙砸地走 EnemyStrikeMark.Crash，PlayLanding 配的是一声磬")
        named = {}
        for name, value in re.findall(r'\b(\w+) = "([^"]*/[^"]*)"', code):
            named.setdefault(name, set()).add(value)
        for way, arguments in re.findall(r"EnemyStrikeMark\.(Sound|Cue|Buzz|Crash)\(([^;]*)\);", code):
            calls += 1
            sounds = set(re.findall(r'"([^"]*)"', arguments)).union(*(named[w] for w in set(re.findall(r"\w+", arguments)) & set(named)))
            if not sounds:
                errors.append(f"{where}: EnemyStrikeMark.{way}({arguments}) 看不出放的是哪一声")
            for sound in sorted(sounds):
                if way == "Sound":
                    if not RECORDINGS.fullmatch(sound):
                        errors.append(f"{where}: {sound} 不是真录音，敌人招式不借合成音")
                    elif (ROOT / "Assets/Sounds" / sound).parent.is_dir() and not (ROOT / "Assets/Sounds" / sound).is_file():
                        errors.append(f"{where}: 录音 {sound} 不在 Assets/Sounds 下")
                elif sound not in (CUE_LOOPS if way == "Buzz" else CUES):
                    errors.append(f"{where}: 官方音效 {sound} 没核过，或循环的走错了入口（{way}）")
    if calls < 15:
        errors.append(f"只找到 {calls} 处敌人招式的声音，入口改过名就同步这里")


def main():
    errors = []
    kit = read("Utilities/EnemyBodyKit.cs")
    bodies = {name: re.search(r'const string %s = "([^"]+)"' % name, kit) for name in ("Crawler", "Quadcopter", "Brute")}
    for name, wanted in (("Crawler", "EnemyPreset_Spider_Rifle_Strong"), ("Quadcopter", "EnemyPreset_Drone_Rifle"), ("Brute", "EnemyPreset_Boss_Island_NPC_Mud")):
        if not bodies[name] or bodies[name].group(1) != wanted:
            errors.append(f"EnemyBodyKit.{name} 不再是核过的官方身体 {wanted}")
    for path, name in (("LastShiftYard/LastShiftCrew.cs", "Crawler"), ("LastShiftYard/LastShiftCrew.cs", "Brute"),
                       ("Tidegate/TidegateDrone.cs", "Quadcopter"), ("Tidegate/TidegateHauler.cs", "Brute")):
        if f"EnemyBodyKit.Find(EnemyBodyKit.{name})" not in read(path):
            errors.append(f"{path} 不再取用官方身体 {name}")

    yard = read("LastShiftYard/LastShiftEnemyIdentity.cs")
    faces = looks(yard)
    if len(faces) < 13:
        errors.append(f"末班编组站只解析到 {len(faces)} 张脸")
    for name, face in faces.items():
        check_face(errors, "末班 " + name, *face[:4])
    for table in ("WalkerWear", "InspectorWear", "EscortWear"):
        row = re.search(r"Wear\[\]\s+%s\s*=\s*\{(.*?)\};" % table, yard, re.S)
        wears = re.findall(r"new Wear\(\s*(\d+)\s*,\s*(\d+)\s*,\s*\d+\s*,\s*(\w+)", row.group(1)) if row else []
        check_crowd(errors, "末班 " + table, [int(w[0]) for w in wears], [faces.get(w[2]) for w in wears])
        if len({w[1] for w in wears}) > 1:
            errors.append(f"末班 {table}: 同岗的护甲不一致")

    tide = read("Tidegate/TidegateEnemyAppearance.cs")
    outfits = read("Tidegate/TidegateEnemyIdentity.cs")
    faces = looks(tide)
    if len(faces) < 20:
        errors.append(f"潮闸镇只解析到 {len(faces)} 张脸")
    for name, face in faces.items():
        check_face(errors, "潮闸镇 " + name, *face[:4])
    for table, hats in (("Troopers", "TrooperHelmets"), ("Dockhands", "DockhandHelmets"), ("Diggers", "DiggerHelmets")):
        row = re.search(r"\b%s\s*=\s*\{([^}]*)\}" % table, tide)
        hat = re.search(r"\b%s\s*=\s*\{([^}]*)\}" % hats, outfits)
        if not row or not hat:
            errors.append(f"潮闸镇缺少 {table} / {hats}")
            continue
        check_crowd(errors, "潮闸镇 " + table, [int(h) for h in hat.group(1).split(",")], [faces.get(n.strip()) for n in row.group(1).split(",")])
    # 成对站岗的三处：帽盔不换，脸要两张。
    for table in ("Guards", "CapeGuards", "Ambushers"):
        row = re.search(r"\b%s\s*=\s*\{([^}]*)\}" % table, tide)
        check_crowd(errors, "潮闸镇 " + table, None, [faces.get(n.strip()) for n in row.group(1).split(",")] if row else [], 2)

    tuning, dress, chief = read("Moonwatch/MoonwatchCombatTuning.cs"), read("Moonwatch/MoonwatchModels.cs"), read("Moonwatch/MoonwatchChiefLook.cs")
    named = re.findall(r'new Identity\("([\w-]+)",[^)]*MapBossIds\.', tuning)
    if len(named) != 16:
        errors.append(f"望月川具名头目应为 16 位，解析到 {len(named)}")
    clothed = set(re.findall(r'case "(\w+)": part = "mw_\w+_outfit"', dress))
    kitted = set(re.findall(r'case "(\w+)": return new\[\]', chief))
    faced = {m[0]: tuple(int(v, 0) for v in m[1:5]) for m in
             re.findall(r'case "(\w+)": return new BestiaryFaceLook\((-?\d+), (-?\d+), (-?\d+), (-?\d+),', chief)}
    for marker in named:
        if marker == "watch-49":
            continue
        if (marker in clothed) == (marker in kitted):
            errors.append(f"望月川 {marker}: 专属衣服和整套行头要正好有一样")
        if marker not in faced:
            errors.append(f"望月川 {marker}: 没有自己的脸，会露出拾荒者默认脸")
    for marker, face in faced.items():
        check_face(errors, "望月川 " + marker, *face)
    listed = re.search(r"string\[\] Markers\s*=\s*\{([^}]*)\}", chief)
    if not listed or set(re.findall(r'"(\w+)"', listed.group(1))) != kitted:
        errors.append("MoonwatchChiefLook.Markers 与 Kit 的分支不一致，读条预读会漏")
    roster = read("Moonwatch/MoonwatchRoster.cs")
    if not re.search(r"MoonwatchModels\.Dress\(actor, p\.Boss\.Marker\);\s*MoonwatchChiefLook\.Apply\(actor, p\.Boss\.Marker\);", roster):
        errors.append("MoonwatchRoster 没有在换衣服之后给具名头目上行头和脸")
    # 头盔还在槽里，官方会把头发一起收掉；上面关了头盔的模型，配了发型的要把头发放出来，不然同一位头目这趟有头发、下趟没有。
    if not re.search(r"HideOfficial\(actor, BestiaryPropSocket\.Head\);.*?if \(face\.Hair > 0 && (\w+) && \1\.hairSocket\) \1\.hairSocket\.gameObject\.SetActive\(true\);", chief, re.S):
        errors.append("MoonwatchChiefLook.Apply 关了头盔模型却没把头发放出来")
    # 玩家武器推不推得动、定不定得住，先看官方首领标记（BestiaryWeaponTraits.IsBoss）；这三处掉了标记，头目会被一路拖着走。
    for path, mark in (("LastShiftYard/LastShiftEnemyIdentity.cs", r"clone\.isBoss = post == LastShiftPost\.Chief;"),
                       ("Tidegate/TidegateSandBoss.cs", r"clone\.isBoss = true;"),
                       ("Moonwatch/MoonwatchCombatTuning.cs", r"clone\.isBoss = boss != null")):
        if not re.search(mark, read(path)):
            errors.append(f"{path} 不再给头目标首领，断界戟、水枪、闸刀会当小怪拖")
    for table in ("YardHelmets", "PlantHelmets"):
        row = re.search(r"\b%s\s*=\s*\{([^}]*)\}" % table, roster)
        check_hats(errors, "望月川 " + table, [int(h) for h in row.group(1).split(",")] if row else [])
    if 'Uniform(actor, "Helmat", UniformHelmet(p, heavy));' not in roster:
        errors.append("MoonwatchRoster 补头盔不再轮着发，普通守备又会一屋子同一顶")
    # 头目身边不站自己的双胞胎：合龙班的领头要带着档案问底模，不带就查到不存在的名字，头一趟多三条假 [ERROR]。
    if not re.search(r"GuardSource\(lead, \w+\) != own", roster) or re.search(r"GuardSource\([\w.]+, null\)", roster):
        errors.append("MoonwatchRoster 手下抽底模时没带领头的档案，合龙班三队会查到不存在的底模")
    # 官方有几位 Boss 共用一张脸：离线把同队的、八米内的逐对比过，16 位重抽过。这张表丢了，17 对双胞胎就回来了。
    drawn = {}
    for names, times in re.findall(r'((?:case "[\w-]+":\s*)+)return (\d+);', method(roster, "private static int Redraws(string id)")):
        drawn.update({name: int(times) for name in re.findall(r'"([\w-]+)"', names)})
    if "new string('+', Redraws(p.Id))" not in roster or drawn != REDRAWS:
        errors.append(f"MoonwatchRoster 给撞脸守备重抽底模的表（Redraws）变了：{sorted(set(drawn.items()) ^ set(REDRAWS.items()))}，先离线再比一遍撞脸")

    # 末班的推车和扫射翻滚能躲、推车只撞车身那么宽（owner 12-25 第 4 题）。官方子弹、近战、爆炸都是这个口径。
    cart, volley = read("LastShiftYard/LastShiftLeaders.cs"), read("LastShiftYard/LastShiftEscortChief.cs")
    if "CartHitRadius = 1.05f" not in cart or "!player.Dashing" not in cart or "!player.Dashing" not in volley:
        errors.append("末班的推车和扫射：翻滚要能躲，推车判定和车身一样宽")

    for path, call in (("LastShiftYard/LastShiftSession.cs", "LastShiftEnemies.PreloadCrew("), ("Tidegate/TidegateSession.cs", "TidegateEnemyActors.PreloadCrew()")):
        session = read(path)
        hold, warm, lit = session.find("BestiaryBodyAssets.Hold();"), session.find(call), session.find("navigationReady = true;")
        if not 0 < hold < warm < lit or session.count(call) != 1 or session.count("BestiaryBodyAssets.Release();") != 1:
            errors.append(f"{path}: 新岗位要在 navigationReady 之前预热一次，模型的租约由会话借、会话还")
        # 先记账再预热：预热半路抛异常，离图时也还得上；没借过就不还。
        if not re.search(r"BestiaryBodyAssets\.Hold\(\);\s*kitsHeld = true;", session) or "if (kitsHeld) BestiaryBodyAssets.Release();" not in method(session, "private void Cleanup(string reason)"):
            errors.append(f"{path}: 借了随身件模型要当场记账，离图时借过才还")
    for path, head, parts in (("LastShiftYard/LastShiftCrew.cs", "internal static void PreloadCrew(Transform root)",
                               ("LastShiftEnemyIdentity.Preload();", "EnemyStrikeMark.Preload();", "LastShiftChiefFx.Preload(root);", "LastShiftLeaderFx.Preload(root);")),
                              ("Tidegate/TidegateHauler.cs", "internal static void PreloadCrew()",
                               ("BestiaryProps.Preload(DroneKit);", "BestiaryProps.Preload(HaulerKit);", "TidegateSandRig.Preload();", "TidegateDroneWreck.Preload();"))):
        left = [part for part in parts if part not in method(read(path), head)]
        if left:
            errors.append(f"{path}: 黑幕底下少预热了 {left}，头一回要在战斗里现读现做")
    for path in ("LastShiftYard/LastShiftCrew.cs", "LastShiftYard/LastShiftEnemies.cs", "Tidegate/TidegateEnemies.cs"):
        if re.search(r"(?<!void )PreloadCrew\(", read(path)):
            errors.append(f"{path}: 装配敌人时又预热了一遍，那时黑幕已经揭开")
    # 短路的机器谁的话都不听；歇着的机器枪还装在炮塔上。
    yard, devices = read("LastShiftYard/LastShiftEnemies.cs"), read("LastShiftYard/LastShiftYardDevices.cs")
    for source, name in ((yard, "Alarm(Vector3 at)"), (yard, "BellRung(Vector3 at)"), (yard, "Hunt(float now)"), (devices, "PressBuzzer()")):
        if "OffLeash(g)" not in method(source, "void " + name):
            errors.append(f"末班 {name}: 没跳过短路的轨检机")
    think = method(yard, "private void Think(float now)")
    if not 0 <= think.find("if (OffLeash(g)) { Patrol(g, now); continue; }") < think.find("if (g.Lured)\n"):
        errors.append("末班 Think: 短路的轨检机脱战后又去应铃声、蜂鸣器或跟车")
    if read("LastShiftYard/LastShiftLeaders.cs").count("|| OffLeash(other)) continue;") != 2:
        errors.append("末班头目点名、压上没跳过短路的轨检机")
    if not re.search(r"ai\.PutBackWeapon\(\);\s*if \(g\.Post == LastShiftPost\.Crawler\) c\.SwitchToFirstAvailableWeapon\(\);", read("LastShiftYard/LastShiftSquads.cs")):
        errors.append("LastShiftSquads.Freeze 把轨检机的枪也收了，歇着的只剩一个光底盘")

    # 官方把看不见的敌人整个藏起来，拿在他手里的真家伙要跟着收，不然铁链悬在半空、那头没人；收招时放回来，下一招才看得见。
    rig = read("Tidegate/TidegateSandRig.cs")
    if "if (flats) Veil(Alive && boss.Hidden);" not in method(rig, "private void Step(float t, float dt)"):
        errors.append("沙老大抡钩时没有跟着官方视野一起藏，看不见他时铁链悬在半空")
    if "Veil(false);" not in method(rig, "private void Hide()") or "if (iron != null) iron.enabled = !on;" not in method(rig, "private void Veil(bool on)"):
        errors.append("沙老大的钩子藏起来以后没放回来，下一次抡钩会看不见")

    families = json.loads((ROOT / "Assets/Data/Bestiary.json").read_text(encoding="utf-8-sig"))["families"]
    heads = {name: value for value, names in BEAST_HEAD.items() for name in names.split()}
    gone = sorted(set(heads) - {family["id"] for family in families})
    if gone:
        errors.append(f"百兽志里没有 {gone}，改过编号就同步 BEAST_HEAD")
    checked = 0
    for family in families:
        hat, before = (family.get("outfit") or {}).get("Helmat", 0), heads.get(family["id"], 0)
        worn = HEAD_ARMOR.get(hat) if hat else 0
        if worn is None:
            errors.append(f"百兽志 {family['id']}: 帽盔 {hat} 没有登记护甲值，先离线读一遍再加")
        elif abs(worn - before) > SAME_TIER and not (family["id"] in BEAST_SOFTER and worn < before):
            errors.append(f"百兽志 {family['id']}: 帽盔 {hat} 护甲 {worn}，原来是 {before}，换外观不能顺带改难度")
        face = family.get("face")
        if not face:
            continue
        checked += 1
        check_face(errors, "百兽志 " + family["id"], *(face.get(k, KEEP) for k in ("hair", "eye", "brow", "bill")))
    if checked < 40:
        errors.append(f"百兽志只查到 {checked} 张脸")

    check_effects(errors)

    if errors:
        print("MapEnemyVarietyGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("MapEnemyVarietyGuard: PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
