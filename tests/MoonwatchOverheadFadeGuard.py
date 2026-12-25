"""望月川头顶开圈与楼上剖切（2026-12-18）：接线、硬失败、按区门控、清理与部署。

owner 2026-12-18：「楼上二楼玩家看上去是悬空的」「进楼梯但是上面有建筑……以玩家为圆圈的透明圈圈」「加油站外面的顶上……
像官方那种透明圆圈」。官方 OcclusionFadeObject(Fade) 只认 SodaLit 系着色器，本图照官方语义自做（MoonwatchOverheadFade）：
  1. MoonwatchWorld 建好室内屋顶、登记夹巷后创建开圈 owner，楼上回调接进 RaidIndoorRoofs；每帧在 UpdateFeet 之后 Tick；
     退图先还原屋顶再清开圈。
  2. 包 / 着色器 / 区表不对当场抛（owner 2026-09-10 否决降级），只经 ResourceBundleLoader 读包。
  3. 不在区里、圈已收拢时每帧只比一次脚点就返回；查候选不做全场查找、不取实例材质（.materials 每次都复制一份，官方
     OcclusionFadeObject.Sync 就这样漏），退图销毁全部材质副本、全局开合量归零、卸包。
  4. 地形、水、副图、穹顶不开圈；可进的楼由 RaidIndoorRoofs 整栋收起（室外不切楼体，2026-11-07 裁定）。
     坝体楼梯井两侧没建内部几何，圈开时垫的暗色底板只在圈张开时启用、无碰撞、不投影，退图销毁。
  5. RaidIndoorRoofs 的楼上剖切默认关（回调为空、门槛 +∞），只有望月川设，潮闸镇 / 末班编组站 / 天空岛行为不变。
  6. 包随构建部署并登记发布清单；本机有着色器源时核对四个 pass 与 clip 读官方全局量、阴影不切。
"""
import json
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
FADE = "Moonwatch/MoonwatchOverheadFade.cs"
WORLD = "Moonwatch/MoonwatchWorld.cs"
ROOFS = "Common/World/RaidIndoorRoofs.cs"
SHADER = ROOT / "ArtSource/Moonwatch/fade/MoonwatchEnvironmentFade.shader"
errors = []


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    if not code:
        errors.append(path + " 缺少 " + signature)
        return ""
    return compact(code)


def need(cond, message):
    if not cond:
        errors.append(message)


def check_wiring():
    apply = body(WORLD, "internal void ApplyLayers(Vector3 spawn)")
    chain = ('Debug.Log("[Moonwatch] ROOF_PASSAGES " + MoonwatchPassages.Register(roofs) + "/" + MoonwatchPassages.Count); '
             'overhead = new MoonwatchOverheadFade(Root, roofs); roofs.UpperFloor = overhead.Section; '
             'roofs.UpperFloorAbove = MoonwatchOverheadFade.UpperFloorAbove;')
    need(apply.count(chain) == 1, WORLD + ": ApplyLayers 须在登记夹巷后创建开圈 owner 并接上楼上剖切回调")
    focus = body(WORLD, "internal void Focus(Vector3 feet, int revision, bool onRing)")
    need(focus.count("roofs.UpdateFeet(feet); overhead.Tick(feet);") == 1 and focus.count("overhead.Tick(") == 1,
         WORLD + ": Focus 须在 UpdateFeet 之后每帧 Tick 一次")
    dispose = body(WORLD, "public void Dispose()")
    need(dispose.count("if (roofs != null) roofs.Dispose(); if (overhead != null) overhead.Dispose();") == 1,
         WORLD + ": Dispose 须先还原屋顶（会撤剖切）再清开圈")
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    need(len(re.findall(r"^echo\(Moonwatch\\MoonwatchOverheadFade\.cs\s*$", bat, re.M)) == 1, "compile_official.bat 须登记 MoonwatchOverheadFade.cs")
    need(bat.count("for %%F in (moonwatch_fx moonwatch_anim moonwatch_fade moonwatch_surface moonwatch_greens.bytes) do (") == 1, "compile_official.bat 须部署 moonwatch_fade")
    manifest = json.loads((ROOT / "tools/resource_release_manifest.json").read_text(encoding="utf-8-sig"))
    need(manifest["bundles"].count("Assets/Moonwatch/moonwatch_fade") == 1, "tools/resource_release_manifest.json 须登记 Assets/Moonwatch/moonwatch_fade")


