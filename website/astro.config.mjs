// @ts-check
import { defineConfig } from 'astro/config';
import react from '@astrojs/react';
import sitemap from '@astrojs/sitemap';
import tailwindcss from '@tailwindcss/vite';

const onVercel = process.env.VERCEL === '1';
const siteUrl = process.env.SITE_URL || (onVercel ? 'https://storagewatch.taskdrift.in' : 'https://mohanprasath-dev.github.io');
const basePath = process.env.SITE_BASE ?? (onVercel ? '/' : '/storage-watch');

export default defineConfig({
	site: siteUrl,
	base: basePath,
	output: 'static',
	trailingSlash: 'ignore',
	integrations: [
		react(),
		sitemap(),
	],
	vite: {
		plugins: [tailwindcss()],
		build: {
			target: 'es2022',
		},
	},
	build: {
		inlineStylesheets: 'auto',
	},
});
