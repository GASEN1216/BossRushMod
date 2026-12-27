from pathlib import Path
from cs_source_util import clean_source
import sys


REWARDS = Path("ZombieMode/ZombieModeRewards.cs")
REWARD_PARTS = [
    REWARDS,
    Path("ZombieMode/ZombieModeRuntimeModule_RewardCatalogAndSelection.cs"),
    Path("ZombieMode/ZombieModeRewardEffectsAndNpc.cs"),
    Path("ZombieMode/ZombieModeRewardItemGrants.cs"),
    Path("ZombieMode/ZombieModeRewardNpcServices.cs"),
]


def read_rewards() -> str:
    return "\n".join(path.read_text(encoding="utf-8", errors="ignore") for path in REWARD_PARTS)



def fail(message: str) -> int:
    print(message)
    return 1


def main() -> int:
    rewards = read_rewards()

    helper = "private bool IsZombieModeRewardAtSelectionCap(ZombieModeRewardType rewardType)"
    if helper not in rewards:
        return fail("ZombieModeRewardOptionCapGuard: missing selection-cap helper")

    guard = "if (IsZombieModeRewardAtSelectionCap(rewardType))"
    guard_index = rewards.find(guard)
    if guard_index < 0:
        return fail("ZombieModeRewardOptionCapGuard: AddZombieModeRewardCatalogEntry does not skip fully-capped rewards")

    entry_index = rewards.find("ZombieModeRewardCatalogEntry entry = new ZombieModeRewardCatalogEntry();")
    if entry_index < 0 or guard_index > entry_index:
        return fail("ZombieModeRewardOptionCapGuard: cap guard must run before catalog entry creation")

    catalog = clean_source(REWARD_PARTS[1].read_text(encoding="utf-8-sig"))
    check_cap = catalog[catalog.index(helper):catalog.index("ZombieModeOptionRuntimeState options", catalog.index(helper))]
    for card in ("InsuranceRandom10", "InsuranceRandom20", "InsuranceNearFull", "InsuranceKeepOne", "ContractInsurance"):
        if "case ZombieModeRewardType." + card + ":" not in check_cap:
            return fail("ZombieModeRewardOptionCapGuard: missing insurance eligibility: " + card)
    select = catalog[catalog.index("public void SelectZombieModeReward("):catalog.index("internal void SkipZombieModeRewardSelection(")]
    if not 0 <= select.find(guard) < select.find("if (!ApplyZombieModeReward(rewardType))"):
        return fail("ZombieModeRewardOptionCapGuard: stale choices must be checked before granting or charging")

    required_tokens = [
        "case ZombieModeRewardType.ProjectilePenetration:",
        "return options.ProjectilePenetrationStacks >= 3;",
        "case ZombieModeRewardType.ProjectileTrident:",
        "return options.ProjectileTridentStacks >= 1;",
        "case ZombieModeRewardType.ProjectileRicochet:",
        "return options.ProjectileRicochetStacks >= 1;",
        "case ZombieModeRewardType.MutatorBulletTime:",
        "return options.MutatorBulletTimeEnabled;",
        "case ZombieModeRewardType.MutatorGuardianShield:",
        "return options.MutatorGuardianShieldEnabled;",
        "case ZombieModeRewardType.BattlefieldAmmoRain:",
        "return options.BattlefieldAmmoRainStacks >= 2;",
    ]
    for token in required_tokens:
        if token not in rewards:
            return fail("ZombieModeRewardOptionCapGuard: missing cap token -> " + token)

    print("ZombieModeRewardOptionCapGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
