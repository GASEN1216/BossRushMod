# 安装与启用

## 怎么装？

- 1. Steam → Escape from Duckov 创意工坊
- 2. 搜 "BossRush"
- 3. **订阅**
- 4. 启动游戏，自动加载

<div class="brs-gallery">

![BossRush 船票](/images/scenes/sc-bossrush-ticket.webp)
*BossRush 船票*

![冒险家日志](/images/scenes/sc-adventure-journal.webp)
*冒险家日志*

![鸭皇图鉴](/images/icons/codex-book.webp)
*鸭皇图鉴*

</div>


## 怎么知道装上了？

对上一条就行：

- 基地商人有 **BossRush 船票**
- 按 **L 键**（默认，可改）弹出成就面板
- 普通地图里能看到 **叮当** 和 **羽织**

都没有？多半是没订阅上。

## 没加载出来怎么办？

前置 **HarmonyLib**（创意工坊编号 3589088839）必须一起订阅。

主菜单点「继续游戏」弹出 Mod 和存档对不上的警告，多半是 BossRush 没跑起来，先别进档：

- 取消并退出，在 Mod 列表确认 BossRush 和 HarmonyLib 都开着，HarmonyLib 调到 BossRush 上面，再启动。
- Mod 没跑就进档，BossRush 装备会在下次存档时丢掉；基地里开关界面、按 Esc 都会自动存档。
- Mod 只是晚加载一步时，没穿上的装备会按存档放回原栏位（放不上进背包）并提示，读不出的进仓库、下次进档恢复。

::: tip
换或更新 Mod 前，先备份 `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Saves` 整个文件夹。
:::

还不行就关游戏，把 `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov` 里的 `Player.log` 发给作者，带 `[BossRush] 启动自检` 的那行最有用。

## 配置文件在哪？

首次启动后在 `StreamingAssets/` 生成 `BossRushModConfig.txt`，直接改，详见配置选项。有 ModConfig UI 的话在游戏内 Mod 设置里改更方便。
