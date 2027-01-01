# Changelog

## v1.1.6 (2027-01-02)

### Yeni Özellikler / New Features
- **`WinCore.Tools` modülü & 6 yeni görünüm:**
  - **Sağlık & Gizlilik Merkezi (`HealthCenterView`):** Tek tık 0–100 PC sağlık puanı, seçili onarım, gizlilik izleri temizleyici (Recent, Jump Lists, Explorer, WER, eski güncelleme önbelleği) ve yedekli `hosts` telemetri engelleyici.
  - **Derin Donanım & Rapor (`HardwareDeepView`):** Sistem/BIOS/Secure Boot, CPU komut setleri (SSE/AVX2/AES-NI), RAM modülleri ve `pagefile`, GPU PCI/VRAM, fiziksel disk aşınma/sıcaklık/saat, isteğe bağlı ACPI sıcaklık (`°C`/`°F`) ve tek tık **HTML Sistem Raporu**.
  - **Disk & Dosya Araçları (`DiskToolsView`):** Disk alanı analizi, en büyük dosyalar, 3 aşamalı SHA-256 yinelenen dosya bulucu (karantina destekli), kilitli dosya açıcı (`RestartManagerHelper`), boş alan silici (SSD uyarılı), NTFS ADS tarayıcı, AES-256-GCM dosya şifreleme/çözme ve 50 MB böl/birleştir.
  - **Sistem Yöneticileri (`SystemManagersView`):** Tam işlem yöneticisi (sonlandır/öncelik/askıya al), sağ tık bağlam menüsü yöneticisi, kırık `.lnk` kısayol tarayıcı, dosya ilişkilendirmeleri, yazı tipleri, çökme/BSOD analizi (`Get-WinEvent` + Minidump), önyükleme süresi (Event ID 100), geri yükleme noktaları, `chkdsk /scan`, `defrag /A|/O`, güç zaman aşımları, CPU/RAM/Disk benchmark ve masaüstü simge yedeği.
  - **Otomatik Bakım & Zamanlayıcı (`AutoMaintenanceView`):** Periyodik bakım/eşik ayarları, otomatik kapatma/yeniden başlatma zamanlayıcısı ve tarayıcı bildirim izinleri.
  - **Kullanım Rehberi & Yardım (`HelpView`):** Aranabilir, tam **TR / EN** uygulama içi kılavuz.
- **Uygulama İçi Güncelleme & Portable Mod:** `UpdateInstaller` ile GitHub yönlendirmesi olmadan uygulama içi indirme/güncelleme, `portable.flag` ile taşınabilir veri modu ve tek tık ayar yedekleme/geri yükleme.

### Hata Düzeltmeleri / Bug Fixes
- `HardwareView.xaml`: `ProgressBar` `TwoWay` → `Mode=OneWay` düzeltildi (`StackOverflowException` / `XamlParseException` giderildi).
- `App.xaml.cs` & `MainWindow.xaml.cs`: `OnDispatcherUnhandledException` yeniden giriş koruması ve kapalı konsolda `ScrollToEnd()` engeli eklendi.
- `ControlStyles.xaml`: `TabItem` `Foreground` sızıntısı giderildi; `DataGridCell` ve `DataGridRow` dikey ortalama düzeltildi.
- `OptimizeView.xaml`: Çakışan güç/performans buton çubuğu 2 satırlı `WrapPanel` olarak düzenlendi.
- `HardwareDeepView.xaml` & `HardwareDeepService.cs`: CPU modeli kırpılması ve build `>= 22000` üzerinde `Windows 10` → `Windows 11` tespiti düzeltildi.
- `UninstallerView.xaml`: Kırık `BrowserName`/`InstallPath` bağlamaları (`Browser`/`ExtensionPath`), ikon/onay kutusu sütun genişlikleri ve toplu kaldırma başarı kontrolü düzeltildi.
- `CleanerView.xaml`, `ForcedUninstallWindow.xaml.cs`, `HunterWindow.xaml.cs`, `NetworkTrafficView.xaml.cs`, `ConfigUpdatesView.xaml.cs`, `FeatureStudioView.xaml.cs`: Kırık binding (`TotalChanges`), DPI dönüşümü, `.exe` kontrolü, polling yeniden giriş kilidi ve sekme görünürlük düzeltmeleri.
- Güvenlik ve kararlılık: `AppPaths` güvenilmeyen dizin taraması kaldırıldı, `UpdateCheckService` HTTPS `github.com` doğrulaması, `Win11IsoCreatorService` USB hedef güvenliği, `QuarantineManager`/`InstallMonitorService` path traversal engeli, `SafetyGuard` kritik hizmet/kayıt koruması, `RegistryExportHelper` `MultiString`/`ExpandString`/`None` desteği, `ReparsePoint` atlama, `AuthenticodeNative` `Marshal.DestroyStructure`, `ComFirewallService` COM temizliği ve `netsh` argüman doğrulaması, PowerShell enjeksiyon ve stdout/stderr deadlock düzeltmeleri.
- `LanScannerView.xaml`: `Bu PC` / `Ağ Geçidi` rozet dikey hizalaması düzeltildi; `WinCore.Cli` `net interfaces` erken kapanan stdout borusunu güvenle işliyor.

### İyileştirmeler / Improvements
- Sol menü simgeleri anlamsal renkli kutucuklara (`24×24`) alındı; grup başlıkları renklendirildi ve ince, tema uyumlu `ScrollBar` eklendi.
- Nötr grafit (koyu) ve temiz gün ışığı (açık) yüzey hiyerarşisi; belirgin `DataGridColumnHeader` bandı, zebra satırlar, tüm sütun/satır çizgileri ve yüksek kontrastlı buton renkleri.
- `106/106` xUnit birim testi ve `0 Uyarı / 0 Hata` Release derlemesi.

## v1.0.0 (2026-12-13)
- Initial unified release merging **WinUtil-TR**, **CleanSweep**, **WinFeatureLab**, **NetScope**, and **Wintoys**-style system utilities into a single 100% native **.NET 10 WPF** desktop application (`WinCoreStudio.exe`) and unified CLI (`wincore.exe`).
- Full bilingual **TR / EN** live switching and **Dark / Light** theme support across all 15 views and 6 modal dialogs.
- Native C# rewrite of NetScope with `iphlpapi.dll` socket control, `WinVerifyTrust` + Windows Catalog signature verification, COM `HNetCfg.FwPolicy2` firewall rules, and async `Ping` + `SendARP` LAN discovery.
- Integrated `Albacore.ViVe` Feature Studio with 17,000-entry dictionary, 22 curated Win11 features, LKG repair, and JSON backup/restore.
- Full CleanSweep uninstaller, atomic Quarantine rollback, DoD file shredder, driverless install monitor, and 105 passing xUnit tests.
