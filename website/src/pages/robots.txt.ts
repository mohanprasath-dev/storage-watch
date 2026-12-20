import type { APIRoute } from 'astro';
import { absoluteUrl } from '@/config/site';

export const GET: APIRoute = ({ site }) => {
	const sitemap = absoluteUrl('sitemap-index.xml', site);
	return new Response(`User-agent: *\nAllow: /\n\nSitemap: ${sitemap}\n`);
};
