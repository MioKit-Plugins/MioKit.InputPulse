<script setup>
import { onMounted } from "vue";
import { useThemeStore } from "./store/useThemeStore";
const theme = useThemeStore();
onMounted(() => theme.initTheme());
</script>
<template><router-view /></template>
