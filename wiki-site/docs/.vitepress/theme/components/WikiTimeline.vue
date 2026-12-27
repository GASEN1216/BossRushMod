<script setup lang="ts">
/**
 * WikiTimeline — 更新日志总览：每个大版本一段，段内一行一个版本（版本号、日期、几条要点）。
 *
 * config.mts 的 timelineSlotPlugin 用它顶替总览页原文里那份大版本清单；游戏内日志仍显示
 * 原文。数据是 release-notes.data.mts 从日志正文里取的，写日志的人不用多维护一处。
 * 最近两个大版本默认展开，更早的收起来：几十个版本平铺要翻十来屏。
 */
import { computed } from 'vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { data as allSeries } from '../../data/release-notes.data.mts'

const OPEN_SERIES = 2

const ui = useUiText()
const { locale, href } = useWiki()

const series = computed(() =>
  allSeries.map((item) => ({
    id: item.id,
    summary: locale.value === 'en' ? item.en : item.zh,
    releases: item.releases.map((release) => ({
      ...release,
      notes: locale.value === 'en' ? release.en : release.zh,
    })),
  }))
)
</script>

<template>
  <div class="timeline">
    <details
      v-for="(item, index) in series"
      :key="item.id"
      class="timeline__series"
      :open="index < OPEN_SERIES"
    >
      <summary class="timeline__head">
        <span class="timeline__name">{{ item.id }}.x</span>
        <span class="timeline__summary">{{ item.summary }}</span>
        <span class="timeline__count">{{ ui.versionCount(item.releases.length) }}</span>
      </summary>
      <ol class="timeline__list">
        <li v-for="(release, at) in item.releases" :key="release.version" class="timeline__row">
          <a class="timeline__version" :href="href(release.path)">v{{ release.version }}</a>
          <time class="timeline__date" :datetime="release.date">{{ release.date }}</time>
          <span class="timeline__notes">
            <span v-if="index === 0 && at === 0" class="timeline__latest">{{ ui.latestVersion }}</span>
            <span v-for="note in release.notes" :key="note" class="timeline__note">{{ note }}</span>
          </span>
        </li>
      </ol>
    </details>
  </div>
</template>
