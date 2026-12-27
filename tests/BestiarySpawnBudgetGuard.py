"""BestiarySpawnBudgetGuard: 百兽志刷怪器的结构不变式（官方刷怪根一律不碰）。

2026-11-30 改成泰拉瑞亚式环带补刷；2026-12-19 owner 按玩家反馈拍板改成固定栖息地（兽窝）：开局定几个窝、走近才醒、
打完不补，环带补刷与百兽志密度一起删掉（第 17 条）。
判据本身（门槛顺序、性能上限记账、窝的选址与记账、收回、掉落预算、挑家族）由执行回归 BestiaryRules 执行；
本守卫钉它测不到的取数与接点：

1. 不碰官方刷怪根：Bestiary/ 里只有三个 Harmony 补丁，都是只读后置：CharacterSpawnerRoot.AddCreatedCharacter、
   RandomCharacterSpawner.Init、WaveCharacterSpawner.Init。不跳过、不重放官方方法，不碰刷怪根的 created 标志或任何私有字段
   （不用 AccessTools / 反射）；刷怪器公开的点位 spawnPoints 与敌人表 randomPresetInfos 只在 Init 后置里原样转发、只读
   （不赋值、不增删、不改元素）。后置先看 BestiaryRuntimeModule.Current 判空，异常吞掉只记一次。
   BestiaryRoster 只记引用、出生位置与点位，不改官方角色的字段；只收敌人表里有家族底模（官方普通敌人）的刷怪器点位。
   岚潮（2026-12-22 重做）不再有写入点：沾岚染、岚化首领由 StormSurge/StormSurgeField.cs 每秒从官方清点名单里挑，不加 Harmony。
   例外只有 P9 的钓鱼写入点（计划 6.10）：Fishing/BestiaryFishingPatches.cs 对官方 Action_FishingV2.SpawnFish 与
   OnUpdateAction 的两个前缀，和刷怪根无关；它们只转发给 BestiaryFishingRuntime、第 3 档官方原样，由 tests/BestiaryFishingGuard.py
   单独钉。冠菌蚓与岚晶簇交互读条的 SetHiddenMember 同样由那份守卫钉。
2. 不做运行时查找：不扫场景，官方底模只从 GameplayDataSettings.CharacterRandomPresetData 总表按名字找并缓存。
3. 每秒一次：模块每帧只做出击状态判空、出击的 Frame（专属招式的预警 / 抛物 / 区域 / 冲撞，没有在跑的时只判几个计数，
   由 BestiaryAbilityGuard 钉）、P9 小动物与钓鱼的 Frame（没开图 / 没有改写的竿时一次判空返回，BestiaryFishingGuard 钉）
   与计时器递减，到点（TickSeconds = 1 秒）才 Tick；切场景只做判空。
4. 出击门控：否决的关卡按 LevelManager 缓存；不是基地、是出击图、没有模式占着地图（OtherModeActive 与
   BossRush 入场流程 HasPendingEntryFlow，审查 B1）；出击判据成立（TryGetRaidNow：三张 Mod 图先走 TryGetModRaid、按身份认，
   其余走 FieldAdventureSupport.TryGetRaid；P7 2026-12-01）、上限已有基线（官方图是只读后置记到官方角色，Mod 图是开局报的守备槽位）
   之后才建立；群系是接入了的官方群系，或认出来的 Mod 图对应的非官方群系；建立后每秒复查模式，占了就 Freeze。
5. 性能上限与节奏：每秒先点官方与百兽志（倒下的官方从性能上限的记账里退出，与角色列表同步压缩）、再取上限
   （原版本趟最挤处醒着的数，BestiaryCeiling，登记与倒下用同一个官方休眠半径）、超出先收回没交手的、冻结时只收回不刷，最后才问
   CanSpawnHabitat；它拿到在途只数（一次只造一只）；能刷时先记下刷的时刻再发起创建，TrySpawnHabitat 只有一个调用点。
6. 刷点玩家走得到（拟态与风痕仍走 TryPickPoint；兽窝成员走第 17 条的 TryNestPoint）：玩家锚点吸不上导航面时整轮早退；
   只用玩家所在子场景、没弃用、在刷怪环里、离活人有间距的刷点；先过
   SpawnPositionHelper.TryResolveReachableFrom，第一次还要 FieldAdventureRoute.IsWalkable 真算路（每秒最多一次），
   通过记为已核、没过的记失败与重试时刻；吸附后的位置再判一次环。刷点都用不了时才在环上兜底取点：散列方向打到地面层、
   同一套吸附与连通、判环与间距、真算路仍与上面共用每秒一次，通过才记成已核刷点并使用。
7. 造怪顺序（照潮闸镇）：核对实时名额与关卡 → 在途 +1、按掉落预算定掉不掉箱 → 克隆官方底模（名字留「(Clone)」，B7）→ 关距离休眠、
   定掉箱、调参 → 官方 CreateCharacterAsync（传点的子场景）→ 回来核对角色存活、同趟模式与子场景、实时名额与距离（环带默认 25 m）
   → 解除距离休眠（契约 §7.1）→ Adopt（§4.5 敌对性安全网、换装走 EnemyOutfitKit）→ 克隆交给身份标记 → 入列。
   没留下的那一只在 finally 里退回预算、销毁角色与克隆，释放在途，再回报实际留场结果。全模块只有这一处 CreateCharacterAsync、
   刷出时默认关闭箱子，合法死亡结算按顺序决定是否开箱；setActiveByPlayerDistance 只赋 false。
8. 克隆归角色：只有 BestiaryMember.OnDestroy 销毁持有的克隆、只有 BestiaryRaid.Spawn 销毁没交出去的克隆。
9. 收回：按 FarNow + RecallDue（或超出上限时 OverflowRecallable）才收；收回直接停用并销毁角色，不经伤害与死亡
   （不掉东西、不算击杀），占用的掉落预算退回。倒下与收回分开计数。
10. 关闭：出击状态只经 CloseRaid 销毁；Dispose 不销毁场上的百兽志怪（模组中途卸载时留作普通敌人，B9）；模块销毁时关闭。
11. 槽位与精英带队（2026-11-30 铺到六张官方图）：挑家族前每秒取一份环境（PickContext：官方时段、官方天气、室内外、
    已刷的稀有与精英、这一秒放得下几只），Dev 场景覆盖只在 #if BOSSRUSH_DEV 里、只改这份环境；百兽志不写官方时间与天气。
    挑家族走 PickFamily(…, rareRolled, context, …)，稀有每个家族开图时掷一次。精英刷出后手下由 ContinuePack 一秒补一只：
    领队没了或超时就停，按 CanSpawnFollower 挡，刷点 TryFollowerPoint 在领队身边吸附连通、离玩家不近于官方 25 m；
    Spawn 在 BestiaryRaid.cs 只有 TrySpawnHabitat、ContinuePack、TrySpawnLair 三个调用点；另一处只许在 #if BOSSRUSH_DEV 里的 DevSpawnFamily（全自动验收的 spawn，
    2026-12-01），它先按 CanSpawnFollower 挡（存活上限、性能上限、冻结与在途照挡），刷点离玩家不近于官方 25 m。
12. 习性层归出击所有：BestiaryEcology 只在构造里建一个；每秒在点数与上限收回之后、冻结判断之前 Tick 一次；
    刷出入列后 OnSpawned 登记、Recall 销毁前 Forget 注销、官方角色倒下时 OnCorpse 报最后见到的位置（与官方列表同下标压缩）；
    Dispose 先关习性层（还原改过的官方 AI 字段）。
13. 机制库代刷（2026-12-01 P5，Mechanics/BestiaryRaidBrood.cs 是 BestiaryRaid 的 partial）：分裂 / 下蛋 / 召唤要刷的幼体由习性层排进定长队列，
    每秒先清过期请求，Tick 在补手下之后、普通刷怪之前调一处 ContinueBrood，先按 CanSpawnFollower 挡（存活、性能上限、在途、冻结），
    一秒最多取一只、记下刷的时刻，经同一个 Spawn（第 7 条的六步）发起；这是 Spawn 在正式构建里的第三个调用点、全模块只此一处另加。
    代刷的一只不掉箱、不占掉落预算、不复核 25 m（就在本体身边裂开 / 孵出），克隆按幼体倍率缩生命与经验（TuneMechanics，紧跟 Tune），
    登记前 MarkBrood；不占环境槽位。召唤的本体没了就当场收回（DismissOrphans 在习性 Tick 之后调一处 Recall，同第 9 条）。
14. 世界事件（2026-12-01 P8，Events/BestiaryRaidEvents.cs 是 BestiaryRaid 的 partial）：赤月夜、斥候逃脱、兽潮只加快、只换家族，不加上限。
    Tick 在挑环境之后、补手下之前用 TickEvents 记账并优先为暂时空场的兽潮取一格。其余事件在代刷之后、普通刷怪之前由 ContinueEvents 调度；
    赤月夜的刷新 ×2 随环带间隔一起取消（2026-12-19）；窝醒来挑出的家族经 RedMoonPick 换家族（WakeNest 一处）。
    事件文件里的 Spawn 只有斥候、猎杀队、兽潮三处，每处先按 CanSpawnFollower 挡（存活上限、性能上限 BestiaryCeiling、在途、冻结）、
    记下刷的时刻再发起，经同一个 Spawn（第 7 条的六步）；Spawn 造好后事件家族装身体（OnEventCreated，装不上这只不刷）、入列后 OnEventSpawned 记账；
    Recall 前 ForgetEvent；斥候逃掉或空场兽潮为首只腾位才发起收回。事件文件不自己造怪 / 销毁 / 动掉落预算、在途、点数与上限。
    Freeze 与 Dispose 收掉事件（EndEvents / DisposeEvents）；每帧 Frame 末尾调一处 FrameEvents。
    装身体的接点 2026-12-01 PC2 起放宽到巢穴主以外都过（OnEventCreated 里没写 body 的直接放行；写了 body 的群飞走法家族与风痕也装上）。
15. 拟态（2026-12-01 P11，Mechanics/BestiaryRaidMimic.cs 是 BestiaryRaid 的 partial）：环带不挑拟态，Tick 在事件之后、普通刷怪之前调一处
    ContinueMimic：开图第一次轮到时按种子掷一次（MimicRolled）、到 MimicDelay 秒才刷、每趟至多 MimicPerRaid 只、最多试 MimicTries 秒；
    先按 CanSpawnFollower 挡（挡住时这一秒让给普通刷怪），刷点走同一个 TryPickPoint，记下刷的时刻、交出刷点来源再经同一个 Spawn 发起
    （拟态文件里正式构建只此一处 Spawn）；不自己造怪 / 销毁 / 动掉落预算与在途。失物账在构造末尾建（OpenMimics）、每秒 Tick 一开头
    记主角子场景（lost.Tick）、Dispose 先于习性层关（DisposeMimics：没结的失物送回、退订）。
16. 风痕（2026-12-01 PC2，StormSurge/BestiaryRaidWindscar.cs 是 BestiaryRaid 的 partial）：门在 StormSurgeRuntime（岚潮后、暴风天、
    这一趟还没留场、缺模型硬失败，StormSurgeGuard 第 6 条钉）；这里先按即时名额挡（存活上限、性能上限、在途、冻结），
    再经 TryPickPoint 选点（交出刷点来源，天空岛落在固定出没点），记下刷的时刻与来源后经同一个 Spawn（第 7 条的六步）发起，
    标签 BestiaryEventTag.Windscar；文件里只此一处 Spawn。不自己造怪 / 销毁 / 动掉落预算、在途、点数与上限，不 Recall。
    构造时 LocalizeWindscar 只换本趟家族表里风痕的招（WithAbility 副本），在 AppendSharedFamilies 之后调一处。
17. 栖息地（2026-12-19，Habitat/BestiaryHabitats.cs 与纯判据 Habitat/BestiaryHabitatRules.cs）：构造里在巢穴之后、失物账之前建一个
    BestiaryHabitats，避让表 HabitatBlocks 只读官方子场景缓存的出生点（StartPoints*，50 m）与撤离点（Exits，30 m）、数据表巢穴（45 m）
    和开局活着的官方 Boss（45 m），官方刷点只当远离种子。每秒在巢穴之后、冻结判断之前 habitats.Tick 一次（挂 / 撤兽窝图钉）；
    普通刷怪只剩 TrySpawnHabitat：牧群在场让位 → Due 取醒着或该醒的窝 → 官方 Boss 在 45 m 内就推迟 10 秒 → 没醒就 WakeNest
    （照常挑家族、赤月夜换家族、稀有 1 只 / 精英带手下 / 普通按 NestSize）→ TryNestPoint 在窝中心半径内吸附连通、离玩家不近于官方 25 m、
    高差不过 3 m、不贴官方角色 → 取到点才从窝里 Take → 记时刻与来源 → 经同一个 Spawn 发起（habitat: den）。
    窝成员不占存活上限（SpawnBlockNow 对窝成员用 int.MaxValue），但照算性能上限与附近敌对；留场 Landed、没留下 Failed、
    倒下 OnDown、收回 Stow 回窝，各只一处。兽窝文件不自己造怪 / 销毁角色 / 收回 / 动掉落预算与在途。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source, strip_disabled_regions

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
    sources = {p.name: clean_source(p.read_text(encoding="utf-8-sig")) for p in sorted(DIR.rglob("*.cs"))}  # 连 Fx/、Save/ 一起读
    patches = sources.get("BestiarySpawnerPatches.cs", "")
    # BestiaryRaid 的 Dev 只读观测（DevSpawnFamily 等）按行数预算拆在 BestiaryRaidDevProbe.cs，两份合起来按一个类读。
    raid = sources.get("BestiaryRaid.cs", "") + "\n" + sources.get("BestiaryRaidDevProbe.cs", "")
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
                       ("BestiarySpawnerPatches.cs", "typeof(WaveCharacterSpawner), nameof(WaveCharacterSpawner.Init)"),
                       ("BestiaryFishingPatches.cs", 'typeof(Action_FishingV2), "SpawnFish"'),
                       ("BestiaryFishingPatches.cs", 'typeof(Action_FishingV2), "OnUpdateAction"')]:
        errors.append("Bestiary/ 只许有三个只读后置（AddCreatedCharacter 与两种刷怪器 Init）加钓鱼写入点两个，实际 %s" % patch_attrs)
    if patches.count("[HarmonyPostfix]") != 3 or re.search(r"\bstatic\s+bool\s+\w+\s*\(|\breturn false\b", patches):
        errors.append("三个补丁都必须是无返回值的后置（不能跳过官方方法）")
    # P9 的钓鱼前缀与冠菌蚓读条按文件名放行（BestiaryFishingGuard 钉）
    exempt = {"BestiaryFishingPatches.cs": {r"\bHarmonyPrefix\b", r"\bPrefix\s*\("},
              "BestiaryCrownworm.cs": {r"\bSetHiddenMember\b"}, "StormSurgeCluster.cs": {r"\bSetHiddenMember\b"}}
    for name, src in sources.items():
        for banned in (r"\bHarmonyPrefix\b", r"\bPrefix\s*\(", r"\bHarmonyTranspiler\b",
                       r"\bStartSpawn\b", r"\brootCreated\b", r"\bAccessTools\b", r"\bFieldRefAccess\b", r"\bTraverse\b",
                       r"\bSetHiddenMember\b", r"\bGetField\(", r"\bBindingFlags\b"):
            if banned in exempt.get(name, ()):
                continue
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
    # P10：地图 Boss 遭遇每帧至多试一个候选点（花冠原判据），没在找点时 Frame 第一句 O(1) 早返（BestiaryMapBossGuard 钉早返）。
    # PC1：消耗品效果每帧一次，什么都没生效时 Frame 第一句 O(1) 早返（BestiaryConsumablesGuard 钉早返）。
    # PC3：群系武器特性每帧看一次手里拿的（引用没变只比一次），没有在跑的标记 / 减速 / 推动 / 待处理时早返（BestiaryGearTraitsGuard 钉早返）。
    if update != ("if (raid != null && raid.Level == null) CloseRaid(); if (raid != null) raid.Frame(Time.time); "
                  "critters.Frame(Time.time, deltaTime); fishing.Frame(Time.time); "
                  "if (encounters != null) encounters.Frame(); "
                  "consumables.Frame(Raid, Time.time); "
                  "BestiaryHitFeel.Frame(Time.time); "
                  "BestiaryWeaponTraits.Frame(Time.time); "
                  "tickTimer -= deltaTime; if (tickTimer > 0f) return; tickTimer = BestiaryRules.TickSeconds; Tick();"):
        errors.append("OnUpdate 每帧只许判空、出击的 Frame、小动物与钓鱼的 Frame、地图 Boss 遭遇的 Frame（P10）、消耗品的 Frame（PC1）、打击感的 Frame（顿帧与推力到点还原）、群系武器特性的 Frame（PC3）与计时（§4.12），到点才 Tick，实际: " + update)
    if compact(method_body(raid, "internal void Frame(float now)")) != \
            "if (disposed) return; if (!frozen && Time.deltaTime > 0f) BestiaryFxPreparation.PrepareNextLayer(); ecology.Frame(now); lairs.Frame(now, Time.deltaTime); pins.Frame(); FrameEvents(now);":
        errors.append("BestiaryRaid.Frame 只许在没关闭时分帧准备特效（每帧至多一层，备齐后 O(1) 早返），再转给习性层、巢穴（P2）、地图图钉（P2）与世界事件（P8）的 Frame")
    atlas = sources.get("BestiaryFxAtlas.cs", "")
    preparation = sources.get("BestiaryFxPreparation.cs", "")
    release = compact(method_body(preparation, "internal static void Release()"))
    if ("BestiaryFxPreparation.Release();" not in compact(method_body(raid, "public void Dispose()"))
            or "BestiaryFxPreparation.Release();" not in compact(method_body(atlas, "internal static void ResetStaticCaches()"))):
        errors.append("结束出击和清缓存时都必须回收未播放的特效")
    for field in ("stagedEmbers", "stagedFlash", "stagedSound", "stagedFire[i]", "stagedInkRing", "stagedFlareBeam"):
        target = field if field == "stagedSound" else field + ".gameObject"
        if "Destroy(" + target + ")" not in release or field + " = null;" not in release:
            errors.append("回收未播放的对象并清引用：" + field)
    if ("Interlocked.Increment(ref preparationOwner);" not in release or "preparedImpactLayers = 0;" not in release
            or "firePath = null;" not in release):
        errors.append("退出出击时必须停止方法准备并清除本趟准备进度和音效路径")
    if "internal const float TickSeconds = 1f;" not in rules:
        errors.append("环带刷怪每秒点一次数（BestiaryRules.TickSeconds = 1f）")
    scene_loaded = compact(method_body(module, "public override void OnSceneLoaded("))
    if scene_loaded != "if (raid != null && raid.Level == null) CloseRaid(); critters.CloseIfLevelGone();":
        errors.append("OnSceneLoaded 只许各判一次空：刷怪那一趟、小动物那一趟，实际: " + scene_loaded)
    # 小动物占着模型租约，离图就要收。上一关的 LevelManager 随场景销毁后 Unity 的 == 已经当它是 null，只能按引用认「开过一趟」。
    critters = sources.get("BestiaryCritters.cs", "")
    if compact(method_body(critters, "internal void CloseIfLevelGone()")) != "if (!ReferenceEquals(level, null) && level == null) Close();":
        errors.append("小动物切图收尾：开过一趟而且那一关已经拆掉才收，子场景加载不收（BestiaryCritterRuntime.CloseIfLevelGone）")
    critter_tick = compact(method_body(critters, "internal void Tick(LevelManager current, bool modeTookMap, float now)"))
    if ("if (!ReferenceEquals(level, null) && !ReferenceEquals(level, current)) Close();" not in critter_tick
            or "level != null" in critter_tick):
        errors.append("小动物换关卡收尾要按引用比：level != null 对拆掉的关卡不成立，离图时活着的小动物会一直占着模型租约")

    # 4. 出击门控
    tick = compact(method_body(module, "private void Tick()"))
    in_order(tick, [
        "if (raid != null && raid.Level != level) CloseRaid();",
        "bool modeTookMap = ModeTookMap();",
        "if (rejectedLevel == level) return;",
        "if (level.IsBaseLevel || !level.IsRaidMap || modeTookMap) { rejectedLevel = level; return; }",
        "if (!TryGetRaidNow(out ready, out readyScene, out modScene)) return;",
        "if (roster.Level != level || roster.Ceiling.Value == 0) return;",
        "raid = TryOpenRaid(level, modScene);",
        "if (raid == null) { rejectedLevel = level; return; }",
        "if (modeTookMap) raid.Freeze();",
        "raid.Tick(TryGetRaidNow(out player, out scene, out modNow) ? player : null, Time.time);",
    ], "BestiaryRuntimeModule.Tick 的门控", errors)
    raid_now = compact(method_body(module, "private bool TryGetRaidNow("))
    if raid_now != ("if (FieldAdventureSupport.TryGetModRaid(owner, out player, out scene, out modScene)) return true; "
                    "modScene = null; return FieldAdventureSupport.TryGetRaid(owner, out player, out scene);"):
        errors.append("出击判据只许先认三张 Mod 图（TryGetModRaid）、再走普通出击判据（TryGetRaid），实际: " + raid_now)
    open_body = compact(method_body(module, "private BestiaryRaid TryOpenRaid("))
    for needle in ("catalog.BiomeForScene(modScene ?? MultiSceneCore.MainSceneID)",
                   "if (biome == null || !biome.Wired || biome.Official == (modScene != null)) return null;",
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
        "lairs.Tick(player, playerScene);",
        "if (!frozen) stormField.Tick(player, now);",
        "habitats.Tick();",
        "DismissOrphans();",
        "if (frozen) { RecallUnengaged(player, playerScene); lastBlock = BestiarySpawnBlock.Frozen; return; }",
        "context = PickContext(now);",
        "if (ContinuePack(player, now)) return;",
        "int lair = lairs.Due(player, playerScene);",
        "if (lair >= 0) { TrySpawnLair(lair, player, playerScene); return; }",
        "if (ContinueBrood(player, playerScene, now)) return;",
        "lastBlock = BestiaryRules.CanSpawnHabitat(Biome, census, now - openedAt, frozen);",
        "if (lastBlock == BestiarySpawnBlock.None) TrySpawnHabitat(player, playerScene, now);",
    ], "BestiaryRaid.Tick 的点数、上限、收回与刷怪顺序", errors)
    # P5 合并后召唤物收回（DismissOrphans）也在冻结判断之前、紧跟巢穴：两者都要在冻结时照常跑。
    if "ecology.Tick(player, now); lairs.Tick(player, playerScene); if (!frozen) stormField.Tick(player, now); habitats.Tick(); DismissOrphans(); if (frozen)" not in raid_tick:
        errors.append("巢穴（P2）与兽窝每秒在习性层之后、冻结判断之前点一次（冻结时也要挂 / 换图钉）；岚潮的落点在兽窝之前点（第一下定岚眼，兽窝才按岚眼挂图钉），模式占图就停")
    lair_spawn = compact(method_body(raid, "private void TrySpawnLair("))
    in_order(lair_spawn, ["if (BestiaryRules.CanSpawnFollower(aliveCap, census, frozen) != BestiarySpawnBlock.None) { RecallOneForCeiling(at, playerScene); return; }",
                          "attempts++;", "lairs.BeginSpawn(site);",
                          "Spawn(pick, PickSource(pick), position, playerScene, Facing(at, position), null, packSize);"],
             "TrySpawnLair（巢穴主照存活上限与性能上限挡，满了先收回一只没交手的；登记在途再发起）", errors)
    if len(re.findall(r"\bOfficialCeiling\s*=(?!=)", raid)) != 3 or "s.OfficialCeiling = roster.Ceiling.Value;" not in raid:
        errors.append("性能上限只许取自 roster.Ceiling.Value（Tick、即时名额、F3 读数各一处）")
    if len(re.findall(r"\bTrySpawnHabitat\(", raid)) != 2 or re.search(r"\b(TrySpawn|CanSpawn)\(", raid + rules):
        errors.append("普通刷怪只许 Tick 里调一处 TrySpawnHabitat（每秒最多发起一只）；环带的 TrySpawn / CanSpawn 已删，不许回来")
    if len(re.findall(r"(?<![\w.])Spawn\(", raid)) != 5:
        errors.append("Spawn 只许在 TrySpawnHabitat、ContinuePack、TrySpawnLair 里各调一处，外加 Dev 构建里 DevSpawnFamily 一处")
    dev_spawn_at = raid.find("internal string DevSpawnFamily(")
    dev_open = raid.rfind("#if BOSSRUSH_DEV", 0, dev_spawn_at)
    dev_close = raid.find("#endif", dev_open) if dev_open >= 0 else -1
    if dev_spawn_at < 0 or dev_open < 0 or dev_close < dev_spawn_at:
        errors.append("DevSpawnFamily（全自动验收的 spawn）只许在 #if BOSSRUSH_DEV 里")
    else:
        dev_spawn = compact(method_body(raid, "internal string DevSpawnFamily("))
        in_order(dev_spawn, ["BestiarySpawnBlock block = SpawnBlockNow();",
                             "if (block != BestiarySpawnBlock.None) return \"blocked_\" + block;",
                             "if (showcase && !F3GameplayValidationRunner.AutotestWriteAllowed(out gate)) return gate;",
                             "bool close = showcase && families[pick].PackFamily == null;",
                             "float minimum = close ? 3f : BestiaryRules.OfficialMinSpawnDistance;",
                             "float distance = close ? 6f : Mathf.Max(meters, minimum + 2f);",
                             "(position - at).sqrMagnitude < min) continue;",
                             "BestiaryPointInView(camera, position + Vector3.up * 0.8f)",
                             "Spawn(pick, PickSource(pick), position, playerScene, Facing(at, position), null, packSize,",
                             "minimumDistance: minimum, completed: completed, stillRequested: currentTrial);"],
                 "DevSpawnFamily（展示单体检查写门和近景，编队仍用通常距离，异步结束复核）", errors)
        outside = raid[:dev_open] + raid[dev_close:]
        if len(re.findall(r"(?<![\w.])Spawn\(", outside)) != 4:
            errors.append("正式构建里 Spawn 仍只许在 TrySpawnHabitat、ContinuePack、TrySpawnLair 里各调一处")
    if "if (c.InFlight > 0) return BestiarySpawnBlock.InFlight;" not in compact(method_body(rules, "internal static BestiarySpawnBlock CanSpawnHabitat(")):
        errors.append("CanSpawnHabitat 必须按在途只数挡住下一只（一次只造一只）")
    counts = compact(method_body(raid, "private void CountOfficials(Vector3 at, float now)"))
    in_order(counts, [
        "List<int> slots = roster.Slots;",
        "float sleep = BestiaryRoster.SleepRadius();",
        "while (officialLastSeen.Count < officials.Count) officialLastSeen.Add(UnknownPosition);",
        "if (c == null || c.Health == null || c.Health.IsDead) { Vector3 last = c != null ? c.transform.position : officialLastSeen[i]; "
        "if (!float.IsNaN(last.x)) ecology.OnCorpse(last, now); roster.Ceiling.MarkDead(slots[i], sleep); continue; }",
        "slots[kept] = slots[i]; officialLastSeen[kept] = c.transform.position; officials[kept++] = c;",
        "if (!BestiaryRoster.Awake(c, at, sleep)) continue; census.OfficialActive++;",
        "officials.RemoveRange(kept, officials.Count - kept); slots.RemoveRange(kept, slots.Count - kept); "
        "officialLastSeen.RemoveRange(kept, officialLastSeen.Count - kept);",
    ], "CountOfficials（倒下的退出上限记账并报尸体、格号 / 最后位置与角色同步压缩、醒着的按 activeInHierarchy 且在官方休眠半径内计）", errors)
    # Mod 图守备槽位（计划 6.7）是第四处写入：槽位按「已站一人」进上限且不会倒下；守备角色本身格号 -1，不再占名额（MarkDead 对 -1 直接返回）。
    # 醒着 = 激活且在官方休眠半径内：官方距离休眠只管当前活动场景登记的角色，别的子场景的角色整张图常醒（2026-12-02 37 号实验区整趟 0 只）。
    if compact(method_body(roster, "internal static bool Awake(CharacterMainControl c, Vector3 player, float sleep)")) !=             "return c.gameObject.activeInHierarchy && (c.transform.position - player).sqrMagnitude < sleep * sleep;":
        errors.append("BestiaryRoster.Awake 只许按激活且在官方休眠半径内判醒着")
    garrison_slot = compact(method_body(roster, "internal void AddGarrisonSlot(Vector3 at, int scene)"))
    if garrison_slot != "Ceiling.Add(at.x, at.y, at.z, scene, SleepRadius()); GarrisonSlots++; if (AddPoint(at, scene, false)) OfficialPoints++;":
        errors.append("AddGarrisonSlot 只许按官方休眠半径登记进性能上限、计数、记成刷点，实际: " + garrison_slot)
    garrison_char = compact(method_body(roster, "internal void AddGarrisonCharacter(CharacterMainControl character)"))
    if "Officials.Add(character); Slots.Add(-1);" not in garrison_char or "Ceiling." in garrison_char:
        errors.append("AddGarrisonCharacter 只进清点、格号 -1，不能再进性能上限（名额已由槽位占着）")
    if len(re.findall(r"\bCeiling\.(Add|MarkDead|Reset)\(", roster + raid + module)) != 4:
        errors.append("性能上限只许 Roster.Add / AddGarrisonSlot 登记、CountOfficials 记倒下、Roster.Reset 清零")

    # 6. 刷点玩家走得到
    pick = compact(method_body(raid, "private bool TryPickPoint("))
    in_order(pick, [
        "if (!SpawnPositionHelper.IsReachableAnchor(at)) return false;",
        # P7（计划 6.7）：天空岛只认固定出没点，别的图用 roster 的刷点；判据同一套。
        "List<BestiaryPoint> points = haunts ?? roster.Points;",
        "if (!SameScene(p.Scene, playerScene)) continue;",
        "if (!p.Verified && !BestiaryRules.RouteRetryReady(p.Fails, p.RetryAt, now)) continue;",
        "if (!BestiaryRules.InRing(Biome, (p.Position - at).sqrMagnitude) || NearAnyAlive(p.Position)) continue;",
        "int tries = start < 0 ? 0 : Math.Min(candidates.Count, BestiaryRules.MaxPointTriesPerTick);",
        "float snap = haunts != null ? 4f : 1.5f;",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(p.Position, at, snap, 0f, out resolved)) { unreachable++; continue; }",
        "if (haunts != null && (Mathf.Abs(resolved.y - p.Position.y) > 2.5f || !BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude) || NearAnyAlive(resolved))) continue;",
        "if (!p.Verified) { if (routed) continue; routed = true; if (!FieldAdventureRoute.IsWalkable(at, resolved)) { p.Fails++; p.RetryAt = now + BestiaryRules.RouteRetrySeconds;",
        "p.Verified = true;",
        "if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude)) continue;",
        "position = resolved; scene = p.Scene; source = haunts != null ? BestiaryPointSource.Haunt : p.Sampled ? BestiaryPointSource.Ring "
        ": Biome.Official ? BestiaryPointSource.Official : BestiaryPointSource.Garrison; return true;",
        "if (haunts != null || routed) return false;",
        "if (!TrySamplePoint(at, playerScene, out position)) return false; scene = playerScene; source = BestiaryPointSource.Ring; return true;",
    ], "TryPickPoint 的可达性判据（天空岛只认出没点、不在环上兜底）", errors)
    if len(re.findall(r"\bhaunts\s*=\s*new List<BestiaryPoint>", raid)) != 1 \
            or "if (biome.UsesHaunts)" not in compact(raid) \
            or "haunts.Add(new BestiaryPoint { Position = new Vector3(h.X, h.Y, h.Z), Scene = -1 });" not in compact(raid):
        errors.append("天空岛的出没点只在构造里按数据表建一次（场景包里的子场景 -1）")
    night = compact(method_body(raid, "private bool AtNight()"))
    if "if (!Biome.Official) return SkyIslandNight.IsNight(SkyIslandLighting.ClockHours());" not in night \
            or "TimeOfDayController.Instance.AtNight" not in night:
        errors.append("判夜：三张 Mod 图读 SkyIslandNight（和画面同一口径），官方图读官方 AtNight（计划 6.7）")
    spawn_head = compact(method_body(raid, "private async void Spawn("))
    in_order(spawn_head, ["BestiaryPointSource pointSource = pendingSource; pendingSource = BestiaryPointSource.None;",
                          "spawned++;", "if (pointSource != BestiaryPointSource.None) { sourceSpawned[(int)pointSource]++;"],
             "Spawn 在同步段取走刷点来源、留下才记数", errors)
    sample = compact(method_body(raid, "private bool TrySamplePoint("))
    in_order(sample, [
        "int ground = GameplayDataSettings.Layers.groundLayerMask;",
        "for (int k = 0; k < BestiaryRules.MaxSamplesPerTick; k++)",
        "BestiaryRules.RingOffset(Seed, attempts, k, Biome.RingMin, Biome.RingMax, out dx, out dz);",
        "if (!Physics.Raycast(top, Vector3.down, out hit, SampleRayHeight * 2f, ground, QueryTriggerInteraction.Ignore)) continue;",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(hit.point, at, BestiaryRules.SampleSnap, 0f, out resolved)) { unreachable++; continue; }",
        "if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude) || NearAnyAlive(resolved)) continue;",
        "if (!FieldAdventureRoute.IsWalkable(at, resolved)) { unreachable++; return false; }",
        "roster.AddSampled(resolved, playerScene);",
        "position = resolved; return true;",
    ], "TrySamplePoint（打地面、吸附连通、判环与间距、真算路与选点共用每秒一次、通过才记）", errors)
    if compact(method_body(roster, "internal void AddSampled(Vector3 at, int scene)")) != \
            "if (!AddPoint(at, scene, true)) return; SampledPoints++; Points[Points.Count - 1].Sampled = true;":
        errors.append("AddSampled 只许记成已核刷点、计数并标成环上取的（P7 刷点来源）")
    if len(re.findall(r"\bTrySamplePoint\(", raid)) != 2 or len(re.findall(r"\bAddSampled\(", raid)) != 1:
        errors.append("环上兜底取点只许在 TryPickPoint 末尾调一处，记成已核刷点只许在它真算路通过之后")

    # 7. 造怪六步
    spawn = compact(method_body(raid, "private async void Spawn("))
    in_order(compact(method_body(raid, "private BestiarySpawnBlock SpawnBlockNow(")), [
        "if (disposed || frozen) return BestiarySpawnBlock.Frozen;",
        "if (!completing && inFlight > 0) return BestiarySpawnBlock.InFlight;",
        "var current = new BestiaryCensus { OfficialCeiling = roster.Ceiling.Value };",
        "BestiaryMember member = live[i].Member; if (member == null || !member.Alive) continue;",
        "bool active = member.Character.gameObject.activeInHierarchy;",
        "if (live[i].Habitat >= 0) { current.HabitatAlive++; if (active) current.HabitatActive++; } else { current.Alive++; if (active) current.Active++; }",
        "float sleep = player == null ? float.PositiveInfinity : BestiaryRoster.SleepRadius();",
        "if (c != null && BestiaryRoster.Awake(c, at, sleep) && c.Health != null && !c.Health.IsDead) current.OfficialActive++;",
        "return BestiaryRules.CanSpawnFollower(habitat ? int.MaxValue : aliveCap, current, false);",
    ], "异步发起和留场时按真实在途与角色重新核对名额（窝成员不占存活上限、照算性能上限）", errors)
    in_order(compact(method_body(raid, "private bool TrySpawnPlayer(")), [
        "LevelManager.Instance == Level && ReferenceEquals(module.Raid, this) && !BossRushMapSelectionHelper.HasPendingEntryFlow",
        "module.RaidNow(out player, out current, out modScene) && TryPlayerScene(out playerScene) && SameScene(scene, playerScene);",
    ], "留场前核对本趟关卡、模式与当前子场景", errors)
    in_order(spawn, [
        "boss = family.Slot == BestiarySlot.Lair && brood.Kind == BestiaryBroodKind.None;",
        "lastBlock = SpawnBlockNow(habitat: habitat >= 0);", "if (lastBlock != BestiarySpawnBlock.None || !TrySpawnPlayer(scene, out main)) return;",
        "inFlight++; reserved = true;",
        "clone = UnityEngine.Object.Instantiate(source);",
        'clone.name = source.name + "(Clone) BossRush_Bestiary_" + family.Id;',
        "clone.setActiveByPlayerDistance = false;",
        "clone.dropBoxOnDead = false;",
        "BestiaryActors.Tune(clone, family, storm);",
        "if (boss) lairs.TuneBoss(clone);",
        "TuneMechanics(clone, family, brood);",
        "created = await clone.CreateCharacterAsync(position, facing, scene, null, false);",
        "if (created == null || created.Health == null || created.Health.IsDead || !TrySpawnPlayer(scene, out main) || (stillRequested != null && !stillRequested())) return;",
        "lastBlock = SpawnBlockNow(completing: true, habitat: habitat >= 0); if (lastBlock != BestiarySpawnBlock.None) return;",
        "float min = brood.Kind == BestiaryBroodKind.None ? minimumDistance : 0f;",
        "if ((created.transform.position - main.transform.position).sqrMagnitude < min * min) return;",
        "SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);",
        "BestiaryMember member = BestiaryActors.Adopt(created, family);",
        "if (boss && !lairs.OnBossCreated(member, created.transform.position)) return;",
        "if (stillRequested != null && !stillRequested()) return;",
        "member.Preset = clone; clone = null;",
        "live.Add(new Live { Member = member, Family = familyIndex, Scene = scene, FarSince = -1f, Habitat = habitat });",
        "retained = true;",
        "if (habitat >= 0) habitats.Landed(habitat, member);",
        "else if (brood.Kind == BestiaryBroodKind.None) slotSpawned[(int)family.Slot]++;",
        "if (brood.Kind != BestiaryBroodKind.None) ecology.MarkBrood(member, brood);",
        "ecology.OnSpawned(member, familyIndex, leader != null && leader.Alive ? leader : null);",
        "if (packSize > 0) { packLeader = member; packFamily = packIndex[familyIndex]; packLeft = packSize;",
        "finally { if (!retained) { if (boss) lairs.SpawnFailed(); if (habitat >= 0) habitats.Failed(habitat); "
        "if (created != null) { created.gameObject.SetActive(false); UnityEngine.Object.Destroy(created.gameObject); } }",
        "if (clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f); if (reserved) inFlight--;",
        "if (completed != null) { try { completed(retained); }",
    ], "BestiaryRaid.Spawn 的造怪六步", errors)
    sites = {n: len(re.findall(r"CreateCharacterAsync\(", s)) for n, s in sources.items() if "CreateCharacterAsync(" in s}
    if sites != {"BestiaryRaid.cs": 1}:
        errors.append("全模块只许 BestiaryRaid.Spawn 一处官方 CreateCharacterAsync，实际 %s" % sites)
    drops = [(n, m) for n, s in sources.items() for m in re.findall(r"dropBoxOnDead\s*=(?!=)\s*([^;]+);", s)]
    if sorted(drops) != [("BestiaryRaid.cs", "false"), ("BestiaryRaid.cs", "member.LootDeath.WithBox")]:
        errors.append("只许克隆默认关闭箱子、死亡前缀按结算打开，实际 %s" % drops)
    settlement = compact(method_body(raid, "internal void SettleMemberLoot("))
    in_order(settlement, [
        "if (disposed || character == null || character.IsMainCharacter) return;",
        "BestiaryMember member = character.GetComponent<BestiaryMember>();",
        "if (!ReferenceEquals(live[i].Member, member)) continue;",
        "bool eligible = !BestiaryEcology.IsBrood(member);",
        "if (!member.LootDeath.TrySettle(eligible, lootBudget, ref lootUsed)) return;",
        "character.dropBoxOnDead = member.LootDeath.WithBox;",
        "if (eligible)", "if (!character.dropBoxOnDead) noLootDown++;",
        "BestiaryDrops.OnMemberDown(families[live[i].Family], character, info, member);",
    ], "死亡配额需要已登记成员、去重、排除幼体后再决定投放位置", errors)
    if "lootUsed" in spawn or len(re.findall(r"\bref lootUsed\b", raid)) != 1:
        errors.append("箱子配额只能按有效死亡消耗，不得在 Spawn 预占名额")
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
    in_order(recall, ["live.RemoveAt(index);", "recalledByFamily[m.Family]++;",
                      "if (m.Habitat >= 0) habitats.Stow(m.Habitat, m.Family, m.Member);",
                      "ecology.Forget(m.Member);", "go.SetActive(false);", "UnityEngine.Object.Destroy(go);"],
             "Recall（注销习性、停用并销毁）", errors)
    for banned in (r"\bHurt\(", r"\bDamageInfo\b", r"\bKill", r"\bDie\b", r"\bIsDead\s*=(?!=)", r"\bdownByFamily\b", r"\blootUsed\b"):
        if re.search(banned, recall):
            errors.append("收回不能经伤害或死亡、也不算倒下（%s）：直接销毁，不掉东西、不算击杀" % banned)
    release_raid = strip_disabled_regions(raid.replace("#if BOSSRUSH_DEV", "#if false"))
    members = compact(method_body(release_raid, "private void CountMembers("))
    dev_members = compact(method_body(raid, "private void CountMembers("))
    distance_marker = ("if (BestiaryRules.RecallDue(m.FarSince, now)) { #if BOSSRUSH_DEV "
                       "member.DevRecalledForDistance = SameScene(m.Scene, playerScene) && FullHealth(c) "
                       "&& d2 > Biome.RecallDistance * Biome.RecallDistance; #endif Recall(i, m);")
    if "DevRecalledForDistance" in release_raid or raid.count("DevRecalledForDistance =") != 1 or distance_marker not in dev_members:
        errors.append("专用测试的距离收回标记只许在同场景满血且实际超距的角色满足 RecallDue 时置位")
    reset = compact(method_body(raid, "internal void DevResetFamilyTrial()"))
    if "DevResetFamilyTrial" in release_raid or "if (live[i].Member != null && live[i].Member.Alive) Recall(i, live[i]);" not in reset:
        errors.append("家族测试准备只许在 Dev 收回本趟由百兽志管理的活体")
    in_order(members, [
        "if (member == null || !member.Alive) { downByFamily[m.Family]++; if (m.Habitat >= 0) habitats.OnDown(m.Habitat, member); live.RemoveAt(i); continue; }",
        "bool nearLair = member.LairRadius > 0f && BestiaryLairRules.NearHome(at.x - member.LairCenter.x, at.z - member.LairCenter.z);",
        "if (!IsMarchingVisitor(c) && BestiaryRules.FarNow(Biome, d2, FullHealth(c), SameScene(m.Scene, playerScene), nearLair)) { if (m.FarSince < 0f) m.FarSince = now; } else m.FarSince = -1f;",
        "if (BestiaryRules.RecallDue(m.FarSince, now)) { Recall(i, m); continue; }",
    ], "CountMembers（倒下计数、跑远计时与收回）", errors)
    for sig in ("private bool RecallOneForCeiling(", "private void RecallUnengaged("):
        if "BestiaryRules.OverflowRecallable(" not in compact(method_body(raid, sig)):
            errors.append("%s 只收 OverflowRecallable 判定能收的（没交手、不当面消失）" % sig)
    recall_calls = len(re.findall(r"(?<![\w.])Recall\(", release_raid))
    if recall_calls != 4:
        errors.append("Recall 只许在 CountMembers / RecallOneForCeiling / RecallUnengaged 三处调用，实际调用 %d 处" % (recall_calls - 1))

    # 13. 机制库代刷（partial 文件 Mechanics/BestiaryRaidBrood.cs）
    brood_src = sources.get("BestiaryRaidBrood.cs", "")
    if not brood_src:
        errors.append("缺少 Bestiary/Mechanics/BestiaryRaidBrood.cs（机制库代刷）")
    in_order(compact(method_body(brood_src, "private bool ContinueBrood(")), [
        "if (!ecology.BroodPending) return false;",
        "lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);",
        "if (lastBlock != BestiarySpawnBlock.None) return true;",
        "if (!ecology.TakeBrood(out brood)) return false;",
        "lastSpawnAt = now;",
        "Spawn(brood.Family, PickSource(brood.Family), position, playerScene, Facing(player.transform.position, position), leader, 0, brood);",
        "return true;",
    ], "ContinueBrood（挡法同补手下、一秒一只、记时刻、经同一个 Spawn）", errors)
    ecology_tick = compact(method_body(sources["BestiaryEcology.cs"], "internal void Tick("))
    in_order(ecology_tick, ["ExpireBrood(now);", "TickMember(m, hasPlayer, at, now);"],
             "每秒先释放过期幼体队列，再由现有成员申请新名额", errors)
    brood_spawns = re.findall(r"(?<![\w.])Spawn\(", brood_src)
    if len(brood_spawns) != 1 or "Spawn(" not in (method_body(brood_src, "private bool ContinueBrood(") or ""):
        errors.append("代刷只许在 ContinueBrood 里调一处 Spawn，实际 %d 处" % len(brood_spawns))
    if len(re.findall(r"\bContinueBrood\(", raid)) != 1 or len(re.findall(r"\bDismissOrphans\(", raid)) != 1:
        errors.append("ContinueBrood 与 DismissOrphans 只许在 BestiaryRaid.Tick 里各调一处")
    orphans = compact(method_body(brood_src, "private void DismissOrphans()"))
    in_order(orphans, ["for (int i = live.Count - 1; i >= 0; i--)", "!BestiaryEcology.Orphaned(member)) continue;", "Recall(i, m);"],
             "DismissOrphans（倒序、只收本体没了的召唤物、经 Recall）", errors)
    if len(re.findall(r"(?<![\w.])Recall\(", brood_src)) != 1:
        errors.append("代刷文件里只许 DismissOrphans 一处 Recall")
    for banned in (r"CreateCharacterAsync\(", r"\bDestroy\(", r"dropBoxOnDead", r"\blootUsed\b", r"\binFlight\s*[-+]", r"setActiveByPlayerDistance"):
        if re.search(banned, brood_src):
            errors.append("代刷文件不自己造怪 / 销毁 / 动掉落预算与在途（%s）：一律走 Spawn 与 Recall" % banned)
    tune_mech = compact(method_body(brood_src, "private static void TuneMechanics("))
    if not tune_mech.startswith("BestiaryGait gait = BestiaryMechanicRules.FindGait(family.Gait);") \
            or "if (brood.Kind == BestiaryBroodKind.None || !(brood.Health > 0f)) return;" not in tune_mech \
            or re.search(r"(?<![\w.])(?!clone\.)\w+\.\w+\s*[-+*/]?=(?!=)", tune_mech):
        errors.append("TuneMechanics 只改克隆 preset（盲听视距 / 听力、幼体生命 / 经验），实际: " + tune_mech)

    # 14. 世界事件（partial 文件 Events/BestiaryRaidEvents.cs）
    ev = sources.get("BestiaryRaidEvents.cs", "")
    if not ev:
        errors.append("缺少 Bestiary/Events/BestiaryRaidEvents.cs（世界事件）")
    for needle, label in (
        ("context = PickContext(now); TickEvents(player, playerScene, now); "
         "if (horde && hordeMembers.Count == 0 && ContinueHorde(player, playerScene, now)) return; "
         "if (ContinuePack(player, now)) return;",
         "事件先记账，空场兽潮优先于手下、巢穴、代刷和斥候使用一个可用名额"),
        ("if (ContinueBrood(player, playerScene, now)) return; if (ContinueEvents(player, playerScene, now)) return; "
         "if (ContinueMimic(player, playerScene, now)) return; lastBlock = BestiaryRules.CanSpawnHabitat(",
         "ContinueEvents 在代刷之后、ContinueMimic 在事件之后，都在兽窝之前（一秒最多一只；入镜不再补刷角色）"),
    ):
        if needle not in raid_tick:
            errors.append("BestiaryRaid.Tick：" + label)
    if "if (horde && hordeMembers.Count > 0) ContinueHorde(player, playerScene, now); return horde;" not in compact(method_body(ev, "private bool ContinueEvents(")):
        errors.append("斥候之后只调度已有目标的兽潮，空场不能在同一秒二次尝试")
    for call in ("TickEvents", "ContinueEvents", "FrameEvents", "ForgetEvent", "DisposeEvents", "OnEventCreated", "OnEventSpawned",
                 "RedMoonPick", "AppendSharedFamilies"):
        if len(re.findall(r"\b%s\(" % call, raid)) != 1:
            errors.append("%s 只许在 BestiaryRaid.cs 里调一处，实际 %d 处" % (call, len(re.findall(r"\b%s\(" % call, raid))))
    if "int pick = RedMoonPick(BestiaryRules.PickFamily(families, pickWeights, spawnedByFamily, rareRolled, ctx, Seed, attempts));" \
            not in compact(method_body(raid, "private bool WakeNest(")):
        errors.append("窝醒来挑出的家族经 RedMoonPick（赤月夜每两窝换一窝赤月夜家族），只换家族、不绕开挑选")
    in_order(spawn, [
        "if (boss && !lairs.OnBossCreated(member, created.transform.position)) return;",
        "if (!boss && !OnEventCreated(member, family, brood)) return;",
        "member.Preset = clone; clone = null;",
        "ecology.OnSpawned(",
        "OnEventSpawned(member, familyIndex, created, scene, leader, brood, tag);",
        "if (packSize > 0)",
    ], "Spawn 的事件接点（装身体在入列之前、装不上这只不刷；记账在入列之后）", errors)
    in_order(recall, ["pins.RemoveOn(m.Member.Character);", "ForgetEvent(m.Member);", "go.SetActive(false);"],
             "Recall（销毁前撤事件身体、从事件名单拿掉）", errors)
    if "lairs.Dispose(); stormField.Dispose(); habitats.Dispose(); DisposeEvents(); pins.Dispose();" not in compact(method_body(raid, "public void Dispose()")):
        errors.append("BestiaryRaid.Dispose 在巢穴之后收岚潮的落点（晶簇）、关兽窝、再收掉事件（DisposeEvents），最后关图钉")
    if "frozen = true; EndEvents();" not in compact(method_body(raid, "internal void Freeze()")):
        errors.append("Freeze 要当场收掉事件（EndEvents：赤月夜、兽潮、斥候记账）")
    ev_spawns = re.findall(r"(?<![\w.])Spawn\(", ev)
    if len(ev_spawns) != 4:
        errors.append("事件文件里的 Spawn 只许斥候、猎杀队、兽潮、钓鱼第 2 档（TrySpawnFished）四处，实际 %d 处" % len(ev_spawns))
    in_order(compact(method_body(ev, "internal bool TrySpawnFished(")), [
        "if (disposed || !redMoon || redMoonFamily < 0) return false;",
        "lastBlock = SpawnBlockNow();",
        "if (lastBlock != BestiarySpawnBlock.None) return false;", "lastSpawnAt = now;", "Spawn(redMoonFamily,",
        "minimumDistance: 0f, completed: completed, stillRequested: stillRequested);"],
        "TrySpawnFished（钓上来的赤月夜家族：只在赤月夜里、按补手下的挡法挡住上限与冻结，只刷本群系赤月夜家族）", errors)
    anchor = compact(method_body(ev, "private bool EnsureHordeAnchor("))
    horde = compact(method_body(ev, "private bool ContinueHorde("))
    if "BestiaryEventRules.ReuseHordeAnchor(SameScene(hordeScene, playerScene), (hordeAnchor - at).sqrMagnitude)" not in anchor:
        errors.append("兽潮旧来向按同一子场景、最小刷新距离和漂移边界复用")
    in_order(horde, ["if (!TryFollowerPoint(hordeAnchor, at, out position)) { hordeAnchored = false;",
                    "hordeIndex++;", "hordeBatchLeft--;"],
             "落脚点无法补兽潮成员时换来向，成功取点才消耗批次", errors)
    for sig in ("private bool SpawnScout(", "private bool SpawnHunters(", "private bool ContinueHorde("):
        body = compact(method_body(ev, sig))
        in_order(body, ["lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);",
                        "if (lastBlock != BestiarySpawnBlock.None) return true;", "lastSpawnAt = now;", "Spawn("],
                 "%s（先按补手下的挡法挡住上限与冻结、记下时刻再发起）" % sig, errors)
    horde_body = compact(method_body(ev, "private bool ContinueHorde("))
    if "BestiaryEventRules.HordeBatch(BestiaryRules.RoomOf(aliveCap, census), hordeKilled, hordeMembers.Count," not in horde_body:
        errors.append("兽潮一批的只数按空出来的名额定（HordeBatch(RoomOf(...))），不突破存活上限与性能上限")
    release_room = compact(method_body(ev, "private void YieldRoomForHorde("))
    in_order(horde, ["if (hordeMembers.Count == 0 && (lastBlock == BestiarySpawnBlock.AliveCap || lastBlock == BestiarySpawnBlock.OfficialActive))",
                     "YieldRoomForHorde(player.transform.position, playerScene);", "if (lastBlock != BestiarySpawnBlock.None) return true;",
                     "int generation = hordeCount;", "stillRequested: () => horde && hordeCount == generation"],
             "兽潮没有成员可打且名额已满才让位，另一次清点才补刷，异步返回仍需同场兽潮", errors)
    in_order(release_room, ["!AmbientRoomMember(m)", "ecology.Chasing(m)", "!FullHealth(c)", "c.Health.Invincible",
                           "!BestiaryEventRules.OpensHordeSlot(census, aliveCap, c.gameObject.activeInHierarchy)",
                           "!BestiaryRules.OverflowRecallable(", "camera.WorldToViewportPoint(", "if (index < 0) return;", "Recall(index, live[index]);"],
             "兽潮让位保护特殊、正在交手、受伤和镜头里的成员，两个上限必须允许下一批", errors)
    ambient = compact(method_body(ev, "private bool AmbientRoomMember("))
    in_order(ambient, ["m.Ecology != ecology", "!BestiaryRules.Regular(families[m.FamilyIndex])", "m.Leader != null",
                       "BestiaryEcology.IsBrood(m)", "m.Mech.Mounted", "m.Mech.Rider != null", "m.Mech.Loot >= 0",
                       "!ReferenceEquals(scout, m) && !hunters.Contains(m) && !hordeMembers.Contains(m)"],
             "腾位覆盖普通、夜行和天气居民，并保护其他在运行的玩法", errors)
    if len(re.findall(r"(?<![\w.])Recall\(", ev)) != 2 or "Recall(" not in (method_body(ev, "private void RecallScout(") or ""):
        errors.append("事件只有收斥候及空兽潮为下一批腾位可直接收回成员")
    hush = compact(method_body(ev, "private void HushScout("))
    in_order(hush, ["if (scoutPhase == BestiaryScoutPhase.Pending) { scoutPhase = BestiaryScoutPhase.Gone; return; }",
                    "scoutPhase != BestiaryScoutPhase.Out || scoutAlerted", "scout.Mode == BestiaryEcoMode.Flee) return;",
                    "camera.WorldToViewportPoint(", "scoutPhase = BestiaryScoutPhase.Gone; RecallScout();"],
             "岚君在场时只收没惊动、出了画面的斥候", errors)
    if len(re.findall(r"(?<![\w.])RecallScout\(\);", ev)) != 2 or "RecallScout();" not in (method_body(ev, "private void EscapeScout(") or ""):
        errors.append("斥候只在逃掉和岚君来了这两处收回")
    events_tick = compact(method_body(ev, "private void TickEvents("))
    in_order(events_tick, ["if (!horde && StormLord.Active == null && BestiaryEventRules.HordeDawnRolled(Seed, lairKilled, dawn)) StartHorde(",
                           "if (StormLord.Active != null) HushScout();", "if (scoutPhase != BestiaryScoutPhase.None) TickScout(player, now);"],
             "打岚君时黎明不起兽潮、斥候先收再记账", errors)
    for banned in (r"CreateCharacterAsync\(", r"\bDestroy\(", r"dropBoxOnDead", r"\blootUsed\b", r"\binFlight\s*[-+]",
                   r"setActiveByPlayerDistance", r"\bcensus\.\w+\s*[-+]?=(?!=)", r"\baliveCap\s*=(?!=)", r"\bOfficialCeiling\b"):
        if re.search(banned, ev):
            errors.append("事件文件不自己造怪 / 销毁 / 动掉落预算、在途、点数与上限（%s）：一律走 Spawn 与 Recall" % banned)

    # 15. 拟态（partial 文件 Mechanics/BestiaryRaidMimic.cs）
    mimic_src = sources.get("BestiaryRaidMimic.cs", "")
    if not mimic_src:
        errors.append("缺少 Bestiary/Mechanics/BestiaryRaidMimic.cs（拟态点名刷）")
    at_dev = mimic_src.find("#if BOSSRUSH_DEV")
    mimic_release = mimic_src if at_dev < 0 else mimic_src[:at_dev]
    in_order(compact(method_body(mimic_src, "private bool ContinueMimic(")), [
        "if (mimicIndex == -2) PlanMimic();",
        "if (mimicIndex < 0 || !mimicRolled || mimicTries >= MimicTries) return false;",
        "if (slotSpawned[(int)BestiarySlot.Mimic] >= BestiaryMechanicJudge.MimicPerRaid || now - openedAt < mimicDelay) return false;",
        "if (BestiaryRules.CanSpawnFollower(aliveCap, census, frozen) != BestiarySpawnBlock.None) return false;",
        "attempts++; mimicTries++;",
        "if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return true; }",
        "lastSpawnAt = now; pendingSource = source;",
        "Spawn(mimicIndex, PickSource(mimicIndex), position, scene, Facing(at, position), null, 0);",
    ], "ContinueMimic（掷中、到点、未满、挡法同补手下、同一个刷点与 Spawn）", errors)
    plan = compact(method_body(mimic_src, "private void PlanMimic()"))
    if "if (families[i].Slot == BestiarySlot.Mimic)" not in plan             or "mimicRolled = mimicIndex >= 0 && BestiaryMechanicJudge.MimicRolled(Seed, BestiaryMechanicJudge.MimicChance);" not in plan             or "mimicDelay = BestiaryMechanicJudge.MimicDelay(Seed);" not in plan:
        errors.append("PlanMimic 按种子掷一次（MimicRolled / MimicChance）、定摆出来的时刻（MimicDelay）")
    if len(re.findall(r"(?<![\w.])Spawn\(", mimic_release)) != 1:
        errors.append("拟态文件（#if BOSSRUSH_DEV 之外）只许 ContinueMimic 一处 Spawn，实际 %d 处" % len(re.findall(r"(?<![\w.])Spawn\(", mimic_release)))
    for banned in (r"CreateCharacterAsync\(", r"\bDestroy\(", r"dropBoxOnDead", r"\blootUsed\b", r"\binFlight\s*[-+]", r"setActiveByPlayerDistance",
                   r"\bRecall\(", r"\bcensus\.\w+\s*[-+]?=(?!=)", r"\baliveCap\s*=(?!=)"):
        if re.search(banned, mimic_src):
            errors.append("拟态文件不自己造怪 / 销毁 / 收回、不动掉落预算、在途与上限（%s）：一律走 Spawn" % banned)
    for call in ("ContinueMimic", "OpenMimics", "DisposeMimics"):
        if len(re.findall(r"\b%s\(" % call, raid)) != 1:
            errors.append("%s 只许在 BestiaryRaid.cs 里调一处" % call)
    if "if (!TryPlayerScene(out playerScene)) return; lost.Tick(playerScene);" not in raid_tick:
        errors.append("失物账每秒在读到主角子场景之后、别的事之前记一次（主角倒下的那一秒也照记）")
    if "disposed = true; DisposeMimics(); ecology.Dispose();" not in compact(method_body(raid, "public void Dispose()")):
        errors.append("BestiaryRaid.Dispose 先送回失物（DisposeMimics）再关习性层")
    if not compact(method_body(raid, "internal BestiaryRaid(")).endswith(
            "lairMemory, pins); habitats = new BestiaryHabitats(biome, seed, pins, HabitatBlocks(biome), roster.Points, "
            "biome.Official ? (Func<Vector3, string, bool>)HabitatGround : null); "
            "stormField = new StormSurgeField(this, habitats, roster, catalog.StormRatios, seed, now); OpenMimics();"):
        errors.append("兽窝在巢穴之后建、岚潮的落点在兽窝之后建、失物账在构造末尾建（OpenMimics，习性层、巢穴、兽窝与图钉都建好之后）")

    # 16. 风痕（partial 文件 StormSurge/BestiaryRaidWindscar.cs）
    ws = sources.get("BestiaryRaidWindscar.cs", "")
    if not ws:
        errors.append("缺少 Bestiary/StormSurge/BestiaryRaidWindscar.cs（风痕）")
    in_order(compact(method_body(ws, "internal string TrySpawnWindscar(")), [
        "if (disposed || frozen) return \"frozen\";",
        "lastBlock = SpawnBlockNow();",
        "if (lastBlock != BestiarySpawnBlock.None) return \"blocked_\" + lastBlock;",
        "if (player == null || !TryPlayerScene(out playerScene) || !TrySpawnPlayer(playerScene, out player)) return \"no_player\";",
        "if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return \"no_point\"; }",
        "lastSpawnAt = now;", "pendingSource = source;",
        "Spawn(index, PickSource(index), position, scene, Facing(at, position), null, 0, default(BestiaryBroodRequest), BestiaryEventTag.Windscar);",
    ], "BestiaryRaid.TrySpawnWindscar（先按补手下的挡法挡住上限与冻结、经 TryPickPoint 选点、记下时刻与来源再发起）", errors)
    if ws.count("windscarSpawned++;") != 1 or "windscarSpawned++;" not in compact(method_body(ws, "private void OnWindscarSpawned(")):
        errors.append("风痕只在成功留场后占用每趟配额")
    if len(re.findall(r"(?<![\w.])Spawn\(", ws)) != 1:
        errors.append("风痕文件里的 Spawn 只许 TrySpawnWindscar 一处，实际 %d 处" % len(re.findall(r"(?<![\w.])Spawn\(", ws)))
    for banned in (r"CreateCharacterAsync\(", r"\bDestroy\(", r"(?<![\w.])Recall\(", r"dropBoxOnDead", r"\blootUsed\b", r"\binFlight\s*[-+]",
                   r"setActiveByPlayerDistance", r"\bcensus\.\w+\s*[-+]?=(?!=)", r"\baliveCap\s*=(?!=)", r"\bOfficialCeiling\b"):
        if re.search(banned, ws):
            errors.append("风痕文件不自己造怪 / 销毁 / 收回 / 动掉落预算、在途、点数与上限（%s）：一律走 Spawn" % banned)
    if len(re.findall(r"\bLocalizeWindscar\(", raid)) != 1 or \
            "catalog.FamiliesOf(biome.Id, all); AppendSharedFamilies(catalog, all); LocalizeWindscar(all, biome.Id);" not in compact(raid):
        errors.append("LocalizeWindscar 只在构造里、并进全图共用家族之后调一处")
    if "case BestiaryEventTag.Windscar: OnWindscarSpawned(member, created, scene, family); break;" not in compact(ev):
        errors.append("OnEventSpawned 把风痕转进 OnWindscarSpawned（换色、标图钉）")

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
        "RareSpawned = slotSpawned[(int)BestiarySlot.Rare],", 'EliteSpawned = slotSpawned[(int)BestiarySlot.Elite] + (Biome.Id == "Moonwatch" ? BestiaryRules.ElitePerRaid - 1 : 0),',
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
        "if (!TryFollowerPoint(leaderAt, at, out position)) { lastBlock = BestiarySpawnBlock.NoPoint; return !ecology.BroodPending; }",
        "packLeft--;",
        "lastSpawnAt = now;",
        "Spawn(packFamily, PickSource(packFamily), position, packScene, Facing(at, position), leader, 0);",
    ], "ContinuePack（领队在、没超时才补；挡法同存活与性能上限；一秒一只）", errors)
    follower = compact(method_body(raid, "private bool TryFollowerPoint(Vector3 leaderAt, Vector3 playerAt, out Vector3 position)"))
    in_order(follower, [
        "float min = BestiaryRules.OfficialMinSpawnDistance * BestiaryRules.OfficialMinSpawnDistance;",
        "for (int k = 0; k < BestiaryRules.MaxFollowerTries; k++)",
        "BestiaryRules.FollowerOffset(Seed, attempts, k, out dx, out dz);",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(leaderAt.x + dx, leaderAt.y, leaderAt.z + dz), leaderAt, 1.5f, 0f, out resolved)) { unreachable++; continue; }",
        "if ((resolved - playerAt).sqrMagnitude < min) continue;",
        "if (!FieldAdventureRoute.IsWalkable(leaderAt, resolved)) { unreachable++; continue; }",
        "position = resolved; return true;",
    ], "TryFollowerPoint（领队身边吸附连通、先判 25 m 玩家间距再寻路）", errors)
    if len(re.findall(r"\bContinuePack\(", raid)) != 2 or len(re.findall(r"\bpackLeft\s*=(?!=)", raid)) != 2:
        errors.append("补手下只许在 Tick 里调一处 ContinuePack，只数只在刷出精英时设、EndPack 时清")

    # 12. 习性层归出击所有
    # 联机版（2026-12-25）：Tick 多一处，只在 DriveForTeammates 里——联机房主自己倒下、队友还在打时，拿最近的活队友接着驱动招式与巢穴主。
    # 它只从 Tick 的空玩家分支进来，和正常那一处不会在同一秒都跑。
    eco_calls = {k: len(re.findall(r"\becology\.%s\(" % k, raid)) for k in ("Tick", "OnSpawned", "Forget", "OnCorpse", "Dispose")}
    if eco_calls != {"Tick": 2, "OnSpawned": 1, "Forget": 1, "OnCorpse": 1, "Dispose": 1}:
        errors.append("习性层的接点在 BestiaryRaid 里：Tick 两处（正常一处、联机房主倒下后的替身驱动一处），其余各只许一处，实际 %s" % eco_calls)
    stand_in = compact(method_body(raid, "private void DriveForTeammates(float now, int playerScene)"))
    in_order(stand_in, [
        "if (!BossRushCoop.IsHost || SceneLoader.IsSceneLoading) return;",
        "if (main != null && main.Health != null && !main.Health.IsDead) return;",
        "CharacterMainControl mate = BossRushCoop.GetCombatTarget(",
        "if (mate == null || !mate.gameObject.activeInHierarchy) return;",
        "ecology.Tick(mate, now);",
        "lairs.Tick(null, playerScene);",
        "SettleEventsForTeammates(mate);",
    ], "DriveForTeammates（只在联机房主倒下时拿活队友驱动习性层与巢穴，末尾给开着的事件收尾）", errors)
    if len(re.findall(r"\bSettleEventsForTeammates\(", raid)) != 1:
        errors.append("SettleEventsForTeammates 只许在 BestiaryRaid.cs 的 DriveForTeammates 里调一处")
    settle = compact(method_body(sources.get("BestiaryRaidEvents.cs", ""), "private void SettleEventsForTeammates(CharacterMainControl mate)"))
    if settle != ("if (redMoon && !redMoonForced && !AtNight()) EndRedMoon(); if (!horde) return; TickHorde(mate); "
                  "if (horde && hordeMembers.Count == 0 && inFlight == 0) EndHorde(hordeKilled > 0, mate);"):
        errors.append("房主倒下后的事件只收尾：天亮收赤月夜、兽潮清点完场上的就收场，不掷新事件、不补怪，实际: " + settle)
    if len(re.findall(r"\bDriveForTeammates\(", raid)) != 2 \
            or "if (player == null) { DriveForTeammates(now, playerScene); if (frozen) RecallUnengaged(CharacterMainControl.Main, playerScene); return; }" not in raid_tick \
            or raid_tick.count("ecology.Tick(") != 1 or stand_in.count("ecology.Tick(") != 1:
        errors.append("替身驱动只许从 Tick 的空玩家分支进，Tick 自己与 DriveForTeammates 里各只点一次习性层")
    builders = {n: len(re.findall(r"new BestiaryEcology\(", s)) for n, s in sources.items() if "new BestiaryEcology(" in s}
    if builders != {"BestiaryRaid.cs": 1}:
        errors.append("BestiaryEcology 只许由 BestiaryRaid 的构造建一个，实际 %s" % builders)

    # 17. 栖息地（2026-12-19）
    habitat_src = sources.get("BestiaryHabitats.cs", "")
    habitat_rules = sources.get("BestiaryHabitatRules.cs", "")
    if not habitat_src or not habitat_rules:
        errors.append("缺少 Bestiary/Habitat/BestiaryHabitats.cs 或 BestiaryHabitatRules.cs（栖息地）")
    makers = {n: len(re.findall(r"new BestiaryHabitats\(", s)) for n, s in sources.items() if "new BestiaryHabitats(" in s}
    if makers != {"BestiaryRaid.cs": 1}:
        errors.append("BestiaryHabitats 只许由 BestiaryRaid 的构造建一个，实际 %s" % makers)
    blocks = compact(method_body(raid, "HabitatBlocks("))
    in_order(blocks, [
        "Duckov.Scenes.MultiSceneCore core = Duckov.Scenes.MultiSceneCore.Instance;",
        "foreach (Duckov.Scenes.SubSceneEntry.Location location in entry.cachedLocations)",
        'if (head == "Exits") blocks.Add(new KeyValuePair<Vector3, float>(location.position, BestiaryHabitatRules.ExitClear));',
        'else if (head.StartsWith("StartPoints", StringComparison.Ordinal)) blocks.Add(new KeyValuePair<Vector3, float>(location.position, BestiaryHabitatRules.StartClear));',
        "catch (Exception e) { Debug.LogWarning(",
        "foreach (BestiaryLairSite s in biome.Lairs) blocks.Add(new KeyValuePair<Vector3, float>(new Vector3(s.X, s.Y, s.Z), BestiaryHabitatRules.LairClear));",
        "foreach (CharacterMainControl c in roster.Officials) if (IsOfficialBoss(c)) blocks.Add(new KeyValuePair<Vector3, float>(c.transform.position, BestiaryHabitatRules.BossClear));",
    ], "HabitatBlocks（只读官方出生点 / 撤离点缓存、数据表巢穴与开局活着的官方 Boss）", errors)
    if re.search(r"\b(location|entry|core)\.\w+(\.\w+)*\s*=(?!=)", blocks):
        errors.append("HabitatBlocks 对官方子场景缓存只读")
    in_order(compact(method_body(raid, "private static bool HabitatGround(")), [
        "if (!s.IsValid() || !s.isLoaded) return true;",
        "if (astar == null || astar.isScanning) return true;",
        "Pathfinding.NNInfo node = astar.GetNearest(center, Pathfinding.NNConstraint.Walkable);",
        "if (node.node == null) return false;",
        "return BestiaryHabitatRules.Within(p.x - center.x, p.z - center.z, HabitatGroundSnap) && Mathf.Abs(p.y - center.y) <= NestHeightTolerance;",
    ], "HabitatGround（官方图开图时窝中心脚下要有导航面、高差对得上；核不了的照留，不按连通判）", errors)
    if "if (!blocked[i] && ground != null && !ground(c, sites[i].SceneName)) { blocked[i] = true; offGround++; }" not in compact(habitat_src):
        errors.append("站不住的候选窝址要当作挡住、不挑（BestiaryHabitats 构造）")
    if compact(method_body(raid, "private static bool IsOfficialBoss(")) != \
            "return c != null && c.characterPreset != null && c.characterPreset.isBoss && c.Health != null && !c.Health.IsDead;":
        errors.append("官方 Boss 只按 preset.isBoss 且活着判断")
    in_order(compact(method_body(raid, "private void TrySpawnHabitat(")), [
        "if (HerdActive) return;",
        "int den = habitats.Due(at, playerScene, mainScene, now);",
        "if (den < 0) { lastBlock = BestiarySpawnBlock.NoPoint; return; }",
        "if (OfficialBossNear(center)) { habitats.Snooze(den, now + BossSnoozeSeconds); lastBlock = BestiarySpawnBlock.NoPoint; return; }",
        "if (!nest.Woken && !WakeNest(den, nest, now)) return;",
        "if (!TryNestPoint(center, at, out position)) { lastBlock = BestiarySpawnBlock.NoPoint; return; }",
        "if (!nest.Take(out family, out leader)) return;",
        "lastSpawnAt = now;",
        "pendingSource = habitats.IsHaunt(den) ? BestiaryPointSource.Haunt : BestiaryPointSource.Habitat;",
        "Spawn(family, PickSource(family), position, habitats.SceneOf(den), Facing(at, position), leader ? null : habitats.LeaderOf(den), 0, habitat: den);",
    ], "TrySpawnHabitat（牧群让位、到点的窝、Boss 旁推迟、玩家走不过去的推迟、醒窝、先取点再从窝里拿、记时刻与来源、经同一个 Spawn）", errors)
    wake = compact(method_body(raid, "private bool WakeNest("))
    in_order(wake, [
        "BestiaryPickContext ctx = context; ctx.Room = BestiaryCatalog.MaxAliveCap;",
        "ctx.RareSpawned += habitats.PendingOf(BestiarySlot.Rare, families); ctx.EliteSpawned += habitats.PendingOf(BestiarySlot.Elite, families);",
        "if (pick < 0) { nest.RetryAt = now + BestiaryHabitatRules.RetryPickSeconds;",
        "nest.WakeElite(pick, packIndex[pick], followers);",
        "else nest.Wake(pick, family.Slot == BestiarySlot.Rare ? 1 : BestiaryHabitatRules.NestSize(Seed, den, Biome.HabitatSizeMin, Biome.HabitatSizeMax));",
    ], "WakeNest（照常挑家族、醒着的稀有 / 精英窝算已刷、稀有 1 只、精英带手下、普通按 NestSize）", errors)
    in_order(compact(method_body(raid, "private bool TryNestPoint(")), [
        "if (!SpawnPositionHelper.IsReachableAnchor(playerAt)) return false;",
        "float min = BestiaryRules.OfficialMinSpawnDistance * BestiaryRules.OfficialMinSpawnDistance;",
        "for (int k = 0; k < BestiaryHabitatRules.MaxMemberTries; k++)",
        "BestiaryHabitatRules.MemberOffset(Seed, attempts, k, habitats.Radius, out dx, out dz);",
        "if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(center.x + dx, center.y, center.z + dz), playerAt, 2f, 0f, out resolved)) { unreachable++; continue; }",
        "if (Mathf.Abs(resolved.y - center.y) > NestHeightTolerance || (resolved - playerAt).sqrMagnitude < min || NearOfficial(resolved)) continue;",
        "if (!FieldAdventureRoute.IsWalkable(center, resolved)) { unreachable++; continue; }",
        "position = resolved; return true;",
    ], "TryNestPoint（窝中心半径内吸附连通、从窝中心真走得到、离玩家不近于官方 25 m、高差与官方角色间距）", errors)
    for call, want in (("habitats.Tick", 1), ("habitats.Dispose", 1), ("habitats.Landed", 1), ("habitats.Failed", 1),
                       ("habitats.OnDown", 1), ("habitats.Stow", 1), ("habitats.Due", 1), ("habitats.Snooze", 1),
                       ("TrySpawnHabitat", 2), ("WakeNest", 2), ("TryNestPoint", 2)):
        got = len(re.findall(r"(?<![\w])%s\(" % re.escape(call), raid))
        if got != want:
            errors.append("%s 在 BestiaryRaid 里只许 %d 处，实际 %d 处" % (call, want, got))
    for banned in (r"CreateCharacterAsync\(", r"\bDestroy\(", r"(?<![\w.])Spawn\(", r"(?<![\w.])Recall\(", r"dropBoxOnDead",
                   r"\blootUsed\b", r"\binFlight\b", r"setActiveByPlayerDistance", r"\bcensus\b", r"\baliveCap\b"):
        for name, src in (("BestiaryHabitats.cs", habitat_src), ("BestiaryHabitatRules.cs", habitat_rules)):
            if re.search(banned, src):
                errors.append("%s 不自己造怪 / 销毁 / 收回、不碰掉落预算、在途与上限（%s）：一律经 BestiaryRaid" % (name, banned))
    if re.search(r"\bUnityEngine\b", habitat_rules):
        errors.append("BestiaryHabitatRules 是纯 C# 判据（执行回归直接编译它），不能引用 UnityEngine")
    if "lastBlock = BestiaryRules.CanSpawnHabitat(Biome, census, now - openedAt, frozen);" not in raid_tick \
            or "aliveCap" in compact(method_body(rules, "internal static BestiarySpawnBlock CanSpawnHabitat(")):
        errors.append("兽窝的门不看存活上限（CanSpawnHabitat 只看冻结、在途、开局等待、性能上限与附近敌对）")

    if errors:
        print("FAIL: BestiarySpawnBudgetGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiarySpawnBudgetGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
