<script setup>
import { Play, ShieldCheck } from "lucide-vue-next";

defineProps({ enabled: Boolean, busy: Boolean });
defineEmits(["start"]);

// The illustration mirrors the two inputs, without plotting fictitious activity.
const rows = [[1,1,1,1,1,1,1,1,1,1], [1.5,1,1,1,1,1,1,1,1.5], [2,1,1,1,1,1,1,2], [1,1,1,4,1,1,1]];
const caps = rows.flatMap((row, y) => {
  let x = 0;
  return row.map((units, i) => {
    const key = { x: 9 + x * 16, y: 10 + y * 16, width: 16 * units - 3,
      tone: (y === 1 && i === 3) || (y === 2 && i === 4) || units === 4 ? "brand" : "plain" };
    x += units;
    return key;
  });
});
</script>

<template>
  <section class="welcome">
    <svg class="devices" viewBox="0 0 320 154" aria-hidden="true">
      <ellipse cx="160" cy="87" rx="139" ry="58" fill="var(--brand)" opacity=".055" />
      <g transform="translate(43 45) rotate(-8 89 44) skewX(-4)" stroke="var(--edge)" stroke-width="1.5">
        <rect y="5" width="175" height="81" rx="11" fill="var(--edge)" />
        <rect width="175" height="81" rx="11" fill="var(--base)" />
        <g v-for="cap in caps" :key="cap.x + '-' + cap.y" :transform="'translate(' + cap.x + ' ' + cap.y + ')'">
          <rect y="2" :width="cap.width" height="12" rx="3" fill="var(--edge)" stroke="none" />
          <rect :width="cap.width" height="12" rx="3" :fill="cap.tone === 'brand' ? 'var(--brand)' : 'var(--surface)'" stroke="none" />
        </g>
      </g>
      <g transform="translate(243 42) rotate(12)" stroke="var(--edge)" stroke-width="1.5">
        <rect y="5" width="42" height="69" rx="21" fill="var(--edge)" />
        <rect width="42" height="69" rx="21" fill="var(--surface)" />
        <path d="M1 29V21A20 20 0 0 1 21 1V29Z" fill="var(--teal)" stroke="none" />
        <path d="M0 29H42M21 0V29" />
        <rect x="18" y="10" width="6" height="13" rx="3" fill="var(--surface)" />
      </g>
      <path d="M243 35L236 27M257 30L258 19M271 35L279 27" stroke="var(--teal)" stroke-width="3" stroke-linecap="round" />
    </svg>
    <h2>{{ enabled ? "等待第一条活动记录" : "还没有使用记录" }}</h2>
    <p v-if="enabled">正常使用电脑几秒钟，统计结果会自动显示在这里。</p>
    <p v-else>开始统计后，可查看应用时长、键位热图和鼠标点击分布。<br />关闭面板后仍会继续统计，可随时暂停。</p>
    <button v-if="!enabled" class="primary" :disabled="busy" @click="$emit('start')">
      <Play :size="14" fill="currentColor" />开始统计
    </button>
    <span><ShieldCheck :size="15" />统计数据仅保存在本机，由当前 Windows 账户加密保护</span>
  </section>
</template>

<style scoped>
section.welcome {
  --base: color-mix(in srgb, var(--brand) 16%, var(--surface));
  --edge: color-mix(in srgb, var(--brand) 34%, var(--surface));
  min-height: clamp(290px, 100dvh - 174px, 640px);
  display: flex; flex-direction: column; align-items: center;
  justify-content: center; text-align: center;
}
.devices { width: 290px; max-height: 21vh; margin-bottom: 16px; }
.welcome h2 { font-size: 21px; }
.welcome p { color: var(--dim); margin-top: 8px; }
.welcome .primary { height: 38px; padding-inline: 24px; margin-top: 22px; }
.welcome span { display: flex; align-items: center; gap: 5px; color: var(--dim); font-size: 12px; margin-top: 28px; }
.welcome span svg { color: var(--teal); }
@media (max-height: 540px) {
  .devices { max-height: 17vh; margin-bottom: 7px; }
  .welcome h2 { font-size: 18px; }
  .welcome p { margin-top: 4px; }
  .welcome span, .welcome .primary { margin-top: 14px; }
}
</style>
