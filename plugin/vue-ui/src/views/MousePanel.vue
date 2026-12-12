<script setup>
import { computed, ref, useId } from "vue";
import { buttons, duration, number, ranks } from "./statistics";
import Trend from "./Trend.vue";

const props = defineProps({
  rows: Array,
  points: Array,
  screens: Array,
  labels: Object,
});
const screen = defineModel("screen", { default: "" });
const button = defineModel("button", { default: "" });
const hover = ref("");
const uid = useId();
const rowsByButton = computed(() => {
  const totals = ranks(props.rows, true);
  return Object.entries(buttons).map(([id, label]) => {
    const entry = totals.find((r) => r.label === label);
    return { id, label, count: entry?.count || 0, ms: entry?.ms || 0 };
  });
});
const clicks = computed(() => rowsByButton.value.reduce((n, r) => n + r.count, 0));
const maxCount = computed(() => Math.max(1, ...rowsByButton.value.map((r) => r.count)));
const cells = computed(() => {
  const hits = new Map();
  for (const row of props.rows) {
    if (row.kind !== "grid" || row.screen !== screen.value) continue;
    if (button.value && row.label !== button.value) continue;
    hits.set(row.cell, (hits.get(row.cell) || 0) + row.value);
  }
  const max = Math.max(1, ...hits.values());
  return Array.from(hits, ([cell, count]) => ({
    cell, count, alpha: .12 + .88 * Math.sqrt(count / max),
  }));
});
const charts = [
  ["distance", "移动距离", "px"],
  ["wheel", "滚动量", "等效格"],
];
function sum(key) {
  return props.points.reduce((n, p) => n + p[key], 0);
}
function toggle(id) {
  button.value = button.value === id ? "" : id;
}
// Each hit region shares its filter id with the accessible list alongside it.
const shapes = {
  Left: "M75 6C40 7 19 25 14 72L13 88Q34 100 75 99V81Q62 80 62 66V42Q62 28 75 27Z",
  Right: "M79 6C114 7 135 25 140 72L141 88Q120 100 79 99V81Q92 80 92 66V42Q92 28 79 27Z",
  Middle: "M69 43Q69 34 77 34T85 43V65Q85 74 77 74T69 65Z",
  XButton1: "M4 122Q4 118 8 118H13V150Q4 150 4 143Z",
  XButton2: "M5 109Q3 113 8 113H13V81Q7 81 7 88Z",
};
</script>

