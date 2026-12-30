# Değişiklik Günlüğü (Changelog)

**SandDPI** projesindeki tüm önemli sürüm değişiklikleri bu dosyada kayıt altına alınır.
Yeni sürümler [GitHub Releases](https://github.com/SandL0J/SandDPI/releases) üzerinden yayımlanır ve uygulama içi güncelleyici ile doğrudan indirilebilir.

---

## [2.0.0] — 2026-12-25

### Arayüz ve Deneyim
- **Yeni sade ana pencere (`440×520`):** Sabit boyutlu, görsel karmaşadan arındırılmış ana ekran, ayrı **Ayarlar** (`Genel`, `Bağlantı`, `Siteler`, `Gelişmiş`) ve **Sorun Gider** (`Bağlantı Kontrolü`, `DNS Hız Testi`, `Canlı Günlük`) pencereleri ile düz geometrik vektör uygulama simgesi.
- **Tek tıkla ilk kurulum:** İlk açılışta yaklaşık 10 saniyelik **`Otomatik Kur ve Bağlan`** akışı, birleşik **`Bağlan` / `Bağlantıyı Kes`** eylemleri ve varsayılan **`Tüm siteler`** kapsamı (`Discord ve Roblox` ve `Özel liste` seçenekleriyle).
- **Sıfır arayüz donması:** Motor başlatma/durdurma, zamanlanmış görev (`schtasks`), ağ kontrolleri ve ping sorguları UI iş parçacığından ayrıldı; `WS_EX_COMPOSITED` kaldırıldı; genel kısayollar (`Ctrl+Shift+D` / `O`) ve mini ping çubuğu `Ayarlar > Gelişmiş` altına isteğe bağlı taşındı.

### Motor ve Ağ Düzeltmeleri
- **P0 kararlılık düzeltmeleri:** Beklenmedik `PacketLoop` çıkışında WinDivert tutamacının güvenli kapatılması ve hata bildirimi; DoH eşzamanlı istek sınırının 64'e yükseltilmesi ve başarısızlıkta sessiz düşürme yerine anında UDP/SERVFAIL geri dönüşü; captive portal ve özel/VPN DNS muafiyetleri; IPv6 UDP/53 sessiz düşürme takılması yerine anında yanıt üretimi; standart profillerde yanlış pozitif üreten pasif DPI HTTP 302 engellemesinin varsayılan olarak kapatılması; oyunları etkilememek için süreç önceliğinin `Normal` tutulması.
- **Gerçek dünya DPI iyileştirmeleri:** Post-Quantum TLS 1.3 (parçalanmış ClientHello) bağlantılarında `Özel liste` modunda fail-open güvenliği; Türkiye CDN düğümlerine göre sıkılaştırılmış Auto-TTL sınırları; `Superonline` için `datanoack` destekli sahte paket iyileştirmesi ve AdGuard DoH varsayılanı; genişletilmiş Discord RTC UDP port aralığı (`>= 19294`); yeni **Vodafone Fiber / Net** ISS hazır ayarı; genişletilmiş banka, e-Devlet ve anti-cheat muafiyet listesi.
- **≤12 saniyelik 3 aşamalı Otomatik Ayar (Auto-Tuner):** Faz 0 çevrimdışı / captive portal / engelsiz erişim kontrolü, Faz 1 paralel UDP-53 / Port 5353 / DoH DNS yönlendirme tespiti, Faz 2 kullanıcı kapsamını değiştirmeden 4 kademeli hızlı tarama ve `<200 ms` iptal tepkisi.

### Kurulum, Kurtarma ve Güvenilirlik
- **Inno Setup kurucusu (`SandDPI-v2.0.0-setup.exe`):** ZIP çıkarma hatalarını önleyen resmi Windows kurucusu, Başlat Menüsü kısayolları ve `--uninstall-cleanup` destekli temiz Windows kaldırma.
- **Birleşik `ResetNetworkState` (`Ağı Sıfırla` & `Temiz Kaldırma`):** Takılı WinDivert sürücülerini durdurur, Windows DNS önbelleğini temizler, eski sistem kayıt değişikliklerini geri alır ve tam kaldırmada zamanlanmış görev ile uygulama verilerini temizler.
- **CGNAT uyumlu AutoUpdater:** GitHub API hız sınırına takılmamak için önce `releases/latest` yönlendirmesini okur, `DataContractJsonSerializer` ile güvenli ayrıştırma yapar, sürücü/liste dosyalarını güncelleyip `.old` yedekleriyle güvenli geri alma sağlar.
- **Gizlilik güçlendirmeli destek raporları:** Özel DoH URL belirteçleri (NextDNS, ControlD vb.) ve `[TLS-SNI]` ziyaret edilen alan adları destek raporu dışa aktarımında otomatik maskelenir.
- **Çakışma ve liste düzeltmeleri:** `ServiceController.GetDevices()` ile takılı sürücü ve aktif VPN tüneli tespiti; `CountryPacks` içinde satır içi `#` yorum temizleme ve yineleme giderme.

---

## [v1.5.5] — 2026-12-14

### ✨ Yeni Özellikler
- **Tek Tık Güncelleyici:** Uygulama içinden GitHub Releases sürüm kontrolü, indirme ve SHA-256 bütünlük doğrulaması ile otomatik güncelleme desteği eklendi.
- **ISS Hızlı Ayar Profilleri:** Türkiye'deki popüler internet servis sağlayıcıları (**Superonline Fiber**, **Türk Telekom**, **TurkNet**, **Kablonet**) için önceden optimize edilmiş tek tık DPI + DNS + QUIC profilleri eklendi.
- **Avrupa Dışı Roblox Bölge Engelleyici:** Roblox `AS22697` (`128.116.0.0/16`) UDMUX oyun sunucularında Avrupa dışındaki yüksek pingli bölgeleri engelleyip yalnızca **Frankfurt, Amsterdam, Londra, Varşova ve Paris** sunucularına bağlanma seçeneği eklendi.
- **TR / EN Dil Desteği:** Tüm arayüz, sihirbaz ve bildirim metinleri için anında Türkçe / İngilizce dil geçişi eklendi.

### 🔧 İyileştirmeler
- `settings.json` taşınabilir yapılandırmasına bölge engelleyici (`BlockNonEuRobloxServers`) ve dil (`Language`) tercihleri eklendi.
- GitHub Actions `Build & Release` hattı üzerinden otomatik paketleme (`win64.zip`) ve `SHA256SUMS.txt` üretimi sağlandı.

---

## [v1.5.0] — Önceki Temel Sürüm

### ✨ Öne Çıkanlar
- **6 Kademeli En Hafif-Önce Sihirbazı:** Önce `%0 hız etkili` kademeleri deneyip çalışan ilk ayarda duran otomatik ağ profili bulucu.
- **Banka, e-Devlet & Anti-Cheat Koruması:** `turkiye.gov.tr`, 11 Türk bankası, Valorant (Vanguard), EasyAC, BattlEye, Steam ve Epic trafiğini otomatik muaf tutma.
- **Discord Ses (RTC) 2x UDP Desync:** Oyun UDP trafiğine dokunmadan `RTC Connecting` takılmalarını çözme.
- **5'li Yedekli Şifreli DoH Proxy:** Cloudflare, AdGuard, Google ve OpenDNS arasında sıcak önbellekli kesintisiz geçiş.
- **Dinamik Sahte TLS & Mid-SNI:** Her bağlantıda farklı meşru alan adı ve kaydırılmış SNI bölmesi.
- **Sessiz Oyun Modu & Ağ Hafızası:** Roblox ön plandayken arka plan taramalarını durdurma, ağa özel profil kaydetme, Basit/Gelişmiş görünüm ve oyun içi şeffaf mini ping çubuğu (`Ctrl+Shift+O`).

---

<!-- Yeni sürüm eklerken aşağıdaki şablonu en üste kopyalayın:
## [X.Y.Z] — YYYY-AA-GG

### Yeni Özellikler
- ...

### İyileştirmeler
- ...

### Hata Düzeltmeleri
- ...
-->
