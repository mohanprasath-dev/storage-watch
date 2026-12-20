import fs from 'node:fs/promises';
import path from 'node:path';
import sharp from 'sharp';

const root = path.resolve(import.meta.dirname, '..');
const pub = path.join(root, 'public');
const iconsDir = path.join(pub, 'icons');
const ogDir = path.join(pub, 'og');

await fs.mkdir(iconsDir, { recursive: true });
await fs.mkdir(ogDir, { recursive: true });

// Exact approved four-quadrant logo geometry from assets/brand/logo-geometry.json
const markPaths = `
	<path d="M54,19A6,6 0 0 1 60,25V54A6,6 0 0 1 54,60H25A6,6 0 0 1 19,54A35,35 0 0 1 54,19Z" fill="#D6E5F5"/>
	<path d="M73,19H104A5,5 0 0 1 109,24V55A5,5 0 0 1 104,60H93A25,25 0 0 1 68,35V24A5,5 0 0 1 73,19Z" fill="#DFECD6"/>
	<path d="M25,68H54A6,6 0 0 1 60,74V103A6,6 0 0 1 54,109A35,35 0 0 1 19,74A6,6 0 0 1 25,68Z" fill="#FFF1BC"/>
	<path d="M74,68H103A6,6 0 0 1 109,74A35,35 0 0 1 74,109A6,6 0 0 1 68,103V74A6,6 0 0 1 74,68Z" fill="#E9DDF5"/>
`;

const squareIconSvg = Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128" width="512" height="512">
	<rect x="0" y="0" width="128" height="128" rx="28" ry="28" fill="#191A1D"/>
	${markPaths}
</svg>`);

const maskableIconSvg = Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128" width="512" height="512">
	<rect x="0" y="0" width="128" height="128" fill="#191A1D"/>
	<g transform="translate(18,18) scale(0.72)">
		${markPaths}
	</g>
</svg>`);

// Generate favicon & app icons
const targets = [
	{ name: 'favicon-16x16.png', size: 16, src: squareIconSvg },
	{ name: 'favicon-32x32.png', size: 32, src: squareIconSvg },
	{ name: 'favicon-48x48.png', size: 48, src: squareIconSvg },
	{ name: 'apple-touch-icon.png', size: 180, src: squareIconSvg },
	{ name: 'icon-192.png', size: 192, src: squareIconSvg },
	{ name: 'icon-512.png', size: 512, src: squareIconSvg },
	{ name: 'icon-512-maskable.png', size: 512, src: maskableIconSvg },
];

for (const t of targets) {
	await sharp(t.src).resize(t.size, t.size).png().toFile(path.join(iconsDir, t.name));
}

// Copy official multi-res ICO to public/favicon.ico
const icoSource = path.join(root, '..', 'assets', 'brand', 'StorageWatch.ico');
await fs.copyFile(icoSource, path.join(pub, 'favicon.ico'));

