# Reforge System

For achievements, see the "Achievement List" page.

## Overview
- Dingdang (the goblin artisan) rerolls equipment stats.

::: tip
Dingdang also offers **Affix Forging**: reforging changes **numbers**, affixes change **behavior** (kill explosions, lifesteal, armor thorns). They never interfere; reforging never wipes affixes, and one item can have both.
:::

## Reforgeable Equipment
- Armor, helmets, masks, backpacks, headsets; firearms, melee weapons; totems.
- Only the item's own stats shown on its detail panel are rerolled.

### Properties Excluded from the Reforge Pool
- Hidden state data the item keeps.
- Temporary buff and debuff bonuses from a run.
- Melee swing timing.

## Reforge Process
- Dingdang → "Reforge" → place the item → set investment (more = bigger changes) → set benefit tendency (toward benefit = helpful changes more likely; lower recoil counts as a benefit) → lock stats with Cold Quench Fluid if needed → Reforge.

## Reforge Cost
- Bench fee = **equipment value / 100**, minimum **100**.
- Dingdang Affinity discount: Lv.3 = 10% off, Lv.6 = 15% off, Lv.10 = 20% off.

## How much money to invest

- The magnitude slider maxes at **1x the item's value** for a **100%** magnitude factor; below that it scales proportionally (0.5x closes half the gap).
- Maxing benefit tendency costs another **0.5x**, so both maxed is at most **1.5x**.
- Only magnitude money builds pity.

::: tip
To farm Max, max magnitude: about twenty Reforges per stat on average, the 80th at the latest. A 40,000 weapon with both sliders maxed takes about 32 Reforges and 1.9 million for all 6 stats, plus Cold Quench Fluid. Bench fee only is mostly luck.
:::

## Reforge Results
- Every Reforge changes all unlocked stats; magnitude depends on investment, quality (distribution) and value (baseline); tendency decides helpful or harmful.
- Green is a benefit, red a penalty; arrows show direction only (lower recoil = green down arrow).

### Stat Change Range
- Every roll starts from the **original value**; results don't stack.
- Range: **50%-150%** of original; stats starting at 0 within **±0.25**; armor within **±1**.
- The top 1% magnitude band snaps the stat to its cap or floor with a "Max" / "Min" tag; more money helps, but pity does most of the work.
- Panel numbers and Max / Min ignore gun attachments; inventory details show the real value with attachments.
- **Pity**: each stat builds its own progress while it misses its best limit (Max, or Min for stats like recoil). It counts magnitude money: **80x** the item's value total guarantees the limit, i.e. 80 maxed Reforges in a row; about 25% at the halfway mark. Resets when it lands; locked stats keep their progress. Pity always gives the good end regardless of tendency.
- Lock what you like with Cold Quench Fluid, or the next Reforge rerolls it.

## Cold Quench Fluid Lock

<div class="brs-gallery">

![Cold Quench Fluid](/images/scenes/sc-cold-quench.webp)
*Cold Quench Fluid*

![Tempering Solvent](/images/scenes/sc-tempering-solvent.webp)
*Tempering Solvent*

![Achievement Medal](/images/scenes/sc-ach-medal.webp)
*Achievement Medal*

</div>

- Lock individual stats with Cold Quench Fluid in the Reforge screen; locked stats don't change. Roll your core stat, lock it, keep going.

### How to Obtain Cold Quench Fluid
- Dingdang Affinity Lv.4: level-up reward.
- Dingdang's shop: available for purchase once Affinity requirement is met.
- Married Dingdang: gifted through daily chat.

## Unlocking with Tempering Solvent
- With **Tempering Solvent** on you, locked stats turn from gold to **blue**; click twice (second click confirms) to spend 1 bottle and unlock, value kept. If the bottle can't be taken, it relocks.
- Source: Dingdang's shop from Affinity Lv.4 (restocked to 10 each in-game day); **2 bottles once at Affinity Lv.6** (players already past Lv.6 get them on the next chat).

## Reforge Data Persistence
- Results are saved on the item and restored after scene changes and loads.

## Tips
- Only reforge gear you'll keep.
- Half magnitude builds pity half as fast: about 60% more Reforges for all 6 stats.
- For maxed stats only, tendency in the middle saves money; maxed tendency pushes uncapped stats the right way.
- Build Dingdang Affinity first; the discount **also applies to affix forging**.
- Settle numbers before affixes, so you can judge whether the piece is worth it.
