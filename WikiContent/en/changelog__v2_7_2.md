## v2.7.2

### Release date
- 2026-11-29
- This version adds the first Donor Item, the Zhurong Flamethrower: after beating the Skyburner Dragon Lord, take Xiaoming's quest "Fire in the Scale" and hand in a Reverse Scale for the gun and its blueprint, which you can register at the Workbench to build more. Check-ins and affinity take a page from Stardew Valley: no penalty for missing days, and gifts count by the week. Dingdang's Reforge now maxes magnitude for 1x the item's value, and 80 maxed Reforges in a row guarantee the best limit.

### New content

- **Zhurong Flamethrower**: a flamethrower that runs on energy cells. small energy cells fire 3 streams per shot with a 7 m hip-fire range, large energy cells fire 5 streams out to 10 m, and enhanced small cells count as small ones; aiming narrows the fan and adds 45% range. Each stream deals 10 damage with no falloff over its range, has a 35% chance to ignite and passes through 2 enemies. It has scope, grip, stock and magazine slots, and any vanilla attachment of those four types fits. The flame is made for it: white-yellow at the nozzle, redder further out, curling into black smoke at the tail, splashing along walls it hits, with a steady roar in place of per-shot gunfire.
- **Where to get it**: beat the Skyburner Dragon Lord at least once and Xiaoming, in the base Tech Center, offers the quest "Fire in the Scale"; if you have beaten it before, you can take it right away. Hand him a Reverse Scale you carry for the flamethrower and its blueprint; whatever does not fit in your backpack goes to storage. Register the blueprint with Recipe Registration at the Workbench to build more from 1 Reverse Scale, 4 Crimson Core Fragments and 4 Advanced Weapon Parts. After the quest, while the blueprint is still unregistered, Xiaoming stocks a replacement for 20,000.
- **Donor Items**: items dedicated to a donor end their description with a dark red "- Donor Item -" line, and the in-game encyclopedia and online Wiki have a new Donor Items page that records who each one is for and why. Donor items come from normal play like everything else and are never sold for real money.

### Balance

- **Check-ins no longer break**: once a save has checked in, the paperboy fills in any day you miss and the check-in wall no longer resets. The gift for that day and any milestone prize it reaches wait in the mailbox and ship to the courier station the next time you open the paper. On days the paperboy fills in, the mailbox holds up to 7 daily gifts; a day you check in yourself always gets its gift, and milestone prizes always wait. If you were away long enough to pile up more, each time you open the paper ships at most 12 items and the rest go out next time. The status line now reads "Checked in N days in total".
- **Weekly gifts**: an NPC still takes one gift a day, and now at most 2 a week (7 in-game days), on any days; the affinity tab shows "Gifts this week: n/2" and, once full, how many days until the next one. The Diamond Ring does not use the weekly allowance, so you can still propose at Lv.10 after a full week. Affinity decay drops from 10 to 2 points a day, max level never decays, the "long time no see" notice is gone, and the affinity tab no longer lights up its red dot.
- **Cheaper maxed Reforges**: maxing magnitude now costs a flat 1x the item's value (it used to take 10x to 61x); benefit tendency is still 0.5x, so maxing both costs at most 1.5x per Reforge. The pity cap drops from 200x to 80x: 80 Reforges in a row with maxed magnitude always land Max / Min, about 20 on average for one stat. On a weapon worth 40,000 a fully maxed Reforge costs about 60,000, and maxing all 6 stats takes about 32 Reforges and 1.9 million; maxing a bag with a bench fee of about 100 costs about 10,000 (was about 400,000).

### Fixes

- **Awen missed some corpse crates**: in the BossRush arena, the Awen Loot Sweep Token, paid sweeping and the trash can's "Clear All Lootboxes" did not pick up the corpse crates of Bosses with their own drops, such as the Eclipse Bloom and the Shadow of the Champion, or ordinary Boss crates with random drops turned off. They do now, and only that Boss's own crate is picked up; ordinary crates next to it are no longer swept or cleared with it.
- **Tidegate's Dry Bag and Flippers only counted in certain spots**: they now count anywhere on you, including inside storage containers, and the Dry Bag still adds its carry limit.
- **Silent Bell Keeper discounts**: the level-up banner and affinity tab listed discounts at Lv.5 / 8 / 10 that never applied, since shell trades always use a fixed number of shells. Neither place shows a discount any more.

### Improvements

- **Performance**: in War Writ runs, stat modifiers are only reapplied to enemies whose numbers actually changed, and the release build no longer runs a debug UI every frame. Gameplay and visuals are unchanged.

[tip] This version keeps existing saves and settings. Affinity saves now track gifts per week; older saves infer this week's count from the day you last gave a gift. The paperboy only fills in days for saves that have checked in at least once; saves that never have work as before.
