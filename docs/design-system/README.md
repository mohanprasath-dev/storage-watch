# Storage Watch — Brand & Design System (v3.0)

> **Tagline:** *Know where your space goes.*  
> **Aesthetic:** Swiss-minimalist precision, calm matte surfaces, honest data density, zero decorative noise.

This directory defines the official visual identity, machine-readable design tokens, typography, component specifications, accessibility requirements, and motion grammar for **Storage Watch v3.0**.

---

## 1. Brand Personality

| Trait | In Practice | Not This |
| --- | --- | --- |
| **Precise** | Exact logical vs. allocated byte accounting, tabular numerals, crisp hairline borders | Vague gauges or rounded-off estimates |
| **Calm** | Matte Porcelain and Carbon neutrals with muted pastel category surfaces | Neon dashboards or high-alert visual clutter |
| **Trustworthy** | Explicit skipped-path counts, safe Recycle Bin defaults, local-only copy | Dark patterns or alarmist "clean now" warnings |
| **Lightweight** | Fast vector rendering, bundled variable-style font weights, restrained motion | Heavy drop shadows, blurs, or distracting animations |

---

## 2. The Brand Symbol

The Storage Watch mark is a **2×2 rounded quadrant emblem** divided by a crisp cross-shaped negative space gap inside a `128 × 128` coordinate frame.

### Optical Geometry

Single source of truth: [`assets/brand/logo-geometry.json`](../../assets/brand/logo-geometry.json).

- **Outer mark bounds:** `x: 19..109`, `y: 19..109` (`90 × 90` logical units)
- **Padding:** `19` units per side (**14.84%** — generous breathing room inside square and squircle frames)
- **Cross gap:** `8` units (`1.0 px` crisp separation even at `16 × 16` icon size)
- **Quadrant footprint:** `41 × 41` units each
- **Outer corner radii (TL, BL, BR):** `35` units (full C¹-tangent quarter-circle arcs)
- **Inner cross corner radii:** `6` units
- **Top-right (TR) teardrop/leaf accent:** Top-right tip radius `5` units (sharp, pointing up-right), top-left and bottom-right radii `25` units, inner bottom-left radius `6` units. This directional sector evokes a chart segment, compass needle, and growth indicator.
- **Optical area balance:**
  - `TL`, `BL`, `BR`: **1,394.94 px²** each
  - `TR` (teardrop/leaf): **1,399.66 px²** (**0.34%** area delta — balanced across all four quadrants)

### Pastel Quadrant Arrangement

| Quadrant | Position | Token | Hex | Product Meaning |
| --- | --- | --- | --- | --- |
| `TL` | Top left | Powder Blue | `#D6E5F5` | Capacity |
| `TR` | Top right (teardrop/leaf) | Soft Sage | `#DFECD6` | Available space |
| `BL` | Bottom left | Butter Yellow | `#FFF1BC` | Used space |
| `BR` | Bottom right | Mist Lavender | `#E9DDF5` | Growth / delta |

---

## 3. Clear Space & Minimum Sizes

- **Minimum clear space:** Maintain at least `1/4` of the mark's width (`≈ 1` quadrant width) of unobstructed space around all four sides of the symbol or wordmark.
- **Standalone symbol minimum size:** `16 × 16 px` (use `tray-light.svg`/`tray-dark.svg` or `.ico` files below `24 px`).
- **Wordmark minimum width:** `120 px` (`height ≈ 23 px`).
- **App icon badge corner radius:** `rx = 28` inside a `128 × 128` canvas (`21.875%` of edge length).

---

## 4. Brand Asset Inventory (`assets/brand/`)

> **Naming convention:** Every `-dark` asset is designed **for placement on dark surfaces** (light `#F5F5F3` foreground). Every `-light` asset is designed **for placement on light surfaces** (dark `#191A1D` foreground).

