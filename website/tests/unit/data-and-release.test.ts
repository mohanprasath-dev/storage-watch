import { describe, expect, it } from 'vitest';
import {
	CURRENT_RELEASE,
	FALLBACK_RELEASE,
	isValidReleaseDownloadUrl,
	isValidSha256,
	resolveReleaseMetadata,
} from '@/data/release';
import {
	DUPLICATE_GROUPS,
	STORAGE_DEPLETION_TIMELINE,
	calculateDuplicateSavingsMiB,
	createInitialDrives,
	flattenEligibleCleanupFolders,
	reconcileTotals,
} from '@/data/simulator-data';
import { formatBytes, formatGiB, formatPercent } from '@/lib/format';
import { absoluteUrl, withBase } from '@/config/site';

describe('release metadata', () => {
	it('has a valid v3.0.0 download URL and SHA-256 checksum', () => {
		expect(CURRENT_RELEASE.version).toBe('3.0.0');
		expect(CURRENT_RELEASE.tagName).toBe('v3.0.0');
		expect(isValidReleaseDownloadUrl(CURRENT_RELEASE.zip.downloadUrl)).toBe(true);
		expect(isValidSha256(CURRENT_RELEASE.zip.sha256)).toBe(true);
		expect(isValidSha256(CURRENT_RELEASE.executable.sha256)).toBe(true);
	});

	it('rejects untrusted or non-HTTPS download URLs', () => {
		expect(isValidReleaseDownloadUrl('http://github.com/mohanprasath-dev/storage-watch/releases/download/v3.0.0/app.zip')).toBe(false);
		expect(isValidReleaseDownloadUrl('https://example.com/app.zip')).toBe(false);
	});

	it('atomically rejects a future release missing a SHA-256 digest', () => {
		const futureMissingDigest = {
			version: '3.1.0',
			tagName: 'v3.1.0',
			releaseDate: '2027-01-15',
			releasePageUrl: 'https://github.com/mohanprasath-dev/storage-watch/releases/tag/v3.1.0',
			zip: {
				fileName: 'StorageWatch-3.1.0-win-x64-portable.zip',
				sizeBytes: 710000,
				sizeLabel: '693 KiB',
				downloadUrl:
					'https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.1.0/StorageWatch-3.1.0-win-x64-portable.zip',
			},
		};
		const resolved = resolveReleaseMetadata(futureMissingDigest, FALLBACK_RELEASE);
		expect(resolved).toEqual(FALLBACK_RELEASE);
	});

	it('accepts a complete future release and synchronizes checksumsUrl', () => {
		const validDigest = 'a'.repeat(64);
		const futureComplete = {
			version: '3.1.0',
			tagName: 'v3.1.0',
			releaseDate: '2027-01-15',
			releasePageUrl: 'https://github.com/mohanprasath-dev/storage-watch/releases/tag/v3.1.0',
			zip: {
				fileName: 'StorageWatch-3.1.0-win-x64-portable.zip',
				sizeBytes: 710000,
				sizeLabel: '693 KiB',
				downloadUrl:
					'https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.1.0/StorageWatch-3.1.0-win-x64-portable.zip',
				sha256: validDigest,
			},
		};
		const resolved = resolveReleaseMetadata(futureComplete, FALLBACK_RELEASE);
		expect(resolved.version).toBe('3.1.0');
		expect(resolved.tagName).toBe('v3.1.0');
		expect(resolved.zip.sha256).toBe(validDigest);
		expect(resolved.checksumsUrl).toBe(
			'https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.1.0/SHA256SUMS.txt',
		);
		// Must not carry over old v3.0.0 executable hash
		expect(resolved.executable.sha256).toBe('');
	});
});

describe('site URL helpers', () => {
	it('joins base paths cleanly for GitHub Pages subpath hosting', () => {
		expect(withBase('favicon.svg', '/storage-watch')).toBe('/storage-watch/favicon.svg');
		expect(withBase('/icons/icon-192.png', '/storage-watch/')).toBe('/storage-watch/icons/icon-192.png');
		expect(absoluteUrl('og/og-image.png', 'https://mohanprasath-dev.github.io', '/storage-watch')).toBe(
			'https://mohanprasath-dev.github.io/storage-watch/og/og-image.png',
		);
	});
});

describe('simulator data reconciliation', () => {
	it('reconciles total, used, available, and weekly growth accurately', () => {
		const drives = createInitialDrives();
		const totals = reconcileTotals(drives);
		expect(totals.capacityGiB).toBe(1000);
		expect(totals.usedGiB).toBe(588);
		expect(totals.availableGiB).toBe(412);
		expect(totals.usedGiB + totals.availableGiB).toBe(totals.capacityGiB);
		expect(totals.weeklyGrowthGiB).toBe(14.6);

		// Drive-level child sums match parent totals
		for (const drive of drives) {
			expect(drive.usedGiB + drive.availableGiB).toBe(drive.capacityGiB);
			const topLevelSum = (drive.root.children ?? []).reduce((s, c) => s + c.sizeGiB, 0);
			expect(topLevelSum).toBeCloseTo(drive.root.sizeGiB, 1);
		}
	});

	it('includes eligible regenerable folders for simulated cleanup', () => {
		const eligible = flattenEligibleCleanupFolders(createInitialDrives());
		expect(eligible.length).toBeGreaterThanOrEqual(3);
		expect(eligible.some((f) => f.path === 'D:\\Projects\\sample-app\\node_modules')).toBe(true);
	});

	it('calculates duplicate savings without counting the kept copy', () => {
		// Group 1: (2-1)*418 = 418; Group 2: (3-1)*196 = 392; Total = 810 MiB
		expect(calculateDuplicateSavingsMiB(DUPLICATE_GROUPS)).toBe(810);
	});

	it('keeps storage depletion timeline deltas mathematically consistent', () => {
		for (let i = 1; i < STORAGE_DEPLETION_TIMELINE.length; i++) {
			const prev = STORAGE_DEPLETION_TIMELINE[i - 1];
			const curr = STORAGE_DEPLETION_TIMELINE[i];
			expect(prev.freeGiB + curr.changeGiB).toBe(curr.freeGiB);
		}
	});
});

describe('formatters', () => {
	it('formats GiB, bytes, and percentages reliably', () => {
		expect(formatGiB(1000)).toBe('1,000 GiB');
		expect(formatGiB(14.6)).toBe('14.6 GiB');
		expect(formatBytes(696557)).toBe('680 KiB');
		expect(formatPercent(350, 500)).toBe(70);
		expect(formatPercent(0, 0)).toBe(0);
	});
});
