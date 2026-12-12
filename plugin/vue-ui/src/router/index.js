import { createRouter, createWebHashHistory } from "vue-router";
import Dashboard from "@/views/Dashboard.vue";
const router = createRouter({
  history: createWebHashHistory(),
  routes: [{ path: "/:tab?", component: Dashboard }],
});
window.router = router;
export default router;
