"""ZombieModeEnemyDropPickupBubbleGuard: zombie drops merge into aggregated player pop text."""

from pathlib import Path
import sys


DROPS = Path("ZombieMode/ZombieModeDropsAndPerformance.cs")


def fail(message: str) -> int:
    print("ZombieModeEnemyDropPickupBubbleGuard: FAIL - " + message)
    return 1


def main() -> int:
    text = DROPS.read_text(encoding="utf-8")

    required_tokens = [
        "FlushZombieModeAggregatedDropBubble",
        "RecordZombieModeAggregatedDrop",
        "BossRush_ZombieMode_DropBubble_Stars",
        "BossRush_ZombieMode_DropBubble_Ammo",
        "BossRush_ZombieMode_DropBubble_EliteBox",
        "BossRush_ZombieMode_DropBubble_EliteBoxConverted",
        "player.PopText(",
    ]
    for token in required_tokens:
        if token not in text:
            return fail("missing aggregated drop-bubble contract token -> " + token)

    for forbidden in ("搜到了<color=", "看到了<color="):
        if forbidden in text:
            return fail("legacy per-item drop bubble still present -> " + forbidden)

    print("ZombieModeEnemyDropPickupBubbleGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
