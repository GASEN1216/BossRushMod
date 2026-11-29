## v2.1.35

### Release Date
- 2026-04-22

### Main Theme
- **Phantom Witch, Soulreaper's Requiem, Legacy Probability Loot Mode**: third custom Boss and her scythe; legacy loot on by default with Q5+ for high-HP Bosses; the halberd and Frostmourne gain 2 gem slots.

### Detailed Update Log

#### New
- Custom Boss **Phantom Witch** (HP 1000), three phases: blink approach, scythe sweep / heavy slash, Curse Realm, Requiem Arc, Wraith Trail; phase 3 summons twin ghosts.
- Exclusive melee **Soulreaper's Requiem** (Ghost, quality 6), 50% extra drop from the Witch; right click casts Curse Realm.
- Config `useLegacyBossLootProbabilities` (default on): independent per-quality odds; a Boss over 250 max HP with no Q5+ in its crate adds one item (90% Q5 / 9% Q6 / 0.9% Q7 / 0.1% Q8).
- Inferno Emperor's Realm-Breaking Halberd and Frostmourne each gain **2 gem slots**.

#### Improvements
- In-game Wiki: long-title wrapping and page offsets fixed, faster parsing.
- No more Boss preset memory leaks on scene changes.

#### Fixes
- Switching from Infinite Hell to From Scratch / Faction War / Blood Hunt no longer hides Boss loot crates or drops cash at the signpost.
- Faction War / Blood Hunt "Sell All" no longer sells wishlisted items.
- ModConfig changes apply immediately and save to the local config.
- Gem slot creation retries on failure; NPC grouped interactions initialize reliably.
- Skyburner Dragon Lord hits are no longer wrongly merged.
- Blood Hunt fortification half cover works again without hurting low-end performance.
