## v2.3.1

### Release Date
- 2026-10-07
- Quality and stability patch after v2.3.0; adds Boss Health Percent and opens more modes to cubs.

### New

- **Boss Health Percent Slider**: new "Boss Health Percent" in mod settings and ModConfig, 10%-200%, default 100%, applies live to newly spawned Bosses and multiplies with wave factors and gear bonuses; regular enemies, elites and companions unaffected.
- **Duck Cup Custom Bet Slider**: the 20,000 cap is gone; a "Custom amount" slider maxes out by wallet balance and match odds; large-bet overflow fixed.
- **Roman Numerals for Affix Tiers**: affix levels show as Ⅰ / Ⅱ / Ⅲ, no text stacking on language change.

### Improved

- **Full Deployment Access for Cubs**: cubs join every standard raid map and mode (Fate Echo and Zombie Mode included) except the Black Market Duck Cup.
  - Fate Echo's three-axis counter counts only your direct damage; cub kills settle normally.
  - In Zombie Mode cubs don't disrupt wave or reward counting.
- **Base Companion Non-Combat Safety**: at base, cubs don't fight and can't hit merchants.
- **Resilient Codex Kill Identity Collection**: Bosses renamed by third-party enemy mods still register in the Codex.
- **Smoother From Scratch (Mode D) Wave Scaling**: late-wave Boss HP no longer explodes; a flat +3% per wave.

### Fixes

- Dragon Descendant charges in Faction War no longer hurt allied players.
- Failed Sky Islands loads no longer leave you stuck on a black screen.
- A save-write error no longer breaks every later save.
- Campaign save recovery no longer loses completed chapters; Jeff no longer re-issues quests.
- The Chapter 6 Sign-up Stone no longer locks up if its monologue is interrupted.
- Dragon Descendants summoned in the Dragon Lord's second phase no longer spawn at half health at 200%.
- Zombie Mode Bosses no longer spawn in unreachable spots and idle.
- Ticket ID unified to `500001`.
