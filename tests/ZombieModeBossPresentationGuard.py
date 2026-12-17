"""Boss 外形与战斗接线；只能证明结构，观感与碰撞需实机验收。"""
from pathlib import Path
import re
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parent.parent


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(text, signature):
    start = text.index(signature)
    opening = text.index("{", start)
    depth = 0
    for i in range(opening, len(text)):
        depth += (text[i] == "{") - (text[i] == "}")
        if depth == 0:
            return text[opening:i + 1]
    raise AssertionError(signature)


def main():
    boss = source("ZombieMode/ZombieModeRuntimeModule_BossController.cs")
    look = source("ZombieMode/ZombieModeBossVisuals.cs")
    gear = source("ZombieMode/ZombieModeBossGear.cs")
    ground = source("ZombieMode/ZombieModeBossZoneArt.cs")
    damage = source("ZombieMode/ZombieModeDamageRuntime.cs")
    wave = source("ZombieMode/ZombieModeRuntimeModule_WaveController.cs")
    patch = source("Patches/Combat/BossLethalHealthProtectionPatch.cs")
    register = body(boss, "internal void RegisterZombieModeBossRuntime(")
    assert "ZombieModeBossVisuals.Attach(owner, instance);" in register, "Boss runtime must attach presentation"
    attach = body(look, "internal static void Attach(")
    assert "Transform modelRoot = instance.Character.modelRoot;" in attach
    assert "root.transform.SetParent(modelRoot != null ? modelRoot : instance.Character.transform, false);" in attach, "boss silhouette must follow official facing root"
    # 每只 Boss 的轮廓是实物部件：代码要的每一件都得在建模脚本里，否则整套外观抛错、Boss 退回普通丧尸。
    script = (ROOT / "tools/zombie_boss_gear.py").read_text(encoding="utf-8")
    parts = set(re.findall(r"'([a-z_]+)': \('", script[script.index("GEAR = {"):].split("# ---", 1)[0]))
    kits = dict(re.findall(r'case ZombieModeBossKind\.(\w+): return "(\w+)";', body(look, "internal static string KitName(")))
    kits["Corruptor"] = re.search(r'default: return "(\w+)";', body(look, "internal static string KitName(")).group(1)
    init = body(look, "private void Initialize(")
    assert init.index("instance.Character.characterPreset = displayPreset;") < init.index("try { Dress(); }"),         "missing gear must not cost the boss its name and icon"
    init += body(look, "private void Dress(")
    for suffix in ("_body", "_head", "_rhand", "_lhand", "_bud_a", "_bud_b"):
        assert 'kit + "' + suffix + '"' in init, "boss gear not worn: " + suffix
    wanted = {kit + suffix for kit in kits.values() for suffix in ("_body", "_head")}
    wanted |= {"titan_rhand", "titan_lhand", "hunter_rhand", "hunter_lhand", "splitter_bud_a", "splitter_bud_b"}
    wanted |= set(re.findall(r'"((?:chunk|ward)_\w+|sprout)"', look + gear + ground))
    assert len(set(kits.values())) == 5 and wanted <= parts, "boss gear missing from the model script: %s" % sorted(wanted - parts)
    for kind in ("Titan", "Hunter", "Splitter", "Shielder", "Corruptor"):
        tick = body(boss, "internal void TickZombieMode" + kind + "State(")
        assert "ZombieModeBossVisuals.Pulse(instance.Marker);" in tick, kind + " skill must signal presentation"
        triggers = re.findall(r"if \(now >= [^\n]+", tick)
        for trigger in triggers:
            if "NextPoisonPathTime" in trigger:
                continue  # 持续毒径已有地面表现，不重复每段播施法脉冲。
            if "NextDamageReductionTime" in trigger:
                # 巨坦的起手动作是举拳砸地；硬化只升起护身石块，不能演成一次没有震地的砸地。
                assert "titan.DamageReductionActive" in body(look, "private void Guard("), "fortify must raise the ward"
                assert "ZombieModeBossVisuals.Pulse(" not in body(tick, trigger), "fortify must not play the slam"
                continue
            assert "ZombieModeBossVisuals.Pulse(instance.Marker);" in body(tick, trigger), kind + " missing pulse: " + trigger
    assert "displayPreset = Instantiate(originalPreset);" in init
    assert 'displayPreset.nameKey = "BossRush_ZombieMode_Boss_" + instance.Kind;' in init
    assert "displayPreset.showName = true;" in init, "official health bar must show boss identity"
    assert "CharacterRandomPreset_CharacterIconType.SetValue(" in init and "CharacterIconTypes.boss" in init, \
        "zombie bosses must carry the official boss icon like other mod bosses"
    # 官方 CharacterMainControl.OnDead 按 characterPreset.nameKey 写 SavesCounter 与击杀任务：
    # 显示用副本必须在致死一击扣血前换回，否则官方存档多出自定义计数键、击杀丧尸任务漏算 Boss。
    restore = body(look, "internal static void RestoreOfficialPreset(")
    assert "look.instance.Character.characterPreset = look.originalPreset;" in restore
    assert "if (marker.IsBoss && info.finalDamage >= health.CurrentHealth)" in body(damage, "internal static void ReduceFinalDamage(") \
        and "ZombieModeBossVisuals.RestoreOfficialPreset(marker);" in body(damage, "internal static void ReduceFinalDamage("), \
        "lethal hit must restore the official preset before OnDead"
    assert "ZombieModeBossVisuals.PlayDeath(marker);" in body(boss, "internal void HandleZombieModeBossDeathEffects("), \
        "boss death must play the presentation burst"
    # 死因：残留腐蚀区 / 毒径 / 死亡毒云以 Boss 尸体为来源。尸体要活过最长的残留区，
    # 死后（静态 OnDead，晚于写击杀计数的实例 OnDeadEvent）再挂回显示副本，结算页才显示 Boss 名而不是「自己」。
    assert "KeepCorpseForResidualZones(instance.Character);" in init, "boss corpse must outlive residual zones"
    for duration in ("CorruptorZoneDurationSeconds", "CorruptorPoisonPathDurationSeconds", "CorruptorDeathCloudDurationSeconds"):
        assert "ZombieModeTuning." + duration in look.split("CorpseKeepSeconds =", 1)[1].split(";", 1)[0], \
            "corpse lifetime must cover " + duration
    death = body(look, "internal static void PlayDeath(")
    assert "look.instance.Character.characterPreset = look.displayPreset;" in death and "RestoreOfficialPreset(" not in death, \
        "after official kill count, the corpse must carry the boss display preset for the death reason"
    # Boss 底子按 Cname_Zombie 取，官方有五种丧尸同名：身子必须统一，官方头盔只藏模型，不动装备槽（护甲值照旧）。
    assert "ZombieModeBossGear.Body(model, SkinColor(instance.Kind));" in init, "boss body must be normalised"
    skin = body(gear, "internal static void Body(")
    for token in ("face.headSetting.headScaleOffset =", "face.wingID =", "face.footID =", "EdgeLightId", "Open(instance.righthandSocket", "hit.transform.localScale *= headScale / model.HelmatSocket.lossyScale.y", "Bare(model.HelmatSocket)"):
        assert token in skin, "boss body: " + token
    # 远程丧尸的官方右手插槽长在头上，手部部件必须挂捏脸实例的手。
    assert "model.RightHandSocket" not in look + gear and "model.LefthandSocket" not in look + gear, "hand gear must use the face instance sockets"
    assert ".Unplug" not in gear and ".Slots" not in gear, "boss gear must not touch equipment slots"
    # 招式地面：先画好再把通用圆盘换掉，画不出来圆盘还在，预警不会消失。
    dress = body(ground, "internal static void Dress(")
    assert dress.index("art.Build();") < dress.index("disk.UseArt(art);") < dress.index("catch (Exception"), "telegraph fallback order"
    for kind in ("Slam", "Lunge", "Rot", "Trail", "Cloud"):
        assert "ZombieModeBossGround." + kind + "," in boss, "boss skill ground not dressed: " + kind
    tick = body(look, "private void Update()")
    for token in ("owner.ZombieModeCurrentRunId != marker.RunId", "marker.DeathSettled", "marker.RemovedFromRuntime",
                  "owner.IsZombieModeRuntimePaused()", "if (paused) return;", "ambience.Pause(false)"):
        assert token in tick, "appearance lifecycle: " + token
    assert "GetComponentsInChildren" not in tick and "new " not in tick, "appearance must not rebuild per frame"
    destroy = body(look, "private void OnDestroy()")
    assert "TakeOff();" in destroy and "Destroy(displayPreset)" in destroy, "instance resource cleanup"
    for text in (look, gear, ground):
        # 唯一碰到碰撞体的地方是把官方爆头判定缩回原来大小（上面已断言）。
        assert "Shader.Find" not in text and "new Material(" not in text and "Collider" not in text.replace("HeadCollider", ""), "presentation only"
        assert "BossRushUI.IsGamePaused()" not in text.replace("|| BossRushUI.IsGamePaused() ||", ""), "boss fx must stop with combat"
    for rim in ("ArenaTrialsFx.Tint(rim, BogRim,", "ArenaTrialsFx.Tint(rim, CloudRim,"):
        assert rim in ground, "bog telegraph needs a true-radius rim: " + rim
    hunter = body(boss, "internal void TickZombieModeHunterState(")
    assert "boss.transform.position =" not in hunter, "Hunter must not teleport before warning"
    assert "dash.Initialize(runId, boss, player.transform.position," in hunter
    assert "RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Projectile, telegraph, dash, null);" in hunter
    # 丧尸减伤 Transpiler 必须自成一类：IL 失配时拒绝安装只能拆掉它自己，
    # 不能连带共享 Hurt 上下文补丁（Mode G 屏障 / 逆鳞无敌 / Boss 致死钳制）一起失效。
    zombie_patch = body(damage, "internal static class ZombieModeHealthHurtDamagePatch")
    assert "[HarmonyPatch(typeof(Health), nameof(Health.Hurt))]" in damage.split("internal static class ZombieModeHealthHurtDamagePatch", 1)[0][-200:]
    assert "return ZombieModeDamageRuntime.InjectBeforeHealthLoss(instructions);" in zombie_patch
    assert "[HarmonyTranspiler]" not in patch and "InjectBeforeHealthLoss" not in patch,         "zombie transpiler must not share the lethal-protection patch class"
    hurt = body(wave, "private void HandleZombieModeHealthHurt(")
    assert "AbsorbZombieModeBossFinalDamage(" not in hurt and "RestoreZombieModeFinalDamageReduction(" not in wave, "no post-death heal-back or double absorption"
    reduce = body(damage, "internal static void ReduceFinalDamage(")
    assert "marker.RunId != owner.ZombieModeCurrentRunId" in reduce
    assert "owner.ApplyZombieModeEnemyDefense(health, ref info, marker);" in reduce
    assert "owner.AbsorbZombieModeBossFinalDamage(target, marker, info.finalDamage)" in reduce
    assert "info.finalDamage = Mathf.Max(0f, info.finalDamage - absorbed);" in reduce
    elite = body(source("ZombieMode/ZombieModeRuntimeModule_PollutionTuning.cs"), "internal void ApplyZombieModeEnemyDefense(")
    assert "damageInfo.damageValue" not in elite and "SetHealth(" not in elite, "elite defenses must consume actual damage before health loss"
    bridge = body(source("ZombieMode/ZombieModeCombatHostBridge.cs"), "internal void ApplyZombieModeEnemyDefense(")
    assert "if (module != null) module.ApplyZombieModeEnemyDefense(health, ref damageInfo, marker);" in bridge, \
        "defense bridge must forward finalDamage by reference to the real module owner"
    assert "shield.AbsorbDamage(ref damageInfo.finalDamage);" in elite, "elite shield must consume finalDamage in the owner"
    print("ZombieModeBossPresentationGuard: PASS (static wiring only)")


if __name__ == "__main__":
    main()
