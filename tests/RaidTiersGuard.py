"""Guard: RaidTiers 12-tier progressive raid invariants, compile registration, O(1) idle gates, and StormSurge crystal baseline."""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))

from compile_list import parse_compile_sources, read_compile_text
from cs_source_util import clean_source


RAID_TIER_SOURCES = (
    "RaidTiers/RaidTierConfig.cs",
    "RaidTiers/RaidTierPersistence.cs",
    "RaidTiers/RaidTierHellfireVfx.cs",
    "RaidTiers/RaidTierHud.cs",
    "RaidTiers/RaidTierTrialHost.cs",
    "RaidTiers/RaidTierEnemyScaling.cs",
    "RaidTiers/RaidTierLootRuntime.cs",
    "RaidTiers/RaidTierRuntimeModule.cs",
    "RaidTiers/RaidTierSelectionUI.cs",
    "RaidTiers/RaidTierWritModal.cs",
    "DebugAndTools/F3GameplayValidationRaidTiers.cs",
)


def read_clean(rel: str) -> str:
    path = ROOT / rel
    if not path.is_file():
        return ""
    return clean_source(path.read_text(encoding="utf-8-sig"))


def method_body(source: str, signature: str) -> str:
    at = source.find(signature)
    if at < 0:
        return ""
    brace = source.find("{", at)
    if brace < 0:
        return ""
    depth = 0
    for i in range(brace, len(source)):
        ch = source[i]
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return source[brace + 1 : i]
    return ""


def compact(text: str) -> str:
    return re.sub(r"\s+", "", text)