<template>
  <div class="mouse-panels">
    <section class="distribution">
      <div class="section-title">
        <h2>五键分布</h2>
        <span>共 {{ number(clicks) }} 次点击</span>
      </div>
      <div class="distribution-content">
        <svg class="mouse" viewBox="0 0 154 236" aria-hidden="true">
          <defs>
            <linearGradient :id="uid + '-shell'" x2="100%" y2="18%">
              <stop stop-color="var(--rim)" />
              <stop offset=".18" stop-color="var(--surface)" />
              <stop offset=".56" stop-color="var(--soft)" />
              <stop offset=".85" stop-color="var(--surface)" />
              <stop offset="1" stop-color="var(--rim)" />
            </linearGradient>
            <linearGradient :id="uid + '-shine'" x2="0%" y2="100%">
              <stop stop-color="white" stop-opacity=".22" />
              <stop offset=".86" stop-color="white" stop-opacity="0" />
              <stop offset="1" stop-color="black" stop-opacity=".07" />
            </linearGradient>
          </defs>
          <path d="M77 4C26 4 10 39 10 117V159C10 208 38 231 77 231S144 208 144 159V117C144 39 128 4 77 4Z"
            fill="var(--rim)" stroke="var(--edge)" />
          <path d="M13 91Q77 114 141 91V153C141 202 120 226 77 226S13 202 13 153Z"
            :fill="'url(#' + uid + '-shell)'" stroke="var(--edge)" />
          <rect x="63" y="28" width="28" height="52" rx="14" fill="var(--edge)" />
          <g v-for="b in rowsByButton" :key="b.id"
            class="mouse-part" :class="{ hot: hover === b.id, chosen: button === b.id }"
            :style="{ '--intensity': b.count ? 16 + Math.sqrt(b.count / maxCount) * 77 + '%' : '0%' }"
            @pointerenter="hover = b.id" @pointerleave="hover = ''" @click="toggle(b.id)">
            <title>{{ b.label }} · {{ number(b.count) }} 次 · 按住 {{ duration(b.ms) }}</title>
            <path :d="shapes[b.id]" class="part-fill" />
            <path :d="shapes[b.id]" :fill="'url(#' + uid + '-shine)'" />
          </g>
          <path d="M71 45H83M71 49H83M71 53H83M71 57H83M71 61H83M71 65H83"
            stroke="var(--edge)" stroke-width="1.3" pointer-events="none" />
          <path d="M62 172H70L75 161L81 180L86 172H92"
            stroke="var(--edge)" stroke-linecap="round" stroke-linejoin="round" stroke-width="3" fill="none" />
        </svg>
        <div class="button-list" role="group" aria-label="按鼠标键筛选点击热图">
          <button v-for="b in rowsByButton" :key="b.id"
            :aria-pressed="button === b.id" :class="{ hot: hover === b.id }"
            :title="'按住 ' + duration(b.ms) + '，点击' + (button === b.id ? '清除筛选' : '筛选热图')"
            @click="toggle(b.id)" @focus="hover = b.id" @blur="hover = ''"
            @pointerenter="hover = b.id" @pointerleave="hover = ''">
            <span class="button-label">{{ b.label }}</span>
            <span class="button-count">{{ number(b.count) }} 次</span>
            <span class="bar"><i :style="{ width: 100 * b.count / maxCount + '%' }" /></span>
            <span class="hold">按住 {{ duration(b.ms) }}</span>
          </button>
        </div>
      </div>
    </section>

    <section class="heatmap">
      <div class="section-title">
        <h2>点击位置热图</h2>
        <div class="map-filters">
          <select v-model="screen" aria-label="显示器" :title="labels?.[screen]" :disabled="!screens.length">
            <option v-if="!screens.length" value="">无显示器</option>
            <option v-for="(s, i) in screens" :key="s" :value="s">
              {{ labels?.[s] || "历史显示器 " + (i + 1) }}
            </option>
          </select>
          <select v-model="button" aria-label="鼠标键">
            <option value="">全部按键</option>
            <option v-for="(name, id) in buttons" :key="id" :value="id">{{ name }}</option>
          </select>
        </div>
      </div>
      <div class="screen-wrap">
        <svg class="screen" viewBox="0 0 64 36" role="img" aria-label="64 × 36 区域点击次数">
          <defs>
            <pattern :id="uid + '-mesh'" width="1" height="1" patternUnits="userSpaceOnUse">
              <path d="M1 0H0V1" fill="none" stroke="currentColor" stroke-width=".06" />
            </pattern>
          </defs>
          <rect width="64" height="36" :fill="'url(#' + uid + '-mesh)'" />
          <rect v-for="p in cells" :key="p.cell"
            :x="p.cell % 64 + .04" :y="Math.floor(p.cell / 64) + .04"
            width=".92" height=".92" rx=".14" fill="var(--teal)" :fill-opacity="p.alpha">
            <title>{{ number(p.count) }} 次</title>
          </rect>
        </svg>
        <span v-if="!cells.length" class="map-empty">所选范围内没有点击记录</span>
      </div>
      <div class="map-summary">
        <span>{{ number(cells.reduce((n, p) => n + p.count, 0)) }} 次点击 · 64 × 36 区域</span>
        <span class="scale">少 <i /> 多</span>
      </div>
    </section>

    <section v-for="[key, label, unit] in charts" :key="key" class="mouse-trend">
      <div class="section-title">
        <h2>{{ label }}</h2>
        <span><b>{{ number(sum(key)) }}</b> {{ unit }}</span>
      </div>
      <Trend :points="points" :fields="[[key, label, key === 'distance' ? 'var(--teal)' : 'var(--violet)']]"
        :bars="key === 'wheel'" />
    </section>
  </div>
</template>

