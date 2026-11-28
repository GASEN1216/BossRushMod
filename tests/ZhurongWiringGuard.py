#!/usr/bin/env python3
"""ZhurongWiringGuard — 祝融喷火器（500221，第一件捐赠物品）的接线不变式。

1. 数值只在 ZhurongConfig：小能量弹 3 股 / 7 米、大型能量弹 5 股 / 10 米，瞄准射程 ×1.45，每股 8 伤害、每秒 9 发、
   弹匣 45、换弹 3.4 秒、穿透 2、点燃 35%。中英 Wiki 页写的数字与这里一致。
2. 结算：ApplyAmmoProfile 只改 ShotCount 基础值（射程不动基础值，重铸过的射程不被冲掉）；AdjustStream 里
   多出来的股数平分伤害（丧尸模式加弹不翻倍）、射程按弹种与瞄准缩放；650 / 918 都按官方小能量弹系数，1162 用它自己的；
   点燃几率统一按枪面板（官方 650 的 buffChanceMultiplier 只有 0.6），只往上补。
   时机：ShootOneBullet 前置登记、Projectile.Init 前置按引用改 context，不在 ShootOneBullet 后置改 projInst——
   否则丧尸模式挂在 Init 后置上的穿甲奖励会被覆盖、云蚋预判读到的是没放大的射程。
3. 生命周期（AGENTS 4.6 / 4.12）：唯一 owner 是 ZhurongRuntime，私有布尔幂等订阅、Unsubscribe 全部退订；
   只在主角实际手持时绑定；NewWeaponRuntime 统一订阅 / 换场景 / 退订 / 清缓存，并登记重铸恢复后的弹种刷新。
4. 来路（owner 2026-11-28 改）：击败过龙皇后小明的官方任务 590218 交一枚逆鳞，奖励枪 + 蓝图 500222；
   交付事务里 Mod 事实与背包、仓库同批落盘（资产采集器留到物理保存成功）；蓝图克隆官方 286、配方号改成本 Mod 的，
   工作台配方运行时追加、解锁事实记在 Mod 分槽存档（UnlockFormula 前置接走、IsFormulaUnlocked 后置回答、
   登记按钮在事实写不进时拦下）；交过任务、没登记时小明货架补一张蓝图。折翎的兵器架已撤，DuckNpcs.json 里折翎不开店。
   不进叮当商店，枪和蓝图都进掉落黑名单。
5. 撞墙：火焰弹模板的 hitFx 是撞墙转发体（不能清成 null，否则官方退回金属弹的 BulletHitObsticleFx），转发后自毁。
6. 判定覆盖画面：官方把几股火等距排在 ShotAngle 里，每股再按官方逐发散布摆动；ShotAngle 取「画面扇面 − 摆动」、
   散布默认与上限都取「摆动 ÷ 散布倍数」，画面半角按实时的 ShotAngle + CurrentScatter 画，股与股之间不留烧不到的缝。
7. 贝壳兑换不打折：钟守按固定贝壳数结算，蓝图不登记 discountsByLevel，升级横幅与好感页签不写兑现不了的折扣。
8. 画面对齐焚天龙铳（owner 2026-11-28）：喷流借游戏里现成的火（带火 AK-47 的枪口火球、燃烧效果的火焰与火星），
   手持时枪身挂与焚天龙铳同一套烟、火星与暖光（DragonBreathWeaponConfig.TryAddFireEffectsToGraphic），陈列柜上同样挂。
"""
import io
import json
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "Integration/NewWeapons/Zhurong/"


