using System;
using System.Collections.Generic;
using System.Globalization;

namespace SandDPI
{
    public static class L
    {
        private static volatile string _currentLanguage = "tr";

        private static readonly Dictionary<string, string> TrStrings = CreateTrStrings();
        private static readonly Dictionary<string, string> EnStrings = CreateEnStrings();

        public static string CurrentLanguage
        {
            get { return _currentLanguage; }
        }

        public static bool IsEnglish
        {
            get { return string.Equals(_currentLanguage, "en", StringComparison.OrdinalIgnoreCase); }
        }

        public static void SetLanguage(string lang)
        {
            if (!string.IsNullOrWhiteSpace(lang) &&
                lang.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                _currentLanguage = "en";
            }
            else
            {
                _currentLanguage = "tr";
            }
        }

        public static string T(string key, string trFallback)
        {
            if (string.IsNullOrEmpty(key))
            {
                return trFallback ?? string.Empty;
            }

            string value;
            if (IsEnglish)
            {
                if (EnStrings.TryGetValue(key, out value))
                {
                    return value;
                }
            }
            else
            {
                if (TrStrings.TryGetValue(key, out value))
                {
                    return value;
                }
                if (!string.IsNullOrEmpty(trFallback))
                {
                    return trFallback;
                }
            }

            if (!string.IsNullOrEmpty(trFallback))
            {
                return trFallback;
            }

            if (TrStrings.TryGetValue(key, out value))
            {
                return value;
            }

            return key;
        }

        public static string T(string key)
        {
            return T(key, null);
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key, null);
            if (args == null || args.Length == 0)
            {
                return fmt;
            }
            try
            {
                return string.Format(CultureInfo.CurrentCulture, fmt, args);
            }
            catch (FormatException)
            {
                return fmt;
            }
        }

        public static string FWithFallback(string key, string trFallbackFormat, params object[] args)
        {
            string fmt = T(key, trFallbackFormat);
            if (args == null || args.Length == 0)
            {
                return fmt;
            }
            try
            {
                return string.Format(CultureInfo.CurrentCulture, fmt, args);
            }
            catch (FormatException)
            {
                return fmt;
            }
        }

        public static string ProfileShortName(DpiMode mode)
        {
            switch (mode)
            {
                case DpiMode.ZeroStutterAutoTtl:
                    return T("profile.autottl.short");
                case DpiMode.PureFragmentation:
                    return T("profile.purefrag.short");
                case DpiMode.ClassicFixedTtl5:
                    return T("profile.ttl5.short");
                case DpiMode.FilteredRobloxDiscord:
                    return T("profile.filtered.short");
                case DpiMode.SuperonlineBadSeq:
                    return T("profile.badseq.short");
                case DpiMode.Custom:
                    return T("profile.custom.short");
                default:
                    return T("profile.autottl.short");
            }
        }

        public static string ProfileDisplayName(DpiMode mode)
        {
            switch (mode)
            {
                case DpiMode.ZeroStutterAutoTtl:
                    return T("profile.autottl.display");
                case DpiMode.PureFragmentation:
                    return T("profile.purefrag.display");
                case DpiMode.ClassicFixedTtl5:
                    return T("profile.ttl5.display");
                case DpiMode.FilteredRobloxDiscord:
                    return T("profile.filtered.display");
                case DpiMode.SuperonlineBadSeq:
                    return T("profile.badseq.display");
                case DpiMode.Custom:
                    return T("profile.custom.display");
                default:
                    return T("profile.autottl.display");
            }
        }

        public static string ProfileTooltip(DpiMode mode)
        {
            switch (mode)
            {
                case DpiMode.ZeroStutterAutoTtl:
                    return T("profile.autottl.tip");
                case DpiMode.PureFragmentation:
                    return T("profile.purefrag.tip");
                case DpiMode.ClassicFixedTtl5:
                    return T("profile.ttl5.tip");
                case DpiMode.FilteredRobloxDiscord:
                    return T("profile.filtered.tip");
                case DpiMode.SuperonlineBadSeq:
                    return T("profile.badseq.tip");
                case DpiMode.Custom:
                    return T("profile.custom.tip");
                default:
                    return T("profile.autottl.tip");
            }
        }

        private static Dictionary<string, string> CreateTrStrings()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // =========================================================================
            // SandDPI v2.0 UI Strings (Clean, Direct, Zero Emojis, Zero Marketing)
            // =========================================================================
            d["v2.app.title"] = "SandDPI";
            d["v2.app.title_ver_fmt"] = "SandDPI v{0}";

            // Unified verbs & common actions
            d["v2.action.connect"] = "Bağlan";
            d["v2.action.disconnect"] = "Bağlantıyı Kes";
            d["v2.action.connecting"] = "Bağlanıyor...";
            d["v2.action.disconnecting"] = "Bağlantı kesiliyor...";
            d["v2.action.retry"] = "Tekrar Dene";
            d["v2.action.cancel"] = "İptal";
            d["v2.action.save"] = "Kaydet";
            d["v2.action.close"] = "Kapat";
            d["v2.action.ok"] = "Tamam";
            d["v2.action.change"] = "Değiştir";
            d["v2.action.apply"] = "Uygula";
            d["v2.action.back"] = "Geri";
            d["v2.action.continue"] = "Devam Et";

            // Onboarding
            d["v2.onboarding.title"] = "İlk kurulum (yaklaşık 10 saniye)";
            d["v2.onboarding.subtitle"] = "Bağlantınız için çalışan en hafif ayarı otomatik test edip seçelim.";
            d["v2.onboarding.primary_btn"] = "Otomatik Kur ve Bağlan";
            d["v2.onboarding.skip_btn"] = "Atla, varsayılanla devam et";
            d["v2.onboarding.running"] = "Bağlantınız test ediliyor...";
            d["v2.onboarding.offline"] = "İnternet bağlantısı algılanamadı. Bağlantınızı kontrol edip tekrar deneyin.";
            d["v2.onboarding.captive"] = "Wi-Fi giriş ekranı algılandı. Önce tarayıcıdan ağa giriş yapın, ardından tekrar deneyin.";
            d["v2.onboarding.no_block"] = "Bu ağda erişim engeli görünmüyor. Varsayılan hafif ayar hazır.";
            d["v2.onboarding.partial"] = "Kısmi erişim sağlandı. En iyi çalışan ayar uygulandı; sorun yaşarsanız Sorun Gider ekranını açın.";
            d["v2.onboarding.failed"] = "Otomatik kurulum çalışan bir ayar bulamadı. Antivirüs istisnasını kontrol edin veya varsayılanla devam edin.";
            d["v2.onboarding.done"] = "Kurulum tamamlandı.";

            // Home
            d["v2.home.status_off"] = "Bağlantı kapalı";
            d["v2.home.status_on"] = "Bağlı";
            d["v2.home.status_busy"] = "Bağlanıyor...";
            d["v2.home.sub_off"] = "Engelli sitelere erişmek için bağlanın.";
            d["v2.home.sub_on"] = "Engelli sitelere erişim açık";
            d["v2.home.reassurance"] = "Banka ve e-Devlet siteleri hariç";
            d["v2.home.refresh_tip"] = "Açık sayfalar açılmazsa tarayıcıyı yenile.";
            d["v2.home.scope_label"] = "Kapsam";
            d["v2.home.scope_all"] = "Tüm siteler";
            d["v2.home.scope_discord_roblox"] = "Discord ve Roblox";
            d["v2.home.scope_custom"] = "Özel liste";
            d["v2.home.autotune"] = "Otomatik Ayarla";
            d["v2.home.troubleshoot"] = "Sorun Gider";
            d["v2.home.reset_network"] = "Ağı Sıfırla";
            d["v2.home.settings"] = "Ayarlar";
            d["v2.home.change"] = "Değiştir";
            d["v2.home.active_profile_fmt"] = "{0} • {1}";
            d["v2.home.minimize_notice"] = "SandDPI sistem tepsisinde çalışmaya devam ediyor.";

            // Modes & DNS labels
            d["v2.mode.light"] = "Hafif";
            d["v2.mode.balanced"] = "Dengeli (Önerilen)";
            d["v2.mode.classic"] = "Klasik";
            d["v2.mode.superonline"] = "Tam Güç (Superonline)";
            d["v2.mode.custom"] = "Özel";

            d["v2.dns.auto"] = "Otomatik (Cloudflare)";
            d["v2.dns.cloudflare_udp"] = "Cloudflare (1.1.1.1)";
            d["v2.dns.cloudflare_doh"] = "Cloudflare Şifreli (DoH)";
            d["v2.dns.adguard_doh"] = "AdGuard Şifreli (DoH)";
            d["v2.dns.google_doh"] = "Google Şifreli (DoH)";
            d["v2.dns.opendns_5353"] = "OpenDNS (Port 5353)";
            d["v2.dns.adguard_5353"] = "AdGuard (Port 5353)";
            d["v2.dns.custom"] = "Özel DNS";

            // Settings (4 tabs)
            d["v2.settings.title"] = "Ayarlar";
            d["v2.settings.tab_general"] = "Genel";
            d["v2.settings.tab_connection"] = "Bağlantı";
            d["v2.settings.tab_sites"] = "Siteler";
            d["v2.settings.tab_advanced"] = "Gelişmiş";
            d["v2.settings.language"] = "Dil";
            d["v2.settings.autostart"] = "Windows ile otomatik başlat";
            d["v2.settings.minimize_to_tray"] = "Pencere kapatılınca sistem tepsisine küçült";
            d["v2.settings.hotkeys"] = "Genel kısayolları etkinleştir (Ctrl+Shift+D / O)";
            d["v2.settings.mode_label"] = "Bağlantı modu";
            d["v2.settings.dns_label"] = "DNS sunucusu";
            d["v2.settings.custom_dns_label"] = "Özel DNS (IPv4 veya IPv4:Port)";
            d["v2.settings.isp_label"] = "İnternet sağlayıcı hazır ayarı";
            d["v2.settings.block_quic"] = "QUIC (UDP 443) engelle, TCP kullan";
            d["v2.settings.auto_heal"] = "Ağ değişiminde bağlantıyı otomatik onar";
            d["v2.settings.use_whitelist"] = "Banka, e-Devlet ve anti-cheat sitelerini hariç tut";
            d["v2.settings.country_pack"] = "Ülke listesi";
            d["v2.settings.custom_list"] = "Özel site listesi";
            d["v2.settings.whitelist_list"] = "Hariç tutulan siteler";
            d["v2.settings.game_autostart"] = "Roblox veya Discord açılınca otomatik bağlan";
            d["v2.settings.mini_overlay"] = "Oyun içi mini ping çubuğu";
            d["v2.settings.eu_roblox_only"] = "Uzak Roblox sunucularını engelle (Deneysel)";
            d["v2.settings.export_settings"] = "Ayarları Dışa Aktar";
            d["v2.settings.import_settings"] = "Ayarları İçe Aktar";
            d["v2.settings.clean_uninstall"] = "Temiz Kaldırma Hazırla";

            // Diagnostics (3 tabs)
            d["v2.diag.title"] = "Sorun Gider";
            d["v2.diag.tab_check"] = "Bağlantı Kontrolü";
            d["v2.diag.tab_dns"] = "DNS Hız Testi";
            d["v2.diag.tab_log"] = "Canlı Günlük";
            d["v2.diag.run_check"] = "Kontrolü Başlat";
            d["v2.diag.run_dns"] = "Hız Testini Başlat";
            d["v2.diag.pick_fastest_dns"] = "En Hızlı DNS'i Seç";
            d["v2.diag.flush_dns"] = "DNS Önbelleğini Temizle";
            d["v2.diag.copy_log"] = "Günlüğü Kopyala";
            d["v2.diag.clear_log"] = "Temizle";
            d["v2.diag.export_report"] = "Destek Raporu Kaydet";
            d["v2.diag.log_empty"] = "Henüz günlük kaydı yok.";

            // Tray Menu
            d["v2.tray.open"] = "SandDPI'yı Aç";
            d["v2.tray.connect"] = "Bağlan";
            d["v2.tray.disconnect"] = "Bağlantıyı Kes";
            d["v2.tray.autotune"] = "Otomatik Ayarla";
            d["v2.tray.settings"] = "Ayarlar";
            d["v2.tray.troubleshoot"] = "Sorun Gider";
            d["v2.tray.reset_network"] = "Ağı Sıfırla";
            d["v2.tray.exit"] = "Çıkış";

            // Error Cards
            d["v2.err.driver_title"] = "Windows Güvenliği sürücüyü engellemiş olabilir";
            d["v2.err.driver_body"] = "WinDivert sürücü dosyaları eksik veya antivirüs tarafından engelleniyor. Uygulama klasörünü istisna listesine ekleyip tekrar deneyin.";
            d["v2.err.open_exclusion_guide"] = "İstisna Rehberini Aç";
            d["v2.err.try_again"] = "Tekrar Dene";
            d["v2.err.conflict_title"] = "Çakışan yazılım algılandı";
            d["v2.err.start_failed_title"] = "Bağlantı başlatılamadı";

            // Reset & Clean Uninstall
            d["v2.reset.title"] = "Ağı Sıfırla";
            d["v2.reset.confirm"] = "Bağlantı kesilecek, Windows DNS önbelleği temizlenecek ve WinDivert sürücüsü sıfırlanacak. Devam edilsin mi?";
            d["v2.reset.uninstall_title"] = "Temiz Kaldırma";
            d["v2.reset.uninstall_confirm"] = "Bu işlem bağlantıyı keser, otomatik başlatma görevini kaldırır, Windows ağ ayarlarını geri alır ve sürücü kalıntılarını temizler. Devam edilsin mi?";
            d["v2.reset.done"] = "Ağ sıfırlama tamamlandı.";
            d["v2.reset.uninstall_done"] = "Temiz kaldırma tamamlandı. Uygulama klasörünü artık güvenle silebilirsiniz.";

            // =========================================================================
            // Existing Keys (Preserved for Full Compatibility, All Emojis Removed)
            // =========================================================================

