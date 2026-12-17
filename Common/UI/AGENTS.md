# Common/UI/AGENTS.md — 共享 UI 专项规则

> 先读根目录 `AGENTS.md`。以下保留原根规则 §4.14 的完整条文。

### 4.14 UI 走共享库与官方界面

- **NPC 对话统一原生组件（owner 2026-11-13）**：说话人用 `DialogueActorFactory` / `DialogueActor`，正文和分支用现有 `DialogueManager` 调官方 `DialogueUI` 的字幕/多选。不能以共享确认框、普通消息、HUD 或自绘“大对话”代替闲聊、剧情、交付回应、登车对白；官方气泡仅用于短喊话。纯操作/危险确认继续用 `BossRushConfirmDialog`，NPC 说话不能借“确认”名义绕过。
- 对话绑定真实说话人和当前场景 owner。只有自己持有的官方会话才消费 Esc；排队期间不得取消前一个 NPC 的会话。场景卸载、人物消失、模块关闭时取消 token，沿共享管理器的官方协程排空机制收尾，释放输入与订阅；不能只藏 UI。取消选择不得当作第一选项、交付或登车；若此前已经明确确认操作，已提交后的收尾页按该流程的既定续接语义处理，并与场景失效取消分开验证。
- 长文逐句/段分页，中英在显示时解析；姓名、台词、选项均来自同一个说话人。交付成功才推进对应后续，缺官方 UI/actor 时保留可重试资格并报告原因，不通过无 UI 的返回值静默提交。每个新对话至少核对自然结束、拒绝/Esc、重复交互、排队、切图取消、再次生成和语言切换。

