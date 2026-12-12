<script setup>
import { computed, ref } from "vue";
import { ArrowDown, ArrowUp, Ban, Search } from "lucide-vue-next";
import AppIcon from "./AppIcon.vue";
import { timeLabel, number } from "./statistics";

const props = defineProps({ ranking: Array, apps: Array, loadIcon: Function });
const emit = defineEmits(["choose", "block"]);
const query = ref("");
const sort = ref("foreground");
const descending = ref(true);
const columns = [
  ["name", "应用"],
  ["foreground", "前台时长"],
  ["active", "活跃时长"],
  ["strokes", "敲击"],
  ["clicks", "点击"],
  ["share", "占比"],
];
const appById = computed(() => new Map(props.apps.map((a) => [a.id, a])));
const items = computed(() => {
  const total = props.ranking.reduce((n, r) => n + r.foreground, 0);
  const term = query.value.trim().toLowerCase();
  return props.ranking
    .map((r) => {
      const app = appById.value.get(r.id);
      return { ...r, app, name: app?.name || "未知应用", share: r.foreground / (total || 1) };
    })
    .filter((r) => (r.name + " " + r.app?.process).toLowerCase().includes(term))
    .sort((a, b) => {
      const key = sort.value;
      const delta = key === "name" ? a.name.localeCompare(b.name, "zh-CN") : a[key] - b[key];
      return descending.value ? -delta : delta;
    });
});
function order(key) {
  descending.value = sort.value === key ? !descending.value : key !== "name";
  sort.value = key;
}
</script>

<template>
  <section class="app-list">
    <div class="section-title">
      <h2>应用明细 <span>{{ items.length }}</span></h2>
      <label class="app-search">
        <Search :size="15" />
        <input
          v-model="query"
          type="search"
          placeholder="搜索应用或进程名"
          aria-label="搜索排行"
        />
      </label>
    </div>
    <div class="table-wrap">
      <table aria-label="应用使用排行">
        <colgroup>
          <col /><col class="time" /><col class="time" />
          <col class="count" /><col class="count" /><col class="share" /><col class="action" />
        </colgroup>
        <thead>
          <tr>
            <th
              v-for="[key, title] in columns"
              :key="key"
              :aria-sort="sort === key ? (descending ? 'descending' : 'ascending') : 'none'"
            >
              <button @click="order(key)" :title="key === 'share' ? '前台时长占比' : title">
                {{ title }}
                <component :is="sort === key && !descending ? ArrowUp : ArrowDown" :size="13" />
              </button>
            </th>
            <th>操作</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in items" :key="r.id">
            <td>
              <button class="app-link" @click="emit('choose', r.id)" :title="r.name">
                <AppIcon :app="r.app" :load="loadIcon" />
                <span class="app-name">
                  {{ r.name }}
                  <small>{{ r.app?.process?.toLowerCase() }}</small>
                </span>
              </button>
            </td>
            <td v-for="key in ['foreground', 'active']" :key="key" :title="timeLabel(r[key])">
              {{ timeLabel(r[key]) }}
            </td>
            <td :title="number(r.strokes)">{{ number(r.strokes) }}</td>
            <td :title="number(r.clicks)">{{ number(r.clicks) }}</td>
            <td>
              <div class="ratio">
                <span aria-hidden="true"><i :style="{ width: r.share * 100 + '%' }" /></span>
                {{ number(r.share * 100) }}%
              </div>
            </td>
            <td>
              <button
                class="exclude-app"
                :disabled="!r.app?.identity"
                :aria-label="r.name + ' 加入黑名单'"
                title="加入黑名单"
                @click="emit('block', r.app)"
              >
                <Ban :size="15" />
              </button>
            </td>
          </tr>
        </tbody>
      </table>
      <p v-if="!items.length" class="empty" role="status">
        {{ query ? "没有匹配的应用或进程" : "所选范围内没有应用记录" }}
      </p>
    </div>
  </section>
