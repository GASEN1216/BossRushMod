# wiki-site/AGENTS.md — 在线 Wiki 站点专项规则

> 先读根目录 `AGENTS.md`。本文件只讲 `wiki-site/`（VitePress 在线站）。
> 游戏内那本 Wiki 书归 `Integration/WikiContentManager.cs`，规则见 `Integration/AGENTS.md`。

## 1. 两条链路，一份正文

```
WikiContent/zh|en/*.md ─┬─→ 游戏内 Wiki 书（WikiContentManager 自己的解析器）
                        └─→ sync-content.mjs ─→ wiki-site/docs/**/*.md ─→ VitePress
```

正文只有 `WikiContent/` 一份。**改内容改那里，不要改 `wiki-site/docs/` 下的 `.md`**——
`sync-content.mjs` 每次跑都会先 `cleanOutput()` 删掉再重生成，改了就丢。

`wiki-site/docs/` 下**只有三处是手写的**，不受 sync 管辖：

| 路径 | 作用 |
| --- | --- |
| `docs/index.md` | 中文首页（`layout: page` + `<WikiHome />`） |
| `docs/.vitepress/` | 配置、结构数据、主题组件、样式（`theme/css/`，见 §8），以及 `search.mts` / `seo.mts` / `feed.mts` 三个构建期模块 |
| `docs/public/` | 图片产物与 favicon |

英文首页 `docs/en/index.md` 由 `sync-content.mjs` 的 `generateEnIndex()` 生成，
和中文首页同构；要改首页结构，两边一起改。

`docs/` 之外还有一处手写正文：`wiki-site/hubs/`。系统、攻略两个类目在 `WikiContent/`
里没有「总览」条目（游戏内那本书不需要），在线站的类目主页就写在这里，中英各一份
（`systems.zh.md` / `systems.en.md` …），sync 复制成 `docs/systems/index.md` 与
`docs/en/systems/index.md`。**改主页改 `hubs/`，别改 `docs/` 里的副本。**
这些页只服务在线站，所以可以用表格、可以写 frontmatter `description`。

## 2. WikiContent 必须保持纯文本

游戏内解析器（`Integration/WikiContentManager.cs` 的预编译正则）只认
标题、粗体、列表、行内代码、链接、`[tip]` / `[warn]`。它**不认图片，也不认表格**：

- `![alt](src)` 会被链接正则吃掉 `[alt](src)`，把 `!` 单独留在原地，渲染成
  「一个野生的 ! + 一条指向不存在路径的蓝色可点链接」。
- `| a | b |` 表格会原样显示成竖线文本。

所以配图、速查框、宫格这些**只服务在线站**的东西，一律在 sync 或主题层加，
不要写进 `WikiContent/`。

`[tip]` / `[warn]` 必须写成单行（`tests/WikiCalloutSingleLineGuard.py` 守卫），
原因见那个 guard 的 docstring。

编号列表它也不认，源文写成「- 1. …」。整段都这么写时，站点渲染期换成真正的编号列表（§4.13），
不用为在线站改写法。

## 3. 站点结构的唯一事实源

`docs/.vitepress/data/structure.mts` 一处定义全部类目与条目，下面六处**全部**由它生成：

- `WikiPanel.vue` 的左侧门户框栏与 `WikiHead.vue` 的标签行
  （**不再经过 `config.mts` 的 `nav` / `sidebar`**：换皮之后左栏是 MediaWiki 那种
  门户框、顶上是标签页，都不是 VitePress 默认主题的构件，组件直接读本文件。
  横条模式下哪几个类目留在外面由本文件导出的 `NAV_PRIMARY` / `NAV_MORE` 决定。）
- `WikiHome.vue` 的首页门户盒
- `WikiCardGrid.vue` 的类目主页条目宫格（`config.mts` 的 `hubGridSlotPlugin` 插在导语之后）
- `WikiNavbox.vue` 的页尾同类导航
- `WikiContentSub.vue` 的位置提示（首页 › 类目）与 `WikiCatlinks.vue` 的分类栏
- `WikiCompare.vue` 的类目主页对比表（只有写了 `compare: true` 的类目，见 §4.7）

分组也写在这里：类目的 `groups` 定组名与顺序，条目用 `group` 归组，不写时拿速查框眉标的第一段去对组名。
宫格、页尾导航、对比表和首页共用 `theme/composables/useNavbox.ts` 的 `groupEntries`，改一处四处一起变。
归不进组的条目不报错，只会掉到末尾的「其它」，由 `WikiSiteStructureGuard` 守着。
`cover` 写实机截图在图片清单 `covers` 组里的 key：有它的条目在宫格里出大图卡片，速查框也用它当主图。

**加一个页面要做三件事**，缺一不可：

1. `WikiContent/zh|en/` 加正文，`WikiContent/catalog.tsv` 加一行；
2. `scripts/entry-map.mjs` 的 `ENTRY_TO_PATH` 加 entryId → 路径映射
   （sync、`config.mts`、`seo.mts` 共用这一份；它不能留在 sync 里，因为 sync 一被 import 就跑 `main()`）；
3. `structure.mts` 对应类目的 `entries` 加一条（类目有 `groups` 的要归得进组）。

漏第 3 步时页面能生成、能搜到，但所有导航里都没有它——
`tests/WikiSiteStructureGuard.py` 会因为「页面生成了却没进 structure.mts」而红。

**加一个类目主页**（像系统 / 攻略那样没有 WikiContent 总览条目的类目）：
`hubs/<dir>.zh.md` + `hubs/<dir>.en.md` 两份都写；`sync-content.mjs` 的 `HUBS` 加 `<dir>`；
`structure.mts` 里该类目的 `path` 改成 `/<dir>/`，`entries[0]` 加一条同路径的「总览」条目。

更新日志是唯一的例外：几十条且按版本号排序，直接读 `catalog.tsv`。
它在 `useWiki.ts` 里被拼成一个**虚拟类目**（`CHANGELOG_AS_CATEGORY`，条目来自
`changelog.data.mts`），所以位置提示认得它。版本信息出现在三处：

