# Standard BossRush

<div class="brs-figure">

![DEMO Ultimate Challenge arena](/images/scenes/map-preview-demo.webp)
*DEMO Ultimate Challenge arena*

</div>


## How It Plays

Buy a ticket, pick a map, fight Bosses in the arena, grab the loot and evacuate.

## Entry

- **BossRush Ticket** (from the base merchant)

## War Writ: Set Your Own Terms

In the arena, pick **War Writ** at the signpost: one option in each of the three rows on the left; the notice on the right lists the rules and rewards. **Swear** starts, **Wait** puts it away. It reopens on your last picks.

**Lineup**

- **A Snap (Easy)** — 1 Boss per wave, one on one
- **Getting Interesting (Normal)** — 3 Bosses per wave
- **Infinite Hell** — unlimited waves, Bosses keep scaling, until you die. See Infinite Hell mode

**Challenge** (arena only, stacked on top of the global multiplier in settings)

Each challenge is a stack of rules, each step adding more. Four kinds: **Foes** (enemies stronger), **Self** (you weaker; graces on Relaxed), **Field** (arena and pacing) and **Omen** (same for everyone).

- **Relaxed** — 3 graces
  - Holding Back: Boss HP ×0.6, damage ×0.7
  - Field Medic: healing +50%
  - At Ease: rest between waves ×1.5
  - Clear crate holds half as many items (at least 1), Hell cash ×0.5
- **Standard** — no extra rules
- On Relaxed and Standard the sky changes every 3-4 waves (clear, rain, snow, dusk, night), visuals only
- **Hard** — 6 rules
  - Whetted Blades: Boss HP ×1.3, damage ×1.15, 15% quicker to act
  - Fell Aspect: each Boss bears 1 affix, the headliner 2
  - Hex: a light curse each wave, swapped the next
  - Forced March: rest between waves halved, no extra rest every 5 waves
  - Fickle Skies (Omen): the weather turns every 4-5 waves
  - Calamity (Omen): a calamity every 30-45s that hurts both sides
  - Clear crate items start at tier 6, Bosses with affixes drop 1 extra item, Hell cash ×1.25
- **Nightmare** — 10 rules
  - Killing Intent: Boss HP ×2.5, damage ×1.75, 50% quicker to act
  - Dread Aspect: each Boss bears 3 affixes; the headliner bears 4
  - Blinded: narrower sight, Boss health bars show only a few segments, no Boss beacons on the map
  - Cut Supply: using items takes twice as long, items get sealed for 8s now and then, Bosses drop half the ammo
  - Blood Debt: heal only by killing, healing items can't be used (not wasted); each Boss hit cuts max HP by 3% (repeat hits from one Boss within 0.6s count once; up to 30%), restored when the wave ends
  - Dire Hex: a heavy curse each wave, swapped the next
  - Forced March, as on Hard
  - City Ablaze: 30s into each wave a fire wall closes in; outside it you lose 4% HP per second
  - Upheaval (Omen): the weather turns every 2-3 waves
  - Chained Calamities (Omen): a calamity every 15-25s, a 1-in-4 chance of two at once
  - Clear crate items ×1.5 starting at tier 6, Bosses with affixes drop 2 extra items, Hell cash ×2; every Boss gets an ink banner on entry
- Omens, calamities, affixes, curses and the fire wall are under "Rule Details" below
- War Writ runs roll no random mutators; the challenge is the only difficulty. Field Medic borrows that mutator's effect but isn't in the mutator list
- Each Boss's own drop crates are the same on every challenge, so Relaxed doesn't cost you loot

**Raise** (the row of seals under the challenge cards; Standard and Hard only)

Raise step by step: each level adds one rule from the next challenge up (ordered mild to harsh) and you carry every level below it. Click a level to raise to it; **None** on the far left resets.