            // Window & Sidebar Navigation
            d["app.window_title_fmt"] = "SandDPI v{0}";
            d["nav.overview"] = "Genel Bakış";
            d["nav.speedtest"] = "DNS Hız Testi";
            d["nav.settings"] = "Ayarlar";
            d["nav.diagnostics"] = "Sorun Gider";
            d["sidebar.lang_btn"] = "Dil: TR";
            d["page.speedtest.title"] = "DNS Hız Testi";
            d["page.diagnostics.title"] = "Sorun Gider";
            d["overview.activity_title"] = "Canlı Günlük";
            d["overview.status_pill_ready"] = "Bağlantı kapalı";
            d["overview.status_pill_active"] = "Bağlı";
            d["bench.empty_state"] = "Henüz hız testi çalıştırılmadı. Ölçümü başlatmak için yukarıdaki düğmeye tıklayın.";
            d["diag.empty_state"] = "Bağlantı kontrolü, bölge pingi ve otomatik ayar sonuçları burada listelenir.";

            // Legacy 4 tab titles
            d["tab.log"] = "Canlı Günlük";
            d["tab.benchmark"] = "DNS Hız Testi";
            d["tab.settings"] = "Ayarlar ve Siteler";
            d["tab.diagnostics"] = "Sorun Gider";

            // Header & Hero Selectors
            d["header.title"] = "SandDPI";
            d["header.subtitle"] = "DPI ve DNS Bağlantı Aracı";
            d["header.profile"] = "Çalışma Profili:";
            d["header.profile_short"] = "Mod";
            d["header.scope_short"] = "Kapsam";
            d["header.dns"] = "DNS:";
            d["header.dns_short"] = "DNS";

            // Custom Profile & Target Scope
            d["profile.custom.short"] = "Özel";
            d["profile.custom.display"] = "Özel — Seçtiğiniz bypass tekniklerini kullanır";
            d["profile.custom.tip"] = "Gelişmiş ayarlarda işaretlediğiniz bypass tekniklerini uygular.";
            d["scope.all_traffic"] = "Tüm siteler";
            d["scope.roblox_only"] = "Sadece Roblox";
            d["scope.discord_only"] = "Sadece Discord";
            d["scope.roblox_discord"] = "Discord ve Roblox";
            d["scope.custom_list"] = "Özel liste";
            d["tip.cbo_scope"] = "Bağlantı yönteminin hangi sitelere uygulanacağını belirler.";

            // Settings Sub-Tabs & Custom Bypass Profile Builder
            d["settings.subtab.general"] = "Genel";
            d["settings.subtab.custom"] = "Gelişmiş Teknikler";
            d["custom.header"] = "Özel Bypass Teknikleri";
            d["custom.sub"] = "Mod olarak 'Özel' seçildiğinde aşağıdaki işaretli teknikler birlikte çalışır.";
            d["custom.copy_label"] = "Şablon Kopyala:";
            d["custom.copy.pure"] = "Hafif";
            d["custom.copy.balanced"] = "Dengeli";
            d["custom.copy.classic"] = "Klasik";
            d["custom.copy.badseq"] = "Tam Güç";
            d["custom.activate_btn"] = "Özel Profili Seç";
            d["custom.activated_log"] = "[ÖZEL PROFİL] Aktif mod 'Özel' olarak seçildi.";
            d["custom.copied_log_fmt"] = "[ÖZEL PROFİL] '{0}' şablonundaki teknikler kopyalandı.";
            d["custom.grp.tls"] = "TLS / SNI Parçalama";
            d["custom.grp.fake"] = "Sahte Paket (Fake / Desync)";
            d["custom.grp.http"] = "HTTP ve Pasif DPI Koruması";
            d["custom.grp.proto"] = "UDP ve Protokol Katmanı";
            d["custom.chk.tls_frag"] = "TLS ClientHello Parçalama (2'li Bölme)";
            d["custom.chk.tls_3way"] = "3'lü TLS Parçalama";
            d["custom.chk.reverse"] = "Ters Sıralı Gönderim (Out-of-Order)";
            d["custom.chk.mid_sni"] = "Mid-SNI Ortadan Bölme";
            d["custom.chk.rand_sni"] = "Rastgele SNI Kaydırma (±2 Bayt)";
            d["custom.chk.fake_autottl"] = "Auto-TTL Sahte Paket";
            d["custom.chk.fake_ttl5"] = "Sabit TTL=5 Sahte Paket";
            d["custom.chk.fake_badseq"] = "BadSeq Sahte Paket (Seq - 10000)";
            d["custom.chk.fake_chksum"] = "Bozuk Checksum (Wrong Chksum)";
            d["custom.chk.fake_dynamic"] = "Dinamik Sahte TLS Havuzu";
            d["custom.chk.fake_burst2x"] = "2x Çift Sahte Paket Gönderimi";
            d["custom.chk.http_host"] = "HTTP Host Başlığı Dönüşümü";
            d["custom.chk.http_frag"] = "HTTP (Port 80) İstek Parçalama";
            d["custom.chk.passive_dpi"] = "Pasif DPI Engelleme (Sahte 302 Düşür)";
            d["custom.chk.quic"] = "QUIC (UDP 443) Engelleme -> TCP";
            d["custom.chk.discord_rtc"] = "Discord Ses (RTC) UDP Desync";
            d["custom.chk.discord_multi"] = "Discord 2x Kısa-TTL Çoklu Desync";
            d["custom.chk.ipv6_dns"] = "IPv6 DNS Sızıntı Koruması";
            d["header.custom_dns"] = "Özel";
            d["header.custom_dns_btn"] = "Özel...";
            d["header.lang_toggle"] = "TR | EN";

            // Main Action & Mode Buttons (Unified Verbs)
            d["btn.start"] = "Bağlan";
            d["btn.stop"] = "Bağlantıyı Kes";
            d["btn.stop_connection"] = "Bağlantıyı Kes";
            d["btn.compact"] = "Basit Mod";
            d["btn.compact_mode"] = "Basit Mod";
            d["btn.advanced"] = "Gelişmiş";
            d["btn.background"] = "Tepsiye Küçült";
            d["btn.tray"] = "Tepsi";
            d["btn.wizard"] = "Otomatik Ayarla";
            d["btn.wizard_compact"] = "Otomatik Ayarla";

            // 5 Engine Profiles (DpiMode)
            d["profile.autottl.short"] = "Dengeli (Önerilen)";
            d["profile.autottl.display"] = "Dengeli (Önerilen) — Çoğu sağlayıcı için kararlı";
            d["profile.autottl.tip"] = "Türk Telekom, TurkNet, Kablonet ve benzeri sağlayıcılarda kararlı çalışır.";

            d["profile.purefrag.short"] = "Hafif";
            d["profile.purefrag.display"] = "Hafif — Sahte paketsiz yalnızca TLS parçalama";
            d["profile.purefrag.tip"] = "Ekstra paket göndermeden sadece TLS parçalama kullanır.";

            d["profile.ttl5.short"] = "Klasik";
            d["profile.ttl5.display"] = "Klasik — Sabit TTL=5 uyumluluk modu";
            d["profile.ttl5.tip"] = "Eski modemler veya Auto-TTL'nin çalışmadığı hatlar için uyumluluk ayarı.";

            d["profile.filtered.short"] = "Özel Liste";
            d["profile.filtered.display"] = "Özel Liste — Yalnızca listedeki sitelerde çalışır";
            d["profile.filtered.tip"] = "Yalnızca listedeki alan adlarına uygulanır; diğer trafiğe dokunmaz.";

            d["profile.badseq.short"] = "Tam Güç (Superonline)";
            d["profile.badseq.display"] = "Tam Güç — Superonline ve sıkı DPI filtreleri için";
            d["profile.badseq.tip"] = "Superonline gibi sıkı engelleme yapan sağlayıcılar için gelişmiş yöntem.";
            d["profile.max_shield.short"] = "Tam Güç + Şifreli DoH";

            // Built-in DNS Options
            d["dns.cloudflare"] = "Cloudflare (1.1.1.1)";
            d["dns.quad9"] = "Quad9 (9.9.9.9)";
            d["dns.adguard"] = "AdGuard (94.140.14.140)";
            d["dns.adguard_5353"] = "AdGuard (Port 5353)";
            d["dns.opendns_5353"] = "OpenDNS (Port 5353)";
            d["dns.doh_cloudflare"] = "Cloudflare Şifreli (DoH)";
            d["dns.doh_opendns"] = "OpenDNS Şifreli (DoH)";
            d["dns.doh_adguard"] = "AdGuard Şifreli (DoH)";
            d["dns.doh_google"] = "Google Şifreli (DoH)";
            d["dns.custom_fmt"] = "Özel DNS ({0})";

            // Status Badges & Common Status Labels
            d["status.running"] = "Bağlı";
            d["status.active_full"] = "Bağlı — Engelli sitelere erişim açık";
            d["status.running_compact"] = "Bağlı";
            d["status.stopped"] = "Bağlantı kapalı";
            d["status.starting"] = "Bağlanıyor...";
            d["status.stopping"] = "Bağlantı kesiliyor...";
            d["status.measuring"] = "Ölçülüyor...";
            d["status.waiting"] = "Bekleniyor";
            d["status.unreachable"] = "Erişim Yok";
            d["status.server_waiting"] = "Oyun Sunucusu: Yok";
            d["status.uptime"] = "Çalışma Süresi";
            d["status.uptime_fmt"] = "Çalışma Süresi: {0:00}:{1:00}:{2:00}";
            d["status.stopped_label"] = "Durum: Kapalı";
            d["common.ok"] = "Başarılı";
            d["common.failed"] = "Başarısız";
            d["common.on"] = "Açık";
            d["common.off"] = "Kapalı";

            // Telemetry & Overview Formats
            d["telemetry.ping_title"] = "Anlık Ping";
            d["telemetry.ping_sub_fmt"] = "DNS: {0} • Kayıp: %{1:0.0} • Tekrar: {2}";
            d["telemetry.ping_sub_init_fmt"] = "DNS: {0} • Kayıp: %0.0";
            d["telemetry.server_title"] = "Aktif Bağlantı";
            d["telemetry.server_warn_ping_fmt"] = "Uzak/Yüksek Ping: {0} ({1} ms)";
            d["telemetry.server_warn_fmt"] = "Uzak Sunucu: {0} ({1})";
            d["telemetry.server_ok_ping_fmt"] = "Oyun Sunucusu: {0} ({1} ms)";
            d["telemetry.server_ok_fmt"] = "Oyun Sunucusu: {0} ({1})";
            d["telemetry.profile_prefix"] = "Mod: ";
            d["telemetry.protect_title"] = "Koruma";
            d["telemetry.protect_exempt"] = "Banka ve e-Devlet hariç";
            d["telemetry.protect_active"] = "Bağlı";
            d["telemetry.protect_ready"] = "Banka ve e-Devlet siteleri hariç";
            d["telemetry.protect_running_fmt"] = "Bağlı • {0:N0} bağlantı";
            d["telemetry.protect_sub_fmt"] = "TLS: {0:N0} • DNS: {1:N0} • Muaf: {2:N0} • Engel: {3:N0}";
            d["overview.adv_show"] = "Gelişmiş ayarları göster";
            d["overview.adv_hide"] = "Gelişmiş ayarları gizle";
            d["hero.status_stopped"] = "Bağlantı kapalı";
            d["hero.status_running"] = "Engelli sitelere erişim açık";
            d["hero.quick_change"] = "Değiştir";
            d["hero.quick_hide"] = "Gizle";
            d["overview.wizard_link"] = "Otomatik Ayarla";
            d["overview.reassurance_exempt"] = "Banka ve e-Devlet siteleri hariç";
            d["overview.reassurance_active"] = "Banka ve e-Devlet siteleri hariç";
            d["telemetry.summary_title"] = "Bağlantı Özeti";
            d["telemetry.summary_ready"] = "Hazır";
            d["telemetry.summary_traffic_fmt"] = "Trafik: {0}";
            d["telemetry.summary_mode_fmt"] = "{0} • {1}";
            d["telemetry.dns_encrypted"] = "Şifreli DoH";
            d["telemetry.dns_standard"] = "Standart DNS";
            d["overview.quick_speedtest"] = "DNS Hız Testi";
            d["overview.live_log_show"] = "Canlı Günlük";
            d["overview.live_log_hide"] = "Canlı Günlüğü Gizle";
            d["overview.isp_strip_label"] = "ISS Hazır Ayar:";
            d["compact.profile_dns_fmt"] = "Mod: {0} • DNS: {1}";
            d["compact.metrics_fmt"] = "Ping: {0} • Kayıp: %{1:0.0} • Tekrar: {2}";
            d["compact.server_ping_fmt"] = "{0}Oyun Sunucusu: {1} ({2} ms)";
            d["compact.server_fmt"] = "{0}Oyun Sunucusu: {1}";
            d["compact.hint"] = "Ctrl+Shift+D: Bağlan/Kes • Ctrl+Shift+O: Mini Çubuk";

            // Log Toolbar
            d["log.clear"] = "Günlüğü Temizle";
            d["log.clear_short"] = "Temizle";
            d["log.flush_dns"] = "DNS Önbelleğini Yenile";
            d["log.flush_short"] = "Önbelleği Yenile";
            d["log.flushing_short"] = "Yenileniyor...";
            d["log.hint"] = "Bağlantı kayıtları burada görünür.";

            // ISP Presets
            d["isp.label"] = "ISS Hazır Ayar:";
            d["isp.select_placeholder"] = "Sağlayıcı Seçin...";
            d["isp.apply"] = "Uygula";
            d["isp.applied"] = "ISS ayarı uygulandı";