def main() -> int:
    errors = []

    compiled = set(parse_compile_sources(read_compile_text()))
    for rel in RAID_TIER_SOURCES:
        if rel not in compiled:
            errors.append("compile_official.bat 未登记 " + rel)
        src = read_clean(rel)
        if not src:
            errors.append("缺少源码文件 " + rel)
            continue
        if rel.startswith("RaidTiers/") and "ModBehaviour.Instance" in src:
            errors.append(rel + " 不允许引用 ModBehaviour.Instance（AGENTS §4.15）")

    scaling = read_clean("RaidTiers/RaidTierEnemyScaling.cs")
    scaling_compact = compact(scaling)
    if (
        "[HarmonyPatch(typeof(CharacterSpawnerRoot),nameof(CharacterSpawnerRoot.AddCreatedCharacter))]"
        not in scaling_compact
        or "[HarmonyPostfix,HarmonyPriority(Priority.Low)]" not in scaling_compact
    ):
        errors.append("RaidTierOfficialBuffPatch 必须以 Priority.Low 后置 CharacterSpawnerRoot.AddCreatedCharacter")

    for entry_sig in (
        "internal static void OnOfficialSpawned(",
        "internal static void OnModGarrison(",
        "internal static void OnNamedBoss(",
        "internal static void OnMapBoss(",
        "internal static void OnBestiaryMember(",
    ):
        body = compact(method_body(scaling, entry_sig))
        if "!RaidTierRuntimeModule.IsAnyTierPotentiallyActive)return;" not in body:
            errors.append("RaidTierEnemyScaling." + entry_sig + " 缺少未激活 O(1) 早返")

    selection = read_clean("RaidTiers/RaidTierSelectionUI.cs")
    gate = compact(method_body(selection, "internal static bool IsNormalRaidMapSelection()"))
    if (
        "BossRushMapSelectionHelper.IsBossRushSelectionActive()" not in gate
        or "ZombieModeMapSelectionHelper.IsZombieSelectionActive()" not in gate
    ):
        errors.append("RaidTierSelectionUI.IsNormalRaidMapSelection 必须同时排除 BossRush 与丧尸模式选图")

    loot = read_clean("RaidTiers/RaidTierLootRuntime.cs")
    for fn in (
        "internal static void OnCharacterDead(",
        "private static void OnOfficialCrateLootStart(",
        "internal static void NotifyModBoxFirstOpened(",
    ):
        body = compact(method_body(loot, fn))
        if "inttier=RaidTierRuntimeModule.ActiveTier;if(tier<=0" not in body:
            errors.append("RaidTierLootRuntime." + fn + " 缺少 tier <= 0 O(1) 早返")

    host = read_clean("RaidTiers/RaidTierTrialHost.cs")
    if not compact(method_body(host, "internal void Tick(")).startswith("if(!IsActive||activeTier<=0)return;"):
        errors.append("RaidTierTrialHost.Tick 第一句必须对非激活 / 0 档 O(1) 早返")

    runtime = read_clean("RaidTiers/RaidTierRuntimeModule.cs")
    awake = compact(method_body(runtime, "public override void OnAwake("))
    destroy = compact(method_body(runtime, "public override void OnDestroy("))
    evacuation = compact(method_body(runtime, "private void OnEvacuated("))
    if (
        "LevelManager.OnEvacuated+=OnEvacuated;" not in awake
        or "LevelManager.OnEvacuated-=OnEvacuated;" not in destroy
        or "if(!ReferenceEquals(trackedLevel,LevelManager.Instance))return;" not in evacuation
        or "RaidTierPersistenceService.RecordExtracted(activeMapId,TrialTier);" not in evacuation
        or "privateintTrialTier{get{returnactiveTier>0?activeTier:followedTier;}}" not in compact(runtime)
        or "RaidTierPersistenceService.RecordExtracted(" in compact(method_body(runtime, "public override void OnUpdate("))
    ):
        errors.append("撤离记录需由本次出击的官方撤离事件提交，并在宿主销毁时退订")

    body_spawn = compact(method_body(host, "private static async UniTask<CharacterMainControl> SpawnAffixBodyAsync("))
    apply_scaling = compact(method_body(scaling, "private static void ApplyNow("))
    if (
        "clone.nameKey=AffixBodyNameKey;clone.isBoss=false;clone.dropBoxOnDead=false;" not in body_spawn
        or "character=awaitclone.CreateCharacterAsync(" not in body_spawn
        or "RaidTierEnemyScaling.TryScaleImmediate(character,attachAffixes:false);" not in body_spawn
        or "if(attachAffixes&&ArenaTrials.Active!=null&&ArenaTrials.Active.IsRaidMode)" not in apply_scaling
    ):
        errors.append("词缀衍生单位需用独立的非首领预设，并跳过首领与精英词缀登记")

    overtime_update = compact(method_body(scaling, "internal static void ApplyOvertimeStep("))
    damage = compact(method_body(scaling, "private static void ApplyDamage("))
    if (
        "RaidTierEnemyScaling.ApplyOvertimeStep(activeTier,steps);" not in compact(method_body(host, "internal void Tick("))
        or "overtimeTargets.Add(mark);" not in apply_scaling
        or "ApplyDamage(c,mark,tier,RaidTierTrialHost.OvertimeSteps);" not in apply_scaling
        or "ApplyDamage(character,mark,tier,steps);" not in overtime_update
        or damage.find("RuntimeStatModifierTracker.RemoveAll(mark.DamageRecords,") < 0
        or damage.find("RuntimeStatModifierTracker.RemoveAll(mark.DamageRecords,") > damage.find("RuntimeStatModifierTracker.TryAdd(character,")
    ):
        errors.append("超时每过一档需覆盖场上存量敌人的既有伤害修饰，新敌人沿用最新档")

    stalker_tick = compact(method_body(host, "private void TickStalkerSquad("))
    stalker_spawn = compact(method_body(host, "private async UniTaskVoid SpawnStalkerSquadAsync("))
    if (
        "stalkersSpawned<StalkerSquadSize&&!spawningStalkers&&unscaledTime>=nextStalkerSpawnTime" not in stalker_tick
        or "nextStalkerSpawnTime=unscaledTime+StalkerRetrySeconds;" not in stalker_tick
        or "stalkers.Add(hunter);stalkersSpawned++;" not in stalker_spawn
        or "finally{" not in stalker_spawn
        or "if(generation==stalkerGeneration)spawningStalkers=false;" not in stalker_spawn
        or "brain.SetNoticedToTarget(player.mainDamageReceiver);" not in stalker_spawn
    ):
        errors.append("追猎仅登记实际生成成员，失败后允许补刷且落地后追踪玩家")

    hud = read_clean("RaidTiers/RaidTierHud.cs")
    hud_update = compact(method_body(hud, "private void Update()"))
    if "activeTier>0" not in hud_update or "if(!visible)return;" not in hud_update:
        errors.append("RaidTierHud.Update 必须包含 activeTier > 0 与 !visible 早返")

    vfx = read_clean("RaidTiers/RaidTierHellfireVfx.cs")
    if not compact(method_body(vfx, "private void Update()")).startswith("if(!running)return;"):
        errors.append("RaidTierHellfireUiFx.Update 第一句必须 if (!running) return")

    # 2026-12-22 岚潮只占几处地方：岚化首领在险境倍率之后才加血，岚晶按 BaseValue 计（不吃险境倍率以外的装备修正），
    # 两边都加过血的要折算，没被岚潮动过的首领照满倍率。
    surge = read_clean("Bestiary/StormSurge/StormSurgeField.cs")
    pick_head = compact(method_body(surge, "private void PickHead("))
    if (
        "floatafter=StormSurgeBuff.BaseValueOf(chosen,StormSurgeBuff.StatHealth);" not in pick_head
        or "BestiaryDropRules.StormedBossCrystals(after," not in pick_head
        or "Health.MaxHealth" in pick_head
    ):
        errors.append("StormSurgeField.PickHead 必须只按 StormSurgeBuff.BaseValueOf 计岚晶")
    buff = read_clean("Bestiary/StormSurge/StormSurgeBuff.cs")
    buff_head = compact(method_body(buff, "internal static bool TryBuffHead("))
    raise_boss = compact(method_body(buff, "internal static bool TryRaiseBoss("))
    over_tier = compact(method_body(buff, "private static float BossLifeOverTier("))
    if (
        "boolhealthApplied=hpMul>1.001f&&RuntimeStatModifierTracker.TryAdd(c,ZombieModeStatNames.MaxHealth,hpMul-1f,c," not in apply_scaling
        or "mark.HealthMultiplier=healthApplied?hpMul:1f;" not in apply_scaling
        or "mark.TierApplied=tier;" not in apply_scaling
    ):
        errors.append("RaidTierEnemyScaling.ApplyNow 必须记录成功挂载的险境生命倍率和档位")
    if (
        "BossLifeOverTier(c,b.Health/native)" not in buff_head
        or "BossLifeOverTier(c,StormSurgeRules.OfficialBossLife)" not in raise_boss
        or "RaidTierScaledMarkmark=c.GetComponent<RaidTierScaledMark>();if(mark==null)returnlifeFactor;" not in over_tier
        or "returnStormSurgeRules.BossLifeOverTier(lifeFactor,RaidTierConfig.BossHealthMultiplier(mark.TierApplied),mark.HealthMultiplier);" not in over_tier
    ):
        errors.append("StormSurgeBuff 首领加血必须按这只角色已有的险境倍率补差，含预设未标首领的冰原掠夺者")
    multiplier = compact(method_body(buff, "internal static float RaidHealthMultiplier("))
    if (
        "if(actualBoss)hpMul=StormSurgeBuff.RaidHealthMultiplier(c,hpMul);" not in apply_scaling
        or "if(c==null||!StormSurgeState.AfterFlip)returntierMultiplier;" not in multiplier
        or "member.Storm&&c.characterPreset!=null?StormSurgeRules.LairTierMultiplier(tierMultiplier,c.characterPreset.health,member.StormMight):tierMultiplier;" not in multiplier
        or "MapBossRules.TryRow(mark.BossId,outrow)?StormSurgeRules.DampedTier(tierMultiplier):tierMultiplier;" not in multiplier
    ):
        errors.append("StormSurgeBuff.RaidHealthMultiplier 应只对岚化巢穴主按创建强度折算，表内地图版 Boss 维持满强度折算")

    persist = read_clean("RaidTiers/RaidTierPersistence.cs")
    if (
        'internal const string StorageKey = "BossRush_RaidTiers_v1";' not in persist
        or "BossRushSlotJsonStore<" not in persist
        or "BossRushSaveCoordinatorEngine" not in persist
    ):
        errors.append("RaidTierPersistenceService 必须经 BossRushSlotJsonStore + BossRushSaveCoordinatorEngine 读写 BossRush_RaidTiers_v1")

    # 2026-12-08 CR-001/008: loot is proportional to what the body or box already holds, capped per source,
    # and never exceeds the map's quality cap (Sky Island Q6 plus its per-item value cap); neutral NPCs give nothing extra.
    loot = read_clean("RaidTiers/RaidTierLootRuntime.cs")
    for name in ("MaxExtraPerGrunt", "MaxExtraPerBoss", "MaxExtraPerCrate"):
        found = re.search(r"private const int " + name + r" = (\d+);", loot)
        if not found or not 1 <= int(found.group(1)) <= 6:
            errors.append("RaidTierLootRuntime." + name + " 必须是 1–6 的常量上限")
    proportional = compact(method_body(loot, "private static void AddProportionalLoot("))
    for token in ("intbaseCount=Mathf.Max(templateQualities.Count,minBase);",
                  "intextra=RollExtraCount(baseCount*rate,maxExtra);",
                  "intcap=Mathf.Clamp(qualityCap,1,8);"):
        if token not in proportional:
            errors.append("AddProportionalLoot 必须按已有件数 × 爆率追加并夹到上限: 缺 " + token)
    if not compact(method_body(loot, "private static int RollExtraCount(")).endswith("returnMathf.Clamp(guaranteed,0,maxExtra);"):
        errors.append("RollExtraCount 必须把追加件数夹到 maxExtra")
    templated = compact(method_body(loot, "private static void AddTemplatedItems("))
    if "intq=Mathf.Clamp(Mathf.Max(sample,floorQuality),1,capQuality);" not in templated:
        errors.append("AddTemplatedItems 必须按已有件品质取样并夹到地图上限")
    if "SkyIslandLootTables.AllowedInPool(" not in method_body(loot, "private static int PickSafeGeneralItemId("):
        errors.append("PickSafeGeneralItemId 在天空岛必须守单件价值上限（SkyIslandLootTables.AllowedInPool）")
    on_dead = compact(method_body(loot, "internal static void OnCharacterDead("))
    if "if(!Team.IsEnemy(Teams.player,c.Team))return;" not in on_dead or "ActiveMapQualityCap()" not in on_dead:
        errors.append("OnCharacterDead 必须排除中立角色并使用地图品质上限")
    if "Mathf.Min(Mathf.Clamp(qualityCap,1,8),ActiveMapQualityCap())" not in compact(method_body(loot, "internal static void NotifyModBoxFirstOpened(")):
        errors.append("NotifyModBoxFirstOpened 必须同时守箱子自身上限与地图上限")

    # CR-007: from tier VI on, the escort is added on top of the boss's existing affix; it never replaces it.
    escort = compact(method_body(read_clean("RaidTiers/RaidTierTrialHost.cs"), "internal static void EnsureEscortOnRaidBearer("))
    if "bearer.Affixes.Add(ArenaAffix.Escort);" not in escort or "]=ArenaAffix.Escort" in escort or "RemoveAt(" in escort:
        errors.append("EnsureEscortOnRaidBearer 必须在原有词缀之上追加护卫，不得替换")

    # CR-006: a subscene switch inside the same map keeps the session (no curse re-roll, stalkers or overtime reset).
    update = compact(method_body(read_clean("RaidTiers/RaidTierRuntimeModule.cs"), "public override void OnUpdate("))
    if "if(!inRaid){if(IsSameLevelSubsceneLoad())return;EndCurrentSession();return;}" not in update:
        errors.append("RaidTierRuntimeModule.OnUpdate 必须先判同图子场景加载，再结束险境会话")

    if errors:
        print("RaidTiersGuard: FAIL")
        for err in errors:
            print("  - " + err)
        return 1

    print("RaidTiersGuard: PASS (11 compiled sources, O(1) gates, StormSurge baseline, SlotJsonStore, proportional capped loot, escort append, subscene keep)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
