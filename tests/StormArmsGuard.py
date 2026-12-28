"""StormArmsGuard: 岚使三把武器、望月、月岚套、召岚铃（Integration/NewWeapons/StormArms/）的接线与归还（2026-12-23）。

数值与判据由执行回归 BestiaryRules 的 StormArmsTests 跑；本守卫只核源码结构，不证明画面与手感。每次运行都带反向检查。

1. 每帧：四把都没拿、也没有正在演的东西就返回；开枪事件订一次、退得掉；切图、死亡、卸载都走 Quiet，借来的岚使模型还回去。
2. 模型借不到、绑不上就报错不出手，不拿别的顶；一件装备绑不上模型就抛异常（不发布没模型的）。
3. 拽、推、吸都只走 StormArmsCombat.Shove（不动 Boss），不直接挪别人；隔着墙打不到、拽不动。
4. 丧尸倍率写在武器上并带进每一下伤害，漏了就是 0；霰弹枪底子的散布要压下来，不然链子和子弹飞到两边去。
5. 望月一匣打空才睁一次眼，按这一匣打了几发算；中途换弹从头数。望月和锚链炮使用官方弹体回池前的落点。
6. 月岚套：穿齐才订受击，脱下、死亡、切图都退掉；只推开，不减伤、不无敌。
7. 召岚铃：只在望月川露天、岚君没来、没有风柱时摇得响；请来以后才消耗原铃；三只岚使都打倒过才有配方。
8. 注册、运行时补配、常驻物体、静态缓存、配方登记都接上。
9. 核对岚鸢的工作台解锁、材料、使用时机和消耗。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
B = "Integration/NewWeapons/StormArms/"
FILES = [B + n + ".cs" for n in ("StormArmsRules", "StormArmsCombat", "StormArmsParts", "StormArmsChain", "StormArmsRail", "StormArmsSail",
                                 "StormArmsEye", "MoonsquallSet", "StormArmsController", "StormArmsConfig", "StormBell", "StormKite")]
CONTROLLER, CONFIG, COMBAT, SET, BELL, EYE, CHAIN, PARTS = (B + n + ".cs" for n in (
    "StormArmsController", "StormArmsConfig", "StormArmsCombat", "MoonsquallSet", "StormBell", "StormArmsEye", "StormArmsChain", "StormArmsParts"))
SAIL = B + "StormArmsSail.cs"
KITE = B + "StormKite.cs"
RUNTIME = "Integration/NewWeapons/Common/NewWeaponRuntime.cs"
REGISTRY = "Integration/BossRushDynamicItemRegistry.cs"
CONTENT = "Integration/Items/ItemContentRegistry.cs"
RECIPES = "Integration/Bestiary/CraftingRecipeRegistry.cs"
WIRES = [RUNTIME, REGISTRY, CONTENT, RECIPES]


def flat(text):
    return re.sub(r"\s+", "", text)


def body(src, signature):
    """唯一签名的方法体（去空白）；找不到或不唯一返回空串。"""
    if src.count(signature) != 1:
        return ""
    start = src.index("{", src.index(signature)) + 1
    end, depth = start, 1
    while depth and end < len(src):
        depth += (src[end] == "{") - (src[end] == "}")
        end += 1
    return flat(src[start:end - 1])


def check(src):
    errors = []

    def need(ok, label):
        if not ok:
            errors.append(label)

    ctl, cfg, combat, worn, bell = (src[p] for p in (CONTROLLER, CONFIG, COMBAT, SET, BELL))
    whole = "".join(flat(src[p]) for p in FILES)

    # 1 每帧与归还
    update = body(ctl, "private void Update()")
    need("if(!playing){if((anchor!=null||train!=null)&&!Mine(held)&&Time.time>lent)Return();return;}" in update, "1 没拿也没在演时要早返，借来的模型放下后还回去")
    listen = body(ctl, "private void Listen(bool on)")
    need(listen == "if(listening==on)return;listening=on;if(on)ItemAgent_Gun.OnMainCharacterShootEvent+=OnShot;elseItemAgent_Gun.OnMainCharacterShootEvent-=OnShot;",
         "1 开枪事件要幂等订阅、能退订")
    quiet = body(ctl, "private void Quiet()")
    need(quiet.endswith("Return();") and all(t in quiet for t in ("chains.Clear();", "eyes.Clear();", "rail=null;", "sail.Drop();")), "1 Quiet 要全收并归还模型")
    need(body(ctl, "private void OnDestroy()").startswith("Listen(false);Quiet();"), "1 销毁要退订并收干净")
    need(body(ctl, "internal void OnSceneChanged()") == "Quiet();", "1 切图要收干净")
    need("player.Health.IsDead){Quiet();return;}" in update, "1 主角倒下要收干净")
    dispose = body(src[PARTS], "public void Dispose()")
    need(dispose == "for(;leases>0;leases--)BestiaryBodyAssets.Release();", "1 借来的岚使模型要还")

    # 2 模型
    need('if(!bound)thrownewInvalidOperationException(' in body(cfg, "private static void Apply(StormArmsPiece piece, Item item)"), "2 绑不上模型要抛异常")
    need("if(anchor==null||bullet==null)return;" in body(ctl, "private void Chain(CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet)")
         and body(ctl, "private void Spike(CharacterMainControl player, ItemAgent_Gun gun)").startswith("if(train==null)return;"), "2 借不到模型就不出那一招")
    need("CreatePrimitive" not in whole and "Shader.Find" not in whole and "Debug.LogError" in body(ctl, "private void Warn(string what)"), "2 不许拿方块、现找的着色器顶替，出错要写日志")

    # 3 推拉
    others = "".join(flat(src[p]) for p in FILES if p != SAIL)
    need("SetForceMoveVelocity" not in others and set(re.findall(r"(\w+)\.SetForceMoveVelocity", src[SAIL])) == {"player"}, "3 只有帆刃的滑步能推主角自己")
    need(whole.count("BestiaryWeaponTraits.StartShove(") == 1, "3 推拉只走 StormArmsCombat.Shove")
    need("if(Light(target))BestiaryWeaponTraits.StartShove(" in body(combat, "internal static void Shove(StormArmsTarget target, Vector3 velocity, float seconds)")
         and "!BestiaryWeaponTraits.IsBoss(target.Who)" in body(combat, "internal static bool Light(StormArmsTarget target)"), "3 Boss 推不动")
    need("Mathf.Max(seconds,Time.deltaTime*" in body(combat, "internal static void Shove(StormArmsTarget target, Vector3 velocity, float seconds)"), "3 低帧率时那一推不能还没动就过期")
    for name in ("StormArmsChain", "StormArmsRail", "StormArmsSail", "StormArmsEye", "MoonsquallSet"):
        need("StormArmsCombat.Walled(" in flat(src[B + name + ".cs"]), "3 隔着墙打不到：" + name)
    need(not re.search(r"(?:Who|who)\.(?:SetPosition|transform\.position=)\(?", whole), "3 不直接挪别人")

    # 4 伤害
    gun = body(cfg, "private static void Gun(int typeId, Item item)")
    blade = body(cfg, "private static void Sail(Item item)")
    need('Set(s,"DamageFactorToZombie",1f);' in gun and 'Set(s,"DamageFactorToZombie",1f);' in blade
         and "info.damageFactorToZombie=shot.Zombie;" in body(combat, "internal static bool Hurt("), "4 丧尸倍率要写在武器上并带进伤害")
    need('Set(s,"ShotCount",1f);' in gun and "Straight(s);" in gun and 'Set(s,"ScatterFactor",4f);' in body(cfg, "private static void Straight(StatCollection s)"), "4 锚链炮要一发一条、指哪打哪")
    need("info.isFromBuffOrEffect=true;" in body(combat, "internal static bool Hurt("), "4 附加的伤害要标成效果，不再触发别的受击特效链")

    # 5 望月
    moon = body(ctl, "private void Moon(CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet)")
    need("fired=StormArmsRules.Fired(fired,was,left);was=left;if(left>0||bullet==null)return;" in moon, "5 打空那一发才睁眼，按这一匣打了几发算")
    need("fired*StormArmsRules.EyeShare" in body(src[EYE], "private void Burst()"), "5 炸开按打了几发算")
    need("onRelease=null;if(release!=null)release(transform);" in body(combat, "private void OnDisable()"), "5 回池时先断开本发的绑定，再采集弹体的最终位置")
    for path, position in ((EYE, "last"), (CHAIN, "tip")):
        need("StormArmsProjectileEnd.Watch(bullet,AtRelease)" in flat(src[path])
             and position + "=projectile.position;" in body(src[path], "private void AtRelease(Transform projectile)"), "5 回池落点没有交给 " + path)
    need(body(src[EYE], "internal void Follow(float dt)").startswith("if(resolved)return;"), "5 一发只睁一次眼")

    # 6 月岚套
    need("if(!worn||character==null){Clear();return;}" in body(worn, "internal void Refresh(CharacterMainControl character, bool worn)"), "6 没穿齐就收掉")
    need(body(worn, "internal void Clear()").startswith("Listen(false);") and "elseHealth.OnHurt-=OnHurt;" in body(worn, "private void Listen(bool on)"), "6 脱下要退订受击")
    frame = body(worn, "internal void Frame(float dt)")
    need(frame.startswith("if(ReferenceEquals(who,null))return;") and "who.Health.IsDead){Clear();return;}" in frame, "6 没穿齐时一句返回，倒下就收")
    need(not re.search(r"SetInvincible|damageValue=|finalDamage=|SetHealth", flat(worn)), "6 只推开，不减伤、不无敌、不回血")

    # 7 召岚铃
    welcome = body(bell, "internal static bool Welcome(CharacterMainControl main)")
    need("if(StormLord.Active!=null||StormLordGate.Standing||!MoonwatchRaidScene.IsActiveScene)returnfalse;" in welcome
         and "level.IsBaseLevel" in welcome and "return!Physics.Raycast(" in welcome, "7 只在望月川露天、它没来、没有风柱时摇得响")
    attach = body(bell, "internal static void Attach(Item item)")
    usable = body(bell, "public override bool CanBeUsed(Item item, object user)")
    need('TypeId=BossRushItemIds.StormBell,' in flat(cfg) and "Durability=StormBellUsage.FullDurability," in flat(cfg)
         and "usage.useDurability=true;usage.durabilityUsage=0;" in attach
         and "if(item.Durability<=0f)item.Durability=FullDurability;" in usable, "7 官方读条不自动消耗铃，旧档的铃读条前补齐耐久")
    ring = body(bell, "private async UniTaskVoid Ring(Item item, CharacterMainControl player)")
    need(usable.startswith("CharacterMainControlmain=CharacterMainControl.Main;if(ringing||")
         and ring.startswith("ringing=true;try{") and ring.endswith("finally{ringing=false;}"), "7 同一件铃在异步召唤中不能再响")
    need("CanSummon()=>item!=null&&!item.IsBeingDestroyed" in ring and "item.GetRoot()==player.CharacterItem" in ring
         and "if(!CanSummon())return;StormLordlord=awaitStormLordHost.SpawnHereAsync(CanSummon);" in ring,
         "7 延时结束和异步刷怪过程中都要核对原铃还归当前玩家")
    need("if(lord!=null&&item!=null&&!item.IsBeingDestroyed)item.DestroyTree();" in ring
         and ring.count("DestroyTree()") == 1 and "Instantiate" not in ring, "7 召唤成功才销毁原铃，失败不用补发")
    need(body(bell, "internal static bool Unlocked()") == "return(StormEnvoyHost.Beaten()&StormEnvoyRules.AllBeaten)==StormEnvoyRules.AllBeaten;", "7 三只岚使都打倒过才有配方")
    cost = body(bell, "internal static CraftingFormula Build()")
    need(all("id=BossRushItemIds.%s,amount=1" % t in cost for t in ("EnvoyTokenTide", "EnvoyTokenIron", "EnvoyTokenCloud")) and "unlockByDefault=false;" in cost, "7 三样信物各一件，默认不解锁")

    # 8 接线
    runtime = flat(src[RUNTIME])
    for token, label in (("StormArmsController.EnsureCreated();", "常驻物体"), ("StormArmsController.Instance.OnSceneChanged();", "切图"),
                         ("StormArmsController.DestroyInstance();", "卸载"), ("StormArmsController.ResetStaticCaches();", "静态缓存")):
        need(runtime.count(token) == 1, "8 新武器运行时要接一次：" + label)
    for name, kind in (("AnchorChainCannon", "Gun"), ("SpikeRepeater", "Gun"), ("Moonwatcher", "Gun"), ("Sailblade", "Melee")):
        need("Register%sRuntimeConfiguredItem(BossRushItemIds.%s,StormArmsConfig.Configure," % (kind, name) in runtime, "8 读档补配：" + name)
    need("EquipmentBundles=newstring[]{BestiaryItems.GearBundleName},FallbackLoader=StormArmsConfig.EnsureRegistered},StormArmsConfig.TypeIds());" in flat(src[REGISTRY]), "8 注册前要先载模型包")
    need("StormArmsConfig." in flat(src[CONTENT]), "8 物品配置器要登记")
    need("StormBellFormula.Entry()" in flat(src[RECIPES]), "8 召岚铃配方要登记")
    stubs = (ROOT / "tests/fixtures/BestiaryItems/Stubs.cs").read_text(encoding="utf-8-sig")
    entry = src[BELL]
    for text in ('FormulaId = "BossRush_StormBell"', "官方配方表字段 list 不在了，召岚铃配方未登记"):
        need(text in entry and text in stubs, "8 夹具替身的配方号与告警原句要和生产一样：" + text)
    # 9 岚鸢和召岚铃分别登记，岚鸢使用时复查出击、活人及物品归属。
    kite = src[KITE]
    for text in ('Id = "BossRush_StormKite"', "工作台配方表不可用，岚鸢未登记"):
        need(text in kite and text in stubs, "9 岚鸢配方号及告警要与夹具一致：" + text)
    entry = body(kite, "internal static CraftingRecipe Entry()")
    need(flat(src[RECIPES]).count("Register(StormKiteFormula.Entry());") == 1
         and "IsUnlocked=()=>StormSurgeState.FlippedNow," in entry
         and "IsAvailable=()=>StormArmsConfig.EnsureRegistered(BossRushItemIds.StormKite)," in entry
         and "BlueprintTypeId=0," in entry and "ResultTypeId=BossRushItemIds.StormKite" in entry,
         "9 岚鸢随岚潮解锁，不占蓝图，能登记成品后才有配方")
    formula = body(kite, "private static CraftingFormula Build()")
    need("constintFabric=848;" in flat(kite) and "money=0L," in formula
         and "result=newCraftingFormula.ItemEntry{id=BossRushItemIds.StormKite,amount=1}" in formula
         and "ZhurongFormula.WorkbenchTag" in formula and formula.count("newCost.ItemEntry{") == 2
         and "newCost.ItemEntry{id=BestiaryItemIds.StormCrystal,amount=3}" in formula
         and "newCost.ItemEntry{id=Fabric,amount=1}" in formula,
         "9 工作台耗三枚岚晶和一份遮眼布，零金币做一件岚鸢")
    need("if(piece.TypeId==BossRushItemIds.StormKite)StormKiteUsage.Attach(item);" in flat(cfg)
         and "piece.TypeId!=BossRushItemIds.StormKite?9:1;" in flat(cfg)
         and "usage.useDurability=true;usage.durabilityUsage=0;" in body(kite, "internal static void Attach(Item item)"),
         "9 岚鸢要挂上使用行为、单件存放，牵引和钉住之间不得由官方流程扣除")
    can = body(kite, "public override bool CanBeUsed(Item item, object user)")
    need(all(t in can for t in ("BossRushPacks.IsOn(BossRushPackIds.Bestiary)", "main==CharacterMainControl.Main",
          "!main.Health.IsDead", "item.TypeID==BossRushItemIds.StormKite", "!item.IsBeingDestroyed",
          "item.GetRoot()==main.CharacterItem", "!SceneLoader.IsSceneLoading", "StormEyeJourney.CanUse(item,main)"))
         and "if(CanBeUsed(item,user))StormEyeJourney.Use(item,(CharacterMainControl)user);" in
         body(kite, "protected override void OnUse(Item item, object user)"),
         "9 岚鸢只允许存活的主角在自己的背包使用，实际出手要再核一次")
    return errors


REVERSE = [
    ("未开岚潮就能做", KITE, "IsUnlocked = () => StormSurgeState.FlippedNow", "IsUnlocked = () => true"),
    ("一件只用一枚岚晶", KITE, "BestiaryItemIds.StormCrystal, amount = 3", "BestiaryItemIds.StormCrystal, amount = 1"),
    ("岚鸢提前扣耐久", KITE, "usage.durabilityUsage = 0;", "usage.durabilityUsage = 1;"),
    ("失去物品后仍能放飞", KITE, "item.GetRoot() == main.CharacterItem &&", ""),
    ("成品无法使用", CONFIG, "StormKiteUsage.Attach(item);", ""),
    ("岚鸢未进表", RECIPES, "Register(StormKiteFormula.Entry());", ""),
    ("没拿时不早返", CONTROLLER, "Return();\n                return;", "Return();"),
    ("不退订开枪", CONTROLLER, "else ItemAgent_Gun.OnMainCharacterShootEvent -= OnShot;", ""),
    ("切图不收", CONTROLLER, "internal void OnSceneChanged() { Quiet(); }", "internal void OnSceneChanged() { }"),
    ("收尾不还模型", CONTROLLER, "fired = 0;\n            Return();", "fired = 0;"),
    ("没模型也发布", CONFIG, "if (!bound) throw new InvalidOperationException(\"模型没载进来 \" + piece.Model);", ""),
    ("Boss 也拽得动", COMBAT, "&& !BestiaryWeaponTraits.IsBoss(target.Who)", ""),
    ("低帧率推不动", COMBAT, "Mathf.Max(seconds, Time.deltaTime * 1.6f)", "seconds"),
    ("借来的模型不还", PARTS, "for (; leases > 0; leases--) BestiaryBodyAssets.Release();", ""),
    ("隔墙拽人", CHAIN, "|| StormArmsCombat.Walled(foot + dir * along, t.Middle)", ""),
    ("丧尸倍率漏带", COMBAT, "info.damageFactorToZombie = shot.Zombie;", ""),
    ("链子散开", CONFIG, "Set(s, \"ScatterFactor\", 4f);", ""),
    ("每发都睁眼", CONTROLLER, "if (left > 0 || bullet == null) return;", "if (bullet == null) return;"),
    ("回池时保留旧回调", COMBAT, "onRelease = null;\n            if (release != null)", "if (release != null)"),
    ("望月没取回池落点", EYE, "last = projectile.position;", ""),
    ("锚链炮没取回池落点", CHAIN, "tip = projectile.position;\n            way = projectile.forward;\n            flight = null;", "flight = null;"),
    ("台子退场后重新睁眼", EYE, "if (resolved) return;", "if (stage != null) return;"),
    ("脱下不退订", SET, "else Health.OnHurt -= OnHurt;", ""),
    ("套装减伤", SET, "Bursts++;", "Bursts++; who.Health.SetInvincible(true);"),
    ("它在场还能再摇", BELL, "StormLord.Active != null || StormLordGate.Standing || ", ""),
    ("读条自行扣耐久", BELL, "usage.durabilityUsage = 0;", "usage.durabilityUsage = 1;"),
    ("旧铃不补读档耐久", BELL, "if (item.Durability <= 0f) item.Durability = FullDurability;", ""),
    ("在同一件铃上重入", BELL, "if (ringing || item == null", "if (item == null"),
    ("异步刷怪不管原铃", BELL, "SpawnHereAsync(CanSummon)", "SpawnHereAsync(null)"),
    ("没请来也销毁铃", BELL, "if (lord != null && item != null && !item.IsBeingDestroyed)", "if (item != null && !item.IsBeingDestroyed)"),
    ("没打齐就有配方", BELL, "== StormEnvoyRules.AllBeaten; }", "!= 0; }"),
    ("切图没接", RUNTIME, "if (StormArmsController.Instance != null) StormArmsController.Instance.OnSceneChanged();", ""),
    ("不先载模型包", REGISTRY, "EquipmentBundles = new string[] { BestiaryItems.GearBundleName },\n                FallbackLoader = StormArmsConfig.EnsureRegistered", "FallbackLoader = StormArmsConfig.EnsureRegistered"),
]


def main():
    raw = {}
    for path in FILES + WIRES:
        full = ROOT / path
        if not full.is_file():
            print("StormArmsGuard: FAIL\n  - 缺文件 " + path)
            return 1
        raw[path] = full.read_text(encoding="utf-8-sig").replace("\r\n", "\n")
    clean = {p: clean_source(t) for p, t in raw.items()}
    errors = check(clean)
    if not errors:
        for label, path, old, new in REVERSE:
            if raw[path].count(old) != 1:
                errors.append("反向检查「%s」找不到要破坏的那一句（%d 处）" % (label, raw[path].count(old)))
                continue
            broken = dict(clean)
            broken[path] = clean_source(raw[path].replace(old, new))
            if not check(broken):
                errors.append("反向检查「%s」没有转红" % label)
    if errors:
        print("StormArmsGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormArmsGuard: PASS（%d 条反向检查全部转红）" % len(REVERSE))
    return 0


if __name__ == "__main__":
    sys.exit(main())
