import { defineConfig } from '@playwright/test';

export default defineConfig({
  metadata: {
    realApi: true
  },
  testDir: './e2e',
  testMatch: 'real-api.spec.ts',
  fullyParallel: false,
  timeout: 120_000,
  expect: {
    timeout: 60_000
  },
  reporter: [['list']],
  use: {
    baseURL: 'http://127.0.0.1:5173',
    channel: 'msedge',
    headless: true,
    viewport: {
      width: 1440,
      height: 1000
    },
    trace: 'retain-on-failure'
  },
  webServer: {
    command:
      'npm run dev -- --host 127.0.0.1',
    url: 'http://127.0.0.1:5173',
    reuseExistingServer: false,
    timeout: 120_000,
    env: {
      VITE_API_MODE: 'http',
      VITE_API_BASE_URL: 'http://127.0.0.1:5080'
    }
  }
});