            // Region Lock & Country Packs
            d["region.lock_checkbox"] = "Uzak Roblox Sunucularını Engelle (Sadece Avrupa)";
            d["region.lock_tooltip"] = "Asya, Amerika ve Avustralya Roblox oyun sunucularını engelleyerek yalnızca Avrupa sunucularına bağlanmayı zorlar.";
            d["settings.chk.only_listed"] = "Sadece listedeki sitelerde uygula";
            d["tip.only_listed"] = "Açıkken seçili mod yalnızca listedeki alan adlarında çalışır.";
            d["country.label"] = "Ülke Listesi:";
            d["country.load_btn"] = "Paketi Yükle";
            d["country.folder_btn"] = "Klasörü Aç";
            d["country.loaded_log_fmt"] = "[ÜLKE PAKETİ] '{0}' yüklendi ({1} alan adı). Uygulamak için 'Kaydet'e basın.";
            d["country.empty"] = "(lists\\countries\\*.txt bulunamadı)";

            // Speed Test (DNS Benchmark & Auto-Tune)
            d["bench.start_btn"] = "Hız Testini Başlat";
            d["bench.running_btn"] = "Test Ediliyor...";
            d["bench.autotune_btn"] = "En Hızlı DNS'i Seç";
            d["bench.autotune_running_btn"] = "Ölçülüyor...";
            d["bench.summary_idle"] = "DNS sunucularının yanıt süresini ve ping değerini ölçün.";
            d["bench.summary_running"] = "DNS sunucuları test ediliyor...";
            d["bench.summary_autotune_running"] = "En düşük ping sunan DNS seçiliyor...";
            d["bench.summary_best_fmt"] = "En hızlı DNS: {0} ({1}) — {2}, {3}{4}";
            d["bench.summary_reachable"] = "erişim var";
            d["bench.summary_done"] = "Test tamamlandı.";
            d["bench.summary_empty"] = "Test sonucu alınamadı.";
            d["bench.summary_err_fmt"] = "Test hatası: {0}";
            d["bench.autotune_err_fmt"] = "DNS seçim hatası: {0}";
            d["bench.autotune_none"] = "Uygun DNS sunucusu bulunamadı.";
            d["bench.autotune_done_fmt"] = "Seçilen DNS: {0} ({1})";
            d["bench.col.provider"] = "Sağlayıcı";
            d["bench.col.server"] = "Sunucu Adresi";
            d["bench.col.domain"] = "Test Sitesi";
            d["bench.col.resolved_ip"] = "IP Adresi";
            d["bench.col.dns_ms"] = "Yanıt Süresi";
            d["bench.col.ping"] = "Ping";
            d["bench.col.jitter"] = "Dalgalanma";
            d["bench.col.status"] = "Durum";

            // Settings & Domain Editor
            d["settings.header"] = "Genel Ayarlar";
            d["settings.gaming_toggle_show"] = "Oyun Araçları (İsteğe Bağlı)";
            d["settings.gaming_toggle_hide"] = "Oyun Araçlarını Gizle";
            d["settings.auto_note"] = "IPv6 DNS sızıntı koruması ve sesli sohbet uyumluluğu otomatik etkindir.";
            d["settings.chk.autostart"] = "Windows açılınca otomatik başlat";
            d["settings.chk.gamemode"] = "Roblox veya Discord açılınca otomatik bağlan";
            d["settings.chk.gamemode_stop"] = "Roblox ve Discord kapanınca bağlantıyı kes";
            d["settings.chk.overlay"] = "Oyun içi mini ping çubuğu (Ctrl+Shift+O)";
            d["settings.chk.whitelist"] = "Banka, e-Devlet ve anti-cheat sitelerini hariç tut";
            d["settings.chk.quic"] = "Tarayıcı QUIC düzeltmesi (Önerilen)";
            d["settings.chk.autoheal"] = "Ağ değişiminde bağlantıyı otomatik onar";
            d["settings.chk.sound"] = "Kısayol ve durum değişikliklerinde sesli uyarı";
            d["settings.btn.tweaks_checking"] = "Windows Ağ Ayarları: Kontrol Ediliyor";
            d["settings.btn.tweaks_active"] = "Windows Ağ Ayarları: Aktif (Geri Al)";
            d["settings.btn.tweaks_apply"] = "Windows Ağ Ayarları: Uygula";
            d["settings.btn.tweaks_short"] = "Windows Ağ Ayarları";
            d["settings.btn.defender_guide"] = "İstisna Rehberini Aç";
            d["settings.btn.backup_export"] = "Ayarları Yedekle";
            d["settings.btn.backup_import"] = "Yedekten Yükle";

            d["domains.btn.blacklist"] = "Özel Liste";
            d["domains.btn.whitelist"] = "Hariç Tutulan Siteler";
            d["domains.btn.save"] = "Listeyi Kaydet";
            d["domains.btn.reload"] = "Yenile";
            d["domains.btn.quick_add"] = "Site Ekle";
            d["domains.presets_label"] = "Hazır Listeler:";
            d["domains.preset.both"] = "Discord ve Roblox";
            d["domains.preset.roblox"] = "Sadece Roblox";
            d["domains.preset.discord"] = "Sadece Discord";
            d["domains.preset.tr_general"] = "Engelli Siteler (TR)";
            d["domains.preset_hint"] = "Uygulamak için Kaydet'e basın.";
            d["domains.whitelist_info"] = "Banka, e-Devlet ve anti-cheat siteleri bu listededir; bu sitelere müdahale yapılmaz.";
            d["domains.search_label"] = "Ara:";
            d["domains.search_matches_fmt"] = "{0} satır";
            d["domains.count_fmt"] = "{0} — {1} alan adı";
            d["domains.missing_fmt"] = "Liste bulunamadı: {0}";
            d["domains.kind_whitelist"] = "Hariç tutma (Whitelist) listesi";
            d["domains.kind_blacklist"] = "Alan adı listesi";

            // Diagnostics Toolbar & Summaries
            d["diag.btn.check"] = "Bağlantı Kontrolü";
            d["diag.btn.check_running"] = "Kontrol Ediliyor...";
            d["diag.btn.region_ping"] = "Sunucu Ping Ölç";
            d["diag.btn.region_running"] = "Ölçülüyor...";
            d["diag.btn.wizard"] = "Otomatik Ayarla";
            d["diag.btn.wizard_stop"] = "Taramayı Durdur";
            d["diag.btn.wizard_stop_short"] = "Durdur";
            d["diag.btn.wizard_stopping"] = "Durduruluyor...";
            d["diag.btn.wizard_stopping_short"] = "Durdur...";
            d["diag.btn.history"] = "Oyun Sunucu Geçmişi";
            d["diag.btn.export_report"] = "Destek Raporu Kaydet";
            d["diag.chk.stop_first"] = "Çalışan ilk en hafif ayarda dur";
            d["diag.summary_idle"] = "Bağlantı sorunlarını kontrol edin veya Otomatik Ayarla ile uygun ayarı bulun.";
            d["diag.summary_checking"] = "WinDivert sürücüsü, çakışan servisler, TLS ve DoH erişimi kontrol ediliyor...";
            d["diag.summary_done_fmt"] = "Bağlantı kontrolü tamamlandı: {0}/{1} kontrol geçti.";
            d["diag.summary_empty"] = "Tanı sonucu alınamadı.";
            d["diag.summary_err_fmt"] = "Tanı hatası: {0}";

            d["region.summary_running"] = "İstanbul Roblox CDN, Frankfurt, Amsterdam, Londra ve Discord gecikmeleri ölçülüyor...";
            d["region.summary_fastest_fmt"] = "En düşük gecikme: {0} ({1} ms{2}){3}";
            d["region.summary_done"] = "Bölge ping ölçümü tamamlandı.";
            d["region.summary_empty"] = "Bölge ping sonucu alınamadı.";
            d["region.summary_err_fmt"] = "Bölge ping hatası: {0}";
            d["region.summary_server_ping_fmt"] = " | Oyun Sunucusu: {0} ({1} ms)";
            d["region.summary_server_fmt"] = " | Oyun Sunucusu: {0}";

            d["wizard.summary_start"] = "Test ediliyor (1/4): En hafif yöntemden başlanıyor...";
            d["wizard.summary_stopping"] = "Tarama kullanıcı isteğiyle durduruluyor...";
            d["wizard.summary_stopping_step_fmt"] = "Durduruluyor ({0}/{1}): {2}";
            d["wizard.summary_found_step_fmt"] = "Çalışan ayar bulundu ({0}/{1}): {2}";
            d["wizard.summary_next_step_fmt"] = "Test ediliyor ({0}/{1}): {2}, sonraki kademe deneniyor...";
            d["wizard.summary_eval_fmt"] = "Değerlendiriliyor ({0}/{1}): En uygun ayar seçiliyor...";
            d["wizard.summary_cancelled"] = "Tarama kullanıcı tarafından durduruldu.";
            d["wizard.summary_applied"] = "Uygun ayar bulundu ve uygulandı.";
            d["wizard.summary_none"] = "Çalışan bir bypass kademesi bulunamadı.";
            d["wizard.summary_none_hint"] = " Antivirüs istisnasını veya ağ bağlantısını kontrol edin.";
            d["wizard.summary_err_fmt"] = "Tarama hatası: {0}";

            d["hist.summary_empty"] = "Henüz kaydedilmiş Roblox oyun sunucusu geçmişi yok.";
            d["hist.summary_count_fmt"] = "Son {0} benzersiz Roblox oyun sunucusu listelendi.";

            // Diagnostics Grid Columns & Badges
            d["diag.col.check"] = "Kontrol";
            d["diag.col.status"] = "Durum";
            d["diag.col.details"] = "Detaylar";
            d["diag.col.rec"] = "Öneri";
            d["diag.cell.passed"] = "GEÇTİ";
            d["diag.cell.warn"] = "UYARI";

            d["region.col.target"] = "Bölge / Hedef";
            d["region.col.host"] = "Sunucu";
            d["region.col.ip"] = "IP Adresi";
            d["region.col.ping"] = "Ping";
            d["region.col.jitter"] = "Dalgalanma";
            d["region.col.status"] = "Durum";

            d["wizard.col.tier"] = "Kademe ve Yöntem";
            d["wizard.col.impact"] = "Hız Etkisi";
            d["wizard.col.dns"] = "DNS";
            d["wizard.col.pass"] = "Başarı";
            d["wizard.col.rtt"] = "Süre";
            d["wizard.col.result"] = "Sonuç";
            d["wizard.cell.selected"] = "SEÇİLDİ";
            d["wizard.cell.passed"] = "GEÇTİ";
            d["wizard.cell.partial"] = "KISMİ";
            d["wizard.cell.failed"] = "BAŞARISIZ";

            d["hist.col.time"] = "Saat";
            d["hist.col.endpoint"] = "Sunucu IP:Port";
            d["hist.col.region"] = "Bölge";
            d["hist.col.ping"] = "Ping";
            d["hist.col.status"] = "Durum";
            d["hist.cell.high_ping"] = "Uzak / Yüksek Ping";
            d["hist.cell.eu_low"] = "Avrupa (Düşük Ping)";
            d["hist.cell.normal"] = "Normal";

            // Auto-Update UI & Prompts
            d["update.check_btn"] = "Güncelleme Kontrolü";
            d["update.checking_btn"] = "Kontrol Ediliyor...";
            d["update.downloading"] = "Güncelleme indiriliyor...";
            d["update.downloading_short"] = "İndiriliyor...";
            d["update.install_prompt"] = "Yeni sürüm indirilsin ve kurulsun mu?";
            d["update.up_to_date"] = "Güncel sürümü kullanıyorsunuz.";
            d["update.available_title"] = "Güncelleme Mevcut";
            d["update.summary_available_fmt"] = "Yeni sürüm mevcut: v{0} (Mevcut: v{1})";
            d["update.summary_err_fmt"] = "Güncelleme kontrolü başarısız: {0}";
            d["update.err_dialog_fmt"] = "Güncelleme kontrolü başarısız:\n{0}";
            d["update.browser_prompt_fmt"] = "SandDPI için yeni bir sürüm yayınlandı.\n\nMevcut Sürüm: v{0}\nYeni Sürüm: v{1}\n\nİndirme sayfasını tarayıcıda açmak ister misiniz?";
            d["update.download_failed"] = "Güncelleme indirilemedi.";
            d["update.launch_failed"] = "Güncelleyici başlatılamadı.";

            // System Tray & Balloon Notifications
            d["tray.show"] = "Uygulamayı Göster";
            d["tray.ping_init"] = "Anlık Ping: Ölçülüyor...";
            d["tray.ping_fmt"] = "Anlık Ping: {0} ({1})";
            d["tray.server_waiting"] = "Oyun Sunucusu: Yok";
            d["tray.server_prefix"] = "Oyun Sunucusu: ";
            d["tray.server_warn_prefix"] = "Oyun Sunucusu (Uzak): ";
            d["tray.start"] = "Bağlan";
            d["tray.stop"] = "Bağlantıyı Kes";
            d["tray.restart"] = "Yeniden Bağlan";
            d["tray.wizard"] = "Otomatik Ayarla";
            d["tray.overlay"] = "Oyun İçi Mini Ping Çubuğu (Ctrl+Shift+O)";
            d["tray.profile_menu"] = "Bağlantı Modu";
            d["tray.dns_menu"] = "DNS Sunucusu";
            d["tray.custom_dns"] = "Özel DNS (IP:Port)...";
            d["tray.flush_dns"] = "DNS Önbelleğini Yenile";
            d["tray.check_update"] = "Güncelleme Kontrolü";
            d["tray.exit"] = "Çıkış";
            d["tray.notify_active"] = "SandDPI — Bağlı";
            d["tray.notify_stopped"] = "SandDPI — Kapalı";
            d["tray.tip.started_hotkey"] = "Bağlandı (Ctrl+Shift+D)";
            d["tray.tip.stopped_hotkey"] = "Bağlantı kesildi (Ctrl+Shift+D)";
            d["tray.tip.minimized"] = "SandDPI sistem tepsisinde çalışmaya devam ediyor.";
            d["tray.tip.autoescalate_title"] = "SandDPI — Otomatik Onarım";
            d["tray.tip.autoescalate_fmt"] = "Erişim doğrulanamadı; üst kademeye geçildi: {0}";
            d["tray.tip.gamemode_title"] = "SandDPI — Oyun Modu";
            d["tray.tip.gamemode_body"] = "Roblox veya Discord algılandı; bağlantı otomatik başlatıldı.";
            d["tray.tip.start_err_title"] = "SandDPI — Bağlantı Hatası";
            d["tray.tip.high_ping_title"] = "SandDPI — Yüksek Ping";

