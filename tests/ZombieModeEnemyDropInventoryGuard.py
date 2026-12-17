"""ZombieModeEnemyDropInventoryGuard: normal/special zombie drops yield stars/ammo instead of inventory clutter, elites drop capped lootboxes;
co-op: only world authority settles enemy drops, and the elite lootbox joins the shared world loot."""

from pathlib import Path
import sys
import re
from cs_source_util import clean_source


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

    clean_enemy = re.sub(r"\s+", " ", clean_source(enemy_drop_body))
    if "if (!BossRushCoop.HasWorldAuthority || !IsZombieModeRunValid(runId) || marker == null)" not in clean_enemy:
        return fail("only world authority may settle enemy drops (stars, elite lootbox, ammo)")
    elite_start = text.index("private bool TrySpawnZombieModeEliteLootbox")
    elite_end = text.index("private static bool IsZombieModeLootboxCurrentlyOpen", elite_start)
    elite_body = re.sub(r"\s+", " ", clean_source(text[elite_start:elite_end]))
    if "ClearZombieModeLootboxInventory(lootbox); BossRushCoop.RegisterWorldLoot(lootbox);" not in elite_body:
        return fail("co-op elite lootbox must register as shared world loot before refill")

    # 联机补弹：房主不知道是谁打的，按逐人回执发给每个活着的队友，各自按自己枪的口径入包，不进房主背包。
    coop_ammo = "if (BossRushCoop.IsConnected) { if (UnityEngine.Random.value <= (isSpecial ? 0.40f : 0.18f)) { DeliverCoopZombieAmmo("
    if coop_ammo not in clean_enemy or clean_enemy.index(coop_ammo) > clean_enemy.index("TryGrantZombieModeEnemyDropCaliberAmmo("):
        return fail("co-op ammo must go out as per-player receipts before the solo inventory grant")
    if "); } return; }" not in clean_enemy[clean_enemy.index(coop_ammo):clean_enemy.index("TryGrantZombieModeEnemyDropCaliberAmmo(")]:
        return fail("co-op ammo branch must return before the solo inventory grant")
    coop = re.sub(r"\s+", " ", clean_source((DROPS.parent / "ZombieModeRuntimeModule_Coop.cs").read_text(encoding="utf-8")))
    if 'if (receipt != null && receipt.Kind == "ammo") return ApplyCoopZombieAmmo(receipt);' not in coop:
        return fail("co-op ammo receipts must be applied on the receiving player")
    apply_start = coop.index("private bool ApplyCoopZombieAmmo(")
    apply_body = coop[apply_start:coop.index("private void DeliverCoopZombiePoints(", apply_start)]
    for token in ("receipt.Run == runState.RunId", "if (!current || runState.StarterLoadout == ZombieModeStarterLoadout.Melee) return true;",
                  "TryGrantZombieModeEnemyDropCaliberAmmo(receipt.Amount)"):
        if token not in apply_body:
            return fail("co-op ammo receipt apply missing -> " + token)

    refill_start = text.index("private int RefillZombieModeLootboxInventory")
    refill_end = text.index("private void LockZombieModeContainerUntilStarterChoice", refill_start)
    if "FindRandomItemTypeByTags(null, minQuality, maxQuality)" not in text[refill_start:refill_end]:
        return fail("lootbox refill fallback must remain unchanged")

    print("ZombieModeEnemyDropInventoryGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
