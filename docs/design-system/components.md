# Components & Icon Guidelines

Storage Watch components prioritize **quiet geometry, crisp alignment, and clear interactive state transitions**. Every component shares the `4 px` spacing grid and `tokens.json` definitions across Porcelain Light and Carbon Dark themes.

---

## 1. Layout Shell

| Region | Token | Value | Notes |
| --- | --- | --- | --- |
| Default window | `windowDefaultWidth × Height` | `1240 × 780` | Minimum `960 × 640` |
| Sidebar (expanded) | `sidebarWidth` | `236 px` | Collapsible rail on narrow screens |
| Sidebar (collapsed) | `sidebarCollapsedWidth` | `64 px` | Icon-only with tooltips |
| Top bar | `topBarHeight` | `52 px` | View title, drive switcher, primary action |
| Content padding | `contentPadding` | `24 px` | Max inner content width `1320 px` |
| Status bar | `statusBarHeight` | `28 px` | Scan timestamp, skipped count, offline badge |
| Grid gutter | `gridGutter` | `16 px` | Between metric cards and panel columns |

---

## 2. Universal Interactive States

Every interactive control must visually distinguish all applicable states:

| State | Visual Treatment |
| --- | --- |
| **Default** | Resting surface fill + hairline border (`borderSubtle` or none) |
| **Hover** | Fill shifts to `stateHover` (`#F0F1EF` light / `#343539` dark); cursor becomes hand where appropriate |
| **Pressed** | Subtle contrast step or `0.985` scale micro-press (`100 ms`), never bouncy |
| **Focused** | `2 px` outer stroke in `focusRing` (`#315E91` light / `#B9D8FA` dark), `2 px` offset; keyboard-only (`:focus-visible` / WPF `FocusVisualStyle`) |
| **Selected** | Fill shifts to `stateSelected` (`#E5EEE8` light / `#404145` dark) + weight `500` or leading `3 px` indicator pill |
| **Disabled** | Label shifts to `textDisabled` (`#92968F` light / `#77797F` dark), `0.6` icon opacity, no hover/press response |
| **Loading** | Preserve exact button/card footprint to prevent layout shift; show inline spinner or calm indeterminate bar |
| **Error** | `statusCritical` border/icon + clear human-readable remediation copy (never a bare red outline) |

---

## 3. Core Component Specifications

### 3.1 KPI Metric Card (4-Up Pastel Summary)
- **Purpose:** Top-level drive summary (`Capacity`, `Available`, `Used`, `Growth`).
- **Anatomy:**
  1. Metric label (`13 px` Medium, category-tinted muted ink)
  2. Primary value (`28 px` SemiBold, tabular numerals, `#191A1D`)
  3. Subtitle / unit context (`12 px` Geist Mono, e.g., `41.2% free space`)
  4. Optional `16 px` corner icon (paired with text, never standalone)
- **Dimensions:** `borderRadius: 16 px` (large hero banners: `20 px`), `padding: 20 px`, `minHeight: 118 px`.
- **Theme note:** The four pastel fills (`#D6E5F5`, `#DFECD6`, `#FFF1BC`, `#E9DDF5`) remain matte and use dark `#191A1D` ink in **both** Porcelain and Carbon themes (`13.36:1–15.38:1` AAA contrast).

### 3.2 Buttons
- **Sizes:** `Sm` (`28 px` min height, `10 px` horizontal padding), `Md` (`34 px`, `14 px` padding, default), `Lg` (`40 px`, `18 px` padding).
- **Corner radius:** `8 px` (`radius.md`).
- **Variants:**
  - **Primary:** Solid `buttonPrimaryBackground` with `buttonPrimaryForeground` (`#191A1D`/`#FFFFFF` in Porcelain; `#F8F6EE`/`#17181A` in Carbon). Maximum one Primary button per toolbar or dialog footer.
  - **Secondary:** `surfacePrimary` fill with `borderStrong` hairline stroke and `textPrimary` label.
  - **Ghost:** Transparent at rest, `stateHover` fill on hover; used for icon actions and row reveals.
  - **Destructive / Recycle:** Uses `statusCritical` text/icon and subtle `statusCriticalTint` hover fill; **never** permanently deletes — always routes to Recycle Bin with confirmation copy.

