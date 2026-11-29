# Zombie Mode

## How It Plays

Roguelite survival: enter a map with nothing while the zombies keep coming. Pick an upgrade after each wave; you grow stronger, so do they. Extract to convert Purification Points into cash; die and you lose everything.

## Entry Requirements

1. Buy a **Zombie Tide Invitation** from the base merchant (1 consumed on entry)
2. Use the invitation to open the map selection screen
3. Optionally **invest cash**: 100 cash = 1 starting Purification Point (rounded down); 0 is fine
4. On entering the map, everything you carry goes to storage (naked entry)
5. Choose your starter loadout to begin

> The invitation is not refunded on death. A loading error refunds both the invitation and the cash.

## How it connects to the other systems

The mode is self-contained and most Mod systems do not apply. Two exceptions:

- **Duck King Campaign chapter 5, "The Match Nobody Takes", sends you here** - hold to wave 5 and extract once for a 100,000 payout (the only chapter that enters Zombie Mode).
- **All five Zombie Bosses appear in the Duckov Codex** - Titan, Hunter, Splitter, Shielder and Corruptor each get a square, tracking total kills, first-seen date and fastest kill.

**What does not apply here**: mutators (the mode has its own in-run upgrades), random events, affix forging (the temporary goblin doesn't offer it), and relic soul/egg drops (Relic Nest hatchlings still come along).

## Starter Loadout Choice

Pick one on entering:

- **Melee** — Random melee weapon ×1 (quality ≤5) + healing items (with guaranteed recovery items) + food ×3 + drinks ×2
- **Gunner** — Random firearm ×1 + one stack of matching ammo (limited by stack cap; small-stack or non-stacking heavy ammo gets at least 4 rounds) + medical ×3 + food ×2 + drinks ×1

Both also get body armor, helmet and headset, one each (quality ≤5). The choice does not restrict weapons later; it only shapes starting supplies, early guaranteed upgrades and starter-gear rerolls.

## Core Loop

Preparation, combat wave, settlement, reward selection, then preparation again. Every 5th wave is a **Boss Wave**; the rest are normal waves.

## Preparation Phase

- The reward screen shows the current **Rest Time**; **Edit** opens a 15-second-step slider from **15 to 300 seconds (5 minutes)**, **Apply** saves
- Each run starts at **45 seconds**; once changed, the value carries to every later wave, including the post-Boss extraction preparation
- A **Safe Zone** spawns at your feet (radius 8m, green circle)
- Inside the Safe Zone:
  - Normal zombies inside are removed on deployment; Bosses are moved outside the boundary
  - New zombies entering are continuously pushed out
  - Zombies won't aggro you (threat suppression)
  - Directly damaging a zombie from inside cancels the whole zone, including its circle, map marker and bound terminal
- Portable Safe-Zone Device: **used in combat** it moves the zone to you, and the normal merchant zone returns after the wave; **used during preparation** it adds a merchant-less zone alongside the normal one until the next wave starts, when both are cleared
- Damaging a zombie inside either zone cancels both
- The zone flashes in the last 5 seconds
- A **Supply Terminal** (merchant NPC) spawns inside the zone
- The **Zombie Tide Beacon** skips the countdown and starts the next wave (3-second channel)
- Spawning continues: 12-48 low-tide zombies stay outside the zone, at most one added every 1.65 seconds

## Extraction Opportunity

After each Boss Wave, preparation includes an **extraction opportunity**:
- A prompt offers "Extract Now" or "Keep Fighting"
- Extracting takes **15 seconds** standing in the extraction zone
- Leaving the zone cancels it and starts the next wave
- Success: Purification Points convert 1:1 to cash, back to base

## Combat Waves

### Normal Waves (non-multiples of 5)

Five-wave cycles: Low Tide → Rising Tide → High Tide → Peak Tide → Boss Tide. Format: field pressure / kill target / refill interval / non-Boss move speed:

- **Wave 1** (Low Tide): 24 / 18 / 1.00s / 72%
- **Wave 2** (Rising Tide): 36 / 24 / 0.86s / 76%
- **Wave 3** (High Tide): 51 / 30 / 0.72s / 79%
- **Wave 4** (Peak Tide): 69 / 38 / 0.58s / 83%
- **Wave 5** (Boss Tide): 24 support zombies / defeat the Boss / 1.00s / 86% (support only)

- Each new cycle adds +18 to normal-wave baseline pressure and +18 to the kill target, with slightly faster refills
- Non-Boss move speed rises 3.5% per wave, capped at the original 100%
- **150** is a hard safety cap for normal zombies, not a refill target
- Pressure drops automatically near the kill target, leaving room to finish

### Boss Waves (wave 5, 10, 15...)

- No kill target; defeat every Boss in the wave
- Boss count grows by cycle: waves 5/10/15/20/25 have **1/2/3/4/5 Bosses**, then +1 per Boss wave with no cap; independent of map size and spawn points
- A Boss that fails to spawn retries elsewhere, up to 4 attempts; only then is it dropped from the wave
- Bosses gain no move speed by cycle; difficulty comes from HP, damage and support pressure

Format: Boss count / per-Boss HP / per-Boss damage / support pressure / per-Boss purification / rewards:

- **Wave 5** — 1 / 100% / 100% / 24 / 100% / one full-pool 4-choice pick
- **Wave 10** — 2 / 130% / 112% / 33 / 125% / one combat 4-choice pick + one full-pool 4-choice pick
- **Wave 15** — 3 / 160% / 124% / 42 / 150% / one combat 4-choice pick + one full-pool 4-choice pick
- **Wave 20** — 4 / 190% / 136% / 51 / 175% / one combat 4-choice pick + one full-pool 4-choice pick
- **Wave 25** — 5 / 220% / 148% / 60 / 200% / one combat 4-choice pick + one full-pool 4-choice pick

- Caps: Boss HP 250%, damage 180%, support pressure 60, purification gain 300%
- The bonus combat pick only offers attributes, projectiles, triggers and run mutators
- Every Boss drops its own purification stars and lootbox, so more Bosses means more total reward, no cap; kill purification and the reward-screen purification choice both use the purification multiplier
- Each Boss lootbox gains one item per cycle (6-9 at first, capped at 10-13); max quality rises toward Q8, min quality every two cycles

### Ambient Pressure

- Preparation keeps 35% of the next wave's pressure (12-48 zombies, at most one every 1.65 seconds)
- Combat refills toward current pressure in batches, preferring reachable NavMesh spots near you, with a fallback of at least 12m
- Spawn distance: 22m for waves 1-2, 20m for waves 3-5, 18m afterward
- Spawn points with no walkable path to you (islands, other levels) are discarded
- A normal zombie more than 60m away for 8 seconds is recovered near you
- Zombies track you from up to 500m

## Enemy Types

### Normal Zombies

The rank-and-file. Drop **1** purification star (3-8 points).

### Special Zombies

Unique abilities; drop **3** purification stars (30–60 points total). Multipliers are final values at spawn, before pollution; every Special starts from HP ×1.40, damage ×1.20 and speed ×1.10.

- **Sprinter Zombie** — HP ×1.40 / damage ×1.20 / speed ×1.32; yellow `#FFD91F`, size ×1.35; dash distance 12m, 0.5s startup, 8s cooldown.
- **Exploder Zombie** (mod blast) — HP ×1.30 / damage ×1.20 / speed ×1.10; red-orange `#FF4D14`, size ×1.60; detonates when you enter 2.5m: 1s delay, 4m radius, 80 damage, 9s skill cycle; self-destructs after triggering, and dying first still blasts only once.
- **Exploder Zombie** (vanilla blast) — HP ×1.30 / damage ×1.20 / speed ×1.10; red-orange `#FF4D14`, size ×1.60; uses the base game zombie's own self-destruct skill; range and damage are the base game's.
- **Plague Zombie** — HP ×1.50 / damage ×1.20 / speed ×0.95; green `#2EFF59`, size ×1.80; every 12s casts a poison cloud: 0.9s telegraph, 4m radius, 3s duration, 8 DPS (stays at the cast point), plus a plague aura.
- **Summoner Zombie** — HP ×1.50 / damage ×1.20 / speed ×0.95; purple `#BF4DFF`, size ×2.00; every 15s summons 2 normal zombies scaled to ×0.60.
- **Harasser Zombie** — HP ×1.30 / damage ×1.20 / speed ×1.10; cyan `#26F2FF`, size ×1.45; every 4s fires a visible-trail projectile (speed 10, damage 25, flight lifetime 3.5s); only an actual hit deals damage and creates a 3.5m slow zone; reaching the old target point or expiring counts as a dodge.

> Both exploders show in-game as "Exploder Zombie". Neither appears in waves 1-5; the full special pool opens from wave 6.
> Poison clouds from Plague Zombies, the Plague affix and the Toxic Aura apply Poison with every damage tick.

### Elite Zombies

Carry 1–3 affixes; drop **5** purification stars (80–150 points total). Normal elites use HP ×2.50 / damage ×1.50 / speed ×1.10; at pollution **≥15**, enhanced elites use HP ×3.20 / damage ×1.70 / speed ×1.30.

Pollution then applies: HP ×`(1 + pollution × 0.05)`, damage ×`(1 + pollution × 0.04)`; speed has no pollution multiplier. Affix multipliers stack multiplicatively.

**Affix encyclopedia** (effect; target color and priority; size bonus; unlock tier):

- **Swift** — Additional speed ×1.30; yellow `#FFD91F` (5); none; 0
- **Frenzied** — Additional damage ×1.15 and speed ×1.10; yellow `#FFD91F` (5); none; 0
- **Tough** — Additional HP ×1.40; default orange `#FFA61F` (6); +0.20; 0
- **Stalwart** — Additional HP ×1.15; non-melee damage from the main player is reduced to 10% (90% reduction); default orange `#FFA61F` (6); +0.20; 1
- **Regenerating** — restores 2.5% of max HP per second, minimum 1 HP; green `#2EFF59` (2); none; 1
- **Burst** — death explosion, 4m radius, 40 damage; red-orange `#FF4D14` (4); none; 1
- **Plague** — every 12s a fixed-position poison cloud: 0.9s telegraph, 5.5m radius, 3s duration, 26 total damage (about 8.67 DPS); green `#2EFF59` (2); none; 1
- **Commander** — an 8m aura refreshes every 0.5s; nearby zombies gain +20% walk/run speed and +15% melee/gun damage; purple `#BF4DFF` (1); none; 3
- **Toxic Aura** — every 12s a caster-following toxic zone: 0.9s telegraph, 5.5m radius, 3s duration, 26 total damage (about 8.67 DPS); green `#2EFF59` (2); none; 3
- **Splitting** — on death spawns 2 normal small zombies at ×0.60 size; purple `#BF4DFF` (1); none; 3
- **Shielded** — Additional HP ×1.25; every 12s gains a shield equal to 25% of max HP for 5s; cyan `#26F2FF` (3); +0.20; 3
- **Adaptive** — after 5 consecutive melee or 5 consecutive non-melee hits from the main player, damage of that category is reduced by 60% for 8s; switching resets the other counter; cyan `#26F2FF` (3); none; 5

**Affix count by pollution**:
- Pollution < 5: 1 affix
- Pollution 5–14: 1 (65%) or 2 (35%)
- Pollution 15–24: 2 affixes
- Pollution ≥ 25: 2–3 affixes

**Forbidden combinations**:
- Stalwart + Shielded + Regenerating never together
- Below pollution 15: no Stalwart + Swift
- Below pollution 15: no ToxicAura + Plague + Swift

**Color and scale rules**:
- Multi-affix color priority: purple (Commander/Splitting) > green (Plague/ToxicAura/Regenerating) > cyan (Shielded/Adaptive) > red-orange (Burst) > yellow (Swift/Frenzied) > default orange (Tough/Stalwart or no match). The actual color is blended toward the zombie's original palette.
- Size by affix count: 1 = ×1.65, 2 = ×1.95, 3 = ×2.25; Tough, Stalwart or Shielded adds +0.20; hard cap ×3.00 (current three-affix high-threat maximum ×2.45).
- Only the appearance grows. Attack range, collision and pathing are unaffected. If recolor and resize fail, a persistent marker appears at its feet.
- All Bosses, including Titan, skip this appearance system.

### Spawn Probability

Waves 1-5 use fixed odds (no pollution):

- **Wave 1** — Elite 0%; Special 0%
- **Wave 2** — Elite 0%; Special 3%
- **Wave 3** — Elite 0%; Special 5%
- **Waves 4–5** — Elite 1%; Special 8%

From wave 6, weights: Normal fixed at 100, Elite "pollution base + 3 × (wave - 5)", Special "pollution base + 5 × (wave - 5)"; normalized, so the combined share keeps approaching 100%.

Examples at pollution 0 (higher pollution raises them further):

- **Wave 6** — Elite 3.5%; Special 8.8%; total 12.3%
- **Wave 10** — Elite 11.0%; Special 20.5%; total 31.5%
- **Wave 20** — Elite 20.4%; Special 35.4%; total 55.8%
- **Wave 50** — Elite 29.2%; Special 49.4%; total 78.5%
- **Wave 100** — Elite 33.0%; Special 55.4%; total 88.5%

## Boss System

<div class="brs-gallery">

![Titan](/images/codex/zombie-boss-titan.webp)
*Titan*

![Hunter](/images/codex/zombie-boss-hunter.webp)
*Hunter*

![Splitter](/images/codex/zombie-boss-splitter.webp)
*Splitter*

![Shielder](/images/codex/zombie-boss-shielder.webp)
*Shielder*

![Corruptor](/images/codex/zombie-boss-corruptor.webp)
*Corruptor*

</div>


5 Boss types; each drops **8** purification stars (300–700 points total). Format: HP / damage / scale / speed multipliers:

- **Titan** — ×35 / ×1.8 / ×1.8 / ×0.7; slow but extremely tanky, shockwave + damage reduction
- **Hunter** — ×18 / ×1.4 / ×1.2 / ×1.6; fast dash, low-HP frenzy
- **Splitter** — ×25 / ×1.1 / ×1.5 / ×0.95; summons minions, HP-threshold splits
- **Shielder** — ×28 / ×1.3 / ×1.3 / ×0.9; self shield + group shield aura
- **Corruptor** — ×26 / ×1.2 / ×1.4 / ×1.0; ground corruption zones + poison trail

### Appearance and Codex

- **Titan**: heavy dark shoulder armor, three-pronged crown; double-ring ground sigil that spins faster while fortified.
- **Hunter**: crimson twin back blades, forward claws; two-chevron ground sigil; dashes leave a red afterimage.
- **Splitter**: purple crystal spine fan; ground sigil is a ring of five cells.
- **Shielder**: three cyan shield plates; two nested hexagon ground sigil that brightens while shielded.
- **Corruptor**: toxic-green branching antlers; warped dripping ring sigil.

Ground sigils draw beneath warning circles, so they never hide a danger zone. All five use official nameplates. Your own kills count as separate Emperor Codex entries; small zombies, companions and environmental kills do not; progress saves after returning to base.

### Boss Abilities

With several Bosses on the field, damaging openers (shockwave, dash, corruption zone) are spaced at least 0.9s apart; shields and summons are not.

**Titan**:
- **Shockwave**: 6m radius, 60 damage, 12s cooldown, 1s startup
- **Fortify**: 40% damage reduction, 4s duration, 20s cooldown

**Hunter**:
- **Dash**: 0.45s startup warning, then dashes toward your locked position up to 15m; 40 damage within 3.5m of where it lands, 5s cooldown
- **Frenzy**: below 30% HP, +50% attack speed, +30% move speed, larger size; lasts until it dies

**Splitter**:
- **Summon**: 4 smaller zombies (0.7× scale), 15s cooldown
- **HP Split**: at 50% and 25% HP, splits off 2 small zombies (0.5× scale)
- **Death Burst**: 4m radius, 45 damage, plus 2 small zombies

**Shielder**:
- **Self Shield**: 35% max HP shield, 8s duration, 25s cooldown
- **Group Shield**: zombies within 8m get a 35% max HP shield, 6s duration, 35s cooldown
- **Damage Reduction Aura**: 15% damage reduction for zombies within 6m (passive)

**Corruptor**:
- **Corruption Zone**: toxic circle at your feet (4m radius, 8s duration, 6 DPS, 20% slow), 12s cooldown
- **Poison Trail**: toxic path while moving (1.2m wide, 5s duration, 4 DPS)
- **Death Cloud**: 5m radius, 6s duration, 5 DPS

### Boss Stuck Handling

A Boss that makes no progress for 12 seconds is teleported near you, even while you keep hitting it.

## Purification Points

The mode's currency:
- **Buy supplies**: every terminal item costs Purification Points
- **Cash out on extraction**: 1 point = 1 cash

### Sources

- Kills drop **Purification Stars** (auto-magnetize within 30m)
- Ordinary loose drops (including elites' ordinary drops) are cleared when the next wave starts; you can still grab them during rewards and rest; Boss lootboxes stay until collected or the run ends
- Cash invested at entry (100 cash = 1 point)
- The "Purification Points" reward option

### Star Drops

- **Normal** — 1 star; 3–8
- **Special** — 3 stars; 30–60 total
- **Elite** — 5 stars; 80–150 total
- **Boss** — 8 stars; 300–700 total

> High pollution bonus: +10% points per 10 pollution, up to +50%.

## Pollution System

Pollution is the difficulty ramp.

### Sources

- +1 per Boss Wave cleared
- Some Pact reward options add pollution (e.g. "Pollution +1/+2, Purification -80/-150")

### Effects

- **Enemy HP**: +5% per point
- **Enemy Damage**: +4% per point
- **Increased elite/special spawn rates** (see the probability table)
- **More elite affixes**
- **Higher-tier affixes unlock**
- **Price inflation**: at pollution 5/10/15/20/25, prices ×1.1/1.2/1.3/1.4/1.5

## Reward Selection

After each wave:
- Normal waves: **3** options
- Wave 5 Boss: **pick 1 of 4**
- From the Wave 10 Boss on: **1 of 4** combat upgrades, then **1 of 4** from the full pool, two rewards total
- Waves 1–2 always offer one offense upgrade matching your loadout and one medical, armor or healing option
- The panel's bottom row shows "Rest Time + Edit"; Edit opens 15–300 second choices that carry into later waves

**Refresh**:
- **3 free refreshes** per node
- Then paid, escalating: 100 → 200 → 350 → 550 → 800 points

### Reward Categories

- **Attribute** — permanent HP/speed/melee damage/ranged damage/reload speed/damage reduction
- **Equipment** — random weapons/ammo/medical/armor/high-quality items/one-use Portable Safe-Zone Device
- **Economy** — Purification Points/paid-refresh discounts/healing/low-quality junk recycling (weapons, ammo, medical, food, keys, special items and containers with attachments or contents are protected)
- **NPC** — temporarily summon merchant/nurse/goblin/courier
- **Fortification** — defensive structure supply packs
- **Pact** — high-risk high-reward trades (may add pollution)
- **Insurance** — keep some items on death
- **Event** — high-value airdrop/elite squad
- **Projectile** — penetration/burn/cold/poison/armor break/trident/shotgun spray/stasis/ricochet/fork/return/helix/trail
- **Trigger** — lifesteal/crit burst/purification siphon/second wind/doom pulse
- **Mutator** — crit focus/bullet time/guardian shield/quick reload/dash boost
- **Battlefield** — ammo rain/purge aura/curse trap/black hole/gravity drag

## Supply Terminal (Merchant NPC)

Spawns in the safe zone each preparation phase; everything costs Purification Points. It shows balance, stock and price, and flags what you cannot afford.

### Normal Wave Stock

- **Firearm** — stock 1; 500
- **Melee Weapon** — stock 1; 300
- **Accessory** — stock 1; 260
- **Ammo** — 120 purchases; 100 each, 200 rounds
- **Helmet** — stock 1; 350
- **Armor** — stock 1; 400
- **Backpack** — stock 1; 260
- **Totem** — stock 1; 500
- **Mask** — stock 1; 180
- **Medical** — stock 3; 80
- **Food** — stock 4; 30
- **Drinks** — stock 4; 30
- **Bait** — stock 3; 45

### Boss Node Stock

Quality rises to 3–6 with higher prices; drinks have 3 in stock at base price 50.

### Nurse Services

- **Heal 50% HP** — 120; 5 uses
- **Full Heal** — 300; 2 uses
- **Detox** — 80; 4 uses
- **Stop Bleeding** — 60; 4 uses
- **First Aid (revive insurance)** — 500; 1 use

## Fortification System

Fortification packs (from rewards) place:
- **Foldable Cover** — cover
- **Reinforced Roadblock** — blocks zombies
- **Barbed Wire** — slows and damages zombies
- **Emergency Repair Spray** — repairs damaged fortifications

Normal wave packs have 1 of each; Boss node packs 2 of each.

## Failure & Death

- Death ends the run, back to base
- All Purification Points are lost
- Invitation is not refunded
- Insurance rewards can keep some items

## Successful Extraction

- Choose to extract during the extraction opportunity and stand in the zone for 15 seconds
- Purification Points convert 1:1 to cash
- Return to base with everything you gained

## Tips

- **Investing cash** pays off: you can buy gear after wave 1
- **Melee loadout** has more healing for close fights; **Gunner loadout** has ammo for kiting
- Waves 1-5 are buildup: rest and shop in the safe zone
- Weigh extraction after every Boss Wave: harder later, but more points
- High-pollution elites are nasty (3 affixes + enhanced multipliers)
- Shielder's group shield makes everything tanky; kill it first
- Hunter stays frenzied from 30% HP until death; keep HP for its dash and burst its last stretch
- Don't fight Splitter in tight spaces; the small zombies block you
- Use the Zombie Tide Beacon to skip preparation when well-equipped
- Projectile mods stack (most cap at 3); Penetration + Burn works with almost anything
- Lifesteal trigger is the best sustain; grab it early
