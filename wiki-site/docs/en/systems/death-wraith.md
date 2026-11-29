# Death Wraith

## Overview

Where you died, the next time you return to that sub-scene and the official lost-property cache spawns, something appears nearby **wearing your gear, wearing your face, breathing with your voice**, named `Strong / Balanced / Weak` + your name + `'s Wraith`. Its strength depends on **how expensive you were when you died**.

## What It Inherits From You

- **Your face** — the look you died with.
- **Your gear** — most of what you wore and carried.
- **Your voice** — voice lines and footstep material.
- **Your style** — died with a gun, it shoots; died in melee, it chases and swings.

Like vanilla enemies it has to notice you before attacking.

## You Set Its Strength Yourself

Ratio: **the value you were carrying ÷ (cash + the value you were carrying)**.

- **Strong** — Trigger: carried share **≥ 50%**; Health: **10x**; Damage: **1.5x**; Move speed: 1.9x; Moveability: 1.0
- **Balanced** — Trigger: carried share **10%–50%**; Health: 6x; Damage: 1.25x; Move speed: 1.5x; Moveability: 0.9
- **Weak** — Trigger: carried share **< 10%**; Health: 3x; Damage: none; Move speed: 1.2x; Moveability: 0.8

Die fully kitted and your wraith is often harder than the Boss that killed you.

## The Fine Print

- **Records follow lost property.** One per raid (a repeat replaces it); the cap matches the current official difficulty's lost-property limit, oldest removed first.
- **Beating it settles that record.** Opening the matching lost-property cache also removes it, so it won't respawn.
- **It drops nothing.** Your belongings are in the official lost-property cache.
- **Normal game scenes only**; it has its own name and health bar.

## Do I Need to Turn It On?

On by default. Turning off `enableDeathWraithSystem` in ModConfig stops recording and spawning and clears the save's existing record.

::: warning
What you're wearing now is what you'll be fighting next.
:::
