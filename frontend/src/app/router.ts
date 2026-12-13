import { createRouter, createWebHistory } from 'vue-router';

const routes = [
  {
    path: '/',
    name: 'home',
    component: () => import('@/views/HomeView.vue')
  }
];

if (import.meta.env.DEV) {
  routes.push({
    path: '/dev/drawio',
    name: 'drawio-sandbox',
    component: () => import('@/views/DrawioSandboxView.vue')
  });
}

export const router = createRouter({
  history: createWebHistory(),
  routes
});