- 总览页：`WikiTimeline.vue` 每个大版本一段、段内一行一个版本（日期 + 要点），由 `timelineSlotPlugin`
  顶替原文那份大版本清单，游戏内日志照旧显示原文；
- 版本页：标题下写发布日期，末尾 `WikiVersionNav.vue` 给上一版 / 下一版，页尾导航盒按大版本分行；
- 首页「最近更新」。

日期和要点都由 `scripts/changelog-notes.mjs` 从日志正文里取，**不另写摘要**。发新版只写日志
（「发布日期」一节写 YYYY-MM-DD），开新的大版本再给 `changelog__highlights.md` 加一句；
`tests/WikiChangelogTimelineGuard.py` 守着，漏了的话站点照常构建，只是那一版空着。

## 4. 速查框（infobox）

`docs/.vitepress/data/infobox.mts` 按条目路径配置，正文一个字都不用改。

**注入位置：正文第一个 `h1` 之后**，由 `config.mts` 的 `infoboxSlotPlugin`
在渲染期往 token 流里插一个 `html_block`（`<WikiInfobox path="..." />`），
组件在 `theme/index.ts` **全局注册**。和 §4.5 的实体链接同一套办法：
只动渲染层，生成的 `.md` 一个字节不变。

它**曾经**挂在默认主题的 `doc-before` 插槽上，那是 2026-09-06 修掉的版式 bug 的根源：
那个插槽落在 `.content-container` 里、`main > .vp-doc` **之前**，DOM 顺序是「框 → 标题」，
于是宽屏上 `h1` 那条 2px 底线整幅画过浮动的框身，窄屏上读者先看到一张大卡片再看到标题。
**别往回搬。**`tests/WikiSiteThemeWiringGuard.py` 会同时检查
「插件登记了」「组件全局注册了」「Layout 里没有重复渲染」三件事。

两条随之而来的约束：

- **框长在 `.mw-parser-output` 里**（换皮之后正文容器改用 MediaWiki 的同名 class，
  `.vp-doc` 已经整个不存在了）。往框里加新元素前先想一下 `content.css` 里
  `.mw-parser-output` 那几条有没有管它。
- **带整幅边线 / 底色的块要自成 BFC**。浮动只让行盒避让，块盒的边框和底色照旧铺满
  容器宽度——`h2` 那条底线、分隔线、提示块会从框底下穿过去（2026-09-06 报的
  「线穿框」就是这个）。`css/content.css` 给 `h1`~`h6` / `hr` / `blockquote` /
  `.message-box` / `.toc` 都加了 `display: flow-root`（等价于 MediaWiki 给标题的
  `overflow: hidden`，但不会把锚点裁掉）。表格与代码块自带 `overflow` 本来就是 BFC，
  配图块走 `clear: both`。

- 数值以 `WikiContent/zh` 正文为准，**改数值时两边一起改**。guard 只校验路径与图标，
  不校验数值——它没法判断哪边才是对的。
- `links` 里写路径不写标题，标题从 `structure.mts` 取，避免改名时两处漂移。
- 版式：≥1000px 时速查框和目录一起收进右栏（`columnsSlotPlugin` 把它们包进 `.mw-rail`、正文包进
  `.mw-main`，目录跟着滚动），正文里的浮动和清除浮动碰不到右栏；641–999px 右浮 300px，更窄时通栏。
  两样都没有的页不开栏。
- 主图取导语里那张本条目的配图（图标或立绘），没有就用 `cover`，再没有才用站点图标。

## 4.5 正文里的实体名 → 图标 + 链接

`config.mts` 的 `entityLinkPlugin` 是一条 markdown-it core 规则，把正文里提到的条目、
物品、装备部件、人物、敌人换成「游戏图标 + 名字 + 链接」。

认得的名字有四个来源，前面的优先：`structure.mts` 的条目名（整页）、`catalog.tsv` 的标题（别名）、
`scripts/wiki-entities.json`（物品 / 装备部件 / 人物，手写登记）、`data/enemy-stats.json`（敌人，生成）。
后两类会落到目标页的具体位置：同名小节标题，或以这个名字开头的加粗列表项——渲染目标页时给那一项
`<li>` 补 `id="e-…"`（`LIST_IDS`）。都没有时退到 `anchorZh` / `anchorEn` 指定的小节或那一页的抗性表。
落点规则（`namesTheSpot`）认「赤龙首（头盔）」「折翎 / 无声钟守」「浮舟（登云码头）· 渡口整备」这类写法。

三种落点：

- 列表项开头 / 表格整格的 `**加粗**`：每处都换（原规则，总览页的清单靠它）；
- 正文任意位置的 `**加粗**`，文字与名字**完全相等**；
- 纯文字里两头都是标点、空白或句首句尾的名字（「掉落：赤龙首、焰鳞甲、龙息」）。中文另放行几个
  虚词（左：和与或及打用把给带拿找去在从向跟对被是到让；右：的和与或及等），英文要求两头不是字母数字。

后两种在同一小节里只换第一次。标题、表头、已有链接、行内代码里不动；指向本页且没有页内落点的不链。
登记表新增一条要满足：`page` 在 `structure.mts` 里、图标在配图清单里、名字在目标页有落点、
不与条目名或别的登记重名——`tests/WikiEntityRegistryGuard.py` 逐条核对。想让某个东西带图标，
优先在正文里把它写成独立的名字（加粗、或放在顿号列表里），而不是去放宽匹配。

四条不能动的约束：

1. **必须放在渲染层，不能放进 `sync-content.mjs`。**
   sync 的产物 `docs/game-modes/zombie-mode.md` 被 `ZombieModeMutantWikiGuard.py`
   逐字节比对，在 sync 里塞装饰会立刻让它红，而且以后每改一次规则都要同步改
   那边的 Python 镜像。放渲染层，生成的 `.md` 一个字节不变。

