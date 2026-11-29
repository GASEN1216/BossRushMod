## v2.2.5

### Release Date
- 2026-08-10

### Main Theme
- **Faction War now has a real in-run economy**: Bosses pay Shells for shops, lotteries or hiring Bosses.
- **Zombie Mode pacing overhaul**: denser early waves, steadier spawns, Bosses and rewards that scale with cycles.
- **Clearer multi-mode UI**: bounty radar, mutator panel and Zombie Mode dialogs reorganized.
- **Stability fixes**: question-mark items and in-game Wiki overflow and skipped pages.

### New: Faction War Shell Economy

- All 13 category shops use a **run-only Shell balance** instead of cash; Shells vanish when the run ends.
- Hostile Bosses pay Shells: full for your own kill, half if you're within 8 m when it dies; +10 bonus on the run's first reward.
- Rewards scale with the Boss's max health at spawn; promoted minions pay 70%.
- Shell price = cash price / 2,500, rounded up, minimum 1; ammo comes as a full stack; selling still pays cash.
- Shells show next to cash and bank balance.

### New: Category Lottery and Boss Hiring

- Every category shop has a lottery costing the category's median Shell price, drawing only from that category.
- Lottery quality shifts upward over the run's first 30 minutes.
- Hire any living Boss on the field if you can afford it; it joins your faction and follows you.
- Hiring: about 200 Shells per 1,000 HP, 50-2,000, rounded up to 10; each living hire doubles later offers.
- No hiring cap; hires' kills count as yours (XP, quests, Mode E growth); hired Bosses pay no Shells.

### Improved: Faction War Shops and Tactical Items

- Large categories no longer stall on opening or switching.
- Sell All protects locked and wishlisted items; rapid clicks can't double-charge or double-deliver.
- Shell prices raised so early kills can't empty a shop.
- Taunt Smoke Bomb and Chaos Detonator no longer cap on living Bosses: the nearest 10 spawn points vs every point on the map.

### Improved: Zombie Mode

- Preparation 45 seconds, post-Boss extraction preparation 75 seconds; a low-tide horde stays outside the safe zone.
- Much higher early pressure and refill speed; faraway enemies no longer block local spawns.
- Boss count by cycle only: waves 5/10/15/20/25 have 1/2/3/4/5, rising after; each drops its own Purification Stars and crate.
- Boss health, damage, support, Purification income and crate quality scale together; from wave 10 each Boss node gives a combat-only four-choice then the normal four-choice.
- More Special and Elite zombies after wave 6; the first two waves guarantee one path-matching output option and one survival option.
- Specials and Elites are easier to tell apart; drops that don't fit fall to the ground.
- Dead refresh options removed; terminal shows when you can't afford something.

### Improved: Information and UI

- Blood Hunt bounty radar is now edge markers: up to 5 nearest off-screen targets plus the gold Bounty Leader, with direction, distance and marks.
- Mutators listed as Enemy / Boon / Rule; hover for details.
- The Wiki covers all 6 Zombie Specials, 12 Elite affixes and the three mod Bosses.

### Fixes

- In-game Wiki right-page overflow, skipped even pages, catalog not restoring on reopen.
- Dynamic items occasionally turning into white question marks on load; Hunter's Whistle and Blood Hunt Beacon resources corrected.
- Zombie Mode bad starting candidates, safe-zone kills not breaking concealment, dead refresh choices, terminal reopen issues.
