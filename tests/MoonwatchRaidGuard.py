"""望月川 5.6 正式发布：入口放行、Dev 与正式摘要同值、四个包随构建部署并登记发布清单。换包时独立复核摘要和图层。"""
import hashlib
import json
import os
import re
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
REVIEWED = {
    "States": "da1ad1c1ddd7a6774192a5aa73ff3be01cf7b985f37b86a97a190dc2442faab5",
    "Mechanisms": "e4507f3196a1358806672843cdeb18d19274aeb6d20669dcbe41ac3ad7a31423",
    "Navigation": "4f7938215c2c0ea14991ae7b04cb9d902408bc2ae06d900e428458e0a4f97dde",
    "Print": "c8170c91704e46615ce7edecb26013ca8fad23f22dd86158debcb145c667557c",
}

# 落点索引使用各层实际行宽，不能按块数补齐到 120 的倍数。
GRID = {
    "main": (2880, 2400), "gallery": (704, 112), "upper": (1224, 352), "roofs": (528, 992),
    "canopy": (680, 456), "truck_roof": (64, 72), "dome_ring": (128, 128), "tower": (176, 64),
    "tunnel": (1296, 768), "G": (256, 304), "T": (256, 304), "D": (256, 304),
    "air_raid": (720, 480), "archive": (560, 400), "observatory": (368, 288),
    "obs2": (368, 288), "obs3": (368, 288), "obs4": (368, 288),
    "conveyor": (800, 320), "soundstage": (480, 320),
}


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def check_scene_lookups():
    # 同时拦住泛型、typeof 重载和新版全场查找接口，限定对象下的 GetComponentsInChildren 仍可用。
    scan = re.compile(r"\b(?:FindObjects?OfType|FindObjectsOfTypeAll|FindObjectsByType|Find(?:First|Any)ObjectByType)\b")
    assert scan.search(clean_source("foreach (var fx in UnityEngine.Object.FindObjectsOfType /*旧换层逻辑*/ <WeatherFxControl>()) {}"))
    for path in sorted((ROOT / "Moonwatch").rglob("*.cs")):
        code = source(path)
        hit = scan.search(code)
        if hit:
            line = code.count("\n", 0, hit.start()) + 1
            raise AssertionError(f"{path.relative_to(ROOT)}:{line} 禁止全场查找 {hit[0]}")


def check_fair_transaction():
    market = "Moonwatch/MoonwatchMarket.cs"
    session = "Moonwatch/MoonwatchSession.cs"
    fair = body(market, "private void OpenFair()")
    failure = "if (failure != null) { CancelFair(stalls, failure); return; }"
    commit = 'if (failure == null && !Zones.TryOpenMarket()) failure = "开集标记写入失败";'
    placement = "foreach (var pair in stalls) pair.Key.Site = pair.Value;"
    assert (
        "throw " not in fair
        and all(term in fair for term in ("failure = StageFairStalls(stalls);", commit, failure, placement))
        and fair.index("failure = StageFairStalls(stalls);") < fair.index(commit) < fair.index(failure) < fair.index(placement)
    ), market + " 摊位或存档失败须软取消并保全进图；只在存档成功后迁移住民"
    cancel = body(market, "private void CancelFair(")
    assert all(term in cancel for term in (
        "fair = false;", "foreach (var stall in stalls.Values) Destroy(stall.gameObject);", "RestoreMarketGuards();",
    )) and "throw " not in cancel and cancel.count("Debug.LogWarning(") == 1, (
        market + " 软取消须清掉临时摊位、恢复平日岗位并记一条警告")
    roster = "Moonwatch/MoonwatchRoster.cs"
    assert "if (fair) { deferredMarketGuards.Add(post); continue; }" in body(roster, "private void PrepareRoster()"), (
        roster + " 大集待定时须暂存四个平日岗位")
    restore = body(roster, "private void RestoreMarketGuards()")
    assert ("if (deferredMarketGuards.Count == 0) return; foreach (var post in deferredMarketGuards) RegisterPost(post); "
            "deferredMarketGuards.Clear(); PrepareStreetGang();" in restore), roster + " 平日岗位恢复只许登记一次"
    assert "if (!fair) PrepareStreetGang();" in body("Moonwatch/MoonwatchStreet.cs", "private void PrepareStreet()"), (
        "MoonwatchStreet.cs 普通日直接登记随从，大集失败走同一入口")
    assert "return !Current.Market && Change(d => d.Market = true);" in body(
        "Moonwatch/MoonwatchZones.cs", "internal bool TryOpenMarket()"), "大集标记须经分槽事务一次性发布"
    assert "fair = Zones.MarketDue();" in body(session, "private void SelectTrip("), (
        session + " 大集资格须在基地读到")
    build = body(session, "private IEnumerator Build(")
    after_fair = ("OpenFair();", "StartStreet();", "StartRollCall();",
                  "map = new MoonwatchMap(", "MoonwatchRuntimeModule.Visits.Arrived();")
    assert (all(term in build for term in after_fair) and build.count("OpenFair();") == 1
            and list(map(build.index, after_fair)) == sorted(map(build.index, after_fair))), (
        session + " 软取消后须继续街面、点名、地图与到访")


def check_gallery_collision():
    # 作者包按 open 第一位启用 Obb 块：_2_2（廊内墙、扶手、梯栏）载入时关着，_1_1 的下口后壁一直开着。
    world = "Moonwatch/MoonwatchWorld.cs"
    layers = body(world, "internal void ApplyLayers(")
    collect = ('foreach (Transform block in coverRoot) { if (block.name.EndsWith("_2_2", StringComparison.Ordinal)) '
               'galleryWalls.Add(block.gameObject); else if (block.name.EndsWith("_1_1", StringComparison.Ordinal)) '
               'foreach (Transform part in block) if (part.name.StartsWith("COL_Wall_O_", StringComparison.Ordinal)) '
               'galleryExterior.Add(part.gameObject); }')
    assert collect in layers and (
        layers.index('coverRoot = collision.Find("Obb");') < layers.index(collect) < layers.index("CoverNear(spawn);")
    ), world + " 须在登记半掩体前收齐廊内墙块和下口后壁"
    assert body(world, "internal void SetGallery(") == (
        "if (inside == inGallery) return; inGallery = inside; "
        "foreach (var block in galleryWalls) block.SetActive(inside); "
        "foreach (var part in galleryExterior) part.SetActive(!inside); "
        "haveCover = false; Physics.SyncTransforms();"
    ), world + " 进廊开墙、让出下口，出廊复原"
    seals = (
        'galleryExterior.Add(Seal("MoonwatchSeal_crest",',
        'galleryWalls.Add(Seal("MoonwatchSeal_stair",',
    )
    assert all(layers.count(seal) == 1 and layers.index(collect) < layers.index(seal) < layers.index("CoverNear(spawn);")
               for seal in seals), world + " 坝顶开口须按廊内外各封一侧，只能经交互换层"
    assert "seal.layer = WallLayer;" in body(world, "private GameObject Seal("), world + " 封口薄墙须在墙体层"
    update = body("Moonwatch/MoonwatchSession.cs", "private void Update()")
    assert update.count('world.SetGallery(surface == "gallery");') == 1, "MoonwatchSession.cs 每帧须按玩家所在层同步廊道碰撞"
    links = body("Moonwatch/MoonwatchTransit.cs", "private void BindSurfaceLinks()")
    hop = 'player.SetPosition(landingPoint); surface = to; world.SetGallery(to == "gallery");'
    assert links.count(hop) == 1, "MoonwatchTransit.cs 换层落地当帧须切廊道碰撞，落点不和封口重叠"



