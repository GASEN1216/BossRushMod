/**
 * structure.mts — 站点结构的唯一事实源。
 *
 * 在此之前，站点结构散在三处：config.mts 里两份手写侧边栏（中/英各一份）、
 * 首页 index.md 里的 features、以及各索引页正文里的人肉清单。加一个条目要改三处，
 * 漏一处就出现「侧栏有、首页没有」这类不一致。
 *
 * 现在只维护本文件：
 *   - config.mts        由 CATEGORIES 生成 nav 与 sidebar；
 *   - WikiHome.vue      由 CATEGORIES 生成首页门户宫格；
 *   - WikiCardGrid.vue  由 CATEGORIES 生成类目主页的条目宫格；
 *   - WikiNavbox.vue    由 CATEGORIES 生成页尾的同类导航；
 *   - WikiContentSub    由 CATEGORIES 反查当前页所属类目。
 *
 * 与 WikiContent/catalog.tsv 的关系：
 *   catalog.tsv 是**游戏内 Wiki 书**的目录，同时决定 sync-content.mjs 生成哪些页面。
 *   本文件是**在线站**的导航结构，两边条目应当一一对应——由
 *   tests/WikiSiteStructureGuard.py 双向校验（缺页 / 多页 / 图标失配都会红）。
 *   更新日志不在本文件里：它有 46+ 条且按版本号自动排序，仍由 config.mts 读 catalog 生成。
 *
 * icon 字段：
 *   写的是 wiki-site/scripts/image-manifest.json 里的 key，不是路径。
 *   缺图标不算错——WikiIcon.vue 会退化成首字母字牌，
 *   所以可以先把结构填全，图标后补。
 */

export type Locale = 'zh' | 'en'

export interface WikiEntry {
  /** 不带语言前缀的站内路径，例如 '/bosses/dragon-king' */
  path: string
  zh: string
  en: string
  /** image-manifest.json 里的图标 key；缺省时退化为首字母字牌 */
  icon?: string
  /** 卡片上的一句话说明，尽量短 */
  blurbZh?: string
  blurbEn?: string
  /** 卡片右上角的小徽标：武器类型、难度星级等 */
  tagZh?: string
  tagEn?: string
  /** 实机截图：image-manifest.json 里 covers 组的 key。有它的条目在宫格里出大图卡片 */
  cover?: string
  /** 归到所属类目 groups 里的哪一组；不写就按速查框眉标的第一段认 */
  group?: string
}

/** 类目内的分组：类目主页的宫格、页尾导航和对比表共用一份，顺序就是展示顺序。 */
export interface WikiGroup {
  id: string
  zh: string
  en: string
}

export interface WikiCategory {
  id: string
  /** 类目主页路径 */
  path: string
  zh: string
  en: string
  icon: string
  blurbZh: string
  blurbEn: string
  groups?: WikiGroup[]
  /** 主页底部出速查对比表，每组一张。没有同类数据可比、或页面里已有更细的表，就不写 */
  compare?: boolean
  entries: WikiEntry[]
}

