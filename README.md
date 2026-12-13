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

[Türkçe](#-türkçe) | [English](#-english)

## Ekran Görüntüleri / Screenshots

| Genel Bakış (Koyu Tema - TR) | Dashboard (Light Theme - EN) |
|---|---|
| ![Dashboard Dark TR](docs/screenshots/01-dashboard-dark-tr.png) | ![Dashboard Light EN](docs/screenshots/07-dashboard-light-en.png) |

| Performans & İnce Ayar (Wintoys + WinUtil) | Program Kaldırıcı (CleanSweep Motoru) |
|---|---|
| ![Optimize Dark TR](docs/screenshots/02-optimize-dark-tr.png) | ![Uninstaller Dark TR](docs/screenshots/03-uninstaller-dark-tr.png) |

| Özellik Stüdyosu (Albacore.ViVe) | Canlı Ağ Trafiği & İmza (NetScope Native) |
|---|---|
| ![Features Dark TR](docs/screenshots/04-features-dark-tr.png) | ![Network Dark TR](docs/screenshots/05-network-dark-tr.png) |

---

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

## 🇬🇧 English

### What is WinCore Studio?
**WinCore Studio** unifies four complementary Windows projects (**WinUtil-TR**, **CleanSweep**, **WinFeatureLab**, and **NetScope**) along with **Wintoys**-style system utilities into a single **100% native .NET 10 WPF** desktop application and unified `wincore.exe` CLI.

### Key Modules
- **Optimization & Hardware (`WinUtil-TR` + `Wintoys`):** Live OS/CPU/RAM/GPU/Battery Health/S.M.A.R.T. telemetry, 12 Gaming & Performance boost switches, Power Plan selector, instant RAM trim, GPU driver reset, 69 tweaks & presets, 240+ WinGet/Chocolatey app installer, live `github.com/edizdar` My Apps catalog, interactive Windows Services Manager, 42+ Windows tools, Update Profiles, and Custom Windows 11 ISO/USB Creator.
- **Deep Uninstaller & Cleaner (`CleanSweep`):** Win32/MSIX/Scoop/Chocolatey uninstaller with real icons, batch & forced uninstall, Hunter Mode, 34 built-in AppX manager, browser extensions, 9-category junk/cache/shader cleaner, 7-category registry cleaner, DoD file shredder, driverless install tracer, and atomic ZIP+`.reg` Quarantine rollback.
- **Windows 11 Feature Studio (`WinFeatureLab` / `Albacore.ViVe`):** Standalone native `Albacore.ViVe` engine with a 17,000-entry dictionary, 22 curated features, LKG status/repair, and JSON backup/restore.
- **Live Network & LAN Analyzer (`NetScope` Native C#):** Zero-Python real-time bandwidth monitor (60s chart), `WinVerifyTrust` + Catalog digital signature verification, GeoIP enrichment, one-click TCP socket termination (`SetTcpEntry`), instant COM (`HNetCfg.FwPolicy2`) Firewall rules, async Ping+`SendARP` LAN/port scanner with 1-click HTTP/SMB/RDP/SSH connectors, and 1-click DNS/DoH switcher.

### Build & Test from Source
Requirements: **Windows 10/11 (x64)** and **.NET 10 SDK**.
```powershell
dotnet build WinCoreStudio.sln -c Release
dotnet test WinCoreStudio.sln -c Release --no-build
dotnet publish src\WinCore.App\WinCore.App.csproj -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o publish
```

## Lisans / License
MIT License — Copyright © 2026 **Erol Dizdar** ([https://www.eroldizdar.tr](https://www.eroldizdar.tr)). See [LICENSE](LICENSE).
