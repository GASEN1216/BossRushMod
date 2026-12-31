/**
 * infobox.mts — 实体页右上角「速查框」的数据。
 *
 * 为什么单独放一份数据，而不是从正文里解析：
 *   正文的权威源是 WikiContent/，它同时喂**游戏内 Wiki 书**，必须保持纯文本
 *   （见 sync-content.mjs 顶部注释）。速查框是**只服务在线站**的表现层结构，
 *   硬塞进 WikiContent 会污染游戏内那本书；而反过来去正则解析「- 生命值：800」
 *   这类行，等于把版式绑死在某种行文习惯上，作者改一个顿号就静默失效。
 *
 *   所以这里手写一份小表：条目少（不到 30 条）、字段稳定、改动频率低。
 *   数值以 WikiContent/zh 正文为准，改数值时两边一起改——
 *   tests/WikiSiteStructureGuard.py 只校验路径与图标，**不校验数值**，
 *   因为它没法判断哪边才是对的。
 *
 * links 里写路径不写标题：标题从 structure.mts 取，避免两处改名漂移。
 */

import ENEMY_STATS from './enemy-stats.json'

export interface InfoboxRow {
  zh: string
  en: string
  /** 值。中英一致时（纯数字、星级）写一个字符串即可 */
  vz: string
  ve?: string
  /**
   * 稀有度档位。写了就把这一行的值渲染成带色的稀有度片
   * （泰拉瑞亚 Wiki 按稀有度给物品名上色，这里落在品质行上）。
   * 显式字段而不是去嗅探「品质」这个标签——标签一改口径就静默失效。
   */
  tier?: number
}

export interface Infobox {
  /** 框顶那行小字：这是个什么东西 */
  eyebrowZh: string
  eyebrowEn: string
  rows: InfoboxRow[]
  /** 相关条目，写 structure.mts 里的规范路径 */
  links?: string[]
}

/**
 * 敌人的生命与承伤三行（抗性 / 弱点 / 免疫异常）不手写：取 enemy-stats.json，
 * 那份由 tools/build_wiki_enemy_stats.py 从代码常量与官方 preset 快照生成。
 * 曾经手写的「免疫：火焰（受火伤反而回血）」与代码对不上（火焰是打掉后下一帧补回，净零），
 * 蚀日花冠的生命也写成了 5000（代码 7500），都是手抄的代价。
 */
interface EnemyStat {
  id: string
  health: number | { min: number; max: number } | { zh: string; en: string }
  summary: Record<'zh' | 'en', { resist: string; weak: string; status: string }>
}
const ENEMY = new Map<string, EnemyStat>(
  (ENEMY_STATS.enemies as unknown as EnemyStat[]).map((e) => [e.id, e])
)

function enemyHealth(id: string): string {
  const h = ENEMY.get(id)?.health as any
  if (typeof h === 'number') return String(h)
  if (h && typeof h.min === 'number') return `${h.min}–${h.max}`
  return '?'
}

function enemyRows(id: string): InfoboxRow[] {
  const e = ENEMY.get(id)
  if (!e) return []
  const { zh, en } = e.summary
  return [
    { zh: '抗性', en: 'Resists', vz: zh.resist, ve: en.resist },
    { zh: '弱点', en: 'Weak to', vz: zh.weak, ve: en.weak },
    { zh: '免疫异常', en: 'Status immunities', vz: zh.status, ve: en.status },
  ]
}