def check_owner():
    code = source(FADE)
    flat = compact(code)
    need('internal const string BundleFile = "moonwatch_fade";' in flat and
         'internal const string ShaderName = "BossRush/Moonwatch/EnvironmentFade";' in flat, FADE + ": 包名与着色器名")
    need("internal const float UpperFloorAbove = 2f;" in flat, FADE + ": 楼上门槛 2 m")
    need("private const float Reach = 7f, Release = 8.5f;" in flat, FADE + ": 换入 7 m、换回 8.5 m（圈只切到 5 m）")
    ctor = body(FADE, "internal MoonwatchOverheadFade(GameObject root, RaidIndoorRoofs roofs)")
    for token in ('if (!File.Exists(file)) throw new InvalidOperationException(',
                  "bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);",
                  "if (!bundle) throw new InvalidOperationException(",
                  "if (!shader) { Unload(); throw new InvalidOperationException(",
                  "if (!shader.isSupported) { Unload(); throw new InvalidOperationException(",
                  "if (error != null) { Unload(); throw new InvalidOperationException(error); }"):
        need(ctor.count(token) == 1, FADE + ": 包、着色器、区表不对须当场抛：" + token)
    need("AssetBundle.LoadFromFile" not in flat and "LoadFromMemory" not in flat, FADE + ": 只经 ResourceBundleLoader 读包")
    tick = body(FADE, "internal void Tick(Vector3 feet)")
    early = "if (!inZone && open <= 0f && swapped.Count == 0) return;"
    need(tick.count(early) == 1 and tick.index(early) < tick.find("Track(feet)"), FADE + ": 不在区里、圈已收拢须在查候选前返回")
    need(tick.startswith("if (disposed) return; if (!sampled || (feet - lastFeet).sqrMagnitude > .0004f)"), FADE + ": 每帧先只比脚点")
    track = body(FADE, "private void Track(Vector3 feet)")
    need("if (queried && (feet - lastQuery).sqrMagnitude < RequeryDistance * RequeryDistance && Vector3.Dot(view, lastView) > .999f) return;" in track,
         FADE + ": 脚点挪不到半米、镜头方向不变时不重查候选")
    for hot in (tick, track, body(FADE, "private void Consider(Candidate c)")):
        need("GetComponentsInChildren" not in hot and "GetRootGameObjects" not in hot, FADE + ": 每帧路径不得遍历场景")
    need(not re.search(r"\.materials\b|\.material\b", code), FADE + ": 不得取实例材质（.material / .materials 每次复制一份，会漏）")
    eligible = body(FADE, "private static bool Eligible(MeshRenderer renderer, Transform root, Transform visual)")
    for token in ('t.name == "Regions"', 't.name == "VIS_Water"', 't.name.EndsWith("_ground", StringComparison.Ordinal)',
                  '(t.name == "dome" || t.name == "dome_slit")', "m.GetFloat(RippleId) > .5f"):
        need(token in eligible, FADE + ": 地形、水、副图、穹顶不开圈：" + token)
    collect = body(FADE, "private void Collect(GameObject root, RaidIndoorRoofs roofs)")
    need("roofs.TryGetRoom(volume.name, out footprint, out roof)" in collect and "if (excluded.Contains(renderer) ||" in collect,
         FADE + ": 可进的楼 Roof 组不开圈（RaidIndoorRoofs 整栋收起）")
    dispose = body(FADE, "public void Dispose()")
    for token in ("RestoreAll();", "pair.Key.sharedMaterials = pair.Value;", "foreach (var m in circleCopies.Values) if (m) UnityEngine.Object.Destroy(m);",
                  "foreach (var m in sectionCopies.Values) if (m) UnityEngine.Object.Destroy(m);", "Shader.SetGlobalFloat(OpenId, 0f);", "Unload();"):
        need(dispose.count(token) == 1, FADE + ": 退图须还原材质、销毁副本、开合量归零、卸包：" + token)
    need(body(FADE, "private void Unload()") == "if (bundle) bundle.Unload(true);", FADE + ": 卸包连资源一起卸")
    # 坝体底板：圈开时才启用、不投影、无碰撞，退图销毁物体与材质
    backstop = body(FADE, "private void Backstop(GameObject root)")
    for token in ("UnityEngine.Object.Destroy(backstop.GetComponent<Collider>());", "renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;",
                  "backstop.SetActive(false);"):
        need(token in backstop, FADE + ": 坝体底板无碰撞、不投影、默认关：" + token)
    need("if (backstop && backstop.activeSelf != open > 0f) backstop.SetActive(open > 0f);" in tick, FADE + ": 坝体底板只在圈张开时启用")
    for token in ("if (backstop) UnityEngine.Object.Destroy(backstop);", "if (backstopMaterial) UnityEngine.Object.Destroy(backstopMaterial);"):
        need(dispose.count(token) == 1, FADE + ": 退图销毁坝体底板：" + token)


