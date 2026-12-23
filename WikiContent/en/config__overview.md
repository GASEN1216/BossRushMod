## Configuration Options

### Overview
- Everything you can tune in the settings, named as in the in-game Mod settings; format: default, range, effect.

### Configuration Methods
- **In-game settings**: with ModConfig installed, change options in the Mod settings; they apply right away and save automatically.
- **Config file**: BossRushModConfig.txt under StreamingAssets in the game folder, created on first run.

### Configuration Reference

#### Waves and pacing
- **Wave Interval (seconds)**: default 15 (2-60), the countdown between waves.
- **Milestone rest bonus (seconds)**: default 30 (0-120), extra rest every 5 waves; 0 turns it off.
- **Start the next wave manually at the signpost**: off by default.
- **Infinite Hell: bosses per wave**: default 3 (1-10).
- **From Scratch: enemies per wave**: default 3 (1-10).

#### Boss strength
- **Boss stat multiplier**: default 1.0 (0.1-10), scales Boss health, damage and reaction; damage caps at 3x.
- **Boss HP**: default 100% (10-200), health only, for newly spawned Bosses; multiplies with the stat multiplier.
- **Disabled Bosses and Infinite Hell weights**: set in the Boss Filter (Ctrl+F10).
- Infinite Hell weights come in five levels: 0.2 / 0.5 / 1.0 / 1.5 / 2.0.

#### Loot
- **Random Boss loot**: on by default; tougher Bosses and faster kills roll better quality, off returns to standard drops.
- **Classic loot quality odds**: on by default; a boss over 250 max HP with no Quality 5+ item in its crate adds one, off removes the guarantee.
- That option changes quality only, never counts, for Standard BossRush crates and the extra drops in From Scratch, Faction War and Blood Hunt.
- **Boss loot box blocks bullets**: off by default; on, crates work as cover but also block your own shots.

[tip] With many crates piling up in long modes, cover changes arena tactics a lot.

#### Game systems
- **Run Mutators**: on by default; off skips the mutator roll (Zombie Mode never rolls them).
- **Run Mutator Count**: default 3 (1-10).
- **Duck's Uncertainty: random events**: on by default; off ends the current event and its effects.
- **Duck's Uncertainty: events per run**: default level 2; level 1 = 2 events, 2 = 3, 3 = 5; fireworks and parades don't count.
- **Death Wraith System**: on by default; off stops spawning wraiths and clears the saved wraith record.
- **Storm Surge strength**: default 100 (0-100). Covers storm-touched variants in Storm Eyes, enemies near them, the stormbound boss, other official bosses and stormbound lair lords; at 0 their health and damage go back to pre-surge values, but their moves stay. Applies to enemies that spawn afterwards.
- **Dragon Set: Double-tap Dash**: on by default.
- **Wild Horn: Use Wolf Model**: on by default.

#### Hotkeys
- **Achievement panel hotkey**: default L; choose L / K / J / H / G / Y / U / O / P / F5-F8 or None.
- With no hotkey, right-click the Achievement Medal to open the panel.
- **Fate Echo: abandon hotkey**: default K, same choices.

### Recommended Adjustments
- Faster pace: Wave Interval to 5-8 seconds.
- Harder: Boss stat multiplier to 1.5-2.0.
- Manual pacing: turn on "Start the next wave manually at the signpost".
- From Scratch too easy: enemies per wave to 5-8.
- Infinite Hell too crowded: bosses per wave to 1-2.