2. **必须用 markdown-it 原生 token，不能拼裸 `<img>` / `<a>` HTML。**
   裸 `<img src="/BossRushMod/images/...">` 会被 Vite 当模块 import 去解析，
   构建直接失败（`Rollup failed to resolve import`）。用 `image` / `link_open`
   token，VitePress 自己的渲染规则会补 base、走客户端路由。
   这和 `sync-content.mjs` 里 `renderImageBlock()` 坚持用 markdown 图片语法是同一个坑。

3. **匹配要宁漏勿错。** 只认「完全相等」的名字，纯文字还要过两头的边界检查。
   漏了只是少个图标；错了会把正文里的普通强调变成乱链接。
   加宽匹配范围前先想清楚 `**火焰伤害转治疗**` 这类加粗会不会被误伤；登记名字太泛的东西
   （比如英文里的「Hunter」同时是丧尸 Boss 和官方猎户）宁可不登。

4. **索引在 `config.mts` 加载时建一次**，读的是 sync 产物里的标题与列表项。
   所以 `npm run dev` / `build` 必须先跑 sync（两条脚本都是这样写的），否则锚点全部退化成页面级链接。

改完跑一遍抽查，确认没有多链：

```bash
npm --prefix wiki-site run build
grep -rho '<a class="i brs-eref"[^>]*><img[^>]*><strong>[^<]*' wiki-site/docs/.vitepress/dist --include='*.html' \
  | grep -o '<strong>.*' | sort -u
```

## 4.6 速查框里的稀有度与物品 ID

- `InfoboxRow.tier` 写了才渲染成稀有度色片（5 石板蓝 / 6 紫晶 / 7 黄铜 / 8 余烬）。
  **显式字段，不去嗅探「品质」这个标签**——标签一改口径就静默失效。
  没照抄泰拉那套十二级配色，用的是本站强调色排的递进。
- 同一个 `tier` 还会让**物品名**在正文链接、宫格、页尾导航、速查框相关条目里按档上色
  （`css/widgets.css` §0 的 `[data-tier]` 规则；正文链接由 `entityLinkPlugin` 写属性，
  组件挂 `.wiki-tier`）。三类消费者（`.wiki-rarity` / `.wiki-tier` / `.brs-eref`）
  每一档都要有规则，`tests/WikiThemeTokensGuard.py` 逐条核对。
  色值取自 `css/tokens.css` 的 `--theme-rarity-5..8`，深浅两套各一组。
  16 件装备的 tier 现已齐全，其中龙裔 / 龙王套装、龙息、龙铳的值**不在代码或正文里**，
  是用 UnityPy 从 `Assets/Equipment/dragon_equipment`、`dragonking_equipment` 预制体的
  typetree 读出来的（`Quality` 字段）。改这几件的品质要重读预制体，别猜。
- `物品 ID` 行抄自 `docs/reference/Bossrush使用物品ID表.md`。
  **那份表不在 git 里**（`.gitignore` 挡了 `/docs/*`），所以 CI 无法交叉校验，
  guard 也没法管——改 TypeID 时要人工同步这里，别指望有东西提醒你。

## 4.7 类目主页的速查对比表（WikiCompare）

`structure.mts` 里写了 `compare: true` 的类目，`Layout.vue` 在它主页的正文之后挂 `WikiCompare.vue`：
把该类目下所有**有速查框**的条目横向拼成表，数据只读 `infobox.mts`，**没有任何单独维护的清单**。
目前只有装备开着；Boss 主页已经有更细的抗性表，不重复出。规则：

- 每组一张表，分组与宫格同一份（§3 的 `groups`）；组里只有一个条目时不出表；
- 列 = 组内**六成以上条目**都有的标签，按首次出现顺序；少数条目才有的属性留在条目页，
  否则一张表大半是「—」；
- 「获取 / 来源」「基础伤害 / 伤害」在组件里按别名合并，不动数据；
  「物品 ID」行只进速查框、不进对比表（组件里的 `HIDDEN`），内部 TypeID 拿来比没有意义；
- 带 `tier` 的格子和速查框一样渲染成稀有度色片；`.wiki-rarity` 定义在 `theme/css/widgets.css` §0，
  五处共用，**不要挪回任一组件的 `<style>`**（一加 scoped 其余几处就静默变灰）；
- 点表头排序：值开头的数字、`★` 个数、否则字符串；缺值行沉底。

想让某个属性可比，就让组里大半条目在速查框里用**同一个标签**写它。

## 4.8 本地搜索的中文分词

`search.mts` 给 MiniSearch 换了 tokenizer：连续汉字切成二元组（「焚天龙皇」→ 焚天 / 天龙 / 龙皇），
建索引与解析查询同一切法，所以「龙皇」能命中正文。默认切法按空格和标点，中文整句是一个词，
只有从句首开始的前缀才搜得到——此前站内搜索对中文基本不可用。

**这个函数会被 VitePress 序列化进站点数据、在浏览器里 `new Function` 还原**，
所以它必须自包含：不能引用文件里的其他变量或 import，正则写在函数体内。
`config.mts` 里的 `EDIT_LINK_PATTERN` 受同一条约束。

### 4.8.1 弹层是 fork，不是默认那份

`theme/components/WikiSearchBox.vue` 是 **vitepress 自带 `VPLocalSearchBox.vue` 的副本**。

换皮之前它靠 `config.mts` 里一条 Vite alias 顶替默认主题那份；现在默认主题整个不用了，
改由标签行里的搜索框 `WikiHeadSearch.vue` 直接 `import('./WikiSearchBox.vue')`。
两者的分工：**联想下拉**（`WikiHeadSearch`）打字即出，每页只占一条——名字里就有这几个字的条目排最前
（不用等索引下载完），后面接正文命中的页，副标题写是哪一节；
**弹层**只在回车且没选中候选时打开，当「完整结果页」用，带摘录与高亮。
`Ctrl+K` 开弹层、`/` 聚焦输入框这两个快捷键搬进了 `WikiHeadSearch`。

fork 相对上游的改动逐条写在**那个文件的头注释**里，不在这儿重复。要点：

- 索引加载搬到 `theme/composables/searchIndex.ts`，模块级缓存 + 首屏空闲预热
  （`Layout.vue` 的 `scheduleWarmup`）。上游把 `loadJSON` 写在 setup 的 `computedAsync` 里，
  而弹层是 `v-if` 挂载的，**每打开一次就重新解析一遍** 1 MB 索引。
