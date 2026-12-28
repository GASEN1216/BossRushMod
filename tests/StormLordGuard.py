"""StormLordGuard: 岚君（Integration/BossSignature/Storm/StormLord*.cs，2026-12-22 自由飞翔版）的接线与归还。

数值与几何由执行回归 BestiaryRules 的 StormLordTests 跑；Storm/ 目录的通用规矩（登记清单、只经 BossSignatureStrike 出伤害、
不 Shader.Find、不直接挪角色）在 StormBossGuard。本守卫只核源码结构，不证明画面与手感。

1. 缺模型就不刷：六件模型、飘带、特效着色器包均在预备阶段取，缺一样就抛异常，不降级；SpawnAsync 收掉那只角色并返回 null，不拿别的 .brcm 顶替。
2. 十六招一招不少：枚举里每一招都有自己的类；断招只认亮着的那一处、玩家方打的；不亮金光的招都标了断不了；断一次清零那一处的账。
3. 两个必杀一下倒走 ExecuteShare，只在到了血线、隔够时间放；判定用画圈画线的同一份；掐准翻滚由 BossSignatureStrike 统一放过。
4. 归还：OnDestroy 退订挨打事件、收招、收场子、收身体；镜头远近、暗场网格、甩下来的大件、纸月亮和三脚架的租约都在 Close 里还。
5. 官方确认死亡就记当趟击杀，常规退场与死亡同时触发时先处理死亡。变墨影（Ghost）、隐身（Veil）和关受击的招，被打断时都放回来。
6. 掉落不进尸体箱（会挂在半空），由收场时落在主角跟前，只发一次；最后打中哪一处要记到打死的那一下。
   打赢以后，场上的大件赶在胜利的曲子起头之前一件件碎完，散成风那一下纸月亮收走，不留到拆场子时一帧没掉。
7. 不绑场地：岚君的代码里没有写死的坐标常量，也不认坝顶。
8. 量前面有没有墙不算它自己的身子和它甩下来的大件；挨一下之后隔一会儿才会再挨一下；游龙的转弯、扑咬走 StormLordRules 里测试跑的那一份。
9. 整条龙一个受击体、一串球：一枪、一刀（含断界戟）、一次爆炸只算一次；受击球在物理步里挪；打中哪一块按弹着点认；
   躺下时拦人的实心块放在半掩体那一层，不替它自己挡爆炸。
10. 必杀收尾人脚下不黑一下；碎件不开闭包、雨针分帧挂；风沟的小刮伤不占挨打间隔；挡风挡雨不拿它自己的身子算。
11. 接缝按 z 那一处的断面量（头上的角伸过颈口，按外框量会接歪）；官方风暴的紫烟开场关喷口、收场开回来；合眼被打断时眼里的光要回来；
    爪子按这一帧的身子收（按上一帧的收，前臂会被拉成长柱子）；
    部署脚本要带上岚君的每一件，缺一件它就刷不出来；飘带不进图标包，按散图读。
    疑影铺在地上的剪影关着建，等 Stain 给了浓淡才亮：开着建，起手头一帧脚下闪一整条纯白的龙。
    头伸进官方给主角挖的那个洞里会溶掉，眼里的光按同一个洞跟着淡；成了墨影照旧亮着。
    翅尖一帧甩过头就停下不拖光，等旧的散完；换地方重新出现的头一帧不算甩。翅尖、尾巴尖的拖光起头收尖，往回折就换一支笔。
    暴洪的红圈不画到人身上，灰和水沫让开安全的缺口；断招的星芒不让地面切掉下半截。
12. 画的就是打的：鸢线割下去那一瞬画的是刚割的那一套；掠顶的身子和尾巴走 StormLordRules 的同一条路程；
    犁风的沟按趟数开数组；珠子落点的提前量走测试跑的那一份；连招的概率按段走。
13. 连携（2026-12-24）：哪几招连着放只看 StormLordChain；上一招让出身子以后还在演的那一半（余招）不许再动身子，
    打断、收场、换关时跟着一起停；自己建网格的招（雨针、地上的剪影）收掉以后要接着画到淡干净，统一的淡出不管网格；缺口冲撞、龙卷截路、雷占帆洞、身子挡雨的判定都走测试跑的那一份。
14. 天色与声音（2026-12-24）：它在场时光照钉在雨天白昼、再罩一层冷青，走了都还；冷青不带让人失温的那一项。
    招式的声音只走 StormLordSound（挪到主角跟前放，远处才听得见），每种响动都有落地的声、用到的文件都在；
    两段配乐登记过、倒下就停；循环声和曲子在 OnDestroy 里收掉。
"""

