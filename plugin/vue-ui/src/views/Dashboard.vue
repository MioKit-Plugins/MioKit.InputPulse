<script setup>
import { computed, ref, shallowRef, watch, onUnmounted } from "vue";
import { useRoute, useRouter } from "vue-router";
import {
  LayoutDashboard, PanelsTopLeft, Keyboard, Mouse, Play, Pause, Settings2,
  CalendarDays, CircleAlert, RefreshCw, ShieldCheck, Trash2,
} from "lucide-vue-next";
import { ConfirmPopover } from "@/components/ui/confirm-popover";
import { tabs, series } from "./statistics";
import AppPicker from "./AppPicker.vue";
import AppList from "./AppList.vue";
import Exclusions from "./Exclusions.vue";
import Overview from "./Overview.vue";
import Welcome from "./Welcome.vue";
import UsageGuide from "./UsageGuide.vue";
import KeyboardPanel from "./KeyboardPanel.vue";
import MousePanel from "./MousePanel.vue";
import "./pulse.css";

const logo = import.meta.env.BASE_URL + "assets/input-pulse.png";
const { useService, useServiceEvent } = window.VueDotnetBridge;
const service = useService("InputPulse");
const router = useRouter();
const route = useRoute();
const tab = computed(() => tabs.find(([id]) => id === route.params.tab)?.[0] || "overview");
const tabIcons = [LayoutDashboard, PanelsTopLeft, Keyboard, Mouse, Settings2];
const titles = {
  overview: "活动总览", apps: "应用排行", keyboard: "键盘统计",
  mouse: "鼠标统计", settings: "统计设置",
};
const days = ref(1);
const selected = ref([]);
const order = ref("count");
const screen = ref("");
const button = ref("");
const blockTarget = ref(null);
const exclusions = ref(null);
const error = ref("");
const busy = ref(false);
const initial = {
  apps: [], rules: [], ranking: [], rows: [], screens: [], spans: [], labels: {},
  today: "", enabled: false, active: false, excluded: false, status: "",
};
// Page results are immutable snapshots. Avoid making thousands of mouse cells reactive.
const state = shallowRef(initial);
const loaded = shallowRef(null);
const request = computed(() => ({
  page: tab.value, days: days.value, filter: JSON.stringify(selected.value),
}));
const pending = computed(() => loaded.value !== request.value && !error.value && !service._error);
const status = computed(() => {
  if (service._error) return "连接失败";
  if (!loaded.value) return error.value ? "读取失败" : "连接中";
  if (state.value.excluded) return "已排除";
  return state.value.active ? "采集中" : state.value.enabled ? "等待恢复" : "已暂停";
});
const statusHint = computed(() => {
  if (!loaded.value || service._error) return status.value;
  if (state.value.excluded) return "当前应用在黑名单中，切换到其他应用后自动恢复统计";
  return state.value.enabled ? "关闭面板后仍会继续统计" : "开始统计应用时长和键鼠活动";
});
const dateRange = computed(() => {
  if (!state.value.today) return "";
  const end = new Date(state.value.today + "T00:00:00");
  const start = new Date(end);
  start.setDate(end.getDate() - days.value + 1);
  const md = (d) => (d.getMonth() + 1) + "月" + d.getDate() + "日";
  if (days.value === 1) return end.getFullYear() + "年" + md(end);
  return md(start) + " – " + md(end);
});
let sequence = 0;
async function refresh() {
  if (!service.Methods.GetPageAsync) return;
  const id = ++sequence;
  const query = request.value;
  try {
    const next = JSON.parse(await service.Methods.GetPageAsync(
      query.page, query.days, query.filter, query.page === "mouse" ? screen.value : "",
    ));
    if (id !== sequence) return;
    state.value = { ...initial, ...next };
    loaded.value = query;
    const remaining = selected.value.filter((id) => state.value.apps.some((app) => app.id === id));
    if (remaining.length !== selected.value.length) selected.value = remaining;
    if (query.page === "mouse" && !state.value.screens.includes(screen.value)) {
      screen.value = next.selectedScreen || state.value.screens[0] || "";
    }
    error.value = "";
  } catch {
    if (id === sequence) error.value = "统计读取失败，请重试。";
  }
}
const message = computed(() => service._error ? "无法连接统计服务，请尝试重新连接。" :
  error.value || state.value.status);
function retry() {
  if (service._error) {
    window.location.reload();
    return;
  }
  error.value = "";
  refresh();
}
useServiceEvent(service, "Updated", refresh);
watch([() => service._loading, request], refresh, { immediate: true });
watch(tab, (current) => {
  window.scrollTo(0, 0);
  if (current !== "settings") blockTarget.value = null;
});
onUnmounted(() => { sequence++; });

function changeScreen(value) {
  screen.value = value;
  refresh();
}
async function act(method, ...args) {
  if (busy.value) return;
  busy.value = true;
  try {
    await service.Methods[method](...args);
    if (method !== "SetRecordingAsync") iconCache.clear();
    await refresh();
    return true;
  } catch {
    error.value = "操作未完成，请检查输入服务、磁盘或账户密钥后重试。";
  } finally {
    busy.value = false;
  }
}
const points = computed(() => series(state.value, loaded.value?.days ?? days.value));
const strokes = computed(() => points.value.reduce((n, p) => n + p.strokes, 0));
const firstUse = computed(() => tab.value === "overview" && loaded.value?.page === "overview"
  && !selected.value.length && !state.value.ranking.length && !state.value.rows.length
  && !state.value.apps.length && !state.value.spans.length && !message.value);
