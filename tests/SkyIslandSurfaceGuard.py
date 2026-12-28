"""天空岛观感（2026-12-24）：撤旧换新、小件架、官方地图换图、装配与清理顺序、部署登记。

岛上看得见的（地面、房屋物件、草木、水、云海、运行时小件）都从 skyisland_surface 里来，岛体包原来的可见件进岛时全部拆掉。这里钉住会悄悄坏掉的地方：
  1. 包只经 ResourceBundleLoader 读；缺包、缺图、着色器不可用、旧件多一件少一件都当场抛（owner 2026-09-10 否决降级），不碰岛体原有的碰撞；
     旧件只拆网格和渲染两个部件，拆完放内存；采样比新旧用的开关只在 Dev 构建里有；
  2. 装配在 root.SetActive(true) 之前，旧件与新件不会有一帧同时露面；亭室的新瓦挂进旧屋顶那一组，进亭一起收起；
     离岛先换回地图、再卸包、最后收光照；
  3. 小件清单与架上一致：代码里按名字取的每一件都登记过，登记的每一件都有人用，造形脚本也都出；
  4. 归航阵的半径就是撤离判定半径：圈画多大，站进去就算多大；
  5. 官方地图同名换图、世界边长照图反推、不设 combinedSprite（官方一见到它就把分区图层全藏掉）；
     本机有成图时核对 13 张齐全、是按当前地面拍的、四周只放宽不缩、边长是 2 的幂（别的边长带着各级小图压不成 BC7，十二张就要占八十兆）；
  6. 编译清单、部署并核对、发布清单都登记；本机有着色器源时核对全局量名字与 pass 清单；
  7. 官方视野遮罩：云海在遮罩之外就压成一片黑，进岛把遮罩收到镜头看得见的地面为止，离岛照原样还回去；
     岛上的远雾单独一份配置，压过官方关卡底雾、让着受击和头目光环；
  8. 本机有素材时：写出来的每一张网格都有打包脚本去装（漏装的件在游戏里就是一个洞）；网格只画不读，包里不留 CPU 副本；
  9. 新立的硬件（两座农舍补的墙、筒车的轮架）自带碰撞盒，进岛归到墙层；盒子都落在导航网本来就绕开的地方，AI 不会往墙上撞；
  10. 切图过场的登云码头小景单独一包：部署、发布清单都登记；过场里没有会话替它写全局量，每帧那几个在过场变体里都得是定数；
  11. 二十八件生活摆件整件重做：每件都有网格、三座风车菜圃的风叶单独成件、会转、名字与清单一致；
  12. 货箱、街灯、石碑、钟架这二十六种小物件，连同石灯笼、石凳、店招这些生成器拼的方盒子，整件重做：撤掉的每一种都有新件顶上，
     每盏夜灯都落在一盏新灯里，悬根林风标的风杯校准以后才转；
  13. 阴雨天压的是日光强度，日光色一点不动（判昼夜、路灯亮灭都按它算）；湿地面、雨圈由会话把光照那边算好的数递给着色器；
     自己造的太阳挂着官方那套柔影，离岛连配置副本一起销毁；
  14. 旗、幡、晾着的布随风摆：看得见的那一遍和投影那一遍走同一个摆法，影子才跟得上布；
  15. 镜水寺两座亭室正上方只许有挂在旧屋顶那组里的新瓦：别的件不会跟着收起，进亭以后会浮在头顶；
  16. 码头的大货箱、市集的货台长椅木桶也算重做的小物件，同一条规矩：旧的那几件木作不再重画，新件一件不少；
  17. 桥边崖边的白鸥真的在飞：整群绕圈、隔一阵扇翅膀，旧场景钉死在高空的那几只连影子一起撤掉；
  18. 旧网格一件不许悄悄留着，不看名字看料（leftover.py，打包前后各跑一遍）：岛体包里每个会画的部件都要被认领，混在一张里的每样零件都有新件顶上，
     新网格逐三角和旧网格比外形，裁一刀、换个名字存回去也算旧的；清点过以后网格又动过，就得重新清点；
  19. 换皮不许对错号、不许和碰撞脱节：照表换料的每块旧壳，高、长、宽都要和表里那一件对上（拿五级台阶冒充缆桩必须报错）；
     碰撞沿用旧件，新件比它缩进去或伸出来半米以上就要写明理由；不到膝盖高的石头另算一遍，人会踩进去的补碰撞盒（oddments.LOOSE、小水轮的围石）。
     都在打包前的清点里过，结果记在 leftover.json；
  20. 上一条按材质和名字放过了一批，再走一条路：照人的胶囊从寻路网漫水，人站得到的地方身子不许陷进看得见的东西里（sink.py）。
     树根梢、散石、麻袋配贴合的矮盒子；菌子是软的，人踩过去伞盖陷下去（SkySolid 的 Place）；
 21. 脚下另加、另改的盒子（steps.py）：三处门阶压着斜板，每一级都盖住、坡脚扎进地里；麻袋围成一墩、旁边不留矮盒子，几只垫脚的矮盒子抬高过，
     人踩着石座翻不上去；蛙鸣池池沿的斜角补直，免得人迈进池子出不来。sink.py fit 会重配矮盒子，跑完没接着跑 steps.py 就红。
 22. 鸣风栈道、悬根林、青穗梯田空地上的半身掩体（footholds.py）：登记几处就有几处，盒子高过一米一、不压寻路网，一处一处登记成半掩体，玩家贴着能越过去开枪；
     码头屋侧面、瞭台背后的台阶人走得上去：斜面盖住每一级、不陡于 43 度，瞭台那段石阶自己也挡人；瞭台两边的扶手垫高，人踩不上去
     （顺着扶手能爬过栏杆掉进瞭台里，里头出不来）；亭子正中央算屋里，下雨不积水。
反向验证：在内存里改坏每一条，都必须转红。
"""
import ast
import functools
import hashlib
import json
import math
import os
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tools/sky_island_surface")]
SKY = ROOT / "ArtSource/SkyIsland"
ART = SKY / "surface"
FILES = {
    "surface": "SkyIsland/SkyIslandSurface.cs", "part": "SkyIsland/SkyIslandSessionSurface.cs", "session": "SkyIsland/SkyIslandSession.cs",
    "props": "SkyIsland/SkyIslandPointProps.cs", "gates": "SkyIsland/SkyIslandGates.cs", "ring": "SkyIsland/SkyIslandGroundRing.cs",
    "fog": "SkyIsland/SkyIslandMapFog.cs", "light": "SkyIsland/SkyIslandLighting.cs", "kit": "tools/sky_island_surface/kit.py", "bat": "compile_official.bat",
    "hearth": "SkyIsland/SkyIslandHearthFx.cs", "rigs": "SkyIsland/SkyIslandBossRigs.cs", "decoy": "SkyIsland/SkyIslandBossProps.cs", "ambience": "SkyIsland/SkyIslandAmbience.cs",
    "crate": "SkyIsland/SkyIslandLootCrateLook.cs", "loot": "tools/sky_island_surface/loot.py", "themes": "tools/sky_island_surface/themes.py",
    "odd": "tools/sky_island_surface/oddments.py", "yard": "tools/sky_island_surface/yard.py", "footholds": "tools/sky_island_surface/footholds.py", "restock": "tools/sky_island_surface/restock.py", "ground": "tools/sky_island_surface/ground.py", "carpentry": "tools/sky_island_surface/carpentry.py",
    "sweep": "tools/sky_island_surface/leftover.py", "touch": "tools/sky_island_surface/solid.py", "sink": "tools/sky_island_surface/sink.py", "steps": "tools/sky_island_surface/steps.py", "geo": "tools/sky_island_surface/geo.py", "match": "tools/sky_island_surface/bodies.py",
    "warekit": "tools/sky_island_surface/warekit.py", "landmarks": "tools/sky_island_surface/landmarks.py",
    "manifest": "tools/resource_release_manifest.json", "catalog": "Utilities/Curtains/BossRushCurtainCatalog.cs", "half": "Utilities/RaidHalfCover.cs",
}
# 这些作者原件不进公开仓库。
LOCAL = {
    "blocks": ART / "out/blocks.json",
    "land": ART / "SkyLand.shader",
    "solid": ART / "SkySolid.shader",
    "cloud": ART / "SkyCloud.shader",
    "bundle": ART / "SkyIslandSurfaceBundle.cs.txt",
    "runner": ART / "run_surface.py",
}


ODDMENTS = 13


def load():
    code = {}
    for key, path in FILES.items():
        text = (ROOT / path).read_text(encoding="utf-8-sig", errors="ignore").replace("\r\n", "\n")
        code[key] = clean_source(text) if path.endswith(".cs") else text
    for key, path in LOCAL.items():
        code[key] = path.read_text(encoding="utf-8") if path.exists() else None
        assert code[key] is None or code[key].strip(), "%s 为空" % path.relative_to(ROOT)
    return code


@functools.lru_cache(None)
def layout():
    return json.loads((SKY / "layout.json").read_text(encoding="utf-8"))


def body(code, key, signature):
    found = method_body(code[key], signature)
    assert found, "%s 缺少 %s" % (FILES[key], signature)
    return compact(found)


