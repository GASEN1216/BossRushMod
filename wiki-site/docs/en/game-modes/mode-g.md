# Fate Echo

<div class="brs-figure">

![Fate Echo — Three-Act Adaptive Arena](/images/scenes/mode-fate-banner.webp)
*Fate Echo — Three-Act Adaptive Arena*

</div>


## How It Plays

A nine-wave challenge that **remembers how you fight**: bring your own gear; the run samples your range, ammo and damage style and turns them into the next wave's counter. Breaking counters earns **Resolve**, which sets the clear reward.

Nine waves, three acts; waves 3, 6 and 9 feature your Nemesis. Lose, and the Boss that beat you may become your next Nemesis.

## Entry

- **BossRush Ticket**
- **Fate Echo Relic** (base vending machine)
- Weapons, armor, ammo, consumables and other gear stay with you
- No Faction Flag or Bloodhunt Transponder (those take priority for Faction War / Blood Hunt)
- Map selection prepays the ticket. After loading, the contract page opens with the first contract selected, so "Fight Now" works right away; "×" or Esc backs out with the ticket refunded. The Relic is consumed only when you confirm entry

A wave-9 victory returns one Relic. Death, defeat and an aborted run grant no normal reward.

## Nine Waves, Three Acts

Boss count is fixed: **1 / 2 / 1 Nemesis / 1 / 3 / 1 Nemesis / 1 / 3 / 1 Nemesis**:

- **Act I (waves 1-3)** — build your combat profile, then the first Nemesis
- **Act II (waves 4-6)** — stronger counters, one three-Boss wave, second Nemesis
- **Act III (waves 7-9)** — final counters, one three-Boss wave, the end-of-run Nemesis on wave 9

Intermissions last 8 seconds, 20 seconds after waves 3 and 6. The wave plan is fixed at run start.

## Three Counter Axes

<div class="brs-figure">

![Fate Echo 9-wave counter axes and Resolve reward cycle](/images/diagrams/mode_g_counter_en.webp)
*Fate Echo 9-wave counter axes and Resolve reward cycle*

</div>


