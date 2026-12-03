# Zombie Mode

## How It Plays

- Enter with nothing while zombies keep coming; pick an upgrade after each wave, and the enemies scale up too.
- Every 5th wave is a Boss wave; after it you can extract and convert Purification Points 1:1 into cash. Die and you lose it all.

## Entry Requirements

- Buy a **Zombie Tide Invitation** from the base merchant; entry consumes 1, and you use it to pick the map.
- Optionally invest cash: every 100 cash = 1 starting Purification Point; 0 is fine.
- Everything you carry goes to storage on entry (naked entry).

## Other Systems

- **Duck King Campaign chapter 5, "The Match Nobody Takes"**: hold to wave 5 and extract once for 100,000.
- All five Zombie Bosses are in the **Duckov Codex**: total kills, first-seen date, fastest kill; only your own kills count.
- Not active here: mutators, random events, affix forging, relic soul and egg drops. Relic Nest hatchlings still come along.

## Starter Loadout Choice

- **Melee**: random melee weapon ×1 (quality ≤5), medical items (with guaranteed healing), food ×3, drinks ×2.
- **Gunner**: random firearm ×1, one stack of matching ammo, medical ×3, food ×2, drinks ×1.
- Both also get body armor, helmet and headset (quality ≤5); the choice doesn't limit which weapons you use later.

## Core Loop

- Preparation → combat wave → reward pick, repeat; every 5th wave is a **Boss Wave**.

## Preparation Phase

- Rest time defaults to **45 seconds**; **Edit** on the reward screen sets 15-300 seconds, and later waves keep it.
- An 8m **Safe Zone** spawns at your feet with a **Supply Terminal** (merchant) inside.
- Zombies inside don't attack you and get pushed out; on deployment normal zombies are removed and Bosses moved outside.
- Damaging a zombie from inside cancels the zone, terminal included; with two zones, both go.
- **Portable Safe-Zone Device**: in combat it moves the zone to you; during preparation it adds a second zone without a merchant.
- **Zombie Tide Beacon**: 3-second channel, skips the countdown and starts the next wave.
- 12-48 zombies stay outside the zone during preparation, at most one added every 1.65 seconds.

## Extraction Opportunity

- After each Boss Wave, preparation lets you choose to extract or keep fighting.
- Extracting takes **15 seconds** standing in the extraction zone; leaving it cancels and starts the next wave.
- Success: Purification Points convert 1:1 to cash, and you return to base with what you found.

## Combat Waves

### Normal Waves

- Five-wave cycles. Format: field pressure / kill target / refill interval / non-Boss move speed:
- **Wave 1** (Low Tide): 24 / 18 / 1.00s / 72%
- **Wave 2** (Rising Tide): 36 / 24 / 0.86s / 76%
- **Wave 3** (High Tide): 51 / 30 / 0.72s / 79%
- **Wave 4** (Peak Tide): 69 / 38 / 0.58s / 83%
- **Wave 5** (Boss Tide): 24 support zombies / defeat the Boss / 1.00s / 86%
- Each new cycle adds +18 pressure and +18 kill target, with slightly faster refills.
- Non-Boss move speed rises 3.5% per wave, capped at 100%; at most 150 normal zombies at once.

### Boss Waves

- No kill target; defeat every Boss in the wave.
- Boss count: waves 5/10/15/20/25 have **1/2/3/4/5 Bosses**, then +1 per Boss wave with no cap.
- Format: Boss count / per-Boss HP / per-Boss damage / support pressure / per-Boss purification:
- **Wave 5** — 1 / 100% / 100% / 24 / 100%
- **Wave 10** — 2 / 130% / 112% / 33 / 125%
- **Wave 15** — 3 / 160% / 124% / 42 / 150%
- **Wave 20** — 4 / 190% / 136% / 51 / 175%
- **Wave 25** — 5 / 220% / 148% / 60 / 200%
- Caps: HP 250%, damage 180%, support pressure 60, purification 300%; Bosses gain no move speed.
- Every Boss drops its own purification stars and lootbox, so more Bosses means more reward.
- Lootboxes gain one item per cycle (6-9 at first, up to 10-13); max quality rises toward Q8, min quality +1 every two cycles.