            // In-Game Mini Overlay
            d["overlay.stopped"] = "SandDPI • Kapalı";
            d["overlay.ready"] = "Hazır";

            // Dialogs & MessageBoxes
            d["dlg.error_title"] = "Hata";
            d["dlg.info_title"] = "Bilgi";
            d["dlg.engine_error_title"] = "SandDPI — Hata";
            d["dlg.dns.title"] = "Özel DNS (IPv4:Port)";
            d["dlg.dns.prompt"] = "Özel DNS IPv4 veya IPv4:Port girin (ör. 1.0.0.1 veya 94.140.15.15:5353):";
            d["dlg.dns.cancel"] = "İptal";
            d["dlg.dns.apply"] = "Uygula";
            d["dlg.dns.invalid"] = "Geçersiz format. Örnek: 1.0.0.1 veya 94.140.15.15:5353";

            d["dlg.defender.title"] = "Windows Güvenliği (Defender) İstisna Rehberi";
            d["dlg.defender.body"] =
                "Windows Güvenliği (Defender) veya antivirüs yazılımı WinDivert64.sys sürücüsünü engellerse:\r\n" +
                "1. Başlat > Windows Güvenliği > Virüs ve tehdit koruması bölümünü açın.\r\n" +
                "2. 'Virüs ve tehdit koruması ayarları' altından 'Ayarları yönet'e tıklayın.\r\n" +
                "3. 'Dışlamalar' (Exclusions) bölümünde 'Dışlama ekle veya kaldır' > 'Bir dışlama ekle' > 'Klasör' seçin.\r\n" +
                "4. Uygulamanın bulunduğu klasörü seçip onaylayın (WinDivert.dll ve WinDivert64.sys bu klasördedir).";
            d["dlg.defender.open_btn"] = "Windows Güvenliği'ni Aç";
            d["dlg.defender.close_btn"] = "Kapat";
            d["dlg.defender.open_err_fmt"] = "Windows Güvenliği açılamadı:\n{0}";

            d["dlg.tweaks.title"] = "Windows Ağ Ayarları";
            d["dlg.tweaks.confirm_enable"] =
                "Windows TCP ağ gecikmesi ince ayarı (NetworkThrottlingIndex = -1, etkin NIC'lerde TcpAckFrequency = 1 ve TCPNoDelay = 1) yedeklenerek uygulanacaktır.\n\n" +
                "Not: İstediğiniz zaman tek tıkla geri alabilirsiniz.\n\n" +
                "Devam edilsin mi?";
            d["dlg.tweaks.confirm_restore"] =
                "Windows ağ ayarları kaydedilmiş yedekten orijinal haline geri yüklenecektir.\n\n" +
                "Devam edilsin mi?";
            d["dlg.tweaks.done"] = "İşlem tamamlandı.";
            d["dlg.tweaks.failed"] = "İşlem başarısız.";

            d["dlg.report.title"] = "Destek Raporunu Kaydet";
            d["dlg.report.filter"] = "Metin Raporu (*.txt)|*.txt|Tüm Dosyalar (*.*)|*.*";
            d["dlg.report.saved"] = "Destek raporu kaydedildi.";
            d["dlg.report.err_fmt"] = "Rapor kaydedilemedi:\n{0}";

            d["dlg.profile.export_title"] = "Ayarları Dışa Aktar";
            d["dlg.profile.import_title"] = "Ayar Dosyası İçe Aktar";
            d["dlg.profile.filter"] = "SandDPI Ayarları (*.json)|*.json|Tüm Dosyalar (*.*)|*.*";
            d["dlg.profile.exported"] = "Ayarlar dışa aktarıldı.";
            d["dlg.profile.export_err_fmt"] = "Ayarlar dışa aktarılamadı:\n{0}";
            d["dlg.profile.imported_with_domains"] = "Ayarlar ve site listesi içe aktarıldı.";
            d["dlg.profile.imported"] = "Ayarlar içe aktarıldı.";
            d["dlg.profile.import_err_fmt"] = "Ayarlar içe aktarılamadı:\n{0}";
            d["dlg.profile.too_large"] = "Ayar dosyası çok büyük (en fazla 1 MB desteklenir).";
            d["log.autostart_retry"] = "[OTO-BAŞLAT] Açılış sonrası otomatik yeniden deneniyor...";

            d["dlg.domains.read_err_fmt"] = "{0} okunamadı:\n{1}";
            d["dlg.domains.save_err_fmt"] = "Liste kaydedilemedi:\n{0}";
            d["dlg.domains.saved_whitelist_fmt"] = "Hariç tutma listesi kaydedildi ({0} kayıt){1}.";
            d["dlg.domains.saved_whitelist_live_suffix"] = " ve aktif bağlantıya uygulandı";
            d["dlg.domains.saved_live_fmt"] = "Alan adı listesi kaydedildi ({0} kayıt) ve aktif bağlantıya uygulandı.";
            d["dlg.domains.saved_fmt"] = "Alan adı listesi kaydedildi ({0} kayıt).";

            d["dlg.engine.missing_list_fmt"] = "Alan adı listesi bulunamadı: {0}";
            d["dlg.engine.unknown_err"] = "Bilinmeyen başlatma hatası.";
            d["dlg.engine.start_err_fmt"] = "Bağlantı başlatılamadı:\n\n{0}";
            d["dlg.autostart.err_fmt"] = "Otomatik başlatma ayarı uygulanamadı:\n\n{0}";
            d["dlg.autostart.task_err"] = "Görev Zamanlayıcı güncellenemedi.";

            // Control Tooltips
            d["tip.lang_toggle"] = "Arayüz dilini Türkçe ve İngilizce arasında değiştirir.";
            d["tip.compact_toggle"] = "Basit ve gelişmiş görünüm arasında geçiş yapar.";
            d["tip.quick_wizard"] = "Bağlantınız için çalışan en hafif ayarı otomatik test eder ve uygular.";
            d["tip.start_stop"] = "Bağlantıyı açar veya kapatır.";
            d["tip.exit_tray"] = "Uygulamayı sistem tepsisine küçültür.";
            d["tip.compact_advanced"] = "Gelişmiş görünüme döner.";
            d["tip.compact_start_stop"] = "Bağlantıyı açar veya kapatır.";
            d["tip.compact_wizard"] = "Otomatik ayar testini başlatır.";
            d["tip.status_badge"] = "Bağlantının o an açık olup olmadığını gösterir.";
            d["tip.status_ring"] = "Bağlanmak veya bağlantıyı kesmek için tıklayın.";
            d["tip.quick_settings"] = "Mod, kapsam ve DNS ayarlarını değiştirin.";
            d["tip.quick_speedtest"] = "DNS Hız Testi ekranını açar.";
            d["tip.cbo_profile"] = "Bağlantı modunu seçin. Emin değilseniz Otomatik Ayarla'yı kullanın.";
            d["tip.cbo_dns"] = "DNS sunucusunu seçin. DNS engeli varsa DoH veya Port 5353 kullanın.";
            d["tip.custom_dns"] = "Özel DNS (IP:Port) adresi tanımlayın.";
            d["tip.uptime"] = "Kesintisiz bağlantı süresi.";
            d["tip.card_ping"] = "Seçili DNS sunucusuna anlık gecikme ve paket kaybı.";
            d["tip.card_protect"] = "İşlenen bağlantı sayısı ve hariç tutma durumu.";
            d["tip.card_server"] = "Aktif mod ve bağlantı bilgileri.";
            d["tip.nav_overview"] = "Ana bağlantı ekranı.";
            d["tip.nav_speedtest"] = "DNS sunucu yanıt hızlarını ölçün.";
            d["tip.nav_settings"] = "Genel, bağlantı, site listeleri ve gelişmiş ayarlar.";
            d["tip.nav_diagnostics"] = "Bağlantı kontrolü, DNS testi ve canlı günlük.";
            d["tip.clear_log"] = "Günlük satırlarını temizler.";
            d["tip.flush_dns"] = "Windows DNS önbelleğini sıfırlar.";
            d["tip.run_benchmark"] = "DNS sağlayıcılarının yanıt hızını ve ping değerini ölçer.";
            d["tip.autotune"] = "En düşük ping sunan DNS sunucusunu otomatik seçer.";
            d["tip.chk_autostart"] = "Windows açıldığında kayıtlı ayarlarınızla otomatik başlatır.";
            d["tip.chk_gamemode"] = "Roblox veya Discord açıldığında otomatik bağlanır.";
            d["tip.chk_gamemode_stop"] = "Roblox ve Discord kapandıktan sonra bağlantıyı otomatik keser.";
            d["tip.chk_overlay"] = "Ekranın köşesinde tıklamaları geçiren şeffaf ping çubuğu gösterir.";
            d["tip.chk_sound"] = "Durum değişikliklerinde kısa sistem sesi çalar.";
            d["tip.chk_quic"] = "Tarayıcıların UDP 443 QUIC yerine TCP 443 HTTPS kullanmasını sağlar.";
            d["tip.chk_whitelist"] = "Banka, e-Devlet ve anti-cheat alan adlarına müdahaleyi devre dışı bırakır.";
            d["tip.chk_autoheal"] = "Ağ değişiminde DNS önbelleğini yeniler ve gerekirse üst kademeye geçer.";
            d["tip.cbo_isp"] = "İnternet sağlayıcınız için hazır ayarı seçin.";
            d["tip.btn_apply_isp"] = "Seçilen ISS hazır ayarını uygular.";
            d["tip.btn_tweaks"] = "Windows TCP gecikme ayarlarını uygular veya geri alır.";
            d["tip.btn_defender"] = "Windows Güvenliği istisna adımlarını gösterir.";
            d["tip.btn_export_profile"] = "Mevcut ayarları .json dosyasına kaydeder.";
            d["tip.btn_import_profile"] = "Daha önce kaydedilmiş .json ayar dosyasını yükler.";
            d["tip.btn_edit_blacklist"] = "Özel liste modunda kullanılacak alan adlarını düzenler.";
            d["tip.btn_edit_whitelist"] = "Hariç tutulacak banka, e-Devlet ve anti-cheat sitelerini düzenler.";
            d["tip.txt_quick_add"] = "URL veya alan adı girip Enter'a basın.";
            d["tip.btn_quick_add"] = "Girilen alan adını listeye ekler.";
            d["tip.txt_search"] = "Listede arama yapar.";
            d["tip.btn_save_list"] = "Listeyi kaydeder ve aktif bağlantıya uygular.";
            d["tip.btn_reload_list"] = "Diskteki kayıtlı listeyi yeniden yükler.";
            d["tip.preset_both"] = "Discord ve Roblox alan adlarını yükler.";
            d["tip.preset_roblox"] = "Yalnızca Roblox alan adlarını yükler.";
            d["tip.preset_discord"] = "Yalnızca Discord alan adlarını yükler.";
            d["tip.preset_tr_general"] = "Türkiye'de sık engellenen siteleri yükler.";
            d["tip.btn_diag"] = "WinDivert sürücüsü, çakışan servisler, TLS ve DoH erişimini kontrol eder.";
            d["tip.btn_region_ping"] = "Avrupa oyun sunucuları ve Discord gecikmelerini ölçer.";
            d["tip.btn_wizard"] = "En hafif yöntemden başlayıp bağlantınızda çalışan ayarı bulur.";
            d["tip.btn_history"] = "Son bağlanılan Roblox oyun sunucularını listeler.";
            d["tip.chk_stop_first"] = "Çalışan ilk en hafif kademede taramayı durdurur.";
            d["tip.btn_export_report"] = "Tanı sonuçlarını ve temizlenmiş günlüğü .txt olarak kaydeder.";
            d["tip.btn_check_update"] = "Yeni sürüm olup olmadığını kontrol eder.";

            // NetworkTools User-Visible Strings (Grids, Wizard Tiers, Diagnostics, Regions)
            d["nt.region.istanbul_cdn"] = "İstanbul Roblox CDN";
            d["nt.region.frankfurt"] = "Avrupa Merkez (Frankfurt)";
            d["nt.region.amsterdam"] = "Avrupa Batı (Amsterdam)";
            d["nt.region.london"] = "Avrupa Kuzey (Londra)";
            d["nt.region.discord"] = "Discord Gateway";

            d["nt.status.ok"] = "Başarılı";
            d["nt.status.error"] = "Hata";
            d["nt.status.timeout"] = "Zaman aşımı";
            d["nt.status.ping_timeout"] = "Ping Zaman Aşımı";
            d["nt.status.dns_failed"] = "DNS Başarısız";
            d["nt.status.dns_unresolved"] = "DNS çözümlenemedi";
            d["nt.status.dns_poisoned"] = "DNS Zehirli / Geçersiz IP";
            d["nt.status.tcp_timeout"] = "TCP Zaman aşımı";
            d["nt.status.conn_reset_dpi"] = "Bağlantı sıfırlandı (DPI/Engel)";
            d["nt.status.isp_redirect"] = "ISS Yönlendirme Engeli";
            d["nt.status.tls_cert_err"] = "TLS/SSL sertifika hatası";

            d["nt.autotune.best_ping_fmt"] = "En iyi DNS: {0} ({1}) — Ping: {2} ms, Jitter: {3} ms, DNS: {4} ms";
            d["nt.autotune.best_dns_fmt"] = "En iyi DNS: {0} ({1}) — DNS: {2} ms (ICMP ping yanıtı yok)";
            d["nt.autotune.none"] = "Hiçbir DNS sunucusundan yanıt alınamadı. Ağ bağlantınızı kontrol edin.";