### 3.3 Sidebar Navigation Item
- **Height:** `34 px` minimum, `borderRadius: 8 px`, `padding: 0 10 px`.
- **Anatomy:** Leading `16 px` Lucide icon + `13 px` label (`ui` rest / `uiStrong` active) + optional right-aligned count badge (`monoStrong`).
- **Active state:** `stateSelected` fill with `textPrimary` label and subtle vertical indicator bar (`3 px × 16 px`, rounded pill).
- **Collapsed state:** Centers `18 px` icon inside `40 × 40 px` hit target with accessible tooltip and `AutomationProperties.Name`.

### 3.4 Data Table (Folders, Files, Extensions, History)
- **Header:** `surfaceSecondary` fill, `32 px` min height, `11 px` uppercase `overline` or `12 px` Medium `textMuted`, clickable sort headers with directional `chevron-up` / `chevron-down` icon.
- **Rows:** `36 px` min height (`30 px` compact mode), `1 px` bottom `borderSubtle` divider, alternating zebra stripes avoided in favor of crisp hairlines and `stateHover` highlight.
- **Columns:**
  - Text/paths left-aligned; middle-truncate ultra-long paths only visually while preserving full tooltip & copy value.
  - Numbers right-aligned in `mono` / `tabular-nums`.
  - Inline disk-share bar (`4 px` height, `pill` radius) paired with explicit percentage text.
- **Skipped / Unknown markers:** Suffix unknown allocations with `*` and tooltip explaining Win32 error or permission boundary; never silently render `0 B`.

### 3.5 Status Badges & Pills
- **Height:** `22 px`, `borderRadius: pill`, `padding: 0 8 px`.
- **Anatomy:** Small icon or dot + concise text (`Safe`, `Review`, `Skipped`, `Low space`, `Hard-linked`).
- **Colors:** Use semantic tint background (`statusSuccessTint`, `statusWarningTint`, `statusCriticalTint`) paired with full-contrast semantic foreground (`statusSuccess`, `statusWarning`, `statusCritical`).

### 3.6 Text Inputs & Search Fields
- **Height:** `34 px` min, `borderRadius: 8 px`, `padding: 0 10 px`.
- **Anatomy:** Optional leading `search` icon (`14–16 px`), placeholder in `textMuted`, trailing clear (`x`) button when non-empty.
- **States:** `borderStrong` on hover; `2 px` `focusRing` on keyboard/click focus; `statusCritical` border + helper message directly beneath on validation error.

### 3.7 Confirmation Dialogs & Safety Sheets
- **Surface:** `surfaceElevated` with `shadow.dialog` and `16 px` radius (`maxWidth: 480 px`).
- **Cleanup rule:** Any Recycle Bin confirmation displays:
  1. Exact validated folder path (`Geist Mono`)
  2. Measured allocated size & item count
  3. Clear statement that the folder will be moved to the **Windows Recycle Bin**
  4. Secondary `Cancel` button (default focus for safety) + labeled `Move to Recycle Bin` button.

### 3.8 Empty States
- **Anatomy:** `32 px` Lucide icon in `textMuted` + concise `sectionTitle` heading + 1–2 line explanation + single optional Primary action (e.g., `Run first scan`).

---

## 4. Iconography (Lucide)

Storage Watch bundles **61** curated icons from **Lucide** in [`assets/icons/lucide/`](../../assets/icons/lucide/).

### Licensing
- License file: [`assets/icons/LUCIDE-LICENSE.txt`](../../assets/icons/LUCIDE-LICENSE.txt)
- Primary license: **ISC License** (`Copyright (c) 2026 Lucide Icons and Contributors`)
- Icons derived from Feather carry an **MIT License** notice (`Copyright (c) 2013-present Cole Bemis`), included verbatim inside `LUCIDE-LICENSE.txt`.

### Icon Rules
- **Standard sizes:** `14 px` (inline table/badge), `16 px` (sidebar, buttons, inputs — default), `18 px` (collapsed nav), `20 px` (toolbar), `24 px` (dialog header), `32 px` (empty state).
- **Stroke weight:** Consistent `1.75 px` (`24 × 24` source viewBox), round caps and joins.
- **Color:** Always inherit foreground token (`textPrimary`, `textSecondary`, `textMuted`, or semantic status color). Never multi-color a Lucide UI icon.
- **Alignment:** Snap icon containers to even pixel sizes and center optically with text baselines.
- **Accessibility:** Mark purely decorative icons with empty alt / `AutomationProperties.IsOffscreenBehavior` ignored; give icon-only buttons an explicit accessible name and tooltip.