- 预热分两档：弹层组件总是拉，索引只在连接不省流量时拉；鼠标移到搜索框上则强制拉全套。
  多数读者从不搜索，不该替他们决定下载 250 KB。
- 先 AND 后 OR（不足 5 条才用 OR 补齐）。二元组下 AND 约等于短语匹配。
- `ArrowUp` / `ArrowDown` 判 `isComposing`——上游只有 Enter 判了，中文输入法候选框
  开着时上下键会被结果列表抢走。

**升级 VitePress 时必须把上游同名组件重新 diff 一遍。**
`WikiSiteThemeWiringGuard` 用 fork 头部的 `UPSTREAM: vitepress@x.y.z` 与
`package-lock.json` 的实际版本对齐，版本一动就先红在那里。
`package.json` 因此把 `vitepress` 钉死在具体版本，并显式登记了 fork 用到的
`minisearch` / `mark.js` / `@vueuse/*`（原先靠 npm 提升的幽灵依赖）。

fork 的 scoped 样式里还留着七个 `--vp-*`，**不要逐条改写**（改了就没法再和上游 diff），
它们由 `theme/css/vp-bridge.css` 映射到本站令牌——那也是全站唯一允许给 `--vp-*` 赋值的地方。

**别再试 `options._render`**（2026-09-06 实测过）：索引器读的那一层拿不到它，
放探针进去重新构建，标记词根本不进索引；而且就算调得到也没用——markdown-it
渲染块级元素时本来就带换行，去标签后单元格已经隔开，不存在「跨单元格拼出假词」这回事。
理由完整记在 `search.mts` 头注释里。

## 4.9 逐页 SEO、编辑链接与 RSS

- `seo.mts`：`transformPageData` 从正文第一段抽 `description`（frontmatter 写了就用 frontmatter 的），
  并把「编辑此页」应指向的源文件写进 `frontmatter.editSource`——WikiContent 源文件或 `hubs/` 手写页，
  都没有的页（首页）隐藏编辑链接；`transformHead` 出 Open Graph、Twitter 卡片、canonical 与
  zh-CN ⇄ en 的 hreflang。
- `feed.mts`：`buildEnd` 生成 `dist/feed.xml`，条目是 catalog 里的每个版本页，日期取版本页
  「发布日期」小节，没写才退回 git 提交时间。
- 正式站是 **https://bossrushmod.pages.dev/**（Cloudflare Pages，构建环境设 `DEPLOY_TARGET=cloudflare`，base 为 `/`）。
  默认 base `/BossRushMod/` 只服务 `.github/workflows/deploy.yml` 仍在发布的 GitHub Pages 副本与本地构建。
  游戏内「在线 Wiki」按钮（`Integration/WikiUIManager.cs` 的 `ExternalWikiUrl`）与 README 指向同一个地址，改域名时三处一起改。
- 绝对地址前缀由 `seo.mts` 的 `siteUrl()` 决定：默认返回正式站 `WIKI_HOME_URL`，与本次构建的 base 无关，
  所以两种 base 的构建都出 sitemap / canonical / hreflang / RSS，且都指向正式站（GitHub Pages 副本的 canonical 指回正式站）；
  换域名设 `SITE_URL` 环境变量（含 base）。

## 4.10 实体链接的悬停预览（WikiRefPreview）

`entityLinkPlugin` 给每个实体链接加了 `data-brs-ref="<规范路径>"`；
`WikiRefPreview.vue` 由 `Layout.vue` 直接渲染（换皮后不再经过默认主题的 `layout-bottom` 插槽），
用**事件委托**监听整个文档的 hover / focus，浮出该条目速查框的缩略版
（前 5 行 + 「条目页还有 N 项」）。数据仍然只读 `infobox.mts`，
没配速查框的条目**不弹卡**，只当普通链接。

四条约束：

- **不要用 `<Transition>` 包这张卡。** Vue 的过渡靠双 `requestAnimationFrame`
  推进 enter/leave 状态机，而标签页一旦不可见（切后台、最小化、无头环境）
  rAF 就停摆，离场永远走不完，卡片会卡在屏幕上不消失。淡入用元素自己的
  CSS `animation`，`v-if` 一变 false 节点立刻消失。
- **只在 `(hover: hover) and (pointer: fine)` 的设备上启用。**
  触屏上 hover 是「点一下」的副作用，弹卡会挡住用户真正想点的链接。
- 卡片 `pointer-events: none`，否则它会挡住自己下面的链接。
- 键盘 focus 同样弹、Esc 关闭；滚动 / 缩放 / 路由切换立刻收起。

抽查（浏览器控制台）：

```js
const a = document.querySelector('[data-brs-ref]')
a.dispatchEvent(new MouseEvent('mouseover', { bubbles: true }))
// 250ms 后应有 .brs-peek；再 dispatch mouseout 应立刻消失
```

## 4.11 配图灯箱（WikiLightbox）

正文里三类配图块（`.brs-gallery` / `.brs-figure` / `.brs-icon`）与速查框顶上那枚大图
可以点开看大图，组件在 `theme/components/WikiLightbox.vue`，由 `Layout.vue` 直接渲染。

- **永不超过原始像素**。这是组件唯一一条硬规则：放大到超过原图只会得到一张更大的糊图，
  症结在产物尺寸不在展示尺寸（见 §5）。
- 切图前**先 `decode()` 再换**。正文图片是懒加载的，没进过视口的那些 `naturalWidth`
  是 0；直接读会按缩略图尺寸把灯箱打开（实测第二张会变成 143px）。
  弹层里那张图的 `@load` 再回写一次作为兜底。
- 图注里名字前面的小图标（`.brs-eref__icon`）不算可放大的图：它在链接里，点了该去那一页；
- 可点的图由 `css/widgets.css` §6 给 `cursor: zoom-in`，选择器和组件里的 `SELECTOR`
  **必须一一对应**，guard 会核对。
