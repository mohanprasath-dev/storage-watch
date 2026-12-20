# Accessibility

Storage Watch is engineered to be fast, readable, and operable by everyone — regardless of vision, color perception, motor input method, or Windows accessibility settings.

---

## 1. Standards & Contrast Targets

Target baseline: **WCAG 2.1 Level AA** across both Porcelain Light and Carbon Dark themes.

| Category | Target | Storage Watch Status |
| --- | --- | --- |
| Normal text (`< 18 px`) | `>= 4.5:1` | **Pass** — Minimum ratio is `4.64:1` (`textMuted` on Porcelain sidebar); primary text exceeds `14.2:1` everywhere |
| Large text (`>= 18 px` / `14 px` bold) | `>= 3.0:1` | **Pass** — All headings exceed `12.7:1` |
| Pastel KPI cards (`#191A1D` ink) | `>= 4.5:1` | **Pass (AAA)** — `13.36:1` to `15.38:1` across all 4 cards |
| Semantic status text | `>= 4.5:1` | **Pass** — `6.53:1–6.86:1` (Porcelain), `7.85:1–12.27:1` (Carbon) |
| Focus rings (`focusRing`) | `>= 3.0:1` | **Pass** — `6.69:1` (Porcelain) and `10.67:1` (Carbon) |
| Structural hairline borders | Decorative | Intentionally `< 3.0:1`; never used as the sole indicator of interactivity or error |

See [`colors.md`](colors.md) for the complete computed contrast table.

---

## 2. Keyboard Navigation

Every screen, dialog, table, and action must be fully operable **without a mouse**.

- **Logical tab order:** Left sidebar → Top bar controls → Summary cards (if interactive) → Search/filter bar → Data table → Status bar actions.
- **Visible focus indicator:** Every focusable element renders a crisp `2 px` `focusRing` outline offset by `2 px`. Never suppress focus visuals (`FocusVisualStyle="{x:Null}"`) without providing an equal or stronger replacement.
- **Standard shortcuts:**
  - `Tab` / `Shift+Tab` — Move focus between regions and controls
  - `Arrow Up` / `Arrow Down` — Navigate table rows and sidebar items
  - `Enter` — Open selected folder in Inspector or activate focused button
  - `Space` — Toggle checkboxes and switches
  - `Esc` — Close dialogs, popovers, or clear active search filter
  - `Ctrl+F` — Focus search/filter input inside the active view
  - `Ctrl+R` / `F5` — Refresh view / trigger scan prompt
  - `Ctrl+E` — Export current table view to CSV
- **Dialog focus trapping:** Opening a modal dialog moves focus inside the dialog (defaulting to **Cancel** on destructive/recycle confirmations), traps `Tab` navigation until dismissed, and restores focus to the triggering element on close.

---

## 3. Screen Readers & UI Automation

In Windows desktop UI (WPF), expose clean Microsoft UI Automation metadata on every interactive and data-bearing control:

- Set `AutomationProperties.Name` on all icon-only buttons, tray actions, sort headers, and collapsed sidebar icons (e.g., `"Open folder in Explorer"`, `"Sort by allocated size descending"`).
- Provide `AutomationProperties.HelpText` for complex controls such as eligibility locks or skipped-path warnings.
- Use `AutomationProperties.LiveSetting="Polite"` for scan progress announcements and completion banners without spamming intermediate tick updates.
- Ensure data tables expose column headers, row counts, and formatted readable values (e.g., `"412.4 gigabytes"` alongside tabular display strings).
- Hide purely decorative elements (hairline separators, background dot patterns, redundant icons adjacent to text) from the accessibility tree.

---

## 4. Color-Independent Indicators

**Never communicate meaning through color alone.** Every semantic or metric state pairs hue with at least one non-color cue:

| Meaning | Color Token | Non-Color Cue |
| --- | --- | --- |
| Safe / healthy | `statusSuccess` | `check-circle-2` / `shield-check` icon + `"Safe"` text |
| Low space / review | `statusWarning` | `alert-triangle` icon + `"Review"` or `"Low space"` text |
| Critical / blocked | `statusCritical` | `x-circle` / `lock` icon + explicit reason string |
| Growth / delta | Mist Lavender / semantic | Leading `+` or `−` sign + directional `trending-up` / `trending-down` icon |
| Unknown allocation | `textMuted` | Explicit `*` marker + tooltip/legend note |
| Selected nav item | `stateSelected` | Leading vertical bar + Medium (`500`) font weight |

---

## 5. Windows High Contrast Mode

When Windows High Contrast (Contrast Themes) is enabled (`SystemParameters.HighContrast == true`):

- Override custom Carbon/Porcelain palette brushes with native Windows system brushes (`WindowBrush`, `WindowTextBrush`, `HighlightBrush`, `HighlightTextBrush`, `ButtonFaceBrush`, `ControlTextBrush`, `GrayTextBrush`).
- Replace hairline decorative card borders with visible `1 px` `WindowTextBrush` borders so card boundaries remain distinct.
- Disable translucent fills, tint overlays, and drop shadows.
- Preserve focus ring visibility using `HighlightBrush`.

---

## 6. Reduced Motion & Scaling

- Respect Windows' animation preference (`SystemParameters.ClientAreaAnimation == false`) by collapsing transition durations to `0 ms` (see [`motion.md`](motion.md)).
- Support Windows text scaling (`100%–200%`) using `MinHeight` instead of fixed `Height` on rows, cards, buttons, and headers so text wraps or expands instead of clipping.
- Keep minimum click/touch target size at `28 × 28 DIP` for dense table icons and `34 × 34 DIP` or larger for primary buttons and navigation items.
