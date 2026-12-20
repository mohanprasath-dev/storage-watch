# Color System

Storage Watch uses a **matte neutral canvas** paired with **four muted pastel category accents**. Both themes — **Porcelain Light** and **Carbon Dark** — are built for long diagnostic sessions with low glare, crisp typographic contrast, and unambiguous semantic feedback.

---

## 1. The 70 / 20 / 10 Distribution Rule

| Share | Layer | Purpose |
| --- | --- | --- |
| **70%** | Neutral canvas & surfaces | Window background, sidebar, primary cards, table surfaces, whitespace |
| **20%** | Typography & structural rules | Primary/secondary text, tabular numbers, hairline borders, monochrome buttons |
| **10%** | Pastel & semantic accents | The 4 KPI metric cards, brand mark, status badges, focus rings, chart series |

Keeping chromatic accents under 10% ensures that warning states, disk-growth spikes, and focus indicators remain immediately scannable.

---

## 2. Signature Pastel Palette

The four pastel hues mirror the four quadrants of the Storage Watch emblem. They are intentionally soft and low-saturation, always paired with **Carbon (`#191A1D`)** primary text.

| Token | Name | Hex | Role | Primary Text Contrast (`#191A1D`) | WCAG Grade |
| --- | --- | --- | --- | --- | --- |
| `powderBlue` | Powder Blue | `#D6E5F5` | Capacity (`TL`) | **13.58:1** | AAA |
| `softSage` | Soft Sage | `#DFECD6` | Available (`TR` teardrop) | **14.17:1** | AAA |
| `butterYellow` | Butter Yellow | `#FFF1BC` | Used (`BL`) | **15.38:1** | AAA |
| `mistLavender` | Mist Lavender | `#E9DDF5` | Growth / Delta (`BR`) | **13.36:1** | AAA |

Supporting muted label colors on pastel surfaces:
- Powder Blue: label `#32465C`, caption `#3D526B`
- Soft Sage: label `#334D38`, caption `#3B5B41`
- Butter Yellow: label `#5A4816`, caption `#634F18`
- Mist Lavender: label `#4A3860`, caption `#54406D`

---

## 3. Carbon Dark Theme Tokens

| Token | Hex | Role |
| --- | --- | --- |
| `background` | `#191A1D` | App window canvas |
| `sidebar` | `#232426` | Left navigation rail / sidebar |
| `surfacePrimary` | `#222326` | Primary cards, tables, panels |
| `surfaceSecondary` | `#27282B` | Inset toolbars, table headers, secondary strips |
| `surfaceElevated` | `#2B2C30` | Popovers, menus, dialogs, tooltips |
| `stateHover` | `#343539` | Hovered row or neutral control |
| `stateSelected` | `#404145` | Active navigation item or selected table row |
| `textPrimary` | `#F5F5F3` | Headings, values, primary body text |
| `textSecondary` | `#B6B7BC` | Supporting labels, descriptions, metadata |
| `textMuted` | `#999BA2` | Captions, timestamps, column headers |
| `textDisabled` | `#77797F` | Disabled control labels |
| `borderSubtle` | `#38393E` | Hairline dividers and card outlines |
| `borderStrong` | `#55565C` | Emphasized input borders and active dividers |
| `buttonPrimaryBackground` | `#F8F6EE` | Primary button fill |
| `buttonPrimaryForeground` | `#17181A` | Primary button text |
| `focusRing` | `#B9D8FA` | Keyboard focus indicator (`2 px` stroke) |
| `statusSuccess` | `#A8DAB3` | Safe / healthy / reclaimed status |
| `statusWarning` | `#FFE18B` | Low space / review-recommended warning |
| `statusCritical` | `#FF9C9C` | Critical disk space / error / blocked action |

---

## 4. Porcelain Light Theme Tokens

| Token | Hex | Role |
| --- | --- | --- |
| `background` | `#F7F8F6` | App window canvas |
| `sidebar` | `#EFF1EE` | Left navigation rail / sidebar |
| `surfacePrimary` | `#FFFFFF` | Primary cards, tables, panels |
| `surfaceSecondary` | `#F8F9F7` | Inset toolbars, table headers, secondary strips |
| `surfaceElevated` | `#FFFFFF` | Popovers, menus, dialogs, tooltips (paired with subtle shadow) |
| `stateHover` | `#F0F1EF` | Hovered row or neutral control |
| `stateSelected` | `#E5EEE8` | Active navigation item or selected table row |
| `textPrimary` | `#191A1D` | Headings, values, primary body text |
| `textSecondary` | `#51545A` | Supporting labels, descriptions, metadata |
| `textMuted` | `#686C73` | Captions, timestamps, column headers |
| `textDisabled` | `#92968F` | Disabled control labels |
| `borderSubtle` | `#E6E8E5` | Hairline dividers and card outlines |
| `borderStrong` | `#CFD2CF` | Emphasized input borders and active dividers |
| `buttonPrimaryBackground` | `#191A1D` | Primary button fill |
| `buttonPrimaryForeground` | `#FFFFFF` | Primary button text |
| `focusRing` | `#315E91` | Keyboard focus indicator (`2 px` stroke) |
| `statusSuccess` | `#276640` | Safe / healthy / reclaimed status |
| `statusWarning` | `#805500` | Low space / review-recommended warning |
| `statusCritical` | `#B42324` | Critical disk space / error / blocked action |