const iconCache = new Map();
function loadIcon(id) {
  if (!iconCache.has(id)) {
    if (iconCache.size >= 128) iconCache.delete(iconCache.keys().next().value);
    iconCache.set(id, service.Methods.GetAppIconAsync(id).catch(() => ""));
  }
  return iconCache.get(id);
}
function chooseApp(id) {
  selected.value = [id];
  router.push("/overview");
}
function blockApp(app) {
  blockTarget.value = app;
  router.push("/settings");
}
async function changeRule(...args) {
  if (await act("ChangeRuleAsync", ...args)) {
    exclusions.value?.close();
    blockTarget.value = null;
  }
}
</script>

<template>
  <div class="pulse-shell">
    <header class="topbar">
      <div class="frame topbar-inner">
        <div class="brand">
          <img :src="logo" alt="使用统计" width="34" height="34" />
          <strong aria-hidden="true">使用统计</strong>
        </div>
        <nav aria-label="统计页面">
          <button v-for="([id, name], i) in tabs" :key="id"
            :aria-current="tab === id ? 'page' : undefined"
            @click="router.push('/' + id)">
            <component :is="tabIcons[i]" :size="17" />{{ name }}
          </button>
        </nav>
        <div class="recording">
          <span class="status" :class="{ live: state.active }" role="status" :title="statusHint"><i />{{ status }}</span>
          <button class="record" :class="{ primary: !state.enabled }"
            :title="statusHint"
            :disabled="busy || !loaded || service._loading" @click="act('SetRecordingAsync', !state.enabled)">
            <component :is="state.enabled ? Pause : Play" :size="14" fill="currentColor" />
            {{ state.enabled ? "暂停统计" : "开始统计" }}
          </button>
        </div>
      </div>
    </header>
    <main class="frame">
      <div class="toolbar" :key="tab">
        <div class="page-title">
          <div class="page-heading">
            <h1>{{ titles[tab] }}</h1>
            <UsageGuide />
          </div>
          <span v-if="tab !== 'settings' && dateRange" class="date">
            <CalendarDays :size="14" />{{ dateRange }}
          </span>
        </div>
        <div class="filters" v-if="tab !== 'settings'">
          <AppPicker :apps="state.apps" :load-icon="loadIcon" v-model="selected" />
          <div class="periods" role="group" aria-label="统计范围">
            <button v-for="n in [1, 7, 30]" :key="n" :data-days="n"
              :aria-pressed="days === n" @click="days = n">
              {{ n === 1 ? "今日" : "近 " + n + " 天" }}
            </button>
          </div>
        </div>
      </div>
      <aside v-if="message" class="notice" role="alert">
        <CircleAlert :size="17" /><span>{{ message }}</span>
        <button v-if="error || service._error" @click="retry">
          <RefreshCw :size="14" />{{ service._error ? "重新连接" : "重新读取" }}
        </button>
      </aside>
      <div class="page-body" :aria-busy="pending">
        <section v-if="loaded !== request && !pending" class="empty">暂时无法显示统计数据</section>
        <div v-else-if="loaded?.page !== tab" class="skeletons" aria-label="正在读取统计">
          <div v-for="i in 4" :key="i" />
        </div>
        <Welcome v-else-if="firstUse" :enabled="state.enabled" :busy="busy" @start="act('SetRecordingAsync', true)" />
        <Overview v-else-if="tab === 'overview'" :points="points" :apps="state.apps" :ranking="state.ranking"
          :enabled="state.enabled" :filtered="!!selected.length" :load-icon="loadIcon"
          @choose="chooseApp" @show-apps="router.push('/apps')" />
        <AppList v-else-if="tab === 'apps'" :apps="state.apps" :ranking="state.ranking"
          :load-icon="loadIcon" @choose="chooseApp" @block="blockApp" />
        <KeyboardPanel v-else-if="tab === 'keyboard'" :rows="state.rows" :strokes="strokes" v-model:order="order" />
        <MousePanel v-else-if="tab === 'mouse'" :rows="state.rows" :points="points" :screens="state.screens"
          :labels="state.labels" :screen="screen" @update:screen="changeScreen" v-model:button="button" />
        <div v-else class="settings-grid">
          <Exclusions ref="exclusions" :rules="state.rules" :apps="state.apps" :initial="blockTarget"
            :busy="busy" :choose="() => service.Methods.ChooseExecutableAsync()"
            @change="changeRule" @done="blockTarget = null" />
          <div class="settings-aside">
            <section>
              <h2><ShieldCheck :size="19" />数据与隐私</h2>
              <p>应用信息和统计数据仅在本机加密保存，由当前 Windows 账户保护。键盘按键位汇总，不保存输入的文字或按键顺序。</p>
            </section>
            <section>
              <h2><Trash2 :size="18" />清空历史</h2>
              <p>清除所有日期的统计和待写入的数据，保留采集开关和黑名单。</p>
              <ConfirmPopover title="永久清空全部统计？" confirm-text="确认清空"
                description="全部应用的历史时长、键位和点击热图将被删除，无法恢复。"
                align="start" side="top" @confirm="act('ClearHistoryAsync')">
                <button class="danger" :disabled="busy">清空统计</button>
              </ConfirmPopover>
            </section>
          </div>
        </div>
      </div>
    </main>
  </div>
</template>