from pathlib import Path
import json
import os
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
    rules, rig, vfx = read("StormLordRules.cs"), read("StormLordRig.cs"), read("StormLordVfx.cs")
    moves = " ".join(read("StormLord%s.cs" % n) for n in ("MovesA", "MovesB", "MovesC", "MovesD", "Flood", "Cyclone"))

    # 1. 缺模型就不刷
    need('PartFiles = { "", "", "", "", "", "" }' in shape or shape.count("PartFiles") >= 3, "1 六件模型的清单不见了")
    attach = body(shape, "internal async UniTask PrepareAsync(")
    need("throw new InvalidOperationException(" in attach, "1 缺飘带要抛异常")
    need("BestiaryBodyAssets.AcquireColliderFile(Folder + PartFiles[i] +" in shape and shape.count("AcquireColliderFile(") == 1 and "AcquireFile(" not in shape,
         "1 身体只用岚君自己那六件，不拿别的模型顶替")
    spawn = body(host, "internal static async UniTask<StormLord> SpawnAsync(")
    warm = body(host, "internal static async UniTask WarmAsync(")
    need("await SpawnAsync(stage, current, true);" in warm, "1 预备与召唤共用装配和归还路径")
    session = read("../../../Moonwatch/MoonwatchSession.cs")
    ordered(session, ["warmLord = StormLordHost.CanMeet()", "if (warmLord)", "StormLordHost.WarmAsync(", "task.GetAwaiter().GetResult();", "navigationReady = true;"], "1 仅在能遇到岚君时于读条内完成预备")
    bell = read("../../NewWeapons/StormArms/StormBell.cs")
    ordered(body(bell, "private async UniTaskVoid Ring("), ["UniTask.Delay(1600)", "await StormLordHost.WarmAsync(", "await echo;", "if (!CanSummon()) return;", "await StormLordHost.SpawnHereAsync(CanSummon)"], "1 再次摇铃利用回声等待，交接前仍须复核")
    prepare = body(host, "private static async UniTask PrepareAsync(")
    ordered(prepare, ["await parts.PrepareAsync(still);", "await StormShell.BorrowAsync(", "if (!still()) throw new OperationCanceledException();", "new StormLordBody(shell.Boss, parts);", "parts = null;", "standby.Body = body;", "body.SetHits(false);", "body.Root.gameObject.SetActive(false);", "body.Prime(at);", "standby.Arena = new StormLordArena(", "shell.Discard();", "parts?.Dispose();"], "1 借壳前备齐资源，未交接的资源由预备任务归还")
    ordered(spawn, ["if (!Still()) return null;", "if (!standby.Prepared)", "await PrepareAsync(standby, Still);", "if (!Still() || standby == null || !standby.Prepared) return null;", "if (prepareOnly)", "standby = null;", "return null;", "shell.Activate(", "await UniTask.NextFrame();", "if (!Still() || standby == null || !standby.Prepared || CharacterMainControl.Main == null) return null;", "StormLord.Begin(", "shell.ShowHealth();"], "1 预备不唤醒，正式出场分帧并复查原铃和场景")
    ordered(body(shell, "internal void Activate("), ["Boss.Health.SetInvincible(true);", "Boss.gameObject.SetActive(true);"], "1 唤醒帧不接受伤害")
    holder = body(host, "class StormLordStandby :")
    ordered(body(holder, "internal void Clear("), ["Arena?.Close();", "Arena = null;", "Body?.Dispose();", "Body = null;", "Shell?.Discard();", "Shell = null;"], "1 释放未使用的整套预备资源")
    need(body(holder, "private void OnDestroy()").strip() == "Clear();", "1 场景销毁要释放预备资源")
    need("await UniTask.NextFrame();" in shape and "if (!current()) throw new OperationCanceledException();" in body(shape, "private static async UniTask Next(")
         and "parts.Dispose();" in shape and "BestiaryBodyAssets.Release();" in shape, "1 跨帧准备中断时不能遗留租约")
    failed = spawn[spawn.find("catch (Exception e)"):]
    ordered(failed, ["Debug.LogError(", "return null;", "spawning = false;", "standby.Clear();"], "1 刷不出来要收干净并报错")
    borrow = body(shell, "internal static async UniTask<StormShell> BorrowAsync(")
    ordered(borrow[borrow.rfind("catch {"):], ["shell.Discard();", "throw;"], "1 借角色借到一半出错要自己收干净")
    ordered(body(shell, "internal void Discard()"), ["UnityEngine.Object.Destroy(Boss.gameObject)", "UnityEngine.Object.Destroy(Preset)"], "1 收掉借来的角色和 preset")
    begin = body(lord, "internal static StormLord Begin(")
    ordered(begin, ["lord.Body = standby.Body;", "standby.Body = null;", "lord.Arena = standby.Arena;", "standby.Arena = null;", "lord.Arena.Open(lord);", "OnHurtEvent.AddListener(lord.Struck);", "lord.listening = true;", "standby.Shell = null;", "Active = lord;", "Destroy(go); throw;"],
            "1 先装身体再搭场子，失败整套收掉")

    ordered(body(lord, "private void Update()"), ["if (Time.frameCount == startedFrame) return;", "Body.Step(Time.time, Dt);", "Body.Root.gameObject.SetActive(true);"], "1 首个真实姿态完成后才让模型可见")

    # 2. 断招
    struck = body(lord, "private void Struck(DamageInfo info)")
    need("ZombieModeDamageRuntime.IsPlayerSideAttack(from)" in struck, "2 只认玩家方打的")
    ordered(struck, ["if (Time.time < downUntil)", "return;", "if (spot == null || !Lands(spot.Part, info)) return;", "float raw = BossKillPace.Raw(health, info);", "ApplyPartDamage(health, raw, StormLordRules.GlowFactor);", "dealt[i] += raw;", "dealt[i] = 0f;", "spot.Shatter();", "Topple();"], "2 断招只认亮着的那一处")
    lands = body(lord, "private bool Lands(")
    need("info.toDamageReceiver == null || part == StormLordPart.Claw && GlowPaw < 0" in lands and "StormLordRules.Lands(" in lands, "2 爪子的金光灭了就不再攒，判定走测试跑的那一份")
    names = re.findall(r"\b([A-Z]\w+)\b", body(rules, "internal enum StormLordCast"))
    need(len(names) == 16, "2 招式枚举应有十六招，现在 %d" % len(names))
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
    for name, sweep in (("Flood", "WaveContact"), ("Cyclone", "CycloneContact")):
        move = body(moves, "class StormLord" + name + " :")
        # 自己建网格的招自己收；只用特效库的，网格由 StormLordPane 跟着物体一起销毁
        need("StormLordRules." + sweep + "(" in move and "L.Hit(" in move and ("Fx.Closing = ReleaseMeshes;" in move or "new Mesh" not in move and "private void OnDestroy() { if (own != null) Destroy(own); }" in vfx),
             "3 " + name + " 要衔接扫过判定、护甲伤害和动态网格回收")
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
    need("parts.Dispose();" in body(shape, "internal void Dispose()") and "for (; leases > 0; leases--) BestiaryBodyAssets.Release();" in body(shape, "public void Dispose()"), "4 身体的租约全数归还")
    dark = body(arena, "internal sealed class StormLordDark")
    need("RenderPipelineManager.beginCameraRendering += " in dark and "RenderPipelineManager.beginCameraRendering -= " in dark, "4 暗场订阅相机渲染要能退订")
    need("Listen(false);" in body(dark, "internal void Close()"), "4 暗场 Close 里退订相机渲染")
    need("UnityEngine.Object.Destroy(own[i])" in body(shape, "internal void Dispose()"), "4 身体自建的材质要销毁")
    need(moves.count("Fx.Closing = () => Object.Destroy(own);") == 1, "4 悬雨的网格跟着演出一起销毁")
    # 演出收掉以后 Draw 不再跑，统一的淡出只管图片、线、粒子和灯：自己建网格的招不接着画，网格就定在原地，再一帧没掉
    show = read("StormBossFx.cs")

    def lets_go(move):
        """接了 After，而且里面真的动了东西；写个空的不算。"""
        at = move.find("Fx.After = ")
        return at >= 0 and any(k in move[at:at + 420] for k in ("Shed(", "Slab.position", ".Paint(", "Fans(", "Draw(dt)", "Stain("))

    need(body(show, "protected override void OnEnding()").strip() == "try { if (After != null) gameObject.AddComponent<StormBossAfter>().Draw = After; } catch (Exception) { }", "13 收掉演出时没接上淡出，或者挂不上时会挡住后面的收场")
    ordered(body(show, "internal sealed class StormBossAfter :"), ["left = Mathf.MoveTowards(left, 0f, dt * Rate);", "try { Draw(dt, left); }", "Destroy(gameObject);"], "13 收掉以后接着画，画不下去就当场收掉")
    for name in re.findall(r"internal sealed class (StormLord\w+) : StormLordMove", moves):
        move = body(moves, "class %s :" % name)
        if "AddComponent<MeshRenderer>" in move or "Body.Silhouette(" in move:
            need(lets_go(move), "13 %s 自己建了网格，被打断时没人把它淡掉" % name)
    need("thing.localScale *= left / (left + dt * StormBossAfter.Rate);" in body(show, "internal static void Shed("), "13 掉下去的实物要跟着淡出一起缩没")
    lairs = " ".join(read("StormLairMoves%s.cs" % n) for n in "ABC")
    for name in re.findall(r"internal sealed class (\w+) : StormBossMove", lairs):
        move = body(lairs, "class %s :" % name)
        if name == "IceRidge":
            ordered(body(move, "protected override IEnumerator Run()"), ["Land();", "spikes[i].gameObject.SetActive(true);"], "13 冰脊先算落地再冒头：冒出来以后打断不收它，自己碎")
        elif "AddComponent<MeshRenderer>" in move or "CopyPart(" in move or "new BossFxFan(" in move:
            need(lets_go(move), "13 %s 手里有实物或地上铺着扇面，被打断时没人收它" % name)
    envoys = " ".join(read("StormEnvoy%s.cs" % n) for n in ("Anchor", "Derail", "Longsail"))
    for name in re.findall(r"internal sealed class (\w+) : StormEnvoyMove", envoys):
        move = body(envoys, "class %s :" % name)
        if any(k in move for k in ("AddComponent<MeshRenderer>", "CopyPart(", "new BossFxFan(", "new StormEnvoyLamp(")):
            need(lets_go(move), "13 %s 地上铺着扇面或手里提着灯，被打断时没人收它" % name)
    need("ink.Paint(BossSignatureFx.Ink, shade * left, 1f, 0f); heat.Paint(fire, glow * left, 1f, 0f);" in body(lairs, "private void Fans(float left)"), "13 添煤的两层扇面要按剩几成淡")
    away = body(lord, "private IEnumerator Away()")
    # Scatter 的零点收月亮，之前 1.1 秒就开始砸箱子。提前调用会从 2.2 秒起就拆场。
    need(away.count("Arena.Scatter(") == 1
         and "if (t >= seconds - 1.2f) Arena.Scatter(t - (seconds - 0.2f));" in away,
         "13 飞走时只在最后 1.2 秒逐件收箱子，纸月亮在拆场前 0.2 秒收走")
    ordered(away, ["const float seconds = 4.5f;", "for (float t = 0f; t < seconds; t += Dt)",
                   "Arena.Scatter(", "yield return null;"], "13 飞走时每帧最多收一件")
    rain = body(moves, "class StormLordRain :")
    need("Fx.After = (dt, left) => { limp = true; ebb = left; Draw(dt); };" in rain and "if (limp) { p.y -= sunk;" in rain and "? 0f : here) * ebb;" in rain and "? 0f : ebb * here * spin" in rain, "13 悬雨被打断时雨针要掉下来、连落影一起淡")
    need("L.Body.Stain(parts[i][k], shade[i] * left);" in body(moves, "class StormLordDecoy :") and "shade[i] = 0.55f * show;" in body(moves, "class StormLordDecoy :"), "13 疑影演到一半它倒下，地上的剪影要跟着淡")

    # 5. 打断时放回来
    drop = body(lord, "private void Drop()")
    for token in ("current.Stop();", "Body.Ghost = Body.Veil = false;", "Body.SetHits(true);", "Body.ClawPlanted[side] = false;"):
        need(token in drop, "5 Drop 缺: " + token)
    update = body(lord, "private void Update()")
    ordered(update, ["catch (Exception e)", "Drop();", "falling = false;", "downUntil = 0f;", "if (dying) Pay();", "Destroy(gameObject);"], "5 出招出错以后还断得了招，收场出错也要补发掉落")
    ordered(update, ["if (slain || !lost && Boss.Health.IsDead) Die();", "else if (lost || RoofExpired) Leave();"], "5 先确认击杀，再判定丢失角色或屋檐退场")
    die = body(lord, "private void Die()")
    ordered(die, ["dying = true;", "ConfirmDeath();", "Drop();", "Body.LetGo();"], "5 倒下后确认击杀并关闭受击")
    need("lord.saveSlot = SavesSystem.CurrentSlot;" in begin and "boss.Health.OnDeadEvent.AddListener(lord.OnBossDead);" in begin
         and "Boss.Health.OnDeadEvent?.RemoveListener(OnBossDead);" in body(lord, "private void OnDestroy()")
         and body(lord, "private void OnBossDead(").strip() == "ConfirmDeath();", "5 岚君在官方死亡回调记击杀，收场退订")
    ordered(body(lord, "private void ConfirmDeath()"), ["if (slain) return;", "slain = true;", "LevelManager.Instance == level", "StormEnvoyHost.RecordDefeat(StormEnvoyHost.LordId, saveSlot)"], "5 岚君只记一次同一趟的击杀")
    for name in ("StormLordEye", "StormLordDecoy", "StormLordNine"):
        need("L.Body.SetHits(true);" in body(body(moves, "class %s :" % name), "protected override void Dropped()"), "5 %s 被打断时把受击放回来" % name)

    # 6. 掉落
    need("boss.dropBoxOnDead = false;" in borrow and "StormLord.Begin(shell.Boss, shell.Preset, Broken, Shower, standby)" in spawn, "6 掉落由收场时落在主角跟前")
    ascend = body(lord, "private IEnumerator Ascend()")
    need("Pay();" in ascend, "6 收场演到最后要发掉落")
    need("Arena.Scatter(t - gone);" in ascend and "if (scattered) Arena.Scatter" not in ascend, "6 打赢以后大件要一件件碎，别留到拆场子时一帧没掉")
    need("private float scatterNext = -1.1f;" in arena, "6 大件要赶在胜利的曲子起头之前碎完")
    ordered(body(arena, "internal void Scatter(float since)"), ["if (since < scatterNext) return;", "scatterNext = since + 0.16f;", "Shatter(Debris.Count - 1);", "if (moon == null || since < 0f) return;", "ReturnMoon();"], "6 大件碎完、它散成风了才收纸月亮")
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
    ordered(hit, ["Time.time < sparedUntil", "StormLordRules.Pierce(damage, health.MaxHealth, health.BodyArmor, health.ElementFactor(ElementTypes.physics))", "BossSignatureStrike.Heavy(Boss, damage, 1f, from, pierce)", "sparedUntil = Time.time + StormLordRules.Spare;"], "8 挨一下之后隔一会儿才会再挨一下")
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
    need("StormLordRig.Radius(Models[Head], 0f)" in shape and "Mathf.Abs(v[i].z - z) > band" in body(rig, "internal static float Radius(") and "bounds.center" not in body(rig, "internal static Mesh BuildTrunk("), "11 接缝按断面量，不按外框")
    need('Safe("smoke", ClearSmoke);' in arena and "jet.enabled = false;" in body(arena, "private void ClearSmoke()") and "jet.enabled = true;" in body(arena, "private void ReturnSmoke()")
         and "ReturnSmoke();" in body(arena, "internal void Close()"), "11 风暴的紫烟开场散、收场还")
    arm = body(shape, "private void Arm(int side, float dt)")
    ordered(arm, ["if (ClawTucked[side])", "Spine.Point(4.2f)", "Vector3.ClampMagnitude(ClawAt[side] - chest, TuckReach)", "else if (!ClawPlanted[side])", "Vector3.ClampMagnitude(ClawAt[side] - shoulder, PawReach)", "claw.SetPositionAndRotation("], "11 爪子在这一帧的身子摆好以后才收，前臂不拉长")
    ordered(body(shape, "internal void Step("), ["Spine.Step(", "Arm(side, dt)"], "11 先摆身子再摆前臂")
    deploy = (ROOT / "tools" / "Deploy-BestiaryBodies.ps1").read_text(encoding="utf-8-sig")
    files = re.search(r"PartFiles = \{([^}]*)\}", shape)
    names = [n + ".brcm" for n in re.findall(r'"(\w+)"', files.group(1))] + ["ribbon.png", "stormlord_fx", "stormlord_shadow"] if files else []
    listed = re.search(r"(?m)^\s*stormlord\s*=\s*@\(([^)]*)\)", deploy)
    need(len(names) == 9 and listed and sorted(re.findall(r"'([^']+)'", listed.group(1))) == sorted(names) and deploy.count("foreach ($name in $named[$id])") == 2, "11 部署脚本要带上岚君的每一件")
    # 部署步骤先于最终清单校验。每个无扩展名的包都必须恰好登记一次。
    released = json.loads((ROOT / "tools" / "resource_release_manifest.json").read_text(encoding="utf-8-sig"))["bundles"]
    for name in names:
        if not Path(name).suffix:
            bundle = "Assets/Bestiary/Bodies/stormlord/" + name
            need(released.count(bundle) == 1, "11 岚君部署包必须在发布清单中登记一次 " + bundle)
    need('ModSprites.GetUnpacked(Folder + "ribbon.png")' in shape and "ModSprites.Get(" not in shape, "11 飘带散装发布，要用 GetUnpacked 读；用 Get 正式版取不到，岚君刷不出来")
    need(moves.count("L.Body.EyeLight = 1f;") == 2, "11 合眼收尾和被打断时，眼里的光都要回来")
    ordered(body(shape, "internal MeshRenderer Silhouette("), ["AddComponent<MeshRenderer>();", "r.enabled = false;", "return r;"], "11 疑影的剪影要关着建")
    need("bool on = alpha > 0.01f; if (r.enabled != on) r.enabled = on; if (!on) return;" in body(shape, "internal void Stain("), "11 剪影给了浓淡才亮、没浓淡就关")
    eyes, kept = body(shape, "private void Eyes("), body(shape, "private float Kept(")
    need(eyes.count("level * Kept(") == 2 and "Tone(block, 0f, Hole, HoleEdge);" in shape and "OcclusionFadeManager.FadeEnabled" in kept
         and "float off = 200f * (1f - Vector3.Dot((at - eye).normalized, (feet - eye).normalized));" in kept
         and "float left = Mathf.Max(Mathf.Clamp01((off - Hole) / HoleEdge), Mathf.Clamp01((3.1f - at.y + feet.y) / 2.2f));" in kept
         and "return Mathf.Max(faded, left);" in kept, "11 头溶在洞里时三点眼光跟着淡，洞从镜头那头算、和身子用同一份大小，贴着地不溶，墨影照亮")
    need("public void Flash(BestiaryHitTier tier) { }" in shape and "Body.Flash(" not in lord, "11 子弹打中岚君不闪白")
    trails = body(shape, "private void Wakes(")
    ordered(trails, ["float most = 180f * dt + (Joint - wakeJoint).magnitude * 1.5f;", "bool flung = !wakeFresh && step.sqrMagnitude > most * most;", "if (flung) wakeFrom[i] = now + wake.time;",
                     "bool on = fast && !wakeFresh && now >= wakeFrom[i];", "Vector3.Dot(Vector3.ProjectOnPlane(step, sight), Vector3.ProjectOnPlane(back, sight)) < 0f;",
                     "if (on && (fold || !wake.emitting))", "wake.emitting = false;", "wakePen[i] = (wakePen[i] + 1) % WakePens;", "wake.transform.position = tip;", "wake.Clear();", "wake.emitting = true;",
                     "rest.widthMultiplier = Mathf.Max(0f,", "wakeFresh = false;"], "11 翅尖甩过头就停下不拖光；往回折、停过再起都换一支笔，先挪到尖上清干净再起笔，换下来的越来越细")
    need("WakePens = 3;" in shape and "StormLordTrail.Open(root.transform, Vector3.zero," in body(shape, "private void Wake("), "11 拖光的笔挂在根上，换下来的那支才留在原处；少于三支，扇得快时会把还亮着的那支擦掉")
    need("wakeFresh = true;" in body(shape, "internal void Place(") and shape.count("Wakes(now, dt);") == 1, "11 换地方重新出现的头一帧不算甩")
    need("if (wide > 1f) trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f)," in body(shape, "private void Wake("), "11 翅尖的拖光起头收尖")
    flood, hit = read("StormLordFlood.cs"), body(read("StormLordFlood.cs"), "private void Impact(")
    slam = body(vfx, "internal static void Slam(")
    need("swell = Mathf.Max(swell, ground[groundRead]);" in body(flood, "private void ReadGround()") and "Mathf.Min(swell + 0.3f," in flood
         and flood.count("danger.Ring(") == flood.count(", Cover);") == 2 and "up = rise > 0f ? rise :" in vfx, "11 暴洪的红圈只盖到量过的地面再高一点，不画到站在圈里的人身上")
    need("StormCue.Flood, gap, StormLordRules.FloodGapHalf)" in hit and "gap, Mathf.Cos(StormLordRules.FloodGapHalf * Mathf.Deg2Rad))" in hit
         and "if (StormLordRules.FloodGap(Vector3.Dot(outwards, gap))) continue;" in hit, "11 暴洪砸下来的灰、水沫、水花都让开安全的缺口")
    need("+ 0.05f), open[c]);" in slam and "0.35f, gap, half <= 0f ? 2f : Mathf.Cos(half * Mathf.Deg2Rad))" in slam
         and "if (Vector3.Dot(d, gap) > gapCos) continue;" in body(read("StormBossFx.cs"), "internal static void Ring("), "11 尘墙和贴地的灰都认缺口")
    need("BossSignatureFx.ViewRotation() * Vector3.forward * (size * 0.5f)" in body(vfx, "internal static void Glint(")
         and "StormLordBurst.Glint(Body.MouthAt," in body(lord, "internal void Tangle(") and all("StormLordBurst.Glint(at," in read(f) for f in ("StormLordFx.cs", "StormBossFx.cs", "StormEnvoy.cs")), "11 断招和打碎的星芒往镜头这边挪，不让地面切掉下半截")

    # 12. 画的就是打的、特效包硬失败
    paints = body(vfx, "internal static class StormLordPaints")
    load = body(paints, "internal static void Load()")
    need("StormLordPaints.Load();" in attach and load.count("throw new InvalidOperationException(") == 5 and "Shader.Find(" not in vfx + rig, "12 特效包缺一样就不刷，不拿别的着色器顶替")
    need("bundle.Unload(true)" in body(paints, "internal static void ResetStaticCaches()")
         and "StormLordPaints.ResetStaticCaches();" in clean_source((ROOT / "Bestiary" / "BestiaryRuntimeModule.cs").read_text(encoding="utf-8-sig")), "12 特效包要有人卸")
    strings = body(moves, "class StormLordStrings :")
    ordered(body(strings, "protected override void Draw("), ["int now = cutting ? sliced : Mathf.Max(0, pull);", "StormLordRules.StringPair(now, i, out a, out b)"], "12 鸢线割下去画的要是刚割的那一套")
    passing = body(moves, "class StormLordPass :")
    need("near + StormLordRules.PassRun(since)" in passing and "StormLordRules.PassSpeed * StormLordRules.PassEase" in passing, "12 掠顶的身子和尾巴走同一条路程，不然尾巴够不着")
    # 回头看人时颈根和头都有上限，不然第一节对折、头拧到背后，看着就是断开了
    spine = read("StormLordSpine.cs")
    need("Vector3.RotateTowards(rear.normalized, Nape.normalized, NapeTurn * Mathf.Deg2Rad, 0f)" in body(spine, "internal void Step(")
         and "Vector3.RotateTowards(neck, ahead, 82f * Mathf.Deg2Rad, 0f)" in body(lord, "private void Face("), "12 颈根和头的偏转要有上限")
    need("openAt = new float[Runs]" in body(moves, "class StormLordFurrow :"), "12 犁风的沟按趟数开数组")
    need("Aim(StormLordRules.PearlLead)" in body(moves, "class StormLordPearl :"), "12 珠子落点的提前量走测试跑的那一份")
    need("StormLordRules.ComboChance(Phase)" in fight, "12 连招的概率按段走")

    # 13. 连携
    pick = body(lord, "private int[] Pick()")
    need("StormLordChain.Fit(" in pick and "StormLordChain.Sets(Phase)" in pick and "StormLordChain.Follows(set, lastMove)" in pick, "13 一组连着放哪几招只看连携表")
    cast = body(lord, "private IEnumerator Cast(params int[] set)")
    ordered(cast, ["move.Link(StormLordChain.Handoff(", "!move.Free", "move.Rest = run; echoes.Add(move);", "while (echoes.Count > 0)"], "13 让出身子的招要接着演完，演完才算一组")
    echo = body(lord, "private void Echoes()")
    ordered(echo, ["quiet = true;", "echoes[i].Rest.MoveNext()", "finally { quiet = false; }"], "13 演余招时身子的指令要关掉，出错也要放回来")
    for sig in ("Carry(", "Hover(", "Look(", "Steer(", "Wings(", "Paw(", "Solid("):
        need(body(lord, "internal void " + sig).strip().startswith("if (quiet) return;"), "13 余招还能动身子: " + sig)
    need(body(lord, "internal void Barrel(").strip().startswith("if (!quiet && "), "13 余招还能让身子翻个")
    need("echoes[i].Stop();" in body(lord, "private void StopEchoes()") and "StopEchoes();" in drop and "StopEchoes();" in gone, "13 打断和退场时余招要一起停")
    flood, cyclone = body(moves, "class StormLordFlood :"), body(moves, "class StormLordCyclone :")
    need("StormLordChain.RushAim(" in flood and flood.count("StormLordChain.RushFront(") >= 3 and "StormLordRules.Swept(along, across, StormLordChain.RushHalf," in flood, "13 从缺口撞进来的判定和画的道要走测试跑的那一份")
    need("Aim(StormLordChain.DashLead)" in cyclone and "StormLordChain.DashFront(t)" in cyclone and "StormLordRules.Swept(a, b, StormLordChain.DashHalf," in cyclone, "13 龙卷里截路的判定要走测试跑的那一份")
    need("StormLordChain.SailAt(along)" in moves and "StormLordChain.RodRight(" in moves and "StormLordChain.Dammed(" in moves, "13 雷占帆洞、身子挡雨要走测试跑的那一份")

    # 14. 天色与声音
    weather, chill = body(host, "class StormLordWeather :"), body(host, "class StormLordChill :")
    need("RaidOfficialLighting.HoldDaylight(" in body(weather, "private void Awake()") and "StormLordChill.Open()" in weather, "14 它在场时天色要钉住")
    left = body(weather, "private void OnDestroy()")
    need("relight();" in left and "chill.Leave();" in left and "Daylight = false;" in left and "manager.ForceWeather = forced;" in left, "14 它走了天气、光照、冷青都要还")
    need("volume.priority = 100f;" in chill and "TimeOfDayPost" not in chill and "coldLevel" not in chill, "14 冷青要压过官方头目的光环（99），也不许带失温")
    need("Destroy(gameObject)" in body(chill, "private void Update()") and "Destroy(look)" in body(chill, "private void OnDestroy()"), "14 冷青散完要自己收走")
    sound = read("StormLordSound.cs")
    for path in sorted(STORM.glob("StormLord*.cs")):
        if path.name != "StormLordSound.cs":
            need(not re.search(r"BossSignatureFx\.Sound\(|PostCustomSfx|PlaySoundEffect", clean_source(path.read_text(encoding="utf-8-sig"))),
                 "14 岚君的声音只走 StormLordSound: " + path.name)
    cues = [c.strip() for c in body(sound, "internal enum StormCue").split(",") if c.strip()]
    layers = body(sound, "private void Layers(StormCue cue, float t)")
    need(len(cues) > 30 and cues[0] == "None", "14 响动的清单读不出来")
    everything = lord + arena + shape + moves + rig + vfx + read("StormLordFx.cs")
    for cue in cues[1:]:
        need("case StormCue.%s:" % cue in layers, "14 这种响动没有声: " + cue)
        need(re.search(r"StormCue\.%s\b" % cue, everything) or "Play(StormCue.%s," % cue in sound, "14 这种响动没有谁会放: " + cue)
    # 声音文件只在私有仓库，公开仓库的 CI（--source-only）里没有；本机完整模式照查。
    raw = (STORM / "StormLordSound.cs").read_text(encoding="utf-8-sig")
    loops = re.findall(r'Loop\("(\w+)"', raw + (STORM / "StormLordCyclone.cs").read_text(encoding="utf-8-sig"))
    files = set(loops)
    for name, count in re.findall(r'Own\("(\w+)"(?: \+ Other\(cue, (\d)\))?', raw):
        files.update([name] if not count else [name + str(i + 1) for i in range(int(count))])
    need(len(files) >= 28 and len(loops) == 2, "14 声音文件的清单读不出来")
    tracks = {t["bossKey"]: t["file"] for t in json.loads((ROOT / "Assets/Data/Audio/BgmTracks.json").read_text(encoding="utf-8-sig"))["bossTracks"]}
    need({"StormLord", "StormLordLoose"} <= set(tracks), "14 两段配乐要登记")
    if os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") != "1":
        for path in ["Moonwatch/sfx_mw_lord_%s.wav" % f for f in sorted(files)] + [tracks.get(k, "?") for k in ("StormLord", "StormLordLoose")]:
            need((ROOT / "Assets/Sounds" / path).is_file(), "14 缺声音文件: " + path)
    need("Sound.Tune(dying || leaving ? null : !snapped ? BossBgmKeys.StormLord : Time.time < looseAt ? null : BossBgmKeys.StormLordLoose);" in lord, "14 断线那一下要静一拍再换曲，倒下就停")
    need("Sound.Close();" in gone, "14 收场时声音要一起收")
    closing = body(sound, "internal void Close()")
    need("Tune(null);" in closing and "Halt(voices[i])" in closing and "BossRushOfficialAudio.TryStopEvent(v.Playing" in body(sound, "private void Halt("), "14 曲子要还掉、循环声要停掉")
    need("StormLordRules.Hear(far)" in body(sound, "private void Place("), "14 发声点要按距离挪近，不然二十米外听不见")
    need("Ink(" not in layers and "Game(" not in layers, "14 招式的声全用自己录的那套，不混官方和墨家的")
    loose_tell = [path.name for path in STORM.glob("*.cs") if re.search(r"Sound\.Play\(StormCue\.Tell(Dive|Crush)\b", clean_source(path.read_text(encoding="utf-8-sig")))]
    need(not loose_tell, "14 横冲和砸的预告要走 Sound.Tell，按这一招的读秒收尾: %s" % loose_tell)
    give = body(sound, "private void Yield(float dt)")
    need("BossBgmCoordinator.Level(tune, want);" in give and "Yield(" in sound.replace("private void Yield(", ""), "14 配乐要给重招让路")
    need("if (lord.Fighting) want = Mathf.Min(want, 1f - still);" in give and moves.count("L.Arena.Hush(1f);") == 2, "14 两招要命的演着时配乐要断，登场时不能断")
    need("StormLordSound.Warm();" in body(host, "private static async UniTask PrepareAsync("), "14 声音文件要在它来之前读过一遍，不然头一声晚半拍")

    # 15. 没打赢之前，出击时掠过去的影子：只是影子
    shade = read("StormLordShadow.cs")
    call = clean_source((STORM / "StormSurgeCall.cs").read_text(encoding="utf-8-sig"))
    over = body(call, "private void Overhead(CharacterMainControl player)")
    ordered(over, ["if (!StormEnvoyRules.ShadowDue(true, StormEnvoyHost.Beaten()))", "noShadow = true;", "Clear();", "return;", "shadow.Tick(player, StormLord.Active == null && !BestiaryRaid.Indoor(), now);"], "15 打赢它就不再来；真的它在场、人在屋里时不来")
    need("Overhead(player);" in body(call, "internal void Tick(CharacterMainControl player, bool eyeCleared)") and "Clear();" in body(call, "public void Dispose()"), "15 影子每秒问一次，出击结束要收掉")
    need(not re.search(r"Collider|DamageReceiver|Audio|Banner|NotificationText|StormLordBody\(|CharacterMainControl\.Create", shade), "15 只做影子：不碰人、不出字、不造龙")
    need(re.findall(r"StormLordSound\.\w+", shade) == ["StormLordSound.Above"] and "StormLordSound.Above(mouth.gameObject, second);" in body(shade, "internal void Fly(") and "Vector3.up * StormLordRules.ShadowHigh" in body(shade, "private static Vector3 Heard("), "15 掠过去时只有云上面那一声低吼，发声点悬在头顶")
    if os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") != "1":
        for k in (1, 2):
            need((ROOT / "Assets/Sounds/Moonwatch" / ("sfx_mw_lord_above_%d.wav" % k)).is_file(), "15 缺影子的低吼 %d" % k)
    load = body(shade, "private void Load()")
    need(load.count("throw new InvalidOperationException(") == 4 and "Shader.Find(" not in shade, "15 影子的着色器或剪影缺了就不画，不拿别的顶替")
    need("bundle.Unload(true)" in body(shade, "private void OnDestroy()") and "Destroy(paint)" in body(shade, "private void OnDestroy()"), "15 影子的包和材质要跟着卸")
    need("if (flying || now < nextAt) return;" in body(shade, "internal void Tick(") and "flying = enabled = pane.enabled = false;" in body(shade, "private void Draw("), "15 没飞过来时不画也不每帧跑")

    if errors:
        print("StormLordGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormLordGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