def check_owner(code):
    text = code["surface"]
    for banned in ("FindObjectsOfType", "MonoBehaviour", "LoadImage", "ReadAllBytes", "AssetBundle.LoadFrom", "Shader.Find", "void Update("):
        assert banned not in text, FILES["surface"] + " 只换观感，资源只从包里取：" + banned
    covers = method_body(text, "private int RegisterCovers()")
    assert covers and set(re.findall(r"\w*Collider\w*", covers)) == {"BoxCollider"} and re.findall(r"(\w+)\.GetComponent\w*<", covers) == ["world"], FILES["surface"] + " 登记半掩体只认观感包自己带的碰撞盒"
    assert re.findall(r"\w*Collider\w*", text.replace(covers, "")) == ["Collider", "Collider"] and "foreach (Collider solidBox in world.GetComponentsInChildren<Collider>(true)) solidBox.gameObject.layer = wallLayer;" in text, \
        FILES["surface"] + " 只给包里自带的碰撞盒设墙层，岛体原有的碰撞一件不动"
    tick = body(code, "surface", "internal void Tick(Vector3 hero, Camera camera, bool beacon, Vector4 rain)")
    assert "wheel.localRotation = Quaternion.AngleAxis(" in tick, "筒车要转"
    assert "millWheel.localRotation = millRest * Quaternion.AngleAxis(" in tick, "磨坊的小水轮要转，而且要在摆好的朝向上转"
    assert "if (vanes[i].isVisible) vanes[i].transform.localRotation = vaneRest[i] * Quaternion.AngleAxis(" in tick, "菜圃的小风车要转，看不见的不算"
    assert not re.search(r"\.materials\b|\.material\b", text), FILES["surface"] + " 不得取实例材质"
    assert 'internal const string BundleFile = "skyisland_surface";' in text, "包名"
    ctor = body(code, "surface", "internal SkyIslandSurface(GameObject root)")
    for piece in ("if (!File.Exists(file)) throw new InvalidOperationException(", "if (!bundle) throw new InvalidOperationException(",
                  "bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);"):
        assert piece in ctor, FILES["surface"] + " 缺包须当场抛：" + piece
    dress = body(code, "surface", "internal IEnumerator Dress(int groundLayer, int wallLayer)")
    for piece in ("if (!shader.isSupported) throw new InvalidOperationException(", 'Need(renderer.sharedMaterial, renderer.name + " 的材质").shader', "SkyIslandKit.Check(world.transform);",
                  "if (chart) Charts[chart.name] = chart;", "HangRoomRoofs();"):
        assert piece in dress, FILES["surface"] + " 装配须核对：" + piece
    assert 0 < dress.find('Retire(Need(take("TextAsset/retired")') < dress.find("AsyncOperation sweep = Resources.UnloadUnusedAssets(); while (!sweep.isDone) yield return null;"), "旧件拆完要趁幕布没拉开放掉内存"
    hang = body(code, "surface", "private void HangRoomRoofs()")
    assert '"/BLD_pavilion" + i + "_Roof"' in hang and '"F/roof_F_Pavilion" + i' in hang and "tiles.SetParent(room, true);" in hang, "亭室的新瓦须挂进旧屋顶那一组，进亭才会一起收起"
    retire = body(code, "surface", "private void Retire(string list)")
    for piece, why in (("if (!renderer.name.StartsWith(OldPrefix, StringComparison.Ordinal)) continue;", "只拆岛体包原来的可见件，别的组件挂出来的渲染件不动"),
                       ("if (!int.TryParse(lines[0].Trim(), out total)) throw", "撤旧清单没有件数就是旧包，须抛"),
                       ("if (strays.Count > 0 || retired.Count != total) throw", "旧件多一件少一件都是两份包对不上，须抛"),
                       ("UnityEngine.Object.Destroy(renderer.GetComponent<MeshFilter>()); UnityEngine.Object.Destroy(renderer);", "旧件要真正拆掉，光停画网格和贴图还占着三百多兆"),
                       ("bool keep = false; #if BOSSRUSH_DEV keep = KeepOldForCompare; #endif", "留旧件对比只在 Dev 构建里有")):
        assert piece in retire, FILES["surface"] + " " + why
    assert not re.search(r"Destroy\(renderer\.(gameObject|transform)", text), "旧物件底下挂着碰撞，只许拆网格和渲染两个部件"
    assert "KeepOldForCompare" not in re.sub(r"#if BOSSRUSH_DEV\n.*?#endif", "", text, flags=re.S), "留旧件对比的开关不许进正式构建"
    dispose = body(code, "surface", "public void Dispose()")
    spots = [dispose.find(piece) for piece in ("renderer.forceRenderingOff = false;", "bundle.Unload(true);")]
    assert min(spots) >= 0 and spots == sorted(spots), FILES["surface"] + " 离岛先还原再卸包：%s" % spots


def check_weather(code):
    tick, apply_, dispose = (body(code, "light", name) for name in ("internal void Tick()", "internal void Apply(GameObject root)", "public void Dispose()"))
    assert "intensity *= Mathf.Lerp(1f, GloomSun, gloom);" in tick and "ownSun.shadowStrength = Mathf.Lerp(1f, GloomShade, gloom);" in tick, "阴雨天压日光、影子发虚"
    assert not re.search(r"\bsun (\*=|= (?!Color\.Lerp\(first))", tick), "阴雨天不许动日光色：判昼夜、路灯亮灭都按它算"
    assert tick.index("TickWeather();") < tick.index("intensity *="), "先看天气再算光"
    spot = [apply_.find(piece) for piece in ("sunObject.SetActive(false);", "shadowProfile = RaidOfficialLighting.AddOfficialShadows(sunObject);", "sunObject.SetActive(true);")]
    assert -1 not in spot and spot == sorted(spot), "太阳要挂官方那套柔影：先停用、配好、再启用"
    assert "Destroy(shadowProfile);" in dispose, "离岛销毁柔影配置的副本"
    look = body(code, "surface", "private void WriteLook(Vector3 hero, bool alive, Vector4 rain)")
    assert "Shader.SetGlobalVector(Rain, rain);" in look and "WriteLook(hero, true, rain);" in body(code, "surface", "internal void Tick(Vector3 hero, Camera camera, bool beacon, Vector4 rain)"), "雨要每帧递给着色器"
    assert "lighting == null ? Vector4.zero : lighting.Rain);" in body(code, "part", "private void TickSurface()"), "观感层的雨取自光照"
    for key in ("land", "solid"):
        if code[key] is not None:
            assert "SkyRain(o, p, " in code[key], LOCAL[key].name + " 下雨不湿"


def check_reach(code):
    """影子距离收到镜头看得见的范围：官方镜头臂长 45、俯角 55、视角 23.5，16:9 的画面上角离镜头最远。"""
    found = re.search(r"ShadowReach = ([\d.]+)f, ShadowFade = ([\d.]+)f;", code["light"])
    assert found, "影子距离与淡出须写成常量"
    reach, fade = float(found.group(1)), float(found.group(2))
    up = math.tan(math.radians(23.5 / 2))
    far = 45 * math.sin(math.radians(55)) / (math.sin(math.radians(55)) - up * math.cos(math.radians(55))) * math.sqrt(1 + up * up * (1 + (16 / 9) ** 2))
    assert reach * (1 - fade) > far + 3, "影子在画面上角就开始淡：画面最远 %.1f 米，影子从 %.1f 米起淡" % (far, reach * (1 - fade))
    assert reach <= 70, "影子距离没有比官方最低一档更短，等于没收"
    tick, trim, back, dispose = (body(code, "light", name) for name in ("internal void Tick()", "private void TrimShadows()", "private void RestoreShadows()", "public void Dispose()"))
    assert 0 < tick.find("!= ownerId) return;") < tick.find("TrimShadows();") < tick.find("ResolveTimeBlend("), "只在岛上的光照当家时收影子距离，官方改回去也要跟着收"
    assert "current == null || current.shadowDistance <= ShadowReach) return;" in trim, "画质里关了影子时是 0，不能给它打开"
    assert "RaidOfficialLighting.FollowOfficialShadows(shadowProfile);" in trim, "半路改阴影画质，柔影的副本要跟着改"
    assert "pipeline.shadowDistance == ShadowReach) pipeline.shadowDistance = previousReach;" in back and "pipeline.cascadeBorder = previousFade;" in back, "管线资产是全局的，距离和淡出都要还"
    assert 0 < dispose.find("RestoreShadows();") < dispose.find("bool sameScene"), "离岛先把影子距离还给别的图，和当前场景无关"


def check_order(code):
    session = code["session"]
    dress, active = session.find("DressSurface(groundLayer, wallLayer)"), session.find("root.SetActive(true);")
    assert 0 < dress < active, "观感须在 root.SetActive(true) 之前装完"
    part = body(code, "part", "private IEnumerator DressSurface(int groundLayer, int wallLayer)")
    assert "while (work.MoveNext()) yield return work.Current;" in part, "分帧装配须透传 Current"
    assert part.find("surface.Dress(groundLayer, wallLayer)") < part.find("mapFog.Repaint(surface.Charts);"), "包读完才有地图可换"
    clean = body(code, "session", "private void Cleanup(string reason)")
    spots = [clean.find(piece) for piece in ("mapFog.Dispose()", 'Safe("surface", DisposeSurface);', 'Safe("lighting"', 'Safe("materials"')]
    assert min(spots) >= 0 and spots == sorted(spots), "清理顺序：地图 → 观感 → 光照 → 材质转换 %s" % spots


def check_kit(code):
    listing = re.search(r"Pieces =\s*\{(.*?)\};", code["props"], re.S)
    pieces = re.findall(r'"([a-z_0-9]+)"', listing.group(1)) if listing else []
    assert len(pieces) == len(set(pieces)) >= 20, "小件清单 %d 件" % len(pieces)
    used = set()
    for key in ("props", "gates", "ring", "hearth", "rigs", "decoy", "ambience"):
        used |= set(re.findall(r'\.(?:Take|Paint)\("([a-z_0-9]+)"', code[key]))
    looks = re.search(r"Looks = \{([^}]*)\}", code["crate"])
    used |= set(re.findall(r'"([a-z_]+)"', looks.group(1))) if looks and "kit.Take(Looks[(int)tier]," in code["crate"] else set()
    used |= set(re.findall(r'AddPointBoard\([^;]*?"([a-z_]+)"\);', code["gates"]))
    assert '"gate_" + Mathf.RoundToInt(width)' in code["gates"], "木栅按门宽取件"
    used |= {name for name in pieces if re.fullmatch(r"gate_\d", name)}
    used.discard("gate_")
    assert used == set(pieces), "登记与取用对不上：没登记 %s，没人用 %s" % (sorted(used - set(pieces)), sorted(set(pieces) - used))
    made = set(re.findall(r'Kit\("([a-z_0-9]+)"\)', code["kit"]))
    # 牌面与木栅在循环里起名：把循环里写的名字和宽度也算上
    made |= set(re.findall(r'\("([a-z_]+_board)"', code["kit"]))
    wides = re.search(r"for wide\b[^\n]* in \(?([^:\n]*)", code["kit"])
    made |= {"gate_" + w for w in re.findall(r"\b([789])\b", wides.group(1))} if wides else set()
    if '"kit_homing__homing"' in code["kit"]:                 # 归航阵只有一片平面网格，直接写文件
        made.add("homing")
    samples = re.search(r'for name in \(([^)]*)\):\n\s*print\(name, geo\.save\("kit_%s__%s"', code["kit"])
    made |= set(re.findall(r'"([a-z]+)"', samples.group(1))) if samples else set()       # 只带材质的样板片
    models = re.search(r"^MODELS = dict\(([^)]*)\)", code["loot"], re.M)
    made |= {"loot_" + name for name in re.findall(r"(\w+)=", models.group(1))} if models else set()                # 三种搜刮箱
    lost = set(pieces) - made
    shelf = ART / "out/mesh"
    if shelf.is_dir():
        made = {p.name[4:].split("__")[0] for p in shelf.glob("kit_*__*.bytes")}
        lost = set(pieces) ^ made
    assert not lost, "造形脚本与清单对不上：%s" % sorted(lost)
    assert "Resources" not in code["props"] and "CreatePrimitive" not in code["props"] + code["gates"], "小件不拿基本体拼"
    return len(pieces)


def check_ring(code):
    model = re.search(r"ModelRadius = ([0-9.]+)f;", code["ring"])
    real = re.search(r"ExtractionRadius = ([0-9.]+)f?;", code["session"])
    assert model and real and float(model.group(1)) == float(real.group(1)), "归航阵画多大就得按多大判：%s / %s" % (model and model.group(1), real and real.group(1))


