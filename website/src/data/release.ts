import syncedData from './release-synced.json';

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

const REPO_DOWNLOAD_PREFIX =
	'https://github.com/mohanprasath-dev/storage-watch/releases/download/';

/**
 * Checked-in last-known-good fallback metadata for v3.0.0.
 */
export const FALLBACK_RELEASE: ReleaseMetadata = {
	version: '3.0.0',
	tagName: 'v3.0.0',
	releaseDate: '2026-12-21',
	releasePageUrl: 'https://github.com/mohanprasath-dev/storage-watch/releases/tag/v3.0.0',
	checksumsUrl: `${REPO_DOWNLOAD_PREFIX}v3.0.0/SHA256SUMS.txt`,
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
		downloadUrl: `${REPO_DOWNLOAD_PREFIX}v3.0.0/StorageWatch-3.0.0-win-x64-portable.zip`,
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

/**
 * Atomically validates synced release metadata.
 * Rejects the entire candidate if any required field (including zip SHA-256)
 * is missing, malformed, or inconsistent, returning the complete fallback record.
 */
export function resolveReleaseMetadata(
	raw: unknown,
	fallback: ReleaseMetadata = FALLBACK_RELEASE,
): ReleaseMetadata {
	if (!raw || typeof raw !== 'object') return fallback;
	const candidate = raw as {
		version?: unknown;
		tagName?: unknown;
		releaseDate?: unknown;
		releasePageUrl?: unknown;
		checksumsUrl?: unknown;
		zip?: {
			fileName?: unknown;
			sizeBytes?: unknown;
			sizeLabel?: unknown;
			downloadUrl?: unknown;
			sha256?: unknown;
		};
	};

	const zip = candidate.zip;
	if (
		typeof candidate.version !== 'string' ||
		!/^\d+\.\d+\.\d+$/.test(candidate.version) ||
		typeof candidate.tagName !== 'string' ||
		candidate.tagName !== `v${candidate.version}` ||
		typeof candidate.releaseDate !== 'string' ||
		!/^\d{4}-\d{2}-\d{2}$/.test(candidate.releaseDate) ||
		typeof candidate.releasePageUrl !== 'string' ||
		!candidate.releasePageUrl.startsWith(
			`https://github.com/mohanprasath-dev/storage-watch/releases/tag/${candidate.tagName}`,
		) ||
		!zip ||
		typeof zip.fileName !== 'string' ||
		zip.fileName !== `StorageWatch-${candidate.version}-win-x64-portable.zip` ||
		typeof zip.sizeBytes !== 'number' ||
		!Number.isFinite(zip.sizeBytes) ||
		zip.sizeBytes <= 0 ||
		typeof zip.sizeLabel !== 'string' ||
		!zip.sizeLabel.trim() ||
		typeof zip.downloadUrl !== 'string' ||
		!isValidReleaseDownloadUrl(zip.downloadUrl) ||
		!zip.downloadUrl.endsWith(`/${candidate.tagName}/${zip.fileName}`) ||
		typeof zip.sha256 !== 'string' ||
		!isValidSha256(zip.sha256)
	) {
		return fallback;
	}

	const checksumsUrl =
		typeof candidate.checksumsUrl === 'string' &&
		isValidReleaseDownloadUrl(candidate.checksumsUrl) &&
		candidate.checksumsUrl.endsWith(`/${candidate.tagName}/SHA256SUMS.txt`)
			? candidate.checksumsUrl
			: `${REPO_DOWNLOAD_PREFIX}${candidate.tagName}/SHA256SUMS.txt`;

	return {
		...fallback,
		version: candidate.version,
		tagName: candidate.tagName,
		releaseDate: candidate.releaseDate,
		releasePageUrl: candidate.releasePageUrl,
		checksumsUrl,
		zip: {
			fileName: zip.fileName,
			sizeBytes: zip.sizeBytes,
			sizeLabel: zip.sizeLabel,
			downloadUrl: zip.downloadUrl,
			sha256: zip.sha256.toLowerCase(),
		},
		// Executable metadata stays scoped to fallback only when the version matches
		executable:
			candidate.version === fallback.version
				? fallback.executable
				: {
						fileName: 'StorageWatch.exe',
						sizeBytes: 0,
						sha256: '',
					},
	};
}

/**
 * Single source of truth for the current verified stable release.
 * Consumes validated release-synced.json generated by scripts/sync-release.mjs,
 * falling back atomically to the checked-in v3.0.0 release metadata.
 */
export const CURRENT_RELEASE: ReleaseMetadata = resolveReleaseMetadata(syncedData, FALLBACK_RELEASE);

export const SHA256_VERIFY_COMMAND = `Get-FileHash .\\${CURRENT_RELEASE.zip.fileName} -Algorithm SHA256`;
