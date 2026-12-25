<script setup lang="ts">
/**
 * WikiVersionNav — 版本页末尾的「上一版 / 下一版」。
 * 追更新的人一版一版往前翻，不用每次回到页尾那张几十个版本号的清单里找。
 */
import { computed } from 'vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { data as releases } from '../../data/changelog.data.mts'

const ui = useUiText()
const { canonical, href } = useWiki()

/** releases 按版本号降序：往后一格是更旧的版本 */
const index = computed(() => {
  const here = canonical.value.replace(/\/$/, '')
  return releases.findIndex((release) => release.path === here)
})
const older = computed(() => (index.value < 0 ? null : releases[index.value + 1] ?? null))
const newer = computed(() => (index.value < 1 ? null : releases[index.value - 1]))
</script>

<template>
  <nav v-if="older || newer" class="version-nav" :aria-label="ui.versionNav">
    <a v-if="older" class="version-nav__link" rel="prev" :href="href(older.path)">
      <span class="version-nav__dir">‹ {{ ui.olderVersion }}</span>
      <span class="version-nav__name">v{{ older.version }}</span>
      <time class="version-nav__date" :datetime="older.date">{{ older.date }}</time>
    </a>
    <a v-if="newer" class="version-nav__link version-nav__link--newer" rel="next" :href="href(newer.path)">
      <span class="version-nav__dir">{{ ui.newerVersion }} ›</span>
      <span class="version-nav__name">v{{ newer.version }}</span>
      <time class="version-nav__date" :datetime="newer.date">{{ newer.date }}</time>
    </a>
  </nav>
</template>