def check_chart(code):
    repaint = body(code, "fog", "internal void Repaint(Dictionary<string, Sprite> charts)")
    for piece in ("throw new InvalidOperationException(", "entry.imageWorldSize = chart.rect.width / chart.pixelsPerUnit;",
                  "repainted.Add(new Before { Entry = entry, Sprite = entry.sprite, Size = entry.imageWorldSize });", "if (repainted.Count != charts.Count) throw"):
        assert piece in repaint, FILES["fog"] + " 换图：" + piece
    assert repaint.index("repainted.Add(") < repaint.index("entry.sprite = chart;"), "换之前先记下原图"
    assert "combinedSprite =" not in code["fog"], "设了 combinedSprite，官方会把分区图层全藏掉"
    dispose = body(code, "fog", "public void Dispose()")
    for piece in ("before.Entry.sprite = before.Sprite;", "before.Entry.imageWorldSize = before.Size;"):
        assert piece in dispose, "离岛先把原图换回去：" + piece
    if code["bundle"] is not None:
        assert "if (width != height || !Mathf.IsPowerOfTwo(width)) throw" in compact(code["bundle"]) and "sprite.texture.format != TextureFormat.BC7" in code["bundle"], "打包时要核对地图真的压成了 BC7"
    record = ART / "out/map/map.json"
    if not record.exists():
        return "map SKIP (local-only)"
    from build_sky_island_minimap import geometry_digest
    made = json.loads(record.read_text(encoding="utf-8"))
    assert made["geometrySha256"] == geometry_digest(layout()), "地图是按另一版地面拍的：重跑 run_surface.py --chart 与 chart.py"
    old = json.loads((ROOT / "ArtSource/SkyIsland/Validation/sky_island_minimap.json").read_text(encoding="utf-8"))
    want = {"sky_island_minimap": old["imageWorldSize"]}
    want.update({row["texture"][:-4]: row["imageWorldSize"] for row in old["regionLayers"]})
    rows = {row["name"]: row["metres"] for row in made["rows"]}
    assert set(rows) == set(want), "地图张数对不上：%s" % sorted(set(rows) ^ set(want))
    for name, metres in rows.items():
        assert metres >= want[name], "%s 只盖 %.1f 米，比场景包里的分区还小" % (name, metres)
        head = (ART / "out/map" / (name + ".png")).read_bytes()[:24]
        width, height = int.from_bytes(head[16:20], "big"), int.from_bytes(head[20:24], "big")
        assert width == height and width & (width - 1) == 0, "%s 的边长须是 2 的幂，不然压不成 BC7：%d×%d" % (name, width, height)
    return "map 13"


def check_ship(code):
    for name in ("SkyIslandSurface", "SkyIslandGrass", "SkyIslandSessionSurface"):
        assert len(re.findall(r"^echo\(SkyIsland\\%s\.cs\s*$" % name, code["bat"], re.M)) == 1, "compile_official.bat 须登记 " + name
    copy = re.search(r'copy /Y "Assets\\SkyIsland\\skyisland_surface"[^\n]*\n\s*fc /b "Assets\\SkyIsland\\skyisland_surface"[^\n]*\n\s*if errorlevel 1 \(\n[^\n]*\n\s*set "BUILD_EXIT_CODE=1"', code["bat"])
    assert copy, "compile_official.bat 须部署 skyisland_surface 并逐字节核对"
    assert json.loads(code["manifest"])["bundles"].count("Assets/SkyIsland/skyisland_surface") == 1, "发布清单须登记 skyisland_surface"


def check_shader(code):
    common = ART / "SkyCommon.hlsl"
    if not common.exists():
        return "shader SKIP (local-only)"
    shared = "\n".join(p.read_text(encoding="utf-8") for p in sorted(ART.glob("*.hlsl")) + sorted(ART.glob("*.shader")))
    for name in set(re.findall(r'PropertyToID\("(_Sky[A-Za-z]+)"\)', code["surface"])):
        assert re.search(r"\b%s\b" % name, shared), "着色器里没有全局量 " + name
    want = json.loads((ART / "shaders.json").read_text(encoding="utf-8"))
    declared = {}
    for path in ART.glob("*.shader"):
        text = path.read_text(encoding="utf-8")
        for name in re.findall(r'^\s*Shader "([^"]+)"', text, re.M):
            declared[name] = re.findall(r'\bName "([^"]+)"', text)
    assert set(declared) == set(want), "着色器与登记对不上：%s" % sorted(set(declared) ^ set(want))
    for name, passes in want.items():
        assert declared[name] == passes, "%s 的 pass 与登记不符" % name
    return "shaders %d" % len(want)


def check_veil(code):
    lift = body(code, "surface", "private void LiftVeil(Camera camera, float height, float down)")
    for piece in ("veilBefore = veilReach = veil.MaxFogDistance;", "float reach = Mathf.Min(corner, veilBefore);", "veil.UpdateAllMaterialProperties();"):
        assert piece in lift, FILES["surface"] + " 视野遮罩：" + piece
    dispose = body(code, "surface", "public void Dispose()")
    assert "veil.MaxFogDistance = veilBefore;" in dispose, "离岛把视野遮罩的距离还回去"
    level = re.search(r"HazePriority = ([0-9.]+)f;", code["light"])
    assert level and 4 < float(level.group(1)) < 10, "岛上远雾的优先级要在官方底雾（0–4）之上、受击（10）与头目光环（99）之下"
    apply_ = body(code, "light", "internal void Apply(GameObject root)")
    assert "haze.priority = HazePriority;" in apply_ and "fog = hazeProfile.Add<SunFogTD>(false);" in apply_, "远雾要在自己那份低优先级配置里，混进主配置会盖掉受击和光环的雾"
    weather, fog = body(code, "light", "private void TickWeather()"), body(code, "light", "private void DressFog()")
    assert "clear = Mathf.MoveTowards(clear, ClearSky() ? 1f : 0f, pace / GloomSeconds);" in weather and "tintVolume.weight = clear;" in fog and "overrideState" not in fog, "转雨转晴时雾色要几秒里让过去，开关一翻，雾一帧就跳出来"
    tick = body(code, "light", "internal void Tick()")
    assert 0 <= tick.find("TickWeather();") < tick.find("DressFog();"), "雾的过渡要每帧推进，排在天气之后"
    assert "fogTint.fogColor.Override(haze);" in tick and not re.search(r"(?<!\w)fog\.fogColor", tick), "岛上的雾色只写进跟着天色走权重的那一份，写进常开的那份会一直盖住官方雨雾"
    assert "tintVolume.priority = HazePriority;" in apply_ and "foreach (VolumeProfile owned in new[] { profile, hazeProfile, tintProfile })" in body(code, "light", "public void Dispose()"), "雾色那份配置要压在同一层，离岛一起销毁"


def check_meshes(code):
    """打包脚本按文件名前缀装网格：没有前缀认领的文件就是漏装。"""
    shelf, text = ART / "out/mesh", code["bundle"]
    if text is not None:
        seal = method_body(text, "private static Mesh Seal(Mesh mesh)")
        assert seal and 'knobs.FindProperty("m_IsReadable").boolValue = false;' in seal and "return Seal(made);" in text and "return Seal(mesh);" in text, "岛上的网格只画不读，不许在内存里再留一份 CPU 副本"
    if not shelf.is_dir() or text is None:
        return "mesh SKIP (local-only)"
    island = "(?:%s)" % "|".join(row["id"] for row in json.loads((ART / "out/themes.json").read_text(encoding="utf-8"))["islands"])
    claims = [re.escape(p) + island + "_" for p in re.findall(r'Batch\(island, "([a-z_]+)" \+ t\.id \+ "_"', text)]
    claims += [re.escape(p) for p in re.findall(r'Batch\(bridges, "([a-z_]+)"', text)]
    claims += [re.escape(p) + island + "_" for p in re.findall(r'"/mesh", "([a-z]+_)" \+ t\.id', text)] + [re.escape(p) for p in re.findall(r'"/mesh", "([a-z]+_)\*\.bytes"', text)]
    claims += [re.escape(p) + island + "$" for p in re.findall(r'Shape\("([a-z]+_)" \+ t\.id\)', text)] + [re.escape(p) + r"\d$" for p in re.findall(r'Shape\("([a-z]+_)" \+ i\)', text)]
    claims += [re.escape(p) + "$" for p in re.findall(r'Shape\("([a-z]+(?:_[A-Z](?:_[a-z]+)?)?)"\)', text)]
    claims += [re.escape(row["name"]) + "$" for row in json.loads((ART / "out/vanes.json").read_text(encoding="utf-8"))["rows"] if "Shape(v.name)" in text]
    claims += [re.escape(row["name"]) + "$" for row in json.loads((ART / "out/birds.json").read_text(encoding="utf-8"))["rows"] if "Shape(f.name)" in text]
    claim = re.compile("|".join(claims))
    made = sorted(p.stem for p in shelf.glob("*.bytes"))
    lost = [name for name in made if not claim.match(name)]
    assert not lost, "网格没有打包脚本认领：%s" % lost[:8]
    for kind in ("land", "plants", "wood", "stone", "roof", "wall", "pane", "cloth", "fall", "wheel", "kit", "paint", "soil", "log", "fruit", "vane", "brass", "crystal", "glow", "mural"):
        assert any(name.startswith(kind + "_") for name in made), "少了一整类网格 " + kind
    return "meshes %d" % len(made)


TILED = {"stone", "roof", "plaster", "soil", "brass"}              # 按世界坐标铺贴图的材质，它们和地面的网格不带 UV
UV_READS = 10                                                     # SkySolid 里读网格 UV 的次数：多一次就得重新想哪些网格能省


def check_lean(code):
    """石、铜、瓦、墙、土和地面按世界坐标取图，网格里不带用不上的 UV；材质、着色器、打包脚本三处要说同一回事。"""
    text, shade = code["bundle"], code["solid"]
    if not text or not shade:
        return "uv SKIP (local-only)"
    rule = method_body(text, "private static bool Mapped(Material m)")
    for piece in ('if (m.shader.name.EndsWith("/Land", StringComparison.Ordinal)) return false;', 'if (!m.shader.name.EndsWith("/Solid", StringComparison.Ordinal)) return true;',
                  'return skin.x < 0 || skin.y <= 0.01f || kind == 6 || kind == 8 || m.GetFloat("_Sway") != 0;'):
        assert rule and piece in rule, "哪些材质读 UV：" + piece
    assert 'Shape(name, "mesh", !Mapped(material))' in text, "装网格时按材质决定带不带 UV"
    assert "[branch] if (_Skin.y > 0.01)" in shade and len(re.findall(r"input\.uv\b", shade)) == UV_READS, "着色器读 UV 的地方变了：石、铜、瓦、墙、土的网格没有 UV，先核 Mapped"
    if code["land"] is not None:
        assert not re.search(r"\buv\b", code["land"]), "地面着色器读了 UV：地面网格没有"
    gem = shade[shade.index("else if (_MaterialKind > 2.5h)"):shade.index("else if (_MaterialKind > 1.5h)")]
    for piece in ("float2 edge = input.uv * _Baked,", "SkyMirror(bent, view, p, 0.95h)", "dot(n, UNITY_MATRIX_V[1].xyz * 0.50h - UNITY_MATRIX_V[0].xyz * 0.86h)", "* lerp(0.34h, 1.10h, tall)"):
        assert piece in gem, "晶体白天要看得出棱面：面按朝向分明暗、根深尖亮、棱上描光、映出周围：" + piece
    if (ART / "out/mesh").is_dir():
        ribs()
    skins = {name: [float(v.strip().rstrip("f")) for v in row.split(",")] for name, row in re.findall(r'(\w+)\.SetVector\("_Skin", new Vector4\(([^)]*)\)\)', text)}
    odd = {name for name, kind in re.findall(r'(\w+)\.SetFloat\("_MaterialKind", (\d+)\)', text) if kind in "68"} | set(re.findall(r'(\w+)\.SetFloat\("_Sway"', text))
    plain = {name for name, row in skins.items() if row[0] >= 0 and row[1] > .01 and name not in odd} - {"stuff"}
    assert plain == TILED, "按世界坐标铺贴图的材质变了：%s" % sorted(plain ^ TILED)
    return "tiled %d" % len(plain)