---

## 5. Verified WCAG 2.1 Contrast Ratios

All ratios below are computed from exact sRGB relative luminance (`L = 0.2126·R + 0.7152·G + 0.0722·B`) using `(L_lighter + 0.05) / (L_darker + 0.05)`.

### Carbon Dark Theme

| Pair | Foreground | Background | Ratio | Grade |
| --- | --- | --- | --- | --- |
| Primary text / Background | `#F5F5F3` | `#191A1D` | **15.94:1** | AAA |
| Primary text / Primary surface | `#F5F5F3` | `#222326` | **14.39:1** | AAA |
| Primary text / Sidebar | `#F5F5F3` | `#232426` | **14.23:1** | AAA |
| Primary text / Elevated | `#F5F5F3` | `#2B2C30` | **12.78:1** | AAA |
| Secondary text / Background | `#B6B7BC` | `#191A1D` | **8.69:1** | AAA |
| Secondary text / Primary surface | `#B6B7BC` | `#222326` | **7.85:1** | AAA |
| Secondary text / Elevated | `#B6B7BC` | `#2B2C30` | **6.97:1** | AA |
| Muted text / Background | `#999BA2` | `#191A1D` | **6.27:1** | AA |
| Muted text / Primary surface | `#999BA2` | `#222326` | **5.66:1** | AA |
| Muted text / Elevated | `#999BA2` | `#2B2C30` | **5.02:1** | AA |
| Primary button text / fill | `#17181A` | `#F8F6EE` | **16.42:1** | AAA |
| Success / Primary surface | `#A8DAB3` | `#222326` | **9.99:1** | AAA |
| Warning / Primary surface | `#FFE18B` | `#222326` | **12.27:1** | AAA |
| Critical / Primary surface | `#FF9C9C` | `#222326` | **7.85:1** | AAA |
| Focus ring / Background | `#B9D8FA` | `#191A1D` | **11.82:1** | AA UI |
| Focus ring / Primary surface | `#B9D8FA` | `#222326` | **10.67:1** | AA UI |
| Disabled text / Primary surface | `#77797F` | `#222326` | **3.61:1** | Exempt (disabled) |
| Strong border / Primary surface | `#55565C` | `#222326` | **2.15:1** | Structural only |
| Subtle border / Primary surface | `#38393E` | `#222326` | **1.36:1** | Structural only |

### Porcelain Light Theme

| Pair | Foreground | Background | Ratio | Grade |
| --- | --- | --- | --- | --- |
| Primary text / Background | `#191A1D` | `#F7F8F6` | **16.33:1** | AAA |
| Primary text / Primary surface | `#191A1D` | `#FFFFFF` | **17.40:1** | AAA |
| Primary text / Sidebar | `#191A1D` | `#EFF1EE` | **15.32:1** | AAA |
| Primary text / Secondary surface | `#191A1D` | `#F8F9F7` | **16.48:1** | AAA |
| Secondary text / Background | `#51545A` | `#F7F8F6` | **7.13:1** | AAA |
| Secondary text / Primary surface | `#51545A` | `#FFFFFF` | **7.59:1** | AAA |
| Secondary text / Sidebar | `#51545A` | `#EFF1EE` | **6.68:1** | AA |
| Muted text / Background | `#686C73` | `#F7F8F6` | **4.95:1** | AA |
| Muted text / Primary surface | `#686C73` | `#FFFFFF` | **5.27:1** | AA |
| Muted text / Sidebar | `#686C73` | `#EFF1EE` | **4.64:1** | AA |
| Primary button text / fill | `#FFFFFF` | `#191A1D` | **17.40:1** | AAA |
| Success / Primary surface | `#276640` | `#FFFFFF` | **6.86:1** | AA |
| Warning / Primary surface | `#805500` | `#FFFFFF` | **6.53:1** | AA |
| Critical / Primary surface | `#B42324` | `#FFFFFF` | **6.55:1** | AA |
| Focus ring / Background | `#315E91` | `#F7F8F6` | **6.28:1** | AA UI |
| Focus ring / Primary surface | `#315E91` | `#FFFFFF` | **6.69:1** | AA UI |
| Disabled text / Primary surface | `#92968F` | `#FFFFFF` | **3.01:1** | Exempt (disabled) |
| Strong border / Primary surface | `#CFD2CF` | `#FFFFFF` | **1.52:1** | Structural only |
| Subtle border / Primary surface | `#E6E8E5` | `#FFFFFF` | **1.23:1** | Structural only |

> **Structural Border Note:** Hairline borders (`borderSubtle`, `borderStrong`) intentionally stay below `3.0:1` to preserve the calm matte aesthetic. Interactive controls never rely solely on hairline borders for identification or state — always pair them with surface contrast, clear text labels, icons, or the high-contrast `focusRing` (`6.69:1` light / `10.67:1` dark).
