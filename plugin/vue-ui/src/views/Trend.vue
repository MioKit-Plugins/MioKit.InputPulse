<script setup>
import { computed, ref, useId } from "vue";
import { number, timeLabel } from "./statistics";
import { ceilingFor, interval, segments } from "./chart";

const props = defineProps({
  points: { type: Array, required: true },
  fields: { type: Array, required: true },
  bars: Boolean,
});
const uid = useId();
const hovered = ref(null);
const focused = ref(null);
const current = computed(() => hovered.value ?? focused.value);
const target = computed(() => props.points[current.value]);
const isTime = computed(() => props.fields.some(([k]) => k === "foreground" || k === "active"));
const scale = computed(() => {
  const max = Math.max(0, ...props.points.filter((p) => p.covered)
    .flatMap((p) => props.fields.map(([key]) => p[key])));
  if (!isTime.value) return { max: ceilingFor(max), unit: 1, suffix: "" };
  if (max < 60000) return { max: ceilingFor(max / 1000) * 1000, unit: 1000, suffix: "秒" };
  if (max <= 7200000) return { max: ceilingFor(max / 60000) * 60000, unit: 60000, suffix: "分" };
  return { max: ceilingFor(max / 3600000) * 3600000, unit: 3600000, suffix: "小时" };
});
const layers = computed(() => props.fields.map(([key, label, color], i) => ({
  key, label, id: uid + "-" + i, color: color || (i ? "var(--teal)" : "var(--violet)"),
  paths: segments(props.points, key, scale.value.max),
})));
function axis(n) {
  if (!n) return "0";
  const v = n * scale.value.max / (4 * scale.value.unit);
  return (scale.value.max >= 40000 && !isTime.value ? number(v / 10000) + "万" : number(v)) + scale.value.suffix;
}
function describe(p, field) {
  if (isTime.value) return timeLabel(p[field]);
  return number(p[field]) + ({ distance: " px", wheel: " 格" }[field] || " 次");
}
function x(i) {
  return (i + 0.5) * 100 / props.points.length + "%";
}
function labelAt(i) {
  const n = props.points.length;
  return n < 10 || i === n - 1 || (i < n - 3 && i % (n === 24 ? 4 : 5) === 0);
}
function step(event, index) {
  const next = { ArrowRight: index + 1, ArrowLeft: index - 1, Home: 0, End: props.points.length - 1 }[event.key];
  if (next == null) return;
  event.preventDefault();
  hovered.value = null;
  event.currentTarget.parentElement.children[next]?.focus();
}
</script>

<template>
  <div class="trend">
    <div class="axis-y" aria-hidden="true">
      <span v-for="v in [4, 3, 2, 1, 0]" :key="v">{{ axis(v) }}</span>
    </div>
    <div class="plot" @pointerleave="hovered = null">
      <div v-for="v in [0, 1, 2, 3, 4]" :key="v" class="gridline" :style="{ top: v * 25 + '%' }" />
      <div class="slots">
        <div v-for="(p, i) in points" :key="i" class="slot" :class="{ missing: !p.covered, current: i === current }"
          :tabindex="i === (focused ?? 0) ? 0 : -1" role="img"
          :aria-label="interval(p) + ' ' + (p.covered ? layers.map(f => f.label + ' ' + describe(p, f.key)).join('，') : '未采集')"
          @pointermove="hovered = i" @focus="focused = i" @blur="focused = null" @keydown="step($event, i)"
          @keydown.esc="$event.currentTarget.blur(); hovered = null">
          <template v-if="bars && p.covered">
            <i v-for="f in layers" :key="f.key" :style="{ background: f.color, height: 100 * p[f.key] / scale.max + '%' }" />
          </template>
        </div>
      </div>
      <template v-if="!bars">
        <div v-for="f in layers" :key="f.key" class="layer" :style="{ color: f.color }">
          <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
            <defs>
              <linearGradient :id="f.id" x1="0" x2="0" y1="0" y2="1">
                <stop offset="0" stop-color="currentColor" stop-opacity=".22" />
                <stop offset="1" stop-color="currentColor" stop-opacity=".012" />
              </linearGradient>
            </defs>
            <g v-for="s in f.paths" :key="s.start">
              <path :d="s.d + ' L' + s.end + ' 100 H' + s.start + ' Z'" :fill="'url(#' + f.id + ')'" />
              <path :d="s.d" fill="none" stroke="currentColor" stroke-width="2.5"
                vector-effect="non-scaling-stroke" stroke-linecap="round" />
            </g>
          </svg>
          <template v-for="(p, i) in points" :key="i">
            <i v-if="p.covered && (points.length <= 7 || i === current ||
                (!points[i-1]?.covered && !points[i+1]?.covered))"
              :class="{ hot: i === current }" :style="{ left: x(i), bottom: p[f.key] / scale.max * 100 + '%' }" />
          </template>
        </div>
      </template>
      <div v-if="target" class="readout" :class="{ flip: current >= points.length / 2 }" :style="{ left: x(current) }" aria-hidden="true">
        <strong>{{ interval(target) }}</strong>
        <div v-if="!target.covered">未采集</div>
        <template v-else>
          <div v-for="f in layers" :key="f.key">
            <i :style="{ background: f.color }" />{{ f.label }}<b>{{ describe(target, f.key) }}</b>
          </div>
        </template>
      </div>
      <div class="axis-x" aria-hidden="true">
        <template v-for="(p, i) in points" :key="i">
          <span v-if="labelAt(i)" :style="{ left: x(i) }">{{ p.label }}</span>
        </template>
      </div>
    </div>
  </div>
