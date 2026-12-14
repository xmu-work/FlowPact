import { createRouter, createWebHistory } from 'vue-router';

import { authenticatedUser, initializeSession } from './auth';

const routes = [
  {
    path: '/',
    redirect: '/diagrams'
  },
  {
    path: '/login',
    name: 'login',
    component: () => import('@/views/LoginView.vue'),
    meta: { public: true }
  },
  {
    path: '/diagrams',
    name: 'my-diagrams',
    component: () => import('@/views/DiagramListView.vue'),
    meta: { requiresAuth: true, scope: 'all' }
  },
  {
    path: '/shared',
    name: 'shared-diagrams',
    component: () => import('@/views/DiagramListView.vue'),
    meta: { requiresAuth: true, scope: 'shared' }
  },
  {
    path: '/diagrams/:id/edit',
    name: 'diagram-editor',
    component: () => import('@/views/DiagramEditorView.vue'),
    meta: { requiresAuth: true }
  },
  {
    path: '/recycle-bin',
    name: 'recycle-bin',
    component: () => import('@/views/RecycleBinView.vue'),
    meta: { requiresAuth: true }
  },
  {
    path: '/share/:token',
    name: 'shared-diagram',
    component: () => import('@/views/SharedDiagramView.vue'),
    meta: { public: true }
  },
  {
    path: '/admin',
    name: 'admin',
    component: () => import('@/views/AdminView.vue'),
    meta: { requiresAuth: true, requiresAdmin: true }
  }
];

if (import.meta.env.DEV) {
  routes.push({
    path: '/dev/drawio',
    name: 'drawio-sandbox',
    component: () => import('@/views/DrawioSandboxView.vue'),
    meta: { public: true }
  });
}

export const router = createRouter({
  history: createWebHistory(),
  routes
});

router.beforeEach(async (to) => {
  if (to.meta.public) {
    if (to.name === 'login' && authenticatedUser.value !== null) {
      return { name: 'my-diagrams' };
    }
    return true;
  }

  if (authenticatedUser.value === null) {
    await initializeSession();
  }

  if (to.meta.requiresAuth && authenticatedUser.value === null) {
    return {
      name: 'login',
      query: { redirect: to.fullPath }
    };
  }

  if (to.meta.requiresAdmin && authenticatedUser.value?.role !== 'Admin') {
    return { name: 'my-diagrams' };
  }

  return true;
});
