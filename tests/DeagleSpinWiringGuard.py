#!/usr/bin/env python3
"""DeagleSpinWiringGuard — 孤鹰回旋，沙漠之鹰转枪模组（500521，捐赠物品）的接线不变式。

1. 数值（owner 2026-12-22 定）只在 DeagleSpinConfig：身体 +11.5、暴击倍率 +2.2、换弹 ×0.4、射程 +8、远距衰减 +0.5、
   腰射散布 −60%、穿甲 +1，弹匣用「×0 再 +1」且排在官方三种修正之后。算出来是 40 / 152 / 1.2 秒 / 弹匣 1，由 tests/fixtures/DeagleSpin 实算。
2. prefab 必须是启用的、挂在停用的父节点下：克隆外壳默认停用，实例化出来 ItemSetting_Accessory 不跑 Awake，
   插上模组枪不转、弹匣也不退弹（2026-12-22 隔离副本实测撞过）。这个父节点不进 ResetStaticCaches。
3. 沙漠之鹰的特殊槽在任务模块 OnAwake 里补（早于读档），没补上每 2 秒重试；克隆源的 Acc_ 专用标签要剥掉。
4. 转枪组件只动枪代理的子节点；autoReload 离手还原；停用和销毁都把枪摆回握持姿势。
5. 任务 590370：老吴（Xavier）、去过农场镇才给；一枪爆头用沙漠之鹰打倒神秘商人；死亡事件幂等订阅、OnDestroy 退订。
6. 配方：三种武器零件各 3 个，只认本 Mod 的「已交」事实，不写官方配方存档键；进掉落黑名单，注册计划有兜底。
7. 模组不能重铸（owner 2026-12-23）：洗低了爆头不到 100，洗满了换弹 0.2 秒；以前洗过的走清理路径恢复原值。
8. 转枪声三段各三个变体，每次起转换一套、连着两枪不重样；文件名与混音脚本产出的一一对应（owner 2026-12-24 嫌旧版太 AI）。
"""
import io
import json
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "Integration/NewWeapons/DeagleSpin/"


