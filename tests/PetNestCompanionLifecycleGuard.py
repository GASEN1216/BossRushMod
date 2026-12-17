#!/usr/bin/env python3
"""
PetNestCompanionLifecycleGuard — 遗种巢随从局内生命周期守卫（实施计划 步骤 6）。

不变式：
- 入场/退场/清理成对且幂等：所有路径（切图、重伤、关开关、宿主销毁、静态复位）
  都走同一个 CleanupOnce 入口；
- **零常驻**：出战席位为空时连门控都不查、不分配；局内至多一次 CreateCharacterAsync；
- 异步生成必须在 await 之后重验 owner / scene generation / 玩家引用；
- 半成品 handle 必须在 finally 里回收，不得留在场上；
- 独立背包在共同激活入口绑定崽，回收前封存；生产不再借官方宠物席位；
- 旧 Dev 借席探针的容量 Modifier 挂**玩家**的 CharacterItem（官方 PetProxy 读的是玩家 stat），
  且必须用 ModifierType.Add（PetCapcity 是格子数，不是百分比）；
- 官方 stat key 拼写必须是 PetCapcity（少一个 a），改成 PetCapacity 会静默失效；
- 清场豁免与敌对性安全网都认得随从（AGENTS.md 4.5 安全网不得误伤玩家方随从）；
- 阵营取主人实际阵营而不是硬编码 Teams.player（Mode E 会换玩家阵营）；
- 幼体必须经既有净化入口去掉自爆技能与特殊挂件。
"""
import os
import re
import sys

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(REPO_ROOT, "tests"))

from petnest_guard_util import (  # noqa: E402
    read_petnest,
    read_text,
    repo_path,
    report,
    strip_cs_comments,
)

GUARD = "PetNestCompanionLifecycleGuard"
from cs_source_util import clean_source


def method_body(code, signature):
    start = code.find(signature)
    if start < 0:
        return None
    opening = code.index("{", start)
    depth = 0
    for end in range(opening, len(code)):
        depth += (code[end] == "{") - (code[end] == "}")
        if depth == 0:
            return code[opening:end + 1]
    return None