### Ambient Pressure

- Spawn distance: 22m for waves 1-2, 20m for waves 3-5, 18m afterward; points with no path to you are skipped.
- A normal zombie more than 60m away for 8 seconds is moved back near you.
- Zombies track you from up to 500m.

## Enemy Types

### Normal Zombies

- Drop **1** purification star (3-8 points).

### Special Zombies

- Drop **3** purification stars (30–60 points total); all start from HP ×1.40, damage ×1.20, speed ×1.10. Only differences are listed.
- **Sprinter Zombie**: speed ×1.32, yellow `#FFD91F`, size ×1.35; dash distance 12m, 0.5s startup, 8s cooldown.
- **Exploder Zombie**: HP ×1.30, red-orange `#FF4D14`, size ×1.60; detonates 1s after you enter 2.5m.
- The blast has 4m radius, 80 damage, 9s skill cycle, and kills the zombie; some use the vanilla self-destruct with vanilla range and damage.
- **Plague Zombie**: HP ×1.50, speed ×0.95, green `#2EFF59`, size ×1.80; every 12s drops a poison cloud where it stands.
- The cloud has a 0.9s telegraph, 4m radius, 3s duration, 8 DPS.
- **Summoner Zombie**: HP ×1.50, speed ×0.95, purple `#BF4DFF`, size ×2.00; every 15s summons 2 small zombies (size ×0.60).
- **Harasser Zombie**: HP ×1.30, cyan `#26F2FF`, size ×1.45; every 4s fires a projectile with speed 10, damage 25, lifetime 3.5s.
- The Harasser's shot only counts if it hits you, then leaves a slow zone for 2s (3.5m radius, 50% slow).
- No exploders in waves 1-5; the full special pool opens from wave 6.
- Poison clouds from Plague Zombies, the Plague affix and the Toxic Aura apply Poison with every tick.

### Elite Zombies

- Carry 1–3 affixes; drop **5** purification stars (80–150 points total).
- Base: HP ×2.50, damage ×1.50, speed ×1.10; from pollution **≥15**: HP ×3.20, damage ×1.70, speed ×1.30.
- Pollution then applies: HP ×`(1 + pollution × 0.05)`, damage ×`(1 + pollution × 0.04)`, speed unchanged; affix multipliers stack.
- Affixes, with the pollution needed to unlock them in brackets:
- **Swift** (0): Additional speed ×1.30.
- **Frenzied** (0): Additional damage ×1.15 and speed ×1.10.
- **Tough** (0): Additional HP ×1.40.
- **Stalwart** (1): Additional HP ×1.15; your non-melee damage is reduced to 10%.
- **Regenerating** (1): restores 2.5% of max HP per second, minimum 1 HP.
- **Burst** (1): death explosion, 4m radius, 40 damage.
- **Plague** (1): every 12s a poison cloud where it stands: 0.9s telegraph, 5.5m radius, 3s duration, 26 total damage.
- **Commander** (3): an 8m aura that refreshes every 0.5s; zombies inside get +20% speed and +15% damage.
- **Toxic Aura** (3): every 12s a toxic zone that follows it, same numbers as Plague.
- **Splitting** (3): on death spawns 2 small zombies (size ×0.60).
- **Shielded** (3): Additional HP ×1.25; every 12s gains a shield worth 25% of max HP for 5s.
- **Adaptive** (5): after 5 consecutive melee (or 5 non-melee) hits from you, that damage type is reduced by 60% for 8s.
- Affix count: pollution <5 is 1; 5–14 is 1 (65%) or 2; 15–24 is 2; ≥25 is 2–3.
- Never together: Stalwart + Shielded + Regenerating; below pollution 15, Stalwart + Swift and Toxic Aura + Plague + Swift.
- Read affixes by color (first match wins): purple = Commander, Splitting; green = Plague, Toxic Aura, Regenerating; cyan = Shielded, Adaptive.
- Red-orange = Burst; yellow = Swift, Frenzied; orange `#FFA61F` = Tough, Stalwart. The color is blended toward the zombie's original palette.
- Size: 1 affix ×1.65, 2 ×1.95, 3 ×2.25; Tough, Stalwart or Shielded adds +0.20; cap ×3.00.
- Only the appearance grows. Attack range, collision and pathing are unaffected. If it can't recolor, a persistent marker appears at its feet.
- No Boss (Titan included) uses these colors or sizes.

