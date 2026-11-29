## v2.2.0

### Release Date
- 2026-07-01

### Main Theme
- **Zombie Mode, Run Mutator System, and New Equipment**: a new Roguelite survival mode, five new weapons, two new sets, per-run mutators and several fixes.

### Detailed Update Log

#### New: Zombie Mode (Doomsday Zombie Survival)

Buy a "Zombie Tide Invitation" from the base merchant and go in empty-handed against endless waves. See the "Zombie Mode" page.

- Loop: Preparation → Combat Wave → Settlement → Reward Selection
- Every 5th wave is a Boss Wave (Titan / Hunter / Splitter / Shielder / Corruptor)
- Normal / Special / Elite tiers with 12 Elite affixes
- Pollution raises enemy HP, damage and elite rates as you go
- Purification Points: earned from kills, spent at the terminal, cashed out 1:1 on extraction
- 70+ rewards (stats, ballistic mods, triggers, fortifications, temporary NPCs, contracts, insurance…)
- Safe-zone supply terminal with nurse and merchant services
- Extraction after each Boss wave
- Entry: Zombie Tide Invitation (consumed) + Zombie Tide Beacon (optional, skips prep)

#### New: Run Mutator System

Each run draws **1-3 mutators** (default 2) from a pool of 15, active all run. See the "Mutator System" page.

- **Applies to**: Standard BossRush, Infinite Hell, From Scratch, Faction War, Blood Hunt (not Zombie Mode)
- **Three categories**: ◆ Enemy Buff 7 / ★ Player Boon 2 / ※ Environment Rule 6
- On by default; `enableMutators` turns it off, `mutatorCount` (1-3) sets the count

Pool: Swift Storm / Iron Fortress / Bullet Rain / Giants / Ratswarm / Bloodhounds / Vicious / Fleet Footed / Sharpshooter / Hemorrhage / Festering Wounds / Undying / Glass Cannon / Lifesteal / Volatile Remains.

#### New: Equipment (Developer Preview)

9 items added with no way to get them at the time.

[tip] Update: all 9 **became obtainable in v2.3.0**; see the v2.3.0 page for sources.

**P0 New Weapons (5 items)**

- **Viper Dagger** — Melee / Poison: stack 5 poison layers, 35 bonus damage at max
- **Summoning Staff** — Melee: right-click (12s CD) summons 3 soul warriors (80 HP / 15s)
- **Energy Shield** — Totem: frontal hits restore 30% of damage as HP (cap 25, 0.5s CD)
- **Frost Spear** — Melee / Ice: 100% freeze on hit, 2.4m reach
- **Thunder Ring** — Totem: hits taken charge it (max 5); next attack releases 40 lightning damage

**P1 Sets (4 pieces / 2 sets)**

- **Frost Set** — Frost Crown + Ice Armor: ice resistance +50%; 30% to freeze attackers within 5m (5s CD)
- **Thunder Set** — Thunder Horn + Thunder Armor: electricity resistance +50%; 25% to release a 4m lightning AOE on hits within 6m (3s CD)

#### Fixes

- Dragon King's "Guardian Sacrifice" and the Dragon Descendant's one-time revive trigger correctly.
- Reforge stat comparison no longer blank or wrong.
- The vending machine no longer crashes its UI (tickets, invitations).
- Achievement progress survives loading; Boss kills no longer double-count.
- Courier deposits come back correct and complete.

#### Improvements

- **Performance**: much less stutter on map transitions and entry.
- Zombie Mode rewards expanded; temporary NPCs (merchant, nurse, goblin, courier) can be summoned.