def check_runtime(errors):
    text = read_petnest("PetNestCompanionRuntime.cs")
    if text is None:
        errors.append("[File] 缺少 PetNest/PetNestCompanionRuntime.cs")
        return
    code = strip_cs_comments(text)

    # 零常驻：席位为空先返回
    spawn = method_body(code, "internal static void TrySpawnForScene(ModBehaviour owner, int sceneGeneration)")
    if spawn is None:
        errors.append("[入场] 缺少 TrySpawnForScene(ModBehaviour, int)")
    else:
        body = spawn
        gate_pos = body.find("PetNestModeGate.IsCompanionAllowed(")
        slot_pos = body.find("PetNestService.DeployedPet")
        if slot_pos < 0:
            errors.append("[零常驻] 必须先看出战席位")
        elif gate_pos >= 0 and slot_pos > gate_pos:
            errors.append("[零常驻] 出战席位为空时不应再查模式门控")
        if "if (HasCompanion) return;" not in body:
            errors.append("[幂等] 已有随从在场时不得重复生成")
        if "if (_spawnInFlight) return;" not in body:
            errors.append("[幂等] 生成进行中不得重入")
        if 'ReasonQueryFailed' not in body:
            errors.append("[诊断] 未能带崽必须记录原因")

    # await 之后重验
    if "IsRequestStillValid(owner, player, sceneGeneration)" not in code:
        errors.append("[异步] await 之后必须重验 owner / scene generation / 玩家引用")
    valid = re.search(r"private static bool IsRequestStillValid\([\s\S]{0,900}?\n        \}", code)
    if valid is not None:
        body = valid.group(0)
        if "sceneGeneration != _sceneGeneration" not in body:
            errors.append("[异步] 重验必须比对 scene generation")
        if "current != player" not in body:
            errors.append("[异步] 重验必须比对玩家引用")

    # 半成品 handle 回收
    if not re.search(r"finally\s*\{[\s\S]{0,400}?PetNestCompanionSpawner\.CleanupOnce\(handle\);", code):
        errors.append("[回收] 生成失败路径必须在 finally 里回收半成品 handle")

    # 清理入口唯一且幂等
    cleanup = method_body(code, "internal static void CleanupOnce()")
    if cleanup is None:
        errors.append("[清理] 缺少统一 CleanupOnce() 入口")
    else:
        body = cleanup
        for token, desc in [
            ("PetNestPetProxyBridge.ReleaseSeat()", "还席"),
            ("PetNestPetProxyBridge.RemoveCapacityBonus(", "摘容量 Modifier"),
            ("PetNestDownedHandler.CancelPendingDowned()", "取消旧角色的待处理「被打趴」"),
            ("PetNestCompanionSpawner.CleanupOnce(_handle)", "回收随从"),
        ]:
            if token not in body:
                errors.append("[清理] CleanupOnce 缺少: " + desc)
        if "_handle = null;" not in body or "_deployedPetId = null;" not in body:
            errors.append("[清理] CleanupOnce 必须在 finally 里清空引用")

    # 独立背包在战斗 / 基地共用的激活与回收入口接线，生产不再依赖官方宠物席位。
    if "PetNestPetProxyBridge.TryBorrowSeat(" in code or "PetNestPetProxyBridge.ApplyCapacityBonus(" in code:
        errors.append("[独立背包] 生产随从不得再借用官方宠物席位或修改其容量")
    spawner = strip_cs_comments(read_petnest("PetNestCompanionSpawner.cs") or "")
    activate = method_body(spawner, "internal static bool TryActivate(") or ""
    dispose = method_body(spawner, "internal static void CleanupOnce(PetNestCompanionHandle handle)") or ""
    if "attachPersonalInterfaces ? PetNestBackpack.Attach(handle.Character, pet) : null;" not in activate:
        errors.append("[独立背包] TryActivate 必须按实际崽绑定背包")
    coop = strip_cs_comments(read_petnest("PetNestCoopRuntimeModule.cs") or "")
    # 单机 2.8.x 在 allowCombat 与 attachPersonalInterfaces 之间插了 stayHome：联机调用必须用具名实参，
    # 否则按位置传的 false 会落到 stayHome 上，远端崽反而绑上房主背包。
    if "master, owner, entry.Pet, out reason, allowCombat: !entry.Base, attachPersonalInterfaces: false)" not in " ".join(coop.split()):
        errors.append("[独立背包] 远端主人实例不得绑定房主个人背包")
    if "backpack.Dispose(true);" not in dispose:
        errors.append("[独立背包] 回收随从前必须封存背包")

    # 入场重试窗口：绝大多数地图在 sceneLoaded 这一刻还没有任何 run 标志为真
    # （带 customSpawnPos 的竞技场要等协程、Mode D 有 0.5s 延迟、IsActive 要等开波），
    # 只采样一次的话随从在多数入场路径上永远进不了场
    if "internal static void TickSpawnRetry(" not in code:
        errors.append("[入场] 缺少入场重试入口 TickSpawnRetry（只采样一次会永远进不了场）")
    if "OpenSpawnRetryWindow()" not in code:
        errors.append("[入场] 切图必须开一个入场重试窗口")
    if "SpawnRetryWindowSeconds" not in code:
        errors.append("[入场] 重试窗口必须有时长上限")
    module = read_petnest("PetNestRuntimeModule.cs")
    if module is not None and "PetNestCompanionRuntime.TickSpawnRetry(" not in strip_cs_comments(module):
        errors.append("[入场] 宿主 tick 必须驱动入场重试")


def check_bridge(errors):
    text = read_petnest("PetNestPetProxyBridge.cs")
    if text is None:
        errors.append("[File] 缺少 PetNest/PetNestPetProxyBridge.cs")
        return
    code = strip_cs_comments(text)

    if 'internal const string PetCapacityStatKey = "PetCapcity";' not in code:
        errors.append("[stat key] 官方拼写是 PetCapcity（少一个 a），不得写成 PetCapacity")
    if "player.CharacterItem" not in code:
        errors.append("[容量] Modifier 必须挂玩家的 CharacterItem（官方 PetProxy 读的是玩家 stat）")
    if "new Modifier(ModifierType.Add, extraSlots, CapacityModifierSource)" not in code:
        errors.append("[容量] PetCapcity 是格子数，必须 ModifierType.Add 常量加")
    if "RemoveAllModifiersFrom(CapacityModifierSource)" not in code:
        errors.append("[容量] 必须走 source-tagged 整组摘除")
    apply_fn = re.search(r"internal static bool ApplyCapacityBonus\([\s\S]{0,1200}?\n        \}", code)
    if apply_fn is not None and "RemoveAllModifiersFrom(CapacityModifierSource);" not in apply_fn.group(0):
        errors.append("[容量] 挂之前必须先摘干净，避免切图重挂叠加")
    if not re.search(r"internal static void RemoveCapacityBonus\(CharacterMainControl player\)", code):
        errors.append("[容量] 缺少摘除入口 RemoveCapacityBonus")