- **不覆盖**正文里的实体链接小图标与导航图标：那些是 20px 上下的功能贴图，
  没有更多细节，而且点它们应该跳转不是弹窗。
- 不用 `<Transition>`，理由同 §4.10 的悬停预览。

## 4.12 敌人抗性（承伤倍率）

数据只有 `docs/.vitepress/data/enemy-stats.json` 一份，由 `tools/build_wiki_enemy_stats.py` 生成并提交：
官方底模的 `elementFactor_*` / `buffResist` 取自官方 Wiki 生物图鉴快照
（`docs/reference/duckov-creatures-*.html`，local-only），本 Mod 的改动（血量、龙系的火焰补回、
幽灵女巫的灵伤归一、天空岛 ×1.5 与保底、潮闸镇 / 末班编组站的血量倍率……）读当前代码常量，
每个数的出处记在条目的 `refs` 里。三处展示都只读它：

- `WikiEnemyTable.vue`：各页的抗性表，摆在哪一节由 `data/enemy-tables.mts` 决定，
  `config.mts` 的 `enemyStatsSlotPlugin` 渲染期插入（sync 产物不变，同速查框的办法）；
  按**小节标题文字**定位，因为几张地图页的中英小节并不一一对应。
- `infobox.mts` 的 Boss 速查框：生命、抗性、弱点、免疫异常四行走 `enemyHealth()` / `enemyRows()`，不手写。
- WikiContent 里各 Boss 页「基础数据」的生命 / 抗性 / 弱点 / 免疫异常四行：生成器 `--write-content` 回写，
  游戏内那本书也能看到。**不要手改这几行**，改了守卫会红。

改了 Boss 血量、换了底模、改了天空岛倍率之后：

```bash
python tools/build_wiki_enemy_stats.py --write-content   # 需要本机有官方快照
python tests/WikiEnemyStatsGuard.py                      # 没有快照也能跑：逐条复核 refs 与生成行
```

游戏更新了官方敌人数值时，重新抓一份生物图鉴快照放进 `docs/reference/`，改生成器里的
`SNAPSHOT` / `SNAPSHOT_DATE` 再重跑。官方「游戏难度」对血量的影响反编译源里看不到（工厂方法的状态机没解出来），
表上只写代码里查得到的倍率。

## 4.13 配图、表格与列表的渲染期处理（figures.mts）

都只改 HTML，生成的 `.md` 一个字节不变：

- 构建时读 WebP 文件头，把真实宽高写到 `<img>` 上，懒加载时版面不跳；
- 单张小图（`.brs-icon`）和小节里的单张场景图挪到本节标题正下方，宽屏上靠右、文字绕着排；
  导语里的大图留在原处，机制图放到能看清字的宽度；
- 横图画廊按图的比例定格子（`--tile`），图标画廊按张数挑列数（`--cols`），每行尽量排满；
- 表格的列按内容长短标 `is-short` / `is-medium` / `is-wordy`（`theme/composables/tableColumns.ts`，
  对比表用同一份规则），窄屏上整张表横着滚，不会压成三四个字一行；
- 「- 1. …」换成编号列表，`**「朝阳」**出来` 这类挨着中文标点的加粗照常生效。

图放在哪一节写在 `WikiContent/illustrations.json`，游戏内那本书也读它。`at` 是小节序号（从 0 数），
`section` 是那一节的中文标题，两个都要写而且对得上：正文加一节、挪一节，后面的序号就整体错位，
图会静默跑到别的小节去（2026-12-25 三页查出 7 处），`WikiImageAssetGuard` 因此拿标题核对序号。

## 5. 图标

`structure.mts` 与 `infobox.mts` 的 `icon` 字段写的是
`scripts/image-manifest.json` 里的 **key**，不是路径。

- **缺图标不是错误**：`WikiIcon.vue` 会退化成按 key 稳定散列上色的首字母字牌，
  所以可以结构先行、图标后补。
- 正因为缺图标静默降级，**打错的 key 和还没出的图长得一模一样**。
  `WikiSiteStructureGuard.py` 因此要求每个 key 要么已在清单里，
  要么已在 `tools/gen_wiki_icons.py` 的 `ICONS` 待生成清单里。

**产物尺寸不得小于展示尺寸。** 浏览器把小图拉大是静默的，页面不报错、只是糊——
「有些图太糊」这条反馈就是这么来的：`.brs-icon` 在正文里按 205px 显示，
而图标产物一度只有 128px，一直在被拉伸。`tools/build_wiki_images.py` 顶部三个常量
（`PORTRAIT_MAX` / `POSTER_MAX` / `ICON_MAX`）就是这条纪律的落点，
`WikiSiteThemeWiringGuard` 把它们和 `css/content.css` 里 `.brs-icon` / `.brs-figure` /
`.brs-figure--diagram` 的 `max-width` 绑在一起核对（这几条规则必须顶格单独成块，guard 的正则认这个写法）。
改展示宽度或改产物尺寸时，两边一起想。

顺带：正文 markdown 图片由 `config.mts` 统一补 `loading="lazy" decoding="async"`。
图鉴那一页有 38 张图，漏了这条就是一开页把整组立绘全拉下来。

两个图片来源：

| 来源 | 生成工具 | 源图位置 |
| --- | --- | --- |
| 图鉴立绘、战役海报、建筑物品图标 | `tools/build_wiki_images.py` | `Assets/`（local-only） |
| 正文实体链接的物品图标（`items` 组） | `tools/build_wiki_images.py --only items` | `Assets/Items/`，清单在 `scripts/wiki-entities.json` |
| 地图卡片的实机截图（`covers` 组） | `tools/build_wiki_images.py --only covers` | `Assets/preview/`，游戏里「快速出发」用的预览图（local-only） |
| 站点导航小图标（`ui` 组） | `tools/gen_wiki_icons.py` | `Assets/wiki_icons/`（local-only） |

`items` 组用的就是游戏里的物品图标，和原版画风一致，不另画。行内小图标出 64px（`ITEM_ICON_MAX`），
同时当条目页图标用的（速查框按 128px 显示）登记在 `pageIcons`，按 `ICON_MAX` 出图。
`--only <组>` 只重转这一组、其余组按已有产物登记，避免换了 Pillow 版本后整批 WebP 字节都变。
收集品（500119 起）的新图还没画，暂不登记。

