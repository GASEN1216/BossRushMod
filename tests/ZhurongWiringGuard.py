#!/usr/bin/env python3
"""ZhurongWiringGuard — 祝融喷火器（500221，第一件捐赠物品）的接线不变式。

1. 数值只在 ZhurongConfig：小能量弹 3 股 / 7 米、大型能量弹 5 股 / 10 米，瞄准射程 ×1.45，每股 8 伤害、每秒 9 发、
   弹匣 45、换弹 3.4 秒、穿透 2、点燃 35%；折翎好感 5 级、60 枚贝壳。中英 Wiki 页写的数字与这里一致。
2. 结算：ApplyAmmoProfile 只改 ShotCount 基础值（射程不动基础值，重铸过的射程不被冲掉）；AdjustStream 里
   多出来的股数平分伤害（丧尸模式加弹不翻倍）、射程按弹种与瞄准缩放；650 / 918 都按官方小能量弹系数，1162 用它自己的；
   点燃几率统一按枪面板（官方 650 的 buffChanceMultiplier 只有 0.6），只往上补。
   时机：ShootOneBullet 前置登记、Projectile.Init 前置按引用改 context，不在 ShootOneBullet 后置改 projInst——
   否则丧尸模式挂在 Init 后置上的穿甲奖励会被覆盖、云蚋预判读到的是没放大的射程。
3. 生命周期（AGENTS 4.6 / 4.12）：唯一 owner 是 ZhurongRuntime，私有布尔幂等订阅、Unsubscribe 全部退订；
   只在主角实际手持时绑定；NewWeaponRuntime 统一订阅 / 换场景 / 退订 / 清缓存，并登记重铸恢复后的弹种刷新。
4. 来路：折翎本人身上的「折翎的兵器架」，与钟守两只匣子共用 ReloadMetronomeTrade 的贝壳事务；
   DuckNpcs.json 里 sky_zheling 的商店登记同一件物品与 5 级门槛；不进叮当商店、进掉落黑名单。
5. 撞墙：火焰弹模板的 hitFx 是撞墙转发体（不能清成 null，否则官方退回金属弹的 BulletHitObsticleFx），转发后自毁。
6. 判定覆盖画面：官方把几股火等距排在 ShotAngle 里，每股再按官方逐发散布摆动；ShotAngle 取「画面扇面 − 摆动」、
   散布默认与上限都取「摆动 ÷ 散布倍数」，画面半角按实时的 ShotAngle + CurrentScatter 画，股与股之间不留烧不到的缝。
7. 贝壳兑换不打折：折翎与钟守按固定贝壳数结算，蓝图不登记 discountsByLevel，升级横幅与好感页签不写兑现不了的折扣。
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
             "ZhurongPatches.cs", "ZhurongFlameFx.cs", "ZhurongRuntime.cs", "ZhurongShop.cs")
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
            ("publicconstintLargeCellTypeId=918;", "大型能量弹 918"),
            ('internalconststringVendorNpcId="sky_zheling";', "卖家是折翎"),
            ("internalconstintShellCost=60;", "60 枚贝壳")):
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
    require("publicconstintZhurongFlamethrower=500221;" in compact(read("Config/ConfigItemIds.cs")), "[TypeID] ZhurongFlamethrower = 500221")

    # Wiki 写的数字与配置一致（中英页都钉）
    wiki = {
        "WikiContent/zh/equipment/equipment__zhurong_flamethrower.md": ["**3 股**", "**7 米**", "**5 股**", "**10 米**", "**45%**",
                                                                        "**35%**", "**2 个**", "**9 发**", "**45**", "**3.4 秒**",
                                                                        "**5 级**", "**60 枚贝壳**", "约 34°"],
        "WikiContent/en/equipment/equipment__zhurong_flamethrower.md": ["**3 streams**", "**7 m**", "**5 streams**", "**10 m**",
                                                                        "**45%**", "**35%**", "**2**", "**9 shots**", "**45**",
                                                                        "**3.4 s**", "**affinity level 5**", "**60 seashells**",
                                                                        "about 34°"],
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
                           ("TryConfigureLoaded(ZhurongConfig.TypeId,ZhurongConfig.BaseName,ZhurongWeaponConfig.TryConfigure)", "已加载物品补配置")):
        require(token in host, "[生命周期] NewWeaponRuntime " + message)
    require('RegisterGunRuntimeConfiguredItem(ZhurongConfig.TypeId,item=>ZhurongWeaponConfig.TryConfigure(item,ZhurongConfig.BaseName),"祝融喷火器",ZhurongWeaponConfig.RefreshAmmoProfileAfterRestore);'
            in host, "[恢复] 读档 / 重铸恢复后按已装弹刷新每发股数")
    require("ZhurongWeaponConfig.RegisterEquipmentConfigurator();" in compact(read("Integration/EquipmentConfiguratorBootstrap.cs")),
            "[工厂] 枪械配置器在装备工厂处理前登记")
    require("ZhurongWeaponConfig.InjectLocalization();" in compact(read("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs")),
            "[本地化] 内容注册时注入中英名与说明")
    require("ZhurongShopInteractable.InjectNameLocalization();" in body_of(files["ZhurongWeaponConfig.cs"], "public static void InjectLocalization()"),
            "[本地化] 兵器架交互名随语言重注入")

    npc = read("Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcInteractable.cs")
    group = body_of(npc, "private void EnsureGroupedInteractionOptions()")
    require("npcId==ZhurongConfig.VendorNpcId" in group and "(ZhurongShopInteractablecomponent)=>component.NpcId=npcId);" in group,
            "[来路] 折翎本人身上挂兵器架")
    shop = files["ZhurongShop.cs"]
    require("ReloadMetronomeTrade.TryExchangeForShells(player,()=>CanTrade(player),BossRushItemIds.ZhurongFlamethrower,ZhurongConfig.ShellCost,"
            in body_of(shop, "private void Exchange(CharacterMainControl player)"), "[来路] 与钟守匣子共用同一条贝壳事务")
    require("returnReloadMetronomeTrade.CanTradeAt(this,npcId,ZhurongConfig.VendorNpcId,player);"
            in body_of(shop, "private bool CanTrade(CharacterMainControl player)"), "[来路] 好感门槛与在场判定走共用入口")
    require(ordered(body_of(shop, "protected override void DoInteract(CharacterMainControl character)"),
                    ["if(!CanTrade(character))return;", "BossRushConfirmDialog.Show("]),
            "[来路] 先判门槛，再弹共享确认框")

    try:
        with io.open(os.path.join(ROOT, "Assets", "Data", "DuckNpcs.json"), "r", encoding="utf-8-sig") as fh:
            data = json.load(fh)
        npcs = data.get("npcs", data) if isinstance(data, dict) else data
        zheling = next((n for n in npcs if n.get("id") == "sky_zheling"), None)
        shop_data = ((zheling or {}).get("permanent") or {}).get("shop") or {}
        items = shop_data.get("items") or []
        require(shop_data.get("unlockLevel") == 5, "[来路] DuckNpcs.json sky_zheling 商店 5 级解锁")
        require(any(i.get("typeId") == 500221 and i.get("requiredLevel") == 5 for i in items),
                "[来路] DuckNpcs.json sky_zheling 商店登记 500221（5 级）")
        for shell_npc in ("sky_zheling", "sky_bellkeeper"):
            row = next((n for n in npcs if n.get("id") == shell_npc), None)
            shell_shop = ((row or {}).get("permanent") or {}).get("shop") or {}
            require(row is not None and not shell_shop.get("discountsByLevel"),
                    "[来路] " + shell_npc + " 只收贝壳、按固定枚数结算，不能登记 discountsByLevel")
    except (OSError, ValueError) as exc:
        errors.append("[来路] DuckNpcs.json 读不出: " + str(exc))
    require("500221" in (read("Assets/Data/LootBlacklist.json") or ""), "[来路] 进掉落黑名单，不进随机奖池")
    require("BossRushItemIds.ZhurongFlamethrower" in compact(read("Config/LootBlacklistRegistry.cs")), "[来路] 黑名单硬编码 fallback 同步")

    if errors:
        print("FAIL ZhurongWiringGuard")
        for error in errors:
            print("  - " + error)
        return 1
    print("PASS ZhurongWiringGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
