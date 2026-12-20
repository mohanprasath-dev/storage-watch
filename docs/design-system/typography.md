# Typography

Storage Watch pairs **Geist** (clean geometric sans-serif) with **Geist Mono** (precision monospace for paths, extensions, hashes, and byte columns), falling back gracefully to Windows' native **Segoe UI Variable** and **Cascadia Mono / Consolas**.

---

## 1. Bundled Fonts & Licensing

All font files are bundled locally under `assets/fonts/` for guaranteed offline consistency with zero network font requests:

| File | Family | Weight | Style |
| --- | --- | --- | --- |
| `assets/fonts/Geist-Regular.ttf` | Geist | `400` | Regular |
| `assets/fonts/Geist-Medium.ttf` | Geist | `500` | Medium |
| `assets/fonts/Geist-SemiBold.ttf` | Geist | `600` | SemiBold |
| `assets/fonts/Geist-Bold.ttf` | Geist | `700` | Bold |
| `assets/fonts/GeistMono-Regular.ttf` | Geist Mono | `400` | Regular |
| `assets/fonts/GeistMono-Medium.ttf` | Geist Mono | `500` | Medium |

### SIL Open Font License 1.1 (OFL)

- License text: [`assets/fonts/Geist-OFL-LICENSE.txt`](../../assets/fonts/Geist-OFL-LICENSE.txt)
- Copyright: `2026 The Geist Project Authors (https://github.com/vercel/geist-font)`
- **Compliance rules:**
  1. Ship `Geist-OFL-LICENSE.txt` alongside distributed releases.
  2. Do not sell the font files by themselves.
  3. Do not use the Reserved Font Name for modified derivative font binaries.
  4. Keep the bundled TTF files unmodified when embedding as WPF resources.

### Fallback Stacks

- **UI / Sans:** `Geist, "Segoe UI Variable Text", "Segoe UI Variable", "Segoe UI", sans-serif`
- **Display:** `Geist, "Segoe UI Variable Display", "Segoe UI Variable", "Segoe UI", sans-serif`
- **Monospace:** `Geist Mono, "Cascadia Mono", Consolas, monospace`

In WPF, reference embedded font resources using pack URIs, e.g.:
```xml
<FontFamily x:Key="FontSans">pack://application:,,,/assets/fonts/#Geist, Segoe UI Variable Text, Segoe UI</FontFamily>
<FontFamily x:Key="FontMono">pack://application:,,,/assets/fonts/#Geist Mono, Cascadia Mono, Consolas</FontFamily>
```

---

## 2. Type Scale

All sizes are defined in device-independent pixels (`DIPs` / `px` at 96 DPI).

| Token | Family | Size | Line Height | Weight | Tracking | Primary Use |
| --- | --- | --- | --- | --- | --- | --- |
| `display` | Display | `32 px` | `38 px` | `600` | `-0.03em` | Brand headers, hero titles |
| `kpiValue` | Display | `28 px` | `32 px` | `600` | `-0.025em` | Primary metric card figures (tabular) |
| `pageTitle` | Display | `24 px` | `30 px` | `600` | `-0.025em` | View headings (`Overview`, `Inspector`, `Cleanup`) |
| `sectionTitle` | Sans | `18 px` | `24 px` | `600` | `-0.015em` | Major panel and dialog headings |
| `cardTitle` | Sans | `14 px` | `20 px` | `600` | `-0.005em` | Card headers, modal subtitles |
| `body` | Sans | `14 px` | `20 px` | `400` | `0em` | Explanatory copy, empty states, warnings |
| `bodyStrong` | Sans | `14 px` | `20 px` | `500` | `0em` | Emphasized inline terms, button labels (Lg) |
| `ui` | Sans | `13 px` | `18 px` | `400` | `0em` | Table cells, inputs, menus, sidebar items |
| `uiStrong` | Sans | `13 px` | `18 px` | `500` | `0em` | Active nav items, buttons (Md), key metrics |
| `caption` | Sans | `12 px` | `16 px` | `400` | `+0.005em` | Secondary metadata, helper text, tooltips |
| `overline` | Mono | `11 px` | `14 px` | `500` | `+0.08em` | Uppercase section micro-labels (`VOLUME`, `POLICY`) |
| `mono` | Mono | `12 px` | `18 px` | `400` | `0em` | File paths, SHA-256 prefixes, commands, extensions |
| `monoStrong` | Mono | `12 px` | `18 px` | `500` | `0em` | Tabular bytes, growth deltas, badges |

**Hard floor:** Do not render interactive or informational text below `11 px`. Use `12 px` minimum for sustained reading and `13 px` minimum for primary UI controls.

---

## 3. Tabular Numerals & Numeric Alignment

Storage Watch displays dense columns of byte sizes, percentages, file counts, and deltas. **All numeric columns and KPI figures must use tabular (lining, equal-width) numerals** so digits align vertically during sorting, scanning, and live progress updates.

- **CSS / SVG:** `font-variant-numeric: tabular-nums;`
- **WPF XAML:** `Typography.NumeralAlignment="Tabular" Typography.NumeralStyle="Lining"`
- **Right-alignment:** Always right-align numeric table columns (`Logical`, `Allocated`, `Share %`, `Files`, `Delta`).
- **Units:** Use unambiguous binary units (`KiB`, `MiB`, `GiB`, `TiB`) in diagnostic tables and reports; keep unit formatting consistent within any single chart or card group. Keep a single non-breaking space between value and unit (`412.4 GiB`).

---

## 4. Windows DPI Scaling & Rendering

Storage Watch targets Windows 10/11 across `100%` (96 DPI), `125%` (120 DPI), `150%` (144 DPI), `175%` (168 DPI), and `200%` (192 DPI) display scales, including mixed-DPI multi-monitor setups.

- Declare `PerMonitorV2` DPI awareness in the application manifest.
- Always specify font sizes in WPF DIPs (never hardcoded bitmap sizes).
- Enable `TextOptions.TextFormattingMode="Ideal"` for headings (`>= 18 px`) and `Display` for dense `11–14 px` tables on `100%` DPI displays to maintain razor-sharp hinting; use `TextRenderingMode="ClearType"` on opaque surfaces.
- Never clip text vertically in fixed-height rows — bind `MinHeight` (e.g., `36 DIP` table rows, `34 DIP` buttons) rather than strict `Height` so Windows accessibility text scaling (`125%–200%`) expands gracefully without truncation.
