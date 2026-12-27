#!/usr/bin/env python3
"""BossDisplacementImmunityGuard — 玩家武器的位移控制不落到 Boss 身上（owner 2026-12-25 定）。

1. 焚皇断界戟的挑飞和拉扯：所有 Boss 和巢穴主不吃，小怪照旧（认法见第 5 条）。
   这两下每帧用官方 SetPosition 搬人，那个函数会把角色物体关掉再打开，官方开火任务一停就松开扳机，
   连着打 Boss 就一直出不了招。判断必须排在起协程之前。
2. 巢穴主一律不吃星阙、折月的击退，也不被龙王枪奇点拽（CR-2026-12-25-KB01）：它自己的移动每帧都写官方那一份强制速度，
   推不推得动原先看引擎每帧的先后。写成规矩，三处都要先认出巢穴主再排队。
3. 「是不是巢穴主」只有 BestiaryWeaponTraits.IsLairLord 一份，IsBoss 也走它。
4. 望月川泄压水枪和闸刀：所有 Boss 和巢穴主冲不动（不用 SetPosition 推），也定不住（不减速到零、不停 AI），闸刀的 0.6 秒硬直也不吃；
   伤害、湿身、灭火、电弧照吃。owner 同日用三道选项题分别定的，所以推、水柱定住、闸刀定住各有一条断言。
   谁算 Boss 走共用的 ImmuneToPlayerDisplacement，自己不另写一份，更不许看血条图标（天空岛和望月川的普通守备借官方 Boss 的身子，图标没换）。

5. 玩家武器「认谁是 Boss」只有 BestiaryWeaponTraits.IsBoss 一份（ImmuneToPlayerDisplacement 只是转发）：首领标记、地图版 Boss、巢穴主；
   官方也给三种跟班挂了首领标记（雇佣兵、噗咙、落单的蝇蝇队员），owner 同日选了按小怪算，按名字键放行，没有血量门槛；
   标记可能为假的 Boss 按名字键（幽灵女巫、龙裔遗族、焚天龙皇、丧尸模式 Boss、官方的观测者）；官方 LittleBoss 没有名字键，按预设资源名。
   观测者不许按资源名认：Mode E / F 把预设克隆一份挂回去，资源名带 (Clone)，按资源名就认不出（12-25 当天查出当天改掉）。
   不许看血条的 Boss 图标：12-25 上午断界戟加过「认图标」，把天空岛和望月川借首领身子的普通守备也算成了 Boss，当天查出当天改掉
   （CR-2026-12-25-BC02）；龙王枪奇点原先只看图标，同一个毛病（CR-2026-12-25-SG01）。断界戟和奇点都调这一份；
   百兽志武器（拉近、钉住、减速打折）、套装击退、岚式武器的推拉也认这一份（owner 同日定统一，CR-2026-12-25-BW01）。

文本守卫只能钉住「判断在、排在前面」，防不住判断本身写错；真推没推动要在游戏里量。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

HALBERD = "Integration/DragonKing/Weapons/FenHuangComboManager.cs"
TRAITS = "Integration/Bestiary/BestiaryWeaponTraits.cs"
STAFF = "Integration/NewWeapons/AstralStaff/AstralStaffController.cs"
ZHEYUE = "Integration/NewWeapons/Zheyue/ZheyueCombat.cs"
SINGULARITY = "Integration/DragonKing/Weapons/DragonKingBossGunSpecialAmmo.cs"
LANCE = "Moonwatch/MoonwatchAbilities.cs"
ZOMBIE_LOOK = "ZombieMode/ZombieModeBossVisuals.cs"
STORM = "Integration/NewWeapons/StormArms/StormArmsCombat.cs"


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


def before(text, first, second):
    """first 和 second 都在，且 first 排在 second 前面。"""
    a = text.find(first)
    b = text.find(second)
    return a >= 0 and b >= 0 and a < b


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    halberd = read(HALBERD)
    traits = read(TRAITS)
    staff = read(STAFF)
    zheyue = read(ZHEYUE)
    singularity = read(SINGULARITY)
    lance = read(LANCE)
    for path, text in ((HALBERD, halberd), (TRAITS, traits), (STAFF, staff), (ZHEYUE, zheyue), (SINGULARITY, singularity), (LANCE, lance)):
        require(text, "缺少 " + path)
    if errors:
        print("FAIL BossDisplacementImmunityGuard\n  " + "\n  ".join(errors))
        return 1

    # ---- 1. 断界戟：Boss 不吃挑飞和拉扯
    suppress = body(halberd, "private static bool ShouldSuppressBossCrowdControl(CharacterMainControl targetChar)")
    require(suppress, HALBERD + "：找不到唯一的 ShouldSuppressBossCrowdControl")
    require("if(BestiaryWeaponTraits.ImmuneToPlayerDisplacement(targetChar)){returntrue;}" in suppress,
            HALBERD + "：ShouldSuppressBossCrowdControl 要问 BestiaryWeaponTraits.ImmuneToPlayerDisplacement（Boss 和巢穴主不吃挑飞和拉扯）")
    require("GetCharacterIcon" not in suppress and "BossCharacterIcon" not in suppress,
            HALBERD + "：ShouldSuppressBossCrowdControl 不许再按血条的 Boss 图标认，自制图的普通守备会被算成 Boss")
    require("DragonDescendantAbilityController" in suppress and "DragonKingAbilityController" in suppress,
            HALBERD + "：龙裔遗族和龙王原有的豁免不能丢")
    for name, signature, start in (
            ("ApplyPull", "private static void ApplyPull(Transform target, CharacterMainControl holder, float distance)", "PullCoroutine("),
            ("ApplyLaunch", "private static void ApplyLaunch(Transform target, CharacterMainControl holder, float height)", "LaunchCoroutine(")):
        text = body(halberd, signature)
        require(text, HALBERD + "：找不到唯一的 " + name)
        require(before(text, "if(ShouldSuppressBossCrowdControl(targetChar)){return;}", start),
                HALBERD + "：" + name + " 要先问 ShouldSuppressBossCrowdControl 再起 " + start[:-1])
    launch = body(halberd, "private static void ApplyLaunch(Transform target, CharacterMainControl holder, float height)")
    require(before(launch, "if(ShouldSuppressBossCrowdControl(targetChar)){return;}", "TryPauseEnemyGroundConstraint("),
            HALBERD + "：ApplyLaunch 要先问 ShouldSuppressBossCrowdControl 再暂停地面约束，不然 Boss 不挑飞却会离地")

    # ---- 3. 巢穴主的判断只有一份
    lair = body(traits, "internal static bool IsLairLord(CharacterMainControl c)")
    require(lair, TRAITS + "：找不到唯一的 IsLairLord")
    require("returnfamily!=null&&family.Slot==BestiarySlot.Lair;" in lair,
            TRAITS + "：IsLairLord 要按家族槽位 BestiarySlot.Lair 认巢穴主")
    boss = body(traits, "internal static bool IsBoss(CharacterMainControl c)")
    require(boss, TRAITS + "：找不到唯一的 IsBoss")
    require(boss.startswith("if(c.characterPreset!=null&&c.characterPreset.isBoss&&!IsFlaggedMinion(c.characterPreset.nameKey))returntrue;")
            and "if(BestiaryMapBossLoot.Owns(c))returntrue;" in boss
            and "if(IsUnflaggedBoss(c.characterPreset))returntrue;" in boss and boss.endswith("returnIsLairLord(c);"),
            TRAITS + "：IsBoss 要认官方 Boss 标记（三种跟班除外）、地图版 Boss、标记为假的那几位（IsUnflaggedBoss），最后落到 IsLairLord")
    minion = body(traits, "private static bool IsFlaggedMinion(string key)")
    require(minion == 'returnkey=="Cname_Usec"||key=="Cname_StormBoss1_Child"||key=="Cname_Boss_Fly_Alone";',
            TRAITS + "：挂着首领标记却按小怪算的只有雇佣兵、噗咙、落单的蝇蝇队员三种，按名字键点名（要加要减先问 owner）")
    # 按「.Slot==BestiarySlot.Lair」数，不带变量名：换个名字再抄一遍也算重复。
    require(compact(traits + staff + zheyue + singularity + halberd + lance).count(".Slot==BestiarySlot.Lair") == 1,
            "巢穴主的判断只留 BestiaryWeaponTraits.IsLairLord 一份，别处不要再抄一遍")

    # ---- 2. 巢穴主不吃击退和拽
    knock = body(staff, "private void AddKnockback(CharacterMainControl victim, Vector3 velocity)")
    require(knock, STAFF + "：找不到唯一的 AddKnockback")
    require(before(knock, "if(BestiaryWeaponTraits.IsLairLord(victim))return;", "knocks.Add("),
            STAFF + "：AddKnockback 要先跳过巢穴主再排击退")
    require(before(knock, "catch{return;}", "knocks.Add("),
            STAFF + "：认不出目标时放弃击退，不把它当普通敌人推")

    push = body(zheyue, "private static void Push(CharacterMainControl victim, Vector3 velocity)")
    require(push, ZHEYUE + "：找不到唯一的 Push")
    require(before(push, "if(BestiaryWeaponTraits.IsLairLord(victim))return;", "Knocks.Add("),
            ZHEYUE + "：Push 要先跳过巢穴主再排击退")

    icon = body(singularity, "private static bool IsBoss(CharacterMainControl character)")
    require(icon, SINGULARITY + "：找不到唯一的 IsBoss")
    require("returnBestiaryWeaponTraits.ImmuneToPlayerDisplacement(character);" in icon
            and "GetCharacterIcon" not in icon and "BossCharacterIcon" not in icon,
            SINGULARITY + "：奇点的 IsBoss 只转发 BestiaryWeaponTraits.ImmuneToPlayerDisplacement，不许看血条图标")
    refresh = body(singularity, "private void RefreshPullTargets()")
    require(refresh, SINGULARITY + "：找不到唯一的 RefreshPullTargets")
    require(before(refresh, "||IsBoss(character)){continue;}", "pullTargets.Add(character);"),
            SINGULARITY + "：RefreshPullTargets 要先用 IsBoss 排除再进拽的名单")

    # ---- 5. 「认谁是 Boss」只有一份，不看血条图标
    immune = body(traits, "internal static bool ImmuneToPlayerDisplacement(CharacterMainControl c)")
    require(immune == "returnc!=null&&IsBoss(c);",
            TRAITS + "：ImmuneToPlayerDisplacement 只做空判断后转给 IsBoss，名单不许在这里另写一份")
    unflagged = body(traits, "private static bool IsUnflaggedBoss(CharacterRandomPreset preset)")
    require(unflagged, TRAITS + "：找不到唯一的 IsUnflaggedBoss")
    for key in ("OfficialObserverKey", "PhantomWitchConfig.BossNameKey", "DragonDescendantConfig.BOSS_NAME_KEY", "DragonKingConfig.BossNameKey"):
        require("key==" + key in unflagged, TRAITS + "：IsUnflaggedBoss 要按名字键 " + key + " 认（它的首领标记可能是假的）")
    require("key.StartsWith(ZombieBossKeyPrefix,StringComparison.Ordinal)" in unflagged,
            TRAITS + "：IsUnflaggedBoss 要按展示预设的键前缀认丧尸模式 Boss")
    require(unflagged.startswith("if(preset==null)returnfalse;stringkey=preset.nameKey;if(string.IsNullOrEmpty(key))returnpreset.name==OfficialLittleBossPreset;returnkey==")
            and unflagged.count("preset.name") == 2 and unflagged.count("return") == 3,
            TRAITS + "：资源名只在名字键空着时读，只认 LittleBoss；有名字键的一律按键认（Mode E / F 克隆预设，资源名带 (Clone)），也不必每次都分配字符串")
    process = body(traits, "private static void Process(Pending p, CharacterMainControl main, float now)")
    require("boolboss=IsBoss(victim);" in process,
            TRAITS + "：百兽志武器的拉近 / 钉住 / 减速打折和套装击退要用 IsBoss 这一份认 Boss")
    storm = read(STORM)
    require("!BestiaryWeaponTraits.IsBoss(target.Who)" in body(storm, "internal static bool Light(StormArmsTarget target)"),
            STORM + "：岚式武器推不推得动要用 BestiaryWeaponTraits.IsBoss 这一份认 Boss")
    flat = compact(traits)
    require('privateconststringOfficialLittleBossPreset="EnemyPreset_LittleBoss";' in flat
            and 'privateconststringOfficialObserverKey="Cname_RaiderIce";' in flat,
            TRAITS + "：官方有图标没标记的首领只有两个：LittleBoss 按资源名 EnemyPreset_LittleBoss，观测者按名字键 Cname_RaiderIce")
    require('privateconststringZombieBossKeyPrefix="BossRush_ZombieMode_Boss_";' in flat,
            TRAITS + "：丧尸 Boss 的键前缀是 BossRush_ZombieMode_Boss_（带 Boss_，放宽了普通丧尸也会命中）")
    zombie = read(ZOMBIE_LOOK)
    require('displayPreset.nameKey="BossRush_ZombieMode_Boss_"+instance.Kind;' in compact(zombie),
            ZOMBIE_LOOK + "：丧尸 Boss 展示预设的名字键要和 ZombieBossKeyPrefix 同一个前缀")
    require("GetCharacterIcon" not in unflagged and "GetCharacterIcon" not in boss and "BossCharacterIcon" not in traits
            and "BossCharacterIcon" not in halberd and "BossCharacterIcon" not in singularity and "BossCharacterIcon" not in storm,
            "认 Boss 不许看血条图标：天空岛和望月川的普通守备借官方首领的身子，标记关了、图标还在")

    # ---- 4. 泄压水枪：推和定住各管各的
    water = body(lance, "private void TickWater(MoonwatchGear gear, bool down, Vector3 front)")
    require(water, LANCE + "：找不到唯一的 TickWater")
    require(before(water, "boolboss=Unmoved(who);", "if(!boss)gear.Tools.Hold(who,.12f,true);") and water.count(".Hold(") == 1,
            LANCE + "：水柱定住敌人前要先问 Unmoved，Boss 和巢穴主定不住")
    require(before(water, "boolboss=Unmoved(who);", "if(!boss)Shove(who,front);") and water.count("Shove(") == 1,
            LANCE + "：水柱往前推之前要先问 Unmoved，Boss 和巢穴主冲不动")
    require(compact(lance).count(".SetPosition(") == 1 and ".SetPosition(" in body(lance, "private static void Shove(CharacterMainControl who, Vector3 front)"),
            LANCE + "：搬人只留 Shove 里那一处 SetPosition，别绕开判断")
    unmoved = body(lance, "private static bool Unmoved(CharacterMainControl who)")
    require(unmoved == "returnBestiaryWeaponTraits.ImmuneToPlayerDisplacement(who);",
            LANCE + "：Unmoved 只许转给 BestiaryWeaponTraits.ImmuneToPlayerDisplacement，谁算 Boss 全仓库只留一份")

    # ---- 4b. 闸刀：合闸和跳闸都走 Shock，定住前先问；跳到 Boss 身上的那段抽搐只闪一下
    shock = body(lance, "private void Shock(MoonwatchGear gear, CharacterMainControl target, Vector3? at)")
    require(shock.startswith("if(!Unmoved(target))gear.Tools.Hold(target,.6f,true);") and "Hit(target,65,ElementTypes.electricity,at);" in shock,
            LANCE + "：闸刀电击定住敌人前要先问 Unmoved，Boss 和巢穴主电不住，伤害照吃")
    require(compact(lance).count(".Hold(") == 2,
            LANCE + "：定住敌人只有水柱和闸刀两处，新加的也要先问 Unmoved")
    arc = body(lance, "private void ArcAcross(Vector3 from, Vector3 to, bool wet, bool unmoved)")
    require("if(!end||!unmoved)return;" in arc and "emission.burstCount=1;" in arc and "ArcAcross(root,next.transform.position,wet,Unmoved(next));" in compact(lance),
            LANCE + "：电弧跳到 Boss 身上只闪一下，那段 0.6 秒的抽搐说的是「僵住了」")

    if errors:
        print("FAIL BossDisplacementImmunityGuard")
        for e in errors:
            print("  " + e)
        return 1
    print("PASS BossDisplacementImmunityGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
