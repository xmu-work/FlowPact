import { computed, ref } from 'vue';

import { flowPactApi } from '@/api';
import { ApiError, type UserSession } from '@/api/contracts';

const currentUser = ref<UserSession | null>(null);
let initialization: Promise<UserSession | null> | null = null;

export const authenticatedUser = computed(() => currentUser.value);
export const isAuthenticated = computed(() => currentUser.value !== null);

export async function initializeSession(): Promise<UserSession | null> {
  if (initialization !== null) {
    return initialization;
  }

  initialization = flowPactApi
    .getCurrentUser()
    .then((user) => {
      currentUser.value = user;
      return user;
    })
    .catch((error: unknown) => {
      currentUser.value = null;
      if (error instanceof ApiError && error.status === 401) {
        return null;
      }
      throw error;
    });

  return initialization;
}

export async function login(username: string, password: string): Promise<UserSession> {
  const user = await flowPactApi.login({ username, password });
  currentUser.value = user;
  initialization = Promise.resolve(user);
  return user;
}

export async function logout(): Promise<void> {
  await flowPactApi.logout();
  currentUser.value = null;
  initialization = Promise.resolve(null);
}

export function clearCurrentUser() {
  currentUser.value = null;
  initialization = Promise.resolve(null);
}