</template>

<style scoped>
.app-list { container-type: inline-size; }
.app-list h2 span {
  display: inline-block;
  min-width: 24px;
  margin-left: 4px;
  padding: 1px 6px;
  vertical-align: middle;
  border-radius: 6px;
  font-size: 12px;
  font-weight: 500;
  text-align: center;
  background: var(--soft);
  color: var(--dim);
}
.app-search { position: relative; }
.app-search svg {
  position: absolute;
  top: 50%;
  left: 11px;
  transform: translateY(-50%);
  color: var(--dim);
  pointer-events: none;
}
.app-search input[type="search"] {
  padding-left: 34px;
  width: clamp(190px, 24vw, 280px);
  font-size: 13px;
}
.app-list table {
  table-layout: fixed;
  width: 100%;
  margin-top: 16px;
  border-collapse: collapse;
  font-size: 13px;
  font-variant-numeric: tabular-nums;
}
.time { width: 14%; }
.count { width: 11%; }
.share { width: 18%; }
.action { width: 54px; }
.app-list :is(th, td) {
  padding: 8px;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}
.app-list th {
  padding-block: 4px;
  background: var(--soft);
  color: var(--dim);
  font-size: 12px;
  font-weight: 500;
  border-bottom: 0;
}
.app-list th:first-child { border-radius: 8px 0 0 8px; }
.app-list th:last-child { border-radius: 0 8px 8px 0; }
.app-list :is(th, td):last-child { text-align: center; }
.app-list tbody tr:last-child td { border-bottom: 0; }
.app-list tbody tr:hover { background: color-mix(in srgb, var(--brand) 4%, var(--surface)); }
.app-list table button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border: 0;
  background: transparent;
  box-shadow: none;
  color: inherit;
  padding: 0;
  font: inherit;
  gap: 3px;
  vertical-align: middle;
  height: 30px;
}
.app-list th[aria-sort="none"] button svg { opacity: 0; }
.app-list th[aria-sort] button:is(:hover,:focus-visible) svg { opacity: 1; }
.app-list th[aria-sort]:not([aria-sort="none"]) button,
.app-list table button:is(:hover,:focus-visible) { color: var(--brand); }
.app-list table button.app-link {
  display: flex;
  justify-content: flex-start;
  gap: 10px;
  width: 100%;
  height: 40px;
  font-weight: 550;
  text-align: left;
}
.app-name,
.app-name small {
  display: block;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
}
.app-name small {
  margin: 1px 0 0;
  font-size: 11px;
  font-weight: 400;
  color: var(--dim);
}
.ratio { display: flex; align-items: center; justify-content: flex-end; }
.ratio span {
  position: relative;
  flex: 1;
  margin-right: 8px;
  max-width: calc(100% - 56px);
  height: 6px;
  border-radius: 6px;
  background: var(--soft);
}
.ratio i { display: block; height: 100%; background: var(--primary); border-radius: inherit; }
.app-list table button.exclude-app { width: 30px; color: var(--dim); }
.app-list table button.exclude-app:hover {
  background: color-mix(in srgb, var(--destructive) 10%, var(--surface));
  color: var(--destructive);
}
@container (max-width: 760px) {
  .app-list table { font-size: 12px; }
  .app-list :is(th, td) { padding-inline: 4px; }
  .app-list table button.app-link { gap: 6px; }
  .share { width: 63px; }
  .time { width: 91px; }
  .count { width: 66px; }
  .action { width: 39px; }
  .ratio span { display: none; }
}
@container (max-width: 535px) {
  .app-list :is(th, td) { padding-inline: 2px; font-size: 11px; }
  .time { width: 78px; }
  .count { width: 56px; }
  .share { width: 47px; }
  .action { width: 35px; }
  .app-list :is(th, td) button { gap: 1px; }
  .app-list table button:focus-visible { outline-offset: -1px; }
}
</style>
