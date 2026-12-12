<script setup>
import { computed, ref } from "vue";
import { ChevronDown, ListFilter, Search, X } from "lucide-vue-next";
import { Popover, PopoverTrigger } from "@/components/ui/popover";
import { PopoverContent } from "reka-ui";
import AppIcon from "./AppIcon.vue";

const props = defineProps({ apps: Array, modelValue: Array, loadIcon: Function });
const emit = defineEmits(["update:modelValue"]);
const open = ref(false);
const query = ref("");
const search = ref(null);
const matches = computed(() => {
  const term = query.value.trim().toLowerCase();
  return props.apps.filter((a) =>
    (a.name + " " + a.process).toLowerCase().includes(term),
  );
});
const label = computed(() => {
  const count = props.modelValue.length;
  if (!count) return "全部应用";
  if (count > 1) return "已选 " + count + " 项";
  return props.apps.find((a) => a.id === props.modelValue[0])?.name || "所选应用";
});
function toggle(id) {
  emit("update:modelValue", props.modelValue.includes(id)
    ? props.modelValue.filter((x) => x !== id)
    : [...props.modelValue, id]);
}
function clear() {
  emit("update:modelValue", []);
  query.value = "";
  open.value = false;
}
</script>

<template>
  <Popover v-model:open="open">
    <PopoverTrigger as-child>
      <button
        class="pick-trigger"
        :class="{ filtered: modelValue.length }"
        :title="label"
        :aria-label="'筛选应用，' + label"
      >
        <ListFilter :size="15" /><span>{{ label }}</span><ChevronDown :size="14" />
      </button>
    </PopoverTrigger>
    <PopoverContent
      class="pick-pop"
      align="end"
      :collision-padding="12"
      :side-offset="7"
      @open-auto-focus.prevent="search?.focus()"
      hide-when-detached
    >
      <div class="pick-head">
        <strong>筛选应用</strong>
        <button aria-label="关闭筛选" @click="open = false"><X :size="15" /></button>
      </div>
      <label class="pick-search">
        <Search :size="15" />
        <input ref="search" v-model="query" type="search" aria-label="搜索应用" placeholder="搜索应用或进程名" />
      </label>
      <div class="pick-list">
        <label v-for="a in matches" :key="a.id" :title="a.name + (a.path ? '\n' + a.path : '')">
          <AppIcon v-if="loadIcon" :app="a" :load="loadIcon" />
          <span class="pick-name">{{ a.name }}<small v-if="a.process">{{ a.process.toLowerCase() }}</small></span>
          <input type="checkbox" :checked="modelValue.includes(a.id)" @change="toggle(a.id)" />
        </label>
        <p v-if="!matches.length" class="empty">{{ query ? "没有匹配的应用" : "暂无应用记录" }}</p>
      </div>
      <div class="pick-foot">
        <button :disabled="!modelValue.length && !query" @click="clear">清除筛选</button>
        <button class="primary" @click="open = false">完成</button>
      </div>
    </PopoverContent>
  </Popover>
</template>

<style scoped>
.pick-trigger,
.pick-head,
.pick-list label,
.pick-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}
button.pick-trigger {
  width: 130px;
  height: 34px;
  padding-inline: 11px;
  font-size: 13px;
}
.pick-trigger span,
.pick-name,
.pick-list small {
  display: block;
  min-width: 0;
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
  text-align: left;
}
.pick-trigger svg,
.pick-list input {
  flex: none;
}
.pick-trigger.filtered,
.pick-trigger[aria-expanded="true"] {
  border-color: color-mix(in srgb, var(--brand) 40%, var(--line));
  color: var(--brand);
}
.pick-trigger[aria-expanded="true"] svg:last-child {
  transform: rotate(180deg);
}
/* Reka puts the Vue scope attribute on the positioning wrapper. */
:global(.pulse-shell .pick-pop) {
  z-index: 30;
  display: flex;
  flex-direction: column;
  gap: 10px;
  background: var(--surface);
  color: var(--ink);
  width: min(302px, 95vw);
  max-height: var(--reka-popover-content-available-height);
  overflow: auto;
  padding: 12px 14px;
  font-size: 13px;
  border-radius: 14px;
  border: 1px solid var(--line);
  box-shadow: 0 14px 38px color-mix(in srgb, var(--foreground) 11%, transparent);
}
.pick-head strong { font-size: 14px; }
.pick-head button,
.pick-foot button:first-child {
  display: grid;
  place-items: center;
  background: none;
  color: var(--dim);
  border: none;
  box-shadow: none;
}
.pick-head button { width: 25px; height: 25px; padding: 0; }
.pick-head button:hover, .pick-foot button:first-child:hover {
  background: var(--soft);
  color: var(--ink);
}
.pick-search { position: relative; }
.pick-search svg {
  position: absolute;
  top: 50%;
  left: 11px;
  transform: translateY(-50%);
  color: var(--dim);
  pointer-events: none;
}
.pick-search input[type="search"] { width: 100%; padding-left: 34px; }
.pick-list {
  min-height: 0;
  margin-inline: -5px;
  overflow: auto;
  overscroll-behavior: contain;
  height: clamp(124px, 35vh, 260px);
}
.pick-list label {
  height: 45px;
  padding: 4px 7px;
  border-radius: 8px;
  cursor: pointer;
}
.pick-list label:hover, .pick-list label:focus-within { background: var(--soft); }
.pick-name { flex: 1; }
.pick-list small { color: var(--dim); font-size: 11px; }
.pick-list input[type="checkbox"] {
  width: 15px;
  height: 15px;
  padding: 0;
}
.pick-foot { padding-top: 10px; border-top: 1px solid var(--line); }
.pick-foot .primary { min-width: 65px; }
</style>
