# WinCore Studio — Kullanım Rehberi (Türkçe)

**Sürüm:** `v1.1.6` | **Platform:** Windows 10/11 (x64) | **Gereksinim:** .NET 10 Desktop Runtime

## 1. Kurulum ve Çalıştırma
1. [Releases](https://github.com/edizdar/WinCoreStudio/releases/tag/v1.1.6) sayfasından `WinCoreStudio-v1.1.6-windows-x64.exe` veya `WinCoreStudio-v1.1.6-windows-x64-portable.zip` dosyasını indirin.
2. `WinCoreStudio.exe` dosyasını çalıştırın. Uygulama standart kullanıcı yetkisiyle açılır; sistem değişikliği gerektiren işlemlerde tek tıkla Yönetici izni ister.
3. **Portable Mod:** `WinCoreStudio.exe` yanına boş bir `portable.flag` dosyası koyarsanız ayarlar, günlükler ve karantina yerel `data\` klasöründe saklanır.

![Dashboard Dark TR](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/01-dashboard-dark-tr.png)

## 2. Üst Araç Çubuğu ve Kısayollar
- **Sol Menü Aç/Kapat (☰):** Dar ekranlarda menüyü gizleyip genişletir.
- **Kolay / Uzman Modu:** Öğütücü, kurulum izleyici ve ViVe abonelikleri gibi ileri düzey sekmeleri gösterir/gizler.
- **Avcı Modu (◎):** Çalışan herhangi bir pencerenin üzerine sürükleyerek veya `.exe` bırakarak zorla kaldırma başlatır.
- **TR / EN & Koyu / Açık Tema:** Anında geçiş yapılır ve tercih kaydedilir.
- **Konsol:** Canlı işlem günlüğünü açar/kapatır.
- **`F5`:** Aktif ekranı yeniler.

## 3. Ana Modüller
### Sağlık & Gizlilik Merkezi
- **Tek Tık Sağlık Kontrolü:** Çöp dosya, kayıt defteri, başlangıç yükü, güvenlik ilkeleri ve disk boş alanını `0–100` puanla değerlendirir; seçili öğeleri tek tıkla onarır.
- **Gizlilik İzleri & Hosts:** Son kullanılan dosyalar, Jump Lists, Explorer küçük resim önbelleği ve WER raporlarını temizler; yedekli ve geri alınabilir `hosts` telemetri engeli uygular.

### Donanım & Derin Donanım Raporu
- **Donanım & Sağlık:** Canlı OS, CPU, RAM, akıllı GPU, Pil Sağlığı HTML raporu, BIOS/TPM/Secure Boot ve fiziksel disk S.M.A.R.T. durumu.
- **Derin Donanım:** Windows 11 derleme, ürün kimliği, CPU komut setleri (`SSE`/`AVX2`/`AES-NI`), RAM modül slot/hız/tür, `pagefile.sys`, GPU PCI/VRAM, disk aşınma/çalışma saati/sıcaklık, isteğe bağlı ACPI sıcaklık (`°C`/`°F`) ve tek tık **HTML Sistem Raporu**.

### Performans & İnce Ayar
![Optimize Dark TR](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/02-optimize-dark-tr.png)
- 12 performans/oyun anahtarı (HAGS, VBS/HVCI, Hızlı Başlatma, Oyun Modu, MPO vb.), canlı güç planı seçici, **Anlık RAM Temizle**, **GPU Sürücüsünü Yenile**, **Explorer Yenile**, **DNS Temizle** ve 69 Windows ince ayarı.

### Program Kaldırıcı & Karantina
![Uninstaller Dark TR](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/03-uninstaller-dark-tr.png)
- Win32/MSI, Microsoft Store (MSIX), Scoop ve Chocolatey programlarını listeler; tekli/toplu/zorla kaldırma ve tarayıcı eklentisi temizliği sunar.
- Silinen tüm kalıntılar ve kayıt defteri anahtarları **Geri Al (Karantina)** altında ZIP + tipli `.reg` olarak yedeklenir.

### Disk & Dosya Araçları
- **Disk Alanı Analizi:** Alt klasör boyutları ve en büyük dosyaları listeler.
- **Yinelenen Dosyalar:** Boyut → kısmi SHA-256 → tam SHA-256 aşamalı güvenli kopya bulma ve karantinalı silme.
- **Kilit Açıcı:** Dosyayı kilitleyen işlemleri (`RestartManagerHelper`) gösterir.
- **Boş Alan Silici / Disk Doktoru / Defrag / ADS:** 1 geçişli boş alan silme (SSD ömür uyarılı), `chkdsk /scan`, `defrag /A|/O` ve NTFS gizli akış tarayıcı.
- **AES-256-GCM & Böl/Birleştir:** Parolalı dosya şifreleme/çözme ve 50 MB parçalara bölme/birleştirme.

### Sistem Yöneticileri & Otomatik Bakım
- Tam işlem yöneticisi (sonlandır/öncelik/askıya al), sağ tık bağlam menüsü, kırık `.lnk` kısayol tarayıcı, dosya ilişkileri, yazı tipleri, çökme/BSOD analizi (`Get-WinEvent` + Minidump), önyükleme süresi (Event ID 100), geri yükleme noktaları, güç zaman aşımları, benchmark ve masaüstü simge yedeği.
- Otomatik bakım eşikleri, kapatma/yeniden başlatma zamanlayıcısı ve tarayıcı bildirim izinleri.

### Windows 11 Özellik Stüdyosu (ViVe) & Ağ / LAN
![Features Dark TR](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/04-features-dark-tr.png)
![Network Dark TR](https://raw.githubusercontent.com/edizdar/WinCoreStudio/main/docs/screenshots/05-network-dark-tr.png)

## 4. Uygulama İçi Güncelleme & Ayar Yedeği
- **Hakkında & Ayarlar** ekranında ayarlarınızı JSON olarak yedekleyip geri yükleyebilirsiniz.
- Yeni sürüm bulunduğunda GitHub'a yönlendirme olmadan doğrudan uygulama içinden indirip uygulayabilirsiniz.

## 5. CLI Kullanımı (`wincore.exe`)
```powershell
wincore --version
wincore list --source win32 --json
wincore features lkg
wincore net interfaces
wincore opt hardware
wincore opt tweaks
```
