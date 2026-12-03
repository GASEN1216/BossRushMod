# BossRush · Qinglan Archipelago — Standalone Co-op Edition

**English** | **[中文](README.md)**

<p align="center">
  <img src="preview.png" alt="BossRush · Qinglan Archipelago preview" width="400">
</p>

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3822961339-blue?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3822961339)
[![Game](https://img.shields.io/badge/Game-Escape%20from%20Duckov-orange)](https://store.steampowered.com/app/3167020)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**BossRush · Qinglan Archipelago — Standalone Co-op Edition** is a gameplay mod for Escape from Duckov. This branch uses the `BossRushCoop` entry identity while retaining the `BossRush` core identity. It includes eight modes, Sky Islands, Tidegate, Last Shift Yard, original bosses and equipment, NPC relationships, a story campaign and base buildings.
Requires Escape From Duckov Co-op Mod, its prerequisites and HarmonyLoadMod. This update targets Co-op Mod 1.4.8.1; all peers need matching versions. Enable either this edition or single-player BossRush, then fully restart when switching or re-enabling. Separate folders do not isolate saves; finish pending claims and refunds first.

- **Player docs**: [online wiki](https://bossrushmod.pages.dev/) (same text as the in-game wiki, Chinese and English)
- **Co-op Workshop item**: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3822961339) (check the page for the actual published version)
- **Contributing / AI collaboration**: read [AGENTS.md](AGENTS.md) first (written in Chinese)

**v2.7.0** adds the War Writ: choose your lineup, challenge and march at the arena signpost, with omens, calamities and Boss affixes on Hard and Nightmare. The whole UI moves to an ink style, alongside wish-fountain constellations, Relic Nest soul offerings, affinity gift notes and the Hushbell Ward totem; also fixes "Coordinates Above the Clouds" turn-in and post-reload Mod gear loss. See the [v2.7.0 changelog](WikiContent/en/changelog__v2_7_0.md).

**The current co-op release candidate is 1.2.0**, based on single-player 2.7.4 (`3e06bdb4`). It fixes map selection retries in Standard and Black Market modes and updates how Sky Islands synchronizes entry and applies enemy snapshots on guests.

## What's Inside

### Game Modes

| Mode | How to enter | What it is |
| --- | --- | --- |
| Standard BossRush | Carry a BossRush Ticket and open the War Writ at the arena signpost | Lineup (A Snap: 1 boss per wave / Getting Interesting: 3) × challenge (Relaxed / Standard / Hard / Nightmare) × campaign length (Short / Long / Full) |
| Infinite Hell | Carry a BossRush Ticket and pick Infinite Hell as the War Writ lineup | Endless waves, configurable bosses per wave, cash pool and auto-collection |
| From Scratch (Mode D) | Enter naked with a Ticket | Random starting loadout, separate enemy pool, drops and growth curve |
| Faction War (Mode E) | Enter naked with a faction flag | Multi-faction sandbox battle |
| Blood Hunt (Mode F) | Enter naked with a Ticket and a Bloodhunt Transponder | Four-phase battle royale: constant bleed, kill-to-heal, bounty tracking, fortifications, extraction |
| Fate Echo (Mode G) | Carry a Ticket and a Fate Echo Relic | Fixed nine waves in three acts, with a nemesis and contracts that counter you |
| Black Market Duck Cup (Mode H) | The boat at the base dock, one Ticket | You manage instead of fight: sign fighters, read the odds, six matches per season |
| Zombie Mode | Buy a Zombie Tide Invitation from the base merchant | Standalone survival mode: purification-point economy, a pick after every wave, extraction payout |

### Maps

- **9 BossRush arena maps**, selected through the original map UI.
- **Sky Islands · Qinglan**: a standalone raid map reached from the base boat; no ticket needed. Twelve islands with a main story of repairing wind vanes and star lamps, scavenging and gathering, recipes, resident requests, and the boss the Windeater.
- **Tidegate**: a seaside town that rises and falls with the tide, reached by raft from the bunker sewer, with the NPC Old Zha, a short story about a lost tide watch, and the boss Sand Boss · Leadline.
- **Last Shift Yard**: board in the official Hidden Warehouse map by getting your ticket punched by the inspector Yu Xiang. The switch decides which platform each freight train stops at, every stop is a fight, and the yard closes once train 8, the last train, leaves.



### Bosses, NPCs and Gear

- **Original bosses**: Dragon Descendant, Skyburner Dragon Lord, Phantom Witch.
- **NPCs**: Awen (courier), Dingdang (goblin smith, reforging), Yu Zhi (nurse), Old Zha in Tidegate, the ticket inspector Yu Xiang at Last Shift Yard, plus the Sky Islands' six permanent residents; supports affinity, gifts and marriage.
- **Gear**: Dragon Set, Dragon King Set, Frost Set, Thunder Set, Cloud Soar I, Reverse Scale, Inferno Emperor's Realm-Breaking Halberd, Dragon's Breath, Dragon Cannon, Soulreaper's Requiem, Frostmourne, Viper Dagger, Summoning Staff, Energy Shield, Frost Spear, Thunder Ring.

### Systems

Duck King Campaign (six-chapter story), War Writ (pick lineup, challenge and campaign length before an arena run), Arena Backyard (garden, trophy registry, jukebox), Relic Nest (hatch and raise boss hatchlings), collectibles and the album (100 old curios), Field Adventures (greedy chests, odd parcels and risky prototypes), The Duckov Daily, Duckov Codex, random events, affix forging, reforging, StarWish Fountain, death wraiths, mutators, achievements, boss filter, in-game wiki.

Rules, numbers and how to get each item are on the online wiki.

## Configuration

Two entry points: `ModConfig`, and `StreamingAssets/BossRushModConfig.txt` (JSON) in the game folder. Gameplay systems are on by default. Duckov Chance can be disabled; other content systems expose tuning options. Common keys:

| Key | Default | Description |
| --- | --- | --- |
| `waveIntervalSeconds` | `15` | Rest time between waves (seconds) |
| `milestoneRestBonusSeconds` | `30` | Extra rest every 5 waves (seconds), 0 = none |
| `useInteractBetweenWaves` | `false` | Start the next wave manually by interacting |
| `infiniteHellBossesPerWave` | `3` | Bosses per Infinite Hell wave |
| `bossStatMultiplier` | `1.0` | Global boss stat multiplier |
| `modeDEnemiesPerWave` | `3` | Enemies per From Scratch wave |
| `enableRandomBossLoot` | `true` | Randomized boss loot bonus |
| `useLegacyBossLootProbabilities` | `true` | Vanilla quality odds for standard boss loot boxes; if a high-HP boss (max HP above 250) drops nothing at Q5+, one Q5+ item is added |
| `lootBoxBlocksBullets` | `false` | Loot boxes act as bullet-blocking cover |
| `disabledBosses` | `[]` | Disabled boss list |
| `bossInfiniteHellFactors` | `{}` | Infinite Hell boss spawn weights |
| `enableDragonDash` | `true` | Dragon Dash abilities |
| `enableDeathWraithSystem` | `true` | Death wraith system |
| `useWolfModelForWildHorn` | `true` | Wolf model for the Wild Horn |
| `achievementHotkey` | `L` | Achievement panel hotkey (stored as a `KeyCode` integer; "None" stores `0`) |

The full list is on the wiki's Configuration page.

## Building from Source

This is not a `.csproj` project. `compile_official.bat` lists every source file and calls the Roslyn `csc.dll` that ships with the .NET SDK (C# 7.3). It produces `Build/BossRush.dll` and `Build/BossRushCoop.dll`, then deploys both DLLs and assets to `Duckov_Data/Mods/BossRushCoop`.

Before a release build, run `Remove-Item Env:BOSSRUSH_DEV_BUILD -ErrorAction SilentlyContinue` in PowerShell, then `& "$PWD\compile_official.bat"`. Setting the variable to `0` still enables Dev. Deployment overwrites the target `info.ini`: back it up first, then restore the co-op item ID `publishedFileId = 3822961339` after compilation. Do not use the single-player ID `3612465423`. Compilation does not upload to the Workshop.

Requirements: Windows, the .NET SDK, a local install of Escape from Duckov, and HarmonyLoadMod from the Workshop. The script detects the game and Workshop paths; set `GAME_PATH` / `WORKSHOP_PATH` if detection fails.

```text
compile_official.bat                     release build and deploy
compile_dev.bat                          dev build: debug logging, debug hotkeys, F3 gameplay validation
python tools/run_guards.py               structural guards (CI runs them on push and PRs)
python tools/run_runtime_regressions.py  isolated execution regressions
npm --prefix wiki-site run dev           preview the online wiki locally
```

A green build and green guards do not prove runtime correctness: Harmony patches and reflection bindings can only be confirmed in-game. Every new `.cs` file must be added to `compile_official.bat`; TypeID, localization and save-compatibility rules are in [AGENTS.md](AGENTS.md).

## Project Layout

```text
BossRushMod/
├── ModBehaviour.cs, ModConfigApi.cs   entry point, global state, config API
├── WavesArena/                        standard BossRush, Infinite Hell
├── ModeD/ ModeE/ ModeF/ ModeG/ ModeH/ game modes (ModeH = Black Market Duck Cup)
├── ZombieMode/                        Zombie Mode
├── Campaign/                          Duck King Campaign
├── PetNest/  RandomEvents/            Relic Nest, random events
├── Integration/                       items, gear, NPCs, shops, affinity, marriage, reforge, codex, daily, backyard…
├── SkyIsland/                         Sky Island production runtime
├── DebugAndTools/                     Debug tools and F3 validation
├── Common/  Utilities/  Patches/      shared libraries, cross-module infrastructure, Harmony patches
├── Config/  Localization/  LootAndRewards/  Achievement/  Audio/
├── BossFilter/  Interactables/  MapSelection/  UIAndSigns/
├── Assets/Data/  Assets/SpawnPoints/  JSON data tracked in git (other Assets are local-only)
├── ArtSource/SkyIsland/  tools/       Sky Islands generated data, generators and checkers
├── tests/                             structural guards, property tests, regression fixtures
├── WikiContent/  wiki-site/           in-game wiki text, online wiki site
└── docs/                              local design notes and tutorials (not tracked by default)
```

## Debug Hotkeys

These exist only in dev builds (`compile_dev.bat`):

| Hotkey | Action |
| --- | --- |
| `F2` | Item spawner |
| `F3` | Debug/cheat control panel (teleport, stats, items, money, cooldowns) and full gameplay validation |
| `F4` | Clear achievement data |
| `F5` / `F7` / `F8` | Dump nearby buildings and objects / nearest interact point / nearby characters |
| `F6` | Placement mode |
| `F9` | Grant a BossRush Ticket and open map selection |
| `F10` | Force-clear the arena and trigger the victory flow |
| `F11` | Inventory inspector |
| `F12` | NPC teleport UI |

Also available in release builds: `Ctrl+F10` opens Boss Pool Settings (the boss filter), `L` (configurable) opens the achievement panel.

## License

This project is licensed under the [MIT License](LICENSE).
