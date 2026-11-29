## Loot & Rewards

### Overview
- Each mode has its own loot rules; custom Bosses add exclusive gear, and arena Bosses add progression drops.

### Standard BossRush Loot

#### Random Loot Toggle
- "Random Boss loot" in the settings is on by default; turn it off and Bosses drop vanilla loot, so none of the quality rules below apply.

#### Loot Crates
- Each Boss leaves a loot crate where it dies, 7-15 items; more health means more items.

#### Quality Distribution Modes
- "Vanilla loot quality odds" in the settings is on by default (Legacy Probability Mode); off switches to Simplified Probability Mode.
- The same setting also decides the quality of extra backpack drops in From Scratch, Faction War and Blood Hunt.

##### Legacy Probability Mode (Default)
- A bonus factor from 0 to 1: 80% from where the Boss's health sits in the current Boss pool, 20% from kill speed.
- Quality odds scale linearly as the bonus factor goes 0 → 1:
  - Quality 8: 0.05% → 0.10%
  - Quality 7: 0.10% → 1.00%
  - Quality 6: 1.00% → 5.00%
  - Quality 5: 5.00% → 10.00%
  - Quality 1-4: the rest, split 0.1345 : 0.3655 : 0.3655 : 0.1345
- **Q5+ guarantee**: if the Boss has over 250 max health and the crate has no Q5+, one is added.
- The guaranteed item: Q5 90% / Q6 9% / Q7 0.9% / Q8 0.1%.

##### Simplified Probability Mode
- Two tiers: normal (1-4) and high quality (5-8).
- High-quality chance: +5% per 100 Boss health, plus up to +10% for fast kills.
- Within high quality, 5 : 6 : 7 : 8 = 4 : 3 : 2 : 1; no Q5+ guarantee.

#### Completion Reward Crate
- Clear every wave and a reward crate drops overhead:
  - A Snap (1 Boss/wave): 3 high-quality items
  - Getting Interesting (multiple Bosses/wave): 10 high-quality items

#### Loot Blacklist
- Never drops: non-droppable items, Demo-locked items, quest items.
- Crown weight is cut to 0.1x.

### Infinite Hell Rewards

#### Per-Wave Cash
- Each Boss kill pays max health × 10 (1,000 HP → 10,000).
- Cash lands in piles by the signpost and flies to you within 2 metres.

#### Random High Quality Items
- One every 5 waves, preferring quality ≥ 5 and value ≥ 10,000.

#### Milestone Grand Rewards
- Every 100 waves, doubling each time:
  - Wave 100: 1 Crown + 10,000,000 cash
  - Wave 200: 2 Crowns + 20,000,000 cash
  - Wave 300: 4 Crowns + 40,000,000 cash
  - Wave 400: 8 Crowns + 80,000,000 cash
  - And so on

#### Early Wave Protection
- None: enabled Bosses are drawn by weight from wave 1, and high-health Bosses get more common as waves rise. Use the Boss Filter to disable or reweight.

### From Scratch Loot
- Enemies carry random gear; all of it goes into the loot crate on kill.
- Quality = 1 + (wave/5) + (enemy health/500); late enemies may out-gear you.
- With vanilla loot quality odds on, enemy backpack supplies and ammo also roll Legacy quality.

### Faction War Loot
- Enemy-faction Bosses drop a loot crate; same-faction deaths drop none.
- Dragon Descendant and BEAR promoted minions carry random gear.
- With vanilla loot quality odds on, regular backpack drops roll Legacy quality.

### Blood Hunt Loot
- With vanilla loot quality odds on, regular backpack drops roll Legacy quality; bounty drops and extraction payouts are unaffected.
- A bounty Boss drops extra items from the shared high-quality pool, one per Bounty Mark on it.
- On extraction, each Bounty Mark you hold pays 1 item from that pool to your Storage Point.

### Custom Boss Exclusive Drops

- Exclusive gear on top of the loot crate; the dragons and the Witch use different rules.

#### Dragon Descendant

- **Exactly one** piece per kill, one of three:
- Flame Scale Armor (Armor): **60%**
- Crimson Dragon Helm (Helmet): **30%**
- Dragon's Breath (Firearm): **10%**

#### Skyburner Dragon Lord

- **Exactly one** piece per kill, one of six:
- Reverse Scale (Totem): **39%**
- Cloud Soar I (Totem): **15%**
- Dragon King's Crown (Helmet): **15%**
- Dragon King's Scale Mail (Armor): **15%**
- Inferno Emperor's Realm-Breaking Halberd (Melee): **15%**
- Skyburner Dragon Cannon (Firearm): **1%**

[tip] 1% on the Skyburner Dragon Cannon means about 100 Dragon Lord kills on average - the hardest item in the Mod.

#### Phantom Witch

- Soulreaper's Requiem is an **independent extra roll** at `50%`, added to the crate without taking a slot. Frostmourne from the vanilla "???" Boss works the same way.

### Extra equipment drops from official Bosses

#### Mad Bomber's Empty-Mag Mine Box

- Defeating **Mad Bomber** gives an **independent 20% chance** at an **Empty-Mag Mine Box**, on top of his normal loot; vanilla raids count too.
- **When a BossRush loot crate takes over the drop** — it goes in the reward crate.
- **Infinite Hell** — on the ground where the Boss fell.
- **Vanilla maps and modes that retain official corpse loot** — search the corpse container.
- Not sold at Dingdang's Shop, not in general reward pools; see its equipment page for how it works.

### Extra progression drops from arena Bosses

- Bosses in **Standard BossRush, Infinite Hell, From Scratch, Faction War and Blood Hunt** also roll the drops below, never replacing anything.
- Vanilla raids, the Sky Islands, Fate Echo, the Black Market Duck Cup and Zombie Mode don't.

#### Relic Souls (guaranteed)

- **Boss max health / 15**, rounded, minimum 1. Bank **240** in one bloodline to condense that Boss's egg.

#### Relic Eggs (about 4%)

- A direct egg of the matching bloodline; unlucky players can condense one from souls instead.

#### Affix Forge Stones (about 8%)

- Affix forging material, about one per standard arena run. Also sold by Dingdang (affinity Lv.10, up to 5 per restock).

#### Where eggs and stones actually land

- **Standard BossRush, From Scratch** - in the **BossRush loot crate**
- **Infinite Hell** - no crate, they **drop on the ground**
- **Faction War, Blood Hunt** - they **stay on the Boss**; search the body

#### Backyard Seeds (about 25%, the three custom Bosses only)

- **Deliver Duck King Campaign chapter 1 to unlock the garden first.** Then each custom Boss's crate carries an extra seed, displacing nothing:
- Dragon Descendant -> **Dragon Seed** (grows Dragonbreath Fruit)
- Skyburner Dragon Lord -> **Skyburner Ember Seed** (grows Emberheart Chili)
- Phantom Witch -> **Phantom Spore** (grows Shadow Mushroom)

[tip] One Skyburner Dragon Lord kill: loot crate + **one** exclusive piece + souls + 4% egg + 8% forge stone + 25% ember seed.
