import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

const VIEWPORTS = [320, 390, 768, 1024, 1440, 1920, 2560];

test.describe('Storage Watch website E2E', () => {
	test('loads home page with approved hero, nav, and download CTA', async ({ page }) => {
		await page.goto('');
		await expect(page.locator('h1')).toContainText('Know where your');
		await expect(page.locator('a', { hasText: 'Download for Windows' }).first()).toHaveAttribute(
			'href',
			/StorageWatch-3\.0\.0-win-x64-portable\.zip$/,
		);
	});

	test('toggles dark and light theme and persists preference', async ({ page }) => {
		await page.goto('');
		const toggle = page.locator('[data-theme-toggle]');
		await toggle.click();
		await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
		await page.reload();
		await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
	});

	test('simulator scan, cancel, modal focus trap, escape restore, cleanup, and reset', async ({
		page,
	}) => {
		await page.goto('');
		const demo = page.locator('#demo');
		await demo.scrollIntoViewIfNeeded();
		await expect(demo.getByText('1,000 GiB')).toBeVisible();

		// Scan start and cancel (verify branded loader renders live during active scan)
		await demo.getByRole('button', { name: 'Scan now' }).click();
		await expect(demo.getByRole('button', { name: /Cancel scan/i })).toBeVisible();
		await expect(demo.locator('[data-brand-loader]')).toBeVisible();
		await demo.getByRole('button', { name: /Cancel scan/i }).click();
		await expect(demo.getByText(/Sample scan cancelled/i)).toBeVisible();

		// Open cleanup review modal and verify focus trap + Escape restoration
		await demo.locator('aside').getByRole('tab', { name: /Review cleanup/i }).click();
		await expect(demo.getByRole('heading', { name: 'Review cleanup candidates' })).toBeVisible();
		const reviewBtn = demo.getByRole('button', { name: 'Review…' }).first();
		await reviewBtn.click();

		const dialog = page.getByRole('dialog');
		await expect(dialog).toBeVisible();
		await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused();
		await page.keyboard.press('Tab');
		await expect(dialog.getByRole('button', { name: 'Simulate cleanup' })).toBeFocused();
		await page.keyboard.press('Escape');
		await expect(dialog).toBeHidden();
		await expect(reviewBtn).toBeFocused();

		// Confirm simulated cleanup
		await reviewBtn.click();
		await dialog.getByRole('button', { name: 'Simulate cleanup' }).click();
		await expect(
			demo.getByText(/Simulation complete\. No files were moved or deleted\./i),
		).toBeVisible();
		await expect(demo.getByText(/In simulated Bin/i).first()).toBeVisible();

		// Reset restores Overview cleanly
		await demo.getByRole('button', { name: 'Reset demo' }).click();
		await expect(demo.getByRole('heading', { name: 'Overview' })).toBeVisible();
	});

	for (const width of VIEWPORTS) {
		test(`has no horizontal overflow at ${width}px`, async ({ page }) => {
			await page.setViewportSize({ width, height: width < 768 ? 844 : 900 });
			await page.goto('');
			const overflow = await page.evaluate(
				() => document.documentElement.scrollWidth - window.innerWidth,
			);
			expect(overflow).toBeLessThanOrEqual(1);
		});
	}

	test('passes axe accessibility check on light theme', async ({ page }) => {
		await page.goto('');
		const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze();
		const seriousOrCritical = results.violations.filter(
			(v) => v.impact === 'serious' || v.impact === 'critical',
		);
		expect(seriousOrCritical).toEqual([]);
	});

	test('passes axe accessibility check on dark theme', async ({ page }) => {
		await page.emulateMedia({ colorScheme: 'dark' });
		await page.goto('');
		await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
		const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze();
		const seriousOrCritical = results.violations.filter(
			(v) => v.impact === 'serious' || v.impact === 'critical',
		);
		expect(seriousOrCritical).toEqual([]);
	});

	test('renders custom 404 page on top-level and nested routes', async ({ page }) => {
		await page.goto('non-existent-page/');
		await expect(page.locator('h1')).toContainText('Looks like this file moved.');

		await page.goto('a/b/nested-missing/');
		await expect(page.locator('h1')).toContainText('Looks like this file moved.');
	});
});
