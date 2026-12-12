<script setup>
import { computed } from "vue";
import { ChevronRight, PanelsTopLeft } from "lucide-vue-next";
import AppIcon from "./AppIcon.vue";
import { timeLabel } from "./statistics";
const props = defineProps({ ranking: Array, apps: Array, loadIcon: Function });
defineEmits(["choose", "show-apps"]);
const top = computed(() => {
  const apps = new Map(props.apps.map((a) => [a.id, a]));
  // The host returns the ranking in descending foreground time.
  const longest = props.ranking[0]?.foreground || 1;
  return props.ranking.slice(0, 5).map((row) => ({
    ...row, app: apps.get(row.id), name: apps.get(row.id)?.name || "未知应用",
    width: 100 * row.foreground / longest + "%",
    ratio: Math.min(100, 100 * row.active / (row.foreground || 1)) + "%",
  }));
});
</script>

<template>
  <section class="ranks">
    <div class="section-title">
      <h2>应用排行</h2>
      <button class="see-all" @click="$emit('show-apps')">查看全部<ChevronRight :size="15" /></button>
    </div>
    <div v-if="top.length" class="rank-list">
      <button v-for="r in top" :key="r.id" class="rank-row" @click="$emit('choose', r.id)"
        :title="r.name + ' · 前台 ' + timeLabel(r.foreground) + ' · 活跃 ' + timeLabel(r.active)">
        <AppIcon :app="r.app" :load="loadIcon" />
        <span class="name">{{ r.name }}</span>
        <span class="rank-time">{{ timeLabel(r.foreground) }}</span>
        <span class="track"><i :style="{ width: r.width }"><b :style="{ width: r.ratio }" /></i></span>
        <span class="sr-only">活跃 {{ timeLabel(r.active) }}</span>
      </button>
    </div>
    <p v-else class="blank"><PanelsTopLeft :size="25" />所选范围内没有应用记录</p>
    <footer v-if="top.length">
      <span><i />前台时长</span><span><i />其中活跃</span>
    </footer>
  </section>
</template>

<style scoped>
.ranks {
  --track: color-mix(in srgb, var(--primary) 25%, var(--surface));
  display: flex; flex-direction: column;
}
.see-all { color: var(--brand); font-size: 12px; gap: 2px; padding: 0; height: 30px; border: 0; background: none; }
.see-all:hover { text-decoration: underline; }
.rank-list { flex: 1; display: grid; grid-template-rows: repeat(5, minmax(46px, 1fr)); padding-top: 10px; }
.rank-row {
  display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-content: center;
  gap: 7px 11px; text-align: left; border: 0; margin: 0 -7px; padding: 0 7px; height: auto;
}
.rank-row:hover { background: var(--soft); }
.rank-row .app-icon { grid-row: 1 / 3; }
.name, .rank-time { line-height: 1.25; font-size: 13px; }
.name { font-weight: 550; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.rank-time { color: var(--subtle); font-size: 12px; }
.track { grid-column: 2 / 4; height: 6px; background: var(--soft); }
.track, .track i, .track b { display: block; border-radius: 8px; }
.track i, .track b { height: 100%; background: var(--track); }
.track b, footer span + span i { background: var(--primary); }
footer, footer span { display: flex; align-items: center; }
footer { font-size: 12px; color: var(--dim); gap: 17px; border-top: 1px solid var(--line); margin-top: 12px; padding-top: 15px; line-height: 19.5px; }
footer i { width: 12px; height: 6px; border-radius: 6px; background: var(--track); margin-right: 6px; }
.blank { flex: 1; display: grid; justify-items: center; align-content: center; gap: 12px; min-height: 170px; font-size: 13px; color: var(--dim); }
</style>
