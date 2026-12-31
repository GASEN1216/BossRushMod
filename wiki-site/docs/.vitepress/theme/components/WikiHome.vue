<script setup lang="ts">
/**
 * WikiHome — 首页门户。
 *
 * 首页的职责是**分流**：第一次来的人看见怎么开始，回来的人看见改了什么，
 * 查东西的人两跳之内能到任意条目。所以地图放实景、Boss 放立绘、装备和系统按组把
 * 图标全摊开，剩下的小类目收在最后一排。
 *
 * 数据全部来自 structure.mts / changelog.data.mts / stats.data.mts，
 * 首页没有自己的一份清单，不会出现「侧栏加了条目、首页忘了同步」。
 */
import { computed } from 'vue'
import { useData } from 'vitepress'
import WikiIcon from './WikiIcon.vue'
import WikiCardGrid from './WikiCardGrid.vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { usePageLinks } from '../composables/usePageLinks'
import { groupEntries } from '../composables/useNavbox'
import { enemyTableAnchor } from '../../data/slug.mts'
import { CHANGELOG_CATEGORY, type WikiCategory, type WikiEntry } from '../../data/structure.mts'
import { data as releases, type ChangelogRelease } from '../../data/changelog.data.mts'
import { data as wikiStats } from '../../data/stats.data.mts'

const ui = useUiText()
const { theme } = useData()
const { repo, issues } = usePageLinks()
const {
  t, href, categories, entryLabel, entryBlurb, entryTag, categoryLabel, categoryBlurb, locale, tierOf,
} = useWiki()

const feedHref = computed<string | null>(() => theme.value.feedUrl ?? null)

const norm = (path: string) => path.replace(/\/$/, '')
const category = (id: string) => categories.find((c) => c.id === id) as WikiCategory
/** 类目里除主页外的条目 */
const entriesOf = (c: WikiCategory) => c.entries.filter((e: WikiEntry) => norm(e.path) !== norm(c.path))

const modes = category('game-modes')
const bosses = category('bosses')
const maps = category('maps')
const equipment = category('equipment')

/**
 * 速览数字都是数出来的，不写死——加条目时数字自己跟着变。
 * 成就与竞技场地图没有独立条目，由 stats.data.mts 在构建期从 WikiContent 正文里数
 * （句式变了会归零，这里兜底回老数字）。
 */
const stats = computed(() => [
  { n: entriesOf(maps).filter((e) => e.cover).length, zh: '张独立出击地图', en: 'standalone raid maps' },
  { n: wikiStats.maps || 9, zh: '张竞技场地图', en: 'arena maps' },
  { n: entriesOf(modes).length, zh: '个游戏模式', en: 'game modes' },
  { n: entriesOf(bosses).length, zh: '个原创 Boss', en: 'original bosses' },
  { n: entriesOf(equipment).length, zh: '篇装备指南', en: 'equipment guides' },
  { n: wikiStats.achievements || 61, zh: '个成就', en: 'achievements' },
])

const latest = releases[0]
const news = releases.slice(0, 5)
const notesOf = (release: ChangelogRelease) =>
  (locale.value === 'en' ? release.notesEn : release.notesZh) ?? []

/** 条目多、又有天然分组的两个类目：组名在左，图标在右 */
const walls = computed(() =>
  [equipment, category('systems')].map((c) => ({
    category: c,
    groups: groupEntries(c, locale.value, ui.value.otherEntries),
  }))
)

/** 每条都带一句说明的类目盒 */
const lists = [
  { category: category('guides'), width: 'box-half' },
  { category: category('npcs'), width: 'box-quarter' },
  { category: category('items'), width: 'box-quarter' },
]

/** 条目很少的类目只放一枚入口 */
const corners = ['getting-started', 'achievements', 'easter-eggs', 'donor-items'].map(category)

/** 打着打着要回来翻的几页。对比表和抗性表长在类目页里，从这里直达 */
const lookups = [
  { path: '/equipment/', hash: '#compare', zh: '装备对比表', en: 'Gear comparison' },
  { path: '/bosses/', hash: '#' + enemyTableAnchor('custom-bosses'), zh: '敌人抗性', en: 'Enemy resistances' },
  { path: '/systems/loot-rewards', hash: '', zh: '掉落与奖励', en: 'Loot and rewards' },
  { path: '/systems/raid-tiers', hash: '', zh: '险境档位', en: 'Raid tiers' },
  { path: '/achievements/', hash: '', zh: '成就大全', en: 'Achievements' },
  { path: '/systems/configuration', hash: '', zh: '配置选项', en: 'Settings' },
]