def check_dark(code):
    """夜里云海压暗：着色器和远处天色两处写的是同一组数，而且四档天色里只有星夜够得着。"""
    light = compact(method_body(code["light"], "internal static Color HazeColor(Vector4 sun, Vector4 sky)") or "")
    near = re.search(r"Clamp01\(\(([.\d]+)f - \(([.\d]+)f \* sky\.x \+ ([.\d]+)f \* sky\.y \+ ([.\d]+)f \* sky\.z\)\) \* ([.\d]+)f\);", light)
    keep = re.search(r"\* Mathf\.Lerp\(1f, ([.\d]+)f, night\);", light)
    assert near and keep, "远处天色夜里要压暗"
    want = [float(v) for v in near.groups()] + [float(keep.group(1))]
    assert 0 < want[-1] < 1, "夜雾亮度系数必须使远处天色变暗"
    skies = re.findall(r"new Preset\([^)]*?new Color\([^)]*\), new Color\(([^)]*)\)", code["light"])
    dim = [sum(k * float(v.strip().rstrip("f")) for k, v in zip(want[1:4], row.split(","))) < want[0] for row in skies]
    assert dim == [False, False, True, False], "只有星夜够得着夜里压暗，现在是 %s" % dim
    if code["cloud"] is None:
        return "night SKIP (local-only)"
    cloud = re.search(r"lerp\(1\.0h, ([.\d]+)h, saturate\(\(([.\d]+)h - dot\(SkyAmbientColor\(\), half3\(([.\d]+)h, ([.\d]+)h, ([.\d]+)h\)\)\) \* ([.\d]+)h\)\)", code["cloud"])
    assert cloud, "云海着色器夜里要压暗"
    got = [float(v) for v in cloud.groups()]
    assert got[1:] + got[:1] == want, "云海和远处天色压暗的数对不上：%s 与 %s" % (got[1:] + got[:1], want)
    return "night %.2f" % want[-1]


def check_life(code):
    """生活摆件：摊子、推车、帐篷、茶灶……整件重做，旧件只剩碰撞。"""
    paths = re.search(r"VanePaths = \{([^}]*)\}", code["surface"])
    vanes = set(re.findall(r'"(\w+)/(vane_\w+)"', paths.group(1))) if paths else set()
    expected = {(row["island"], "vane_%s_%s" % (row["island"], row["id"].split("_Life", 1)[1][:2]))
                for row in layout()["obstacles"] if row.get("kind") == "life_prop" and row["model"] == "windmill_planter"}
    assert len(vanes) == 3 and vanes == expected, "三座风车菜圃的风叶须按公开布置中的岛和编号查找"
    shelf, record = ART / "out/mesh", ART / "out/vanes.json"
    if not shelf.is_dir() or not record.exists():
        return "life SKIP (local-only)"
    rows = json.loads(record.read_text(encoding="utf-8"))["rows"]
    assert {(r["island"], r["name"]) for r in rows if "pitch" not in r} == vanes, "风叶清单与代码里找的对不上"
    made = {p.stem for p in shelf.glob("*.bytes") if re.search(r"_life_\d\d$", p.stem)}
    lost = sorted(set(range(1, 29)) - {int(name.rsplit("_", 1)[1]) for name in made})
    assert not lost, "生活摆件少了网格：%s" % lost
    import lifeparts
    old = {(p["island"], p["id"].split("_")[1][4:]) for p in lifeparts.props()}
    assert {(name.split("_")[1], name.rsplit("_", 1)[1]) for name in made} == old, "生活摆件的岛与号对不上原来的布置"
    return "life %d" % len(old)


def check_wares(code):
    """货箱、街灯、石碑、钟架……二十六种小物件整件重做，旧件只剩碰撞。"""
    cups = re.search(r'CupsPath = "(\w+)/(vane_\w+)"', code["surface"])
    turn = body(code, "surface", "private void TurnCups(bool freed)")
    assert cups and "TurnCups(beacon);" in body(code, "surface", "internal void Tick(Vector3 hero, Camera camera, bool beacon, Vector4 rain)"), "风标的风杯要每帧转"
    island, = (row["island"] for row in layout()["obstacles"] if row.get("kind") == "wind_beacon")
    spin = re.search(r's\.spin = \([^\n]+, "(\w+)", wind_cups\)', code["landmarks"])
    assert spin and cups.groups() == (island, "vane_%s_%s" % (island, spin.group(1))), "风杯按风标所在岛和生成器的件名查找"
    assert "freed ? 1f : 0f" in turn and "if (!cups.isVisible) return;" in turn, "风杯校准前卡着、校准后转起来，看不见时不写变换"
    assert "story != null && story.Current.Has(SkyIslandStoryFlag.WindBeacon), " in body(code, "part", "private void TickSurface()"), "风杯转不转只看风标校准过没有"
    listing = re.search(r"^RESTOCKED = \((.*?)\)", code["themes"], re.S | re.M)
    kinds = set(re.findall(r'"(\w+)"', listing.group(1))) if listing else set()
    base = ast.literal_eval(re.search(r"^BASE = (\{.*?^\})", code["warekit"], re.M | re.S).group(1))
    assert len(kinds) == 26 and kinds == base.keys(), "退掉的小物件与生成器的替代件不一致"
    rails = re.search(r"^MEASURED = \((.*?)\)", code["odd"], re.M)
    odd = set(re.findall(r'^    "(\w+)": \[\("', code["odd"], re.M)) | set(re.findall(r'"(\w+)"', rails.group(1)) if rails else ())
    models = re.search(r"^MODELS = dict\((.*?)\)", code["odd"], re.M | re.S)
    assert len(odd) == ODDMENTS and models and odd == set(re.findall(r"(\w+)\s*=", models.group(1))), "重做的方盒子小件和生成模型不一致"
    kinds |= odd
    timber = re.search(r"^KINDS = \((.*?)\)", code["yard"], re.M)
    timber = set(re.findall(r'"(\w+)"', timber.group(1))) if timber else set()
    assert timber == {"Cargo", "Counter", "Settle", "Cask", "RoundTable"}, "码头货堆、市集货台和桌凳按这五种登记"
    assert "life = lifeparts.stored(sid, m)" in code["carpentry"], "货堆、货台、长椅、木桶、圆桌的旧木作要让给新件，不然新旧叠在一处"
    kinds |= timber
    fresh = re.search(r"^KINDS = \{(.*?)\}", code["footholds"], re.M)
    fresh = set(re.findall(r'"(\w+)": ', fresh.group(1))) if fresh else set()
    assert fresh == {"HalfStone", "HalfHay", "StairDock", "StairLookout"}, "半身掩体两种、补的石阶两处按这四种登记"
    kinds |= fresh
    shelf, record = ART / "out/mesh", ART / "out/wares.json"
    if not shelf.is_dir() or not record.exists():
        return "wares SKIP (local-only)"
    rows = json.loads(record.read_text(encoding="utf-8"))["rows"]
    lost = kinds ^ {row["kind"] for row in rows}
    assert not lost, "撤掉的旧件没有新件顶上（或反过来）：%s" % sorted(lost)
    made = {re.match(r"[a-z]+_(\w+?)_ware_\d\d$", p.stem) for p in shelf.glob("*_ware_*.bytes")}
    lost = {row["island"] for row in rows} - {m.group(1) for m in made if m}
    assert not lost, "这些岛的小物件没写出网格：%s" % sorted(lost)
    spin = [r for r in json.loads((ART / "out/vanes.json").read_text(encoding="utf-8"))["rows"] if "pitch" in r]
    assert [(r["island"], r["name"]) for r in spin] == [cups.groups()], "风杯的网格与代码里找的对不上"
    geometry = ROOT / "ArtSource/SkyIsland/Validation/sky_island_geometry.json"
    if geometry.exists():
        posts = {"glass_brass_lamp_post": "BrassLampPost", "glass_street_lamp": "StreetLamp", "stone": "StoneLantern", "rail": "RailLantern"}
        for lamp in json.loads(geometry.read_text(encoding="utf-8"))["nightLamps"]:
            kind, (x, _, z) = posts.get(lamp["kind"]), lamp["position"]
            assert kind is None or min((r["at"][0] - x) ** 2 + (r["at"][2] - z) ** 2 for r in rows if r["kind"] == kind) < 1.2 ** 2, "夜灯 %s 附近没有新灯" % lamp["name"]
    return "wares %d" % len(rows)


def check_leftover(code):
    """旧网格不许悄悄留着：出击包里每个 VIS_* 要么撤了，要么写明为什么留（leftover.py 打包前先扫一遍）。"""
    house = re.search(r"^HOUSES = \((.*?)\)", code["themes"], re.S | re.M)
    kinds = re.findall(r'"([^"]+)"', house.group(1)) if house else []
    assert len(kinds) == 16 and '"^VIS_%s_Tripo(%s)$" % (I, "|".join(HOUSES))' in code["themes"], "十八种旧屋身都要撤掉，由 bodies.py、dome.py 重做"
    if code["runner"]:
        assert re.search(r"def build\(editor\):.*?leftover\.py.*?if subprocess\.run\(sweep\)\.returncode:.*?--bundle.*?return out", code["runner"], re.S), "打包前后都要扫一遍还剩哪些旧网格"
    assert "count, wrong = matched()" in code["sweep"] and "found = solid.check()" in code["sweep"] and "if odd or ghost or lone or strange or wrong or debt or deep:" in code["sweep"], "对号复查和碰撞对账都要在打包前的清点里过"
    assert "for sid, rows in sink.check().items() for row in rows if row[2] >= sink.MOST" in code["sweep"] and "deep = BODY - reach[c[:, 0], c[:, 1]]" in code["sink"], "人站得到的地方身子会不会陷进看得见的东西，打包前要漫水核一遍"
    soft = re.search(r"^SOFT = \{(.*?)\}", code["sink"], re.S | re.M).group(1)
    assert set(re.findall(r'"(\w+)"', soft)) == {"grass", "bird", "petals", "motes", "mist", "cloud", "fall", "pond", "caps", "kit", "vane", "mural"}, "漫水核对只许略去本来就软的：多放过一种，就会再漏一批"
    assert not code["solid"] or "static const float CapGive = 1.0;" in code["solid"] and "p.y -= press * tall * 0.74;" in re.search(r"float3 Place\(Attributes input\)\s*\{(.*?)\n        \}", code["solid"], re.S).group(1), "菌子没有碰撞，人踩过去伞盖要陷下去，不然就是从实物里穿过去"
    assert '"矮": heap(toes)' in code["touch"] and '[("矮", r) for r in found["矮"]]' in code["touch"], "不到膝盖高的石头也要对碰撞：小水轮的围石、断柱边的方石就是这么漏过去的"
    assert re.search(r"def alike\(.*?return not SHAPED or stray\(shell, whole, form\) is None", code["match"], re.S), "照表换料要连高、长、宽一起对"
    record = ART / "out/leftover.json"
    if not record.exists():
        return "leftover SKIP (local-only)"
    import themes
    book = json.loads(record.read_text(encoding="utf-8"))
    assert (ART / "out/retired.txt").read_text(encoding="utf-8").split("\n") == [str(book["meshes"])] + themes.RETIRED, "随包走的撤旧清单和规则、件数对不上：重跑 leftover.py"
    assert book["scene"] == scene_digest(), "岛体包换过以后没有重跑 leftover.py"
    assert book["shelf"] == shelf_digest(), "网格动过以后没有重跑 leftover.py 清点旧件"
    recut()
    assert book["matched"]["count"] > 200 and book["matched"]["wrong"] == 0, "旧屋身换料对错了号：%s" % book["matched"]
    assert book["solid"]["owed"] == 0, "看得见的和撞得到的差出半米以上：%s" % book["solid"]
    mismatch()
    assert book["rules"] == hashlib.sha256("\n".join(themes.RETIRED).encode()).hexdigest(), "撤旧清单改过以后没有重跑 leftover.py"
    drawn = {row["name"]: row["why"] for row in book["drawn"]}
    assert drawn == themes.KEPT_OLD and all(len(why) > 8 for why in drawn.values()), "还在画的旧网格和留用名单对不上：%s" % sorted(set(drawn) ^ set(themes.KEPT_OLD))
    shelf = {re.match(r"[a-z]+_(\w+?)_(body|dome)_\d\d$", p.stem) for p in (ART / "out/mesh").glob("*_*_*.bytes")}
    isles = {m.group(1) for m in shelf if m}
    assert isles == {"A", "B", "C", "D", "F", "G", "S1", "S2", "S3", "S4"}, "撤掉的屋身没有新件顶上：%s" % sorted(isles)
    import geo
    return "old left %d of %d%s" % (len(drawn), book["meshes"], "" if (geo.GEO / "index.json").exists() else " (old models SKIP, local-only)")


