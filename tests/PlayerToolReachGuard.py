#!/usr/bin/env python3
"""PlayerToolReachGuard — 主角手上的家伙打得着没进清点的敌人（2026-12-25，实机查出）。

百兽志的出击清点只收地图守军、官方刷的和它自己的成员。岚君、三只岚使、险境的追猎者和侍从、仓库区的断风游猎、玩家亡魂都不在里面，
望月川的水枪、闸刀、喇叭、捕兽夹和百兽志的道钉夹原先只问清点，对着他们一下也不中（水枪冲 3 秒、140 帧、0 次命中）。

1. MoonwatchGear.Nearby(direct)：看完清点再按受击体补一次物理查询，和清点共用一份按生命去重。
2. 主角手上的家伙和到站铃（说明写「数 25 米内活着的敌人」，只数人头）传 direct。落箱、涨水、掉月亮照旧只认清点：
   后两样按生命上限扣真伤，岚君的最快击杀时长（BossKillPace）不减真伤，一起补的话掉月亮能把它一下砸死。
   Moonwatch 目录里别的文件叫 Nearby 只许三个参数：写成 direct: true 或者传个变量也算放宽。
3. 岚君和岚使的受击球不挂在角色身上，角色那一点悬在头底下：水枪和闸刀要按碰着的那颗球算，
   隔着墙不算打中（水柱停在墙面，粗 0.4 米的圆头还会伸过去），伤害数字也跳在碰着的地方。
4. 讲解喇叭震不住 Boss；捕兽夹、道钉夹 Boss 踩上不触发、夹子留着（owner 2026-12-25 选）。认 Boss 都走共用的
   BestiaryWeaponTraits。Hold 自己不能认 Boss：望月川的机关定住头目、头目定住主角也走它。

文本守卫钉不住距离和手感，真打没打中要在游戏里看。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

GEAR = "Moonwatch/MoonwatchGear.cs"
HANDS = "Moonwatch/MoonwatchAbilities.cs"
TOOLS = "Moonwatch/MoonwatchTools.cs"
SPIKES = "Bestiary/Consumables/BestiaryConsumables.cs"
# 环境：只认清点（这几份里至少各有一处；Moonwatch 目录其余文件要是也叫了 Nearby，同样只许三个参数）
LISTED_ONLY = ("Moonwatch/MoonwatchMachinery.cs", "Moonwatch/MoonwatchScenery.cs", "Moonwatch/MoonwatchStage.cs")


def read(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return ""
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        return clean_source(fh.read())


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


def lookups(source):
    """每一处查人的 Nearby( 调用，参数按最外层逗号切开；定义那一处不算。"""
    out = []
    for hit in re.finditer(r"\bNearby\s*\(", source):
        if re.search(r"\bint\s+$", source[:hit.start()]):
            continue
        parts, depth, start, i = [], 1, hit.end(), hit.end()
        while i < len(source) and depth:
            ch = source[i]
            depth += (ch in "([{") - (ch in ")]}")
            if depth == 0 or (depth == 1 and ch == ","):
                parts.append(compact(source[start:i]))
                start = i + 1
            i += 1
        out.append(parts)
    return out


def before(text, *parts):
    at = -1
    for part in parts:
        at = text.find(part, at + 1)
        if at < 0:
            return False
    return True


def myriad_swap_valid(active):
    use = body(active, "internal static void UseTotem(int id)")
    aim = body(active, "private static CharacterMainControl SwapTarget()")
    request = body(active, "private static bool TrySwap(int id)")
    swap = body(active, "internal static bool TrySwapTo(int id, CharacterMainControl enemy)")
    landing = body(active, "private static bool SafeLanding(Vector3 point)")
    # 当前游戏的 AimTarget 只有 getter 读取旧字段，鼠标实际更新的是 AimScreenPoint。
    # 入口、选中对象和移动必须连在同一路径上，不能只留下没调用的射线查询。
    return (
        "if(id==BossRushItemIds.MyriadSwapDrum&&!TrySwap(id))MissedSwap();" in use
        and "Duckov.UI.NotificationText.Push(" in body(active, "internal static void MissedSwap()")
        and ".AimTarget" not in aim + request + swap + use
        and before(request, "varenemy=SwapTarget();", "returnTrySwapTo(id,enemy);")
        and before(aim, "LevelManager.Instance.InputManager;", "GameCamera.Instance;", "rig.renderCamera",
                   "camera.ScreenPointToRay(input.AimScreenPoint);", "damageReceiverLayerMask",
                   'LayerMask.GetMask("HeadCollider")',
                   "if(!Physics.Raycast(ray,outhit,camera.farClipPlane,mask,QueryTriggerInteraction.Collide))returnnull;",
                   "hit.collider.GetComponentInParent<DamageReceiver>()", "returnreceiver.health.TryGetCharacter();",
                   "hit.collider.GetComponentInParent<HeadCollider>()", "head.GetComponentInParent<CharacterMainControl>()")
        and before(landing, "returnPhysics.Raycast(", "groundLayerMask", "&&!Physics.CheckCapsule(", "wallLayerMask")
        and before(swap, "id!=BossRushItemIds.MyriadSwapDrum", "enemy.Health.IsDead||enemy==player)returnfalse;",
                   "a=player.transform.position,b=enemy.transform.position;",
                   "if(!MyriadGearRules.CanSwap((a-b).sqrMagnitude,BestiaryWeaponTraits.IsBoss(enemy),"
                   "Team.IsEnemy(player.Team,enemy.Team),!StormArmsCombat.Walled(a,b+Vector3.up),Time.time,swapReady)"
                   "||!SafeLanding(a)||!SafeLanding(b))returnfalse;",
                   "rooms.CanExchange(a,b)", "rooms.StageExchange(enemy,b)", "enemy.SetPosition(a);", "player.SetPosition(b);",
                   "swapReady=Time.time+MyriadGearRules.SwapCooldown;", "returntrue;")
        and (use + aim + swap).count(".SetPosition(") == 2
        and (use + aim + swap).count("swapReady=") == 1
    )


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    gear, hands, tools, spikes = read(GEAR), read(HANDS), read(TOOLS), read(SPIKES)
    for path, text in ((GEAR, gear), (HANDS, hands), (TOOLS, tools), (SPIKES, spikes)):
        require(text, "缺少 " + path)

    # ---- 1. 清点之后再补一次物理查询
    nearby = body(gear, "internal int Nearby(Vector3 at, float radius, List<CharacterMainControl> result, bool direct = false)")
    require(nearby, GEAR + "：找不到唯一的 Nearby(…, bool direct = false)")
    require(before(nearby, "boollisted=raid!=null&&raid.Level==LevelManager.Instance;", "if(listed){", "raid.OfficialCharacters",
                   "if(!listed||direct){", "Physics.OverlapSphereNonAlloc(", "Consider(who,at,radius,result,", "returncounted.Count;"),
            GEAR + "：清点看完，direct 时还要按受击体补一次物理查询；没有清点的模式照旧只靠这次查询")
    consider = body(gear, "private void Consider(CharacterMainControl who, Vector3 at, float radius, List<CharacterMainControl> result, Vector3? body = null)")
    require("!counted.Add(who.Health)" in consider and "Team.IsEnemy(main.Team,who.Team)" in consider,
            GEAR + "：两边共用一份按生命去重，只收敌人")

    # ---- 2. 谁传 direct
    for path, text, want in ((HANDS, hands, 2), (TOOLS, tools, 2), (GEAR, gear, 1)):
        got = lookups(text)
        require(len(got) == want and all(len(c) == 4 and c[3] in ("true", "direct:true") for c in got),
                path + "：水枪、闸刀、喇叭、捕兽夹和到站铃查人都要传 direct，不然够不着岚君、岚使、险境追猎者、断风游猎和玩家亡魂")
    folder = os.path.join(ROOT, "Moonwatch")
    for path in ["Moonwatch/" + name for name in sorted(os.listdir(folder)) if name.endswith(".cs")]:
        if path in (HANDS, TOOLS, GEAR):
            continue
        got = lookups(read(path))
        require(got or path not in LISTED_ONLY, path + "：找不到查人的调用，同步本守卫")
        require(all(len(c) == 3 for c in got),
                path + "：落箱、涨水、掉月亮只认清点，传了 direct 会把岚君一下砸死")

    # ---- 3. 大家伙按碰着的那颗球算
    require("boolbig=!receiver.transform.IsChildOf(who.transform);if(big)apart.Add(who);" in nearby and nearby.startswith("result?.Clear();apart.Clear();"),
            GEAR + "：受击体不挂在角色身上的（岚君、岚使）要记进 apart，每次查询先清空")
    touches = body(gear, "internal bool Touches(CharacterMainControl who, Vector3 from, Vector3 to, float thick, out Vector3 spot)")
    require("Physics.OverlapCapsuleNonAlloc(from,to,thick," in touches and "receiver.health!=who.Health" in touches and ".ClosestPoint(from)" in touches,
            GEAR + "：Touches 要看这一段碰着它哪颗受击球")
    water = body(hands, "private void TickWater(MoonwatchGear gear, bool down, Vector3 front)")
    require(before(water, "boolbig=gear.Apart(who);if(big){if(!gear.Touches(who,start,start+front*reach,.4f,outv))continue;v-=start;}elseif(z<0||z>reach||",
                   "if(Physics.Linecast(start,start+v,GameplayDataSettings.Layers.wallLayerMask,QueryTriggerInteraction.Ignore))continue;",
                   "Soak(who);", "Hit(who,4,ElementTypes.physics,big?start+v:(Vector3?)null);"),
            HANDS + "：水枪冲岚君、岚使要看水柱碰着身子没有，数字跳在碰着的地方；普通敌人照旧按身子中间算；两种都不能隔墙打中")
    arc = body(hands, "private void TickArc(MoonwatchGear gear, bool down, Vector3 front)")
    require(before(arc, "boolbig=gear.Apart(who);if(big){", "if(!gear.Touches(who,chest,chest,1.5f,outchest))continue;", "elseif(delta.sqrMagnitude>9||",
                   "if(Physics.Linecast(", "struck.Add(who);", "root=chest-Vector3.up;}", "Shock(gear,who,big?chest:(Vector3?)null);"),
            HANDS + "：闸刀劈岚君、岚使要看身前三米里碰着身子没有，数字和电弧从碰着的地方出来；普通敌人照旧按三米和朝向算")
    require("damagePoint=at??who.transform.position+Vector3.up*.7f" in compact(hands),
            HANDS + "：没给落点的照旧跳在身子中间")
    snap = body(tools, "internal void Tick(MoonwatchGear gear)")
    require(before(snap, "gear.Nearby(at,.7f,targets,true);who=null;",
                   "foreach(varnearintargets)if(!gear.Apart(near)&&!BestiaryWeaponTraits.ImmuneToPlayerDisplacement(near)){who=near;break;}",
                   "targets.Clear();if(!who)continue;", "trap.RemoveAt=Time.time+2;", "Hold(who,2,false);"),
            TOOLS + "：捕兽夹 Boss 踩上不触发、夹子留着，旁边的小怪照样夹；岚君从上头扫过不算踩")
    shout = body(tools, "internal void Shout(MoonwatchGear gear, CharacterMainControl who)")
    require("foreach(varvictimintargets)if(!BestiaryWeaponTraits.ImmuneToPlayerDisplacement(victim))Hold(victim,1,true);" in shout,
            TOOLS + "：讲解喇叭震不住 Boss，小怪照旧")
    hold = body(tools, "internal void Hold(CharacterMainControl who, float seconds, bool stun)")
    require(hold and "ImmuneToPlayerDisplacement" not in hold and "IsBoss" not in hold,
            TOOLS + "：Hold 里不能认 Boss：望月川的机关定住头目、头目定住主角都走它")

    # ---- 4. 道钉夹
    scan = body(spikes, "private void ScanTraps(float now)")
    require(before(scan, "current.OfficialCharacters", "if(victim==null){StormArmsCombat.Around(owner,trap.At,BestiaryConsumableRules.TrapRadius,strays);",
                   "strays.Clear();", "if(victim!=null)Spring(") and scan.count("if(Steps(trap,") == 3 and scan.count("Steps(") == 3
            and "isBoss" not in scan and "BestiaryMapBossLoot" not in scan,
            SPIKES + "：道钉夹看完清点还要补一次没进清点的，三处都只问 Steps，不另写认 Boss 的办法")
    steps = body(spikes, "private bool Steps(Trap trap, CharacterMainControl c)")
    require(before(steps, "if(!BestiaryConsumableRules.TrapCatches(", "returnfalse;",
                   "returnBestiaryConsumableRules.TrapTriggers(owner!=null&&Team.IsEnemy(owner.Team,c.Team),BestiaryWeaponTraits.IsBoss(c),h==null||h.IsDead);"),
            SPIKES + "：道钉夹 Boss 踩上不触发，认法走 BestiaryWeaponTraits.IsBoss；先量踩没踩上再问")

    # 万间装备可以带去别的图。定音槌允许短晕头目，换位鼓不能交换头目。
    active = read("Integration/Myriad/MyriadActiveGear.cs")
    swing = body(active,"internal static void Swing(CharacterMainControl who)")
    require(before(swing,"StormArmsCombat.Around(","MyriadGearRules.OnRing(","MyriadGearRules.Stun(BestiaryWeaponTraits.IsBoss(enemy))"),
            "万间定音槌须做真实范围检测、鼓环判定、按头目身份缩短眩晕")
    require(myriad_swap_valid(active),
            "万间换位鼓须沿准星像素射线选受击体，排除首领、友军、超距、隔墙与危险落点，双方移动后才计冷却")
    # 对照易漏的退化。对内存中的源码逐个改一处，防止只保留空壳方法也通过。
    for token, replacement in (
        ("!TrySwap(id)", "false"),
        ("TrySwapTo(id, enemy)", "true"),
        ("rooms.StageExchange(enemy, b)", "false"),
        ("SwapTarget();", "input.AimTarget;"),
        ("ScreenPointToRay(input.AimScreenPoint)", "ScreenPointToRay(Vector2.zero)"),
        ("hit.collider.GetComponentInParent<DamageReceiver>()", "input.AimTarget.GetComponentInParent<DamageReceiver>()"),
        ("(a-b).sqrMagnitude", "0f"),
        ("BestiaryWeaponTraits.IsBoss(enemy)", "false"),
        ("Team.IsEnemy(player.Team,enemy.Team)", "true"),
        ("!StormArmsCombat.Walled(a,b+Vector3.up)", "true"),
        ("!SafeLanding(a)", "false"),
        ("!SafeLanding(b)", "false"),
        ("player.SetPosition(b);", ""),
        ("enemy.SetPosition(a);", "swapReady=Time.time; enemy.SetPosition(a);"),
    ):
        broken = active.replace(token, replacement)
        require(broken != active and not myriad_swap_valid(broken), "换位鼓守卫未能拦截反例 " + token)

    if errors:
        print("FAIL PlayerToolReachGuard")
        for e in errors:
            print("  " + e)
        return 1
    print("PASS PlayerToolReachGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
