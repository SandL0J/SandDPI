<p align="right">
  <strong>Türkçe</strong> &nbsp;|&nbsp; <a href="README.en.md">English</a>
</p>

# SandDPI

Windows 10/11 (x64) için açık kaynaklı, VPN gerektirmeyen DPI ve DNS bağlantı aracı.

[![Son Sürüm](https://img.shields.io/github/v/release/SandL0J/SandDPI?style=flat-square&label=S%C3%BCr%C3%BCm&color=10B981)](https://github.com/SandL0J/SandDPI/releases/latest)
[![Derleme](https://img.shields.io/github/actions/workflow/status/SandL0J/SandDPI/release.yml?style=flat-square&label=Derleme)](https://github.com/SandL0J/SandDPI/actions/workflows/release.yml)
![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-475569?style=flat-square)
[![Lisans](https://img.shields.io/badge/Lisans-GPL--3.0-475569?style=flat-square)](LICENSE)

[Son Sürümü İndir](https://github.com/SandL0J/SandDPI/releases/latest) · [Kurulum](#kurulum) · [Kullanım](#kullanim) · [Kaynak Koddan Derleme](#derleme) · [Değişiklik Günlüğü](CHANGELOG.md)

---

<a id="nedir"></a>
## Nedir?

**SandDPI**, internet servis sağlayıcılarının uyguladığı DPI (Derin Paket İnceleme) ve DNS kısıtlamalarını VPN kullanmadan aşmak için geliştirilmiş, süreç içi WinDivert 2.2 tabanlı yerel bir Windows uygulamasıdır. Harici `.cmd` veya `.bat` betikleriyle uğraşmadan tek bir sade pencereden yönetilir.

- **VPN değildir:** Trafiği uzak sunuculardan geçirmez, IP adresinizi değiştirmez ve indirme/oyun gecikmesine ekstra tünel yükü eklemez.
- **Hızlı ilk kurulum (~10 saniye):** 3 aşamalı otomatik ayar, ağ erişimini ve DNS yönlendirmesini kontrol edip hattınızda çalışan en hafif yöntemi otomatik seçer.
- **Güvenli varsayılan muafiyet:** Varsayılan kapsam **Tüm siteler** olarak gelir; `lists/exclude_whitelist.txt` sayesinde bankalar, e-Devlet servisleri ve anti-cheat/oyun istemcileri (Valorant, EasyAC, BattlEye, Steam, Epic vb.) müdahale dışı bırakılır.
- **Hazır ISS profilleri ve şifreli DNS (DoH):** Superonline Fiber, Türk Telekom, Vodafone Fiber / Net, TurkNet ve Kablonet için hazır ayarların yanında Cloudflare, AdGuard, Google ve OpenDNS destekli şifreli DoH veya Port 5353 DNS seçenekleri sunar.
- **Ağı Sıfırla ve temiz kaldırma:** Tek tıkla WinDivert sürücüsünü ve Windows DNS önbelleğini sıfırlayan kurtarma aracı ile sistemde kalıntı bırakmayan temiz kaldırma desteği içerir.
- **Genişletilebilir ülke listeleri:** `lists/countries/` klasörüne eklenen `.txt` alan adı listeleri `Ayarlar > Siteler` altında otomatik görünür.

---

<a id="kurulum"></a>
## Kurulum

### Önerilen: Windows Kurucusu (`SandDPI-v2.0.0-setup.exe`)

Günlük kullanım için [Releases](https://github.com/SandL0J/SandDPI/releases/latest) sayfasından **`SandDPI-v2.0.0-setup.exe`** kurucusunu indirip çalıştırın.

- ZIP içinden yanlış çalıştırma sorunlarını ortadan kaldırır.
- Başlat Menüsü kısayolu ve isteğe bağlı Windows ile otomatik başlatma görevi ekler.
- Windows Ayarlar / Program Kaldır üzerinden sürücü ve görev kalıntılarını temizleyen düzgün bir kaldırma (`--uninstall-cleanup`) sunar.

### Alternatif: Taşınabilir ZIP (`SandDPI-v2.0.0-win64.zip`)

Kurulumsuz kullanmak isterseniz [Releases](https://github.com/SandL0J/SandDPI/releases/latest) sayfasından **`SandDPI-v2.0.0-win64.zip`** arşivini indirin, tüm dosyaları boş bir klasöre çıkarın ve `SandDPI.exe` dosyasını çalıştırın.

> Her sürümün SHA-256 doğrulama özetleri [Releases](https://github.com/SandL0J/SandDPI/releases/latest) sayfasındaki `SHA256SUMS.txt` dosyasında yayımlanır.

---

<a id="kullanim"></a>
## Kullanım

1. **SandDPI** uygulamasını açın ve yönetici (UAC) iznini onaylayın.
2. İlk açılışta **`Otomatik Kur ve Bağlan`** düğmesine tıklayın. Yaklaşık 10 saniye içinde hattınız için çalışan en hafif ayar seçilir ve bağlantı açılır. *(İsterseniz bu adımı atlayıp varsayılan ayarlarla devam edebilirsiniz.)*
3. Ana ekranda **`Bağlan`** / **`Bağlantıyı Kes`** düğmesiyle bağlantıyı yönetin. Kapsam seçicisinden **`Tüm siteler`** *(varsayılan)*, **`Discord ve Roblox`** veya **`Özel liste`** arasında geçiş yapabilirsiniz.
4. Erişim veya DNS sorunu yaşarsanız alt çubuktaki **`Sorun Gider`** penceresinden bağlantı kontrolü ve DNS hız testi çalıştırabilir, ya da **`Ağı Sıfırla`** ile WinDivert sürücüsünü ve DNS önbelleğini sıfırlayabilirsiniz.

### İsteğe Bağlı Araçlar (`Ayarlar > Gelişmiş`)

Günlük ekranı sade tutmak için aşağıdaki özellikler varsayılan olarak kapalı gelir ve `Ayarlar > Gelişmiş` altından isteğe bağlı olarak açılabilir:

- **Genel kısayollar:** `Ctrl + Shift + D` bağlantıyı açıp kapatır; `Ctrl + Shift + O` oyun içi mini ping çubuğunu açıp kapatır.
- **Oyun içi mini ping çubuğu:** Tıklama geçiren küçük gecikme ve sunucu göstergesi.
- **Özel bypass teknikleri ve deneysel Roblox bölge engelleyici:** Manuel ince ayar yapmak isteyen kullanıcılar için ek denetimler.

> Antivirüs yazılımı `WinDivert64.sys` için yanlış uyarı verirse `Ayarlar > Gelişmiş > Antivirüs İstisna Rehberi` ekranındaki adımları izleyebilirsiniz. SandDPI antivirüs ayarlarınıza kendi başına müdahale etmez.

---

<a id="derleme"></a>
## Kaynak Koddan Derleme

Bu depo yalnızca kaynak kod içerir (`.exe`, `.dll` veya `.sys` ikili dosyaları barındırmaz). Windows 10/11 ile yerleşik gelen `.NET Framework 4.x x64` derleyicisiyle ek araç kurmadan derleyebilirsiniz:

```cmd
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /target:winexe /platform:x64 /optimize+ /utf8output ^
  /win32manifest:src\app.manifest /win32icon:src\app.ico ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.ServiceProcess.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Runtime.Serialization.dll ^
  /out:SandDPI.exe ^
  src\*.cs
```

Kendi derlediğiniz `SandDPI.exe` dosyasını çalıştırmak için resmi açık kaynak [WinDivert 2.2.2](https://github.com/basil00/WinDivert/releases/tag/v2.2.2) arşivinden `x64\WinDivert.dll` ve `x64\WinDivert64.sys` dosyalarını `SandDPI.exe` yanına yerleştirmeniz yeterlidir.

---

## Lisans

SandDPI, [GPL-3.0](LICENSE) lisansı altında açık kaynak olarak geliştirilmektedir.
Üçüncü parti ağ sürücüsü (**WinDivert 2.2.2**, LGPL-3.0 / GPL-2.0) bildirimleri [licenses/THIRD-PARTY-NOTICES.txt](licenses/THIRD-PARTY-NOTICES.txt) ve [licenses/LICENSE-windivert.txt](licenses/LICENSE-windivert.txt) dosyalarında yer alır.
