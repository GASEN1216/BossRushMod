"""Guard: ZombieMode D5 milestones, D6 4-choice starter loadout + class cards, and D7 medal persistence via BossRushSlotJsonStore."""

from pathlib import Path
import sys


COMPILE = Path("compile_official.bat")
META = Path("ZombieMode/ZombieModeMetaPersistence.cs")
CLASS_RT = Path("ZombieMode/ZombieModeClassCardsRuntime.cs")
STARTER = Path("ZombieMode/ZombieModeEntry_StarterLoadout.cs")
CASH = Path("ZombieMode/ZombieModeCashInvestmentView.cs")
WAVE = Path("ZombieMode/ZombieModeRuntimeModule_WaveController.cs")
EXTRACT = Path("ZombieMode/ZombieModeRuntimeModule_Extraction.cs")


def fail(message: str) -> int:
    print("ZombieModeD5D6D7MetaAndClassesGuard: FAIL - " + message)
    return 1


def main() -> int:
    for path in (COMPILE, META, CLASS_RT, STARTER, CASH, WAVE, EXTRACT):
        if not path.exists():
            return fail("missing file -> " + str(path))

    compile_text = COMPILE.read_text(encoding="utf-8")
    for entry in ("ZombieMode\\ZombieModeMetaPersistence.cs", "ZombieMode\\ZombieModeClassCardsRuntime.cs"):
        if compile_text.count(entry) != 1:
            return fail("missing or duplicate compile entry -> " + entry)

    meta_text = META.read_text(encoding="utf-8")
    for token in (
        "BossRushSlotJsonStore<ZombieModeMetaSaveData>",
        "BossRushSaveCoordinatorEngine",
        "BossRush_ZombieMode_Meta_v1",
        "CheckZombieModeWaveMilestone",
        "SettleZombieModeRunMedals",
        "wave == 10 || wave == 20 || wave == 30 || wave == 40 || wave == 50",
    ):
        if token not in meta_text:
            return fail("meta persistence missing token -> " + token)

    if "SavesSystem.SaveFile(" in meta_text or "SavesSystem.SaveFile(" in CLASS_RT.read_text(encoding="utf-8"):
        return fail("ZombieMode must not bypass BossRushSaveCoordinatorEngine with direct SavesSystem.SaveFile")

    wave_text = WAVE.read_text(encoding="utf-8")
    if "CheckZombieModeWaveMilestone(runId)" not in wave_text:
        return fail("WaveController must call CheckZombieModeWaveMilestone(runId) on completion")

    extract_text = EXTRACT.read_text(encoding="utf-8")
    if "SettleZombieModeRunMedals(true)" not in extract_text:
        return fail("Extraction must call SettleZombieModeRunMedals(true) on success")

    starter_text = STARTER.read_text(encoding="utf-8")
    for token in (
        "ZombieModeStarterLoadout.Engineer",
        "ZombieModeStarterLoadout.Demolitionist",
        "IsEngineerUnlocked()",
        "IsDemolitionistUnlocked()",
        "TryGiveZombieModeOfficialGrenades",
    ):
        if token not in starter_text:
            return fail("StarterLoadout missing D6 token -> " + token)

    cash_text = CASH.read_text(encoding="utf-8")
    for token in ("BuildMedalTabContent", "SelectPromptTab", "TryPurchaseUpgrade"):
        if token not in cash_text:
            return fail("CashInvestmentView missing D7 medal tab token -> " + token)

    print("ZombieModeD5D6D7MetaAndClassesGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
