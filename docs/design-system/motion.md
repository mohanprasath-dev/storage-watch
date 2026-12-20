# Motion

Motion in Storage Watch serves one purpose: **orient the user immediately with zero theatrical delay.** Transitions are brief, calm, interruptible, and completely optional under reduced-motion settings.

---

## 1. Duration Tokens

From [`tokens.json`](tokens.json):

| Token | Duration | Use Cases |
| --- | --- | --- |
| `instant` | `0 ms` | Immediate state switches, sorting large tables, reduced-motion fallback |
| `micro` | `100 ms` | Hover background shifts, button press feedback, icon toggles |
| `fast` | `150 ms` | Focus ring fade, tooltip appear, checkbox/toggle transitions, badge swap |
| `standard` | `220 ms` | View fades, sidebar collapse/expand, popover open/close, dialog entrance |
| `deliberate` | `320 ms` | Progress bar width tween, drive chart redraw after scan completion |
| `reducedFallback` | `0 ms` | Global override whenever Windows reduced motion is enabled |

**Upper ceiling:** UI feedback transitions must never exceed `320 ms`. A diagnostic utility should always feel faster than the disk it measures.

---

## 2. Easing Curves

| Token | CSS `cubic-bezier` | WPF `KeySpline` | Character |
| --- | --- | --- | --- |
| `standard` | `(0.2, 0, 0, 1)` | `0.2, 0, 0, 1` | Quick launch, calm deceleration — default for state changes |
| `enter` | `(0, 0, 0.2, 1)` | `0, 0, 0.2, 1` | Smooth arrival for dialogs, sheets, tooltips, popovers |
| `exit` | `(0.4, 0, 1, 1)` | `0.4, 0, 1, 1` | Crisp departure so dismissing feels immediate |
| `linear` | `linear` | `0, 0, 1, 1` | Continuous scan progress indicator only |

---

## 3. Choreography & Guidelines

- **Animate cheap properties only:** Restrict transitions to `Opacity`, `TranslateTransform` (`4–8 px` subtle lift max), and `ScaleTransform` (`0.98–1.0`). Avoid animating `Width`/`Height` on dense containers with thousands of child rows.
- **Keep transitions interruptible:** If the user rapidly switches sidebar views or cancels a dialog mid-animation, replace the active storyboard cleanly from its current interpolated value rather than queuing animations.
- **Throttle live scan telemetry:** During full-drive scans, update progress bars and counters at `~10 Hz` (every `100 ms`) rather than on every filesystem callback so rendering stays smooth without consuming CPU.
- **Sidebar collapse:** Transition rail width (`236 ↔ 64 px`) with `standard` (`220 ms`) easing while fading label text swiftly (`100 ms`) to prevent mid-motion wrapping.

---

## 4. Reduced Motion Handling

Always check Windows' system animation preference at startup and subscribe to preference changes:

```csharp
bool reduceMotion = !SystemParameters.ClientAreaAnimation;
int durationMs = reduceMotion ? 0 : 220;
```

When reduced motion is active:
- Replace slide/scale entrances with instant state swaps (`0 ms`).
- Replace continuous looping shimmer animations with calm static progress bars showing exact percentage/elapsed text.
- Preserve focus rings, color changes, and completion feedback so state changes remain clear without motion.

---

## 5. Anti-Patterns (Avoid)

- **No bounce, spring overshoot, or elastic wobble** — Storage Watch is a precision utility, not a game.
- **No decorative ambient motion** — no floating cards, pulsing badges, or animated gradients while idle.
- **No blocking splash screens** — the main window must be interactive immediately on launch (`< 300 ms`).
- **No staggered list-item waterfalls** on tables — folders and files should appear instantaneously when filtered or sorted.
- **No parallax or scroll-jacking** inside reports or documentation views.