- Canvas `sortingOrder` 用 `BossRushUILayers` 常量，遮罩用 `Backdrop`。**颜色有两套，成员名一一对应**：面板、弹窗是浅纸深字，用 `BossRushUIColors`；直接压在战斗画面、深色遮罩、插图或官方深色界面上的字和条用 `BossRushHudColors`。`IntegrationUIFeedback.*Hex` 是 HUD 那套，纸面富文本自己从 `BossRushUIColors` 转 hex。写错底的后果是浅字压浅纸或墨字压夜景，看不见。
- 面板、按钮、卡片底图走 `BossRushUI.ApplyPanelSkin`：卡片、分隔线、滚动滑块与细轨显式传 `BossRushUISkinPart`，`radius <= 3` 的细条程序化绘制（规格见 `docs/guides/BossRushUI_图集规格.md`）。面板套底图后还要调 `BossRushUI.ApplyPanelStroke`（描边色 `BossRushUIColors.Stroke`），或用 `ApplyFramedPanelSkin` 一次套上——撕边纸底是在描边入口挂上的，漏调就是一块平色方板。
- 按钮字色用 `BossRushUI.GetButtonTextColor(背景色)`，不写死；对比度按实际合成后的底色算，正文至少 4.5:1。游戏是 Linear 色彩空间，半透明在线性光里混合，复算按线性模型（`docs/contracts.md` §7.1），观感修复以实机截图取色为准。
- 缓动只用 `BossRushUI.EaseOut`（位移）与 `BossRushUI.SmoothStep`（原地淡变），子元素错峰入场用 `BossRushUIEntranceAnimation`，不引入 DOTween 一类第三方依赖。走 unscaled 时间的表现层自带 `BossRushUI.IsGamePaused()` 门；常驻 HUD 跟随 `BossRushUI.IsOfficialHudHidden()`。
- **质感层（2026-09-23，owner 验收「不要塑料感」）**：按钮一律经过 `ZombieModeUIHelper.ApplyButtonColors` / `SetButtonBaseColor`，面板与卡片一律经过 `ApplyPanelStroke`（或 `ApplyFramedPanelSkin`、`CreateCard`、`CreateModalSurface`），这样才拿得到共享层（`Common/UI/BossRushUIFeel.cs`）挂上的官方 `UI/hover`、`UI/click` 音效、按下回弹与描边置顶（投影与顶边高光换成按角色的笔边，见下文「天空岛纸底」）。手搓 `AddComponent<Button>()` 或裸 `Image` 当面板，等于绕开这一层。关闭用 `BossRushUIKit.PlayCloseAndDestroy`（先释放输入租约），手搓遮罩调 `BossRushUIKit.StyleBackdrop`。压在游戏世界上的 HUD 字用 `BossRushUIKit.ApplyWorldTextOutline`；`UI.Outline` / `UI.Shadow` 挂在 TMP 上无效。
- **按钮配色口径**：主操作的整块填充用 `BossRushUIColors.AccentFill`，每屏最多一个；`Accent` 只做描边、强调竖条、焦点环、进度条、小字强调，不铺满整块按钮；危险且不可逆用 `Danger`；其余是次级按钮（`BossRushUIKit.StyleSecondaryButton`）；`Success` 只表示「已完成 / 已达成」状态。富文本颜色用 token 预先转成的 hex，不写 `<color=red>` 一类纯色。
- **程序化特效材质**一律用 `BossRushFxMaterials.Get(Alpha / Additive, 贴图)`（`Common/Effects/BossRushFxMaterials.cs`）。游戏里 `Shader.Find` 找不到 `Legacy Shaders/Particles/Additive`、`Particles/Additive`、`Particles/Alpha Blended`、`Mobile/Particles/*`、`Unlit/Color`、`Unlit/Transparent`，`Standard` 在 URP 下画不出来；各写一串回退链只会落到不发光的 `Sprites/Default` 或 alpha 失效的方片。
- 字体用 `BossRushUI.ApplyGameFont` / `ZombieModeUIHelper.GetGameFont()`，新文本用 TMP（内置 Arial 渲染不了中文）；`CanvasScaler` 调 `ZombieModeUIHelper.ConfigureCanvasScaler`。
- 玩家可见文本（含 `WikiContent/` 正文与随包数据表）**只能用 GBK 收录的符号**：官方字体是中文字体，★☆○●◎◇■□△▲※→←↑↓√Ⅰ① 一定有字形，Emoji、✓✗❄❌⚠、U+2212 减号、U+2022 圆点在游戏里是空白豆腐块（2026-09-19 实测）。判据与例外见 `tests/PlayerFacingGlyphGuard.py`；日志与只给人在编辑器里读的报告不受此限。
- 能直接复用官方 prefab（`GameplayDataSettings.UIPrefabs.*`、克隆 `MapSelectionEntry` 等）就不用共享库重造。例外：滚动列表自 2026-11-25 水墨主题起统一用共享库自建 `ScrollRect` + `BossRushUI.ConfigureScrollRect`（官方 `UIPrefabs.ScrollRect` 的滑块与底色是平涂现代样式，和墨底冲突；成就、Boss 池、图鉴、鸭王杯已换）。仍要用官方 `UIPrefabs.ScrollRect` 时，它的 content 自带竖排布局与自适应高度：手动摆位置的内容要先 `DestroyImmediate` 摘掉这两个组件，否则卡片被压成一列（2026-09-25 鸭王杯三页实测）。
- 选项先判断再挂，不挂灰掉的占位项；「能不能挂」与「点了会不会被拒」共用同一份判据；同一页超过 3–4 项就分二级。列表页（合成配方、航务委托）例外：上限 6 项，且不带立绘。
  付费服务照主流商店口径（2026-09-14 拍板）：没有要做的不挂；钱不够、还在冷却照挂，按钮上写明价钱或还要等几秒。剧情前置没到、已经做完、纯说明性的占位项一律不挂，「还差什么」进正文。
