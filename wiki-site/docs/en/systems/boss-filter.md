# Boss Filter

<div class="brs-gallery">

![Adventurer's Journal](/images/scenes/sc-adventure-journal.webp)
*Adventurer's Journal*

![Duckov Codex](/images/icons/codex-book.webp)
*Duckov Codex*

</div>


## Overview
- Customize the Boss pool: disable Bosses you don't want, or set Infinite Hell appearance weights.
- Applies to **Standard BossRush, Infinite Hell, From Scratch, Faction War, Blood Hunt and Fate Echo**, plus the "Boss Intrusion" random event.
- **Two exceptions**: the Black Market Duck Cup uses its own roster (every official Boss plus the three mod Bosses), and Zombie Mode uses its own zombies.
- The Duckov Codex and Relic Nest bloodlines follow this pool: disabled Bosses can't be fought, but **entries you already collected do not disappear**.

## How to Open
- **Ctrl+F10**; two tabs, **Boss Pool** and **Hell Factors**, always opening on Boss Pool.
- ×, Esc, Ctrl+F10 again and "Save & Close" all save before closing. With no Boss enabled it won't save or close; keep at least one.

## Features

### Disable Bosses
- Uncheck on the Boss Pool tab (Select All / Deselect All in the header). Handy for practising, avoiding or farming one Boss.

### Infinite Hell Factors
- Five levels per Boss:
  - **Very Low** ×0.2, **Low** ×0.5, **Medium** ×1.0 (default), **High** ×1.5, **Very High** ×2.0
  - A relative weight, multiplied on top of tankier Bosses already showing up more later.
  - No "never" level; uncheck on Boss Pool to exclude.
  - "Reset All" asks to confirm, then sets everything to Medium, no undo.

### Boss Pool Refresh Rules
- The list rebuilds after mod updates or pool rebuilds; Faction War / Blood Hunt fodder is removed automatically; the Dragon Descendant, Skyburner Dragon Lord and a few special Bosses are kept.

## Data Persistence
- Saved to the config file and loaded on next launch.