def check_spawner(errors):
    text = read_petnest("PetNestCompanionSpawner.cs")
    if text is None:
        errors.append("[File] 缺少 PetNest/PetNestCompanionSpawner.cs")
        return
    code = strip_cs_comments(text)

    # 阵营取主人实际阵营
    if "Teams companionTeam = master != null ? master.Team : Teams.player;" not in code:
        errors.append("[阵营] 激活时必须取主人实际阵营（Mode E 会换玩家阵营）")
    if "handle.Character.SetTeam(companionTeam);" not in code:
        errors.append("[阵营] SetTeam 必须使用主人阵营变量")

    # 净化入口
    if 'owner.SanitizeBossRushZombieSpawn(handle.Character, "PetNestCompanion")' not in code:
        errors.append("[净化] 幼体必须经既有净化入口去掉自爆技能与特殊挂件")

    # 自定义 Boss 血脉的 runtime preset 是各自生成时才构造的角色属性，不进任何全局注册表，
    # ObjectCache 的一次性快照永远查不到 —— 直接用通用解析会让龙王/龙裔/女巫崽
    # 永远以 lineage_preset_missing 进不了场。必须走底模解析分支。
    if "internal static CharacterRandomPreset ResolveCompanionSourcePreset(" not in code:
        errors.append("[自定义血脉] 缺少幼体专用的 ResolveCompanionSourcePreset 入口")
    if "ResolveCustomLineageBasePreset(" not in code:
        errors.append("[自定义血脉] 缺少自定义 Boss 底模解析分支")
    if not re.search(
            r"clone\.nameKey = lineageKey;[\s\S]{0,400}?NeutralizeClonePreset\(clone\);", code):
        errors.append("[自定义血脉] 必须在中性化之前写入血脉 nameKey 身份戳")

    # 三个消费点都必须走 companion 解析，回退到通用解析会让自定义血脉重新失效
    for name in ("PetNestCompanionRuntime.cs", "PetNestBaseIdleSpawner.cs"):
        consumer = read_petnest(name)
        if consumer is None:
            errors.append("[File] 缺少 PetNest/" + name)
            continue
        ccode = strip_cs_comments(consumer)
        if "PetNestCompanionSpawner.ResolveSourcePreset(" in ccode:
            errors.append("[自定义血脉] " + name + " 必须用 ResolveCompanionSourcePreset")

    # 伤害归一
    if "NormalizeCombatOutput(" not in code:
        errors.append("[伤害归一] 缺少伤害归一入口")
    if "PetNestTuning.CompanionDpsShareTarget" not in code:
        errors.append("[伤害归一] 必须走 PetNestTuning.CompanionDpsShareTarget 常量")

    # 天赋必须真的挂上去，否则它只是面板上的展示文本：两只天赋完全不同的崽进局后属性一模一样
    if "internal static void ApplyPetModifiers(" not in code:
        errors.append("[养成] 缺少 ApplyPetModifiers：天赋必须真的挂成 Modifier")
    if "ApplyPetModifiers(handle.Character, pet)" not in code:
        errors.append("[养成] TryActivate 必须应用崽的天赋")
    if "PetNestPetProxyBridge.PetCapacityStatKey" not in code:
        errors.append("[养成] PetCapcity 必须跳过（官方读的是玩家 stat，挂幼体无效）")
    # 2026-12-03 起没有战痕：老存档里留着的 scars 只照原样存着，不得再扣属性
    if ".scars" in code or "ScarPercent" in code:
        errors.append("[养成] 老存档的战痕不得再影响随从属性")


