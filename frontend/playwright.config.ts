import { defineConfig } from '@playwright/test';

const desktopTags = /@api|@desktop-only/;

export default defineConfig({
  testDir: './e2e/tests',
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: [['html', { open: 'never' }], ['list']],
  use: {
    baseURL: process.env.BASE_URL ?? 'http://localhost:8080',
    trace: 'on-first-retry',
  },
  projects: [
    {
      name: 'desktop',
      use: { viewport: { width: 1366, height: 768 } },
    },
    {
      name: 'tablet',
      use: { viewport: { width: 768, height: 1024 }, hasTouch: true },
      grepInvert: desktopTags,
    },
    {
      name: 'mobile',
      use: { viewport: { width: 393, height: 851 }, hasTouch: true, isMobile: true },
      grepInvert: desktopTags,
    },
    {
      name: 'small',
      use: { viewport: { width: 360, height: 640 }, hasTouch: true, isMobile: true },
      grepInvert: desktopTags,
    },
  ],
});
