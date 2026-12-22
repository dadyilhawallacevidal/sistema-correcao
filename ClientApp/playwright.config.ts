import { defineConfig, devices } from '@playwright/test';

/**
 * Testes ponta a ponta contra a API real. A API (e o MySQL) precisam estar no ar;
 * o `ng serve` é iniciado aqui se ainda não estiver rodando.
 */
export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts',
  workers: 1,
  reporter: 'list',
  use: {
    baseURL: 'http://localhost:4200',
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: 'npm start',
    url: 'http://localhost:4200',
    reuseExistingServer: true,
    timeout: 120_000,
  },
});