def check_stacked_floors():
    # 观测室四层叠在同一块地上，每层碰撞是 4 m 厚的整块，只能开玩家所在那层；别层守卫醒着就会掉出世界。
    world = "Moonwatch/MoonwatchWorld.cs"
    assert body(world, "internal static bool Shaft(string id)") == (
        'return id == "observatory" || id == "obs2" || id == "obs3" || id == "obs4";'
    ), world + " 观测室叠层清单"
    roster = body("Moonwatch/MoonwatchRoster.cs", "private void TickRoster(")
    stacked = "bool stacked = MoonwatchWorld.Shaft(p.Region) && p.Region != region;"
    sleep = "bool sleep = stacked || !mustWake && (p.Region != region || d > (p.Sleeping ? 55 : 65));"
    assert roster.count(stacked) == 1 and roster.count(sleep) == 1 and roster.index(stacked) < roster.index(sleep), (
        "MoonwatchRoster.cs 观测室别层的守卫即使在追人也须睡下，碰撞关着时不能醒")


def check_belt_progress():
    # 皮带每帧 SetPosition 会清掉玩家输入；送不动时再接管位置，人被挡住就会永远钉在原地。
    # 导航最近点在带上只是一条窄线，横向也按它落点就会把人吸回中线；官方 SetPosition 又每帧清速度。
    # 两者都会让人侧移和带尾斜走离不开皮带。
    scenery = body("Moonwatch/MoonwatchScenery.cs", "private void TickScenery(")
    push = ('if (TryLanding("conveyor", next, out landingPoint) && landingPoint.x > feet.x + .001f && '
            '(landingPoint-next).sqrMagnitude < .25f) { landingPoint.z = feet.z; '
            'if (!Physics.Linecast(feet + Vector3.up, landingPoint + Vector3.up, 1 << MoonwatchWorld.WallLayer)) { '
            'var mover = player.GetComponent<ECM2.CharacterMovement>(); '
            'if (mover) mover.SetPosition(landingPoint, false); else player.SetPosition(landingPoint); } }')
    assert scenery.count(push) == 1, "MoonwatchScenery.cs 皮带只在确实往前送时接管位置，横向保留玩家位置，且不清速度"

def check_walk_in_stairs():
    # 2026-12-18 交互点优化：楼梯不再两头各挂一个交互。能走通的两段只靠脚下导航面认层；
    # 梯顶被楼板压住头高的两段、厂房楼梯间和观测井环梯改成走进梯口自动换层，入口离开一次才再生效。
    transit = "Moonwatch/MoonwatchTransit.cs"
    text = source(transit)
    assert 'WalkedStairs = { "zip_stairs", "ext_stair_2f" };' in text, "走得通的楼梯清单"
    assert 'CappedStairs = { "control_stairs", "dorm2_stairs" };' in text, "梯顶顶头的楼梯清单"
    surface = body(transit, "private void BindSurfaceLinks()")
    walked = "if (Array.IndexOf(WalkedStairs, stair) >= 0) continue;"
    capped = ('if (Array.IndexOf(CappedStairs, stair) >= 0) { if (id.EndsWith("-a", StringComparison.Ordinal)) '
              'AddCappedStair(hop, back, blocked, destination); continue; }')
    bind = "var device = MoonwatchDevices.Bind(root,"
    assert surface.count(walked) == 1 and surface.count(capped) == 1 and (
        surface.index(walked) < surface.index(capped) < surface.index(bind)), "楼梯两头须在挂交互之前跳过"
    links = body(transit, "private void BindLinks()")
    stair = ('if (shape == "stair" || shape == "spiral") { AddStairLink(id, kind, shape, from, to, at, variant, '
             'hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0)); continue; }')
    assert links.count(stair) == 1 and (
        links.index("PrepareSurfaces();") < links.index(stair) < links.index("device = MoonwatchDevices.Bind(root,")), (
        "厂房楼梯间与环梯须在挂交互之前改成走进梯口")
    tick = body(transit, "private void TickStairs(float dt)")
    assert tick.startswith("if (dt <= 0 || (stairProbe -= dt) > 0) return; stairProbe = .2f;"), "梯口每 0.2 秒查一次"
    assert ("if (!m.Contains(feet)) { m.Armed = true; continue; } if (!m.Armed || Time.time < stairRest || "
            "Vector3.Dot(player.MoveInput, m.Push) < m.Push.sqrMagnitude * .3f) continue; Climb(m); return;") in tick, (
        "梯口须先离开一次才再生效，梯顶两段还要朝梯段方向推着走")
    assert tick.endswith('if (region == "main") TrackSurface(feet);'), "主场景按脚下导航面认层"
    climb = body(transit, "private void Climb(StairMouth m)")
    assert climb.startswith("stairRest = Time.time + 1f; foreach (var other in mouths) other.Armed = false;"), "换层后全部入口失效一次"
    track = body(transit, "private void TrackSurface(Vector3 feet)")
    assert track.startswith('if (surface == "gallery" || footing == null || OnSurface(surface, feet, .6f)) return;'), (
        "廊道只能经交互进出，不参与自动认面")
    assert '"gallery"' not in text[text.index("OpenSurfaces = {"):text.index("};", text.index("OpenSurfaces = {"))], "廊道不在自动认面清单"
    update = body("Moonwatch/MoonwatchSession.cs", "private void Update()")
    assert update.count('try { TickStairs(advance); } catch (Exception e) { TickFault("stairs", e); }') == 1, (
        "MoonwatchSession.cs 每帧须驱动梯口与认面，出错只记一次不关局")
    # 搜刮箱的站位挪到 check_interact_reach，与机关共用一套。


