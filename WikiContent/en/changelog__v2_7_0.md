## v2.7.0

### Release date
- 2026-11-27
- Adds the War Writ and an ink-style UI, plus constellations, soul offerings, gift notes and the Hushbell Ward.

### New

- **War Writ**: the arena signpost's main option. Pick a lineup (A Snap / Getting Interesting / Infinite Hell), a challenge (Relaxed / Standard / Hard / Nightmare) and a march (Short / Long / Full), then **Swear**. It remembers your last picks; the old easter egg moved into a sub-option. Full rules on the `Standard BossRush` page.
- **Four challenges**: Relaxed has 3 graces (weaker Bosses, +50% healing, longer rests) and halves the clear crate; Standard is unchanged; Hard adds 6 rules, Nightmare 10. Nightmare Bosses get x2.5 HP and x1.75 damage, plus Blinded, Cut Supply, Blood Debt and City Ablaze's closing fire wall. From Hard up, clear crate items start at tier 6 and affixed Bosses drop extra.
- **Omens, calamities and Boss affixes**: Hard and Nightmare bring weather (Blizzard, Thunderstorm, Blood Moon, Endless Night, Downpour) and nine calamities that hurt both sides (e.g. Meteor Rain, Lightning, Miasma, Ink Tide). Weather cuts both ways: Lightning hits Bosses twice as hard, Blood Moon Bosses drop 1 extra item, Endless Night blinds enemies too. Bosses carry four kinds of affixes (clone, guard, motion, death), and each wave brings a hex.
- **Short and Long March**: 12 or 24 waves ending on a strong headliner Boss, clear crate scaled by waves; Full is unchanged.
- **Raise**: after picking a challenge, raise it level by level, each adding one rule from the next tier. Standard has 5 (maxed is close to Hard), Hard 8 (close to Nightmare); each level adds 5% to clear crate items and Hell cash. Your last level is remembered and your best clear is marked **Best**; Relaxed and Nightmare can't be raised.
- **Wish fountain constellations**: light one of twelve and this draw leans toward that category; other players' wishes rise on lanterns, switch them off top-right.
- **Soul offerings**: under Growth on the nest page, spend that bloodline's souls (2 souls per XP) to level a hatchling up, once per hatchling per in-game day.
- **Gift notes**: each NPC in the affinity tab gets a notes section that records the loves and hates your gifts reveal.
- **Names up close**: Dingdang, Yu Zhi, the courier and Sky Island and Tidegate residents show their names within 8 m.
- **Beacon smoke on the M map**: in Standard, Infinite Hell, From Scratch, Faction War and Fate Echo, the map circles the nearest enemy Bosses (up to 8); the circles shrink as the fight stalls and end on live positions.
- **New totem, the Hushbell Ward**: 30 seashells from the Silent Bell Keeper at affinity level 5. An 80-point shield takes hits first, refills 20/s from 5 s after the last hit, and waits at least 9 s after breaking.
- **New item**: Hushbell Ward (500220).

### Balance

- **Dingdang's reforge toned down**: rolls from factory values instead of stacking, each stat within 50%-150% of factory (stats at 0 within ±0.25, armor ±1). Gear past the new range is capped on load.
- **No random mutators in War Writ runs**: Standard and Infinite Hell use only your challenge; From Scratch, Faction War and Blood Hunt still roll them.
- **Ratswarm**: half as likely, never with Giants.

### Improvements

- **Ink UI**: panels, buttons and confirm dialogs use ink backgrounds with gold edges; the Adventurer's Journal is an illustrated ink scroll.
- **Zombie crowds spread out**: from wave 5 on, big crowds fan out instead of bunching at the spawn.
- **Dingdang waits longer**: stays put 2.5 minutes after a chat, reforge or closing the shop.
- **Entering Faction War or Blood Hunt**: if you aren't stripped down, you're told what's still on you; the raid goes ahead outside the mode.
- **Settings**: achievement panel and Fate Echo abandon hotkeys can be "Disabled"; ModConfig dropdown titles no longer show code names.
- **Text**: Dingdang, Yu Zhi and Sky Island resident lines rewritten; error messages say what to do next; English uses $ and the official seashell name.
- Xiaoman, the test NPC, no longer appears in release builds.

### Fixes

- **"Coordinates Above the Clouds" couldn't be turned in**: BossRush now loads HarmonyLib itself, so mod order usually doesn't matter; if it still fails, move HarmonyLib above BossRush (Installation & Activation page). Rewards and achievement rewards count as paid once the money arrives, so another mod's error no longer pays out twice.
- **Mod gear gone after reloading**: gear goes back to its saved slot (or your backpack); anything unreadable goes to storage and returns next load.
- **Unkillable zombies**: zombies around waves 20-30 no longer spawn stacked and block doorways.
- **Dragon Descendants stuck in walls**: fixed in the Duck Cup, Faction War and Fate Echo.
- **Sturdier startup**: one failing part no longer takes the rest down; a damaged HarmonyLib is swapped for another mod's copy. The log gets a `[BossRush] 启动自检` (startup check) line; send Player.log with bug reports.

[tip] Saves and settings carry over; gift notes start from "not figured out yet" on old saves; if the mod doesn't load, see the Installation & Activation page.
