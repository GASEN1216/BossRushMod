<script setup lang="ts">
/**
 * WikiCardGrid — 类目主页的条目宫格。
 *
 * config.mts 的 hubGridSlotPlugin 按类目 id 把它插在导语之后，读者进来第一屏就能选条目。
 * 分组与顺序来自 composables/useNavbox.ts；有 cover 的条目（自研地图）出大图卡片，
 * 其余是「图标 + 名字 + 一句说明」。数据全在 structure.mts，本组件零维护。
 */
import { computed } from 'vue'
import WikiIcon from './WikiIcon.vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { groupEntries } from '../composables/useNavbox'

const props = defineProps<{
  category: string
  /** 只画这一组（首页的地图盒只放自研地图） */
  only?: string
}>()

const ui = useUiText()
const { categories, locale, href, entryLabel, entryBlurb, entryTag, coverOf, tierOf } = useWiki()

const norm = (p: string) => p.replace(/\/$/, '')

const groups = computed(() => {
  const category = categories.find((c) => c.id === props.category)
  if (!category) return []
  const sets = groupEntries(category, locale.value, ui.value.otherEntries)
  // 「近战武器」那一组里每张卡再挂一个「近战」没有意义
  const says = (label: string, tag: string) =>
    sets.length > 1 && label.toLowerCase().includes(tag.toLowerCase())
  return sets
    .filter((group) => !props.only || group.id === props.only)
    .map((group) => ({
      ...group,
      cards: group.entries.map((entry) => {
        const tag = entryTag(entry)
        return { entry, cover: coverOf(entry), tag: tag && !says(group.label, tag) ? tag : '' }
      }),
    }))
})
</script>

<template>
  <div v-if="groups.length" class="entrygrid-set">
    <template v-for="group in groups" :key="group.id">
      <h2 v-if="groups.length > 1" class="entrygrid__heading">
        {{ group.label }} <span class="entrygrid__count">{{ group.entries.length }}</span>
      </h2>
      <ul class="entrygrid" :class="{ 'entrygrid--cover': group.cards.some((c) => c.cover) }">
        <li v-for="{ entry, cover, tag } in group.cards" :key="entry.path">
          <a
            class="entrycard"
            :class="{ 'entrycard--cover': cover }"
            :href="href(entry.path)"
            :data-brs-ref="norm(entry.path)"
          >
            <!-- 图是装饰：名字就在同一张卡里，alt 留空免得读屏器念两遍 -->
            <img
              v-if="cover"
              class="entrycard__cover"
              :src="cover.src"
              :width="cover.w"
              :height="cover.h"
              alt=""
              loading="lazy"
              decoding="async"
            />
            <WikiIcon v-else :icon="entry.icon" label="" :size="52" />
            <span class="entrycard__text">
              <span class="entrycard__head">
                <span class="entrycard__name wiki-tier" :data-tier="tierOf(entry.path)">{{
                  entryLabel(entry)
                }}</span>
                <span v-if="tag" class="entrycard__tag">{{ tag }}</span>
              </span>
              <span v-if="entryBlurb(entry)" class="entrycard__blurb">{{ entryBlurb(entry) }}</span>
            </span>
          </a>
        </li>
      </ul>
    </template>
  </div>
</template>