const firstSteps = [
  {
    path: '/getting-started/installation',
    zh: '装上 Mod',
    en: 'Install the mod',
    dz: '创意工坊订阅，四步搞定',
    de: 'Subscribe on Workshop — four steps',
  },
  {
    path: '/getting-started/first-steps',
    zh: '买船票或出海',
    en: 'Enter arena or raid',
    dz: '买船票打竞技场，或前往独立出击地图',
    de: 'Grab a ticket for the arena, or sail out on a raid',
  },
  {
    path: '/guides/beginner-route',
    zh: '按新手路线打',
    en: 'Follow the beginner route',
    dz: '从龙裔遗族刷到毕业装',
    de: 'From Dragon Descendant to endgame gear',
  },
]
</script>

<template>
  <div id="mainpage-wrapper">
    <!-- ── 抬头 ────────────────────────────────────────── -->
    <div id="box-wikiheader" class="terraria">
      <div class="inner">
        <div class="main-title">
          <h1 class="welcome">{{ t('欢迎来到 异象 Wiki', 'Welcome to the Anomaly Wiki') }}</h1>
          <p class="tagline">
            {{
              t(
                '《逃离鸭科夫》（Escape from Duckov）大型模组「异象」（原名 BossRush · 晴岚群岛）的百科，由玩家编写与维护。',
                'The community-written reference for Anomaly (formerly BossRush · Qinglan Archipelago), a mod for Escape from Duckov.'
              )
            }}
          </p>
          <div class="dotlist statistics">
            <ul>
              <li v-for="s in stats" :key="s.en">
                <strong>{{ s.n }}</strong> {{ locale === 'en' ? s.en : s.zh }}
              </li>
            </ul>
          </div>
        </div>

        <div class="related-info">
          <a v-if="latest" id="latest-version" :href="href(latest.path)">
            <span class="latest-version__label">{{ ui.latestVersion }}</span>
            <span class="latest-version__number">v{{ latest.version }}</span>
            <time v-if="latest.date" :datetime="latest.date">{{ latest.date }}</time>
          </a>
          <div class="header-links">
            <a :href="href(CHANGELOG_CATEGORY.path)">
              <span class="tw-icon tw-icon--history" aria-hidden="true" />{{ ui.changelog }}
            </a>
            <a v-if="feedHref" :href="feedHref">
              <span class="tw-icon tw-icon--rss" aria-hidden="true" />{{ ui.feed }}
            </a>
            <a :href="href('/getting-started/overview')">
              <span class="tw-icon tw-icon--help" aria-hidden="true" />{{ ui.help }}
            </a>
            <a :href="repo" target="_blank" rel="noopener">
              <span class="tw-icon tw-icon--github" aria-hidden="true" />GitHub
            </a>
          </div>
        </div>
      </div>
    </div>

    <!-- ── 盒子阵列 ────────────────────────────────────── -->
    <div id="main-section">
      <!-- 从这里开始 -->
      <section class="infocard compact terraria box-start">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main">{{ t('从这里开始', 'Start here') }}</h2>
          </div>
        </div>
        <p class="introtext">
          {{
            t(
              '带上装备，在「异象」的五张独立出击地图里探索。推开基地大厅的纸门，去万间的屋脊上找路。也可以挑战 12 档险境、收集百兽志图鉴、持船票进 BossRush 竞技场，或在末日丧尸模式里求生。',
              'Explore five standalone raid maps with your own gear. Open the paper door in the base lobby to walk the rooftops of The Myriad. Take on 12 Raid Tiers, fill the Bestiary, spend a ticket in the BossRush arena or fight to survive Zombie Mode.'
            )
          }}
        </p>
        <ol class="startsteps">
          <li v-for="(step, i) in firstSteps" :key="step.path">
            <a :href="href(step.path)">
              <span class="stepnum" aria-hidden="true">{{ i + 1 }}</span>
              <span>
                <span class="steptitle">{{ locale === 'en' ? step.en : step.zh }}</span>
                <span class="stepdesc">{{ locale === 'en' ? step.de : step.dz }}</span>
              </span>
            </a>
          </li>
        </ol>
        <p class="lookups">
          <span class="lookups__label">{{ t('常查', 'Look up') }}</span>
          <a v-for="l in lookups" :key="l.zh" :href="href(l.path) + l.hash">{{ t(l.zh, l.en) }}</a>
        </p>
      </section>

      <!-- 最近更新：日期和要点都取自日志原文（scripts/changelog-notes.mjs） -->
      <section class="infocard compact terraria box-news">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main">
              <a :href="href(CHANGELOG_CATEGORY.path)">{{ t('最近更新', 'Recent updates') }}</a>
            </h2>
          </div>
        </div>
        <ol class="newslist">
          <li v-for="release in news" :key="release.version">
            <a class="newslist__version" :href="href(release.path)">v{{ release.version }}</a>
            <time :datetime="release.date">{{ release.date.slice(5) }}</time>
            <span class="newslist__notes">{{ notesOf(release).join(' · ') }}</span>
          </li>
        </ol>
        <a class="box-more" :href="href(CHANGELOG_CATEGORY.path)">{{ ui.allVersions }} →</a>
      </section>

      <!-- 地图：实机截图 -->
      <section class="infocard compact terraria box-maps">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main"><a :href="href(maps.path)">{{ categoryLabel(maps) }}</a></h2>
            <span class="namenote">{{ categoryBlurb(maps) }}</span>
          </div>
        </div>
        <WikiCardGrid category="maps" only="raid" />
      </section>

      <!-- 游戏模式 -->
      <section class="infocard compact terraria box-modes">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main"><a :href="href(modes.path)">{{ categoryLabel(modes) }}</a></h2>
            <span class="namenote">{{ categoryBlurb(modes) }}</span>
          </div>
        </div>
        <ul class="mclist">
          <li v-for="entry in entriesOf(modes)" :key="entry.path">
            <a :href="href(entry.path)" :data-brs-ref="norm(entry.path)">
              <WikiIcon :icon="entry.icon" label="" :size="40" />
              <span class="mclist__text">
                <span class="mclist__name">
                  {{ entryLabel(entry) }}
                  <span class="mclist__tag">{{ entryTag(entry) }}</span>
                </span>
                <span class="mclist__blurb">{{ entryBlurb(entry) }}</span>
              </span>
            </a>
          </li>
        </ul>
      </section>

      <!-- Boss：立绘 -->
      <section class="infocard compact terraria box-bosses">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main"><a :href="href(bosses.path)">{{ categoryLabel(bosses) }}</a></h2>
          </div>
        </div>
        <ul class="portraits">
          <li v-for="entry in entriesOf(bosses)" :key="entry.path">
            <a :href="href(entry.path)" :data-brs-ref="norm(entry.path)">
              <WikiIcon :icon="entry.icon" label="" :size="96" />
              <span class="portraits__name">{{ entryLabel(entry) }}</span>
              <span class="portraits__tag">{{ entryTag(entry) }}</span>
            </a>
          </li>
        </ul>
      </section>

      <!-- 装备、系统：按组把图标摊开 -->
      <section
        v-for="wall in walls"
        :key="wall.category.id"
        class="infocard compact terraria"
      >
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main">
              <a :href="href(wall.category.path)">{{ categoryLabel(wall.category) }}</a>
            </h2>
            <span class="namenote">{{ categoryBlurb(wall.category) }}</span>
          </div>
        </div>
        <div v-for="group in wall.groups" :key="group.id" class="iconwall">
          <h3 class="iconwall__label">{{ group.label }}</h3>
          <ul>
            <li v-for="entry in group.entries" :key="entry.path">
              <a :href="href(entry.path)" :data-brs-ref="norm(entry.path)">
                <WikiIcon :icon="entry.icon" label="" :size="32" />
                <span class="wiki-tier" :data-tier="tierOf(entry.path)">{{ entryLabel(entry) }}</span>
              </a>
            </li>
          </ul>
        </div>
      </section>

      <!-- 攻略 / NPC / 物品 -->
      <section
        v-for="box in lists"
        :key="box.category.id"
        class="infocard compact terraria"
        :class="box.width"
      >
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main">
              <a :href="href(box.category.path)">{{ categoryLabel(box.category) }}</a>
            </h2>
          </div>
        </div>
        <ul class="mclist">
          <li v-for="entry in entriesOf(box.category)" :key="entry.path">
            <a :href="href(entry.path)" :data-brs-ref="norm(entry.path)">
              <WikiIcon :icon="entry.icon" label="" :size="32" />
              <span class="mclist__text">
                <span class="mclist__name">{{ entryLabel(entry) }}</span>
                <span class="mclist__blurb">{{ entryBlurb(entry) }}</span>
              </span>
            </a>
          </li>
        </ul>
      </section>

      <!-- 小类目的入口，加一句「怎么参与」 -->
      <section class="infocard compact terraria">
        <div class="main-heading">
          <div class="hgroup">
            <h2 class="main">{{ t('还有这些', 'And the rest') }}</h2>
          </div>
        </div>
        <ul class="mclist mclist--row">
          <li v-for="c in corners" :key="c.id">
            <a :href="href(c.path)">
              <WikiIcon :icon="c.icon" label="" :size="32" />
              <span class="mclist__text">
                <span class="mclist__name">{{ categoryLabel(c) }}</span>
                <span class="mclist__blurb">{{ categoryBlurb(c) }}</span>
              </span>
            </a>
          </li>
        </ul>
        <p class="contribute">
          <a :href="issues" target="_blank" rel="noopener">{{
            t('发现错漏、想补条目，来这里说一声', 'Spotted a mistake or a missing page? Tell us here')
          }}</a>
          <a :href="repo" target="_blank" rel="noopener">{{
            t('正文、代码和本站的源都在 GitHub', 'Content, code and this site are all on GitHub')
          }}</a>
        </p>
      </section>
    </div>
  </div>
</template>
