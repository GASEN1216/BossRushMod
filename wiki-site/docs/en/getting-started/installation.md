# Installation & Activation

## Install

1. Open **Steam Workshop** for Escape from Duckov
2. Search "BossRush"
3. Click **Subscribe**
4. Launch the game; the mod loads automatically

<div class="brs-gallery">

![BossRush Ticket](/images/scenes/sc-bossrush-ticket.webp)
*BossRush Ticket*

![Adventurer's Journal](/images/scenes/sc-adventure-journal.webp)
*Adventurer's Journal*

![Duckov Codex](/images/icons/codex-book.webp)
*Duckov Codex*

</div>


## Confirm It's Working

Any one of these:

- **BossRush Ticket** at the base merchant
- **L** (default, configurable) opens the achievement panel
- **Dingdang** and **Yu Zhi** on normal maps

## If It Didn't Load

The **HarmonyLib** prerequisite (Workshop ID 3589088839) must be subscribed too.

If **Continue** warns that your mods don't match the save, BossRush probably didn't start. Don't load yet:

- Cancel and quit; in the mod list make sure BossRush and HarmonyLib are on, move HarmonyLib above BossRush, relaunch.
- Loading a save without the mod running loses BossRush gear at the next save; at base, opening or closing any panel or pressing Esc saves.
- If the mod just started late, gear that didn't go back on returns to its saved slot (or your backpack) with a notice; anything unreadable goes to storage and returns next load.

::: tip
Before adding or updating mods, back up the whole `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Saves` folder.
:::

Still stuck? Close the game and send the author `Player.log` from `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov`; the `[BossRush] 启动自检` (startup check) line is the most useful.

## Config

First run creates `BossRushModConfig.txt` in `StreamingAssets/`; edit it directly. With ModConfig UI you can change settings in-game.
