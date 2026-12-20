export const SITE_CONFIG = {
	name: 'Storage Watch',
	tagline: 'Know where your space goes.',
	title: 'Storage Watch — Free Disk Space Analyzer for Windows',
	description:
		'Find large folders, track storage growth and review duplicate files with Storage Watch, a free, open-source Windows disk space analyzer that works offline.',
	author: 'Mohan Prasath',
	license: 'MIT',
	repository: 'mohanprasath-dev/storage-watch',
	githubUrl: 'https://github.com/mohanprasath-dev/storage-watch',
	issuesUrl: 'https://github.com/mohanprasath-dev/storage-watch/issues',
	releasesUrl: 'https://github.com/mohanprasath-dev/storage-watch/releases',
	licenseUrl: 'https://github.com/mohanprasath-dev/storage-watch/blob/main/LICENSE',
	securityModelUrl:
		'https://github.com/mohanprasath-dev/storage-watch/blob/main/docs/security-model.md',
	userGuideUrl: 'https://github.com/mohanprasath-dev/storage-watch/blob/main/docs/user-guide.md',
	troubleshootingUrl:
		'https://github.com/mohanprasath-dev/storage-watch/blob/main/docs/troubleshooting.md',
	changelogUrl: 'https://github.com/mohanprasath-dev/storage-watch/blob/main/CHANGELOG.md',
	securityPolicyUrl: 'https://github.com/mohanprasath-dev/storage-watch/blob/main/SECURITY.md',
	defaultSiteUrl: 'https://mohanprasath-dev.github.io',
	defaultBase: '/storage-watch',
} as const;

export const NAV_LINKS = [
	{ label: 'Features', href: '#features' },
	{ label: 'How it works', href: '#how-it-works' },
	{ label: 'Demo', href: '#demo' },
	{ label: 'FAQ', href: '#faq' },
] as const;

export const FOOTER_COLUMNS = {
	product: [
		{ label: 'Features', href: '#features' },
		{ label: 'Interactive demo', href: '#demo' },
		{ label: 'Download', href: '#install' },
		{ label: 'Release notes', href: 'https://github.com/mohanprasath-dev/storage-watch/releases/tag/v3.0.0', external: true },
	],
	resources: [
		{ label: 'Getting started', href: 'getting-started/' },
		{ label: 'User guide', href: SITE_CONFIG.userGuideUrl, external: true },
		{ label: 'Troubleshooting', href: SITE_CONFIG.troubleshootingUrl, external: true },
		{ label: 'FAQ', href: '#faq' },
	],
	openSource: [
		{ label: 'GitHub', href: SITE_CONFIG.githubUrl, external: true },
		{ label: 'Report an issue', href: SITE_CONFIG.issuesUrl, external: true },
		{ label: 'Security', href: SITE_CONFIG.securityModelUrl, external: true },
		{ label: 'MIT License', href: SITE_CONFIG.licenseUrl, external: true },
	],
} as const;

/**
 * Resolves a site-relative asset or page path against Astro's configured base path.
 * Ensures all internal paths work seamlessly under GitHub Pages project subpaths.
 */
export function withBase(path: string, base: string = import.meta.env.BASE_URL ?? '/storage-watch/'): string {
	const normalizedBase = base.endsWith('/') ? base : `${base}/`;
	const trimmed = path.replace(/^\/+/, '');
	return trimmed ? `${normalizedBase}${trimmed}` : normalizedBase;
}

/**
 * Resolves an absolute canonical URL from a relative path.
 */
export function absoluteUrl(path: string, site?: URL | string, base?: string): string {
	const origin = (site ? String(site) : SITE_CONFIG.defaultSiteUrl).replace(/\/+$/, '');
	const rel = withBase(path, base);
	return `${origin}${rel}`;
}