// Generate crisp 1200x630 Open Graph preview image
const ogSvg = Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630">
	<defs>
		<radialGradient id="g1" cx="15%" cy="20%" r="55%">
			<stop offset="0%" stop-color="#D6E5F5" stop-opacity="0.95"/>
			<stop offset="100%" stop-color="#D6E5F5" stop-opacity="0"/>
		</radialGradient>
		<radialGradient id="g2" cx="86%" cy="22%" r="50%">
			<stop offset="0%" stop-color="#DFECD6" stop-opacity="0.92"/>
			<stop offset="100%" stop-color="#DFECD6" stop-opacity="0"/>
		</radialGradient>
		<radialGradient id="g3" cx="80%" cy="85%" r="52%">
			<stop offset="0%" stop-color="#E9DDF5" stop-opacity="0.88"/>
			<stop offset="100%" stop-color="#E9DDF5" stop-opacity="0"/>
		</radialGradient>
		<radialGradient id="g4" cx="20%" cy="82%" r="48%">
			<stop offset="0%" stop-color="#FFF1BC" stop-opacity="0.85"/>
			<stop offset="100%" stop-color="#FFF1BC" stop-opacity="0"/>
		</radialGradient>
	</defs>
	<rect width="1200" height="630" fill="#F8F8F6"/>
	<rect width="1200" height="630" fill="url(#g1)"/>
	<rect width="1200" height="630" fill="url(#g2)"/>
	<rect width="1200" height="630" fill="url(#g3)"/>
	<rect width="1200" height="630" fill="url(#g4)"/>

	<!-- Left brand block -->
	<g transform="translate(88, 108)">
		<rect x="0" y="0" width="76" height="76" rx="18" fill="#191A1D"/>
		<g transform="translate(8,8) scale(0.47)">
			${markPaths}
		</g>
		<text x="96" y="48" font-family="Segoe UI, Arial, sans-serif" font-size="30" font-weight="600" fill="#191A1D">Storage Watch</text>
		<text x="0" y="182" font-family="Segoe UI, Arial, sans-serif" font-size="68" font-weight="600" letter-spacing="-2.5" fill="#191A1D">Know where your</text>
		<text x="0" y="256" font-family="Segoe UI, Arial, sans-serif" font-size="68" font-weight="600" letter-spacing="-2.5" fill="#191A1D">space goes.</text>
		<text x="0" y="324" font-family="Segoe UI, Arial, sans-serif" font-size="25" fill="#55585E">Free, open-source, offline-first disk space</text>
		<text x="0" y="358" font-family="Segoe UI, Arial, sans-serif" font-size="25" fill="#55585E">analyzer for Windows 10 &amp; 11.</text>
		<rect x="0" y="400" width="290" height="44" rx="22" fill="#191A1D"/>
		<text x="26" y="429" font-family="Consolas, monospace" font-size="18" fill="#F8F8F6">v3.0.0 · MIT · Offline</text>
	</g>

	<!-- Right dashboard preview card -->
	<g transform="translate(740, 128)">
		<rect x="0" y="0" width="380" height="374" rx="22" fill="#FFFFFF" stroke="#E2E4E0" stroke-width="2"/>
		<rect x="24" y="28" width="160" height="92" rx="14" fill="#D6E5F5"/>
		<text x="40" y="58" font-family="Consolas, monospace" font-size="12" fill="#1E334A">CAPACITY</text>
		<text x="40" y="96" font-family="Consolas, monospace" font-size="28" font-weight="700" fill="#191A1D">1,000 GiB</text>

		<rect x="196" y="28" width="160" height="92" rx="14" fill="#DFECD6"/>
		<text x="212" y="58" font-family="Consolas, monospace" font-size="12" fill="#253D29">AVAILABLE</text>
		<text x="212" y="96" font-family="Consolas, monospace" font-size="28" font-weight="700" fill="#191A1D">412 GiB</text>

		<rect x="24" y="136" width="160" height="92" rx="14" fill="#FFF1BC"/>
		<text x="40" y="166" font-family="Consolas, monospace" font-size="12" fill="#47390C">USED</text>
		<text x="40" y="204" font-family="Consolas, monospace" font-size="28" font-weight="700" fill="#191A1D">588 GiB</text>

		<rect x="196" y="136" width="160" height="92" rx="14" fill="#E9DDF5"/>
		<text x="212" y="166" font-family="Consolas, monospace" font-size="12" fill="#3A2A4F">7D GROWTH</text>
		<text x="212" y="204" font-family="Consolas, monospace" font-size="28" font-weight="700" fill="#191A1D">+14.6 GiB</text>

		<rect x="24" y="248" width="332" height="98" rx="14" fill="#F8F8F6" stroke="#E2E4E0" stroke-width="1"/>
		<path d="M 46 322 L 100 314 L 154 300 L 208 292 L 262 278 L 316 266 L 336 262" fill="none" stroke="#553C78" stroke-width="3.5" stroke-linecap="round"/>
		<circle cx="336" cy="262" r="5" fill="#191A1D"/>
	</g>
</svg>`);

await sharp(ogSvg).png({ quality: 92 }).toFile(path.join(ogDir, 'og-image.png'));
console.log('Generated favicons, app icons, favicon.ico, and og/og-image.png');
