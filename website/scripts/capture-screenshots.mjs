import { chromium } from '@playwright/test';
import path from 'node:path';
import fs from 'node:fs/promises';

const outDir = path.resolve(
	'C:/Users/mohan/.gemini/antigravity/brain/5593982c-d28a-46fa-bbe9-f6f1bce95513/screenshots',
);
await fs.mkdir(outDir, { recursive: true });

const baseUrl = 'http://127.0.0.1:4321/storage-watch/';
const browser = await chromium.launch();

try {
	// Light Desktop 1440px
	const lightCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } });
	const page = await lightCtx.newPage();
	await page.goto(baseUrl, { waitUntil: 'networkidle' });
	await page.waitForTimeout(300);
	await page.screenshot({ path: path.join(outDir, 'hero-light-1440.png') });
	await page.screenshot({ path: path.join(outDir, 'full-light-1440.png'), fullPage: true });
	await lightCtx.close();

	// Dark Desktop 1440px
	const darkCtx = await browser.newContext({
		viewport: { width: 1440, height: 900 },
		colorScheme: 'dark',
	});
	const darkPage = await darkCtx.newPage();
	await darkPage.goto(baseUrl, { waitUntil: 'networkidle' });
	await darkPage.waitForTimeout(300);
	await darkPage.screenshot({ path: path.join(outDir, 'hero-dark-1440.png') });
	await darkPage.locator('#demo').scrollIntoViewIfNeeded();
	await darkPage.waitForTimeout(350);
	await darkPage.screenshot({ path: path.join(outDir, 'simulator-dark-1440.png') });
	await darkCtx.close();

	// Mobile Light 390px
	const mobCtx = await browser.newContext({
		viewport: { width: 390, height: 844 },
		isMobile: true,
		hasTouch: true,
	});
	const mobPage = await mobCtx.newPage();
	await mobPage.goto(baseUrl, { waitUntil: 'networkidle' });
	await mobPage.waitForTimeout(300);
	await mobPage.screenshot({ path: path.join(outDir, 'hero-light-390.png') });
	await mobCtx.close();

	console.log(`Screenshots saved to ${outDir}`);
} finally {
	await browser.close();
}
