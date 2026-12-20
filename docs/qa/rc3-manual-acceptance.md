# Storage Watch v3.0.0-rc.3 — 5-Minute Owner Acceptance Checklist

Run against an extracted copy of `StorageWatch-3.0.0-rc.3-win-x64-portable.zip` (keep your production install untouched during testing).

1. **First Launch & Sample Mode (~1 min)**
   - Launch `StorageWatch.exe` from the extracted folder.
   - Verify the version badge shows `v3.0.0-rc.3` and **Try with sample data** opens with the yellow banner.
   - Open **Settings → Monitoring**: confirm controls are read-only and live Task Scheduler status is hidden.
   - Click **Exit sample mode** and confirm theme/sidebar/view state restores cleanly.

2. **Dashboard Clarity (~1 min)**
   - Confirm you can immediately tell free space, which drive needs attention, and the difference between **Scan now** and **Help me free up space**.
   - Type in **Filter folders...** and single-click a row to verify the inline inspect bar.
   - Test `Ctrl+` / `Ctrl-` zoom (`ZoomHost`) and `Ctrl+K` global search.

3. **Guided Recovery & Simulated Preview (~1 min)**
   - In Sample Mode, open **Help me free up space** and step through all 6 steps.
   - On Step 6, open the confirmation dialog: verify **Cancel** has initial focus, the footer says `"Simulated preview — nothing is moved or deleted."`, and clicking **Simulate action** shows `"Simulated action complete — no files were moved"`.

4. **Help Search & Tutorials (~1 min)**
   - Press `F1` and search `"Why is my disk full?"` and `"Can I undo cleanup?"`.
   - Open the **Glossary** and check `GiB (vs Windows GB)`.
   - Start a short guided tour and confirm the spotlight frames live controls cleanly and `Esc` exits.

5. **Windows Taskbar, Themes & DPI (~1 min)**
   - Switch between **Dark**, **Light**, and **Follow system**, and verify Windows taskbar tray icon matches the **taskbar** theme.
   - Resize down to `1024×640` and check on your actual display scaling (125%/150% if used) for any clipping.
