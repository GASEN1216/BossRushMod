"""天空岛正式玩家入口、探索地图与手柄服务接线；不替代真实船点/UI smoke。"""
import hashlib
from pathlib import Path
import re

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
NEWLINE = chr(10)


def main():
    def read(path):
        return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))

    runtime = read("SkyIsland/SkyIslandRuntimeModule.cs")
    session = read("SkyIsland/SkyIslandSession.cs")
    guide = read("SkyIsland/SkyIslandGuideInteractable.cs")
    registration = read("ModBehaviourRuntimeModules.cs")
    errors = []
    for source, label, tokens in (
        (runtime, "船点 owner", ["owner.IsBaseHubBoatInteractable(candidate)",
            "AddSubInteractable<SkyIslandDepartureInteractable>", "SkyIslandSession.Enter(owner, Report)",
            "LevelManager.OnAfterLevelInitialized += OnLevelReady", "LevelManager.OnAfterLevelInitialized -= OnLevelReady",
            "private bool subscribed", "attempts = 12", "attempts--", "boatGroup.Remove(departure)"]),
        (guide, "常规航路图交互", ['"Search_A_02"', '"Search_B_02"', "session.OpenMap()", "session.CycleLighting()",
            "BossRushBuildingInteractableBase", "LocalizationHelper.InjectLocalization"]),
        (session, "会话接线", ["SkyIslandGuideInteractable.Attach(", "StorySummary", "OpenMap()"]),
        # 地图走官方那一套：场景包里带 MiniMapSettings，Mod 只保留一个同样的入口。
        (session, "官方地图入口", ["MiniMapView.Show()"]),
        # CR-2026-09-08-002：撤离只能走撤离圈。地图负责指路，判定唯一留在 Session。
        (session, "撤离唯一判定", ["private const float ExtractionRadius = 2.5f", "private const float ExtractionHold = 3f",
            "private bool IsInsideExtraction(out Transform marker)", "internal Transform BellExitIfUnlocked()",
            "IsInsideExtraction(out extraction)", "if (View.ActiveView == null) extractionHeld += Time.deltaTime;",
            "float remaining = ExtractionHold - extractionHeld;", "extractionHeld = -1;"]),
    ):
        for token in tokens:
            if token not in source:
                errors.append(f"{label} 缺少 {token}")
    # 反例断言：打开地图不得夹带任何返航/关闭动作，撤离判定必须唯一留在 Update 的撤离圈里。
    open_map = session.split("internal void OpenMap()", 1)[1].split(NEWLINE + "        }", 1)[0]
    for token in ("Close(", "returnToBase", "ReturnToBase"):
        if token in open_map:
            errors.append("打开地图不得提供绕过撤离圈的返航入口：" + token)
    if session.count("IsInsideExtraction(") != 2:
        errors.append("撤离判定必须只有一个定义和一个 Update 调用点")
    if "BellExitIfUnlocked" not in session:
        errors.append("钟庭撤离点未接入会话")
    update_body = session.split("private void Update()", 1)[1]
    if "IsInsideExtraction(out extraction)" not in update_body:
        errors.append("Update 未调用撤离判定，倒计时可能被旁路")
    if registration.count("new SkyIslandRuntimeModule()") != 1:
        errors.append("天空岛 RuntimeModule 必须唯一注册")
    # 缺场景包时不得给玩家一个必然失败的入口：入口与 CanEnter 都要先问一次资源是否部署。
    for label, text in (("船点 owner", runtime), ("会话准入", session)):
        if "SkyIslandRaidLease.IsBundleDeployed()" not in text:
            errors.append(label + " 未在缺包时提前拒绝")
    lease = read("SkyIsland/SkyIslandRaidLease.cs")
    if "internal static bool IsBundleDeployed()" not in lease:
        errors.append("缺少场景包可用性检查")
    # 岛面在另一个包里：只问场景包的话，漏装观感包也照样收入场费，读条之后装不出岛才把人送回来，钱不退。
    missing = lease.split("internal static string MissingBundle()", 1)[-1].split("\n        }", 1)[0]
    if "return MissingBundle() == null;" not in lease or not all(token in missing for token in (
            "if (!ModRaidLease.IsWhole(BossRushPacks.AssetPath(BundleRelativePath))) return BundleRelativePath;",
            "return ModRaidLease.IsWhole(BossRushPacks.AssetPath(SurfaceRelativePath)) ? null : SurfaceRelativePath;")):
        errors.append("出发前要把场景包和观感包都查一遍")
    if "surfaceVerifier.Check(BossRushPacks.AssetPath(SurfaceRelativePath))" not in lease:
        errors.append("完整性复查须和进岛加载使用同一个已选内容包路径")
    surface = ROOT / "Assets/SkyIsland/skyisland_surface"
    if surface.exists():
        hasher = hashlib.sha256()
        with surface.open("rb") as f:
            for chunk in iter(lambda: f.read(1024 * 1024), b""):
                hasher.update(chunk)
        if f'SurfaceReleaseBytes = {surface.stat().st_size}L;' not in lease or f'SurfaceReleaseHash = "{hasher.hexdigest()}";' not in lease:
            errors.append("本版观感包与出发前校验值不同，请用 run_surface.py 更新")
    surface_session = read("SkyIsland/SkyIslandSessionSurface.cs")
    if ("if (!SurfaceReady(out reason)) return false;" not in session or "SkyIslandRaidLease.CheckSurface()" not in surface_session
            or "verification != SkyIslandRaidLease.Verification.Ready" not in surface_session):
        errors.append("出发收费以前必须确认本版观感包摘要已通过校验")
    if "if (bundleDeployed) SkyIslandRaidLease.CheckSurface();" not in read("SkyIsland/SkyIslandPreludeFlow.cs"):
        errors.append("进入基地后应提前在后台检查观感包")
    # 文件在还不够：下载断在半路时文件照样在，要拿包头里写的总长和文件长度比，对不上就算没装好。
    shared = read("Utilities/RaidScenes/ModRaidLease.cs")
    if "return IsWhole(BossRushPacks.AssetPath(profile.BundleRelativePath));" not in shared:
        errors.append("共享出击图也要先核对下载是否完整")
    whole = shared.split("internal static bool IsWhole(string path)", 1)[-1].split("\n        }", 1)[0]
    for token in (r'GetString(head, 0, 8) != "UnityFS\0"', "catch (IOException) { return false; }", "long total = 0;", "total = total << 8 | head[at + i];", "total != file.Length", "HasBundleData(file, 64, sample)", "HasBundleData(file, total / 2, sample)"):
        if token not in whole:
            errors.append("没下完整的包也会照样收入场费：IsWhole 缺 " + token)
    # 长度对、却打不开的包：趁人还在基地就打开观感包，打不开当场报错，出发地图把入场费退回去；等读完条再报，钱就不退了。
    prepare = lease.split("internal void Prepare(string modDirectory, TimeOfDayConfig template)", 1)[-1].split("\n        }", 1)[0]
    opened = prepare.find("surface = ResourceBundleLoader.FindLoaded(SkyIslandSurface.BundleFile)")
    refused = prepare.find("if (surface == null) throw new InvalidOperationException(")
    if not 0 <= opened < refused < prepare.find("SkyIslandSceneReferenceBridge.BeginInitialization(this);"):
        errors.append("观感包要在 Prepare 里、领初始化令牌之前打开，打不开就抛")
    release = lease.split("private void TryRelease()", 1)[-1].split("\n        }", 1)[0]
    if "if (surface != null) surface.Unload(true);" not in release:
        errors.append("没装成岛就回来时，观感包要由 TryRelease 卸掉")
    surface = read("SkyIsland/SkyIslandSurface.cs")
    file = re.search(r'BundleFile = "(\w+)";', surface)
    if (not file or 'SurfaceRelativePath = "Assets/SkyIsland/%s";' % file.group(1) not in lease
            or "BossRushPacks.AssetPath(SkyIslandRaidLease.SurfaceRelativePath)" not in surface):
        errors.append("入口查的观感包和装岛读的不是同一个文件")

    # ---- 与原版出击/撤离手感一致（2026-09-09 审核）----
    # 进图：官方 MapSelectionView.LoadTask 用 clickToConinue: true，读条完停在「点击继续」。
    begin = lease.split("internal async void BeginLoad()", 1)[1].split("\n        }", 1)[0]
    if "clickToConinue: true" not in begin:
        errors.append("进岛必须与官方出击一致使用 clickToConinue: true，否则玩家会被直接甩进图里")
    # 撤离：官方 SceneLoaderProxy 的顺序是
    # NotifyEvacuated -> ClosureView(1s) -> 幕布换 EvacuateScreenScene -> LoadScene。
    ret = lease.split("internal async void ReturnToBase(bool evacuated)", 1)[1].split("\n        }\n", 1)[0]
    for token, why in (
        ("LevelManager.Instance.NotifyEvacuated(", "撤离必须先发官方撤离事件（顺带让主角在结算期间无敌）"),
        ("ClosureView.ShowAndReturnTask(1f)", "撤离必须显示官方撤离结算画面，原版每张图都有"),
        ("GameplayDataSettings.SceneManagement.EvacuateScreenScene", "撤离幕布必须换成官方撤离画面，而不是普通读条"),
    ):
        if token not in ret:
            errors.append(why + "：缺 " + token)
    if "clickToConinue: false" not in ret:
        errors.append("返航必须与官方 SceneLoaderProxy 一致使用 clickToConinue: false")
    # 结算画面是表现层，失败也必须继续返航，不能把玩家留在图里。
    # 按 catch 块本身判断：只在整段里找 "curtain = null" 会被声明行满足，改成 throw 也照样绿。
    if "catch (Exception e)" not in ret:
        errors.append("撤离结算必须包在 try/catch 里")
    else:
        handler = ret.split("catch (Exception e)", 1)[1].split("}", 1)[0]
        if "curtain = null;" not in handler:
            errors.append("撤离结算画面失败时必须清掉幕布并继续返航")
        if "throw" in handler:
            errors.append("撤离结算失败不得向外抛，否则玩家会被留在图里")

    # 账户门控读的是 accountAvailable，不是 SaveCharacter：
    # 后者是「是否把主角写回存档」，raid 图里同样为 true（官方合同还硬性要求 true），拿它当门控恒真。
    services = read("SkyIsland/SkyIslandServices.cs")
    if "LevelConfig.Instance.AccountAvailable" not in services:
        errors.append("岛上付费服务必须用 LevelConfig.accountAvailable 判断账户可用性")
    if "LevelConfig.SaveCharacter" in services:
        errors.append("SaveCharacter 不是账户门控，raid 图里恒为 true")
    entry_guard = runtime.split("if (departure != null || attempts <= 0", 1)[1].split("foreach (InteractableBase", 1)[0]
    if "IsBundleDeployed()" not in entry_guard:
        errors.append("缺包检查必须早于船点交互查找，否则招牌与公告仍会出现")
    # CR-2026-09-10-005：官方出击船点是 Base_SceneV2_Sub_01 的
    # Envir/Prfb_BoatBetweenBaseAndFarm/Interact，那是一张按需加载的子场景——
    # 玩家站在 Base_SceneV2 主城区时它本来就不在场，重试窗口跑空是**正常状态**。
    # 所以跑空必须分两种情况：没见过船点只发 DevLog，见过却挂不上才发 CRITICAL。
    # 必须按**结构**判断：只找 boatSeen 这个 token，会被「声明了但从不赋值」骗过
    # （那样 CRITICAL 变成死代码，真故障反而永远不报）。
    scan_tail = runtime.split("foreach (InteractableBase", 1)[1]
    if "if (attempts != 0) return;" not in scan_tail:
        errors.append("船点重试窗口跑空的分支结构已变，CR-2026-09-10-005 的判据失效")
    else:
        loop_body, tail = scan_tail.split("if (attempts != 0) return;", 1)
        if "boatSeen = true;" not in loop_body:
            errors.append("船点扫描未在命中时记录 boatSeen，跑空时无法区分「子场景没加载」与「注入失败」")
        early = tail.find("if (!boatSeen)")
        critical = tail.find('CriticalLog("sky-island-entry-missing"')
        if early < 0 or critical < 0 or early > critical:
            errors.append("没见到船点时不得发 CRITICAL：sky-island-entry-missing 必须排在 if (!boatSeen) 提前返回之后")
    for label, source in (("正式入口", runtime), ("会话", session)):
        if "DevModeEnabled" in source or "ArenaPrototypeSession.CanEnter(" in source:
            errors.append(f"{label} 仍依赖开发开关")

    # ---- 2026-09-09 复审 + 2026-09-10 全方位审核：撤离圈要与官方 CountDownArea 同语义 ----
    # 1) 官方 CountDownArea.Update 在任何 View 打开时不推进；累加语句必须在同一行带这个门。
    # 2) 官方计时走 Time.time（CountDownArea.TimeSinceCountDownBegan）：暂停菜单（GameManager.Paused）与
    #    拍照模式（CameraMode.Active）都会让 TimeScaleManager 把 timeScale 压到 0，读条自然冻结。
    #    旧实现走 unscaledTime，还自以为「剧情面板那一支顺延起点」就够了——开着暂停菜单站在圈里
    #    3 秒照样被送回基地，拍照模式同理。所以累加必须是 Time.deltaTime，撤离相关语句一律不得出现 unscaled。
    # 3) 「不推进」而不是「清零」：人还在圈里、只是开着界面时读条冻结在原处，真正离开圈子才归零。
    # 按**行**判断而不是整段找 token：同一段 Update 里别处也有 unscaled（地面检测节流、HUD 刷新节流）。
    advance_line = next((line for line in update_body.splitlines() if "extractionHeld +=" in line), "")
    if not advance_line:
        errors.append("撤离读条必须按游戏时间累加停留秒数（缺 extractionHeld += ...）")
    else:
        if "View.ActiveView == null" not in advance_line:
            errors.append("撤离计时必须在官方界面打开时暂停（累加语句同一行缺 View.ActiveView == null）")
        if "Time.deltaTime" not in advance_line or "unscaled" in advance_line:
            errors.append("撤离计时必须用 Time.deltaTime：暂停菜单 / 拍照模式 / 剧情面板把 timeScale 压到 0 时才会冻结")
    for line in update_body.splitlines():
        lowered = line.lower()
        if "extraction" in lowered and "unscaled" in lowered and "enteredat" not in lowered:
            errors.append("撤离读条相关语句不得使用 unscaled 时间：" + line.strip())
            break
    complete_line = next((line for line in update_body.splitlines()
                          if "Close(true, extraction == bellExit" in line), "")
    if "remaining <= 0" not in complete_line:
        errors.append("撤离完成必须由按游戏时间算出的 remaining <= 0 触发")
    if "extractionHeld = -1" not in update_body:
        errors.append("离开撤离圈必须真正清零撤离读条")
    # 剧情面板那一支不得再顺延或清零读条：timeScale=0 时游戏时间本来就不走，再顺延就是双重冻结。
    panel_branch = update_body.split("worldStory.Visible)", 1)
    if len(panel_branch) == 2:
        panel_body = panel_branch[1].split("return;", 1)[0]
        if "extractionHeld" in panel_body or "extractionStarted" in panel_body:
            errors.append("剧情面板开着时不得改动撤离读条（游戏时间已冻结，不需要也不能顺延）")
    # 官方 SceneLoaderProxy.LoadScene 先 DisableInput 再派发；封锁源必须是岛场景内对象，
    # 挂到 DontDestroyOnLoad 的宿主上会在回基地后永久锁死输入（InputManager 只在源销毁/失活时解封）。
    if "private void BlockInputForReturn()" not in session:
        errors.append("缺少返航输入封锁 BlockInputForReturn")
    else:
        block_body = session.split("private void BlockInputForReturn()", 1)[1].split("private void DispatchReturnIfReady()", 1)[0]
        for token in ("block.transform.SetParent(root.transform, false);", "InputManager.DisableInput("):
            if token not in block_body:
                errors.append("返航输入封锁缺 " + token)
        for token in ("host.gameObject", "DontDestroyOnLoad", "SetParent(host", "SetParent(transform"):
            if token in block_body:
                errors.append("返航输入封锁不得挂在宿主或跨场景对象上：" + token)
        close_body = session.split("internal void Close(bool restorePlayer, string reason)", 1)[1].split("private void DispatchReturnIfReady()", 1)[0]
        if close_body.find("BlockInputForReturn();") < 0 or close_body.find("BlockInputForReturn();") > close_body.find("DispatchReturnIfReady();"):
            errors.append("Close 必须先封锁输入再派发返航")
        cleanup_body = session.split("private void Cleanup(string reason)", 1)[1].split("private void OnDestroy()", 1)[0]
        if "Destroy(returnInputBlock)" not in cleanup_body:
            errors.append("Cleanup 必须销毁返航输入封锁源")
    # 官方 SceneLoader 同步拒绝（已在切图 / 身份未登记）时 LoadFinished 立刻为 true 而 root 永不出现，
    # 等 root 的循环必须观察 LoadFinished 并按「未起航」清理，不能空等 120 秒再多做一次回基地加载。
    root_wait = session.split("lease.BeginLoad();", 1)[1].split("if (assemblyError != null)", 1)[0]
    if "lease.LoadFinished" not in root_wait or "loadStarted = false;" not in root_wait:
        errors.append("等待场景根的循环必须在官方加载器拒绝时立即失败并按未起航清理")
    # CR-2026-09-12-015 → 2026-10-01 owner「只提示一次」：「天空岛航路已开放」只在航线刚开的那一次念。
    # 它以前跟着 OnStartedLoading 与「离开基地」两处复位，每撤离一次就再念一遍；改成每进程一次后，每次开游戏进基地仍会再念。
    # 现在由 Jeff 交付序章的回调（OnRouteOpened）置位、挂上船点入口时消费一次；场景切换与进程重启都不再置位。
    # 入口本身仍每次回基地重新挂（船点子场景会卸载），只有这句话不再重播。
    on_route = runtime.split("private void OnRouteOpened()", 1)[-1].split("}", 1)[0] if "private void OnRouteOpened()" in runtime else ""
    if runtime.count("announcePending = true;") != 1 or "announcePending = true;" not in on_route:
        errors.append("「航路已开放」的公告只能在航线刚开（OnRouteOpened）时置位一次")
    if "new SkyIslandPreludeFlow(host, OnRouteOpened, quests)" not in runtime:
        errors.append("序章交付回调必须接到 OnRouteOpened，公告才跟着「交付」这件一次性的事走")
    if runtime.count("announcePending = false;") != 1 or "announced" in runtime:
        errors.append("「航路已开放」的公告标记只能在挂上入口时消费一次，不得按进程 / 场景复位")

    for path in ("WikiContent/zh/map__sky_island.md", "WikiContent/en/map__sky_island.md"):
        if not (ROOT / path).exists():
            errors.append("缺少玩家操作说明：" + path)
    print("SkyIslandPlayerEntryGuard: " + ("FAIL\n" + "\n".join(errors) if errors else "PASS"))
    return bool(errors)


if __name__ == "__main__":
    raise SystemExit(main())