export const INFOBOX: Record<string, Infobox> = {
  // ── Boss ────────────────────────────────────────────────
  '/bosses/dragon-descendant': {
    eyebrowZh: '自定义 Boss',
    eyebrowEn: 'Custom Boss',
    rows: [
      { zh: '生命值', en: 'Health', vz: enemyHealth('dragon-descendant') },
      ...enemyRows('dragon-descendant'),
      { zh: '碰撞伤害', en: 'Contact damage', vz: '20（1.5 米）', ve: '20 (1.5 m)' },
      { zh: '阶段', en: 'Phases', vz: '2（致命伤时假死复活）', ve: '2 (fakes death on lethal hit)' },
      { zh: '持有装备', en: 'Wields', vz: '赤龙首 / 焰鳞甲 / 龙息', ve: "Dragon set + Dragon's Breath" },
    ],
    links: ['/equipment/dragon-set', '/equipment/dragon-breath', '/guides/boss-fights'],
  },
  '/bosses/dragon-king': {
    eyebrowZh: '自定义 Boss · 最终',
    eyebrowEn: 'Custom Boss · Final',
    rows: [
      { zh: '生命值', en: 'Health', vz: enemyHealth('dragon-king') },
      ...enemyRows('dragon-king'),
      { zh: '伤害倍率', en: 'Damage scale', vz: '0.3x' },
      { zh: '碰撞伤害', en: 'Contact damage', vz: '15（1.5 米）', ve: '15 (1.5 m)' },
      { zh: '悬浮高度', en: 'Hover height', vz: '3–5 米（玩家上方）', ve: '3–5 m above player' },
      { zh: '技能数', en: 'Skills', vz: '8' },
    ],
    links: [
      '/equipment/dragon-king-set',
      '/equipment/flight-totem',
      '/equipment/reverse-scale',
      '/equipment/halberd',
      '/equipment/dragon-cannon',
    ],
  },
  '/bosses/phantom-witch': {
    eyebrowZh: '自定义 Boss',
    eyebrowEn: 'Custom Boss',
    rows: [
      { zh: '生命值', en: 'Health', vz: enemyHealth('phantom-witch') },
      ...enemyRows('phantom-witch'),
      { zh: '伤害倍率', en: 'Damage scale', vz: '1.1x' },
      { zh: '体型', en: 'Size', vz: '普通幽灵的 2 倍', ve: '2× a normal ghost' },
      { zh: '阶段', en: 'Phases', vz: '3（100% / 60% / 25%）', ve: '3 (100% / 60% / 25%)' },
      { zh: '持有武器', en: 'Wields', vz: '噬魂挽歌', ve: "Soulreaper's Requiem" },
    ],
    links: ['/equipment/phantom-scythe', '/guides/boss-fights'],
  },

  '/bosses/eclipse-bloom': {
    eyebrowZh: '37 号实验区 · 兼容 Boss 池',
    eyebrowEn: 'Experimental Area 37 · Compatible Boss pool',
    rows: [
      { zh: '基础生命', en: 'Base health', vz: enemyHealth('eclipse-bloom') },
      ...enemyRows('eclipse-bloom'),
      { zh: '阶段', en: 'Phases', vz: '3（60% / 25% 转阶段）', ve: '3 (transitions at 60% / 25%)' },
      { zh: '可破坏部位', en: 'Breakable parts', vz: '4 片花瓣', ve: '4 petals' },
      { zh: '扇区范围', en: 'Sector range', vz: '0.6–13 米 · 60°', ve: '0.6–13 m · 60°' },
      { zh: '寻找', en: 'Encounter', vz: 'Jeff 引导后普通出击至 37，或兼容 Boss 池', ve: 'Jeff introduction and a normal raid to Area 37, or compatible Boss pools' },
      { zh: '掉落', en: 'Drop', vz: '每次 1 件残日盾片', ve: '1 Residual Sun Shield Shard per victory' },
    ],
    links: ['/equipment/residual-sun-shield'],
  },
  '/bosses/storm-envoys': {
    eyebrowZh: '岚潮外溢 · 三张图各一只',
    eyebrowEn: 'Storm Surge · One per map',
    rows: [
      { zh: '生命值', en: 'Health', vz: '17500' },
      { zh: '普通招', en: 'Regular hit', vz: '两下倒', ve: 'Two hits down you' },
      { zh: '必杀', en: 'Ultimate', vz: '扣七成血，半血后', ve: '70% of your health, below half' },
      { zh: '断招', en: 'Interrupt', vz: '金光处 2500 伤害，倒 3 秒', ve: '2,500 damage on the glow, down 3 s' },
      { zh: '在哪', en: 'Where', vz: '潮闸镇、末班编组站、天空岛', ve: 'Tidegate, Last Shift Yard, Sky Islands' },
      { zh: '掉落', en: 'Drops', vz: '各自的兵器、信物、岚晶', ve: 'Its weapon, a keepsake, Storm Crystals' },
    ],
    links: ['/equipment/storm-arms', '/bosses/stormlord', '/systems/storm-surge'],
  },
  '/bosses/stormlord': {
    eyebrowZh: '岚潮外溢 · 望月川',
    eyebrowEn: 'Storm Surge · Moonwatch Vale',
    rows: [
      { zh: '生命值', en: 'Health', vz: '20000' },
      { zh: '普通招', en: 'Regular hit', vz: '三下倒', ve: 'Three hits down you' },
      { zh: '必杀', en: 'Ultimate', vz: '一下倒，两个', ve: 'Two, each kills in one' },
      { zh: '招数', en: 'Moves', vz: '16' },
      { zh: '断招', en: 'Interrupt', vz: '金光处 3000 伤害，倒 6 秒', ve: '3,000 damage on the glow, down 6 s' },
      { zh: '怎么来', en: 'How to meet it', vz: '三只岚使都打倒过；之后摇召岚铃', ve: 'Beat all three envoys; later, ring a Storm Bell' },
      { zh: '掉落', en: 'Drops', vz: '望月、月岚套、一截龙脊、岚晶', ve: 'Moonwatcher, Moonsquall Set, Length of Dragon Spine, Storm Crystals' },
    ],
    links: ['/bosses/storm-envoys', '/equipment/storm-arms', '/equipment/moonsquall-set', '/equipment/moonfold'],
  },
  '/equipment/residual-sun-shield': {
    eyebrowZh: '图腾 · 翻滚护盾',
    eyebrowEn: 'Totem · Dodge guard',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '效果', en: 'Effect', vz: '翻滚展开正面护盾，挡住后充能反击', ve: 'Dodging raises a frontal guard; a block charges a riposte' },
      { zh: '护盾', en: 'Guard', vz: '0.65 秒 · 正面 120°', ve: '0.65 s · frontal 120°' },
      { zh: '阻挡', en: 'Block', vz: '70% · 单次最多 60', ve: '70% · up to 60 per hit' },
      { zh: '冷却', en: 'Cooldown', vz: '4 秒', ve: '4 s' },
      { zh: '余晖充能', en: 'Riposte charge', vz: '6 秒 · 最多 60 追加伤害', ve: '6 s · up to 60 bonus damage' },
      { zh: '来源', en: 'Source', vz: '蚀日花冠 · 每次 1 件', ve: 'Eclipse Bloom · 1 per victory' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500110' },
    ],
    links: ['/bosses/eclipse-bloom'],
  },

  // ── 近战武器 ────────────────────────────────────────────
  '/equipment/phantom-scythe': {
    eyebrowZh: '近战武器 · 幽灵',
    eyebrowEn: 'Melee · Spectral',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '伤害', en: 'Damage', vz: '35.5' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '1.56 / 2.22 米', ve: '1.56 / 2.22 m' },
      { zh: '暴击', en: 'Crit', vz: '5.5% · 1.33x' },
      { zh: '持械移速', en: 'Move speed', vz: '120%（全自定义武器最高）', ve: '120% (highest of any custom weapon)' },
      { zh: '宝石槽', en: 'Gem slots', vz: '2' },
      { zh: '来源', en: 'Source', vz: '幽灵女巫（50% 额外掉落）', ve: 'Phantom Witch (50% bonus drop)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500044' },
    ],
    links: ['/bosses/phantom-witch'],
  },
  '/equipment/halberd': {
    eyebrowZh: '近战武器 · 火焰',
    eyebrowEn: 'Melee · Fire',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '7', tier: 7 },
      { zh: '基础伤害', en: 'Base damage', vz: '55' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '2.2 / 2.5 米', ve: '2.2 / 2.5 m' },
      { zh: '暴击', en: 'Crit', vz: '10% · 2.0x' },
      { zh: '持械移速', en: 'Move speed', vz: '110%' },
      { zh: '宝石槽', en: 'Gem slots', vz: '2' },
      { zh: '来源', en: 'Source', vz: '焚天龙皇（15% 掉率）', ve: 'Skyburner Dragon Lord (15%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500034' },
    ],
    links: ['/bosses/dragon-king'],
  },
  '/equipment/frostmourne': {
    eyebrowZh: '近战武器 · 冰',
    eyebrowEn: 'Melee · Ice',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '伤害', en: 'Damage', vz: '38.5' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '1.54 / 2.0 米', ve: '1.54 / 2.0 m' },
      { zh: '暴击', en: 'Crit', vz: '7% · 1.4x' },
      { zh: '持械移速', en: 'Move speed', vz: '107%' },
      { zh: '寒冷防护', en: 'Cold protection', vz: '+2' },
      { zh: '来源', en: 'Source', vz: '原版「???」Boss（50% 额外掉落）', ve: 'Vanilla “???” boss (50% bonus drop)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500041' },
    ],
  },
  '/equipment/viper-dagger': {
    eyebrowZh: '近战武器 · 毒',
    eyebrowEn: 'Melee · Venom',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '伤害', en: 'Damage', vz: '22' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '2.1 / 1.4 米', ve: '2.1 / 1.4 m' },
      { zh: '暴击', en: 'Crit', vz: '8% · 1.5x' },
      { zh: '持械移速', en: 'Move speed', vz: '112%' },
      { zh: '毒性爆发', en: 'Toxic Burst', vz: '满 5 层：35 点 + 这 5 刀实伤的 20%', ve: 'At 5 stacks: 35 flat + 20% of those 5 hits\' damage' },
      { zh: '获取', en: 'Availability', vz: '典狱长掉落 20% / 叮当商店（好感 5 级）', ve: '20% from the Warden / Dingdang\'s Shop (Affinity 5)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500048' },
    ],
  },
  '/equipment/frost-spear': {
    eyebrowZh: '近战武器 · 冰',
    eyebrowEn: 'Melee · Ice',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '伤害', en: 'Damage', vz: '32' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '1.3 / 2.4 米', ve: '1.3 / 2.4 m' },
      { zh: '暴击', en: 'Crit', vz: '3% · 1.2x' },
      { zh: '持械移速', en: 'Move speed', vz: '104%' },
      { zh: '寒冷防护', en: 'Cold protection', vz: '+1' },
      { zh: '获取', en: 'Availability', vz: '大冰冰掉落 20% / 叮当商店（好感 5 级）', ve: '20% from Big Ice / Dingdang\'s Shop (Affinity 5)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500051' },
    ],
  },
  '/equipment/summon-staff': {
    eyebrowZh: '近战武器 · 召唤',
    eyebrowEn: 'Melee · Summon',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '伤害', en: 'Damage', vz: '18' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '1.2 / 1.8 米', ve: '1.2 / 1.8 m' },
      { zh: '暴击', en: 'Crit', vz: '4% · 1.3x' },
      { zh: '持械移速', en: 'Move speed', vz: '105%' },
      { zh: '灵魂投射', en: 'Soul Projection', vz: '瞄准方向前方 6 米召 3 只，存活 12 秒，冷却 12 秒', ve: '3 warriors 6m ahead of your aim, 12s lifetime, 12s cooldown' },
      { zh: '灵魂爆裂', en: 'Soul Burst', vz: '消散或阵亡时 3 米内 45 点灵魂伤害', ve: '45 ghost damage in 3m when a warrior fades or falls' },
      { zh: '获取', en: 'Availability', vz: '大兴兴掉落 20% / 叮当商店（好感 5 级）', ve: '20% from Big Xing / Dingdang\'s Shop (Affinity 5)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500049' },
    ],
  },

  // ── 枪械 ────────────────────────────────────────────────
  '/equipment/dragon-breath': {
    eyebrowZh: '枪械 · 火焰',
    eyebrowEn: 'Gun · Fire',
    rows: [
      // 品质来自 Assets/Equipment/dragon_equipment 预制体
      { zh: '品质', en: 'Rarity', vz: '7', tier: 7 },
      { zh: '伤害', en: 'Damage', vz: '23' },
      { zh: '射速 / 弹匣', en: 'Fire rate / Mag', vz: '13 / 20' },
      { zh: '装填', en: 'Reload', vz: '3 秒', ve: '3 s' },
      { zh: '射程', en: 'Range', vz: '28' },
      { zh: '暴击', en: 'Crit', vz: '25% · 1.5x' },
      { zh: '持枪移速', en: 'Move speed', vz: '82%（瞄准 45%）', ve: '82% (45% aiming)' },
      { zh: '来源', en: 'Source', vz: '龙裔遗族（10% 掉率）', ve: 'Dragon Descendant (10%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500005' },
    ],
    links: ['/bosses/dragon-descendant'],
  },
  '/equipment/dragon-cannon': {
    eyebrowZh: '枪械 · 火焰',
    eyebrowEn: 'Gun · Fire',
    rows: [
      // 品质来自 Assets/Equipment/dragonking_equipment 预制体
      { zh: '品质', en: 'Rarity', vz: '8', tier: 8 },
      { zh: '基础伤害', en: 'Base damage', vz: '26' },
      { zh: '射速 / 弹匣', en: 'Fire rate / Mag', vz: '9.2 / 15' },
      { zh: '装填', en: 'Reload', vz: '3.35 秒', ve: '3.35 s' },
      { zh: '射程', en: 'Range', vz: '24' },
      { zh: '暴击', en: 'Crit', vz: '28% · 1.6x' },
      { zh: '弹药 Profile', en: 'Ammo profiles', vz: '17 种，改写全部面板', ve: '17, each rewrites the panel' },
      { zh: '来源', en: 'Source', vz: '焚天龙皇（1% 掉率）', ve: 'Skyburner Dragon Lord (1%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500035' },
    ],
    links: ['/bosses/dragon-king'],
  },
  '/equipment/storm-arms': {
    eyebrowZh: '枪械与近战 · 岚潮',
    eyebrowEn: 'Guns & Melee · Storm Surge',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '7；望月 8', ve: '7; Moonwatcher 8', tier: 7 },
      { zh: '锚链炮', en: 'Anchor Chain Cannon', vz: '185 × 8 发', ve: '185 × 8' },
      { zh: '道钉连弩', en: 'Spike Repeater', vz: '92 × 16 发', ve: '92 × 16' },
      { zh: '帆刃', en: 'Sailblade', vz: '130，2.2 刀/秒', ve: '130 at 2.2/s' },
      { zh: '望月', en: 'Moonwatcher', vz: '26 × 30 发', ve: '26 × 30' },
      { zh: '穿甲', en: 'Armor piercing', vz: '2' },
      { zh: '来源', en: 'Source', vz: '三只岚使、岚君', ve: 'Storm Envoys, the Stormlord' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500531、500532、500533、500524', ve: '500531, 500532, 500533, 500524' },
    ],
    links: ['/bosses/storm-envoys', '/bosses/stormlord'],
  },
  '/equipment/moonsquall-set': {
    eyebrowZh: '套装 · 岚潮',
    eyebrowEn: 'Armor set · Storm Surge',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '8', tier: 8 },
      { zh: '部件', en: 'Pieces', vz: '月岚盔（头盔）/ 月岚甲（护甲）', ve: 'Moonsquall Helm / Moonsquall Armor' },
      { zh: '护甲等级', en: 'Armor level', vz: '8' },
      { zh: '生命', en: 'Health', vz: '+15（两件）', ve: '+15 (both)' },
      { zh: '物理承伤', en: 'Physical taken', vz: '−40%（两件）', ve: '-40% (both)' },
      { zh: '套装效果', en: 'Set bonus', vz: '月亮 16 秒满一次，满时挨打推开身边的怪', ve: 'A moon fills every 16 s; get hit while full to throw enemies back' },
      { zh: '来源', en: 'Source', vz: '岚君', ve: 'The Stormlord' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500525、500526', ve: '500525, 500526' },
    ],
    links: ['/bosses/stormlord'],
  },
  '/equipment/moonfold': {
    eyebrowZh: '近战武器 · 岚潮',
    eyebrowEn: 'Melee · Storm Surge',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '伤害', en: 'Damage', vz: '87（左键一剑）', ve: '87 per left-click' },
      { zh: '九道全中', en: 'All nine folds', vz: '约 4,670', ve: 'About 4,670' },
      { zh: '突进', en: 'Lunge', vz: '3–8 米', ve: '3–8 m' },
      { zh: '穿甲', en: 'Armor piercing', vz: '6' },
      { zh: '暴击', en: 'Crit', vz: '8% · 1.5x' },
      { zh: '重量', en: 'Weight', vz: '2.4' },
      { zh: '来源', en: 'Source', vz: '一截龙脊，找叮当打', ve: 'Dingdang, from a Length of Dragon Spine' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500522' },
    ],
    links: ['/bosses/stormlord', '/npcs/goblin'],
  },
  '/equipment/deagle-spin-module': {
    eyebrowZh: '配件 · 沙漠之鹰 · 捐赠物品',
    eyebrowEn: 'Attachment · Desert Eagle · Donor Item',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '红色', ve: 'Red' },
      { zh: '献给', en: 'Dedicated to', vz: '「卢敖」', ve: '「卢敖」 (Lu Ao)' },
      { zh: '爆头（没穿甲）', en: 'Headshot (no armor)', vz: '114' },
      { zh: '爆头倍率', en: 'Headshot multiplier', vz: '1.6 → 4.0' },
      { zh: '弹匣', en: 'Magazine', vz: '固定 1 发', ve: 'Always 1' },
      { zh: '换弹', en: 'Reload', vz: '3 → 1.8 秒', ve: '3 → 1.8 s' },
      { zh: '射程', en: 'Range', vz: '25.2 → 33.2 米', ve: '25.2 → 33.2 m' },
      { zh: '腰射散布', en: 'Hip-fire spread', vz: '-50%' },
      { zh: '枪声距离', en: 'Gunshot range', vz: '32.4 → 16.2 米', ve: '32.4 → 16.2 m' },
      { zh: '开镜', en: 'Aim time', vz: '0.65 → 0.46 秒', ve: '0.65 → 0.46 s' },
      { zh: '穿甲', en: 'Armor piercing', vz: '+1' },
      { zh: '来源', en: 'Source', vz: '老吴的任务「掌心转一圈」（去过农场镇），之后工作台能做', ve: "Xavier's quest Once Round the Palm (after visiting Farm Town), then the Workbench" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500521' },
    ],
    links: ['/donor-items', '/equipment/zhurong-flamethrower'],
  },
  '/equipment/zhurong-flamethrower': {
    eyebrowZh: '枪械 · 火焰 · 捐赠物品',
    eyebrowEn: 'Gun · Fire · Donor Item',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '献给', en: 'Dedicated to', vz: '「卢敖」', ve: '「卢敖」 (Lu Ao)' },
      { zh: '每股伤害', en: 'Damage per stream', vz: '9（过半射程 60%）', ve: '9 (60% past half range)' },
      { zh: '对丧尸', en: 'Vs zombies', vz: '+50%' },
      { zh: '射速 / 弹匣', en: 'Fire rate / Mag', vz: '9 / 45' },
      { zh: '装填', en: 'Reload', vz: '3.4 秒', ve: '3.4 s' },
      { zh: '小能量弹', en: 'Small cell', vz: '3 股 · 7 米', ve: '3 streams · 7 m' },
      { zh: '大型能量弹', en: 'Large cell', vz: '5 股 · 10 米', ve: '5 streams · 10 m' },
      { zh: '瞄准', en: 'Aimed', vz: '扇面减半，射程 +45%', ve: 'Half the spread, +45% range' },
      { zh: '点燃', en: 'Ignite', vz: '每股 35%', ve: '35% per stream' },
      { zh: '耐久', en: 'Durability', vz: '200' },
      { zh: '来源', en: 'Source', vz: '小明的任务「龙鳞里的火」（击败过焚天龙皇，交 1 枚逆鳞）', ve: "Xiaoming's quest Fire in the Scale (beat the Skyburner Dragon Lord, hand in 1 Reverse Scale)" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500221' },
    ],
    links: ['/donor-items', '/equipment/deagle-spin-module', '/equipment/dragon-breath', '/bosses/dragon-king'],
  },

  '/equipment/astral-staff': {
    eyebrowZh: '近战武器 · 光棍',
    eyebrowEn: 'Melee · Light staff',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '伤害', en: 'Damage', vz: '42' },
      { zh: '攻速 / 范围', en: 'Speed / Range', vz: '1.45 / 2.3 米', ve: '1.45 / 2.3 m' },
      { zh: '重击', en: 'Heavy attacks', vz: '1–3 豆棍势，共三式', ve: 'Three moves, 1–3 Focus' },
      { zh: '耐久', en: 'Durability', vz: '100' },
      { zh: '来源', en: 'Source', vz: '冠军之影', ve: 'Shadow of the Champion' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500104' },
    ],
    links: ['/systems/campaign'],
  },

  // ── 图腾 ────────────────────────────────────────────────
  '/equipment/reload-metronome': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '重量', en: 'Weight', vz: '0.3' },
      { zh: '基础价值', en: 'Base value', vz: '16,000' },
      { zh: '触发', en: 'Trigger', vz: '换弹到金色窗口时再按一次换弹键', ve: 'Press reload again inside the gold window' },
      { zh: '窗口', en: 'Window', vz: '进度约 62% 处，0.16–0.30 秒', ve: 'At about 62%, 0.16–0.30 s wide' },
      { zh: '来源', en: 'Source', vz: '急速团长掉落 20% / 钟守的旧物匣（好感 5 级，20 贝壳）', ve: "20% from Speedy Group Commander / Bell Keeper's Keepsakes (affinity Lv.5, 20 seashells)" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500107' },
    ],
    links: ['/equipment/silence-bell', '/systems/affinity-marriage'],
  },
  '/equipment/flight-totem': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '效果', en: 'Effect', vz: '按住翻滚键起飞，松开滑翔', ve: 'Hold Dash to fly, release to glide' },
      { zh: '代价', en: 'Cost', vz: '持续消耗体力', ve: 'Drains stamina while airborne' },
      { zh: '死亡掉落', en: 'Drops on death', vz: '装备在槽位时保留', ve: 'Kept while equipped in its slot' },
      { zh: '来源', en: 'Source', vz: '焚天龙皇（15% 掉率）', ve: 'Skyburner Dragon Lord (15%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500010' },
    ],
    links: ['/bosses/dragon-king', '/equipment/reverse-scale'],
  },
  '/equipment/reverse-scale': {
    eyebrowZh: '图腾 · 一次性',
    eyebrowEn: 'Totem · One-shot',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '触发', en: 'Trigger', vz: '血量降到 1 或以下', ve: 'HP drops to 1 or below' },
      { zh: '回复', en: 'Heal', vz: '最大生命值 50%', ve: '50% of max HP' },
      { zh: '反击', en: 'Counter', vz: '8 向棱彩弹，每颗 15 伤害', ve: '8 prism bolts, 15 damage each' },
      { zh: '触发后', en: 'After trigger', vz: '0.5 秒无敌，然后碎裂消失', ve: '0.5 s invuln, then shatters' },
      { zh: '来源', en: 'Source', vz: '焚天龙皇（39% 掉率）', ve: 'Skyburner Dragon Lord (39%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500013' },
    ],
    links: ['/bosses/dragon-king', '/equipment/flight-totem'],
  },
  '/equipment/roll-call-ledger': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '重量', en: 'Weight', vz: '0.3' },
      { zh: '基础价值', en: 'Base value', vz: '20,000' },
      { zh: '触发', en: 'Trigger', vz: '5 秒内直接命中 3 名不同敌人', ve: 'Directly hit 3 different enemies within 5 s' },
      { zh: '冷却', en: 'Cooldown', vz: '6 秒', ve: '6 s' },
      { zh: '追加伤害', en: 'Bonus damage', vz: '每人 20 + 自己的点名一击伤害 × 25%', ve: 'Per target: 20 + 25% of its own marking hit' },
      { zh: '来源', en: 'Source', vz: '浮舟的航前杂货（天空岛登云码头，好感 3 级）', ve: "Fuzhou's Departure Supplies (Cloudrise Dock, Sky Islands, affinity Lv.3)" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500106' },
    ],
    links: ['/npcs/', '/systems/affinity-marriage'],
  },
  '/equipment/pass-the-bomb': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '重量', en: 'Weight', vz: '0.3' },
      { zh: '基础价值', en: 'Base value', vz: '18,000' },
      { zh: '触发', en: 'Trigger', vz: '直伤敌人挂弹，携带者攻击转移', ve: 'Directly hit an enemy to plant; the carrier passes it by hitting someone' },
      { zh: '引信 / 冷却', en: 'Fuse / Cooldown', vz: '5 秒 / 12 秒', ve: '5 s / 12 s' },
      { zh: '半径', en: 'Radius', vz: '3 米', ve: '3 m' },
      { zh: '基础伤害', en: 'Base damage', vz: '玩家 40 / 其他 160，周围友方免伤', ve: 'Player 40 / others 160; nearby allies are spared' },
      { zh: '来源', en: 'Source', vz: '浮舟的航前杂货（好感 3 级）', ve: "Fuzhou's Departure Supplies (affinity Lv.3)" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500109' },
    ],
    links: ['/equipment/roll-call-ledger', '/systems/affinity-marriage'],
  },
  '/equipment/silence-bell': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '重量', en: 'Weight', vz: '0.4' },
      { zh: '基础价值', en: 'Base value', vz: '18,000' },
      { zh: '效果', en: 'Effect', vz: '80 点护罩，先于生命吃敌方伤害', ve: 'An 80-point ward that takes enemy damage before your health' },
      { zh: '回充', en: 'Refill', vz: '挨打 5 秒后每秒 20；打碎后至少 9 秒', ve: '20/s from 5 s after the last hit; at least 9 s after shattering' },
      { zh: '不吃', en: 'Ignores', vz: '持续伤害、装备效果', ve: 'Damage over time, equipment effects' },
      { zh: '来源', en: 'Source', vz: '钟守的铜钟罩（无声钟守好感 5 级，30 贝壳）', ve: "Bell Keeper's Bronze Ward (Silent Bell Keeper, affinity Lv.5, 30 seashells)" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500220' },
    ],
    links: ['/equipment/reload-metronome', '/equipment/energy-shield', '/systems/affinity-marriage'],
  },
  '/equipment/empty-magazine-mine': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '重量', en: 'Weight', vz: '0.5' },
      { zh: '基础价值', en: 'Base value', vz: '16,000' },
      { zh: '触发', en: 'Trigger', vz: '同枪至少开火 6 次后打空弹匣', ve: 'Fire the same gun at least 6 times, then empty its magazine' },
      { zh: '引信 / 冷却', en: 'Fuse / Cooldown', vz: '1.5 秒 / 6 秒', ve: '1.5 s / 6 s' },
      { zh: '伤害 / 半径', en: 'Damage / Radius', vz: '160 点物理效果伤害 / 4 米', ve: '160 physical effect damage / 4 m' },
      { zh: '来源', en: 'Source', vz: '炸弹狂人专属掉落 20%（原版地图也可）', ve: '20% exclusive drop from Mad Bomber (vanilla maps included)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500105' },
    ],
  },
  '/equipment/energy-shield': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '体甲', en: 'Body armor', vz: '+3' },
      { zh: '效果', en: 'Effect', vz: '正面受击，部分伤害转为回血', ve: 'Frontal hits partly convert into healing' },
      { zh: '获取', en: 'Availability', vz: '呆头鹅掉落 20% / 叮当商店（好感 5 级）', ve: '20% from Goofy Goose / Dingdang\'s Shop (Affinity 5)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500050' },
    ],
  },
  '/equipment/thunder-ring': {
    eyebrowZh: '图腾',
    eyebrowEn: 'Totem',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '效果', en: 'Effect', vz: '受击蓄力，满层放出雷电', ve: 'Stores charge when hit; releases lightning at full stacks' },
      { zh: '蓄力', en: 'Charge', vz: '每次被攻击命中 +1 层，最多 5 层（持续伤害不计）', ve: '+1 stack per hit taken, max 5 (damage over time excluded)' },
      { zh: '蓄力冷却', en: 'Stack cooldown', vz: '0.3 秒', ve: '0.3 s' },
      { zh: '衰减', en: 'Decay', vz: '8 秒未受击清空', ve: 'All stacks drop after 8 s without a hit' },
      { zh: '释放', en: 'Release', vz: '40 点 + 这一击实伤的 60%', ve: '40 flat + 60% of that hit\'s damage' },
      { zh: '获取', en: 'Availability', vz: '三枪哥掉落 20% / 叮当商店（好感 5 级）', ve: '20% from Triple-Shot Man / Dingdang\'s Shop (Affinity 5)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500052' },
    ],
  },

  // ── 套装 ────────────────────────────────────────────────
  '/equipment/dragon-set': {
    eyebrowZh: '套装 · 2 件',
    eyebrowEn: 'Armor set · 2 pieces',
    rows: [
      // 品质来自 Assets/Equipment/dragon_equipment 预制体（Config 不设 Quality，随预制体走）
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '部件', en: 'Pieces', vz: '赤龙首（头盔）/ 焰鳞甲（护甲）', ve: 'Crimson Dragon Helm / Flame Scale Armor' },
      { zh: '护甲 / 耐久', en: 'Armor / Durability', vz: '7 / 200（每件）', ve: '7 / 200 each' },
      { zh: '套装效果', en: 'Set bonus', vz: '挨的火焰伤害下一帧补回 80%（不是免伤）', ve: '80% of the fire damage you take is healed back the next frame (not immunity)' },
      { zh: '冲刺', en: 'Dash', vz: '3 米 / 冷却 1.5 秒', ve: '3 m / 1.5 s cooldown' },
      { zh: '定位', en: 'Role', vz: '过渡装', ve: 'Mid-game set' },
      { zh: '来源', en: 'Source', vz: '龙裔遗族', ve: 'Dragon Descendant' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500003 / 500004' },
    ],
    links: ['/bosses/dragon-descendant', '/equipment/dragon-king-set'],
  },
  '/equipment/dragon-king-set': {
    eyebrowZh: '套装 · 2 件',
    eyebrowEn: 'Armor set · 2 pieces',
    rows: [
      // 品质来自 Assets/Equipment/dragonking_equipment 预制体（Config 不设 Quality，随预制体走）
      { zh: '品质', en: 'Rarity', vz: '8', tier: 8 },
      { zh: '部件', en: 'Pieces', vz: '龙皇之冕（头盔）/ 龙皇鳞铠（护甲）', ve: "Dragon Lord's Crown / Dragon Lord's Scale Mail" },
      { zh: '护甲 / 耐久', en: 'Armor / Durability', vz: '7 / 200（每件）', ve: '7 / 200 each' },
      { zh: '套装效果', en: 'Set bonus', vz: '挨的火焰伤害下一帧补回 80%（不是免伤）', ve: '80% of the fire damage you take is healed back the next frame (not immunity)' },
      { zh: '冲刺', en: 'Dash', vz: '6 米 + 3 米二段 / 冷却 0.5 秒', ve: '6 m + 3 m second dash / 0.5 s cooldown' },
      { zh: '定位', en: 'Role', vz: '毕业装', ve: 'Endgame set' },
      { zh: '来源', en: 'Source', vz: '焚天龙皇（每件 15% 掉率）', ve: 'Skyburner Dragon Lord (15% per piece)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500011 / 500012' },
    ],
    links: ['/bosses/dragon-king', '/equipment/dragon-set'],
  },
  '/equipment/frost-set': {
    eyebrowZh: '套装 · 2 件',
    eyebrowEn: 'Armor set · 2 pieces',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '部件', en: 'Pieces', vz: '霜冠（头盔）/ 寒冰铠甲（护甲）', ve: 'Frost Crown / Ice Armor' },
      { zh: '耐久', en: 'Durability', vz: '100' },
      { zh: '套装效果', en: 'Set bonus', vz: '冰伤 50% 回补；普攻 +5 冰伤、35% 冻结（1.1 秒冷却）；5 米内受击 30% 冻结对方（5 秒冷却）', ve: 'Ice damage 50% healed; basic hits +5 ice damage, 35% freeze (1.1 s cooldown); 30% to freeze attackers within 5 m (5 s cooldown)' },
      { zh: '获取', en: 'Availability', vz: '「???」Boss 掉落（每件 20%，原版地图也算）/ 叮当商店好感 6 级', ve: "\"???\" boss drop (20% per piece, vanilla raids too) / Dingdang's shop at affinity 6" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500053 / 500054' },
    ],
    links: ['/equipment/thunder-set'],
  },
  '/equipment/thunder-set': {
    eyebrowZh: '套装 · 2 件',
    eyebrowEn: 'Armor set · 2 pieces',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '6', tier: 6 },
      { zh: '部件', en: 'Pieces', vz: '雷神之角（头盔）/ 雷霆战甲（护甲）', ve: 'Thunder Horn / Thunder Armor' },
      { zh: '耐久', en: 'Durability', vz: '100' },
      { zh: '套装效果', en: 'Set bonus', vz: '电伤 50% 回补；普攻向 4 米内最多 2 敌各放 7 电伤电弧（1.4 秒冷却）；6 米内受击 25% 反震 3 米 / 12 电伤（5 秒冷却）', ve: 'Shock damage 50% healed; basic hits arc to up to 2 foes within 4 m for 7 damage each (1.4 s cooldown); 25% counter-shock when hit within 6 m, 3 m / 12 damage (5 s cooldown)' },
      { zh: '获取', en: 'Availability', vz: '风暴区 Boss 掉落（每件 20%，原版地图也算）/ 叮当商店好感 6 级', ve: "Storm Zone boss drop (20% per piece, vanilla raids too) / Dingdang's shop at affinity 6" },
      { zh: '物品 ID', en: 'Internal ID', vz: '500055 / 500056' },
    ],
    links: ['/equipment/frost-set'],
  },
  '/equipment/sky-island-starworks-gear': {
    eyebrowZh: '天空岛 · 4 件',
    eyebrowEn: 'Sky Island · 4 pieces',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '部件', en: 'Pieces', vz: '星铜护目盔 / 星炉背甲 / 星炉背囊 / 观星镜盔', ve: "Starbrass Visor Helm / Starfurnace Harness / Starfurnace Pack / Stargazer's Lens Helm" },
      { zh: '耐久', en: 'Durability', vz: '70 / 100 / 无 / 50', ve: '70 / 100 / none / 50' },
      { zh: '岛上用处', en: 'On the isles', vz: '星铜盔 / 星炉甲 / 星炉背囊任穿两件：渡口工台少耗 1 片残铜片；观星镜盔站定标敌', ve: 'Any two helm / harness / pack pieces: one less brass scrap at the dock; the lens helm spots enemies' },
      { zh: '获取', en: 'Availability', vz: '残星匠首必掉一件（35 / 35 / 30%）/ 瞭台观星手 30% 掉镜盔', ve: 'Starforge Foreman always drops one (35 / 35 / 30%) / Overlook Stargazer 30% lens helm' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500086–500089' },
    ],
    links: ['/maps/sky-island', '/equipment/sky-island-lords-gear', '/equipment/sky-island-chiefs-gear'],
  },
  '/equipment/sky-island-lords-gear': {
    eyebrowZh: '天空岛 · 6 件',
    eyebrowEn: 'Sky Island · 6 pieces',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '5', tier: 5 },
      { zh: '部件', en: 'Pieces', vz: '根须面罩 / 藤编甲 / 悬根箭囊 / 青穗斗笠 / 蓑衣甲 / 谷囊', ve: 'Rootweave Mask / Vinewoven Cuirass / Hanging-Root Quiver / Greenear Straw Hat / Straw Raincoat / Grain Sack' },
      { zh: '耐久', en: 'Durability', vz: '40 / 100 / 无 / 60 / 90 / 无', ve: '40 / 100 / none / 60 / 90 / none' },
      { zh: '岛上用处', en: 'On the isles', vz: '悬根猎装任穿两件：搜刮箱出特产的机会翻倍；蓑衣农装任穿两件：割青穗草多一份', ve: 'Any two rootweave pieces: island goods in crates twice as often; any two straw-cloak pieces: one more greenear per cut' },
      { zh: '获取', en: 'Availability', vz: '悬根猎首、穗镰各必掉一件（35 / 35 / 30%）', ve: 'Hanging-Root Huntmaster and Grain Sickle each always drop one (35 / 35 / 30%)' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500090–500092, 500094–500096' },
    ],
    links: ['/maps/sky-island', '/equipment/sky-island-starworks-gear', '/equipment/sky-island-chiefs-gear'],
  },
  '/equipment/sky-island-chiefs-gear': {
    eyebrowZh: '天空岛 · 7 件',
    eyebrowEn: 'Sky Island · 7 pieces',
    rows: [
      { zh: '品质', en: 'Rarity', vz: '4–5' },
      { zh: '部件', en: 'Pieces', vz: '旧邮包 / 静听耳罩 / 苔纱面罩 / 镜纹甲 / 断风兜帽 / 断风披甲 / 断风行囊', ve: 'Old Mailbag / Rainhush Earmuffs / Mossgauze Mask / Mirrorgrain Plate / Galebreaker Hood / Galebreaker Mantle / Galebreaker Pack' },
      { zh: '耐久', en: 'Durability', vz: '无 / 40 / 40 / 80 / 50 / 70 / 无', ve: 'none / 40 / 40 / 80 / 50 / 70 / none' },
      { zh: '岛上用处', en: 'On the isles', vz: '邮包多一封信；耳罩预警更久；面罩让云蚋不躲；镜纹甲免物证与折翎和解；断风套任穿两件桥上快 12%', ve: 'Mailbag: one more letter; earmuffs: longer warnings; mask: gnats stop dodging; plate: reconcile with Zheling without the letter or chart; any two Galebreaker pieces: 12% faster on bridges' },
      { zh: '获取', en: 'Availability', vz: '截信人 / 听雨人 / 蚋笛翁 / 镜中客各 30%；三位断风游猎各 40%', ve: 'Waylayer / Rain Listener / Gnat Piper / Mirror Guest 30% each; the three Galebreakers (Chaser / Stalker / Warden) 40% each' },
      { zh: '物品 ID', en: 'Internal ID', vz: '500093, 500097–500102' },
    ],
    links: ['/maps/sky-island', '/equipment/sky-island-starworks-gear', '/equipment/sky-island-lords-gear'],
  },

  // ── 游戏模式 ────────────────────────────────────────────
  // 「带什么进 / 打多少波 / 掉不掉箱子 / 抽不抽词条」是选模式时唯一要比的四件事，
  // 从前分散在各页的「怎么进」「通关奖励」「核心规则」三节里，比一次要开三页。
  '/game-modes/standard': {
    eyebrowZh: '游戏模式 · 竞技场',
    eyebrowEn: 'Game mode · Arena',
    rows: [
      { zh: '入场', en: 'Entry', vz: 'BossRush 船票', ve: 'BossRush ticket' },
      { zh: '装备要求', en: 'Loadout', vz: '不限', ve: 'Bring anything' },
      { zh: '波次', en: 'Waves', vz: '有限波次', ve: 'Finite' },
      { zh: '掉落', en: 'Loot', vz: '杀 Boss 掉箱子', ve: 'Boss kills drop crates' },
      { zh: '变异词条', en: 'Mutators', vz: '不抽（出征令开局）', ve: 'No (War Writ)' },
      { zh: '地图', en: 'Maps', vz: '9 张任选', ve: 'Any of the 9' },
      { zh: '难度', en: 'Difficulty', vz: '★★☆☆☆' },
    ],
    links: ['/items/key-items', '/guides/beginner-route', '/game-modes/infinite-hell'],
  },
  '/game-modes/infinite-hell': {
    eyebrowZh: '游戏模式 · 无限',
    eyebrowEn: 'Game mode · Endless',
    rows: [
      { zh: '入场', en: 'Entry', vz: '船票 + 路牌选「无间炼狱」', ve: 'Ticket + pick Infinite Hell' },
      { zh: '装备要求', en: 'Loadout', vz: '不限', ve: 'Bring anything' },
      { zh: '波次', en: 'Waves', vz: '无限，逐波增强', ve: 'Endless, scaling' },
      { zh: '掉落', en: 'Loot', vz: '不掉箱子，改发现金', ve: 'Cash instead of crates' },
      { zh: '变异词条', en: 'Mutators', vz: '不抽（出征令开局）', ve: 'No (War Writ)' },
      { zh: '难度', en: 'Difficulty', vz: '★★★★☆' },
    ],
    links: ['/guides/hell-and-mode-d', '/systems/mutators'],
  },
  '/game-modes/mode-d': {
    eyebrowZh: '游戏模式 · 成长',
    eyebrowEn: 'Game mode · Progression',
    rows: [
      { zh: '入场', en: 'Entry', vz: 'BossRush 船票', ve: 'BossRush ticket' },
      { zh: '装备要求', en: 'Loadout', vz: '裸装（背包与宠物包都要清空）', ve: 'Empty kit, empty bags' },
      { zh: '波次', en: 'Waves', vz: '无限', ve: 'Endless' },
      { zh: '掉落', en: 'Loot', vz: '系统随机发装备 + 掉箱子', ve: 'Random issued gear plus crates' },
      { zh: '变异词条', en: 'Mutators', vz: '抽', ve: 'Yes' },
      { zh: '难度', en: 'Difficulty', vz: '★★★☆☆' },
    ],
    links: ['/guides/hell-and-mode-d'],
  },
  '/game-modes/mode-e': {
    eyebrowZh: '游戏模式 · 沙盒',
    eyebrowEn: 'Game mode · Sandbox',
    rows: [
      { zh: '入场', en: 'Entry', vz: '营旗（进场消耗）', ve: 'Faction banner (consumed)' },
      { zh: '装备要求', en: 'Loadout', vz: '裸装', ve: 'Empty kit' },
      { zh: '波次', en: 'Waves', vz: '无（沙盒混战）', ve: 'None — open brawl' },
      { zh: '掉落', en: 'Loot', vz: '只有打敌对阵营才掉', ve: 'Only from hostile factions' },
      { zh: '变异词条', en: 'Mutators', vz: '抽', ve: 'Yes' },
      { zh: '难度', en: 'Difficulty', vz: '★★★☆☆' },
    ],
    links: ['/guides/mode-e-strategy', '/items/mode-items'],
  },
  '/game-modes/mode-f': {
    eyebrowZh: '游戏模式 · 计时',
    eyebrowEn: 'Game mode · Timed',
    rows: [
      { zh: '入场', en: 'Entry', vz: '船票 + 血猎收发器（都消耗）', ve: 'Ticket + transponder (both consumed)' },
      { zh: '装备要求', en: 'Loadout', vz: '裸装', ve: 'Empty kit' },
      { zh: '节奏', en: 'Structure', vz: '四阶段，失血越来越快', ve: 'Four phases, bleed accelerates' },
      { zh: '掉落', en: 'Loot', vz: '杀 Boss 掉箱子', ve: 'Boss kills drop crates' },
      { zh: '变异词条', en: 'Mutators', vz: '抽', ve: 'Yes' },
      { zh: '难度', en: 'Difficulty', vz: '★★★★★' },
    ],
    links: ['/guides/mode-f-strategy'],
  },
  '/game-modes/mode-g': {
    eyebrowZh: '游戏模式 · 编排',
    eyebrowEn: 'Game mode · Scripted',
    rows: [
      { zh: '入场', en: 'Entry', vz: '船票 + 宿命回响信物', ve: 'Ticket + Fate Echo relic' },
      { zh: '装备要求', en: 'Loadout', vz: '保留当前装备', ve: 'Keep your own gear' },
      { zh: '波次', en: 'Waves', vz: '九波三幕，固定编排', ve: 'Nine waves, three acts, fixed' },
      { zh: '掉落', en: 'Loot', vz: '仅第 9 波胜利后发放', ve: 'Only after clearing wave 9' },
      { zh: '变异词条', en: 'Mutators', vz: '不抽', ve: 'No' },
      { zh: '难度', en: 'Difficulty', vz: '★★★★★' },
    ],
    links: ['/guides/mode-g-strategy', '/items/key-items'],
  },
  '/game-modes/zombie-mode': {
    eyebrowZh: '游戏模式 · 独立生存',
    eyebrowEn: 'Game mode · Standalone',
    rows: [
      { zh: '入场', en: 'Entry', vz: '尸潮邀请函', ve: 'Horde invitation' },
      { zh: '装备要求', en: 'Loadout', vz: '裸装（物品自动转仓库）', ve: 'Auto-stashed on entry' },
      { zh: '结构', en: 'Structure', vz: 'Roguelite 生存，无尽尸潮', ve: 'Roguelite survival, endless horde' },
      { zh: '经济', en: 'Economy', vz: '净化点数（自成一套）', ve: 'Purification points, self-contained' },
      { zh: '变异词条', en: 'Mutators', vz: '不抽（另有局内奖励）', ve: 'No — own reward track' },
      { zh: '难度', en: 'Difficulty', vz: '★★★★☆' },
    ],
  },
  '/game-modes/mode-h': {
    eyebrowZh: '游戏模式 · 看台押注',
    eyebrowEn: 'Game mode · Spectator betting',
    rows: [
      { zh: '入场', en: 'Entry', vz: '船票（码头船上选「黑市鸭王杯」）', ve: 'Ticket, via the dock boat menu' },
      { zh: '装备要求', en: 'Loadout', vz: '不限，全程在看台观战', ve: 'Anything — you watch from the stands' },
      { zh: '结构', en: 'Structure', vz: '一季六场，每场蓝红两队 Boss 互殴', ve: 'Six matches a season, two boss teams brawl each match' },
      { zh: '你能做的', en: 'Your input', vz: '押哪队、押多少、每场拍一次铃', ve: 'Pick a team, set the bet, ring the bell once per match' },
      { zh: '变异词条', en: 'Mutators', vz: '不抽', ve: 'No' },
      { zh: '地图', en: 'Maps', vz: '能摆下擂台的 BossRush 地图', ve: 'BossRush maps that fit an arena' },
      { zh: '难度', en: 'Difficulty', vz: '★★★☆☆' },
    ],
  },

  // ── 独立出击地图 ────────────────────────────────────────
  '/maps/sky-island': {
    eyebrowZh: '独立出击地图',
    eyebrowEn: 'Standalone raid map',
    rows: [
      { zh: '怎么去', en: 'Getting there', vz: '做完杰夫的「云上的坐标」，在基地船边出发', ve: "Finish Jeff's Coordinates Above the Clouds, then leave from the boat at base" },
      { zh: '快速出发', en: 'Quick Departure', vz: '5,000（先钉路牌）', ve: '5,000 (mark the signpost first)' },
      { zh: '撤离', en: 'Extraction', vz: '码头光环一直开着，站 3 秒', ve: 'The dock ring is always open; stand in it for 3 s' },
      { zh: '主线', en: 'Main goal', vz: '修好风标和星灯，去归航钟庭敲钟', ve: 'Fix the wind beacon and the star lamp, then ring the bell' },
    ],
    links: [
      '/bosses/storm-envoys',
      '/equipment/sky-island-starworks-gear',
      '/equipment/sky-island-lords-gear',
      '/equipment/sky-island-chiefs-gear',
    ],
  },
  '/maps/tidegate': {
    eyebrowZh: '独立出击地图',
    eyebrowEn: 'Standalone raid map',
    rows: [
      { zh: '怎么去', en: 'Getting there', vz: '读过闸伯的信，从地堡下水道坐竹筏', ve: "Read Old Zha's letter, then take the raft in the bunker sewer" },
      { zh: '快速出发', en: 'Quick Departure', vz: '3,000（先钉路牌）', ve: '3,000 (mark the signpost first)' },
      { zh: '撤离', en: 'Extraction', vz: '公路检查站随时能走，站 10 秒', ve: 'The Highway Checkpoint is always open; stand there for 10 s' },
      { zh: '头目', en: 'Boss', vz: '沙老大 · 铅锤（1,500 血）', ve: 'Leadline, the Dredge Boss (1,500 HP)' },
    ],
    links: ['/bosses/storm-envoys'],
  },
  '/maps/last-shift-yard': {
    eyebrowZh: '独立出击地图',
    eyebrowEn: 'Standalone raid map',
    rows: [
      { zh: '怎么去', en: 'Getting there', vz: '仓库区西场第二座龙门吊外，找余响剪票', ve: 'Hidden Warehouse, west yard, past the second gantry crane: see Yu Xiang' },
      { zh: '快速出发', en: 'Quick Departure', vz: '2,000（先钉路牌）', ve: '2,000 (mark the signpost first)' },
      { zh: '撤离', en: 'Extraction', vz: '北公路随时能走；末班车进站后有卡口', ve: 'The north road is always open; a checkpoint goes up once the last train is in' },
      { zh: '头目', en: 'Boss', vz: '押运长（1,000 血）', ve: 'Chief Escort (1,000 HP)' },
    ],
    links: ['/bosses/storm-envoys'],
  },
  '/maps/myriad-rooms': {
    eyebrowZh: '独立出击地图',
    eyebrowEn: 'Standalone raid map',
    rows: [
      { zh: '怎么去', en: 'Entry', vz: '基地大厅的纸门，免费', ve: 'Paper door in the base hall, free' },
      { zh: '快速出发', en: 'Quick Departure', vz: '钉路牌后每次 3,000', ve: '3,000 after nailing up the sign' },
      { zh: '险境档位', en: 'Raid tier', vz: '0–12', ve: '0–12' },
      { zh: '撤离', en: 'Extraction', vz: '六种方式', ve: 'Six ways home' },
    ],
    links: ['/maps/myriad-rooms-pairs', '/maps/myriad-rooms-chiefs'],
  },
  '/maps/moonwatch': {
    eyebrowZh: '独立出击地图',
    eyebrowEn: 'Standalone raid map',
    rows: [
      { zh: '怎么去', en: 'Getting there', vz: '解锁农场镇两个信标，从 13 号门车库坐班车', ve: 'Unlock both Farm Town beacons, then take the bus behind door 13' },
      { zh: '快速出发', en: 'Quick Departure', vz: '3,000（先钉路牌）', ve: '3,000 (mark the signpost first)' },
      { zh: '撤离', en: 'Extraction', vz: '十处，每趟开的不一样', ve: 'Ten points; which ones open changes every run' },
      { zh: '头目', en: 'Bosses', vz: '16 名头目 + 30 名地盘头目', ve: '16 chiefs + 30 turf chiefs' },
    ],
    links: ['/maps/moonwatch-dam', '/maps/moonwatch-valley', '/maps/moonwatch-chiefs', '/bosses/stormlord'],
  },

  // ── NPC ─────────────────────────────────────────────────
  '/npcs/goblin': {
    eyebrowZh: 'NPC · 基地',
    eyebrowEn: 'NPC · Base',
    rows: [
      { zh: '身份', en: 'Role', vz: '哥布林工匠', ve: 'Goblin smith' },
      { zh: '提供', en: 'Services', vz: '装备重铸 / 词缀锻造', ve: 'Reforging and affix forging' },
      { zh: '好感度', en: 'Affinity', vz: '10 级，可结婚', ve: '10 tiers, marriable' },
    ],
    links: ['/systems/reforge', '/systems/affix-forge', '/systems/affinity-marriage'],
  },
  '/npcs/nurse': {
    eyebrowZh: 'NPC · 基地',
    eyebrowEn: 'NPC · Base',
    rows: [
      { zh: '身份', en: 'Role', vz: '前 J-Lab 医疗研究员', ve: 'Ex-J-Lab medical researcher' },
      { zh: '提供', en: 'Services', vz: '恢复满血 / 清除可治疗的负面状态', ve: 'Full healing / removal of treatable debuffs' },
      { zh: '好感度', en: 'Affinity', vz: '10 级，可结婚', ve: '10 tiers, marriable' },
    ],
    links: ['/systems/affinity-marriage', '/items/npc-items'],
  },
  '/npcs/courier': {
    eyebrowZh: 'NPC · 随行',
    eyebrowEn: 'NPC · On call',
    rows: [
      { zh: '身份', en: 'Role', vz: '快递员', ve: 'Courier' },
      { zh: '提供', en: 'Services', vz: '基地与竞技场内的仓库存取', ve: 'Stash access in base and arena' },
      { zh: '整包寄存道具', en: 'Bulk shipping item', vz: '阿稳的快递令', ve: "Awen's courier token" },
    ],
    links: ['/items/npc-items'],
  },
}