def check_life(errors):
    """2026-12-03 崽的日常反应：只做表现，听「嘎嘎叫」的静态订阅有崽才有、最后一只离场就退。"""
    life = read_petnest("PetNestLife.cs")
    spawner = read_petnest("PetNestCompanionSpawner.cs")
    module = read_petnest("PetNestRuntimeModule.cs")
    if life is None or spawner is None or module is None:
        errors.append("[日常] 缺少 PetNestLife.cs 或它的接线文件")
        return
    code = strip_cs_comments(life)
    if code.count("AIMainBrain.OnSoundSpawned += HandleSound;") != 1 or code.count("AIMainBrain.OnSoundSpawned -= HandleSound;") != 1 or not re.search(r"if \(_listening\) return;\s*AIMainBrain\.OnSoundSpawned \+=", code)             or not re.search(r"Living\.Remove\(this\);\s*if \(Living\.Count > 0\) return;\s*StopListening\(\);", code):
        errors.append("[日常] 声音事件必须幂等订阅，并在最后一只崽离场时退订")
    if "PetNestLife.ResetStaticCaches()" not in strip_cs_comments(module):
        errors.append("[日常] 模块销毁必须退订并清空 PetNestLife")
    if not re.search(r"if \(!_agent\.Calm\)\s*\{[\s\S]{0,260}?_body\.Snap\(\);", code):
        errors.append("[日常] 打起来必须立刻停下小动作")
    for forbidden in (".searchedEnemy", ".SetHealth(", ".SetTeam(", "Modifier", ".SetInvincible("):
        if forbidden in code:
            errors.append("[日常] PetNestLife 只做表现，不得改战斗: " + forbidden)
    if "PetNestLife.Attach(handle.Character, pet, agent, pack, allowCombat);" not in strip_cs_comments(spawner):
        errors.append("[日常] 基地与局内出场都要挂上 PetNestLife")
    check_sniff(errors, code)


def check_sniff(errors, life_code):
    """2026-12-09 闻箱子：你开过的箱子靠官方 OnStartLoot 记，跟「嘎」同一个订阅开关；
    不得读 InteractableLootbox.Looted / Inventory——那两个 getter 会顺手建库存、触发 LootBoxLoader.Setup，等于替玩家把箱子生成了。"""
    sniff = read_petnest("PetNestSniff.cs")
    if sniff is None:
        errors.append("[闻箱子] 缺少 PetNest/PetNestSniff.cs")
        return
    code = strip_cs_comments(sniff)
    for forbidden in (".Looted", ".Inventory", "LootBoxLoader", ".Interact(", "StartLoot("):
        if forbidden in code:
            errors.append("[闻箱子] 只能看位置，不得碰箱子的库存或交互: " + forbidden)
    if "OverlapSphereNonAlloc(" not in code or "new Collider[" not in code:
        errors.append("[闻箱子] 找箱子必须用固定数组的 OverlapSphereNonAlloc")
    if life_code.count("InteractableLootbox.OnStartLoot += HandleLoot;") != 1 or life_code.count("InteractableLootbox.OnStartLoot -= HandleLoot;") != 1:
        errors.append("[闻箱子] 开箱事件必须与声音事件同开同关（各一处）")
    stop = method_body(life_code, "private static void StopListening()") or ""
    if "InteractableLootbox.OnStartLoot -= HandleLoot;" not in stop or "PetNestSniff.ResetStaticCaches();" not in stop:
        errors.append("[闻箱子] 最后一只崽离场时必须退订开箱事件并忘掉这张图的箱子")


