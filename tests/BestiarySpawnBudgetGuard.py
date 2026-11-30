"""BestiarySpawnBudgetGuard: 百兽志环带刷怪器的结构不变式（2026-11-30 改成泰拉瑞亚式，官方刷怪根一律不碰）。

判据本身（门槛顺序、性能上限记账、刷怪环与环上取点、收回、掉落预算、挑家族）由执行回归 BestiaryRules 执行；
本守卫钉它测不到的取数与接点：

1. 不碰官方刷怪根：Bestiary/ 里只有三个 Harmony 补丁，都是只读后置：CharacterSpawnerRoot.AddCreatedCharacter、
   RandomCharacterSpawner.Init、WaveCharacterSpawner.Init。不跳过、不重放官方方法，不碰刷怪根的 created 标志或任何私有字段
   （不用 AccessTools / 反射）；刷怪器公开的点位 spawnPoints 与敌人表 randomPresetInfos 只在 Init 后置里原样转发、只读
   （不赋值、不增删、不改元素）。后置先看 BestiaryRuntimeModule.Current 判空，异常吞掉只记一次。
   BestiaryRoster 只记引用、出生位置与点位，不改官方角色的字段；只收敌人表里有家族底模（官方普通敌人）的刷怪器点位。
2. 不做运行时查找：不扫场景，官方底模只从 GameplayDataSettings.CharacterRandomPresetData 总表按名字找并缓存。
3. 每秒一次：模块每帧只做出击状态判空、出击的 Frame（专属招式的预警 / 抛物 / 区域 / 冲撞，没有在跑的时只判几个计数，
   由 BestiaryAbilityGuard 钉）与计时器递减，到点（TickSeconds = 1 秒）才 Tick；切场景只做判空。
4. 出击门控：否决的关卡按 LevelManager 缓存；不是基地、是出击图、没有模式占着地图（OtherModeActive 与
   BossRush 入场流程 HasPendingEntryFlow，审查 B1）；FieldAdventureSupport.TryGetRaid 成立、只读后置已记到官方角色
   之后才建立；主场景是接入了环带规则的官方群系；建立后每秒复查模式，占了就 Freeze。
5. 性能上限与节奏：每秒先点官方与百兽志（倒下的官方从性能上限的记账里退出，与角色列表同步压缩）、再取上限
   （原版本趟最挤处醒着的数，BestiaryCeiling，登记与倒下用同一个官方休眠半径）、超出先收回没交手的、冻结时只收回不刷，最后才问 CanSpawn；
   CanSpawn 拿到在途只数（一次只造一只）；能刷时先记下刷的时刻再发起创建，TrySpawn / Spawn 各只有一个调用点。
6. 刷点玩家走得到：玩家锚点吸不上导航面时整轮早退；只用玩家所在子场景、没弃用、在刷怪环里、离活人有间距的刷点；先过
   SpawnPositionHelper.TryResolveReachableFrom，第一次还要 FieldAdventureRoute.IsWalkable 真算路（每秒最多一次），
   通过记为已核、没过的记失败与重试时刻；吸附后的位置再判一次环。刷点都用不了时才在环上兜底取点：散列方向打到地面层、
   同一套吸附与连通、判环与间距、真算路仍与上面共用每秒一次，通过才记成已核刷点并使用。
7. 造怪六步顺序（照潮闸镇）：按掉落预算定掉不掉箱 → 在途 +1 → 克隆官方底模（名字留「(Clone)」，B7）→ 关距离休眠、
   定掉箱、调参 → 官方 CreateCharacterAsync（传点的子场景）→ 回来先查出击已关 / 冻结 / 关卡没了、玩家已走到官方 25 m 内
   → 解除距离休眠（契约 §7.1）→ Adopt（§4.5 敌对性安全网、换装走 EnemyOutfitKit）→ 克隆交给身份标记 → 入列。
   没留下的那一只在 finally 里退回预算、销毁角色与克隆，在途 -1。全模块只有这一处 CreateCharacterAsync、
   一处 dropBoxOnDead 赋值，setActiveByPlayerDistance 只赋 false。
8. 克隆归角色：只有 BestiaryMember.OnDestroy 销毁持有的克隆、只有 BestiaryRaid.Spawn 销毁没交出去的克隆。
9. 收回：按 FarNow + RecallDue（或超出上限时 OverflowRecallable）才收；收回直接停用并销毁角色，不经伤害与死亡
   （不掉东西、不算击杀），占用的掉落预算退回。倒下与收回分开计数。
10. 关闭：出击状态只经 CloseRaid 销毁；Dispose 不销毁场上的百兽志怪（模组中途卸载时留作普通敌人，B9）；模块销毁时关闭。
11. 槽位与精英带队（2026-11-30 铺到六张官方图）：挑家族前每秒取一份环境（PickContext：官方时段、官方天气、室内外、
    已刷的稀有与精英、这一秒放得下几只），Dev 场景覆盖只在 #if BOSSRUSH_DEV 里、只改这份环境；百兽志不写官方时间与天气。
    挑家族走 PickFamily(…, rareRolled, context, …)，稀有每个家族开图时掷一次。精英刷出后手下由 ContinuePack 一秒补一只：
    领队没了或超时就停，按 CanSpawnFollower 挡，刷点 TryFollowerPoint 在领队身边吸附连通、离玩家不近于官方 25 m；
    Spawn 只有 TrySpawn 与 ContinuePack 两个调用点。
12. 习性层归出击所有：BestiaryEcology 只在构造里建一个；每秒在点数与上限收回之后、冻结判断之前 Tick 一次；
    刷出入列后 OnSpawned 登记、Recall 销毁前 Forget 注销、官方角色倒下时 OnCorpse 报最后见到的位置（与官方列表同下标压缩）；
    Dispose 先关习性层（还原改过的官方 AI 字段）。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
DIR = ROOT / "Bestiary"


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
    """needles 依次出现在 body 里（每个取第一次出现的位置）。"""
    at = -1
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


def main():
    errors = []
    sources = {p.name: clean_source(p.read_text(encoding="utf-8-sig")) for p in sorted(DIR.glob("*.cs"))}
    patches = sources.get("BestiarySpawnerPatches.cs", "")
    raid = sources.get("BestiaryRaid.cs", "")
    module = sources.get("BestiaryRuntimeModule.cs", "")
    data = sources.get("BestiaryData.cs", "")
    actors = sources.get("BestiaryActors.cs", "")
    roster = sources.get("BestiaryRoster.cs", "")
    member = sources.get("BestiaryMember.cs", "")
    rules = sources.get("BestiaryRules.cs", "")
    for name in ("BestiarySpawnerPatches.cs", "BestiaryRaid.cs", "BestiaryRuntimeModule.cs", "BestiaryData.cs",
                 "BestiaryActors.cs", "BestiaryRoster.cs", "BestiaryMember.cs", "BestiaryRules.cs"):
        if name not in sources:
            errors.append("缺少 Bestiary/%s" % name)

    # 1. 不碰官方刷怪根
    patch_attrs = [(n, m) for n, s in sources.items() for m in re.findall(r"\[HarmonyPatch\(([^\]]*)\)\]", s)]
    if patch_attrs != [("BestiarySpawnerPatches.cs", "typeof(CharacterSpawnerRoot), nameof(CharacterSpawnerRoot.AddCreatedCharacter)"),
                       ("BestiarySpawnerPatches.cs", "typeof(RandomCharacterSpawner), nameof(RandomCharacterSpawner.Init)"),
                       ("BestiarySpawnerPatches.cs", "typeof(WaveCharacterSpawner), nameof(WaveCharacterSpawner.Init)")]:
        errors.append("Bestiary/ 只许有三个 Harmony 补丁：AddCreatedCharacter 与两种刷怪器 Init 的后置，实际 %s" % patch_attrs)
    if patches.count("[HarmonyPostfix]") != 3 or re.search(r"\bstatic\s+bool\s+\w+\s*\(|\breturn false\b", patches):
        errors.append("三个补丁都必须是无返回值的后置（不能跳过官方方法）")
    for name, src in sources.items():
        for banned in (r"\bHarmonyPrefix\b", r"\bPrefix\s*\(", r"\bHarmonyTranspiler\b",
                       r"\bStartSpawn\b", r"\brootCreated\b", r"\bAccessTools\b", r"\bFieldRefAccess\b", r"\bTraverse\b",
                       r"\bSetHiddenMember\b", r"\bGetField\(", r"\bBindingFlags\b"):
            if re.search(banned, src):
                errors.append("%s 出现 %s：百兽志不碰官方刷怪根（不跳过官方方法、不读写它的私有字段）" % (name, banned))
        if name != "BestiarySpawnerPatches.cs" and re.search(r"\b(randomPresetInfos|spawnPoints)\b", src):
            errors.append("%s 出现官方刷怪器的 randomPresetInfos / spawnPoints：只许 Init 后置原样转发" % name)
    init_forward = ("BestiaryRuntimeModule module = BestiaryRuntimeModule.Current; if (module == null || __instance == null) return; "
                    "BestiarySpawnerPointsForward.Forward(module, __instance.spawnPoints, __instance.randomPresetInfos);")
    for spawner in ("RandomCharacterSpawner", "WaveCharacterSpawner"):
        body = compact(method_body(patches, "private static void Postfix(%s __instance)" % spawner))
        if body != init_forward:
            errors.append("%s.Init 后置只许判空后原样转发点位与敌人表，实际: %s" % (spawner, body[:160]))
    if len(re.findall(r"\brandomPresetInfos\b", patches)) != 2 or len(re.findall(r"\bspawnPoints\b", patches)) != 2:
        errors.append("randomPresetInfos / spawnPoints 只许在两个 Init 后置里各读一次")
    forward = compact(method_body(patches, "internal static void Forward("))
    if not forward.startswith("try { module.OnOfficialSpawnerInit(points, presets, SceneManager.GetActiveScene().buildIndex); } catch (Exception e) { if (warned) return; warned = true;"):
        errors.append("点位转发只传点位、敌人表与官方口径的子场景（活动场景 build index），异常吞掉只记一次，实际: " + forward[:160])
    spawner_init = compact(method_body(module, "internal void OnOfficialSpawnerInit("))
    if spawner_init != "LevelManager level = LevelManager.Instance; if (level == null || level.IsBaseLevel) return; if (roster.Level != level) roster.Reset(level); roster.AddSpawnerPoints(points, presets, scene);":
        errors.append("刷怪器点位按 LevelManager 归档到 BestiaryRoster（基地不收、换了关卡先清空），实际: " + spawner_init)
    spawner_points = compact(method_body(roster, "internal void AddSpawnerPoints("))
    in_order(spawner_points, [
        "if (points == null || points.points == null || presets == null) return;",
        "CharacterRandomPreset preset = presets[i].randomPreset;",
        "ordinary = preset != null && BestiaryData.IsFamilyBase(preset.name);",
        "if (!ordinary) return;",
        "if (AddPoint(points.GetPoint(i), scene, false)) OfficialPoints++;",
    ], "BestiaryRoster.AddSpawnerPoints（只收有家族底模的刷怪器点位）", errors)
    for banned in (r"\b(presets|points)(\.points)?\.(Add|AddRange|Insert|Remove|RemoveAt|RemoveAll|RemoveRange|Clear|Sort|Reverse)\(",
                   r"\b(presets|points)(\.points)?\[[^\]]*\]\s*=(?!=)", r"\b(presets|points)\.\w+\s*=(?!=)",
                   r"\.randomPreset\s*=(?!=)", r"\.weight\s*=(?!=)"):
        if re.search(banned, roster):
            errors.append("BestiaryRoster 对官方刷怪器的点位与敌人表只读（%s）" % banned)
    family_base = compact(method_body(data, "internal static bool IsFamilyBase(string presetName)"))
    if "foreach (BestiaryFamily family in Catalog.Families) foreach (string name in family.Bases) names.Add(name);" not in family_base:
        errors.append("IsFamilyBase 必须按数据表里全部家族的底模名判断")
    if "familyBases = null;" not in compact(method_body(data, "internal static void ResetStaticCaches()")):
        errors.append("ResetStaticCaches 要清掉家族底模名的缓存（§4.6 静态缓存生命周期）")
    post = compact(method_body(patches, "private static void Postfix(CharacterSpawnerRoot __instance, CharacterMainControl c)"))
    if not post.startswith("BestiaryRuntimeModule module = BestiaryRuntimeModule.Current; if (module == null || c == null || __instance == null) return;"):
        errors.append("只读后置必须先取 BestiaryRuntimeModule.Current 并判空返回，实际: " + post[:120])
    if "try { module.OnOfficialCreated(c, __instance.RelatedScene); } catch (Exception e) { if (warned) return; warned = true;" not in post:
        errors.append("只读后置只转发角色与刷怪根的 RelatedScene，异常吞掉只记一次")
    if re.search(r"__instance\.\w+(\.\w+)*\s*=[^=]", patches) or re.search(r"\bc\.\w+(\.\w+)*\s*=[^=]", patches):
        errors.append("只读后置不能写刷怪根或官方角色的字段")
    created = compact(method_body(module, "internal void OnOfficialCreated(CharacterMainControl character, int scene)"))
    if "if (roster.Level != level) roster.Reset(level); roster.Add(character, scene);" not in created:
        errors.append("后置转发要按 LevelManager 归档到 BestiaryRoster（换了关卡先清空）")
    if re.search(r"\bcharacter\.\w+(\.\w+)*\s*=[^=]", roster):
        errors.append("BestiaryRoster 只记引用与出生点，不能改官方角色的字段")
    add = compact(method_body(roster, "internal void Add(CharacterMainControl character, int scene)"))
    if add != "Vector3 at = character.transform.position; Officials.Add(character); Slots.Add(Ceiling.Add(at.x, at.y, at.z, scene, SleepRadius())); if (AddPoint(at, scene, false)) OfficialPoints++;":
        errors.append("BestiaryRoster.Add 要记下官方角色、按官方休眠半径登记进性能上限（格号与角色同下标）、出生位置记成刷点，实际: " + add)
    add_point = compact(method_body(roster, "private bool AddPoint(Vector3 at, int scene, bool verified)"))
    in_order(add_point, [
        "if (Points.Count >= BestiaryRules.MaxPoints) return false;",
        "if (Points[i].Scene == scene && (Points[i].Position - at).sqrMagnitude < merge) return false;",
        "Points.Add(new BestiaryPoint { Position = at, Scene = scene, Verified = verified }); return true;",
    ], "BestiaryRoster.AddPoint（刷点有上限、按子场景 + PointMerge 去重）", errors)
    if "SetActiveByPlayerDistance sleep = SetActiveByPlayerDistance.Instance; return sleep != null && sleep.Distance > 0f ? sleep.Distance : BestiaryRules.SleepDistance;" \
            not in compact(method_body(roster, "internal static float SleepRadius()")):
        errors.append("性能上限的半径读官方距离休眠的 Distance，读不到时用默认 100 m")

    # 2. 不做运行时查找
    for name, src in sources.items():
        for banned in ("FindObjectsOfType", "FindObjectOfType", "GameObject.Find", "Resources.Load", "SkyIslandEnemySources.Named",
                       "GetComponentsInChildren"):
            if banned in src:
                errors.append("%s 不能做运行时查找：%s" % (name, banned))
    official = compact(method_body(data, "internal static CharacterRandomPreset OfficialPreset("))
    if "GameplayDataSettings.CharacterRandomPresetData" not in official or "officialPresets[presetName] = found;" not in official:
        errors.append("官方底模必须从 GameplayDataSettings.CharacterRandomPresetData 总表找，并按名字缓存")

    # 3. 每秒一次
    update = compact(method_body(module, "public override void OnUpdate("))
    if update != ("if (raid != null && raid.Level == null) CloseRaid(); if (raid != null) raid.Frame(Time.time); "
                  "tickTimer -= deltaTime; if (tickTimer > 0f) return; tickTimer = BestiaryRules.TickSeconds; Tick();"):
        errors.append("OnUpdate 每帧只许判空、出击的 Frame 与计时（§4.12），到点才 Tick，实际: " + update)
    if compact(method_body(raid, "internal void Frame(float now)")) != "if (!disposed) ecology.Frame(now);":
        errors.append("BestiaryRaid.Frame 只许在没关闭时转给习性层的 Frame")
    if "internal const float TickSeconds = 1f;" not in rules:
        errors.append("环带刷怪每秒点一次数（BestiaryRules.TickSeconds = 1f）")
    scene_loaded = compact(method_body(module, "public override void OnSceneLoaded("))
    if scene_loaded != "if (raid != null && raid.Level == null) CloseRaid();":
        errors.append("OnSceneLoaded 只许做一次出击状态判空，实际: " + scene_loaded)

    # 4. 出击门控
    tick = compact(method_body(module, "private void Tick()"))
    in_order(tick, [
        "if (raid != null && raid.Level != level) CloseRaid();",
        "bool modeTookMap = ModeTookMap();",
        "if (rejectedLevel == level) return;",
        "if (level.IsBaseLevel || !level.IsRaidMap || modeTookMap) { rejectedLevel = level; return; }",
        "if (!FieldAdventureSupport.TryGetRaid(owner, out ready, out readyScene)) return;",
        "if (roster.Level != level || roster.Ceiling.Value == 0) return;",
        "raid = TryOpenRaid(level);",
        "if (raid == null) { rejectedLevel = level; return; }",
        "if (modeTookMap) raid.Freeze();",
        "raid.Tick(FieldAdventureSupport.TryGetRaid(owner, out player, out scene) ? player : null, Time.time);",
    ], "BestiaryRuntimeModule.Tick 的门控", errors)
    open_body = compact(method_body(module, "private BestiaryRaid TryOpenRaid("))
    for needle in ("catalog.BiomeForScene(MultiSceneCore.MainSceneID)", "if (biome == null || !biome.Official || !biome.Wired) return null;",
                   "if (opened.FamilyCount == 0)"):
        if needle not in open_body:
            errors.append("TryOpenRaid 缺少门控: " + needle)
    mode = compact(method_body(module, "private bool ModeTookMap()"))
    if mode != "return CollectiblesRuntimeModule.OtherModeActive(owner) || BossRushMapSelectionHelper.HasPendingEntryFlow;":
        errors.append("模式门控必须同时看 OtherModeActive 与 BossRush 入场流程，实际: " + mode)
    mapsel = compact(clean_source((ROOT / "MapSelection" / "BossRushMapSelectionHelper.cs").read_text(encoding="utf-8-sig")))
    if "internal static bool HasPendingEntryFlow { get { return pendingEntryFlowSource != BossRushEntryFlowSource.None; } }" not in mapsel:
        errors.append("BossRushMapSelectionHelper.HasPendingEntryFlow 必须只读 pendingEntryFlowSource")

    # 5. 性能上限与节奏
    raid_tick = compact(method_body(raid, "internal void Tick(CharacterMainControl player, float now)"))
    in_order(raid_tick, [
        "if (!TryPlayerScene(out playerScene)) return;",
        "CountOfficials(at, now);",
        "CountMembers(at, playerScene, now);",
        "census.OfficialCeiling = roster.Ceiling.Value;",
        "census.InFlight = inFlight;",
        "while (BestiaryRules.OverCeiling(census) && RecallOneForCeiling(at, playerScene)) { }",
        "if (BestiaryRules.OverCeiling(census)) overTicks++;",
        "ecology.Tick(player, now);",
        "if (frozen) { RecallUnengaged(player, playerScene); lastBlock = BestiarySpawnBlock.Frozen; return; }",
        "context = PickContext(now);",
        "if (ContinuePack(player, now)) return;",
        "lastBlock = BestiaryRules.CanSpawn(Biome, aliveCap, census, now - openedAt, now - lastSpawnAt, frozen);",
        "if (lastBlock == BestiarySpawnBlock.None) TrySpawn(player, playerScene, now);",
    ], "BestiaryRaid.Tick 的点数、上限、收回与刷怪顺序", errors)
    if len(re.findall(r"\bOfficialCeiling\s*=(?!=)", raid)) != 2 or "s.OfficialCeiling = roster.Ceiling.Value;" not in raid:
        errors.append("性能上限只许取自 roster.Ceiling.Value（Tick 一处、F3 读数一处）")
    if len(re.findall(r"\bTrySpawn\(", raid)) != 2:
        errors.append("TrySpawn 只许在 Tick 里调一处（每秒最多发起一只）")
    if len(re.findall(r"(?<![\w.])Spawn\(", raid)) != 3:
        errors.append("Spawn 只许在 TrySpawn 与 ContinuePack 里各调一处")
    try_spawn = compact(method_body(raid, "private void TrySpawn("))
    in_order(try_spawn, ["BestiaryRules.PickFamily(families, pickWeights, spawnedByFamily, rareRolled, context, Seed, attempts)",
                         "packSize = BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room);",
                         "TryPickPoint(at, playerScene, now, out position, out scene)", "lastSpawnAt = now;",
                         "Spawn(pick, PickSource(pick), position, scene, Facing(at, position), null, packSize);"], "TrySpawn（挑家族、定手下只数、选点、记时刻、发起）", errors)
    if "if (c.InFlight > 0) return BestiarySpawnBlock.InFlight;" not in compact(method_body(rules, "internal static BestiarySpawnBlock CanSpawn(")):
        errors.append("CanSpawn 必须按在途只数挡住下一只（一次只造一只）")
    counts = compact(method_body(raid, "private void CountOfficials(Vector3 at, float now)"))
    in_order(counts, [
        "List<int> slots = roster.Slots;",
        "float sleep = BestiaryRoster.SleepRadius();",
        "while (officialLastSeen.Count < officials.Count) officialLastSeen.Add(UnknownPosition);",
        "if (c == null || c.Health == null || c.Health.IsDead) { Vector3 last = c != null ? c.transform.position : officialLastSeen[i]; "
        "if (!float.IsNaN(last.x)) ecology.OnCorpse(last, now); roster.Ceiling.MarkDead(slots[i], sleep); continue; }",
        "slots[kept] = slots[i]; officialLastSeen[kept] = c.transform.position; officials[kept++] = c;",
        "if (!c.gameObject.activeInHierarchy) continue; census.OfficialActive++;",
        "officials.RemoveRange(kept, officials.Count - kept); slots.RemoveRange(kept, slots.Count - kept); "
        "officialLastSeen.RemoveRange(kept, officialLastSeen.Count - kept);",
    ], "CountOfficials（倒下的退出上限记账并报尸体、格号 / 最后位置与角色同步压缩、醒着的按 activeInHierarchy 计）", errors)
    if len(re.findall(r"\bCeiling\.(Add|MarkDead|Reset)\(", roster + raid + module)) != 3:
        errors.append("性能上限只许 Roster.Add 登记、CountOfficials 记倒下、Roster.Reset 清零")

    # 6. 刷点玩家走得到
    pick = compact(method_body(raid, "private bool TryPickPoint("))
    in_order(pick, [
        "if (!SpawnPositionHelper.IsReachableAnchor(at)) return false;",
        "if (!SameScene(p.Scene, playerScene)) continue;",
        "if (!p.Verified && !BestiaryRules.RouteRetryReady(p.Fails, p.RetryAt, now)) continue;",
        "if (!BestiaryRules.InRing(Biome, (p.Position - at).sqrMagnitude) || NearAnyAlive(p.Position)) continue;",
        "int tries = start < 0 ? 0 : Math.Min(candidates.Count, BestiaryRules.MaxPointTriesPerTick);",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(p.Position, at, 1.5f, 0f, out resolved)) { unreachable++; continue; }",
        "if (!p.Verified) { if (routed) continue; routed = true; if (!FieldAdventureRoute.IsWalkable(at, resolved)) { p.Fails++; p.RetryAt = now + BestiaryRules.RouteRetrySeconds;",
        "p.Verified = true;",
        "if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude)) continue;",
        "position = resolved; scene = p.Scene; return true;",
        "if (!TrySamplePoint(at, playerScene, routed, out position)) return false; scene = playerScene; return true;",
    ], "TryPickPoint 的可达性判据", errors)
    sample = compact(method_body(raid, "private bool TrySamplePoint("))
    in_order(sample, [
        "int ground = GameplayDataSettings.Layers.groundLayerMask;",
        "for (int k = 0; k < BestiaryRules.MaxSamplesPerTick; k++)",
        "BestiaryRules.RingOffset(Seed, attempts, k, Biome.RingMin, Biome.RingMax, out dx, out dz);",
        "if (!Physics.Raycast(top, Vector3.down, out hit, SampleRayHeight * 2f, ground, QueryTriggerInteraction.Ignore)) continue;",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(hit.point, at, BestiaryRules.SampleSnap, 0f, out resolved)) { unreachable++; continue; }",
        "if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude) || NearAnyAlive(resolved)) continue;",
        "if (routed) return false; routed = true;",
        "if (!FieldAdventureRoute.IsWalkable(at, resolved)) { unreachable++; continue; }",
        "roster.AddSampled(resolved, playerScene);",
        "position = resolved; return true;",
    ], "TrySamplePoint（打地面、吸附连通、判环与间距、真算路与选点共用每秒一次、通过才记）", errors)
    if len(re.findall(r"\bTrySamplePoint\(", raid)) != 2 or len(re.findall(r"\bAddSampled\(", raid)) != 1:
        errors.append("环上兜底取点只许在 TryPickPoint 末尾调一处，记成已核刷点只许在它真算路通过之后")

    # 7. 造怪六步
    spawn = compact(method_body(raid, "private async void Spawn("))
    in_order(spawn, [
        "bool loot = BestiaryRules.DropsLoot(lootUsed, lootBudget);",
        "if (loot) lootUsed++;",
        "inFlight++;",
        "clone = UnityEngine.Object.Instantiate(source);",
        'clone.name = source.name + "(Clone) BossRush_Bestiary_" + family.Id;',
        "clone.setActiveByPlayerDistance = false;",
        "clone.dropBoxOnDead = loot;",
        "BestiaryActors.Tune(clone, family);",
        "created = await clone.CreateCharacterAsync(position, facing, scene, null, false);",
        "if (disposed || frozen || Level == null || created == null) return;",
        "float min = BestiaryRules.OfficialMinSpawnDistance;",
        "if (main != null && (created.transform.position - main.transform.position).sqrMagnitude < min * min) return;",
        "SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);",
        "BestiaryMember member = BestiaryActors.Adopt(created, family);",
        "member.Preset = clone; clone = null;",
        "live.Add(new Live { Member = member, Family = familyIndex, Loot = loot, Scene = scene, FarSince = -1f });",
        "ecology.OnSpawned(member, familyIndex, leader != null && leader.Alive ? leader : null);",
        "if (packSize > 0) { packLeader = member; packFamily = packIndex[familyIndex]; packLeft = packSize;",
        "retained = true;",
        "finally { if (!retained) { if (loot) lootUsed--; if (created != null) { created.gameObject.SetActive(false); UnityEngine.Object.Destroy(created.gameObject); } }",
        "if (clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f); inFlight--; }",
    ], "BestiaryRaid.Spawn 的造怪六步", errors)
    sites = {n: len(re.findall(r"CreateCharacterAsync\(", s)) for n, s in sources.items() if "CreateCharacterAsync(" in s}
    if sites != {"BestiaryRaid.cs": 1}:
        errors.append("全模块只许 BestiaryRaid.Spawn 一处官方 CreateCharacterAsync，实际 %s" % sites)
    drops = [(n, m) for n, s in sources.items() for m in re.findall(r"dropBoxOnDead\s*=(?!=)\s*([^;]+);", s)]
    if drops != [("BestiaryRaid.cs", "loot")]:
        errors.append("dropBoxOnDead 只许按刷出时定的掉落预算赋一次，实际 %s" % drops)
    sleeps = [(n, m.strip()) for n, s in sources.items() for m in re.findall(r"setActiveByPlayerDistance\s*=(?!=)\s*([^;]+);", s)]
    if sleeps != [("BestiaryRaid.cs", "false")]:
        errors.append("setActiveByPlayerDistance 只许在克隆上关掉（百兽志自己收回，不进官方距离休眠），实际 %s" % sleeps)
    adopt = compact(method_body(actors, "internal static BestiaryMember Adopt("))
    if "if (!Team.IsEnemy(character.Team, Teams.player)) character.SetTeam(Teams.wolf);" not in adopt:
        errors.append("Adopt 必须保留 §4.5 敌对性安全网")
    if "EnemyOutfitKit.Equip(character, piece.Slot, piece.TypeId)" not in actors:
        errors.append("换装必须走 Utilities/EnemyOutfitKit")

    # 8. 克隆归角色
    # 习性层订阅了成员自己 Health 的实例事件（BestiaryEcologyGuard D 组），销毁时一并退订。
    # 招式层把正面减伤 / 护盾登记在 ReceiverDamageScaling（静态表），成员销毁时再撤一次兜底（撤销幂等）。
    if compact(method_body(member, "private void OnDestroy()")) != ("if (Preset != null) Destroy(Preset); Preset = null; Unsubscribe(); "
                                                                   "DamageReceiver guard = GuardReceiver; GuardReceiver = null; "
                                                                   "if (!ReferenceEquals(guard, null)) ReceiverDamageScaling.Unregister(guard);"):
        errors.append("BestiaryMember.OnDestroy 必须销毁它持有的克隆 preset（跟着角色销毁）、退订挨打 / 倒下事件并撤销正面减伤登记")
    preset_sites = sorted(n for n, s in sources.items() if re.search(r"Destroy\((Preset|clone)\b", s))
    if preset_sites != ["BestiaryMember.cs", "BestiaryRaid.cs"]:
        errors.append("只有 BestiaryMember 与 BestiaryRaid.Spawn 能销毁克隆，实际 %s" % preset_sites)
    if len(re.findall(r"Destroy\(clone\b", raid)) != 1:
        errors.append("BestiaryRaid 里只许 Spawn 的 finally 销毁没交出去的克隆")

    # 9. 收回
    recall = compact(method_body(raid, "private void Recall(int index, Live m)"))
    in_order(recall, ["live.RemoveAt(index);", "recalledByFamily[m.Family]++;", "if (m.Loot) lootUsed--;",
                      "ecology.Forget(m.Member);", "go.SetActive(false);", "UnityEngine.Object.Destroy(go);"],
             "Recall（退回预算、注销习性、停用并销毁）", errors)
    for banned in (r"\bHurt\(", r"\bDamageInfo\b", r"\bKill", r"\bDie\b", r"\bIsDead\s*=(?!=)", r"\bdownByFamily\b"):
        if re.search(banned, recall):
            errors.append("收回不能经伤害或死亡、也不算倒下（%s）：直接销毁，不掉东西、不算击杀" % banned)
    members = compact(method_body(raid, "private void CountMembers("))
    in_order(members, [
        "if (member == null || !member.Alive) { downByFamily[m.Family]++;",
        "if (BestiaryRules.FarNow(Biome, d2, FullHealth(c), SameScene(m.Scene, playerScene))) { if (m.FarSince < 0f) m.FarSince = now; } else m.FarSince = -1f;",
        "if (BestiaryRules.RecallDue(m.FarSince, now)) { Recall(i, m); continue; }",
    ], "CountMembers（倒下计数、跑远计时与收回）", errors)
    for sig in ("private bool RecallOneForCeiling(", "private void RecallUnengaged("):
        if "BestiaryRules.OverflowRecallable(" not in compact(method_body(raid, sig)):
            errors.append("%s 只收 OverflowRecallable 判定能收的（没交手、不当面消失）" % sig)
    recall_calls = len(re.findall(r"(?<![\w.])Recall\(", raid))
    if recall_calls != 4:
        errors.append("Recall 只许在 CountMembers / RecallOneForCeiling / RecallUnengaged 三处调用，实际调用 %d 处" % (recall_calls - 1))

    # 10. 关闭
    close = compact(method_body(module, "private void CloseRaid()"))
    if len(re.findall(r"\braid\.Dispose\(", module)) != 1 or "raid.Dispose(); raid = null;" not in close:
        errors.append("出击状态只能经 CloseRaid 销毁")
    if "CloseRaid();" not in (method_body(module, "public override void OnDestroy()") or ""):
        errors.append("模块销毁时必须关闭出击状态")
    dispose = compact(method_body(raid, "public void Dispose()"))
    if "disposed = true;" not in dispose or "Destroy(" in dispose:
        errors.append("BestiaryRaid.Dispose 只清引用、不销毁场上的百兽志怪（B9），实际: " + dispose)
    in_order(dispose, ["disposed = true;", "ecology.Dispose();", "EndPack();", "live.Clear();"], "BestiaryRaid.Dispose（先关习性层、停补手下、再清登记）", errors)

    # 11. 槽位与精英带队
    ctx = compact(method_body(raid, "private BestiaryPickContext PickContext(float now)"))
    in_order(ctx, [
        "AtNight = AtNight(),", "Indoor = Indoor(),", "Weather = CurrentWeather(),", "SinceOpen = now - openedAt,",
        "RareSpawned = slotSpawned[(int)BestiarySlot.Rare],", "EliteSpawned = slotSpawned[(int)BestiarySlot.Elite],",
        "Room = BestiaryRules.RoomOf(aliveCap, census),",
        "#if BOSSRUSH_DEV BestiaryRules.ApplyDevScenario(ref ctx, BestiaryRuntimeModule.DevScenario, families); #endif return ctx;",
    ], "PickContext（官方时段、天气、室内外、本趟稀有与精英、放得下几只；Dev 覆盖只在 Dev 构建）", errors)
    if len(re.findall(r"\bApplyDevScenario\(", raid)) != 1 or len(re.findall(r"\bDevScenario\b", raid)) != 4:
        errors.append("Dev 场景只许在 PickContext 的 #if BOSSRUSH_DEV 里覆盖一次（另外三处是 F3 只读读数）")
    for name, src in sources.items():
        for banned in (r"\bSetForceWeather\b", r"\bForceWeather\w*\s*=(?!=)", r"\bGameClock\.\w+\s*=(?!=)", r"\bTimeOfDayController\.Instance\.\w+\s*=(?!=)"):
            if re.search(banned, src):
                errors.append("%s 出现 %s：百兽志只读官方时间与天气，Dev 场景也只改自己挑家族用的环境" % (name, banned))
    if "rareRolled[i] = family.Slot == BestiarySlot.Rare && BestiaryRules.RareRolled(seed, i, family.Chance);" not in compact(raid):
        errors.append("稀有家族开图时每个掷一次（BestiaryRules.RareRolled），一趟里不再变")
    if len(re.findall(r"\bRareRolled\(", raid)) != 1:
        errors.append("稀有掷骰只许在构造里一处")
    pack = compact(method_body(raid, "private bool ContinuePack(CharacterMainControl player, float now)"))
    in_order(pack, [
        "if (packLeft <= 0) return false;",
        "if (leader == null || !leader.Alive || now > packUntil) { EndPack(); return false; }",
        "lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);",
        "if (lastBlock != BestiarySpawnBlock.None) return true;",
        "if (!TryFollowerPoint(leaderAt, at, out position)) { lastBlock = BestiarySpawnBlock.NoPoint; return true; }",
        "packLeft--;",
        "lastSpawnAt = now;",
        "Spawn(packFamily, PickSource(packFamily), position, packScene, Facing(at, position), leader, 0);",
    ], "ContinuePack（领队在、没超时才补；挡法同存活与性能上限；一秒一只）", errors)
    follower = compact(method_body(raid, "private bool TryFollowerPoint(Vector3 leaderAt, Vector3 playerAt, out Vector3 position)"))
    in_order(follower, [
        "float min = BestiaryRules.OfficialMinSpawnDistance * BestiaryRules.OfficialMinSpawnDistance;",
        "for (int k = 0; k < BestiaryRules.MaxFollowerTries; k++)",
        "BestiaryRules.FollowerOffset(Seed, attempts, k, out dx, out dz);",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(leaderAt.x + dx, leaderAt.y, leaderAt.z + dz), leaderAt, 1.5f, 0f, out resolved))",
        "if ((resolved - playerAt).sqrMagnitude < min) continue;",
        "position = resolved; return true;",
    ], "TryFollowerPoint（领队身边吸附连通、离玩家不近于官方 25 m）", errors)
    if len(re.findall(r"\bContinuePack\(", raid)) != 2 or len(re.findall(r"\bpackLeft\s*=(?!=)", raid)) != 2:
        errors.append("补手下只许在 Tick 里调一处 ContinuePack，只数只在刷出精英时设、EndPack 时清")

    # 12. 习性层归出击所有
    eco_calls = {k: len(re.findall(r"\becology\.%s\(" % k, raid)) for k in ("Tick", "OnSpawned", "Forget", "OnCorpse", "Dispose")}
    if eco_calls != {"Tick": 1, "OnSpawned": 1, "Forget": 1, "OnCorpse": 1, "Dispose": 1}:
        errors.append("习性层的五个接点在 BestiaryRaid 里各只许一处，实际 %s" % eco_calls)
    builders = {n: len(re.findall(r"new BestiaryEcology\(", s)) for n, s in sources.items() if "new BestiaryEcology(" in s}
    if builders != {"BestiaryRaid.cs": 1}:
        errors.append("BestiaryEcology 只许由 BestiaryRaid 的构造建一个，实际 %s" % builders)

    if errors:
        print("FAIL: BestiarySpawnBudgetGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiarySpawnBudgetGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