@functools.lru_cache(None)
def scene_digest():
    path = ROOT / "Assets/arenas/sky_island_raid"
    return hashlib.sha256(path.read_bytes()).hexdigest()


@functools.lru_cache(None)
def shelf_digest():
    import leftover
    return leftover.shelf()


@functools.lru_cache(None)
def ribs():
    """晶柱的 UV 记着棱在哪，着色器照它描棱：u 两条棱上正好 ±1，v 根 0、肩 1、尖 2；符文、星盘球心没有棱，全 0。铺贴图的 UV 混进来会画出一身乱线。"""
    import view
    ribbed = 0
    for path in sorted((ART / "out/mesh").glob("crystal_*_ware_*.bytes")):
        uv = view.load(path.stem)[0]["t"]
        assert abs(uv[:, 0]).max() <= 1 and uv[:, 1].min() == 0 and uv[:, 1].max() <= 2, "晶柱的 UV 不是棱的位置：%s %s %s" % (path.stem, uv.min(0), uv.max(0))
        ribbed += abs(uv[:, 0]).max() == 1 and uv[:, 1].max() == 2
    assert ribbed > 45, "带棱的晶簇网格只有 %d 张" % ribbed


@functools.lru_cache(None)
def recut():
    """拿一件旧网格裁一刀、换个名字存回去，清点脚本必须认得出来（2026-12-25 就是这么漏掉五件的）。"""
    import numpy as np
    import geo
    import leftover
    if not (geo.GEO / "index.json").exists() or "VIS_C_TripoMill" not in geo.index():
        return
    m = geo.load("VIS_C_TripoMill")
    cut = m["t"][m["v"][m["t"]][..., 1].mean(1) > np.median(m["v"][:, 1])]
    old = np.unique(leftover.keys(m["v"], m["t"]))
    for name in ("mend_C_TripoMill", "wall_C_body_77", "wood_C_body_77", "stone_C_ware_77"):
        row = leftover.judge(name, *leftover.overlap(m["v"], cut, old))
        assert row and row[0] == len(cut) > 1000 and not row[2], "裁过的旧网格改名 %s 就认不出来了：%s" % (name, row)
    moved = m["v"] * [1.05, 1, 1.05]
    assert leftover.judge("wall_C_body_77", *leftover.overlap(moved, cut, old)) is None, "外形变过的新网格不该算照抄"


@functools.lru_cache(None)
def mismatch():
    """故意不看外形、只按三角数和面积对号：码头屋那五级台阶会被认成缆桩，复查必须报出来（2026-12-25 真出过，四十来处）。"""
    import bodies
    import geo
    if not (geo.GEO / "index.json").exists() or "VIS_A_TripoDockHouse" not in geo.index():
        return
    try:
        bodies.SHAPED = False
        bodies.shells.cache_clear()
        bodies.SHAPES.clear()
        count, wrong = bodies.audit("DockHouse")
    finally:
        bodies.SHAPED = True
        bodies.shells.cache_clear()
        bodies.SHAPES.clear()
    assert any(row[2] == 39 and row[3] == "bollard" for row in wrong), "台阶冒充缆桩没被认出来：%s" % wrong
    assert not bodies.audit("DockHouse")[1], "连高、长、宽一起对过以后，码头屋还有认错的件"


def check_flocks(code):
    """白鸥：一群一张网格，整群绕圈心转，翅膀在着色器里扇。"""
    tick = body(code, "surface", "internal void Tick(Vector3 hero, Camera camera, bool beacon, Vector4 rain)")
    dress = body(code, "surface", "internal IEnumerator Dress(int groundLayer, int wallLayer)")
    assert "if (renderer.name.StartsWith(FlockName, StringComparison.Ordinal)) flocks.Add(renderer);" in dress, "白鸥按名字前缀收齐"
    assert "if (flocks[i].isVisible) flocks[i].transform.localRotation = " in tick, "白鸥每帧绕圈，看不见时不写变换"
    assert '"^VIS_Distant_Birds_Ivory$"' in code["themes"], "钉死在高空的旧鸟看不见、只投一排不动的影子，要撤掉"
    record = ART / "out/birds.json"
    if not code["solid"] or not code["bundle"] or not record.exists():
        return "flocks SKIP (local-only)"
    place = re.search(r"float3 Place\(Attributes input\)\s*\{(.*?)\n        \}", code["solid"], re.S)
    assert place and "else if (_Sway < -0.001h)" in place.group(1), "扇翅膀写在 Place 里，影子才跟着扇"
    assert re.search(r'gull\.SetFloat\("_Sway", -\.\d+f\);', code["bundle"]) and "Put(island, f.name, wings, ShadowCastingMode.On, gull)" in code["bundle"], "打包脚本要把白鸥装进去、给负的摆幅"
    prefix = re.search(r'FlockName = "(\w+)"', code["surface"]).group(1)
    rows = json.loads(record.read_text(encoding="utf-8"))["rows"]
    made = {p.stem for p in (ART / "out/mesh").glob(prefix + "*.bytes")}
    assert rows and {r["name"] for r in rows} == made, "白鸥清单和网格对不上：%s" % sorted({r["name"] for r in rows} ^ made)
    return "flocks %d" % len(rows)


def check_blocks(code):
    """新立的硬件自带的碰撞盒。"""
    loose = re.findall(r'\("([A-H]|S\d)", "(\w+)", (-?[\d.]+), (-?[\d.]+), [\d.]+, [\d.]+, \d+, [\d.]+\)', re.search(r"^LOOSE = \[(.*?)\]$", code["odd"], re.S | re.M).group(1))
    assert len(loose) >= 24, "散石、矮灯、断柱石座的碰撞盒登记少了：%d" % len(loose)
    nav = SKY / "collision_navigation.json"
    assert nav.is_file(), "缺公开天空岛导航数据"
    if not code["blocks"]:
        return "blocks SKIP (local-only)"
    rows = json.loads(code["blocks"])["rows"]
    names = [(r["island"], r["name"]) for r in rows]
    assert len(names) == len(set(names)), "碰撞盒重名"
    for sid in ("C", "F"):
        assert sum(k == sid and n.startswith("Farmhouse") for k, n in names) == 5, "大农舍 %s 四面墙要有五个碰撞盒（有门的那面分两段）" % sid
    assert sum(n.startswith("WheelLeg") for _, n in names) == 4, "筒车两副轮架四条腿"
    assert sum(n.startswith("MillKerb") for _, n in names) == 4, "小水轮坑边一圈围石四十厘米高，没有碰撞人就踩着穿过去"
    assert ("B", "MuralWall") in names and sum(k == "F" and n.startswith("StoneLantern") for k, n in names) == 4, "故事墙、四只石灯笼的灯箱是空的，人和子弹会穿过去"
    placed = {(r["island"], r["name"]): r["at"] for r in rows}
    for sid, name, x, z in loose:
        at = placed.get((sid, name))
        assert at and abs(at[0] - float(x)) < .01 and abs(at[2] - float(z)) < .01, "%s 岛的矮石 %s 登记了却没有碰撞盒，人会踩进石头里：重跑 restock.py" % (sid, name)
    for sid in {k for k, n in names if n.startswith("Snug")}:
        snug = {n for k, n in names if k == sid and n.startswith("Snug")}
        assert snug == {"Snug%02d" % k for k in range(len(snug))}, "%s 岛贴着树根散石的矮盒子缺了一个：重跑 sink.py fit" % sid
    assert sum(k == "D" and n.startswith("Snug") for k, n in names) >= 80, "悬根林一地的板根伸出旧碰撞外半米，每条梢头都要有矮盒子"
    off_path(code["blocks"], nav)
    return "blocks %d" % len(rows)