- Standard has 5 levels: I Fickle Skies → II Hex → III Forced March → IV Calamity → V Fell Aspect. Fully raised it plays like Hard, but without Whetted Blades' Boss HP and damage
- Hard has 8 levels: I Upheaval → II Blinded → III Cut Supply → IV Chained Calamities → V Dire Hex → VI City Ablaze → VII Blood Debt → VIII Dread Aspect. These replace Hard's milder rule of the same kind (Fickle Skies, Hex, Calamity, Fell Aspect); fully raised it plays like Nightmare with Hard's Boss multipliers
- Each level adds 5% to clear crate items and Hell cash (items round up); Hard fully raised is ×1.4, just under Nightmare's ×1.5
- Relaxed and Nightmare can't be raised
- Each challenge remembers your last level; the highest level you've cleared is marked **Best** above its seal (Infinite Hell doesn't count)
- The level shows on the sworn seal, the in-run challenge badge and the clear banner (e.g. "Raise V")

**March** (fixed to the end on Infinite Hell)

- **Short March** — 12 waves, ending on a strong headliner Boss
- **Long March** — 24 waves, also ending on a headliner
- **Full Campaign** — every enabled Boss
- Short and Long March clear crates hold base items × √(waves ÷ enabled Bosses), rounded up, then adjusted by challenge and raise. Dying or leaving mid-run pays nothing

## Rule Details

On Hard and Nightmare the omens, calamities, affixes and curses are rolled during the run; in the run only their names show in the right-hand corner.

**Omens** (the name appears at the top of the screen when the weather turns)

- Blizzard: everyone moves 15% slower, Frost more often
- Thunderstorm: Lightning more often; Lightning hits Bosses twice as hard, so lure them under it
- Blood Moon: Bosses move 25% faster and hit 20% harder; each wave Boss that falls under it drops 1 extra item (copies, guards and shades don't)
- Endless Night: view distance ×0.45, view angle ×0.55, close-range awareness ×0.6; enemies also see poorly, reacting 50% slower and firing 35% less often until the sky clears
- Downpour: view distance ×0.75; Miasma and Molten Rift last half as long
- Stacked "can't see far" effects always leave at least 30% of your sight

**Calamities** (hurt both sides: you take the full share of max HP, Bosses 30%; mostly around you, sometimes around a Boss; the rings and gold lines on the ground are the real areas)

- Meteor Rain: 6-10 marks light up in turn, meteors hit 1.5s later, 16% HP each (fire)
- Lightning: three bolts at your feet in turn, each with a silver ring 1s ahead, 20% HP each (electric)
- Miasma: 2-3 clouds for 20s, 3.5% HP per second inside (poison)
- Molten Rift: a crack glows, erupts and stays 15s, 9% HP per second on contact (fire)
- Ink Tide: a wall of ink sweeps the arena with two gold lines marking the gap; getting caught costs 14% HP and knocks you back; you can roll through
- Gale: 10s of side gusts, wind rises first, then pushes both sides
- Vortex: pulls toward the center, harder the closer, 8% HP per second at the core
- Frost: one or two ice patches for 14s, 40% slower on them, both sides
- Fogmire: thick fog for 16s; inside you can't see far, and enemies in it (or all enemies, while you're in it) can't see you beyond 3m

**Affixes** (four kinds, two each, written before the Boss's name as in "Splitting · Frenzied"; the Boss glows in the kind's color)

- Clone kind (silver)
  - Splitting: on death splits into two smaller copies with 35% HP each
  - Twinned: arrives as a pair, the second with 60% HP; if you don't drop both within 10s, the first to fall is raised with half HP, at most twice per pair
- Guard kind (old gold)
  - Escorted: 3 guards; until they're cleared the Boss takes 80% less damage
  - Summoner: 2 shades every 20s, at most 6 on the field; guards and shades together capped at 12 arena-wide
- Motion kind (ink violet)
  - Blinking: every 7-11s a puff of smoke, half a second later it's behind you
  - Frenzied: below half HP ×1.3 size, 40% faster, 25% harder hits
- Death kind (cinnabar)
  - Haunting: after death its ghost chases you for 15s, 12% HP per second on contact; roll through it
  - Volatile: 3s after death it blows up, 6m radius, 35% HP (fire); roll out of it