- **交互骨架（UI 制作共识，2026-09-24，owner 要求新 UI 一律照做）**：全文 `docs/architecture/UI制作共识.md`。动手前先定页型——单决策页（样板：鸭王杯入场选人页）、列表 + 详情（遗种巢巢页）、分区任务清单（孵化页）、一屏表单（远征页）、确认弹窗，能用官方界面就不自绘。按钮跟着它作用的对象走：单对象操作进该对象的行内或详情底栏，批量「选择」 / 排序进列表头，页面结论放底栏最右，换视图用页签；不要每张卡挂几颗按钮，不要把单对象与全局操作混在一条动作条里，不要依赖看不见的跨页选中。危险操作进确认前是红描边红字、靠左、远离主操作，确认一律走共享的 `BossRushConfirmDialog`（`Common/UI/BossRushConfirmDialog.cs`），不再各写一份。列表行只放识别信息（图、名字、一行状态），说明进详情、「说明」页或空状态。「干净」照鸭王杯选人页：页头只有横幅 / 标题（2026-09-29 owner：不加引导句），一页一个决定，数量有界不滚动，大留白，卡片整张可点，深色底 + 一种强调色，流程页不挂风险 / 免责文字（危险操作的后果写进确认框），白话文案。交付前按该文第 10 节自检。
- **天空岛纸底（2026-12-03，owner：满屏金边土；背景要自然铺满，不为图留空，不动布局）**：`Common/UI/BossRushInkTheme.cs` 接管共享库入口，经过共享库的界面自动是这套观感，调用方不用改：
  - 面板是一张撕边纸，上面淡淡铺着岛和云海（`BossRushPaperSheet`，底画 `Assets/ui/SkyIsland/skyisland_paper.png`）；卡片和按钮是纸片九宫格；字用墨色；朱砂只给标题一笔、选中、焦点和每屏一个主操作。**不画金框**。
  - 面板底色是深色时不铺纸，战斗中的 HUD 仍是深底浅字。打开动效慢而沉，按钮不挂投影与斜面，危险按钮是浅纸红边红字。
  - 分段与页签用 `IntegrationUIFeedback.StyleSegment`：透明底，选中加粗加朱砂下划线，不描框。
  - 纸底卡片的选中、焦点、悬停换色走 `BossRushInkTheme.SetCardStrokeColor`（`CrossFadeColor` 渐变的走 `FitCardStroke`）：强调色画贴着纸边的干净细线，淡墨常态色才用墨笔边。不要把墨笔边直接染成强调色，干笔的飞白断口会露出来，看着脏（`BossRushInkThemeGuard` 第 12 条）。
  - 换观感只动共享层与颜色；要动布局，先给 owner 前后对比图。接管点由 `BossRushInkThemeGuard` 守，不要绕开共享入口手写圆角描边、投影或高光。
  - 专门的面板（出征令一类）用 `Common/UI/BossRushInkSkin.cs`：`ApplyInkPanel`、`StyleInkButton`、`CreateBrushTitle`、`PlayInkReveal`、`StampSeal`；`BossRushInkColors` 是战斗特效、HUD 大标题与印章的水墨色，面板不用它。音效在 `Assets/Sounds/InkUI`。

  规范见 `docs/architecture/UI制作共识.md` 第 12 节。
- 叙事走官方对话（`DialogueManager.ShowDialogueSequenceBilingual` / `ShowMultipleChoiceBilingual`，长文案一句一屏），图鉴条目走官方 `NoteIndex`（我们的存档是权威，官方图鉴只做双向镜像）。镜像会随官方存档写进 `NoteIndexData`，2026-09-14 拍板接受为 §10「写入官方存档键」的例外（`docs/contracts.md` §7.1）。自绘面板只在官方给不了的能力上保留，理由写进文件头。跨局、一次性的持久剧情可以在 owner 明确授权后接 `Duckov.Quests`；已授权范围：**天空岛跨局主线**（2026-09-16：Jeff 序章 590001 加岛上三条 590011–590013，给予者是岛上居民，用官方 enum 之外的整数 5901–5903）、**鸭王征程六章**（2026-09-22：590101–590106，给予者官方 Jeff=1）与**新内容一次性引导**（2026-09-25：590201–590214，给予者官方 Jeff=1），另有根 `AGENTS.md` §10 逐条列出的单条任务、考古学家百兽志任务（2026-12-04：590219–590223，给予者用 5910）与 NPC 委托（2026-12-10：590224–590299 段，现用 590224–590240，给予者叮当 / 羽织 / 阿稳用 5911–5913）。任务表分别为 `SkyIslandOfficialQuestTable`、`CampaignQuestTable` 与 `CampaignGuideTable`，后两者共用征程客户端；投影核心只有 `Utilities/OfficialQuests/` 一份（唯一实例、四个 Harmony 补丁只装一次，守卫 `OfficialQuestProjectionGuard`），各客户端都以各自的 Mod 存档为权威，官方 Quest 只做 UI / 事件投影，并在保存快照中过滤自定义 ID。按出击刷新的岛内委托不接跨局 Quest（教程见 `docs/guides/官方任务系统接入教程.md`）。

守卫：`BossRushUISharedLibraryGuard`、`BossRushUISkinLoaderGuard`、`BossRushUIFeelGuard`、`BossRushInkThemeGuard`、`SkyIslandUiContrastGuard`、`SkyIslandOfficialApiReuseGuard`、`SkyIslandChoiceGateGuard`。