            d["nt.update.no_release"] = "Henüz yayınlanmış yeni sürüm yok (Sürümünüz güncel).";
            d["nt.update.rate_limit"] = "GitHub API istek sınırına ulaşıldı. Daha sonra tekrar deneyin.";
            d["nt.update.failed"] = "GitHub sürüm kontrolü başarısız.";
            d["nt.update.tag_parse_err"] = "GitHub sürüm etiketi okunamadı.";

            d["nt.tier1.name"] = "Kademe 1: Özel Liste";
            d["nt.tier1.impact"] = "%0 Hız Etkisi (En Hafif)";
            d["nt.tier2.name"] = "Kademe 1: Hafif";
            d["nt.tier2.impact"] = "%0 Hız Etkisi (En Hafif)";
            d["nt.tier3.name"] = "Kademe 2: Dengeli (Önerilen)";
            d["nt.tier3.impact"] = "Dengeli";
            d["nt.tier4.name"] = "Kademe 4: Dengeli + Port 5353 DNS";
            d["nt.tier4.impact"] = "Dengeli (Port 5353)";
            d["nt.tier4.doh_classic_name"] = "Kademe 4: Klasik (TTL 5) + Yedek DoH";
            d["nt.tier4.doh_classic_impact"] = "Klasik TTL 5 (DoH)";
            d["nt.tier5.name"] = "Kademe 3: Tam Güç (Superonline)";
            d["nt.tier5.impact"] = "Tam Güç";
            d["nt.tier6.name"] = "Kademe 4: Tam Güç + Şifreli DoH";
            d["nt.tier6.impact"] = "Tam Güç (DoH)";
            d["nt.wizard.captive_portal"] = "Wi-Fi giriş ekranı (Captive Portal) algılandı. Önce tarayıcıdan ağa giriş yapın, ardından tekrar deneyin.";
            d["nt.wizard.offline"] = "İnternet bağlantısı algılanamadı (çevrimdışı). Ağ bağlantınızı kontrol edin.";
            d["nt.wizard.direct_ok_name"] = "Doğrudan Erişim (DPI Gerekmiyor)";
            d["nt.wizard.already_unblocked_fmt"] = "Roblox ve Discord zaten engelsiz erişilebilir durumda ({0} ms). DPI bypass gerekmiyor.";
            d["nt.wizard.not_tested"] = "Test edilemedi";
            d["nt.wizard.row_summary_fmt"] = "{0}/{1} hedef ({2} ms) — {3}";
            d["nt.wizard.cancelled_count_fmt"] = "Tarama kullanıcı tarafından durduruldu ({0}/{1} kademe test edildi).";
            d["nt.wizard.recommended_fmt"] = "Önerilen: {0} | {1} | DNS: {2} ({3}/{4} hedef, ort. {5} ms)";
            d["nt.wizard.partial_fmt"] = "Kısmi erişim ({0}/{1} hedef) — En iyi sonuç: {2} | DNS: {3}. Antivirüs/ağ kısıtlaması olabilir.";
            d["nt.wizard.none_fmt"] = "Çalışan bir bypass kademesi bulunamadı ({0}).";

            d["nt.roblox.london"] = "Londra (UK)";
            d["nt.roblox.warsaw"] = "Varşova (PL)";
            d["nt.roblox.us"] = "Kuzey Amerika (US)";
            d["nt.roblox.asia"] = "Asya (SG/JP)";
            d["nt.roblox.global"] = "Roblox Global Sunucu";
            d["nt.roblox.game_server"] = "Roblox Oyun Sunucusu";
            d["nt.roblox.high_ping_advice_fmt"] = "Uzak veya yüksek pingli sunucu ({0} • {1} ms). Farklı bir sunucuya bağlanmayı deneyebilirsiniz.";

            d["nt.diag.windivert.name"] = "WinDivert Sürücü ve Filtre";
            d["nt.diag.windivert.ok_details"] = "WinDivert.dll ve WinDivert64.sys mevcut; filtre derlemesi başarılı.";
            d["nt.diag.windivert.ok_rec"] = "Sürücü bileşenleri çalışmaya hazır.";
            d["nt.diag.windivert.fail_rec"] = "WinDivert.dll ve WinDivert64.sys dosyalarının uygulama klasöründe olduğundan ve antivirüs tarafından engellenmediğinden emin olun.";

            d["nt.diag.conflicts.name"] = "Çakışan Yazılım / Servis";
            d["nt.diag.conflicts.ok_details"] = "Çakışan DPI aracı (GoodbyeDPI/winws/ByeDPI), aktif VPN tüneli, takılı sürücü veya antivirüs engeli algılanmadı.";
            d["nt.diag.conflicts.ok_rec"] = "Ek işlem gerekmiyor.";
            d["nt.diag.conflicts.found_fmt"] = "Algılanan çakışmalar: {0}";
            d["nt.diag.conflicts.kaspersky_rec"] = "Antivirüs/filtreleme yazılımı kullanıyorsanız WinDivert64.sys dosyasını istisna listesine ekleyin; diğer DPI veya VPN servislerini kapatın.";
            d["nt.diag.conflicts.other_rec"] = "Çakışan DPI araçlarını (GoodbyeDPI/winws/ByeDPI), aktif VPN tünellerini veya ExitLag/WARP servisini durdurup yeniden bağlanın.";

            d["nt.diag.https.name"] = "Canlı HTTPS / TLS Erişimi";
            d["nt.diag.https.ok_rec"] = "Roblox, CDN ve Discord hedeflerine TLS bağlantısı sağlıklı.";
            d["nt.diag.https.fail_rec"] = "Erişim engeli veya zaman aşımı var. Bağlantıyı açın ve Cloudflare DoH veya Port 5353 DNS deneyin.";

            d["nt.diag.doh.name"] = "Şifreli DoH (1.1.1.1) Erişimi";
            d["nt.diag.doh.ok_details_fmt"] = "1.1.1.1 DoH aktif ({0} ms) — tr.rbxcdn.com -> {1}";
            d["nt.diag.doh.ok_rec"] = "Şifreli DoH sorguları sorunsuz çalışıyor.";
            d["nt.diag.doh.unexpected_fmt"] = "DoH beklenmeyen yanıt döndürdü (HTTP {0}, {1} ms).";
            d["nt.diag.doh.unexpected_rec"] = "Ağınızda DoH engeli olabilir; bağlantıyı açıp Port 5353 DNS seçeneğini deneyin.";
            d["nt.diag.doh.unreachable_fmt"] = "1.1.1.1 DoH erişilemedi ({0}).";
            d["nt.diag.doh.unreachable_rec"] = "İnternet bağlantınızı veya güvenlik duvarınızı kontrol edin; DNS olarak AdGuard/OpenDNS (Port 5353) deneyin.";

            d["nt.tweaks.admin_denied"] = "Sistem kayıt defterine (HKLM) yazma izni reddedildi. Lütfen uygulamayı Yönetici olarak çalıştırın.";