def check_den(errors):
    """2026-12-03 窝边的崽：最亲的几只出来；只有粘人的能在基地里跟着你，有上限，随巢一起收走。
    带出门的仍只有出战席位上那一只（2026-09-20 契约）。"""
    den = clean_source(read_petnest("PetNestDen.cs") or "")
    cub = clean_source(read_petnest("PetNestDenCub.cs") or "")
    scenes = clean_source(read_petnest("PetNestDenScenes.cs") or "")
    spawner = clean_source(read_petnest("PetNestCompanionSpawner.cs") or "")
    home = method_body(den, "private static bool StaysHome(PetNestPetRecord pet)") or ""
    reconcile = method_body(den, "private void Reconcile(float now, bool near)") or ""
    spawn = method_body(den, "private async UniTaskVoid SpawnAsync(") or ""
    enable = method_body(den, "private void OnEnable()") or ""
    disable = method_body(den, "private void OnDisable()") or ""
    activate = method_body(spawner, "internal static bool TryActivate(") or ""
    pick = method_body(den, "private PetNestPetRecord PickNext()") or ""
    cling = method_body(den, "internal bool TakeCling(float now)") or ""
    trail = method_body(cub, "private void Trail(CharacterMainControl player)") or ""
    open_scenes = method_body(scenes, "internal void Open()") or ""
    close_scenes = method_body(scenes, "internal void Close()") or ""
    required = [
        (pick, "PetNestBond.Points(pet)", "前几个位置必须是跟你最亲的，不是随机的"),
        # 2026-12-09：剩下一个位置轮换，新孵的、认生的也能进家被摸到
        (pick, "RotationScore(pet, now, day)", "最后一个位置要轮换（刚回来的、新孵的、收藏的、每天轮一只）"),
        (cling, "if (clinging < MaxClinging) return true;", "同时粘着你的崽必须有上限"),
        (cub, "_den.TakeCling(now))", "粘人的必须先拿到名额才能跟着你"),
        (trail, "_movement.EnablePlayerFollow(player.transform);", "跟着你走只能经过 Trail"),
        (disable, "Scenes.Close();", "巢没了，基地里的事件必须退订"),
        (den, "PetNestDenScenes.ResetStaticCaches();", "宿主重建必须清掉上次离家的时刻"),
        (home, "pet.state == (int)PetNestPetState.OnExpedition", "派出门的崽不得留在窝边"),
        (home, "PetNestService.DeployedPet", "跟你走的崽不得在窝边再出现一只"),
        (reconcile, "!StaysHome(PetNestService.TryGetPet(_cubs[i].PetId))) Remove(i);", "不在家的崽必须收走"),
        (reconcile, "_cubs.Count >= PetNestTuning.MaxDenCubs", "窝边的崽必须有数量上限"),
        (spawn, "generation != _generation", "异步创建返回后必须重验代数"),
        (spawn, "allowCombat: false, stayHome: true", "窝边的崽必须以不战斗、不跟随的方式出场（粘人的随后另行申请名额）"),
        (spawn, "if (handle != null) PetNestCompanionSpawner.CleanupOnce(handle);", "半成品必须在 finally 里回收"),
        (enable, "AIMainBrain.OnSoundSpawned += HandleSound;", "声音事件在 OnEnable 订阅"),
        (disable, "AIMainBrain.OnSoundSpawned -= HandleSound;", "声音事件在 OnDisable 退订"),
        (disable, "Clear();", "巢没了，窝边的崽必须一起收走"),
        (activate, "if (stayHome) agent.StayPut();", "窝边的崽不得瞬移到主人身边"),
        (activate, "movement.StayHomeUnlessFollowing = stayHome;", "窝边的崽必须留在原地的活动范围"),
        (activate, "master != null && !stayHome)", "窝边的崽不得开启跟随"),
        (activate, "movement.TurnAtCorners = true;", "路线拉直后必须走到拐点跟前再转，不然一直顶着墙角"),
        (spawner, "LevelManager.Instance.IsBaseLevel) clone.showHealthBar = false;", "在家的崽头上不挂血条"),
        (cub, "now > _movedAt + 1.5f", "被挡住的崽必须停下，不得原地踏步"),
        (clean_source(read_petnest("PetNestInteractable.cs") or ""), "PetNestDen.Attach(gameObject);", "窝边必须挂在巢的交互点上"),
        (clean_source(read_petnest("PetNestRuntimeModule.cs") or ""), "PetNestDen.ResetStaticCaches()", "模块销毁必须收走窝边的崽"),
    ]
    for body, statement, message in required:
        if statement not in body:
            errors.append("[窝边] " + message)
    builder = clean_source(read_petnest("PetNestBuilder_DataEventsAndRuntime.cs") or "")
    ensure = method_body(builder, "private void EnsurePetNestFunctionPoints(GameObject buildingGO)") or ""
    repair = ensure.find("!NeedsPetNestFunctionPointRepair(buildingGO)) return;")
    if repair < 0 or repair > ensure.find("SetActive(false)"):
        errors.append("[窝边] 交互点齐全就不得再关一次开一次：窝边的崽会消失重来，回家的欢迎也没了")
    if not re.search(r"if \(_leftAt <= 0f \|\| [^{]+\)\s*\{[^}]*_homeUntil = [^}]*_downed = ", open_scenes):
        errors.append("[窝边] 真的离开过基地才算回家；巢关一下再开要接着迎")
    home_branch = re.search(r"if \(stayHome\)\s*\{\s*handle\.Activated = true;[\s\S]{0,80}?return true;", activate)
    if home_branch is None or home_branch.start() > activate.find("PetNestBackpack.Attach("):
        errors.append("[窝边] 窝边的崽不得挂背包（放生后封存失败会卡住存档）")
    if (den + cub + scenes).count("EnablePlayerFollow(") != 1:
        errors.append("[窝边] 跟着你走只能有 Trail 这一处，不得绕过名额上限")
    subscribed = re.findall(r"(\w+\.\w+) \+= (Handle\w+);", open_scenes)
    if len(subscribed) < 4:
        errors.append("[窝边] 基地里的事件必须在 Open 里订阅")
    for event, handler in subscribed:
        if "%s -= %s;" % (event, handler) not in close_scenes:
            errors.append("[窝边] 订阅了却没退订: " + event)
    for forbidden in ("PetNestBackpack", "PetNestPetProxyBridge", ".SetTeam(", ".searchedEnemy"):
        if forbidden in den + cub + scenes:
            errors.append("[窝边] 窝边的崽只做表现: " + forbidden)