- **Distance Echo (waves 2, 5, 8)** — reads the final hit of waves 1, 4 and 7: finish within 13 m and next wave you must fight at least 18 m away; finish beyond 13 m and you must fight within 8 m. Damage from the required range must be at least 35% of your scored direct damage and 20% of the primary Bosses' combined starting health; meet both and clear the wave (the final hit need not be at that range).
- **Ammo Mark (waves 3, 6, 9)** — fire at least 5 valid shots during combat on waves 2, 5 and 8 (misses count; intermission and spawning don't); the next ban picks a high-threat ammo type not yet named this run. Once announced, firing it during intermission, spawning or combat is a violation, even a miss. Avoid it and finish with direct gun or melee damage for Resolve. Too few samples or no new ammo means no ammo Resolve that wave.
- **Attribute Lock (waves 4, 7)** — the previous Nemesis wave's dominant direct-damage family (gun or melee) drops to ×0.75; a tie or no credible damage means no lock. The other family must deal at least 35% of scored direct damage and 20% of combined starting health and land the final hit.

The HUD shows act, wave, the counter target, threshold progress, Resolve and your contract; intermission previews the next counter and a banner confirms it when the wave starts.

## Final Execution

Only on **multi-Boss waves (2, 5 and 8)**: when one Boss is left, the **Final Execution** begins:

- 12-second countdown
- A scoreable direct gun or melee kill in time grants 1 Resolve
- Environmental, Buff or unclassified final blows still clear the wave, without Resolve
- If time runs out, the survivor gets a revenge boost: healing, movement speed and gun/melee damage

At most 3 executions per run. Lower several Bosses first, then finish them one by one and save your burst for the last.

## Nemesis

The Nemesis appears on waves 3, 6 and 9 and escalates each time (the HUD shows Rank 1, Rank 2 and Rank 3, R1 to R3 below):

- **R1** — increased health
- **R2** — increased health and movement speed
- **R3** — further health, movement speed and gun/melee damage

On defeat, the Boss responsible may become your next Nemesis; a successful rematch advances the Nemesis record and revenge progress. If the persistent record is unavailable, a substitute is used without overwriting it.

## Fate Contracts

The confirmation page offers two of eight contracts; pick one. Four families:

- **Adaptation** — break the distance, ammo and attribute axes
- **Execution** — land Final Executions
- **Tempo** — chain breaks or keep Resolve steady across all acts
- **Style** — targets built around distance echoes, ammo bans and attribute locks

Contracts are honor objectives: no change to Boss strength, stats or reward counts. Clearing with the objective done advances your contract streak ("seals" in the UI, not items). Your last pick is excluded from the next pair once. Defeat, abandoning, or clearing without the contract breaks the streak; existing records stay.

- **Triad Breaker**: break each axis once; bring both gun and melee options.
- **Last Executioner**: complete two Final Executions and directly finish an R3 Nemesis.
- **Counterflow Chain**: break three consecutive axis objectives; a miss breaks the chain.
- **Unbroken Acts**: at least 2 Resolve per act; Act I offers distance, ammo and execution chances.
- **Edge Walker**: finish waves 1/4/7 with scored direct hits to trigger three distance echoes; breaking them all isn't required.
- **Arsenal Discipline**: trigger two ammo bans and one attribute lock.
- **Final Minute**: execute in time on all three multi-Boss waves.
- **Nemesis Denied**: produce an ammo ban on all three Nemesis waves; bring at least three ammo types, fire at least 5 valid shots each learning wave, always with ammo not yet named.

## Resolve and Rewards

Resolve caps at 11, from axis breaks and Final Executions:

- **0-2** — Wave-9 victory reward: 6 items
- **3-5** — Wave-9 victory reward: 7 items
- **6-8** — Wave-9 victory reward: 8 items
- **9** — Wave-9 victory reward: 9 items
- **10-11** — Wave-9 victory reward: 10 items

Rewards come only after a wave-9 victory, drawn from the Boss loot pool at **Q5-Q8** by price band. The plan is frozen before combat; if resources are missing, entry is cancelled and items refunded. The Relic is returned first, then rewards one by one; a full backpack sends them to storage, and the Relic drops at your feet if both fail.

## Arena Services

- **Awen** — storage and loot cleanup
- **Dingdang** — reforge and shop
- **Yu Zhi** — healing

## Win / Lose

- **Win** — defeat the final Nemesis on wave 9
- **Lose** — death, voluntary abort, scene interruption or a runtime integrity failure

Defeat grants no normal reward, but eligible Nemesis and profile records remain.

## Can't finish? You can abandon the run

Press **K** in-run (default; rebindable in the Mod settings) for the abandon page.

- Two buttons: **Keep Fighting** and **Abandon Run**.
- The page spells out the price: **this run's progress is voided, the ticket and relic you spent are not refunded, and your contract win streak resets.**
- Your existing Nemesis stays; no death record, no new Nemesis.

Grinding to death against a counter you can't break isn't worth it; quitting early saves ten minutes.

::: warning
Abandoning does **not** refund the ticket or the Fate Echo Relic (20,000 at the vending machine), so it's not a quick "reroll".
:::

## Practical Advice

- Bring a second plan: guns, melee and different ammo can all be the next answer
- After waves 1, 4 and 7, watch the distance read and prepare the opposite range
- Fire at least 5 valid shots on waves 2, 5 and 8, switching to ammo not yet named; different grades of one caliber count as different types
- When an ammo mark is published, read the HUD before swapping ammo, weapons or going melee
- The Final Execution is optional; secure the wave first
- Bring a backup answer for the Nemesis in rematches; R3 is much stronger than its first appearance

::: tip
No build always works here. Keep a second and third way to fight ready.
:::
