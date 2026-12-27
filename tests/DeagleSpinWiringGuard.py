#!/usr/bin/env python3
"""DeagleSpinWiringGuard — 沙鹰刺客模组，沙漠之鹰转枪模组（500521，捐赠物品）的接线不变式。

1. 数值（捐赠者提、owner 2026-12-24 定）只在 DeagleSpinConfig：伤害不动、暴击倍率 +2.4、换弹 ×0.6、射程 +8、远距衰减 +0.5、
   腰射散布 −50%、穿甲 +1、枪声距离 ×0.5、开镜 ×0.7、0 重量，弹匣用「×0 再 +1」且排在官方三种修正之后。算出来是无甲爆头 114 / 换弹 1.8 秒 / 弹匣 1，由 tests/fixtures/DeagleSpin 实算。
2. prefab 必须是启用的、挂在停用的父节点下：克隆外壳默认停用，实例化出来 ItemSetting_Accessory 不跑 Awake，
   插上模组枪不转、弹匣也不退弹（2026-12-22 隔离副本实测撞过）。这个父节点不进 ResetStaticCaches。
3. 沙漠之鹰的特殊槽在任务模块 OnAwake 里补（早于读档），没补上每 2 秒重试；克隆源的 Acc_ 专用标签要剥掉。
4. 转枪组件只动枪代理的子节点；autoReload 离手还原；停用和销毁都把枪摆回握持姿势。
5. 任务 590370：老吴（Xavier）、去过农场镇才给；一枪爆头用沙漠之鹰打倒神秘商人；死亡事件幂等订阅、OnDestroy 退订。
6. 配方：三种武器零件各 3 个，只认本 Mod 的「已交」事实，不写官方配方存档键；进掉落黑名单，注册计划有兜底。
7. 模组整件能重铸，不锁条目（捐赠者要求，owner 2026-12-24，取代 12-23 的不能重铸）：重铸系统里没有为它开的特例，
   除弹匣那两条外都进属性栏。最快换弹、最高爆头由 tests/fixtures/DeagleSpin 按真实上下限钉住。
8. 转枪声三段各三个变体，每次起转换一套、连着两枪不重样；文件名与混音脚本产出的一一对应（owner 2026-12-24 嫌旧版太 AI）。
   换弹 1.5 秒及以上放 _slow 那套（磕碰按 1.8 秒隔开），否则声音比画面早。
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
    for token in ("constintOfficialDeagleTypeId=785;", "constintQualityCode=96;", "constfloatCritFactorAdd=2.4f;",
                  "constfloatReloadTimeMultiply=-0.4f;", "constfloatBulletDistanceAdd=8f;",
                  "constfloatDamageOverDistanceAdd=0.5f;", "constfloatHipScatterPercent=-0.5f;",
                  "constfloatArmorPiercingAdd=1f;", "constfloatSoundRangeMultiply=-0.5f;", "constfloatAdsTimeMultiply=-0.3f;", "constfloatItemWeight=0f;", "constintFixedCapacity=1;", "constintCapacityZeroOrder=1000;",
                  "constintCapacityFixOrder=1001;"):
        require(token in config, "[数值] DeagleSpinConfig 缺少 " + token)
    modifiers = body(src["Config"], "static ModifierDescription[] BuildModifiers()")
    for token in ('"CritDamageFactor",ModifierType.Add,CritFactorAdd)',
                  '"ReloadTime",ModifierType.PercentageMultiply,ReloadTimeMultiply)',
                  '"BulletDistance",ModifierType.Add,BulletDistanceAdd)',
                  '"DmgOverDistance",ModifierType.Add,DamageOverDistanceAdd)',
                  '"ScatterFactor",ModifierType.PercentageAdd,HipScatterPercent)',
                  '"ArmorPiercing",ModifierType.Add,ArmorPiercingAdd)',
                  '"SoundRange",ModifierType.PercentageMultiply,SoundRangeMultiply)',
                  '"ADSTime",ModifierType.PercentageMultiply,AdsTimeMultiply)',
                  '"Capacity",ModifierType.PercentageMultiply,-1f,true,CapacityZeroOrder)',
                  '"Capacity",ModifierType.Add,FixedCapacity,true,CapacityFixOrder)'):
        require(token in modifiers, "[数值] BuildModifiers 缺少 " + token)
    require(modifiers.count("newModifierDescription(") == 10 and '"Damage"' not in modifiers, "[数值] BuildModifiers 应正好 10 条修正，不动伤害")

    # 2 prefab 启用状态
    configure = body(src["Item"], "private static void Configure(Item item)")
    require('SetHiddenMember(item,"weight",DeagleSpinConfig.ItemWeight);' in configure, "[数值] 重量要写进物品，不然还是克隆源的 0.16")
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
    require("if(child==own)continue;" in body(src["Accessory"], "private void BeginSpin(float reloadSeconds)"), "[组件] 自己的挂点不跟着转")
    pose = body(src["Accessory"], "private void Pose(float u)")
    require("fx.PlayCatch(gun.muzzle);" in pose and "fx.Begin(root.InverseTransformPoint(gun.muzzle.position)-Pivot,reloadSeconds);" in body(src["Accessory"], "private void BeginSpin(float reloadSeconds)")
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

    # 7 整件能重铸，不锁条目
    require("boolshow=!all[i].IsOverrideOrder;" in body(src["Item"], "private static void ApplyModifiers(Item item)"),
            "[重铸] 除弹匣那两条外都要进属性栏，藏起来就洗不到")
    for name in ("ReforgeSystem.cs", "ReforgeDataPersistence.cs", "ReforgeDataPersistenceCleanup.cs"):
        require("DeagleSpin" not in read("Integration/Reforge/" + name), "[重铸] %s 不该为转枪模组开特例" % name)

    # 8 转枪声
    fx = compact(src["Fx"])
    sets = dict((name, re.findall(r'"([^"]+)"', found.group(1))) for name, found in
                ((n, re.search(r"staticreadonlystring\[\]%s=\{([^}]*)\};" % n, fx)) for n in ("TurnSounds", "BackSounds", "CatchSounds", "SlowTurnSounds", "SlowBackSounds")) if found)
    script = read("tools/gen_deagle_spin_sfx.py")
    suffixes = re.search(r"^VARIANTS = \(([^)]*)\)", script, re.M)
    suffixes = re.findall(r'"([^"]*)"', suffixes.group(1)) if suffixes else []
    require(len(suffixes) == 3 and suffixes[0] == "", "[声音] 混音脚本应产出三个变体")
    for name, stem in (("TurnSounds", "deagle_spin_turn"), ("BackSounds", "deagle_spin_turn2"), ("CatchSounds", "deagle_spin_catch"),
                       ("SlowTurnSounds", "deagle_spin_turn_slow"), ("SlowBackSounds", "deagle_spin_turn2_slow")):
        require(sets.get(name) == [stem + s + ".wav" for s in suffixes], "[声音] %s 与混音脚本的变体对不上" % name)
        require('made["%s%%s.wav" %% suffix]' % stem in script, "[声音] 混音脚本没有产出 " + stem)
    begin = body(src["Fx"], "internal void Begin(Vector3 muzzle, float reloadSeconds)")
    require("take=(take+UnityEngine.Random.Range(1,TurnSounds.Length))%TurnSounds.Length;" in begin,
            "[声音] 每次起转要换一套声音，且不能和上一枪相同")
    require("slow=reloadSeconds>=SlowFrom;" in begin and "constfloatSlowFrom=1.5f;" in fx and "BeginSpin(progress.total);" in pose + body(src["Accessory"], "private void LateUpdate()")
            and re.search(r"^SLOW = 1\.8 / 1\.2$", script, re.M), "[声音] 快慢两套要按这次换弹的时长挑")
    require(body(src["Fx"], "internal void PlayTurn(int index)") ==
            "if(index<=1)Play((slow?SlowTurnSounds:TurnSounds)[take]);elsePlay((slow?SlowBackSounds:BackSounds)[take]);" and catch.startswith("Play(CatchSounds[take]);"),
            "[声音] 同一枪的三声要取同一套")

    # 夹具替身与生产同一个配方号、同一句告警
    stubs = read("tests/fixtures/BestiaryItems/Stubs.cs")
    for pattern in (r'const string FormulaId = ("BossRush_DeagleSpin");', r'ListMissingWarning = ("[^"]*转枪模组[^"]*")'):
        real, fake = re.search(pattern, src["Quest"]), re.search(pattern, stubs)
        require(real and fake and real.group(1) == fake.group(1), "[夹具] BestiaryItems 替身与生产对不上: " + pattern)

    # 百科数字
    for path, tokens in (("WikiContent/zh/equipment/equipment__deagle_spin_module.md", ("**114**", "1.8 秒", "**4.0**", "**能重铸**", "**257**", "**16.2 米**", "**0.46 秒**", "**50%**")),
                         ("WikiContent/en/equipment/equipment__deagle_spin_module.md", ("**114**", "1.8 s", "**4.0**", "**can be reforged**", "**257**", "**16.2 m**", "**0.46 s**", "**-50%**"))):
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
