"""潮闸镇独立出击的结构不变式：身份登记走多图共用桥、官方加载 / 撤离顺序、合同与注入先后、
返航封输入挂在本图、刷怪安全网、撤离读条冻结、与天空岛 / 试验场 / F3 互斥。"""
import re
from pathlib import Path
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    return clean_source((ROOT / rel).read_text(encoding="utf-8-sig"))


def body(source, signature):
    if signature not in source:
        return None
    start = source.index(signature)
    opening = source.index("{", start)
    depth = 0
    for i in range(opening, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[opening:i + 1]
    return None


def main():
    errors = []

    def need(text, label, *tokens):
        for token in tokens:
            if text is None or token not in text:
                errors.append(label + " 缺少 " + token)

    # 晴天黄昏和夜里的光（2026-12-24）：竹筏从基地出发，官方那两份 Volume 没加载，不接这一层就退成雨天的灰光。
    # 每一项怎么覆盖、只改副本，由 LastShiftRaidGuard 看着共用的 RaidClearSky。
    start = read("Tidegate/TidegateSession.cs")
    adjust, make = start.find("profile.AdjustTimeOfDay = daylight.Apply;"), start.find("new ModRaidLease(profile)")
    if "new RaidClearSky(TidegateDaylight.TryLook)" not in start or adjust < 0 or adjust > make:
        errors.append("会话要先接上 TidegateDaylight 再建租约：克隆天气只有那一次")
    need(start, "会话清理", "daylight.Dispose()")
    mist = re.findall(r"\bFog = new Color\([^)]*,\s*([0-9.]+)f\)", read("Tidegate/TidegateDaylight.cs"))
    if len(mist) != 2 or min(map(float, mist)) < 0.3:
        errors.append("TidegateDaylight 的雾色第四个分量是雾的浓淡，黄昏和夜里都要写且不小于 0.3，写成 0 就整片没有雾，现为 " + str(mist))

    module = read("Tidegate/TidegateRuntimeModule.cs")
    scene = read("Tidegate/TidegateRaidScene.cs")
    session = read("Tidegate/TidegateSession.cs")
    lease = read("Utilities/RaidScenes/ModRaidLease.cs")
    enemies = read("Tidegate/TidegateEnemies.cs")
    extraction = read("Tidegate/TidegateExtraction.cs")
    world = read("Tidegate/TidegateWorld.cs")

    # 身份只登记、不自己装补丁：官方加载状态机的转译补丁全仓一份（SkyIslandSceneReferenceBridgeGuard 另查）。
    need(module, "模块生命周期", "ModRaidSceneBridge.Register(TidegateRaidScene.Identity)", "ModRaidSceneBridge.Unregister(TidegateRaidScene.Identity)")
    if "new Harmony(" in module + scene + session:
        errors.append("潮闸镇不得自己装 Harmony 补丁，场景身份只经 ModRaidSceneBridge 登记")
    need(scene, "场景身份", 'SceneId = "BossRush_Tidegate"', 'ScenePath = "Assets/Tidegate/TidegateRaid.unity"',
         'BundleRelativePath = "Assets/arenas/tidegate_raid"', 'ServicesRootName = "TidegateLevel"', 'WorldRootName = "TidegateWorld"')

    # 进图与原版一致：读条停在「点击继续」；撤离照官方 SceneLoaderProxy 顺序。
    begin = body(lease, "internal async void BeginLoad()")
    need(begin, "进图", "clickToConinue: true")
    ret = body(lease, "internal async void ReturnToBase(bool evacuated)")
    need(ret, "撤离返航", "LevelManager.Instance.NotifyEvacuated(", "ClosureView.ShowAndReturnTask(1f)",
         "GameplayDataSettings.SceneManagement.EvacuateScreenScene", "clickToConinue: false")
    if ret and "catch (Exception e)" in ret:
        handler = ret.split("catch (Exception e)", 1)[1].split("}", 1)[0]
        if "curtain = null;" not in handler or "throw" in handler:
            errors.append("撤离结算画面失败时必须清掉幕布并继续返航")

    # 合同：天气 / 起始 Buff 注入早于激活前合同，合同早于激活服务根（CR-2026-09-10-002 / CR-2026-09-08-005）。
    loaded = body(lease, "private void OnSceneLoaded(Scene scene, LoadSceneMode mode)") or ""
    order = [loaded.find("config.timeOfDayConfig = timeOfDay"), loaded.find("ModRaidOfficialContract.VerifyBeforeActivation("),
             loaded.find("services.SetActive(true)")]
    if min(order) < 0 or not order[0] < order[1] < order[2]:
        errors.append("租约必须先注入天气与起始 Buff、再过激活前合同、最后激活服务根")
    if "MarkInitialized();" not in (body(lease, "private void TryRelease()") or ""):
        errors.append("释放路径必须归还初始化令牌")
    need(session, "会话合同", "ModRaidOfficialContract.Verify(profile, entryScene, out contractError)", "lease.MarkInitialized()",
         "lease.Abort(", "LevelManager.RegisterWaitForInitialization(this)", "LevelManager.UnregisterWaitForInitialization(this)")

    # 返航封输入：封锁源挂在本图世界根下，随场景卸载失效；挂到常驻宿主会让回基地后输入永久锁死。
    block = body(session, "private void BlockInputForReturn()")
    need(block, "返航封输入", "block.transform.SetParent(root.transform, false)", "InputManager.DisableInput(block)")
    if block and "host" in block:
        errors.append("返航输入封锁源不得挂在 Mod 宿主上")

    # 撤离读条：官方界面打开时冻结不清零（同官方 CountDownArea）。
    if "View.ActiveView == null ? Time.deltaTime : 0f" not in session:
        errors.append("撤离读条必须在官方界面打开时冻结")
    need(extraction, "撤离判定", "SkyIslandExtractionCountdown(", 'Add("road"', "delegate { return true; }")

    # 刷怪安全网（根 AGENTS §4.5）与本图导航隔离、距离休眠解除（contracts §7.1）。
    need(enemies, "刷怪", "created.SetTeam(Teams.wolf)", "SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created)",
         "seeker.graphMask = navigation.Mask", "clone.setActiveByPlayerDistance = false", "MinSpawnDistance = 25f")

    # 着色器不降级：资源不对就硬失败（owner 定）。
    need(world, "着色器", "!shader.isSupported", "throw new InvalidOperationException(\"当前显卡不支持潮闸镇着色器")
    if re.search(r"SodaCraft/|FindCompatibleShader", world):
        errors.append("潮闸镇不得退回官方兼容着色器")

    # 四图共用同一出发门，试验场和完整 F3 保留反向检查。
    need(body(read("ModMapTravel/ModMapTravelRuntimeModule.cs"), "internal static bool IsDepartureBusy("),
         "四图互斥", "GetComponent<SkyIslandSession>() != null", "GetComponent<ArenaPrototypeSession>() != null",
         "GetComponent<TidegateSession>() != null", "GetComponent<MoonwatchSession>() != null", "GetComponent<LastShiftSession>() != null")
    need(session, "潮闸镇准入", "if (ModMapTravelRuntimeModule.IsDepartureBusy(owner))", "F3GameplayValidationRunner.IsRunning")
    need(read("SkyIsland/SkyIslandSession.cs"), "天空岛准入", "if (ModMapTravelRuntimeModule.IsDepartureBusy(owner))")
    need(read("DebugAndTools/ArenaPrototype/ArenaPrototypeSession.cs"), "试验场准入", "GetComponent<TidegateSession>() != null")
    need(read("DebugAndTools/F3GameplayValidationRunner.cs"), "完整验收准入", "GetComponent<TidegateSession>() != null")

    # 游泳复用官方：Water 层水体 + CanSwim 修饰；修饰只属于这一趟，离图必须摘，否则跟着主角回基地。
    water = read("Tidegate/TidegateWater.cs")
    need(water, "水体与游泳", 'LayerMask.NameToLayer("Water")', "box.isTrigger = true", '"CanSwim"')
    need(body(water, "public void Dispose()"), "游泳修饰清理", "RuntimeStatModifierTracker.RemoveAll(swimRecords")
    # CR-2026-11-29-008：防水袋与鸭蹼每 0.5 秒共用一次不分配的整树遍历，不再各走一遍官方 GetAllChildren
    swim = body(water, "private void ApplySwim()")
    need(swim, "游泳随身物品一次遍历",
         "TidegateInventory.CarriesEach(player, BossRushItemIds.TidegateDryBag, BossRushItemIds.TidegateFlippers, out dryBag, out flippers);",
         "hasDryBag = dryBag;", "ApplyFlippers(player.Swimming && flippers);")
    if swim and ("TidegateInventory.Has(" in swim or "GetAllChildren" in swim):
        errors.append("游泳每 0.5 秒的查询不得再走整树分配遍历")
    each = body(read("Tidegate/TidegateStory.cs"),
                "internal static void CarriesEach(CharacterMainControl player, int firstTypeId, int secondTypeId, out bool hasFirst, out bool hasSecond)")
    need(each, "随身物品一次遍历不分配", "CarryWalk.Push(root);", "if (hasFirst && hasSecond) break;",
         "Item child = slot != null ? slot.Content : null;", "Item child = content[i];")
    if each.count("if (child != null && child != root) CarryWalk.Push(child);") != 2:
        errors.append("CarriesEach 的槽位和背包边都须跳过指回角色根物品的引用")
    if each and ("GetAllChildren" in each or "new " in each):
        errors.append("CarriesEach 不得分配（复用 CarryWalk 栈）")
    need(session, "会话清理", "water.Dispose()", "devices.Dispose()", "loot.Dispose()", "enemies.Dispose()", "tide.Dispose()")
    # 机关读条：官方私有字段，AddComponent 出来恒为 0（contracts §7.1），写进去再读回。
    need(read("Tidegate/TidegateDevices.cs"), "机关读条", 'SetHiddenMember(this, "interactTime", seconds)', "InteractTime - seconds")

    # 剧情线：读过闸伯的信才挂竹筏与闸伯；信只送一次；只回收自己生成的闸伯（婚姻等别的 owner 在别处生成的不归这里）。
    story = read("Tidegate/TidegateStory.cs")
    need(module, "竹筏入口门控", "!TidegateStory.RouteUnlocked", "TidegateStory.TryDeliverLetter()", "TidegateStory.Bind(null)")
    deliver = body(story, "internal static void TryDeliverLetter()") or ""
    if ("data.LetterDelivered" not in deliver or "next.LetterDelivered = true;" not in deliver
            or deliver.find("CourierService.QuickDeliverItems") > deliver.find("next.LetterDelivered = true;")
            or deliver.find("if (sent <= 0 && fallback <= 0)") > deliver.find("next.LetterDelivered = true;")
            or deliver.find("next.LetterDelivered = true;") > deliver.find("persistence.StoreAssetState(next)")):
        errors.append("湿包裹必须先确认送达、再记「已送」，且已送过就不再送")
    need(story, "剧情存档", 'StorageKey = "BossRush_Tidegate_Story_v1"', "new BossRushSlotJsonStore<TidegateStoryData>")
    zhabo = read("Tidegate/TidegateZhabo.cs")
    despawn = body(zhabo, "internal static void Despawn()") or ""
    if "owned" not in despawn or "GetInstance(BlueprintId) == npc" not in despawn:
        errors.append("闸伯只能回收本模块生成的那一个")
    notes = read("Tidegate/TidegateNoteBridge.cs")
    if notes.find("notes.Add(note)") < 0 or notes.find("notes.Add(note)") > notes.find("NoteIndex.SetNoteDynamic(note)"):
        errors.append("官方笔记图鉴要先写 notes 列表再 SetNoteDynamic（只写字典界面列不出来）")

    # 2026-11-05 审查修复（三路独立审查）——
    # 丢信：送过没读、信又哪儿都找不到时补寄（每游戏日一次），信不可出售；否则这个档永远开不了航线。
    need(deliver, "补寄闸伯的信", "if (data == null || data.LetterRead", "TidegateInventory.OwnsAnywhere(BossRushItemIds.TidegateLetter) != false",
         "day == resendDay")
    need(read("Integration/Tidegate/TidegateItems.cs"), "信不可出售",
         'if (typeId == BossRushItemIds.TidegateLetter) EquipmentHelper.AddTagToItem(item, "NotSellable");')
    # 谢礼在基地：背包满了进仓库，不落地。
    need(body(story, "internal static bool GiveToPlayerOrStorage(int typeId)"), "交表谢礼委托", "TryGiveToPlayerOrStorage(typeId, out item, out instanceId)")
    need(body(story, "internal static bool TryGiveToPlayerOrStorage(int typeId, out Item item, out int instanceId)"),
         "交表谢礼", "ItemUtilities.SendToPlayer(item, false, true)", "tree.rootInstanceID == instanceId", "tree.RootTypeID == typeId")
    # 婚后配偶：交给婚姻接管并挪回主场景，不回收（口径同天空岛居民）。
    release = body(zhabo, "internal static void ReleaseIfMarried()") or ""
    need(release, "闸伯婚后交接", "AffinityManager.IsMarriedToPlayer(BlueprintId)", "owned = null;", "MultiSceneCore.MoveToMainScene(npc.gameObject)")
    if despawn.find("ReleaseIfMarried();") < 0 or despawn.find("ReleaseIfMarried();") > despawn.find("DuckNpcSpawner.Despawn(npc)"):
        errors.append("闸伯回收前必须先把已婚的交给婚姻接管")
    need(module, "闸伯婚后交接时机", "TidegateZhabo.ReleaseIfMarried();")
    # 图鉴镜像：剧情存档读不了时不拿默认值收回条目。
    need(body(notes, "internal static void Tick()"), "图鉴镜像写屏障", "!TidegateStory.Writable")
    # 刷怪先吸到导航面再贴地。灯塔只交给官方一个匿名声源，不能用改视距代替调查。
    spawn = body(enemies, "private async void Spawn(Slot slot)") or ""
    snap = spawn.find("navigation.TryNearestWalkable(position, out snapped)")
    if snap < 0 or snap > spawn.find("clone.CreateCharacterAsync("):
        errors.append("刷怪必须先吸到本图导航可走面（有刷怪点落在实心碰撞盒里）")
    if re.search(r"\b(?:forceTracePlayerDistance|searchedEnemy)\s*=(?!=)", enemies):
        errors.append("潮闸镇不得直接指定侦测距离或敌人目标；现场交火归官方感知")
    need(body(enemies, "private void TickTide()"), "沙老大不卷走", 'slot.Kind != "boss" && !diggersOut')
    need(body(enemies, "internal void Lure(Vector3 origin, float radius)"), "灯塔交给官方匿名声源",
         "AIMainBrain.MakeSound(", "pos = origin", "radius = radius", "soundType = SoundTypes.unknowNoise",
         "fromCharacter = null", "fromObject = null")
    need(read("Tidegate/TidegateDevices.cs"), "点灯告知灯塔位置", "enemies.Lure(world.Lighthouse.position, LureRadius)")
    # 箱子：只有收起要等玩家走开，水退了马上放出。
    need(read("Tidegate/TidegateLoot.cs"), "箱子放出不等人，涨潮时只保留正在看的箱", "bool active = (!flooded || keepOpen) && !Locked(point);",
         "distance <= KeepNearRange * KeepNearRange && IsCurrentLootView(point.Box)")
    # 导航：只写变了的节点（A* setter 每写一次都交分层图重算）。
    walk = body(read("DebugAndTools/ArenaPrototype/ArenaPrototypeNavigation.cs"), "internal void SetWalkable(Func<Vector3, Vector3, Vector3, bool> walkable)")
    need(walk, "导航只写变化", "if (node.Walkable == next) return;", "if (changed) context.SetGraphDirty(graph);")
    # 撤离读条兜底：官方读条不在场时 HUD 文字读秒。
    need(session, "撤离读秒兜底", "hud.SetExtraction(extraction.HudFallback)")
    need(read("Tidegate/TidegateExtraction.cs"), "撤离读秒兜底", "bool shown = current.Countdown != null && current.Countdown.Show(held);")
    # 返航刷新基地环境光：撤离返航时会话组件到基地就绪后才销毁，要看「已收尾」而不是「组件在不在」（天空岛同修）。
    need(body(module, "private void OnLevelReady()"), "返航环境光", "if (session != null && !session.IsClosed) return;")
    need(body(read("SkyIsland/SkyIslandRuntimeModule.cs"), "private void OnLevelReady()"), "天空岛返航环境光", "(session == null || session.IsClosed)")

    # 2026-11-05 生产水准复审（CR-2026-11-05-017～028）——
    rules = read("Tidegate/TidegateTideRules.cs")
    loot = read("Tidegate/TidegateLoot.cs")
    devices = read("Tidegate/TidegateDevices.cs")
    tide_rt = read("Tidegate/TidegateTide.cs")
    update = body(session, "private void Update()") or ""
    cleanup = body(session, "private void Cleanup(string reason)") or ""
    build = body(session, "private IEnumerator Build(Action<RaidOfficialLighting> prepareLighting)") or ""
    # 017 换相有字幕与警报：会话订阅并退订潮汐换相；涨潮警示色加警报；换相前提示每轮一次（15 秒涨潮警报、12 秒渡口要走）。
    need(build, "换相提示订阅", "tide.PhaseChanged += OnTidePhaseChanged;")
    need(cleanup, "换相提示退订", "tide.PhaseChanged -= OnTidePhaseChanged;")
    phase_changed = body(session, "private void OnTidePhaseChanged(TidegateTidePhase previous, TidegateTidePhase next)") or ""
    need(phase_changed, "换相字幕", "noticeShown = TidegateTideNotice.None;", "case TidegateTidePhase.Flood:", "sounds.Play(TidegateCue.Siren, null)")
    flood_case = phase_changed.split("case TidegateTidePhase.Flood:", 1)[-1].split("break;", 1)[0]
    if "), true);" not in flood_case:
        errors.append("涨潮字幕必须用警示色（Status 第二个参数 true）")
    need(body(session, "private void TickTideNotices()"), "换相前提示", "TidegateTide.Notice()", "notice == noticeShown")
    need(update, "换相前提示时机", "TickTideNotices();")
    need(rules, "提示时长", "FloodWarningSeconds = 15.0", "FerryLeavingSeconds = 12.0")
    # 018 目标行只放按进度变化的引导；每秒在变的潮位、倒计时放小标行。
    need(update, "目标行", "hud.SetObjective(Objective());", "hud.SetChips(FieldStatus());")
    objective = body(session, "private string Objective()") or ""
    if not objective or re.search(r"tide\.Chip\(|RealSecondsUntilNextPhase|\.Level\.ToString", objective):
        errors.append("HUD 目标行不得放潮位读数或倒计时（字一变就挂「目标更新」）")
    need(body(session, "private string FieldStatus()"), "小标行潮汐", "tide.Chip(carryingWatch)")
    # 019 可玩区四边补墙层碰撞（海侧原墙顶面低于高潮水位）；越界兜底按可玩区。
    need(body(world, "internal void ApplyLayers()"), "边界墙", "AddBoundary(wallLayer);")
    need(body(world, "private void AddBoundary(int wallLayer)"), "边界墙四边", '"North"', '"South"', '"East"', '"West"')
    need(world, "边界墙高度", "BoundaryBottom = -12f, BoundaryTop = 6f", "Rect.MinMaxRect(-90f, -70f, 90f, 70f)")
    need(update, "越界兜底", "TidegateWorld.OutsidePlayArea(position)")
    if "160f" in update:
        errors.append("越界兜底不得再用旧的 ±160 / ±150 m 范围")
    # 020 灯塔点亮后灯头进灯数组（自研着色器不吃延迟光源）；入夜手电每帧一格。
    need(body(devices, "private void LightBeam()"), "灯塔照地", "tide.SetBeacon(beam.position, BeaconRange, BeaconColor)")
    # 2026-12-25 塔脚能走进去了：人在底屋里时整座塔身是收起来的，灯头的光柱和光晕要一起收，否则悬在半空。
    stage_rt = read("Tidegate/TidegateStage.cs")
    need(body(stage_rt, "private void TickBeam(float dt)"), "灯头跟着塔身收", "ShowLampHead(beam);")
    need(body(stage_rt, "private void ShowLampHead(Transform beam)"), "灯头跟着塔身收", 'TryGetRoom("lighthouse"',
         "tower.shadowCastingMode != ShadowCastingMode.ShadowsOnly", "part.enabled = shown")
    need(body(tide_rt, "private void PublishLamps()"), "灯塔灯位", "if (beaconOn)", "MaxLamps - 1 - count")
    # 2026-12-25 夜里街灯把名单占满时，灯塔和屋里的灯要当场顶掉一盏不要的，否则每次进屋先黑半秒。
    need(body(tide_rt, "private void PublishLamps()"), "进屋就亮", "BeaconDayShare, true);", "IndoorDayShare, true);", "LampColor, 0f, false);")
    need(body(tide_rt, "private void Want(Vector4 at, Color color, float dayShare, bool atOnce)"), "进屋就亮",
         "if (atOnce)", "if (spare < 0) spare = shownLamps.FindIndex(lamp => !lamp.Wanted);", "shownLamps.RemoveAt(spare);")
    # 2026-12-25 潮位站门前坡道比门口矮 8 厘米，12 帧上不去：开局盖一块斜面。名字带 _Fit_ 才不会被当成半掩体。
    collide = read("Tidegate/TidegateBuildingCollision.cs")
    need(body(collide, "internal static void RestoreMissingParts(Transform world)"), "四处旧包坡道", "COL_Wall_Fit_StoopRamp", "COL_Wall_Fit_Flight0_Ramp", "COL_Wall_Fit_Flight1_Ramp", "COL_Prop_Fit_MouthRamp")
    need(body(collide, "private static void AlignRamp(Transform fit, string name, float foot, float top)"), "旧包坡道兼容", "collider.sharedMesh.bounds.max.y", "top - height - 0.08f")
    # 先顶街灯：点灯塔那一轮屋里四盏还没认领，先顶它们会一盏接一盏从黑里重来。
    want_rt = body(tide_rt, "private void Want(Vector4 at, Color color, float dayShare, bool atOnce)") or ""
    street, other = want_rt.find("!lamp.Wanted && lamp.DayShare <= 0f"), want_rt.find("FindIndex(lamp => !lamp.Wanted)")
    if not 0 <= street < other:
        errors.append("灯位满了要先顶不要的街灯，再顶别的，否则点灯塔时屋里的灯会轮着重来")
    need(body(tide_rt, "private void TickFlashlight()"), "手电", "player.FlashLight", "night >= FlashlightMinNight")
    need(body(tide_rt, "internal void Tick(float deltaTime)"), "手电每帧", "TickFlashlight();")
    # 2026-12-25 天光那一格的 A 通道是「街面往墙上回多少光」，着色器直接乘太阳；写回 1 会把背光墙照成一片白。
    need(body(tide_rt, "internal void Tick(float deltaTime)"), "墙面回光", "new Vector4(ambient.r, ambient.g, ambient.b, GroundBounce)")
    bounce = re.search(r"const float GroundBounce = ([0-9.]+)f;", tide_rt)
    if not bounce or not 0.05 <= float(bounce.group(1)) <= 0.6:
        errors.append("墙面回光 GroundBounce 应在 0.05–0.6 之间")
    # 2026-12-25 大闸吸口平时由拦污浮筒围着；场景包里没有浮筒就照旧画警戒环，两样不能都没有。圈有多大只认 TidegateIntakeHold.Radius。
    sluice_rt = read("Tidegate/TidegateSluiceDanger.cs")
    need(sluice_rt, "吸口标识", "Radius = TidegateIntakeHold.Radius", 'Find("Visual/VIS_Moving/IntakeFloats")',
         "floats != null ? Color.clear : Idle", "core ? Danger : active ? Current : Quiet",
         # 闸房从镜头这边挡着圈心，外面那道拦污浮筒是水里的人先看见的；它只作提示，吸流范围仍是里面那一圈
         'Find("Visual/VIS_Moving/IntakeBoom")', "Math.Max(lake, rest.y)", "TidegateIntakeHold.InCore(active, range, playerPosition.y, lake, bed)")
    # 2026-12-25 离图时场景先卸载、marks 已经没了：漩涡的全局量不能只在 marks 还在时清，否则下一趟闸关着也转。
    left = body(sluice_rt, "public void Dispose()")
    need(left, "吸口离图清零", "Shader.SetGlobalVector(IntakeId, Vector4.zero);")
    if any("IntakeId" in line and "marks != null" in line for line in left.splitlines()):
        errors.append("吸口离图清零不能带 marks != null 的条件")
    # 倒下后只让布景走，吸口只更新水位和浮筒。必须从 Update 能到达。
    need(update, "死亡布景入口", "if (!ready) { if (deathPending) TickAfterDeath(); return; }")
    after = body(session, "private void TickAfterDeath()") or ""
    floats = "if (hazards != null) hazards.TickFloats(at, Time.deltaTime);"
    need(after, "死亡布景", "if (root == null || !entryScene.isLoaded) return;", "tide.Tick(Time.deltaTime);",
         floats, "scenery.Tick(at, Time.deltaTime);")
    if re.search(r"\b(enemies|hazards|extraction|loot|devices|sounds|water|map)\b", after.replace(floats, "")):
        errors.append("死亡布景不应推进玩法")
    intake = body(sluice_rt, "internal void TickFloats(Vector3 at, float delta)") or ""
    need(intake, "死亡后浮筒", "DrawIntake(lake, delta, dx * dx + dz * dz, false, flowing);")
    if any(x in intake for x in ("hold.", "announce(", "PlayAlarm(")):
        errors.append("死亡后浮筒不应推进机关")
    # 021 声音：会话持有、每帧推进、清理时先停循环再销毁；提示音接到换相与机关；部署自检认得 Tidegate 目录。
    sounds_src = read("Tidegate/TidegateSounds.cs")
    need(build, "音效装配", "sounds = new TidegateSounds(world)")
    need(update, "音效推进", "sounds.Tick(position)")
    need(cleanup, "音效清理", "sounds.Dispose()")
    # 2026-11-19：官方 PostCustomSFX / StopAll 的反射统一到 Audio/BossRushOfficialAudio.cs。
    need(sounds_src, "音效目录", '"Assets", "Sounds", "Tidegate"', 'BossRushOfficialAudio.TryPostCustomSfx(path, emitter, loop, out instance, out error)',
         'BossRushOfficialAudio.TryStopAll(audio, out error)')
    dispose_sounds = body(sounds_src, "public void Dispose()") or ""
    if dispose_sounds.find("StopAll(null, go);") < 0 or dispose_sounds.find("StopAll(null, go);") > dispose_sounds.find("Destroy(go)"):
        errors.append("潮闸镇音效必须先 StopAll 再销毁发声体（循环声不随 GameObject 停）")
    # 地图上的阀门标记：启用着 Setup 再开关（反过来官方会登记两回），拧开一处收一处，手轮只在缺它的时候标。
    map_src = read("Tidegate/TidegateMap.cs")
    need(body(map_src, "private void TickValves(TidegateDevices devices)"), "地图阀门标记跟着机关走", "SetActive(!devices.ValveOpened(i))",
         "devices.OnlyTideGaugeLeft && !TidegateInventory.Carries(CharacterMainControl.Main, BossRushItemIds.TidegateHandwheel)")
    add_valves = body(map_src, "private void AddValvePoints(TidegateWorld world)")
    if not 0 <= add_valves.find("AddPin(\"TidegateMapWheel\"") < add_valves.find("wheelPin.SetActive(false)"):
        errors.append("手轮标记要先建好再收起来")
    need(devices, "机关音效", "TidegateCue.Valve", "TidegateCue.Gate", "TidegateCue.Lighthouse", "TidegateCue.Horn")
    if "SetBonus SkyIsland Tidegate items lottery" not in (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="replace"):
        errors.append("compile_official.bat 的声音目录自检要包含 Tidegate")
    # 024 交互反馈：潮位站和交表都使用官方需求行，由本模块完成后扣物；其它机关不设物品门槛。
    need(body(loot, "internal void Tick(CharacterMainControl player)"), "被淹箱子提示",
         "if (point.Flooded && !keepOpen && !point.FloodHinted && distance <= FloodHintRange * FloodHintRange && announce != null)")
    need(body(devices, "private static string ValveLabel(int index)"), "阀门交互名", 'L10n.T("拧开阀门（", "Open the valve (")',
         'ValveName(index)', 'L10n.T("）", ")")')
    need(devices, "潮位站官方需求", "index == TideGaugeValve ? BossRushItemIds.TidegateHandwheel : 0", "x.BindRequirement(requiredItemId);")
    need(body(module, "internal void BindRequirement(int itemId)"), "需求栏只查不代扣", "requireItemId = itemId;",
         "requireItem = true;", "InteractableBase.WhenToUseRequireItemTypes.OnFinshed;", "finishWhenTimeOut = false;")
    need(body(module, "protected override void OnTimeOut()"), "需求交互主动结束", "base.OnTimeOut();", "if (requireItem && Interacting) StopInteract();")
    need(body(story, "internal static void ReadLetter()"), "读信写入", "bool stored = !first || Mutate(", ": stored")
    # 025 地名按到访半径与滞回；「带着怀表」HUD、交表与金库同一判据（整棵物品树）。
    need(body(session, "private void UpdateRegion(Vector3 position)"), "地名滞回", "distance <= RegionRadius",
         "distance + RegionSwitchMargin < current")
    need(session, "地名半径", "RegionRadius = 24f, RegionSwitchMargin = 4f",
         "carryingWatch = TidegateInventory.Carries(player, BossRushItemIds.TidegateTideWatch)")
    need(body(story, "internal static bool TryDeliverWatch(CharacterMainControl player, out string reason)"), "交表判据",
         "TidegateInventory.FindCarried(player, BossRushItemIds.TidegateTideWatch)")
    need(body(module, "public sealed class TidegateWatchInteractable"), "交表选项判据",
         "BindRequirement(BossRushItemIds.TidegateTideWatch);", "return owner != null && !TidegateStory.WatchDelivered;")
    need(body(module, "internal static class TidegateRequiredItemPatch"), "官方需求与交表扣物按主角整树",
         "if (!(__instance is TidegateRequirementInteractable) || !__instance.requireItem) return true;",
         "TidegateInventory.FindCarried(__0, __instance.requireItemId)")
    # 026 剧情箱柜一张表（布局 fixed 标签由导航检查脚本核对）；沉船保险柜放一件金库档值钱物；增援计数；守卫配枪；游泳隐蔽。
    for row in ('{ "LOOT_safe_68", "page1" }', '{ "LOOT_house_69", "page2" }', '{ "LOOT_house_70", "page3" }',
                '{ "LOOT_vault_71", "page4" }', '{ "LOOT_vault_71", "tidewatch" }', '{ "LOOT_locker_72", "wheel" }',
                '{ "LOOT_safe_77", "goldbar" }'):
        need(loot, "剧情箱柜表", row)
    need(body(loot, "internal static int PageIndexOf(string pointId)"), "日志页出处", 'HasFixed(pointId, "page" + (page + 1))')
    need(body(loot, "private bool StockAndPublish(Point point, InteractableLootbox box, CharacterMainControl player)"), "沉船保险柜",
         'if (HasFixed(point.Id, "goldbar"))', "int valuable = RolledPrize(point, prizeFloor, prizeRandom, out prizeCategory);",
         'SkyIslandRewardCrate.AddOfficialStack(box, valuable, 1, log, "TidegateWreck")')
    need(body(loot, "internal static int PrizeFloor(string pointId, string kind)"), "水下普通精品底线与陆地兼容",
         'return IsUnderwaterContainer(pointId, kind) ? 4 : LegacyPrizeFloor(pointId, kind);')
    need(body(loot, "internal static bool CountsAsUnderwaterJackpot(Item item)"), "水下高级预算口径与固定怀表例外",
         'item.TypeID != BossRushItemIds.TidegateTideWatch', 'item.Quality >= 5')
    if 'DisplayQuality' in (body(loot, "internal static bool CountsAsUnderwaterJackpot(Item item)") or ""):
        errors.append("水下高级预算只读数值 Quality，不能把克隆源/外观 Mod 的 DisplayQuality 当作高级奖")
    need(body(loot, "private void PrepareUnderwaterPrizes()"), "整趟一次判定并稳定选点",
         'sites.Sort((a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));',
         'underwaterJackpotRolled = roll.Next(100) < UnderwaterJackpotChancePercent;',
         'underwaterJackpotPoint = sites[roll.Next(sites.Count)].Id;', 'UNDERWATER_JACKPOT_STOCK_UNAVAILABLE')
    need(loot, "水下高级概率", 'internal const int UnderwaterJackpotChancePercent = 80;')
    nav_tool = (ROOT / "tools/build_tidegate_navigation.py").read_text(encoding="utf-8")
    if "story = story_containers(grid.layout)" not in nav_tool or "'Tidegate' / 'TidegateLoot.cs'" not in nav_tool:
        errors.append("导航检查脚本要核对剧情箱柜表与布局 fixed 标签")
    need(enemies, "刷怪计数", "if (inFlight > 0 || Time.time < nextTick) return;", "inFlight++;", "inFlight--;")
    if re.search(r"\bspawning\b", enemies):
        errors.append("刷怪节流不得退回布尔（海堤增援三连会提前清零）")
    # 2026-11-08 发布前整体加强：倍率只写克隆、在官方创建之前；沙老大与狙击手的例外由 TidegateDrillJudges / TidegateSandBoss 夹具执行验证。
    tuned, created = spawn.find("TidegateCombatTuning.Apply(clone, slot.Kind, slot.Role);"), spawn.find("await clone.CreateCharacterAsync(")
    if tuned < 0 or created < 0 or tuned > created:
        errors.append("潮闸镇敌人强度倍率要在官方 CreateCharacterAsync 之前写进克隆（TidegateCombatTuning.Apply）")
    combat = read("Tidegate/TidegateCombatTuning.cs")
    need(combat, "强度倍率不碰沙老大、狙击手与互打比例", 'if (clone == null || kind == "boss") return;',
         "if (role == TidegateEnemyRole.Marksman) return;")
    if "aiCombatFactor =" in combat or "aiCombatFactor *=" in combat:
        errors.append("潮闸镇强度倍率不改 aiCombatFactor（只管 NPC 互打）")
    need(spawn, "守卫优先专属武器，缺失时回精英枪", 'if (!TidegateEnemyActors.Equip(slot.Role, created, tide, valid) && slot.Kind == "guard") SkyIslandEnemyArmory.Arm(created, SkyIslandEnemyTier.Elite);')
    need(water, "游泳隐蔽", "ApplyStealth(player.Swimming);", '"VisableDistanceFactor"', "SwimVisibilityMultiplier = -0.5f",
         "ModifierType.PercentageMultiply")
    need(body(water, "public void Dispose()"), "游泳隐蔽清理", "RuntimeStatModifierTracker.RemoveAll(stealthRecords")
    # 028 物资池与武器池趁读条预热（导航扫完、放行官方初始化之前）。
    warm_at, ready_at = build.find("SkyIslandLootPools.Prewarm()"), build.find("navigationReady = true;")
    if warm_at < 0 or ready_at < 0 or warm_at > ready_at:
        errors.append("潮闸镇要在放行官方初始化之前预热物资池（SkyIslandLootPools.Prewarm）")

    # 潮汐读跨天连续的官方时间：只读当天时刻（24 不是 4.5 的整数倍）会让午夜从低潮一步跳回高潮。
    tide = read("Tidegate/TidegateTide.cs")
    need(body(tide, "internal static double ClockHours()"), "潮汐时钟", "TidegateTideRules.ElapsedHours(GameClock.Day, GameClock.TimeOfDay.TotalSeconds)")
    for rel in ("Tidegate/TidegateTide.cs", "Tidegate/TidegateEnemies.cs", "Tidegate/TidegateSession.cs", "Tidegate/TidegateDevices.cs",
                "Tidegate/TidegateExtraction.cs"):
        source = read(rel)
        if rel == "Tidegate/TidegateTide.cs":
            # 夜灯按钟点开关；只排除这条完整赋值，潮位、撤离、机关仍禁止读取截断到当天的时钟。
            source = source.replace("night = SkyIslandLighting.StreetLampNightFactor(SkyIslandLighting.ClockHours());", "")
        if "SkyIslandLighting.ClockHours()" in source:
            errors.append(rel + " 的潮汐计时不得读当天时刻（SkyIslandLighting.ClockHours），改用 TidegateTide.ClockHours()")
    need(body(enemies, "private bool DiggersOut()"), "淘沙帮撤回计时", "TidegateTide.RealSecondsUntilNextPhase()")
    need(body(tide, "internal static double RealSecondsUntilNextPhase()"), "换相倒计时", "TidegateTideRules.RealSecondsUntilNextPhase(ClockHours(),")

    # 竹筏用作者工程的正式模型：包缺了就不开入口，不拿几何体顶替；着色器同大地图口径；包跟着筏子卸载。
    raft = read("Tidegate/TidegateEntryRaft.cs")
    need(raft, "竹筏模型", 'BundleRelativePath = "Assets/arenas/tidegate_entry"', 'PrefabPath = "Assets/Tidegate/Entry/TidegateRaft.prefab"',
         "CheckShaders(model)", "!shader.isSupported", 'Find("LanternLight")')
    if re.search(r"CreatePrimitive|FieldAdventureVisualAssets|SodaCraft/", raft or ""):
        errors.append("竹筏不得退回几何体或借用别的模块的材质")
    need(body(raft, "internal sealed class TidegateEntryBundleLease"), "竹筏包租约", "bundle.Unload(true)", "private void OnDestroy() { Release(); }")
    need(module, "竹筏入口", "!TidegateEntryRaft.IsBundleDeployed()", "TidegateEntryRaft.Release(raft)")

    # 部署：场景包与竹筏包随正式构建进 Mod 目录，否则入口永远不出现。
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="replace")
    for bundle_name in ("tidegate_raid", "tidegate_entry"):
        if 'copy /Y "Assets\\arenas\\' + bundle_name + '"' not in bat:
            errors.append("compile_official.bat 未部署 " + bundle_name + " 包")
    # 切图过场小景：各图的小包由一个循环部署；没部署就退回公共包里那件旧的（平涂方盒子），不报错，所以在这里守。
    if not re.search(r'for %%C in \([^)]*\btidegate_curtain\b[^)]*\) do \([\s\S]{0,400}?copy /Y "Assets\\arenas\\%%C"', bat):
        errors.append("compile_official.bat 未部署 tidegate_curtain 包")
    stage = read("Utilities/Curtains/BossRushCurtainStage.cs")
    need(body(stage, "private void HoldThemeLighting(string prefix)"), "幕布小景的湿度与灯塔扫光由这一幕自己定",
         'HoldGlobal("_TidegateRain", new Vector4(look.Wet,', 'HoldGlobal("_TidegateBeamPosition", Vector4.zero, true)')

    print("TidegateRaidGuard: " + ("FAIL\n" + "\n".join(errors) if errors else "PASS"))
    return bool(errors)


if __name__ == "__main__":
    raise SystemExit(main())