两者的 **WebP 产物与清单都要提交**：`Assets/` 被 `.gitignore` 挡着，
GitHub Actions 构建时看不到源图。`gen_wiki_icons.py` 额外写一份
`scripts/wiki-icons.json` 边车清单，`build_wiki_images.py` 读它登记 `ui` 组——
没有这份边车，别人重跑 `build_wiki_images.py` 会把 `ui` 组整个抹掉，
`WikiImageAssetGuard` 立刻红。

## 6. 常用命令

```bash
npm --prefix wiki-site run dev      # 本地预览（会先跑 sync）
npm --prefix wiki-site run build    # 构建，CI 跑的就是这条；产物含 sitemap.xml 与 feed.xml
npm --prefix wiki-site run test:navigation   # 真实 useWiki/withBase 的中英文与两种 base 路由回归
python tools/check_wiki_links.py            # 构建后核对链接与资源落点；根部署追加 --base /
SITE_URL=https://example.com/ npm --prefix wiki-site run build   # 换域名部署时给绝对地址用
python tools/build_wiki_images.py --check    # 只校验图片产物齐不齐
python tools/gen_wiki_icons.py --webp-only   # 不生图，只重出 WebP 与边车清单
python tools/build_wiki_theme_assets.py --check   # 只校验版式贴图与清单（不需要 Pillow）
python tools/run_guards.py --filter Wiki     # 跑全部 Wiki 相关 guard
npm --prefix wiki-site run preview           # 看构建产物（版式改动要按 1500 / 1366 / 900 / 375 四档各看一遍）
```

版式改动的目视清单（预览时逐档过）：网络顶栏 35px 固定、Logo 带 140px（背景图，
字标是无障碍隐藏的文本）、第一枚门户框顶上的草皮条、门户框与标签行的木纹/冰霜贴图、
页面底图的天空、当前类目默认展开、选中标签与内容面板连成一体、`h1` / `h2` 的双线不穿过
右浮的速查框、宽屏右栏的目录跟着滚动并标出读到哪一节、窄屏的目录收成一条、宽表格在框里横着滚而不撑破版心、
页尾 navbox → 分类栏 → 页脚三段齐全。
浅色皮肤在 URL 后加 `?skin-theme=Snow` 就能直接看，不用点菜单。
截整页图前先滚到底、等图都出来再拍：图片全是懒加载，直接拍会得到空框和偏小的页高，前后对比就不公平。

## 7. 相关 guard

| Guard | 管什么 |
| --- | --- |
| `WikiSiteStructureGuard.py` | 结构 / 页面 / 图标 key 三方一致，条目都归得进组，`cover` 在图片清单里 |
| `WikiChangelogTimelineGuard.py` | 每个版本中英都有日期与改动，每个大版本在更新日志总览里有一句话 |
| `WikiSiteThemeWiringGuard.py` | 速查框 / 位置提示 / 目录框三套渲染期注入的接线、灯箱与悬停预览挂载、zoom-in 光标、`markdown.headers`、正文图片懒加载、配图产物不小于展示尺寸、插进正文的组件都全局注册且插件先后正确、搜索弹层 fork 的直接 import 与上游版本、`cjkTokenize` 自包含、没有继承默认主题也没有引网络字体 |
| `WikiThemeTokensGuard.py` | 皮肤令牌的契约：引用的令牌都有定义、浅色皮肤覆盖齐全、`--brs-*` 已退场、`--vp-*` 只在桥接文件里赋值、稀有度规则没被搬进组件、`useWiki.ts` 不 import 组件 |
| `WikiThemeSwitchGuard.py` | 换肤的三方对齐（内联脚本 / `themes.mts` / `tokens.css`）与页脚的版式归属声明 |
| `WikiThemeAssetGuard.py` | 版式贴图的在场 / 归属 / 字节数 / 每套皮肤的下载预算，外加「没有网络字体」，以及三个生图脚本的角色风格串逐字一致 |
| `WikiA11yLandmarkGuard.py` | 每个 `<nav>` / `role="navigation"` 都有名字、`role="banner"` 唯一、aria 用到的词表键中英两份都在（见 §8.5） |
| `WikiImageAssetGuard.py` | 图片清单、产物、引用三者对得上；配图的小节序号与小节标题一致 |
| `WikiEntityRegistryGuard.py` | `wiki-entities.json` 每条的页面、图标、中英落点都在，名字不重复 |
| `WikiEnemyStatsGuard.py` | `enemy-stats.json` 的每个数仍等于代码常量、Boss 页生成行与产物一致、抗性表的目标小节中英都在、接线齐全 |
| `WikiCalloutSingleLineGuard.py` | `WikiContent` 的 callout 必须单行 |
| `ZombieModeMutantWikiGuard.py` | 丧尸模式页与生成产物逐字节一致（**改 `transformContent` 必须同步改它的 Python 镜像**） |
| `BossWikiGuideContentGuard.py` | Boss 攻略页内容约束 |

## 8. 版式与皮肤

`theme/css/` 的样式、Logo、纹理、徽标全部自制。
界面图标按 Tabler Icons（MIT）的线条口径自绘，内联成 data URI 当 CSS mask 用。

owner 2026-11-29 要求：站点、代码注释和文档里都不写「版式参照某站 / 净室重写 / 不含某方素材」这类声明。

DOM 的 id 与 class 一律沿用 MediaWiki 的原名（`#mw-panel` / `#mw-head` / `#content` /
`.mw-parser-output` / `.infobox` / `.navbox` / `.toc` / `.catlinks` / `table.terraria` /
`.i` …）。它们是通用名字，照抄的好处是 CSS 能逐条对着目标站的实现改，排错时不用做
心智转换。**例外**是几个被别处绑住的自有 class，改名会连带弄坏别的东西：
`.brs-gallery` / `.brs-figure` / `.brs-icon`（`sync-content.mjs` 写进 `.md`，产物被
`ZombieModeMutantWikiGuard` 逐字节比对）、`.brs-table-scroll`、`.brs-eref` 与
`data-brs-ref` / `data-tier`（悬停预览与稀有度上色的钩子）。

