"""StormLordGuard: 岚君（Integration/BossSignature/Storm/StormLord*.cs，2026-12-22 自由飞翔版）的接线与归还。

数值与几何由执行回归 BestiaryRules 的 StormLordTests 跑；Storm/ 目录的通用规矩（登记清单、只经 BossSignatureStrike 出伤害、
不 Shader.Find、不直接挪角色）在 StormBossGuard。本守卫只核源码结构，不证明画面与手感。

1. 缺模型就不刷：五件模型加飘带都在 Attach 里取，缺了抛异常；SpawnAsync 收掉那只角色并返回 null，不拿别的 .brcm 顶替。
2. 十四招一招不少：枚举里每一招都有自己的类；断招只认亮着的那一处、玩家方打的；不亮金光的招都标了断不了；断一次清零那一处的账。
3. 两个必杀一下倒走 ExecuteShare，只在到了血线、隔够时间放；判定用画圈画线的同一份；掐准翻滚由 BossSignatureStrike 统一放过。
4. 归还：OnDestroy 退订挨打事件、收招、收场子、收身体；镜头远近、暗场网格、甩下来的大件、纸月亮和三脚架的租约都在 Close 里还。
5. 官方确认死亡就记当趟击杀，常规退场与死亡同时触发时先处理死亡。变墨影（Ghost）、隐身（Veil）和关受击的招，被打断时都放回来。
6. 掉落不进尸体箱（会挂在半空），由收场时落在主角跟前，只发一次；最后打中哪一处要记到打死的那一下。
7. 不绑场地：岚君的代码里没有写死的坐标常量，也不认坝顶。
8. 量前面有没有墙不算它自己的身子和它甩下来的大件；挨一下之后隔一会儿才会再挨一下；游龙的转弯、扑咬走 StormLordRules 里测试跑的那一份。
9. 整条龙一个受击体、一串球：一枪、一刀（含断界戟）、一次爆炸只算一次；受击球在物理步里挪；打中哪一块按弹着点认；
   躺下时拦人的实心块放在半掩体那一层，不替它自己挡爆炸。
10. 必杀收尾人脚下不黑一下；碎件不开闭包、雨针分帧挂；风沟的小刮伤不占挨打间隔；挡风挡雨不拿它自己的身子算。
11. 接缝按 z 那一处的断面量（头上的角伸过颈口，按外框量会接歪）；官方风暴的紫烟开场关喷口、收场开回来；合眼被打断时眼里的光要回来；
    爪子按这一帧的身子收（按上一帧的收，前臂会被拉成长柱子）；
    部署脚本要带上岚君的每一件，缺一件它就刷不出来；飘带不进图标包，按散图读。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
STORM = ROOT / "Integration" / "BossSignature" / "Storm"


def read(name):
    return " ".join(clean_source((STORM / name).read_text(encoding="utf-8-sig")).split())


def body(src, signature):
    at = src.find(signature)
    if at < 0:
        return ""
    start = src.index("{", at) + 1
    end, depth = start, 1
    while depth and end < len(src):
        depth += (src[end] == "{") - (src[end] == "}")
        end += 1
    return src[start:end - 1]


def main():
    errors = []

    def need(ok, label):
        if not ok:
            errors.append(label)

    def ordered(src, tokens, label):
        at = -1
        for t in tokens:
            at = src.find(t, at + 1)
            if at < 0:
                errors.append("%s，断在: %s" % (label, t))
                return

    lord, arena, shape, host, shell = (read(n) for n in ("StormLord.cs", "StormLordArena.cs", "StormLordBody.cs", "StormLordHost.cs", "StormShell.cs"))
    rules = read("StormLordRules.cs")
    moves = " ".join(read("StormLordMoves%s.cs" % n) for n in "ABCD")

    # 1. 缺模型就不刷
    need('PartFiles = { "", "", "", "", "" }' in shape or shape.count("PartFiles") >= 3, "1 五件模型的清单不见了")
    attach = body(shape, "internal static StormLordBody Attach(")
    need("throw new InvalidOperationException(" in attach, "1 缺飘带要抛异常")
    need("BestiaryBodyAssets.AcquireColliderFile(Folder + PartFiles[i] +" in shape and shape.count("AcquireColliderFile(") == 1 and "AcquireFile(" not in shape,
         "1 身体只用岚君自己那五件，不拿别的模型顶替")
    spawn = body(host, "internal static async UniTask<StormLord> SpawnAsync(")
    failed = spawn[spawn.find("catch (Exception e)"):]
    ordered(failed, ["shell.Discard();", "Debug.LogError(", "return null;", "spawning = false;"], "1 刷不出来要收干净并报错")
    borrow = body(shell, "internal static async UniTask<StormShell> BorrowAsync(")
    ordered(borrow[borrow.rfind("catch {"):], ["shell.Discard();", "throw;"], "1 借角色借到一半出错要自己收干净")
    ordered(body(shell, "internal void Discard()"), ["UnityEngine.Object.Destroy(Boss.gameObject)", "UnityEngine.Object.Destroy(Preset)"], "1 收掉借来的角色和 preset")
    begin = body(lord, "internal static StormLord Begin(")
    ordered(begin, ["lord.Body = StormLordBody.Attach(boss);", "lord.Arena = new StormLordArena(", "OnHurtEvent.AddListener(lord.Struck);", "lord.listening = true;", "Active = lord;", "Destroy(go); throw;"],
            "1 先装身体再搭场子，失败整套收掉")

    # 2. 断招
    struck = body(lord, "private void Struck(DamageInfo info)")
    need("ZombieModeDamageRuntime.IsPlayerSideAttack(from)" in struck, "2 只认玩家方打的")
    ordered(struck, ["if (Time.time < downUntil)", "return;", "if (spot == null || !Lands(spot.Part, info)) return;", "dealt[i] += BossKillPace.Raw(Boss.Health, info);", "dealt[i] = 0f;", "spot.Shatter();", "Topple();"], "2 断招只认亮着的那一处")
    lands = body(lord, "private bool Lands(")
    need("info.toDamageReceiver == null || part == StormLordPart.Claw && GlowPaw < 0" in lands and "StormLordRules.Lands(" in lands, "2 爪子的金光灭了就不再攒，判定走测试跑的那一份")
    names = re.findall(r"\b([A-Z]\w+)\b", body(rules, "internal enum StormLordCast"))
    need(len(names) == 14, "2 招式枚举应有十四招，现在 %d" % len(names))
    lit = re.findall(r"case StormLordCast\.(\w+):", body(rules, "internal static StormLordPart PartOf("))
    make = body(lord, "private static StormLordMove Make(")
    for name in names:
        cls = body(moves, "internal sealed class StormLord%s : StormLordMove" % name)
        need(bool(cls), "2 缺招式类 StormLord%s" % name)
        need("new StormLord%s()" % name in make, "2 Make 里没有 %s" % name)
        need(("internal override bool Breakable { get { return false; } }" in cls) == (name not in lit), "2 %s 亮不亮金光和断不断得了对不上" % name)
    need("current == null || current.Breakable" in body(lord, "internal void Stare()"), "2 纸月亮不打断断不了的招")

    # 3. 必杀
    need("BossSignatureStrike.Ultimate(Boss, BossSignatureRules.ExecuteShare, from)" in body(lord, "internal bool Execute("), "3 必杀一下倒")
    fight = body(lord, "private IEnumerator Fight()")
    ordered(fight, ["StormLordRules.Ultimate(Life, lastUltimate)", "BossSignatureRules.UltimateReady(ultimate >= 0 && ultimateAt > 0f, true, true, Time.time, ultimateAt)"], "3 到了血线、隔够时间才放必杀")
    need("StormLordRules.EyeKills(t, PlayerFrom(center))" in body(moves, "class StormLordEye :"), "3 合眼的判定用画月光的同一份")
    need("StormLordRules.NineKills(to.x, to.z, angle[i], offset[i])" in body(moves, "class StormLordNine :"), "3 九折的判定用画线的同一份")
    need(moves.count("L.Execute(") == 2 and moves.count("L.Glare(") == 2, "3 只有两个必杀一下倒，都亮朱砂眼光")

    # 4. 归还
    gone = body(lord, "private void OnDestroy()")
    for token in ("OnHurtEvent?.RemoveListener(Struck);", "current.Stop();", "spot.End(", "Arena.Close();", "Body.Dispose();", "Destroy(ownedPreset);", "Active = null;"):
        need(token in gone, "4 OnDestroy 缺: " + token)
    need("LevelManager.Instance != level) { Destroy(gameObject); return; }" in lord, "4 换关当场收掉")
    close = body(arena, "internal void Close() { if (closed)")
    for token in ("ReturnLens();", "dark.Close();", "Debris[i].Destroy();", "Sweep(0f, true);", "ReturnMoon();", "UnityEngine.Object.Destroy(root);"):
        need(token in close, "4 场子 Close 缺: " + token)
    moonback = body(arena, "private void ReturnMoon()")
    for token in ("UnityEngine.Object.Destroy(moonStand);", "if (moonLeased) { moonLeased = false; BestiaryBodyAssets.Release(); }", "if (tripodLeased) { tripodLeased = false; BestiaryBodyAssets.Release(); }"):
        need(token in moonback, "4 纸月亮拆掉时缺: " + token)
    need("ReturnMoon();" in body(arena, "private void TryMoon()"), "4 纸月亮立到一半出错要整套拆掉再来")
    back = body(arena, "private void ReturnLens()")
    need("camera.defaultFOV = homeFov;" in back and "camera.adsFOV = homeAds;" in back, "4 镜头远近还回去")
    need("for (; leases > 0; leases--) BestiaryBodyAssets.Release();" in body(shape, "internal void Dispose()"), "4 身体的租约全数归还")
    dark = body(arena, "internal sealed class StormLordDark")
    need("RenderPipelineManager.beginCameraRendering += " in dark and "RenderPipelineManager.beginCameraRendering -= " in dark, "4 暗场订阅相机渲染要能退订")
    need("Listen(false);" in body(dark, "internal void Close()"), "4 暗场 Close 里退订相机渲染")
    need("UnityEngine.Object.Destroy(own[i])" in body(shape, "internal void Dispose()"), "4 身体自建的材质要销毁")
    need(moves.count("Fx.Closing = () => Object.Destroy(own);") == 1, "4 悬雨的网格跟着演出一起销毁")

    # 5. 打断时放回来
    drop = body(lord, "private void Drop()")
    for token in ("current.Stop();", "Body.Ghost = Body.Veil = false;", "Body.SetHits(true);", "Body.ClawPlanted[side] = false;"):
        need(token in drop, "5 Drop 缺: " + token)
    update = body(lord, "private void Update()")
    ordered(update, ["catch (Exception e)", "Drop();", "falling = false;", "downUntil = 0f;", "if (dying) Pay();", "Destroy(gameObject);"], "5 出招出错以后还断得了招，收场出错也要补发掉落")
    need("if (slain || !lost && Boss.Health.IsDead) Die();" in update and "else if (lost) Leave();" in update, "5 没被打死就不见了的，飞走不发掉落")
    die = body(lord, "private void Die()")
    ordered(die, ["dying = true;", "ConfirmDeath();", "Drop();", "Body.LetGo();"], "5 倒下后确认击杀并关闭受击")
    need("lord.saveSlot = SavesSystem.CurrentSlot;" in begin and "boss.Health.OnDeadEvent.AddListener(lord.OnBossDead);" in begin
         and "Boss.Health.OnDeadEvent?.RemoveListener(OnBossDead);" in body(lord, "private void OnDestroy()")
         and body(lord, "private void OnBossDead(").strip() == "ConfirmDeath();", "5 岚君在官方死亡回调记击杀，收场退订")
    ordered(body(lord, "private void ConfirmDeath()"), ["if (slain) return;", "slain = true;", "LevelManager.Instance == level", "StormEnvoyHost.RecordDefeat(StormEnvoyHost.LordId, saveSlot)"], "5 岚君只记一次同一趟的击杀")
    for name in ("StormLordEye", "StormLordDecoy", "StormLordNine"):
        need("L.Body.SetHits(true);" in body(body(moves, "class %s :" % name), "protected override void Dropped()"), "5 %s 被打断时把受击放回来" % name)

    # 6. 掉落
    need("boss.dropBoxOnDead = false;" in borrow and "StormLord.Begin(shell.Boss, shell.Preset, stage, Broken, Shower)" in spawn, "6 掉落由收场时落在主角跟前")
    ascend = body(lord, "private IEnumerator Ascend()")
    need("Pay();" in ascend, "6 收场演到最后要发掉落")
    ordered(body(lord, "private void Pay()"), ["if (paid) return;", "paid = true;", "if (reward != null) reward(this, Floor(PlayerAt"], "6 掉落只发一次，落在主角跟前")
    need(lord.count("reward(this, Floor(") == 1, "6 掉落只在打赢时发")
    # 躺着、没亮金光时打死的也要记：记在这两个提前返回的前面
    ordered(struck, ["IsPlayerSideAttack(from)) return;", "if (info.toDamageReceiver != null) LastPart = PartHit(info);", "if (Time.time < downUntil)", "if (spot == null"], "6 最后打中哪一处没记全")
    need(lord.count("LastPart = ") == 2 and "StormLordRules.PartAt(" in body(lord, "private StormLordPart PartHit("), "6 打中哪一处走测试跑的那一份，别处不改它")

    # 7. 不绑场地
    for name in ("RoadY", "RoadNorth", "RoadSouth", "PerchJoint", "ClampRoad", "StormLordRules.West", "StormLordRules.East"):
        need(name not in lord + arena + shape + moves + rules + host, "7 又出现了写死的场地: " + name)
    need("Focus + Up *" in body(lord, "private void Cruise()"), "7 平时绕着主角飞")

    # 8. 量墙、挨打间隔、游龙
    need("if (!t.IsChildOf(Body.Root) && !Arena.Owns(t)) room = Mathf.Min(room, ahead[i].distance);" in body(lord, "internal float Room("), "8 量前面有没有墙要跳过自己的身子和甩下来的大件")
    hit = body(lord, "internal bool Hit(")
    ordered(hit, ["Time.time < sparedUntil", "BossSignatureStrike.Heavy(Boss, damage, 1f, from)", "sparedUntil = Time.time + StormLordRules.Spare;"], "8 挨一下之后隔一会儿才会再挨一下")
    need("Physics." not in read("StormLordMovesA.cs") + read("StormLordMovesC.cs"), "8 甩件、游龙、挂线这些量墙走 L.Room / L.Wall")
    chase = body(moves, "class StormLordChase :")
    need("StormLordRules.ChaseLunges(" in chase and "StormLordRules.ChaseTurns(" in chase, "8 游龙的转弯、扑咬要走测试跑的那一份")

    # 9. 一枪、一刀只算一次
    need(shape.count("AddComponent<DamageReceiver>()") == 1 and "BestiaryLairAct.Track(receiver, balls);" in shape, "9 整条龙只有一个受击体，登记给近战补丁")
    need("BestiaryLairAct.Untrack(hits, balls);" in body(shape, "internal void Dispose()"), "9 收身体时摘掉登记")
    need("private void FixedUpdate() { if (Body != null) Body.Fix(PlayerAt); }" in lord, "9 受击球在物理步里挪")
    need("FirstLayer(GameplayDataSettings.Layers.halfObsticleLayer.value)" in shape and "wallLayerMask" not in shape, "9 躺下时拦人的实心块不放在墙那一层：爆炸会被它自己挡掉")
    halberd = body(read("../../DragonKing/Weapons/FenHuangComboPatchesAndFx.cs"), "private static void DealHalberdDamage(")
    ordered(halberd, ["BestiaryLairAct.MeleeContactPosition(collider)", "System.Array.IndexOf(halberdDone, receiver, 0, done) >= 0", "continue;", "halberdDone[done++] = receiver;", "receiver.Hurt(damageInfo);"], "9 断界戟一挥只算一次")

    # 10. 暗场、每帧开销
    show = body(dark, "internal void Show(")
    ordered(show, ["if (radius > 0f && open <= 0f && level > 0.03f) { wanted = 0f; return; }", "center = where;"], "10 必杀收尾先带着亮处退干净")
    need("Func<" not in arena and "=> StormBossActor" not in moves, "10 碎件的判定不每帧开闭包")
    need("n < 60 && hung < Needles" in moves, "10 雨针分帧挂")
    need("L.Graze(StormLordRules.TrenchDamage," in moves, "10 风沟的小刮伤不占挨打间隔")
    need("BossSignatureStrike.Blocked(" not in moves, "10 挡风挡雨走 L.Wall：自己的身子不替主角挡")

    # 11. 新模型的接缝、紫烟、眼里的光
    need("Radius(mesh[Head], 0f)" in shape and "Mathf.Abs(v[i].z - z) > band" in body(shape, "private static float Radius(") and "bb.center" not in body(shape, "private static Mesh BuildTrunk("), "11 接缝按断面量，不按外框")
    need('Safe("smoke", ClearSmoke);' in arena and "jet.enabled = false;" in body(arena, "private void ClearSmoke()") and "jet.enabled = true;" in body(arena, "private void ReturnSmoke()")
         and "ReturnSmoke();" in body(arena, "internal void Close()"), "11 风暴的紫烟开场散、收场还")
    arm = body(shape, "private void Arm(int side)")
    ordered(arm, ["if (ClawTucked[side])", "Spine.Point(4.2f)", "Vector3.ClampMagnitude(ClawAt[side] - chest, TuckReach)", "else if (!ClawPlanted[side])", "Vector3.ClampMagnitude(ClawAt[side] - shoulder, PawReach)", "claw.SetPositionAndRotation("], "11 爪子在这一帧的身子摆好以后才收，前臂不拉长")
    ordered(body(shape, "internal void Step("), ["Spine.Step(", "Arm(side)"], "11 先摆身子再摆前臂")
    deploy = (ROOT / "tools" / "Deploy-BestiaryBodies.ps1").read_text(encoding="utf-8-sig")
    files = re.search(r"PartFiles = \{([^}]*)\}", shape)
    names = [n + ".brcm" for n in re.findall(r'"(\w+)"', files.group(1))] + ["ribbon.png"] if files else []
    listed = re.search(r"(?m)^\s*stormlord\s*=\s*@\(([^)]*)\)", deploy)
    need(len(names) == 6 and listed and sorted(re.findall(r"'([^']+)'", listed.group(1))) == sorted(names) and deploy.count("foreach ($name in $named[$id])") == 2, "11 部署脚本要带上岚君的每一件")
    need('ModSprites.GetUnpacked(Folder + "ribbon.png")' in shape and "ModSprites.Get(" not in shape, "11 飘带散装发布，要用 GetUnpacked 读；用 Get 正式版取不到，岚君刷不出来")
    need(moves.count("L.Body.EyeLight = 1f;") == 2, "11 合眼收尾和被打断时，眼里的光都要回来")

    if errors:
        print("StormLordGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormLordGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
