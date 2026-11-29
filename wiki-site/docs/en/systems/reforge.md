# Reforge System

For the full achievement list, see the "Achievement List" page.

## Overview
- The Reforge system allows you to re-randomize equipment stats, serving as the core equipment progression mechanic in this mod.
- Accessed through Dingdang (the goblin artisan)'s Reforge service.

::: tip
Dingdang also runs a separate service called **Affix Forging**: reforging changes **numbers**, affixes change **behavior** (kill explosions, lifesteal on hit, armor thorns). The two never interfere - affixes are never wiped by a reforge and never appear in the reforge stat-lock list, and one item can have both. See the "Affix Forging" page.
:::

## Reforgeable Equipment
- The following types of equipment can be reforged:
  - Armor, helmets, masks, backpacks, headsets
  - Firearms, melee weapons
  - Totems
- Reforge only rerolls the item's own stats, the ones you can see on its detail panel.

### Properties Excluded from the Reforge Pool
- The hidden data an item uses to track its own state is never rerolled. You can't see it on the detail panel, and Reforge can't touch it.
- Temporary effects picked up during a run (bonuses from buffs and debuffs) are exactly that: temporary. They don't count as the item's own stats, so Reforge never touches them.
- A melee weapon's swing timing is never rerolled; otherwise the same blade would feel different after every reforge.

## Reforge Process
- Interact with Dingdang and select "Reforge".
- Place the equipment you want to reforge.
- Adjust the investment amount (higher investment favors larger changes).
- Adjust the benefit tendency separately. Favoring benefits makes helpful changes more likely; lower vertical and horizontal recoil counts as a benefit.
- If needed, use Cold Quench Fluid to lock stats you don't want changed.
- Click Reforge.

## Reforge Cost
- Base cost = **equipment value / 100**, minimum **100**. That's the bench fee for one attempt.
- Dingdang Affinity discount: Lv.3 = 10% off, Lv.6 = 15% off, Lv.10 = 20% off.

## How much money to invest

On top of the bench fee you can **invest extra money** to favor larger changes. The magnitude slider tops out at **1x the item's value** for every item, and at the top the magnitude factor is always **100%**. Below that it scales in proportion: invest 0.5x and you close half the gap to 100%.

Pushing benefit tendency all the way costs another **0.5x** the item's value, so with both sliders maxed one Reforge costs at most **1.5x** the item's value. Money put into magnitude also builds pity progress (tendency money doesn't), see "Stat Change Range" below.

::: tip
In practice: to farm Max, max the magnitude slider. A stat hits its best limit in about twenty Reforges on average and by the 80th at the latest. For a weapon worth 40,000 with both sliders maxed, all 6 stats take about 32 Reforges and 1.9 million, plus the Cold Quench Fluid to lock them. Paying only the bench fee can still roll Max, but that is mostly luck and takes many tries.
:::

## Reforge Results
- Each Reforge changes all unlocked stats simultaneously. Results are influenced by:
  - Investment amount: higher amounts favor larger changes; benefit tendency separately controls whether a change is helpful or harmful
  - Equipment quality: affects the distribution of change magnitudes
  - Equipment value: affects the baseline change magnitude

- Green means a benefit and red means a penalty; arrows show the numeric direction. Reduced recoil has a green down arrow, increased recoil a red up arrow.

### Stat Change Range
- Every Reforge rolls again from the item's **original value**. It does not build on the previous result, so rerolling many times does not keep pushing a stat higher.
- Each stat stays within **50%-150%** of its original value. Stats that start at 0 stay within **±0.25**; armor stays within **±1** of its original value.
- When a roll lands in the top magnitude band (the top 1%), the stat goes straight to its cap or floor and shows a "Max" or "Min" tag. The more money you invest, the more often that happens, but luck alone rarely maxes a stat; pity below does most of the work.
- The numbers in the Reforge panel, the bracketed change and the Max / Min tags only look at the item itself. Bonuses or penalties from attachments on a gun are left out; the item details in your inventory still show the real value with attachments.
- **Pity**: each stat builds its own pity progress while it misses its best limit (Max where higher is better, Min for stats like recoil where lower is better). Progress comes from the money you put into magnitude: once a stat's total reaches **80x** the item's value, it lands on its best limit, which is 80 Reforges in a row with the magnitude slider maxed; paying only the bench fee barely moves it. The higher the progress, the better the odds the next Reforge lands right on it, about 25% at the halfway mark. Progress resets once it lands; locked stats are skipped and their progress stays put. Pity always gives the good end, whatever your benefit tendency. Gear reforged before this update starts from 0 and keeps its current values.
- Lock a value you like with Cold Quench Fluid, or the next Reforge will roll it again.

## Cold Quench Fluid Lock

<div class="brs-gallery">

![Cold Quench Fluid](/images/scenes/sc-cold-quench.webp)
*Cold Quench Fluid*

![Tempering Solvent](/images/scenes/sc-tempering-solvent.webp)
*Tempering Solvent*

![Achievement Medal](/images/scenes/sc-ach-medal.webp)
*Achievement Medal*

</div>

- Cold Quench Fluid is the most critical material in the Reforge system.
- In the Reforge interface, you can use Cold Quench Fluid to lock individual stats.
- Locked stats will not change during Reforge.
- Once you roll a satisfactory core stat, lock it with Cold Quench Fluid, then continue reforging other stats.

### How to Obtain Cold Quench Fluid
- Dingdang Affinity Lv.4: level-up reward.
- Dingdang's shop: available for purchase once Affinity requirement is met.
- Married Dingdang: gifted through daily chat.

## Unlocking with Tempering Solvent
- Locked the wrong stat? Carry **Tempering Solvent** and locked stats turn from gold to **blue** in the Reforge screen. Click one twice (the second click confirms) to spend 1 bottle and unlock it. The value stays and the stat can be reforged again.
- One bottle per stat; if the bottle can't be taken, the stat is locked again so nothing is wasted.
- Source: Dingdang's shop from Affinity Lv.4 (restocked to 10 bottles each in-game day); Dingdang gives **2 bottles once at Affinity Lv.6**, and players already past Lv.6 receive them the next time they chat with him.

## Reforge Data Persistence
- Reforge results are permanently saved on the equipment.
- Supported reforged stats are automatically restored after scene changes or save/load.
- No need to worry about losing Reforge results.

## Tips
- Don't waste Reforge resources on temporary equipment. First decide which equipment you'll use long-term.
- Reforge multiple times to find core stats first, then lock them with Cold Quench Fluid.
- To max a piece in fewer tries, max the magnitude slider: at half, pity builds half as fast and all 6 stats take about 60% more Reforges.
- Tendency money doesn't build pity. If all you want is maxed stats, leaving tendency in the middle saves some money; maxing it means the stats that haven't capped yet mostly move the right way.
- Affinity discounts cut long-term Reforge costs a lot, so build Affinity first. Note the same discount **also applies to affix forging**.
- Settle the stats before you forge affixes. The other order works too, but fixing the numbers first makes it easier to judge whether a piece is worth investing in.