| File | Format / Size | Usage |
| --- | --- | --- |
| `logo.svg` | SVG (`128 × 128`, transparent) | Primary Carbon `#191A1D` symbol for light backgrounds |
| `logo-dark.svg` | SVG (`128 × 128`, transparent) | White monochrome `#F5F5F3` symbol for dark backgrounds |
| `logo-light.svg` | SVG (`128 × 128`, `rx=28`) | Carbon symbol on Porcelain `#F8F8F6` rounded square |
| `logo-pastel.svg` | SVG (`128 × 128`, transparent) | Four-color pastel symbol for editorial or dark placements |
| `logo-pastel-carbon.svg` | SVG (`128 × 128`, `rx=28`) | Four-color pastel symbol on Carbon `#191A1D` rounded square |
| `app-icon.svg` | SVG (`128 × 128`, `rx=28`) | Master app icon: Carbon mark on Porcelain with `#D7DAD6` hairline border |
| `wordmark.svg` | SVG (`336 × 64`, transparent) | Horizontal lockup (`Storage Watch`) for light backgrounds |
| `wordmark-dark.svg` | SVG (`336 × 64`, transparent) | Horizontal lockup (`Storage Watch`) for dark backgrounds |
| `tray-light.svg` | SVG (`24 × 24`, transparent) | Compact high-contrast Carbon mark for light Windows taskbar |
| `tray-dark.svg` | SVG (`24 × 24`, transparent) | Compact high-contrast `#F5F5F3` mark for dark Windows taskbar |
| `StorageWatch.ico` | ICO (9 PNG frames: `16..256 px`) | Windows executable, shortcut, taskbar, and Alt-Tab icon |
| `tray-dark.ico` | ICO (5 PNG frames: `16..48 px`) | System tray icon for Windows dark taskbar |
| `tray-light.ico` | ICO (5 PNG frames: `16..48 px`) | System tray icon for Windows light taskbar |
| `logo-geometry.json` | JSON (`0..128` + `0..24`) | Exact vector path `d` strings for WPF `Geometry.Parse()` |
| `social-preview.svg` | SVG (`1280 × 640`) | Editable GitHub repository social preview master |
| `social-preview.png` | PNG (`1280 × 640`) | Rasterized social preview rendered with bundled Geist fonts |

---

## 5. Usage Rules

### Do
- Use `logo-geometry.json` paths directly when rendering the symbol in WPF XAML or C#.
- Pair the four-color pastel symbol with Carbon (`#191A1D`) or dark neutral backgrounds for maximum contrast.
- Keep all wordmark text in **Geist SemiBold** (falling back to **Segoe UI Variable** when rendering natively without embedded fonts).
- Swap `tray-dark.ico` and `tray-light.ico` dynamically based on the Windows taskbar theme registry setting (`SystemUsesLightTheme`).

### Don't
- Do **not** rotate, mirror, or flip the mark — the sharp teardrop tip must always point **up-right (northeast)**.
- Do **not** alter the cross gap width, quadrant radii, or individual pastel quadrant positions.
- Do **not** add drop shadows, outer glows, gradients, or outlines around the standalone symbol.
- Do **not** place the white monochrome `logo-dark.svg` or bare pastel `logo-pastel.svg` directly on pure white `#FFFFFF` backgrounds.
- Do **not** recolor the wordmark text independently of its paired symbol.

---

## 6. Documentation Map

- [`tokens.json`](tokens.json) — Machine-readable color, type, spacing, radius, shadow, motion, icon, and layout tokens
- [`colors.md`](colors.md) — Surface hierarchy, 70/20/10 rule, Carbon & Porcelain tables, and WCAG 2.1 contrast ratios
- [`typography.md`](typography.md) — Geist + Geist Mono bundling, SIL OFL 1.1 compliance, type scale, tabular numerals, DPI scaling
- [`components.md`](components.md) — Component anatomy, interactive states, and Lucide icon guidelines
- [`accessibility.md`](accessibility.md) — WCAG AA targets, keyboard navigation, UI Automation, High Contrast, reduced motion
- [`motion.md`](motion.md) — Duration tokens, easing curves, reduced-motion handling, and anti-patterns