<style scoped>
.mouse-panels {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  gap: var(--gap);
}
.distribution, .heatmap, .mouse-trend {
  display: flex;
  flex-direction: column;
  min-width: 0;
}
.section-title { min-height: 32px; }
.mouse-trend :deep(.trend) { min-height: clamp(129px, 100vh - 595px, 220px); }
.section-title span, .map-summary { font-size: 12px; color: var(--dim); }
.section-title b { margin-right: 3px; color: var(--ink); font-size: 15px; font-weight: 600; }
.distribution-content {
  display: grid;
  grid-template-columns: minmax(0, 36%) minmax(0, 1fr);
  align-items: center;
  justify-items: center;
  flex: 1;
  gap: var(--gap);
  margin-top: 8px;
}
.mouse {
  --rim: color-mix(in srgb, var(--surface), var(--ink) 14%);
  --edge: color-mix(in srgb, var(--surface), var(--ink) 29%);
  width: 100%;
  max-width: 176px;
  filter: drop-shadow(0 7px 5px color-mix(in srgb, var(--ink) 9%, transparent));
}
.mouse-part { cursor: pointer; }
.part-fill {
  fill: color-mix(in srgb, var(--teal) var(--intensity), var(--surface));
  stroke: var(--edge);
}
.mouse-part:is(.hot, .chosen) .part-fill {
  stroke: color-mix(in srgb, var(--teal), var(--ink) 25%);
  stroke-width: 2.5;
}
.button-list {
  width: 100%;
  display: grid;
  align-content: space-evenly;
  height: 100%;
  gap: 2px;
}
.button-list button {
  width: 100%;
  min-width: 0;
  display: grid;
  grid-template-columns: minmax(0, 1fr) 96px;
  align-items: center;
  height: auto;
  font-size: 13px;
  padding: 6px 10px;
  gap: 2px 8px;
  text-align: left;
  background: transparent;
  border: 1px solid transparent;
  border-radius: 9px;
}
.button-list button.hot, .button-list button[aria-pressed=true] {
  background: color-mix(in srgb, var(--teal) 7%, var(--surface));
}
.button-list button[aria-pressed=true] { border-color: var(--teal); }
.button-count, .hold { text-align: right; }
.button-count { font-weight: 600; }
.hold { color: var(--dim); font-size: 11px; }
.bar { height: 5px; border-radius: 6px; background: var(--soft); }
.bar i { display: block; height: 100%; background: var(--teal); border-radius: inherit; }
.heatmap .section-title { flex-wrap: wrap; gap: 8px; }
.map-filters { display: flex; gap: 6px; min-width: 0; }
.map-filters select { padding: 4px 6px; font-size: 12px; height: 30px; }
.map-filters select:first-child { width: clamp(144px, 16vw, 180px); text-overflow: ellipsis; }
.screen-wrap {
  position: relative;
  margin: auto 0;
  padding: 12px 0;
}
.screen {
  width: 100%;
  max-width: clamp(365px, (100dvh - 500px) * 16 / 9, 640px);
  margin-inline: auto;
  aspect-ratio: 16/9;
  display: block;
  color: var(--line);
  background: color-mix(in srgb, var(--teal) 4%, var(--surface));
  border: 1px solid var(--line);
  border-radius: 8px;
}
.screen rect[rx]:hover { stroke: var(--ink); stroke-width: .12; }
.map-empty {
  position: absolute;
  inset: 0;
  display: grid;
  place-items: center;
  color: var(--dim);
  font-size: 13px;
}
.map-summary, .scale { display: flex; align-items: center; justify-content: space-between; }
.scale i {
  width: 72px;
  height: 7px;
  margin: 0 6px;
  background: linear-gradient(to right, color-mix(in srgb, var(--teal) 17%, var(--surface)), var(--teal));
  border-radius: 8px;
}
@media (min-width: 871px) and (max-height: 790px) {
  .mouse-panels { gap: 12px var(--gap); }
  .mouse-panels section { padding-block: 14px; }
  .mouse-trend .section-title { min-height: 23px; }
  .mouse { max-width: 151px; }
  .screen-wrap { padding-block: 8px; }
  .button-list button { padding-block: 5px; }
}
@media (max-width: 870px) {
  .mouse-panels { grid-template-columns: minmax(0, 1fr); }
  .mouse-trend :deep(.trend) { min-height: 180px; }
  .map-filters select:first-child { width: 176px; }
  .distribution-content { gap: 6%; }
  .mouse { max-width: 155px; }
  .screen { max-width: none; }
}
</style>
