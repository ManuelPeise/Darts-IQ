import { defineConfig, devices } from '@playwright/test'

/**
 * E2E-Tests gegen eine laufende Umgebung (Standard: Docker mit `.\mysql.ps1 -App`).
 *   E2E_BASE_URL   Web-App            (Standard http://localhost:8080; für `npm run dev`: http://localhost:5173)
 *   MAILPIT_URL    Mailpit-API/UI     (Standard http://localhost:8025)
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8080',
    locale: 'de-DE',
    timezoneId: 'Europe/Berlin',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'mobile', use: { ...devices['Pixel 7'] } },
    { name: 'desktop', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
  ],
})