export const CATEGORIES: WikiCategory[] = [
  {
    id: 'getting-started',
    path: '/getting-started/overview',
    zh: '入门',
    en: 'Getting Started',
    icon: 'cat-start',
    blurbZh: '订阅、开局、第一张船票',
    blurbEn: 'Subscribe, launch, buy your first ticket',
    entries: [
      {
        path: '/getting-started/overview',
        zh: 'Mod 简介',
        en: 'Mod Overview',
        icon: 'cat-start',
        blurbZh: '把鸭科夫变成 Boss 竞技场的大型 Mod',
        blurbEn: 'The mod that turns Duckov into a boss arena',
      },
      {
        path: '/getting-started/installation',
        zh: '安装与启用',
        en: 'Installation',
        icon: 'start-install',
        blurbZh: '四步搞定，比泡面还简单',
        blurbEn: 'Four steps, faster than instant noodles',
      },
      {
        path: '/getting-started/first-steps',
        zh: '新手上路',
        en: 'First Steps',
        icon: 'start-firstrun',
        blurbZh: '买船票、选地图、第一次撤离',
        blurbEn: 'Buy a ticket, pick a map, extract alive',
      },
    ],
  },
  {
    id: 'game-modes',
    path: '/game-modes/',
    zh: '游戏模式',
    en: 'Game Modes',
    icon: 'cat-modes',
    blurbZh: '八种模式，从休闲竞技场到地狱级追猎',
    blurbEn: 'Eight modes, from casual arena to hell-tier hunts',
    entries: [
      {
        path: '/game-modes/',
        zh: '模式总览',
        en: 'Mode Overview',
        icon: 'cat-modes',
        blurbZh: '八种模式对照与入场优先级',
        blurbEn: 'All eight modes and how entry priority works',
      },
      {
        path: '/game-modes/standard',
        zh: '标准 BossRush',
        en: 'Standard BossRush',
        icon: 'mode-standard',
        blurbZh: '买张船票进去打，最经典的一档',
        blurbEn: 'Buy a ticket and fight — the classic run',
        tagZh: '★★☆☆☆',
        tagEn: '★★☆☆☆',
      },
      {
        path: '/game-modes/infinite-hell',
        zh: '无间炼狱',
        en: 'Infinite Hell',
        icon: 'mode-hell',
        blurbZh: '无限波次，Boss 越打越强',
        blurbEn: 'Endless waves, bosses scale forever',
        tagZh: '★★★★☆',
        tagEn: '★★★★☆',
      },
      {
        path: '/game-modes/mode-d',
        zh: '白手起家',
        en: 'From Scratch',
        icon: 'mode-scratch',
        blurbZh: '裸装入场，靠随机掉落一路逆袭',
        blurbEn: 'Enter naked, climb back up on random loot',
        tagZh: '★★★☆☆',
        tagEn: '★★★☆☆',
      },
      {
        path: '/game-modes/mode-e',
        zh: '划地为营',
        en: 'Faction War',
        icon: 'mode-faction',
        blurbZh: '选阵营、拉帮派，满地图混战',
        blurbEn: 'Pick a faction and start a map-wide brawl',
        tagZh: '★★★☆☆',
        tagEn: '★★★☆☆',
      },
      {
        path: '/game-modes/mode-f',
        zh: '血猎追击',
        en: 'Blood Hunt',
        icon: 'mode-bloodhunt',
        blurbZh: '进场就掉血，不杀 Boss 就死',
        blurbEn: 'You bleed on entry — kill or die',
        tagZh: '★★★★★',
        tagEn: '★★★★★',
      },
      {
        path: '/game-modes/mode-g',
        zh: '宿命回响',
        en: 'Fate Echo',
        icon: 'mode-fate',
        blurbZh: '九波三幕，专门反制你的打法',
        blurbEn: 'Nine waves that learn and counter your build',
        tagZh: '★★★★★',
        tagEn: '★★★★★',
      },
      {
        path: '/game-modes/zombie-mode',
        zh: '末日丧尸模式',
        en: 'Zombie Mode',
        icon: 'mode-zombie',
        blurbZh: '独立的 Roguelite 生存，无尽尸潮',
        blurbEn: 'Standalone roguelite survival vs endless hordes',
        tagZh: '★★★★☆',
        tagEn: '★★★★☆',
      },
      {
        path: '/game-modes/mode-h',
        zh: '百战留痕',
        en: 'Black Market Duck Cup',
        icon: 'mode-cup',
        blurbZh: '你不下场：签斗士、看盘口、下注',
        blurbEn: 'You never fight — you sign, bet, and call the odds',
        tagZh: '★★★☆☆',
        tagEn: '★★★☆☆',
      },
    ],
  },
  {
    id: 'bosses',
    path: '/bosses/',
    zh: 'Boss',
    en: 'Bosses',
    icon: 'cat-bosses',
    blurbZh: '原创 Boss 与独立挑战，各有技能与专属掉落',
    blurbEn: 'Original bosses and standalone challenges with unique drops',
    groups: [
      { id: 'arena', zh: '竞技场与常规地图', en: 'Arena and regular maps' },
      { id: 'solo', zh: '独立挑战', en: 'Standalone challenge' },
      { id: 'surge', zh: '岚潮外溢之后', en: 'After the Storm Surge' },
    ],
    entries: [
      {
        path: '/bosses/',
        zh: 'Boss 总览',
        en: 'Boss Overview',
        icon: 'cat-bosses',
        blurbZh: '在哪遇到、怎么筛掉、相关成就',
        blurbEn: 'Where they spawn, how to filter, related feats',
      },
      {
        path: '/bosses/dragon-descendant',
        zh: '龙裔遗族',
        en: 'Dragon Descendant',
        icon: 'dragondescendant',
        group: 'arena',
        blurbZh: '入门级自定义 Boss，半血假死狂暴',
        blurbEn: 'Entry-tier boss — fakes death at half HP, then rages',
        tagZh: '500 血',
        tagEn: '500 HP',
      },
      {
        path: '/bosses/dragon-king',
        zh: '焚天龙皇',
        en: 'Skyburner Dragon Lord',
        icon: 'boss_dragonking',
        group: 'arena',
        blurbZh: '最终 Boss，8 种技能、双阶段，毕业装来源',
        blurbEn: 'Final boss — 8 skills, two phases, endgame drops',
        tagZh: '800 血',
        tagEn: '800 HP',
      },
      {
        path: '/bosses/phantom-witch',
        zh: '幽灵女巫',
        en: 'Phantom Witch',
        icon: 'boss_phantomwitch',
        group: 'arena',
        blurbZh: '隐身闪现 + 诅咒领域 + 召唤亡灵',
        blurbEn: 'Blinks, curses the ground, raises the dead',
        tagZh: '1000 血',
        tagEn: '1000 HP',
      },
      {
        path: '/bosses/eclipse-bloom',
        zh: '蚀日花冠',
        en: 'Eclipse Bloom',
        icon: 'bossrush_eclipsebloom_name',
        group: 'solo',
        blurbZh: '杰夫引导前往 37 号实验区（兼容 Boss 池亦出），击碎四瓣破防',
        blurbEn: 'Jeff leads you to Experimental Area 37 (also in Boss pool); break four petals',
        tagZh: '独立挑战',
        tagEn: 'Standalone',
      },
      {
        path: '/bosses/storm-envoys',
        zh: '三只岚使',
        en: 'The Three Storm Envoys',
        icon: 'sc-envoy-anchor',
        group: 'surge',
        blurbZh: '沉锚、脱轨、长帆，各带一把兵器和一件信物',
        blurbEn: 'Sunken Anchor, Derailed and Longsail, each with a weapon and a keepsake',
        tagZh: '岚潮',
        tagEn: 'Storm Surge',
      },
      {
        path: '/bosses/stormlord',
        zh: '岚君',
        en: 'The Stormlord',
        icon: 'sc-stormlord',
        group: 'surge',
        blurbZh: '望月川上空的风暴龙，16 招',
        blurbEn: 'A storm dragon over Moonwatch Vale with 16 moves',
        tagZh: '岚潮',
        tagEn: 'Storm Surge',
      },
    ],
  },
  {
    id: 'equipment',
    path: '/equipment/',
    zh: '装备',
    en: 'Equipment',
    icon: 'cat-equipment',
    blurbZh: '52 件原创武器、图腾、头甲与配件',
    blurbEn: '52 original weapons, totems, armor pieces and attachments',
    groups: [
      { id: 'melee', zh: '近战武器', en: 'Melee weapons' },
      { id: 'gun', zh: '枪械', en: 'Guns' },
      { id: 'set', zh: '套装', en: 'Armor sets' },
      { id: 'totem', zh: '图腾', en: 'Totems' },
      { id: 'mod', zh: '配件', en: 'Attachments' },
      { id: 'island', zh: '天空岛', en: 'Sky Islands' },
    ],
    compare: true,
    entries: [
      {
        path: '/equipment/',
        zh: '装备总览',
        en: 'Equipment Overview',
        icon: 'cat-equipment',
        blurbZh: '全家福、获取路线与选装建议',
        blurbEn: 'The full lineup, drop routes, and what to pick',
      },
      {
        path: '/equipment/phantom-scythe',
        zh: '噬魂挽歌',
        en: "Soulreaper's Requiem",
        icon: 'eq-phantom-scythe',
        blurbZh: '幽灵大镰，普攻叠诅咒减速',
        blurbEn: 'Spectral scythe that stacks slowing curses',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/dragon-set',
        zh: '龙裔套装',
        en: 'Dragon Set',
        icon: 'eq-dragon-set',
        blurbZh: '火伤转治疗 + 3 米冲刺的过渡装',
        blurbEn: 'Fire-to-heal plus a 3 m dash — the mid-game set',
        tagZh: '套装',
        tagEn: 'Set',
      },
      {
        path: '/equipment/dragon-king-set',
        zh: '龙皇套装',
        en: 'Dragon Lord Set',
        icon: 'eq-dragon-king-set',
        blurbZh: '6 米二段冲刺 + 熔浆尾迹的毕业装',
        blurbEn: 'Double 6 m dash with a magma trail — endgame set',
        tagZh: '套装',
        tagEn: 'Set',
      },
      {
        path: '/equipment/flight-totem',
        zh: '腾云驾雾图腾',
        en: 'Cloud Soar I',
        icon: 'eq-flight-totem',
        blurbZh: '装上就能飞，消耗体力滑翔',
        blurbEn: 'Equip and fly — glide while stamina lasts',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/reverse-scale',
        zh: '逆鳞',
        en: 'Reverse Scale',
        icon: 'eq-reverse-scale',
        blurbZh: '濒死回半血 + 棱彩弹反击，一次性',
        blurbEn: 'One-shot lifesaver: half HP back plus a prism volley',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/astral-staff',
        zh: '星阙',
        en: 'Astral Staff',
        icon: 'it-astral-staff',
        blurbZh: '冠军专属光棍，三段棍势与重击',
        blurbEn: 'Champion staff of light with three Focus finishers',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/roll-call-ledger',
        zh: '教导主任的点名册',
        en: "Headmaster's Roll-Call Ledger",
        icon: 'eq-roll-call-ledger',
        blurbZh: '轮流点名三名敌人，全员到齐一起追伤',
        blurbEn: 'Call three different enemies to trigger a group strike',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/pass-the-bomb',
        zh: '甩锅许可证',
        en: 'License to Pass the Buck',
        icon: 'it-pass-the-bomb',
        blurbZh: '五秒炸弹随攻击转手，小心对方把锅甩回来',
        blurbEn: 'A five-second bomb follows each hit; watch for the return pass',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/reload-metronome',
        zh: '钟守节拍器',
        en: "Bell Keeper's Metronome",
        icon: 'it-reload-metronome',
        blurbZh: '抓准换弹节拍，由钟守以贝壳兑换',
        blurbEn: 'Time your reload; trade seashells with the Bell Keeper',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/silence-bell',
        zh: '止语钟罩',
        en: 'Hushbell Ward',
        icon: 'it-silence-bell',
        blurbZh: '先替你挨打的铜钟护罩，静下来就自己回满',
        blurbEn: 'A bronze ward that takes hits first and refills when things go quiet',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/empty-magazine-mine',
        zh: '空仓地雷盒',
        en: 'Empty-Mag Mine Box',
        icon: 'it-empty-magazine-mine',
        blurbZh: '打空弹匣，在脚下留下延时地雷',
        blurbEn: 'Empty the magazine to leave a delayed mine at your feet',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/halberd',
        zh: '焚皇断界戟',
        en: "Skyburner Dragon Lord's Halberd",
        icon: 'eq-halberd',
        blurbZh: '三连击 + 地面炸裂的近战大杀器',
        blurbEn: 'Three-hit combo that cracks the ground open',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/dragon-breath',
        zh: '龙息',
        en: "Dragon's Breath",
        icon: 'eq-dragon-breath',
        blurbZh: '能叠灼烧的火焰枪',
        blurbEn: 'Flame gun that stacks burn',
        tagZh: '枪械',
        tagEn: 'Gun',
      },
      {
        path: '/equipment/dragon-cannon',
        zh: '焚天龙铳',
        en: 'Skyburner Dragon Cannon',
        icon: 'eq-dragon-cannon',
        blurbZh: '17 种弹药改写成不同龙焰弹幕',
        blurbEn: '17 ammo types rewritten into distinct dragonfire patterns',
        tagZh: '枪械',
        tagEn: 'Gun',
      },
      {
        path: '/equipment/zhurong-flamethrower',
        zh: '祝融喷火器',
        en: 'Zhurong Flamethrower',
        icon: 'it-zhurong-flamethrower',
        blurbZh: '吃两种能量弹的喷火器，腰射铺火、瞄准远喷',
        blurbEn: 'Runs on both energy cells: fan fire from the hip, jet it far when aimed',
        tagZh: '枪械',
        tagEn: 'Gun',
      },
      {
        path: '/equipment/deagle-spin-module',
        zh: '沙鹰刺客模组',
        en: 'Desert Eagle Assassin Module',
        icon: 'it-deagle-spin-module',
        blurbZh: '沙漠之鹰一发一转，爆头 114',
        blurbEn: 'One shot, one spin, 114 on a headshot',
        tagZh: '配件',
        tagEn: 'Attachment',
      },
      {
        path: '/equipment/storm-arms',
        zh: '岚使的兵器与望月',
        en: 'Envoy Arms & Moonwatcher',
        icon: 'it-moonwatcher',
        group: 'gun',
        blurbZh: '锚链炮、道钉连弩、帆刃和望月，各会一招',
        blurbEn: 'A chain, a railway, a sail and an eye',
        tagZh: '武器',
        tagEn: 'Weapons',
      },
      {
        path: '/equipment/moonsquall-set',
        zh: '月岚套',
        en: 'Moonsquall Set',
        icon: 'it-moonsquall-helm',
        blurbZh: '8 级头甲，胸口一轮月亮',
        blurbEn: 'Level 8 armor with a moon in the chest',
        tagZh: '套装',
        tagEn: 'Set',
      },
      {
        path: '/equipment/moonfold',
        zh: '折月',
        en: 'Moonfold',
        icon: 'it-moonfold',
        blurbZh: '九道折痕，踩着龙影一道道飞回去',
        blurbEn: 'Nine folds, then ride them all back',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/frostmourne',
        zh: '霜之哀伤',
        en: 'Frostmourne',
        icon: 'eq-frostmourne',
        blurbZh: '冰属性大剑，一次召 5 只亡灵',
        blurbEn: 'Ice greatsword that raises five undead',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/viper-dagger',
        zh: '毒蛇匕首',
        en: 'Viper Dagger',
        icon: 'eq-viper-dagger',
        blurbZh: '连击叠 5 层毒素，满层爆发追伤',
        blurbEn: 'Stack five venom charges, then burst',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/summon-staff',
        zh: '召唤法杖',
        en: 'Summoning Staff',
        icon: 'eq-summon-staff',
        blurbZh: '召唤 3 只灵魂战士分摊仇恨',
        blurbEn: 'Summons three soul warriors to soak aggro',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/energy-shield',
        zh: '能量盾',
        en: 'Energy Shield',
        icon: 'eq-energy-shield',
        blurbZh: '正面受击，把部分伤害转回血量',
        blurbEn: 'Converts part of frontal damage back into health',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/residual-sun-shield',
        zh: '残日盾片',
        en: 'Residual Sun Shield Shard',
        icon: 'it-residual-sun-shield',
        blurbZh: '翻滚展开正面护盾，成功阻挡后余晖反击',
        blurbEn: 'Dodge into a frontal guard, block to charge a riposte',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/frost-spear',
        zh: '冰霜长矛',
        en: 'Frost Spear',
        icon: 'eq-frost-spear',
        blurbZh: '攻击距离长，命中必冻',
        blurbEn: 'Long reach, guaranteed freeze on hit',
        tagZh: '近战',
        tagEn: 'Melee',
      },
      {
        path: '/equipment/thunder-ring',
        zh: '雷电戒指',
        en: 'Thunder Ring',
        icon: 'eq-thunder-ring',
        blurbZh: '受击蓄力，满层放雷电爆发',
        blurbEn: 'Charges when hit, then discharges lightning',
        tagZh: '图腾',
        tagEn: 'Totem',
      },
      {
        path: '/equipment/frost-set',
        zh: '霜冠套装',
        en: 'Frost Set',
        icon: 'eq-frost-set',
        blurbZh: '冰伤转治疗 + 击杀冰葬 + 反击冻结',
        blurbEn: 'Ice heals, frost-nova kills, freezing riposte',
        tagZh: '套装',
        tagEn: 'Set',
      },
      {
        path: '/equipment/thunder-set',
        zh: '雷神套装',
        en: 'Thunder Set',
        icon: 'eq-thunder-set',
        blurbZh: '电伤转治疗 + 击杀引雷 + 反击雷击',
        blurbEn: 'Shock heals, chain-lightning kills, AoE riposte',
        tagZh: '套装',
        tagEn: 'Set',
      },
      {
        path: '/equipment/sky-island-starworks-gear',
        zh: '星工装备',
        en: 'Starworks Gear',
        icon: 'eq-sky-island-starworks-gear',
        blurbZh: '天空岛头目与岛主身上穿的，倒下按权重留一件',
        blurbEn: 'Worn by Sky Island bosses; each fall leaves one piece',
        tagZh: '天空岛',
        tagEn: 'Sky Island',
      },
      {
        path: '/equipment/sky-island-lords-gear',
        zh: '岛主装备',
        en: 'Island Lord Gear',
        icon: 'eq-sky-island-lords-gear',
        blurbZh: '悬根猎首与穗镰身上的两套，倒下必留一件',
        blurbEn: 'Two sets worn by Sky Island lords; each fall leaves one piece',
        tagZh: '天空岛',
        tagEn: 'Sky Island',
      },
      {
        path: '/equipment/sky-island-chiefs-gear',
        zh: '头目装备',
        en: 'Island Chief Gear',
        icon: 'eq-sky-island-chiefs-gear',
        blurbZh: '七位头目各穿一件，倒下三到四成留下',
        blurbEn: 'One piece per Sky Island chief; a 30–40% drop',
        tagZh: '天空岛',
        tagEn: 'Sky Island',
      },
    ],
  },
  {
    id: 'items',
    path: '/items/',
    zh: '物品',
    en: 'Items',
    icon: 'cat-items',
    blurbZh: '40 多种自定义物品：船票、礼物、工事',
    blurbEn: '40+ custom items — tickets, gifts, fortifications',
    entries: [
      {
        path: '/items/',
        zh: '物品总览',
        en: 'Item Overview',
        icon: 'cat-items',
        blurbZh: '全部自定义物品的分类索引',
        blurbEn: 'A categorised index of every custom item',
      },
      {
        path: '/items/key-items',
        zh: '入场与功能物品',
        en: 'Entry & Utility Items',
        icon: 'item-key',
        blurbZh: '船票、营旗、信物等进场凭证',
        blurbEn: 'Tickets, banners, relics and other entry items',
      },
      {
        path: '/items/npc-items',
        zh: 'NPC 相关物品',
        en: 'NPC Items',
        icon: 'item-npc',
        blurbZh: '钻石、戒指、图纸——送礼与召唤',
        blurbEn: 'Diamonds, rings, blueprints — gifts and summons',
      },
      {
        path: '/items/consumables',
        zh: '消耗品',
        en: 'Consumables',
        icon: 'item-consumable',
        blurbZh: '安神滴剂等活动限定好感度道具',
        blurbEn: 'Event-limited affinity boosters and one-shot aids',
      },
      {
        path: '/items/mode-items',
        zh: '模式专属物品',
        en: 'Mode-Exclusive Items',
        icon: 'item-mode',
        blurbZh: '划地为营的工事与路障，商人有售',
        blurbEn: 'Faction War fortifications, sold by the trader',
      },
    ],
  },
  {
    id: 'npcs',
    path: '/npcs/',
    zh: 'NPC',
    en: 'NPCs',
    icon: 'cat-npcs',
    blurbZh: '三位基地伙伴与外域永久居民：打铁、治病、搬家与羁绊',
    blurbEn: 'Three base companions plus island and raid residents',
    groups: [{ id: 'npc', zh: 'NPC', en: 'NPCs' }],
    entries: [
      {
        path: '/npcs/',
        zh: 'NPC 总览',
        en: 'NPC Overview',
        icon: 'cat-npcs',
        blurbZh: '三位基地伙伴与晴岚群岛居民的分工与解锁',
        blurbEn: 'Companions, island residents, and how they unlock',
      },
      {
        path: '/npcs/goblin',
        zh: '叮当',
        en: 'Dingdang',
        icon: 'npc-goblin',
        blurbZh: '哥布林工匠——重铸、词缀锻造',
        blurbEn: 'Goblin smith — reforging and affix work',
        tagZh: '工匠',
        tagEn: 'Smith',
      },
      {
        path: '/npcs/nurse',
        zh: '羽织',
        en: 'Yu Zhi',
        icon: 'npc-nurse',
        blurbZh: '护士——治疗、复活与野战诊所',
        blurbEn: 'Nurse — healing, revives, and a field clinic',
        tagZh: '护士',
        tagEn: 'Nurse',
      },
      {
        path: '/npcs/courier',
        zh: '阿稳',
        en: 'Awen',
        icon: 'npc-courier',
        blurbZh: '快递员——随叫随到的移动仓库',
        blurbEn: 'Courier — a walking stash, on call anywhere',
        tagZh: '快递',
        tagEn: 'Courier',
      },
      {
        path: '/systems/affinity-marriage',
        zh: '好感度与婚姻',
        en: 'Affinity & Marriage',
        icon: 'sys-marriage',
        group: 'npc',
        blurbZh: '10 级好感、送礼、约会与结婚',
        blurbEn: 'Ten affinity tiers, gifts, dates, and weddings',
      },
    ],
  },
  {
    id: 'maps',
    path: '/maps/',
    zh: '地图',
    en: 'Maps',
    icon: 'cat-maps',
    blurbZh: '9 张竞技场地图、天空岛探索旅程、潮闸镇、末班编组站、望月川与万间',
    blurbEn: 'Nine arena maps, a journey through the Sky Islands, Tidegate, Last Shift Yard, Moonwatch Vale and The Myriad',
    groups: [
      { id: 'raid', zh: '独立出击地图', en: 'Standalone raid maps' },
      { id: 'vale', zh: '望月川分篇', en: 'Moonwatch Vale in detail' },
      { id: 'myriad', zh: '万间分篇', en: 'The Myriad in detail' },
    ],
    entries: [
      {
        path: '/maps/',
        zh: '地图总览',
        en: 'Map Overview',
        icon: 'cat-maps',
        blurbZh: '9 张地图的可用模式与特点',
        blurbEn: 'Which modes each of the nine maps supports',
      },
      {
        path: '/maps/sky-island',
        zh: '天空岛 · 晴岚群岛',
        en: 'Sky Islands · Qinglan',
        icon: 'it-homecoming-badge',
        group: 'raid',
        cover: 'cover-sky-island',
        blurbZh: '修复航标、寻找旧信，让归航钟再次响起',
        blurbEn: 'Restore the beacons, find the old letter and ring the homecoming bell',
      },
      {
        path: '/maps/tidegate',
        zh: '潮闸镇',
        en: 'Tidegate',
        icon: 'sc-tidegate-watch',
        group: 'raid',
        cover: 'cover-tidegate',
        blurbZh: '跟着潮水搜刮，开闸取回沉没金库里的怀表',
        blurbEn: 'Loot with the tide, lift the gate and recover the watch from the sunken vault',
      },
      {
        path: '/maps/last-shift-yard',
        zh: '末班编组站',
        en: 'Last Shift Yard',
        icon: 'sc-lastshift-stub',
        group: 'raid',
        cover: 'cover-last-shift-yard',
        blurbZh: '从仓库区剪票上车，扳道岔挑战场，替余响找回没人来领的末班票',
        blurbEn: 'Board from the warehouse, pick your battlefield with the switch, and find the ticket nobody came for',
      },
      {
        path: '/maps/moonwatch',
        zh: '望月川',
        en: 'Moonwatch Vale',
        icon: 'sc-mw-col-moon-shard',
        group: 'raid',
        cover: 'cover-moonwatch',
        blurbZh: '坐班车进山谷、过河路线、十处撤离、值班簿、18 件收藏品与 9 项成就',
        blurbEn: 'Ride the commuter bus into the valley: river crossings, ten exits, the duty log, 18 collectibles and 9 achievements',
      },
      {
        path: '/maps/myriad-rooms',
        zh: '万间',
        en: 'The Myriad',
        icon: 'sc-my-drum-token',
        group: 'raid',
        cover: 'cover-myriad',
        blurbZh: '从大厅的纸门进去，认门灯，找六条回家路，点亮楼模的 24 扇窗',
        blurbEn: 'Enter through the paper door, read the lanterns, find six ways home and light 24 windows',
      },
      {
        path: '/maps/moonwatch-dam',
        zh: '望月川 · 坝区',
        en: 'Moonwatch Vale · The Dam',
        icon: 'sc-mw-col-model-dam',
        group: 'vale',
        blurbZh: '中控楼、开关站、坝顶与七号片场、泄洪、合围，以及主厂房等三处内部区域',
        blurbEn: 'Central Control, switchyard, Dam Crest, film set, floods, lockdown and three interior dam zones',
      },
      {
        path: '/maps/moonwatch-valley',
        zh: '望月川 · 河谷五区',
        en: 'Moonwatch Vale · Valley Districts',
        icon: 'sc-mw-bamboo-basket',
        group: 'vale',
        blurbZh: '水泥厂、林场、老街、坝史馆、测月站、四处地下通道与 20 条居民委托',
        blurbEn: 'Five districts, four underground passages, twelve residents, in-run stalls and 20 errands',
      },
      {
        path: '/maps/moonwatch-chiefs',
        zh: '望月川 · 头目与装备',
        en: 'Moonwatch Vale · Chiefs & Gear',
        icon: 'bossrush_moonwatch_captain',
        group: 'vale',
        blurbZh: '6 名大头目、10 名小头目、30 名地盘头目、全图敌人抗性表、8 件工具胶片与 12 件专属装备',
        blurbEn: 'Six major chiefs, ten minor chiefs, 30 turf chiefs, enemy resistance tables, 8 key/film items and 12 signature gear pieces',
      },
      {
        path: '/maps/myriad-rooms-pairs',
        zh: '万间 · 合屋与鼓谱',
        en: 'The Myriad · Room Pairs and Drum Patterns',
        icon: 'sc-my-route-chalk',
        group: 'myriad',
        blurbZh: '四种鼓谱、八种合屋、日头格、四角院与十位住客的十四条委托',
        blurbEn: 'Four beats, eight room pairs, the Sunlit Square, the courtyard and fourteen errands',
      },
      {
        path: '/maps/myriad-rooms-chiefs',
        zh: '万间 · 头目与装备',
        en: 'The Myriad · Chiefs and Gear',
        icon: 'bossrush_myriad_drummer',
        group: 'myriad',
        blurbZh: '看破掌鼓人的招式，逐一找齐十二件装备、三张蓝图和两张配方',
        blurbEn: 'Read the Drumkeeper’s moves and track down twelve gear pieces, three blueprints and two recipes',
      },
    ],
  },
  {
    id: 'systems',
    path: '/systems/',
    zh: '系统',
    en: 'Systems',
    icon: 'cat-systems',
    blurbZh: '掉落、重铸、图鉴、征程、后山……',
    blurbEn: 'Loot, reforging, codex, campaign, backyard, and more',
    groups: [
      { id: 'loot', zh: '打完一局，东西从哪来', en: 'Where the loot comes from' },
      { id: 'gear', zh: '把装备改成你要的样子', en: 'Reshaping your gear' },
      { id: 'base', zh: '基地里能造、能养的东西', en: 'Things to build and raise at base' },
      { id: 'wild', zh: '出击路上的野外', en: 'Out in the wild' },
      { id: 'story', zh: '剧情与关系', en: 'Story and relationships' },
      { id: 'tuning', zh: '调教这个 Mod', en: 'Tuning the mod' },
    ],
    entries: [
      {
        // 类目主页来自 wiki-site/hubs/systems.{zh,en}.md（sync 复制），不来自 WikiContent
        path: '/systems/',
        zh: '系统总览',
        en: 'Systems Overview',
        icon: 'cat-systems',
        blurbZh: '按「你想干什么」分好类的系统索引',
        blurbEn: 'Every system, grouped by what you want to do',
      },
      {
        path: '/systems/loot-rewards',
        zh: '掉落与奖励',
        en: 'Loot & Rewards',
        icon: 'sys-loot',
        group: 'loot',
        blurbZh: '先看这页：各模式的战利品箱、现金池与严格奖励',
        blurbEn: 'Read first: crates, cash pools and strict rewards, mode by mode',
      },
      {
        path: '/systems/death-wraith',
        zh: '死亡亡魂',
        en: 'Death Wraith',
        icon: 'sys-wraith',
        group: 'loot',
        blurbZh: '死过的地方冒出穿你那身装备的亡魂，打赢才算清账',
        blurbEn: 'A wraith in your old gear waits where you died; beat it to settle the score',
      },
      {
        path: '/systems/starwish-fountain',
        zh: '星愿许愿台',
        en: 'StarWish Fountain',
        icon: 'sys-fountain',
        group: 'base',
        blurbZh: '基地可建造的许愿互动建筑',
        blurbEn: 'A buildable wishing fountain for your base',
      },
      {
        path: '/systems/reforge',
        zh: '重铸系统',
        en: 'Reforge System',
        icon: 'sys-reforge',
        group: 'gear',
        blurbZh: '找叮当重掷数值，冷淬液锁住想留的属性',
        blurbEn: "Reroll numbers at Dingdang's; lock stats with quench fluid",
      },
      {
        path: '/systems/affix-forge',
        zh: '词缀锻造',
        en: 'Affix Forging',
        icon: 'forge-stone',
        group: 'gear',
        blurbZh: '重铸改数值，词缀锻造改行为',
        blurbEn: 'Reforging changes numbers; forging changes behaviour',
      },
      {
        path: '/systems/boss-filter',
        zh: 'Boss 筛选器',
        en: 'Boss Filter',
        icon: 'sys-filter',
        group: 'tuning',
        blurbZh: 'Ctrl+F10 禁用 Boss，或调无间炼狱出场权重',
        blurbEn: 'Ctrl+F10 to ban a boss or tune its Infinite Hell weight',
      },
      {
        path: '/systems/mutators',
        zh: '变异词条系统',
        en: 'Mutator System',
        icon: 'sys-mutator',
        group: 'loot',
        blurbZh: '开局随机抽、改写本局规则的 28 条词条池',
        blurbEn: '28 mutators that rewrite the rules each run',
      },
      {
        path: '/systems/petnest',
        zh: '遗种巢',
        en: 'PetNest',
        icon: 'sys-petnest',
        group: 'base',
        blurbZh: '打 Boss 捡蛋、回基地孵崽、带崽上阵',
        blurbEn: 'Collect hatchlings, raise them, take them to war',
      },
      {
        path: '/systems/daily-report',
        zh: '鸭科夫日报',
        en: 'The Duckov Daily',
        icon: 'sys-daily',
        group: 'base',
        blurbZh: '每个游戏日一期，报道你昨天干了啥',
        blurbEn: 'A daily paper about everything you did yesterday',
      },
      {
        path: '/systems/codex',
        zh: '鸭皇图鉴',
        en: 'Duckov Codex',
        icon: 'codex-book',
        group: 'base',
        blurbZh: '会自己记账的 Boss 收集册',
        blurbEn: 'A boss collection book that tracks itself',
      },
      {
        path: '/systems/random-events',
        zh: '局内随机事件',
        en: 'Random Events',
        icon: 'sys-events',
        group: 'loot',
        blurbZh: '鸭生无常：补给空投、血月、天降怪',
        blurbEn: 'Supply drops, blood moons, and worse surprises',
      },
      {
        path: '/systems/field-adventures',
        zh: '野外趣事',
        en: 'Field Adventures',
        icon: 'sc-awen-token',
        group: 'wild',
        blurbZh: '贪吃宝箱怪、怪件快递与叮当的危险试用品',
        blurbEn: 'Hungry mimics, odd parcels, and Dingdang’s dangerous prototypes',
      },
      {
        path: '/systems/collectibles',
        zh: '收集品与收藏册',
        en: 'Collectibles & Album',
        icon: 'sc-collect-book',
        group: 'base',
        blurbZh: '登记 136 件老物件，凑套领奖金和加成，或送给喜欢的人',
        blurbEn: 'Log 136 keepsakes, complete sets for cash and bonuses or give them as gifts',
      },
      {
        path: '/systems/bestiary',
        zh: '鸭科夫百兽志',
        en: 'Duckov Bestiary',
        icon: 'it-bestiary-banner',
        group: 'wild',
        blurbZh: '野外的成群家族、巢穴主与小动物：攒本地材料做装备，打够数领旗',
        blurbEn: 'Wild packs, lair lords and critters: gather local materials for gear, earn banners with enough kills',
      },
      {
        path: '/systems/storm-surge',
        zh: '岚潮外溢',
        en: 'Storm Surge',
        icon: 'it-storm-crystal',
        group: 'wild',
        blurbZh: '打倒口口口口之后，每张图的几处兽窝变成岚眼，怪更强，也出岚晶',
        blurbEn: 'Beat Koko Koko and a few dens on every map become Storm Eyes: tougher creatures, and Storm Crystals',
      },
      {
        path: '/systems/bestiary-events',
        zh: '赤月夜、兽潮与斥候',
        en: 'Red Moon, Beast Tides & Scouts',
        icon: 'evt-bloodmoon',
        group: 'wild',
        blurbZh: '红月、成批涌来的兽群和跑掉会叫人的无人机',
        blurbEn: 'A red moon, waves of beasts, and a drone that calls for help',
      },
      {
        path: '/systems/bestiary-consumables',
        zh: '百兽志消耗品',
        en: 'Bestiary Consumables',
        icon: 'it-bestiary-lure',
        group: 'wild',
        blurbZh: '十四种一件一用的小东西：饵、烛、膏、桩',
        blurbEn: 'Fourteen single-purpose tools: baits, candles, salves and stakes',
      },
      {
        path: '/systems/campaign',
        zh: '鸭王征程',
        en: 'Duck King Campaign',
        icon: 'sys-campaign',
        group: 'story',
        blurbZh: '六章剧情契约，串起指定模式与基地养成',
        blurbEn: 'Six story contracts linking modes and base progression',
      },
      {
        path: '/systems/arena-backyard',
        zh: '竞技场后山',
        en: 'Arena Backyard',
        icon: 'sys-backyard',
        group: 'base',
        blurbZh: '种地、摆战利品、换战歌，随鸭王征程前三章解锁',
        blurbEn: 'Farm, display trophies, pick your battle anthem; unlocked through the campaign',
      },
      {
        path: '/systems/affinity-marriage',
        zh: '好感度与婚姻',
        en: 'Affinity & Marriage',
        icon: 'sys-marriage',
        group: 'story',
        blurbZh: '10 级好感、送礼、约会与结婚',
        blurbEn: 'Ten affinity tiers, gifts, dates, and weddings',
      },
      {
        path: '/systems/raid-tiers',
        zh: '每图险境档位',
        en: 'Map Raid Tiers',
        icon: 'evt-intrusion',
        group: 'tuning',
        blurbZh: '7 张官方图与 5 张自研图的 0–12 档累进律令与更高掉率',
        blurbEn: 'Tier 0–12 cumulative challenges and bonus loot across all 12 raid maps',
      },
      {
        path: '/systems/configuration',
        zh: '配置选项',
        en: 'Configuration',
        icon: 'sys-config',
        group: 'tuning',
        blurbZh: '全部可调参数，改完马上生效',
        blurbEn: 'Every tunable setting; changes apply right away',
      },
    ],
  },
  {
    id: 'achievements',
    path: '/achievements/',
    zh: '成就',
    en: 'Achievements',
    icon: 'cat-achievements',
    blurbZh: '61 个成就、9 个分类、现金奖励',
    blurbEn: '61 achievements across 9 categories, all paying cash',
    entries: [
      {
        path: '/achievements/',
        zh: '成就大全',
        en: 'Achievement List',
        icon: 'cat-achievements',
        blurbZh: '全部 61 个成就与奖金难度表',
        blurbEn: 'All 61 achievements with payouts and difficulty',
      },
    ],
  },
  {
    id: 'guides',
    path: '/guides/',
    zh: '攻略',
    en: 'Guides',
    icon: 'cat-guides',
    blurbZh: '从新手路线到地狱模式打法',
    blurbEn: 'From the beginner route to hell-tier tactics',
    groups: [
      { id: 'start', zh: '刚装上 Mod', en: 'Just installed the mod' },
      { id: 'boss', zh: '某个 Boss 打不过', en: 'A boss keeps killing you' },
      { id: 'mode', zh: '某个模式过不去', en: 'A mode keeps beating you' },
    ],
    entries: [
      {
        // 类目主页来自 wiki-site/hubs/guides.{zh,en}.md（sync 复制），不来自 WikiContent
        path: '/guides/',
        zh: '攻略索引',
        en: 'Guide Index',
        icon: 'cat-guides',
        blurbZh: '按你卡在哪一步挑攻略',
        blurbEn: 'Pick a guide by where you are stuck',
      },
      {
        path: '/guides/beginner-route',
        zh: '新手推荐路线',
        en: 'Beginner Route',
        icon: 'sc-bossrush-ticket',
        group: 'start',
        blurbZh: '第一张船票到第一件毕业装，先读这篇',
        blurbEn: 'First ticket to first endgame piece. Read this first',
      },
      {
        path: '/guides/boss-fights',
        zh: 'Boss 战攻略',
        en: 'Boss Fights',
        icon: 'boss_dragonking',
        group: 'boss',
        blurbZh: '龙裔遗族与焚天龙皇的逐阶段打法与配装',
        blurbEn: 'Phase-by-phase tactics and gear for Dragon Descendant and Skyburner Dragon Lord',
      },
      {
        path: '/guides/hell-and-mode-d',
        zh: '无间炼狱与白手起家',
        en: 'Infinite Hell & From Scratch',
        icon: 'mode-hell',
        group: 'mode',
        blurbZh: '两种无限模式的续航思路',
        blurbEn: 'Staying alive in the two endless modes',
      },
      {
        path: '/guides/mode-e-strategy',
        zh: '划地为营攻略',
        en: 'Faction War Guide',
        icon: 'mode-faction',
        group: 'mode',
        blurbZh: '阵营选择、贝壳经济、工事与雇佣',
        blurbEn: 'Picking a side, building works, pacing the brawl',
      },
      {
        path: '/guides/mode-f-strategy',
        zh: '血猎追击攻略',
        en: 'Blood Hunt Guide',
        icon: 'mode-bloodhunt',
        group: 'mode',
        blurbZh: '四阶段失血曲线与续命节奏',
        blurbEn: 'The four bleed phases and how to outrun them',
      },
      {
        path: '/guides/mode-g-strategy',
        zh: '宿命回响攻略',
        en: 'Fate Echo Guide',
        icon: 'mode-fate',
        group: 'mode',
        blurbZh: '被反制之后怎么换打法',
        blurbEn: 'How to switch builds once it starts countering you',
      },
    ],
  },
  {
    id: 'easter-eggs',
    path: '/easter-eggs',
    zh: '彩蛋',
    en: 'Easter Eggs',
    icon: 'cat-easter',
    blurbZh: '藏在角落里的玩笑与致敬',
    blurbEn: 'Jokes and homages hidden in the corners',
    entries: [
      {
        path: '/easter-eggs',
        zh: '彩蛋',
        en: 'Easter Eggs',
        icon: 'cat-easter',
        blurbZh: '等你自己撞上的那些细节',
        blurbEn: 'The details you are meant to stumble into',
      },
      {
        path: '/easter-eggs/crownworm',
        zh: '冠菌蚓与冠军之影',
        en: 'The Crownworm and the Champion',
        icon: 'it-crowncap-worm',
        blurbZh: '农场镇夜里的菌冠和水边的来客',
        blurbEn: 'A mushroom by the bank and a visitor from the water',
      },
    ],
  },
  {
    // owner 2026-11-29：捐赠物品单独成类、首页单独一格，不挂在「系统」下。
    // 第二条起列每件捐赠物品本身（页面仍在装备类目，面包屑跟装备走，页尾分类栏两边都列）。
    id: 'donor-items',
    path: '/donor-items',
    zh: '捐赠物品',
    en: 'Donor Items',
    icon: 'sys-fountain',
    blurbZh: '献给捐赠者的物品',
    blurbEn: 'Items dedicated to donors',
    groups: [{ id: 'donor', zh: '捐赠物品', en: 'Donor items' }],
    entries: [
      {
        path: '/donor-items',
        zh: '捐赠物品',
        en: 'Donor Items',
        icon: 'sys-fountain',
        blurbZh: '每件捐赠物品和献给谁',
        blurbEn: 'Every donor item and who it is for',
      },
      {
        path: '/equipment/zhurong-flamethrower',
        zh: '祝融喷火器',
        en: 'Zhurong Flamethrower',
        icon: 'it-zhurong-flamethrower',
        group: 'donor',
        blurbZh: '献给「卢敖」',
        blurbEn: 'Dedicated to 「卢敖」',
        tagZh: '枪械',
        tagEn: 'Gun',
      },
      {
        path: '/equipment/deagle-spin-module',
        zh: '沙鹰刺客模组',
        en: 'Desert Eagle Assassin Module',
        icon: 'it-deagle-spin-module',
        group: 'donor',
        blurbZh: '献给「卢敖」',
        blurbEn: 'Dedicated to 「卢敖」',
        tagZh: '配件',
        tagEn: 'Attachment',
      },
    ],
  },
]

