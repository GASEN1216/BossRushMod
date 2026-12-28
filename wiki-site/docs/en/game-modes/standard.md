# Standard BossRush

Buy a ticket, pick a map, fight Bosses in the arena, take the loot and evacuate.

<div class="brs-figure">

![DEMO Ultimate Challenge arena](/images/scenes/map-preview-demo.webp)
*DEMO Ultimate Challenge arena*

</div>


## Entry

- A **BossRush Ticket** (from the base merchant), then pick a map.

## War Writ

- In the arena, pick **War Writ** at the central signpost: one lineup, one challenge, one march, then **Swear** to start.

**Lineup**

- **A Snap (Easy)** — 1 Boss per wave, one on one
- **Getting Interesting (Normal)** — 3 Bosses per wave
- **Infinite Hell** — unlimited waves, Bosses keep scaling, until you die. See Infinite Hell mode

**Challenge**

- Arena only, stacked on top of the global multiplier in settings; War Writ runs roll no random mutators.
- Each Boss's own drop crates are the same on every challenge, so Relaxed doesn't cost you loot.
- **Relaxed** — 3 graces:
  - Boss HP ×0.6, damage ×0.7; healing +50%; rest between waves ×1.5
  - Clear crate holds half as many items (at least 1), Hell cash ×0.5
- **Standard** — no extra rules; on Relaxed and Standard the sky changes every 3-4 waves, visuals only
- **Hard** — 6 rules:
  - Whetted Blades: Boss HP ×1.3, damage ×1.15, 15% quicker to act
  - Fell Aspect: each Boss bears 1 affix, the headliner 2
  - Hex: a light curse each wave, swapped the next
  - Forced March: rest between waves halved, no extra rest every 5 waves
  - Fickle Skies: the weather turns every 4-5 waves
  - Calamity: a calamity every 30-45s that hurts both sides
  - Clear crate items start at tier 6, Bosses with affixes drop 1 extra item, Hell cash ×1.25
- **Nightmare** — 10 rules:
  - Killing Intent: Boss HP ×2.5, damage ×1.75, 50% quicker to act
  - Dread Aspect: each Boss bears 3 affixes; the headliner bears 4
  - Blinded: narrower sight, Boss health bars show only a few segments, no Boss beacons on the map
  - Cut Supply: using items takes twice as long, items get sealed for 8s now and then, Bosses drop half the ammo
  - Blood Debt: heal only by killing; healing items can't be used (not wasted)
  - Blood Debt also cuts max HP by 3% per Boss hit, up to 30%, restored when the wave ends
  - Dire Hex: a heavy curse each wave; Forced March as on Hard
  - City Ablaze: 30s into each wave a fire wall closes in; outside it you lose 4% HP per second
  - Upheaval: the weather turns every 2-3 waves
  - Chained Calamities: a calamity every 15-25s, a 1-in-4 chance of two at once
  - Clear crate items ×1.5 starting at tier 6, Bosses with affixes drop 2 extra items, Hell cash ×2

**Raise**

- Standard and Hard only; each level adds one rule from the next challenge up, and you carry every level below it.
- Standard's 5 levels in order: Fickle Skies, Hex, Forced March, Calamity, Fell Aspect. Fully raised it plays like Hard without Whetted Blades' multipliers.
- Hard's 8 levels in order: Upheaval, Blinded, Cut Supply, Chained Calamities, Dire Hex, City Ablaze, Blood Debt, Dread Aspect.
- Hard's levels replace its milder rule of the same kind; fully raised it plays like Nightmare with Hard's Boss multipliers.
- Each level adds 5% to clear crate items and Hell cash (items round up); Hard fully raised is ×1.4, just under Nightmare's ×1.5.

**March**

- **Short March** 12 waves and **Long March** 24 waves, both ending on a strong headliner; **Full Campaign** runs every enabled Boss.
- Short and Long March clear crates hold base items × √(waves ÷ enabled Bosses), rounded up.
- Infinite Hell is fixed to the end. Dying or leaving mid-run pays nothing.

## Rule Details

On Hard and Nightmare the omens, calamities, affixes and curses are rolled during the run.

**Omens**

- Blizzard: everyone moves 15% slower, Frost more often.
- Thunderstorm: Lightning more often; Lightning hits Bosses twice as hard, so lure them under it.
- Blood Moon: Bosses move 25% faster and hit 20% harder; each wave Boss that falls under it drops 1 extra item.
- Endless Night: view distance ×0.45, view angle ×0.55, close-range awareness ×0.6; enemies react 50% slower and fire 35% less often.
- Downpour: view distance ×0.75; Miasma and Molten Rift last half as long.
- Stacked "can't see far" effects always leave at least 30% of your sight.

**Calamities**

