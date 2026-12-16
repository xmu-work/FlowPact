import type { ProxyOptions } from 'vite';

export const defaultDevelopmentApiTarget = 'http://127.0.0.1:5080';

export function createDevelopmentApiProxy(
  target = process.env.VITE_API_PROXY_TARGET || defaultDevelopmentApiTarget
): Record<string, ProxyOptions> {
  return {
    '/api': {
      target,
      changeOrigin: false
    }
  };
}
