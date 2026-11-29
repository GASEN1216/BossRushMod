## Configuration Options

### Overview
- Everything below is tunable; format: default · range · effect.

### Configuration Methods
- **Config file**: `StreamingAssets/BossRushModConfig.txt` (JSON), created on first run.
- **In-game settings**: with ModConfig UI, change options in Mod settings; they apply immediately and save to the config file.

### Configuration Reference

#### waveIntervalSeconds
- 15 · 2-60 · countdown seconds between waves

#### enableRandomBossLoot
- true · true/false · BossRush random Boss loot: tougher Bosses and faster kills roll better quality; off hands Boss drops back to vanilla

#### useLegacyBossLootProbabilities
- true · true/false · `true` Legacy Probability (per-quality odds; a Boss over 250 max HP with no Q5+ in its crate adds one), `false` Simplified (no guarantee)
- Applies to Standard BossRush crates and extra enemy backpack drops in From Scratch, Faction War and Blood Hunt; never changes drop counts, equipped gear, chambered ammo or Blood Hunt bounty/extraction payouts

#### useInteractBetweenWaves
- false · true/false · start the next wave manually at the signpost

#### lootBoxBlocksBullets
- false · true/false · loot crates block bullets

[tip] When on, crates work as cover but also block your shots; with many crates in long modes it changes arena tactics a lot.

#### infiniteHellBossesPerWave
- 3 · 1-10 · Bosses per wave in Infinite Hell

#### bossStatMultiplier
- 1.0 · 0.1-10 · global Boss stats (health, damage, reaction speed; damage caps at 3x)

#### bossHealthPercent
- 100 · 10-200 (%) · Boss max health only, for newly spawned Bosses; multiplies with bossStatMultiplier

#### milestoneRestBonusSeconds
- 30 · 0-120 · extra rest every 5 waves; 0 disables it

#### modeDEnemiesPerWave
- 3 · 1-10 · enemies per wave in From Scratch

#### disabledBosses
- [] · Boss name list · disabled Bosses (also set via the Boss Filter UI)

#### bossInfiniteHellFactors
- {} · Boss:multiplier · Infinite Hell weight per Boss; the Boss Filter's "Hell Factors" levels are 0.2 / 0.5 / 1.0 / 1.5 / 2.0

#### enableDragonDash
- true · true/false · dash for the Dragon Descendant / Skyburner Dragon Lord sets

#### achievementHotkey
- L · ModConfig dropdown: L / K / J / H / G / Y / U / O / P / F5 / F6 / F7 / F8 / None; the config file stores the `KeyCode` integer
- Achievement panel hotkey; "None" stores `0` (right-click the Achievement Medal instead)

#### useWolfModelForWildHorn
- true · true/false · Wild Horn mount uses the wolf model

#### enableDeathWraithSystem
- true · true/false · Death Wraith system; off stops recording/spawning and clears the saved wraith record

#### enableMutators
- true · true/false · per-run mutators; off skips the roll (Zombie Mode is never affected)

#### mutatorCount
- 3 · 1-10 · mutators drawn per run

#### randomEventsEnabled
- true · true/false · Duckov Chance master switch; off ends the current event and its effects, on restarts the timer

#### randomEventsFrequency
- 2 · 1-3 (low / mid / high) · max events per run: `2` / `3` / `5`; fireworks and parades don't count
- Only the cap changes; the `45-75` second gap and one-event-at-a-time rule stay

#### modeGAbandonHotkey
- K · same keys as the achievement hotkey · abandon a Fate Echo run; "None" stores `0`


### Recommended Adjustments
- Faster pace: `waveIntervalSeconds` to `5-8`.
- Harder: `bossStatMultiplier` to `1.5-2.0`.
- Manual pacing: enable `useInteractBetweenWaves`.
- From Scratch too easy: `modeDEnemiesPerWave` to `5-8`.
- Infinite Hell too crowded: `infiniteHellBossesPerWave` to `1-2`.
- No extra rest every 5 waves: `milestoneRestBonusSeconds` to `0`.