- Copies, twins, guards and shades are smaller versions of that Boss; guards and shades have 12% HP and half damage and scatter when their master falls
- With Splitting or Twinned the wave ends only when every body is down; a body stuck out of reach dissolves after two and a half minutes
- A regular Boss's affixes each come from a different kind. Content Bosses with story phases (Dragon Descendant, Champion's Shadow and the like) only get Motion and Death: 3 affixes means one of each plus one more, the headliner gets all four
- Affixed Bosses drop extra loot from their own pool: 1-2 affixes give 1 item, 3-4 give 2. Copies, guards and shades drop nothing; the clear crate doesn't change

**Curses** (one per wave; light on Hard, heavy on Nightmare, heavy values in brackets)

- Butterfingers: reload speed -25% (-45%)
- Leaden: stamina recovery -40% (-65%)
- Jitters: scatter +50% (+100%)
- Flinch: after being hit, -25% move speed for 1.2s (-40% for 1.8s)
- Nearsighted: view distance ×0.75 (×0.6)
- Echo: where you're hit a violet seal goes off again 1.25s later (1s), 5% HP (8%) within 2m; roll out to dodge, at most 3 at once
- Festering: after being hit, 1% HP per second (1.5%) for 4s, renewed by every hit; one roll stops it
- Exposed: all damage taken +15% (+25%), calamities and the fire wall included

**City Ablaze** (Nightmare)

- Each wave a ring of fire rises around the arena: centered between the map's Boss spawn points, radius the farthest spawn point plus 10m, always marked on the M map
- 24s in, a gold line and twelve seals mark (also on the M map) where the wall will stop
- From 30s the wall closes over 14s to 60% of its size, 40% on the headliner wave
- Outside the ring you lose 4% HP per second: fire damage, fire resistance helps, rolling doesn't dodge it; glowing screen edges mean you're outside
- It only burns you, not Bosses; it recedes when the wave ends and returns next wave

## How It Works

1. Swear the writ → first wave spawns
2. Kill all Bosses in the wave
3. Loot crates drop where they die
4. Next wave auto-starts after 15s (or rush it via signpost if enabled in config)
5. On-screen compass shows Boss directions
6. Multi-Boss waves surround you; watch your back

Screen going red, a supply crate falling from the sky, a Boss that isn't part of this wave? Timed random events, which Standard BossRush rolls. See the "Random Events" page.

## Boss Pool

- Every Boss in the game is in the pool
- The initial order tries to push Four Horsemen, Koko Koko, Dragon Descendant and Skyburner Dragon Lord past the first 20 candidates; short pools, too few ordinary Bosses or filtering can let them appear earlier. The Phantom Witch is not excluded
- Use the **Boss Filter** to disable specific Bosses

## Clear Rewards

- After the last wave, the reward crate appears as a ghost crate above you, follows you down, and opens once it lands
- **Easy**: 3 high-quality items
- **Normal**: 10 high-quality items
- These counts are for Standard challenge, no raise, Full Campaign; others scale as described under War Writ

Then an evacuation point opens; interact to return to base.

## Arena Facilities

- **Ammo Shop** — buy ammo
- **Repair Station** — fix durability
- **Trash Can** — clean up loot crates
- **Return to Spawn** — teleport back to the safe zone

## Arena NPCs

- **Awen** (Courier): always present, storage & retrieval
- **Dingdang or Yu Zhi** (random): reforge/shop or healing (married NPCs excluded)

## Related Achievements

- **First Steps** — first clear on any difficulty
- **Easy Peasy / Getting Serious** — clear the respective difficulty
- **Flawless A Snap / Flawless Getting Interesting** — no-damage clears
- **Lightning Run / Speed Demon / Time Assassin** — speedruns
- **Nightmare Cleared** — clear a Full Campaign on Nightmare
- Clear achievements only count on a Full Campaign with Standard or harder

See the full achievement list for details.
