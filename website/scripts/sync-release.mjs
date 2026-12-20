/**
 * Build-time GitHub latest stable release synchronizer.
 * Fetches official GitHub Releases API (excluding drafts/prereleases), validates
 * repository identity, asset naming, HTTPS URL, and SHA-256 format.
 * Falls back cleanly to the checked-in src/data/release.ts when offline or rate-limited.
 */
import fs from 'node:fs/promises';
import path from 'node:path';

const REPO = 'mohanprasath-dev/storage-watch';
const API_URL = `https://api.github.com/repos/${REPO}/releases/latest`;
const SHA256_RE = /^[a-f0-9]{64}$/i;
const ZIP_RE = /^StorageWatch-(\d+\.\d+\.\d+)-win-x64-portable\.zip$/;

const outPath = path.resolve(import.meta.dirname, '..', 'src', 'data', 'release-synced.json');

function formatKiB(bytes) {
	if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KiB`;
	return `${(bytes / (1024 * 1024)).toFixed(1)} MiB`;
}

try {
	const controller = new AbortController();
	const timer = setTimeout(() => controller.abort(), 5000);
	const res = await fetch(API_URL, {
		signal: controller.signal,
		headers: {
			Accept: 'application/vnd.github+json',
			'User-Agent': 'storage-watch-website-build',
		},
	});
	clearTimeout(timer);

	if (!res.ok) {
		throw new Error(`GitHub API returned HTTP ${res.status}`);
	}

	const release = await res.json();
	if (release.draft || release.prerelease) {
		throw new Error('Latest release is a draft or prerelease');
	}

	const zipAsset = (release.assets ?? []).find((a) => ZIP_RE.test(a.name));
	if (!zipAsset) {
		throw new Error('No matching Windows x64 portable ZIP asset found');
	}

	const versionMatch = zipAsset.name.match(ZIP_RE);
	const version = versionMatch?.[1] ?? release.tag_name?.replace(/^v/, '');
	const url = zipAsset.browser_download_url;
	if (
		typeof url !== 'string' ||
		!url.startsWith(`https://github.com/${REPO}/releases/download/`)
	) {
		throw new Error(`Unexpected download URL: ${url}`);
	}

	const rawDigest = typeof zipAsset.digest === 'string' ? zipAsset.digest.replace(/^sha256:/i, '') : '';
	if (rawDigest && !SHA256_RE.test(rawDigest)) {
		throw new Error(`Invalid SHA-256 digest format: ${rawDigest}`);
	}

	const payload = {
		source: 'github-api',
		syncedAt: new Date().toISOString(),
		version,
		tagName: release.tag_name,
		releaseDate: (release.published_at ?? '').slice(0, 10),
		releasePageUrl: release.html_url,
		zip: {
			fileName: zipAsset.name,
			sizeBytes: zipAsset.size,
			sizeLabel: formatKiB(zipAsset.size),
			downloadUrl: url,
			...(rawDigest ? { sha256: rawDigest.toLowerCase() } : {}),
		},
	};

	await fs.writeFile(outPath, `${JSON.stringify(payload, null, '\t')}\n`, 'utf8');
	console.log(`[sync-release] Synced ${payload.tagName} (${payload.zip.fileName})`);
} catch (err) {
	console.warn(`[sync-release] Using checked-in fallback metadata (${err.message})`);
}