def read(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return ""
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        text = fh.read()
    return clean_source(text) if full.endswith(".cs") else text


def compact(text):
    return re.sub(r"\s+", "", text)


def body(source, signature):
    """唯一签名对应的方法体（去空白）；找不到或不唯一返回空串，由调用方判红。"""
    if source.count(signature) != 1:
        return ""
    start = source.index("{", source.index(signature))
    depth = 0
    for i in range(start, len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return compact(source[start + 1:i])
    return ""


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    names = ("Config", "Item", "Accessory", "Fx", "Motion", "Persistence", "Quest")
    src = dict((n, read(BASE + "DeagleSpin" + n + ".cs")) for n in names)
    lost = [n for n in names if not src[n]]
    if lost:
        print("FAIL DeagleSpinWiringGuard\n  缺少 DeagleSpin" + ".cs / DeagleSpin".join(lost) + ".cs")
        return 1

    # 1 数值
    config = compact(src["Config"])
    for token in ("constintOfficialDeagleTypeId=785;", "constintQualityCode=96;", "constfloatDamageAdd=11.5f;",
                  "constfloatCritFactorAdd=2.2f;", "constfloatReloadTimeMultiply=-0.6f;", "constfloatBulletDistanceAdd=8f;",
                  "constfloatDamageOverDistanceAdd=0.5f;", "constfloatHipScatterPercent=-0.6f;",
                  "constfloatArmorPiercingAdd=1f;", "constintFixedCapacity=1;", "constintCapacityZeroOrder=1000;",
                  "constintCapacityFixOrder=1001;"):
        require(token in config, "[数值] DeagleSpinConfig 缺少 " + token)
    modifiers = body(src["Config"], "static ModifierDescription[] BuildModifiers()")
    for token in ('"Damage",ModifierType.Add,DamageAdd)', '"CritDamageFactor",ModifierType.Add,CritFactorAdd)',
                  '"ReloadTime",ModifierType.PercentageMultiply,ReloadTimeMultiply)',
                  '"BulletDistance",ModifierType.Add,BulletDistanceAdd)',
                  '"DmgOverDistance",ModifierType.Add,DamageOverDistanceAdd)',
                  '"ScatterFactor",ModifierType.PercentageAdd,HipScatterPercent)',
                  '"ArmorPiercing",ModifierType.Add,ArmorPiercingAdd)',
                  '"Capacity",ModifierType.PercentageMultiply,-1f,true,CapacityZeroOrder)',
                  '"Capacity",ModifierType.Add,FixedCapacity,true,CapacityFixOrder)'):
        require(token in modifiers, "[数值] BuildModifiers 缺少 " + token)
    require(modifiers.count("newModifierDescription(") == 9, "[数值] BuildModifiers 应正好 9 条修正")

    # 2 prefab 启用状态
    configure = body(src["Item"], "private static void Configure(Item item)")
    require("ApplyAccessory(item);ParkPrefab(item);}catch" in configure, "[prefab] Configure 最后一步要是 ParkPrefab(item)")
    park = body(src["Item"], "private static void ParkPrefab(Item item)")
    require("holder.SetActive(false);" in park and "item.transform.SetParent(holder.transform,false);" in park
            and park.endswith("item.gameObject.SetActive(true);"), "[prefab] ParkPrefab 要把 prefab 挂到停用父节点下再启用")
    reset = body(src["Item"], "internal static void ResetStaticCaches()")
    require("Destroy(templateHolder);" in reset and reset.count("Destroy(") == 1, "[prefab] ResetStaticCaches 只许销毁转枪模板")
    tags = body(src["Item"], "private static void ApplyTags(Item item)")
    require('tag.name.StartsWith("Acc_",StringComparison.Ordinal))item.Tags.Remove(tag);' in tags
            and tags.endswith("item.Tags.Add(own);"), "[标签] 要先剥掉克隆源的 Acc_ 专用标签再加沙漠之鹰专用")

    # 3 补槽时机
    awake = body(src["Quest"], "public override void OnAwake(ModBehaviour host)")
    require(awake.startswith("current=this;DeagleSpinItem.EnsureDeagleSlot();"), "[槽] OnAwake 一开头就要补沙漠之鹰的特殊槽")
    update = body(src["Quest"], "public override void OnUpdate(float deltaTime, float unscaledDeltaTime)")
    require("if(!DeagleSpinItem.SlotReady)DeagleSpinItem.EnsureDeagleSlot();" in update, "[槽] 没补上时要重试")

    # 4 转枪组件
    accessory = compact(src["Accessory"])
    init = body(src["Accessory"], "protected override void OnInit()")
    require("autoReloadBefore=setting.autoReload;setting.autoReload=true;" in init, "[组件] 手持时开自动换弹前要记下原值")
    destroy = body(src["Accessory"], "private void OnDestroy()")
    require("if(spinning)EndSpin();" in destroy and "setting.autoReload=autoReloadBefore;" in destroy,
            "[组件] OnDestroy 要摆回姿势并还原 autoReload")
    require("if(spinning)EndSpin();" in body(src["Accessory"], "private void OnDisable()"), "[组件] OnDisable 要摆回姿势")
    require(not re.search(r"(?:gun|root|parentAgent)(?:\.transform)?\.local(?:Position|Rotation)=", accessory),
            "[组件] 不能写枪代理根节点的位置或朝向（官方后坐力每帧在写）")
    require("if(child==own)continue;" in body(src["Accessory"], "private void BeginSpin()"), "[组件] 自己的挂点不跟着转")
    pose = body(src["Accessory"], "private void Pose(float u)")
    require("fx.PlayCatch(gun.muzzle);" in pose and "fx.Begin(root.InverseTransformPoint(gun.muzzle.position)-Pivot);" in body(src["Accessory"], "private void BeginSpin()")
            and "glint.transform.SetParent(muzzle,false);" in body(src["Fx"], "internal void PlayCatch(Transform muzzle)"),
            "[动作] 弧光和接住的反光都要取官方枪口挂点，反光挂在枪口上（owner 2026-12-22）")
    catch = body(src["Fx"], "internal void PlayCatch(Transform muzzle)")
    require("if(glint==null){glint=BossRushFxKit.CreateInactiveBurst(" in catch and catch.count("CreateInactiveBurst(") == 1 and "PlayBurst(" not in catch
            and "Destroy(glint.gameObject);" in body(src["Fx"], "internal void Release()"), "[动作] 反光整把枪只建一颗、收枪时销毁，不能逐枪新建")
    require("Quaternionturned=Quaternion.Euler(DeagleSpinMotion.Angle(u),0f,0f);" in pose and pose.count("Quaternion.Euler(") == 1,
            "[动作] 枪只许绕左右轴在竖直面里转，不往两边歪（照捐赠者的参考视频，owner 2026-12-22）")

    # 5 任务
    quest = compact(src["Quest"])
    require("internalconstintQuestId=590370;" in quest and "GiverId=(int)QuestGiverID.Xavier" in quest, "[任务] 590370 由老吴给")
    offer = body(src["Quest"], "private bool CanOffer()")
    for token in ("!data.Accepted", "!data.Completed", "InBase()", "FarmVisited()"):
        require(token in offer, "[任务] CanOffer 缺少 " + token)
    require(body(src["Quest"], "internal static bool CountsAsKill(") ==
            "returnvictimKey==MerchantNameKey&&weaponTypeId==DeagleSpinConfig.OfficialDeagleTypeId&&headshot"
            "&&(scene==FarmScene||scene==FarmMainScene);", "[任务] 击杀判定要同时看人、枪、爆头、农场镇")
    dead = body(src["Quest"], "private void OnAnyDead(Health health, DamageInfo info)")
    require("!info.fromCharacter.IsMainCharacter)return;" in dead and "info.crit>0" in dead, "[任务] 只算主角本人最后一枪爆头")
    require("UnsubscribeDeath();" in body(src["Quest"], "public override void OnDestroy()"), "[任务] OnDestroy 要退订死亡事件")
    require("SavesSystem.Save" not in quest and "UnlockFormula(" not in quest, "[任务] 不写官方存档键")
    require("host.Register(newDeagleSpinQuest());" in compact(read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs")),
            "[任务] 任务模块没有登记")

    # 6 配方、注册、掉落
    entry = body(src["Quest"], "internal static CraftingRecipe Entry()")
    require("IsUnlocked=()=>DeagleSpinQuest.FormulaUnlocked," in entry and "TryUnlock=null," in entry, "[配方] 只认本 Mod 的已交事实")
    build = body(src["Quest"], "internal static CraftingFormula Build()")
    for token, value in (("PartsTypeId", 367), ("MidPartsTypeId", 662), ("AdvancedPartsTypeId", 663), ("PartsCount", 3)):
        require("constint%s=%d;" % (token, value) in quest, "[配方] %s 应为 %d" % (token, value))
        if token != "PartsCount":
            require("id=%s,amount=PartsCount}" % token in build, "[配方] 成本缺少 " + token)
    require("Register(DeagleSpinFormula.Entry());" in body(read("Integration/Bestiary/CraftingRecipeRegistry.cs"),
            "private static void EnsureBuiltIns()"), "[配方] 配方表没有登记转枪模组")
    require("returnDeagleSpinItem.EnsureRuntimeRegistration();}},BossRushItemIds.DeagleSpinModule);" in
            compact(read("Integration/BossRushDynamicItemRegistry.cs")), "[注册] 注册计划缺少转枪模组的兜底")
    require("500521" in json.dumps(json.loads(read("Assets/Data/LootBlacklist.json"))), "[掉落] 500521 要在掉落黑名单里")

    # 7 不能重铸
    reforge = read("Integration/Reforge/ReforgeSystem.cs")
    require(body(reforge, "public static bool IsItemSupportedForReforge(Item item)") ==
            "returnitem==null||item.TypeID!=BossRushItemIds.DeagleSpinModule;", "[重铸] 转枪模组要整件排除")
    require("IsItemSupportedForReforge(item)&&" in body(reforge, "public static bool IsModifierEligibleForReforge(Item item, Item prefab, ModifierDescription mod)"),
            "[重铸] 准入判断要先看整件能不能重铸")
    require("if(ReforgeSystem.IsItemSupportedForReforge(item)&&ReforgeSystem.IsPropertySupportedForReforge(propertyKey,propertyType)){continue;}"
            in body(read("Integration/Reforge/ReforgeDataPersistenceCleanup.cs"), "public static void CleanupUnsupportedReforgeData(Item item)"),
            "[重铸] 以前洗过的模组要恢复原值")

    # 8 转枪声
    fx = compact(src["Fx"])
    sets = dict((name, re.findall(r'"([^"]+)"', found.group(1))) for name, found in
                ((n, re.search(r"staticreadonlystring\[\]%s=\{([^}]*)\};" % n, fx)) for n in ("TurnSounds", "BackSounds", "CatchSounds")) if found)
    script = read("tools/gen_deagle_spin_sfx.py")
    suffixes = re.search(r"^VARIANTS = \(([^)]*)\)", script, re.M)
    suffixes = re.findall(r'"([^"]*)"', suffixes.group(1)) if suffixes else []
    require(len(suffixes) == 3 and suffixes[0] == "", "[声音] 混音脚本应产出三个变体")
    for name, stem in (("TurnSounds", "deagle_spin_turn"), ("BackSounds", "deagle_spin_turn2"), ("CatchSounds", "deagle_spin_catch")):
        require(sets.get(name) == [stem + s + ".wav" for s in suffixes], "[声音] %s 与混音脚本的变体对不上" % name)
        require('made["%s%%s.wav" %% suffix]' % stem in script, "[声音] 混音脚本没有产出 " + stem)
    require("take=(take+UnityEngine.Random.Range(1,TurnSounds.Length))%TurnSounds.Length;" in body(src["Fx"], "internal void Begin(Vector3 muzzle)"),
            "[声音] 每次起转要换一套声音，且不能和上一枪相同")
    require(body(src["Fx"], "internal void PlayTurn(int index)") == "Play((index<=1?TurnSounds:BackSounds)[take]);" and catch.startswith("Play(CatchSounds[take]);"),
            "[声音] 同一枪的三声要取同一套")

    # 夹具替身与生产同一个配方号、同一句告警
    stubs = read("tests/fixtures/BestiaryItems/Stubs.cs")
    for pattern in (r'const string FormulaId = ("BossRush_DeagleSpin");', r'ListMissingWarning = ("[^"]*转枪模组[^"]*")'):
        real, fake = re.search(pattern, src["Quest"]), re.search(pattern, stubs)
        require(real and fake and real.group(1) == fake.group(1), "[夹具] BestiaryItems 替身与生产对不上: " + pattern)

    # 百科数字
    for path, tokens in (("WikiContent/zh/equipment/equipment__deagle_spin_module.md", ("152", "1.2 秒", "40", "**不能重铸**")),
                         ("WikiContent/en/equipment/equipment__deagle_spin_module.md", ("152", "1.2", "40", "**can't be reforged**"))):
        page = read(path)
        for token in tokens:
            require(token in page, "[百科] %s 缺少 %s" % (path, token))

    if errors:
        print("FAIL DeagleSpinWiringGuard")
        for e in errors:
            print("  " + e)
        return 1
    print("PASS DeagleSpinWiringGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
