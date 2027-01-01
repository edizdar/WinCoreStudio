# WinCore Studio — User Guide (English)

**Version:** `v1.1.6` | **Platform:** Windows 10/11 (x64) | **Requirement:** .NET 10 Desktop Runtime

## 1. Installation & Startup
1. Download `WinCoreStudio-v1.1.6-windows-x64.exe` or `WinCoreStudio-v1.1.6-windows-x64-portable.zip` from [Releases](https://github.com/edizdar/WinCoreStudio/releases/tag/v1.1.6).
2. Launch `WinCoreStudio.exe`. It starts in standard mode and prompts for Administrator elevation with one click for system-modifying actions.
3. **Portable Mode:** Place an empty `portable.flag` file beside `WinCoreStudio.exe` to store settings, logs, and quarantine locally inside `data\`.

![Dashboard Light EN](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/07-dashboard-light-en.png)

## 2. Top Toolbar & Shortcuts
- **Sidebar Toggle (☰):** Collapse or expand navigation on narrow screens.
- **Easy / Expert Mode:** Show or hide advanced tabs such as the shredder, install tracer, and ViVe subscriptions.
- **Hunter Mode (◎):** Drag onto any window or drop an `.exe` to launch forced uninstall.
- **TR / EN & Dark / Light Theme:** Instant live switching with persistent preferences.
- **Console:** Show/hide the live operation log drawer.
- **`F5`:** Refresh the active view.

## 3. Modules
### Health & Privacy Center
- **One-Click Health Check:** Scores junk files, registry issues, startup load, security policies, and free disk space on a `0–100` scale with selective one-click repair.
- **Privacy Traces & Hosts:** Cleans Recent files, Jump Lists, Explorer thumbnail cache, and WER queues; applies a reversible, backed-up `hosts` telemetry block.

### Hardware & Deep Hardware Report
- **Hardware & Health:** Live OS, CPU, RAM, smart discrete GPU selection, Battery Health HTML report, BIOS/TPM/Secure Boot, and disk S.M.A.R.T. health.
- **Deep Hardware:** OS build, Product ID, CPU extensions (`SSE`/`AVX2`/`AES-NI`), physical RAM modules, `pagefile.sys`, GPU PCI/VRAM, disk wear/hours/temp, optional ACPI thermal zones (`°C`/`°F`), and one-click **HTML System Report**.

### Performance & Tweaks
- 12 gaming/performance switches (HAGS, VBS/HVCI, Fast Startup, Game Mode, MPO, etc.), power plan selector, **Instant RAM Trim**, **GPU Driver Restart**, **Explorer Restart**, **DNS Flush**, and 69 Windows tweaks.

### Uninstaller & Quarantine
- Lists Win32/MSI, Microsoft Store (MSIX), Scoop, and Chocolatey apps with single, batch, and forced uninstall plus browser extension cleanup.
- Deleted leftovers and registry keys are backed up under **Undo (Quarantine)** as ZIP + typed `.reg` files.

### Disk & File Utilities
- **Disk Space Analyzer:** Top subdirectories and largest files.
- **Duplicate Finder:** Safe 3-stage matching (size → partial SHA-256 → full SHA-256) with quarantine-backed deletion.
- **File Unlocker:** Lists processes locking a file via `RestartManagerHelper`.
- **Free Space Wiper / Disk Doctor / Defrag / ADS:** 1-pass wipe (with SSD warning), `chkdsk /scan`, `defrag /A|/O`, and NTFS Alternate Data Streams scanner.
- **AES-256-GCM & Split/Join:** Password-based file encryption/decryption and 50 MB chunk split/join.

### System Managers & Auto Maintenance
- Full Process Manager (kill/priority/suspend), Context Menu Manager, Broken `.lnk` Scanner, File Associations, Fonts, Crash/BSOD Analyzer (`Get-WinEvent` + Minidump), Boot Time History (Event ID 100), Restore Points, Power Timeouts, Benchmark, and Desktop Icon Backup.
- Auto-maintenance thresholds, auto-shutdown/restart timer, and browser notification permissions.

### Windows 11 Feature Studio (ViVe) & Network / LAN
![Features Light EN](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/08-features-light-en.png)

## 4. In-App Updates & Settings Backup
- Export/import your settings as JSON from **About & Settings**.
- Download and apply new releases directly inside the app without redirecting to GitHub.

## 5. CLI Usage (`wincore.exe`)
```powershell
wincore --version
wincore list --source win32 --json
wincore features lkg
wincore net interfaces
wincore opt hardware
wincore opt tweaks
```
