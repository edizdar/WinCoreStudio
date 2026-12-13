# Changelog

## v1.0.0 (2026-12-13)
- Initial unified release merging **WinUtil-TR**, **CleanSweep**, **WinFeatureLab**, **NetScope**, and **Wintoys**-style system utilities into a single 100% native **.NET 10 WPF** desktop application (`WinCoreStudio.exe`) and unified CLI (`wincore.exe`).
- Full bilingual **TR / EN** live switching and **Dark / Light** theme support across all 15 views and 6 modal dialogs.
- Native C# rewrite of NetScope with `iphlpapi.dll` socket control, `WinVerifyTrust` + Windows Catalog signature verification, COM `HNetCfg.FwPolicy2` firewall rules, and async `Ping` + `SendARP` LAN discovery.
- Integrated `Albacore.ViVe` Feature Studio with 17,000-entry dictionary, 22 curated Win11 features, LKG repair, and JSON backup/restore.
- Full CleanSweep uninstaller, atomic Quarantine rollback, DoD file shredder, driverless install monitor, and 105 passing xUnit tests.