### Spawn Probability

- Waves 1-5 are fixed: wave 1 none; wave 2 Special 3%; wave 3 Special 5%; waves 4-5 Elite 1%, Special 8%.
- From wave 6 the odds rise with wave and pollution. At pollution 0, Elite / Special / total:
- **Wave 6** — 3.5% / 8.8% / 12.3%
- **Wave 10** — 11.0% / 20.5% / 31.5%
- **Wave 20** — 20.4% / 35.4% / 55.8%
- **Wave 50** — 29.2% / 49.4% / 78.5%
- **Wave 100** — 33.0% / 55.4% / 88.5%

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


- 5 Boss types, each dropping **8** purification stars (300–700 points total). Format: HP / damage / scale / speed multipliers:
- **Titan** — ×35 / ×1.8 / ×1.8 / ×0.7
- **Hunter** — ×18 / ×1.4 / ×1.2 / ×1.6
- **Splitter** — ×25 / ×1.1 / ×1.5 / ×0.95
- **Shielder** — ×28 / ×1.3 / ×1.3 / ×0.9
- **Corruptor** — ×26 / ×1.2 / ×1.4 / ×1.0
- With several Bosses up, shockwave, dash and corruption-zone openers are spaced at least 0.9s apart.
- A Boss that doesn't move for 12 seconds is teleported near you.

### Boss Abilities

**Titan**:
- **Shockwave**: 1s startup, 6m radius, 60 damage, 12s cooldown.
- **Fortify**: 40% damage reduction for 4s, 20s cooldown.

**Hunter**:
- **Dash**: 0.45s warning, then dashes to your locked position up to 15m; 40 damage within 3.5m of the landing, 5s cooldown.
- **Frenzy**: below 30% HP, +50% attack speed and +30% move speed until it dies.

**Splitter**:
- **Summon**: 4 small zombies (0.7× scale), 15s cooldown.
- **HP Split**: at 50% and 25% HP, splits off 2 small zombies.
- **Death Burst**: 4m radius, 45 damage, plus 2 small zombies.

**Shielder**:
- **Self Shield**: shield worth 35% of max HP for 8s, 25s cooldown.
- **Group Shield**: zombies within 8m each get a 35% max HP shield for 6s, 35s cooldown.
- **Damage Reduction Aura**: zombies within 6m always take 15% less damage.

**Corruptor**:
- **Corruption Zone**: toxic circle at your feet, 4m radius, 8s, 6 DPS and 20% slow, 12s cooldown.
- **Poison Trail**: leaves a toxic path while moving, 1.2m wide, 5s, 4 DPS.
- **Death Cloud**: 5m radius, 6s, 5 DPS.

## Purification Points

- The mode's currency: every terminal item costs points, and extraction pays 1 cash per point.
- Sources: **Purification Stars** from kills (auto-collected within 30m), cash invested at entry, the "Purification Points" reward option.
- Ordinary loose drops are cleared when the next wave starts (still grabbable during rewards and rest); Boss lootboxes stay until collected or the run ends.
- High pollution pays more: +10% points per 10 pollution, up to +50%.