            return d;
        }

        private static Dictionary<string, string> CreateEnStrings()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // =========================================================================
            // SandDPI v2.0 UI Strings (Clean, Direct, Zero Emojis, Zero Marketing)
            // =========================================================================
            d["v2.app.title"] = "SandDPI";
            d["v2.app.title_ver_fmt"] = "SandDPI v{0}";

            // Unified verbs & common actions
            d["v2.action.connect"] = "Connect";
            d["v2.action.disconnect"] = "Disconnect";
            d["v2.action.connecting"] = "Connecting...";
            d["v2.action.disconnecting"] = "Disconnecting...";
            d["v2.action.retry"] = "Try Again";
            d["v2.action.cancel"] = "Cancel";
            d["v2.action.save"] = "Save";
            d["v2.action.close"] = "Close";
            d["v2.action.ok"] = "OK";
            d["v2.action.change"] = "Change";
            d["v2.action.apply"] = "Apply";
            d["v2.action.back"] = "Back";
            d["v2.action.continue"] = "Continue";

            // Onboarding
            d["v2.onboarding.title"] = "First-time setup (about 10 seconds)";
            d["v2.onboarding.subtitle"] = "SandDPI will test and pick the lightest working setting for your network.";
            d["v2.onboarding.primary_btn"] = "Auto Setup & Connect";
            d["v2.onboarding.skip_btn"] = "Skip, use defaults";
            d["v2.onboarding.running"] = "Testing your connection...";
            d["v2.onboarding.offline"] = "No internet connection detected. Check your network and try again.";
            d["v2.onboarding.captive"] = "Wi-Fi sign-in screen detected. Sign in via your browser first, then try again.";
            d["v2.onboarding.no_block"] = "No access block detected on this network. Light default settings are ready.";
            d["v2.onboarding.partial"] = "Partial access achieved. Best working setting applied; open Troubleshoot if issues persist.";
            d["v2.onboarding.failed"] = "Auto setup could not find a working preset. Check antivirus exclusions or continue with defaults.";
            d["v2.onboarding.done"] = "Setup complete.";

            // Home
            d["v2.home.status_off"] = "Disconnected";
            d["v2.home.status_on"] = "Connected";
            d["v2.home.status_busy"] = "Connecting...";
            d["v2.home.sub_off"] = "Connect to reach blocked sites.";
            d["v2.home.sub_on"] = "Access to blocked sites is open";
            d["v2.home.reassurance"] = "Banking and government sites excluded";
            d["v2.home.refresh_tip"] = "If open tabs don't load, refresh your browser.";
            d["v2.home.scope_label"] = "Scope";
            d["v2.home.scope_all"] = "All sites";
            d["v2.home.scope_discord_roblox"] = "Discord & Roblox";
            d["v2.home.scope_custom"] = "Custom list";
            d["v2.home.autotune"] = "Auto Tune";
            d["v2.home.troubleshoot"] = "Troubleshoot";
            d["v2.home.reset_network"] = "Reset Network";
            d["v2.home.settings"] = "Settings";
            d["v2.home.change"] = "Change";
            d["v2.home.active_profile_fmt"] = "{0} • {1}";
            d["v2.home.minimize_notice"] = "SandDPI keeps running in the system tray.";

            // Modes & DNS labels
            d["v2.mode.light"] = "Light";
            d["v2.mode.balanced"] = "Balanced (Recommended)";
            d["v2.mode.classic"] = "Classic";
            d["v2.mode.superonline"] = "Full Power (Superonline)";
            d["v2.mode.custom"] = "Custom";

            d["v2.dns.auto"] = "Automatic (Cloudflare)";
            d["v2.dns.cloudflare_udp"] = "Cloudflare (1.1.1.1)";
            d["v2.dns.cloudflare_doh"] = "Cloudflare Encrypted (DoH)";
            d["v2.dns.adguard_doh"] = "AdGuard Encrypted (DoH)";
            d["v2.dns.google_doh"] = "Google Encrypted (DoH)";
            d["v2.dns.opendns_5353"] = "OpenDNS (Port 5353)";
            d["v2.dns.adguard_5353"] = "AdGuard (Port 5353)";
            d["v2.dns.custom"] = "Custom DNS";

            // Settings (4 tabs)
            d["v2.settings.title"] = "Settings";
            d["v2.settings.tab_general"] = "General";
            d["v2.settings.tab_connection"] = "Connection";
            d["v2.settings.tab_sites"] = "Sites";
            d["v2.settings.tab_advanced"] = "Advanced";
            d["v2.settings.language"] = "Language";
            d["v2.settings.autostart"] = "Start automatically with Windows";
            d["v2.settings.minimize_to_tray"] = "Minimize to system tray when closed";
            d["v2.settings.hotkeys"] = "Enable global shortcuts (Ctrl+Shift+D / O)";
            d["v2.settings.mode_label"] = "Connection mode";
            d["v2.settings.dns_label"] = "DNS server";
            d["v2.settings.custom_dns_label"] = "Custom DNS (IPv4 or IPv4:Port)";
            d["v2.settings.isp_label"] = "ISP preset";
            d["v2.settings.block_quic"] = "Block QUIC (UDP 443), use TCP";
            d["v2.settings.auto_heal"] = "Auto-heal connection on network changes";
            d["v2.settings.use_whitelist"] = "Exclude banking, government, and anti-cheat sites";
            d["v2.settings.country_pack"] = "Country pack";
            d["v2.settings.custom_list"] = "Custom site list";
            d["v2.settings.whitelist_list"] = "Excluded sites";
            d["v2.settings.game_autostart"] = "Auto-connect when Roblox or Discord launches";
            d["v2.settings.mini_overlay"] = "In-game mini ping overlay";
            d["v2.settings.eu_roblox_only"] = "Block distant Roblox servers (Experimental)";
            d["v2.settings.export_settings"] = "Export Settings";
            d["v2.settings.import_settings"] = "Import Settings";
            d["v2.settings.clean_uninstall"] = "Prepare Clean Uninstall";

            // Diagnostics (3 tabs)
            d["v2.diag.title"] = "Troubleshoot";
            d["v2.diag.tab_check"] = "Connection Check";
            d["v2.diag.tab_dns"] = "DNS Speed Test";
            d["v2.diag.tab_log"] = "Live Log";
            d["v2.diag.run_check"] = "Run Check";
            d["v2.diag.run_dns"] = "Start Speed Test";
            d["v2.diag.pick_fastest_dns"] = "Pick Fastest DNS";
            d["v2.diag.flush_dns"] = "Flush DNS Cache";
            d["v2.diag.copy_log"] = "Copy Log";
            d["v2.diag.clear_log"] = "Clear";
            d["v2.diag.export_report"] = "Save Support Report";
            d["v2.diag.log_empty"] = "No log entries yet.";

            // Tray Menu
            d["v2.tray.open"] = "Open SandDPI";
            d["v2.tray.connect"] = "Connect";
            d["v2.tray.disconnect"] = "Disconnect";
            d["v2.tray.autotune"] = "Auto Tune";
            d["v2.tray.settings"] = "Settings";
            d["v2.tray.troubleshoot"] = "Troubleshoot";
            d["v2.tray.reset_network"] = "Reset Network";
            d["v2.tray.exit"] = "Exit";

            // Error Cards
            d["v2.err.driver_title"] = "Windows Security may have blocked the driver";
            d["v2.err.driver_body"] = "WinDivert driver files are missing or blocked by antivirus. Add the application folder to exclusions and try again.";
            d["v2.err.open_exclusion_guide"] = "Open Exclusion Guide";
            d["v2.err.try_again"] = "Try Again";
            d["v2.err.conflict_title"] = "Conflicting software detected";
            d["v2.err.start_failed_title"] = "Could not start connection";

            // Reset & Clean Uninstall
            d["v2.reset.title"] = "Reset Network";
            d["v2.reset.confirm"] = "The connection will disconnect, Windows DNS cache will be flushed, and the WinDivert driver will be reset. Continue?";
            d["v2.reset.uninstall_title"] = "Clean Uninstall";
            d["v2.reset.uninstall_confirm"] = "This disconnects the engine, removes the auto-start task, reverts Windows network tweaks, and cleans driver state. Continue?";
            d["v2.reset.done"] = "Network reset completed.";
            d["v2.reset.uninstall_done"] = "Clean uninstall finished. You can now safely delete the application folder.";

            // =========================================================================
            // Existing Keys (Preserved for Full Compatibility, All Emojis Removed)
            // =========================================================================

            // Window & Sidebar Navigation
            d["app.window_title_fmt"] = "SandDPI v{0}";
            d["nav.overview"] = "Overview";
            d["nav.speedtest"] = "DNS Speed Test";
            d["nav.settings"] = "Settings";
            d["nav.diagnostics"] = "Troubleshoot";
            d["sidebar.lang_btn"] = "Lang: EN";
            d["page.speedtest.title"] = "DNS Speed Test";
            d["page.diagnostics.title"] = "Troubleshoot";
            d["overview.activity_title"] = "Live Log";
            d["overview.status_pill_ready"] = "Disconnected";
            d["overview.status_pill_active"] = "Connected";
            d["bench.empty_state"] = "No speed test run yet. Click Start Speed Test above to benchmark DNS servers.";
            d["diag.empty_state"] = "Connection checks, region ping, and auto-setup results will appear here.";

            // Legacy 4 tab titles
            d["tab.log"] = "Live Log";
            d["tab.benchmark"] = "DNS Speed Test";
            d["tab.settings"] = "Settings & Sites";
            d["tab.diagnostics"] = "Troubleshoot";

            // Header & Hero Selectors
            d["header.title"] = "SandDPI";
            d["header.subtitle"] = "DPI and DNS Connection Utility";
            d["header.profile"] = "Profile:";
            d["header.profile_short"] = "Mode";
            d["header.scope_short"] = "Scope";
            d["header.dns"] = "DNS:";
            d["header.dns_short"] = "DNS";

            // Custom Profile & Target Scope
            d["profile.custom.short"] = "Custom";
            d["profile.custom.display"] = "Custom — Uses your selected bypass techniques";
            d["profile.custom.tip"] = "Applies the individual bypass techniques checked in Advanced settings.";
            d["scope.all_traffic"] = "All sites";
            d["scope.roblox_only"] = "Roblox only";
            d["scope.discord_only"] = "Discord only";
            d["scope.roblox_discord"] = "Discord & Roblox";
            d["scope.custom_list"] = "Custom list";
            d["tip.cbo_scope"] = "Controls which sites the connection mode applies to.";

            // Settings Sub-Tabs & Custom Bypass Profile Builder
            d["settings.subtab.general"] = "General";
            d["settings.subtab.custom"] = "Advanced Techniques";
            d["custom.header"] = "Custom Bypass Techniques";
            d["custom.sub"] = "When mode is set to 'Custom', all checked techniques below run together.";
            d["custom.copy_label"] = "Copy Preset:";
            d["custom.copy.pure"] = "Light";
            d["custom.copy.balanced"] = "Balanced";
            d["custom.copy.classic"] = "Classic";
            d["custom.copy.badseq"] = "Full Power";
            d["custom.activate_btn"] = "Use Custom Profile";
            d["custom.activated_log"] = "[CUSTOM PROFILE] Active mode switched to 'Custom'.";
            d["custom.copied_log_fmt"] = "[CUSTOM PROFILE] Copied techniques from '{0}' preset.";
            d["custom.grp.tls"] = "TLS / SNI Fragmentation";
            d["custom.grp.fake"] = "Fake Packet (Desync)";
            d["custom.grp.http"] = "HTTP & Passive DPI Protection";
            d["custom.grp.proto"] = "UDP & Protocol Layer";
            d["custom.chk.tls_frag"] = "TLS ClientHello Split (2-Way)";
            d["custom.chk.tls_3way"] = "3-Way TLS Split";
            d["custom.chk.reverse"] = "Reverse Order Send (Out-of-Order)";
            d["custom.chk.mid_sni"] = "Mid-SNI Split";
            d["custom.chk.rand_sni"] = "Random SNI Jitter (±2 Bytes)";
            d["custom.chk.fake_autottl"] = "Auto-TTL Fake Packet";
            d["custom.chk.fake_ttl5"] = "Fixed TTL=5 Fake Packet";
            d["custom.chk.fake_badseq"] = "BadSeq Fake Packet (Seq - 10000)";
            d["custom.chk.fake_chksum"] = "Wrong TCP Checksum Fake";
            d["custom.chk.fake_dynamic"] = "Dynamic Fake TLS Pool";
            d["custom.chk.fake_burst2x"] = "2x Double Fake Burst";
            d["custom.chk.http_host"] = "HTTP Host Header Tamper";
            d["custom.chk.http_frag"] = "HTTP (Port 80) Request Split";
            d["custom.chk.passive_dpi"] = "Passive DPI Drop (Fake 302 Redirects)";
            d["custom.chk.quic"] = "Block QUIC (UDP 443) -> TCP";
            d["custom.chk.discord_rtc"] = "Discord Voice (RTC) UDP Desync";
            d["custom.chk.discord_multi"] = "Discord 2x Short-TTL Multi-Desync";
            d["custom.chk.ipv6_dns"] = "IPv6 DNS Leak Protection";
            d["header.custom_dns"] = "Custom";
            d["header.custom_dns_btn"] = "Custom";
            d["header.lang_toggle"] = "EN | TR";

            // Main Action & Mode Buttons (Unified Verbs)
            d["btn.start"] = "Connect";
            d["btn.stop"] = "Disconnect";
            d["btn.stop_connection"] = "Disconnect";
            d["btn.compact"] = "Simple Mode";
            d["btn.compact_mode"] = "Simple Mode";
            d["btn.advanced"] = "Advanced";
            d["btn.background"] = "Minimize to Tray";
            d["btn.tray"] = "Tray";
            d["btn.wizard"] = "Auto Tune";
            d["btn.wizard_compact"] = "Auto Tune";

            // 5 Engine Profiles (DpiMode)
            d["profile.autottl.short"] = "Balanced (Recommended)";
            d["profile.autottl.display"] = "Balanced (Recommended) — Stable across most ISPs";
            d["profile.autottl.tip"] = "Works reliably across Türk Telekom, TurkNet, Kablonet, and similar ISPs.";

            d["profile.purefrag.short"] = "Light";
            d["profile.purefrag.display"] = "Light — Pure TLS fragmentation without fake packets";
            d["profile.purefrag.tip"] = "Uses only TLS fragmentation without sending fake packets.";

            d["profile.ttl5.short"] = "Classic";
            d["profile.ttl5.display"] = "Classic — Fixed TTL=5 compatibility mode";
            d["profile.ttl5.tip"] = "Compatibility mode for older routers or lines where Auto-TTL fails.";

            d["profile.filtered.short"] = "Custom List";
            d["profile.filtered.display"] = "Custom List — Applies only to listed domains";
            d["profile.filtered.tip"] = "Processes only domains in your active list; leaves other traffic untouched.";

            d["profile.badseq.short"] = "Full Power (Superonline)";
            d["profile.badseq.display"] = "Full Power — For Superonline and strict DPI";
            d["profile.badseq.tip"] = "Strongest bypass method tuned for strict ISPs such as Superonline.";
            d["profile.max_shield.short"] = "Full Power + Encrypted DoH";

            // Built-in DNS Options
            d["dns.cloudflare"] = "Cloudflare (1.1.1.1)";
            d["dns.quad9"] = "Quad9 (9.9.9.9)";
            d["dns.adguard"] = "AdGuard (94.140.14.140)";
            d["dns.adguard_5353"] = "AdGuard (Port 5353)";
            d["dns.opendns_5353"] = "OpenDNS (Port 5353)";
            d["dns.doh_cloudflare"] = "Cloudflare Encrypted (DoH)";
            d["dns.doh_opendns"] = "OpenDNS Encrypted (DoH)";
            d["dns.doh_adguard"] = "AdGuard Encrypted (DoH)";
            d["dns.doh_google"] = "Google Encrypted (DoH)";
            d["dns.custom_fmt"] = "Custom DNS ({0})";

            // Status Badges & Common Status Labels
            d["status.running"] = "Connected";
            d["status.active_full"] = "Connected — Access to blocked sites is open";
            d["status.running_compact"] = "Connected";
            d["status.stopped"] = "Disconnected";
            d["status.starting"] = "Connecting...";
            d["status.stopping"] = "Disconnecting...";
            d["status.measuring"] = "Measuring...";
            d["status.waiting"] = "Waiting";
            d["status.unreachable"] = "Unreachable";
            d["status.server_waiting"] = "Game Server: None";
            d["status.uptime"] = "Uptime";
            d["status.uptime_fmt"] = "Uptime: {0:00}:{1:00}:{2:00}";
            d["status.stopped_label"] = "Status: Disconnected";
            d["common.ok"] = "OK";
            d["common.failed"] = "Failed";
            d["common.on"] = "On";
            d["common.off"] = "Off";

            // Telemetry & Overview Formats
            d["telemetry.ping_title"] = "Live Ping";
            d["telemetry.ping_sub_fmt"] = "DNS: {0} • Loss: {1:0.0}% • Retrans: {2}";
            d["telemetry.ping_sub_init_fmt"] = "DNS: {0} • Loss: 0.0%";
            d["telemetry.server_title"] = "Active Connection";
            d["telemetry.server_warn_ping_fmt"] = "Distant/High Ping: {0} ({1} ms)";
            d["telemetry.server_warn_fmt"] = "Distant Server: {0} ({1})";
            d["telemetry.server_ok_ping_fmt"] = "Game Server: {0} ({1} ms)";
            d["telemetry.server_ok_fmt"] = "Game Server: {0} ({1})";
            d["telemetry.profile_prefix"] = "Mode: ";
            d["telemetry.protect_title"] = "Protection";
            d["telemetry.protect_exempt"] = "Banking and gov excluded";
            d["telemetry.protect_active"] = "Connected";
            d["telemetry.protect_ready"] = "Banking and government sites excluded";
            d["telemetry.protect_running_fmt"] = "Connected • {0:N0} flows";
            d["telemetry.protect_sub_fmt"] = "TLS: {0:N0} • DNS: {1:N0} • Exempt: {2:N0} • Blocked: {3:N0}";
            d["overview.adv_show"] = "Show advanced options";
            d["overview.adv_hide"] = "Hide advanced options";
            d["hero.status_stopped"] = "Disconnected";
            d["hero.status_running"] = "Access to blocked sites is open";
            d["hero.quick_change"] = "Change";
            d["hero.quick_hide"] = "Hide";
            d["overview.wizard_link"] = "Auto Tune";
            d["overview.reassurance_exempt"] = "Banking and government sites excluded";
            d["overview.reassurance_active"] = "Banking and government sites excluded";
            d["telemetry.summary_title"] = "Connection Summary";
            d["telemetry.summary_ready"] = "Ready";
            d["telemetry.summary_traffic_fmt"] = "Traffic: {0}";
            d["telemetry.summary_mode_fmt"] = "{0} • {1}";
            d["telemetry.dns_encrypted"] = "Encrypted DoH";
            d["telemetry.dns_standard"] = "Standard DNS";
            d["overview.quick_speedtest"] = "DNS Speed Test";
            d["overview.live_log_show"] = "Live Log";
            d["overview.live_log_hide"] = "Hide Live Log";
            d["overview.isp_strip_label"] = "ISP Preset:";
            d["compact.profile_dns_fmt"] = "Mode: {0} • DNS: {1}";
            d["compact.metrics_fmt"] = "Ping: {0} • Loss: {1:0.0}% • Retrans: {2}";
            d["compact.server_ping_fmt"] = "{0}Game Server: {1} ({2} ms)";
            d["compact.server_fmt"] = "{0}Game Server: {1}";
            d["compact.hint"] = "Ctrl+Shift+D: Connect/Disconnect • Ctrl+Shift+O: Mini Overlay";

            // Log Toolbar
            d["log.clear"] = "Clear Log";
            d["log.clear_short"] = "Clear";
            d["log.flush_dns"] = "Flush DNS Cache";
            d["log.flush_short"] = "Flush DNS";
            d["log.flushing_short"] = "Flushing...";
            d["log.hint"] = "Connection events and logs appear here.";

            // ISP Presets
            d["isp.label"] = "ISP Preset:";
            d["isp.select_placeholder"] = "Select ISP...";
            d["isp.apply"] = "Apply";
            d["isp.applied"] = "ISP preset applied";

            // Region Lock & Country Packs
            d["region.lock_checkbox"] = "Block Distant Roblox Servers (Europe Only)";
            d["region.lock_tooltip"] = "Blocks Asia, Americas, and Oceania Roblox game servers to prefer European servers.";
            d["settings.chk.only_listed"] = "Apply only to listed sites";
            d["tip.only_listed"] = "When enabled, the selected mode applies only to listed domains.";
            d["country.label"] = "Country Pack:";
            d["country.load_btn"] = "Load Pack";
            d["country.folder_btn"] = "Open Folder";
            d["country.loaded_log_fmt"] = "[COUNTRY PACK] Loaded '{0}' ({1} domains). Click 'Save' to apply.";
            d["country.empty"] = "(no lists\\countries\\*.txt found)";

            // Speed Test (DNS Benchmark & Auto-Tune)
            d["bench.start_btn"] = "Start Speed Test";
            d["bench.running_btn"] = "Testing...";
            d["bench.autotune_btn"] = "Pick Fastest DNS";
            d["bench.autotune_running_btn"] = "Measuring...";
            d["bench.summary_idle"] = "Measure DNS response time and ping across providers.";
            d["bench.summary_running"] = "Testing DNS providers...";
            d["bench.summary_autotune_running"] = "Selecting the DNS server with the lowest ping...";
            d["bench.summary_best_fmt"] = "Fastest DNS: {0} ({1}) — {2}, {3}{4}";
            d["bench.summary_reachable"] = "reachable";
            d["bench.summary_done"] = "Speed test finished.";
            d["bench.summary_empty"] = "No benchmark results received.";
            d["bench.summary_err_fmt"] = "Benchmark error: {0}";
            d["bench.autotune_err_fmt"] = "DNS selection error: {0}";
            d["bench.autotune_none"] = "No reachable DNS server found.";
            d["bench.autotune_done_fmt"] = "Selected DNS: {0} ({1})";
            d["bench.col.provider"] = "Provider";
            d["bench.col.server"] = "Server IP";
            d["bench.col.domain"] = "Test Site";
            d["bench.col.resolved_ip"] = "Resolved IP";
            d["bench.col.dns_ms"] = "DNS Time";
            d["bench.col.ping"] = "Ping";
            d["bench.col.jitter"] = "Jitter";
            d["bench.col.status"] = "Status";

            // Settings & Domain Editor
            d["settings.header"] = "General Settings";
            d["settings.gaming_toggle_show"] = "Gaming Tools (Optional)";
            d["settings.gaming_toggle_hide"] = "Hide Gaming Tools";
            d["settings.auto_note"] = "IPv6 DNS leak protection and voice-chat compatibility remain enabled automatically.";
            d["settings.chk.autostart"] = "Start automatically with Windows";
            d["settings.chk.gamemode"] = "Auto-connect when Roblox or Discord launches";
            d["settings.chk.gamemode_stop"] = "Auto-disconnect when Roblox and Discord close";
            d["settings.chk.overlay"] = "In-game mini ping overlay (Ctrl+Shift+O)";
            d["settings.chk.whitelist"] = "Exclude banking, government, and anti-cheat sites";
            d["settings.chk.quic"] = "Browser QUIC fix (Recommended)";
            d["settings.chk.autoheal"] = "Auto-heal connection on network changes";
            d["settings.chk.sound"] = "Sound feedback on shortcuts and state changes";
            d["settings.btn.tweaks_checking"] = "Windows Net Tweaks: Checking";
            d["settings.btn.tweaks_active"] = "Windows Net Tweaks: Active (Revert)";
            d["settings.btn.tweaks_apply"] = "Windows Net Tweaks: Apply";
            d["settings.btn.tweaks_short"] = "Windows Net Tweaks";
            d["settings.btn.defender_guide"] = "Open Exclusion Guide";
            d["settings.btn.backup_export"] = "Export Settings";
            d["settings.btn.backup_import"] = "Import Settings";

            d["domains.btn.blacklist"] = "Custom List";
            d["domains.btn.whitelist"] = "Excluded Sites";
            d["domains.btn.save"] = "Save List";
            d["domains.btn.reload"] = "Reload";
            d["domains.btn.quick_add"] = "Add Site";
            d["domains.presets_label"] = "Presets:";
            d["domains.preset.both"] = "Discord & Roblox";
            d["domains.preset.roblox"] = "Roblox Only";
            d["domains.preset.discord"] = "Discord Only";
            d["domains.preset.tr_general"] = "Blocked Sites (TR)";
            d["domains.preset_hint"] = "Click Save to apply.";
            d["domains.whitelist_info"] = "Banking, government, and anti-cheat sites in this list are excluded from DPI processing.";
            d["domains.search_label"] = "Find:";
            d["domains.search_matches_fmt"] = "{0} lines";
            d["domains.count_fmt"] = "{0} — {1} domains";
            d["domains.missing_fmt"] = "List not found: {0}";
            d["domains.kind_whitelist"] = "Exclusion (Whitelist) list";
            d["domains.kind_blacklist"] = "Domain list";

            // Diagnostics Toolbar & Summaries
            d["diag.btn.check"] = "Connection Check";
            d["diag.btn.check_running"] = "Checking...";
            d["diag.btn.region_ping"] = "Region Ping";
            d["diag.btn.region_running"] = "Measuring...";
            d["diag.btn.wizard"] = "Auto Tune";
            d["diag.btn.wizard_stop"] = "Stop Scan";
            d["diag.btn.wizard_stop_short"] = "Stop";
            d["diag.btn.wizard_stopping"] = "Stopping...";
            d["diag.btn.wizard_stopping_short"] = "Stop...";
            d["diag.btn.history"] = "Server History";
            d["diag.btn.export_report"] = "Save Support Report";
            d["diag.chk.stop_first"] = "Stop on first working lightest tier";
            d["diag.summary_idle"] = "Check connection status or run Auto Tune to pick a working preset.";
            d["diag.summary_checking"] = "Checking WinDivert driver, conflicting services, live TLS, and DoH reachability...";
            d["diag.summary_done_fmt"] = "Connection check finished: {0}/{1} checks passed.";
            d["diag.summary_empty"] = "No diagnostic results received.";
            d["diag.summary_err_fmt"] = "Diagnostics error: {0}";

            d["region.summary_running"] = "Measuring latency to Istanbul CDN, Frankfurt, Amsterdam, London, and Discord...";
            d["region.summary_fastest_fmt"] = "Lowest latency: {0} ({1} ms{2}){3}";
            d["region.summary_done"] = "Region ping test completed.";
            d["region.summary_empty"] = "No region ping results received.";
            d["region.summary_err_fmt"] = "Region ping error: {0}";
            d["region.summary_server_ping_fmt"] = " | Game Server: {0} ({1} ms)";
            d["region.summary_server_fmt"] = " | Game Server: {0}";

            d["wizard.summary_start"] = "Testing (1/4): Starting from the lightest method...";
            d["wizard.summary_stopping"] = "Stopping scan as requested...";
            d["wizard.summary_stopping_step_fmt"] = "Stopping ({0}/{1}): {2}";
            d["wizard.summary_found_step_fmt"] = "Working setup found ({0}/{1}): {2}";
            d["wizard.summary_next_step_fmt"] = "Testing ({0}/{1}): {2}, trying next tier...";
            d["wizard.summary_eval_fmt"] = "Evaluating ({0}/{1}): Selecting optimal setup...";
            d["wizard.summary_cancelled"] = "Scan stopped by user.";
            d["wizard.summary_applied"] = "Working setup found and applied.";
            d["wizard.summary_none"] = "No working bypass tier found.";
            d["wizard.summary_none_hint"] = " Check antivirus exclusions or network connectivity.";
            d["wizard.summary_err_fmt"] = "Scan error: {0}";

            d["hist.summary_empty"] = "No Roblox game servers recorded yet.";
            d["hist.summary_count_fmt"] = "Showing last {0} unique Roblox game servers.";

            // Diagnostics Grid Columns & Badges
            d["diag.col.check"] = "Check";
            d["diag.col.status"] = "Status";
            d["diag.col.details"] = "Details";
            d["diag.col.rec"] = "Recommendation";
            d["diag.cell.passed"] = "PASSED";
            d["diag.cell.warn"] = "WARNING";

            d["region.col.target"] = "Region / Target";
            d["region.col.host"] = "Host";
            d["region.col.ip"] = "IP Address";
            d["region.col.ping"] = "Ping";
            d["region.col.jitter"] = "Jitter";
            d["region.col.status"] = "Status";

            d["wizard.col.tier"] = "Tier & Method";
            d["wizard.col.impact"] = "Speed Impact";
            d["wizard.col.dns"] = "DNS";
            d["wizard.col.pass"] = "Pass";
            d["wizard.col.rtt"] = "Time";
            d["wizard.col.result"] = "Result";
            d["wizard.cell.selected"] = "SELECTED";
            d["wizard.cell.passed"] = "PASSED";
            d["wizard.cell.partial"] = "PARTIAL";
            d["wizard.cell.failed"] = "FAILED";

            d["hist.col.time"] = "Time";
            d["hist.col.endpoint"] = "Server IP:Port";
            d["hist.col.region"] = "Region";
            d["hist.col.ping"] = "Ping";
            d["hist.col.status"] = "Status";
            d["hist.cell.high_ping"] = "Distant / High Ping";
            d["hist.cell.eu_low"] = "Europe (Low Ping)";
            d["hist.cell.normal"] = "Normal";

            // Auto-Update UI & Prompts
            d["update.check_btn"] = "Check for Updates";
            d["update.checking_btn"] = "Checking...";
            d["update.downloading"] = "Downloading update...";
            d["update.downloading_short"] = "Downloading...";
            d["update.install_prompt"] = "Download and install the new version?";
            d["update.up_to_date"] = "You are using the latest version.";
            d["update.available_title"] = "Update Available";
            d["update.summary_available_fmt"] = "New version available: v{0} (Current: v{1})";
            d["update.summary_err_fmt"] = "Update check failed: {0}";
            d["update.err_dialog_fmt"] = "Update check failed:\n{0}";
            d["update.browser_prompt_fmt"] = "A new version of SandDPI is available.\n\nCurrent Version: v{0}\nLatest Version: v{1}\n\nOpen the download page in your browser?";
            d["update.download_failed"] = "Failed to download update.";
            d["update.launch_failed"] = "Failed to launch updater helper.";

            // System Tray & Balloon Notifications
            d["tray.show"] = "Show Window";
            d["tray.ping_init"] = "Live Ping: Measuring...";
            d["tray.ping_fmt"] = "Live Ping: {0} ({1})";
            d["tray.server_waiting"] = "Game Server: None";
            d["tray.server_prefix"] = "Game Server: ";
            d["tray.server_warn_prefix"] = "Game Server (Distant): ";
            d["tray.start"] = "Connect";
            d["tray.stop"] = "Disconnect";
            d["tray.restart"] = "Reconnect";
            d["tray.wizard"] = "Auto Tune";
            d["tray.overlay"] = "In-Game Mini Ping Overlay (Ctrl+Shift+O)";
            d["tray.profile_menu"] = "Connection Mode";
            d["tray.dns_menu"] = "DNS Server";
            d["tray.custom_dns"] = "Custom DNS (IP:Port)...";
            d["tray.flush_dns"] = "Flush DNS Cache";
            d["tray.check_update"] = "Check for Updates";
            d["tray.exit"] = "Exit";
            d["tray.notify_active"] = "SandDPI — Connected";
            d["tray.notify_stopped"] = "SandDPI — Disconnected";
            d["tray.tip.started_hotkey"] = "Connected (Ctrl+Shift+D)";
            d["tray.tip.stopped_hotkey"] = "Disconnected (Ctrl+Shift+D)";
            d["tray.tip.minimized"] = "SandDPI keeps running in the system tray.";
            d["tray.tip.autoescalate_title"] = "SandDPI — Auto-Heal";
            d["tray.tip.autoescalate_fmt"] = "Connectivity failed; escalated to: {0}";
            d["tray.tip.gamemode_title"] = "SandDPI — Game Mode";
            d["tray.tip.gamemode_body"] = "Roblox or Discord detected; connected automatically.";
            d["tray.tip.start_err_title"] = "SandDPI — Connection Error";
            d["tray.tip.high_ping_title"] = "SandDPI — High Ping";

            // In-Game Mini Overlay
            d["overlay.stopped"] = "SandDPI • Disconnected";
            d["overlay.ready"] = "Ready";

            // Dialogs & MessageBoxes
            d["dlg.error_title"] = "Error";
            d["dlg.info_title"] = "Information";
            d["dlg.engine_error_title"] = "SandDPI — Error";
            d["dlg.dns.title"] = "Custom DNS (IPv4:Port)";
            d["dlg.dns.prompt"] = "Enter custom DNS IPv4 or IPv4:Port (e.g. 1.0.0.1 or 94.140.15.15:5353):";
            d["dlg.dns.cancel"] = "Cancel";
            d["dlg.dns.apply"] = "Apply";
            d["dlg.dns.invalid"] = "Invalid format. Example: 1.0.0.1 or 94.140.15.15:5353";

            d["dlg.defender.title"] = "Windows Security (Defender) Exclusion Guide";
            d["dlg.defender.body"] =
                "If Windows Security (Defender) or your antivirus blocks the WinDivert64.sys driver:\r\n" +
                "1. Open Start > Windows Security > Virus & threat protection.\r\n" +
                "2. Under 'Virus & threat protection settings', click 'Manage settings'.\r\n" +
                "3. Under 'Exclusions', click 'Add or remove exclusions' > 'Add an exclusion' > 'Folder'.\r\n" +
                "4. Select and confirm the SandDPI application folder (containing WinDivert.dll and WinDivert64.sys).";
            d["dlg.defender.open_btn"] = "Open Windows Security";
            d["dlg.defender.close_btn"] = "Close";
            d["dlg.defender.open_err_fmt"] = "Could not open Windows Security:\n{0}";

            d["dlg.tweaks.title"] = "Windows Network Tweaks";
            d["dlg.tweaks.confirm_enable"] =
                "Windows TCP latency tweaks (NetworkThrottlingIndex = -1, TcpAckFrequency = 1, and TCPNoDelay = 1 on active NICs) will be backed up and applied.\n\n" +
                "Note: You can revert anytime in one click.\n\n" +
                "Continue?";
            d["dlg.tweaks.confirm_restore"] =
                "Windows network settings will be restored to their original values from your saved backup.\n\n" +
                "Continue?";
            d["dlg.tweaks.done"] = "Operation completed.";
            d["dlg.tweaks.failed"] = "Operation failed.";

            d["dlg.report.title"] = "Save Support Report";
            d["dlg.report.filter"] = "Text Report (*.txt)|*.txt|All Files (*.*)|*.*";
            d["dlg.report.saved"] = "Support report saved.";
            d["dlg.report.err_fmt"] = "Failed to save report:\n{0}";

            d["dlg.profile.export_title"] = "Export Settings";
            d["dlg.profile.import_title"] = "Import Settings File";
            d["dlg.profile.filter"] = "SandDPI Settings (*.json)|*.json|All Files (*.*)|*.*";
            d["dlg.profile.exported"] = "Settings exported.";
            d["dlg.profile.export_err_fmt"] = "Failed to export settings:\n{0}";
            d["dlg.profile.imported_with_domains"] = "Settings and domain list imported.";
            d["dlg.profile.imported"] = "Settings imported.";
            d["dlg.profile.import_err_fmt"] = "Failed to import settings:\n{0}";
            d["dlg.profile.too_large"] = "Settings file is too large (maximum 1 MB supported).";
            d["log.autostart_retry"] = "[AUTO-START] Retrying startup after boot...";

            d["dlg.domains.read_err_fmt"] = "Failed to read {0}:\n{1}";
            d["dlg.domains.save_err_fmt"] = "Failed to save list:\n{0}";
            d["dlg.domains.saved_whitelist_fmt"] = "Exclusion list saved ({0} entries){1}.";
            d["dlg.domains.saved_whitelist_live_suffix"] = " and applied to the active connection";
            d["dlg.domains.saved_live_fmt"] = "Domain list saved ({0} entries) and applied to the active connection.";
            d["dlg.domains.saved_fmt"] = "Domain list saved ({0} entries).";

            d["dlg.engine.missing_list_fmt"] = "Domain list file not found: {0}";
            d["dlg.engine.unknown_err"] = "Unknown startup error.";
            d["dlg.engine.start_err_fmt"] = "Could not start connection:\n\n{0}";
            d["dlg.autostart.err_fmt"] = "Failed to update startup setting:\n\n{0}";
            d["dlg.autostart.task_err"] = "Could not update Task Scheduler.";

            // Control Tooltips
            d["tip.lang_toggle"] = "Switches the interface language between Turkish and English.";
            d["tip.compact_toggle"] = "Switches between simple and advanced view.";
            d["tip.quick_wizard"] = "Tests and applies the lightest working setting for your connection.";
            d["tip.start_stop"] = "Connects or disconnects.";
            d["tip.exit_tray"] = "Minimizes SandDPI to the system tray.";
            d["tip.compact_advanced"] = "Returns to advanced view.";
            d["tip.compact_start_stop"] = "Connects or disconnects.";
            d["tip.compact_wizard"] = "Starts automatic setup test.";
            d["tip.status_badge"] = "Shows whether the connection is currently active.";
            d["tip.status_ring"] = "Click to connect or disconnect.";
            d["tip.quick_settings"] = "Change mode, scope, and DNS settings.";
            d["tip.quick_speedtest"] = "Open DNS Speed Test.";
            d["tip.cbo_profile"] = "Select connection mode. Not sure? Use Auto Tune.";
            d["tip.cbo_dns"] = "Select a DNS server. Use DoH or Port 5353 if DNS is filtered.";
            d["tip.custom_dns"] = "Configure a custom DNS (IPv4 or IPv4:Port).";
            d["tip.uptime"] = "Continuous active connection duration.";
            d["tip.card_ping"] = "Live latency and packet loss to the active DNS server.";
            d["tip.card_protect"] = "Processed connection count and exclusion status.";
            d["tip.card_server"] = "Active mode and connection details.";
            d["tip.nav_overview"] = "Main connection screen.";
            d["tip.nav_speedtest"] = "Benchmark DNS server response times.";
            d["tip.nav_settings"] = "General, connection, site lists, and advanced settings.";
            d["tip.nav_diagnostics"] = "Connection check, DNS speed test, and live log.";
            d["tip.clear_log"] = "Clears log lines.";
            d["tip.flush_dns"] = "Flushes Windows DNS cache.";
            d["tip.run_benchmark"] = "Measures DNS response time and ping across providers.";
            d["tip.autotune"] = "Automatically selects the lowest-ping DNS server.";
            d["tip.chk_autostart"] = "Starts automatically at Windows logon with your saved settings.";
            d["tip.chk_gamemode"] = "Automatically connects when Roblox or Discord launches.";
            d["tip.chk_gamemode_stop"] = "Automatically disconnects after Roblox and Discord close.";
            d["tip.chk_overlay"] = "Shows a click-through mini ping bar on screen.";
            d["tip.chk_sound"] = "Plays a short system sound on state changes.";
            d["tip.chk_quic"] = "Forces browsers to fall back from UDP 443 QUIC to TCP 443 HTTPS.";
            d["tip.chk_whitelist"] = "Excludes banking, government, and anti-cheat domains from DPI processing.";
            d["tip.chk_autoheal"] = "Flushes DNS on network switches and escalates only if blocked.";
            d["tip.cbo_isp"] = "Select recommended preset for your ISP.";
            d["tip.btn_apply_isp"] = "Applies the selected ISP preset.";
            d["tip.btn_tweaks"] = "Applies or reverts Windows TCP latency tweaks.";
            d["tip.btn_defender"] = "Shows Windows Security exclusion steps.";
            d["tip.btn_export_profile"] = "Saves your current settings to a .json file.";
            d["tip.btn_import_profile"] = "Loads a previously saved .json settings file.";
            d["tip.btn_edit_blacklist"] = "Edits domains used in Custom List scope.";
            d["tip.btn_edit_whitelist"] = "Edits excluded banking, government, and anti-cheat sites.";
            d["tip.txt_quick_add"] = "Enter a URL or domain and press Enter.";
            d["tip.btn_quick_add"] = "Adds the domain to the list.";
            d["tip.txt_search"] = "Searches the active list.";
            d["tip.btn_save_list"] = "Saves the list and reloads the active connection.";
            d["tip.btn_reload_list"] = "Reloads the saved list from disk.";
            d["tip.preset_both"] = "Loads Discord and Roblox domains.";
            d["tip.preset_roblox"] = "Loads Roblox domains only.";
            d["tip.preset_discord"] = "Loads Discord domains only.";
            d["tip.preset_tr_general"] = "Loads commonly blocked sites in Turkey.";
            d["tip.btn_diag"] = "Checks WinDivert driver, conflicting services, TLS, and DoH reachability.";
            d["tip.btn_region_ping"] = "Measures ping and jitter to European game servers and Discord.";
            d["tip.btn_wizard"] = "Tests from lightest mode upward to find a working setup.";
            d["tip.btn_history"] = "Lists recently joined Roblox game servers.";
            d["tip.chk_stop_first"] = "Stops on the first working lightest tier.";
            d["tip.btn_export_report"] = "Saves diagnostic checks and sanitized logs to a .txt file.";
            d["tip.btn_check_update"] = "Checks for a newer SandDPI version.";

            // NetworkTools User-Visible Strings (Grids, Wizard Tiers, Diagnostics, Regions)
            d["nt.region.istanbul_cdn"] = "Istanbul Roblox CDN";
            d["nt.region.frankfurt"] = "Europe Central (Frankfurt)";
            d["nt.region.amsterdam"] = "Europe West (Amsterdam)";
            d["nt.region.london"] = "Europe North (London)";
            d["nt.region.discord"] = "Discord Gateway";

            d["nt.status.ok"] = "OK";
            d["nt.status.error"] = "Error";
            d["nt.status.timeout"] = "Timeout";
            d["nt.status.ping_timeout"] = "Ping Timeout";
            d["nt.status.dns_failed"] = "DNS Failed";
            d["nt.status.dns_unresolved"] = "DNS resolution failed";
            d["nt.status.dns_poisoned"] = "DNS Poisoned / Invalid IP";
            d["nt.status.tcp_timeout"] = "TCP Timeout";
            d["nt.status.conn_reset_dpi"] = "Connection reset (DPI/Blocked)";
            d["nt.status.isp_redirect"] = "ISP Redirect Block";
            d["nt.status.tls_cert_err"] = "TLS/SSL certificate error";

            d["nt.autotune.best_ping_fmt"] = "Best DNS: {0} ({1}) — Ping: {2} ms, Jitter: {3} ms, DNS: {4} ms";
            d["nt.autotune.best_dns_fmt"] = "Best DNS: {0} ({1}) — DNS: {2} ms (no ICMP ping reply)";
            d["nt.autotune.none"] = "No response from any DNS server. Please check your network connection.";

            d["nt.update.no_release"] = "No newer release published yet (your version is up to date).";
            d["nt.update.rate_limit"] = "GitHub API rate limit reached. Please try again later.";
            d["nt.update.failed"] = "GitHub update check failed.";
            d["nt.update.tag_parse_err"] = "Could not parse GitHub release tag.";

            d["nt.tier1.name"] = "Tier 1: Custom List";
            d["nt.tier1.impact"] = "0% Speed Impact (Lightest)";
            d["nt.tier2.name"] = "Tier 1: Light";
            d["nt.tier2.impact"] = "0% Speed Impact (Lightest)";
            d["nt.tier3.name"] = "Tier 2: Balanced (Recommended)";
            d["nt.tier3.impact"] = "Balanced";
            d["nt.tier4.name"] = "Tier 4: Balanced + Port 5353 DNS";
            d["nt.tier4.impact"] = "Balanced (Port 5353)";
            d["nt.tier4.doh_classic_name"] = "Tier 4: Classic (TTL 5) + Fallback DoH";
            d["nt.tier4.doh_classic_impact"] = "Classic TTL 5 (DoH)";
            d["nt.tier5.name"] = "Tier 3: Full Power (Superonline)";
            d["nt.tier5.impact"] = "Full Power";
            d["nt.tier6.name"] = "Tier 4: Full Power + Encrypted DoH";
            d["nt.tier6.impact"] = "Full Power (DoH)";
            d["nt.wizard.captive_portal"] = "Wi-Fi sign-in screen (Captive Portal) detected. Sign in via your browser first, then try again.";
            d["nt.wizard.offline"] = "No internet connection detected (offline). Check your network connection.";
            d["nt.wizard.direct_ok_name"] = "Direct Access (No DPI Needed)";
            d["nt.wizard.already_unblocked_fmt"] = "Roblox and Discord are already reachable without DPI bypass ({0} ms).";
            d["nt.wizard.not_tested"] = "Not tested";
            d["nt.wizard.row_summary_fmt"] = "{0}/{1} targets ({2} ms) — {3}";
            d["nt.wizard.cancelled_count_fmt"] = "Scan stopped by user ({0}/{1} tiers tested).";
            d["nt.wizard.recommended_fmt"] = "Recommended: {0} | {1} | DNS: {2} ({3}/{4} targets, avg. {5} ms)";
            d["nt.wizard.partial_fmt"] = "Partial reachability ({0}/{1} targets) — Best result: {2} | DNS: {3}. Check antivirus/network firewall.";
            d["nt.wizard.none_fmt"] = "No working bypass tier found ({0}).";

            d["nt.roblox.london"] = "London (UK)";
            d["nt.roblox.warsaw"] = "Warsaw (PL)";
            d["nt.roblox.us"] = "North America (US)";
            d["nt.roblox.asia"] = "Asia (SG/JP)";
            d["nt.roblox.global"] = "Roblox Global Server";
            d["nt.roblox.game_server"] = "Roblox Game Server";
            d["nt.roblox.high_ping_advice_fmt"] = "Distant or high-ping server ({0} • {1} ms). Rejoining or enabling EU Region Lock can improve ping.";

            d["nt.diag.windivert.name"] = "WinDivert Driver & Filter";
            d["nt.diag.windivert.ok_details"] = "WinDivert.dll and WinDivert64.sys present; filter compiled cleanly.";
            d["nt.diag.windivert.ok_rec"] = "Driver components are ready.";
            d["nt.diag.windivert.fail_rec"] = "Ensure WinDivert.dll and WinDivert64.sys are in the app folder and not quarantined by antivirus.";

            d["nt.diag.conflicts.name"] = "Conflicting Software / Services";
            d["nt.diag.conflicts.ok_details"] = "No conflicting DPI tool (GoodbyeDPI/winws/ByeDPI), active VPN tunnel, stuck driver, or antivirus block detected.";
            d["nt.diag.conflicts.ok_rec"] = "No action needed.";
            d["nt.diag.conflicts.found_fmt"] = "Detected conflicts: {0}";
            d["nt.diag.conflicts.kaspersky_rec"] = "Add WinDivert64.sys to your antivirus exclusions and stop any other DPI or VPN services.";
            d["nt.diag.conflicts.other_rec"] = "Stop conflicting DPI tools (GoodbyeDPI/winws/ByeDPI), active VPN tunnels, or ExitLag/WARP and reconnect.";

            d["nt.diag.https.name"] = "Live HTTPS / TLS Reachability";
            d["nt.diag.https.ok_rec"] = "TLS connectivity to Roblox, CDN, and Discord targets is healthy.";
            d["nt.diag.https.fail_rec"] = "Blocked or timed out. Connect and try Cloudflare DoH or Port 5353 DNS.";

            d["nt.diag.doh.name"] = "Encrypted DoH (1.1.1.1) Reachability";
            d["nt.diag.doh.ok_details_fmt"] = "1.1.1.1 DoH active ({0} ms) — tr.rbxcdn.com -> {1}";
            d["nt.diag.doh.ok_rec"] = "Encrypted DoH queries are working normally.";
            d["nt.diag.doh.unexpected_fmt"] = "DoH returned unexpected response (HTTP {0}, {1} ms).";
            d["nt.diag.doh.unexpected_rec"] = "DoH may be filtered on your network; try connecting or using Port 5353 DNS.";
            d["nt.diag.doh.unreachable_fmt"] = "1.1.1.1 DoH unreachable ({0}).";
            d["nt.diag.doh.unreachable_rec"] = "Check your internet or firewall connection, or use AdGuard/OpenDNS (Port 5353).";

            d["nt.tweaks.admin_denied"] = "Write access to HKLM registry was denied. Please run SandDPI as Administrator.";

            return d;
        }
    }
}
