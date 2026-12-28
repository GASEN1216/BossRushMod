"""BossKillPaceGuard: 自定义 Boss 按预定击杀时长减伤（2026-12-23 owner 拍板）的接线。

算法由执行回归 BestiaryRules 的 BossKillPaceTests 跑，插入点由 IntegrationThirdReviewFixes 的 BossKillPaceCases
对官方 Hurt 与正式游戏 DLL 跑；本守卫只核源码结构，不证明手感。

1. 入口只有一处：BossKillPacePatch 插在元素循环之前（跳出来的数字就是真掉的血），对不上就抛错拒绝安装。
2. 以后新加的 Boss 自动有：认 Boss 靠 isBossCharacter 加本 Mod 的名字（BossRush_ 开头），不靠登记名单；官方 Boss 和别的 Mod 的 Boss 标成不减。
3. 自动认不出来的要手动 Enroll：岚化官方首领、巢穴主、丧尸 Boss、望月川合龙班；岚君和岚使单独定时长。
   新加的巢穴主式身体（关掉 Boss 身份又自己写血量的）也要在这里登记。
4. 只减玩家这边打的；处决一类用 realDamage 跳过。以主角的名义打 MaxHealth 倍数的脚本伤害必须写 realDamage，
   否则会被减伤拦住，Boss 杀不死。
5. 断招按减伤前的伤害攒（Raw），招式里另外多扣的血也走进度表（Extra）：伤害再高也打不进定的秒数。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
SKIP = {"tests", "Build", "docs", "output", "tmp", "wiki-site", "鸭科夫源码", ".git", ".claude", ".codex_tmp", ".kiro"}
ENROLLED = {
    "Bestiary/StormSurge/StormSurgeBuff.cs": ("internal static bool TryBuffHead(",
        "if (IsOfficialBoss(c) && CodexOfficialBossRegistry.IsOfficialBoss(c.characterPreset.nameKey)) "
        "BossKillPace.Enroll(c, seconds: BossKillPaceRules.OfficialStormHeadSeconds); "
        "else BossKillPace.Enroll(c, BossKillPaceRules.StormHead);"),
    "Bestiary/Lair/BestiaryLairs.cs": ("internal bool OnBossCreated(", "BossKillPace.Enroll(c, stormLair: member.Storm);"),
    "ZombieMode/ZombieModeRuntimeModule_EnemyRuntime.cs":
        ("internal ZombieModeEnemyRuntimeMarker RegisterZombieModeEnemyRuntimeShell(", "if (isBoss) BossKillPace.Enroll(enemy, BossKillPaceRules.Horde);"),
    "Moonwatch/MoonwatchCrewChief.cs": ("internal static bool TryApply(", "BossKillPace.Enroll(created);"),
    "Integration/SandstormChampion/SandstormChampionBoss.cs":
        ("internal static async UniTask<CharacterMainControl> SpawnAsync(", "if (!map) BossKillPace.Enroll(boss, 1f, BossKillPaceRules.ArenaChampionSeconds);"),
    "Integration/BossSignature/Storm/StormEnvoyHost.cs":
        ("internal static async UniTask<StormEnvoy> SpawnAsync(", "BossKillPace.Enroll(shell.Boss, 1f, StormEnvoyRules.KillSeconds);"),
    "Integration/BossSignature/Storm/StormLordHost.cs":
        ("internal static async UniTask<StormLord> SpawnAsync(", "BossKillPace.Enroll(shell.Boss, 1f, StormLordRules.KillSeconds);"),
}
SCRIPTED = re.compile(r"damageValue = (?:Mathf\.Max\(1f, )?[^;]*MaxHealth \* (\d+)f")


def read(path):
    return " ".join(clean_source((ROOT / path).read_text(encoding="utf-8-sig")).split())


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


def ordered(src, parts):
    at = -1
    for part in parts:
        at = src.find(part, at + 1)
        if at < 0:
            return False
    return True


def main():
    errors = []

    def need(ok, message):
        if not ok:
            errors.append(message)

    patch = read("Patches/Combat/BossKillPacePatch.cs")
    inject = body(patch, "internal static IEnumerable<CodeInstruction> Inject(")
    need("[HarmonyPatch(typeof(Health), nameof(Health.Hurt))]" in patch and patch.count("[Harmony") == 2, "1 只有一个补丁、只用 Transpiler")
    need(ordered(inject, ["TryFindObservationPoint(", "throw new InvalidOperationException(", "nameof(DamageInfo.elementFactors)", "at = i - 1",
                          "throw new InvalidOperationException(", "nameof(BossKillPace.Shape)", "labels.AddRange(codes[at].labels)", "codes[at].labels.Clear();",
                          "codes.InsertRange(at, injected);"]), "1 插在元素循环之前、标签跟着挪、对不上就拒绝安装")

    pace = read("Integration/BossSignature/BossKillPace.cs")
    shape, of = body(pace, "internal static float Shape("), body(pace, "private static BossKillPace Of(")
    need(ordered(shape, ["Scripted(info)", "ZombieModeDamageRuntime.IsPlayerSideAttack(info.fromCharacter)", "return damage;",
                         "pace.Exempt", "pace.clock.Take(pace.raw, life, maxHealth, seconds, Time.time) / weight"]),
         "4 只减玩家这边打的，处决不减，算完元素抗性再除回去")
    need(ordered(of, ["CodexBossCatalog.IsCustomBossKey(key)", "!c.isBossCharacter) return null;", "AddComponent<BossKillPace>()", "pace.Exempt = !ours && !OwnName(key);",
                      "if (key == DragonKingConfig.BossNameKey) pace.strength = BossKillPaceRules.FinalBoss;"]),
         "2 新 Boss 自动认：身份是 Boss 且名字是本 Mod 的；龙皇按压轴的算")
    need("return info.damageType == DamageTypes.realDamage && !info.isFromBuffOrEffect;" in body(pace, "private static bool Scripted(")
         and "!Scripted(info)" in body(pace, "internal static float Raw("),
         "4 只放过脚本扣的血：龙焰灼烧也是 realDamage，持续伤害照减")
    need('key.StartsWith("BossRush_", StringComparison.Ordinal)' in body(pace, "private static bool OwnName("), "2 只认本 Mod 的名字：官方 Boss 和别的 Mod 的 Boss 都不减")
    need("finishing.damageType = DamageTypes.realDamage;" in body(read("ZombieMode/ZombieModeRuntimeModule_BossSilentDeathSweep.cs"),
         "private static void ForceZombieModeBossOfficialDeath("), "4 丧尸 Boss 的坏血补刀要写 realDamage")
    need("static readonly" not in pace and "private static BossKillClock" not in pace, "2 进度跟着 Boss 走，不放静态表")

    for path, (signature, call) in ENROLLED.items():
        need(call in body(read(path), signature), "3 " + path + " 里要有 " + call)
    need(ordered(body(pace, "internal float Seconds"), [
        "if (seconds > 0f) return seconds;", "float maxHealth = health != null ? health.MaxHealth : 0f;",
        "return stormLair.HasValue ? BossKillPaceRules.LairSecondsFor(maxHealth, stormLair.Value)",
        ": BossKillPaceRules.SecondsFor(maxHealth, strength);"
    ]) and "pace.stormLair = stormLair;" in body(pace, "internal static void Enroll("),
         "3 巢穴主根据生成时的岚化状态与当前生命上限限时，其他首领保留定时或生命曲线")
    need(ordered(body(pace, "internal static System.Action SaveEnrollment("), [
        "bool? lair = original != null ? original.stormLair : null;",
        "current.Exempt = wasExempt;", "current.strength = scale;", "current.seconds = limit;", "current.stormLair = lair;"
    ]), "3 临时岚化退出后恢复原先的免限伤、系数、固定时长和巢穴主状态")
    for name in ("StormEnvoy", "StormBossPilot", "StormHeadGale"):
        src = read("Integration/BossSignature/Storm/" + name + ".cs")
        need(re.search(r"dealt\[\w+\] \+= BossKillPace\.Raw\(", src) and not re.search(r"dealt\[\w+\] \+= info\.finalDamage", src),
             "5 " + name + "：断招按减伤前的伤害攒")

    lord = read("Integration/BossSignature/Storm/StormLord.cs")
    struck = body(lord, "private void Struck(DamageInfo info)")
    need(struck.count("ApplyPartDamage(") == 2 and ordered(struck, [
        "if (Time.time < downUntil) {", "if (Lands(StormLordPart.Eye, info))",
        "ApplyPartDamage(health, BossKillPace.Raw(health, info), StormLordRules.EyeFactor); return; }",
        "if (spot == null || !Lands(spot.Part, info)) return;",
        "float raw = BossKillPace.Raw(health, info);",
        "if (!info.isFromBuffOrEffect) ApplyPartDamage(health, raw, StormLordRules.GlowFactor);",
        "int i = (int)spot.Part;",
        "dealt[i] += raw;",
    ]), "5 岚君额头和亮金补伤互斥，只用原伤害攒断招")
    bonus = body(lord, "private static void ApplyPartDamage(")
    need(bonus.count("BossKillPace.Extra(") == 1 and ordered(bonus, [
        "float extra = Mathf.Min(raw * (factor - 1f), health.MaxHealth * BossKillPaceRules.HitShare - raw);",
        "if (!(life > 1f) || !(extra > 0f)) return;",
        "health.SetHealth(Mathf.Max(1f, life - BossKillPace.Extra(health, extra)));",
    ]), "5 岚君亮金和倒地补伤共用原命中的三成上限和击杀进度表")

    listing = (ROOT / "compile_official.bat").read_text(encoding="utf-8")
    for name in ("Integration\\BossSignature\\BossKillPaceRules.cs", "Integration\\BossSignature\\BossKillPace.cs", "Patches\\Combat\\BossKillPacePatch.cs"):
        need("echo(" + name in listing, "编译清单缺 " + name)

    for path in ROOT.rglob("*.cs"):
        parts = path.relative_to(ROOT).parts
        if parts[0] in SKIP:
            continue
        lines = clean_source(path.read_text(encoding="utf-8-sig", errors="replace")).splitlines()
        for i, line in enumerate(lines):
            found = SCRIPTED.search(line)
            if not found or int(found.group(1)) < 5:
                continue
            near = "\n".join(lines[max(0, i - 4):i + 8])
            if "new DamageInfo(attacker)" in near and "ModeHProductionCertification" in path.name:
                continue  # 打的是对面的鸭子，不是主角
            need("DamageTypes.realDamage" in near, "4 " + "/".join(parts) + ":" + str(i + 1) + " 脚本处决要写 DamageTypes.realDamage")
            need("isFromBuffOrEffect = true" not in near, "4 " + "/".join(parts) + ":" + str(i + 1) + " 脚本处决别写成持续伤害，会被减伤拦住")

    if errors:
        print("BossKillPaceGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("BossKillPaceGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
