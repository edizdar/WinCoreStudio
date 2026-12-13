<p align="center">
  <img src="src/WinCore.App/Assets/logo.png" alt="WinCore Studio Logo" width="110" />
</p>

<h1 align="center">WinCore Studio</h1>

<p align="center">
  <strong>Birleşik Windows Optimizasyon, Derin Kaldırıcı, Gizli Özellik &amp; Ağ Analiz Stüdyosu</strong><br/>
  <strong>Unified Windows Optimization, Deep Uninstaller, Hidden Features &amp; Network Studio</strong><br/>
  <em>100% Native .NET 10 WPF • Bilingual (TR / EN) • Dark &amp; Light Theme • v1.0.0 • MIT License</em>
</p>

<p align="center">
  <img alt="Version" src="https://img.shields.io/badge/Version-v1.0.0-3B82F6?style=for-the-badge" />
  <img alt="Platform" src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64)-06B6D4?style=for-the-badge" />
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge" />
  <img alt="License" src="https://img.shields.io/badge/License-MIT-10B981?style=for-the-badge" />
</p>

<p align="center">
  Geliştirici / Developer: <strong>Erol Dizdar</strong> — <a href="https://www.eroldizdar.tr">https://www.eroldizdar.tr</a>
</p>

---

[Türkçe](#turkish) | [English](#english)

## Ekran Görüntüleri / Screenshots

| Genel Bakış (Koyu Tema - TR) / Dashboard (Dark - TR) | Dashboard (Light Theme - EN) |
|---|---|
| ![Dashboard Dark TR](docs/screenshots/01-dashboard-dark-tr.png) | ![Dashboard Light EN](docs/screenshots/07-dashboard-light-en.png) |

| Performans & İnce Ayar / Performance & Tweaks (Wintoys + WinUtil) | Program Kaldırıcı / Uninstaller (CleanSweep Engine) |
|---|---|
| ![Optimize Dark TR](docs/screenshots/02-optimize-dark-tr.png) | ![Uninstaller Dark TR](docs/screenshots/03-uninstaller-dark-tr.png) |

| Özellik Stüdyosu / Feature Studio (Albacore.ViVe) | Canlı Ağ Trafiği & İmza / Live Network & Signatures (NetScope Native) |
|---|---|
| ![Features Dark TR](docs/screenshots/04-features-dark-tr.png) | ![Network Dark TR](docs/screenshots/05-network-dark-tr.png) |

---

<a id="turkish"></a>
## 🇹🇷 Türkçe

### WinCore Studio Nedir?
**WinCore Studio**, dört tamamlayıcı Windows projesini (**WinUtil-TR**, **CleanSweep**, **WinFeatureLab** ve **NetScope**) ile **Wintoys** tarzı sistem/bakım yeteneklerini tek bir **%100 yerleşik .NET 10 WPF** masaüstü uygulamasında ve birleşik `wincore.exe` CLI aracında birleştiren kapsamlı bir Windows yönetim merkezidir.

### Birleştirilen Modüller ve Özellikler
1. **Sistem, Performans & Optimizasyon (`WinUtil-TR` + `Wintoys`):**
   - **Donanım & Sağlık:** Canlı OS, CPU, RAM, akıllı harici GPU seçimi, Pil Sağlığı % + HTML Rapor, BIOS/TPM/Secure Boot/Lisans ve fiziksel disk **S.M.A.R.T.** sağlığı.
   - **Performans & Oyun Boost:** HAGS, VBS/HVCI, Hızlı Başlatma, Oyun Modu, Pencereli Oyun Optimizasyonu, MPO, Animasyonlar, Saydamlık, Hazırda Bekletme (`hiberfil.sys`), SysMain, Arama Dizini, Arka Plan Uygulamaları, Canlı Güç Planı Seçici, **Anlık RAM Temizleme** ve **GPU Sürücü Yenileme**.
   - **69 İnce Ayar & Profiller:** Standart / Minimal / Gelişmiş profiller, canlı `✓ Uygulu` rozetleri, JSON İçe/Dışa Aktar, O&O ShutUp10++ ve 35+ canlı sistem tercihi.
   - **Uygulama Mağazası (240+):** WinGet / Chocolatey toplu kurulum/güncelleme/kaldırma, `#FOSS` filtresi ve canlı `github.com/edizdar` **Uygulamalarım** kataloğu.
   - **Yapılandırma, Hizmetler & 42+ Araç:** DISM bileşen kaldırma, Windows Update profilleri, **Wintoys tarzı Hizmet Yöneticisi**, 6 sistem onarımı, **God Mode** ve 42+ yerleşik Windows aracı.
   - **Win11 Özel ISO / USB Oluşturucu:** Bloatware'siz, TPM/Microsoft hesabı engelsiz özel Windows 11 ISO veya GPT/FAT32 format USB'si hazırlama.
2. **Program Kaldırıcı & Derin Temizlik (`CleanSweep` Motoru):**
   - **Program Kaldırıcı:** Win32/MSI, Microsoft Store (MSIX), Scoop ve Chocolatey uygulamalarını gerçek simgeleriyle listeler; tekli/toplu kaldırma, **Zorla Kaldırma**, **Avcı Modu**, 34 yerleşik AppX yönetimi ve tarayıcı eklentileri.
   - **Atomik Karantina (Geri Al):** Silinen dosya, klasör ve kayıt defteri anahtarlarını ZIP + tipli `.reg` olarak yedekler; tek tıkla geri yükleme ve Sistem Geri Yükleme Noktası oluşturma.
   - **Derin Temizlik & Uzman Araçları:** 9 kategorili çöp/önbellek/shader temizleyici, 7 kategorili kayıt defteri temizleyici, `DriverStore`/WinSxS/SSD TRIM bakımı, DoD 1/3/7 geçişli Dosya Öğütücü, Sürücüsüz Kurulum İzleyici ve Topluluk Kuralları (`data/rules/*.json`).
3. **Windows 11 Özellik Stüdyosu (`WinFeatureLab` / `Albacore.ViVe`):**
   - Harici araç gerektirmeyen yerleşik `Albacore.ViVe` motoru ve **17.000+ özellik sözlüğü**.
   - 22 popüler gizli özellik kataloğu (*Ne işe yarar?*, *Nerede görünür?*), Runtime/Boot/LKG durumu, JSON yedekleme/geri yükleme ve WNF kullanım abonelikleri.
4. **Canlı Ağ Trafiği, Güvenlik Duvarı & LAN (`NetScope` Native C# Motoru):**
   - Python/Flask olmadan %100 yerleşik C# ile canlı bant genişliği grafiği (60 sn), **WinVerifyTrust + Windows Katalog (.cat)** dijital imza doğrulama, **GeoIP** ve tek tıkla **TCP Bağlantı Kesme** (`SetTcpEntry`).
   - **COM (`HNetCfg.FwPolicy2`) Güvenlik Duvarı:** Anlık uygulama/IP engelleme ve kural açma/kapama.
   - **Yerel Ağ (LAN) & Port Tarayıcı:** Paralel Ping + `SendARP`, 268+ MAC OUI üretici veritabanı, HTTP/TCP banner okuma ve **HTTP/SMB/RDP/SSH** tek tıkla bağlantı; dahili Ping, DNS Lookup, Traceroute ve 8 sağlayıcılı **DNS/DoH** değiştirici.

### Adım Adım Kullanım
1. **Releases** sayfasından taşınabilir paketi indirin veya kaynaktan derleyin.
2. `WinCoreStudio.exe` dosyasını çalıştırın (standart modda açılır; sistem değiştiren işlemler için tek tıkla Yönetici izni ister).
3. Sol menüden **Genel Bakış**, **Performans & İnce Ayar**, **Program Kaldırıcı**, **Özellik Stüdyosu** veya **Ağ Trafiği** modüllerine geçin; sağ üstten **TR / EN**, **Koyu / Açık Tema** ve **Kolay / Uzman Modu** anında değiştirilebilir.

### CLI Kullanımı (`wincore.exe`)
```powershell
wincore --version
wincore list --source win32 --json
wincore features lkg
wincore net interfaces
wincore opt hardware
wincore opt tweaks
```

---

<a id="english"></a>
## 🇬🇧 English

### What is WinCore Studio?
**WinCore Studio** is a comprehensive Windows management center that unifies four complementary Windows projects (**WinUtil-TR**, **CleanSweep**, **WinFeatureLab**, and **NetScope**) together with **Wintoys**-style system and maintenance utilities into a single **100% native .NET 10 WPF** desktop application and unified `wincore.exe` CLI.

### Merged Modules & Features
1. **System, Performance & Optimization (`WinUtil-TR` + `Wintoys`):**
   - **Hardware & Health:** Live OS, CPU, RAM, smart discrete GPU selection, Battery Health % + HTML Report, BIOS/TPM/Secure Boot/License status, and physical disk **S.M.A.R.T.** health.
   - **Performance & Gaming Boost:** HAGS, VBS/HVCI, Fast Startup, Game Mode, Windowed Game Optimization, MPO, Animations, Transparency, Hibernation (`hiberfil.sys`), SysMain, Search Indexing, Background Apps, Live Power Plan Selector, **Instant RAM Trim**, and **GPU Driver Restart**.
   - **69 Tweaks & Profiles:** Standard / Minimal / Advanced presets, live `✓ Applied` badges, JSON Import/Export, O&O ShutUp10++, and 35+ live system preferences.
   - **App Store (240+):** WinGet / Chocolatey batch install/update/uninstall, `#FOSS` filter, and live `github.com/edizdar` **My Apps** catalog.
   - **Config, Services & 42+ Tools:** DISM component removal, Windows Update profiles, **Wintoys-style Services Manager**, 6 system repairs, **God Mode**, and 42+ built-in Windows tools.
   - **Custom Win11 ISO / USB Creator:** Build a bloat-free, TPM/Microsoft-account-bypassed custom Windows 11 ISO or GPT/FAT32 bootable USB drive.
2. **Deep Uninstaller & Cleaner (`CleanSweep` Engine):**
   - **Uninstaller:** Lists Win32/MSI, Microsoft Store (MSIX), Scoop, and Chocolatey apps with real icons; single/batch uninstall, **Force Uninstall**, **Hunter Mode**, 34 built-in AppX manager, and browser extensions.
   - **Atomic Quarantine (Undo):** Backs up deleted files, folders, and registry keys as ZIP + typed `.reg` files; one-click restore and System Restore Point creation.
   - **Deep Cleaner & Expert Tools:** 9-category junk/cache/shader cleaner, 7-category registry cleaner, `DriverStore`/WinSxS/SSD TRIM maintenance, DoD 1/3/7-pass File Shredder, driverless Install Tracer, and Community Rules (`data/rules/*.json`).
3. **Windows 11 Feature Studio (`WinFeatureLab` / `Albacore.ViVe`):**
   - Built-in `Albacore.ViVe` engine requiring no external binaries, plus a **17,000+ feature dictionary**.
   - 22 curated hidden features (*What does it do?*, *Where does it appear?*), Runtime/Boot/LKG state, JSON backup/restore, and WNF usage subscriptions.
4. **Live Network Traffic, Firewall & LAN (`NetScope` Native C# Engine):**
   - Zero-Python 100% native C# live bandwidth chart (60s), **WinVerifyTrust + Windows Catalog (.cat)** digital signature verification, **GeoIP** enrichment, and one-click **TCP Connection Termination** (`SetTcpEntry`).
   - **COM (`HNetCfg.FwPolicy2`) Firewall:** Instant app/IP blocking and rule toggling.
   - **Local Network (LAN) & Port Scanner:** Parallel Ping + `SendARP`, 268+ MAC OUI vendor database, HTTP/TCP banner grabbing, and one-click **HTTP/SMB/RDP/SSH** connectors; built-in Ping, DNS Lookup, Traceroute, and 8-provider **DNS/DoH** switcher.

### Step-by-Step Usage
1. Download the portable package from **Releases** or build from source.
2. Run `WinCoreStudio.exe` (launches in standard mode; prompts for Administrator elevation with one click when performing system-modifying actions).
3. Switch between **Dashboard**, **Optimize & Tweaks**, **Uninstaller**, **Feature Studio**, and **Network Traffic** from the left sidebar; toggle **TR / EN**, **Dark / Light Theme**, and **Easy / Expert Mode** anytime from the top bar.

### CLI Usage (`wincore.exe`)
```powershell
wincore --version
wincore list --source win32 --json
wincore features lkg
wincore net interfaces
wincore opt hardware
wincore opt tweaks
```

### Build & Test from Source
Requirements: **Windows 10/11 (x64)** and **.NET 10 SDK**.
```powershell
dotnet build WinCoreStudio.sln -c Release
dotnet test WinCoreStudio.sln -c Release --no-build
dotnet publish src\WinCore.App\WinCore.App.csproj -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o publish
```

### License
MIT License — Copyright © 2026 **Erol Dizdar** ([https://www.eroldizdar.tr](https://www.eroldizdar.tr)). See [LICENSE](LICENSE).