def check_interact_reach():
    # 2026-12-18 owner：大坝一带很多交互点在墙里或在头顶，够不到。官方 CA_Interact 只在脚底上方 0.5 m、朝准星挪 0.2 m
    # 处查半径 0.3 m 的球，不看墙和高差；望月川全部固定机关进图时按同一规则查一遍，搜刮箱懒建时走同一套。
    reach_file = "Moonwatch/MoonwatchReach.cs"
    text = source(reach_file)
    assert "internal const float ProbeHeight = .5f, ProbeShift = .2f, ProbeRadius = .3f;" in text, "官方交互探测球参数"
    build = body("Moonwatch/MoonwatchSession.cs", "private IEnumerator Build(")
    fit = "foreach (object step in FitReaches()) yield return step;"
    flood = 'MoonwatchDevices.Bind(root, "POI/flood", 5f,'
    assert build.count(fit) == 1 and build.index(flood) < build.index(fit) < build.index("navigationReady = true;"), (
        "机关全部挂好之后、读条结束之前查一遍够不够得着")
    plan = body(reach_file, "private void PlanReaches(")
    for piece in ("reach = new MoonwatchReach(anchors);",
                  "foreach (var device in root.GetComponentsInChildren<MoonwatchDeviceInteractable>(true))",
                  "device.GetComponentInParent<CharacterMainControl>()",
                  "Queue(groups, anchor, () => reach.Fit(sensor, anchor));",
                  "foreach (var box in cabinets) { Vector3 at = box.Position; float yaw = box.Marker ? box.Marker.eulerAngles.y : 0f; "
                  "Queue(groups, at, () => cratePlaces[at] = reach.Crate(at, yaw)); }"):
        assert piece in plan, "PlanReaches 缺少 " + piece
    # 全图约九百处一口气查要将近一秒：主图按毫秒预算分帧；切层碰撞的观测井、廊道一层一口气查完并复原，不跨帧。
    fits = body(reach_file, "private IEnumerable<object> FitReaches()")
    assert ('if (pair.Key != "main") Safe("reach", () => FitFocused(pair.Key, pair.Value)); else foreach (var fit in pair.Value) '
            '{ Safe("reach", fit); if (clock.ElapsedMilliseconds < ReachBudget) continue; yield return null; clock.Restart(); }') in fits, (
        "FitReaches 须只在主图分帧，切层的那几层不跨帧")
    focused = body(reach_file, "private void FitFocused(")
    assert focused.startswith("try {") and (
        'finally { if (layer == "gallery") world.SetGallery(false); else world.ShowRegion("main"); }') in focused, (
        "临时切开的观测井 / 廊道碰撞查完必须复原")
    assert body(reach_file, "internal Vector3 Reachable(Vector3 at, float yaw)") == (
        "Vector3 place; if (cratePlaces.TryGetValue(at, out place)) return place; Vector3 fitted = at; "
        "if (reach != null && FocusOf(at) == \"main\") Safe(\"reach\", () => fitted = reach.Crate(at, yaw)); "
        "cratePlaces[at] = fitted; return fitted;"), "搜刮箱懒建时取读条里按层算好的位置；开局后才加的箱子在主图层现算一次"
    stock = body("Moonwatch/MoonwatchLoot.cs", "private bool Stock(Cabinet box)")
    assert "SkyIslandRewardCrate.Build(stagedLoot, Reachable(box.Position, box.Marker ? box.Marker.eulerAngles.y : 0)," in stock, "箱子须挪到人贴得到的位置"
    find = body(reach_file, "private bool Find(")
    assert ("if (Blocked(feet) || !Clear(feet, target)) continue; bool selects = Selects(feet, gap); "
            "if (found && !selects || !Live(feet)) continue; if (selects) { Kept++; return false; }") in find, (
        "站位要胶囊不碰墙、不隔墙、在连通导航上；现有判定在站位上选得中就不动")
    clear = body(reach_file, "private bool Clear(Vector3 feet, Vector3 target)")
    assert "if (Open(eye, at) || Open(at, eye)) return true;" in clear, "隔墙判定两头都看：埋在石堆柜里的物件从里往外看得见人"
    live = body(reach_file, "private bool Live(Vector3 feet)")
    for piece in ("if (d > Walk || Mathf.Abs(feet.y - from.y) > Walk) return false;",
                  "if (!seeds.Contains(hit.node.Area) && !(areas.TryGetValue(hit.node.Area, out size) && size >= Island)) return false;",
                  "if (Blocked(new Vector3(p.x, y, p.z))) return false;", "return Mathf.Abs(y - feet.y) <= .1f;"):
        assert piece in live, "站位要从走得到的导航点一步步走得过去（摊桌柜顶走不上去）：缺 " + piece
    assert "Lift = .25f" in text, "一步高低不过 0.25 m（主角 ECM2 台阶高度）"
    floors = body(reach_file, "private int Floors(")
    assert "Physics.Raycast(new Vector3(x, y, z), Vector3.down, out hit," in floors and "hit.normal.y >= .7f" in floors, (
        "站位按竖直射线打到的实地找，不只信导航面（导航面铺进了洪峰河床）")
    device = body(reach_file, "internal bool Fit(SphereCollider sensor, Vector3 anchor)")
    assert "sensor.center = t.InverseTransformPoint(Chest(stand, anchor));" in device and "position =" not in device, (
        "机关只挪判定球，交互提示和官方取最近比的物体位置不动")


def check_flood_interrupt():
    # 设计 D3：洪峰到达这一帧打断出②和涨水封路的读条并提示改道，不能读满了才默默失败。
    flood = body("Moonwatch/MoonwatchSession.cs", "private void TickFlood(")
    assert flood.count('FloodPhase = high ? "peak" : "receded"; if (high) InterruptFloodReads();') == 1, \
        "MoonwatchSession.cs 洪峰到达当帧须打断出②读条"
    transit = source("Moonwatch/MoonwatchTransit.cs")
    assert compact(transit).count("if ((blocked & 2) != 0) floodReads.Add(device);") == 1, "涨水封路的换层读条须登记"
    assert compact(body("Moonwatch/MoonwatchTransit.cs", "private void BindLinks()")).count(
        'if (kind == "outlet" || (hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0) & 2) != 0) '
        'floodReads.Add(device);') == 1, "出②读条须登记"
    stop = body("Moonwatch/MoonwatchTransit.cs", "private void InterruptFloodReads()")
    assert "if (!target || !floodReads.Contains(target)) return; target.StopInteract(); Status(" in stop, \
        "只打断登记过的读条，并提示改道"


