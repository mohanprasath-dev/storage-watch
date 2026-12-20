import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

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

	test('runs simulator tabs, simulated cleanup confirmation, and reset', async ({ page }) => {
		await page.goto('');
		const demo = page.locator('#demo');
		await demo.scrollIntoViewIfNeeded();
		await expect(demo.getByText('1,000 GiB')).toBeVisible();

		await demo.locator('aside').getByRole('tab', { name: /Review cleanup/i }).click();
		await expect(demo.getByRole('heading', { name: 'Review cleanup candidates' })).toBeVisible();
		await demo.getByRole('button', { name: 'Review…' }).first().click();
		const dialog = page.getByRole('dialog');
		await expect(dialog).toBeVisible();
		await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused();

		await dialog.getByRole('button', { name: 'Simulate cleanup' }).click();
		await expect(demo.getByText(/Simulation complete\. No files were moved or deleted\./i)).toBeVisible();
		await expect(demo.getByText(/In simulated Bin/i).first()).toBeVisible();

		await demo.getByRole('button', { name: 'Reset demo' }).click();
		await expect(demo.getByRole('heading', { name: 'Overview' })).toBeVisible();
	});

	test('has no horizontal overflow on mobile 390px', async ({ page }) => {
		await page.setViewportSize({ width: 390, height: 844 });
		await page.goto('');
		const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
		expect(overflow).toBeLessThanOrEqual(1);
	});

	test('passes axe accessibility check on light theme', async ({ page }) => {
		await page.goto('');
		const results = await new AxeBuilder({ page })
			.withTags(['wcag2a', 'wcag2aa'])
			.analyze();
		const seriousOrCritical = results.violations.filter(
			(v) => v.impact === 'serious' || v.impact === 'critical',
		);
		expect(seriousOrCritical).toEqual([]);
	});

	test('renders custom 404 page', async ({ page }) => {
		await page.goto('non-existent-page/');
		await expect(page.locator('h1')).toContainText('Looks like this file moved.');
	});
});
