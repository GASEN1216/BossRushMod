"""Frost/Thunder set bonuses must have scoped triggers and paired cleanup.

2026-09-06 扩展（龙王级重做 + 开放获取）：
- 雷霆反震的 CreateExplosion 必须显式传 canHurtSelf=false，且伤害走 buff/effect 通道；
- 雷噬 / 霜噬（2026-09-20 起改为普攻附带）只在 Health.OnHurt 回调里过滤与调度，
  结算延后到协程，并有内置冷却与重入门控；击杀不再触发任何套装技能；
- 两套装各只保留一个 Health.OnDead 订阅点（同文件 += / -= 配对）；
- 停用时销毁眼光 / 霜雾 / 电弧池；场景重载先停用再重查（官方每图重建 CharacterItem）；
- 眼光按头盔取位置：四套以前共用头骨前 (±0.08, 0.15, 0.2)，全埋在头盔和鸭头里看不见（2026-12-24）；
- 获取路径：专属掉落格已接进特殊掉落协程，叮当商店四件齐全，Config 设了售价与天气防护。
"""

from pathlib import Path
import re
import sys
from cs_source_util import clean_source
from IntegrationLeafOwnershipGuard import body, compact, ordered


FROST = Path("Integration/Bonus/FrostSetBonus.cs")
FROST_NOVA = Path("Integration/Bonus/FrostSetBonus_Nova.cs")
THUNDER = Path("Integration/Bonus/ThunderSetBonus.cs")
THUNDER_STORM = Path("Integration/Bonus/ThunderSetBonus_Storm.cs")
VISUALS = Path("Integration/Bonus/SetBonusVisuals.cs")
EYE_GLOW = Path("Integration/Bonus/SetBonusFx.cs")
MANAGER = Path("Integration/Bonus/SetBonusManager.cs")
BRIDGE = Path("Integration/Bonus/SetBonusRuntimeHostBridge.cs")
REGISTRATION = Path("ModBehaviourRuntimeModules.cs")
INTEGRATION_LIFECYCLE = Path("Integration/BossRushIntegration_StartAndScene.cs")
EQUIPMENT_HOOKS = Path("Integration/IntegrationHostCompatibility.cs")
PLACEHOLDER = Path("Integration/Bonus/SetBonusPlaceholderRegistry.cs")
FACTORY = Path("Integration/EquipmentFactory.cs")
CONFIG = Path("Integration/Config/FrostThunderSetConfig.cs")
SET_LOOT = Path("Integration/Bonus/SetBonusBossDropHandler.cs")
ON_DEAD_PATCH = Path("Patches/Combat/CharacterOnDeadPatch.cs")
SPECIAL_LOOT = Path("LootAndRewards/LootAndRewards.cs")
GOBLIN = Path("Integration/Affinity/NPCs/GoblinAffinityConfig.cs")


def fail(message: str) -> int:
    print("SetBonusLifecycleGuard: FAIL - " + message)
    return 1


def require(text: str, snippets, label: str) -> int:
    for snippet in snippets:
        if snippet not in text:
            return fail(label + " missing snippet -> " + snippet)
    return 0


def eye_glow_problem(source: str) -> str:
    """每顶带眼光的头盔都要有自己的位置，且落在那顶头盔看得见的地方（头骨坐标，隔离副本里量的）。"""
    text = clean_source(source)
    eyes = {name: tuple(float(v) for v in xyz) for name, *xyz in re.findall(
        r"Vector3 (\w+Eye) = new Vector3\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f\);", text)}
    find = compact(body(text, "private static void FindEyes("))
    for helmet, eye in (("DragonKingConfig.DRAGON_KING_HELM_TYPE_ID", "DragonKingEye"),
                        ("DragonDescendantConfig.DRAGON_HELM_TYPE_ID", "DragonEye"),
                        ("FrostThunderSetConfig.THUNDER_HELMET_ID", "ThunderEye")):
        if "id==" + helmet + "?" + eye not in find:
            return "眼光没有给这顶头盔单独的位置 -> " + helmet
    if "id!=FrostThunderSetConfig.FROST_HELMET_ID" not in find or "face.eyePart" not in find:
        return "霜冠露着脸，眼光要跟着玩家捏脸的眼睛走"
    # 盔面和鸭脸在这些点上的深度：再往里就又埋进去了
    for eye, x, z in (("DragonKingEye", 0.12, 0.27), ("DragonEye", 0.15, 0.19), ("ThunderEye", 0.06, 0.24), ("DuckEye", 0.15, 0.15)):
        if eye not in eyes or eyes[eye][0] < x or eyes[eye][2] < z:
            return "眼光又埋回头盔或脸里 -> " + eye + " " + str(eyes.get(eye))
    create = compact(body(text, "internal static GameObject Create("))
    if "FindEyes(character,head,outleft,outright);glow.Build(left-LightAt,right-LightAt," not in create:
        return "亮点要用 FindEyes 算出来的位置"
    return ""