/** 更新日志不进 CATEGORIES（条目太多且按版本号自动排序），但门户与面包屑要认得它。 */
export const CHANGELOG_CATEGORY = {
  id: 'changelog',
  path: '/changelog/',
  zh: '更新日志',
  en: 'Changelog',
  icon: 'cat-changelog',
  blurbZh: '每个版本改了什么，从 v1.6 到现在',
  blurbEn: 'What changed in every release since v1.6',
}

/**
 * 门户栏（#mw-panel）与窄屏横条里类目的排布。
 *
 * 宽屏每个类目一枚独立门户框；<=1366px 折成横条之后放不下十几枚，
 * 于是只留 NAV_PRIMARY 这五个高频类目，其余收进「更多」下拉。
 * 从前这两份清单写在 config.mts 里给 VitePress 的 nav 用，现在导航由
 * WikiPanel.vue 直接读 structure.mts，清单也跟着挪到唯一事实源这边来。
 */
export const NAV_PRIMARY = ['getting-started', 'game-modes', 'bosses', 'equipment', 'guides']
export const NAV_MORE = ['items', 'npcs', 'maps', 'systems', 'achievements', 'easter-eggs', 'donor-items']

// ── 查询辅助 ─────────────────────────────────────────────

/** 给站内路径加语言前缀：'/bosses/' + en -> '/en/bosses/' */
export function localizePath(path: string, locale: Locale): string {
  return locale === 'en' ? '/en' + path : path
}

