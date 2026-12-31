#!/usr/bin/env python3
"""快速出发（官方出发地图末尾的五张 Mod 图，含万间）的结构不变式。

1. 五张图都在目录里，场景 ID 用各图常量，入场费为正。
2. 开放记录只写 Mod 自己的分槽存档（万间的 signpost 和其余地图的 BossRush_ModMapTravel_v1），不碰官方 BeaconManager 存档键（AGENTS.md §10）。
3. 出发地图只在普通出击选图里挂（BossRush / 尸潮借用选图不挂），自有条目的 Refresh 由自己接管。
4. 照官方 LoadTask：确认后才再核 CanDepart、按官方 Cost.Pay 扣费，付成功才出发；五图均只在装配成功后确认，失败留到同档基地退款。
5. 潮闸镇、望月川的出发由各自模块登记（带光照准备）并在 OnDestroy 撤掉；天空岛走码头同一个出发前收尾。
6. 图里路牌：位置吸到导航面并与锚点连通，读条时长写进官方私有字段并读回核对；M 图上的名字跟着语言走。
"""
import re
import sys
from pathlib import Path

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def main():
    errors = []
    catalog = read("ModMapTravel/ModMapTravelCatalog.cs")
    persistence = read("ModMapTravel/ModMapTravelPersistence.cs")
    module = read("ModMapTravel/ModMapTravelRuntimeModule.cs")
    selection = read("ModMapTravel/ModMapTravelSelection.cs")
    signpost = read("ModMapTravel/ModMapTravelSignpost.cs")
    tidegate = read("Tidegate/TidegateRuntimeModule.cs")
    moonwatch = read("Moonwatch/MoonwatchRuntimeModule.cs")
    prelude = read("SkyIsland/SkyIslandPreludeFlow.cs")
    registration = read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs")

    for scene in ("LastShiftRaidScene.SceneId", "TidegateRaidScene.SceneId", "MoonwatchRaidScene.SceneId",
                  "SkyIslandSceneReferenceBridge.SceneId", "MyriadRaidScene.SceneId"):
        if "Id = " + scene not in catalog:
            errors.append("目录缺少 " + scene)
    fees = [int(m) for m in re.findall(r"Fee = (\d+)L", catalog)]
    if len(fees) != 5 or min(fees) <= 0:
        errors.append("五张图都要有正的入场费: %s" % fees)

    whole = catalog + persistence + module + selection + signpost
    code = "\n".join(line for line in whole.splitlines() if not line.strip().startswith("//"))
    if re.search(r"\bBeaconManager\s*\.", code) or "\"BeaconManager\"" in code:
        errors.append("快速出发不得读写官方 BeaconManager（官方存档键）")
    if 'StorageKey = "BossRush_ModMapTravel_v1"' not in persistence or "BossRushSlotJsonStore<ModMapTravelData>" not in persistence:
        errors.append("开放记录要走 Mod 分槽存档 BossRush_ModMapTravel_v1")

    if "host.Register(new ModMapTravelRuntimeModule());" not in registration:
        errors.append("模块没有注册进宿主")

    open_body = selection.split("internal static void OnOpen(MapSelectionView view)", 1)[-1].split("internal static void OnClose()", 1)[0]
    if "!RaidTierSelectionUI.IsNormalRaidMapSelection()" not in open_body:
        errors.append("出发地图条目只在普通出击选图里挂")
    for patch in ('[HarmonyPatch(typeof(MapSelectionView), "OnOpen")]', '[HarmonyPatch(typeof(MapSelectionView), "OnClose")]',
                  '[HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]',
                  '[HarmonyPatch(typeof(MapSelectionEntry), "Refresh")]'):
        if patch not in selection:
            errors.append("缺少补丁 " + patch)
    if "HarmonyPriority(Priority.HigherThanNormal)" not in selection:
        errors.append("挂条目要排在险境角标之前")

    depart = module.split("internal bool CanDepart(", 1)[-1].split("private static bool Fail(", 1)[0]
    for raid in ("LastShiftSession.CanEnter(owner, false, out reason)", "TidegateSession.CanEnter(owner, out reason)",
                 "MoonwatchSession.CanEnter(owner, out reason)", "SkyIslandSession.CanEnter(owner, out reason)",
                 "MyriadSession.CanTravel(owner, out reason)"):
        if raid not in depart:
            errors.append("付款前没问这张图能不能进（缺资源包照样收入场费）: " + raid)

    confirm = selection.split("private static IEnumerator Confirm(", 1)[-1].split("private static bool Alive(", 1)[0]
    confirm = " ".join(clean_source(confirm).split())
    order = ["ViewConfirmClicked(view)", "module.CanDepart(dest, out reason) && cost.Enough", "trip = module.TryPay(dest, cost, out reason);",
             "if (trip == null)", "yield break;", "if (!Alive(view, generation)) yield break;", "module.Depart(trip);",
             "finally", "module.CancelDeparture(trip);"]
    pos = -1
    for token in order:
        nxt = confirm.find(token, pos + 1)
        if nxt < 0:
            errors.append("确认流程缺少或乱序: " + token)
            break
        pos = nxt

    def section(text, start, end):
        return " ".join(clean_source(text).partition(start)[2].partition(end)[0].split())

    gate = section(module, "internal static bool IsDepartureBusy(", "internal Departure TryPay(")
    for session_name in ("MoonwatchSession", "TidegateSession", "LastShiftSession", "SkyIslandSession", "ArenaPrototypeSession", "MyriadSession"):
        if "host.GetComponent<" + session_name + ">() != null" not in gate:
            errors.append("出发预读期间须互斥，漏查 " + session_name)
    if "current.pending.AwaitDispatch" not in gate:
        errors.append("扣费到出发交接间也要拦住免费入口")
    pay = section(module, "internal Departure TryPay(", "internal void CancelDeparture(")
    if not re.search(r'pending = trip; bool paid = false; try \{ paid = cost\.Pay\(\);', pay) or any(
            part not in pay for part in ("account - EconomyManager.Money", "cash - EconomyManager.Cash",
                                         "if (trip.Amount == dest.Fee) return trip;", "CancelDeparture(trip);")):
        errors.append("扣款前须绑定交易，异常时核对账户及背包现金，部分扣款撤销")
    report = section(module, "internal void Depart(", "internal void StartCoroutine(")
    refund = section(module, "private void TryRefund(", "private static bool StillInBase(")
    tick = section(module, "private void TickRefund()", "private void TryPlaceSignpost()")
    if "trip.Receipt = report;" not in report or "if (error && pending == trip && StillInBase(trip)) TryRefund(trip);" not in report:
        errors.append("每趟有独立回执，在出发地失败要退入场费")
    if "trip.Slot != SavesSystem.CurrentSlot" not in refund or not re.search(
            r'trip.Amount = 0; if \(!BossRushMoneyTransfer\.TryAdd\(amount, "ModMapTravel"\)\)', refund):
        errors.append("退款只能退给原存档，且必须在到账通知前清掉金额，防止重入")
    if not re.search(r'if \(trip.Slot != SavesSystem.CurrentSlot\) \{ pending = null; return; \} '
                     r'if \(!SceneLoader.IsSceneLoading && LevelManager.AfterInit && LevelManager.Instance != null '
                     r'&& LevelManager.Instance.IsBaseLevel && owner != null && !IsDepartureBusy\(owner\)\) TryRefund\(trip\);', tick):
        errors.append("装配完成前不能因切图清掉退款，失败须等会话结束回到同档基地再退")
    for folder, name in (("Moonwatch", "Moonwatch"), ("Tidegate", "Tidegate"), ("LastShiftYard", "LastShift"), ("SkyIsland", "SkyIsland")):
        source = read(folder + "/" + name + "Session.cs")
        can_enter = section(source, "internal static bool CanEnter(", "internal static void Enter(")
        if "if (ModMapTravelRuntimeModule.IsDepartureBusy(owner))" not in can_enter:
            errors.append(name + " 进图需要检查共享会话和扣款状态")
        build = section(source, "private IEnumerator Build(", "public bool HasInitialized()")
        if not re.search(r'moved = ready = true; .*?ModMapTravelRuntimeModule.Current\?\.ConfirmEntry\(report\);', build):
            errors.append(name + " 需要在装配完成后用本次回调确认入场")
    session = read("Moonwatch/MoonwatchSession.cs")
    can_enter = section(session, "internal static bool CanEnter(", "internal static void Enter(")
    assets = section(read("Moonwatch/MoonwatchRaidScene.cs"), "internal static bool HasWorldAssets()", "internal static bool IsBundleDeployed()")
    if "if (!MoonwatchRaidScene.HasWorldAssets())" not in can_enter or any(
            "File.Exists(BossRushPacks.AssetPath(\"Assets\", \"Moonwatch\", " + field + "))" not in assets
            for field in ("MoonwatchSurface.BundleFile", "MoonwatchGreens.DataFile", "MoonwatchOverheadFade.BundleFile")):
        errors.append("望月川须在付款前检查装配必需的地表、植被和遮挡资源")
    build = section(session, "private IEnumerator Build(", "public bool HasInitialized()")
    if "MoonwatchRuntimeModule.Visits.Arrived(); ModMapTravelRuntimeModule.Current?.ConfirmEntry(report);" not in build:
        errors.append("望月川须在装配完成并登记抵达后确认入场费")

    myriad = read("Myriad/MyriadRuntimeModule.cs")
    my_session = read("Myriad/MyriadSession.cs")
    can_enter = section(my_session, "internal static bool CanEnter(", "internal static bool CanTravel(")
    can_travel = section(my_session, "internal static bool CanTravel(", "internal static void Enter(")
    if "ModMapTravelRuntimeModule.IsDepartureBusy(owner)" not in can_enter or any(
            token not in can_travel for token in ("!CanEnter(owner)", "!MyriadRaidScene.HasAssets()", "!MyriadRuntimeModule.Persistence.Load().Signpost")):
        errors.append("万间付费前必须复查会话、资源包和同槽檐门钉牌状态")
    if "MyriadRuntimeModule.Persistence.PinSignpost()" not in module or "MyriadRuntimeModule.Persistence.Load().Signpost" not in module:
        errors.append("万间在自己的分槽剧情档里即时钉牌")
    assembled = section(my_session, "private IEnumerator Load()", "private void SceneLoaded(")
    # A05 的装配回调使用暂记，成功才提交首访，任何一个失败都应走未确认的退款路径。
    order = [assembled.find(x) for x in ("ModRaidOfficialContract.Verify(profile, map, out reason)",
             "lease.MarkInitialized();", "Action assemble = () =>", "PaperLights.Bind(world);",
             "houses.StartClocks();", "houses.InstallPairs();", "houses.InstallRides();", "PlaceTombs();",
             "houses.PrepareEnemies();", "if (!MyriadRuntimeModule.Persistence.Enter(beat, assemble)) throw",
             "ready = true;", "ConfirmEntry(report);", "report = null;")]
    enter = section(read("Myriad/MyriadPersistence.cs"), "internal bool Enter(", "internal bool Stage(")
    staged = [enter.find(x) for x in ("assembling = true;", "assemble?.Invoke();", "runSlot != slot",
              "data.Arrived = true;", "data.Visits++;", "data.LastBeat = pattern;", "Commit(data, slot)", "active = true;")]
    if min(staged)<0 or staged != sorted(staged) or "if (!active) Leaving();" not in enter:
        errors.append("万间装配失败不得更新抵达、出击次数或鼓谱，暂记必须撤销")
    if min(order)<0 or order != sorted(order) or assembled.count("ConfirmEntry(report);")!=1 or not re.search(
            r'ready = true; ModMapTravelRuntimeModule\.Current\?\.ConfirmEntry\(report\); report = null;', assembled):
        errors.append("万间必须在装配、进图记录成功以后才确认本次回执")
    if "Begin(owner, next, null);" not in my_session or "MyriadSession.EnterPaid(owner, NextBeat(), report);" not in myriad:
        errors.append("万间纸门免费且回执为空，快速出发保留同一鼓谱和交易回执")
    eaves = section(signpost, "private static ModMapTravelSignpost PlaceAtEaves(", "private static ModMapTravelSignpost Spawn(")
    if any(token not in eaves for token in ("MyriadRuntimeModule.SignpostAnchor", "!Grounded(at)", "!Grounded(front)",
              "NearExit(at, exits)", "!ClearApproach(walk, front)", "Physics.CapsuleCast(",
              "SpawnPositionHelper.TryResolveReachableFrom(front, anchor.parent.position",
              "Spawn(module, dest, scene, anchor.gameObject")) or "beam.useWorldSpace = false;" not in signpost:
        errors.append("檐门路牌要跟屋移动、能从屋心接近、脚下有地并避开撤离圈")

    for name, text, scene in (("潮闸镇", tidegate, "TidegateRaidScene.SceneId"), ("望月川", moonwatch, "MoonwatchRaidScene.SceneId"),
                              ("万间", myriad, "MyriadRaidScene.SceneId")):
        if "ModMapTravelRuntimeModule.RegisterDeparture(" + scene not in text:
            errors.append(name + "模块没有登记出发入口")
        destroy = text.split("public override void OnDestroy()", 1)[-1][:400]
        if "ModMapTravelRuntimeModule.UnregisterDeparture(" + scene + ");" not in destroy:
            errors.append(name + "模块 OnDestroy 没有撤掉出发入口")
    if "internal static bool TryPrepareActiveDeparture(out string reason)" not in prelude \
            or "SkyIslandPreludeFlow.TryPrepareActiveDeparture(out reason)" not in module:
        errors.append("天空岛快速出发要走码头同一个出发前收尾")

    # 末班编组站和潮闸镇、望月川一样从基地直达（owner 2026-12-18：「火车站也请你改一下代码使得其不用中转地图」）。
    lastshift = read("LastShiftYard/LastShiftSession.cs")
    if "LastShiftSession.CanEnter(owner, false, out reason)" not in module \
            or "LastShiftSession.Enter(owner, report, false)" not in module:
        errors.append("末班编组站快速出发要从基地直达：CanEnter / Enter 都传 requireRaid=false")
    if "Level_HiddenWarehouse" in module:
        errors.append("末班编组站快速出发不再经仓库区转车")
    if "if (requireRaid && (LevelManager.Instance == null || !LevelManager.Instance.IsRaidMap || RaidUtilities.CurrentRaid.ended))" not in lastshift \
            or "Enter(owner, status, true);" not in lastshift:
        errors.append("LastShiftSession 只在 requireRaid 时要求正在出击；剪票口那条路照旧要求出击途中")
    # 列表顺序（owner 2026-12-18）：潮闸镇、末班编组站、天空岛、望月川。
    # 从基地直达时仓库区没加载：建站借太阳要先仓库、再基地户外、最后官方渲染组件，不能只认仓库场景。
    m = re.search(r"private static void PrepareLighting\(RaidOfficialLighting lighting\)\s*\{(.*?)\n        \}", lastshift, re.S)
    body = m.group(1) if m else ""
    steps = [body.find(t) for t in ("LastShiftEntryPoint.SceneName", "BaseOutdoorScene", "lighting.PrepareNative()")]
    if "PrepareLighting(lighting);" not in lastshift or "lighting.Prepare(SceneManager.GetSceneByName(LastShiftEntryPoint.SceneName));" in lastshift \
            or min(steps) < 0 or steps != sorted(steps) or 'BaseOutdoorScene = "Base_SceneV2"' not in lastshift:
        errors.append("末班编组站从基地直达时要按 仓库区 → 基地户外 → PrepareNative 借官方太阳")
    sign = read("ModMapTravel/ModMapTravelSignpost.cs")
    if "if (needSky && !CameraSees(p, fades)) continue;" not in sign or "-cam.transform.forward" not in sign or "OcclusionFadeObject" not in sign:
        errors.append("路牌第一轮选点要俯视镜头看得到（镜头视线上没有棚顶、楼挡着）")
    if "if (needSky && !ClearOfBuildings(p, fades)) continue;" not in sign or "Physics.OverlapBox(p + Vector3.up * 1.75f, new Vector3(RingRadius, 1.25f, RingRadius)" not in sign:
        errors.append("路牌第一轮选点要光圈不压房子、棚子和大件摆设（owner 2026-12-18）")
    if "Forbidden = NearLastShiftTrack" not in catalog or "LastShiftTimetable.InEnvelope(p.x + side * 1.5, -p.z, line)" not in catalog \
            or "if (forbidden != null && forbidden(p)) continue;" not in sign:
        errors.append("末班编组站的路牌要避开列车行车包络（外加 1.5 米）")
    # 路牌不压撤离圈（owner 2026-12-18「要放在符合逻辑的地方」：望月川锚在游客中心大巴前坪，不能盖住大巴撤离圈）。
    if "Func<Vector3, bool> blocked = p => (dest.Forbidden != null && dest.Forbidden(p)) || NearExit(p, exits);" not in sign \
            or 'root.transform.Find("Markers/Exits")' not in sign or "ExitGap = 6.5f" not in sign \
            or "TryFindSpot(anchor.position, playerAt, needSky, fades, blocked, out at, out yaw)" not in sign:
        errors.append("路牌要离撤离点至少 6.5 米（光圈不压撤离圈）")
    if '"Markers/POI/POI_广场"' not in catalog or '"Markers/Exits/bus"' not in catalog or '"Markers/POI/POI_poi_platformE"' not in catalog:
        errors.append("路牌锚点要是广场、站台、游客中心前坪这类该有指路牌的地方（隔离副本截图挑定）")
    # 卡片按自身比例裁正中一条，不把整张预览图压扁（owner 2026-12-18 看实机截图：月亮球、017 车头被压成椭圆）；裁出的图随条目销毁。
    fit = selection.split("private static void FitCardImage(", 1)[-1].split("internal static void OnLockedClick(", 1)[0]
    if "BossRushMapSelectionHelper.UpdateEntryThumbnailWithImage(entry, dest.Preview);\n                        FitCardImage(entry, dest.Preview);" not in selection.replace("\r\n", "\n") \
            or "if (w / h < aspect) h = w / aspect; else w = h * aspect;" not in fit or "if (CardSprite != null) Destroy(CardSprite);" not in selection:
        errors.append("快速出发卡片要按卡片比例裁预览图正中一条（不压扁），裁出的 Sprite 随条目销毁")
    # 官方卡片自带圆角，按贴图坐标 0 到 1 算：裁出来的一条要单独拷成一张贴图，只取大图里的一块四个角就是直的（owner 2026-12-25）。
    if "Graphics.CopyTexture(full.texture, 0, 0, cx, cy, cw, ch, strip, 0, 0, 0, 0);" not in fit \
            or "tag.CardSprite = Sprite.Create(strip, new Rect(0f, 0f, cw, ch)," not in fit or "Sprite.Create(full.texture" in fit \
            or "int cw = (int)w & ~3, ch = (int)h & ~3;" not in fit or fit.count("& ~3") != 4 \
            or "if (CardTexture != null) Destroy(CardTexture);" not in selection:
        errors.append("快速出发卡片的那一条要单独拷成一张贴图（按 4 对齐，随条目销毁），官方卡片自带的圆角才对得上")
    order = [catalog.find("Id = " + k) for k in ("TidegateRaidScene", "LastShiftRaidScene", "SkyIslandSceneReferenceBridge", "MoonwatchRaidScene", "MyriadRaidScene")]
    if min(order) < 0 or order != sorted(order):
        errors.append("快速出发列表顺序应为潮闸镇、末班编组站、天空岛、望月川、万间")
    # 露天图保留原信标。檐门内用近地暖灯和两点星光，钉好后留一盏稳灯。
    if any(key not in signpost for key in ("if (dest.Id == MyriadRaidScene.SceneId) sign.HangEavesLamp(model);",
            "else sign.beacon = BuildBeacon(", "lamp.enabled = eaves || unlocked;", "upper = Star(",
            "lower = Star(", "!beacon.activeInHierarchy", "lamp.range = 3.2f;")):
        errors.append("檐门专用暖灯缺失或影响其他图")
    # M 图用专属路牌图标（不借出口图标）。
    if "sign.beacon = BuildBeacon(" not in signpost or "if (beacon != null) beacon.SetActive(!unlocked);" not in signpost \
            or "poi.Setup(PinIcon(), key);" not in signpost or "ExitIcon()" in signpost:
        errors.append("没钉的路牌要有光柱光环，M 图标记要用专属路牌图标")
    # 切语言时 M 图上的路牌名要跟着变：名字统一在本地化总入口写（切语言会重跑），建标记时只取键。
    names, _, pin = signpost.partition("internal static void InjectPinNames()")[2].partition("private GameObject CreatePin(bool marked)")
    if any(names.count("LocalizationHelper.InjectLocalization(PinKey(d.Id, " + state + "), ") != 1 for state in ("true", "false")) or "foreach (ModMapTravelDestination d in ModMapTravelCatalog.All)" not in names \
            or "string key = PinKey(dest.Id, marked);" not in pin or "InjectLocalization(" in pin.split("internal static float MarkTime", 1)[0] \
            or "ModMapTravelSignpost.InjectPinNames();" not in read("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs"):
        errors.append("M 图上的路牌名要挂在本地化总入口，建标记时不许把当时语言的字写死")
    if "SpawnPositionHelper.TryResolveReachableFrom(candidate, reachFrom," not in signpost \
            or "TryFindSpot(anchor.position, playerAt," not in signpost:
        errors.append("路牌位置要吸到导航面，并且从玩家出生处走得到")
    if "if (!Grounded(p) || !Grounded(approach)) continue;" not in signpost:
        errors.append("路牌脚下和朝锚点一侧都要踩得到实地（导航面可能铺在河床上）")
    if 'SetHiddenMember(this, "interactTime", ModMapTravelSignpost.MarkTime)' not in signpost \
            or "Mathf.Abs(InteractTime - ModMapTravelSignpost.MarkTime)" not in signpost:
        errors.append("路牌读条时长要写进官方私有字段并读回核对")

    for error in errors:
        print("  - " + error)
    print("ModMapTravelGuard: " + ("FAIL" if errors else "PASS"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
