# Random Events

## Overview

Timed surprises mid-run: an airdrop, a red moon, money from the sky, a Boss who wasn't invited...

- Each has a banner and a fixed duration, then ends itself; unlike mutators, which are fixed at run start.
- `90` quiet seconds at the start; then events are `45-75` seconds apart, and **only one is ever active at a time**.

## Event list

<div class="brs-gallery">

![Airdrop Supply](/images/scenes/evt-airdrop.webp)
*Airdrop Supply*

![Blood Moon](/images/scenes/evt-bloodmoon.webp)
*Blood Moon*

![Boss Intrusion](/images/scenes/evt-intrusion.webp)
*Boss Intrusion*

![Wandering Merchant](/images/scenes/evt-merchant.webp)
*Wandering Merchant*

![Feint](/images/scenes/evt-feint.webp)
*Feint*

![Duck King's Fireworks](/images/scenes/evt-fireworks.webp)
*Duck King's Fireworks*

![Golden Duck Rain](/images/scenes/evt-duckrain.webp)
*Golden Duck Rain*

![Duck Parade](/images/scenes/evt-parade.webp)
*Duck Parade*

![Wild Chase](/images/scenes/evt-wildchase.webp)
*Wild Chase*

![Melee Carnival](/images/scenes/evt-melee.webp)
*Melee Carnival*

![Heavy Steps](/images/scenes/evt-heavysteps.webp)
*Heavy Steps*

</div>


Percentages are for the first draw; repeats are excluded, so later odds shift slightly. Airdrop Supply and Golden Duck Rain each stay at or below `5%` on every draw.

### Airdrop Supply (about 4.35%, 45 seconds)

- A crate drops from `28` metres, lands a couple of seconds later at least `18` metres from you: **4 items**, quality `4-7` (**Infinite Hell** up to `8`, **From Scratch** capped at `5`).
- The landing draws every enemy within `34` metres.
- The timer keeps extending while the loot window is open, plus `3` seconds after closing; total grace is capped at `120` seconds.

### Golden Duck Rain (about 4.35%, 20 seconds)

`10-15` piles of cash over `5` metres, **30000** total, no risk. Infinite Hell's cash magnet pulls anything within `2` metres.

### Boss Intrusion (about 13%, 120 seconds)

A random Boss from the current pool walks in from `30` metres out.

- **It is not part of the current wave.** Killing it or not doesn't affect wave progress.
- In **Standard BossRush** and **From Scratch** it drops a full loot crate.
- **In Infinite Hell it drops no crate and feeds no cash pool**; you only get **relic souls** and the `4%` egg / `8%` forge stone rolls (on the ground).
- After `120` seconds it leaves, dropping nothing.

::: warning
In Infinite Hell it's only worth fighting if you're banking that bloodline; otherwise spend the time pushing waves.
:::

::: tip
It shares the field with the wave Boss; only the wave Boss advances the wave.
:::

### Blood Moon (about 11%, 75 seconds)

Enemies get **+25% move speed and +20% damage** (including new spawns); each buffed kill pays **+1200 cash** - thirty to fifty kills is thirty to sixty thousand. Hold a doorway rather than fighting in the open.

### Wandering Merchant (about 11%, 60 seconds)

A stall `6` metres away for one minute: ammo, meds, and **1 random item of quality `6` or better**, at **1.5x** resident prices.

### Feint (about 9%, 12 seconds)

`6` noises, one every `1.4` seconds, on a ring `26` metres out, each alerting enemies within `40` metres. **Nothing is actually there** - free time to reload, heal and reposition.

### Duck King's Fireworks (about 7.2%, 14 seconds)

`15` bursts, one every `0.55` seconds, `6` metres up on a `12` metre ring. **Zero damage, zero effect, zero reward**; does **not** spend the event budget.

### Duck Parade (about 6%, 22 seconds)

`5-8` ducks file across from `22` metres out, `1.6` metres apart. Harmless; does **not** spend the event budget.

### Wild Chase (about 11.6%, 24 seconds)

Everyone gains `25%` walk and run speed, new arrivals included.

### Melee Carnival (about 11.6%, 24 seconds)

Everyone gains `35%` melee damage and loses `15%` gun damage.

### Heavy Steps (about 11.6%, 24 seconds)

Everyone loses `20%` run speed and gains `20%` melee damage; find cover early.

These three give no cash or items and spend the budget; stats revert on expiry, leaving, or disabling events.

## Which modes trigger events

Only **Standard BossRush, Infinite Hell and From Scratch**. Faction War, Blood Hunt, Fate Echo, the Black Market Duck Cup, Zombie Mode and vanilla raid maps do **not**.

## Frequency

- On by default; disable **Duck's Uncertainty: random events** in ModConfig to end the current event and clear its effects.
- The **frequency tier** caps gameplay events per run: `2` on low, `3` on mid (default), `5` on high.
- **The two pure-spectacle events do not spend that budget** (fireworks, parade), but still wait out the `45-75` second gap.
- The gap and the `90` second opening are tier-independent. Once the budget is spent the run goes quiet, fireworks included.
