#!/usr/bin/env python3
"""ZhurongFlameStreamGuard — 祝融喷火器火流画面与手感的结构不变式（2026-11-29 第二轮）。

owner：喷火器应该是一连串的火；实机截图「火看着喷到了敌人，实际没打到」；「不依赖游戏已有的火焰粒子，做得更像喷火器」。
这几条结构不能退回去：

1. 不借官方火：喷流、余烟、燎火、开喷火球、引火苗全部贴 ZhurongFlameTextures 程序化生成的序列帧，
   预乘混合（BossRushFxBlend.Premultiplied：混合状态 One / OneMinusSrcAlpha，不开 _ALPHAPREMULTIPLY_ON）；
   贴图只在火焰特效建出来之后（主角手上拿着）生成，不喷时按帧预算推进、开喷时提高每帧预算仍按帧推进，从不当帧补完
   （CR-2026-11-29-003）；单独上传贴图、分批建层，首发复用共享火光，开火和碰撞事件不得推进生成。
2. 火头对齐判定：速度由限速模块压在「出口速度 × S(τ)」上（dampen = 1，不靠阻力），S(τ) = 0.06 + 0.94(1 − τ)²；
   火身寿命 = 判定飞行时间 ÷ FrontTau，出口速度 = 本层全程 ÷（寿命 × 曲线面积）；判定子弹到射程那一刻火身中心不超过射程的 0.85；
   可见扇面窄于判定扇面；火身 / 火芯不加噪声、不受重力、不自转；左右中独立收墙，只有官方真实撞点触发溅火。
3. 火流不断：火身 / 火芯走粒子系统自己的发射率（Unity 按出生时刻补位），沿速度拉长，序列帧随机起帧按固定帧率循环，新的画在前面。
4. 不像曳光弹：火星是世界空间一次性发射器，从火流后半段飘出，拉伸很小、向前慢。
5. 去掉枪感：绑定时把这把枪的枪模逐发后缩距离设为 0；出弹那一帧的后坐类镜头冲击被跳过，
   改为开喷期间的持续低震（低震自己发的冲击不被跳过）。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "Integration/NewWeapons/Zhurong/"


def read(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return None
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        return clean_source(fh.read())


def compact(text):
    return re.sub(r"\s+", "", text or "")


def body_of(source, signature):
    if source is None:
        return ""
    at = source.find(signature)
    if at < 0 or source.find(signature, at + 1) >= 0:
        return ""
    brace = source.find("{", at)
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return compact(source[brace + 1:i])
    return ""


def ordered(text, tokens):
    at = 0
    for token in tokens:
        found = text.find(token, at)
        if found < 0:
            return False
        at = found + len(token)
    return True


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    fx = read(BASE + "ZhurongFlameFx.cs")
    textures = read(BASE + "ZhurongFlameTextures.cs")
    runtime = read(BASE + "ZhurongRuntime.cs")
    patches = read(BASE + "ZhurongPatches.cs")
    materials = read("Common/Effects/BossRushFxMaterials.cs")
    missing = [name for name, text in (("ZhurongFlameFx.cs", fx), ("ZhurongFlameTextures.cs", textures), ("ZhurongRuntime.cs", runtime),
                                       ("ZhurongPatches.cs", patches), ("BossRushFxMaterials.cs", materials)) if text is None]
    if missing:
        print("FAIL ZhurongFlameStreamGuard\n  [File] 缺少 " + ", ".join(missing))
        return 1
    fx_compact = compact(fx)
    tex_compact = compact(textures)

    # 1. 不借官方火
    require("ZhurongOfficialFire" not in fx_compact and "ItemAssetsCollection" not in fx_compact and "muzzleFxPfb" not in fx_compact,
            "[贴图] 火焰特效不再借官方火焰材质")
    require("returntexture!=null?BossRushFxKit.GetMaterial(BossRushFxBlend.Premultiplied,texture,gain):null;"
            in body_of(fx, "private static Material Premultiplied(Texture2D texture, float gain)"), "[贴图] 火与烟走预乘材质")
    layers = body_of(fx, "private bool BuildLayers(int stage)")
    require(ordered(layers, ["Texture2DflameSheet=ZhurongFlameTextures.Flame;", "Texture2DsmokeSheet=ZhurongFlameTextures.Smoke;"]),
            "[贴图] 粒子层取 Mod 自己生成的火 / 烟序列帧")
    for token, message in (('smoke=CreateOneShotLayer("Smoke",Premultiplied(smokeSheet,', "余烟贴烟团"),
                           ('BuildBodySector(stage,Premultiplied(flameSheet,', "火身贴火团"),
                           ('core=CreateJetLayer("Core",Premultiplied(flameSheet,', "火芯贴火团"),
                           ('licks=CreateOneShotLayer("Licks",Premultiplied(flameSheet,', "燎火贴火团"),
                           ('SetMaterial(ignite,Premultiplied(flameSheet,', "预热后开喷火球贴火团"),
                           ('pilot=BossRushFxKit.CreateEmitter("Pilot",jetRoot,Vector3.zero,Premultiplied(flameSheet,', "引火苗贴火团")):
        require(token in layers, "[贴图] " + message)
    warm = body_of(fx, "private void WarmLayers(bool urgent)")
    require(ordered(warm, ["if(layersBuilt||root==null||layerBuildFrame==Time.frameCount)return;",
                           "layerBuildFrame=Time.frameCount;", "if(!ZhurongFlameTextures.Ready)",
                           "ZhurongFlameTextures.Build(urgent?ZhurongFlameTextures.FiringBuildBudgetMilliseconds:ZhurongFlameTextures.BuildBudgetMilliseconds);",
                           "return;", "layersBuilt=BuildLayers(layerStage++);"]), "[贴图] 持枪驱动按帧预热，每帧只执行贴图工作或创建一批粒子")
    cold = body_of(fx, "private void Build(Transform parent)")
    require(ordered(cold, ['MaterialglowDot=BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot,',
                            'ignite=CreateOneShotLayer("Ignite",glowDot,', 'SetEnvelope(ignite,ColdIgniteTint,IgniteBrightness,IgniteAlpha);']),
            "[贴图] 冷枪持有时已建共享火光发射器")
    require(ordered(body_of(fx, "internal void PlayIgnite(Vector3 muzzle, Vector3 aim)"),
                    ["if(ignite==null)return;", "Emit(ignite,muzzle+"]), "[贴图] 冷首发立即使用点火发射器")
    # 生产代码里不许再出现当帧补完：不传 0 预算，也不按条件切到 0 预算
    for source, label in ((fx, "ZhurongFlameFx"), (textures, "ZhurongFlameTextures")):
        flat = compact(source)
        require("ZhurongFlameTextures.Build(0" not in flat and "?0f:ZhurongFlameTextures." not in flat
                and "Build(0f)" not in flat, "[贴图] " + label + " 不当帧补完贴图")
    require(compact(textures).count("internalconstfloatFiringBuildBudgetMilliseconds=6f;") == 1, "[贴图] 开喷预算 6 毫秒")
    update = body_of(fx, "internal void Update(Vector3 muzzle, Vector3 aim, bool isFiring, bool useMolten, float range, float halfAngle, float groundY, float flameSpeed)")
    require("WarmLayers(isFiring);" in update and fx_compact.count("WarmLayers(") == 2,
            "[贴图] 仅持枪驱动推进预热（开喷仍按帧预算）")
    for name in ("internal void PlayIgnite(Vector3 muzzle, Vector3 aim)", "internal void PlayHit(Vector3 point)",
                 "internal void PlaySplash(Vector3 point, Vector3 normal)", "internal void PlayCutoff(Vector3 muzzle, Vector3 aim)"):
        event = body_of(fx, name)
        require(event and "WarmLayers(" not in event and "ZhurongFlameTextures.Build(" not in event,
                "[贴图] " + name.split("(")[0].split()[-1] + " 不生成贴图、不建层")
    tex_build = body_of(textures, "internal static bool Build(float budgetMilliseconds)")
    require("boolbudgeted=budgetMilliseconds>0f;" in tex_build and "(Time.realtimeSinceStartup-start)*1000f>=allowance)returnfalse;" in tex_build,
            "[贴图] 生成按每帧预算推进")
    require(ordered(tex_build, ["if(frame==uploadAfterFrame)returnfalse;", "if(frame!=budgetFrame)", "budgetSpentMilliseconds=0f;",
                                "allowance=budgetMilliseconds-budgetSpentMilliseconds;", "if(allowance<=0f)returnfalse;",
                                "finally", "budgetSpentMilliseconds+=(Time.realtimeSinceStartup-start)*1000f;"]),
            "[贴图] 同一帧多处调用共用一份预算")
    require(ordered(tex_build, ["FillRow(", "if(budgeted&&nextRow==size)", "uploadAfterFrame=Time.frameCount;", "returnfalse;",
                                "Texture2Dtexture=CreateTexture(", "if(budgeted)", "uploadAfterFrame=Time.frameCount;", "returnReady;"]),
            "[贴图] 逐行完成后让出一帧，单独上传并生成 mip")
    require("Texture2Dtexture=newTexture2D(size,size,TextureFormat.RGBA32,true,false);" in body_of(
        textures, "private static Texture2D CreateTexture(string name, int size, Color32[] pixels)"), "[贴图] sRGB 贴图带 mip")
    reset = body_of(textures, "internal static void ResetStaticCaches()")
    require("Object.Destroy(flame);" in reset and "Object.Destroy(smoke);" in reset and "stage=0;" in reset, "[贴图] 卸载时销毁两张贴图并丢掉进度")
    for token, message in (("h=(uint)ix*374761393u+(uint)iy*668265263u;", "噪声哈希与原型一致"),
                           ("h=(h^(h>>13))*1274126177u;", "噪声哈希与原型一致"),
                           ("internalconstintTiles=4;", "4×4 序列帧"),
                           ("privatestaticreadonlyfloat[]RampT={0f,0.14f,0.32f,0.52f,0.72f,0.88f,1f};", "温度色表节点与原型一致"),
                           ("inttileRowFromTop=Tiles-1-y/frameSize;", "第 0 帧在左上角")):
        require(token in tex_compact, "[贴图] " + message)
    mat_get = body_of(materials, "internal static Material Get(BossRushFxBlend blend, Texture texture = null)")
    require("Premultiplied=2" in compact(materials), "[贴图] 共享材质工厂有预乘混合")
    require('SetFloatIfPresent(material,"_SrcBlend",(float)(premultiplied?BlendMode.One:BlendMode.SrcAlpha));' in mat_get
            and 'material.DisableKeyword("_ALPHAPREMULTIPLY_ON");' in mat_get and 'EnableKeyword("_ALPHAPREMULTIPLY_ON")' not in mat_get,
            "[贴图] 预乘只靠混合状态，不开 _ALPHAPREMULTIPLY_ON")

    # 2. 火头对齐判定
    consts = {}
    for name in ("SpeedFloor", "FrontFraction", "BodyReach", "CoreReach", "BodyConeScale", "CoreConeScale"):
        found = re.search(r"privateconstfloat" + name + r"=([0-9.]+)f;", fx_compact)
        consts[name] = float(found.group(1)) if found else None
        require(found is not None, "[对齐] 缺常量 " + name)
    if None not in consts.values():
        require(consts["BodyReach"] * consts["FrontFraction"] <= 0.85,
                "[对齐] 判定子弹到射程那一刻，火身中心不超过射程的 0.85（火团半径补上其余）")
        require(consts["CoreReach"] < consts["BodyReach"] < 1.0, "[对齐] 火芯短于火身，火身全程短于射程")
        require(consts["BodyConeScale"] <= 0.7 and consts["CoreConeScale"] < consts["BodyConeScale"], "[对齐] 可见扇面窄于判定扇面")
    require("privateconstfloatCurveArea=SpeedFloor+(1f-SpeedFloor)/3f;" in fx_compact, "[对齐] 曲线面积 = ∫S")
    require("privatestaticreadonlyfloatFrontTau=SolveFrontTau(FrontFraction);" in fx_compact, "[对齐] FrontTau 由曲线解出")
    require("return(SpeedFloor*tau+(1f-SpeedFloor)*(1f-rest*rest*rest)/3f)/CurveArea;" in body_of(fx, "private static float TraveledFraction(float tau)"),
            "[对齐] 走过几成 = ∫₀^τ S ÷ 曲线面积")
    curve = body_of(fx, "private static AnimationCurve SpeedCurve()")
    require("newKeyframe(0f,1f,0f,-2f*(1f-SpeedFloor))" in curve and "newKeyframe(1f,SpeedFloor,0f,0f)" in curve,
            "[对齐] 速度曲线两端给准数值与斜率（Hermite 逐点等于二次式）")
    jet = body_of(fx, "private JetLayer CreateJetLayer(string name, Material material, int maxParticles, float minSize, float maxSize,")
    require(ordered(jet, ["limit.enabled=true;", "limit.limit=newParticleSystem.MinMaxCurve(1f,SpeedCurve());", "limit.dampen=1f;", "limit.drag=0f;"]),
            "[对齐] 限速模块把速度压在曲线上，不靠阻力")
    for token, message in (("noise", "不加噪声扰动"), ("gravityModifier", "不受重力"), ("SetSpin(", "不自转")):
        require(token not in jet, "[对齐] 火身 / 火芯" + message)
    require(ordered(update, ["floattravel=Mathf.Clamp(reach/Mathf.Max(1f,flameSpeed),MinTravelTime,MaxTravelTime);",
                             "floatlife=travel/FrontTau;", "floatspan=WallSpan(muzzle,aim,reach);",
                             "floatsectorSpan=i==1?span:WallSpan(muzzle,Quaternion.AngleAxis(layer.OffsetScale*cone,jetRoot.up)*aim,reach);",
                             "ApplyJetLayer(layer,reach,life,sectorSpan/reach,cone);", "ApplyJetLayer(core,reach,life,span/reach,cone);"]),
            "[对齐] 中心与两侧分别截寿命，侧向空路不会被中心墙剪掉")
    impact = body_of(runtime, "internal static void OnFlameImpact(Vector3 point, Vector3 normal)")
    require("PlaySplash(" not in update and "fx.PlaySplash(point,normal);" in impact,
            "[对齐] 仅官方弹体的真实撞点触发溅火")
    sample = body_of(fx, "private void RecordAimSample(float now, Vector3 muzzle, Vector3 aim, float span, float cone, float groundY, float speed, float dt)")
    require(ordered(sample, ["if(now<nextAimSampleTime||!(speed>0f))return;", "ArriveAt=now+span/speed,",
                             "Span=span,Cone=cone,GroundY=groundY,Delta=aimSampleDelta,Muzzle=muzzle,Aim=aim,Pending=true"]),
            "[对齐] 每笔记录按自己当时的方向与弹速计算到达时刻")
    arrived = body_of(fx, "private void PlayArrivedSamples(float time)")
    require(ordered(arrived, ["i<AimSampleCount&&arrivals<3;", "if(sample.Pending&&sample.ArriveAt<=time)",
                              "aimSamples[index].Pending=false;", "EmitGroundFire(landing,sample.GroundY,sample.Delta);",
                              "EmitEmbers(sample.Muzzle,sample.Aim,sample.Span,sample.Cone,sample.Delta);",
                              "EmitSmoke(sample.Muzzle,sample.Aim,sample.Span,sample.Cone,sample.Delta);"]),
            "[对齐] 地火、火星和余烟仅消费已到达的旧方向样本，每帧最多三笔")
    require(ordered(update, ["RecordAimSample(now,muzzle,aim,span,cone,groundY,flameSpeed,dt);", "PlayArrivedSamples(now);"]),
            "[对齐] 喷流持续登记与消费历史样本")
    require("privatestaticreadonlyintAimSampleCount=Mathf.CeilToInt(MaxTravelTime/AimSampleInterval)+2;" in fx_compact,
            "[对齐] 瞄准记录盖住最长飞行时间")
    require(ordered(body_of(fx, "private void SetEmitting(bool on)"), ["Array.Clear(aimSamples,0,aimSamples.Length);", "aimSampleHead=0;", "nextAimSampleTime=0f;"]),
            "[对齐] 开喷时清空瞄准记录")
    require("new" not in arrived, "[对齐] 查瞄准记录不分配")
    apply_jet = body_of(fx, "private void ApplyJetLayer(JetLayer layer, float reach, float life, float lifeScale, float cone)")
    require(ordered(apply_jet, ["floatspeed=layer.Reach*reach/(life*CurveArea);", "floatlayerLife=Mathf.Max(MinimumVisualLifetime,life*lifeScale);",
                                "main.startSpeed=speed;", "limit.limitMultiplier=speed;", "main.startLifetime=layerLife;"]),
            "[对齐] 出口速度 = 本层全程 ÷（寿命 × 曲线面积），限速上限同一个出口速度")
    require("floatangle=cone*layer.ConeScale;" in apply_jet and "shape.scale=newVector3(1f,flat,1f);" in apply_jet,
            "[对齐] 扇面按判定半角缩放，竖直方向压扁")
    tick = body_of(runtime, "internal static void Tick(ZhurongFlameDriver source)")
    require(ordered(tick, ["floatflameSpeed=agent.BulletSpeed*owner.GunBulletSpeedMultiplier;",
                           "fx.Update(muzzle,aim,firing,profile.Molten,range,halfAngle,owner.transform.position.y,flameSpeed);"]),
            "[对齐] 弹速与官方 ShootOneBullet 同一取法，并交给画面")

    # 3. 火流不断
    require(ordered(apply_jet, ["floatrate=firing&&life*lifeScale>MinimumVisualLifetime?layer.Rate:0f;", "emission.rateOverTime=rate;"]), "[连续] 火身 / 火芯走粒子系统自己的发射率")
    require("SetStretch(ps,velocityScale);" in jet and "SetLoopingSheet(ps,JetFps);" in jet, "[连续] 沿速度拉长、序列帧循环")
    require("renderer.sortMode=ParticleSystemSortMode.YoungestInFront;" in jet, "[连续] 新出的火画在前面")
    looping = body_of(fx, "private static void SetLoopingSheet(ParticleSystem ps, float fps)")
    require("sheet.timeMode=ParticleSystemAnimationTimeMode.FPS;" in looping and "sheet.startFrame=newParticleSystem.MinMaxCurve(0f," in looping,
            "[连续] 循环序列帧按固定帧率、随机起始帧")

    # 4. 火星不是喷流层
    require('embers=CreateOneShotLayer("Embers",' in layers, "[火星] 火星是世界空间一次性发射器")
    stretch = re.search(r"SetStretch\(embers,([0-9.]+)f\);", layers)
    require(stretch is not None and float(stretch.group(1)) <= 0.02, "[火星] 火星拉伸 ≤ 0.02（不拉成曳光弹那样的亮线）")
    embers = body_of(fx, "private void EmitEmbers(Vector3 muzzle, Vector3 aim, float span, float cone, float dt)")
    forward = re.search(r"Vector3velocity=aim\*UnityEngine\.Random\.Range\(([0-9.]+)f,([0-9.]+)f\)", embers)
    require(forward is not None and float(forward.group(2)) <= 6.0, "[火星] 火星向前的速度 ≤ 6 米 / 秒（远低于火流）")
    require("floatdistance=span*UnityEngine.Random.Range(" in embers, "[火星] 火星沿火流分布，而不是从喷口射出")

    # 5. 去掉枪感
    bind = body_of(runtime, "private static void Bind(CharacterMainControl player, ItemAgent_Gun gun)")
    require("DisableVisualRecoil(gun);" in bind, "[手感] 绑定时关这把枪的枪模后缩")
    recoil = body_of(runtime, "private static void DisableVisualRecoil(ItemAgent_Gun gun)")
    require("recoilDistanceField.SetValue(gun,0f);" in recoil, "[手感] 枪模后缩距离写 0")
    require('privateconststringRecoilDistanceField="_recoilDistance";' in compact(runtime), "[手感] 官方字段名 _recoilDistance")
    patches_compact = compact(patches)
    require('[HarmonyPatch(typeof(CameraShaker),"Shake")]' in patches_compact, "[手感] 镜头冲击前置")
    require("returnshakeType!=CameraShaker.CameraShakeTypes.recoil||!ZhurongRuntime.SuppressesShotShake;" in patches_compact,
            "[手感] 只跳过后坐类冲击，其余原样放行")
    require(ordered(patches_compact, ['[HarmonyPatch(typeof(ItemAgent_Gun),"TransToFire")]', "ZhurongRuntime.MarkShot(__instance);",
                                      '[HarmonyPatch(typeof(ItemAgent_Gun),"ShootOneBullet")]']),
            "[手感] TransToFire 前置登记出弹那一帧")
    mark = body_of(runtime, "internal static void MarkShot(ItemAgent_Gun gun)")
    require("ReferenceEquals(gun,agent)" in mark and "shotShakeFrame=Time.frameCount;" in mark, "[手感] 只登记主角手上绑定的那把祝融")
    suppress = compact(runtime)
    require("get{return!rumbling&&shotShakeFrame==Time.frameCount&&driver!=null;}" in suppress,
            "[手感] 只在出弹那一帧跳过，持续低震自己发的不跳过")
    rumble = body_of(runtime, "private static void Rumble(float now, Vector3 aim)")
    require(ordered(rumble, ["rumbling=true;", "CameraShaker.Shake(kick,CameraShaker.CameraShakeTypes.recoil);", "finally{rumbling=false;}"]),
            "[手感] 持续低震前后包住 rumbling 标记")

    if errors:
        print("FAIL ZhurongFlameStreamGuard")
        for error in errors:
            print("  - " + error)
        return 1
    print("PASS ZhurongFlameStreamGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