def main() -> int:
    for path in (FROST, FROST_NOVA, THUNDER, THUNDER_STORM, VISUALS, MANAGER, BRIDGE, REGISTRATION, INTEGRATION_LIFECYCLE, EQUIPMENT_HOOKS, PLACEHOLDER, FACTORY, CONFIG, SET_LOOT, ON_DEAD_PATCH, SPECIAL_LOOT, GOBLIN):
        if not path.exists():
            return fail("missing source file -> " + path.as_posix())

    frost = FROST.read_text(encoding="utf-8")
    frost_nova = FROST_NOVA.read_text(encoding="utf-8")
    thunder = THUNDER.read_text(encoding="utf-8")
    thunder_storm = THUNDER_STORM.read_text(encoding="utf-8")
    visuals = VISUALS.read_text(encoding="utf-8")
    manager = MANAGER.read_text(encoding="utf-8")
    bridge = BRIDGE.read_text(encoding="utf-8") + Path("Integration/IntegrationHostCompatibility.cs").read_text(encoding="utf-8")
    registration = REGISTRATION.read_text(encoding="utf-8")
    integration_lifecycle = INTEGRATION_LIFECYCLE.read_text(encoding="utf-8")
    equipment_hooks = EQUIPMENT_HOOKS.read_text(encoding="utf-8")
    placeholder = PLACEHOLDER.read_text(encoding="utf-8")
    factory = FACTORY.read_text(encoding="utf-8")
    config = CONFIG.read_text(encoding="utf-8")
    set_loot = SET_LOOT.read_text(encoding="utf-8")
    on_dead_patch = ON_DEAD_PATCH.read_text(encoding="utf-8")
    special_loot = SPECIAL_LOOT.read_text(encoding="utf-8")
    goblin = GOBLIN.read_text(encoding="utf-8")

    # 八个原 partial 路径都归同一 RuntimeModule。主宿主只留旧入口薄桥；
    # 单实例注册、初始化、原冲刺 Tick 槽和注册/清理顺序必须继续成立。
    module_sources = (FROST, FROST_NOVA, THUNDER, THUNDER_STORM, VISUALS, MANAGER,
                      Path("Integration/Bonus/DragonSetBonus.cs"), Path("Integration/Bonus/DragonSetBonus_Dash.cs"))
    for path in module_sources:
        source = clean_source(path.read_text(encoding="utf-8"))
        if "internal partial class SetBonusRuntimeModule" not in source:
            return fail(path.as_posix() + " must remain a SetBonusRuntimeModule partial")
        if "public partial class ModBehaviour" in source:
            return fail(path.as_posix() + " still carries ModBehaviour partial state")
    if "internal partial class SetBonusRuntimeModule : BossRushRuntimeModuleBase" not in clean_source(
            Path("Integration/Bonus/DragonSetBonus.cs").read_text(encoding="utf-8")):
        return fail("DragonSetBonus.cs must declare the SetBonusRuntimeModule base class")
    rc = require(bridge, (
        "public override string ModuleName { get { return \"SetBonus\"; } }",
        "public override void OnAwake(ModBehaviour owner)",
        "private Coroutine StartSetBonusCoroutine(IEnumerator routine)",
        "_owner.StartCoroutine(tracked)",
        "private void StopSetBonusCoroutine(Coroutine coroutine)",
        "_owner.StopCoroutine(coroutine)",
        "setBonusRuntime.RegisterDragonSetEvents();",
        "setBonusRuntime.UnregisterDragonSetEvents();",
        "setBonusRuntime.RegisterSetBonusEvents();",
        "setBonusRuntime.UnregisterSetBonusEvents();",
        "setBonusRuntime.UpdateDragonDash();",
        "setBonusRuntime.HasSetBonusElementHealing",
        "config.enableDragonDash",
    ), "set bonus host bridge")
    if rc:
        return rc
    owner_bridge = clean_source(BRIDGE.read_text(encoding="utf-8-sig"))
    destroy = body(owner_bridge, "public override void OnDestroy()")
    ordered(destroy, ["if (destroyed) return;", "destroyed = true;", "UnregisterDragonSetEvents();",
                      "UnregisterSetBonusEvents();", "StopOwnedSetBonusCoroutines();", "CancelDragonDash();",
                      "ResetSetBonusReflectionCaches();", "_owner = null;"], "independent set owner cleanup")
    schedule = body(owner_bridge, "private Coroutine StartSetBonusCoroutine(IEnumerator routine)")
    ordered(schedule, ["routine == null || destroyed", "ownedCoroutines.Add(tracked);", "_owner.StartCoroutine(tracked)"], "owned set coroutine scheduling")
    assert "return routine.Current;" in owner_bridge, "coroutine wrapper must preserve Current (including nested yields)"
    assert "owner.ownedCoroutines.Remove(this);" in body(owner_bridge, "public void Dispose()"), "completed coroutine must release ownership"
    stop = body(owner_bridge, "private void StopOwnedSetBonusCoroutines()")
    ordered(stop, ["ownedCoroutines.CopyTo(pending);", "_owner.StopCoroutine(tracked.Handle);", "tracked.Dispose();"], "set task cancellation")
    if "setBonusRuntime = new SetBonusRuntimeModule();" not in registration or "runtimeModuleHost.Register(setBonusRuntime);" not in registration:
        return fail("SetBonusRuntimeModule must be registered once from its stored host instance")
    if "UpdateDragonDash();" not in equipment_hooks:
        return fail("TickEquipmentAbilityRuntime must retain its original UpdateDragonDash slot")
    start_body = integration_lifecycle.split("void Start_Integration()", 1)[1].split("void OnDestroy_Integration()", 1)[0]
    stop_body = integration_lifecycle.split("void OnDestroy_Integration()", 1)[1]
    if start_body.find("RegisterDragonSetEvents();") < 0 or start_body.find("RegisterSetBonusEvents();") < 0 or not (
            start_body.find("RegisterDragonSetEvents();") < start_body.find("RegisterSetBonusEvents();")):
        return fail("integration start must keep Dragon registration before Frost/Thunder registration")
    if stop_body.find("UnregisterDragonSetEvents();") < 0 or stop_body.find("UnregisterSetBonusEvents();") < 0 or not (
            stop_body.find("UnregisterDragonSetEvents();") < stop_body.find("UnregisterSetBonusEvents();")):
        return fail("integration cleanup must keep Dragon unregistration before Frost/Thunder unregistration")

    # 反射槽位事件缺失时，等级事件仍独立订阅；它必须能独立退订。
    dragon = Path("Integration/Bonus/DragonSetBonus.cs").read_text(encoding="utf-8")
    if "private bool dragonLevelEventRegistered = false;" not in dragon:
        return fail("dragon level-event owner flag is missing")
    for snippet in (
        "if (dragonSetEventRegistered && dragonLevelEventRegistered) return;",
        "if (!dragonLevelEventRegistered)",
        "LevelManager.OnAfterLevelInitialized += OnLevelInitializedCheckDragonSet;",
        "if (dragonLevelEventRegistered)",
        "LevelManager.OnAfterLevelInitialized -= OnLevelInitializedCheckDragonSet;",
    ):
        if snippet not in dragon:
            return fail("dragon event cleanup missing paired independent subscription -> " + snippet)
    # 龙皇冲刺的熔浆轨迹取自龙皇特效包：穿齐才异步载入，没载好不摆红色占位；包清掉后按「包在不在」补载（2026-12-24）。
    dash = clean_source(Path("Integration/Bonus/DragonSetBonus_Dash.cs").read_text(encoding="utf-8"))
    assets = clean_source(Path("Integration/DragonKing/DragonKingAssetManager.cs").read_text(encoding="utf-8"))
    for source, signature, tokens, why in (
        (dash, "internal void UpdateDragonDash()", ("if(!dragonSetActive)return;", "if(dragonKingSetActive)EnsureDashTrailLoaded();"),
         "only the worn Dragon King set may request the dash trail bundle"),
        (dash, "internal void UpdateDragonDash()", ("if(isDragonDashing&&dragonDashCharacter==null)CancelDragonDash();", "if(!InputManager.InputActived)return;",
         "if(!(dragonKingSetActive&&isInChainDashWindow)&&Time.time-lastDashTime<currentCooldown)return;", "if(isDragonDashing)return;", "CheckChainDashInput();", "CheckDoubleTapDash();"),
         "a dash cut short by a map change must not lock dashing, direction keys pressed while a panel, text box or pause is open must not dash, and a leftover Dragon King chain window must not lift the cooldown of another set"),
        (dash, "private void CheckDoubleTapDash()", ("if(isForwardPressed&&!wasForwardPressed)", "lastBackPressTime=-999f;",
         "if(isBackPressed&&!wasBackPressed)", "lastForwardPressTime=-999f;", "if(isLeftPressed&&!wasLeftPressed)", "lastRightPressTime=-999f;",
         "if(isRightPressed&&!wasRightPressed)", "lastLeftPressTime=-999f;"),
         "pressing the opposite direction must cancel the first tap, so dodging left-right-left never dashes"),
        (dash, "private void EnsureDashTrailLoaded()", ("if(dashTrailLoading||DragonKingAssetManager.IsLoaded||DragonKingAssetManager.LoadFailedThisScene)return;",
         "IsDashTrailLoadCancelled(main))return;", "dashTrailLoading=true;", "LoadDashTrail(modPath,main).Forget();"),
         "the dash trail request must stay single-flight and O(1) once loaded"),
        (dash, "private bool IsDashTrailLoadCancelled(CharacterMainControl main)", ("return!dragonKingSetActive||main==null||main!=CharacterMainControl.Main",
         "main.Health.IsDead", "SceneLoader.IsSceneLoading"),
         "taking the set off, death and map changes must cancel the dash trail request"),
        (dash, "private async UniTaskVoid LoadDashTrail(string modPath, CharacterMainControl main)", (
         "PrepareForHeldWeapon(modPath,()=>IsDashTrailLoadCancelled(main),false);", "finally{dashTrailLoading=false;}"),
         "the dash trail request must be cancellable, skip pool warm-up and always release its flag"),
        (dash, "private void CreateLavaZone(Vector3 position)", ("GameObjecteffect=!DragonKingAssetManager.IsLoaded?null:DragonKingAssetManager.InstantiateEffect(",),
         "lava must not draw the red placeholder while the bundle is not loaded"),
        (assets, "private static bool LoadAssetBundleSync(string modBasePath, bool warmPools)", ("assetBundleRefCount++;", "if(warmPools)WarmEffectPools();", "returntrue;", "if(loadAttempted)returnloadSucceeded;"),
         "a Dragon King spawning after the set loaded the bundle must still warm its effect pools"),
        (assets, "internal static async UniTask<bool> PrepareForHeldWeapon(", ("LoadAssetBundleSync(modBasePath,false),alreadyLoaded:()=>loadedBundle!=null);", "if(!warmPools)returntrue;", "foreach(varpairininitialPoolSizes)"),
         "the dash trail request must return before pool warm-up"),
    ):
        if source.count(signature) != 1:
            return fail("dragon dash trail method missing or duplicated -> " + signature)
        text = compact(source.split(signature, 1)[1].split("\n        }", 1)[0])
        at = -1
        for token in tokens:
            at = text.find(token, at + 1)
            if at < 0:
                return fail(why + " -> " + token)

    # 说明写的是玩家真冲出去的距离（60 帧量的：龙裔 2.36 米；龙皇 4.56 米再接 2.27 米），不写设计时的 3 / 6 / 3（2026-12-25）。
    gear_text = Path("Localization/EquipmentLocalization.cs").read_text(encoding="utf-8")
    for stale in ("冲刺3米", "冲刺6米", "接一次3米", "dash 3m", "dash 6m", "a 3m dash"):
        if stale in gear_text:
            return fail("dragon set descriptions must state the distance a player really dashes -> " + stale)

    rc = require(frost, (
        "private const float FROST_SET_CLOSE_RANGE",
        "private Stat frostSetIceResistStat = null;",
        "frostSetIceResistStat = iceFactorStat;",
        "frostSetIceResistStat.RemoveModifier(frostSetIceResistModifier);",
        "if (damageInfo.fromCharacter == null) return;",
        "delta.sqrMagnitude > FROST_SET_CLOSE_RANGE * FROST_SET_CLOSE_RANGE",
        "private sealed class FrostFallbackSlowState",
        "RemoveFrostFallbackSlowModifiers(state);",
        "state.WalkSpeedStat.RemoveModifier(state.WalkSpeedModifier);",
        "state.RunSpeedStat.RemoveModifier(state.RunSpeedModifier);",
        # 2026-09-06：单一 OnDead 分派点 + 停用清理 + 冻结三级回退提炼
        "Health.OnDead += OnFrostSetAnyDead;",
        "Health.OnDead -= OnFrostSetAnyDead;",
        "TryScheduleFrostBite(health, damageInfo);",
        "DestroySetEyeLights(ref frostSetEyeLights);",
        "StopFrostMist();",
        "ResetFrostNovaState();",
        "private bool TryApplyFrostFreeze(CharacterMainControl target)",
        # 官方 AddBuff 返回 void 且有静默 no-op 路径：必须回读 buffManager，不能写死 return true
        "private static bool HasFrostFreezeBuff(CharacterMainControl target, Buff freezeBuff)",
        "return target.HasBuff(freezeBuff.ID);",
        "if (HasFrostFreezeBuff(target, freezeBuff))",
        "return ApplyFrostSetFallbackSlow(target);",
        "private bool ApplyFrostSetFallbackSlow(CharacterMainControl target)",
        "GetSetBonusElementDamagePortion(health, damageInfo, ElementTypes.ice)",
        "if (!frostSetActive || health == null) return;",
        "if (!health.IsMainCharacterHealth)",
        "if (health.IsDead) return;",
    ), "frost bonus")
    if rc:
        return rc

    rc = require(frost_nova, (
        # 普攻附带：内置冷却 + 常数伤害 + 只认玩家亲手的直接命中，三道闸缺一不可
        "if (!frostSetActive || frostBiteResolving || frostBitePending) return;",
        "if (Time.time - lastFrostBiteTime < FROST_BITE_COOLDOWN) return;",
        "frostBitePending = true;",
        "frostBitePending = false;",
        "if (damageInfo.isFromBuffOrEffect) return;",
        "if (!(damageInfo.finalDamage > 0f)) return;",
        "lastFrostBiteTime = Time.time;",
        "yield return frostBiteWait;",
        "generation != setBonusGeneration",
        "frostBiteResolving = true;",
        "frostBiteResolving = false;",
        "dmg.damageValue = FROST_BITE_DAMAGE;",
        "dmg.isFromBuffOrEffect = true;",
        "dmg.fromWeaponItemID = 0;",
        "TryApplyFrostFreeze(victim)",
    ), "frost bite")
    if rc:
        return rc

    # 伤害必须是常数，不得乘任何武器/命中伤害：否则高 DPS 武器会把套装增伤拉成主输出
    if "damageInfo.finalDamage *" in frost_nova or "damageInfo.damageValue *" in frost_nova:
        return fail("frost bite damage must not scale with the triggering hit")

    # 2026-09-20 第三轮：冷却只能在「效果真的落地」之后扣，不能在排队时先扣。
    # 判据用**位置关系**而不是子串存在性：两者在文件里都在，顺序才是不变式。
    for label, text, pending_call, cooldown_write in (
        ("frost bite", frost_nova, "StartSetBonusCoroutine(FrostBiteStep(", "lastFrostBiteTime = Time.time;"),
        ("thunder bite", thunder_storm, "StartSetBonusCoroutine(ThunderBiteStep(", "lastThunderBiteTime = Time.time;"),
    ):
        schedule_at = text.find(pending_call)
        cooldown_at = text.find(cooldown_write)
        if schedule_at < 0 or cooldown_at < 0:
            return fail(label + " missing schedule/cooldown anchors")
        if cooldown_at < schedule_at:
            return fail(label + " must commit its cooldown inside the resolution step, not before StartCoroutine")
        if text.count(cooldown_write) != 1:
            return fail(label + " cooldown must be written exactly once (resolution step only)")

    # 旧代数必须先退出，不能清掉新激活请求的 pending；结算自身也要挡重复交付。
    for name, text, state, cooldown, effect in (
        ("Frost", frost_nova, "frost", "FROST_BITE_COOLDOWN", "SpawnSetBurst("),
        ("Thunder", thunder_storm, "thunder", "THUNDER_BITE_COOLDOWN", "ScanSetBonusEnemies("),
    ):
        signature = "private IEnumerator " + name + "BiteStep("
        source = clean_source(text)
        if signature not in source:
            return fail(name + " bite resolution method missing")
        step = re.sub(r"\s+", " ", source.split(signature, 1)[1].split("\n        }", 1)[0])
        anchors = (
            "if (!" + state + "SetActive || generation != setBonusGeneration) yield break;",
            state + "BitePending = false;",
            "if (Time.time - last" + name + "BiteTime < " + cooldown + ") yield break;",
            effect,
        )
        positions = [step.find(anchor) for anchor in anchors]
        if min(positions) < 0 or positions != sorted(positions):
            return fail(name + " bite must validate generation before releasing pending, then recheck cooldown before effects")
        if step.count(state + "BitePending = false;") != 1:
            return fail(name + " bite resolution may release only its current pending request")

    # 雷噬扫不到别的敌人 = 不造成任何伤害，此时不得扣冷却
    storm_step = thunder_storm.split("private IEnumerator ThunderBiteStep(", 1)[1]
    empty_scan_at = storm_step.find("if (count <= 0) yield break;")
    storm_cooldown_at = storm_step.find("lastThunderBiteTime = Time.time;")
    if empty_scan_at < 0 or storm_cooldown_at < 0 or storm_cooldown_at < empty_scan_at:
        return fail("thunder bite must skip the cooldown when the scan finds nobody")

    # 反击冻结：冷却只能在 TryApplyFrostFreeze 返回 true 的分支里扣
    counter_body = frost.split("// 2) 反击冻结", 1)[1].split("catch (Exception e)", 1)[0]
    freeze_at = counter_body.find("if (TryApplyFrostFreeze(damageInfo.fromCharacter))")
    counter_cooldown_at = counter_body.find("lastFrostTriggerTime = Time.time;")
    if freeze_at < 0 or counter_cooldown_at < 0 or counter_cooldown_at < freeze_at:
        return fail("frost counter must consume its cooldown only after the freeze actually lands")

    rc = require(thunder, (
        "private Stat thunderSetElecResistStat = null;",
        "thunderSetElecResistStat = elecFactorStat;",
        "thunderSetElecResistStat.RemoveModifier(thunderSetElecResistModifier);",
        "if (damageInfo.fromCharacter == null) return;",
        "object.ReferenceEquals(damageInfo.fromCharacter, player)",
        # 2026-09-06：单一 OnDead 分派点 + 反震延后一帧 + buff/effect 通道 + 停用清理
        "Health.OnDead += OnThunderSetAnyDead;",
        "Health.OnDead -= OnThunderSetAnyDead;",
        "TryScheduleThunderBite(health, damageInfo);",
        "StartSetBonusCoroutine(ThunderCounterStep(player, damageInfo.fromCharacter, setBonusGeneration));",
        "dmg.isFromBuffOrEffect = true;",
        "dmg.fromWeaponItemID = 0;",
        "DestroySetEyeLights(ref thunderSetEyeLights);",
        "DestroySetArcPool();",
        "ResetThunderChainState();",
        "GetSetBonusElementDamagePortion(health, damageInfo, ElementTypes.electricity)",
        "if (!thunderSetActive || health == null) return;",
        "if (!health.IsMainCharacterHealth)",
        "if (health.IsDead) return;",
    ), "thunder bonus")
    if rc:
        return rc

    # 反震爆炸必须显式 canHurtSelf=false：官方默认 true 时 selfTeam=Teams.all，玩家自己必吃这一下
    explosion_calls = re.findall(r"CreateExplosion\((.*?)\);", thunder, re.S)
    if not explosion_calls:
        return fail("thunder bonus no longer calls CreateExplosion")
    for call in explosion_calls:
        args = [part.strip() for part in call.split(",")]
        if len(args) < 6 or args[-1] != "false":
            return fail("thunder counter CreateExplosion must pass canHurtSelf=false explicitly")
    # 雷电反震用 flash（闪光）而不是 normal（火焰系爆炸）：normal 在实机上是一团火
    if "ExplosionFxTypes.flash" not in thunder:
        return fail("thunder counter must use ExplosionFxTypes.flash, not the fire-flavoured normal explosion")

    rc = require(thunder_storm, (
        # 普攻附带：内置冷却 + 常数伤害 + 只认玩家亲手的直接命中，三道闸缺一不可
        "if (!thunderSetActive || thunderBiteResolving || thunderBitePending) return;",
        "if (Time.time - lastThunderBiteTime < THUNDER_BITE_COOLDOWN) return;",
        "thunderBitePending = true;",
        "thunderBitePending = false;",
        "if (damageInfo.isFromBuffOrEffect) return;",
        "if (!(damageInfo.finalDamage > 0f)) return;",
        "lastThunderBiteTime = Time.time;",
        "yield return thunderBiteWait;",
        "generation != setBonusGeneration",
        "thunderBiteResolving = true;",
        "thunderBiteResolving = false;",
        # 命中目标本身不再吃套装伤害（否则等于直接给武器加伤）
        "ScanSetBonusEnemies(origin, THUNDER_BITE_RADIUS, struckTarget, THUNDER_BITE_MAX_TARGETS)",
        "dmg.damageValue = THUNDER_BITE_DAMAGE;",
        "dmg.isFromBuffOrEffect = true;",
        "dmg.fromWeaponItemID = 0;",
        "private void StopThunderAmbientArcLoop()",
    ), "thunder bite")
    if rc:
        return rc

    # 伤害必须是常数，不得乘任何武器/命中伤害
    if "damageInfo.finalDamage *" in thunder_storm or "damageInfo.damageValue *" in thunder_storm:
        return fail("thunder bite damage must not scale with the triggering hit")

    # 只有一跳：被电死的目标不得再起第二段（击杀自续清场是旧设计的病灶）
    if thunder_storm.count("StartSetBonusCoroutine(ThunderBiteStep(") != 1:
        return fail("ThunderBiteStep must be started exactly once (no chain continuation)")

    # 主角死亡也必须作废已排队的延时技能；只清冷却会让旧伤害在死后/复活后执行。
    for name, source in (("Frost", frost), ("Thunder", thunder)):
        death_body = source.split("private void On" + name + "SetAnyDead(", 1)[1]
        death_body = death_body.split("}", 1)[0]
        if "BumpSetBonusGeneration();" not in death_body:
            return fail(name + " player death must invalidate pending spells")

    # 击杀不再触发任何套装技能：OnDead 分派器只剩主角分支
    for name, source in (("Frost", frost), ("Thunder", thunder)):
        death_body = source.split("private void On" + name + "SetAnyDead(", 1)[1].split("\n        }", 1)[0]
        if "TrySchedule" in death_body:
            return fail(name + " kills must no longer schedule set bonus spells")

    for name, text in (("thunder_storm", thunder_storm), ("frost_nova", frost_nova), ("visuals", visuals)):
        if "Health.OnDead +=" in text or "Health.OnHurt +=" in text:
            return fail("only ThunderSetBonus.cs / FrostSetBonus.cs may subscribe Health events (paired += / -= in one file) -> " + name)

    rc = require(visuals, (
        "private bool TryResolveSetBonusEnemyTarget(Health target, DamageInfo info, out CharacterMainControl victim, out Vector3 position)",
        "if (target.IsMainCharacterHealth) return false;",
        "if (ModBehaviour.IsModeHRunInProgressSafe()) return false;",
        "if (info.fromCharacter == null || !info.fromCharacter.IsMainCharacter) return false;",
        "if (PetNestCompanionAgent.IsCompanionHealth(target)) return false;",
        "if (!Team.IsEnemy(info.fromCharacter.Team, resolved.Team)) return false;",
        "Team.IsEnemy(player.Team, character.Team)",
        "private void DestroySetArcPool()",
        "private void DestroySetEyeLights(ref SetEyeLightState state)",
        # 电弧池是独立 MonoBehaviour：宿主只留门面，不把 LineRenderer 细节堆回 ModBehaviour
        "BossRush.Common.Effects.SetBonusArcPool.Create()",
    ), "set bonus visuals")
    if rc:
        return rc

    rc = require(manager, (
        "private bool setBonusLevelEventRegistered = false;",
        "if (setBonusEventRegistered && setBonusLevelEventRegistered) return;",
        "LevelManager.OnAfterLevelInitialized += OnLevelInitializedCheckSetBonus;",
        "LevelManager.OnAfterLevelInitialized -= OnLevelInitializedCheckSetBonus;",
        "DeactivateFrostSetBonus();",
        "DeactivateThunderSetBonus();",
        "private void CheckSetBonusStatus(CharacterMainControl character, bool announce = true)",
        "CheckSetBonusStatus(main, false);",
    ), "set bonus manager")
    if rc:
        return rc

    if "if (!setBonusEventRegistered) return;" in manager:
        return fail("unregister still returns before level-event cleanup")

    # 场景重载：先停用两套再重查（官方每图重建 CharacterItem，旧 Modifier / 视觉已作废）
    level_start = manager.find("private void OnLevelInitializedCheckSetBonus()")
    level_body = manager[level_start:level_start + 1200] if level_start >= 0 else ""
    frost_idx = level_body.find("DeactivateFrostSetBonus();")
    thunder_idx = level_body.find("DeactivateThunderSetBonus();")
    check_idx = level_body.find("CheckSetBonusStatus(main, false);")
    if min(frost_idx, thunder_idx, check_idx) < 0 or not (frost_idx < check_idx and thunder_idx < check_idx):
        return fail("OnLevelInitializedCheckSetBonus must deactivate both sets before re-checking")

    rc = require(factory, (
        "public static bool TryBindLoadedEquipmentModel(Item itemPrefab, string modelBaseName)",
        'SetAgentUtilityPrefab(itemPrefab, "EquipmentModel", modelAgent);',
        "InjectItemGraphicForEquipment(itemPrefab, modelAgent, true);",
    ), "equipment factory resource-model binding")
    if rc:
        return rc

    rc = require(config, (
        'private const string FROST_HELMET_BASE = "FrostCrown_Helmet";',
        'private const string FROST_ARMOR_BASE = "IceArmor_Armor";',
        'private const string THUNDER_HELMET_BASE = "ThunderHorn_Helmet";',
        'private const string THUNDER_ARMOR_BASE = "ThunderArmor_Armor";',
        "public static bool TryConfigure(Item item, string baseName)",
        "public static bool TryConfigureByTypeId(Item item)",
        "EquipmentFactory.TryBindLoadedEquipmentModel(item, modelBaseName);",
        # 2026-09-06：售价（商店价格 = Value × 耐久比 × priceFactor）与天气防护走幂等路径
        "item.Value = SET_PIECE_VALUE;",
        '"StormProtection" : "ColdProtection"',
        "public const int SET_PIECE_UNLOCK_LEVEL",
    ), "frost/thunder config")
    if rc:
        return rc

    rc = require(placeholder, (
        "RuntimeItemFallback.Ensure(typeId, prefabName,",
        "existing => FrostThunderSetConfig.TryConfigureByTypeId(existing)",
        "FrostThunderSetConfig.TryConfigureByTypeId(clone);",
    ), "set bonus placeholder fallback-delegation")
    if rc:
        return rc

    # 获取路径：走 Harmony OnDead 前缀（原版地图也能掉），不是奖励箱专用协程。
    # defer 协议的四处接线由 ExtraBossDropDeferGuard 逐条断言，这里只钉住入口与身份判定。
    rc = require(on_dead_patch, (
        "SetBonusBossDropHandler.TryHandleSetBonusBossDeath(__instance);",
    ), "on-dead patch wiring")
    if rc:
        return rc

    rc = require(set_loot, (
        'private const string StormZoneBossNameKeyPrefix = "Cname_StormBoss";',
        'private const string BlueBossNameKey = "Cname_Boss_Blue";',
        "FrostThunderSetConfig.THUNDER_HELMET_ID",
        "FrostThunderSetConfig.FROST_HELMET_ID",
        "BossRushDynamicItemRegistry.HasRegisteredPrefabWithoutEnsuring(typeId)",
        "ItemAssetsCollection.InstantiateSync(typeId);",
        "internal static void ResetStaticCaches()",
    ), "set bonus loot")
    if rc:
        return rc

    # roll 结果必须在死亡帧定下并随 pending 携带：三条消费通道（进箱 / 落地 / characterItem 回退）
    # 必须发同一件，不能到消费时再摇一次。
    if "Dictionary<CharacterMainControl, int> pendingBossRushLootboxDrops" not in set_loot:
        return fail("set bonus loot must remember the rolled TypeID per boss in the pending table")

    shop_start = goblin.find("public List<ShopItemEntry> GetShopItems()")
    shop_body = goblin[shop_start:shop_start + 3000] if shop_start >= 0 else ""
    for type_id in ("FROST_HELMET_ID", "FROST_ARMOR_ID", "THUNDER_HELMET_ID", "THUNDER_ARMOR_ID"):
        if "FrostThunderSetConfig." + type_id not in shop_body:
            return fail("goblin shop missing set piece -> " + type_id)

    problem = eye_glow_problem(EYE_GLOW.read_text(encoding="utf-8"))
    if problem:
        return fail(problem)

    print("SetBonusLifecycleGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
