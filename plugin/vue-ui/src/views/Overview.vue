<script setup>
import { computed, ref, useId } from "vue";
import { Activity, ChartColumn, ChartSpline, Clock3, Keyboard, Mouse, Timer, TrendingUp } from "lucide-vue-next";
import { number, timeLabel } from "./statistics";
import { interval, segments } from "./chart";
import Trend from "./Trend.vue";
import AppRanks from "./AppRanks.vue";

const props = defineProps({
  points: Array, apps: Array, ranking: Array, enabled: Boolean, filtered: Boolean, loadIcon: Function,
});
defineEmits(["choose", "show-apps"]);
const uid = useId();
const metrics = [
  ["foreground", "前台时长", Clock3, "var(--blue)"],
  ["active", "活跃时长", Timer, "var(--amber)"],
  ["strokes", "键盘敲击", Keyboard, "var(--violet)"],
  ["clicks", "鼠标点击", Mouse, "var(--teal)"],
];
const cards = computed(() => metrics.map(([key, name, icon, color], index) => {
  const total = props.points.reduce((n, p) => n + p[key], 0);
  const max = Math.max(1, ...props.points.map(p => p[key]));
  const parts = index < 2 ? timeLabel(total).split(" ") : [number(total), "次"];
  const paths = segments(props.points, key, max);
  const start = paths[0]?.start ?? 0;
  const width = (paths.at(-1)?.end ?? 0) - start;
  const viewBox = width ? [start, 0, width, 100].join(" ") : "0 0 100 100";
  return { key, name, icon, color, total, parts, paths, viewBox };
}));
const timeMode = ref(false);
const chartChoice = ref(null);
const bars = computed(() => chartChoice.value ?? !props.points.some((p, i) => p.covered && props.points[i - 1]?.covered));
const fields = computed(() => (timeMode.value ? metrics.slice(0, 2) : metrics.slice(2))
  .map(([key, name, , color]) => [key, name, color]));
const hasActivity = computed(() => props.points.some(p => p.covered));
const peak = computed(() => {
  let best;
  for (const point of props.points) {
    const value = timeMode.value ? point.active : point.strokes + point.clicks;
    if (point.covered && value > (best?.value || 0)) best = { label: interval(point), value };
  }
  return best;
});
const hint = computed(() => props.filtered ? "所选应用在这段时间内没有记录" :
  props.enabled ? "正在采集，活动数据将在这里显示" : "点击右上角「开始统计」记录键鼠活动");
</script>

<template>
  <div class="overview">
    <div class="metrics">
      <article v-for="card in cards" :key="card.key" :style="{ '--tone': card.color }">
        <div class="metric-label">
          <span><component :is="card.icon" :size="17" /></span>{{ card.name }}
        </div>
        <div class="value" :class="{ compact: card.parts[0].length > 9 }">
          <template v-for="(part, i) in card.parts" :key="i">
            <small v-if="i % 2">{{ part }}</small>
            <strong v-else>{{ part }}</strong>
          </template>
        </div>
        <svg v-if="card.total && card.paths.some(s => s.start !== s.end)" class="spark" :viewBox="card.viewBox" preserveAspectRatio="none" aria-hidden="true">
          <defs>
            <linearGradient :id="uid + card.key" x1="0" x2="0" y1="0" y2="1">
              <stop offset="0" stop-color="currentColor" stop-opacity=".20" />
              <stop offset="1" stop-color="currentColor" stop-opacity=".02" />
            </linearGradient>
          </defs>
          <g v-for="s in card.paths" :key="s.start">
            <path v-if="s.start === s.end" :d="'M' + s.start + ' 100 V' + s.y" stroke="currentColor" stroke-width="2" />
            <template v-else>
              <path :d="s.d + ' L' + s.end + ' 100 H' + s.start + ' Z'" :fill="'url(#' + uid + card.key + ')'" />
              <path :d="s.d" fill="none" stroke="currentColor" stroke-width="1.8" vector-effect="non-scaling-stroke" stroke-linecap="round" />
            </template>
          </g>
        </svg>
        <div v-else class="quiet" aria-hidden="true" />
      </article>
    </div>
    <div class="breakdown">
      <section class="activity">
        <div class="section-title">
          <div class="switcher" role="group" aria-label="趋势指标">
            <button :aria-pressed="!timeMode" @click="timeMode = false">键鼠趋势</button>
            <button :aria-pressed="timeMode" @click="timeMode = true">时长趋势</button>
          </div>
          <div class="chart-controls" role="group" aria-label="图表类型">
            <button title="折线图" aria-label="折线图" :aria-pressed="!bars" @click="chartChoice = false"><ChartSpline :size="16" /></button>
            <button title="柱状图" aria-label="柱状图" :aria-pressed="bars" @click="chartChoice = true"><ChartColumn :size="16" /></button>
          </div>
        </div>
        <div class="legend">
          <span v-for="[key, name, color] in fields" :key="key"><i :style="{ background: color }" />{{ name }}</span>
          <span v-if="points.some(p => !p.covered)" class="untracked"><i />未采集</span>
        </div>
        <Trend v-if="hasActivity" :points="points" :fields="fields" :bars="bars" />
        <div v-else class="no-data">
          <Activity :size="30" /><strong>暂无活动记录</strong><span>{{ hint }}</span>
        </div>
        <footer v-if="hasActivity" class="insight">
          <TrendingUp :size="16" />
          {{ timeMode ? "活跃高峰" : "输入高峰" }}
          <b>{{ peak?.label || "暂无" }}</b>
          <span v-if="peak">{{ timeMode ? "活跃 " + timeLabel(peak.value) : "合计 " + number(peak.value) + " 次" }}</span>
        </footer>
      </section>
      <AppRanks :apps="apps" :ranking="ranking" :load-icon="loadIcon"
        @choose="$emit('choose', $event)" @show-apps="$emit('show-apps')" />
    </div>
  </div>