def check_roofs():
    flat = compact(source(ROOFS))
    need("internal Action<Renderer[], bool> UpperFloor;" in flat and "internal float UpperFloorAbove = float.PositiveInfinity;" in flat,
         ROOFS + ": 楼上剖切默认关（回调为空、门槛 +∞）")
    update = body(ROOFS, "internal bool UpdateFeet(")
    need("Room show = inside ?? FindDoorway(feet); Room section = null; if (inside != null && UpperFloor != null && "
         "feet.y - inside.Footprint.min.y >= UpperFloorAbove) { section = inside; show = null; }" in update,
         ROOFS + ": 只有设了回调且脚点高出本间底面门槛才改剖切")
    need("if (section != cut) { if (cut != null) UpperFloor(cut.Roof, false); cut = section; if (cut != null) UpperFloor(cut.Roof, true); }" in update,
         ROOFS + ": 剖切进出只经 cut 成对调用")
    need("if (cut != null && UpperFloor != null) UpperFloor(cut.Roof, false); cut = null; UpperFloor = null;" in body(ROOFS, "public void Dispose()"),
         ROOFS + ": 清理时撤掉剖切并断开回调")
    # 只有望月川设回调
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    for rel in re.findall(r"^echo\((\S+\.cs)\s*$", bat, re.M):
        rel = rel.replace("\\", "/")
        path = ROOT / rel
        if rel == WORLD or not path.is_file():
            continue
        if re.search(r"\.UpperFloor(Above)?\s*=", clean_source(path.read_text(encoding="utf-8-sig", errors="ignore"))):
            errors.append("楼上剖切只给望月川：" + rel)


def check_shader():
    if not SHADER.is_file():
        print("MoonwatchOverheadFadeGuard: SKIP shader source (local-only ArtSource 不在本签出)")
        return
    text = SHADER.read_text(encoding="utf-8")
    need('Shader "BossRush/Moonwatch/EnvironmentFade"' in text, "EnvironmentFade 着色器名")
    for name, mode in (("MoonwatchForward", "UniversalForward"), ("GBuffer", "UniversalGBuffer"),
                       ("ShadowCaster", "ShadowCaster"), ("DepthOnly", "DepthOnly")):
        need(re.search(r'Name "%s"\s*Tags \{ "LightMode"="%s" \}' % (name, mode), text) is not None, "EnvironmentFade 缺 pass " + name)
    for glob in ("float4 OC_CharacterPos;", "float4 OC_CharacterViewDir;", "float ViewRange;", "float ViewFadeRange;", "TEXTURE2D(FadeNoiseTexture);"):
        need(text.count(glob) == 1, "EnvironmentFade 须读官方全局量 " + glob)
    shadow = text[text.find('Name "ShadowCaster"'):text.find('Name "DepthOnly"')]
    depth = text[text.find('Name "DepthOnly"'):]
    cut = "MW_CUT(input.positionWS, input.positionCS);"
    need(text.count("#define MW_CUT(positionWS, positionCS) MoonwatchFadeClip(positionWS, positionCS)") == 1, "EnvironmentFade 的切口须接到开圈 / 剖切上")
    need(cut not in shadow and "MoonwatchFadeClip(" not in shadow, "EnvironmentFade 阴影 pass 不切（与官方 ShadowOnly 一致）")
    need(cut in depth, "EnvironmentFade 深度 pass 须与 GBuffer 同样切")
    need(text.count(cut) == 3, "EnvironmentFade 前向、GBuffer、深度各切一次")


def main():
    check_wiring()
    check_owner()
    check_roofs()
    check_shader()
    if errors:
        for e in errors:
            print("FAIL:", e)
        sys.exit(1)
    print("MoonwatchOverheadFadeGuard: PASS (overhead circle + upper-floor section wired, gated, cleaned, deployed)")


if __name__ == "__main__":
    main()