- They hurt both sides: you take the full share of max HP, Bosses 30%; the rings and gold lines on the ground are the real areas.
- Meteor Rain: 6-10 marks light up in turn, meteors hit 1.5s later, 16% HP each (fire).
- Lightning: three bolts at your feet in turn, each with a silver ring 1s ahead, 20% HP each (electric).
- Miasma: 2-3 clouds for 20s, 3.5% HP per second inside (poison).
- Molten Rift: a crack glows, erupts and stays 15s, 9% HP per second on contact (fire).
- Ink Tide: a wall of ink sweeps the arena with gold lines marking the gap; getting caught costs 14% HP and knocks you back; you can roll through.
- Gale: 10s of side gusts that push both sides.
- Vortex: pulls toward the center, harder the closer, 8% HP per second at the core.
- Frost: one or two ice patches for 14s, 40% slower on them, both sides.
- Fogmire: thick fog for 16s; inside you can't see far, and enemies in it (all enemies, while you're in it) can't see you beyond 3m.

**Affixes**

- Written before the Boss's name, as in "Splitting · Frenzied"; a regular Boss's affixes each come from a different kind.
- Clone · Splitting: on death splits into two smaller copies with 35% HP each.
- Clone · Twinned: arrives as a pair, the second with 60% HP; if you don't drop both within 10s, the first to fall rises with half HP, at most twice.
- Guard · Escorted: 3 guards; until they're cleared the Boss takes 80% less damage.
- Guard · Summoner: 2 shades every 20s, at most 6 on the field; guards and shades together capped at 12.
- Motion · Blinking: every 7-11s a puff of smoke, half a second later it's behind you.
- Motion · Frenzied: below half HP ×1.3 size, 40% faster, 25% harder hits.
- Death · Haunting: after death its ghost chases you for 15s, 12% HP per second on contact; roll through it.
- Death · Volatile: 3s after death it blows up, 6m radius, 35% HP (fire); roll out of it.
- Guards and shades have 12% HP and half damage, and scatter when their master falls.
- With Splitting or Twinned the wave ends only when every body is down; a body stuck out of reach dissolves after two and a half minutes.
- Content Bosses with story phases (Dragon Descendant, Champion's Shadow and the like) only get Motion and Death affixes.
- Affixed Bosses drop extra loot: 1-2 affixes give 1 item, 3-4 give 2. Copies, guards and shades drop nothing.

**Curses** (light on Hard, heavy on Nightmare, heavy values in brackets)

- Butterfingers: reload speed -25% (-45%).
- Leaden: stamina recovery -40% (-65%).
- Jitters: scatter +50% (+100%).
- Flinch: after being hit, -25% move speed for 1.2s (-40% for 1.8s).
- Nearsighted: view distance ×0.75 (×0.6).
- Echo: where you're hit goes off again 1.25s later (1s), 5% HP (8%) within 2m; roll out to dodge, at most 3 at once.
- Festering: after being hit, 1% HP per second (1.5%) for 4s, renewed by every hit; one roll stops it.
- Exposed: all damage taken +15% (+25%), calamities and the fire wall included.

**City Ablaze** (Nightmare)

- Each wave a ring of fire rises around the arena, always marked on the M map; it burns only you and recedes when the wave ends.
- 24s in, a gold line and seals on the ground mark where the wall will stop.
- From 30s the wall closes over 14s to 60% of its size, 40% on the headliner wave.
- Outside the ring you lose 4% HP per second: fire damage, fire resistance helps, rolling doesn't dodge it.

## How It Works

- Swear the writ and the first wave spawns; once every Boss in it is down, loot crates drop where they fell.
- The next wave starts after 15s by default; settings can make it manual.
- Multi-Boss waves surround you; watch your back.
- Timed random events can fire here. See the "Random Events" page.

## Boss Pool

- Every Boss in the game is in the pool; use the **Boss Filter** to disable the ones you don't want.
- The opening order tries to push Four Horsemen, Koko Koko, Dragon Descendant and Skyburner Dragon Lord past the first 20; short pools can't guarantee it.

## Clear Rewards

- After the last wave the reward crate drops from above you and opens once it lands.
- **Easy** 3 and **Normal** 10 high-quality items (Standard challenge, no raise, Full Campaign).
- Then an evacuation point opens to return to base.

## Arena Facilities

- **Ammo Shop** for ammo, **Repair Station** for durability, **Trash Can** clears loot crates, **Return to Spawn** teleports you to the safe zone.
- **Awen** (Courier) is always there for storage; **Dingdang or Yu Zhi** shows up at random (married NPCs excluded).

## Related Achievements

- **First Steps** (first clear), **Easy Peasy / Getting Serious**, **Flawless A Snap / Flawless Getting Interesting**, **Nightmare Cleared**.
- Speedruns **Lightning Run / Speed Demon / Time Assassin**; clear achievements only count on a Full Campaign with Standard or harder. See the full achievement list.

## Storm duel

After the Storm Surge, each Envoy and the Stormlord joins the single-boss pool once you have defeated it. Press **Storm duel** in the upper right of the War Writ to cycle through opponents. Select a lineup card to return to an ordinary campaign.

- A duel lasts one wave. The victory chest scales to one wave and there is no full clear, flawless, speedrun or Nightmare clear credit.
- Look for a lit tripod near you when an Envoy arrives. Its wind brake interrupts one regular move. An ultimate resists it and leaves the brake ready. The Stormlord still brings the paper moon.