/** 从运行时路由反推 CATEGORIES 里的规范路径（去掉 base、语言前缀与 .html）。 */
export function canonicalPath(routePath: string, base = '/'): string {
  let p = routePath
  if (base !== '/' && p.startsWith(base)) p = '/' + p.slice(base.length)
  p = p.replace(/\.html$/, '')
  if (p.startsWith('/en/')) p = p.slice(3)
  else if (p === '/en') p = '/'
  return p
}

/** '/bosses' 与 '/bosses/' 视为同一页。 */
function samePath(a: string, b: string): boolean {
  const norm = (s: string) => (s.length > 1 ? s.replace(/\/$/, '') : s)
  return norm(a) === norm(b)
}

export interface Located {
  category: WikiCategory
  entry: WikiEntry
  /** 条目在所属类目 entries 中的下标 */
  index: number
}

/**
 * 反查规范路径属于哪个类目下的哪一条。
 *
 * 「好感度与婚姻」同时挂在 NPC 与系统两个类目下（它确实两边都属于），
 * 这里返回**第一个**命中——数组顺序即优先级，NPC 在前，所以面包屑显示 NPC。
 */
export function locate(canonical: string): Located | null {
  for (const category of CATEGORIES) {
    for (let i = 0; i < category.entries.length; i++) {
      if (samePath(category.entries[i].path, canonical)) {
        return { category, entry: category.entries[i], index: i }
      }
    }
  }
  return null
}

/**
 * 反查规范路径属于的**全部**类目。
 *
 * `locate()` 只给第一个命中（面包屑只能显示一条），但页尾的分类栏要把
 * 一个条目挂着的每个类目都列出来——「好感度与婚姻」同时属于 NPC 与系统，
 * 分类栏只写一个就等于藏了另一半。
 */
export function locateAll(canonical: string): Located[] {
  const hits: Located[] = []
  for (const category of CATEGORIES) {
    for (let i = 0; i < category.entries.length; i++) {
      if (samePath(category.entries[i].path, canonical)) {
        hits.push({ category, entry: category.entries[i], index: i })
      }
    }
  }
  return hits
}

/** 该路径是否是某个类目的主页。 */
export function categoryOfHub(canonical: string): WikiCategory | null {
  for (const category of CATEGORIES) {
    if (samePath(category.path, canonical)) return category
  }
  return null
}
