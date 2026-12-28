"""StormEnvoyGuard: 三只岚使（沉锚、脱轨、长帆）与召唤它们、召唤岚君的接线（2026-12-22）。

数值、时序与判定由执行回归 BestiaryRules 的 StormEnvoyTests 跑；本守卫只核源码结构，不证明画面与手感。

1. 模型：StormEnvoyRig 里每一件都在部署表里，挂点与拆件脚本写的 report 对得上；缺一件就不刷，借来的数目全数归还。
2. 每只四招都有类；普通招亮金光，必杀不亮；断招只认亮着的那块、玩家方打的。
3. 自己图里的东西能断它一招：吊机落货、进站的车头、航标灯；三处都经 Knock，必杀时不算；脱轨撞上自己扔的车厢走 Crash。订了的都退。
4. 掉落：断招只给岚晶；兵器、信物、岚君那一件装备都在打死后掉。收场只发一次，角色被别处收走不发。确认死亡时立即记当档击杀。
   岚使和自制身体的怪，烧着、中着毒的那几跳不闪白：一秒跳好几下，跟着闪就成了一直闪。
5. 出场：岚潮后、清干净一处岚眼、一趟一次；岚君要三只都打过；离图全部收掉。
6. 岚君在时下雨，走了把天气还回去。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
STORM = ROOT / "Integration" / "BossSignature" / "Storm"


def read(path):
    return " ".join(clean_source((ROOT / path).read_text(encoding="utf-8-sig")).split())


def storm(name):
    return read(STORM / name)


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
        for token in tokens:
            at = src.find(token, at + 1)
            if at < 0:
                errors.append(label + "：缺或顺序不对 " + token)
                return

    envoy, shape, host, call, lord_host, shell = (storm(n) for n in ("StormEnvoy.cs", "StormEnvoyBody.cs", "StormEnvoyHost.cs", "StormSurgeCall.cs", "StormLordHost.cs", "StormShell.cs"))
    kinds = {"Anchor": ("tg_envoy_anchor", storm("StormEnvoyAnchor.cs"), ("StormAnchorHook", "StormAnchorSlam", "StormAnchorWave", "StormAnchorRaise")),
             "Derail": ("ls_envoy_derail", storm("StormEnvoyDerail.cs"), ("StormDerailSweep", "StormDerailSteam", "StormDerailFling", "StormDerailRush")),
             "Longsail": ("si_envoy_longsail", storm("StormEnvoyLongsail.cs"), ("StormLongsailGust", "StormLongsailLamp", "StormLongsailSwoop", "StormLongsailFurl"))}
    raw_shape = (STORM / "StormEnvoyBody.cs").read_text(encoding="utf-8-sig")
    deploy = (ROOT / "tools/Deploy-BestiaryBodies.ps1").read_text(encoding="utf-8-sig")

    # 1. 模型
    for kind, (ident, src, moves) in kinds.items():
        listed = re.search(r"(?m)^\s*%s\s*=\s*@\(([^)]*)\)" % ident, deploy)
        names = re.findall(r"'([^']+)'", listed.group(1)) if listed else []
        need(names and all('"%s"' % n[:-5] in raw_shape for n in names), "1 %s 部署表里的件和 StormEnvoyRig 对不上" % ident)
        disk = ROOT / "Assets/Bestiary/Bodies" / ident
        need(not disk.exists() or all((disk / n).is_file() for n in names), "1 %s 的模型文件缺了" % ident)
        # 2. 招式
        make = body(src, "internal override StormEnvoyMove Make(int move)")
        need([m for m in re.findall(r"new (\w+)\(\)", make)] == list(moves), "2 %s 的四招要按 0–3 排" % kind)
        for i, name in enumerate(moves):
            cls = body(src, "class %s :" % name)
            need(bool(cls), "2 缺 " + name)
            need(("E.Glare(" in cls) == (i == 3) and ("E.Punish(" in cls) == (i == 3), "2 只有必杀亮朱砂、扣七成：" + name)
            if i < 3:
                need("E.Hit(StormEnvoyRules.Damage" in cls, "2 普通招要打得着人：" + name)
    need("for (; leases > 0; leases--) BestiaryBodyAssets.Release();" in shape, "1 借来的模型全数归还")
    need(shape.count("AddComponent<DamageReceiver>()") == 1 and "BestiaryLairAct.Untrack(" in shape, "1 只有一个受击体，收身体时摘掉登记")
    need("if (!ultimate) spot = StormEnvoySpot.Begin(" in envoy, "2 必杀不亮金光")
    struck = body(envoy, "private void Struck(DamageInfo info)")
    ordered(struck, ["ZombieModeDamageRuntime.IsPlayerSideAttack(from)", "!Lands(info)", "StormEnvoyRules.BreakDamage", "Topple();"], "2 断招只认玩家方、打在亮着的那块上")
    need("if (info.toDamageReceiver != null || !info.isFromBuffOrEffect) Body.Flash(BestiaryHitTier.Light);" in struck and struck.count("Body.Flash(") == 1, "4 岚使烧着的那几跳不闪白")
    need("if (m.Body != null && (info.toDamageReceiver != null || !info.isFromBuffOrEffect)) BestiaryHitFeel.Play(BestiaryHitScene.PlayerHitsMinion," in body(read("Bestiary/BestiaryEcology.cs"), "internal void OnMemberHurt("), "4 自制身体的怪烧着的那几跳不闪也不抖")

    # 3. 图里的东西
    need("if (!Fighting || falling || ultimate) return false;" in body(envoy, "internal bool Knock()"), "3 必杀时图里的东西断不了它")
    need("E.Crash();" in body(kinds["Derail"][1], "class StormDerailRush :"), "3 全速撞上自己扔的车厢自己趴下")
    need("envoy.Knock()" in body(kinds["Longsail"][1], "internal sealed class StormEnvoyLamp"), "3 航标灯晃到它就掉下来")
    for src, event, handler in ((kinds["Anchor"][1], "TidegateCraneDanger.CargoLanded", "Cargo"), (kinds["Derail"][1], "LastShiftTrains.Rolled", "Rolled")):
        need(src.count("%s += %s;" % (event, handler)) == 1 and ("%s -= %s;" % (event, handler)) in body(src, "internal override void Dispose()"), "3 %s 订一次、收场退掉" % event)
    need("if (impact && CargoLanded != null) CargoLanded(center);" in read("Tidegate/TidegateCraneDanger.cs"), "3 吊机落地那一下要叫一声")
    need("if (Rolled != null) Rolled(timetable, oldLead);" in read("LastShiftYard/LastShiftTrains.cs"), "3 列车每推进一步要叫一声")

    # 4. 掉落
    destroy = body(envoy, "private void OnDestroy()")
    need("if (Gait != null) Gait.Dispose();" in destroy and "OnHurtEvent?.RemoveListener(Struck)" in destroy, "4 收场归还")
    begin = body(envoy, "internal static StormEnvoy Begin(")
    need("e.saveSlot = SavesSystem.CurrentSlot;" in begin and "boss.Health.OnDeadEvent.AddListener(e.OnBossDead);" in begin
         and "Boss.Health.OnDeadEvent?.RemoveListener(OnBossDead);" in destroy
         and body(envoy, "private void OnBossDead(").strip() == "ConfirmDeath();", "4 岚使在官方死亡回调记击杀，收场退订")
    ordered(body(envoy, "private void Fell()"), ["dying = true;", "ConfirmDeath();", "Drop();"], "4 收场开始时补确认击杀")
    ordered(body(envoy, "private void ConfirmDeath()"), ["if (slain) return;", "slain = true;", "LevelManager.Instance == level", "StormEnvoyHost.RecordDefeat(StormEnvoyHost.DenOf(Kind).Id, saveSlot)"], "4 岚使只记一次同一趟的击杀")
    ordered(body(host, "internal static bool RecordDefeat("), ["if (slot < 0 || SavesSystem.CurrentSlot != slot) return false;", "BestiaryLedger.RecordKill(id, false, BestiarySlot.Common)", "StormStoryRuntimeModule.NotifyStormProgress();"], "4 校验出击的存档槽，入账后才同步剧情")
    ordered(body(envoy, "private void Pay()"), ["if (paid) return;", "paid = true;", "reward(this,"], "4 掉落只发一次")
    need(envoy.count("reward(this,") == 1 and "else if (lost) { Destroy(gameObject); return; }" in envoy, "4 被别处收走的不发掉落")
    snapped = body(host, "private static void Broken(")
    need("BestiaryItemIds.StormCrystal" in snapped and "Weapon" not in snapped and "Token" not in snapped, "4 断招只给岚晶，不掉兵器")
    beat = body(host, "private static void Beat(")
    need("BestiaryDrops.DropStack(den.Weapon, 1," in beat and "BestiaryDrops.DropStack(den.Token, 1," in beat, "4 打死后掉兵器和信物")
    shower = body(lord_host, "private static void Shower(")
    need("Prizes = { BossRushItemIds.Moonwatcher, BossRushItemIds.MoonsquallHelm, BossRushItemIds.MoonsquallArmor, BossRushItemIds.DragonSpine };" in lord_host, "4 岚君四件的顺序要和 StormLordPrize 对上")
    need(shower.count("Prizes[") == 1 and "Prizes[(int)StormLordRules.PrizeOf(lord.LastPart, UnityEngine.Random.value)], 1," in shower, "4 岚君打死后四件里掉一件，看最后打在哪一处")
    need(host.count("BestiaryLedger.RecordKill(") == 1 and "BestiaryLedger.RecordKill(" not in lord_host, "4 击杀只在确认死亡时入账")
    broken = body(lord_host, "private static void Broken(")
    need("BestiaryItemIds.StormCrystal" in broken and "BossRushItemIds." not in broken and "Prizes" not in broken, "4 岚君断招只给岚晶，不掉装备")

    # 5. 出场
    tick = body(call, "internal void Tick(")
    need("StormEnvoyRules.Due(true, den.Kind, eyeCleared, came)" in tick and "StormEnvoyRules.LordDue(true, StormEnvoyHost.Beaten())" in tick, "5 出场条件走测试跑的那一份")
    field = read("Bestiary/StormSurge/StormSurgeField.cs")
    ordered(body(field, "internal void Tick("), ["!StormSurgeState.AfterFlip) return;", "journey.Tick(now, player);", "call.Tick(player, Quiet() || journey.Full);"], "5 只在岚潮后")
    need("call.Dispose();" in body(field, "public void Dispose()"), "5 离图收掉")
    gone = body(call, "public void Dispose()")
    need("envoy.gameObject" in gone and "gate.gameObject" in gone, "5 离图时岚使和风柱都收掉")
    need("if (disposed) { UnityEngine.Object.Destroy(envoy.gameObject); return; }" in call, "5 刷到一半离了图，刷出来也收掉")
    need("shell.Discard();" in host and "shell.Discard();" in shell, "5 刷到一半出错要收干净")

    # 6. 天气
    rain = body(lord_host, "class StormLordWeather :")
    need("manager.ForceWeather = forced;" in body(rain, "private void OnDestroy()") and "manager.ForceWeatherValue = value;" in body(rain, "private void OnDestroy()"), "6 走了把天气还回去")
    need("AddComponent<StormLordWeather>()" in lord_host, "6 岚君一来就下雨")

    if errors:
        print("StormEnvoyGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormEnvoyGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
