<script setup lang="ts">
/**
 * WikiInfobox — 条目页的速查框：名字、主图、一张属性表、相关条目、内部编号。
 *
 * 数据只有 data/infobox.mts 一份，正文一个字都不用改。
 *
 * 摆在哪——**正文第一个 h1 之后**，由 config.mts 的 infoboxSlotPlugin 在渲染期
 * 插进 token 流，组件在 theme/index.ts 全局注册。别搬回 Layout 的插槽里：
 * 那样 DOM 顺序会变成「框 → 标题」，宽屏上 h1 那条底线会整幅画过框身。
 * tests/WikiSiteThemeWiringGuard.py 同时守着这三处接线。
 *
 * 主图取哪张：导语里那张本条目的配图（config.mts 收进来的，多半是游戏里的真图标或
 * Boss 立绘）> 条目的实机截图（structure.mts 的 cover，地图页用）> 站点图标。
 *
 * 「物品 ID」这类内部编号从数据行里抽出来单独放底部灰条——和对比表里
 * 把它列进 HIDDEN 是同一个判断：给人查有用，摆在属性表里比没有意义。
 */
import { computed } from 'vue'
import { withBase } from 'vitepress'
import WikiIcon from './WikiIcon.vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { INFOBOX } from '../../data/infobox.mts'
import { canonicalPath, locate } from '../../data/structure.mts'

const props = defineProps<{ path?: string; image?: string; imageW?: number; imageH?: number }>()

const ui = useUiText()
const {
  canonical,
  located: routeLocated,
  locale,
  href,
  entryLabel,
  entryTag,
  entryByPath,
  coverOf,
  tierOf,
} = useWiki()

/** 规范路径：优先用注入时写死的 path，退回当前路由。 */
const key = computed(() => (props.path ? canonicalPath(props.path) : canonical.value))
const located = computed(() => (props.path ? locate(key.value) : routeLocated.value))
const box = computed(() => INFOBOX[key.value] ?? null)

const picture = computed(() => {
  if (props.image) return { src: withBase(props.image), w: props.imageW, h: props.imageH }
  return located.value ? coverOf(located.value.entry) : null
})

/** 内部编号：单独进底部灰条，不占属性表的行 */
const ID_LABELS = new Set(['物品 ID', 'Internal ID'])

const cells = computed(() =>
  (box.value?.rows ?? []).map((r) => ({
    label: locale.value === 'en' ? r.en : r.zh,
    value: locale.value === 'en' ? r.ve || r.vz : r.vz,
    tier: r.tier,
  }))
)
const rows = computed(() => cells.value.filter((r) => !ID_LABELS.has(r.label)))
const ids = computed(() => cells.value.filter((r) => ID_LABELS.has(r.label)))

/** links 里存的是路径，标题回 structure.mts 取，避免改名时两处漂移。 */
const links = computed(() =>
  (box.value?.links ?? [])
    .map((path) => {
      const entry = entryByPath(path)
      return entry ? { path, label: entryLabel(entry), icon: entry.icon } : null
    })
    .filter((x): x is { path: string; label: string; icon?: string } => x !== null)
)

const eyebrow = computed(() =>
  box.value ? (locale.value === 'en' ? box.value.eyebrowEn : box.value.eyebrowZh) : ''
)
const tag = computed(() => (located.value ? entryTag(located.value.entry) : ''))
</script>

<template>
  <div v-if="box && located" class="infobox">
    <div class="title">
      <span class="wiki-tier" :data-tier="tierOf(key)">{{ entryLabel(located.entry) }}</span>
      <span v-if="eyebrow" class="namesub">{{ eyebrow }}</span>
    </div>

    <div class="section images">
      <!-- 速查框就在首屏，这张不懒加载 -->
      <img
        v-if="picture"
        class="infobox-picture"
        :src="picture.src"
        :alt="entryLabel(located.entry)"
        :width="picture.w"
        :height="picture.h"
        decoding="async"
      />
      <WikiIcon v-else :icon="located.entry.icon" :label="entryLabel(located.entry)" :size="128" />
    </div>

    <div v-if="tag" class="section">
      <div class="tags">
        <span class="tag">{{ tag }}</span>
      </div>
    </div>

    <div v-if="rows.length" class="section statistics">
      <table class="stat">
        <tbody>
          <tr v-for="row in rows" :key="row.label">
            <th scope="row">{{ row.label }}</th>
            <td>
              <span v-if="row.tier" class="wiki-rarity" :data-tier="row.tier">{{ row.value }}</span>
              <template v-else>{{ row.value }}</template>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="links.length" class="section links">
      <div class="title">{{ ui.seeAlso }}</div>
      <ul>
        <li v-for="link in links" :key="link.path">
          <!-- data-brs-ref 让这几条也吃到悬停预览：它们和正文里的实体链接是同一类东西 -->
          <a class="i" :href="href(link.path)" :data-brs-ref="link.path">
            <!-- label 传空串：名字就在右边的 <span> 里，图标再报一次等于念两遍 -->
            <WikiIcon :icon="link.icon" label="" :size="24" />
            <span class="wiki-tier" :data-tier="tierOf(link.path)">{{ link.label }}</span>
          </a>
        </li>
      </ul>
    </div>

    <div v-if="ids.length" class="section ids">
      <template v-for="id in ids" :key="id.label">{{ id.label }}：{{ id.value }}</template>
    </div>
  </div>
</template>