def check_exemptions(errors):
    maintenance = read_text(repo_path("WavesArena", "WavesArenaRuntimeModule_EnemyMaintenance.cs"))
    if maintenance is None:
        errors.append("[File] 缺少 WavesArena/WavesArenaRuntimeModule_EnemyMaintenance.cs")
    else:
        mcode = strip_cs_comments(maintenance)
        if mcode.count("PetNestCompanionAgent.IsCompanionCharacter(c)") < 2:
            errors.append("[豁免] 两处清场入口都必须豁免遗种巢随从")
        if mcode.count("c.GetComponent<PetNestCompanionAgent>() != null") < 2:
            errors.append("[豁免] isPet 判定必须同时认 PetAI 与 PetNestCompanionAgent")
        # 既有 guard 依赖的字面量必须保留
        if mcode.count("bool isPet = false;") < 2:
            errors.append("[兼容] 不得删除既有的 isPet 字面量（DeathWraith guard 依赖它的顺序）")

    host = read_text(repo_path("WavesArena/WavesArenaRuntimeModule_LegacySpawn.cs"))
    if host is None:
        errors.append("[File] 缺少 ModBehaviour.cs")
    else:
        hcode = strip_cs_comments(host)
        if "PetNestCompanionAgent.IsCompanionCharacter(character)" not in hcode:
            errors.append("[安全网] 敌对性安全网必须豁免玩家方随从（AGENTS.md 4.5）")

    # 宿主销毁必须复位随从运行时。清理 owner 唯一化后，宿主 OnDestroy 只经
    # runtimeModuleHost.OnDestroy() 到达 PetNestRuntimeModule.OnDestroy，复位调用接在模块里。
    module = read_petnest("PetNestRuntimeModule.cs")
    if module is None:
        errors.append("[File] 缺少 PetNest/PetNestRuntimeModule.cs")
    else:
        destroy = re.search(r"public override void OnDestroy\(\)[\s\S]*?\n        \}",
                            strip_cs_comments(module))
        if destroy is None or "PetNestCompanionRuntime.ResetStaticCaches()" not in destroy.group(0):
            errors.append("[清理] 宿主销毁必须复位随从运行时（PetNestRuntimeModule.OnDestroy）")


