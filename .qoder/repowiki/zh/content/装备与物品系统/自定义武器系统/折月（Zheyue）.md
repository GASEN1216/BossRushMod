# 折月（Zheyue）

2026-12-22，COMPAT。TypeID 500522，最终近战武器；材料「一截龙脊」500523。左键画折痕，右键踩着龙影沿折痕飞回去。不新增存档键和配置键。

**来路（2026-12-23 接通）：** 龙脊只从岚君来，打死后随机掉，最后一下打背脊机会大些；岚君怎么来见 [岚君与三只岚使](../../自定义%20Boss%20系统/岚君与三只岚使.md)。百科条目 `equipment__moonfold`。

## 玩家路径

打死岚君，四样里随机掉一样，掉到一截龙脊 → 带着龙脊走近叮当（零号区、仓库区、农场镇和 Boss Rush 场地；结婚后在基地），选单里多出「用龙脊打一把剑」→ 龙脊 1、岚晶 20、30,000 → 折月。不进奖池，不在商店卖。

## 生产调用链

- [数值与文案](file://Integration/NewWeapons/Zheyue/ZheyueConfig.cs)、[纯规则](file://Integration/NewWeapons/Zheyue/ZheyueRules.cs)：九下的节奏表、每一下按左键一剑的倍数写的伤害、哪几道飞哪几道散。不碰场景和时间，夹具直接编译这一份。未重铸一整套约 4,670，满重铸约 7,000（owner 定）。
- [控制器](file://Integration/NewWeapons/Zheyue/ZheyueController.cs)：折痕名册、突进、右键、收尾。没拿折月也没有正在碎的折痕时每帧看一眼就返回。
- [左键](file://Integration/NewWeapons/Zheyue/ZheyueAttackPatch.cs)：借官方 `CA_Attack` 的动作和冷却，起手后把「已结算」写成真，伤害换成突进那一道。别人拿着折月走官方普通挥砍。
- [落点](file://Integration/NewWeapons/Zheyue/ZheyueGround.cs)：用主角自己的碰撞层沿线一步步探，墙前停、悬空缩短。官方角色一步只跨 0.25 米，半米高的矮墙走不过去，突进也过不去。
- [飞](file://Integration/NewWeapons/Zheyue/ZheyueRideAction.cs)：官方动作 `CharacterActionBase`，优先级和挥砍一样，翻滚、用药都能顶掉它。**不无敌**（owner 定）。收尾只有 `OnStop` 一处。
- [伤害与停顿](file://Integration/NewWeapons/Zheyue/ZheyueCombat.cs)：飞和碎裂不吃暴击；快刀只让挨打的那只停一下，重劈和碎裂才停全场，走 [BestiaryHitFeel](file://Bestiary/BestiaryHitFeel.cs)。
- 表现：[折痕与碎裂](file://Integration/NewWeapons/Zheyue/ZheyueFoldFx.cs)、[笔触贴图](file://Integration/NewWeapons/Zheyue/ZheyueTextures.cs)、[龙影](file://Integration/NewWeapons/Zheyue/ZheyueDragonFx.cs)（用岚君自己的头、身、尾缩小）、[镜头与屏边](file://Integration/NewWeapons/Zheyue/ZheyueScreenFx.cs)、[手上的剑](file://Integration/NewWeapons/Zheyue/ZheyueHandVisual.cs)、[声音](file://Integration/NewWeapons/Zheyue/ZheyueSound.cs)。
- [打造](file://Integration/NewWeapons/Zheyue/ZheyueForge.cs)：先造出剑，再收材料和钱，最后交剑；前一步没成，后一步不动。

## 改动时要知道的

- **搬主角别用官方 `SetPosition`**：它每次都把角色物体关掉再打开，那一帧的 `Update` 丢掉，挥砍计时停走，左键间隔从 0.38 秒变成 0.45 秒。用 `ZheyueGround.Put`（走 `CharacterMovement.SetPositionAndRotation`）。
- **官方视野跟着准星走**，不跟身体。人穿过敌人以后敌人就在身后看不见了，所以折痕还在、在飞、在碎时给官方属性 `SenseRange` 加 9 米，结束就收回。
- 官方通用手持件上有个 `Sprite` 子物体，会把物品图标当纸片插在手里，挂了模型要关掉它。
- 冲刺途中按的右键会记 0.3 秒（`ZheyueConfig.RideBuffer`），冲完马上收剑；官方关了输入（对话、背包）时不收。
- 突进探路的一步高是 0.3 米（`ZheyueGround.Clear`），比它高的矮墙会挡住；写大了人会从矮墙上过去。
- 换图标后要重打 `Assets/ui/production_icons`：正式版只从包里取图标，包和 `tools/production_icon_manifest.json` 对不上时 `DailyReportArtPropertyTest` 会红。
- 剑的模型由 [画师原画直接立成](file://tools/zheyue_sword_from_art.py)：轮廓三角化，刀身是有棱的断面，龙头和剑柄鼓圆，原画当贴图。换模型时 `ZheyueHandVisual` 里的 `Back` / `Keen` 两组数要跟着换，刃光、计数金线和挥剑拖尾都照它们走。
- 声音由 [混音脚本](file://tools/gen_zheyue_sfx.py) 用 CC0 真实录音分层，来源页写在脚本里。28 条，48 kHz 双声道。结构照参考视频：连击底下垫一条从收剑爬到重劈的长音（`zheyue_bed`），攒满九道悬一根同音高的（`zheyue_full`），所以刀与刀之间不断；停顿抽掉高频；重劈的低音晚 0.15 秒开。重劈和碎裂整声都是真的炮声、爆炸、碎玻璃和碎石，低音由它们降调而来，不用正弦。碎裂是一声故意推到削平的破音，一秒收完；它固定在重劈后 0.82 秒响，所以重劈的录音在 0.62 秒后自己收小，给它空出来。改 `ZheyueRules.ShatterDelay` 要连声音一起重做。
- 两条长音拿着官方事件句柄，由 `ZheyueSound.Voice` 逐帧淡出。停顿、折痕散掉、跳下来、换手都是淡掉；切图、死亡、卸载当场掐断。时长写在代码里，守卫会和文件对。
- 守卫 [ZheyueWiringGuard](file://tests/ZheyueWiringGuard.py)，执行回归 [Zheyue](file://tests/fixtures/Zheyue/Program.cs)。
