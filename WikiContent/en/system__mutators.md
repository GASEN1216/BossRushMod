## Mutator System

### Overview

Each run draws mutators from a pool of 28, active all run. **How many is fixed**: `mutatorCount`, **3** by default (1-10). They can buff enemies, buff you, or change the rules. Zombie Mode uses its own in-run buff system instead.

### Applicable Modes

- **Standard BossRush** — Rolls mutators?: × (War Writ runs; the challenge sets difficulty)
- **Infinite Hell** — Rolls mutators?: × (same)
- **From Scratch** — Rolls mutators?: √
- **Faction War** — Rolls mutators?: √
- **Blood Hunt** — Rolls mutators?: √
- **Fate Echo** — Rolls mutators?: × (fixed nine-wave schedule)
- **Black Market Duck Cup** — Rolls mutators?: × (both Boss teams are set before the match)
- **Zombie Mode** — Rolls mutators?: × (separate system)

### How to See Active Mutators

- **ACTIVE MUTATORS** list at the top left (below the random-event badge and Relic Nest card); each row is labeled **Enemy / Boon / Rule**.
- Hover for full descriptions; the panel scrolls when long.

### Configuration

- **Toggle**: `enableMutators` (default: `true`)
- **Count**: `mutatorCount`, range 1–10, default **3** per run
- ModConfig UI or config file

### Mutator Pool (28 Total)

#### ◆ Enemy Buffs (9)

- **Swift Storm** — Effect: All enemies movement speed **+30%**
- **Iron Fortress** — Effect: All enemies max HP **+50%** (existing enemies gain HP immediately)
- **Bullet Rain** — Effect: All enemies fire rate **+25%**
- **Giants** — Effect: All enemies size **×1.4**, HP **+40%**
- **Ratswarm** — Effect: All enemies size **×0.75**, speed **+30%**; Note: half as likely as other entries, never with Giants
- **Bloodhounds** — Effect: All enemies have infinite aggro range — **permanently lock onto you**
- **Vicious** — Effect: All enemies deal **+30%** gun and melee damage
- **Enemy Marksman** — Effect: All enemies gun scatter **-25%**
- **Bloodbath** — Effect: All enemies movement speed and fire rate **+20%**

#### ★ Player Boons (11)

- **Fleet Footed** — Effect: Player walk/run speed **+35%**
- **Sharpshooter** — Effect: Player headshot damage **+25%**, gun scatter **-15%**
- **Trigger Discipline** — Effect: Player fire rate **+25%**
- **Steady Aim** — Effect: Player gun scatter **-30%**
- **Fast Hands** — Effect: Player reload speed **+40%**
- **Lethal Strike** — Effect: Player gun crit damage **+50%**
- **Long Shot** — Effect: Player gun range **+30%**
- **Melee Master** — Effect: Player melee damage **+40%**
- **Tank** — Effect: Player max HP **+30%**
- **Field Medic** — Effect: Player healing effectiveness **+50%**
- **Lucky Star** — Effect: Player melee crit rate and headshot damage **+20%**

#### ※ Environment Rules (8)

- **Hemorrhage** — Effect: Bleed damage speed **×1.5**; Note: Blood Hunt only
- **Festering Wounds** — Effect: All healing effectiveness **-40%**
- **Regenerating Bosses** — Effect: Bosses regenerate **5% HP every 10 seconds**
- **Glass Cannon** — Effect: Player gun and melee damage **+50%**, but armor is zeroed
- **Blitz** — Effect: Player move speed **+40%**, max HP **-20%** (current HP clamped)
- **Bloodlust** — Effect: Killing an enemy restores **8% max HP**
- **Blood Pact** — Effect: Direct player kills restore **16% max HP**, healing **-30%**
- **Volatile Remains** — Effect: Enemies explode on death (3m radius, 40 fire damage); Note: **Can injure you**

### FAQ

**Q: Are player boon mutators equally likely?**  
Mode-eligible entries are drawn without repeats, good or bad. Ratswarm is half as likely; Giants and Ratswarm never roll together; Field Medic, Festering Wounds, Bloodlust and Blood Pact give at most one; Giants and Glass Cannon can share a run. War Writ arena runs roll none; Relaxed's Field Medic is listed on the notice, not the mutator list. Hard and Nightmare rules are on the Standard BossRush page.

**Q: Can I reroll or choose mutators?**  
No.

**Q: Do mutators carry over between runs?**  
No; any run end clears them.

**Q: Does Volatile Remains chain-explode?**  
No. It can hurt you, so keep distance; only your own kills explode, and kills by the explosion don't trigger more.
