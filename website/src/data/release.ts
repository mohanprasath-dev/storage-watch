export interface ReleaseAssetInfo {
	fileName: string;
	sizeBytes: number;
	sizeLabel: string;
	sha256: string;
	downloadUrl: string;
}

export interface ReleaseMetadata {
	version: string;
	tagName: string;
	releaseDate: string;
	releasePageUrl: string;
	checksumsUrl: string;
	platform: string;
	architecture: string;
	runtime: string;
	signingStatus: 'unsigned' | 'signed';
	packageType: string;
	zip: ReleaseAssetInfo;
	executable: {
		fileName: string;
		sizeBytes: number;
		sha256: string;
	};
	packageContents: readonly string[];
	requirements: readonly string[];
}

/**
 * Single source of truth for the current verified stable release.
 * Synced from GitHub release v3.0.0 metadata (last-known-good fallback).
 */
export const CURRENT_RELEASE: ReleaseMetadata = {
	version: '3.0.0',
	tagName: 'v3.0.0',
	releaseDate: '2026-12-21',
	releasePageUrl: 'https://github.com/mohanprasath-dev/storage-watch/releases/tag/v3.0.0',
	checksumsUrl:
		'https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.0.0/SHA256SUMS.txt',
	platform: 'Windows 10 or 11',
	architecture: '64-bit (x64)',
	runtime: '.NET Framework 4.8 (inbox runtime)',
	signingStatus: 'unsigned',
	packageType: 'Portable ZIP',
	zip: {
		fileName: 'StorageWatch-3.0.0-win-x64-portable.zip',
		sizeBytes: 696557,
		sizeLabel: '680 KiB',
		sha256: '7ab2f0b4d9407e15baf28d4ab2a7f1e03674399562def17b203824bb9e3812fc',
		downloadUrl:
			'https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.0.0/StorageWatch-3.0.0-win-x64-portable.zip',
	},
	executable: {
		fileName: 'StorageWatch.exe',
		sizeBytes: 762880,
		sha256: '0cc9ec7b517b34b701d6f145fb7802fb2dd26037c8ec0b96df9555c980d7fba1',
	},
	packageContents: [
		'StorageWatch.exe',
		'brand/',
		'fonts/',
		'schedule.ps1',
		'user-guide.md',
	],
	requirements: [
		'Windows 10 or 11 (64-bit)',
		'.NET Framework 4.8 (built into Windows)',
		'Portable ZIP — no installer required',
		'No administrator permissions required',
	],
};

export const SHA256_VERIFY_COMMAND = `Get-FileHash .\\${CURRENT_RELEASE.zip.fileName} -Algorithm SHA256`;

export function isValidSha256(hash: string): boolean {
	return /^[a-f0-9]{64}$/i.test(hash.trim());
}

export function isValidReleaseDownloadUrl(url: string): boolean {
	try {
		const parsed = new URL(url);
		return (
			parsed.protocol === 'https:' &&
			parsed.hostname === 'github.com' &&
			parsed.pathname.startsWith('/mohanprasath-dev/storage-watch/releases/download/')
		);
	} catch {
		return false;
	}
}
