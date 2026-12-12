<script setup>
import { computed, ref, watch } from "vue";
import { AppWindow, FileCode2, FolderOpen, Plus, SquareTerminal, TriangleAlert } from "lucide-vue-next";
const props = defineProps({
  rules: Array,
  apps: Array,
  initial: Object,
  busy: Boolean,
  choose: Function,
});
const emit = defineEmits(["change", "done"]);
const draft = ref(null);
const erase = ref(false);
const processName = ref("");
const error = ref("");
const choosing = ref(false);
const kinds = {
  app: { field: "identity", label: "指定应用", icon: AppWindow },
  path: { field: "path", label: "可执行文件路径", icon: FileCode2 },
  process: { field: "process", label: "精确进程名", icon: SquareTerminal },
};
function prepare(kind, value, label) {
  if (!value) return;
  draft.value = { kind, value, label };
  erase.value = false;
  error.value = "";
}
watch(
  () => props.initial,
  (a) => {
    if (a) prepare("app", a.identity, a.name);
  },
  { immediate: true },
);
function byName() {
  const v = processName.value.trim();
  if (!v || /[\\/:*?"<>|]/.test(v) || /^\.exe$/i.test(v)) {
    error.value = "请输入不含路径的进程名，例如 Code.exe";
    return;
  }
  const exe = /\.exe$/i.test(v) ? v : v + ".exe";
  prepare("process", exe, exe);
}
async function byPath() {
  choosing.value = true;
  error.value = "";
  try {
    const p = await props.choose();
    prepare("path", p, p);
  } catch {
    error.value = "未能打开文件选择器，请重试";
  } finally {
    choosing.value = false;
  }
}
function close() {
  draft.value = null;
  erase.value = false;
  emit("done");
}
const affected = computed(() =>
  props.apps
    .filter(
      (a) =>
        a.id > 0 &&
        draft.value &&
        a[kinds[draft.value.kind].field]?.toUpperCase() === draft.value.value.toUpperCase(),
    )
    .map((a) => a.name),
);
const names = computed(() => new Map(props.apps.map((a) => [a.identity, a.name])));
function label(r) {
  return r.Kind === "app" ? names.value.get(r.Value) || r.Value : r.Value;
}
defineExpose({ close });
</script>

<template>
  <section class="exclusions">
    <div class="section-title">
      <h2>应用黑名单</h2>
      <span>{{ rules.length }} 条规则</span>
    </div>
    <p class="intro">这些应用位于前台时，暂停记录使用时长和键鼠活动。</p>
    <form class="rule-input" @submit.prevent="byName">
      <input
        v-model="processName"
        :disabled="busy || choosing || !!draft"
        placeholder="进程名，例如 Code.exe"
        aria-label="精确进程名"
        aria-describedby="process-error"
        :aria-invalid="!!error"
        @input="error = ''"
      />
      <button class="primary" :disabled="busy || choosing || !!draft">
        <Plus :size="15" />添加进程名
      </button>
      <button type="button" :disabled="busy || choosing || !!draft" @click="byPath">
        <FolderOpen :size="15" />选择 .exe
      </button>
    </form>
    <div class="rule-error" id="process-error" role="alert">{{ error }}</div>
    <div v-if="draft" class="rule-confirm">
      <strong>排除 {{ draft.label }}</strong>
      <p>{{ draft.kind === "process" ? "匹配所有同名进程" : "匹配此应用" }}，默认保留已有统计。</p>
      <label>
        <input type="checkbox" v-model="erase" :disabled="busy" />
        同时删除匹配应用的历史统计
      </label>
      <div class="erase-warning" v-if="erase" role="alert">
        <TriangleAlert :size="16" />
        <span>将永久删除{{ affected.join("、") || "匹配应用" }}的全部历史记录，包括键位和点击热图，并扣除全局合计中的对应数据。</span>
      </div>
      <div class="rule-actions">
        <button :disabled="busy" @click="close">取消</button>
        <button
          :class="erase ? 'danger' : 'primary'"
          :disabled="busy"
          @click="emit('change', draft.kind, draft.value, true, erase)"
        >
          {{ erase ? "确认排除并删除历史" : "确认加入黑名单" }}
        </button>
      </div>
    </div>
    <div v-for="r in rules" :key="r.Kind + r.Value" class="rule-row">
      <span class="kind-icon"><component :is="kinds[r.Kind].icon" :size="17" /></span>
      <span class="kind-text" :title="r.Value">
        <b>{{ label(r) }}</b>
        <small>{{ kinds[r.Kind].label }}</small>
      </span>
      <button
        :disabled="busy || !!draft || choosing"
        :aria-label="'移除 ' + label(r)"
        @click="emit('change', r.Kind, r.Value, false, false)"
      >
        移除
      </button>
    </div>
    <p v-if="!rules.length && !draft" class="empty">尚未排除任何应用</p>
  </section>
</template>

<style scoped>
.exclusions {
  --warning-ink: color-mix(in srgb, var(--destructive) 65%, var(--ink));
  min-width: 0;
  font-size: 13px;
}
.section-title span, .intro, .rule-confirm p { font-size: 13px; color: var(--dim); }
.exclusions .intro { margin: 8px 0 18px; }
.rule-input, .rule-actions, .rule-row, .rule-confirm label {
  display: flex;
  align-items: center;
  gap: 8px;
}
.rule-input input { flex: 1; min-width: 0; }
.rule-input button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  flex: none;
  padding-inline: 10px;
  white-space: nowrap;
}
.rule-error {
  color: var(--warning-ink);
  min-height: 25px;
  font-size: 12px;
  line-height: 25px;
}
.rule-confirm {
  margin-bottom: 14px;
  padding: 15px;
  border-radius: 11px;
  background: var(--soft);
  overflow-wrap: anywhere;
}
.rule-confirm p { margin: 5px 0 12px; }
.rule-confirm label { width: fit-content; cursor: pointer; }
.rule-confirm input[type="checkbox"] {
  width: 15px;
  height: 15px;
  padding: 0;
}
.erase-warning {
  display: flex;
  gap: 8px;
  margin-top: 10px;
  color: var(--warning-ink);
}
.erase-warning svg { flex: none; margin-top: 2px; }
.rule-actions { justify-content: flex-end; margin-top: 14px; }
.rule-row {
  padding: 12px 0;
  gap: 11px;
  border-top: 1px solid var(--line);
}
.rule-row:last-child { padding-bottom: 0; }
.kind-icon {
  display: grid;
  place-items: center;
  width: 35px;
  height: 35px;
  border-radius: 10px;
  color: var(--brand);
  background: color-mix(in srgb, var(--brand) 9%, var(--surface));
}
.kind-text { flex: 1; min-width: 0; }
.kind-text b {
  display: block;
  font-weight: 550;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.kind-text small {
  display: block;
  margin: 2px 0 0;
  font-size: 11px;
  color: var(--dim);
}
.rule-row button {
  font-size: 12px;
  height: 30px;
  color: var(--dim);
  border-color: transparent;
  background: transparent;
  box-shadow: none;
}
.rule-row button:hover {
  color: var(--warning-ink);
  background: color-mix(in srgb, var(--destructive) 9%, var(--surface));
}
</style>
