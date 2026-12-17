# 安装与启用

## 怎么装？

- 1. Steam → Escape from Duckov 创意工坊
- 2. 搜 "异象" 或 "Anomaly"（原名 BossRush，搜 BossRush 也能找到）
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

- 前置 HarmonyLib（创意工坊编号 3589088839）必须一起订阅。
- 点「继续游戏」弹出 Mod 和存档对不上的警告（官方警告里显示的是内部标识 BossRush），多半是「异象」没跑起来，先别进档。
- 取消并退出，在 Mod 列表确认两个 Mod 都开着、前置排在「异象」上面，再启动。
- Mod 没跑就进档，「异象」的 Mod 装备会在下次存档时丢掉；基地里开关界面、按 Esc 都会存档。
- 换或更新 Mod 前，备份 `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Saves`。
- 还不行就关游戏，把同一位置上一级的 `Player.log` 发给作者。

## 配置文件在哪？

- 首次启动后生成 `StreamingAssets/BossRushModConfig.txt`，详见配置选项。
- 有 ModConfig UI 的话在游戏内 Mod 设置里改更方便。