def check_gantry_drop():
    # CR-2026-12-16-MW23：铁箱落点就是门机开关，绞盘摆完门机后要把箱下的人挪到箱边，不能被压穿坝顶。
    machinery = "Moonwatch/MoonwatchMachinery.cs"
    tick = body(machinery, "private void TickMachinery(")
    assert tick.count("PositionGantry(winch.Seconds / 40, true); ClearBoxDrop();") == 1, "绞盘每帧摆完门机须清箱下的人"
    bind = body(machinery, "private void BindMachinery()")
    assert ('foreach (var shape in states.Mover("gantry_box").GetComponentsInChildren<Collider>(true)) '
            "if (!shape.isTrigger) { boxShape = shape; break; }") in bind, "须取铁箱自己的实体碰撞"
    drop = body(machinery, "private void ClearBoxDrop()")
    for term in ("if (!boxShape) return;", "nearbyActors.Add(player);",
                 "if (box.min.y > feet.y + 2.2f || box.max.y < feet.y ||",
                 'if (!TryLanding(actor == player ? surface : "main",', "actor.SetPosition(landing); break;"):
        assert term in drop, "ClearBoxDrop 缺少 " + term


def check_bridge_cut():
    # CR-2026-12-16-MW24：栈道只认主角打的枪，一帧只算一枪；套索自己开枪打中身前护绳、霰弹一枪五颗都不能断桥。
    watch = body("Moonwatch/MoonwatchChiefs.cs", "private void WatchScenery()")
    for term in ("!hit.fromCharacter.IsMainCharacter", "bridgeFrame == Time.frameCount) return;",
                 "bridgeFrame = Time.frameCount;", "bridgeDamage++;"):
        assert term in watch, "栈道受击缺少 " + term
    assert watch.count("bridgeDamage++") == 1, "栈道计数只能有一处"

def check_seventh_round():
    # 第七轮修复：飞猫扑不到不预告、按身体扫墙；套索身前护绳不挡它的视线；考古学家闲逛圈不碰钟姨大巴。
    chiefs = body("Moonwatch/MoonwatchChiefs.cs", "private void BeginMove(")
    cat = chiefs[chiefs.index('case "feimao":'):chiefs.index('case "jinlaba":')]
    assert "if (!PlanPounce(p, feet, out landing)) return;" in cat, "飞猫须先判扑得到再预告"
    assert cat.index("if (!PlanPounce(p, feet, out landing)) return;") < cat.index('a.Move = "pounce";') < cat.index("roofWarnings = 3;"), \
        "飞猫须先判扑得到再预告"
    canopy = "Moonwatch/MoonwatchCanopy.cs"
    plan = body(canopy, "private bool PlanPounce(")
    assert "TryLanding(surface, feet, out landing)" in plan and "LeapClear(cat.Actor.transform.position, landing)" in plan, "预告前判落点与弧线"
    assert "if (!LeapClear(takeoff, contact)) return;" in body(canopy, "private void StartPounce("), "起跳前复判弧线"
    clear = body(canopy, "private bool LeapClear(")
    for term in ("world.Sheltered(to)", "LeapBlocked(previous, next)", "Physics.CheckCapsule("):
        assert term in clear, "飞猫弧线缺少 " + term
    assert 'if (p.Id == "taosuo") HoldRail(p);' in source("Moonwatch/MoonwatchChiefs.cs"), "套索每帧登记身前护绳"
    rail = body(canopy, "private void HoldRail(")
    for term in ('bool want = !bridgeCut && p.Surface == "canopy";', 'Find("States/outer.rope/whole")',
                 "p.Actor.AddnearByHalfObsticles(rail);", "p.Actor.RemoveNearByHalfObsticles(rail);"):
        assert term in rail, "护绳登记缺少 " + term
    watch = "Moonwatch/MoonwatchWatch.cs"
    sees = body(watch, "private static bool Sees(")
    assert sees.count("!Blocks(p.Actor, eye, target,") == 2 and "Physics.Linecast" not in sees, "本图视线须经 Blocks 豁免身前半掩体"
    blocks = body(watch, "private static bool Blocks(")
    assert blocks.count("IsNearByHalfObsticle(") == 2 and "Physics.RaycastAll(" in blocks, "Blocks 须逐个核对登记过的半掩体"
    arch = source("Integration/Archaeologist/ArchaeologistRuntimeModule.cs")
    radius = float(re.search(r"private const float WanderRadius = ([0-9.]+)f;", arch).group(1))
    home = [float(v) for v in re.search(r"Home = new Vector3\((-?[0-9.]+)f, (-?[0-9.]+)f, (-?[0-9.]+)f\);", arch).groups()]
    bus = [float(v) for v in re.search(r"Physics\.Raycast\(new Vector3\((-?[0-9.]+)f, (-?[0-9.]+)f, (-?[0-9.]+)f\)", source("Moonwatch/MoonwatchEntry.cs")).groups()]
    gap = ((home[0] - bus[0]) ** 2 + (home[2] - bus[2]) ** 2) ** .5 - radius
    assert gap >= 3, "考古学家闲逛圈离钟姨大巴不足 3 m（%.2f）" % gap


