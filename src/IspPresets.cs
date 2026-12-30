using System;

namespace SandDPI
{
    public sealed class IspPreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public DpiMode Mode { get; set; }
        public string DnsServer { get; set; }
        public ushort DnsPort { get; set; }
        public bool UseDoH { get; set; }
        public string DoHUrl { get; set; }
        public bool BlockQuic { get; set; }
        public string DescriptionTr { get; set; }
        public string DescriptionEn { get; set; }

        public IspPreset()
        {
            Id = string.Empty;
            Name = string.Empty;
            Mode = DpiMode.ZeroStutterAutoTtl;
            DnsServer = "1.1.1.1";
            DnsPort = 53;
            UseDoH = false;
            DoHUrl = "https://1.1.1.1/dns-query";
            BlockQuic = true;
            DescriptionTr = string.Empty;
            DescriptionEn = string.Empty;
        }

        public IspPreset(
            string id,
            string name,
            DpiMode mode,
            string dnsServer,
            bool useDoH,
            string doHUrl,
            bool blockQuic,
            string descriptionTr,
            string descriptionEn)
            : this(id, name, mode, dnsServer, ExtractPortOrDefault(dnsServer, 53), useDoH, doHUrl, blockQuic, descriptionTr, descriptionEn)
        {
        }

        public IspPreset(
            string id,
            string name,
            DpiMode mode,
            string dnsServer,
            ushort dnsPort,
            bool useDoH,
            string doHUrl,
            bool blockQuic,
            string descriptionTr,
            string descriptionEn)
        {
            Id = id ?? string.Empty;
            Name = name ?? string.Empty;
            Mode = mode;
            DnsServer = dnsServer ?? "1.1.1.1";
            DnsPort = dnsPort == 0 ? (ushort)53 : dnsPort;
            UseDoH = useDoH;
            DoHUrl = doHUrl ?? string.Empty;
            BlockQuic = blockQuic;
            DescriptionTr = descriptionTr ?? string.Empty;
            DescriptionEn = descriptionEn ?? string.Empty;
        }

        private static ushort ExtractPortOrDefault(string dnsServer, ushort defaultPort)
        {
            if (string.IsNullOrEmpty(dnsServer))
            {
                return defaultPort;
            }
            int colon = dnsServer.LastIndexOf(':');
            if (colon > 0 && colon + 1 < dnsServer.Length)
            {
                ushort parsed;
                if (ushort.TryParse(dnsServer.Substring(colon + 1).Trim(), out parsed) && parsed > 0)
                {
                    return parsed;
                }
            }
            return defaultPort;
        }

        public string GetDescription(string lang)
        {
            if (!string.IsNullOrEmpty(lang) &&
                lang.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                return DescriptionEn;
            }
            return DescriptionTr;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    public static class IspPresets
    {
        private static readonly IspPreset[] Presets = new IspPreset[]
        {
            new IspPreset(
                "superonline",
                "Superonline Fiber",
                DpiMode.SuperonlineBadSeq,
                "94.140.14.140",
                53,
                true,
                "https://dns.adguard-dns.com/dns-query",
                true,
                "Superonline Fiber DPI filtresi için BadSeq + AdGuard DoH + QUIC engelleme.",
                "BadSeq + AdGuard DoH + QUIC blocking tuned for Superonline Fiber DPI."),

            new IspPreset(
                "turktelekom",
                "Türk Telekom",
                DpiMode.ZeroStutterAutoTtl,
                "1.1.1.1",
                53,
                false,
                "https://1.1.1.1/dns-query",
                true,
                "Türk Telekom hatları için takılmasız Auto-TTL + Cloudflare DNS (1.1.1.1).",
                "Zero-stutter Auto-TTL + Cloudflare DNS (1.1.1.1) tuned for Türk Telekom lines."),

            new IspPreset(
                "vodafone",
                "Vodafone Fiber / Net",
                DpiMode.ZeroStutterAutoTtl,
                "94.140.14.140",
                53,
                true,
                "https://dns.adguard-dns.com/dns-query",
                true,
                "Vodafone Fiber / Net için Auto-TTL + AdGuard DoH (DNS yönlendirme koruması) + QUIC engelleme.",
                "Auto-TTL + AdGuard DoH (DNS hijack protection) + QUIC blocking tuned for Vodafone Fiber / Net."),

            new IspPreset(
                "turknet",
                "TurkNet",
                DpiMode.PureFragmentation,
                "1.1.1.1",
                53,
                false,
                "https://1.1.1.1/dns-query",
                true,
                "TurkNet için sahte paketsiz saf TLS parçalaması + Cloudflare DNS (1.1.1.1).",
                "Pure TLS fragmentation without fake packets + Cloudflare DNS (1.1.1.1) for TurkNet."),

            new IspPreset(
                "kablonet",
                "Kablonet",
                DpiMode.ZeroStutterAutoTtl,
                "208.67.222.222:5353",
                5353,
                false,
                "https://1.1.1.1/dns-query",
                true,
                "Kablonet (Türksat) için Auto-TTL + OpenDNS 5353 portu (DNS yönlendirme koruması).",
                "Auto-TTL + OpenDNS port 5353 (DNS hijack protection) tuned for Kablonet (Türksat).")
        };

        public static IspPreset[] GetAll()
        {
            IspPreset[] copy = new IspPreset[Presets.Length];
            for (int i = 0; i < Presets.Length; i++)
            {
                copy[i] = ClonePreset(Presets[i]);
            }
            return copy;
        }

        public static IspPreset FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            string trimmed = id.Trim();
            for (int i = 0; i < Presets.Length; i++)
            {
                if (string.Equals(Presets[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return ClonePreset(Presets[i]);
                }
            }

            return null;
        }

        private static IspPreset ClonePreset(IspPreset p)
        {
            if (p == null)
            {
                return null;
            }

            return new IspPreset(
                p.Id,
                p.Name,
                p.Mode,
                p.DnsServer,
                p.DnsPort,
                p.UseDoH,
                p.DoHUrl,
                p.BlockQuic,
                p.DescriptionTr,
                p.DescriptionEn);
        }
    }
}
