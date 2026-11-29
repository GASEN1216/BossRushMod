# From Scratch

## How It Plays

A lite roguelike: enter **naked**, get a random starter kit, and snowball by looting enemies. Use whatever you get.

## Entry

<div class="brs-icon">

![BossRush Ticket](/images/scenes/sc-bossrush-ticket.webp)
*BossRush Ticket*

</div>


- **Naked** — no equipment, empty backpack and pet bag
- Carry a **BossRush Ticket**
- No Faction Flag or Transponder (those trigger other modes)

## Starting Gear (Random)

- **Weapon** (100%): Q1-3, 30% chance per attachment slot
- **Ammo** (100%): matching caliber, 120-180 rounds, magazine loaded
- **Armor** (50%) / **Helmet** (50%)
- **Melee** (40%) / **Backpack** (40%)
- **Medical** (100%): 3 items, **that's all you get**
- **Totem** (30%) / **Mask** (30%)

## Wave Structure

- **1-2** — weakest grunts, 0 Bosses
- **3-5** — tougher grunts, 0 Bosses
- **6-10** — 1 Boss; Four Horsemen, Koko Koko, Dragon Descendant and Skyburner Dragon Lord excluded (Phantom Witch isn't on that list)
- **11-15** — 2 Bosses, and **the heavy-hitter block lifts at wave 11**: the Four Horsemen, Koko Koko, the Dragon Descendant and the Skyburner Dragon Lord can all appear
- **16+** — **no grunts, every enemy is a Boss** (3 by default, following enemies-per-wave)

3 enemies/wave by default (adjustable 1-10 in config).

::: tip
The Boss Filter also applies to this mode.
:::

## Enemy Gear

Enemies carry guns (random attachments), melee weapons, ammo and random items, with `Quality = 1 + (Wave/5) + (HP/500)`, max 6. Boss enemies keep their original helmet and armor. Later grunts may drop better gear than yours.

## Scaling

- Enemy HP: +3% per wave (cumulative)
- Enemy gear quality rises with waves
- From wave 11 the full Boss pool opens (custom Bosses included); from 16 every enemy is a Boss
- Waves start on a countdown by default (interval configurable, or switch to manual via signpost)

## Arena NPCs

- **Awen** (Courier): always present, storage & retrieval
- **Dingdang or Yu Zhi** (random): reforge/shop or healing (married NPCs excluded)

## Achievements

- **From Scratch** — survive 10 waves (30K)
- **Flawless From Scratch** — 5 waves no damage (350K)

## Tips

- **Use whatever you get**; don't restart for a perfect roll
- First 5 waves have no Bosses: scavenge upgrades
- Later grunts may out-gear you; loot them
- Only 3 medical items. **Don't get hit**
- Timed random events roll here too: an airdropped supply crate or a passing merchant is a lifeline early on, a Blood Moon or an uninvited Boss less so. See the "Random Events" page

::: tip
See the Infinite Hell & From Scratch strategy guide for detailed tips.
:::
