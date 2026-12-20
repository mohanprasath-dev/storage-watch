# Storage Watch — Official Website

Static, privacy-first official website for **Storage Watch** (`v3.0.0`), built with Astro, TypeScript (strict), React islands, Tailwind CSS v4, and GSAP.

- **Production base URL:** `https://mohanprasath-dev.github.io/storage-watch/`
- **Desktop repository:** `mohanprasath-dev/storage-watch`
- **Zero tracking:** No third-party analytics, ads, external fonts, or backend services.

## Local Development

```bash
cd website
pnpm install
pnpm dev
```

## Available Commands

| Command | Description |
| --- | --- |
| `pnpm dev` | Start local Astro dev server |
| `pnpm build` | Build static production bundle into `dist/` |
| `pnpm preview` | Preview the production build locally |
| `pnpm check` | Run Astro & TypeScript strict type checking |
| `pnpm test` | Run Vitest unit tests |
| `pnpm test:e2e` | Run Playwright E2E and Axe accessibility checks |
| `pnpm generate:assets` | Regenerate favicons, app icons, and `public/og/og-image.png` |

## Architecture

- `src/config/site.ts` — Centralized URLs, navigation, footer columns, and base-path helpers (`withBase`, `absoluteUrl`).
- `src/data/release.ts` — Verified stable release metadata (`v3.0.0` download URL, size, SHA-256 checksums, requirements).
- `src/data/simulator-data.ts` — Mathematically reconciled synthetic dataset used across the interactive simulator and feature demos.
- `src/styles/` — Design tokens (`tokens.css`), Porcelain Light & Carbon Dark themes (`themes.css`), motion system (`motion.css`), and Tailwind entry (`globals.css`).
- `src/components/brand/` — Official four-quadrant logo geometry matching `assets/brand/logo-geometry.json`.
- `src/components/backgrounds/BackgroundSystem.astro` — 6-layer animated treemap-inspired background with reduced-motion and tab-visibility pausing.
- `src/components/demo/StorageWatchSimulator.tsx` — Client-only interactive Storage Watch simulator (no filesystem access).

## Theme System

Supports **System**, **Light** (Porcelain `#F8F8F6`), and **Dark** (Carbon `#191A1D`) themes with a pre-paint inline script to prevent theme flashes. Preference is stored locally under `sw-theme-pref`.

## Release Updates

Update `src/data/release.ts` whenever a new stable Windows release is published, verify checksums against `SHA256SUMS.txt`, and run `pnpm test`.

## Deployment

Deployment is configured for GitHub Pages in `.github/workflows/website-deploy.yml` and is triggered manually (`workflow_dispatch`) so feature branches and pull requests never publish production unintentionally.
