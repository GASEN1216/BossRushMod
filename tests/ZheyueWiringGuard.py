#!/usr/bin/env python3
"""ZheyueWiringGuard — 折月（500522）与一截龙脊（500523）的接线不变式。节奏、伤害、打造条件的数由 tests/fixtures/Zheyue 实算。

1. 每帧搬人只走 ZheyueGround.Put：官方 CharacterMovement.SetPosition 每次都把角色物体关掉再打开，那一帧的角色更新整个丢掉，
   挥砍计时停走、动画打回起点（2026-12-22 隔离副本实测撞过：左键间隔从 0.37 秒变成 0.45 秒）。
2. 飞的时候不无敌：全目录不碰无敌和受击体；动作优先级是 Attack，翻滚随时能跳下来。
3. 收尾只有 OnStop 一处，操作和移动一定还回来，而且放在 finally 里；切图、换手、死亡都走 Scatter。
4. 官方那一刀只在突进接住时才标成已结算，别人拿着折月照走官方普通挥砍。
5. 停全场只给重劈和碎裂；快刀只停挨打的那只。飞的每一刀和碎裂不吃暴击。
6. 手上有了模型就把官方贴的图标纸片收起来，不然身上会多出一把剑。
7. 打造先造出剑再扣钱和材料；失败要把剑销毁、东西不动。注册、本地化、图标、掉落黑名单、静态缓存都要接上。
8. 官方视野跟着准星走，人穿过敌人以后敌人就看不见了：折痕还在、在飞、在碎时加大感知范围，用完一定收回。
9. 龙影照岚君的断面接（轴线过原点），不能按外框居中：角和骨刺都在框里，会接歪。
10. 两条长音（攒满悬着的、飞的时候往上爬的）随时收得掉：停顿、散掉、跳下来淡出，切图、死亡、卸载当场掐断。
"""
import io
import json
import os
import re
import sys
import wave

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = "Integration/NewWeapons/Zheyue/"
NAMES = ("Config", "Rules", "Ground", "Combat", "RideAction", "Controller", "AttackPatch", "FoldFx", "DragonFx",
         "ScreenFx", "HandVisual", "Textures", "Sound", "WeaponConfig", "Forge")


