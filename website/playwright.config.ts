import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
	testDir: './tests/e2e',
	fullyParallel: true,
	retries: 0,
	reporter: [['list']],
	use: {
		baseURL: 'http://127.0.0.1:4321/storage-watch/',
		trace: 'off',
	},
	webServer: {
		command: 'pnpm preview --host 127.0.0.1 --port 4321',
		url: 'http://127.0.0.1:4321/storage-watch/',
		reuseExistingServer: true,
		timeout: 30000,
	},
	projects: [
		{ name: 'chromium', use: { ...devices['Desktop Chrome'] } },
	],
});