def check_steps(code):
    """门阶斜板走得上去；麻袋、灌木、板根、池角踩不上去。"""
    def table(key, name):
        return ast.literal_eval(re.search(r"^%s = ([\[{].*?[\]}])(?: +#[^\n]*)?$" % name, code[key], re.S | re.M).group(1))
    ramps, columns, taller, plugs = (table("steps", name) for name in ("RAMPS", "COLUMNS", "TALLER", "PLUGS"))
    assert len(ramps) >= 3 and len(columns) >= 2 and len(taller) >= 11 and all(sum(r[0] == sid for r in plugs) >= 4 for sid in ("S1", "F")), "门阶斜板、麻袋墩子、抬高的矮盒子、两座池子各四个角登记少了"
    if not code["blocks"]:
        return "steps SKIP (local-only)"
    ground = {sid: row[1] for sid, row in table("geo", "ISLANDS").items()}
    rows = json.loads(code["blocks"])["rows"]
    boxes = {(r["island"], r["name"]): r for r in rows}

    def top(r):
        return r["at"][1] + r["size"][1] / 2 - ground[r["island"]]

    def snug(sid, x, z, reach):
        return [r for r in rows if r["island"] == sid and r["name"].startswith("Snug") and math.hypot(r["at"][0] - x, r["at"][2] - z) < reach]
    for sid, name, foot, way, half, noses in ramps:
        r = boxes.get((sid, name))
        assert r, "%s 岛门阶 %s 没压斜板：一级二十来厘米，跑着上会顶住，重跑 steps.py" % (sid, name)
        (px, py, pz), (long, thick, wide), (x, y, z, w) = r["at"], r["size"], r["turn"]
        up, climb = (2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w)), 2 * (x * y + z * w)      # 板面朝哪；顺着板子走一米升多少
        assert up[1] >= math.cos(math.radians(43)), "%s 岛门阶 %s 的斜板陡过 43 度，人会往下滑" % (sid, name)
        reach = math.hypot(*way)
        for s, high in noses:
            dx, dz = foot[0] + way[0] / reach * s - px, foot[1] + way[1] / reach * s - pz
            over = py + (thick / 2 - up[0] * dx - up[2] * dz) / up[1] - ground[sid] - high
            assert -.002 < over < .16, "%s 岛门阶 %s 有一级台阶露在斜板上头、或者板子悬得太高：%.3f" % (sid, name, over)
        ends = sorted(py + up[1] * thick / 2 + k * climb * long / 2 - ground[sid] for k in (-1, 1))
        assert ends[0] <= 0 and ends[1] >= noses[-1][1] and wide >= 2 * half - .01, "%s 岛门阶 %s 的斜板没到地、没到顶，或者没踏步宽" % (sid, name)
    for sid, name, (x, z), wide, tall, seat in columns:
        trio = [boxes.get((sid, "%s%d" % (name, k))) for k in range(3)]
        assert all(r and abs(top(r) - tall) < .005 and math.hypot(r["at"][0] - x, r["at"][2] - z) < .01 for r in trio), "%s 岛的麻袋没围成一墩：重跑 steps.py" % sid
        assert tall - seat > .40, "%s 岛麻袋墩子太矮：站在石座上抬脚二十五厘米就上去了" % sid
        assert not snug(sid, x, z, wide / 2 + .05), "%s 岛麻袋墩子边上又有半米高的矮盒子，人踩着它翻过袋口：sink.py fit 以后接着跑 steps.py" % sid
    for sid, x, z, tall in taller:
        near = snug(sid, x, z, .03)
        assert len(near) == 1 and abs(top(near[0]) - tall) < .005, "%s 岛 (%.2f, %.2f) 那只垫脚的矮盒子没抬高：sink.py fit 以后接着跑 steps.py" % (sid, x, z)
    for sid, name, (x, z), wide, deep, tall in plugs:
        r = boxes.get((sid, name))
        assert r and abs(top(r) - tall) < .005 and math.hypot(r["at"][0] - x, r["at"][2] - z) < .01 and abs(r["size"][0] - wide) + abs(r["size"][2] - deep) < .01, "%s 岛 %s 没补：人从那个斜角迈进池子就出不来" % (sid, name)
    return "steps %d" % (len(ramps) + len(columns) + len(taller) + len(plugs))


def check_footholds(code):
    """三座岛空地上的半身掩体，和补得走得上去的两处台阶。"""
    cover = ast.literal_eval(re.search(r"^COVER = (\{.*?^\})", code["footholds"], re.S | re.M).group(1))
    assert {sid: len(rows) for sid, rows in cover.items()} == {"E": 9, "D": 11, "C": 11}, "鸣风栈道原有七处，加上西南两处新挖的导航空圈"
    assert [(x, z) for x, z, *_ in cover["E"][7:]] == [(5, 74), (-24, 48)], "新掩体须落在避让圈内"
    assert all(1.2 <= tall <= 1.4 for rows in cover.values() for *_, tall in rows), "半身掩体按一米二到一米四立"
    assert "nd.binary_fill_holes(top > f.ground + 2)" in code["ground"] and "added(sid)" in code["ground"], "亭子正中央要算屋里（下雨才不积水），新立的石头脚下要有遮蔽"
    assert 'geo.blocks("footholds", sid, footholds.solids(sid, rocks))' in code["restock"], "掩体和石阶的碰撞盒跟着网格一起重写"
    if not code["blocks"]:
        return "footholds SKIP (local-only)"
    ground = {sid: row[1] for sid, row in ast.literal_eval(re.search(r"^ISLANDS = ([\[{].*?[\]}])(?: +#[^\n]*)?$", code["geo"], re.S | re.M).group(1)).items()}
    rows = [r for r in json.loads(code["blocks"])["rows"] if r["owner"] == "footholds"]
    for sid, spots in cover.items():
        for k, (x, z, kind, tall) in enumerate(spots):
            mine = [r for r in rows if r["island"] == sid and re.fullmatch(r"Half%s_%s%d[LMH]?\d" % (kind, sid, k), r["name"])]
            assert len(mine) >= 3 and all(math.hypot(r["at"][0] - x, r["at"][2] - z) < 1.0 for r in mine), "%s 岛 (%.1f, %.1f) 的掩体没有碰撞盒：重跑 restock.py" % (sid, x, z)
            top = max(r["at"][1] + r["size"][1] / 2 for r in mine) - ground[sid]
            assert 1.1 < top < 1.5, "%s 岛 (%.1f, %.1f) 的掩体挡到 %.2f 米：矮了挡不住人，高了挡视线" % (sid, x, z, top)
    boxes = {r["name"]: r for r in rows}

    def over(name, x, z, steep=43):
        """斜面在 (x, z) 正上方多高（世界高度）。"""
        r = boxes.get(name)
        assert r, "台阶的斜面 %s 没了：人又走不上去" % name
        (px, py, pz), (qx, qy, qz, qw) = r["at"], r["turn"]
        up = (2 * (qx * qy - qz * qw), 1 - 2 * (qx * qx + qz * qz), 2 * (qy * qz + qx * qw))
        assert up[1] >= math.cos(math.radians(steep)), "台阶的斜面 %s 陡过 %d 度" % (name, steep)
        return py + (r["size"][1] / 2 - up[0] * (x - px) - up[2] * (z - pz)) / up[1]
    (x, z), (dx, dz), deep = (ast.literal_eval(q) for q in re.search(r"^TREAD, UP, DEEP, WIDE = (\([^)]*\)), (\([^)]*\)), ([\d.]+), ", code["footholds"], re.M).groups())
    rise = ast.literal_eval(re.search(r"^RISE, TERRACE = (\([^)]*\)), ", code["footholds"], re.M).group(1))
    for k, high in enumerate(rise):
        s = k * deep - deep / 2
        gap = over("StairDockRamp", x + dx * s, z + dz * s) - ground["A"] - high
        assert -.002 < gap < .16, "码头屋第 %d 级台阶露在斜面上头，或者斜面悬得太高：%.3f" % (k + 1, gap)
    axis, back = (float(q) for q in re.search(r"^AXIS, SPAN, GATE, BACK = [\d.]+, [\d.]+, ([\d.]+), ([\d.]+)$", code["footholds"], re.M).groups())
    courses, noses = (ast.literal_eval(re.search(r"^%s = (\[.*?\])$" % name, code["footholds"], re.M).group(1)) for name in ("COURSES", "NOSES"))
    for z, high in courses + noses:
        gap = over("StairLookoutRamp", axis, z) - ground["S4"] - high
        assert -.002 < gap < .16, "瞭台石阶 z %.2f 那一级露在斜面上头，或者斜面悬得太高：%.3f" % (z, gap)
    assert all("StairLookout%d" % k in boxes for k in range(len(courses))) and "StairDockTurn" in boxes, "瞭台新石阶自己要挡人，码头屋最上一级要能横着迈上平台"
    for k in range(2):
        rail, post = (boxes.get("StairLookout%s%d" % (name, k)) for name in ("Rail", "Post"))
        assert rail and post, "瞭台石阶的扶手没垫高：人能顺着它爬过栏杆掉进瞭台，出不来"
        x = rail["at"][0]
        for z, high in ((85.80, 2.12), (85.50, 2.40), (85.15, 2.56)):                 # 旁边踏步多高：扶手要高出它七成米，横着、斜着都踩不上去
            assert over(rail["name"], x, z, 44) - ground["S4"] - high > .70, "瞭台扶手 z %.2f 垫得不够高" % z
        assert post["at"][1] + post["size"][1] / 2 - ground["S4"] > 2.38 + .25, "瞭台石阶的望柱没垫高：从上头那级横着就踩上去了"
    return "footholds %d" % len(rows)


def check_half_cover(code):
    """苔石、草垛登记成半掩体：玩家贴着能越过去开枪。认名字的写法要和盒子的名字对得上，一处一个触发区。"""
    dress = body(code, "surface", "internal IEnumerator Dress(int groundLayer, int wallLayer)")
    sort = body(code, "surface", "private int RegisterCovers()")
    group = body(code, "half", "internal static bool RegisterGroup(Transform owner, List<BoxCollider> parts)")
    assert 0 < dress.find("solidBox.gameObject.layer = wallLayer;") < dress.find("int covers = RegisterCovers();"), "半掩体没有登记：玩家贴着石头开枪，子弹会打在石头上"
    assert "if (RaidHalfCover.RegisterGroup(world.transform, parts)) made++;" in sort and "if (nearest != null) nearest.Add(toe);" in sort, "一处的盒子要一起登记，石头脚边补的小盒子也算在内"
    assert "area.isTrigger = true;" in group and "objects[i] = part.gameObject;" in group and "SetRegisteredParts(objects);" in group, "整处共用一个触发区，登记这一处的每一只盒子"
    assert "part.transform.TransformPoint(part.center + reach)" in group and ".bounds" not in group, "装配时岛还没启用，Collider.bounds 是空的，外框要按变换自己算"
    front = "COL_Wall_New_"
    form = re.compile(re.search(r'new Regex\(@"([^"]+)"', sort).group(1))
    cover = ast.literal_eval(re.search(r"^COVER = (\{.*?^\})", code["footholds"], re.S | re.M).group(1))
    for sid, spots in cover.items():
        for k, (_, _, kind, _) in enumerate(spots):
            name = "_Half%s_%s%d" % (kind, sid, k)
            # 石头按盒子高度 L/M/H 分层，草垛直接在组名后追加一个盒子序号。
            suffixes = ("L0", "M0", "H0") if kind == "Stone" else ("0", "8")
            for suffix in suffixes:
                found = form.search(front.rstrip("_") + name + suffix)
                assert found and found.group(0) == name, "碰撞盒 %s%s 认不出是哪一处掩体" % (name, suffix)
    if code["bundle"] is not None:
        assert '"%s" + ' % front in code["bundle"], "打包脚本给碰撞盒起名的前缀变了，认名字的写法要一起改"
    if not code["blocks"] or not code["bundle"]:
        return "half cover SKIP (local-only)"
    rows = [r for r in json.loads(code["blocks"])["rows"] if r["name"].startswith("Half")]
    made = {}
    for r in rows:
        found = form.search(front + r["name"])
        if not r["name"].startswith("HalfToe"):
            assert found, "碰撞盒 %s 认不出是哪一处掩体" % r["name"]
            made.setdefault(found.group(0), []).append(r["at"])
    want = {"_Half%s_%s%d" % (kind, sid, k) for sid, spots in cover.items() for k, (_, _, kind, _) in enumerate(spots)}
    assert set(made) == want, "归出来的掩体和登记的对不上：%s" % sorted(set(made) ^ want)
    for r in rows:
        if r["name"].startswith("HalfToe"):
            assert min(math.hypot(at[0][0] - r["at"][0], at[0][2] - r["at"][2]) for at in made.values()) < 1.6, "脚边的小盒子 %s 旁边没有掩体，会归到远处那一处去" % r["name"]
    return "half cover %d" % len(made)


