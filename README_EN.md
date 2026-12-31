# Anomaly · 异象 for Escape from Duckov

**English** | **[中文](README.md)**

<p align="center">
  <img src="preview.png" alt="Anomaly · 异象 preview" width="400">
</p>

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3612465423-blue?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3612465423)
[![Game](https://img.shields.io/badge/Game-Escape%20from%20Duckov-orange)](https://store.steampowered.com/app/3167020)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**Anomaly · 异象** (formerly **BossRush · Qinglan Archipelago**, Chinese: 异象) is a large standalone maps & gameplay expansion mod for Escape from Duckov; for save and plugin compatibility, the internal mod ID, DLL, namespace and repository are still `BossRush` / `BossRushMod`, while **BossRush** now refers strictly to the arena modes inside the mod. It includes five standalone raid maps, the Duckov Bestiary, per-map 0–12 Raid Tiers, seven BossRush arena modes, Zombie Mode, original bosses and gear, NPC relationship lines, a story campaign and base collection/progression systems.

- **Player docs**: [online wiki](https://bossrushmod.pages.dev/) (same text as the in-game wiki, Chinese and English)
- **Subscribe**: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3612465423)
- **Contributing / AI collaboration**: read [AGENTS.md](AGENTS.md) first (written in Chinese)

**[v2.11.0 · The Myriad](WikiContent/en/changelog__v2_11_0.md)** adds a fifth standalone raid map behind the paper door in the base lobby. Bring a flashlight and head for the rooftops. When the drum sounds, watch whole rows of rooms shift below you. Press `M` to preview the next beat or spend a Drum Token to move a row yourself. Bring the Charcoal Shed next to the Smithy for a free repair. See [Room Pairs and Drum Patterns](WikiContent/en/map__myriad_rooms_pairs.md).

The main mod includes everything. The split edition offers 18 optional content packs. To play The Myriad with that edition, enable Anomaly · Core and Anomaly · The Myriad. Both editions require HarmonyLib. Choose either the main mod or the core. See the [installation guide](WikiContent/en/start__how_to_enter.md).

**v2.8.0** renames the mod to **Anomaly (异象)** and adds **Moonwatch Vale** (a Farm Town-sized dam & five-district raid map with seven sub-maps, ten extractions and flood/convoy/prop-moon events), the **Duckov Bestiary** (wild packs, codex banners, regional gear, Archaeologist commissions and Storm Surge), **per-map 0–12 Raid Tiers**, Relic Nest partner upgrades, NPC commissions and blueprints, zero-cash Corruption Zombie Mode with merged hordes, and a unified paper interface with a new Reforge UI. See the [v2.8.0 changelog](WikiContent/en/changelog__v2_8_0.md).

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
| Zombie Mode | Buy a Zombie Tide Invitation from the base merchant | Standalone survival mode: zero-cash 0–III Corruption Pacts, four loadouts, 7 synergies, merged hordes, extract to cash out or push deeper |

### Maps

- **9 BossRush arena maps**, selected through the original map UI.
- **[The Myriad](WikiContent/en/map__myriad_rooms.md)** is free to enter through the paper door in the base lobby. Follow the rooftops to the Skybridge, search the Galleries and Depths, and find six ways out. Later in the story, expect flashing lights and a face that lunges at the screen. Press `M` and turn on “Reduce motion” to prevent the lunge.
- **Moonwatch Vale**: reached from the Dam Commuter Bus sign in the base garage (behind door 13) once Farm Town is unlocked; no ticket needed. Features the dam, five valley districts, seven sub-maps, dynamic events (flood, convoy, prop moon), 16 chiefs and ten conditional extractions.
- **Sky Islands · Qinglan**: a standalone raid map reached from the base boat; no ticket needed. Twelve islands with a main story of repairing wind vanes and star lamps, scavenging and gathering, recipes, resident requests, and the boss the Windeater.
- **Tidegate**: a seaside town that rises and falls with the tide, reached by raft from the bunker sewer, with the NPC Old Zha, a short story about a lost tide watch, and the boss Sand Boss · Leadline.
- **Last Shift Yard**: board in the official Hidden Warehouse map by getting your ticket punched by the inspector Yu Xiang. The switch decides which platform each freight train stops at, every stop is a fight, and the yard closes once train 8, the last train, leaves.

All five standalone maps support [Quick Departure](WikiContent/en/map__overview.md). Marking a signpost is free, even if you need to mark it again. In The Myriad, look for two points of starlight above the warm lamp by the Eaves Gate where you arrived. Hold Interact for 2 seconds to mark the signpost. You pay the one-way fare of 3,000 only when you confirm Quick Departure to The Myriad.

If the game closes unexpectedly, go back to the same map. Even if the lamp is lit, hold Interact for 2 seconds at “Re-mark Travel Signpost”. Return to base to save after marking a signpost.

### Bosses, NPCs and Gear

- **Original bosses**: Dragon Descendant, Skyburner Dragon Lord, Phantom Witch, plus Eclipse Bloom in Experimental Area 37. The Myriad adds [12 chiefs and 12 pieces of signature gear](WikiContent/en/map__myriad_rooms_chiefs.md).
- **NPCs**: Awen (courier), Dingdang (goblin smith, reforging), Yu Zhi (nurse), the Archaeologist, Old Zha in Tidegate, ticket inspector Yu Xiang at Last Shift Yard, the Sky Islands' six permanent residents, plus Auntie Zhong and twelve residents in Moonwatch Vale; supports affinity, gifts and marriage. The Myriad’s ten residents offer 14 errands.
- **Gear**: Dragon Set, Dragon King Set, Frost Set, Thunder Set, Cloud Soar I, Reverse Scale, Inferno Emperor's Realm-Breaking Halberd, Dragon's Breath, Dragon Cannon, Soulreaper's Requiem, Frostmourne, Viper Dagger, Summoning Staff, Energy Shield, Frost Spear, Thunder Ring, plus nine Bestiary regional gear sets and signature gear across all five standalone raid maps (including 17 items in Moonwatch Vale).

### Systems

Duckov Bestiary (wild food webs, banners, Archaeologist errands and Storm Surge), per-map Raid Tiers (0–12 independently on all 7 vanilla and 5 standalone raid maps), Duck King Campaign (six-chapter story), War Writ (pick lineup, challenge and campaign length before an arena run), Arena Backyard (garden, trophy registry, jukebox), Relic Nest (hatch undying partners that bring back gifts), [Collectibles & Album](WikiContent/en/system__collectibles.md) (136 curios count toward completion), Field Adventures (greedy chests, odd parcels and risky prototypes), The Duckov Daily, Duckov Codex, random events, affix forging, reforging, StarWish Fountain, death wraiths, mutators, [61 achievements](WikiContent/en/system__achievements_list.md), boss filter, in-game wiki.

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

This is not a `.csproj` project. `compile_official.bat` lists every source file and calls the Roslyn `csc.dll` that ships with the .NET SDK (C# 7.3), producing `Build/BossRush.dll` and deploying it to the game's Mods folder.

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
├── Myriad/  Integration/Myriad/       The Myriad map, items and gear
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
