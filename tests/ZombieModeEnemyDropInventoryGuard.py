"""ZombieModeEnemyDropInventoryGuard: normal/special zombie drops yield stars/ammo instead of inventory clutter, elites drop capped lootboxes."""

from pathlib import Path
import sys


DROPS = Path("ZombieMode/ZombieModeDropsAndPerformance.cs")


def fail(message: str) -> int:
    print("ZombieModeEnemyDropInventoryGuard: FAIL - " + message)
    return 1


def main() -> int:
    text = DROPS.read_text(encoding="utf-8")

    enemy_drop_start = text.index("internal void TrySpawnZombieModeEnemyDrop")
    enemy_drop_end = text.index("private float GetZombieModeEnemyDropChance", enemy_drop_start)
    enemy_drop_body = text[enemy_drop_start:enemy_drop_end]

    if "AddAndMerge(" in enemy_drop_body:
        return fail("normal/special enemy drops must not stuff arbitrary items into player inventory")
    if "FindRandomItemTypeByTags(null" in enemy_drop_body:
        return fail("enemy direct drops must not fall back to an untagged pool")

    required_tokens = [
        "TrySpawnZombieModeEliteLootbox(runId, position)",
        "SpawnZombieModeDeathStars(runId, position, bonusPoints, 1)",
        "TryGrantZombieModeEnemyDropCaliberAmmo(",
        "ZombieModeTuning.MaxActiveEliteLootboxes",
        "EnforceZombieModeEliteLootboxCap(runId)",
        "IsZombieModeLootboxCurrentlyOpen(",
        "Duckov.UI.LootView.Instance",
        "FindRandomItemTypeByTags(null, minQuality, maxQuality)",
    ]
    for token in required_tokens:
        if token not in text:
            return fail("missing D1 drop/lootbox token -> " + token)

    forbidden_tokens = [
        "private GameObject TryDropZombieModeItemNearPosition",
        "private void DropZombieModeItemAtPlayerFeet",
    ]
    for token in forbidden_tokens:
        if token in text:
            return fail("removed legacy drop-to-inventory helper still present -> " + token)

    refill_start = text.index("private int RefillZombieModeLootboxInventory")
    refill_end = text.index("private void LockZombieModeContainerUntilStarterChoice", refill_start)
    if "FindRandomItemTypeByTags(null, minQuality, maxQuality)" not in text[refill_start:refill_end]:
        return fail("lootbox refill fallback must remain unchanged")

    print("ZombieModeEnemyDropInventoryGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