def check_surge_ashore():
    # CR-2026-12-16-MW30：洪峰急流不再写死往 -z 推。主角顺导航面冲向最近的干地，洪峰空气墙不挡、实体墙照挡；
    # 找不到岸才退回原来的往下游推。漫水桥东往西落河床是同一根因。
    scenery = "Moonwatch/MoonwatchScenery.cs"
    tick = body(scenery, "private void TickWaterContact()")
    assert "Vector3.back" not in tick and "Physics.Linecast" not in tick, "急流推人不能在 TickWaterContact 里写死方向"
    assert 'if (mine && region == "main") PushAshore(at);' in tick, "急流里的主角须冲上岸"
    # 2026-12-17：被 MW32 深水围栏围住、冲不动的主角按墙后的送法上岸；送成的那一跳不扣血，所以送岸必须排在扣血前。
    rescue = "FreeFromFloodWall(pos, true, true)) continue;"
    push_line = 'if (mine && region == "main") PushAshore(at);'
    assert rescue in tick and "Impact(who.Health" in tick \
        and tick.index(rescue) < tick.index(push_line) < tick.index("Impact(who.Health"), \
        "被围住的那一跳须先送岸（排在冲人和扣血前）、送成了不冲不扣血"
    push = body(scenery, "private void PushAshore(Vector3 at)")
    shore = "if (navigation.TryShorePath(region, at, shorePath, shoreOpen))"
    assert shore in push and "Vector3.back * SurgeDrift" in push and push.index(shore) < push.index("Vector3.back * SurgeDrift"), \
        "须先找岸，找不到才按原样往下游推"
    assert "if (StraightAshore(at, end))" in push and \
        "Mathf.Clamp(length / Mathf.Max(1, SurgeHops - surgeHops++), SurgeDrift, SurgeLeap)" in push, "直线优先、三跳上岸、每跳 0.6–3 m"
    consts = compact(source(scenery))
    assert "private const float SurgeDrift = .6f, SurgeLeap = 3f;" in consts and "private const int SurgeHops = 3;" in consts, \
        "推距上下限和跳数写成常量：0.6 m、3 m、3 跳"
    opened = body(scenery, "private bool ShoreOpen(")
    assert "navigation.InSurge(region, path[path.Count - 1])" in opened and "world.SolidBetween(" in opened and "Physics." not in opened, \
        "上岸路线须经 SolidBetween 查墙、终点不能仍算急流"
    straight = body(scenery, "private bool StraightAshore(")
    assert "world.SolidBetween(" in straight and "Physics." not in straight, "直线上岸须经 SolidBetween 查墙"
    solid = body("Moonwatch/MoonwatchWorld.cs", "internal bool SolidBetween(")
    for term in ('surgeAir = Root.transform.Find("States/flood/peak/Air");', "1 << WallLayer",
                 "if (n == shoreHits.Length) return true;", "if (!surgeAir || shoreHits[i].collider.transform.parent != surgeAir) return true;"):
        assert term in solid, "SolidBetween 只放过洪峰空气墙，缺少 " + term
    search = body("Moonwatch/MoonwatchNavigation.cs", "internal bool TryShorePath(")
    for term in ("if (!conditions.Flooded[start.Bits[i]]) continue;", "if (conditions.Open[bits] && !conditions.Flooded[bits])",
                 "if (accept(at, path)) return true;", "if (shoreRejected.Count == 3) return false;"):
        assert term in search, "找岸缺少 " + term


# CR-2026-12-16-002 夹巷遮挡：5.8 包实测的门前区常量表（审定值）。换包重扫后同时更新摘要与抽查点。
PASSAGE_ENTRIES, PASSAGE_RECTS = 110, 259
PASSAGE_DIGEST = "cb01796ff82d7940180faf390d8ea4174de56116b0064a2f181d7ddae898387a"
# 夹巷（理发铺北侧、z ≈ −247）和 L3 抽查的三处：点必须落在本栋自己的门前区里。
PASSAGE_SPOTS = (("s_barber", 12.0, -247.0), ("hall", 98.96, 132.35), ("w_dorm", -166.16, -79.0), ("s_coop", 40.59, -123.14))


