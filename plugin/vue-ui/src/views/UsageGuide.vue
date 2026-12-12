<script setup>
import { CircleHelp, Clock3, ListFilter, ShieldCheck, X } from "lucide-vue-next";
import { DialogContent, DialogPortal, DialogRoot } from "reka-ui";
import {
  DialogClose, DialogDescription, DialogOverlay, DialogTitle, DialogTrigger,
} from "@/components/ui/dialog";
import { ActionIcon } from "@/components/ui/action-icon";

const topics = [
  {
    icon: Clock3,
    question: "为什么活跃时长会比前台时长短？",
    answer: "应用在前台时就会累计前台时长。连续 5 分钟没有键鼠操作后，活跃时长暂停累计，直到下次操作。",
  },
  {
    icon: ListFilter,
    question: "如何排除某个应用？",
    answer: "筛选只改变显示范围。在「设置」中将应用加入黑名单后，它在前台时会暂停统计。已有记录默认保留。",
  },
  {
    icon: ShieldCheck,
    question: "会保存输入的文字吗？",
    answer: "只按键位汇总次数和时长，不保存文字或按键顺序。数据仅在本机加密保存，由当前 Windows 账户保护。",
  },
];
</script>

<template>
  <DialogRoot>
    <DialogTrigger as-child>
      <button type="button" class="guide-trigger" title="使用说明" aria-label="使用说明">
        <ActionIcon class="size-6 text-inherit hover:text-inherit">
          <CircleHelp aria-hidden="true" />
        </ActionIcon>
      </button>
    </DialogTrigger>
    <DialogPortal>
      <DialogOverlay class="bg-black/40" />
      <DialogContent class="fixed left-1/2 top-1/2 z-50 -translate-1/2 w-[468px] max-w-[calc(100vw-2rem)]
        max-h-[calc(100dvh-2rem)] overflow-y-auto overscroll-contain rounded-2xl border
        bg-popover text-popover-foreground shadow-xl outline-none">
        <header class="sticky top-0 flex items-center justify-between border-b bg-popover py-3 pl-5 pr-3">
          <DialogTitle>使用说明</DialogTitle>
          <DialogClose aria-label="关闭使用说明" class="rounded-md hover:bg-muted focus-visible:outline-2 focus-visible:outline-ring">
            <ActionIcon><X aria-hidden="true" /></ActionIcon>
          </DialogClose>
        </header>
        <div class="guide-topics grid gap-4 p-5 text-sm leading-relaxed">
          <DialogDescription class="rounded-lg bg-muted px-3 py-2 leading-relaxed text-foreground">
            点击「开始统计」后，关窗也会继续记录。点击「暂停统计」可停止记录并保留已有数据。
          </DialogDescription>
          <section v-for="{ icon, question, answer } in topics" :key="question" class="flex gap-2.5">
            <component :is="icon" :size="17" class="mt-0.5 shrink-0 text-primary" aria-hidden="true" />
            <div>
              <h3 class="font-semibold">{{ question }}</h3>
              <p class="mt-1 text-foreground/75">{{ answer }}</p>
            </div>
          </section>
        </div>
      </DialogContent>
    </DialogPortal>
  </DialogRoot>
</template>

<style scoped>
.guide-trigger {
  flex: none;
  width: 24px;
  height: 24px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: transparent;
  color: var(--dim);
}
.guide-trigger:hover, .guide-trigger[aria-expanded="true"] {
  color: var(--brand);
  background: var(--soft);
}
@media (max-height: 480px) {
  .guide-topics { gap: 10px; padding: 12px 16px; line-height: 1.45; }
}
</style>