## Pollution System

- +1 per Boss Wave cleared; some Pact rewards add more (e.g. "Pollution +1/+2, Purification -80/-150").
- Each point: enemy HP +5%, enemy damage +4%.
- Higher pollution means more elites and specials, with more and stronger affixes.
- Prices rise: at pollution 5/10/15/20/25, ×1.1/1.2/1.3/1.4/1.5.

## Reward Selection

- Normal waves: **pick 1 of 3**; wave 5 Boss: **pick 1 of 4**.
- From the wave 10 Boss on: **1 of 4** combat upgrades (attributes, projectiles, triggers, mutators only), then **1 of 4** from the full pool.
- Waves 1–2 always offer one offense upgrade matching your loadout and one medical, armor or healing option.
- **3 free refreshes** per node, then 100 → 200 → 350 → 550 → 800 points.

### Reward Categories

- **Attribute**: permanent HP, speed, melee / ranged damage, reload speed, damage reduction.
- **Equipment**: random weapons, ammo, medical, armor, high-quality items, Portable Safe-Zone Device.
- **Economy**: Purification Points, refresh discounts, healing, low-quality junk recycling (weapons, ammo, medical, food, keys and the like are kept).
- **NPC**: temporarily summon a merchant, nurse, goblin or courier.
- **Fortification**: defensive structure supply packs.
- **Pact**: high-risk high-reward, may add pollution.
- **Insurance**: keep some items on death.
- **Event**: high-value airdrop, elite squad.
- **Projectile**: penetration, burn, cold, poison, armor break, trident, spray, stasis, ricochet, fork, return, helix, trail; most stack to 3.
- **Trigger**: lifesteal, crit burst, purification siphon, second wind, doom pulse.
- **Mutator**: crit focus, bullet time, guardian shield, quick reload, dash boost.
- **Battlefield**: ammo rain, purge aura, curse trap, black hole, gravity drag.

## Supply Terminal

### Normal Wave Stock

- Appears in the safe zone each preparation phase; everything costs Purification Points. Format: stock; price:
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
- Boss nodes: quality rises to 3–6 with higher prices; drinks stock 3 at base price 50.

### Nurse Services

- **Heal 50% HP** — 120; 5 uses
- **Full Heal** — 300; 2 uses
- **Detox** — 80; 4 uses
- **Stop Bleeding** — 60; 4 uses
- **First Aid (revive insurance)** — 500; 1 use

## Fortification System

- Fortification packs from rewards place **Foldable Cover** (cover), **Reinforced Roadblock** (blocks zombies), **Barbed Wire** (slows and damages).
- **Emergency Repair Spray** fixes damaged fortifications; normal-wave packs have 1 of each, Boss-node packs 2.

## Death

- Death ends the run: Purification Points are lost, no cash, and the invitation isn't refunded.
- Insurance rewards can keep some items.

## Tips

- Invest some cash at entry so you can buy gear after wave 1.
- Melee loadout has more healing for close fights; Gunner has ammo for kiting.
- Weigh extraction after every Boss Wave: harder later, but more points.
- Shielder's group shield makes everything tanky; kill it first.
- Hunter stays frenzied from 30% HP until death; keep HP for its dash and burst the last stretch.
- Don't fight Splitter in tight spaces; the small zombies block you.
- Penetration + Burn works with almost anything; grab lifesteal triggers early.

In co-op, choosing a loadout sends a request; the starter kit is granted after host confirmation. The host can start from the waiting page and skip unconfirmed players. They spectate this run, with held cash and invitations refunded to the original save; incomplete refunds are shown as pending. They may join the next run. Late arrivals who were not explicitly skipped may still join the current run through the original payment and loadout selection flow, receiving the full kit after host confirmation. Living participants disconnected after the extraction countdown begins, or last observed inside the zone, keep extraction rewards for the original save. Early departures outside the zone and deaths do not qualify.