</template>

<style scoped>
.trend {
  min-width: 0; display: grid; grid-template-columns: max-content minmax(0, 1fr);
  gap: 13px; flex: 1; padding: 16px 12px 29px 0; min-height: 180px;
}
.axis-y, .axis-x { line-height: 1; color: var(--dim); font-size: 11px; white-space: nowrap; }
.axis-y { display: flex; flex-direction: column; justify-content: space-between; align-items: end; margin: -5.5px 0; }
.plot { position: relative; isolation: isolate; }
.axis-x { position: absolute; top: calc(100% + 14px); width: 100%; }
.axis-x span { position: absolute; transform: translateX(-50%); }
.gridline { position: absolute; width: 100%; border-top: 1px dashed var(--line); }
.gridline:nth-child(5) { border-top-style: solid; }
.slots, .layer, .layer svg { position: absolute; inset: 0; width: 100%; height: 100%; }
.slots, .slot { display: flex; }
.slot { position: relative; flex: 1; justify-content: center; align-items: end; gap: 5%; }
.slot i { width: 34%; max-width: 22px; border-radius: 3px 3px 0 0; }
.slot.missing { background: repeating-linear-gradient(135deg, transparent 0 5px, var(--line) 5px 6px); opacity: .48; }
.slot.current:after { content: ""; position: absolute; inset: 0 auto 0 50%; border-left: 1px dashed var(--dim); }
.layer { pointer-events: none; }
.layer i {
  position: absolute; width: 7px; height: 7px; border-radius: 50%; border: 2px solid currentColor;
  background: var(--surface); transform: translate(-50%, 50%);
}
.layer i.hot { width: 10px; height: 10px; box-shadow: 0 0 0 4px color-mix(in srgb, currentColor 15%, transparent); }
.readout {
  position: absolute; z-index: 2; top: 8%; transform: translateX(12px); pointer-events: none;
  background: var(--surface); border: 1px solid var(--line); box-shadow: var(--shadow);
  padding: 10px 12px; border-radius: 10px; font-size: 12px; white-space: nowrap;
}
.readout.flip { transform: translateX(calc(-100% - 12px)); }
.readout div { display: flex; gap: 6px; align-items: center; margin-top: 4px; color: var(--dim); }
.readout b { margin-left: auto; padding-left: 10px; color: var(--ink); font-weight: 600; }
.readout i { width: 7px; height: 7px; border-radius: 50%; }
@media (max-width: 960px) {
  .readout { padding: 8px; font-size: 11px; }
  .readout b { padding-left: 3px; }
}
</style>