</template>

<style scoped>
.metrics, .breakdown { display: grid; gap: var(--gap); }
.metrics { grid-template-columns: repeat(4, minmax(0, 1fr)); }
.metrics article {
  position: relative; overflow: hidden; padding: 17px 20px 39px;
  border: 1px solid var(--line); background: var(--surface); border-radius: var(--panel-radius);
  box-shadow: var(--panel-shadow); container-type: inline-size;
}
.metric-label { display: flex; align-items: center; gap: 9px; color: var(--subtle); font-weight: 500; }
.metric-label span {
  display: grid; place-items: center; width: 29px; height: 29px; border-radius: 9px;
  color: var(--tone); background: color-mix(in srgb, var(--tone) 11%, var(--surface));
}
.value {
  display: flex; align-items: baseline; gap: 6px; line-height: 1.15; margin-top: 8px;
  white-space: nowrap; font-size: clamp(23px, 16cqw, 34px);
}
.value.compact { font-size: min(13cqw, 28px); }
.value strong { font-weight: 640; letter-spacing: -.045em; }
.value small { font-size: 13px; color: var(--dim); }
.value small + strong { margin-left: 2px; }
.spark { position: absolute; left: 0; bottom: 0; width: 100%; height: 31px; color: var(--tone); }
.quiet { position: absolute; inset: auto 0 0; height: 30%; background: linear-gradient(transparent, color-mix(in srgb, var(--tone) 6%, transparent)); }
.breakdown {
  margin-top: var(--gap); min-height: clamp(346px, calc(100dvh - 322px), 510px);
  grid-template-columns: minmax(0, 1.75fr) minmax(315px, 1fr);
}
.activity { display: flex; flex-direction: column; }
.switcher, .chart-controls, .legend, .legend span, .insight { display: flex; align-items: center; }
.switcher button { height: 28px; font-size: 16px; font-weight: 600; padding: 0; background: none; border: 0; color: var(--dim); }
.switcher button[aria-pressed=true] { color: var(--ink); font-weight: 700; }
.switcher button + button::before { content: ""; width: 1px; height: 14px; margin: 0 8px 0 15px; background: var(--line); }
.switcher button:hover { color: var(--brand); }
.chart-controls { background: var(--soft); padding: 3px; border-radius: 8px; gap: 2px; }
.chart-controls button { padding: 0; width: 31px; height: 24px; border: none; background: none; border-radius: 6px; color: var(--dim); }
.chart-controls button[aria-pressed=true] { background: var(--surface); color: var(--brand); box-shadow: var(--lift); }
.legend { gap: 18px; margin: 16px 0 8px; font-size: 12px; color: var(--subtle); }
.legend span { gap: 6px; }
.legend i { width: 8px; height: 8px; border-radius: 50%; }
.legend .untracked { margin-left: auto; color: var(--dim); }
.untracked i { width: 12px; height: 12px; border-radius: 2px; border: 1px solid var(--line);
  background: repeating-linear-gradient(135deg, transparent 0 2px, var(--line) 2px 3px); }
.insight { gap: 9px; margin-top: 18px; border-top: 1px solid var(--line); padding-top: 15px; font-size: 13px; color: var(--dim); }
.insight svg { color: var(--brand); }
.insight b { color: var(--ink); font-weight: 600; }
.insight span { margin-left: auto; }
.no-data { flex: 1; display: grid; place-content: center; justify-items: center; gap: 6px; color: var(--dim); font-size: 13px; }
.no-data svg { color: var(--brand); margin-bottom: 6px; }
.no-data strong { font-size: 15px; color: var(--ink); }
@media (max-width: 930px) {
  .metrics article { padding-inline: 14px; }
  .value { gap: 4px; }
  .value small { font-size: 12px; }
  .breakdown { grid-template-columns: minmax(0, 1.45fr) minmax(285px, 1fr); }
}
@media (max-width: 779px) {
  .metrics { grid-template-columns: 1fr 1fr; }
  .metrics article { padding: 12px 15px; }
  .value { margin-top: 5px; font-size: 24px; }
  .value.compact { font-size: 21px; }
  .spark { width: 30%; bottom: 16px; left: auto; right: 10px; height: 24px; }
  .breakdown { grid-template-columns: minmax(0, 1fr); }
  .activity { min-height: 330px; }
}
@media (max-width: 590px) {
  .spark { width: 24%; }
}
</style>