样式分十层，`theme/index.ts` 里的 import 顺序就是层叠顺序：

| 文件 | 管什么 |
| --- | --- |
| `css/tokens.css` | 全部 `--theme-*` / `--layout-*` / 字体令牌；`:root` 是默认皮肤 Overworld（深色），`html.theme-Snow` 是浅色 |
| `css/base.css` | 浏览器默认值。**没有**抄目标站那句 `* { outline: 0 }`——那会让键盘用户彻底看不见焦点，这里改成只在 `:focus-visible` 描边 |
| `css/icons.css` | Tabler 口径的图标，`--icon-*` + `.tw-icon--*`，用 CSS mask 上色，所以自动跟着皮肤走 |
| `css/vp-bridge.css` | **唯一**允许给 `--vp-*` 赋值的地方，只服务搜索弹层那个 fork |
| `css/layout.css` | 网格骨架与外壳：网络顶栏 / Logo 带 / 门户栏 / 标签行 / 内容面板 / 分类栏 / 页脚 |
| `css/content.css` | `.mw-parser-output` 里的一切：两栏、标题、目录框、提示框、表格、配图块、代码 |
| `css/widgets.css` | 稀有度、信息框、导航盒、条目卡、对比表表头、抗性表、更新日志时间线、悬停预览、灯箱、搜索联想 |
| `css/mainpage.css` | 首页 `#mainpage-wrapper` |
| `css/responsive.css` | 全部媒体查询集中在这里：≤1366 / ≤1100 / ≥1000 / ≤900 / ≤720 / ≤640 / ≤600 |
| `css/print.css` | 打印 |

**颜色一律走令牌，不写字面值。** 加一套皮肤三步，构件一个字不用改：

1. `css/tokens.css` 抄一段 `html.theme-<Name>` 覆盖块，把每个 `--theme-*` 填满；
2. `data/themes.mts` 的 `THEMES` 加一条 `{ name, view, label }`，`label` 是
   `useUiText.ts` 里的词条键；
3. `config.mts` 里 `SKIN_THEME_INIT` 那段内联脚本的主题表加一项。

三处漏一处都不会报错，只会「刷新丢皮肤」「菜单里选不到」或「类挂上了颜色没换」，
所以 `tests/WikiThemeSwitchGuard.py` 把它们绑在一起核对。

那段内联脚本必须**自包含**：它以字符串形式写进 HTML，拿不到模块作用域，引用任何
外部标识符都会在浏览器里直接抛错（和 `search.mts` 的 `cjkTokenize`、`config.mts` 的
`EDIT_LINK_PATTERN` 是同一条约束）。`config.mts` 也因此设了 `appearance: false`——
否则 VitePress 自带的 `check-dark-mode` 会和它抢 `<html>` 上的 `.dark`。

### 8.1 版式贴图

材质由 `theme/assets/` 下的七张图提供，由 `tools/build_wiki_theme_assets.py` 在本机产出，
清单（含字节数与所属皮肤）落在 `wiki-site/scripts/wiki-theme-assets.json`：

| 产物 | 皮肤 | 怎么来的 | 接在哪个令牌 |
| --- | --- | --- | --- |
| `sky-overworld.webp` / `sky-snow.webp` | 各一套 | 生图（1536×1024 → 裁 16:10 → WebP） | `--theme-site-background-image` |
| `wood.webp` / `frost.webp` | 各一套 | 生图 → 镜像四拼平铺 → 只留亮度起伏的半透明颗粒层 | `--theme-widget-texture` |
| `grass.png` / `grass-snow.png` | 各一套 | 程序化绘制（192×26，CSS 按 96×13 铺） | `--theme-top-background` |
| `logo.webp` | 两套共用 | 生图出徽记（风格串与图鉴立绘同源）+ Pillow 排字标 | `--theme-site-logo-image` |

三件事值得知道：

- **贴图是半透明的颗粒层，不是不透明的图。** 底色仍由 `--theme-panel-background`
  之类决定，所以同一张 `wood.webp` 铺在棕色面板上是木头、铺在浅蓝上是冰，
  换皮肤不会串色。做法是只保留源图的亮度起伏（比平均亮给白、暗给黑，偏离越多越不透明）。
- **平铺靠镜像四拼**，接缝两侧像素天然相等，永远不会有缝。代价是有对称感，
  所以图样越「像个东西」（冰花是典型）越要先柔化、再压低不透明度。
- **草皮条与字标不生图。** 13px 的草皮条：1024 的图缩下去只会糊成一条色带，
  程序化画又小又脆还能保证左右接缝对齐。字标：生图模型写不对字母。
- **徽记的 `STYLE` 与 `DUCK` 必须和 `tools/gen_codex_art.py` 逐字相同。**
  徽记、类目图标、图鉴立绘是同一批读者在同一个页面上看到的；风格串一分叉画风就打架
  （2026-09-07 试过给徽记单开一套赛璐璐平涂，摆在厚涂图标旁边一眼看出是两个世界，
  被 owner 打回）。`WikiThemeAssetGuard` 的检查 7 守着这两个常量三处一致。
  景（`SCENE_STYLE`）与材质（`TILE_STYLE`）是另一回事，它们不画角色，各自一套。
- **拟人鸭要在正面描述里反复点名 `ANTHROPOMORPHIC DUCK`**，
  写在 negative prompt 里挡不住模型把它画成人。
- **出图后先验背景是不是 `#ff00ff`。** 提示词里出现往暗里推的措辞
  （`gunmetal grey`、`out of the dark`）会盖过 `STYLE` 末尾那句色键要求，
  网关直接给黑底；这时候照抠不误，抠出来是一张**整体半透明**的图，
  没有任何报错，摆进 Logo 才看出不对。`generate_one()` 现在验四角，
  不是洋红就判这张废、留给断点续跑补。
