"""Guard: ZombieMode D2 loadout filtering, melee element/card hooks, and D3 7-lineage synergy + HUD wiring."""

from pathlib import Path
import sys


COMPILE = Path("compile_official.bat")
CATALOG = Path("ZombieMode/ZombieModeRuntimeModule_RewardCatalogAndSelection.cs")
TRIGGER = Path("ZombieMode/ZombieModeRewardTriggerEffects.cs")
SYNERGY = Path("ZombieMode/ZombieModeSynergySystem.cs")
SELECTION_VIEW = Path("ZombieMode/ZombieModeRewardSelectionView.cs")
HUD_VIEW = Path("ZombieMode/ZombieModeHudController.cs")
HUD_MODULE = Path("ZombieMode/ZombieModeRuntimeModule_Hud.cs")


def fail(message: str) -> int:
    print("ZombieModeD2D3SynergyAndMeleeGuard: FAIL - " + message)
    return 1


def extract_block(text: str, signature: str) -> str:
    start = text.find(signature)
    if start < 0:
        return ""
    brace = text.find("{", start)
    if brace < 0:
        return ""
    depth = 0
    for idx in range(brace, len(text)):
        ch = text[idx]
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return text[brace:idx + 1]
    return ""


def main() -> int:
    for path in (COMPILE, CATALOG, TRIGGER, SYNERGY, SELECTION_VIEW, HUD_VIEW, HUD_MODULE):
        if not path.exists():
            return fail("missing file -> " + str(path))

    compile_text = COMPILE.read_text(encoding="utf-8")
    if compile_text.count("ZombieMode\\ZombieModeSynergySystem.cs") != 1:
        return fail("ZombieModeSynergySystem.cs must appear exactly once in compile_official.bat")

    catalog_text = CATALOG.read_text(encoding="utf-8")
    build_body = extract_block(catalog_text, "private List<ZombieModeRewardCatalogEntry> BuildZombieModeRewardCatalogEntries(")
    if not build_body:
        return fail("missing BuildZombieModeRewardCatalogEntries body")

    for snippet in (
        "bool isMelee = runState.StarterLoadout == ZombieModeStarterLoadout.Melee;",
        "bool isGunner = runState.StarterLoadout == ZombieModeStarterLoadout.Gunner;",
        "if (!isMelee)",
        "if (!isGunner)",
        "ZombieModeRewardType.MeleeSweepRange",
        "ZombieModeRewardType.MeleeFlurry",
        "ZombieModeRewardType.MeleeDashSlash",
        "ZombieModeRewardType.MeleeCritMastery",
    ):
        if snippet not in build_body:
            return fail("catalog builder missing D2 snippet -> " + snippet)

    if "RecordZombieModeRewardSynergyPick(rewardType);" not in catalog_text:
        return fail("SelectZombieModeReward must call RecordZombieModeRewardSynergyPick(rewardType)")

    trigger_text = TRIGGER.read_text(encoding="utf-8")
    hurt_body = extract_block(trigger_text, "internal void HandleZombieModeOptionHealthHurt(")
    if "if (IsZombieModeDamageFromMeleeWeapon(damageInfo))" not in hurt_body or "HandleZombieModeMeleeHitEffects(" not in hurt_body:
        return fail("HandleZombieModeOptionHealthHurt must wire melee elemental and card hit handler")
    if "HandleZombieModeSynergyOnHurt(" not in hurt_body:
        return fail("HandleZombieModeOptionHealthHurt must wire HandleZombieModeSynergyOnHurt")

    dead_body = extract_block(trigger_text, "internal void HandleZombieModeOptionHealthDead(")
    if "HandleZombieModeSynergyOnDead(" not in dead_body:
        return fail("HandleZombieModeOptionHealthDead must wire HandleZombieModeSynergyOnDead")

    synergy_text = SYNERGY.read_text(encoding="utf-8")
    for token in (
        "public enum ZombieModeSynergyLineage",
        "Flame = 1",
        "Frost = 2",
        "Poison = 3",
        "Blood = 4",
        "Barrage = 5",
        "Bastion = 6",
        "Swift = 7",
        "Tier1Threshold = 2",
        "Tier2Threshold = 4",
        "RebuildZombieModeMeleeWeaponModifiers",
        "RestoreZombieModeMeleeWeaponModifiers",
    ):
        if token not in synergy_text:
            return fail("ZombieModeSynergySystem missing token -> " + token)

    view_text = SELECTION_VIEW.read_text(encoding="utf-8")
    for token in ("SynergyChip", "SynergyChipText", "GetRewardSynergyBadgeText"):
        if token not in view_text:
            return fail("ZombieModeRewardSelectionView missing D3 badge token -> " + token)

    hud_view_text = HUD_VIEW.read_text(encoding="utf-8")
    hud_module_text = HUD_MODULE.read_text(encoding="utf-8")
    for token in ('"SynergyPanel"', "SetSynergyText", "SetSynergyPanelVisible"):
        if token not in hud_view_text:
            return fail("ZombieModeHudController missing D3 HUD token -> " + token)
    for token in ("internal string LastSynergyText;", "SetZombieModeHudText(ref state.LastSynergyText", "GetZombieModeHudSynergyText(runId)"):
        if token not in hud_module_text:
            return fail("ZombieModeRuntimeModule_Hud missing D3 cache token -> " + token)

    print("ZombieModeD2D3SynergyAndMeleeGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
