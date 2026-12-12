<script setup>
import { computed, ref } from "vue";
import { duration, layout, number, ranks } from "./statistics";

const props = defineProps({ rows: Array, strokes: Number });
const order = defineModel("order", { default: "count" });
const keys = computed(() => ranks(props.rows, false).sort(
  (a, b) => b[order.value] - a[order.value] || a.code - b.code,
));
const byCode = computed(() => new Map(keys.value.map((key) => [key.code, key])));
const caps = new Map(layout.flat().map(([code, text]) => [code, text]));
const maxCount = computed(() => Math.max(1, ...keys.value.map((key) => key.count)));
const hover = ref(null);
const focused = ref(null);
const peak = computed(() => keys.value.reduce(
  (best, key) => key.count > (best?.count || 0) ? key : best, null,
));
const selected = computed(() => hover.value ?? focused.value ?? peak.value?.code);
const detail = computed(() => byCode.value.get(selected.value));
const sideNames = {
  91: "左 Win", 92: "右 Win", 160: "左 Shift", 161: "右 Shift",
  162: "左 Ctrl", 163: "右 Ctrl", 164: "左 Alt", 165: "右 Alt",
};
const name = (code) => sideNames[code] || caps.get(code) || byCode.value.get(code)?.label || "—";
const share = computed(() => 100 * (detail.value?.count || 0) / (props.strokes || 1));
function heat(code) {
  const count = byCode.value.get(code)?.count;
  return count ? Math.ceil(Math.sqrt(count / maxCount.value) * 5) : 0;
}
// Keep the physical keyboard a single tab stop. Arrows navigate the rows.
function navigate(event, row, column) {
  const step = { ArrowUp: [-1, 0], ArrowDown: [1, 0], ArrowLeft: [0, -1], ArrowRight: [0, 1] }[event.key];
  if (!step) return;
  event.preventDefault();
  const target = event.currentTarget.parentElement.parentElement.children[row + step[0]];
  if (!target) return;
  hover.value = null;
  target.children[Math.min(column + step[1], target.children.length - 1)]?.focus();
}
</script>

<template>
  <div class="keyboard-panels">
    <section class="keyboard-panel">
      <div class="section-title">
        <h2>键位热图 <span>共 {{ number(strokes) }} 次敲击</span></h2>
        <div class="scale" aria-label="颜色越深，敲击次数越多">
          少 <i v-for="i in 5" :key="i" :data-heat="i" /> 多
        </div>
      </div>
      <div class="key-content">
        <div class="key-board" role="group" aria-label="键盘热图，使用方向键切换键位" @pointerleave="hover = null">
          <div class="key-row" v-for="(row, i) in layout" :key="i">
            <button
              v-for="([code, text, size], j) in row"
              :key="code"
              :style="{ flex: size || 1 }"
              :data-heat="heat(code)"
              :class="{ highlighted: (hover ?? focused) === code }"
              :aria-label="name(code) + '，敲击 ' + number(byCode.get(code)?.count) + ' 次，按住 ' + duration(byCode.get(code)?.ms)"
              :tabindex="code === (focused ?? (caps.has(peak?.code) ? peak.code : 27)) ? 0 : -1"
              @pointerenter="hover = code"
              @focus="focused = code"
              @blur="focused = null"
              @keydown="navigate($event, i, j)"
            >{{ text }}</button>
          </div>
        </div>
        <aside class="key-info">
          <div class="current-key">
            <kbd :title="name(selected)">{{ name(selected) }}</kbd>
            <span>{{ selected == null ? "暂无敲击" : selected === peak?.code ? "最常使用" : "当前键位" }}</span>
          </div>
          <dl>
            <div><dt>敲击次数</dt><dd>{{ number(detail?.count) }} 次</dd></div>
            <div><dt>敲击占比</dt><dd>{{ number(share) }}%</dd></div>
            <div><dt>连发次数</dt><dd>{{ number(detail?.repeat) }} 次</dd></div>
            <div><dt>按住时长</dt><dd>{{ duration(detail?.ms) }}</dd></div>
          </dl>
        </aside>
      </div>
    </section>
    <section>
      <div class="section-title">
        <h2>全部键位排行</h2>
        <select v-model="order" aria-label="键位排序方式">
          <option value="count">按敲击次数</option>
          <option value="ms">按住时长</option>
        </select>
      </div>
      <table v-if="keys.length" class="key-stats">
        <thead><tr>
          <th>键位</th>
          <th>{{ order === "count" ? "相对敲击次数" : "相对按住时长" }}</th>
          <th>敲击</th><th>连发</th><th>按住时长</th>
        </tr></thead>
        <tbody @pointerleave="hover = null">
          <tr v-for="(key, index) in keys" :key="key.code" @pointerenter="hover = key.code">
            <td :title="key.label"><span>{{ index + 1 }}</span>{{ name(key.code) }}</td>
            <td>
              <div class="meter">
                <i :style="{ width: key[order] / (keys[0][order] || 1) * 100 + '%' }" />
              </div>
            </td>
            <td>{{ number(key.count) }}</td>
            <td>{{ number(key.repeat) }}</td>
            <td>{{ duration(key.ms) }}</td>
          </tr>
        </tbody>
      </table>
      <p v-else class="empty">所选范围内没有键盘记录</p>
    </section>
  </div>