@functools.lru_cache(None)
def off_path(text, nav):
    """盒子整块占地都不压寻路网。"""
    rows = json.loads(text)["rows"]
    mesh = walkway(nav)
    points, flat = mesh["vertices"], mesh["triangles"]
    tris = flat if isinstance(flat[0], list) else [flat[i:i + 3] for i in range(0, len(flat), 3)]
    for r in rows:
        x, y, z = r["at"]
        reach = (r["size"][0] ** 2 + r["size"][2] ** 2) ** .5 / 2 + .3
        close = []
        for t in tris:
            a, b, c = (points[i] for i in t)
            if abs(a[1] - y) > 4 or min(a[0], b[0], c[0]) > x + reach or max(a[0], b[0], c[0]) < x - reach or min(a[2], b[2], c[2]) > z + reach or max(a[2], b[2], c[2]) < z - reach:
                continue
            close.append((a, b, c))
        # 盒子整块占地都查，不只查中心：墙有八米长
        qx, qy, qz, qw = r["turn"]
        ax, az = (1 - 2 * (qy * qy + qz * qz), 2 * (qx * qz - qy * qw)), (2 * (qx * qz + qy * qw), 1 - 2 * (qx * qx + qy * qy))
        many = max(2, int(r["size"][0] / .4) + 2)
        for i in range(many):
            u = (i / (many - 1) - .5) * r["size"][0]
            for w in (-r["size"][2] / 2, 0, r["size"][2] / 2):
                px, pz = x + ax[0] * u + az[0] * w, z + ax[1] * u + az[1] * w
                for a, b, c in close:
                    side = [(q[0] - p[0]) * (pz - p[2]) - (q[2] - p[2]) * (px - p[0]) for p, q in ((a, b), (b, c), (c, a))]
                    assert min(side) < 0 < max(side), "碰撞盒 %s 立在 AI 会走的地方" % r["name"]


@functools.lru_cache(None)
def walkway(path):
    return json.loads(path.read_text(encoding="utf-8"))["navigation"]


def check_cloth(code):
    """旗、幡、晾着的布随风摆。"""
    if not code["solid"] or not code["bundle"]:
        return "cloth SKIP (local-only)"
    place = re.search(r"float3 Place\(Attributes input\)\s*\{(.*?)\n        \}", code["solid"], re.S)
    assert place and "p += SkySway(p, input.color.a * _Sway, 0.35);" in place.group(1), "布的摆法只写在 Place 里：离拴着的地方多远记在顶点透明度里"
    assert code["solid"].count("TransformObjectToWorld(input.positionOS") == 1 and code["solid"].count("Place(input)") == 2, "看得见的那一遍和投影那一遍都要走 Place，影子才跟得上布"
    assert "abs(_Sway) > 0.001h ? 0.0h : input.color.a" in code["solid"], "布的顶点透明度记的是摆多少，不能再当发光"
    assert re.search(r'cloth\.SetFloat\("_Sway", \.\d+f\);', code["bundle"]), "打包脚本要给布料材质设摆幅"
    return "cloth %d" % flying()


@functools.lru_cache(None)
def flying():
    """有几张布料网格写了摆幅。一张都没有就是造形脚本没有重出。"""
    import view
    made = [p.stem for p in (ART / "out/mesh").glob("cloth_*.bytes")]
    free = sum(int(view.load(name)[0]["c"][:, 3].max(initial=0)) > 60 for name in made)
    assert not made or free >= 12, "会随风摆的布只有 %d 张网格" % free
    return free


@functools.lru_cache(None)
def check_overhead():
    """亭室正上方：离中心 4 米内、离地 5 到 11 米。"""
    shelf = ART / "out/mesh"
    if not shelf.is_dir():
        return "rooms SKIP (local-only)"
    import roofs
    import view
    for path in sorted(shelf.glob("*_F_*.bytes")):
        if path.stem in ("roof_F_" + name for name in roofs.ROOMS):
            continue
        v, subs = view.load(path.stem)
        p = v["p"].astype(float)
        for t in subs:
            c = p[t].mean(1)
            for name, (x, z) in roofs.ROOMS.items():
                over = ((c[:, 0] - x) ** 2 + (c[:, 2] - z) ** 2 < 16) & (c[:, 1] > 20) & (c[:, 1] < 26)
                assert not over.any(), "%s 有 %d 个三角在亭室 %s 正上方，进亭收起屋顶以后会浮在头顶" % (path.stem, over.sum(), name)
    return "rooms %d" % len(roofs.ROOMS)


def check_curtain(code):
    """切图过场的登云码头小景：skyisland_curtain。"""
    assert 'return "Assets/arenas/" + Key(theme) + "_curtain";' in code["catalog"], "过场按 Assets/arenas/<图>_curtain 找自己的小景"
    loop = re.search(r"for %%C in \(([^)]*)\) do \(", code["bat"])
    assert loop and "skyisland_curtain" in loop.group(1).split(), "compile_official.bat 须部署 skyisland_curtain"
    assert json.loads(code["manifest"])["bundles"].count("Assets/arenas/skyisland_curtain") == 1, "发布清单须登记 skyisland_curtain"
    common, script = ART / "SkyCommon.hlsl", ART / "SkyIslandSurfaceBundle.cs.txt"
    if not common.exists() or not script.exists():
        return "curtain SKIP (local-only)"
    fixed = re.search(r"#ifdef SKY_CURTAIN\n(.*?)#else", common.read_text(encoding="utf-8"), re.S)
    ids = dict(re.findall(r'(\w+) = Shader\.PropertyToID\("(_Sky[A-Za-z]+)"\)', code["surface"]))
    live = {ids[key] for key in re.findall(r"Shader\.SetGlobalVector\((\w+),", code["surface"])}
    lost = sorted(name for name in live if not fixed or not re.search(r"#define %s\b" % name, fixed.group(1)))
    assert len(live) >= 4 and not lost, "过场变体里没有写成定数：%s" % (lost or sorted(live))
    curtain = script.read_text(encoding="utf-8")
    curtain = curtain[curtain.index("public static void Curtain()"):]
    for piece in ('"skyisland_curtain"', '"curtain_set_skyisland"', 'new GameObject("Diorama")', 'new GameObject("DuckSpot")', 'new GameObject("Camera")', 'new GameObject("Sun")', "eye.enabled = false;"):
        assert piece in curtain, "小景少了舞台要的东西：" + piece
    made = {p.stem.split("__")[1] for p in (ART / "out/curtain").glob("curtain__*.bytes")}
    paints = set(re.findall(r'make\("([a-z]+)"', curtain)) | set(re.findall(r'paints\["([a-z]+)"\] = Make', curtain))
    assert made and made == paints, "小景的网格与材质对不上：%s" % sorted(made ^ paints)
    return "curtain %d" % len(made)


def run(code):
    check_owner(code)
    check_veil(code)
    check_order(code)
    check_weather(code)
    check_reach(code)
    count = check_kit(code)
    check_ring(code)
    chart = check_chart(code)
    check_ship(code)
    return ["%d pieces" % count, chart, check_shader(code), check_meshes(code), check_lean(code), check_dark(code), check_life(code),
            check_wares(code), check_leftover(code), check_flocks(code), check_blocks(code), check_steps(code), check_footholds(code),
            check_half_cover(code), check_curtain(code), check_cloth(code), check_overhead()]