def read(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return ""
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        text = fh.read()
    return clean_source(text) if full.endswith(".cs") else text


def compact(text):
    return re.sub(r"\s+", "", text)


def body(source, signature):
    """唯一签名对应的方法体（去空白）；找不到或不唯一返回空串，由调用方判红。"""
    if source.count(signature) != 1:
        return ""
    start = source.index("{", source.index(signature))
    depth = 0
    for i in range(start, len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return compact(source[start + 1:i])
    return ""


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    src = dict((n, read(BASE + "Zheyue" + n + ".cs")) for n in NAMES)
    lost = [n for n in NAMES if not src[n]]
    if lost:
        print("FAIL ZheyueWiringGuard\n  缺少 Zheyue" + ".cs / Zheyue".join(lost) + ".cs")
        return 1
    flat = dict((n, compact(src[n])) for n in NAMES)
    whole = "".join(flat.values())

    # 1 搬人
    put = body(src["Ground"], "internal static void Put(CharacterMovement mover, Vector3 at)")
    require(put == "mover.SetPositionAndRotation(at,mover.transform.rotation,false);", "[搬人] Put 只能用 SetPositionAndRotation，不更新地面")
    for name in ("Controller", "RideAction", "Combat", "Ground"):
        require(not re.search(r"[mM]over\.SetPosition\(|ForceSetPosition\(|(?:player|dashPlayer|characterController)\.SetPosition\(", flat[name]),
                "[搬人] Zheyue%s 不能用官方 SetPosition 逐帧搬人" % name)
    require("ZheyueGround.Put(dashMover,to);" in body(src["Controller"], "private void TickDash(float dt)"), "[搬人] 突进要走 ZheyueGround.Put")
    require("ZheyueGround.Put(mover,at);" in body(src["RideAction"], "private void Put(CharacterMainControl player, Vector3 at)"), "[搬人] 飞行要走 ZheyueGround.Put")

    height = re.search(r"Clear=([0-9.]+)f", flat["Ground"])
    require(height is not None and 0.25 <= float(height.group(1)) <= 0.32 and "Vector3.up*(Clear+radius)" in flat["Ground"],
            "[搬人] 身子离地不到一步高（官方 stepOffset 0.25 米）的地方就要算挡，不然突进会从矮墙上过去")

    # 2 不无敌
    require(not re.search(r"[Ii]nvincib|mainDamageReceiver", whole), "[不无敌] 折月不能碰无敌或受击体（owner 2026-12-22）")
    require("overrideActionPrioritiesActionPriority(){returnActionPriorities.Attack;}" in flat["RideAction"], "[跳出] 飞行优先级要是 Attack，翻滚才顶得掉")

    # 3 收尾
    stop = body(src["RideAction"], "protected override void OnStop()")
    require("finally{Loose(player,mover,false);}" in stop and "owner.RideClosed(this,clock>=ends);" in stop, "[收尾] OnStop 要在 finally 里还回移动，再通知控制器")
    loose = body(src["RideAction"], "internal static void Loose(CharacterMainControl player, CharacterMovement mover, bool loose)")
    require("player.movementControl.MovementEnabled=!loose;" in loose and "mover.collider.enabled=true;" in loose, "[收尾] Loose 要还回移动、碰撞体一直留着")
    scatter = body(src["Controller"], "private void Scatter(bool hard)")
    require(scatter.startswith("EndDash(false);") and "ride.StopAction();" in scatter, "[收尾] Scatter 要先收突进和飞行")
    require("Scatter(true);" in body(src["Controller"], "internal void OnSceneChanged()"), "[收尾] 切图要全收")
    # 瞄准键读的是绑在官方输入动作上的委托：切图不放下，上一张图的输入对象就被它一直拿着（2026-12-24 自审）。
    require("aimPressed=null;" in body(src["Controller"], "internal void OnSceneChanged()"), "[收尾] 切图要放下绑好的瞄准键委托")
    pressed = body(src["Controller"], "private bool Pressed()")
    require(pressed.startswith("if(aimPressed==null&&Time.unscaledTime>=nextResolve)")
            and "if(aimPressed==null)returnInput.GetMouseButtonDown(1);" in pressed
            and "catch{aimPressed=null;returnfalse;}" in pressed
            and not re.search(r"\bprivate\s+object\s+aim\b", src["Controller"]),
            "[右键] 瞄准键只留委托这一个状态：没绑上就读鼠标右键，调用抛错就放下重取，不再另存输入动作对象")
    require("Scatter(true);" in body(src["Controller"], "private void OnDestroy()"), "[收尾] 销毁要全收")
    update = body(src["Controller"], "private void Update()")
    require(update.startswith("ZheyueSound.Tick();if(!wasHolding&&breakClock<0f&&!ModBehaviour.CanRunGameplayRuntimeCached())return;")
            and "if(wasHolding)Scatter(!alive);if(!holding)return;" in update, "[门控] 没拿剑时看一眼就返回；换手要散掉折痕")

    # 4 官方挥砍
    patch = body(src["AttackPatch"], "public static void Postfix(CA_Attack __instance, bool __result)")
    require(patch.startswith("if(!__result)return;") and "player!=CharacterMainControl.Main)return;" in patch
            and "if(ZheyueController.TryDraw(player))Dealt(__instance)=true;" in patch, "[左键] 只有突进接住了才把官方那一刀标成已结算")

    require("if(Pressed())rideUntil=Time.time+ZheyueConfig.RideBuffer;if(Time.time<rideUntil&&TryRide(player))rideUntil=0f;" in update,
            "[右键] 冲刺途中按的右键要记一小会儿，不能吞掉")

    # 官方对丧尸乘这一项，读不到就是 0：命中了也没有伤害（龙息、祝融、龙铳都踩过）
    require('SetStat(stats,"DamageFactorToZombie",1f,false);' in flat["WeaponConfig"] and "edge.ZombieFactor=melee.DamageFactorToZombie;" in flat["Combat"]
            and "info.damageFactorToZombie=edge.ZombieFactor;" in flat["Combat"], "[丧尸] 丧尸倍率要写在剑上并带进每一下伤害，漏了就是 0")

    # 5 停顿与暴击
    require(flat["Controller"].count("ZheyueCombat.Stop(") == 2 and "ZheyueCombat.Stop(ZheyueConfig.HitStopHeavy);" in flat["Controller"]
            and "ZheyueCombat.Stop(ZheyueConfig.HitStopShatter);" in flat["Controller"], "[停顿] 停全场只许重劈和碎裂各一次")
    require("info.critRate=canCrit?edge.CritRate:0f;" in flat["Combat"] and "Hurt(player,edge,receiver,multiplier,cut==ZheyueCut.Dash,at,-dir)" in flat["Combat"]
            and "ZheyueRules.ShatterMultiplier(inside),false," in flat["Combat"], "[暴击] 只有左键吃暴击")

    # 6 手上的剑
    require("GetComponentsInChildren<SpriteRenderer>(true))card.enabled=false;" in body(src["HandVisual"], "private void Build()"), "[模型] 要收起官方贴的图标纸片")

    # 8 看得见
    require("Sense(alive&&(folds.Count>0||Riding||Breaking)?player:null);boolholding=" in update, "[看得见] 折痕还在、在飞、在碎时要加大感知范围，且换手后仍要判一次")
    require("Sense(null);" in scatter, "[看得见] 散场要收回感知范围")
    sense = body(src["Controller"], "private void Sense(CharacterMainControl player)")
    require('RuntimeStatModifierTracker.RemoveAll(sense,"Zheyue");' in sense and '"SenseRange",ZheyueConfig.SenseMore' in sense, "[看得见] 感知范围要走共享修正记账，能原样撤回")

    # 9 龙影
    weave = body(src["DragonFx"], "private Mesh Weave(Mesh body, Mesh tail, float size, float neck, float end)")
    require(weave and "center" not in weave and "Girth(headMesh,0f)" in flat["DragonFx"] and "Girth(tailMesh,tailMesh.bounds.max.z)" in flat["DragonFx"],
            "[龙影] 要按颈口和尾根那一处的断面接，不能按外框居中")

    require(body(src["RideAction"], "protected override void OnUpdateAction(float deltaTime)").startswith("if(!Running)return;"),
            "[收尾] 从外面停掉以后官方还会再走一次动作，要先看一眼还在不在飞")

    # 10 声音：两条长音随时收得掉，不会在切图、死亡、跳下来以后接着响
    sound, closed = flat["Sound"], body(src["Controller"], "internal void RideClosed(ZheyueRideAction from, bool finished)")
    require("ZheyueSound.Tick();" in update.split("if(!wasHolding&&", 1)[0], "[声音] 长音的淡出要每帧走，且排在早返之前")
    require("ZheyueSound.Quiet(0.15f);if(!hard)return;ZheyueSound.Cut();" in scatter, "[声音] 散场要收长音，切图、死亡、卸载要当场掐断")
    require("if(finished)ZheyueSound.Quiet(0.25f);elseZheyueSound.Fade();" in closed, "[声音] 没有重劈的收剑和半路跳下来都要收长音")
    require('internalstaticvoidHold(){bed.Release(0.25f);Play("hold");}' in sound and "Quiet(0.2f);Play(\"fade\");" in sound
            and 'Play("sheath");full.Release(0.4f);bed.Start();' in sound, "[声音] 停顿、散掉、收剑这三处要把上一条长音让出来")
    require("internalstaticvoidResetStaticCaches(){Cut();" in sound, "[声音] 清缓存时要先掐断长音")
    script = read("tools/gen_zheyue_sfx.py")
    for name, seconds in re.findall(r'new Voice\("(\w+)", ([\d.]+)f\)', src["Sound"]):
        path = os.path.join(ROOT, "Assets", "Sounds", "NewWeapons", "zheyue_%s.wav" % name)
        if os.path.isfile(path):       # 资源不进公开仓库，干净签出里没有
            with wave.open(path) as w:
                require(abs(w.getnframes() / w.getframerate() - float(seconds)) < 0.03, "[声音] zheyue_%s 的长度和代码里写的对不上" % name)
        require('"zheyue_%s.wav"' % name in script, "[声音] 生成脚本里没有 " + name)

    # 7 打造、登记
    forge = body(src["Forge"], "private void Forge()")
    require(0 <= forge.find("InstantiateSync(ZheyueConfig.TypeId)") < forge.find("paid=EconomyManager.Pay(Price(true),true,true);") < forge.find("ItemUtilities.SendToPlayer(sword);")
            and "if(!paid){if(sword!=null)sword.DestroyTree();" in forge, "[打造] 先造剑、再扣钱和材料、最后给；没付成要销毁剑")
    require("UnlockFormula(" not in whole and "SavesSystem." not in whole, "[打造] 不写官方存档键")
    require("ZheyueForge.RegisterHost(" in compact(read("Integration/Reforge/GoblinReforgeInteractable.cs")), "[打造] 叮当整理选单时没有报到")
    sync = body(src["Forge"], "private void Sync()")
    require(sync and "talking" not in sync and "return!talking&&" in body(src["Forge"], "internal bool CanForge"),
            "[打造] 对白期间保留组内选项，只暂停交互")
    runtime = read("Integration/NewWeapons/Common/NewWeaponRuntime.cs")
    flat_runtime = compact(runtime)
    for name in ("Controller", "Combat", "Sound", "Textures"):
        require("Zheyue%s.ResetStaticCaches();" % name in flat_runtime, "[缓存] NewWeaponRuntime 没有清 Zheyue%s" % name)
    require("ZheyueController.EnsureCreated();" in flat_runtime and "ZheyueController.DestroyInstance();" in flat_runtime, "[缓存] 控制器的建立和销毁没有接上")
    registry = compact(read("Integration/BossRushDynamicItemRegistry.cs"))
    content = compact(read("Integration/Items/ItemContentRegistry.cs"))
    for token, item in (("EnsureRuntimeRegistration", "Zheyue"), ("EnsureSpineRegistration", "DragonSpine")):
        require("ZheyueWeaponConfig.%s()" % token in registry, "[登记] 动态注册表缺少 %s" % token)
        require("BossRushItemIds." + item in registry + content, "[登记] 注册计划缺少 " + item)
    icons = compact(read("Integration/ModItemIcons.cs"))
    for name in ("zheyue", "dragon_spine"):
        require(name in icons, "[图标] ModItemIcons 没有登记 " + name)
    data = json.loads(read("Assets/Data/LootBlacklist.json") or "{}")
    listed = json.dumps(data)
    for type_id in ("500522", "500523"):
        require(type_id in listed, "[掉落] 掉落黑名单缺少 " + type_id)
    compiled = read("compile_official.bat")
    for name in NAMES:
        require("Zheyue\\Zheyue%s.cs" % name in compiled, "[编译] 清单缺少 Zheyue%s.cs" % name)

    if errors:
        print("FAIL ZheyueWiringGuard")
        for error in errors:
            print("  " + error)
        return 1
    print("PASS ZheyueWiringGuard: 搬人、不无敌、收尾、停顿、打造与登记都接上了")
    return 0


if __name__ == "__main__":
    sys.exit(main())
