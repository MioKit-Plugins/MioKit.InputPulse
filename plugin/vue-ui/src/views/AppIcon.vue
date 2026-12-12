<script setup>
import { onMounted, onBeforeUnmount, ref, watch } from "vue";
const props = defineProps({ app: Object, load: Function });
const el = ref(null),
  url = ref("");
let observer,
  visible = false,
  run = 0;
async function update() {
  const n = ++run;
  url.value = "";
  if (visible && props.app?.id > 0) {
    const result = await props.load(props.app.id);
    if (n === run) url.value = result;
  }
}
onMounted(() => {
  observer = new IntersectionObserver(([entry]) => {
    if (entry.isIntersecting) {
      visible = true;
      observer.disconnect();
      update();
    }
  });
  observer.observe(el.value);
});
watch(() => props.app?.id, update);
onBeforeUnmount(() => {
  run++;
  observer?.disconnect();
});
</script>
<template>
  <span class="app-icon" ref="el"
    ><img v-if="url" :src="url" alt="" /><span v-else>{{
      app?.name?.slice(0, 1)
    }}</span></span
  >
</template>
