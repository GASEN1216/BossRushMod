# 异象 · Anomaly（独立联机版）

**中文** | **[English](README_EN.md)**

<p align="center">
  <img src="preview.png" alt="异象 · Anomaly 预览" width="400">
</p>

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3822961339-blue?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3822961339)
[![Game](https://img.shields.io/badge/Game-Escape%20from%20Duckov-orange)](https://store.steampowered.com/app/3167020)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**异象 · Anomaly（独立联机版）**（原名 **BossRush · 晴岚群岛**）是《逃离鸭科夫》的大型独立地图与玩法扩展 Mod 的联机版。本分支的加载身份为 `BossRushCoop`，通过独立入口加载保留 `BossRush` 身份的核心（为兼容旧档与插件，内部 Mod 标识、DLL、命名空间与仓库名仍保留 `BossRush` / `BossRushMod`；**BossRush** 今后仅指其中的竞技场玩法）。联机版 1.4.2 同步单机 2.9.1。望月川、岚使、岚君和三只自定义 Boss 的招牌招式仅限单人。内容包括四张独立出击地图、鸭科夫百兽志、每图 12 档险境、七种 BossRush 竞技场玩法、末日丧尸模式、原创 Boss 与装备、NPC 关系线、剧情战役与基地收集养成。
需要逃离鸭科夫联机 Mod 及其前置依赖（LiteNetLibLoader）、HarmonyLoadMod；本次适配目标为联机 Mod 1.5.2 Fix1，主客机须统一版本。模组列表里 LiteNetLibLoader 排在 EscapeFromDuckovCoopMod 前面，两者都排在本模组前面。与单机版二选一启用，切换或重新启用后须完全退出并重启游戏。独立目录不代表存档隔离，先完成未结领取与退款。

- **玩家文档**：[在线 Wiki](https://bossrushmod.pages.dev/)（与游戏内百科同一份正文，中英双语）
- **联机版条目**：[Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3822961339)（当前源码是否已发布，以页面实际版本为准）
- **参与开发 / AI 协作**：先读 [AGENTS.md](AGENTS.md)

**v2.8.0** 正式改名「异象」（Anomaly），加入农场镇大小的新出击地图**望月川**（坝区与河谷五区、七张副图、十个撤离口与泄洪 / 押运 / 假月亮事件）、**鸭科夫百兽志**（野生怪物食物链、图鉴旗帜、群系装备、考古学家与岚潮外溢）、**每图 0–12 档险境**、遗种巢伙伴改造、NPC 委托与图纸，以及零通货腐化尸潮与尸团；并同步将全项目界面重做为浅纸风与新版重铸界面。详见 [v2.8.0 更新说明](WikiContent/zh/changelog__v2_8_0.md)。

**联机版 1.4.2** 修复房间里自带音效播放报错和两龙零伤害触发受击的问题。龙皇套装支持中英文界面，穿齐后由穿戴者结算火伤回血。末日丧尸和血猎追击完成结算后，全队通过联机投票回到基地。返程重试不会重复发奖。末日丧尸全队阵亡时，房主可以正常看完死亡结算。快速折返天空岛瀑布和筒车附近时能再次听到水声。百兽厅减少了地景占用的内存。本版还重新选择了九张竞技场的首领落点，补全队友看到的攻击预警，修复子场景加载时提前扣票、返航重试重复结算和末日丧尸连续选卡不刷新的问题。[工坊更新日志](https://steamcommunity.com/sharedfiles/filedetails/changelog/3822961339)

## 内容一览

### 游戏模式

| 模式 | 怎么进 | 玩法 |
| --- | --- | --- |
| 标准 BossRush | 携带 BossRush 船票，在竞技场路牌「出征令」开打 | 阵容（弹指可灭每波 1 个 / 有点意思每波 3 个 Boss）× 战帖（轻松 / 标准 / 困难 / 噩梦）× 征程（短征 / 长征 / 全征） |
| 无间炼狱 | 携带 BossRush 船票，「出征令」阵容选无间炼狱 | 无限波次，每波 Boss 数可配置，带现金池与自动吸附 |
| 白手起家（Mode D） | 裸装携带船票 | 随机起装，独立的敌池、掉落与成长节奏 |
| 划地为营（Mode E） | 裸装携带营旗 | 多阵营沙盒混战 |
| 血猎追击（Mode F） | 裸装携带船票与血猎收发器 | 四阶段大逃杀：持续失血、击杀回血、赏金追踪、工事与撤离 |
| 宿命回响（Mode G） | 携带船票与宿命回响信物 | 固定九波三幕，会反制你的宿敌与契约 |
| 百战留痕（黑市鸭王杯） | 基地码头的船，花一张船票 | 当经理人、自己不下场：签斗士、看盘口，一季六场 |
| 末日丧尸模式 | 基地商人处买尸潮邀请函 | 独立的生存模式：零通货 0–III 阶腐化契约、四种开局流派、七系羁绊与尸团配合，Boss 波后撤离结算或深入 |

### 地图

- **9 张 BossRush 竞技场地图**，地图选择走原版界面。
- **望月川**：解锁农场镇后从基地车库（「13」号门里）的坝区通勤车站牌上车，不消耗船票。有坝区与河谷五区、七张副图、泄洪 / 押运 / 假月亮每趟大事、16 名头目与十个条件撤离口。
- **天空岛 · 晴岚群岛**：从基地船点出发的独立出击地图，不消耗船票。十二座岛上有修复风标与星灯的主线、搜刮与采集、配方、居民委托，以及 Boss「噬风」。
- **潮闸镇**：从地堡下水道竹筏出发、跟着潮水涨落的海边小镇，有 NPC 闸伯、找回潮汐怀表的小剧情和 Boss 沙老大·铅锤。
- **末班编组站**：入口在官方仓库区，找检票员余响剪票上车；扳道岔决定货车停西台还是东台，每班停靠都是一场仗，第 8 班末班车一走就封站。



### Boss、NPC 与装备

- **原创 Boss**：龙裔遗族、焚天龙皇、幽灵女巫，以及 37 号实验区独立挑战的蚀日花冠。
- **NPC**：阿稳（快递员）、叮当（哥布林工匠，负责重铸）、羽织（护士）、考古学家、潮闸镇的闸伯、末班编组站的检票员余响、天空岛六位永久居民，以及望月川的钟姨与十二位居民；支持好感度、送礼与婚姻线。
- **装备**：龙裔 / 龙王套装、霜冠 / 雷神套装、腾云驾雾图腾、逆鳞、焚皇断界戟、龙息、焚天龙铳、噬魂挽歌、霜之哀伤、毒蛇匕首、召唤法杖、能量盾、冰霜长矛、雷电戒指，以及百兽志九套群系装备与四张出击图专属装备（含望月川 17 件新物品）。

### 系统

鸭科夫百兽志（野生食物链、图鉴旗帜、考古学家委托与岚潮外溢）、每图险境（7 张官方出击图与 4 张独立出击图各选 0–12 档）、鸭王征程（六章剧情战役）、出征令（竞技场开打前选阵容、战帖与征程）、竞技场后山（菜地、战利品登记簿、点唱机）、遗种巢（孵出会出门叼礼物的伙伴）、收集品与收藏册（100 件老物件）、野外趣事（贪吃宝箱、怪件快递与危险试用品）、鸭科夫日报、鸭皇图鉴、局内随机事件、词缀锻造、重铸、星愿许愿台、死亡亡魂、变异词条、成就、Boss 筛选器、游戏内百科。

每一项的规则、数值与获取方式见在线 Wiki。

## 配置

两个入口：`ModConfig`，以及游戏目录下的 `StreamingAssets/BossRushModConfig.txt`（JSON）。玩法系统默认开启；鸭生无常可手动关闭，其余内容系统只暴露调参旋钮。常用项：

| 键名 | 默认值 | 说明 |
| --- | --- | --- |
| `waveIntervalSeconds` | `15` | 波次间休息时间（秒） |
| `milestoneRestBonusSeconds` | `30` | 每 5 波额外休息时间（秒），0 = 不额外休息 |
| `useInteractBetweenWaves` | `false` | 波次间改为手动交互开下一波 |
| `infiniteHellBossesPerWave` | `3` | 无间炼狱每波 Boss 数 |
| `bossStatMultiplier` | `1.0` | Boss 全局数值倍率 |
| `modeDEnemiesPerWave` | `3` | 白手起家每波敌人数 |
| `enableRandomBossLoot` | `true` | Boss 随机掉落加成 |
| `useLegacyBossLootProbabilities` | `true` | 标准 Boss 战利品箱用原版概率区间；高血量 Boss（最大生命超过 250）的箱里没有 Q5+ 时，追加 1 件 Q5+ 保底 |
| `lootBoxBlocksBullets` | `false` | 掉落箱可作为掩体挡子弹 |
| `disabledBosses` | `[]` | 被禁用的 Boss 列表 |
| `bossInfiniteHellFactors` | `{}` | 无间炼狱 Boss 刷新权重因子 |
| `enableDragonDash` | `true` | 龙冲刺相关能力 |
| `enableDeathWraithSystem` | `true` | 死亡亡魂系统 |
| `useWolfModelForWildHorn` | `true` | 荒野号角使用狼模型 |
| `achievementHotkey` | `L` | 成就面板热键（内部存 `KeyCode` 整数，选「禁用」存 `0`） |

完整选项见 Wiki 的「配置选项」页。

## 从源码构建

仓库不是 `.csproj` 工程：`compile_official.bat` 显式列出全部源码，直接调用 .NET SDK 自带的 Roslyn `csc.dll`（C# 7.3），输出 `Build/BossRush.dll` 与 `Build/BossRushCoop.dll`，并连同资源部署到游戏的 `Duckov_Data/Mods/BossRushCoop`。

正式编译前在 PowerShell 执行 `Remove-Item Env:BOSSRUSH_DEV_BUILD -ErrorAction SilentlyContinue`，再执行 `& "$PWD\compile_official.bat"`。把 Dev 环境变量设为 `0` 仍会启用 Dev。脚本会覆盖目标 `info.ini`：更新已发布条目前先备份，编译后在目标文件恢复联机版 `publishedFileId = 3822961339`；不要填单机条目 `3612465423`。编译不自动上传工坊。

需要：Windows、.NET SDK、本机安装的《逃离鸭科夫》、创意工坊的 HarmonyLoadMod。脚本会自动探测游戏与创意工坊的路径，探测不到时设置环境变量 `GAME_PATH` / `WORKSHOP_PATH`。

```text
compile_official.bat                     正式构建并部署
compile_dev.bat                          Dev 构建：调试日志、调试热键、F3 玩法验收
python tools/run_guards.py               结构守卫（CI 在推送与 PR 上自动跑）
python tools/run_runtime_regressions.py  隔离执行回归
npm --prefix wiki-site run dev           本地预览在线 Wiki
```

编译和守卫通过不代表运行时正确：Harmony 补丁与反射绑定只能在游戏里确认。新增 `.cs` 必须登记进 `compile_official.bat`；TypeID、本地化、存档兼容等规则见 [AGENTS.md](AGENTS.md)。

## 目录结构

```text
BossRushMod/
├── ModBehaviour.cs, ModConfigApi.cs   主入口、全局状态、配置 API
├── WavesArena/                        标准 BossRush、无间炼狱
├── ModeD/ ModeE/ ModeF/ ModeG/ ModeH/ 各模式（ModeH = 百战留痕）
├── ZombieMode/                        末日丧尸模式
├── Campaign/                          鸭王征程
├── PetNest/  RandomEvents/            遗种巢、局内随机事件
├── Integration/                       物品、装备、NPC、商店、好感、婚姻、重铸、图鉴、日报、后山……
├── SkyIsland/                         天空岛正式运行时
├── DebugAndTools/                     调试工具与 F3 验收
├── Common/  Utilities/  Patches/      共享库、跨模块基础设施、Harmony 补丁
├── Config/  Localization/  LootAndRewards/  Achievement/  Audio/
├── BossFilter/  Interactables/  MapSelection/  UIAndSigns/
├── Assets/Data/  Assets/SpawnPoints/  进 git 的 JSON 数据（其余 Assets 为本地资源）
├── ArtSource/SkyIsland/  tools/       天空岛生成数据、各类生成与校验脚本
├── tests/                             结构守卫、属性测试、执行回归夹具
├── WikiContent/  wiki-site/           游戏内百科正文、在线 Wiki 站点
└── docs/                              本地设计与教程（默认不进 git）
```

## 调试热键

以下热键只在 Dev 构建（`compile_dev.bat`）里有：

| 热键 | 功能 |
| --- | --- |
| `F2` | 物品生成器 |
| `F3` | 调试作弊总控面板（传送、属性、物品、加钱、清冷却）与完整玩法验收 |
| `F4` | 清空成就数据 |
| `F5` / `F7` / `F8` | 输出附近建筑与对象 / 最近交互点 / 附近角色信息 |
| `F6` | 放置模式 |
| `F9` | 发放 BossRush 船票并打开地图选择 |
| `F10` | 强制清场并触发通关流程 |
| `F11` | 背包检查器 |
| `F12` | NPC 传送界面 |

正式构建里也有的：`Ctrl+F10` 打开「Boss池设置」（Boss 筛选器），`L`（可在配置里改）打开成就面板。

## 许可

本项目采用 [MIT License](LICENSE)。