def check_roof_passages():
    world = "Moonwatch/MoonwatchWorld.cs"
    text = source(world)
    assert compact(text).count(
        'roofs = new RaidIndoorRoofs(Root, false); Debug.Log("[Moonwatch] ROOF_PASSAGES " + MoonwatchPassages.Register(roofs) + "/" + MoonwatchPassages.Count);') == 1, \
        "MoonwatchWorld 建好室内屋顶后须登记夹巷门前区"
    register = body(world, "internal static int Register(RaidIndoorRoofs roofs)")
    assert "foreach (var p in All) for (int i = 0; i + 3 < p.Rects.Length; i += 4)" in register and \
        "if (roofs.AddDoorway(p.Building, zone)) added++;" in register, "门前区按表逐块登记到本栋"
    entries = re.findall(r'new Passage\("(\w+)", ([-\d.]+)f, new\[\] \{([^}]*)\}\)', text)
    canon = [[b, float(g), [float(x.strip().rstrip("f")) for x in r.split(",") if x.strip()]] for b, g, r in entries]
    assert len(canon) == PASSAGE_ENTRIES, "门前区条数 %d" % len(canon)
    for name, ground, rects in canon:
        assert rects and len(rects) % 4 == 0, "门前区 %s 数据不成块" % name
        for i in range(0, len(rects), 4):
            x0, z0, x1, z1 = rects[i:i + 4]
            assert x1 - x0 >= 0.5 and z1 - z0 >= 0.5, "门前区 %s 有空块 %s" % (name, rects[i:i + 4])
    assert sum(len(c[2]) // 4 for c in canon) == PASSAGE_RECTS, "门前区块数"
    digest = hashlib.sha256(json.dumps(canon, separators=(",", ":")).encode()).hexdigest()
    assert digest == PASSAGE_DIGEST, "门前区表与 5.8 实测审定值不同：%s" % digest
    for name, x, z in PASSAGE_SPOTS:
        hit = [b for b, g, r in canon for i in range(0, len(r), 4) if r[i] <= x <= r[i + 2] and r[i + 1] <= z <= r[i + 3]]
        assert hit and hit[0] == name, "(%s, %s) 须落在 %s 的门前区，实为 %s" % (x, z, name, hit)


def check_turf_bosses():
    # owner 2026-12-17：一小片地盘都要有头目，并在 M 图上标出每一个头目。
    tuning = source("Moonwatch/MoonwatchCombatTuning.cs")
    table = tuning.split("internal static readonly Turf[] Turfs =", 1)[1].split("};", 1)[0]
    held = re.findall(r'Held\("(\w+)", "(\w+)", "([\w-]+)"\)', table)
    chiefs = re.findall(r'Chief\("(\w+)", "(\w+)", "(\w+)",', table)
    standins = re.findall(r'new Turf\("(\w+)", "(\w+)", "([\w-]+)", "(\w+)",', table)
    ids = [r[0] for r in held] + [r[0] for r in chiefs] + [r[0] for r in standins]
    assert len(ids) == len(set(ids)) and len(chiefs) >= 25, "地盘表的片区 id 要唯一，且外区、核心与各层都要有片区"
    roster = tuning.split("internal static readonly Identity[] Bosses =", 1)[1].split("};", 1)[0]
    named = re.findall(r'new Identity\("([\w-]+)", "\w+"', roster)
    holders = {r[2] for r in held} | {r[2] for r in standins}
    assert len(named) == 16 and set(named) == holders, "16 位具名头目都要在地盘表里守着一片：" + str(set(named) ^ holders)
    for turf in chiefs + [(r[0], r[1], r[3]) for r in standins]:
        assert turf[1] in GRID, "地盘头目所在层要有导航图：" + turf[0]
        assert re.fullmatch(r"EnemyPreset_\w+|Crew_\w+", turf[2]), "地盘头目只用官方 Boss 或合龙班档案（新造的名字要配立绘，见 check_crew_chiefs）：" + turf[0]
    tune = body("Moonwatch/MoonwatchCombatTuning.cs", "internal static void Tune(")
    assert 0 <= tune.find("if (role == Role.Turf) return;") < tune.find("clone.nameKey ="), "地盘头目保留官方 / 档案身份，不改名字"
    prepare = body("Moonwatch/MoonwatchRoster.cs", "private void PrepareTurfs(")
    for piece in ("foreach (Turf turf in MoonwatchCombatTuning.Turfs)",
                  "if (turf.Preset == null || turf.Holder != null && posts.Exists(p => p.Id == turf.Holder)) continue;",
                  "RegisterPost(chief);"):
        assert piece in prepare, "每片没有具名头目守着的地盘每趟都要刷一位：" + piece
    assert "PrepareTurfs();" in body("Moonwatch/MoonwatchRoster.cs", "private void PrepareRoster()"), "出击准备要摆地盘头目"
    marks = body("Moonwatch/MoonwatchRoster.cs", "internal void MarkBosses(")
    assert "if (p.Dead || p.Boss == null && p.Turf == null) continue;" in marks, "活着的具名头目、卫队长与地盘头目都要上图"
    loot = body("Moonwatch/MoonwatchRoster.cs", "private void BeforeGuardLoot(")
    assert "if (p.Boss != null || p.Turf != null) map?.Invalidate();" in loot, "头目倒下要撤掉地图标记"
    collect = body("Moonwatch/MoonwatchMap.cs", "private void CollectPoints()")
    assert 0 <= collect.find("owner.MarkBosses(shownRegion, PinBoss);") < collect.find('if (shownRegion != "main") return;'), (
        "各层的头目标记要在地表专属标注之前收集")
    pin = body("Moonwatch/MoonwatchMap.cs", "private void PinBoss(")
    assert "if (sheet.hide) return;" in pin and "noSignal" not in pin, "头目标记不受测月站站墙无信号影响，只在没有底图时不标"
    assert "other.Boss ||" in body("Moonwatch/MoonwatchMap.cs", "private void Flush()"), "次要标注不能并进头目标记"


def check_surface_map_points():
    # 官方 Setup 既会重扫已登记的点，也会同步把新点发到开着的窗口。两条路径须认同一位发布者。
    path = "Moonwatch/MoonwatchMap.cs"
    owns = body(path, "public bool OwnsPoint(MonoBehaviour point)")
    gate = 'if (shownRegion != "main" || !(point is SimplePointOfInterest) || !root || point.gameObject.scene != root.gameObject.scene) return false;'
    raid = "if (raid != null && raid.Level == LevelManager.Instance && raid.Pins.OwnsPoint(point)) return true;"
    sign = "return sign && sign.Destination?.Id == MoonwatchRaidScene.SceneId && sign.transform.IsChildOf(root);"
    assert "if (sheet.noSignal || sheet.hide) return false;" in owns and gate in owns, path + " 副图、无信号及其它场景不能混入地表点"
    assert "var raid = BestiaryRuntimeModule.Current?.Raid;" in owns and raid in owns and owns.index(gate) < owns.index(raid), (
        path + " 主图须放行本趟百兽志图钉（风柱、岚眼、兽窝）")
    assert "var sign = point.GetComponentInParent<ModMapTravelSignpost>();" in owns and sign in owns and owns.index(gate) < owns.index(sign), (
        path + " 主图须认本次出击的路牌，不受是否已钉影响")
    pins = "Bestiary/Lair/BestiaryMapPins.cs"
    create = body(pins, "private int Create(")
    assert "if (pins[i].Poi == point) return true;" in body(pins, "internal bool OwnsPoint(MonoBehaviour point)"), (
        pins + " 按仍在管理的图钉实例判归属")
    assert "pins.Add(pin); if (!Apply(pin)) { pins.Remove(pin);" in create, (
        pins + " 登记前图钉须已可查询，登记失败须收回")


def check_chief_strikes():
    # 护甲生效（owner 2026-12-22）：头目亲手打到你的都吃护甲；机关、急流、窑火、塌方仍不看护甲。
    strike = body("Moonwatch/MoonwatchScenery.cs", "private static void Strike(")
    assert "BestiaryAbilityRules.Geared(fraction, MoonwatchCrewRules.GearTier, 0f)" in strike and "DamageTypes.normal" in strike \
        and "ignoreArmor" not in strike, "头目的招走固定伤害、吃护甲"
    crew = body("Moonwatch/MoonwatchCrewChief.cs", "private void Hit(")
    assert "BestiaryAbilityRules.Geared(MoonwatchCrewRules.HitFraction, MoonwatchCrewRules.GearTier, 0f)" in crew and "ignoreArmor" not in crew, \
        "合龙班的夯地吃护甲"
    resolve = body("Moonwatch/MoonwatchChiefs.cs", "private void ResolveMove(")
    assert resolve.count("Strike(playerHealth,") == 4 and resolve.count("Impact(playerHealth,") == 1, "头目亲手的四招吃护甲，只有塌方不吃"
    assert "Strike(playerHealth," in body("Moonwatch/MoonwatchGround.cs", "private void Stalk("), "扑过来那一下吃护甲"
    assert "Impact(playerHealth," not in source("Moonwatch/MoonwatchCanopy.cs"), "飞猫落地那一下吃护甲"
    visitors = json.loads((ROOT / "Assets/Data/Bestiary.json").read_text(encoding="utf-8-sig"))["visitorMap"]
    tier = next(v["tier"] for v in (visitors if isinstance(visitors,list) else [visitors]) if v["scene"] == "BossRush_Moonwatch")
    assert "internal const int GearTier = %d;" % tier in source("Moonwatch/MoonwatchCrewRules.cs"), "望月川的装备档位和百兽志一个数"


def check_crew_chiefs():
    # owner 2026-12-18：照断风游猎的板子新做望月川原创头目「合龙班」，顶替原来借来的三位断风游猎。
    tuning = source("Moonwatch/MoonwatchCombatTuning.cs")
    table = tuning.split("internal static readonly Turf[] Turfs =", 1)[1].split("};", 1)[0]
    used = re.findall(r'Chief\("(\w+)", "\w+", "(Crew_\w+)",', table)
    rules = source("Moonwatch/MoonwatchCrewRules.cs")
    made = re.findall(r'Make\("(Crew_\w+)", (\w+), "[^"]+", "[^"]+", "(\w+)", "(\w+)",\s*"(EnemyPreset_\w+)", [\d.]+f, "(\w+)", BossRushItemIds\.(\w+)\)', rules)
    assert len(made) == 3 and sorted(t for _, t in used) == sorted(m[0] for m in made), "合龙班三位各守一片地盘：" + str(used)
    assert "K1_Relay" not in table and "K2_Relay" not in table and "K3_Relay" not in table, "断风游猎留在天空岛，望月川不再借用"
    crew = tuning.split("internal static readonly Identity[] Crew =", 1)[1].split("};", 1)[0]
    by_key = body("Moonwatch/MoonwatchCombatTuning.cs", "internal static Identity ByKey(string key)")
    assert "foreach (var row in Crew) if (row.Key == key) return row;" in by_key, "图鉴按 nameKey 认得合龙班"
    faces = {n["id"] for n in json.loads((ROOT / "Assets/Data/DuckNpcs.json").read_text(encoding="utf-8-sig"))["npcs"]}
    manifest = {r["path"] for r in json.loads((ROOT / "tools/production_icon_manifest.json").read_text(encoding="utf-8"))["icons"]}
    items = source("Integration/Moonwatch/MoonwatchItems.cs")
    for token, variant, ident, face, preset, slot, item in made:
        assert 'new Identity("' in crew and '"' + ident + '"' in crew, "合龙班要有图鉴身份行：" + ident
        assert face in faces, "合龙班专属捏脸要在 DuckNpcs.json：" + face
        portrait = "Assets/ui/Codex/codex_portrait_bossrush_moonwatch_" + ident.lower() + ".png"
        # 图只在私有仓库，公开仓库的 CI（--source-only）里只核登记；本机完整模式照查文件。
        present = os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") == "1" or (ROOT / portrait).is_file()
        assert present and portrait in manifest, "新造的头目名字要配图鉴立绘并进生产图标包：" + portrait
        assert "Make(BossRushItemIds." + item + "," in items, "合龙班的专属装备要在望月川物品表里：" + item
        assert slot in ("Helmat", "Armor", "Backpack"), token
    roster = body("Moonwatch/MoonwatchRoster.cs", "private async void CreateGuard(Post p)")
    for piece in ("var crew = p.Turf != null ? MoonwatchCrewRules.Find(p.Turf.Preset) : null;",
                  "SkyIslandCombatBalance.Find(crew.Boss.VanillaPresetId)",
                  "MoonwatchCrewChief.TryApply(actor, crew, new SkyIslandBossContext"):
        assert piece in roster, "合龙班走自己的档案装配：" + piece
    chief = source("Moonwatch/MoonwatchCrewChief.cs")
    for on, off in (("health.OnDeadEvent.AddListener(OnDead);", "health.OnDeadEvent.RemoveListener(OnDead);"),
                    ("health.OnHurtEvent.AddListener(OnHurt);", "health.OnHurtEvent.RemoveListener(OnHurt);")):
        assert on in chief and off in body("Moonwatch/MoonwatchCrewChief.cs", "private void OnDestroy()"), "事件订阅要成对退订：" + on
    ram = body("Moonwatch/MoonwatchCrewChief.cs", "private IEnumerator RamRoutine(CharacterMainControl player)")
    assert ram.index("if (!drawn)") < ram.index("Slam(origin, 1.6f);"), "没画出预警圈就不砸"
    assert "if (!wave.Line.enabled)" in body("Moonwatch/MoonwatchCrewChief.cs", "private void StartWave("), "画不出的波不放"
    assert "ResumeAi();" in body("Moonwatch/MoonwatchCrewChief.cs", "private void EndMove(bool completed)"), "出完招要还给官方 AI"
    # 出招停手走共用的 BossAIController（2026-12-18 起它会暂停官方行为树 GraphOwner，并按角色计数，见 BossAIPauseGraphGuard），
    # 不再自己另外暂停一遍；被望月川道具震晕时叠一层，最后一个松手才真放开。
    pause_body = body("Moonwatch/MoonwatchCrewChief.cs", "private void PauseAi()")
    resume_body = body("Moonwatch/MoonwatchCrewChief.cs", "private void ResumeAi()")
    assert "aiControl.Pause();" in pause_body and "PauseBehaviour" not in pause_body, "出招要经 BossAIController 停手（它会暂停官方行为树），别自己再暂停一遍"
    assert "aiControl.Resume(" in resume_body and "StartBehaviour" not in resume_body, "收招要经 BossAIController 放开，别自己提前把行为树放出来"
    assert "aiControl.Cleanup();" in body("Moonwatch/MoonwatchCrewChief.cs", "private void OnDestroy()"), "销毁时松开停手、退订官方图事件"
    catalog = source("Integration/Codex/CodexBossCatalog.cs")
    assert "AddMoonwatchRows(MoonwatchCombatTuning.Crew, byKey, ordered);" in catalog, "合龙班击倒前就有图鉴锁定卡"


def main():
    check_scene_lookups()
    check_fair_transaction()
    check_gallery_collision()
    check_stacked_floors()
    check_belt_progress()
    check_walk_in_stairs()
    check_flood_interrupt()
    check_gantry_drop()
    check_bridge_cut()
    check_seventh_round()
    check_roof_passages()
    check_surge_ashore()
    check_turf_bosses()
    check_surface_map_points()
    check_crew_chiefs()
    check_chief_strikes()
    check_interact_reach()
    scene = "Moonwatch/MoonwatchRaidScene.cs"
    assert "private const bool Released = true;" in source(scene), "正式入口须已放行（2026-12-15 owner 认可）"
    assert body(scene, "internal static bool Enabled") == (
        "#if BOSSRUSH_DEV get { return true; } #else get { return Released; } #endif"
    ), "Dev 和正式入口分支"
    register = body("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs", "internal static void Register(")
    assert register.count("new MoonwatchRuntimeModule()") == 1
    assert "if (MoonwatchRaidScene.Enabled) host.Register(new MoonwatchRuntimeModule());" in register
    layers = re.findall(r'"([^"]+)"', body(scene, "private static readonly string[] ReviewedLayers ="))
    assert sorted(layers) == sorted(GRID), "MoonwatchRaidScene.cs 开放图层与 5.6 不一致"
    assert body(scene, "internal static bool OpenLayer(") == (
        "return Enabled && Array.IndexOf(ReviewedLayers, layer) >= 0;"
    ), "MoonwatchRaidScene.cs 图层须受入口和审定清单约束"
    book = "Integration/WikiContentManager.cs"
    catalog = body(book, "private void ParseCatalog(")
    gate = ('if (!MoonwatchRaidScene.Enabled && '
            'entryId.StartsWith("map__moonwatch", StringComparison.Ordinal)) continue;')
    writes = ("entriesByCategory[categoryId].Add(entry);", "entriesById[entryId] = entry;")
    assert gate in catalog and all(write in catalog and catalog.index(gate) < catalog.index(write) for write in writes), (
        book + " 正式版须在登记前按 Ordinal 前缀隐藏望月川总览和子页")
    assert ('if (entryId == "system__achievements_list" && !MoonwatchRaidScene.Enabled) content = PublishedAchievements(content);'
            in body(book, "public string LoadEntryContent(")), "正式版成就大全不能列出未开放的九项"
    published = body(book, "private static string PublishedAchievements(")
    assert "BossRushAchievementManager.GetStats().total" in published and (
        "BossRushAchievementManager.GetTotalRewardCash()" in published), "成就统计跟随已注册的清单"
    for lang, title in (("zh", "望月川"), ("en", "Moonwatch Vale")):
        text = (ROOT / "WikiContent" / lang / "system__achievements_list.md").read_text(encoding="utf-8-sig")
        assert title in published and text.splitlines().count("### " + title) == 1, lang + " 成就章节标题"
    transit = "Moonwatch/MoonwatchTransit.cs"
    assert ("if (!MoonwatchRaidScene.OpenLayer(from) || !MoonwatchRaidScene.OpenLayer(to)) continue;"
            in body(transit, "private void BindLinks()")), "换层交互须核对两端图层"
    assert ("if (!MoonwatchRaidScene.OpenLayer(to) || hoistBlock || riding || !player.movementControl) return;"
            in body(transit, "private void SwitchRegion(")), "切层前须核对目的层"
    assert ("if (!MoonwatchRaidScene.OpenLayer(dest)) continue;"
            in body("Moonwatch/MoonwatchMap.cs", "private void CollectPoints()")), "地图指引须核对目的层"
    # 第六轮 M 图标注重叠：先收集再合并，次要标注走官方 ScaleFactor 缩小，12 m 内并进出口或次要标注。
    rebuild = body("Moonwatch/MoonwatchMap.cs", "private void RebuildPoints()")
    assert rebuild.index("CollectPoints();") < rebuild.index("Flush();"), "地图标注须先收集再合并生成"
    flush = body("Moonwatch/MoonwatchMap.cs", "private void Flush()")
    for piece in ("near.Scale != Secondary", "other.Scale != Secondary && other.Icon == null",
                  "dx * dx + dz * dz < best", "poi.ScaleFactor = spec.Scale;"):
        assert piece in flush, "地图标注合并缺少 " + piece
    assert "MergeRadius = 12f" in source("Moonwatch/MoonwatchMap.cs"), "标注合并半径"
    assert "null, Secondary);" in body("Moonwatch/MoonwatchMap.cs", "private void Place("), "机关标注须用次要缩放"
    nav = "Moonwatch/MoonwatchNavigation.cs"
    code = source(nav)
    dev = re.search(r"^#if BOSSRUSH_DEV\s+(.*?)^#else\s+(.*?)^#endif", code, re.M | re.S)
    assert dev, "摘要保留 Dev / 正式两支"
    for name, sha in REVIEWED.items():
        line = 'string Reviewed%s = "%s";' % (name, sha)
        assert code.count(sha) == 2 and line in dev[1] and line in dev[2], name + " Dev 与正式两支须同为审定值"
        assert "string Reviewed%s = null;" % name not in code, name + " 正式不得关闭"
    grid = body(nav, "internal void ReadGrid(")
    for layer, (width, height) in GRID.items():
        assert f'case "{layer}": GridWidth = {width}; GridHeight = {height}; break;' in grid, (
            nav + " 落点格尺寸 " + layer)
    assert 'Size != (Id == "main" ? 30000 : 15000)' in grid, nav + " 格宽"
    assert 'hash.ComputeHash(bytes)' in body(nav, "private static byte[] ReadBytes("), nav + " 校验引用原始字节"
    data = body(nav, "internal void ReadData(")
    for expected in (
        'if (found != hasPrint || found != (world.Find("States") != null))',
        'print = MoonwatchFieldRules.PackPrint(ReadBytes(director, "print", ReviewedPrint));',
        'States = new MoonwatchStateTable(Read(director, "states", ReviewedStates));',
        'Mechanisms = Read(director, "mechanisms", found ? ReviewedMechanisms :',
        'var nav = Read(director, "navigation", found ? ReviewedNavigation :',
        'if (found) layer.ReadGrid(director);',
        'if (triangles != 267601 || blocks != StateTileCount || layers.Count != 20 || Hops.Count != 85 || conditions.Open.Length != 100)',
        'if (!MoonwatchRaidScene.OpenLayer(l.Id) || !graphs.Add(l.Id) || l.Tiles.Count == 0)',
        'conditions.Verify();',
        'LandingCell(hop);',
    ):
        assert expected in data, nav + " 缺少 " + expected
    assert "private BitArray print;" in code, nav + " 留印格须以位数组驻留"
    assert ("return print == null ? MoonwatchFieldRules.Dusty(at.x, at.z) : MoonwatchFieldRules.LeavesPrint(print, at.x, at.z);"
            in body(nav, "internal bool LeavesPrint(")), nav + " 留印查询须使用压缩格，旧包才走地形回退"
    assert "internal const int StateTileCount = 689;" in code, nav + " 现场导航块数"
    assert 'if (root.transform.Find("States")) profile.NavigationTiles = MoonwatchNavigation.StateTileCount;' in body(
        "Moonwatch/MoonwatchSession.cs", "private void OnSceneLoaded("), "激活场景前须使用现场导航块数"
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8-sig")
    for name in ("moonwatch_raid", "moonwatch_entry"):
        copy = ('copy /Y "Assets\\arenas\\%s" "%%GAME_PATH%%\\Duckov_Data\\Mods\\%%MOD_NAME%%\\Assets\\arenas\\%s" >nul 2>nul'
                % (name, name))
        assert bat.count(copy) == 1, "compile_official.bat 须部署 " + name
    assert bat.count("for %%F in (moonwatch_fx moonwatch_anim moonwatch_fade moonwatch_surface moonwatch_greens.bytes) do (") == 1 and bat.count(
        'copy /Y "Assets\\Moonwatch\\%%F" "%GAME_PATH%\\Duckov_Data\\Mods\\%MOD_NAME%\\Assets\\Moonwatch\\%%F" >nul') == 1, (
        "compile_official.bat 须部署望月川特效与动作包")
    manifest = json.loads((ROOT / "tools/resource_release_manifest.json").read_text(encoding="utf-8-sig"))
    for bundle in ("Assets/arenas/moonwatch_raid", "Assets/arenas/moonwatch_entry",
                   "Assets/Moonwatch/moonwatch_fx", "Assets/Moonwatch/moonwatch_anim", "Assets/arenas/bossrush_curtains"):
        assert manifest["bundles"].count(bundle) == 1, "tools/resource_release_manifest.json 须登记 " + bundle
    print("MoonwatchRaidGuard: PASS (5.6 released, 20 layers including observatory, four Moonwatch bundles deployed)")


if __name__ == "__main__":
    main()
