using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security;
using System.Security.AccessControl;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace SandDPI
{
    public sealed class DnsBenchmarkRow
    {
        public string ProviderName { get; set; }
        public string DnsIp { get; set; }
        public string Domain { get; set; }
        public bool Success { get; set; }
        public string ResolvedIp { get; set; }
        public int? DnsMs { get; set; }
        public int? PingMs { get; set; }
        public int? JitterMs { get; set; }
        public string StatusText { get; set; }
    }

    public sealed class RegionPingRow
    {
        public string RegionName { get; set; }
        public string TargetHost { get; set; }
        public string ResolvedIp { get; set; }
        public int? PingMs { get; set; }
        public int? JitterMs { get; set; }
        public bool Success { get; set; }
        public string StatusText { get; set; }
    }

    public sealed class AutoTuneResult
    {
        public bool Success { get; set; }
        public string BestDnsName { get; set; }
        public string BestDnsEndpoint { get; set; }
        public int? BestPingMs { get; set; }
        public int? BestJitterMs { get; set; }
        public string Summary { get; set; }
    }

    public sealed class DiagnosticCheckRow
    {
        public string CheckName { get; set; }
        public bool Passed { get; set; }
        public string Details { get; set; }
        public string Recommendation { get; set; }
    }

    public sealed class UpdateCheckResult
    {
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public bool HasUpdate { get; set; }
        public string ReleaseUrl { get; set; }
        public string DownloadUrl { get; set; }
        public string ExpectedSha256 { get; set; }
        public string ErrorMessage { get; set; }
    }

    public sealed class StrategyTestRow
    {
        public int TierNumber { get; set; }
        public DpiMode Mode { get; set; }
        public string ProfileName { get; set; }
        public string SpeedImpact { get; set; }
        public string DnsSummary { get; set; }
        public string DnsEndpoint { get; set; }
        public bool UseDohProxy { get; set; }
        public string DohEndpointUrl { get; set; }
        public bool BlockQuicInitial { get; set; }
        public int PassedCount { get; set; }
        public int TotalCount { get; set; }
        public int AvgHandshakeMs { get; set; }
        public bool Success { get; set; }
        public bool SelectedAsWinner { get; set; }
        public string Summary { get; set; }
    }

    public sealed class StrategyFinderResult
    {
        public bool Success { get; set; }
        public bool Cancelled { get; set; }
        public bool StoppedEarlyOnLightest { get; set; }
        public bool IsOffline { get; set; }
        public bool IsCaptivePortal { get; set; }
        public bool AlreadyUnblocked { get; set; }
        public bool IsPartialSuccess { get; set; }
        public int RecommendedTierNumber { get; set; }
        public DpiMode RecommendedMode { get; set; }
        public string RecommendedProfileName { get; set; }
        public string RecommendedSpeedImpact { get; set; }
        public string RecommendedDnsEndpoint { get; set; }
        public bool RecommendedUseDohProxy { get; set; }
        public string RecommendedDohEndpointUrl { get; set; }
        public bool RecommendedBlockQuicInitial { get; set; }
        public string Details { get; set; }
        public List<StrategyTestRow> Rows { get; set; }
    }

    public sealed class NetworkResetResult
    {
        public bool Success;
        public bool InternetReachable;
        public string Summary;
        public List<string> Steps = new List<string>();
    }

    public sealed class RobloxServerInfo
    {
        public bool Found { get; set; }
        public string ServerIp { get; set; }
        public int Port { get; set; }
        public string RegionName { get; set; }
        public int? PingMs { get; set; }
        public bool IsEuropeanRegion { get; set; }
        public bool IsHighPingWarning { get; set; }
        public string PingAdvice { get; set; }
        public string StatusText { get; set; }
    }

    public sealed class RobloxServerHistoryEntry
    {
        public DateTime SeenAtLocal { get; set; }
        public string ServerIp { get; set; }
        public int Port { get; set; }
        public string RegionName { get; set; }
        public int? PingMs { get; set; }
        public bool IsEuropeanRegion { get; set; }
        public bool IsHighPingWarning { get; set; }
    }

    public sealed class LatencyTweaksStatus
    {
        public bool IsApplied { get; set; }
        public bool HasBackup { get; set; }
        public string Details { get; set; }
    }

    public static partial class NetworkTools
    {
        public const string CurrentVersion = "2.0.0";
        public const string BrandName = "SandDPI";

        [System.Runtime.InteropServices.DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")]
        [System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
        private static extern uint DnsFlushResolverCacheNative();

        private const string AutoStartTaskName = "SandDPI_AutoStart";
        private const string GitHubLatestReleaseApiUrl = "https://api.github.com/repos/SandL0J/SandDPI/releases/latest";
        private const string GitHubLatestReleaseWebUrl = "https://github.com/SandL0J/SandDPI/releases/latest";
        private const string GitHubReleasesFallbackUrl = "https://github.com/SandL0J/SandDPI/releases";
        private const string DohCheckUrl = "https://1.1.1.1/dns-query?name=tr.rbxcdn.com&type=A";
        private const string LatencyBackupRegPath = @"Software\SandDPI\LatencyBackup";
        private const string MultimediaSysProfileRegPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        private const string TcpipInterfacesRegPath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        private static readonly object RngLock = new object();
        private static readonly RNGCryptoServiceProvider CryptoRng = new RNGCryptoServiceProvider();
        private static readonly Regex PathSanitizeRegex = new Regex(@"[A-Za-z]:\\[^\s""'<>|\)]+", RegexOptions.Compiled);
        private static readonly Regex RobloxConnectRegex = new Regex(@"Connecting to (?:UDMUX server )?(\d+\.\d+\.\d+\.\d+):(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RobloxDisconnectRegex = new Regex(@"Disconnect(?:ed|ing)?\s+from|Connection\s+lost|Destroying\s+NetworkClient|Replicator\s+destroyed", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        [DataContract]
        private sealed class GitHubReleaseDto
        {
            [DataMember(Name = "tag_name")]
            public string TagName { get; set; }

            [DataMember(Name = "html_url")]
            public string HtmlUrl { get; set; }

            [DataMember(Name = "assets")]
            public GitHubAssetDto[] Assets { get; set; }
        }

        [DataContract]
        private sealed class GitHubAssetDto
        {
            [DataMember(Name = "name")]
            public string Name { get; set; }

            [DataMember(Name = "browser_download_url")]
            public string BrowserDownloadUrl { get; set; }
        }

        private sealed class ProgressiveTierEntry
        {
            public readonly int TierNumber;
            public readonly DpiMode Mode;
            public readonly string ProfileName;
            public readonly string SpeedImpact;
            public readonly string DnsEndpoint;
            public readonly bool UseDohProxy;
            public readonly string DohEndpointUrl;
            public readonly bool BlockQuicInitial;

            public ProgressiveTierEntry(
                int tierNumber,
                DpiMode mode,
                string profileName,
                string speedImpact,
                string dnsEndpoint,
                bool useDohProxy,
                string dohEndpointUrl,
                bool blockQuicInitial)
            {
                TierNumber = tierNumber;
                Mode = mode;
                ProfileName = profileName;
                SpeedImpact = speedImpact;
                DnsEndpoint = dnsEndpoint;
                UseDohProxy = useDohProxy;
                DohEndpointUrl = dohEndpointUrl;
                BlockQuicInitial = blockQuicInitial;
            }
        }

        private sealed class DnsProviderEntry
        {
            public readonly string Name;
            public readonly string Ip;

            public DnsProviderEntry(string name, string ip)
            {
                Name = name;
                Ip = ip;
            }
        }

        private sealed class RegionTargetEntry
        {
            public readonly string RegionName;
            public readonly string TargetHost;

            public RegionTargetEntry(string regionName, string targetHost)
            {
                RegionName = regionName;
                TargetHost = targetHost;
            }
        }

        private static readonly DnsProviderEntry[] BenchmarkProviders = new DnsProviderEntry[]
        {
            new DnsProviderEntry("Cloudflare", "1.1.1.1"),
            new DnsProviderEntry("Quad9", "9.9.9.9"),
            new DnsProviderEntry("AdGuard", "94.140.14.140"),
            new DnsProviderEntry("AdGuard (Port 5353)", "94.140.14.140:5353"),
            new DnsProviderEntry("OpenDNS (Port 5353)", "208.67.222.222:5353"),
            new DnsProviderEntry("Google", "8.8.8.8"),
            new DnsProviderEntry("Yandex", "77.88.8.8")
        };

        private static readonly DnsProviderEntry[] AutoTuneProviders = new DnsProviderEntry[]
        {
            new DnsProviderEntry("Cloudflare", "1.1.1.1"),
            new DnsProviderEntry("Quad9", "9.9.9.9"),
            new DnsProviderEntry("AdGuard", "94.140.14.140"),
            new DnsProviderEntry("AdGuard (Port 5353)", "94.140.14.140:5353"),
            new DnsProviderEntry("OpenDNS (Port 5353)", "208.67.222.222:5353")
        };

        private static readonly RegionTargetEntry[] RegionTargets = new RegionTargetEntry[]
        {
            new RegionTargetEntry("İstanbul Roblox CDN", "tr.rbxcdn.com"),
            new RegionTargetEntry("Avrupa Merkez (Frankfurt)", "162.159.128.233"),
            new RegionTargetEntry("Avrupa Batı (Amsterdam)", "162.159.130.233"),
            new RegionTargetEntry("Avrupa Kuzey (Londra)", "162.159.129.233"),
            new RegionTargetEntry("Discord Gateway", "discord.com")
        };

        private static readonly string[] BenchmarkDomains = new string[]
        {
            "www.roblox.com",
            "tr.rbxcdn.com"
        };

        public static bool ParseDnsEndpoint(string dnsSpec, out IPAddress address, out int port)
        {
            address = null;
            port = 53;

            if (string.IsNullOrEmpty(dnsSpec))
            {
                return false;
            }

            string trimmed = dnsSpec.Trim();
            int colonIdx = trimmed.LastIndexOf(':');
            if (colonIdx > 0 && colonIdx == trimmed.IndexOf(':'))
            {
                string ipPart = trimmed.Substring(0, colonIdx).Trim();
                string portPart = trimmed.Substring(colonIdx + 1).Trim();
                int parsedPort;
                if (!int.TryParse(portPart, out parsedPort) || parsedPort < 1 || parsedPort > 65535)
                {
                    return false;
                }
                port = parsedPort;
                trimmed = ipPart;
            }

            IPAddress parsed;
            if (!IPAddress.TryParse(trimmed, out parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }

            address = parsed;
            return true;
        }

        public static string ExtractCleanDomainFromInput(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return null;
            }

            string s = rawInput.Trim();
            if (s.Length == 0)
            {
                return null;
            }

            int schemeIdx = s.IndexOf("://", StringComparison.Ordinal);
            if (schemeIdx >= 0)
            {
                if (schemeIdx == 0)
                {
                    return null;
                }

                bool validScheme = true;
                for (int i = 0; i < schemeIdx; i++)
                {
                    char sc = s[i];
                    bool okSchemeChar = (sc >= 'a' && sc <= 'z') ||
                                        (sc >= 'A' && sc <= 'Z') ||
                                        (i > 0 && ((sc >= '0' && sc <= '9') || sc == '+' || sc == '-' || sc == '.'));
                    if (!okSchemeChar)
                    {
                        validScheme = false;
                        break;
                    }
                }

                if (validScheme)
                {
                    s = s.Substring(schemeIdx + 3);
                }
                else
                {
                    int firstSep = s.IndexOfAny(new char[] { '/', '?', '#' });
                    if (firstSep < 0 || schemeIdx < firstSep)
                    {
                        return null;
                    }
                }
            }

            int pathIdx = s.IndexOfAny(new char[] { '/', '?', '#' });
            if (pathIdx >= 0)
            {
                s = s.Substring(0, pathIdx);
            }

            int atIdx = s.LastIndexOf('@');
            if (atIdx >= 0)
            {
                if (atIdx == 0 || s.IndexOf('@') != atIdx)
                {
                    return null;
                }
                s = s.Substring(atIdx + 1);
            }

            int colonIdx = s.IndexOf(':');
            if (colonIdx >= 0)
            {
                if (colonIdx == 0 || s.IndexOf(':', colonIdx + 1) >= 0)
                {
                    return null;
                }
                string portStr = s.Substring(colonIdx + 1);
                int portNum;
                if (!int.TryParse(portStr, out portNum) || portNum < 1 || portNum > 65535)
                {
                    return null;
                }
                s = s.Substring(0, colonIdx);
            }

            s = s.Trim().ToLowerInvariant();
            if (s.StartsWith("*.", StringComparison.Ordinal))
            {
                s = s.Substring(2);
            }

            if (s.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                return null;
            }

            s = s.TrimEnd('.');
            if (s.Length < 3 || s.Length > 253)
            {
                return null;
            }

            if (s.IndexOf('.') <= 0 || s.IndexOf(' ') >= 0)
            {
                return null;
            }

            string[] labels = s.Split('.');
            if (labels.Length < 2)
            {
                return null;
            }

            for (int i = 0; i < labels.Length; i++)
            {
                string label = labels[i];
                if (label.Length < 1 || label.Length > 63)
                {
                    return null;
                }
                if (label[0] == '-' || label[label.Length - 1] == '-')
                {
                    return null;
                }
                for (int c = 0; c < label.Length; c++)
                {
                    char ch = label[c];
                    bool isValidChar = (ch >= 'a' && ch <= 'z') ||
                                       (ch >= '0' && ch <= '9') ||
                                       ch == '-';
                    if (!isValidChar)
                    {
                        return null;
                    }
                }
            }

            if (Uri.CheckHostName(s) != UriHostNameType.Dns)
            {
                return null;
            }

            return s;
        }

        private static string GetLocalizedRegionTargetName(string defaultTrName)
        {
            if (string.Equals(defaultTrName, "İstanbul Roblox CDN", StringComparison.Ordinal))
            {
                return L.T("nt.region.istanbul_cdn", defaultTrName);
            }
            if (string.Equals(defaultTrName, "Avrupa Merkez (Frankfurt)", StringComparison.Ordinal))
            {
                return L.T("nt.region.frankfurt", defaultTrName);
            }
            if (string.Equals(defaultTrName, "Avrupa Batı (Amsterdam)", StringComparison.Ordinal))
            {
                return L.T("nt.region.amsterdam", defaultTrName);
            }
            if (string.Equals(defaultTrName, "Avrupa Kuzey (Londra)", StringComparison.Ordinal))
            {
                return L.T("nt.region.london", defaultTrName);
            }
            if (string.Equals(defaultTrName, "Discord Gateway", StringComparison.Ordinal))
            {
                return L.T("nt.region.discord", defaultTrName);
            }
            return defaultTrName;
        }

        public static DnsBenchmarkRow MeasureHostViaDns(
            string providerName,
            string dnsIp,
            string domain,
            int dnsTimeoutMs = 1000,
            int pingTimeoutMs = 800)
        {
            DnsBenchmarkRow row = new DnsBenchmarkRow();
            row.ProviderName = providerName;
            row.DnsIp = dnsIp;
            row.Domain = domain;
            row.Success = false;
            row.ResolvedIp = "-";
            row.DnsMs = null;
            row.PingMs = null;
            row.JitterMs = null;
            row.StatusText = L.T("nt.status.error", "Hata");

            if (string.IsNullOrEmpty(dnsIp) || string.IsNullOrEmpty(domain))
            {
                row.StatusText = "Geçersiz parametre";
                return row;
            }

            IPAddress dnsAddress;
            int dnsPort;
            if (!ParseDnsEndpoint(dnsIp, out dnsAddress, out dnsPort))
            {
                row.StatusText = "Geçersiz DNS IPv4";
                return row;
            }

            string resolvedIp;
            int dnsMs;
            string dnsError;
            if (!QueryDnsARecord(dnsAddress, dnsPort, domain.Trim(), dnsTimeoutMs, out resolvedIp, out dnsMs, out dnsError))
            {
                row.StatusText = string.IsNullOrEmpty(dnsError) ? L.T("nt.status.dns_failed", "DNS Başarısız") : dnsError;
                return row;
            }

            if (IsBogonOrPrivateIpv4(resolvedIp) || IsKnownIspSinkholeIpv4(resolvedIp))
            {
                row.ResolvedIp = resolvedIp;
                row.DnsMs = dnsMs;
                row.Success = false;
                row.StatusText = L.T("nt.status.dns_poisoned", "DNS Zehirli / Geçersiz IP");
                return row;
            }

            row.Success = true;
            row.ResolvedIp = resolvedIp;
            row.DnsMs = dnsMs;

            int? avgPingMs;
            int? jitterMs;
            string pingStatus;
            string pingError;
            if (MeasureIcmpPingAndJitter(resolvedIp, 3, pingTimeoutMs, out avgPingMs, out jitterMs, out pingStatus, out pingError))
            {
                row.PingMs = avgPingMs;
                row.JitterMs = jitterMs;
                row.StatusText = L.T("nt.status.ok", "Başarılı");
            }
            else if (!string.IsNullOrEmpty(pingError))
            {
                row.StatusText = string.Format("DNS OK (Ping: {0})", pingError);
            }
            else
            {
                row.StatusText = pingStatus;
            }

            return row;
        }

        public static List<DnsBenchmarkRow> RunFullBenchmark(Action<string> logger = null)
        {
            SafeLog(logger, "[DNS Test] Hız ve CDN gecikme testi başlatılıyor...");

            int total = BenchmarkProviders.Length * BenchmarkDomains.Length;
            DnsBenchmarkRow[] results = new DnsBenchmarkRow[total];
            Task[] tasks = new Task[total];

            using (SemaphoreSlim concurrencyGate = new SemaphoreSlim(4, 4))
            {
                int idx = 0;
                for (int p = 0; p < BenchmarkProviders.Length; p++)
                {
                    DnsProviderEntry provider = BenchmarkProviders[p];
                    for (int d = 0; d < BenchmarkDomains.Length; d++)
                    {
                        string domain = BenchmarkDomains[d];
                        int slot = idx;
                        tasks[slot] = Task.Factory.StartNew(delegate
                        {
                            concurrencyGate.Wait();
                            try
                            {
                                results[slot] = MeasureHostViaDns(provider.Name, provider.Ip, domain, 1000, 800);
                            }
                            finally
                            {
                                concurrencyGate.Release();
                            }
                        });
                        idx++;
                    }
                }

                Task.WaitAll(tasks);
            }

            List<DnsBenchmarkRow> ordered = new List<DnsBenchmarkRow>(total);
            for (int i = 0; i < total; i++)
            {
                DnsBenchmarkRow r = results[i];
                if (r != null)
                {
                    ordered.Add(r);
                    SafeLog(logger, string.Format(
                        "[DNS Test] {0} ({1}) -> {2}: IP={3} | DNS={4} ms | Ping={5} ms | Jitter={6} ms | {7}",
                        r.ProviderName,
                        r.DnsIp,
                        r.Domain,
                        r.ResolvedIp,
                        r.DnsMs.HasValue ? r.DnsMs.Value.ToString() : "-",
                        r.PingMs.HasValue ? r.PingMs.Value.ToString() : "-",
                        r.JitterMs.HasValue ? r.JitterMs.Value.ToString() : "-",
                        r.StatusText));
                }
            }

            SafeLog(logger, "[DNS Test] Karşılaştırma tamamlandı.");
            return ordered;
        }

        public static List<RegionPingRow> RunRegionPingTest(string dnsEndpointSpec, Action<string> logger = null)
        {
            IPAddress dnsAddr;
            int dnsPort;
            if (!ParseDnsEndpoint(dnsEndpointSpec, out dnsAddr, out dnsPort))
            {
                dnsAddr = IPAddress.Parse("1.1.1.1");
                dnsPort = 53;
            }

            SafeLog(logger, string.Format("[Bölge Ping] Bölge gecikme ve jitter ölçümü başlatılıyor (DNS: {0}:{1})...", dnsAddr, dnsPort));

            int count = RegionTargets.Length;
            RegionPingRow[] rows = new RegionPingRow[count];
            Task[] tasks = new Task[count];

            for (int i = 0; i < count; i++)
            {
                int slot = i;
                RegionTargetEntry target = RegionTargets[i];
                tasks[slot] = Task.Factory.StartNew(delegate
                {
                    RegionPingRow row = new RegionPingRow();
                    row.RegionName = GetLocalizedRegionTargetName(target.RegionName);
                    row.TargetHost = target.TargetHost;
                    row.ResolvedIp = "-";
                    row.PingMs = null;
                    row.JitterMs = null;
                    row.Success = false;
                    row.StatusText = L.T("nt.status.error", "Hata");

                    try
                    {
                        string targetIp = null;
                        IPAddress directIp;
                        if (IPAddress.TryParse(target.TargetHost, out directIp) && directIp.AddressFamily == AddressFamily.InterNetwork)
                        {
                            targetIp = directIp.ToString();
                            row.ResolvedIp = targetIp;
                        }
                        else
                        {
                            string resolvedIp;
                            int dnsMs;
                            string dnsErr;
                            if (!QueryDnsARecord(dnsAddr, dnsPort, target.TargetHost, 1000, out resolvedIp, out dnsMs, out dnsErr))
                            {
                                row.StatusText = string.IsNullOrEmpty(dnsErr) ? L.T("nt.status.dns_failed", "DNS Başarısız") : dnsErr;
                                rows[slot] = row;
                                return;
                            }
                            targetIp = resolvedIp;
                            row.ResolvedIp = targetIp;
                        }

                        int? avgPingMs;
                        int? jitterMs;
                        string pingStatus;
                        string pingError;
                        if (MeasureIcmpPingAndJitter(targetIp, 3, 800, out avgPingMs, out jitterMs, out pingStatus, out pingError))
                        {
                            row.PingMs = avgPingMs;
                            row.JitterMs = jitterMs;
                            row.Success = true;
                            row.StatusText = L.T("nt.status.ok", "Başarılı");
                        }
                        else
                        {
                            row.Success = false;
                            row.StatusText = !string.IsNullOrEmpty(pingError)
                                ? string.Format("Ping: {0}", pingError)
                                : pingStatus;
                        }
                    }
                    catch (Exception ex)
                    {
                        row.Success = false;
                        row.StatusText = SanitizePathText(ex.Message);
                    }

                    rows[slot] = row;
                });
            }

            Task.WaitAll(tasks);

            List<RegionPingRow> ordered = new List<RegionPingRow>(count);
            for (int i = 0; i < count; i++)
            {
                RegionPingRow r = rows[i];
                if (r != null)
                {
                    ordered.Add(r);
                    SafeLog(logger, string.Format(
                        "[Bölge Ping] {0} ({1} -> {2}): Ping={3} ms | Jitter={4} ms | {5}",
                        r.RegionName,
                        r.TargetHost,
                        r.ResolvedIp,
                        r.PingMs.HasValue ? r.PingMs.Value.ToString() : "-",
                        r.JitterMs.HasValue ? r.JitterMs.Value.ToString() : "-",
                        r.StatusText));
                }
            }

            SafeLog(logger, "[Bölge Ping] Ölçüm tamamlandı.");
            return ordered;
        }

        public static AutoTuneResult RunAutoTune(Action<string> logger = null)
        {
            SafeLog(logger, "[Oto-Optimize] En hızlı ve kararlı DNS sunucusu test ediliyor (tr.rbxcdn.com)...");

            int count = AutoTuneProviders.Length;
            DnsBenchmarkRow[] rows = new DnsBenchmarkRow[count];
            Task[] tasks = new Task[count + 1];
            bool udp53HijackDetected = false;

            for (int i = 0; i < count; i++)
            {
                int slot = i;
                DnsProviderEntry provider = AutoTuneProviders[i];
                tasks[slot] = Task.Factory.StartNew(delegate
                {
                    rows[slot] = MeasureHostViaDns(provider.Name, provider.Ip, "tr.rbxcdn.com", 1000, 800);
                });
            }

            // Cross-compare UDP 53 vs non-standard Port 5353 on a blocked domain (discord.com) to reliably detect ISP UDP-53 hijacking
            tasks[count] = Task.Factory.StartNew(delegate
            {
                try
                {
                    string udp53Ip;
                    int udp53Ms;
                    string udp53Err;
                    bool udp53Ok = QueryDnsARecord(IPAddress.Parse("1.1.1.1"), 53, "discord.com", 900, out udp53Ip, out udp53Ms, out udp53Err);

                    string clean5353Ip = null;
                    string[] refServers = new string[] { "94.140.14.140:5353", "208.67.222.222:5353" };
                    for (int s = 0; s < refServers.Length; s++)
                    {
                        IPAddress refAddr;
                        int refPort;
                        if (ParseDnsEndpoint(refServers[s], out refAddr, out refPort))
                        {
                            string ip;
                            int ms;
                            string err;
                            if (QueryDnsARecord(refAddr, refPort, "discord.com", 900, out ip, out ms, out err) &&
                                !IsBogonOrPrivateIpv4(ip) &&
                                !IsKnownIspSinkholeIpv4(ip))
                            {
                                clean5353Ip = ip;
                                break;
                            }
                        }
                    }

                    if (clean5353Ip != null)
                    {
                        if (!udp53Ok ||
                            IsBogonOrPrivateIpv4(udp53Ip) ||
                            IsKnownIspSinkholeIpv4(udp53Ip) ||
                            !SameIpv4FirstOctet(udp53Ip, clean5353Ip))
                        {
                            udp53HijackDetected = true;
                        }
                    }
                    else if (udp53Ok && (IsBogonOrPrivateIpv4(udp53Ip) || IsKnownIspSinkholeIpv4(udp53Ip)))
                    {
                        udp53HijackDetected = true;
                    }
                }
                catch
                {
                }
            });

            Task.WaitAll(tasks);

            // Collect clean reference first-octets & ping baseline from non-standard Port 5353 resolvers to detect ISP UDP-53 hijacking
            HashSet<byte> trustedFirstOctets = new HashSet<byte>();
            int minPort5353Ping = int.MaxValue;
            bool hasWorkingPort5353 = false;
            for (int i = 0; i < count; i++)
            {
                DnsBenchmarkRow refRow = rows[i];
                if (refRow != null &&
                    refRow.Success &&
                    !string.IsNullOrEmpty(refRow.DnsIp) &&
                    refRow.DnsIp.EndsWith(":5353", StringComparison.Ordinal))
                {
                    hasWorkingPort5353 = true;
                    IPAddress refIp;
                    if (IPAddress.TryParse(refRow.ResolvedIp, out refIp) && refIp.AddressFamily == AddressFamily.InterNetwork)
                    {
                        trustedFirstOctets.Add(refIp.GetAddressBytes()[0]);
                    }
                    if (refRow.PingMs.HasValue && refRow.PingMs.Value < minPort5353Ping)
                    {
                        minPort5353Ping = refRow.PingMs.Value;
                    }
                }
            }

            if (udp53HijackDetected)
            {
                SafeLog(logger, "[Oto-Optimize] ISS UDP-53 DNS yönlendirme/zehirleme algılandı — Port 5353 sunuculara öncelik veriliyor.");
            }

            DnsBenchmarkRow best = null;
            int bestScore = int.MaxValue;

            for (int i = 0; i < count; i++)
            {
                DnsBenchmarkRow r = rows[i];
                if (r == null)
                {
                    continue;
                }

                SafeLog(logger, string.Format(
                    "[Oto-Optimize] {0} ({1}): DNS={2} ms | Ping={3} ms | Jitter={4} ms | {5}",
                    r.ProviderName,
                    r.DnsIp,
                    r.DnsMs.HasValue ? r.DnsMs.Value.ToString() : "-",
                    r.PingMs.HasValue ? r.PingMs.Value.ToString() : "-",
                    r.JitterMs.HasValue ? r.JitterMs.Value.ToString() : "-",
                    r.StatusText));

                if (r.Success && r.DnsMs.HasValue && r.PingMs.HasValue)
                {
                    bool isUdp53 = string.IsNullOrEmpty(r.DnsIp) || !r.DnsIp.EndsWith(":5353", StringComparison.Ordinal);
                    if (isUdp53 && hasWorkingPort5353 && IsSuspectedHijackedUdp53Row(r, udp53HijackDetected, trustedFirstOctets, minPort5353Ping))
                    {
                        continue;
                    }

                    int jitter = r.JitterMs.HasValue ? r.JitterMs.Value : 0;
                    int score = r.DnsMs.Value + r.PingMs.Value + jitter;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = r;
                    }
                }
            }

            // Fallback: if ICMP ping is blocked on the network, select lowest clean DNS latency (never pick a hijacked UDP-53 responder!)
            if (best == null)
            {
                int bestDns = int.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    DnsBenchmarkRow r = rows[i];
                    if (r == null || !r.Success || !r.DnsMs.HasValue)
                    {
                        continue;
                    }

                    bool isUdp53 = string.IsNullOrEmpty(r.DnsIp) || !r.DnsIp.EndsWith(":5353", StringComparison.Ordinal);
                    if (isUdp53 && hasWorkingPort5353 && IsSuspectedHijackedUdp53Row(r, udp53HijackDetected, trustedFirstOctets, minPort5353Ping))
                    {
                        continue;
                    }

                    if (r.DnsMs.Value < bestDns)
                    {
                        bestDns = r.DnsMs.Value;
                        best = r;
                    }
                }
            }

            // Ultimate fallback if all non-5353 were excluded and 5353 somehow lacked DnsMs
            if (best == null)
            {
                int bestDns = int.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    DnsBenchmarkRow r = rows[i];
                    if (r != null && r.Success && r.DnsMs.HasValue && r.DnsMs.Value < bestDns)
                    {
                        bestDns = r.DnsMs.Value;
                        best = r;
                    }
                }
            }

            AutoTuneResult result = new AutoTuneResult();
            if (best != null)
            {
                result.Success = true;
                result.BestDnsName = best.ProviderName;
                result.BestDnsEndpoint = best.DnsIp;
                result.BestPingMs = best.PingMs;
                result.BestJitterMs = best.JitterMs;

                if (best.PingMs.HasValue)
                {
                    result.Summary = L.FWithFallback(
                        "nt.autotune.best_ping_fmt",
                        "En iyi DNS: {0} ({1}) — Ping: {2} ms, Jitter: {3} ms, DNS: {4} ms",
                        best.ProviderName,
                        best.DnsIp,
                        best.PingMs.Value,
                        best.JitterMs.HasValue ? best.JitterMs.Value : 0,
                        best.DnsMs.HasValue ? best.DnsMs.Value : 0);
                }
                else
                {
                    result.Summary = L.FWithFallback(
                        "nt.autotune.best_dns_fmt",
                        "En iyi DNS: {0} ({1}) — DNS: {2} ms (ICMP ping yanıtı yok)",
                        best.ProviderName,
                        best.DnsIp,
                        best.DnsMs.HasValue ? best.DnsMs.Value : 0);
                }

                SafeLog(logger, "[Oto-Optimize] " + result.Summary);
            }
            else
            {
                result.Success = false;
                result.BestDnsName = null;
                result.BestDnsEndpoint = null;
                result.BestPingMs = null;
                result.BestJitterMs = null;
                result.Summary = L.T("nt.autotune.none", "Hiçbir DNS sunucusundan yanıt alınamadı. Ağ bağlantınızı kontrol edin.");
                SafeLog(logger, "[Oto-Optimize] " + result.Summary);
            }

            return result;
        }

        public static List<DiagnosticCheckRow> RunDiagnostics(Action<string> logger = null)
        {
            SafeLog(logger, "[Tanı] Bağlantı ve sistem tanısı başlatılıyor...");

            DiagnosticCheckRow[] checks = new DiagnosticCheckRow[4];
            Task tWinDivert = Task.Factory.StartNew(delegate { checks[0] = SafeRunDiagnosticCheck(CheckWinDivertReadiness, "WinDivert Sürücü ve Filtre"); });
            Task tConflicts = Task.Factory.StartNew(delegate { checks[1] = SafeRunDiagnosticCheck(CheckConflictingSoftware, "Çakışan Yazılım / Servis"); });
            Task tHttps = Task.Factory.StartNew(delegate { checks[2] = SafeRunDiagnosticCheck(CheckLiveHttpsTargets, "Canlı HTTPS / TLS Erişimi"); });
            Task tDoh = Task.Factory.StartNew(delegate { checks[3] = SafeRunDiagnosticCheck(CheckDoHReachability, "Şifreli DoH (1.1.1.1) Erişimi"); });

            Task.WaitAll(tWinDivert, tConflicts, tHttps, tDoh);

            List<DiagnosticCheckRow> ordered = new List<DiagnosticCheckRow>(4);
            for (int i = 0; i < checks.Length; i++)
            {
                DiagnosticCheckRow row = checks[i];
                if (row != null)
                {
                    ordered.Add(row);
                    SafeLog(logger, string.Format(
                        "[Tanı] {0}: {1} — {2}",
                        row.CheckName,
                        row.Passed ? "GEÇTİ" : "SORUN",
                        row.Details));
                }
            }

            SafeLog(logger, "[Tanı] Bağlantı tanısı tamamlandı.");
            return ordered;
        }

        private static DiagnosticCheckRow SafeRunDiagnosticCheck(Func<DiagnosticCheckRow> checkFunc, string fallbackName)
        {
            try
            {
                return checkFunc();
            }
            catch (Exception ex)
            {
                DiagnosticCheckRow row = new DiagnosticCheckRow();
                row.CheckName = fallbackName;
                row.Passed = false;
                row.Details = SanitizePathText(ex.Message);
                row.Recommendation = string.Empty;
                return row;
            }
        }

        private static bool SameIpv4FirstOctet(string ipA, string ipB)
        {
            IPAddress a;
            IPAddress b;
            if (!IPAddress.TryParse(ipA, out a) || !IPAddress.TryParse(ipB, out b) ||
                a.AddressFamily != AddressFamily.InterNetwork || b.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            return a.GetAddressBytes()[0] == b.GetAddressBytes()[0];
        }

        private static bool IsSuspectedHijackedUdp53Row(
            DnsBenchmarkRow row,
            bool udp53HijackDetected,
            HashSet<byte> trustedFirstOctets,
            int minPort5353Ping)
        {
            if (udp53HijackDetected)
            {
                return true;
            }
            if (row == null || trustedFirstOctets == null || trustedFirstOctets.Count == 0)
            {
                return false;
            }
            IPAddress candIp;
            if (!IPAddress.TryParse(row.ResolvedIp, out candIp) || candIp.AddressFamily != AddressFamily.InterNetwork)
            {
                return true;
            }
            byte firstOct = candIp.GetAddressBytes()[0];
            if (!trustedFirstOctets.Contains(firstOct))
            {
                // Suspiciously local ISP hijack responder (<5ms DNS or <=4ms ping while 5353 ping >=12ms)
                if ((row.DnsMs.HasValue && row.DnsMs.Value <= 4) ||
                    (row.PingMs.HasValue && row.PingMs.Value <= 4 && minPort5353Ping != int.MaxValue && minPort5353Ping >= 12))
                {
                    return true;
                }
            }
            return false;
        }

        public static UpdateCheckResult CheckGitHubUpdate()
        {
            UpdateCheckResult result = new UpdateCheckResult();
            result.CurrentVersion = CurrentVersion;
            result.LatestVersion = null;
            result.HasUpdate = false;
            result.ReleaseUrl = GitHubReleasesFallbackUrl;
            result.DownloadUrl = null;
            result.ErrorMessage = null;

            // Primary path: probe github.com/SandL0J/SandDPI/releases/latest redirect (zero GitHub API CGNAT rate-limit)
            string probedTag;
            bool probedNoRelease;
            if (TryProbeGitHubLatestReleaseTag(5000, out probedTag, out probedNoRelease))
            {
                if (probedNoRelease)
                {
                    result.ErrorMessage = L.T("nt.update.no_release", "Henüz yayınlanmış sürüm bulunamadı (Sürümünüz güncel).");
                    return result;
                }

                string latestFromWeb = NormalizeVersionString(probedTag);
                if (!string.IsNullOrEmpty(latestFromWeb))
                {
                    string safeTag = Uri.EscapeDataString(probedTag);
                    result.LatestVersion = latestFromWeb;
                    result.HasUpdate = CompareVersionStrings(latestFromWeb, CurrentVersion) > 0;
                    result.ReleaseUrl = "https://github.com/SandL0J/SandDPI/releases/tag/" + safeTag;
                    result.DownloadUrl = string.Format(
                        "https://github.com/SandL0J/SandDPI/releases/download/{0}/SandDPI-{0}-win64.zip",
                        safeTag);

                    if (!result.HasUpdate)
                    {
                        return result;
                    }

                    string sumsUrl = string.Format(
                        "https://github.com/SandL0J/SandDPI/releases/download/{0}/SHA256SUMS.txt",
                        safeTag);
                    result.ExpectedSha256 = FetchExpectedZipSha256(sumsUrl, result.DownloadUrl);
                    if (!string.IsNullOrEmpty(result.ExpectedSha256))
                    {
                        return result;
                    }
                    // If direct asset filename didn't match SHA256SUMS.txt (e.g. legacy naming), fall through to API JSON
                }
            }

            // Fallback path: GitHub REST API parsed via DataContractJsonSerializer (zero regex JSON parsing)
            int statusCode;
            string body;
            int elapsedMs;
            string httpErr;
            bool ok = TryHttpRequest(
                GitHubLatestReleaseApiUrl,
                "GET",
                "application/vnd.github+json",
                5000,
                true,
                out statusCode,
                out body,
                out elapsedMs,
                out httpErr);

            if (!ok || statusCode != 200 || string.IsNullOrEmpty(body))
            {
                // If web redirect already found a newer release tag, return that result gracefully even if API is rate-limited
                if (!string.IsNullOrEmpty(result.LatestVersion))
                {
                    ErrorLogger.Warn("AutoUpdater", "GitHub API yedeği erişilemedi (HTTP " + statusCode + "); web sürüm etiketi kullanıldı.");
                    return result;
                }

                if (statusCode == 404)
                {
                    result.ErrorMessage = L.T("nt.update.no_release", "Henüz yayınlanmış sürüm bulunamadı (Sürümünüz güncel).");
                }
                else if (statusCode == 403)
                {
                    result.ErrorMessage = L.T("nt.update.rate_limit", "GitHub API istek sınırına ulaşıldı. Daha sonra tekrar deneyin.");
                }
                else
                {
                    result.ErrorMessage = !string.IsNullOrEmpty(httpErr)
                        ? SanitizePathText(httpErr)
                        : L.T("nt.update.failed", "GitHub sürüm kontrolü başarısız.");
                }
                return result;
            }

            GitHubReleaseDto dto = null;
            try
            {
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(GitHubReleaseDto));
                byte[] utf8Bytes = Encoding.UTF8.GetBytes(body);
                using (MemoryStream ms = new MemoryStream(utf8Bytes))
                {
                    dto = serializer.ReadObject(ms) as GitHubReleaseDto;
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("AutoUpdater", "GitHub JSON yanıtı ayrıştırılamadı: " + ex.Message);
                dto = null;
            }

            if (dto == null || string.IsNullOrWhiteSpace(dto.TagName))
            {
                result.ErrorMessage = L.T("nt.update.tag_parse_err", "GitHub sürüm etiketi okunamadı.");
                return result;
            }

            string latestClean = NormalizeVersionString(dto.TagName);
            result.LatestVersion = latestClean;
            result.HasUpdate = CompareVersionStrings(latestClean, CurrentVersion) > 0;

            if (!string.IsNullOrWhiteSpace(dto.HtmlUrl))
            {
                Uri htmlUri;
                if (Uri.TryCreate(dto.HtmlUrl.Trim(), UriKind.Absolute, out htmlUri) &&
                    IsTrustedGitHubAssetUri(htmlUri, true) &&
                    htmlUri.AbsolutePath.StartsWith("/SandL0J/SandDPI/releases/", StringComparison.OrdinalIgnoreCase))
                {
                    result.ReleaseUrl = dto.HtmlUrl.Trim();
                }
            }

            string win64ZipUrl = null;
            string anyZipUrl = null;
            string anyAssetUrl = null;
            string shaSumsUrl = null;

            if (dto.Assets != null)
            {
                for (int i = 0; i < dto.Assets.Length; i++)
                {
                    GitHubAssetDto asset = dto.Assets[i];
                    if (asset == null || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
                    {
                        continue;
                    }

                    string url = asset.BrowserDownloadUrl.Trim();
                    Uri assetUri;
                    if (!Uri.TryCreate(url, UriKind.Absolute, out assetUri) || !IsTrustedGitHubAssetUri(assetUri, true))
                    {
                        continue;
                    }

                    string name = !string.IsNullOrWhiteSpace(asset.Name)
                        ? asset.Name.Trim()
                        : Path.GetFileName(assetUri.AbsolutePath ?? string.Empty);

                    if (string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        shaSumsUrl = url;
                    }
                    else if (name.EndsWith("win64.zip", StringComparison.OrdinalIgnoreCase))
                    {
                        win64ZipUrl = url;
                    }
                    else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && anyZipUrl == null)
                    {
                        anyZipUrl = url;
                    }
                    else if (anyAssetUrl == null)
                    {
                        anyAssetUrl = url;
                    }
                }
            }

            result.DownloadUrl = win64ZipUrl ?? anyZipUrl ?? anyAssetUrl ?? result.ReleaseUrl;

            if (result.HasUpdate &&
                !string.IsNullOrEmpty(shaSumsUrl) &&
                !string.IsNullOrEmpty(result.DownloadUrl) &&
                result.DownloadUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                result.ExpectedSha256 = FetchExpectedZipSha256(shaSumsUrl, result.DownloadUrl);
            }

            return result;
        }

        private static bool TryProbeGitHubLatestReleaseTag(int timeoutMs, out string tagName, out bool noRelease)
        {
            tagName = null;
            noRelease = false;
            EnsureTls12();

            string[] methods = new string[] { "HEAD", "GET" };
            for (int m = 0; m < methods.Length; m++)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(GitHubLatestReleaseWebUrl);
                    req.Method = methods[m];
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.AllowAutoRedirect = false;
                    req.KeepAlive = false;
                    req.Proxy = GetUnifiedWebProxy();
                    req.UserAgent = BrandName + "/" + CurrentVersion;
                    req.Accept = "text/html, */*";

                    HttpWebResponse resp = null;
                    try
                    {
                        resp = (HttpWebResponse)req.GetResponse();
                    }
                    catch (WebException wex)
                    {
                        HttpWebResponse errResp = wex.Response as HttpWebResponse;
                        if (errResp != null)
                        {
                            int errStatus = (int)errResp.StatusCode;
                            if (errStatus == 301 || errStatus == 302 || errStatus == 303 || errStatus == 307 || errStatus == 308)
                            {
                                resp = errResp;
                            }
                            else
                            {
                                errResp.Close();
                                if (errStatus == 405 && m == 0)
                                {
                                    continue;
                                }
                                return false;
                            }
                        }
                        else
                        {
                            return false;
                        }
                    }

                    using (resp)
                    {
                        int code = (int)resp.StatusCode;
                        if (code == 405 && m == 0)
                        {
                            continue;
                        }
                        if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                        {
                            string location = resp.Headers["Location"];
                            Uri nextUri;
                            if (string.IsNullOrWhiteSpace(location) ||
                                !Uri.TryCreate(new Uri(GitHubLatestReleaseWebUrl), location.Trim(), out nextUri) ||
                                !IsTrustedGitHubAssetUri(nextUri, true))
                            {
                                return false;
                            }

                            string path = Uri.UnescapeDataString(nextUri.AbsolutePath ?? string.Empty).TrimEnd('/');
                            const string tagMarker = "/SandL0J/SandDPI/releases/tag/";
                            int idx = path.IndexOf(tagMarker, StringComparison.OrdinalIgnoreCase);
                            if (idx >= 0)
                            {
                                string extracted = path.Substring(idx + tagMarker.Length).Trim();
                                if (!string.IsNullOrEmpty(extracted) && extracted.IndexOf('/') < 0)
                                {
                                    tagName = extracted;
                                    return true;
                                }
                            }

                            if (string.Equals(path, "/SandL0J/SandDPI/releases", StringComparison.OrdinalIgnoreCase))
                            {
                                noRelease = true;
                                return true;
                            }
                            return false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ErrorLogger.Warn("AutoUpdater", "GitHub releases/latest kontrolü başarısız (" + methods[m] + "): " + ex.Message);
                    if (m == 0)
                    {
                        continue;
                    }
                }
            }

            return false;
        }

        private static string FetchExpectedZipSha256(string checksumsUrl, string zipDownloadUrl)
        {
            if (string.IsNullOrWhiteSpace(checksumsUrl) || string.IsNullOrWhiteSpace(zipDownloadUrl))
            {
                return null;
            }

            Uri zipUri;
            if (!Uri.TryCreate(zipDownloadUrl.Trim(), UriKind.Absolute, out zipUri))
            {
                return null;
            }

            string targetZipFileName = Uri.UnescapeDataString(Path.GetFileName(zipUri.AbsolutePath) ?? string.Empty);
            if (string.IsNullOrEmpty(targetZipFileName))
            {
                return null;
            }

            string sumsBody;
            if (!TryFetchGitHubTrustedText(checksumsUrl.Trim(), 5000, out sumsBody) || string.IsNullOrEmpty(sumsBody))
            {
                return null;
            }

            string[] lines = sumsBody.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim().TrimStart('\uFEFF');
                if (line.Length < 66 || line[0] == '#')
                {
                    continue;
                }

                Match m = Regex.Match(line, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (!m.Success)
                {
                    continue;
                }

                string hashHex = m.Groups[1].Value.ToLowerInvariant();
                string fileName = Path.GetFileName(m.Groups[2].Value.Trim());
                if (string.Equals(fileName, targetZipFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return hashHex;
                }
            }

            return null;
        }

        private static bool IsTrustedGitHubAssetUri(Uri uri, bool isInitial)
        {
            if (uri == null ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                return false;
            }

            string host = uri.Host ?? string.Empty;
            if (string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                string rawPath = uri.AbsolutePath ?? string.Empty;
                string unescapedPath = Uri.UnescapeDataString(rawPath);
                return rawPath.StartsWith("/SandL0J/SandDPI/", StringComparison.OrdinalIgnoreCase) &&
                       unescapedPath.StartsWith("/SandL0J/SandDPI/", StringComparison.OrdinalIgnoreCase) &&
                       unescapedPath.IndexOf("..", StringComparison.Ordinal) < 0;
            }

            if (isInitial)
            {
                return false;
            }

            return string.Equals(host, "objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(host, "release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryFetchGitHubTrustedText(string url, int timeoutMs, out string body)
        {
            body = null;
            Uri currentUri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out currentUri) || !IsTrustedGitHubAssetUri(currentUri, true))
            {
                return false;
            }

            EnsureTls12();
            const int maxRedirects = 8;
            const int maxBytes = 256 * 1024;

            try
            {
                for (int hop = 0; hop <= maxRedirects; hop++)
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(currentUri);
                    req.Method = "GET";
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.AllowAutoRedirect = false;
                    req.KeepAlive = false;
                    req.Proxy = GetUnifiedWebProxy();
                    req.UserAgent = BrandName + "/" + CurrentVersion;
                    req.Accept = "text/plain, */*";

                    HttpWebResponse resp = null;
                    try
                    {
                        resp = (HttpWebResponse)req.GetResponse();
                    }
                    catch (WebException wex)
                    {
                        HttpWebResponse errResp = wex.Response as HttpWebResponse;
                        if (errResp != null)
                        {
                            int errStatus = (int)errResp.StatusCode;
                            if (errStatus == 301 || errStatus == 302 || errStatus == 303 || errStatus == 307 || errStatus == 308)
                            {
                                resp = errResp;
                            }
                            else
                            {
                                errResp.Close();
                                return false;
                            }
                        }
                        else
                        {
                            return false;
                        }
                    }

                    using (resp)
                    {
                        int statusInt = (int)resp.StatusCode;
                        if (statusInt == 301 || statusInt == 302 || statusInt == 303 || statusInt == 307 || statusInt == 308)
                        {
                            string location = resp.Headers["Location"];
                            Uri nextUri;
                            if (string.IsNullOrWhiteSpace(location) ||
                                !Uri.TryCreate(currentUri, location.Trim(), out nextUri) ||
                                !IsTrustedGitHubAssetUri(nextUri, false))
                            {
                                return false;
                            }
                            currentUri = nextUri;
                            continue;
                        }

                        if (resp.StatusCode != HttpStatusCode.OK)
                        {
                            return false;
                        }

                        using (Stream stream = resp.GetResponseStream())
                        {
                            if (stream == null)
                            {
                                return false;
                            }

                            using (MemoryStream ms = new MemoryStream())
                            {
                                byte[] buf = new byte[4096];
                                int n;
                                while ((n = stream.Read(buf, 0, buf.Length)) > 0)
                                {
                                    int remaining = maxBytes - (int)ms.Length;
                                    if (remaining <= 0)
                                    {
                                        break;
                                    }
                                    int toWrite = n <= remaining ? n : remaining;
                                    ms.Write(buf, 0, toWrite);
                                    if (toWrite < n)
                                    {
                                        break;
                                    }
                                }
                                ms.Position = 0;
                                using (StreamReader reader = new StreamReader(ms, Encoding.UTF8, true))
                                {
                                    body = reader.ReadToEnd();
                                }
                            }
                        }

                        return !string.IsNullOrEmpty(body);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("AutoUpdater", "GitHub doğrulama metni alınamadı: " + ex.Message);
            }

            return false;
        }

        public static StrategyFinderResult RunStrategyFinder(string dnsEndpointSpec, string blacklistPath, Action<string> logger = null)
        {
            return RunProgressiveStrategyFinder(dnsEndpointSpec, blacklistPath, true, null, null, logger);
        }

        private sealed class Phase1DnsCandidate
        {
            public string Label;
            public string DnsEndpoint;
            public bool UseDoh;
            public string DohUrl;
            public bool Passed;
            public bool SuspectedHijack;
            public string ResolvedIp;
            public int LatencyMs;
        }

        private static string FormatDohLabel(string dohUrl)
        {
            if (string.IsNullOrEmpty(dohUrl))
            {
                return "DoH HTTPS";
            }
            if (dohUrl.IndexOf("adguard", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "DoH HTTPS (AdGuard)";
            }
            if (dohUrl.IndexOf("dns.google", StringComparison.OrdinalIgnoreCase) >= 0 ||
                dohUrl.IndexOf("8.8.8.8", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "DoH HTTPS (Google)";
            }
            return "DoH HTTPS (1.1.1.1)";
        }

        private static void StopLegacyGoodbyeDpiOnce(Action<string> logger)
        {
            try
            {
                using (ServiceController sc = new ServiceController("GoodbyeDPI"))
                {
                    ServiceControllerStatus st = sc.Status;
                    if (st == ServiceControllerStatus.Running ||
                        st == ServiceControllerStatus.StartPending ||
                        st == ServiceControllerStatus.Paused)
                    {
                        SafeLog(logger, "[Sihirbaz] Eski GoodbyeDPI servisi durduruluyor...");
                        if (sc.CanStop)
                        {
                            sc.Stop();
                            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(2000));
                        }
                    }
                }
            }
            catch
            {
                // Service not installed or already stopped
            }

            try
            {
                Process[] procs = Process.GetProcessesByName("goodbyedpi");
                if (procs != null)
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        Process p = procs[i];
                        if (p == null)
                        {
                            continue;
                        }
                        try
                        {
                            if (!p.HasExited)
                            {
                                SafeLog(logger, "[Sihirbaz] Çakışan goodbyedpi.exe kapatılıyor...");
                                p.Kill();
                                p.WaitForExit(1500);
                            }
                        }
                        catch (Exception ex)
                        {
                            ErrorLogger.Warn("StrategyFinder", "goodbyedpi.exe kapatılamadı: " + ex.Message);
                        }
                        finally
                        {
                            try { p.Dispose(); } catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("StrategyFinder", "GoodbyeDPI süreç kontrolü hatası: " + ex.Message);
            }
        }

        private static void RunPhase1DnsRace(
            string userDnsSpec,
            Func<bool> shouldCancel,
            Action<string> logger,
            out string primaryDnsEndpoint,
            out bool primaryUseDoh,
            out string primaryDohUrl,
            out string bestDohDnsIp,
            out string bestDohUrl,
            out string altDohDnsIp,
            out string altDohUrl)
        {
            primaryDnsEndpoint = userDnsSpec;
            primaryUseDoh = false;
            primaryDohUrl = null;
            bestDohDnsIp = "94.140.14.140";
            bestDohUrl = "https://dns.adguard-dns.com/dns-query";
            altDohDnsIp = "8.8.8.8";
            altDohUrl = "https://dns.google/dns-query";

            List<Phase1DnsCandidate> candidates = new List<Phase1DnsCandidate>(7);
            candidates.Add(new Phase1DnsCandidate { Label = "UDP-53 (1.1.1.1)", DnsEndpoint = "1.1.1.1", UseDoh = false });
            if (!string.IsNullOrEmpty(userDnsSpec) &&
                !string.Equals(userDnsSpec, "1.1.1.1", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(userDnsSpec, "94.140.14.140:5353", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(userDnsSpec, "208.67.222.222:5353", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(new Phase1DnsCandidate { Label = "Kullanıcı DNS (" + userDnsSpec + ")", DnsEndpoint = userDnsSpec, UseDoh = false });
            }
            candidates.Add(new Phase1DnsCandidate { Label = "AdGuard 5353", DnsEndpoint = "94.140.14.140:5353", UseDoh = false });
            candidates.Add(new Phase1DnsCandidate { Label = "OpenDNS 5353", DnsEndpoint = "208.67.222.222:5353", UseDoh = false });
            candidates.Add(new Phase1DnsCandidate { Label = "DoH AdGuard", DnsEndpoint = "94.140.14.140", UseDoh = true, DohUrl = "https://dns.adguard-dns.com/dns-query" });
            candidates.Add(new Phase1DnsCandidate { Label = "DoH Cloudflare", DnsEndpoint = "1.1.1.1", UseDoh = true, DohUrl = "https://1.1.1.1/dns-query" });
            candidates.Add(new Phase1DnsCandidate { Label = "DoH Google", DnsEndpoint = "8.8.8.8", UseDoh = true, DohUrl = "https://dns.google/dns-query" });

            const int raceTimeoutMs = 1200;
            Task[] tasks = new Task[candidates.Count];
            for (int i = 0; i < candidates.Count; i++)
            {
                Phase1DnsCandidate cand = candidates[i];
                tasks[i] = Task.Factory.StartNew(delegate
                {
                    if (IsCancelled(shouldCancel))
                    {
                        return;
                    }

                    string ip;
                    int ms;
                    string err;
                    bool ok;
                    if (cand.UseDoh)
                    {
                        ok = QueryDohARecord(cand.DohUrl, "discord.com", raceTimeoutMs, shouldCancel, out ip, out ms, out err);
                    }
                    else
                    {
                        IPAddress addr;
                        int port;
                        if (ParseDnsEndpoint(cand.DnsEndpoint, out addr, out port))
                        {
                            ok = QueryDnsARecord(addr, port, "discord.com", raceTimeoutMs, out ip, out ms, out err);
                        }
                        else
                        {
                            ok = false;
                            ip = null;
                            ms = 0;
                        }
                    }

                    if (ok && !string.IsNullOrEmpty(ip) && !IsBogonOrPrivateIpv4(ip) && !IsKnownIspSinkholeIpv4(ip))
                    {
                        cand.Passed = true;
                        cand.ResolvedIp = ip;
                        cand.LatencyMs = ms;
                    }
                    else if (ok && !string.IsNullOrEmpty(ip))
                    {
                        cand.Passed = false;
                        cand.SuspectedHijack = true;
                        cand.ResolvedIp = ip;
                        cand.LatencyMs = ms;
                    }
                });
            }

            Task.WaitAll(tasks);

            // Gather trusted first octets from DoH and non-standard Port 5353 resolvers
            HashSet<byte> trustedFirstOctets = new HashSet<byte>();
            List<Phase1DnsCandidate> cleanDohs = new List<Phase1DnsCandidate>(3);
            List<Phase1DnsCandidate> clean5353s = new List<Phase1DnsCandidate>(2);
            List<Phase1DnsCandidate> udp53s = new List<Phase1DnsCandidate>(2);

            for (int i = 0; i < candidates.Count; i++)
            {
                Phase1DnsCandidate c = candidates[i];
                bool is5353 = !c.UseDoh && !string.IsNullOrEmpty(c.DnsEndpoint) && c.DnsEndpoint.EndsWith(":5353", StringComparison.Ordinal);
                if (c.UseDoh)
                {
                    if (c.Passed)
                    {
                        cleanDohs.Add(c);
                        IPAddress parsed;
                        if (IPAddress.TryParse(c.ResolvedIp, out parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                        {
                            trustedFirstOctets.Add(parsed.GetAddressBytes()[0]);
                        }
                    }
                }
                else if (is5353)
                {
                    if (c.Passed)
                    {
                        clean5353s.Add(c);
                        IPAddress parsed;
                        if (IPAddress.TryParse(c.ResolvedIp, out parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                        {
                            trustedFirstOctets.Add(parsed.GetAddressBytes()[0]);
                        }
                    }
                }
                else
                {
                    udp53s.Add(c);
                }
            }

            // Cross-compare UDP-53 results against DoH / 5353 to detect ISP transparent DNS hijacking
            Phase1DnsCandidate bestCleanUdp53 = null;
            bool detectedHijack = false;
            for (int i = 0; i < udp53s.Count; i++)
            {
                Phase1DnsCandidate u = udp53s[i];
                if (u.SuspectedHijack)
                {
                    detectedHijack = true;
                    continue;
                }
                if (!u.Passed)
                {
                    continue;
                }

                if (trustedFirstOctets.Count > 0)
                {
                    IPAddress parsed;
                    if (!IPAddress.TryParse(u.ResolvedIp, out parsed) ||
                        parsed.AddressFamily != AddressFamily.InterNetwork ||
                        !trustedFirstOctets.Contains(parsed.GetAddressBytes()[0]))
                    {
                        u.SuspectedHijack = true;
                        detectedHijack = true;
                        continue;
                    }
                }

                if (bestCleanUdp53 == null || u.LatencyMs < bestCleanUdp53.LatencyMs)
                {
                    bestCleanUdp53 = u;
                }
            }

            clean5353s.Sort(delegate(Phase1DnsCandidate a, Phase1DnsCandidate b) { return a.LatencyMs.CompareTo(b.LatencyMs); });
            cleanDohs.Sort(delegate(Phase1DnsCandidate a, Phase1DnsCandidate b) { return a.LatencyMs.CompareTo(b.LatencyMs); });

            if (cleanDohs.Count > 0)
            {
                bestDohDnsIp = cleanDohs[0].DnsEndpoint;
                bestDohUrl = cleanDohs[0].DohUrl;
                if (cleanDohs.Count > 1)
                {
                    altDohDnsIp = cleanDohs[1].DnsEndpoint;
                    altDohUrl = cleanDohs[1].DohUrl;
                }
            }

            if (bestCleanUdp53 != null && !detectedHijack)
            {
                primaryDnsEndpoint = bestCleanUdp53.DnsEndpoint;
                primaryUseDoh = false;
                primaryDohUrl = null;
                SafeLog(logger, string.Format("[Sihirbaz Faz 1] Temiz UDP-53 DNS doğrulandı: {0} ({1} ms).", primaryDnsEndpoint, bestCleanUdp53.LatencyMs));
            }
            else if (clean5353s.Count > 0)
            {
                primaryDnsEndpoint = clean5353s[0].DnsEndpoint;
                primaryUseDoh = false;
                primaryDohUrl = null;
                SafeLog(logger, string.Format(
                    "[Sihirbaz Faz 1] {0} -> Temiz Port 5353 DNS seçildi: {1} ({2} ms).",
                    detectedHijack ? "ISS UDP-53 hijacking algılandı" : "UDP-53 yanıt vermedi",
                    primaryDnsEndpoint,
                    clean5353s[0].LatencyMs));
            }
            else if (cleanDohs.Count > 0)
            {
                primaryDnsEndpoint = cleanDohs[0].DnsEndpoint;
                primaryUseDoh = true;
                primaryDohUrl = cleanDohs[0].DohUrl;
                SafeLog(logger, string.Format(
                    "[Sihirbaz Faz 1] UDP DNS engelli -> Doğrulanmış şifreli DoH seçildi: {0} ({1} ms).",
                    FormatDohLabel(primaryDohUrl),
                    cleanDohs[0].LatencyMs));
            }
            else
            {
                primaryDnsEndpoint = "94.140.14.140:5353";
                primaryUseDoh = false;
                primaryDohUrl = null;
                SafeLog(logger, "[Sihirbaz Faz 1] DNS yarışında net yanıt alınamadı; varsayılan 94.140.14.140:5353 ile devam ediliyor.");
            }
        }

        private static void WaitCancelAware(int milliseconds, Func<bool> shouldCancel)
        {
            if (milliseconds <= 0)
            {
                return;
            }
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < milliseconds)
            {
                if (IsCancelled(shouldCancel))
                {
                    return;
                }
                int rem = milliseconds - (int)sw.ElapsedMilliseconds;
                Thread.Sleep(rem > 40 ? 40 : (rem > 0 ? rem : 1));
            }
        }

        public static StrategyFinderResult RunProgressiveStrategyFinder(
            string dnsEndpointSpec,
            string blacklistPath,
            bool stopOnFirstPass,
            Func<bool> shouldCancel,
            Action<StrategyTestRow, int, int> onTierCompleted,
            Action<string> logger = null)
        {
            IPAddress userDnsAddr;
            int userDnsPort;
            string userDnsSpec;
            if (ParseDnsEndpoint(dnsEndpointSpec, out userDnsAddr, out userDnsPort))
            {
                userDnsSpec = userDnsPort == 53
                    ? userDnsAddr.ToString()
                    : string.Format("{0}:{1}", userDnsAddr, userDnsPort);
            }
            else
            {
                userDnsSpec = "1.1.1.1";
            }

            StrategyFinderResult finalResult = new StrategyFinderResult();
            finalResult.Success = false;
            finalResult.Cancelled = false;
            finalResult.StoppedEarlyOnLightest = false;
            finalResult.IsOffline = false;
            finalResult.IsCaptivePortal = false;
            finalResult.AlreadyUnblocked = false;
            finalResult.IsPartialSuccess = false;
            finalResult.RecommendedTierNumber = 2;
            finalResult.RecommendedMode = DpiMode.ZeroStutterAutoTtl;
            finalResult.RecommendedProfileName = L.T("nt.tier3.name", "Kademe 2: Akıllı Dengeli (Önerilen)");
            finalResult.RecommendedSpeedImpact = L.T("nt.tier3.impact", "Sıfır Takılma (Dengeli)");
            finalResult.RecommendedDnsEndpoint = userDnsSpec;
            finalResult.RecommendedUseDohProxy = false;
            finalResult.RecommendedDohEndpointUrl = null;
            finalResult.RecommendedBlockQuicInitial = true;
            finalResult.Rows = new List<StrategyTestRow>(5);

            // =========================================================================
            // PHASE 0 (<=1s): Internet / Captive Portal + Already-Unblocked check
            // =========================================================================
            SafeLog(logger, "[Sihirbaz Faz 0] İnternet bağlantısı, captive portal ve doğrudan erişim kontrol ediliyor...");
            if (IsCancelled(shouldCancel))
            {
                finalResult.Cancelled = true;
                finalResult.Details = "Tarama kullanıcı tarafından durduruldu.";
                return finalResult;
            }

            bool isOnline;
            bool isCaptivePortal;
            string basicNetDetail;
            ProbeBasicInternetAndCaptivePortal(900, shouldCancel, out isOnline, out isCaptivePortal, out basicNetDetail);

            if (IsCancelled(shouldCancel))
            {
                finalResult.Cancelled = true;
                finalResult.Details = "Tarama kullanıcı tarafından durduruldu.";
                return finalResult;
            }

            if (isCaptivePortal)
            {
                finalResult.IsCaptivePortal = true;
                finalResult.Success = false;
                finalResult.Details = L.T("nt.wizard.captive_portal", "Wi-Fi giriş ekranı (Captive Portal) algılandı. Önce tarayıcıdan ağa giriş yapın, ardından tekrar deneyin.");
                SafeLog(logger, "[Sihirbaz Faz 0] " + finalResult.Details);
                return finalResult;
            }

            if (!isOnline)
            {
                finalResult.IsOffline = true;
                finalResult.Success = false;
                finalResult.Details = L.T("nt.wizard.offline", "İnternet bağlantısı algılanamadı (çevrimdışı). Ağ bağlantınızı kontrol edin.");
                SafeLog(logger, "[Sihirbaz Faz 0] " + finalResult.Details);
                return finalResult;
            }

            // Test Roblox + Discord WITHOUT DPI (1200ms cap)
            int directPassed;
            int directTotal;
            int directAvgMs;
            string directSummary;
            ProbeLiveHttpsTargets(
                1200,
                true,
                new string[] { "www.roblox.com", "discord.com" },
                shouldCancel,
                out directPassed,
                out directTotal,
                out directAvgMs,
                out directSummary);

            if (IsCancelled(shouldCancel))
            {
                finalResult.Cancelled = true;
                finalResult.Details = "Tarama kullanıcı tarafından durduruldu.";
                return finalResult;
            }

            if (directTotal == 2 && directPassed == 2)
            {
                StrategyTestRow directRow = new StrategyTestRow();
                directRow.TierNumber = 0;
                directRow.Mode = DpiMode.PureFragmentation;
                directRow.ProfileName = L.T("nt.wizard.direct_ok_name", "Doğrudan Erişim (DPI Gerekmiyor)");
                directRow.SpeedImpact = "%0 Hız Etkisi";
                directRow.DnsEndpoint = userDnsSpec;
                directRow.DnsSummary = userDnsSpec;
                directRow.UseDohProxy = false;
                directRow.BlockQuicInitial = true;
                directRow.PassedCount = directPassed;
                directRow.TotalCount = directTotal;
                directRow.AvgHandshakeMs = directAvgMs;
                directRow.Success = true;
                directRow.SelectedAsWinner = true;
                directRow.Summary = string.Format("{0}/{1} hedef ({2} ms) — {3}", directPassed, directTotal, directAvgMs, directSummary);

                finalResult.Rows.Add(directRow);
                finalResult.AlreadyUnblocked = true;
                finalResult.Success = true;
                finalResult.StoppedEarlyOnLightest = true;
                finalResult.RecommendedTierNumber = 1;
                finalResult.RecommendedMode = DpiMode.PureFragmentation;
                finalResult.RecommendedProfileName = directRow.ProfileName;
                finalResult.RecommendedSpeedImpact = directRow.SpeedImpact;
                finalResult.RecommendedDnsEndpoint = userDnsSpec;
                finalResult.Details = L.FWithFallback(
                    "nt.wizard.already_unblocked_fmt",
                    "Roblox ve Discord zaten engelsiz erişilebilir durumda ({0} ms). DPI bypass gerekmiyor.",
                    directAvgMs);
                SafeTierCallback(onTierCompleted, directRow, 1, 1);
                SafeLog(logger, "[Sihirbaz Faz 0] " + finalResult.Details);
                return finalResult;
            }

            // =========================================================================
            // PHASE 1 (<=1.5s): Stop legacy GoodbyeDPI ONCE + Parallel DNS/DoH Race
            // =========================================================================
            StopLegacyGoodbyeDpiOnce(logger);
            if (IsCancelled(shouldCancel))
            {
                finalResult.Cancelled = true;
                finalResult.Details = "Tarama kullanıcı tarafından durduruldu.";
                return finalResult;
            }

            string phase1Dns;
            bool phase1UseDoh;
            string phase1DohUrl;
            string bestDohIp;
            string bestDohUrl;
            string altDohIp;
            string altDohUrl;
            RunPhase1DnsRace(
                userDnsSpec,
                shouldCancel,
                logger,
                out phase1Dns,
                out phase1UseDoh,
                out phase1DohUrl,
                out bestDohIp,
                out bestDohUrl,
                out altDohIp,
                out altDohUrl);

            if (IsCancelled(shouldCancel))
            {
                finalResult.Cancelled = true;
                finalResult.Details = "Tarama kullanıcı tarafından durduruldu.";
                return finalResult;
            }

            // =========================================================================
            // PHASE 2 (2-9s): 4 non-redundant tiers (never overwrites user Scope)
            // =========================================================================
            ProgressiveTierEntry tier4 = !phase1UseDoh
                ? new ProgressiveTierEntry(
                    4,
                    DpiMode.SuperonlineBadSeq,
                    L.T("nt.tier6.name", "Kademe 4: Maksimum Kalkan (Tam Güç + Şifreli DoH)"),
                    L.T("nt.tier6.impact", "Maksimum Kalkan (DoH)"),
                    bestDohIp,
                    true,
                    bestDohUrl,
                    true)
                : new ProgressiveTierEntry(
                    4,
                    DpiMode.ClassicFixedTtl5,
                    L.T("nt.tier4.doh_classic_name", "Kademe 4: Klasik Sabit TTL 5 + Yedek DoH"),
                    L.T("nt.tier4.doh_classic_impact", "Klasik TTL 5 (DoH)"),
                    altDohIp,
                    true,
                    altDohUrl,
                    true);

            ProgressiveTierEntry[] tiers = new ProgressiveTierEntry[]
            {
                new ProgressiveTierEntry(
                    1,
                    DpiMode.PureFragmentation,
                    L.T("nt.tier2.name", "Kademe 1: Hafif & Hızlı (%0 Kayıp)"),
                    L.T("nt.tier2.impact", "%0 Hız Etkisi (En Hafif)"),
                    phase1Dns,
                    phase1UseDoh,
                    phase1DohUrl,
                    true),
                new ProgressiveTierEntry(
                    2,
                    DpiMode.ZeroStutterAutoTtl,
                    L.T("nt.tier3.name", "Kademe 2: Akıllı Dengeli (Önerilen)"),
                    L.T("nt.tier3.impact", "Sıfır Takılma (Dengeli)"),
                    phase1Dns,
                    phase1UseDoh,
                    phase1DohUrl,
                    true),
                new ProgressiveTierEntry(
                    3,
                    DpiMode.SuperonlineBadSeq,
                    L.T("nt.tier5.name", "Kademe 3: Tam Güç (Katı ISS)"),
                    L.T("nt.tier5.impact", "Tam Güç (Katı ISS)"),
                    phase1Dns,
                    phase1UseDoh,
                    phase1DohUrl,
                    true),
                tier4
            };

            SafeLog(logger, string.Format(
                "[Sihirbaz Faz 2] 4 kademeli hızlı tarama başlatılıyor (DNS: {0}, Erken Durdurma: {1})...",
                phase1UseDoh ? FormatDohLabel(phase1DohUrl) : phase1Dns,
                stopOnFirstPass ? "Açık" : "Kapalı"));

            StrategyTestRow bestRow = null;
            string excludePath = ResolveFilePathInAppOrCwd(Path.Combine("lists", "exclude_whitelist.txt"));
            bool probeListIsTemp;
            string tempProbeListPath = EnsureCompleteProbeBlacklistPath(blacklistPath, out probeListIsTemp);

            try
            {
                for (int i = 0; i < tiers.Length; i++)
                {
                    if (IsCancelled(shouldCancel))
                    {
                        finalResult.Cancelled = true;
                        SafeLog(logger, "[Sihirbaz] Tarama kullanıcı tarafından iptal edildi.");
                        break;
                    }

                    FlushDnsCacheFast();

                    ProgressiveTierEntry tier = tiers[i];
                    StrategyTestRow row = new StrategyTestRow();
                    row.TierNumber = tier.TierNumber;
                    row.Mode = tier.Mode;
                    row.ProfileName = tier.ProfileName;
                    row.SpeedImpact = tier.SpeedImpact;
                    row.DnsEndpoint = tier.DnsEndpoint;
                    row.UseDohProxy = tier.UseDohProxy;
                    row.DohEndpointUrl = tier.DohEndpointUrl;
                    row.BlockQuicInitial = tier.BlockQuicInitial;
                    row.DnsSummary = tier.UseDohProxy ? FormatDohLabel(tier.DohEndpointUrl) : tier.DnsEndpoint;
                    row.PassedCount = 0;
                    row.TotalCount = 4;
                    row.AvgHandshakeMs = 0;
                    row.Success = false;
                    row.SelectedAsWinner = false;
                    row.Summary = L.T("nt.wizard.not_tested", "Test edilemedi");

                    SafeLog(logger, string.Format(
                        "[Sihirbaz] Test ediliyor ({0}/{1}): {2} [{3} | DNS: {4}]...",
                        i + 1,
                        tiers.Length,
                        tier.ProfileName,
                        tier.SpeedImpact,
                        row.DnsSummary));

                    DpiEngine tempEngine = new DpiEngine();
                    tempEngine.SuppressVerbosePacketLogs = true;
                    bool started = false;
                    try
                    {
                        IPAddress tierDnsAddr;
                        int tierDnsPort;
                        if (!ParseDnsEndpoint(tier.DnsEndpoint, out tierDnsAddr, out tierDnsPort))
                        {
                            tierDnsAddr = IPAddress.Parse("1.1.1.1");
                            tierDnsPort = 53;
                        }

                        DpiEngineConfig cfg = new DpiEngineConfig();
                        cfg.Mode = tier.Mode;
                        cfg.DnsIpv4 = tierDnsAddr.ToString();
                        cfg.DnsPort = (ushort)tierDnsPort;
                        cfg.BlacklistFilePath = !string.IsNullOrEmpty(tempProbeListPath) ? tempProbeListPath : blacklistPath;
                        cfg.PrewarmDnsOnStart = false;
                        cfg.BlockIpv6Dns = true;
                        cfg.EnableDiscordRtcFix = true;
                        cfg.SplitAtMidSni = true;
                        cfg.RandomizeSniSplit = true;
                        cfg.EnableDohFailover = true;
                        cfg.BlockQuicInitial = tier.BlockQuicInitial;
                        cfg.UseDohProxy = tier.UseDohProxy;
                        cfg.DohEndpointUrl = tier.DohEndpointUrl;
                        cfg.DynamicFakeTls = true;
                        cfg.EnableWhitelist = true;
                        cfg.ExcludeListFilePath = excludePath;
                        cfg.EnableDiscordMultiDesync = true;

                        string startErr;
                        started = tempEngine.Start(cfg, out startErr);
                        if (!started)
                        {
                            row.Summary = SanitizePathText(string.IsNullOrEmpty(startErr) ? "DPI motoru başlatılamadı." : startErr);
                            SafeLog(logger, string.Format("[Sihirbaz] {0} -> Başlatılamadı: {1}", tier.ProfileName, row.Summary));
                        }
                        else
                        {
                            FlushDnsCacheFast();
                            WaitCancelAware(120, shouldCancel);

                            if (!IsCancelled(shouldCancel))
                            {
                                // Single hard 2500ms Stopwatch deadline per tier with <200ms cancel responsiveness
                                const int tierHardDeadlineMs = 2500;
                                int passedCount;
                                int totalCount;
                                int avgMs;
                                string probeDetails;
                                ProbeLiveHttpsTargets(tierHardDeadlineMs, true, null, shouldCancel, out passedCount, out totalCount, out avgMs, out probeDetails);

                                row.PassedCount = passedCount;
                                row.TotalCount = totalCount;
                                row.AvgHandshakeMs = avgMs;
                                row.Success = totalCount > 0 && passedCount == totalCount;
                                row.Summary = L.FWithFallback("nt.wizard.row_summary_fmt", "{0}/{1} hedef ({2} ms) — {3}", passedCount, totalCount, avgMs, probeDetails);

                                SafeLog(logger, string.Format("[Sihirbaz] {0} -> {1}", tier.ProfileName, row.Summary));
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ErrorLogger.Warn("StrategyFinder", "Kademe testi hatası (" + tier.ProfileName + "): " + ex.Message);
                        row.Summary = SanitizePathText(ex.Message);
                        SafeLog(logger, string.Format("[Sihirbaz] {0} -> Hata: {1}", tier.ProfileName, row.Summary));
                    }
                    finally
                    {
                        if (started)
                        {
                            try { tempEngine.Stop(); } catch (Exception ex) { ErrorLogger.Warn("StrategyFinder", "Geçici motor durdurma hatası: " + ex.Message); }
                        }
                        try { tempEngine.Dispose(); } catch { }
                        if (started && !IsCancelled(shouldCancel))
                        {
                            WaitCancelAware(80, shouldCancel);
                        }
                    }

                    if (IsCancelled(shouldCancel))
                    {
                        finalResult.Cancelled = true;
                        break;
                    }

                    if (row.PassedCount > 0 && IsBetterStrategyCandidate(row, bestRow))
                    {
                        bestRow = row;
                    }

                    bool stopEarly = false;
                    if (row.Success && stopOnFirstPass)
                    {
                        row.SelectedAsWinner = true;
                        bestRow = row;
                        finalResult.StoppedEarlyOnLightest = true;
                        stopEarly = true;
                    }

                    finalResult.Rows.Add(row);
                    SafeTierCallback(onTierCompleted, row, i + 1, tiers.Length);

                    if (stopEarly)
                    {
                        SafeLog(logger, string.Format("[Sihirbaz] En hafif tam çalışan kademe bulundu: {0}. Tarama erken tamamlandı.", row.ProfileName));
                        break;
                    }
                }
            }
            finally
            {
                if (probeListIsTemp && !string.IsNullOrEmpty(tempProbeListPath))
                {
                    try
                    {
                        string tempDir = Path.GetDirectoryName(tempProbeListPath);
                        if (File.Exists(tempProbeListPath))
                        {
                            File.Delete(tempProbeListPath);
                        }
                        if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir))
                        {
                            string dirName = Path.GetFileName(tempDir);
                            string parentDir = Path.GetDirectoryName(tempDir);
                            string parentName = !string.IsNullOrEmpty(parentDir) ? Path.GetFileName(parentDir) : string.Empty;
                            bool isProbeGuidDir =
                                string.Equals(parentName, "probe", StringComparison.OrdinalIgnoreCase) ||
                                (!string.IsNullOrEmpty(dirName) && dirName.StartsWith("probe_", StringComparison.OrdinalIgnoreCase));
                            if (isProbeGuidDir)
                            {
                                Directory.Delete(tempDir, true);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ErrorLogger.Warn("StrategyFinder", "Geçici probe klasörü temizlenemedi: " + ex.Message);
                    }
                }
            }

            if (finalResult.Cancelled)
            {
                finalResult.Success = false;
                finalResult.StoppedEarlyOnLightest = false;
                for (int r = 0; r < finalResult.Rows.Count; r++)
                {
                    finalResult.Rows[r].SelectedAsWinner = false;
                }
                finalResult.Details = finalResult.Rows.Count > 0
                    ? L.FWithFallback("nt.wizard.cancelled_count_fmt", "Tarama kullanıcı tarafından durduruldu ({0}/{1} kademe test edildi).", finalResult.Rows.Count, tiers.Length)
                    : "Tarama kullanıcı tarafından durduruldu.";
            }
            else if (bestRow != null && (bestRow.Success || bestRow.PassedCount >= 3))
            {
                for (int r = 0; r < finalResult.Rows.Count; r++)
                {
                    finalResult.Rows[r].SelectedAsWinner = false;
                }
                bestRow.SelectedAsWinner = true;

                finalResult.Success = bestRow.Success;
                finalResult.IsPartialSuccess = !bestRow.Success && bestRow.PassedCount >= 3;
                finalResult.RecommendedTierNumber = bestRow.TierNumber;
                finalResult.RecommendedMode = bestRow.Mode;
                finalResult.RecommendedProfileName = bestRow.ProfileName;
                finalResult.RecommendedSpeedImpact = bestRow.SpeedImpact;
                finalResult.RecommendedDnsEndpoint = bestRow.DnsEndpoint;
                finalResult.RecommendedUseDohProxy = bestRow.UseDohProxy;
                finalResult.RecommendedDohEndpointUrl = bestRow.DohEndpointUrl;
                finalResult.RecommendedBlockQuicInitial = bestRow.BlockQuicInitial;
                finalResult.Details = bestRow.Success
                    ? L.FWithFallback(
                        "nt.wizard.recommended_fmt",
                        "Önerilen: {0} | {1} | DNS: {2} ({3}/{4} hedef, ort. {5} ms)",
                        bestRow.ProfileName,
                        bestRow.SpeedImpact,
                        bestRow.DnsSummary,
                        bestRow.PassedCount,
                        bestRow.TotalCount,
                        bestRow.AvgHandshakeMs)
                    : L.FWithFallback(
                        "nt.wizard.partial_fmt",
                        "Kısmi erişim ({0}/{1} hedef) — En iyi sonuç: {2} | DNS: {3}. Antivirüs/ağ kısıtlaması olabilir.",
                        bestRow.PassedCount,
                        bestRow.TotalCount,
                        bestRow.ProfileName,
                        bestRow.DnsSummary);
            }
            else if (bestRow != null)
            {
                finalResult.Success = false;
                finalResult.IsPartialSuccess = false;
                finalResult.RecommendedTierNumber = bestRow.TierNumber;
                finalResult.RecommendedMode = bestRow.Mode;
                finalResult.RecommendedProfileName = bestRow.ProfileName;
                finalResult.RecommendedSpeedImpact = bestRow.SpeedImpact;
                finalResult.RecommendedDnsEndpoint = bestRow.DnsEndpoint;
                finalResult.RecommendedUseDohProxy = bestRow.UseDohProxy;
                finalResult.RecommendedDohEndpointUrl = bestRow.DohEndpointUrl;
                finalResult.RecommendedBlockQuicInitial = bestRow.BlockQuicInitial;
                finalResult.Details = L.FWithFallback(
                    "nt.wizard.partial_fmt",
                    "Kısmi erişim ({0}/{1} hedef) — En iyi sonuç: {2} | DNS: {3}. Antivirüs/ağ kısıtlaması olabilir.",
                    bestRow.PassedCount,
                    bestRow.TotalCount,
                    bestRow.ProfileName,
                    bestRow.DnsSummary);
            }
            else
            {
                finalResult.Success = false;
                string firstReason = finalResult.Rows.Count > 0 ? finalResult.Rows[0].Summary : "Hiçbir kademe hedefe ulaşamadı.";
                finalResult.Details = L.FWithFallback("nt.wizard.none_fmt", "Çalışan bir bypass kademesi bulunamadı ({0}).", firstReason);
            }

            SafeLog(logger, "[Sihirbaz] " + finalResult.Details);
            return finalResult;
        }

        private static bool IsBetterStrategyCandidate(StrategyTestRow candidate, StrategyTestRow currentBest)
        {
            if (candidate == null || candidate.PassedCount <= 0)
            {
                return false;
            }
            if (currentBest == null)
            {
                return true;
            }
            if (candidate.PassedCount != currentBest.PassedCount)
            {
                return candidate.PassedCount > currentBest.PassedCount;
            }

            if (candidate.Success && currentBest.Success)
            {
                if (candidate.TierNumber < currentBest.TierNumber)
                {
                    return currentBest.AvgHandshakeMs + 250 >= candidate.AvgHandshakeMs;
                }
                if (candidate.TierNumber > currentBest.TierNumber)
                {
                    return candidate.AvgHandshakeMs + 250 < currentBest.AvgHandshakeMs;
                }
                return candidate.AvgHandshakeMs < currentBest.AvgHandshakeMs;
            }

            if (candidate.TierNumber != currentBest.TierNumber)
            {
                return candidate.TierNumber < currentBest.TierNumber;
            }

            return candidate.AvgHandshakeMs < currentBest.AvgHandshakeMs;
        }

        private static void SafeTierCallback(
            Action<StrategyTestRow, int, int> callback,
            StrategyTestRow row,
            int completedIndex,
            int totalCount)
        {
            if (callback != null && row != null)
            {
                try
                {
                    callback(row, completedIndex, totalCount);
                }
                catch
                {
                }
            }
        }

        public static RobloxServerInfo GetLatestRobloxServer()
        {
            RobloxServerInfo info = new RobloxServerInfo();
            info.Found = false;
            info.ServerIp = "-";
            info.Port = 0;
            info.RegionName = "-";
            info.PingMs = null;
            info.IsEuropeanRegion = false;
            info.IsHighPingWarning = false;
            info.PingAdvice = string.Empty;
            info.StatusText = "Roblox oyun sunucusu bulunamadı.";

            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(localAppData))
                {
                    info.StatusText = "Roblox günlük dizinine ulaşılamadı.";
                    return info;
                }

                string logsDir = Path.Combine(localAppData, "Roblox", "logs");
                if (!Directory.Exists(logsDir))
                {
                    info.StatusText = "Roblox günlük klasörü henüz oluşturulmamış (Roblox kapalı olabilir).";
                    return info;
                }

                DirectoryInfo dirInfo = new DirectoryInfo(logsDir);
                FileInfo[] files = dirInfo.GetFiles("*.log");
                if (files == null || files.Length == 0)
                {
                    info.StatusText = "Aktif Roblox oturum günlüğü bulunamadı.";
                    return info;
                }

                Array.Sort(files, delegate(FileInfo a, FileInfo b)
                {
                    return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                });

                DateTime utcNow = DateTime.UtcNow;
                string foundIpStr = null;
                string foundPortStr = null;
                bool sawDisconnectedSession = false;
                int inspected = 0;

                for (int i = 0; i < files.Length && inspected < 4; i++)
                {
                    FileInfo candidate = files[i];
                    if (candidate == null)
                    {
                        continue;
                    }
                    if ((utcNow - candidate.LastWriteTimeUtc).TotalHours > 4.0)
                    {
                        break;
                    }
                    inspected++;

                    string candidateIp;
                    string candidatePort;
                    bool fileSawDisconnect;
                    try
                    {
                        if (TryFindLatestRobloxConnectInLog(candidate.FullName, out candidateIp, out candidatePort, out fileSawDisconnect))
                        {
                            foundIpStr = candidateIp;
                            foundPortStr = candidatePort;
                            break;
                        }

                        if (fileSawDisconnect)
                        {
                            sawDisconnectedSession = true;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }

                if (string.IsNullOrEmpty(foundIpStr) || string.IsNullOrEmpty(foundPortStr))
                {
                    info.StatusText = sawDisconnectedSession
                        ? "Oyun sunucusu bağlantısı sonlandı (lobide bekleniyor)."
                        : "Aktif bir Roblox oyun sunucusu bağlantısı algılanmadı.";
                    return info;
                }

                string ipStr = foundIpStr;
                string portStr = foundPortStr;

                IPAddress parsedIp;
                int parsedPort;
                if (!IPAddress.TryParse(ipStr, out parsedIp) ||
                    parsedIp.AddressFamily != AddressFamily.InterNetwork ||
                    !int.TryParse(portStr, out parsedPort) ||
                    parsedPort < 1 ||
                    parsedPort > 65535)
                {
                    info.StatusText = "Oyun sunucusu adresi ayrıştırılamadı.";
                    return info;
                }

                string canonicalIp = parsedIp.ToString();
                bool isEuropean;
                string region = MapRobloxServerRegion(parsedIp, out isEuropean);

                info.Found = true;
                info.ServerIp = canonicalIp;
                info.Port = parsedPort;
                info.RegionName = region;
                info.IsEuropeanRegion = isEuropean;

                try
                {
                    using (Ping ping = new Ping())
                    {
                        PingReply reply = ping.Send(canonicalIp, 800);
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            info.PingMs = (int)reply.RoundtripTime;
                        }
                    }
                }
                catch
                {
                    info.PingMs = null;
                }

                bool highPing = (info.PingMs.HasValue && info.PingMs.Value >= 110) ||
                                (!isEuropean && info.PingMs.HasValue && info.PingMs.Value >= 95);
                info.IsHighPingWarning = highPing;
                info.PingAdvice = highPing
                    ? L.FWithFallback(
                        "nt.roblox.high_ping_advice_fmt",
                        "Uzak veya yüksek pingli sunucu ({0} • {1} ms). Daha düşük ping için farklı bir sunucuya bağlanmayı deneyebilirsiniz.",
                        region,
                        info.PingMs.Value)
                    : string.Empty;

                info.StatusText = info.PingMs.HasValue
                    ? string.Format("{0}:{1} — {2} ({3} ms)", canonicalIp, parsedPort, region, info.PingMs.Value)
                    : string.Format("{0}:{1} — {2} (ICMP kapalı)", canonicalIp, parsedPort, region);

                return info;
            }
            catch
            {
                info.Found = false;
                info.IsEuropeanRegion = false;
                info.IsHighPingWarning = false;
                info.PingAdvice = string.Empty;
                info.StatusText = "Roblox sunucu bilgisi okunamadı.";
                return info;
            }
        }

        public static string GetActiveNetworkFingerprint()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                if (nics == null || nics.Length == 0)
                {
                    return "DEFAULT";
                }

                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (IsVirtualOrTunnelNic(nic))
                    {
                        continue;
                    }

                    IPInterfaceProperties ipProps = null;
                    try
                    {
                        ipProps = nic.GetIPProperties();
                    }
                    catch
                    {
                        ipProps = null;
                    }

                    if (ipProps == null || ipProps.GatewayAddresses == null)
                    {
                        continue;
                    }

                    string gatewayIp = null;
                    GatewayIPAddressInformationCollection gws = ipProps.GatewayAddresses;
                    for (int g = 0; g < gws.Count; g++)
                    {
                        GatewayIPAddressInformation gw = gws[g];
                        if (gw != null &&
                            gw.Address != null &&
                            gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.Any.Equals(gw.Address))
                        {
                            gatewayIp = gw.Address.ToString();
                            break;
                        }
                    }

                    if (string.IsNullOrEmpty(gatewayIp))
                    {
                        continue;
                    }

                    PhysicalAddress mac = nic.GetPhysicalAddress();
                    string macText = mac != null ? mac.ToString() : string.Empty;
                    string rawMaterial = gatewayIp + "|" + macText + "|" + nic.NetworkInterfaceType;

                    using (SHA256 sha = SHA256.Create())
                    {
                        byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(rawMaterial));
                        StringBuilder hex = new StringBuilder(12);
                        for (int b = 0; b < 6 && b < hash.Length; b++)
                        {
                            hex.Append(hash[b].ToString("X2", CultureInfo.InvariantCulture));
                        }
                        string fingerprint = hex.ToString();
                        return fingerprint.Length == 12 ? fingerprint : "DEFAULT";
                    }
                }
            }
            catch
            {
            }

            return "DEFAULT";
        }

        private sealed class LivePingEndpointCache
        {
            public IPAddress Ip;
            public bool PreferTcp443;
            public DateTime ExpiresUtc;
        }

        private static readonly object LivePingCacheLock = new object();
        private static readonly Dictionary<string, LivePingEndpointCache> LivePingCache =
            new Dictionary<string, LivePingEndpointCache>(StringComparer.OrdinalIgnoreCase);

        public static void ClearLivePingCache()
        {
            lock (LivePingCacheLock)
            {
                LivePingCache.Clear();
            }
        }

        /// <summary>
        /// Ultra-lightweight single-probe live ping (caches resolved IPv4 &amp; working method for 60s)
        /// for smooth 2-second UI telemetry with near-zero CPU/network overhead.
        /// </summary>
        public static bool MeasureLiveHostPing(string hostOrIp, int timeoutMs, out int? pingMs)
        {
            pingMs = null;
            if (string.IsNullOrWhiteSpace(hostOrIp))
            {
                return false;
            }
            if (timeoutMs < 200)
            {
                timeoutMs = 600;
            }

            string key = hostOrIp.Trim();
            IPAddress targetIp = null;
            bool preferTcp = false;
            DateTime nowUtc = DateTime.UtcNow;

            lock (LivePingCacheLock)
            {
                LivePingEndpointCache entry;
                if (LivePingCache.TryGetValue(key, out entry) && entry != null && entry.Ip != null && nowUtc < entry.ExpiresUtc)
                {
                    targetIp = entry.Ip;
                    preferTcp = entry.PreferTcp443;
                }
            }

            if (targetIp == null)
            {
                targetIp = ResolveIpv4Address(key, 1500);
                if (targetIp == null)
                {
                    return false;
                }
                lock (LivePingCacheLock)
                {
                    LivePingCache[key] = new LivePingEndpointCache
                    {
                        Ip = targetIp,
                        PreferTcp443 = false,
                        ExpiresUtc = nowUtc.AddSeconds(60)
                    };
                }
            }

            if (!preferTcp)
            {
                try
                {
                    using (Ping ping = new Ping())
                    {
                        PingReply reply = ping.Send(targetIp, timeoutMs);
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            pingMs = (int)reply.RoundtripTime;
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }

            int? tcpAvg;
            int? tcpJitter;
            double tcpLoss;
            if (MeasureTcpPingStats(targetIp, 443, 1, timeoutMs, out tcpAvg, out tcpJitter, out tcpLoss) && tcpAvg.HasValue)
            {
                pingMs = tcpAvg.Value;
                if (!preferTcp)
                {
                    lock (LivePingCacheLock)
                    {
                        LivePingCache[key] = new LivePingEndpointCache
                        {
                            Ip = targetIp,
                            PreferTcp443 = true,
                            ExpiresUtc = DateTime.UtcNow.AddSeconds(60)
                        };
                    }
                }
                return true;
            }

            // Cached IP/method failed — clear cache so next tick resolves fresh DNS
            lock (LivePingCacheLock)
            {
                LivePingCache.Remove(key);
            }
            return false;
        }

        public static bool MeasureHostPingStats(
            string hostOrIp,
            int count,
            int timeoutMs,
            out int? avgPingMs,
            out int? jitterMs,
            out double packetLossPercent)
        {
            avgPingMs = null;
            jitterMs = null;
            packetLossPercent = 100.0;

            if (count < 1)
            {
                count = 1;
            }
            else if (count > 6)
            {
                count = 6;
            }

            if (timeoutMs < 1)
            {
                timeoutMs = 800;
            }

            if (string.IsNullOrWhiteSpace(hostOrIp))
            {
                return false;
            }

            try
            {
                IPAddress targetIp = ResolveIpv4Address(hostOrIp.Trim());
                if (targetIp == null)
                {
                    return false;
                }

                int successCount = 0;
                long sumRtt = 0;
                int minRtt = int.MaxValue;
                int maxRtt = int.MinValue;

                using (Ping ping = new Ping())
                {
                    for (int i = 0; i < count; i++)
                    {
                        try
                        {
                            PingReply reply = ping.Send(targetIp, timeoutMs);
                            if (reply != null && reply.Status == IPStatus.Success)
                            {
                                int rtt = (int)reply.RoundtripTime;
                                sumRtt += rtt;
                                if (rtt < minRtt)
                                {
                                    minRtt = rtt;
                                }
                                if (rtt > maxRtt)
                                {
                                    maxRtt = rtt;
                                }
                                successCount++;
                            }
                        }
                        catch
                        {
                        }
                    }
                }

                if (successCount > 0)
                {
                    packetLossPercent = Math.Round(((count - successCount) * 100.0) / count, 1, MidpointRounding.AwayFromZero);
                    avgPingMs = (int)Math.Round((double)sumRtt / successCount, MidpointRounding.AwayFromZero);
                    jitterMs = successCount == 1 ? 0 : (maxRtt - minRtt);
                    return true;
                }

                // Fallback to TCP:443 SYN/SYN-ACK RTT when IPv4 ICMP is blocked/dropped by ISP or firewall
                return MeasureTcpPingStats(targetIp, 443, count, timeoutMs, out avgPingMs, out jitterMs, out packetLossPercent);
            }
            catch
            {
                avgPingMs = null;
                jitterMs = null;
                packetLossPercent = 100.0;
                return false;
            }
        }

        private static bool MeasureTcpPingStats(
            IPAddress targetIp,
            int port,
            int count,
            int timeoutMs,
            out int? avgPingMs,
            out int? jitterMs,
            out double packetLossPercent)
        {
            avgPingMs = null;
            jitterMs = null;
            packetLossPercent = 100.0;

            int successCount = 0;
            long sumRtt = 0;
            int minRtt = int.MaxValue;
            int maxRtt = int.MinValue;

            for (int i = 0; i < count; i++)
            {
                TcpClient tcp = null;
                try
                {
                    tcp = new TcpClient(targetIp.AddressFamily);
                    Stopwatch sw = Stopwatch.StartNew();
                    Exception connectErr;
                    if (ConnectTcpWithDeadline(tcp, targetIp, port, sw, timeoutMs, null, out connectErr))
                    {
                        sw.Stop();
                        int rtt = (int)sw.ElapsedMilliseconds;
                        sumRtt += rtt;
                        if (rtt < minRtt) minRtt = rtt;
                        if (rtt > maxRtt) maxRtt = rtt;
                        successCount++;
                    }
                }
                catch
                {
                }
                finally
                {
                    if (tcp != null)
                    {
                        try { tcp.Close(); } catch { }
                    }
                }
            }

            packetLossPercent = Math.Round(((count - successCount) * 100.0) / count, 1, MidpointRounding.AwayFromZero);
            if (successCount > 0)
            {
                avgPingMs = (int)Math.Round((double)sumRtt / successCount, MidpointRounding.AwayFromZero);
                jitterMs = successCount == 1 ? 0 : (maxRtt - minRtt);
                return true;
            }

            avgPingMs = null;
            jitterMs = null;
            packetLossPercent = 100.0;
            return false;
        }

        public static bool DisableLegacyGoodbyeDpiService()
        {
            bool ok = true;
            try
            {
                Process[] procs = Process.GetProcessesByName("goodbyedpi");
                if (procs != null)
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        Process proc = procs[i];
                        if (proc == null)
                        {
                            continue;
                        }
                        try
                        {
                            if (!proc.HasExited)
                            {
                                proc.Kill();
                                proc.WaitForExit(1500);
                            }
                        }
                        catch (Exception ex)
                        {
                            ErrorLogger.Warn("NetworkReset", "goodbyedpi.exe sonlandırılamadı: " + ex.Message);
                        }
                        finally
                        {
                            try { proc.Dispose(); } catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("NetworkReset", "GoodbyeDPI süreçleri sorgulanamadı: " + ex.Message);
            }

            try
            {
                string scPath = Path.Combine(Environment.SystemDirectory, "sc.exe");
                string stdout;
                string stderr;
                int stopCode = RunProcessCapture(scPath, "stop GoodbyeDPI", 4000, out stdout, out stderr);
                if (stopCode != 0 && stopCode != 1060 && stopCode != 1062)
                {
                    ErrorLogger.Warn("NetworkReset", "sc stop GoodbyeDPI kodu: " + stopCode);
                }

                int cfgCode = RunProcessCapture(scPath, "config GoodbyeDPI start= disabled", 4000, out stdout, out stderr);
                // 0 = disabled, 1060 = service does not exist (already absent)
                if (cfgCode != 0 && cfgCode != 1060)
                {
                    ErrorLogger.Warn("NetworkReset", "sc config GoodbyeDPI start= disabled kodu: " + cfgCode);
                    ok = false;
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Error("NetworkReset", "GoodbyeDPI servisi devre dışı bırakılamadı", ex);
                ok = false;
            }

            return ok;
        }

        public static NetworkResetResult ResetNetworkState(bool fullUninstall, Action<string> progress = null)
        {
            NetworkResetResult result = new NetworkResetResult();
            result.Success = true;
            result.InternetReachable = false;

            Action<string> reportStep = delegate(string msg)
            {
                if (string.IsNullOrEmpty(msg))
                {
                    return;
                }
                result.Steps.Add(msg);
                SafeLog(progress, msg);
            };

            ErrorLogger.Info("NetworkReset", "Ağ sıfırlama başlatıldı (fullUninstall=" + fullUninstall + ")");

            // 1. Stop (and optionally delete) stuck WinDivert / WinDivert14 kernel driver services
            string scPath = Path.Combine(Environment.SystemDirectory, "sc.exe");
            string[] driverNames = new string[] { "WinDivert", "WinDivert14" };
            for (int i = 0; i < driverNames.Length; i++)
            {
                string drv = driverNames[i];
                try
                {
                    string stdout;
                    string stderr;
                    int stopCode = RunProcessCapture(scPath, "stop " + drv, 4000, out stdout, out stderr);
                    if (stopCode == 0)
                    {
                        reportStep(string.Format("{0} sürücü servisi durduruldu.", drv));
                    }
                    else if (stopCode == 1062)
                    {
                        reportStep(string.Format("{0} sürücü servisi zaten durdurulmuş.", drv));
                    }
                    else if (stopCode != 1060)
                    {
                        ErrorLogger.Warn("NetworkReset", string.Format("sc stop {0} başarısız (kod {1})", drv, stopCode));
                        reportStep(string.Format("{0} durdurma uyarısı (kod {1}).", drv, stopCode));
                    }

                    if (fullUninstall)
                    {
                        Thread.Sleep(200);
                        int delCode = RunProcessCapture(scPath, "delete " + drv, 4000, out stdout, out stderr);
                        if (delCode == 0)
                        {
                            reportStep(string.Format("{0} sürücü servisi kaldırıldı.", drv));
                        }
                        else if (delCode != 1060 && delCode != 1072)
                        {
                            ErrorLogger.Warn("NetworkReset", string.Format("sc delete {0} başarısız (kod {1})", drv, delCode));
                        }
                    }
                }
                catch (Exception ex)
                {
                    ErrorLogger.Warn("NetworkReset", drv + " servisi yönetilemedi: " + ex.Message);
                    reportStep(string.Format("{0} servisi kontrol edilemedi: {1}", drv, SanitizePathText(ex.Message)));
                }
            }

            // 2. Flush OS DNS cache and check Dnscache service state
            bool dnsFlushed = FlushDnsCacheFast();
            if (!dnsFlushed)
            {
                dnsFlushed = FlushDnsCache(null);
            }
            reportStep(dnsFlushed ? "Windows DNS önbelleği temizlendi." : "Windows DNS önbelleği temizlenemedi.");

            try
            {
                using (ServiceController dnsSc = new ServiceController("Dnscache"))
                {
                    ServiceControllerStatus st = dnsSc.Status;
                    if (st != ServiceControllerStatus.Running)
                    {
                        string warnMsg = string.Format("Uyarı: Windows DNS İstemcisi (Dnscache) servisi çalışmıyor ({0}).", st);
                        ErrorLogger.Warn("NetworkReset", warnMsg);
                        reportStep(warnMsg);
                    }
                    else
                    {
                        reportStep("Windows DNS İstemcisi (Dnscache) servisi sağlıklı çalışıyor.");
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("NetworkReset", "Dnscache servis durumu okunamadı: " + ex.Message);
            }

            // 3. Restore legacy HKLM Windows latency tweaks if applied or backed up
            try
            {
                LatencyTweaksStatus tweakStatus = GetWindowsLatencyTweaksStatus();
                if (fullUninstall || tweakStatus.IsApplied || tweakStatus.HasBackup)
                {
                    string tweakMsg;
                    bool restored = ApplyWindowsLatencyTweaks(false, out tweakMsg);
                    if (restored)
                    {
                        reportStep(!string.IsNullOrEmpty(tweakMsg) ? tweakMsg : "Windows ağ gecikme ayarları varsayılana döndürüldü.");
                    }
                    else
                    {
                        ErrorLogger.Warn("NetworkReset", "Gecikme ince ayarı geri alınamadı: " + tweakMsg);
                        reportStep("Gecikme ince ayarı geri alınamadı: " + SanitizePathText(tweakMsg));
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("NetworkReset", "Gecikme ince ayarı geri yükleme hatası: " + ex.Message);
            }

            // 4. Full uninstall OS leftovers cleanup vs quick connectivity verification
            if (fullUninstall)
            {
                try
                {
                    string autoStartErr;
                    if (SetAutoStart(false, null, out autoStartErr))
                    {
                        reportStep("SandDPI_AutoStart zamanlanmış görevi kaldırıldı.");
                    }
                    else if (!string.IsNullOrEmpty(autoStartErr))
                    {
                        ErrorLogger.Warn("NetworkReset", "SandDPI_AutoStart silinemedi: " + autoStartErr);
                        reportStep("Otomatik başlatma görevi uyarısı: " + SanitizePathText(autoStartErr));
                    }
                }
                catch (Exception ex)
                {
                    ErrorLogger.Warn("NetworkReset", "SandDPI_AutoStart kaldırma hatası: " + ex.Message);
                }

                if (TryDeleteRegistrySubKeyTree(Registry.CurrentUser, @"Software\SandDPI"))
                {
                    reportStep(@"HKCU\Software\SandDPI kayıt defteri anahtarı silindi.");
                }
                TryDeleteRegistrySubKeyTree(Registry.LocalMachine, @"Software\SandDPI");

                try
                {
                    string commonAppData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    if (!string.IsNullOrEmpty(commonAppData))
                    {
                        string progDataDir = Path.Combine(commonAppData, "SandDPI");
                        if (TryDeleteDirectoryForce(progDataDir))
                        {
                            reportStep(@"C:\ProgramData\SandDPI temizlendi.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    ErrorLogger.Warn("NetworkReset", @"ProgramData\SandDPI silinemedi: " + ex.Message);
                }

                try
                {
                    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (!string.IsNullOrEmpty(localAppData))
                    {
                        string localSandDir = Path.Combine(localAppData, "SandDPI");
                        if (TryDeleteDirectoryForce(localSandDir))
                        {
                            reportStep(@"%LocalAppData%\SandDPI temizlendi.");
                        }
                    }
                }
                catch
                {
                }

                result.Summary = "SandDPI sistem temizliği ve ağ sıfırlama tamamlandı.";
            }
            else
            {
                bool isOnline;
                bool isCaptive;
                string probeDetail;
                ProbeBasicInternetAndCaptivePortal(2000, null, out isOnline, out isCaptive, out probeDetail);
                result.InternetReachable = isOnline && !isCaptive;
                reportStep(probeDetail);

                result.Summary = result.InternetReachable
                    ? "Ağ durumu sıfırlandı ve internet bağlantısı doğrulandı."
                    : (isCaptive
                        ? "Ağ durumu sıfırlandı; Wi-Fi giriş ekranı (Captive Portal) algılandı."
                        : "Ağ durumu sıfırlandı ancak internet erişimi doğrulanamadı.");
            }

            return result;
        }

        private static bool TryDeleteDirectoryForce(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                return false;
            }

            try
            {
                FileAttributes rootAttrs = File.GetAttributes(path);
                if ((rootAttrs & FileAttributes.ReparsePoint) != 0)
                {
                    Directory.Delete(path, false);
                    return true;
                }

                NormalizeDirectoryAttributesRecursive(path);
                Directory.Delete(path, true);
                return true;
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("NetworkReset", "Klasör tam silinemedi: " + ex.Message);
                return false;
            }
        }

        private static void NormalizeDirectoryAttributesRecursive(string dirPath)
        {
            try
            {
                File.SetAttributes(dirPath, FileAttributes.Normal);
            }
            catch
            {
            }

            string[] files = null;
            try { files = Directory.GetFiles(dirPath); } catch { }
            if (files != null)
            {
                for (int i = 0; i < files.Length; i++)
                {
                    try { File.SetAttributes(files[i], FileAttributes.Normal); } catch { }
                }
            }

            string[] subDirs = null;
            try { subDirs = Directory.GetDirectories(dirPath); } catch { }
            if (subDirs != null)
            {
                for (int i = 0; i < subDirs.Length; i++)
                {
                    try
                    {
                        if ((File.GetAttributes(subDirs[i]) & FileAttributes.ReparsePoint) == 0)
                        {
                            NormalizeDirectoryAttributesRecursive(subDirs[i]);
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static int CleanupStaleProgramDataSubDirs(string categoryName, TimeSpan minAge)
        {
            int removed = 0;
            try
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                if (string.IsNullOrEmpty(programData))
                {
                    return 0;
                }
                string categoryRoot = Path.Combine(Path.Combine(programData, "SandDPI"), categoryName);
                if (!Directory.Exists(categoryRoot))
                {
                    return 0;
                }
                if ((File.GetAttributes(categoryRoot) & FileAttributes.ReparsePoint) != 0)
                {
                    return 0;
                }

                DateTime cutoffUtc = DateTime.UtcNow - minAge;
                string[] subDirs = Directory.GetDirectories(categoryRoot);
                for (int i = 0; i < subDirs.Length; i++)
                {
                    string sub = subDirs[i];
                    try
                    {
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                        DirectoryInfo di = new DirectoryInfo(sub);
                        if (minAge <= TimeSpan.Zero || di.LastWriteTimeUtc <= cutoffUtc)
                        {
                            if (TryDeleteDirectoryForce(sub))
                            {
                                removed++;
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("StartupCleanup", categoryName + " temizliği başarısız: " + ex.Message);
            }
            return removed;
        }

        private static int CleanupOldUpdateBackupFiles()
        {
            int removed = 0;
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir))
                {
                    return 0;
                }

                string[] oldFiles = Directory.GetFiles(baseDir, "*.old");
                for (int i = 0; i < oldFiles.Length; i++)
                {
                    string f = oldFiles[i];
                    string name = Path.GetFileName(f) ?? string.Empty;
                    if (!name.StartsWith("SandDPI", StringComparison.OrdinalIgnoreCase) &&
                        !name.StartsWith("WinDivert", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try
                    {
                        File.SetAttributes(f, FileAttributes.Normal);
                        File.Delete(f);
                        removed++;
                    }
                    catch (Exception ex)
                    {
                        ErrorLogger.Warn("StartupCleanup", ".old yedek dosyası silinemedi: " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("StartupCleanup", ".old temizliği hatası: " + ex.Message);
            }
            return removed;
        }

        public static string RunStartupHealthCleanup()
        {
            bool cleanedGoodbyeDpi = false;
            bool backupCleaned = false;
            int staleTempCleaned = 0;

            try
            {
                Process[] procs = Process.GetProcessesByName("goodbyedpi");
                if (procs != null)
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        Process proc = procs[i];
                        if (proc == null)
                        {
                            continue;
                        }

                        try
                        {
                            if (!proc.HasExited)
                            {
                                proc.Kill();
                                proc.WaitForExit(1500);
                                cleanedGoodbyeDpi = true;
                            }
                        }
                        catch (Exception ex)
                        {
                            ErrorLogger.Warn("StartupCleanup", "goodbyedpi.exe durdurulamadı: " + ex.Message);
                        }
                        finally
                        {
                            try { proc.Dispose(); } catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("StartupCleanup", "GoodbyeDPI süreç taraması hatası: " + ex.Message);
            }

            try
            {
                using (ServiceController sc = new ServiceController("GoodbyeDPI"))
                {
                    ServiceControllerStatus status = sc.Status;
                    if (status == ServiceControllerStatus.Running ||
                        status == ServiceControllerStatus.StartPending ||
                        status == ServiceControllerStatus.Paused)
                    {
                        if (sc.CanStop)
                        {
                            sc.Stop();
                            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(2500));
                            cleanedGoodbyeDpi = true;
                        }
                    }
                }
            }
            catch
            {
                // Service not installed or inaccessible
            }

            bool hklmHasValidBackup = false;
            bool hklmCorrupted = false;
            try
            {
                using (RegistryKey backupKey = Registry.LocalMachine.OpenSubKey(LatencyBackupRegPath, false))
                {
                    if (backupKey != null)
                    {
                        hklmCorrupted = !ValidateLatencyBackupKey(backupKey, out hklmHasValidBackup);
                    }
                }
            }
            catch
            {
                hklmCorrupted = true;
            }

            if (hklmCorrupted)
            {
                if (TryDeleteRegistrySubKeyTree(Registry.LocalMachine, LatencyBackupRegPath))
                {
                    backupCleaned = true;
                }
            }

            // Also validate/clean legacy HKCU LatencyBackup (corrupted or redundant after HKLM migration)
            bool hkcuHasValidBackup = false;
            bool hkcuCorrupted = false;
            bool hkcuExists = false;
            try
            {
                using (RegistryKey legacyKey = Registry.CurrentUser.OpenSubKey(LatencyBackupRegPath, false))
                {
                    if (legacyKey != null)
                    {
                        hkcuExists = true;
                        hkcuCorrupted = !ValidateLatencyBackupKey(legacyKey, out hkcuHasValidBackup);
                    }
                }
            }
            catch
            {
                hkcuExists = true;
                hkcuCorrupted = true;
            }

            if (hkcuExists && (hkcuCorrupted || hklmHasValidBackup))
            {
                if (TryDeleteRegistrySubKeyTree(Registry.CurrentUser, LatencyBackupRegPath) && hkcuCorrupted)
                {
                    backupCleaned = true;
                }
            }

            // Clean stale probe directories, UpdateStaging leftovers (>2 min old), and .old updater backup files
            staleTempCleaned += CleanupStaleProgramDataSubDirs("probe", TimeSpan.Zero);
            staleTempCleaned += CleanupStaleProgramDataSubDirs("UpdateStaging", TimeSpan.FromMinutes(2));
            staleTempCleaned += CleanupOldUpdateBackupFiles();

            List<string> notes = new List<string>(3);
            if (cleanedGoodbyeDpi)
            {
                notes.Add("çakışan GoodbyeDPI");
            }
            if (backupCleaned)
            {
                notes.Add("bozuk gecikme yedeği");
            }
            if (staleTempCleaned > 0)
            {
                notes.Add(staleTempCleaned.ToString() + " geçici/yedek dosya");
            }

            if (notes.Count > 0)
            {
                return "Başlangıç kontrolü: " + string.Join(", ", notes.ToArray()) + " temizlendi.";
            }
            return "Başlangıç sağlık kontrolü temiz (çakışan süreç yok).";
        }

        private static IPAddress ResolveIpv4Address(string hostOrIp, int timeoutMs = 2500)
        {
            IPAddress parsed;
            if (IPAddress.TryParse(hostOrIp, out parsed))
            {
                return parsed.AddressFamily == AddressFamily.InterNetwork ? parsed : null;
            }

            IPAddress osResolved = ResolveFreshIpv4WithTimeout(hostOrIp, timeoutMs);
            if (osResolved != null)
            {
                return osResolved;
            }

            // Fallback to direct IPv4 UDP DNS when OS resolver stalls on blocked IPv6 DNS servers
            string[] fallbackDns = new string[] { "1.1.1.1", "8.8.8.8" };
            for (int i = 0; i < fallbackDns.Length; i++)
            {
                string ipStr;
                int ms;
                string err;
                IPAddress resolved;
                if (QueryDnsARecord(IPAddress.Parse(fallbackDns[i]), 53, hostOrIp, 1000, out ipStr, out ms, out err) &&
                    !string.IsNullOrEmpty(ipStr) &&
                    !IsBogonOrPrivateIpv4(ipStr) &&
                    !IsKnownIspSinkholeIpv4(ipStr) &&
                    IPAddress.TryParse(ipStr, out resolved) &&
                    resolved.AddressFamily == AddressFamily.InterNetwork)
                {
                    return resolved;
                }
            }

            return null;
        }

        public static string GetWindowsDefenderGuideText()
        {
            return
                "Windows Güvenliği (Defender) veya antivirüs yazılımı WinDivert64.sys sürücüsünü engellerse:\r\n" +
                "1. Başlat > Windows Güvenliği > Virüs ve tehdit koruması bölümünü açın.\r\n" +
                "2. 'Virüs ve tehdit koruması ayarları' altından 'Ayarları yönet'e tıklayın.\r\n" +
                "3. 'Dışlamalar' (Exclusions) bölümünde 'Dışlama ekle veya kaldır' > 'Bir dışlama ekle' > 'Klasör' seçin.\r\n" +
                "4. Uygulamanın bulunduğu klasörü seçip onaylayın (WinDivert.dll ve WinDivert64.sys bu klasördedir).";
        }

        public static bool OpenWindowsDefenderSettings(out string error)
        {
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "ms-settings:windowsdefender";
                psi.UseShellExecute = true;
                using (Process proc = Process.Start(psi))
                {
                }
                return true;
            }
            catch (Exception ex)
            {
                error = SanitizePathText(ex.Message);
                return false;
            }
        }

        public static LatencyTweaksStatus GetWindowsLatencyTweaksStatus()
        {
            LatencyTweaksStatus status = new LatencyTweaksStatus();
            status.IsApplied = false;
            status.HasBackup = false;
            status.Details = "Varsayılan Windows ağ ayarları etkin.";

            try
            {
                using (RegistryKey backupKey = Registry.LocalMachine.OpenSubKey(LatencyBackupRegPath, false))
                {
                    int savedVal;
                    if (backupKey != null && TryReadRegistryInt32(backupKey, "BackupSaved", out savedVal) && savedVal == 1)
                    {
                        status.HasBackup = true;
                    }
                }

                if (!status.HasBackup)
                {
                    using (RegistryKey legacyBackupKey = Registry.CurrentUser.OpenSubKey(LatencyBackupRegPath, false))
                    {
                        int savedVal;
                        if (legacyBackupKey != null && TryReadRegistryInt32(legacyBackupKey, "BackupSaved", out savedVal) && savedVal == 1)
                        {
                            status.HasBackup = true;
                        }
                    }
                }

                bool throttlingDisabled = false;
                using (RegistryKey mmKey = Registry.LocalMachine.OpenSubKey(MultimediaSysProfileRegPath, false))
                {
                    int nti;
                    if (mmKey != null && TryReadRegistryInt32(mmKey, "NetworkThrottlingIndex", out nti) && nti == -1)
                    {
                        throttlingDisabled = true;
                    }
                }

                List<string> nicGuids = GetActivePhysicalIpv4NicGuids();
                int optimizedNicCount = 0;
                for (int i = 0; i < nicGuids.Count; i++)
                {
                    using (RegistryKey nicKey = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + nicGuids[i], false))
                    {
                        if (nicKey == null)
                        {
                            continue;
                        }
                        int ackFreq;
                        int noDelay;
                        if (TryReadRegistryInt32(nicKey, "TcpAckFrequency", out ackFreq) &&
                            TryReadRegistryInt32(nicKey, "TCPNoDelay", out noDelay) &&
                            ackFreq == 1 && noDelay == 1)
                        {
                            optimizedNicCount++;
                        }
                    }
                }

                if (throttlingDisabled && (nicGuids.Count == 0 || optimizedNicCount > 0))
                {
                    status.IsApplied = true;
                    status.Details = string.Format(
                        "Aktif (NetworkThrottlingIndex=-1, {0}/{1} bağdaştırıcı optimize{2}).",
                        optimizedNicCount,
                        nicGuids.Count,
                        status.HasBackup ? ", yedek mevcut" : string.Empty);
                }
                else if (throttlingDisabled || optimizedNicCount > 0)
                {
                    status.IsApplied = false;
                    status.Details = string.Format(
                        "Kısmi durum (Throttling={0}, {1}/{2} bağdaştırıcı optimize).",
                        throttlingDisabled ? "-1" : "varsayılan",
                        optimizedNicCount,
                        nicGuids.Count);
                }
                else
                {
                    status.IsApplied = false;
                    status.Details = status.HasBackup
                        ? "Varsayılan ayarlar etkin (eski yedek mevcut)."
                        : "Varsayılan Windows ağ ayarları etkin.";
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("LatencyTweaks", "Kayıt defteri durumu okunamadı: " + ex.Message);
                status.Details = "Kayıt defteri durumu okunamadı.";
            }

            return status;
        }

        public static bool ApplyWindowsLatencyTweaks(bool enable, out string message)
        {
            message = null;

            try
            {
                if (enable)
                {
                    return ApplyLatencyTweaksInternal(out message);
                }
                return RestoreLatencyTweaksInternal(out message);
            }
            catch (UnauthorizedAccessException)
            {
                message = L.T("nt.tweaks.admin_denied", "Sistem kayıt defterine (HKLM) yazma izni reddedildi. Lütfen uygulamayı Yönetici olarak çalıştırın.");
                return false;
            }
            catch (SecurityException)
            {
                message = "Sistem kayıt defterine erişim güvenlik ilkesi tarafından reddedildi. Lütfen Yönetici olarak çalıştırın.";
                return false;
            }
            catch (Exception ex)
            {
                ErrorLogger.Error("LatencyTweaks", "Ağ ince ayarı uygulanamadı", ex);
                message = "Ağ ince ayarı uygulanamadı: " + SanitizePathText(ex.Message);
                return false;
            }
        }

        public static bool FlushDnsCacheFast()
        {
            ClearLivePingCache();
            try
            {
                uint result = DnsFlushResolverCacheNative();
                return result != 0;
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("DnsFlush", "DnsFlushResolverCache başarısız: " + ex.Message);
                return false;
            }
        }

        public static bool FlushDnsCache(Action<string> logger = null)
        {
            if (FlushDnsCacheFast())
            {
                SafeLog(logger, "[DNS] Windows DNS önbelleği temizlendi (DnsFlushResolverCache).");
                return true;
            }

            try
            {
                string ipconfigPath = Path.Combine(Environment.SystemDirectory, "ipconfig.exe");
                string stdout;
                string stderr;
                int exitCode = RunProcessCapture(ipconfigPath, "/flushdns", 5000, out stdout, out stderr);

                if (exitCode == 0)
                {
                    SafeLog(logger, "[DNS] Windows DNS önbelleği temizlendi (ipconfig /flushdns).");
                    return true;
                }

                string msg = !string.IsNullOrEmpty(stderr) ? stderr.Trim() : stdout.Trim();
                SafeLog(logger, string.Format("[DNS] Önbellek temizleme başarısız (kod {0}): {1}", exitCode, msg));
                return false;
            }
            catch (Exception ex)
            {
                SafeLog(logger, "[DNS] Önbellek temizleme hatası: " + ex.Message);
                return false;
            }
        }

        public static Task PrewarmRobloxDnsAsync(string dnsServerIp, Action<string> logger = null)
        {
            return PrewarmRobloxDnsAsync(dnsServerIp, false, logger);
        }

        public static Task PrewarmRobloxDnsAsync(string dnsServerIp, bool useDohProxy, Action<string> logger = null)
        {
            string targetDns = string.IsNullOrEmpty(dnsServerIp) ? "1.1.1.1" : dnsServerIp.Trim();

            return Task.Factory.StartNew(delegate
            {
                IPAddress dnsAddr;
                int dnsPort;
                if (!ParseDnsEndpoint(targetDns, out dnsAddr, out dnsPort))
                {
                    dnsAddr = IPAddress.Parse("1.1.1.1");
                    dnsPort = 53;
                    targetDns = "1.1.1.1";
                }

                List<string> domains = BuildRobloxPrewarmDomainList();
                int warmed = 0;
                SafeLog(logger, string.Format(
                    "[DNS Isıtma] {0} Roblox/CDN alan adı ({1}) ısıtılıyor...",
                    domains.Count,
                    useDohProxy ? "Şifreli DoH" : targetDns));

                int workerCount = Math.Min(6, domains.Count);

                int nextIdx = -1;
                Task[] tasks = new Task[workerCount];
                for (int w = 0; w < workerCount; w++)
                {
                    tasks[w] = Task.Factory.StartNew(delegate
                    {
                        while (true)
                        {
                            int idx = Interlocked.Increment(ref nextIdx);
                            if (idx >= domains.Count)
                            {
                                break;
                            }

                            string domain = domains[idx];
                            try
                            {
                                if (useDohProxy)
                                {
                                    // Resolve via OS resolver -> intercepted by WinDivert DoH proxy, warming both _dohCache and dnscache without plaintext UDP 53 leaks
                                    IPAddress[] addrs = ResolveHostAddressesWithTimeout(domain, 1400);
                                    if (addrs != null && addrs.Length > 0)
                                    {
                                        Interlocked.Increment(ref warmed);
                                    }
                                }
                                else
                                {
                                    string ip;
                                    int ms;
                                    string err;
                                    if (QueryDnsARecord(dnsAddr, dnsPort, domain, 600, out ip, out ms, out err) && !IsBogonOrPrivateIpv4(ip))
                                    {
                                        Interlocked.Increment(ref warmed);
                                    }

                                    // Also touch system resolver briefly so OS dnscache stores the redirected entry
                                    ResolveHostAddressesWithTimeout(domain, 500);
                                }
                            }
                            catch
                            {
                            }
                        }
                    });
                }

                Task.WaitAll(tasks);
                SafeLog(logger, string.Format("[DNS Isıtma] Tamamlandı ({0}/{1} alan adı hazır).", warmed, domains.Count));
            });
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                string stdout;
                string stderr;
                string schtasksPath = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                int exitCode = RunProcessCapture(schtasksPath, string.Format("/Query /TN \"{0}\"", AutoStartTaskName), 4000, out stdout, out stderr);
                return exitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetAutoStart(bool enable, string exePath, out string error)
        {
            error = null;

            try
            {
                if (!enable)
                {
                    string delOut;
                    string delErr;
                    string schtasksPath = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                    int delCode = RunProcessCapture(
                        schtasksPath,
                        string.Format("/Delete /TN \"{0}\" /F", AutoStartTaskName),
                        5000,
                        out delOut,
                        out delErr);

                    if (delCode == 0 || !IsAutoStartEnabled())
                    {
                        return true;
                    }

                    error = !string.IsNullOrEmpty(delErr) ? delErr.Trim() : delOut.Trim();
                    if (string.IsNullOrEmpty(error))
                    {
                        error = string.Format("Zamanlanmış görev silinemedi (kod {0}).", delCode);
                    }
                    return false;
                }

                if (string.IsNullOrWhiteSpace(exePath))
                {
                    error = "Uygulama yürütülebilir dosya yolu geçersiz veya bulunamadı.";
                    return false;
                }

                string trimmedExePath = exePath.Trim();
                if (trimmedExePath.IndexOf('"') >= 0 ||
                    trimmedExePath.IndexOf('\r') >= 0 ||
                    trimmedExePath.IndexOf('\n') >= 0)
                {
                    error = "Uygulama yolunda desteklenmeyen karakter bulunuyor.";
                    return false;
                }

                string fullExePath = Path.GetFullPath(trimmedExePath);
                if (!File.Exists(fullExePath))
                {
                    error = "Uygulama yürütülebilir dosya yolu geçersiz veya bulunamadı.";
                    return false;
                }

                string workDir = Path.GetDirectoryName(fullExePath) ?? string.Empty;
                string xmlCommand = fullExePath.IndexOf(' ') >= 0
                    ? ("\"" + fullExePath + "\"")
                    : fullExePath;
                string xmlContent =
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                    "  <RegistrationInfo>\r\n" +
                    "    <Description>SandDPI otomatik baslatma gorevi</Description>\r\n" +
                    "  </RegistrationInfo>\r\n" +
                    "  <Triggers>\r\n" +
                    "    <LogonTrigger>\r\n" +
                    "      <Enabled>true</Enabled>\r\n" +
                    "      <Delay>PT3S</Delay>\r\n" +
                    "    </LogonTrigger>\r\n" +
                    "  </Triggers>\r\n" +
                    "  <Principals>\r\n" +
                    "    <Principal id=\"Author\">\r\n" +
                    "      <LogonType>InteractiveToken</LogonType>\r\n" +
                    "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                    "    </Principal>\r\n" +
                    "  </Principals>\r\n" +
                    "  <Settings>\r\n" +
                    "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                    "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                    "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                    "    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
                    "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
                    "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n" +
                    "    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
                    "    <Enabled>true</Enabled>\r\n" +
                    "    <Hidden>false</Hidden>\r\n" +
                    "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n" +
                    "    <WakeToRun>false</WakeToRun>\r\n" +
                    "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                    "    <Priority>5</Priority>\r\n" +
                    "  </Settings>\r\n" +
                    "  <Actions Context=\"Author\">\r\n" +
                    "    <Exec>\r\n" +
                    "      <Command>" + SecurityElement.Escape(xmlCommand) + "</Command>\r\n" +
                    "      <Arguments>--autostart</Arguments>\r\n" +
                    "      <WorkingDirectory>" + SecurityElement.Escape(workDir) + "</WorkingDirectory>\r\n" +
                    "    </Exec>\r\n" +
                    "  </Actions>\r\n" +
                    "</Task>\r\n";

                string taskStageDir = null;
                string tempXmlPath = null;
                string stdout = string.Empty;
                string stderr = string.Empty;
                int exitCode = -1;
                string schtasksExe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                try
                {
                    taskStageDir = CreateSecureAdminStagingSubDir("TaskStaging");
                    tempXmlPath = Path.Combine(taskStageDir, "SandDPI_AutoStart_" + Guid.NewGuid().ToString("N") + ".xml");
                    File.WriteAllText(tempXmlPath, xmlContent, Encoding.Unicode);
                    string xmlArgs = string.Format("/Create /TN \"{0}\" /XML \"{1}\" /F", AutoStartTaskName, tempXmlPath);
                    exitCode = RunProcessCapture(schtasksExe, xmlArgs, 6000, out stdout, out stderr);
                }
                catch (Exception ex)
                {
                    ErrorLogger.Warn("AutoStart", "XML ile zamanlanmış görev oluşturulamadı (CLI yedeğine geçiliyor): " + ex.Message);
                    exitCode = -1;
                }
                finally
                {
                    try { if (!string.IsNullOrEmpty(tempXmlPath) && File.Exists(tempXmlPath)) File.Delete(tempXmlPath); } catch { }
                    try { if (!string.IsNullOrEmpty(taskStageDir) && Directory.Exists(taskStageDir)) Directory.Delete(taskStageDir, true); } catch { }
                }

                if (exitCode == 0)
                {
                    return true;
                }

                // Fallback to CLI parameters if XML import is rejected by system policy
                string taskRun = "\"" + fullExePath + "\" --autostart";
                string escapedTaskRun = taskRun.Replace("\"", "\\\"");
                string args = string.Format(
                    "/Create /TN \"{0}\" /TR \"{1}\" /SC ONLOGON /RL HIGHEST /F",
                    AutoStartTaskName,
                    escapedTaskRun);
                exitCode = RunProcessCapture(schtasksExe, args, 6000, out stdout, out stderr);
                if (exitCode == 0)
                {
                    return true;
                }

                error = !string.IsNullOrEmpty(stderr) ? stderr.Trim() : stdout.Trim();
                if (string.IsNullOrEmpty(error))
                {
                    error = string.Format("Otomatik başlatma görevi oluşturulamadı (kod {0}).", exitCode);
                }
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string CreateSecureAdminStagingSubDir(string categoryName)
        {
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (string.IsNullOrEmpty(programData))
            {
                throw new InvalidOperationException("ProgramData dizini çözümlenemedi.");
            }

            DirectorySecurity dirSec = new DirectorySecurity();
            dirSec.SetAccessRuleProtection(true, false);
            dirSec.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
            dirSec.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));

            string appRoot = Path.Combine(programData, "SandDPI");
            EnsureSecureNonReparseDirectory(appRoot, dirSec);

            string categoryRoot = Path.Combine(appRoot, categoryName);
            EnsureSecureNonReparseDirectory(categoryRoot, dirSec);

            string stageDir = Path.Combine(categoryRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stageDir, dirSec);
            Directory.SetAccessControl(stageDir, dirSec);
            return stageDir;
        }

        private static void EnsureSecureNonReparseDirectory(string path, DirectorySecurity dirSec)
        {
            if (Directory.Exists(path))
            {
                FileAttributes attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("Güvenli geçici klasör yolunda beklenmeyen bağlantı noktası (reparse point) tespit edildi.");
                }
                Directory.SetAccessControl(path, dirSec);
            }
            else
            {
                Directory.CreateDirectory(path, dirSec);
                Directory.SetAccessControl(path, dirSec);
            }
        }

        private static List<string> BuildRobloxPrewarmDomainList()
        {
            List<string> domains = new List<string>(25);
            domains.Add("www.roblox.com");
            domains.Add("tr.rbxcdn.com");
            domains.Add("assetdelivery.roblox.com");
            domains.Add("apis.roblox.com");
            domains.Add("games.roblox.com");
            domains.Add("gamejoin.roblox.com");
            domains.Add("ecsv2.roblox.com");
            domains.Add("metrics.roblox.com");
            domains.Add("thumbnails.roblox.com");

            for (int i = 0; i <= 7; i++)
            {
                domains.Add(string.Format("c{0}.rbxcdn.com", i));
                domains.Add(string.Format("t{0}.rbxcdn.com", i));
            }
            return domains;
        }

        private static bool QueryDnsARecord(
            IPAddress dnsServer,
            int dnsPort,
            string domain,
            int timeoutMs,
            out string resolvedIp,
            out int latencyMs,
            out string error)
        {
            resolvedIp = null;
            latencyMs = 0;
            error = null;

            byte tx0;
            byte tx1;
            byte[] queryPacket = BuildDnsQueryPacket(domain, out tx0, out tx1);
            if (queryPacket == null)
            {
                error = "Geçersiz alan adı";
                return false;
            }

            ushort registeredPort = 0;
            bool portRegistered = false;
            try
            {
                using (UdpClient udp = new UdpClient(AddressFamily.InterNetwork))
                {
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                    registeredPort = (ushort)((IPEndPoint)udp.Client.LocalEndPoint).Port;
                    DpiEngine.SetBypassDnsSourcePort(registeredPort, true);
                    portRegistered = true;

                    udp.Client.SendTimeout = timeoutMs;
                    udp.Client.ReceiveTimeout = timeoutMs;
                    IPEndPoint targetEp = new IPEndPoint(dnsServer, dnsPort);

                    Stopwatch sw = Stopwatch.StartNew();
                    udp.Send(queryPacket, queryPacket.Length, targetEp);

                    byte[] resp = null;
                    IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                    while (true)
                    {
                        int remaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                        if (remaining <= 0)
                        {
                            error = "Zaman aşımı";
                            return false;
                        }
                        udp.Client.ReceiveTimeout = remaining;
                        byte[] candidate = udp.Receive(ref remoteEp);
                        if (remoteEp == null ||
                            remoteEp.Address == null ||
                            !remoteEp.Address.Equals(dnsServer) ||
                            remoteEp.Port != dnsPort)
                        {
                            // Discard stray/spoofed packet and continue waiting within timeout budget
                            continue;
                        }
                        if (candidate == null || candidate.Length < 12 || candidate[0] != tx0 || candidate[1] != tx1)
                        {
                            continue;
                        }
                        resp = candidate;
                        break;
                    }
                    sw.Stop();
                    latencyMs = (int)sw.ElapsedMilliseconds;

                    if ((resp[2] & 0x80) == 0)
                    {
                        error = "Geçersiz DNS yanıt bayrağı";
                        return false;
                    }

                    int rcode = resp[3] & 0x0F;
                    if (rcode != 0)
                    {
                        error = string.Format("DNS Hatası (RCODE {0})", rcode);
                        return false;
                    }

                    int qdCount = (resp[4] << 8) | resp[5];
                    int anCount = (resp[6] << 8) | resp[7];
                    if (anCount == 0)
                    {
                        error = "A kaydı yok";
                        return false;
                    }

                    int pos = 12;
                    for (int q = 0; q < qdCount; q++)
                    {
                        pos = SkipDnsName(resp, pos);
                        if (pos < 0 || pos + 4 > resp.Length)
                        {
                            error = "Bozuk DNS soru bölümü";
                            return false;
                        }
                        pos += 4;
                    }

                    for (int a = 0; a < anCount; a++)
                    {
                        pos = SkipDnsName(resp, pos);
                        if (pos < 0 || pos + 10 > resp.Length)
                        {
                            break;
                        }

                        int rtype = (resp[pos] << 8) | resp[pos + 1];
                        int rclass = (resp[pos + 2] << 8) | resp[pos + 3];
                        int rdlen = (resp[pos + 8] << 8) | resp[pos + 9];
                        pos += 10;

                        if (pos + rdlen > resp.Length)
                        {
                            break;
                        }

                        if (rtype == 1 && rclass == 1 && rdlen == 4)
                        {
                            resolvedIp = string.Format("{0}.{1}.{2}.{3}", resp[pos], resp[pos + 1], resp[pos + 2], resp[pos + 3]);
                            return true;
                        }

                        pos += rdlen;
                    }

                    error = "IPv4 A kaydı bulunamadı";
                    return false;
                }
            }
            catch (SocketException sex)
            {
                if (sex.SocketErrorCode == SocketError.TimedOut)
                {
                    error = L.T("nt.status.timeout", "Zaman aşımı");
                }
                else
                {
                    error = sex.Message;
                }
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (portRegistered)
                {
                    DpiEngine.SetBypassDnsSourcePort(registeredPort, false);
                }
            }
        }

        private static byte[] BuildDnsQueryPacket(string domain, out byte tx0, out byte tx1)
        {
            byte[] txBytes = new byte[2];
            lock (RngLock)
            {
                CryptoRng.GetBytes(txBytes);
            }
            tx0 = txBytes[0];
            tx1 = txBytes[1];
            if (tx0 == 0 && tx1 == 0)
            {
                tx1 = 1;
            }

            string clean = domain.Trim().TrimEnd('.');
            if (string.IsNullOrEmpty(clean))
            {
                return null;
            }

            string[] labels = clean.Split('.');
            List<byte> pkt = new List<byte>(64);

            pkt.Add(tx0);
            pkt.Add(tx1);
            pkt.Add(0x01); // RD = 1
            pkt.Add(0x00);
            pkt.Add(0x00); pkt.Add(0x01); // QDCOUNT = 1
            pkt.Add(0x00); pkt.Add(0x00); // ANCOUNT = 0
            pkt.Add(0x00); pkt.Add(0x00); // NSCOUNT = 0
            pkt.Add(0x00); pkt.Add(0x00); // ARCOUNT = 0

            for (int i = 0; i < labels.Length; i++)
            {
                string label = labels[i];
                if (string.IsNullOrEmpty(label) || label.Length > 63)
                {
                    return null;
                }
                byte[] bytes = Encoding.ASCII.GetBytes(label);
                if (bytes.Length > 63)
                {
                    return null;
                }
                pkt.Add((byte)bytes.Length);
                pkt.AddRange(bytes);
            }

            pkt.Add(0x00); // End of QNAME
            pkt.Add(0x00); pkt.Add(0x01); // QTYPE = A (1)
            pkt.Add(0x00); pkt.Add(0x01); // QCLASS = IN (1)
            return pkt.ToArray();
        }

        private static int SkipDnsName(byte[] buf, int pos)
        {
            int steps = 0;
            while (pos < buf.Length && steps < 64)
            {
                steps++;
                byte len = buf[pos];
                if (len == 0)
                {
                    return pos + 1;
                }
                if ((len & 0xC0) == 0xC0)
                {
                    if (pos + 2 > buf.Length)
                    {
                        return -1;
                    }
                    return pos + 2;
                }
                if ((len & 0xC0) != 0)
                {
                    return -1;
                }
                pos += 1 + len;
            }
            return -1;
        }

        private static int RunProcessCapture(string fileName, string arguments, int timeoutMs, out string stdout, out string stderr)
        {
            stdout = string.Empty;
            stderr = string.Empty;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = fileName;
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            using (Process proc = Process.Start(psi))
            using (ManualResetEventSlim outDone = new ManualResetEventSlim(false))
            using (ManualResetEventSlim errDone = new ManualResetEventSlim(false))
            {
                if (proc == null)
                {
                    return -1;
                }

                object sbLock = new object();
                StringBuilder outSb = new StringBuilder();
                StringBuilder errSb = new StringBuilder();

                proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data == null)
                    {
                        try { outDone.Set(); } catch (ObjectDisposedException) { }
                    }
                    else
                    {
                        lock (sbLock)
                        {
                            outSb.AppendLine(e.Data);
                        }
                    }
                };
                proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data == null)
                    {
                        try { errDone.Set(); } catch (ObjectDisposedException) { }
                    }
                    else
                    {
                        lock (sbLock)
                        {
                            errSb.AppendLine(e.Data);
                        }
                    }
                };

                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                if (!proc.WaitForExit(timeoutMs))
                {
                    try { proc.Kill(); } catch { }
                    try { proc.WaitForExit(1000); } catch { }
                    try { proc.CancelOutputRead(); } catch { }
                    try { proc.CancelErrorRead(); } catch { }
                    return -1;
                }

                if (!outDone.Wait(500))
                {
                    try { proc.CancelOutputRead(); } catch { }
                }
                if (!errDone.Wait(500))
                {
                    try { proc.CancelErrorRead(); } catch { }
                }

                lock (sbLock)
                {
                    stdout = outSb.ToString();
                    stderr = errSb.ToString();
                }
                return proc.ExitCode;
            }
        }

        private static bool MeasureIcmpPingAndJitter(
            string targetIp,
            int pingCount,
            int pingTimeoutMs,
            out int? avgPingMs,
            out int? jitterMs,
            out string failStatus,
            out string errorMessage)
        {
            avgPingMs = null;
            jitterMs = null;
            failStatus = L.T("nt.status.ping_timeout", "Ping Zaman Aşımı");
            errorMessage = null;

            if (pingCount < 1)
            {
                pingCount = 1;
            }

            try
            {
                int successCount = 0;
                long sumRtt = 0;
                int minRtt = int.MaxValue;
                int maxRtt = int.MinValue;
                IPStatus lastNonSuccess = IPStatus.Unknown;

                using (Ping ping = new Ping())
                {
                    for (int i = 0; i < pingCount; i++)
                    {
                        PingReply reply = ping.Send(targetIp, pingTimeoutMs);
                        if (reply != null && reply.Status == IPStatus.Success)
                        {
                            int rtt = (int)reply.RoundtripTime;
                            sumRtt += rtt;
                            if (rtt < minRtt)
                            {
                                minRtt = rtt;
                            }
                            if (rtt > maxRtt)
                            {
                                maxRtt = rtt;
                            }
                            successCount++;
                        }
                        else if (reply != null)
                        {
                            lastNonSuccess = reply.Status;
                        }
                    }
                }

                if (successCount > 0)
                {
                    avgPingMs = (int)Math.Round((double)sumRtt / successCount, MidpointRounding.AwayFromZero);
                    jitterMs = successCount == 1 ? 0 : (maxRtt - minRtt);
                    failStatus = null;
                    return true;
                }

                failStatus = lastNonSuccess != IPStatus.Unknown
                    ? string.Format("Ping: {0}", lastNonSuccess)
                    : L.T("nt.status.ping_timeout", "Ping Zaman Aşımı");
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                failStatus = string.Format("Ping hatası: {0}", ex.Message);
                return false;
            }
        }

        private static DiagnosticCheckRow CheckWinDivertReadiness()
        {
            DiagnosticCheckRow row = new DiagnosticCheckRow();
            row.CheckName = L.T("nt.diag.windivert.name", "WinDivert Sürücü ve Filtre");

            bool hasDll = ResolveFilePathInAppOrCwd("WinDivert.dll") != null;
            bool hasSys = ResolveFilePathInAppOrCwd("WinDivert64.sys") != null;

            string filterErr;
            bool filterOk = DpiEngine.TestFilterCompilation("1.1.1.1", out filterErr);

            if (hasDll && hasSys && filterOk)
            {
                row.Passed = true;
                row.Details = L.T("nt.diag.windivert.ok_details", "WinDivert.dll ve WinDivert64.sys mevcut; filtre derlemesi başarılı.");
                row.Recommendation = L.T("nt.diag.windivert.ok_rec", "Sürücü bileşenleri çalışmaya hazır.");
                return row;
            }

            List<string> issues = new List<string>(3);
            if (!hasDll)
            {
                issues.Add("WinDivert.dll eksik");
            }
            if (!hasSys)
            {
                issues.Add("WinDivert64.sys eksik");
            }
            if (!filterOk)
            {
                issues.Add(string.IsNullOrEmpty(filterErr) ? "Filtre derlenemedi" : filterErr);
            }

            row.Passed = false;
            row.Details = string.Join(" | ", issues.ToArray());
            row.Recommendation = L.T("nt.diag.windivert.fail_rec", "WinDivert.dll ve WinDivert64.sys dosyalarının uygulama klasöründe olduğundan ve antivirüs tarafından engellenmediğinden emin olun.");
            return row;
        }

        private static string ResolveFilePathInAppOrCwd(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                return null;
            }

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(baseDir))
                {
                    string candidate = Path.Combine(baseDir, relativePath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            catch
            {
            }

            try
            {
                string cwd = Directory.GetCurrentDirectory();
                if (!string.IsNullOrEmpty(cwd))
                {
                    string candidate = Path.Combine(cwd, relativePath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private static DiagnosticCheckRow CheckConflictingSoftware()
        {
            DiagnosticCheckRow row = new DiagnosticCheckRow();
            row.CheckName = L.T("nt.diag.conflicts.name", "Çakışan Yazılım / Servis");

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> conflicts = new List<string>();
            bool hasAntivirusConflict = false;

            // 1. Check running processes
            try
            {
                Process[] procs = Process.GetProcesses();
                for (int i = 0; i < procs.Length; i++)
                {
                    Process p = procs[i];
                    try
                    {
                        string pname = p.ProcessName;
                        if (string.IsNullOrEmpty(pname))
                        {
                            continue;
                        }

                        if (string.Equals(pname, "goodbyedpi", StringComparison.OrdinalIgnoreCase))
                        {
                            if (seen.Add("GoodbyeDPI")) conflicts.Add("GoodbyeDPI (goodbyedpi.exe)");
                        }
                        else if (string.Equals(pname, "winws", StringComparison.OrdinalIgnoreCase))
                        {
                            if (seen.Add("winws")) conflicts.Add("Zapret (winws.exe)");
                        }
                        else if (string.Equals(pname, "ciadpi", StringComparison.OrdinalIgnoreCase))
                        {
                            if (seen.Add("ByeDPI")) conflicts.Add("ByeDPI (ciadpi.exe)");
                        }
                        else if (string.Equals(pname, "warp-svc", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "Cloudflare WARP", StringComparison.OrdinalIgnoreCase))
                        {
                            if (seen.Add("Cloudflare WARP")) conflicts.Add("Cloudflare WARP (warp-svc)");
                        }
                        else if (string.Equals(pname, "avp", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "avpui", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("Kaspersky")) conflicts.Add("Kaspersky (avp)");
                        }
                        else if (string.Equals(pname, "ekrn", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("ESET")) conflicts.Add("ESET (ekrn)");
                        }
                        else if (string.Equals(pname, "AvastSvc", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "AVGSvc", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("Avast/AVG")) conflicts.Add("Avast/AVG (" + pname + ")");
                        }
                        else if (string.Equals(pname, "vsserv", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "bdservicehost", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("Bitdefender")) conflicts.Add("Bitdefender (" + pname + ")");
                        }
                        else if (string.Equals(pname, "MBAMService", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("Malwarebytes")) conflicts.Add("Malwarebytes (MBAMService)");
                        }
                        else if (string.Equals(pname, "AdguardSvc", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "Adguard", StringComparison.OrdinalIgnoreCase))
                        {
                            hasAntivirusConflict = true;
                            if (seen.Add("AdGuard")) conflicts.Add("AdGuard (" + pname + ")");
                        }
                        else if (string.Equals(pname, "ExitLag", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pname, "ExitLagService", StringComparison.OrdinalIgnoreCase))
                        {
                            if (seen.Add("ExitLag")) conflicts.Add("ExitLag (" + pname + ")");
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("Diagnostics", "Çakışan süreç taraması hatası: " + ex.Message);
            }

            // 2. Check user-mode Windows services
            try
            {
                ServiceController[] services = ServiceController.GetServices();
                for (int i = 0; i < services.Length; i++)
                {
                    ServiceController sc = services[i];
                    try
                    {
                        string sname = sc.ServiceName == null ? string.Empty : sc.ServiceName;
                        string dname = sc.DisplayName == null ? string.Empty : sc.DisplayName;

                        string conflictKey = null;
                        string conflictLabel = null;
                        bool isAv = false;

                        if (string.Equals(sname, "GoodbyeDPI", StringComparison.OrdinalIgnoreCase))
                        {
                            conflictKey = "GoodbyeDPI";
                            conflictLabel = "GoodbyeDPI Servisi";
                        }
                        else if (string.Equals(sname, "CloudflareWARP", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(sname, "warp-svc", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("Cloudflare WARP", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "Cloudflare WARP";
                            conflictLabel = "Cloudflare WARP Servisi";
                        }
                        else if (sname.StartsWith("AVP", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("Kaspersky", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "Kaspersky";
                            conflictLabel = "Kaspersky Servisi";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "ekrn", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("ESET", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "ESET";
                            conflictLabel = "ESET Servisi (ekrn)";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "AvastSvc", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(sname, "AVGSvc", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("Avast", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 dname.IndexOf("AVG Antivirus", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "Avast/AVG";
                            conflictLabel = "Avast/AVG Servisi";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "vsserv", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("Bitdefender", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "Bitdefender";
                            conflictLabel = "Bitdefender Servisi (vsserv)";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "MBAMService", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("Malwarebytes", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "Malwarebytes";
                            conflictLabel = "Malwarebytes Servisi";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "AdguardSvc", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("AdGuard", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "AdGuard";
                            conflictLabel = "AdGuard Servisi";
                            isAv = true;
                        }
                        else if (string.Equals(sname, "ExitLagService", StringComparison.OrdinalIgnoreCase) ||
                                 dname.IndexOf("ExitLag", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "ExitLag";
                            conflictLabel = "ExitLag Servisi";
                        }
                        else if (sname.IndexOf("winws", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 sname.IndexOf("zapret", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "winws";
                            conflictLabel = "Zapret (winws) Servisi";
                        }
                        else if (sname.IndexOf("ciadpi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 sname.IndexOf("byedpi", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            conflictKey = "ByeDPI";
                            conflictLabel = "ByeDPI (ciadpi) Servisi";
                        }

                        if (conflictKey == null)
                        {
                            continue;
                        }

                        ServiceControllerStatus st = sc.Status;
                        bool active = st == ServiceControllerStatus.Running ||
                                      st == ServiceControllerStatus.StartPending ||
                                      st == ServiceControllerStatus.Paused;
                        if (!active)
                        {
                            continue;
                        }

                        if (isAv)
                        {
                            hasAntivirusConflict = true;
                        }
                        if (seen.Add(conflictKey))
                        {
                            conflicts.Add(conflictLabel);
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        sc.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("Diagnostics", "Çakışan servis taraması hatası: " + ex.Message);
            }

            // 3. Check kernel-mode drivers via ServiceController.GetDevices() (detects stuck WinDivert / WinDivert14 drivers)
            try
            {
                ServiceController[] devices = ServiceController.GetDevices();
                for (int i = 0; i < devices.Length; i++)
                {
                    ServiceController dev = devices[i];
                    try
                    {
                        string dname = dev.ServiceName == null ? string.Empty : dev.ServiceName;
                        bool isWinDivert14 = string.Equals(dname, "WinDivert14", StringComparison.OrdinalIgnoreCase);
                        bool isWinDivert = string.Equals(dname, "WinDivert", StringComparison.OrdinalIgnoreCase);
                        if (!isWinDivert14 && !isWinDivert)
                        {
                            continue;
                        }

                        ServiceControllerStatus st = dev.Status;
                        if (isWinDivert14 &&
                            (st == ServiceControllerStatus.Running ||
                             st == ServiceControllerStatus.StartPending ||
                             st == ServiceControllerStatus.StopPending ||
                             st == ServiceControllerStatus.Paused))
                        {
                            if (seen.Add("WinDivert14"))
                            {
                                conflicts.Add("WinDivert14 Çekirdek Sürücüsü (Eski GoodbyeDPI — " + st + ")");
                            }
                        }
                        else if (isWinDivert &&
                                 (st == ServiceControllerStatus.StopPending ||
                                  st == ServiceControllerStatus.StartPending))
                        {
                            if (seen.Add("WinDivertStuck"))
                            {
                                conflicts.Add("WinDivert Çekirdek Sürücüsü (Takılı: " + st + ")");
                            }
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        dev.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("Diagnostics", "Çekirdek sürücü (GetDevices) taraması hatası: " + ex.Message);
            }

            // 4. Detect active VPN tunnel NICs (Up + virtual/tunnel + has default IPv4 gateway)
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (IsActiveVpnTunnelNic(nic))
                    {
                        string nicLabel = !string.IsNullOrEmpty(nic.Name) ? nic.Name : nic.Description;
                        string key = "VPN:" + nicLabel;
                        if (seen.Add(key))
                        {
                            conflicts.Add("Aktif VPN Tüneli (" + nicLabel + ")");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("Diagnostics", "VPN bağdaştırıcı taraması hatası: " + ex.Message);
            }

            if (conflicts.Count == 0)
            {
                row.Passed = true;
                row.Details = L.T("nt.diag.conflicts.ok_details", "Çakışan DPI aracı (GoodbyeDPI/winws/ByeDPI), aktif VPN tüneli, takılı sürücü veya antivirüs engeli algılanmadı.");
                row.Recommendation = L.T("nt.diag.conflicts.ok_rec", "Ek işlem gerekmiyor.");
            }
            else
            {
                row.Passed = false;
                row.Details = L.FWithFallback("nt.diag.conflicts.found_fmt", "Algılanan çakışmalar: {0}", string.Join(", ", conflicts.ToArray()));
                row.Recommendation = hasAntivirusConflict
                    ? L.T("nt.diag.conflicts.kaspersky_rec", "Antivirüs/filtreleme yazılımı (Kaspersky, ESET, Avast/AVG, Bitdefender, Malwarebytes, AdGuard) kullanıyorsanız WinDivert64.sys dosyasını istisna listesine ekleyin; diğer DPI veya VPN servislerini kapatın.")
                    : L.T("nt.diag.conflicts.other_rec", "Çakışan DPI araçlarını (GoodbyeDPI/winws/ByeDPI), aktif VPN tünellerini veya ExitLag/WARP servisini durdurup motoru yeniden başlatın.");
            }

            return row;
        }

    }
}