PROBES = (
    ("degrade when missing", "surface", 'if (!bundle) throw new InvalidOperationException("天空岛观感包打不开 " + file);', "if (!bundle) return;"),
    ("old parts only hidden", "surface", "UnityEngine.Object.Destroy(renderer);", ""),
    ("old parts taken whole", "surface", "UnityEngine.Object.Destroy(renderer);", "UnityEngine.Object.Destroy(renderer); UnityEngine.Object.Destroy(renderer.gameObject);"),
    ("old memory kept", "surface", "AsyncOperation sweep = Resources.UnloadUnusedAssets();", "AsyncOperation sweep = null;"),
    ("stray old part let in", "surface", "if (strays.Count > 0 || retired.Count != total)", "if (retired.Count != total)"),
    ("missing old part let in", "surface", "if (strays.Count > 0 || retired.Count != total)", "if (strays.Count > 0)"),
    ("compare switch shipped", "surface", "#if BOSSRUSH_DEV\n            keep = KeepOldForCompare;\n#endif", "            keep = KeepOldForCompare;"),
    ("map uncompressed", "bundle", "!Mathf.IsPowerOfTwo(width)", "width % 4 != 0"),
    ("mesh copies kept", "bundle", 'knobs.FindProperty("m_IsReadable").boolValue = false;', ""),
    ("tiled mesh keeps uv", "bundle", 'Shape(name, "mesh", !Mapped(material))', 'Shape(name)'),
    ("mapped mesh loses uv", "bundle", "skin.y <= 0.01f || kind == 6", "kind == 6"),
    ("wood tiled by world", "bundle", 'wood.SetVector("_Skin", new Vector4(8, 0, 1.0f, 0));', 'wood.SetVector("_Skin", new Vector4(8, 1.2f, 1.0f, 0));'),
    ("crystal ribs gone", "solid", "float2 edge = input.uv * _Baked,", "float2 edge = 0,"),
    ("crystal lit flat", "solid", "dot(n, UNITY_MATRIX_V[1].xyz * 0.50h - UNITY_MATRIX_V[0].xyz * 0.86h)", "0.0h"),
    ("stone reads uv", "solid", "float2 uv = input.uv;", "float2 uv = input.uv; bumpy *= (half)input.uv.x;"),
    ("night cloud bright", "cloud", "lerp(1.0h, 0.42h,", "lerp(1.0h, 0.62h,"),
    ("night haze bright", "light", "Mathf.Lerp(1f, .42f, night)", "Mathf.Lerp(1f, 1f, night)"),
    ("dusk dimmed too", "light", "Clamp01((.245f - ", "Clamp01((.255f - "),
    ("bundle unswept", "runner", 'sweep + ["--bundle"', 'sweep + ["--look"'),
    ("room roof stays", "surface", "tiles.SetParent(room, true);", ""),
    ("boxes on ground layer", "surface", "solidBox.gameObject.layer = wallLayer;", "solidBox.gameObject.layer = groundLayer;"),
    ("old colliders touched", "surface", "sea = wheel = null;", "sea = wheel = null; foreach (Collider old in root.GetComponentsInChildren<Collider>(true)) old.enabled = false;"),
    ("mill wheel stuck", "surface", "millWheel.localRotation = millRest * Quaternion.AngleAxis(Time.time * MillWheelSpeed % 360f, Vector3.forward);", ""),
    ("wheel stuck", "surface", "wheel.localRotation = Quaternion.AngleAxis(Time.time * WheelSpeed % 360f, Vector3.forward);", ""),
    ("vanes stuck", "surface", "if (vanes[i].isVisible) vanes[i].transform.localRotation = vaneRest[i] *", "if (vanes[i].isVisible) vanes[i].transform.localRotation = vaneRest[i]; //"),
    ("vane renamed", "surface", '"C/vane_C_12"', '"C/vane_C_13"'),
    ("cups stuck", "surface", "TurnCups(beacon);", ""),
    ("cups renamed", "surface", '"D/vane_D_beacon"', '"D/vane_D_cups"'),
    ("cups always free", "part", "story != null && story.Current.Has(SkyIslandStoryFlag.WindBeacon)", "true"),
    ("ware without stand-in", "themes", '"StreetLamp"', '"StreetLamps"'),
    ("oddment without stand-in", "odd", '    "ShopSign": [("B"', '    "ShopSigns": [("B"'),
    ("shadow left behind", "solid", "return SkyShadowClip(Place(input),", "return SkyShadowClip(TransformObjectToWorld(input.positionOS.xyz),"),
    ("cloth glows", "solid", "abs(_Sway) > 0.001h ? 0.0h : input.color.a", "input.color.a"),
    ("gulls frozen", "surface", "if (flocks[i].isVisible) flocks[i].transform.localRotation = ", "if (flocks[i].isVisible) flocks[i].transform.localScale = "),
    ("gulls stiff", "solid", "else if (_Sway < -0.001h)", "else if (_Sway < -9.0h)"),
    ("house bodies back", "themes", '"^VIS_%s_Tripo(%s)$" % (I, "|".join(HOUSES)),', ""),
    ("one house forgotten", "themes", '"WorkshopDome",', ""),
    ("leftovers unscanned", "runner", "leftover.py", "leftovers.py"),
    ("mismatch let through", "sweep", "strange or wrong or debt or deep:", "strange or debt or deep:"),
    ("body sinks unchecked", "sweep", " or debt or deep:", " or debt:"),
    ("one more kind waved through", "sink", '"kit", "vane", "mural"}', '"kit", "vane", "mural", "log"}'),
    ("mushroom like thin air", "solid", "p.y -= press * tall * 0.74;", ""),
    ("root tip walk-through", "blocks", '"name": "Snug03"', '"name": "Snag03"'),
    ("collision unchecked", "sweep", "found = solid.check()", "found = {}"),
    ("low stones unchecked", "touch", ' + [("矮", r) for r in found["矮"]]', ""),
    ("mill kerb walk-through", "blocks", '"name": "MillKerb2"', '"name": "Kerb2"'),
    ("loose stone walk-through", "blocks", '"name": "Drum0"', '"name": "DrumX"'),
    ("door ramp gone", "blocks", '"name": "DoorRamp1"', '"name": "DoorRampB"'),
    ("door step pokes through", "steps", "(.618, .529))", "(.618, .629))"),
    ("sack climbable", "steps", "(12.140, -61.809), .84, .70, .24", "(12.140, -61.809), .84, .46, .24"),
    ("root step back", "steps", '("D", -152.47, 112.12, .85)', '("D", -152.47, 112.12, .57)'),
    ("pond corner open", "blocks", '"name": "KerbCorner2"', '"name": "KerbCornerX"'),
    ("temple pond forgotten", "steps", '("F", "KerbCorner1"', '("H", "KerbCorner1"'),
    ("half cover gone", "blocks", '"name": "HalfHay_C2', '"name": "HalfHay_X2'),
    ("half cover too low", "footholds", '"Stone", 1.34), (0.1, 113.9', '"Stone", 1.04), (0.1, 113.9'),
    ("half cover blocks own shots", "surface", "int covers = RegisterCovers();", "int covers = 0;"),
    ("hay left out", "surface", r"|HalfHay_[A-Z]\d+(?=\d$)", ""),
    ("one stone read as many", "surface", r"(?=[LMH]\d$)", r"[LMH]\d$"),
    ("toe left out", "surface", "if (nearest != null) nearest.Add(toe);", ""),
    ("island boxes registered", "surface", "world.GetComponentsInChildren<BoxCollider>(true)", "root.GetComponentsInChildren<BoxCollider>(true)"),
    ("cover sized while asleep", "half", "part.transform.TransformPoint(part.center + reach)", "part.bounds.center + reach"),
    ("one box of a cover", "half", "SetRegisteredParts(objects);", "SetRegisteredParts(objects[0]);"),
    ("dock step pokes through", "footholds", "RISE, TERRACE = (.528, .871,", "RISE, TERRACE = (.528, .971,"),
    ("dock terrace unreachable", "blocks", '"name": "StairDockTurn"', '"name": "StairDockTum"'),
    ("lookout ramp gone", "blocks", '"name": "StairLookoutRamp"', '"name": "StairLookoutLamp"'),
    ("lookout step pokes through", "footholds", "(87.42, .75)", "(87.42, .85)"),
    ("lookout rail climbable", "blocks", '"name": "StairLookoutRail1"', '"name": "StairLookoutRain1"'),
    ("pavilion puddle", "ground", "nd.binary_fill_holes(top > f.ground + 2)", "nd.binary_fill_holes(top > f.ground + 9)"),
    ("matched by count only", "match", "return not SHAPED or stray(shell, whole, form) is None", "return True"),
    ("dead birds back", "themes", '"^VIS_Distant_Birds_Ivory$"', '"^VIS_Distant_Birds$"'),
    ("yard goods unlisted", "yard", '"Cargo", "Counter"', '"Counter"'),
    ("old cargo under new", "carpentry", "life = lifeparts.stored(sid, m)", "life = set()"),
    ("cloth nailed down", "bundle", 'cloth.SetFloat("_Sway", .30f);', ""),
    ("crate look unregistered", "crate", '"loot_voyage"', '"loot_voyages"'),
    ("kit unchecked", "surface", "SkyIslandKit.Check(world.transform);", ""),
    ("dress after activation", "session", "IEnumerator dress = DressSurface(groundLayer, wallLayer);", "root.SetActive(true); IEnumerator dress = DressSurface(groundLayer, wallLayer);"),
    ("current dropped", "part", "while (work.MoveNext()) yield return work.Current;", "while (work.MoveNext()) yield return null;"),
    ("map after surface", "session", 'Safe("map_fog", delegate { mapFog.Dispose(); });', ""),
    ("unknown piece", "gates", 'kit.Take("point_posts"', 'kit.Take("point_poles"'),
    ("ring lies", "ring", "ModelRadius = 2.5f;", "ModelRadius = 3f;"),
    ("combined sprite", "fog", "repainted.Clear();", "repainted.Clear(); settings.combinedSprite = null;"),
    ("map not restored", "fog", "before.Entry.sprite = before.Sprite;", ""),
    ("veil kept", "surface", "veil.MaxFogDistance = veilBefore;", ""),
    ("haze on top", "light", "HazePriority = 5f;", "HazePriority = 101f;"),
    ("fog pops in with rain", "light", "tintVolume.weight = clear;", "tintVolume.weight = clear > .5f ? 1f : 0f;"),
    ("fog never moves", "light", "DressFog();\n", "\n"),
    ("island haze hides the rain fog", "light", "fogTint.fogColor.Override(haze);", "fog.fogColor.Override(haze);"),
    ("fog tint leaks", "light", "profile, hazeProfile, tintProfile })", "profile, hazeProfile })"),
    ("gloom dims sun colour", "light", "intensity *= Mathf.Lerp(1f, GloomSun, gloom);", "intensity *= Mathf.Lerp(1f, GloomSun, gloom); sun *= Mathf.Lerp(1f, GloomSun, gloom);"),
    ("plain shadows", "light", "shadowProfile = RaidOfficialLighting.AddOfficialShadows(sunObject);", ""),
    ("shadows registered bare", "light", "sunObject.SetActive(false);", ""),
    ("shadow reach leaks", "light", "RestoreShadows();\n            bool sameScene", "bool sameScene"),
    ("shadow reach forced on", "light", "current.shadowDistance <= ShadowReach) return;", "current.shadowDistance == ShadowReach) return;"),
    ("shadow option ignored", "light", "RaidOfficialLighting.FollowOfficialShadows(shadowProfile);", ""),
    ("shadow fade in view", "light", "ShadowReach = 66f, ShadowFade = 0.05f", "ShadowReach = 66f, ShadowFade = 0.2f"),
    ("rain never told", "part", "lighting == null ? Vector4.zero : lighting.Rain", "Vector4.zero"),
    ("rain never written", "surface", "Shader.SetGlobalVector(Rain, rain);", ""),
    ("not verified", "bat", 'fc /b "Assets\\SkyIsland\\skyisland_surface"', 'rem "Assets\\SkyIsland\\skyisland_surface"'),
    ("not listed", "manifest", "Assets/SkyIsland/skyisland_surface", "Assets/SkyIsland/other"),
    ("curtain not deployed", "bat", "moonwatch_curtain skyisland_curtain)", "moonwatch_curtain)"),
    ("curtain not listed", "manifest", "Assets/arenas/skyisland_curtain", "Assets/arenas/other_curtain"),
    ("live global in curtain", "surface", 'Look = Shader.PropertyToID("_SkyLook")', 'Look = Shader.PropertyToID("_SkyOther")'),
)


# 这些反例验证生成件与生产规则之间的关系，作者检查缺席时没有判据。
ARTIFACT_PROBES = {
    "uv": ("tiled mesh keeps uv", "mapped mesh loses uv", "wood tiled by world", "crystal ribs gone", "crystal lit flat", "stone reads uv"),
    "flocks": ("gulls stiff",),
    "blocks": ("root tip walk-through", "mill kerb walk-through", "loose stone walk-through"),
    "steps": ("door ramp gone", "door step pokes through", "sack climbable", "root step back", "pond corner open"),
    "footholds": ("half cover gone", "dock step pokes through", "dock terrace unreachable", "lookout ramp gone",
                  "lookout step pokes through", "lookout rail climbable"),
    "cloth": ("shadow left behind", "cloth glows", "cloth nailed down"),
    "curtain": ("live global in curtain",),
}


def main():
    code = load()
    results = run(code)
    skipped = {item.removesuffix(" SKIP (local-only)") for item in results if item.endswith(" SKIP (local-only)")}
    missing = {key for key in LOCAL if code[key] is None}
    partial = bool(skipped or missing)
    if partial:
        assert os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") == "1", "完整核验缺作者输入：" + ", ".join(sorted(skipped | missing))
    deferred = {label for check in skipped for label in ARTIFACT_PROBES.get(check, ())}
    rejected = 0
    for label, key, old, new in PROBES:
        if key in missing or label in deferred:
            continue
        assert old in code[key], "反向探针过期：" + label
        broken = dict(code)
        broken[key] = code[key].replace(old, new, 1)
        try:
            run(broken)
        except (AssertionError, ValueError):
            rejected += 1
            continue
        raise AssertionError("改坏了却没转红：" + label)
    print("SkyIslandSurfaceGuard: %s (%s, %d/%d probes rejected)" % (
        "PARTIAL" if partial else "PASS", ", ".join(results), rejected, len(PROBES)))
    return 2 if partial else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except AssertionError as error:
        print("SkyIslandSurfaceGuard: FAIL " + str(error))
        sys.exit(1)
