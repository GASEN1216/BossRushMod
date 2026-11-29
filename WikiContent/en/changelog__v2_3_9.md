## v2.3.9

### Release Date
- 2026-10-30
- Fixes for cubs, save recovery, transition cleanup and field adventures.

### Fixed

- **Cub names**: no more lineage IDs as default names; names re-resolve on language change, custom nicknames kept.
- **Cub backpack saving**: raids no longer stall waiting on the base warehouse; delivered rewards and unsaved assets stay protected.
- **Saves and transitions**: saving no longer stays busy after an error, and cleanup is tidier when switching saves, loading maps or leaving modes. Fixed stale-wave settlement in From Scratch and Frostmourne's recovery cancelling summons.
- **Field-adventure placement**: signing stands, mimics and prototype benches only spawn where you can walk, never past map edges or invisible walls.
- **Gluttonous Mimic**: feeding picks the cheapest eligible item per unit; cannonballs and landing impacts respect walls.
- **Dangerous Prototypes**: a firework that completes the trial in a later blast recalls the rig with one message; launched fireworks keep exploding and the reward stays claimable.

[tip] Saves, settings and item IDs carry over.
