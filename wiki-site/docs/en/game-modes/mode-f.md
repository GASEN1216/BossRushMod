# Blood Hunt

## How It Plays

**You're bleeding from the moment you enter**, faster over time, and killing Bosses is the main way to heal. Survive four phases, each bleeding faster with Bosses chasing harder, then reach the extraction point alive.

## Entry

<div class="brs-icon">

![Bloodhunt Transponder](/images/scenes/sc-transponder.webp)
*Bloodhunt Transponder*

</div>


- **Naked** — no equipment
- **BossRush Ticket** + **Bloodhunt Transponder** (base merchant; both consumed)
- No Faction Flag (otherwise you enter Faction War)

## Four Phases

- **Preparation** (180s, 1%/sec bleed) — loot, kill a few Bosses to heal
- **Bounty** (180s, 1.5%/sec) — bounty list generated; Bosses start hunting targets
- **Hunt Surge** (180s, 2%/sec) — all Bosses come for you
- **Extraction** (unlimited, 3%/sec) — extraction point spawns. **Run.**

Bleed is true damage based on your initial max HP; armor won't help.

## Bounty System

When the Bounty phase begins, all surviving Bosses get marked.

### Bounty Marks

- Each marked Boss carries a bounty mark
- Kill a bounty Boss → you get +1 Mark
- Bosses that kill each other inherit the victim's Marks, +5% HP and damage per mark
- The most-marked entity is the **Bounty Leader**, prioritized by other Bosses

### Bounty Radar

Off-screen bounty targets are pinned to the screen edge:

- **Red-orange rings** track up to the 5 nearest regular bounty targets
- A **gold ring** tracks the Bounty Leader with a LEADER label
- `xN` inside the ring is its mark count, with distance and a direction arrow
- Markers hide when the target is on-screen; the radar hides while the full map or another screen is open

## Kill Rewards

- **Regular Boss** — heal 30% of entry max HP, max HP +4% of entry max HP
- **Bounty Boss** — heal 45% of entry max HP, +5% per extra mark up to 60%; max HP +4% of entry max HP per mark (at least one); extra high-quality items equal to its mark count
- **Kill drops**: 1 Cover Pack per kill / 1 Repair Spray per 3 / 1 Roadblock per 10 / 1 Barbed Wire per 20

## Bloodfire Overload

- Run max-HP growth caps at **+50%** (150% of entry max HP), about 13 regular kills at +4% each
- Past the cap, growth becomes `0–100` Bloodfire: +8 per regular kill, about 13 more kills to fill (roughly 25 kills to the first Overload)
- At full charge, a **15-second Overload** starts: gun and melee damage +40%, move speed +15%, but bleed ×2 and you immediately get the Burn Buff
- Killing a Bounty Boss during Overload adds 3 seconds, up to 24 remaining; afterwards 25 charge remains
- Head bubbles report charge, extensions and Overload; phase broadcasts show charge or Overload time

## Arena NPCs

All three present:
- **Awen** — storage & retrieval, plus **`Sweep Loot`** to tidy BossRush lootboxes in the scene
- **Dingdang** — reforge & shop
- **Yu Zhi** — healing

## Mystery Merchant

Combat supply category shops, `Repair` and `Sell All` (skips locked and wishlisted items).

## Fortifications

<div class="brs-gallery">

![Foldable Cover Pack](/images/scenes/sc-cover-pack.webp)
*Foldable Cover Pack*

![Reinforced Roadblock Pack](/images/scenes/sc-roadblock-pack.webp)
*Reinforced Roadblock Pack*

![Barbed Wire Pack](/images/scenes/sc-wire-pack.webp)
*Barbed Wire Pack*

![Emergency Repair Spray](/images/scenes/sc-repair-spray.webp)
*Emergency Repair Spray*

</div>


4 deployable items:

- **Foldable Cover** (250 HP) — light cover, most common
- **Reinforced Roadblock** (500 HP) — heavy barricade
- **Barbed Wire** (200 HP) — slows enemies, no collision
- **Repair Spray** — fixes the nearest friendly fortification within 3m for 25% HP

Place with the mouse; no overlapping, no clipping into terrain. Start with 1 free Cover Pack.

## Boss Behavior by Phase

- **Preparation** — free roam, no pursuit
- **Bounty** — chase the most-marked target
- **Hunt Surge** — all chase you; unmarked +50% move speed
- **Extraction** — all chase you; all +50% speed, unmarked +100%

Dead Bosses are replaced automatically.

::: tip
The Boss Filter also applies to Blood Hunt.
:::

## Extraction

- The point spawns far from you on purpose
- Stand in it for **15 seconds** to evacuate
- Reward: 1 high-quality item per Bounty Mark you hold, sent to storage pickup

## Win / Lose

- **Win** — evacuate during Extraction
- **Lose** — die in any phase

## Tips

::: tip
Bleed never stops. **Standing still is waiting to die**; keep killing Bosses to heal.
:::

::: tip
The 180s of Preparation is prime time: loot and kill a few Bosses to build HP.
:::

::: tip
In Bounty, watch the radar and hit high-mark Bosses first for more healing and loot.
:::

::: tip
In Hunt Surge and Extraction, fortifications save you; set them up at key spots early.
:::

::: warning
Extraction = 3%/sec bleed. Once you see the point, go all out.
:::

::: tip
See the Blood Hunt strategy guide for detailed tips.
:::