</template>

<style scoped>
.keyboard-panels { display: grid; gap: var(--gap); }
.keyboard-panel h2 span { margin-left: 8px; font-size: 12px; font-weight: 400; color: var(--dim); }
.keyboard-panel {
  --key-gap: clamp(3px, 0.5vw, 7px);
  --base: color-mix(in srgb, var(--surface), var(--ink) 3%);
  --hot: color-mix(in srgb, var(--violet), var(--ink) 12%);
}
.scale { display: flex; align-items: center; gap: 4px; font-size: 12px; color: var(--dim); }
.scale i { width: 17px; height: 10px; border-radius: 3px; }
.scale i:first-child { margin-left: 3px; }
.scale i:last-child { margin-right: 3px; }
[data-heat] { --fill: var(--base); }
[data-heat="1"] { --fill: color-mix(in srgb, var(--hot) 16%, var(--surface)); }
[data-heat="2"] { --fill: color-mix(in srgb, var(--hot) 32%, var(--surface)); }
[data-heat="3"] { --fill: color-mix(in srgb, var(--hot) 48%, var(--surface)); }
[data-heat="4"] { --fill: color-mix(in srgb, var(--hot) 83%, var(--surface)); }
[data-heat="5"] { --fill: var(--hot); }
.key-content {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(206px, 22%);
  gap: var(--gap);
  margin-top: var(--gap);
}
.key-board {
  display: grid;
  align-content: center;
  gap: var(--key-gap);
  padding: clamp(8px, 1.2vw, 16px);
  border: 1px solid var(--line);
  border-radius: 14px;
  background: color-mix(in srgb, var(--surface), var(--ink) 8%);
  box-shadow: inset 0 1px 3px color-mix(in srgb, var(--ink) 6%, transparent);
}
.key-row { display: flex; gap: var(--key-gap); }
.key-row:first-child { margin-bottom: 4px; }
.key-row:first-child button:nth-child(4n + 2) { margin-left: var(--key-gap); }
.scale i, .key-row button {
  background: var(--fill);
}
.key-row button {
  padding: 0;
  height: clamp(30px, 3.5vw, 50px);
  min-width: 0;
  color: var(--ink);
  border: 1px solid color-mix(in srgb, var(--fill), var(--ink) 13%);
  border-radius: clamp(5px, .67vw, 9px);
  font-size: clamp(11px, 1.15vw, 14px);
  font-weight: 600;
  box-shadow: 0 1px 1px color-mix(in srgb, var(--ink) 16%, transparent),
    inset 0 -3px color-mix(in srgb, var(--ink) 9%, transparent),
    inset 0 1px color-mix(in srgb, white 22%, transparent);
}
.key-row button:is([data-heat="4"], [data-heat="5"]) { color: var(--surface); }
.key-row button.highlighted { outline: 2px solid var(--brand); outline-offset: 1px; }
.key-info {
  padding: var(--gap);
  background: var(--soft);
  border-radius: 12px;
  display: flex;
  flex-direction: column;
  justify-content: space-evenly;
  gap: 12px;
  min-width: 0;
}
.current-key, .key-info dl div { display: flex; align-items: center; gap: 8px; }
.current-key { font-size: 12px; font-weight: 600; color: var(--brand); }
.current-key kbd {
  min-width: 48px;
  max-width: 58%;
  overflow: hidden;
  text-overflow: ellipsis;
  padding: 8px;
  text-align: center;
  white-space: nowrap;
  font-family: inherit;
  font-size: 18px;
  border-radius: 8px;
  border: 1px solid var(--line);
  border-bottom-width: 3px;
  background: var(--surface);
}
.key-info dl { display: grid; gap: 12px; font-size: 13px; }
.key-info dl div { justify-content: space-between; }
.key-info dt { color: var(--dim); white-space: nowrap; }
.key-info dd { font-weight: 600; }
.key-stats td:first-child span { display: inline-block; color: var(--dim); width: 34px; font-size: 12px; }
.key-stats :is(td, th):nth-child(2) { width: 32%; text-align: left; }
.key-stats tbody tr:hover { background: var(--soft); }
.meter { height: 6px; border-radius: 6px; background: var(--soft); }
.meter i { display: block; height: 100%; border-radius: inherit; background: var(--violet); }
@media (max-width: 880px) {
  .key-content { grid-template-columns: 1fr; }
  .key-info { flex-direction: row; align-items: center; padding: 10px; }
  .current-key { min-width: 0; width: 16%; justify-content: center; }
  .current-key span { display: none; }
  .current-key kbd { max-width: 100%; padding: 4px; font-size: 14px; min-width: 36px; }
  .key-info dl { flex: 1; grid-template-columns: repeat(4, 1fr); gap: 4px; font-size: 12px; }
  .key-info dl div { display: block; text-align: center; }
  .key-stats :is(td, th):nth-child(2) { width: 20%; }
}
@media (max-width: 670px) {
  .key-stats :is(td, th):nth-child(2) { display: none; }
  .key-row button { font-size: 10px; }
}
</style>