def read(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return None
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        text = fh.read()
    return clean_source(text) if full.endswith(".cs") else text


def compact(text):
    return re.sub(r"\s+", "", text or "")


def body_of(source, signature):
    if source is None:
        return ""
    at = source.find(signature)
    if at < 0 or source.find(signature, at + 1) >= 0:
        return ""
    brace = source.find("{", at)
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return compact(source[brace + 1:i])
    return ""


def runtime_src():
    return read(BASE + "ZhurongRuntime.cs")


def ordered(text, tokens):
    at = 0
    for token in tokens:
        found = text.find(token, at)
        if found < 0:
            return False
        at = found + len(token)
    return True


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    names = ("ZhurongConfig.cs", "ZhurongWeaponConfig.cs", "ZhurongFlameProjectile.cs", "ZhurongCombat.cs",
             "ZhurongPatches.cs", "ZhurongFlameFx.cs", "ZhurongRuntime.cs", "ZhurongBlueprint.cs",
             "ZhurongAcquisitionPersistence.cs", "ZhurongMingQuest.cs")
    files = dict((n, read(BASE + n)) for n in names)
    missing = [n for n, v in files.items() if v is None]
    if missing:
        print("FAIL ZhurongWiringGuard\n  [File] 缺少 " + ", ".join(missing))
        return 1

    compile_list = read("compile_official.bat") or ""
    for n in names:
        require("Integration\\NewWeapons\\Zhurong\\" + n in compile_list, "[编译] compile_official.bat 缺少 " + n)
    require("Integration\\Items\\DonorItems.cs" in compile_list, "[编译] compile_official.bat 缺少 DonorItems.cs")

    config = compact(files["ZhurongConfig.cs"])
    for token, message in (
            ("publicconstintTypeId=BossRushItemIds.ZhurongFlamethrower;", "TypeId 走 BossRushItemIds"),
            ("internalstaticreadonlyZhurongAmmoProfileSmallProfile=newZhurongAmmoProfile(3,7f,false);", "小能量弹 3 股 / 7 米"),
            ("internalstaticreadonlyZhurongAmmoProfileLargeProfile=newZhurongAmmoProfile(5,10f,true);", "大型能量弹 5 股 / 10 米"),
            ("publicconstfloatAdsRangeMultiplier=1.45f;", "瞄准射程 ×1.45"),
            ("publicconstfloatDamagePerStream=8f;", "每股 8 伤害"),
            ("publicconstfloatShotsPerSecond=9f;", "每秒 9 发"),
            ("publicconstintCapacity=45;", "弹匣 45"),
            ("publicconstfloatReloadSeconds=3.4f;", "换弹 3.4 秒"),
            ("publicconstfloatHipSprayAngle=34f;", "腰射扇面 34°"),
            ("publicconstfloatPenetrate=2f;", "穿透 2"),
            ("publicconstfloatIgniteChance=0.35f;", "点燃 35%"),
            ("publicconstintSmallCellTypeId=650;", "小能量弹 650"),
            ("publicconstintEnhancedSmallCellTypeId=1162;", "强化小能量弹 1162"),
            ("publicconstintLargeCellTypeId=918;", "大型能量弹 918")):
        require(token in config, "[数值] " + message)
    for token, message in (
            ("publicconstfloatHipStreamJitter=12f;", "每股摆动 12°"),
            ("publicconstfloatHipStreamSpan=HipSprayAngle-HipStreamJitter;", "中心线扇面 = 画面扇面 − 摆动"),
            ("publicconstfloatHipScatterBase=HipStreamJitter/HipScatterFactor;", "腰射散布基础值 = 摆动 ÷ 倍数"),
            ("publicconstfloatAdsScatterBase=HipStreamJitter*0.5f/AdsScatterFactor;", "瞄准摆动减半")):
        require(token in config, "[判定] " + message)
    weapon = compact(files["ZhurongWeaponConfig.cs"])
    for token, message in (
            ('{"ShotAngle",ZhurongConfig.HipStreamSpan}', "ShotAngle 只排中心线"),
            ('{"ScatterFactor",ZhurongConfig.HipScatterFactor}', "腰射散布倍数"),
            ('{"ScatterFactorADS",ZhurongConfig.AdsScatterFactor}', "瞄准散布倍数"),
            ('{"DefaultScatter",ZhurongConfig.HipScatterBase}', "腰射散布默认值"),
            ('{"MaxScatter",ZhurongConfig.HipScatterBase}', "腰射散布上限与默认相同"),
            ('{"DefaultScatterADS",ZhurongConfig.AdsScatterBase}', "瞄准散布默认值"),
            ('{"MaxScatterADS",ZhurongConfig.AdsScatterBase}', "瞄准散布上限与默认相同")):
        require(token in weapon, "[判定] " + message)
    require(ordered(compact(files["ZhurongRuntime.cs"]),
                    ["floathalfAngle=(agent.ShotAngle+agent.CurrentScatter)*0.5f;",
                     "fx.Update(muzzle,aim,firing,profile.Molten,range,halfAngle,"]),
            "[判定] 画面半角按实时的 ShotAngle + CurrentScatter 画")
    require("returnbulletTypeId==LargeCellTypeId?LargeProfile:SmallProfile;"
            in body_of(files["ZhurongConfig.cs"], "internal static ZhurongAmmoProfile ProfileFor(int bulletTypeId)"),
            "[数值] 只有大型能量弹走 5 股，其余（含强化小能量弹）按小能量弹")
    item_ids = compact(read("Config/ConfigItemIds.cs"))
    require("publicconstintZhurongFlamethrower=500221;" in item_ids, "[TypeID] ZhurongFlamethrower = 500221")
    require("publicconstintZhurongBlueprint=500222;" in item_ids, "[TypeID] ZhurongBlueprint = 500222")
    require("VendorNpcId" not in config and "ShellCost" not in config, "[来路] 折翎兵器架的常量已撤")

    # Wiki 写的数字与配置一致（中英页都钉）
    wiki = {
        "WikiContent/zh/equipment/equipment__zhurong_flamethrower.md": ["**3 股**", "**7 米**", "**5 股**", "**10 米**", "**45%**",
                                                                        "**35%**", "**2 个**", "**9 发**", "**45**", "**3.4 秒**",
                                                                        "约 34°", "**龙鳞里的火**", "**1 枚逆鳞**", "**4 个赤核碎片**",
                                                                        "**4 个高级武器零件**", "**20,000**"],
        "WikiContent/en/equipment/equipment__zhurong_flamethrower.md": ["**3 streams**", "**7 m**", "**5 streams**", "**10 m**",
                                                                        "**45%**", "**35%**", "**2**", "**9 shots**", "**45**",
                                                                        "**3.4 s**", "about 34°", "**Fire in the Scale**",
                                                                        "**1 Reverse Scale**", "**4 Crimson Core Fragments**",
                                                                        "**4 Advanced Weapon Parts**", "**20,000**"],
    }
    for path, tokens in wiki.items():
        text = read(path)
        require(text is not None, "[Wiki] 缺少 " + path)
        for token in tokens if text else []:
            require(token in text, "[Wiki] " + path + " 缺少与配置一致的「" + token + "」")

    combat = files["ZhurongCombat.cs"]
    apply = body_of(combat, "internal static void ApplyAmmoProfile(Item gunItem, int bulletTypeId)")
    require('gunItem.Stats.GetStat("ShotCount");' in apply and "shotCount.BaseValue=streams;" in apply,
            "[结算] ApplyAmmoProfile 按弹种写 ShotCount 基础值")
    require("Range" not in apply.replace("ProfileFor", ""), "[结算] ApplyAmmoProfile 不碰射程基础值（重铸过的射程不能被冲掉）")
    adjust = body_of(combat, "internal static void AdjustStream(ItemAgent_Gun agent, ref ProjectileContext context)")
    require(ordered(adjust, ["intstreams=agent.ShotCount;", "floatshare=streams>profile.Streams?(float)profile.Streams/streams:1f;",
                             "agent.Damage*damageMultiplier*agent.CharacterDamageMultiplier*share;"]),
            "[结算] 多出来的股数平分伤害（加弹效果不翻倍）")
    require(ordered(adjust, ["floatrangeScale=profile.Range/ZhurongConfig.SmallProfile.Range;",
                             "if(agent.IsInAds)rangeScale*=ZhurongConfig.AdsRangeMultiplier;", "context.distance*=rangeScale;"]),
            "[结算] 射程按弹种缩放、瞄准再拉长")
    require(ordered(adjust, ["floatigniteChance=agent.BuffChance;",
                             "if(context.buff!=null&&context.buffChance>0f&&context.buffChance<igniteChance)context.buffChance=igniteChance;"]),
            "[结算] 点燃几率统一按枪面板，只往上补（官方小能量弹的 buffChanceMultiplier 只有 0.6）")

    # 结算时机：Init 之前改好，Init 后置（丧尸奖励 / 云蚋预判 / 半掩体）叠的东西留得住
    patches = files["ZhurongPatches.cs"]
    patches_compact = compact(patches)
    require('[HarmonyPatch(typeof(Projectile),"Init",newType[]{typeof(ProjectileContext)})]' in patches_compact,
            "[时机] Projectile.Init 前置点名带 ProjectileContext 的重载")
    init_prefix = body_of(patches, "private static void Prefix(ref ProjectileContext _context)")
    require(ordered(init_prefix, ["if(!ZhurongCombat.HasPendingStream)return;", "ZhurongCombat.AdjustPendingStream(ref_context);"]),
            "[时机] Init 前置先判有没有登记，再按引用结算这一股")
    require("ZhurongCombat.BeginStream(__instance);" in patches_compact and "ZhurongCombat.EndStream();" in patches_compact,
            "[时机] ShootOneBullet 前置登记、后置清登记")
    require("___projInst" not in patches_compact and "stream.context=" not in compact(combat),
            "[时机] 不在 ShootOneBullet 之后改 projInst（会覆盖丧尸模式挂在 Init 后置上的穿甲奖励）")
    require(ordered(body_of(combat, "internal static void AdjustPendingStream(ref ProjectileContext context)"),
                    ["ItemAgent_Gunagent=pendingShooter;", "pendingShooter=null;", "context.fromWeaponItemID!=ZhurongConfig.TypeId",
                     "ReferenceEquals(context.fromGunItemSetting,agent.GunItemSetting)", "AdjustStream(agent,refcontext);"]),
            "[时机] 一股只结算一次；武器编号或枪设置对不上的弹原样放行")

    # 撞墙：hitFx 不能是空（官方会退回金属弹火星），转发体转发一次就销毁
    projectile = files["ZhurongFlameProjectile.cs"]
    projectile_compact = compact(projectile)
    require("hitFx.SetValue(copy,GetImpactTemplate());" in projectile_compact and "hitFx.SetValue(copy,null)" not in projectile_compact,
            "[撞墙] 火焰弹的 hitFx 是撞墙转发体，不是 null")
    require(ordered(body_of(projectile, "private void Awake()"),
                    ["ZhurongRuntime.OnFlameImpact(transform.position,transform.forward);", "Destroy(gameObject);"]),
            "[撞墙] 转发体把撞墙点交给运行时后自毁")
    require(ordered(body_of(projectile, "private static GameObject GetImpactTemplate()"),
                    ["impactHolder.SetActive(false);", "impactTemplate.transform.SetParent(impactHolder.transform,false);",
                     "impactTemplate.AddComponent<ZhurongFlameImpact>();"]),
            "[撞墙] 转发体模板挂在失活父物体下（模板自己的 Awake 不跑）")
    require("UnityEngine.Object.Destroy(impactHolder);" in body_of(projectile, "internal static void ResetStaticCaches()"),
            "[撞墙] 卸载路径销毁转发体模板")
    factors = body_of(combat, "private static void ResolveAmmoFactors(Item bullet, out float damageMultiplier, out float armorPiercingGain)")
    require(ordered(factors, ["bullet.TypeID==ZhurongConfig.EnhancedSmallCellTypeId", "return;", "EnsureBaseline();",
                              "damageMultiplier=baselineDamageMultiplier;"]),
            "[结算] 强化小能量弹用自身系数，其余统一按官方小能量弹")
    require("ItemAssetsCollection.GetPrefab(ZhurongConfig.SmallCellTypeId);" in body_of(combat, "private static void EnsureBaseline()"),
            "[结算] 基准系数读官方小能量弹 650")

    runtime = files["ZhurongRuntime.cs"]
    require(ordered(body_of(runtime, "internal static void Subscribe()"), ["if(isSubscribed)return;", "isSubscribed=true;"]),
            "[订阅] 私有布尔幂等订阅")
    sub = body_of(runtime, "internal static void Subscribe()")
    unsub = body_of(runtime, "internal static void Unsubscribe()")
    for handler in ("OnHoldChanged", "OnAnyDead", "OnSceneLoadingStarted", "OnSceneLoadingFinished",
                    "OnLevelBeginInitializing", "OnAfterLevelInitialized"):
        require("+=" + handler + ";" in sub, "[订阅] Subscribe 订阅 " + handler)
        require("-=" + handler + ";" in unsub, "[订阅] Unsubscribe 退订 " + handler)
    require(unsub.endswith("ResetStaticCaches();"), "[订阅] 退订后清状态")
    require("Deactivate();" in body_of(runtime, "internal static void ResetStaticCaches()"), "[生命周期] 清缓存先撤驱动")
    require("NewWeaponEquipState.IsHolding(ZhurongConfig.TypeId)" in body_of(runtime, "private static bool IsUsableOwner(CharacterMainControl player)"),
            "[门控] 只在主角实际手持时绑定（AGENTS 4.12）")
    deactivate = body_of(runtime, "private static void Deactivate()")
    require("oldAgent.OnShootEvent-=shotHandler;" in deactivate and "oldSetting.onHurtEnemyEvent.RemoveListener(hurtHandler);" in deactivate,
            "[生命周期] 撤驱动时退订枪上的开火与命中事件")

    host = compact(read("Integration/NewWeapons/Common/NewWeaponRuntime.cs"))
    for token, message in (("ZhurongRuntime.Subscribe();", "订阅"), ("ZhurongRuntime.SetupForScene();", "换场景重置"),
                           ("ZhurongRuntime.Unsubscribe();", "退订"), ("ZhurongRuntime.ResetStaticCaches();", "运行时清缓存"),
                           ("ZhurongPatches.ResetStaticCaches();", "补丁清缓存"), ("ZhurongCombat.ResetStaticCaches();", "结算清缓存"),
                           ("ZhurongWeaponConfig.ResetStaticCaches();", "配置清缓存"),
                           ("ZhurongFlameProjectile.ResetStaticCaches();", "火焰弹清缓存"),
                           ("ZhurongOfficialFire.ResetStaticCaches();", "官方火焰材质清引用"),
                           ("TryConfigureLoaded(ZhurongConfig.TypeId,ZhurongConfig.BaseName,ZhurongWeaponConfig.TryConfigure)", "已加载物品补配置")):
        require(token in host, "[生命周期] NewWeaponRuntime " + message)
    require('RegisterGunRuntimeConfiguredItem(ZhurongConfig.TypeId,item=>ZhurongWeaponConfig.TryConfigure(item,ZhurongConfig.BaseName),"祝融喷火器",ZhurongWeaponConfig.RefreshAmmoProfileAfterRestore);'
            in host, "[恢复] 读档 / 重铸恢复后按已装弹刷新每发股数")
    require("ZhurongWeaponConfig.RegisterEquipmentConfigurator();" in compact(read("Integration/EquipmentConfiguratorBootstrap.cs")),
            "[工厂] 枪械配置器在装备工厂处理前登记")
    require("ZhurongWeaponConfig.InjectLocalization();" in compact(read("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs")),
            "[本地化] 内容注册时注入中英名与说明")
    localization = body_of(files["ZhurongWeaponConfig.cs"], "public static void InjectLocalization()")
    require("ZhurongBlueprint.InjectLocalization();" in localization and "ZhurongMingQuest.InjectLocalizations();" in localization,
            "[本地化] 蓝图名称说明与小明任务文案随语言重注入")

    # 画面对齐焚天龙铳：喷流借官方火，手持与陈列柜挂同一套枪身火
    fx = files["ZhurongFlameFx.cs"]
    require("ZhurongOfficialFire.Resolve();" in body_of(fx, "private void Build(Transform parent)"), "[画面] 建喷流前先借官方火焰材质")
    resolve = body_of(fx, "internal static void Resolve()")
    require(ordered(resolve, ["ItemAssetsCollection.GetPrefab(ZhurongConfig.FireAk47TypeId);", "Fireball=ChildMaterial(gun.muzzleFxPfb,FireChild);",
                              "Buffburn=gun.buff;", "BurnFlame=renderer!=null?renderer.sharedMaterial:null;", "Spark=ChildMaterial(burnFx,SparkChild);"]),
            "[画面] 火球取带火 AK-47 枪口火，火焰与火星取它的燃烧效果")
    require("DragonBreathWeaponConfig.TryAddFireEffectsToGraphic(gun.gameObject);" in body_of(runtime_src(), "private static void Bind(CharacterMainControl player, ItemAgent_Gun gun)"),
            "[画面] 手持时枪身挂焚天龙铳同款烟、火星与暖光")
    require("newShowcaseWeaponEffectEntry(ZhurongConfig.TypeId,DragonBreathWeaponConfig.TryAddFireEffectsToGraphic)"
            in compact(read("Integration/Reforge/ReforgeDataPersistence.cs")), "[画面] 陈列柜上同样挂枪身火")

    # 来路：小明的任务 590218
    quest = files["ZhurongMingQuest.cs"]
    quest_compact = compact(quest)
    require("internalconstintQuestId=590218;" in quest_compact and "GiverId=(int)QuestGiverID.Ming," in quest_compact,
            "[来路] 任务 590218 挂在小明身上")
    require(ordered(body_of(quest, "private bool CanOffer()"), ["!data.Accepted&&!data.Completed", "AchievementTracker.TotalDragonKingKills>0", "InBase()"]),
            "[来路] 击败过龙皇、本槽没接没交、在基地才可接")
    require("TypeIds=new[]{ReverseScaleConfig.TotemTypeId},Count=1," in quest_compact, "[来路] 提交一枚逆鳞")
    require(ordered(quest_compact, ["RewardItems=new[]",
                                    "newOfficialQuestItemStack(ZhurongConfig.TypeId,1)", "newOfficialQuestItemStack(ZhurongBlueprint.TypeId,1)"]),
            "[来路] 奖励枪一把、蓝图一张")
    require("!persistence.BeginDelivery(collectAssets)" in body_of(quest, "private bool BeginDelivery(Func<bool> collectAssets, out string message)"),
            "[来路] 交付事务接住资产采集器")
    require(ordered(body_of(quest, "public override void OnUpdate(float deltaTime, float unscaledDeltaTime)"),
                    ["if(!InBase()||!EnsureData())return;", "ZhurongBlueprintShop.Sync(data.Completed&&!data.FormulaUnlocked);"]),
            "[来路] 交过任务、没登记时小明货架补蓝图，登记后撤下")
    require("ZhurongFormula.Remove();" in body_of(quest, "public override void OnDestroy()"), "[生命周期] 模块销毁时撤回配方")
    persistence = files["ZhurongAcquisitionPersistence.cs"]
    persistence_compact = compact(persistence)
    require('internalconststringStorageKey="BossRush_Zhurong_Acquisition_v1";' in persistence_compact, "[存档] 分槽键名")
    require("boolIBossRushSaveBatchSource.HasSnapshotObligation{get{returnassetCollector!=null;}}" in persistence_compact
            and "voidIBossRushSaveBatchSource.OnPhysicalSaveSucceeded(){assetCollector=null;}" in persistence_compact,
            "[存档] 采集义务留到物理保存成功")
    require(ordered(body_of(persistence, "internal void EndDelivery(bool committed)"), ["if(!committed)assetCollector=null;", "RequestFlush();"]),
            "[存档] 交付没成才放下采集器")
    registration = compact(read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs"))
    require(registration.count("host.Register(newZhurongMingQuest());") == 1, "[生命周期] 小明的任务模块唯一登记")

    # 蓝图与配方
    blueprint = files["ZhurongBlueprint.cs"]
    blueprint_compact = compact(blueprint)
    require("internalconstintOfficialBlueprintTypeId=286;" in blueprint_compact, "[蓝图] 克隆官方「蓝图：AK-47」")
    require("if(formula!=null)formula.formulaID=FormulaId;" in body_of(blueprint, "private static void Configure(Item item)"),
            "[蓝图] 配方号改成本 Mod 的")
    build = body_of(blueprint, "internal static CraftingFormula Build()")
    for token, message in (("formula.result=newCraftingFormula.ItemEntry{id=ZhurongConfig.TypeId,amount=1};", "产出一把喷火器"),
                           ("formula.tags=new[]{WorkbenchTag};", "工作台武器配方标签"), ("money=0L,", "不要钱"),
                           ("newCost.ItemEntry{id=ReverseScaleConfig.TotemTypeId,amount=ReverseScaleCount}", "要一枚逆鳞"),
                           ("formula.unlockByDefault=false;", "默认不解锁")):
        require(token in build, "[配方] " + message)
    for token, message in (('internalconststringWorkbenchTag="WorkBenchAdvanced";', "工作台标签"),
                           ("internalconstintReverseScaleCount=1;", "逆鳞 1"), ("internalconstintFlamingCoreCount=4;", "赤核碎片 4"),
                           ("internalconstintWeaponPartsCount=4;", "高级武器零件 4"),
                           ("internalconstfloatShopPriceFactor=20f;", "补货价 = 价值 × 20"), ("internalconstintItemValue=1000;", "蓝图价值 1000"),
                           ('internalconststringMingMerchantId="Merchant_Ming";', "补货只挂小明")):
        require(token in blueprint_compact, "[配方] " + message)
    for target, message in (('[HarmonyPatch(typeof(CraftingManager),"UnlockFormula")]', "解锁前置挂在官方 UnlockFormula"),
                            ('[HarmonyPatch(typeof(CraftingManager),"IsFormulaUnlocked")]', "解锁查询后置挂在官方 IsFormulaUnlocked"),
                            ('[HarmonyPatch(typeof(FormulasRegisterView),"OnSubmitButtonClicked")]', "登记前置挂在官方登记按钮")):
        require(target in blueprint_compact, "[配方] " + message)
    require(ordered(body_of(blueprint, "private static bool Prefix(string formulaID)"),
                    ["if(formulaID!=ZhurongBlueprint.FormulaId)returntrue;", "ZhurongMingQuest.TryUnlockFormula();", "returnfalse;"]),
            "[配方] 本配方的解锁不进官方 Crafting/UnlockedFormulaIDs")
    require(ordered(body_of(blueprint, "private static void Postfix(string value, ref bool __result)"),
                    ["if(__result||value!=ZhurongBlueprint.FormulaId)return;", "ZhurongMingQuest.FormulaUnlocked;"]),
            "[配方] 解锁状态按 Mod 事实回答")
    require(ordered(body_of(blueprint, "private static bool Prefix(FormulasRegisterView __instance)"),
                    ["ZhurongMingQuest.CanUnlockFormulaNow)returntrue;", "returnfalse;"]),
            "[配方] 事实写不进时登记按钮拦下，蓝图不被收走")
    plans = compact(read("Integration/BossRushDynamicItemRegistry.cs"))
    require("returnZhurongBlueprint.EnsureRuntimeRegistration();}},BossRushItemIds.ZhurongBlueprint);" in plans,
            "[蓝图] 进注册计划（重启后背包里的蓝图不退化）")

    # 折翎的兵器架已撤
    require(read(BASE + "ZhurongShop.cs") is None and "ZhurongShop.cs" not in compile_list, "[来路] 兵器架源码已删")
    require("Zhurong" not in compact(read("Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcInteractable.cs")),
            "[来路] 折翎的交互组不再挂兵器架")

    try:
        with io.open(os.path.join(ROOT, "Assets", "Data", "DuckNpcs.json"), "r", encoding="utf-8-sig") as fh:
            data = json.load(fh)
        npcs = data.get("npcs", data) if isinstance(data, dict) else data
        zheling = next((n for n in npcs if n.get("id") == "sky_zheling"), None)
        require(zheling is not None and not ((zheling.get("permanent") or {}).get("shop")),
                "[来路] DuckNpcs.json sky_zheling 不开店（兵器架已撤）")
        require("500221" not in json.dumps(zheling or {}), "[来路] 折翎的蓝图里不再提这把枪")
        for shell_npc in ("sky_bellkeeper",):
            row = next((n for n in npcs if n.get("id") == shell_npc), None)
            shell_shop = ((row or {}).get("permanent") or {}).get("shop") or {}
            require(row is not None and not shell_shop.get("discountsByLevel"),
                    "[来路] " + shell_npc + " 只收贝壳、按固定枚数结算，不能登记 discountsByLevel")
    except (OSError, ValueError) as exc:
        errors.append("[来路] DuckNpcs.json 读不出: " + str(exc))
    blacklist = read("Assets/Data/LootBlacklist.json") or ""
    require("500221" in blacklist and "500222" in blacklist, "[来路] 枪和蓝图进掉落黑名单，不进随机奖池")
    fallback = compact(read("Config/LootBlacklistRegistry.cs"))
    require("BossRushItemIds.ZhurongFlamethrower" in fallback and "BossRushItemIds.ZhurongBlueprint" in fallback,
            "[来路] 黑名单硬编码 fallback 同步")

    if errors:
        print("FAIL ZhurongWiringGuard")
        for error in errors:
            print("  - " + error)
        return 1
    print("PASS ZhurongWiringGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