- **字标要画两遍描边，外面那遍更宽。** 字与字之间是两条描边背靠背（14~19px），
  首尾字母的外缘只有一条（7px），一半的厚度差在「B」那道长直左竖上看着像被削平了
  （owner 报过）。外轮廓那一遍只加厚外缘，字缝里本来就是实心墨色，不受影响。

产物放 `theme/assets/`（**不要**放 `docs/public/images/`——那是 `WikiImageAssetGuard`
的地盘，没进 `image-manifest.json` 的 WebP 会被判成孤儿）。放这儿还有个好处：
Vite 会打哈希并自动补 `base` 前缀，根部署和子路径部署都不用改一个字；
小于 4 KB 的（两张草皮条）会被直接内联成 data URI，省两个请求。

浏览器只请求**当前皮肤真的用到**的 `url()`，所以预算是按皮肤算的：
单套 ≤ 600 KB、单张天空 ≤ 200 KB，现状 Overworld / Snow 各约 100 KB。
`tests/WikiThemeAssetGuard.py` 守着在场、归属、字节数与预算四件事，
归属以 `tokens.css` 里级联解出来的实际值为准，不认清单里手写的。

五张源图（天空 ×2、木纹、冰霜、徽记）都在 `Assets/wiki_theme/`，是 local-only 的
（`Assets/` 被 `.gitignore` 挡着），重出要走生图网关。
别人机器上没有源图也能校验，因为 guard 只读产物大小和清单。

### 8.4 下拉的 Esc：CSS 开、JS 关

「更多」（`#p-cactions`）与「外观」（`#p-appearance`）两个下拉照抄 Vector-legacy，
开合全靠 CSS 的 `:hover` / `:focus-within`——零状态、SSR 就位、鼠标体验和目标站一致。
但**纯 CSS 关不掉 Esc**：焦点还在下拉里，`:focus-within` 就还是真。

缺口由 `composables/useDropdownDismiss.ts` 补，两个下拉共用一份：

- Esc → 把焦点送回标题按钮（WAI-ARIA 对菜单的期待），同时挂 `is-dismissed`；
- `focusout` 且新焦点不在下拉内 → 清掉 `is-dismissed`，否则下次 Tab 进来打不开；
- 标题按钮的 `click` → 也清掉，让按过 Esc 之后鼠标还能正常打开。

**压制规则的选择器必须带容器前缀**（`#mw-head …` / `.wgg-netbar …`）：
裸类名的特指度比展开规则里那条 `#mw-head …:focus-within` 低一档，压不住，
表现是「类挂上了、菜单没关」。`WikiSiteThemeWiringGuard` 的检查 13 守这一整条链，
而且是按**解构出来的别名**去核模板接线的——只查「名字出现过」的话，
文档注释里提一句就能骗过去（反向验证实测）。

### 8.5 无障碍：地标要有名字，颜色要够对比

2026-09-08 用 Lighthouse + axe 扫过一遍，四项都是 100、axe 零违规。
维持这个状态只要记住四条，它们都**不会**在构建或控制台里报出来：

- **每个 `<nav>` / `role="navigation"` 都要带 `aria-label`。** 左栏十几个门户框、
  目录框、页尾导航盒全是导航地标；没有名字的话，读屏器的地标列表里它们
  一律叫「导航」，读者没法挑，这份列表就废了。新增门户框时最容易漏——
  `tests/WikiA11yLandmarkGuard.py` 守着这条（它当初就抓到了 axe 扫不到的
  `#p-more`，那枚 `<nav>` 只在 ≤1366 显示）。
- **`role="banner"` 全站只能有一个**，就是 Logo 带 `#p-logo`。顶上那条
  `#wgg-netbar` 是站点工具的**导航条**，不是 banner——它曾经写成 `<header>`，
  于是和 Logo 带凑成两个 banner；把 banner 摘给顶栏又会让 Logo 带变成
  「不属于任何地标的内容」。两头都错过，现在的分工是对的。
- **对比度按 4.5 算，且要按「等效底色」算。** 提示框的底是半透明色调罩在内容底上，
  20% 时黄色只有 4.19；降到 14% 才够。稀有度色同理，改这些值前先算一遍；
  粉和紫在提示框里仍然不够，那里换用更亮的 `--theme-rarity-5-tinted` / `-6-tinted`。
- **可点目标至少 24×24（WCAG 2.2）**，相邻的两个还要留得开——搜索框和它右边
  那枚放大镜就是这么一对，行高抬到 26（总高 28）才过。

复跑（工具装在临时目录，不进仓库依赖）：

```bash
mkdir -p /tmp/a11y && cd /tmp/a11y && npm init -y && npm i lighthouse axe-core
npm --prefix wiki-site run build && npm --prefix wiki-site run preview -- --port 5399
CHROME_PATH="/path/to/chrome" node /tmp/a11y/node_modules/lighthouse/cli/index.js \
  http://localhost:5399/BossRushMod/ --preset=desktop --output=json --output-path=lh.json --quiet
```

axe 直接在页面里跑：把 `axe.min.js` 用 `<script src>` 注进去（跨域脚本不受 CORS 限制），
然后 `await axe.run(document, { resultTypes: ['violations'] })`。
**要在 `vitepress preview` 的生产构建上跑**，dev server 的 HMR 中间态会给出假结论。

## 9. 不再有的东西

换皮之后这几样按目标站的做法**取消**了，不是漏做：

- VitePress 自带的顶栏 / 侧边栏 / 目录（改成门户框栏 + 标签行 + 右栏里自绘的 `.toc`）；
- 正文底部的「上一篇 / 下一篇」（同类导航由页尾的 navbox 承担；只有版本页留着上一版 / 下一版）；
- 首页那个大搜索框（搜索入口统一在标签行右侧）；
- Google Fonts 三族（正文 Helvetica、标题 Verdana，中文交给系统字体，与目标站中文版
  的实际渲染同一口径）。这一项加上不再打包默认主题，产物少了 14 个 woff2、
  3 条外链，样式表从 147 KB 降到 85 KB（含内联的两张草皮条），
  换来的版式贴图每套皮肤约 100 KB。