def check_backpack(errors):
    code = clean_source(read_petnest("PetNestBackpack.cs") or "")
    opening = method_body(code, "private async UniTaskVoid OpenAsync()") or ""
    capture = method_body(code, "private bool Capture(out string error)") or ""
    dispose = method_body(code, "internal void Dispose(bool save)") or ""
    dirty = method_body(code, "private void MarkDirty()") or ""
    required = [
        (opening, "PetNestBackpackSnapshot.Decode(pet.backpackJson)", "必须解码所属崽的完整物品树"),
        (opening, "ItemAssetsCollection.GetPrefab(node.typeID) == null", "每个节点实例化前必须确认 prefab"),
        (opening, "using (PetNestBackpackRestoration restoration = new PetNestBackpackRestoration())", "恢复必须持有全部节点的短命 owner"),
        (opening, "generation != _generation || _slot != SavesSystem.CurrentSlot", "迟到的物品必须重验代数与存档槽"),
        (opening, "restoration.Transfer();", "根入袋后才能移交全部节点所有权"),
        (opening, "LootView.LootItem(_container);", "必须复用官方背包格子和拖拽界面"),
        (capture, "snapshot.Encode()", "捕获必须走显式物品树 codec"),
        (capture, "CharacterMainControl.Main != _assetOwner", "旧容器不得借新角色资产提交"),
        (dirty, "PetNestSaveCoordinator.MarkBackpackAssetsChanged();", "变更当帧必须登记资产义务"),
        (dispose, "transform.SetParent(null, true);", "封存失败必须脱离将被销毁的角色"),
        (dispose, "retained._container = _container;", "OnDestroy 失败必须把唯一容器交给新 owner"),
    ]
    for body, statement, message in required:
        if statement not in body:
            errors.append("[背包] " + message)
    if "JsonUtility" in code:
        errors.append("[背包] 官方树的连接类不可依赖 JsonUtility 自动序列化")
    restoration = clean_source(read_petnest("PetNestBackpackRestoration.cs") or "")
    create = method_body(restoration, "internal void CreateNode(ItemTreeData.DataEntry entry)") or ""
    if create.find("_owned.Add(entry.instanceID, item);") < 0 or create.find("_owned.Add(entry.instanceID, item);") > create.find("item.Variables.SetRaw("):
        errors.append("[背包] 变量恢复前必须登记本次节点所有权")
    if "LoadedEvent.FieldType != typeof(Action<Item>)" not in create or "if (onLoaded != null) onLoaded(item);" not in create:
        errors.append("[背包] 必须校验并转发官方每节点 OnItemLoaded 通知")
    cleanup = method_body(restoration, "public void Dispose()") or ""
    if "foreach (Item item in _owned.Values)" not in cleanup or "item.DestroyTree();" not in cleanup:
        errors.append("[背包] 恢复失败必须逐节点回收，包含未连接的孤儿")
    for event, handler in [("_inventory.onContentChanged", "OnContentChanged"),
                           ("_inventory.onInventorySorted", "OnInventorySorted"),
                           ("_inventory.onSetIndexLock", "OnContentChanged"),
                           ("_container.onItemTreeChanged", "OnItemTreeChanged"),
                           ("_container.onChildChanged", "OnItemTreeChanged")]:
        for op in ("+=", "-="):
            if event + " " + op + " " + handler + ";" not in code:
                errors.append("[背包] 必须成对管理事件 " + event)
    if not re.search(r"foreach \(int index in snapshot.Locks\)\s*_inventory.LockIndex\(index\);", opening):
        errors.append("[背包] 必须保留所有非负排序锁，不能随当前容量截断")
    persistence = clean_source(read_petnest("PetNestPersistence.cs") or "")
    for signature in ("private static void HandleSetFile()", "private static void HandleSaveDeleted()"):
        if "PetNestBackpack.DiscardForSlotChange();" not in (method_body(persistence, signature) or ""):
            errors.append("[背包] 切档 / 删档必须隔离旧容器，禁止写进新槽")
    ui = clean_source(read_petnest("PetNestUI.cs") or "")
    for statement in ("viewport.AddComponent<PetNestScrollRect>()", "scroll.inertia = false;",
                      "Mathf.Clamp(original.x, -1f, 1f)", "Mathf.Clamp(original.y, -1f, 1f)",
                      "finally { eventData.scrollDelta = original; }"):
        if statement not in ui:
            errors.append("[滚动] 缺少滚轮幅度约束或事件恢复: " + statement)


def main():
    errors = []
    check_runtime(errors)
    check_bridge(errors)
    check_spawner(errors)
    check_life(errors)
    check_den(errors)
    check_exemptions(errors)
    check_backpack(errors)
    return report(GUARD, errors)


if __name__ == "__main__":
    sys.exit(main())
