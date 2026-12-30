using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace SandDPI
{
    public enum DpiMode
    {
        ZeroStutterAutoTtl = 0,
        PureFragmentation = 1,
        ClassicFixedTtl5 = 2,
        FilteredRobloxDiscord = 3,
        SuperonlineBadSeq = 4,
        Custom = 5
    }

    public sealed class CustomBypassOptions
    {
        // TLS / SNI Fragmentation
        public bool TlsFragmentation { get; set; }
        public bool TlsThreeWaySplit { get; set; }
        public bool ReverseOrderSplit { get; set; }
        public bool MidSniSplit { get; set; }
        public bool RandomizeSniSplit { get; set; }

        // Fake Packet / Desync
        public bool FakeAutoTtl { get; set; }
        public bool FakeFixedTtl5 { get; set; }
        public bool FakeBadSeq { get; set; }
        public bool FakeWrongChecksum { get; set; }
        public bool FakeNoAck { get; set; }
        public bool FakeDynamicTls { get; set; }
        public bool FakeBurst2x { get; set; }

        // HTTP & Passive DPI
        public bool HttpHostTamper { get; set; }
        public bool HttpFragmentation { get; set; }
        public bool BlockPassiveDpi { get; set; }

        // UDP & Protocol
        public bool BlockQuic { get; set; }
        public bool DiscordRtcDesync { get; set; }
        public bool DiscordMultiDesync { get; set; }
        public bool BlockIpv6Dns { get; set; }

        public CustomBypassOptions()
        {
            // Default mirrors Balanced (ZeroStutterAutoTtl)
            TlsFragmentation = true;
            TlsThreeWaySplit = false;
            ReverseOrderSplit = false;
            MidSniSplit = true;
            RandomizeSniSplit = true;

            FakeAutoTtl = true;
            FakeFixedTtl5 = false;
            FakeBadSeq = false;
            FakeWrongChecksum = false;
            FakeNoAck = false;
            FakeDynamicTls = true;
            FakeBurst2x = false;

            HttpHostTamper = false;
            HttpFragmentation = true;
            BlockPassiveDpi = false;

            BlockQuic = true;
            DiscordRtcDesync = true;
            DiscordMultiDesync = true;
            BlockIpv6Dns = true;
        }

        public CustomBypassOptions Clone()
        {
            CustomBypassOptions c = new CustomBypassOptions();
            c.TlsFragmentation = TlsFragmentation;
            c.TlsThreeWaySplit = TlsThreeWaySplit;
            c.ReverseOrderSplit = ReverseOrderSplit;
            c.MidSniSplit = MidSniSplit;
            c.RandomizeSniSplit = RandomizeSniSplit;
            c.FakeAutoTtl = FakeAutoTtl;
            c.FakeFixedTtl5 = FakeFixedTtl5;
            c.FakeBadSeq = FakeBadSeq;
            c.FakeWrongChecksum = FakeWrongChecksum;
            c.FakeNoAck = FakeNoAck;
            c.FakeDynamicTls = FakeDynamicTls;
            c.FakeBurst2x = FakeBurst2x;
            c.HttpHostTamper = HttpHostTamper;
            c.HttpFragmentation = HttpFragmentation;
            c.BlockPassiveDpi = BlockPassiveDpi;
            c.BlockQuic = BlockQuic;
            c.DiscordRtcDesync = DiscordRtcDesync;
            c.DiscordMultiDesync = DiscordMultiDesync;
            c.BlockIpv6Dns = BlockIpv6Dns;
            return c;
        }

        public static CustomBypassOptions FromPreset(DpiMode mode)
        {
            CustomBypassOptions c = new CustomBypassOptions();
            if (mode == DpiMode.PureFragmentation)
            {
                c.TlsFragmentation = true;
                c.TlsThreeWaySplit = false;
                c.ReverseOrderSplit = false;
                c.MidSniSplit = true;
                c.RandomizeSniSplit = true;
                c.FakeAutoTtl = false;
                c.FakeFixedTtl5 = false;
                c.FakeBadSeq = false;
                c.FakeWrongChecksum = false;
                c.FakeNoAck = false;
                c.FakeDynamicTls = false;
                c.FakeBurst2x = false;
                c.HttpHostTamper = false;
                c.HttpFragmentation = true;
                c.BlockPassiveDpi = false;
            }
            else if (mode == DpiMode.ClassicFixedTtl5)
            {
                c.TlsFragmentation = true;
                c.TlsThreeWaySplit = false;
                c.ReverseOrderSplit = true;
                c.MidSniSplit = true;
                c.RandomizeSniSplit = true;
                c.FakeAutoTtl = false;
                c.FakeFixedTtl5 = true;
                c.FakeBadSeq = false;
                c.FakeWrongChecksum = false;
                c.FakeNoAck = false;
                c.FakeDynamicTls = true;
                c.FakeBurst2x = false;
                c.HttpHostTamper = false;
                c.HttpFragmentation = true;
                c.BlockPassiveDpi = false;
            }
            else if (mode == DpiMode.SuperonlineBadSeq)
            {
                c.TlsFragmentation = true;
                c.TlsThreeWaySplit = true;
                c.ReverseOrderSplit = true;
                c.MidSniSplit = true;
                c.RandomizeSniSplit = true;
                c.FakeAutoTtl = false;
                c.FakeFixedTtl5 = false;
                c.FakeBadSeq = true;
                c.FakeWrongChecksum = true;
                c.FakeNoAck = true;
                c.FakeDynamicTls = true;
                c.FakeBurst2x = false;
                c.HttpHostTamper = true;
                c.HttpFragmentation = true;
                c.BlockPassiveDpi = false;
            }
            return c;
        }
    }

    public sealed class DpiEngineConfig
    {
        public DpiMode Mode { get; set; }
        public string DnsIpv4 { get; set; }
        public ushort DnsPort { get; set; }
        public string BlacklistFilePath { get; set; }
        public string[] InlineDomainList { get; set; }
        public bool PrewarmDnsOnStart { get; set; }
        public bool BlockIpv6Dns { get; set; }
        public bool EnableDiscordRtcFix { get; set; }
        public bool SplitAtMidSni { get; set; }
        public bool RandomizeSniSplit { get; set; }
        public bool BlockQuicInitial { get; set; }
        public bool UseDohProxy { get; set; }
        public string DohEndpointUrl { get; set; }
        public bool EnableDohFailover { get; set; }
        public bool DynamicFakeTls { get; set; }
        public bool FakeNoAck { get; set; }
        public bool EnableWhitelist { get; set; }
        public string ExcludeListFilePath { get; set; }
        public bool EnableDiscordMultiDesync { get; set; }
        public bool OnlyListedDomains { get; set; }
        public CustomBypassOptions CustomOptions { get; set; }

        public DpiEngineConfig()
        {
            Mode = DpiMode.ZeroStutterAutoTtl;
            DnsIpv4 = "1.1.1.1";
            DnsPort = 53;
            BlacklistFilePath = null;
            InlineDomainList = null;
            PrewarmDnsOnStart = true;
            BlockIpv6Dns = true;
            EnableDiscordRtcFix = true;
            SplitAtMidSni = true;
            RandomizeSniSplit = true;
            BlockQuicInitial = true;
            UseDohProxy = false;
            DohEndpointUrl = "https://1.1.1.1/dns-query";
            EnableDohFailover = true;
            DynamicFakeTls = true;
            FakeNoAck = false;
            EnableWhitelist = true;
            ExcludeListFilePath = null;
            EnableDiscordMultiDesync = true;
            CustomOptions = new CustomBypassOptions();
        }
    }

    public sealed class DpiStatsSnapshot
    {
        public bool IsRunning { get; set; }
        public long TlsHandshakesFragmented { get; set; }
        public long HttpRequestsFragmented { get; set; }
        public long FakePacketsSent { get; set; }
        public long DnsQueriesRedirected { get; set; }
        public long Ipv6DnsBlocked { get; set; }
        public long DiscordVoiceDesyncs { get; set; }
        public long QuicInitialsBlocked { get; set; }
        public long TotalPacketsProcessed { get; set; }
        public long TotalBytesProcessed { get; set; }
        public long DohFailoverSwitches { get; set; }
        public long WhitelistedBypassCount { get; set; }
        public long TcpRetransmissions { get; set; }
        public long BlockedRemoteServerPackets { get; set; }
        public string ActiveDohEndpoint { get; set; }
        public string LastSniDomain { get; set; }
        public DateTime StartTimeUtc { get; set; }
    }

    public sealed class DpiEngine : IDisposable
    {
        private const int MaxPacketSize = 65536;
        private const int FakeBufferSize = 2048;
        private const int AutoTtlA1 = 2;
        private const int AutoTtlA2 = 4;
        private const int AutoTtlMax = 6;
        private const int AutoTtlMinDistance = 4;
        private const byte AutoTtlFallback = 3;

        // Source ports registered by NetworkTools DNS benchmark so live tests bypass DNS redirection.
        // int[] + Volatile read/write: written by benchmark worker threads, read by the packet loop thread.
        private static readonly int[] BypassDnsSrcPorts = new int[65536];

        public static void SetBypassDnsSourcePort(ushort localPort, bool bypass)
        {
            Volatile.Write(ref BypassDnsSrcPorts[localPort], bypass ? 1 : 0);
        }

        private static bool IsBypassDnsSourcePort(ushort localPort)
        {
            return Volatile.Read(ref BypassDnsSrcPorts[localPort]) != 0;
        }

        // DoH worker concurrency cap and dead-endpoint cooldown (prevents ThreadPool starvation on blocked DoH endpoints)
        private const int MaxDohInFlight = 64;
        private const int DohEndpointCooldownMs = 15000;

        private static readonly string[] CaptivePortalDomains = new string[]
        {
            "msftconnecttest.com",
            "connectivitycheck.gstatic.com",
            "captive.apple.com",
            "nmcheck.gnome.org",
            "detectportal.firefox.com"
        };

        private static readonly byte[] FakeHttpPayload = Encoding.ASCII.GetBytes(
            "GET / HTTP/1.1\r\n" +
            "Host: www.w3.org\r\n" +
            "User-Agent: curl/7.65.3\r\n" +
            "Accept: */*\r\n" +
            "Accept-Encoding: deflate, gzip, br\r\n" +
            "\r\n");

        private static readonly byte[] FakeTlsPayload = BuildFakeTlsClientHello("www.w3.org");

        private static readonly string[] DynamicFakeSniHosts = new string[]
        {
            "www.microsoft.com",
            "update.googleapis.com",
            "cloudflare.com",
            "cdn.jsdelivr.net",
            "www.apple.com",
            "ajax.googleapis.com",
            "assets.github.com",
            "www.w3.org"
        };

        private static readonly byte[] HttpPrefixGet = Encoding.ASCII.GetBytes("GET ");
        private static readonly byte[] HttpPrefixPost = Encoding.ASCII.GetBytes("POST ");
        private static readonly byte[] HttpPrefixHead = Encoding.ASCII.GetBytes("HEAD ");
        private static readonly byte[] HttpPrefixPut = Encoding.ASCII.GetBytes("PUT ");
        private static readonly byte[] HttpPrefixDelete = Encoding.ASCII.GetBytes("DELETE ");
        private static readonly byte[] HttpPrefixOptions = Encoding.ASCII.GetBytes("OPTIONS ");
        private static readonly byte[] HttpPrefixConnect = Encoding.ASCII.GetBytes("CONNECT ");
        private static readonly byte[] Http302V11 = Encoding.ASCII.GetBytes("HTTP/1.1 302 ");
        private static readonly byte[] Http302V10 = Encoding.ASCII.GetBytes("HTTP/1.0 302 ");
        private static readonly byte[] LocationHttpPrefix = Encoding.ASCII.GetBytes("location:");
        private static readonly byte[] HttpSchemeBytes = Encoding.ASCII.GetBytes("http://");

        public static readonly string[] DohFailoverPool = new string[]
        {
            "https://1.1.1.1/dns-query",
            "https://94.140.14.140/dns-query",
            "https://8.8.8.8/dns-query",
            "https://208.67.222.222/dns-query",
            "https://1.0.0.1/dns-query"
        };

        private static readonly uint[] DohFailoverPoolIpv4s = BuildDohPoolIpv4s();

        private static uint[] BuildDohPoolIpv4s()
        {
            uint[] ips = new uint[DohFailoverPool.Length];
            for (int i = 0; i < DohFailoverPool.Length; i++)
            {
                string host;
                uint ipUint;
                TryParseDohHostAndIp(DohFailoverPool[i], out host, out ipUint);
                ips[i] = ipUint;
            }
            return ips;
        }

        public static string NormalizeDohEndpointUrl(string rawUrl)
        {
            if (string.IsNullOrEmpty(rawUrl))
            {
                return "https://1.1.1.1/dns-query";
            }

            string trimmed = rawUrl.Trim();
            if (trimmed.Length == 0)
            {
                return "https://1.1.1.1/dns-query";
            }

            if (string.Equals(trimmed, "https://dns.quad9.net/dns-query", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "https://9.9.9.9/dns-query", StringComparison.OrdinalIgnoreCase))
            {
                return "https://208.67.222.222/dns-query";
            }
            if (string.Equals(trimmed, "https://dns.adguard-dns.com/dns-query", StringComparison.OrdinalIgnoreCase))
            {
                return "https://94.140.14.140/dns-query";
            }
            if (string.Equals(trimmed, "https://dns.google/dns-query", StringComparison.OrdinalIgnoreCase))
            {
                return "https://8.8.8.8/dns-query";
            }
            return trimmed;
        }

        private sealed class CachedDns
        {
            public readonly byte[] ResponseBytes;
            public readonly DateTime ExpiresUtc;

            public CachedDns(byte[] responseBytes, DateTime expiresUtc)
            {
                ResponseBytes = responseBytes;
                ExpiresUtc = expiresUtc;
            }
        }

        private readonly object _lifecycleLock = new object();
        private readonly object _stateLock = new object();
        private readonly object _dohSendLock = new object();
        private readonly object _dohFailoverLock = new object();
        private readonly ConcurrentDictionary<string, CachedDns> _dohCache = new ConcurrentDictionary<string, CachedDns>(StringComparer.Ordinal);
        private int _dohInFlight;
        private int _lastDohFallbackLogTick;
        private readonly ConcurrentDictionary<string, int> _dohEndpointCooldownUntil = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Single-thread owned packet tracking tables & PRNG state (no locking in packet hot path)
        private readonly uint[] _dnsOrigServerBySrcPort = new uint[65536];
        private readonly byte[] _serverTtlByClientPort = new byte[65536];
        private readonly ulong[] _retransKeys = new ulong[256];
        private readonly int[] _retransTicks = new int[256];
        private uint _rngState = 0x5EED1337u;

        // Pre-allocated buffers (zero heap allocation in steady-state packet loop)
        private readonly byte[] _packetBuffer = new byte[MaxPacketSize];
        private readonly byte[] _fakeBuffer = new byte[FakeBufferSize];
        private readonly byte[] _frag2Buffer = new byte[MaxPacketSize];

        private volatile IntPtr _handle = NativeWinDivert.INVALID_HANDLE_VALUE;
        private Thread _workerThread;

        // Set when Stop() could not join the worker within the timeout: the stale worker closes the orphaned
        // handle itself on exit (never closed while it may still be in use), and Start() refuses to reuse the
        // shared packet buffers until that worker has fully exited.
        private Thread _drainingWorker;
        private IntPtr _orphanedHandle;
        private volatile bool _stopRequested;
        private volatile bool _isRunning;
        private bool _disposed;

        private DpiMode _activeMode = DpiMode.ZeroStutterAutoTtl;
        private uint _targetDnsIpUint;
        private ushort _targetDnsPort = 53;
        private bool _blockIpv6Dns = true;
        private bool _enableDiscordRtcFix = true;
        private bool _splitAtMidSni = true;
        private bool _randomSplit = true;
        private bool _blockQuicInitial = true;
        private volatile bool _useDohProxy;
        private bool _enableDohFailover = true;
        private bool _dynamicFakeTls = true;
        private bool _enableWhitelist = true;
        private bool _enableDiscordMultiDesync = true;
        private bool _blockPassiveDpi = false;
        private bool _fakeNoAck = false;
        private bool _hasIpv4DefaultGateway = true;
        private uint[] _physicalIpv4Gateways;
        private CustomBypassOptions _customOptions = new CustomBypassOptions();
        private string _dohEndpointUrl = "https://1.1.1.1/dns-query";
        private volatile string _activeDohUrl = "https://1.1.1.1/dns-query";
        private uint _configuredDohIpUint;
        private volatile uint _activeDohIpUint;
        private volatile string _activeDohHost;
        private volatile string _dohBootstrapHost;
        private int _lastQuicLogTick;
        private byte[][] _dynamicFakeTlsPool;
        private volatile HashSet<string> _allowedDomains;
        private volatile HashSet<string> _excludeDomains;

        public volatile bool SuppressVerbosePacketLogs;
        public volatile bool BlockNonEuRobloxServers;
        public volatile bool OnlyListedDomains;

        private long _tlsHandshakesFragmented;
        private long _httpRequestsFragmented;
        private long _fakePacketsSent;
        private long _dnsQueriesRedirected;
        private long _ipv6DnsQueriesBlocked;
        private long _discordVoiceDesyncs;
        private long _quicInitialsBlocked;
        private long _totalPacketsProcessed;
        private long _totalBytesProcessed;
        private long _dohFailoverSwitches;
        private long _whitelistedBypassCount;
        private long _tcpRetransmissions;
        private long _blockedRemoteServerPackets;
        private volatile string _lastSniDomain;
        private DateTime _startTimeUtc = DateTime.MinValue;

        public DpiEngine()
        {
            _dynamicFakeTlsPool = BuildDynamicFakeTlsPool(0x5EED1337u);
        }

        public event Action<string> OnLog;
        public event Action<string> OnSniDetected;
        public event Action<string> OnEngineFaulted;

        public bool IsRunning
        {
            get { return _isRunning; }
        }

        public long BlockedRemoteServerPackets
        {
            get { return Interlocked.Read(ref _blockedRemoteServerPackets); }
        }

        public static bool TestFilterCompilation(string dnsIpv4, out string error)
        {
            return TestFilterCompilation(dnsIpv4, 53, true, true, true, out error);
        }

        public static bool TestFilterCompilation(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            out string error)
        {
            return TestFilterCompilation(dnsIpv4, dnsPort, blockIpv6Dns, enableDiscordRtcFix, true, out error);
        }

        public static bool TestFilterCompilation(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            bool blockQuicInitial,
            out string error)
        {
            return TestFilterCompilation(dnsIpv4, dnsPort, blockIpv6Dns, enableDiscordRtcFix, blockQuicInitial, false, out error);
        }

        public static bool TestFilterCompilation(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            bool blockQuicInitial,
            bool blockNonEuRobloxServers,
            out string error)
        {
            string filter = BuildFilterString(dnsIpv4, dnsPort, blockIpv6Dns, enableDiscordRtcFix, blockQuicInitial, blockNonEuRobloxServers, out error);
            if (filter == null)
            {
                return false;
            }

            try
            {
                byte[] obj = new byte[8192];
                IntPtr errPtr;
                uint errPos;
                bool ok = NativeWinDivert.WinDivertHelperCompileFilter(
                    filter,
                    NativeWinDivert.WINDIVERT_LAYER_NETWORK,
                    obj,
                    (uint)obj.Length,
                    out errPtr,
                    out errPos);

                if (!ok)
                {
                    string errText = errPtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(errPtr) : "Unknown filter compile error";
                    error = string.Format("WinDivert filtre derleme hatası (konum {0}): {1}", errPos, errText);
                    return false;
                }

                error = null;
                return true;
            }
            catch (DllNotFoundException)
            {
                error = "WinDivert.dll bulunamadı. Lütfen WinDivert.dll dosyasını uygulama klasörüne yerleştirin.";
                return false;
            }
            catch (Exception ex)
            {
                error = string.Format("Filtre doğrulama hatası: {0}", ex.Message);
                return false;
            }
        }

        public bool Start(DpiEngineConfig config, out string errorMessage)
        {
            errorMessage = null;

            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    errorMessage = "DPI motoru nesnesi kapatılmış (disposed).";
                    return false;
                }

                if (_isRunning)
                {
                    errorMessage = "DPI motoru zaten çalışıyor.";
                    return false;
                }

                Thread draining = _drainingWorker;
                if (draining != null)
                {
                    if (draining.IsAlive && !draining.Join(3000))
                    {
                        errorMessage = "Önceki DPI motoru iş parçacığı hâlâ kapanıyor. Lütfen birkaç saniye sonra tekrar deneyin.";
                        return false;
                    }
                    _drainingWorker = null;
                }

                // Clean up any stale worker/handle left behind if a previous PacketLoop exited unexpectedly on its own.
                Thread staleWorker = _workerThread;
                if (staleWorker != null)
                {
                    if (staleWorker.IsAlive && !staleWorker.Join(3000))
                    {
                        errorMessage = "Önceki DPI motoru iş parçacığı hâlâ kapanıyor. Lütfen birkaç saniye sonra tekrar deneyin.";
                        return false;
                    }
                    _workerThread = null;
                }

                IntPtr staleHandle;
                lock (_dohSendLock)
                {
                    staleHandle = _handle;
                    _handle = NativeWinDivert.INVALID_HANDLE_VALUE;
                }
                if (staleHandle != IntPtr.Zero && staleHandle != NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    TryCloseWinDivertHandle(staleHandle);
                }

                DpiEngineConfig effective = config != null ? config : new DpiEngineConfig();
                string dnsStr = string.IsNullOrEmpty(effective.DnsIpv4) ? "1.1.1.1" : effective.DnsIpv4.Trim();
                ushort dnsPort = effective.DnsPort == 0 ? (ushort)53 : effective.DnsPort;

                IPAddress dnsAddr;
                if (!IPAddress.TryParse(dnsStr, out dnsAddr) || dnsAddr.AddressFamily != AddressFamily.InterNetwork)
                {
                    errorMessage = string.Format("Geçersiz DNS IPv4 adresi: {0}", dnsStr);
                    return false;
                }

                byte[] dnsBytes = dnsAddr.GetAddressBytes();
                _targetDnsIpUint = ((uint)dnsBytes[0] << 24) | ((uint)dnsBytes[1] << 16) | ((uint)dnsBytes[2] << 8) | dnsBytes[3];
                _targetDnsPort = dnsPort;
                _activeMode = effective.Mode;
                _customOptions = effective.CustomOptions != null ? effective.CustomOptions.Clone() : new CustomBypassOptions();
                if (_activeMode == DpiMode.Custom)
                {
                    _blockIpv6Dns = _customOptions.BlockIpv6Dns;
                    _enableDiscordRtcFix = _customOptions.DiscordRtcDesync;
                    _enableDiscordMultiDesync = _customOptions.DiscordMultiDesync;
                    _splitAtMidSni = _customOptions.MidSniSplit;
                    _randomSplit = _customOptions.RandomizeSniSplit;
                    _blockQuicInitial = _customOptions.BlockQuic;
                    _dynamicFakeTls = _customOptions.FakeDynamicTls;
                    _blockPassiveDpi = _customOptions.BlockPassiveDpi;
                    _fakeNoAck = _customOptions.FakeNoAck;
                }
                else
                {
                    _blockIpv6Dns = effective.BlockIpv6Dns;
                    _enableDiscordRtcFix = effective.EnableDiscordRtcFix;
                    _splitAtMidSni = effective.SplitAtMidSni;
                    _randomSplit = effective.RandomizeSniSplit;
                    _blockQuicInitial = effective.BlockQuicInitial;
                    _dynamicFakeTls = effective.DynamicFakeTls;
                    _enableDiscordMultiDesync = effective.EnableDiscordMultiDesync;
                    _blockPassiveDpi = false;
                    _fakeNoAck = (_activeMode == DpiMode.SuperonlineBadSeq) ? true : effective.FakeNoAck;
                }
                bool hasIpv4Gateway;
                _physicalIpv4Gateways = DetectLocalIpv4Gateways(out hasIpv4Gateway);
                _hasIpv4DefaultGateway = hasIpv4Gateway;
                if (_blockIpv6Dns && !_hasIpv4DefaultGateway)
                {
                    _blockIpv6Dns = false;
                    RaiseLog("[UYARI] IPv4 ağ geçidi bulunamadı (yalnızca IPv6 ağ) -> IPv6 DNS engelleme devre dışı bırakıldı.");
                }
                _useDohProxy = effective.UseDohProxy;
                _enableDohFailover = effective.EnableDohFailover;
                _enableWhitelist = effective.EnableWhitelist;
                _dohEndpointUrl = NormalizeDohEndpointUrl(effective.DohEndpointUrl);
                _activeDohUrl = _dohEndpointUrl;
                string parsedDohHost;
                uint parsedDohIp;
                TryParseDohHostAndIp(_dohEndpointUrl, out parsedDohHost, out parsedDohIp);
                _configuredDohIpUint = parsedDohIp;
                _activeDohIpUint = parsedDohIp;
                _activeDohHost = parsedDohHost;
                _dohBootstrapHost = null;
                _dohEndpointCooldownUntil.Clear();
                Volatile.Write(ref _lastDohFallbackLogTick, 0);
                _rngState = unchecked((uint)Environment.TickCount) | 1u;
                _dynamicFakeTlsPool = BuildDynamicFakeTlsPool(_rngState);

                if (_useDohProxy)
                {
                    Uri dohUri;
                    if (!Uri.TryCreate(_dohEndpointUrl, UriKind.Absolute, out dohUri) ||
                        !string.Equals(dohUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    {
                        errorMessage = "Geçersiz DoH HTTPS adresi.";
                        return false;
                    }

                    PruneExpiredDohCache();
                    try
                    {
                        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    }
                    catch
                    {
                    }
                    try
                    {
                        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288;
                    }
                    catch
                    {
                    }

                    ConfigureDohServicePoint(dohUri);
                    if (_enableDohFailover)
                    {
                        for (int i = 0; i < DohFailoverPool.Length; i++)
                        {
                            Uri poolUri;
                            if (Uri.TryCreate(DohFailoverPool[i], UriKind.Absolute, out poolUri))
                            {
                                ConfigureDohServicePoint(poolUri);
                            }
                        }
                    }

                    if (dohUri.HostNameType == UriHostNameType.Dns)
                    {
                        _dohBootstrapHost = dohUri.Host.TrimEnd('.').ToLowerInvariant();
                        NetworkTools.FlushDnsCacheFast();
                        try
                        {
                            Dns.GetHostAddresses(dohUri.Host);
                        }
                        catch
                        {
                        }
                    }
                }

                // Load domain filter list (inline list takes priority over file path)
                OnlyListedDomains = effective.OnlyListedDomains;
                bool requireDomainList = (_activeMode == DpiMode.FilteredRobloxDiscord || OnlyListedDomains);
                HashSet<string> domainSet = null;
                if (effective.InlineDomainList != null && effective.InlineDomainList.Length > 0)
                {
                    domainSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < effective.InlineDomainList.Length; i++)
                    {
                        string d = effective.InlineDomainList[i];
                        if (!string.IsNullOrEmpty(d))
                        {
                            int commentIdx = d.IndexOf('#');
                            if (commentIdx >= 0)
                            {
                                d = d.Substring(0, commentIdx);
                            }
                            d = d.Trim().TrimStart('*').Trim('.').ToLowerInvariant();
                            if (d.Length > 0)
                            {
                                domainSet.Add(d);
                            }
                        }
                    }
                    if (domainSet.Count > 0 && requireDomainList)
                    {
                        RaiseLog(string.Format("[BİLGİ] Hedef kapsam listesi yüklendi ({0} alan adı).", domainSet.Count));
                    }
                }
                else
                {
                    string blacklistPath = effective.BlacklistFilePath;
                    if (string.IsNullOrEmpty(blacklistPath) || !File.Exists(blacklistPath))
                    {
                        string fallback = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lists", "roblox_discord_only.txt");
                        if (File.Exists(fallback))
                        {
                            blacklistPath = fallback;
                        }
                    }

                    if (!string.IsNullOrEmpty(blacklistPath) && File.Exists(blacklistPath))
                    {
                        string loadError;
                        domainSet = LoadDomainSet(blacklistPath, out loadError);
                        if (requireDomainList && (domainSet == null || domainSet.Count == 0))
                        {
                            errorMessage = string.IsNullOrEmpty(loadError)
                                ? "Alan adı listesi boş veya okunamadı."
                                : loadError;
                            return false;
                        }

                        if (domainSet != null && domainSet.Count > 0 && requireDomainList)
                        {
                            RaiseLog(string.Format("[BİLGİ] Filtre listesi yüklendi ({0} alan adı): {1}", domainSet.Count, Path.GetFileName(blacklistPath)));
                        }
                    }
                    else if (requireDomainList)
                    {
                        errorMessage = string.Format("Filtreli mod için alan adı listesi bulunamadı: {0}", blacklistPath ?? "(boş yol)");
                        return false;
                    }
                }
                _allowedDomains = domainSet;

                // Load domain exclusion / whitelist (all DPI modes)
                if (_enableWhitelist)
                {
                    string excludePath = ResolveExcludeListPath(effective.ExcludeListFilePath);
                    ReloadExcludeList(excludePath);
                }
                else
                {
                    _excludeDomains = null;
                }

                // Verify WinDivert files exist next to executable/base directory
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string dllPath = Path.Combine(baseDir, "WinDivert.dll");
                string sysPath = Path.Combine(baseDir, "WinDivert64.sys");
                if (!File.Exists(dllPath) || !File.Exists(sysPath))
                {
                    errorMessage = string.Format(
                        "WinDivert sürücü dosyaları bulunamadı ({0} veya {1} eksik).",
                        dllPath,
                        sysPath);
                    return false;
                }
                if ((File.GetAttributes(dllPath) & FileAttributes.ReparsePoint) != 0 ||
                    (File.GetAttributes(sysPath) & FileAttributes.ReparsePoint) != 0)
                {
                    errorMessage = "WinDivert sürücü dosyaları sembolik bağlantı (reparse point) olamaz.";
                    return false;
                }

                // Build and pre-compile WinDivert filter
                bool blockNonEuRoblox = BlockNonEuRobloxServers;
                string filterError;
                string filter = BuildFilterString(
                    dnsAddr.ToString(),
                    dnsPort,
                    _blockIpv6Dns,
                    _enableDiscordRtcFix,
                    _blockQuicInitial,
                    blockNonEuRoblox,
                    out filterError);
                if (filter == null)
                {
                    errorMessage = filterError;
                    return false;
                }

                if (!TestFilterCompilation(
                    dnsAddr.ToString(),
                    dnsPort,
                    _blockIpv6Dns,
                    _enableDiscordRtcFix,
                    _blockQuicInitial,
                    blockNonEuRoblox,
                    out filterError))
                {
                    errorMessage = filterError;
                    return false;
                }

                // Stop any legacy GoodbyeDPI service or process before opening WinDivert
                StopLegacyGoodbyeDpi();

                // Reset tracking arrays and counters
                Array.Clear(_dnsOrigServerBySrcPort, 0, _dnsOrigServerBySrcPort.Length);
                Array.Clear(_serverTtlByClientPort, 0, _serverTtlByClientPort.Length);
                Array.Clear(_retransKeys, 0, _retransKeys.Length);
                Array.Clear(_retransTicks, 0, _retransTicks.Length);
                ResetStats();

                // Open WinDivert handle (retry once after driver reset if stale handle/service blocks)
                IntPtr handle = IntPtr.Zero;
                int win32Err = 0;
                try
                {
                    handle = NativeWinDivert.WinDivertOpen(filter, NativeWinDivert.WINDIVERT_LAYER_NETWORK, 0, 0);
                    if (handle == IntPtr.Zero || handle == NativeWinDivert.INVALID_HANDLE_VALUE)
                    {
                        win32Err = Marshal.GetLastWin32Error();
                    }
                }
                catch (Exception ex)
                {
                    errorMessage = string.Format("WinDivertOpen çağrısı başarısız: {0}", ex.Message);
                    return false;
                }

                if (handle == IntPtr.Zero || handle == NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    TryStopDriverService("WinDivert");
                    TryStopDriverService("WinDivert14");
                    Thread.Sleep(500);

                    try
                    {
                        handle = NativeWinDivert.WinDivertOpen(filter, NativeWinDivert.WINDIVERT_LAYER_NETWORK, 0, 0);
                        if (handle == IntPtr.Zero || handle == NativeWinDivert.INVALID_HANDLE_VALUE)
                        {
                            win32Err = Marshal.GetLastWin32Error();
                        }
                    }
                    catch (Exception ex)
                    {
                        errorMessage = string.Format("WinDivertOpen çağrısı başarısız: {0}", ex.Message);
                        return false;
                    }
                }

                if (handle == IntPtr.Zero || handle == NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    errorMessage = FormatWinDivertOpenError(win32Err);
                    ErrorLogger.Error("DpiEngine.Start", "WinDivertOpen başarısız (Win32=" + win32Err + "): " + errorMessage);
                    return false;
                }

                // Tune kernel queue parameters for bursts (safe if ignored)
                try
                {
                    NativeWinDivert.WinDivertSetParam(handle, NativeWinDivert.WINDIVERT_PARAM_QUEUE_LENGTH, 8192);
                    NativeWinDivert.WinDivertSetParam(handle, NativeWinDivert.WINDIVERT_PARAM_QUEUE_TIME, 2000);
                    NativeWinDivert.WinDivertSetParam(handle, NativeWinDivert.WINDIVERT_PARAM_QUEUE_SIZE, 8 * 1024 * 1024);
                }
                catch
                {
                }

                _handle = handle;
                _stopRequested = false;
                _isRunning = true;
                lock (_stateLock)
                {
                    _startTimeUtc = DateTime.UtcNow;
                }

                try
                {
                    _workerThread = new Thread(PacketLoop);
                    _workerThread.Name = "SandDPI_WinDivertLoop";
                    _workerThread.IsBackground = true;
                    _workerThread.Priority = ThreadPriority.AboveNormal;
                    _workerThread.Start();
                }
                catch (Exception ex)
                {
                    _isRunning = false;
                    _workerThread = null;
                    lock (_dohSendLock)
                    {
                        _handle = NativeWinDivert.INVALID_HANDLE_VALUE;
                    }
                    TryCloseWinDivertHandle(handle);
                    lock (_stateLock)
                    {
                        _startTimeUtc = DateTime.MinValue;
                    }
                    errorMessage = string.Format("DPI iş parçacığı başlatılamadı: {0}", ex.Message);
                    return false;
                }

                RaiseLog(string.Format(
                    "[MOTOR] Başlatıldı -> Mod: {0} | DNS: {1}:{2} | Mid-SNI: {3} | Dinamik-SNI: {4} | Sahte-TLS: {5} | Whitelist: {6} | IPv6-DNS: {7} | RTC: {8} | QUIC: {9} | DoH: {10} | DoH-Yedek: {11}",
                    _activeMode,
                    dnsAddr,
                    dnsPort,
                    _splitAtMidSni ? "Açık" : "Kapalı",
                    (_splitAtMidSni && _randomSplit) ? "Açık" : "Kapalı",
                    _dynamicFakeTls ? "Dinamik" : "Sabit",
                    _enableWhitelist ? "Açık" : "Kapalı",
                    _blockIpv6Dns ? "Engelli" : "Açık",
                    _enableDiscordRtcFix ? (_enableDiscordMultiDesync ? "2x-Desync" : "Açık") : "Kapalı",
                    _blockQuicInitial ? "Engelli" : "Açık",
                    _useDohProxy ? "Açık" : "Kapalı",
                    (_useDohProxy && _enableDohFailover) ? "Açık" : "Kapalı"));

                // Flush DNS cache so stale ISP-poisoned entries are cleared immediately (preserve bootstrap host if custom DoH hostname used)
                if (_dohBootstrapHost == null)
                {
                    NetworkTools.FlushDnsCache(RaiseLog);
                }

                if (effective.PrewarmDnsOnStart)
                {
                    NetworkTools.PrewarmRobloxDnsAsync(string.Format("{0}:{1}", dnsAddr, dnsPort), _useDohProxy, RaiseLog);
                }

                return true;
            }
        }

        public void Stop()
        {
            lock (_lifecycleLock)
            {
                if (!_isRunning && _handle == NativeWinDivert.INVALID_HANDLE_VALUE && _workerThread == null)
                {
                    return;
                }

                _stopRequested = true;

                IntPtr h = _handle;
                if (h != IntPtr.Zero && h != NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    try
                    {
                        NativeWinDivert.WinDivertShutdown(h, NativeWinDivert.WINDIVERT_SHUTDOWN_BOTH);
                    }
                    catch
                    {
                    }
                }

                Thread t = _workerThread;
                bool workerExited = true;
                if (t != null && t.IsAlive)
                {
                    workerExited = t.Join(3000);
                }
                _workerThread = null;

                _isRunning = false;

                // Publish the invalid handle first (under the DoH send lock) so no DoH worker or packet loop
                // iteration can pick up the old handle value after this point, and avoid double-closing if
                // PacketLoop already closed it on an unexpected fault exit.
                IntPtr handleToClose;
                lock (_dohSendLock)
                {
                    handleToClose = _handle;
                    _handle = NativeWinDivert.INVALID_HANDLE_VALUE;
                }

                if (handleToClose != IntPtr.Zero && handleToClose != NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    if (workerExited)
                    {
                        TryCloseWinDivertHandle(handleToClose);
                    }
                    else
                    {
                        // Worker is still draining (e.g. blocked in a log subscriber): hand handle ownership to it
                        // so the handle is never closed (and its value recycled) while the worker may still use it.
                        _drainingWorker = t;
                        Interlocked.Exchange(ref _orphanedHandle, handleToClose);
                        if (!t.IsAlive)
                        {
                            TryCloseWinDivertHandle(Interlocked.Exchange(ref _orphanedHandle, IntPtr.Zero));
                        }
                        RaiseLog("[UYARI] DPI iş parçacığı zamanında kapanmadı; WinDivert tutamacı iş parçacığı çıkınca kapatılacak.");
                    }
                }
                PruneExpiredDohCache();

                lock (_stateLock)
                {
                    _startTimeUtc = DateTime.MinValue;
                }

                RaiseLog("[MOTOR] Durduruldu ve WinDivert tutamacı kapatıldı.");
            }
        }

        public DpiStatsSnapshot GetSnapshot()
        {
            DpiStatsSnapshot snap = new DpiStatsSnapshot();
            snap.IsRunning = _isRunning;
            snap.TlsHandshakesFragmented = Interlocked.Read(ref _tlsHandshakesFragmented);
            snap.HttpRequestsFragmented = Interlocked.Read(ref _httpRequestsFragmented);
            snap.FakePacketsSent = Interlocked.Read(ref _fakePacketsSent);
            snap.DnsQueriesRedirected = Interlocked.Read(ref _dnsQueriesRedirected);
            snap.Ipv6DnsBlocked = Interlocked.Read(ref _ipv6DnsQueriesBlocked);
            snap.DiscordVoiceDesyncs = Interlocked.Read(ref _discordVoiceDesyncs);
            snap.QuicInitialsBlocked = Interlocked.Read(ref _quicInitialsBlocked);
            snap.TotalPacketsProcessed = Interlocked.Read(ref _totalPacketsProcessed);
            snap.TotalBytesProcessed = Interlocked.Read(ref _totalBytesProcessed);
            snap.DohFailoverSwitches = Interlocked.Read(ref _dohFailoverSwitches);
            snap.WhitelistedBypassCount = Interlocked.Read(ref _whitelistedBypassCount);
            snap.TcpRetransmissions = Interlocked.Read(ref _tcpRetransmissions);
            snap.BlockedRemoteServerPackets = Interlocked.Read(ref _blockedRemoteServerPackets);
            string activeDoh = _activeDohUrl;
            snap.ActiveDohEndpoint = _useDohProxy ? (activeDoh ?? string.Empty) : string.Empty;

            snap.LastSniDomain = _lastSniDomain;
            lock (_stateLock)
            {
                snap.StartTimeUtc = _startTimeUtc;
            }
            return snap;
        }

        public void ClearDohCache()
        {
            try
            {
                _dohCache.Clear();
            }
            catch
            {
            }
        }

        private void PruneExpiredDohCache()
        {
            try
            {
                DateTime utcNow = DateTime.UtcNow;
                foreach (KeyValuePair<string, CachedDns> kv in _dohCache)
                {
                    if (kv.Value == null || kv.Value.ExpiresUtc <= utcNow)
                    {
                        CachedDns removed;
                        _dohCache.TryRemove(kv.Key, out removed);
                    }
                }
            }
            catch
            {
            }
        }

        public List<string> ExportDohCacheEntries(int maxEntries = 32)
        {
            List<string> result = new List<string>();
            if (maxEntries <= 0)
            {
                return result;
            }

            try
            {
                DateTime utcNow = DateTime.UtcNow;
                foreach (KeyValuePair<string, CachedDns> kv in _dohCache)
                {
                    if (result.Count >= maxEntries)
                    {
                        break;
                    }

                    CachedDns entry = kv.Value;
                    if (string.IsNullOrEmpty(kv.Key) ||
                        entry == null ||
                        entry.ResponseBytes == null ||
                        entry.ResponseBytes.Length < 12 ||
                        entry.ExpiresUtc <= utcNow)
                    {
                        continue;
                    }

                    if (kv.Key.IndexOf('|') >= 0 || kv.Key.IndexOf('\r') >= 0 || kv.Key.IndexOf('\n') >= 0)
                    {
                        continue;
                    }

                    result.Add(kv.Key + "|" + Convert.ToBase64String(entry.ResponseBytes));
                }
            }
            catch
            {
            }

            return result;
        }

        public int ImportDohCacheEntries(IEnumerable<string> entries, int bootTtlSeconds = 120)
        {
            if (entries == null)
            {
                return 0;
            }

            if (bootTtlSeconds < 30)
            {
                bootTtlSeconds = 30;
            }
            else if (bootTtlSeconds > 300)
            {
                bootTtlSeconds = 300;
            }

            DateTime expiresUtc = DateTime.UtcNow.AddSeconds(bootTtlSeconds);
            int imported = 0;

            foreach (string rawLine in entries)
            {
                if (string.IsNullOrEmpty(rawLine))
                {
                    continue;
                }

                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                int sepIdx = line.IndexOf('|');
                if (sepIdx <= 0 || sepIdx + 1 >= line.Length || line.IndexOf('|', sepIdx + 1) >= 0)
                {
                    continue;
                }

                string cacheKey = line.Substring(0, sepIdx).Trim();
                string b64 = line.Substring(sepIdx + 1).Trim();
                if (string.IsNullOrEmpty(cacheKey) || cacheKey.Length > 512 || string.IsNullOrEmpty(b64) || b64.Length > 87340)
                {
                    continue;
                }

                bool hasWhitespace = false;
                for (int i = 0; i < cacheKey.Length; i++)
                {
                    if (char.IsWhiteSpace(cacheKey[i]))
                    {
                        hasWhitespace = true;
                        break;
                    }
                }
                if (hasWhitespace)
                {
                    continue;
                }

                byte[] respBytes;
                try
                {
                    respBytes = Convert.FromBase64String(b64);
                }
                catch
                {
                    continue;
                }

                if (respBytes == null || respBytes.Length < 12 || respBytes.Length > 65500)
                {
                    continue;
                }

                // Require a valid DNS response packet (QR=1, RCODE=0) with a canonical Question key
                if ((respBytes[2] & 0x80) == 0 || (respBytes[3] & 0x0F) != 0)
                {
                    continue;
                }

                string canonicalKey = BuildDnsCacheKey(respBytes);
                if (string.IsNullOrEmpty(canonicalKey) ||
                    !string.Equals(canonicalKey, cacheKey, StringComparison.Ordinal))
                {
                    continue;
                }
                cacheKey = canonicalKey;

                if (_dohCache.Count >= 2047 && !_dohCache.ContainsKey(cacheKey))
                {
                    break;
                }

                _dohCache[cacheKey] = new CachedDns(respBytes, expiresUtc);
                imported++;
            }

            return imported;
        }

        public void ResetStats()
        {
            Interlocked.Exchange(ref _tlsHandshakesFragmented, 0);
            Interlocked.Exchange(ref _httpRequestsFragmented, 0);
            Interlocked.Exchange(ref _fakePacketsSent, 0);
            Interlocked.Exchange(ref _dnsQueriesRedirected, 0);
            Interlocked.Exchange(ref _ipv6DnsQueriesBlocked, 0);
            Interlocked.Exchange(ref _discordVoiceDesyncs, 0);
            Interlocked.Exchange(ref _quicInitialsBlocked, 0);
            Interlocked.Exchange(ref _totalPacketsProcessed, 0);
            Interlocked.Exchange(ref _totalBytesProcessed, 0);
            Interlocked.Exchange(ref _dohFailoverSwitches, 0);
            Interlocked.Exchange(ref _whitelistedBypassCount, 0);
            Interlocked.Exchange(ref _tcpRetransmissions, 0);
            Interlocked.Exchange(ref _blockedRemoteServerPackets, 0);

            _lastSniDomain = null;
            lock (_stateLock)
            {
                if (_isRunning)
                {
                    _startTimeUtc = DateTime.UtcNow;
                }
                else
                {
                    _startTimeUtc = DateTime.MinValue;
                }
            }
        }

        public void Dispose()
        {
            lock (_lifecycleLock)
            {
                if (_disposed)
                {
                    return;
                }
                Stop();
                ClearDohCache();
                _disposed = true;
            }
        }

        private void PacketLoop()
        {
            string faultReason = null;
            try
            {
                faultReason = PacketLoopCore();
            }
            catch (Exception ex)
            {
                faultReason = string.Format("DPI paket döngüsünde beklenmeyen hata: {0}", ex.Message);
                ErrorLogger.Error("DpiEngine.PacketLoop", faultReason, ex);
                RaiseLog("[HATA] " + faultReason);
            }
            finally
            {
                bool unexpectedExit = !_stopRequested;
                _isRunning = false;

                if (unexpectedExit)
                {
                    lock (_dohSendLock)
                    {
                        IntPtr currentHandle = _handle;
                        if (currentHandle != IntPtr.Zero && currentHandle != NativeWinDivert.INVALID_HANDLE_VALUE)
                        {
                            try
                            {
                                NativeWinDivert.WinDivertShutdown(currentHandle, NativeWinDivert.WINDIVERT_SHUTDOWN_BOTH);
                            }
                            catch
                            {
                            }
                            TryCloseWinDivertHandle(currentHandle);
                            _handle = IntPtr.Zero;
                        }
                    }
                }

                // If Stop() timed out waiting for this thread, it handed handle ownership to us: close it now.
                TryCloseWinDivertHandle(Interlocked.Exchange(ref _orphanedHandle, IntPtr.Zero));

                if (unexpectedExit)
                {
                    lock (_stateLock)
                    {
                        _startTimeUtc = DateTime.MinValue;
                    }
                    RaiseEngineFaulted(string.IsNullOrEmpty(faultReason)
                        ? "WinDivert paket döngüsü beklenmedik şekilde sonlandı."
                        : faultReason);
                }
            }
        }

        private string PacketLoopCore()
        {
            IntPtr handle = _handle;
            if (handle == IntPtr.Zero || handle == NativeWinDivert.INVALID_HANDLE_VALUE)
            {
                return null;
            }

            byte[] pkt = _packetBuffer;
            byte[] fakeBuf = _fakeBuffer;
            byte[] frag2Buf = _frag2Buffer;

            uint recvLen;
            uint sentLen;
            WINDIVERT_ADDRESS addr;

            while (!_stopRequested)
            {
                bool recvOk = NativeWinDivert.WinDivertRecv(handle, pkt, (uint)pkt.Length, out recvLen, out addr);
                if (!recvOk)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (_stopRequested)
                    {
                        return null;
                    }
                    if (err == 122)
                    {
                        continue;
                    }
                    if (err == 995 || err == 6 || err == 232)
                    {
                        string closedMsg = string.Format("WinDivert tutamacı beklenmedik şekilde kapatıldı (Win32 {0}).", err);
                        ErrorLogger.Error("DpiEngine.PacketLoop", closedMsg);
                        RaiseLog("[UYARI] " + closedMsg);
                        return closedMsg;
                    }
                    string recvErrMsg = string.Format("[UYARI] WinDivertRecv hatası (Win32 {0}). Döngü sonlandırılıyor.", err);
                    ErrorLogger.Error("DpiEngine.PacketLoop", recvErrMsg);
                    RaiseLog(recvErrMsg);
                    return recvErrMsg;
                }

                Interlocked.Increment(ref _totalPacketsProcessed);
                Interlocked.Add(ref _totalBytesProcessed, (long)recvLen);

                if (recvLen < 1)
                {
                    continue;
                }

                int ipVersion = pkt[0] >> 4;
                if (ipVersion == 6)
                {
                    if (recvLen >= 40)
                    {
                        if (_blockIpv6Dns &&
                            _hasIpv4DefaultGateway &&
                            addr.IsOutbound)
                        {
                            int v6UdpOffset;
                            int v6DnsOffset;
                            int v6DnsLen;
                            if (TryLocateIpv6UdpDnsPayload(pkt, recvLen, out v6UdpOffset, out v6DnsOffset, out v6DnsLen))
                            {
                                InjectIpv6DnsRefusedInline(handle, pkt, fakeBuf, v6UdpOffset, v6DnsOffset, v6DnsLen, ref addr);
                                Interlocked.Increment(ref _ipv6DnsQueriesBlocked);
                                continue;
                            }
                        }

                        byte nextHdr = pkt[6];
                        int ipv6PayloadLen = ReadUInt16BE(pkt, 4);
                        int ipv6TotalLen = 40 + ipv6PayloadLen;
                        if (ipv6TotalLen <= recvLen)
                        {
                            // IPv6 QUIC (UDP 443) Initial packet blocking
                            if (nextHdr == 17 && addr.IsOutbound && _blockQuicInitial && ipv6TotalLen >= 48)
                            {
                                ushort v6DstPort = ReadUInt16BE(pkt, 42);
                                if (v6DstPort == 443 && IsQuicInitialPacket(pkt, 48, ipv6TotalLen - 48))
                                {
                                    Interlocked.Increment(ref _quicInitialsBlocked);
                                    continue;
                                }
                            }

                            // IPv6 TCP 80/443 DPI bypass (TLS ClientHello, HTTP, SYN+ACK AutoTTL)
                            if (nextHdr == 6 && ipv6TotalLen >= 60)
                            {
                                HandleTcpPacket(handle, pkt, fakeBuf, frag2Buf, recvLen, 40, ipv6TotalLen, addr.IsOutbound, true, ref addr);
                                continue;
                            }
                        }
                    }

                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    continue;
                }

                if (recvLen < 20 || ipVersion != 4)
                {
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    continue;
                }

                int ipHdrLen = (pkt[0] & 0x0F) * 4;
                if (ipHdrLen < 20 || ipHdrLen > recvLen)
                {
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    continue;
                }

                int ipTotalLen = ReadUInt16BE(pkt, 2);
                if (ipTotalLen < ipHdrLen || ipTotalLen > recvLen)
                {
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    continue;
                }

                // Skip IPv4 fragmented packets unchanged
                ushort fragField = ReadUInt16BE(pkt, 6);
                if ((fragField & 0x3FFF) != 0)
                {
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    continue;
                }

                byte protocol = pkt[9];
                bool isOutbound = addr.IsOutbound;

                if (protocol == 17)
                {
                    HandleUdpPacket(handle, pkt, fakeBuf, recvLen, ipHdrLen, ipTotalLen, isOutbound, ref addr);
                    continue;
                }

                if (protocol == 6)
                {
                    HandleTcpPacket(handle, pkt, fakeBuf, frag2Buf, recvLen, ipHdrLen, ipTotalLen, isOutbound, false, ref addr);
                    continue;
                }

                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
            }

            return null;
        }

        private static void TryCloseWinDivertHandle(IntPtr h)
        {
            if (h == IntPtr.Zero || h == NativeWinDivert.INVALID_HANDLE_VALUE)
            {
                return;
            }

            try
            {
                NativeWinDivert.WinDivertClose(h);
            }
            catch
            {
            }
        }

        private void HandleUdpPacket(
            IntPtr handle,
            byte[] pkt,
            byte[] fakeBuf,
            uint recvLen,
            int ipHdrLen,
            int ipTotalLen,
            bool isOutbound,
            ref WINDIVERT_ADDRESS addr)
        {
            uint sentLen;
            if (ipTotalLen < ipHdrLen + 8)
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            ushort udpSrcPort = ReadUInt16BE(pkt, ipHdrLen);
            ushort udpDstPort = ReadUInt16BE(pkt, ipHdrLen + 2);

            if (isOutbound && udpDstPort == 53)
            {
                if (IsBypassDnsSourcePort(udpSrcPort))
                {
                    // Clear any stale redirect mapping so the reply on this port is never rewritten
                    _dnsOrigServerBySrcPort[udpSrcPort] = 0;
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    return;
                }

                int dnsOffset = ipHdrLen + 8;
                int dnsLen = ipTotalLen - dnsOffset;
                uint origDnsDstIp = ReadUInt32BE(pkt, 16);
                if (IsLocalOrArpaDnsQuery(pkt, dnsOffset, dnsLen) ||
                    IsExemptPrivateOrVpnDnsDestination(origDnsDstIp))
                {
                    _dnsOrigServerBySrcPort[udpSrcPort] = 0;
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    return;
                }

                if (_useDohProxy && !IsDohBootstrapDnsQuery(pkt, dnsOffset, dnsLen, _dohBootstrapHost))
                {
                    if (dnsLen >= 12)
                    {
                        uint origSrcIp = ReadUInt32BE(pkt, 12);
                        uint origDstIp = origDnsDstIp;
                        ushort origIpId = ReadUInt16BE(pkt, 4);
                        string cacheKey = BuildDnsCacheKey(pkt, dnsOffset, dnsLen);
                        if (cacheKey != null)
                        {
                            CachedDns cached;
                            if (_dohCache.TryGetValue(cacheKey, out cached))
                            {
                                if (DateTime.UtcNow < cached.ExpiresUtc)
                                {
                                    // Serve cache hit inline on packet loop (zero ThreadPool/quota overhead)
                                    InjectDohReplyInline(handle, pkt, dnsOffset, dnsLen, fakeBuf, cached.ResponseBytes, origSrcIp, origDstIp, udpSrcPort, origIpId, ref addr);
                                    return;
                                }
                                CachedDns removed;
                                _dohCache.TryRemove(cacheKey, out removed);
                            }
                        }

                        // Record original DNS destination before queuing so UDP fallback replies are rewritten cleanly
                        _dnsOrigServerBySrcPort[udpSrcPort] = origDstIp;
                        byte[] dnsQueryCopy = new byte[dnsLen];
                        Buffer.BlockCopy(pkt, dnsOffset, dnsQueryCopy, 0, dnsLen);
                        WINDIVERT_ADDRESS capturedAddr = addr;
                        if (QueueDohResolution(dnsQueryCopy, cacheKey, origSrcIp, origDstIp, udpSrcPort, origIpId, capturedAddr))
                        {
                            return; // DoH worker owns reply or fallback
                        }

                        // In-flight limit reached or queue failed: NEVER silently drop UDP/53!
                        RaiseDohFallbackWarningRateLimited("[UYARI] DoH eşzamanlı sorgu sınırına (64) ulaşıldı -> UDP DNS yedeğine geçiliyor.");
                        if (_targetDnsIpUint == 0u)
                        {
                            InjectIpv4DnsErrorInline(handle, pkt, fakeBuf, dnsOffset, dnsLen, origSrcIp, origDstIp, udpSrcPort, origIpId, 2, ref addr);
                            return;
                        }
                        // Fall through immediately to UDP/53 redirection below
                    }
                    else
                    {
                        NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                        return;
                    }
                }

                _dnsOrigServerBySrcPort[udpSrcPort] = origDnsDstIp;

                if (origDnsDstIp != _targetDnsIpUint || _targetDnsPort != 53)
                {
                    WriteUInt32BE(pkt, 16, _targetDnsIpUint);
                    if (_targetDnsPort != 53)
                    {
                        WriteUInt16BE(pkt, ipHdrLen + 2, _targetDnsPort);
                    }
                    pkt[10] = 0;
                    pkt[11] = 0;
                    pkt[ipHdrLen + 6] = 0;
                    pkt[ipHdrLen + 7] = 0;
                    addr.ClearChecksumFlags();
                    NativeWinDivert.WinDivertHelperCalcChecksums(pkt, recvLen, ref addr, 0);
                }

                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                Interlocked.Increment(ref _dnsQueriesRedirected);
                return;
            }

            // QUIC (UDP 443) Initial packet blocking for fast TCP/TLS fallback
            if (isOutbound && _blockQuicInitial && udpDstPort == 443)
            {
                int quicOffset = ipHdrLen + 8;
                int quicLen = ipTotalLen - quicOffset;
                if (IsQuicInitialPacket(pkt, quicOffset, quicLen))
                {
                    Interlocked.Increment(ref _quicInitialsBlocked);
                    if (!SuppressVerbosePacketLogs && OnLog != null)
                    {
                        int nowQuicTick = Environment.TickCount;
                        if (unchecked((uint)(nowQuicTick - _lastQuicLogTick)) >= 1500u)
                        {
                            _lastQuicLogTick = nowQuicTick;
                            RaiseLog("[QUIC-DROP] HTTP/3 QUIC engellendi -> hızlı TCP/TLS geçişi");
                        }
                    }
                    return;
                }
            }

            // Roblox AS22697 non-EU game server UDP region blocker (ports 49152-65535)
            if (isOutbound && BlockNonEuRobloxServers && udpDstPort >= 49152)
            {
                uint dstIp = ReadUInt32BE(pkt, 16);
                if (RegionBlocker.IsNonEuRobloxIp(dstIp))
                {
                    Interlocked.Increment(ref _blockedRemoteServerPackets);
                    return;
                }
            }

            // Discord Voice (RTC Connecting) UDP IP Discovery desync
            if (isOutbound && _enableDiscordRtcFix && udpDstPort >= 19294)
            {
                int udpPayloadOffset = ipHdrLen + 8;
                int udpPayloadLen = ipTotalLen - udpPayloadOffset;
                if (udpPayloadLen == 74 &&
                    pkt[udpPayloadOffset] == 0x00 &&
                    pkt[udpPayloadOffset + 1] == 0x01 &&
                    pkt[udpPayloadOffset + 2] == 0x00 &&
                    pkt[udpPayloadOffset + 3] == 0x46)
                {
                    ushort origIpId = ReadUInt16BE(pkt, 4);
                    bool sent1 = SendDiscordUdpDecoy(handle, pkt, fakeBuf, ipHdrLen, udpPayloadOffset, origIpId, 1, 3, ref addr);
                    bool sent2 = false;
                    if (_enableDiscordMultiDesync)
                    {
                        sent2 = SendDiscordUdpDecoy(handle, pkt, fakeBuf, ipHdrLen, udpPayloadOffset, origIpId, 2, 4, ref addr);
                    }

                    if (sent1 || sent2)
                    {
                        Interlocked.Increment(ref _discordVoiceDesyncs);
                        if (!SuppressVerbosePacketLogs && OnLog != null)
                        {
                            RaiseLog(string.Format(
                                "[DISCORD-RTC] Ses el sıkışma desync (Port: {0}, {1})",
                                udpDstPort,
                                _enableDiscordMultiDesync ? "2x TTL=3/4" : "TTL=3"));
                        }
                    }

                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    return;
                }
            }

            if (!isOutbound && udpSrcPort == _targetDnsPort && !IsBypassDnsSourcePort(udpDstPort))
            {
                uint srcIp = ReadUInt32BE(pkt, 12);
                if (srcIp == _targetDnsIpUint)
                {
                    uint origDstIp = _dnsOrigServerBySrcPort[udpDstPort];
                    if (origDstIp != 0 && (origDstIp != _targetDnsIpUint || _targetDnsPort != 53))
                    {
                        WriteUInt32BE(pkt, 12, origDstIp);
                        if (_targetDnsPort != 53)
                        {
                            WriteUInt16BE(pkt, ipHdrLen, 53);
                        }
                        pkt[10] = 0;
                        pkt[11] = 0;
                        pkt[ipHdrLen + 6] = 0;
                        pkt[ipHdrLen + 7] = 0;
                        addr.ClearChecksumFlags();
                        NativeWinDivert.WinDivertHelperCalcChecksums(pkt, recvLen, ref addr, 0);
                    }
                }
            }

            NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
        }

        private bool SendDiscordUdpDecoy(
            IntPtr handle,
            byte[] pkt,
            byte[] fakeBuf,
            int ipHdrLen,
            int udpPayloadOffset,
            ushort origIpId,
            ushort ipIdDelta,
            byte ttl,
            ref WINDIVERT_ADDRESS addr)
        {
            const int decoyPayloadLen = 8;
            int decoyTotalLen = udpPayloadOffset + decoyPayloadLen;
            if (decoyTotalLen > fakeBuf.Length)
            {
                return false;
            }

            Buffer.BlockCopy(pkt, 0, fakeBuf, 0, udpPayloadOffset);
            Array.Clear(fakeBuf, udpPayloadOffset, decoyPayloadLen);

            WriteUInt16BE(fakeBuf, 2, (ushort)decoyTotalLen);
            WriteUInt16BE(fakeBuf, 4, unchecked((ushort)(origIpId - ipIdDelta)));
            fakeBuf[8] = ttl;
            fakeBuf[10] = 0;
            fakeBuf[11] = 0;
            WriteUInt16BE(fakeBuf, ipHdrLen + 4, (ushort)(8 + decoyPayloadLen));
            fakeBuf[ipHdrLen + 6] = 0;
            fakeBuf[ipHdrLen + 7] = 0;

            WINDIVERT_ADDRESS fakeAddr = addr;
            fakeAddr.IsImpostor = true;
            fakeAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(fakeBuf, (uint)decoyTotalLen, ref fakeAddr, 0);

            uint sentLen;
            return NativeWinDivert.WinDivertSend(handle, fakeBuf, (uint)decoyTotalLen, out sentLen, ref fakeAddr);
        }

        private void HandleTcpPacket(
            IntPtr handle,
            byte[] pkt,
            byte[] fakeBuf,
            byte[] frag2Buf,
            uint recvLen,
            int ipHdrLen,
            int ipTotalLen,
            bool isOutbound,
            bool isIpv6,
            ref WINDIVERT_ADDRESS addr)
        {
            uint sentLen;
            if (ipTotalLen < ipHdrLen + 20)
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            int tcpHdrLen = ((pkt[ipHdrLen + 12] >> 4) & 0x0F) * 4;
            if (tcpHdrLen < 20 || ipHdrLen + tcpHdrLen > ipTotalLen)
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            ushort tcpSrcPort = ReadUInt16BE(pkt, ipHdrLen);
            ushort tcpDstPort = ReadUInt16BE(pkt, ipHdrLen + 2);
            byte tcpFlags = pkt[ipHdrLen + 13];
            int payloadOffset = ipHdrLen + tcpHdrLen;
            int payloadLen = ipTotalLen - payloadOffset;

            // 2) Inbound SYN+ACK on port 80/443: record server TTL (IPv4) / Hop Limit (IPv6) by client port
            if (!isOutbound && (tcpSrcPort == 80 || tcpSrcPort == 443) && (tcpFlags & 0x12) == 0x12)
            {
                _serverTtlByClientPort[tcpDstPort] = isIpv6 ? pkt[7] : pkt[8];
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            // 3) Inbound passive DPI HTTP 302 redirect on port 80 with ip.Id <= 15 (IPv4)
            if (!isIpv6 && !isOutbound && tcpSrcPort == 80 && (tcpFlags & 0x10) != 0 && payloadLen > 0)
            {
                if (_blockPassiveDpi)
                {
                    ushort ipId = ReadUInt16BE(pkt, 4);
                    if (ipId <= 15 && IsPassiveDpiHttpRedirect(pkt, payloadOffset, payloadLen))
                    {
                        RaiseLog(string.Format("[DPI-DROP] Pasif DPI HTTP 302 yönlendirmesi engellendi (ip.Id={0}).", ipId));
                        return; // Drop packet without re-sending
                    }
                }

                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            // 3b) Outbound TCP retransmission tracker on port 80/443 (zero-alloc 256-slot table)
            if (isOutbound && (tcpDstPort == 80 || tcpDstPort == 443) && payloadLen > 0)
            {
                uint dstIpUint = isIpv6 ? ReadUInt32BE(pkt, 36) : ReadUInt32BE(pkt, 16);
                uint seqNum = ReadUInt32BE(pkt, ipHdrLen + 4);
                ulong key = (((ulong)dstIpUint << 32) ^ ((ulong)tcpSrcPort << 16) ^ ((ulong)tcpDstPort << 4) ^ seqNum) | 1UL;
                int slot = (int)((key ^ (key >> 8)) & 255UL);
                int nowTick = Environment.TickCount;
                if (_retransKeys[slot] == key && unchecked((uint)(nowTick - _retransTicks[slot])) <= 2000u)
                {
                    Interlocked.Increment(ref _tcpRetransmissions);
                }
                else
                {
                    _retransKeys[slot] = key;
                    _retransTicks[slot] = nowTick;
                }
            }

            // 4) Outbound TLS ClientHello or HTTP Request on port 80/443
            if (!isOutbound || (tcpDstPort != 80 && tcpDstPort != 443) || (tcpFlags & 0x10) == 0 || payloadLen <= 2)
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            bool isTls = IsTlsClientHello(pkt, payloadOffset, payloadLen);
            bool isHttp = !isTls && IsHttpRequest(pkt, payloadOffset, payloadLen);

            if (!isTls && !isHttp)
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                return;
            }

            int sniOffset = 0;
            int sniLen = 0;
            string domain = isTls
                ? TryExtractTlsSniWithOffset(pkt, payloadOffset, payloadLen, out sniOffset, out sniLen)
                : TryExtractHttpHost(pkt, payloadOffset, payloadLen);

            if (!string.IsNullOrEmpty(domain))
            {
                _lastSniDomain = domain;
                RaiseSniDetected(domain);
            }

            bool isDohTraffic = _useDohProxy && IsDohEndpointTraffic(isIpv6, pkt, domain);

            // Domain exclusion / whitelist: pass through untouched in ALL modes before any fake/fragmentation
            if (_enableWhitelist && !isDohTraffic && !string.IsNullOrEmpty(domain) && IsDomainExcluded(domain))
            {
                NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                Interlocked.Increment(ref _whitelistedBypassCount);
                return;
            }

            // FilteredRobloxDiscord mode or OnlyListedDomains toggle: only circumvent matching domains (exempting active DoH endpoints).
            // When domain/SNI is absent (e.g. truncated 2-segment Post-Quantum TLS 1.3 ClientHello), skip tampering and forward cleanly
            // so banks, anti-cheats, and unrelated sites are never broken.
            if ((_activeMode == DpiMode.FilteredRobloxDiscord || OnlyListedDomains) && !isDohTraffic)
            {
                if (string.IsNullOrEmpty(domain) || !IsDomainMatched(domain, _allowedDomains))
                {
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    return;
                }
            }

            // Equal-length HTTP Host tampering (SuperonlineBadSeq or Custom HttpHostTamper)
            bool doHttpHostTamper = (_activeMode == DpiMode.SuperonlineBadSeq) ||
                (_activeMode == DpiMode.Custom && _customOptions.HttpHostTamper);
            if (doHttpHostTamper && isHttp)
            {
                TamperHttpHostInPlace(pkt, payloadOffset, payloadLen);
            }

            // Send fake packet(s) according to active mode / custom options
            byte fakeTtlUsed = 0;
            bool usedBadSeq = false;
            if (_activeMode == DpiMode.Custom)
            {
                int repeatCount = _customOptions.FakeBurst2x ? 2 : 1;
                bool wrongChksum = _customOptions.FakeWrongChecksum;
                bool clearAck = _customOptions.FakeNoAck;
                bool anyExplicitFake = _customOptions.FakeBadSeq || _customOptions.FakeAutoTtl || _customOptions.FakeFixedTtl5;

                for (int rep = 0; rep < repeatCount; rep++)
                {
                    if (_customOptions.FakeBadSeq)
                    {
                        SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, 128, true, wrongChksum, clearAck, ref addr);
                        fakeTtlUsed = 128;
                        usedBadSeq = true;
                    }
                    if (_customOptions.FakeAutoTtl)
                    {
                        byte recordedServerTtl = _serverTtlByClientPort[tcpSrcPort];
                        byte autoTtl = ComputeAutoTtl(recordedServerTtl);
                        if (autoTtl > 0)
                        {
                            SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, autoTtl, false, wrongChksum, clearAck, ref addr);
                            fakeTtlUsed = autoTtl;
                        }
                    }
                    if (_customOptions.FakeFixedTtl5)
                    {
                        SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, 5, false, wrongChksum, clearAck, ref addr);
                        fakeTtlUsed = 5;
                    }
                    if (!anyExplicitFake && (wrongChksum || clearAck))
                    {
                        SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, 128, false, wrongChksum, clearAck, ref addr);
                        fakeTtlUsed = 128;
                    }
                }
            }
            else if (_activeMode == DpiMode.SuperonlineBadSeq)
            {
                // Use badseq + wrong TCP checksum + datanoack (clear ACK flag on fake TLS) so real servers drop it cleanly
                SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, 128, true, true, _fakeNoAck, ref addr);
                fakeTtlUsed = 128;
                usedBadSeq = true;
            }
            else if (_activeMode != DpiMode.PureFragmentation)
            {
                byte fakeTtl = 0;
                if (_activeMode == DpiMode.ClassicFixedTtl5)
                {
                    fakeTtl = 5;
                }
                else
                {
                    byte recordedServerTtl = _serverTtlByClientPort[tcpSrcPort];
                    fakeTtl = ComputeAutoTtl(recordedServerTtl);
                }

                if (fakeTtl > 0)
                {
                    SendFakePacket(handle, pkt, fakeBuf, ipHdrLen, tcpHdrLen, isIpv6, isTls, fakeTtl, false, false, _fakeNoAck, ref addr);
                    fakeTtlUsed = fakeTtl;
                }
            }

            int hdrTotalLen = ipHdrLen + tcpHdrLen;
            ushort origIpId = isIpv6 ? (ushort)0 : ReadUInt16BE(pkt, 4);
            uint origSeq = ReadUInt32BE(pkt, ipHdrLen + 4);
            bool reverseOrder;
            if (_activeMode == DpiMode.Custom)
            {
                reverseOrder = _customOptions.ReverseOrderSplit;
            }
            else if (_activeMode == DpiMode.ClassicFixedTtl5 || _activeMode == DpiMode.SuperonlineBadSeq)
            {
                reverseOrder = true;
            }
            else
            {
                // Forward-order split default for PureFragmentation, ZeroStutterAutoTtl, and FilteredRobloxDiscord
                reverseOrder = false;
            }

            // Post-Quantum TLS 1.3 ClientHello (>1460B, truncated across TCP segments with SNI in segment 2):
            // shatter the 5-byte TLS record header across 3 out-of-order fragments so stateful DPI loses framing.
            bool isTruncatedPqNoSni = isTls && sniLen == 0 && IsTruncatedTlsClientHello(pkt, payloadOffset, payloadLen);

            // 3-way multi-split on TLS ClientHello (SuperonlineBadSeq, Custom TlsThreeWaySplit, or truncated PQ ClientHello)
            bool doThreeWaySplit = (((_activeMode == DpiMode.SuperonlineBadSeq) ||
                (_activeMode == DpiMode.Custom && _customOptions.TlsThreeWaySplit) ||
                isTruncatedPqNoSni) && isTls && payloadLen > 10);
            if (doThreeWaySplit)
            {
                int split1 = 2;
                int split2;
                if (isTruncatedPqNoSni)
                {
                    // Split right at TLS record header boundary (2B + 3B + rest) to break record reassembly
                    split2 = 5;
                }
                else if (_splitAtMidSni && sniOffset > 2 && sniLen > 2)
                {
                    int delta = (_randomSplit && sniLen >= 6) ? NextSplitJitter(-2, 2) : 0;
                    split2 = ComputeMidSniSplitPos(sniOffset, sniLen, payloadLen, delta, split1 + 2, payloadLen - 2);
                }
                else
                {
                    split2 = Math.Min(payloadLen / 2, payloadLen - 2);
                }
                if (split2 <= split1 + 1)
                {
                    split2 = Math.Min(payloadLen - 2, split1 + 2);
                }

                int frag3PayloadLen = payloadLen - split2;
                int frag2PayloadLen = split2 - split1;

                if (reverseOrder)
                {
                    // Reverse: Fragment 3 -> Fragment 2 -> Fragment 1
                    SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + split2, frag3PayloadLen, unchecked((ushort)(origIpId + 2)), unchecked(origSeq + (uint)split2), false, ref addr);
                    SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + split1, frag2PayloadLen, unchecked((ushort)(origIpId + 1)), unchecked(origSeq + (uint)split1), true, ref addr);
                    SendTcpFragmentInPlace(handle, pkt, hdrTotalLen, ipHdrLen, isIpv6, split1, true, ref addr);
                }
                else
                {
                    // Forward: Fragment 1 -> Fragment 2 -> Fragment 3 (copy via frag2Buf so pkt stays intact)
                    SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset, split1, origIpId, origSeq, true, ref addr);
                    SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + split1, frag2PayloadLen, unchecked((ushort)(origIpId + 1)), unchecked(origSeq + (uint)split1), true, ref addr);
                    SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + split2, frag3PayloadLen, unchecked((ushort)(origIpId + 2)), unchecked(origSeq + (uint)split2), false, ref addr);
                }

                Interlocked.Increment(ref _tlsHandshakesFragmented);

                if (!SuppressVerbosePacketLogs && OnLog != null)
                {
                    string targetLabel3 = string.IsNullOrEmpty(domain) ? (isTruncatedPqNoSni ? "(PQ-TLS)" : "(SNI yok)") : domain;
                    RaiseLog(string.Format(
                        "[TLS-SNI{0}] {1} -> 3'lü {2}Parça ({3}+{4}+{5}B){6}",
                        isIpv6 ? "-v6" : "",
                        targetLabel3,
                        reverseOrder ? "Ters " : "",
                        split1,
                        frag2PayloadLen,
                        frag3PayloadLen,
                        usedBadSeq ? " + BadSeq(TTL=128)" : (fakeTtlUsed > 0 ? " + Sahte(TTL=" + fakeTtlUsed + ")" : "")));
                }
                return;
            }

            // Custom mode: if fragmentation is disabled for this protocol, send original packet directly
            if (_activeMode == DpiMode.Custom)
            {
                bool shouldFrag = isTls ? _customOptions.TlsFragmentation : _customOptions.HttpFragmentation;
                if (!shouldFrag)
                {
                    if (doHttpHostTamper && isHttp)
                    {
                        if (!isIpv6)
                        {
                            pkt[10] = 0;
                            pkt[11] = 0;
                        }
                        pkt[ipHdrLen + 16] = 0;
                        pkt[ipHdrLen + 17] = 0;
                        addr.ClearChecksumFlags();
                        NativeWinDivert.WinDivertHelperCalcChecksums(pkt, recvLen, ref addr, 0);
                    }
                    NativeWinDivert.WinDivertSend(handle, pkt, recvLen, out sentLen, ref addr);
                    return;
                }
            }

            // 2-way Native Fragmentation: split at Mid-SNI when enabled and valid, otherwise offset 2
            int splitPos = 2;
            if (isTls && _splitAtMidSni && sniOffset > 2 && sniLen > 2 && payloadLen > 4)
            {
                int delta = (_randomSplit && sniLen >= 6) ? NextSplitJitter(-2, 2) : 0;
                splitPos = ComputeMidSniSplitPos(sniOffset, sniLen, payloadLen, delta, 2, payloadLen - 2);
            }

            int frag2SinglePayloadLen = payloadLen - splitPos;

            if (reverseOrder)
            {
                // Reverse: Fragment 2 FIRST, Fragment 1 SECOND
                SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + splitPos, frag2SinglePayloadLen, unchecked((ushort)(origIpId + 1)), unchecked(origSeq + (uint)splitPos), false, ref addr);
                SendTcpFragmentInPlace(handle, pkt, hdrTotalLen, ipHdrLen, isIpv6, splitPos, true, ref addr);
            }
            else
            {
                // Forward: Fragment 1 FIRST, Fragment 2 SECOND
                SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset, splitPos, origIpId, origSeq, true, ref addr);
                SendTcpFragment(handle, pkt, frag2Buf, hdrTotalLen, ipHdrLen, isIpv6, payloadOffset + splitPos, frag2SinglePayloadLen, unchecked((ushort)(origIpId + 1)), unchecked(origSeq + (uint)splitPos), false, ref addr);
            }

            if (isTls)
            {
                Interlocked.Increment(ref _tlsHandshakesFragmented);
            }
            else
            {
                Interlocked.Increment(ref _httpRequestsFragmented);
            }

            if (!SuppressVerbosePacketLogs && OnLog != null)
            {
                string targetLabel = string.IsNullOrEmpty(domain) ? "(SNI yok)" : domain;
                string orderTag = reverseOrder ? "Ters Parça" : "Parça";
                if (usedBadSeq)
                {
                    RaiseLog(string.Format(
                        "[{0}] {1} -> {2} ({3}+{4}B) + BadSeq(TTL=128)",
                        isTls ? "TLS-SNI" : "HTTP",
                        targetLabel,
                        orderTag,
                        splitPos,
                        frag2SinglePayloadLen));
                }
                else if (fakeTtlUsed > 0)
                {
                    RaiseLog(string.Format(
                        "[{0}] {1} -> {2} ({3}+{4}B) + Sahte (TTL={5})",
                        isTls ? "TLS-SNI" : "HTTP",
                        targetLabel,
                        orderTag,
                        splitPos,
                        frag2SinglePayloadLen,
                        fakeTtlUsed));
                }
                else
                {
                    RaiseLog(string.Format(
                        "[{0}] {1} -> {2} ({3}+{4}B)",
                        isTls ? "TLS-SNI" : "HTTP",
                        targetLabel,
                        orderTag,
                        splitPos,
                        frag2SinglePayloadLen));
                }
            }
        }

        private static void SendTcpFragment(
            IntPtr handle,
            byte[] srcPkt,
            byte[] fragBuf,
            int hdrTotalLen,
            int ipHdrLen,
            bool isIpv6,
            int srcPayloadOffset,
            int fragPayloadLen,
            ushort ipId,
            uint tcpSeq,
            bool clearPshFin,
            ref WINDIVERT_ADDRESS origAddr)
        {
            int fragTotalLen = hdrTotalLen + fragPayloadLen;
            Buffer.BlockCopy(srcPkt, 0, fragBuf, 0, hdrTotalLen);
            Buffer.BlockCopy(srcPkt, srcPayloadOffset, fragBuf, hdrTotalLen, fragPayloadLen);
            if (isIpv6)
            {
                WriteUInt16BE(fragBuf, 4, (ushort)(fragTotalLen - 40));
            }
            else
            {
                WriteUInt16BE(fragBuf, 2, (ushort)fragTotalLen);
                WriteUInt16BE(fragBuf, 4, ipId);
                fragBuf[10] = 0;
                fragBuf[11] = 0;
            }
            WriteUInt32BE(fragBuf, ipHdrLen + 4, tcpSeq);
            if (clearPshFin)
            {
                fragBuf[ipHdrLen + 13] = (byte)(fragBuf[ipHdrLen + 13] & ~0x09);
            }
            fragBuf[ipHdrLen + 16] = 0;
            fragBuf[ipHdrLen + 17] = 0;

            WINDIVERT_ADDRESS fragAddr = origAddr;
            fragAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(fragBuf, (uint)fragTotalLen, ref fragAddr, 0);
            uint sentLen;
            NativeWinDivert.WinDivertSend(handle, fragBuf, (uint)fragTotalLen, out sentLen, ref fragAddr);
        }

        private static void SendTcpFragmentInPlace(
            IntPtr handle,
            byte[] pkt,
            int hdrTotalLen,
            int ipHdrLen,
            bool isIpv6,
            int fragPayloadLen,
            bool clearPshFin,
            ref WINDIVERT_ADDRESS origAddr)
        {
            int fragTotalLen = hdrTotalLen + fragPayloadLen;
            if (isIpv6)
            {
                WriteUInt16BE(pkt, 4, (ushort)(fragTotalLen - 40));
            }
            else
            {
                WriteUInt16BE(pkt, 2, (ushort)fragTotalLen);
                pkt[10] = 0;
                pkt[11] = 0;
            }
            if (clearPshFin)
            {
                pkt[ipHdrLen + 13] = (byte)(pkt[ipHdrLen + 13] & ~0x09);
            }
            pkt[ipHdrLen + 16] = 0;
            pkt[ipHdrLen + 17] = 0;

            WINDIVERT_ADDRESS fragAddr = origAddr;
            fragAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(pkt, (uint)fragTotalLen, ref fragAddr, 0);
            uint sentLen;
            NativeWinDivert.WinDivertSend(handle, pkt, (uint)fragTotalLen, out sentLen, ref fragAddr);
        }

        private void SendFakePacket(
            IntPtr handle,
            byte[] origPkt,
            byte[] fakeBuf,
            int ipHdrLen,
            int tcpHdrLen,
            bool isIpv6,
            bool isTls,
            byte fakeTtl,
            bool useBadSeq,
            bool wrongChecksum,
            bool clearAckFlag,
            ref WINDIVERT_ADDRESS origAddr)
        {
            byte[] payload;
            if (isTls)
            {
                if (_dynamicFakeTls && _dynamicFakeTlsPool != null && _dynamicFakeTlsPool.Length > 0)
                {
                    uint r = NextXorshift32();
                    payload = _dynamicFakeTlsPool[r % (uint)_dynamicFakeTlsPool.Length];
                }
                else
                {
                    payload = FakeTlsPayload;
                }
            }
            else
            {
                payload = FakeHttpPayload;
            }
            int hdrTotalLen = ipHdrLen + tcpHdrLen;
            int totalLen = hdrTotalLen + payload.Length;
            if (totalLen > fakeBuf.Length)
            {
                return;
            }

            Buffer.BlockCopy(origPkt, 0, fakeBuf, 0, hdrTotalLen);
            Buffer.BlockCopy(payload, 0, fakeBuf, hdrTotalLen, payload.Length);

            if (isIpv6)
            {
                WriteUInt16BE(fakeBuf, 4, (ushort)(totalLen - 40));
                fakeBuf[7] = fakeTtl;
            }
            else
            {
                ushort origIpId = ReadUInt16BE(origPkt, 4);
                WriteUInt16BE(fakeBuf, 2, (ushort)totalLen);
                WriteUInt16BE(fakeBuf, 4, unchecked((ushort)(origIpId - 1)));
                fakeBuf[8] = fakeTtl;
                fakeBuf[10] = 0;
                fakeBuf[11] = 0;
            }
            if (useBadSeq)
            {
                uint origSeq = ReadUInt32BE(origPkt, ipHdrLen + 4);
                WriteUInt32BE(fakeBuf, ipHdrLen + 4, unchecked(origSeq - 10000u));
            }
            if (clearAckFlag && isTls)
            {
                // Stateless datanoack fooling: clear TCP ACK flag (0x10) on fake TLS packet
                fakeBuf[ipHdrLen + 13] = (byte)(fakeBuf[ipHdrLen + 13] & ~0x10);
            }
            fakeBuf[ipHdrLen + 16] = 0;
            fakeBuf[ipHdrLen + 17] = 0;

            WINDIVERT_ADDRESS fakeAddr = origAddr;
            fakeAddr.IsImpostor = true;
            fakeAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(fakeBuf, (uint)totalLen, ref fakeAddr, 0);
            if (wrongChecksum)
            {
                // Corrupt TCP checksum (keeping IP checksum valid so ISP DPI inspects it while server drops it)
                fakeBuf[ipHdrLen + 16] ^= 0xFF;
                fakeBuf[ipHdrLen + 17] ^= 0xFF;
            }

            uint sentLen;
            if (NativeWinDivert.WinDivertSend(handle, fakeBuf, (uint)totalLen, out sentLen, ref fakeAddr))
            {
                Interlocked.Increment(ref _fakePacketsSent);
            }
        }

        internal static byte ComputeAutoTtl(byte serverTtl)
        {
            // Unknown (SYN+ACK not observed): fallback TTL 3
            if (serverTtl == 0)
            {
                return AutoTtlFallback;
            }

            int initialTtl;
            if (serverTtl > 128)
            {
                initialTtl = 255;
            }
            else if (serverTtl > 64)
            {
                initialTtl = 128;
            }
            else
            {
                initialTtl = 64;
            }

            int distance = initialTtl - serverTtl;
            if (distance < AutoTtlMinDistance)
            {
                // Server is < 4 hops away (e.g. local Istanbul CDN PoP); skip fake packet to avoid reaching server
                return 0;
            }

            int decrement;
            if (distance <= 6)
            {
                decrement = AutoTtlA1; // minimum safety margin: distance - 2
            }
            else if (distance <= 9)
            {
                decrement = 3;
            }
            else
            {
                decrement = AutoTtlA2; // 4
            }

            int fakeTtl = distance - decrement;
            if (fakeTtl < 2)
            {
                // Skip fake packet if calculated TTL < 2
                return 0;
            }
            if (fakeTtl > AutoTtlMax)
            {
                fakeTtl = AutoTtlMax;
            }

            return (byte)fakeTtl;
        }

        private static uint Xorshift32Step(ref uint state)
        {
            uint x = state;
            if (x == 0u)
            {
                x = 0x5EED1337u;
            }
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        private uint NextXorshift32()
        {
            return Xorshift32Step(ref _rngState);
        }

        private int NextSplitJitter(int minDelta, int maxDelta)
        {
            if (maxDelta <= minDelta)
            {
                return minDelta;
            }

            uint x = NextXorshift32();
            ulong span = (ulong)((long)maxDelta - (long)minDelta + 1L);
            return (int)((long)minDelta + (long)(x % span));
        }

        public static int ComputeMidSniSplitPos(int sniOffset, int sniLen, int payloadLen, int delta, int minPos, int maxPos)
        {
            int effectiveMin = minPos < 1 ? 1 : minPos;
            int payloadLimit = payloadLen > 2 ? payloadLen - 2 : (payloadLen > 1 ? payloadLen - 1 : 1);
            int effectiveMax = maxPos < payloadLimit ? maxPos : payloadLimit;
            if (effectiveMax < effectiveMin)
            {
                effectiveMax = effectiveMin;
            }

            int pos = sniOffset + (sniLen / 2) + delta;

            int sniMin = sniOffset + 1;
            int sniMax = sniOffset + sniLen - 2;
            if (sniMax >= sniMin)
            {
                int low = effectiveMin > sniMin ? effectiveMin : sniMin;
                int high = effectiveMax < sniMax ? effectiveMax : sniMax;
                if (low <= high)
                {
                    if (pos < low)
                    {
                        return low;
                    }
                    if (pos > high)
                    {
                        return high;
                    }
                    return pos;
                }
            }

            if (pos < effectiveMin)
            {
                return effectiveMin;
            }
            if (pos > effectiveMax)
            {
                return effectiveMax;
            }
            return pos;
        }

        internal static string BuildFilterString(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            out string error)
        {
            return BuildFilterString(dnsIpv4, dnsPort, blockIpv6Dns, enableDiscordRtcFix, true, out error);
        }

        internal static string BuildFilterString(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            bool blockQuicInitial,
            out string error)
        {
            return BuildFilterString(dnsIpv4, dnsPort, blockIpv6Dns, enableDiscordRtcFix, blockQuicInitial, false, out error);
        }

        internal static string BuildFilterString(
            string dnsIpv4,
            ushort dnsPort,
            bool blockIpv6Dns,
            bool enableDiscordRtcFix,
            bool blockQuicInitial,
            bool blockNonEuRobloxServers,
            out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(dnsIpv4))
            {
                error = "DNS IPv4 adresi boş olamaz.";
                return null;
            }

            IPAddress parsed;
            if (!IPAddress.TryParse(dnsIpv4.Trim(), out parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                error = string.Format("Geçersiz DNS IPv4 adresi: {0}", dnsIpv4);
                return null;
            }

            if (dnsPort == 0)
            {
                dnsPort = 53;
            }

            string canonicalDns = parsed.ToString();

            const string privateDstExclusion =
                "(ip.DstAddr < 127.0.0.1 or ip.DstAddr > 127.255.255.255) and " +
                "(ip.DstAddr < 10.0.0.0 or ip.DstAddr > 10.255.255.255) and " +
                "(ip.DstAddr < 192.168.0.0 or ip.DstAddr > 192.168.255.255) and " +
                "(ip.DstAddr < 172.16.0.0 or ip.DstAddr > 172.31.255.255) and " +
                "(ip.DstAddr < 169.254.0.0 or ip.DstAddr > 169.254.255.255)";

            const string privateSrcExclusion =
                "(ip.SrcAddr < 127.0.0.1 or ip.SrcAddr > 127.255.255.255) and " +
                "(ip.SrcAddr < 10.0.0.0 or ip.SrcAddr > 10.255.255.255) and " +
                "(ip.SrcAddr < 192.168.0.0 or ip.SrcAddr > 192.168.255.255) and " +
                "(ip.SrcAddr < 172.16.0.0 or ip.SrcAddr > 172.31.255.255) and " +
                "(ip.SrcAddr < 169.254.0.0 or ip.SrcAddr > 169.254.255.255)";

            string ipv4Rules = string.Format(
                "(outbound and tcp and tcp.Ack and tcp.PayloadLength > 0 and " +
                "((tcp.DstPort == 443 and tcp.PayloadLength >= 6 and tcp.Payload[0] == 0x16 and tcp.Payload[1] == 0x03 and tcp.Payload[5] == 0x01) or " +
                "(tcp.DstPort == 80 and tcp.PayloadLength < 1200)) and {0}) or " +
                "(inbound and tcp and {1} and (((tcp.SrcPort == 80 or tcp.SrcPort == 443) and tcp.Syn and tcp.Ack) or " +
                "(tcp.SrcPort == 80 and tcp.Ack and tcp.PayloadLength > 0 and tcp.PayloadLength < 1200 and ip.Id >= 0 and ip.Id <= 15))) or " +
                "(outbound and udp and udp.DstPort == 53) or " +
                "(inbound and udp and udp.SrcPort == {2} and ip.SrcAddr == {3})",
                privateDstExclusion,
                privateSrcExclusion,
                dnsPort,
                canonicalDns);

            if (enableDiscordRtcFix)
            {
                ipv4Rules += " or (outbound and udp and udp.DstPort >= 19294 and udp.PayloadLength == 74)";
            }

            if (blockQuicInitial)
            {
                ipv4Rules += " or (outbound and udp and udp.DstPort == 443 and udp.PayloadLength >= 1200)";
            }

            if (blockNonEuRobloxServers)
            {
                // Capture outbound Roblox AS22697 (128.116.0.0/16) UDMUX UDP game traffic only when RegionBlocker is enabled
                ipv4Rules += " or (outbound and udp and udp.DstPort >= 49152 and ip.DstAddr >= 128.116.0.0 and ip.DstAddr <= 128.116.255.255)";
            }

            // IPv6 private/link-local exclusions: fe80::/10 (link-local) and fc00::/7 (ULA)
            const string privateIpv6DstExclusion =
                "(ipv6.DstAddr < fe80:: or ipv6.DstAddr > febf:ffff:ffff:ffff:ffff:ffff:ffff:ffff) and " +
                "(ipv6.DstAddr < fc00:: or ipv6.DstAddr > fdff:ffff:ffff:ffff:ffff:ffff:ffff:ffff)";

            const string privateIpv6SrcExclusion =
                "(ipv6.SrcAddr < fe80:: or ipv6.SrcAddr > febf:ffff:ffff:ffff:ffff:ffff:ffff:ffff) and " +
                "(ipv6.SrcAddr < fc00:: or ipv6.SrcAddr > fdff:ffff:ffff:ffff:ffff:ffff:ffff:ffff)";

            // IPv6 DPI bypass rules: TLS ClientHello (443), HTTP (80), SYN+ACK (AutoTTL), optional QUIC drop & IPv6 DNS block
            string ipv6Rules =
                "(outbound and tcp and tcp.Ack and tcp.PayloadLength > 0 and " +
                "((tcp.DstPort == 443 and tcp.PayloadLength >= 6 and tcp.Payload[0] == 0x16 and tcp.Payload[1] == 0x03 and tcp.Payload[5] == 0x01) or " +
                "(tcp.DstPort == 80 and tcp.PayloadLength < 1200)) and " + privateIpv6DstExclusion + ") or " +
                "(inbound and tcp and " + privateIpv6SrcExclusion + " and (tcp.SrcPort == 80 or tcp.SrcPort == 443) and tcp.Syn and tcp.Ack)";

            if (blockQuicInitial)
            {
                ipv6Rules += " or (outbound and udp and udp.DstPort == 443 and udp.PayloadLength >= 1200 and " + privateIpv6DstExclusion + ")";
            }

            if (blockIpv6Dns)
            {
                ipv6Rules += " or (outbound and udp and udp.DstPort == 53)";
            }

            return "!impostor and !loopback and ((ip and (" + ipv4Rules + ")) or (ipv6 and (" + ipv6Rules + ")))";
        }

        internal static bool IsTruncatedTlsClientHello(byte[] pkt, int offset, int len)
        {
            if (!IsTlsClientHello(pkt, offset, len))
            {
                return false;
            }
            int recordLen = ReadUInt16BE(pkt, offset + 3);
            return (5 + recordLen) > len;
        }

        private static bool IsTlsClientHello(byte[] pkt, int offset, int len)
        {
            return len >= 6 &&
                   pkt[offset] == 0x16 &&
                   pkt[offset + 1] == 0x03 &&
                   pkt[offset + 2] <= 0x04 &&
                   pkt[offset + 5] == 0x01;
        }

        private static bool IsHttpRequest(byte[] pkt, int offset, int len)
        {
            return StartsWithBytes(pkt, offset, len, HttpPrefixGet) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixPost) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixHead) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixPut) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixDelete) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixOptions) ||
                   StartsWithBytes(pkt, offset, len, HttpPrefixConnect);
        }

        private static bool IsPassiveDpiHttpRedirect(byte[] pkt, int offset, int len)
        {
            if (len < 20)
            {
                return false;
            }

            if (!StartsWithBytes(pkt, offset, len, Http302V11) && !StartsWithBytes(pkt, offset, len, Http302V10))
            {
                return false;
            }

            // Scan header lines for "Location: http://" (case-insensitive) without heap allocations
            int end = offset + len;
            int pos = offset;
            while (pos < end)
            {
                int lineStart = pos;
                int lineEnd = pos;
                while (lineEnd < end && pkt[lineEnd] != (byte)'\n' && pkt[lineEnd] != (byte)'\r')
                {
                    lineEnd++;
                }

                int lineLen = lineEnd - lineStart;
                if (lineLen == 0)
                {
                    break;
                }

                if (lineLen >= LocationHttpPrefix.Length + HttpSchemeBytes.Length &&
                    StartsWithAsciiIgnoreCase(pkt, lineStart, lineLen, LocationHttpPrefix))
                {
                    int valPos = lineStart + LocationHttpPrefix.Length;
                    while (valPos < lineEnd && (pkt[valPos] == (byte)' ' || pkt[valPos] == (byte)'\t'))
                    {
                        valPos++;
                    }
                    int rem = lineEnd - valPos;
                    if (rem >= HttpSchemeBytes.Length && StartsWithAsciiIgnoreCase(pkt, valPos, rem, HttpSchemeBytes))
                    {
                        return true;
                    }
                }

                pos = lineEnd;
                if (pos < end && pkt[pos] == (byte)'\r')
                {
                    pos++;
                }
                if (pos < end && pkt[pos] == (byte)'\n')
                {
                    pos++;
                }
            }

            return false;
        }

        internal static string TryExtractTlsSni(byte[] pkt, int payloadOffset, int payloadLen)
        {
            int sniOffset;
            int sniLen;
            return TryExtractTlsSniWithOffset(pkt, payloadOffset, payloadLen, out sniOffset, out sniLen);
        }

        internal static string TryExtractTlsSniWithOffset(
            byte[] pkt,
            int payloadOffset,
            int payloadLen,
            out int sniOffset,
            out int sniLen)
        {
            sniOffset = 0;
            sniLen = 0;

            if (pkt == null || payloadOffset < 0 || payloadLen < 6 || payloadOffset > pkt.Length || payloadLen > pkt.Length - payloadOffset)
            {
                return null;
            }

            if (!IsTlsClientHello(pkt, payloadOffset, payloadLen))
            {
                return null;
            }

            int payloadEnd = payloadOffset + payloadLen;
            int recordLen = ReadUInt16BE(pkt, payloadOffset + 3);
            int recordEnd = payloadOffset + 5 + recordLen;
            int end = recordEnd < payloadEnd ? recordEnd : payloadEnd;

            int pos = payloadOffset + 5;
            if (pos + 4 > end)
            {
                return null;
            }

            // Skip Handshake header (1 byte type + 3 bytes length)
            pos += 4;

            // ClientVersion (2) + Random (32)
            if (pos + 34 > end)
            {
                return null;
            }
            pos += 34;

            // SessionID
            if (pos + 1 > end)
            {
                return null;
            }
            int sidLen = pkt[pos];
            pos += 1 + sidLen;

            // CipherSuites
            if (pos + 2 > end)
            {
                return null;
            }
            int csLen = ReadUInt16BE(pkt, pos);
            pos += 2 + csLen;

            // CompressionMethods
            if (pos + 1 > end)
            {
                return null;
            }
            int compLen = pkt[pos];
            pos += 1 + compLen;

            // Extensions total length
            if (pos + 2 > end)
            {
                return null;
            }
            int extTotalLen = ReadUInt16BE(pkt, pos);
            pos += 2;

            int extEnd = pos + extTotalLen;
            if (extEnd > end)
            {
                extEnd = end;
            }

            while (pos + 4 <= extEnd)
            {
                ushort extType = ReadUInt16BE(pkt, pos);
                int extLen = ReadUInt16BE(pkt, pos + 2);
                pos += 4;

                if (pos + extLen > extEnd)
                {
                    break;
                }

                if (extType == 0x0000 && extLen >= 5)
                {
                    int listLen = ReadUInt16BE(pkt, pos);
                    int sniPos = pos + 2;
                    int sniEnd = sniPos + listLen;
                    if (sniEnd > pos + extLen)
                    {
                        sniEnd = pos + extLen;
                    }

                    while (sniPos + 3 <= sniEnd)
                    {
                        byte nameType = pkt[sniPos];
                        int nameLen = ReadUInt16BE(pkt, sniPos + 1);
                        sniPos += 3;

                        if (sniPos + nameLen > sniEnd)
                        {
                            break;
                        }

                        if (nameType == 0x00 && nameLen > 0 && nameLen <= 255)
                        {
                            sniOffset = sniPos - payloadOffset;
                            sniLen = nameLen;
                            return Encoding.ASCII.GetString(pkt, sniPos, nameLen).Trim().ToLowerInvariant();
                        }

                        sniPos += nameLen;
                    }
                }

                pos += extLen;
            }

            return null;
        }

        private static string TryExtractHttpHost(byte[] pkt, int payloadOffset, int payloadLen)
        {
            int end = payloadOffset + payloadLen;
            int pos = payloadOffset;

            // Skip request line
            while (pos < end && pkt[pos] != (byte)'\n')
            {
                pos++;
            }
            if (pos < end)
            {
                pos++;
            }

            while (pos < end)
            {
                int lineStart = pos;
                int lineEnd = pos;
                while (lineEnd < end && pkt[lineEnd] != (byte)'\r' && pkt[lineEnd] != (byte)'\n')
                {
                    lineEnd++;
                }

                int lineLen = lineEnd - lineStart;
                if (lineLen == 0)
                {
                    break;
                }

                if (lineLen > 5 &&
                    (pkt[lineStart] | 0x20) == 'h' &&
                    (pkt[lineStart + 1] | 0x20) == 'o' &&
                    (pkt[lineStart + 2] | 0x20) == 's' &&
                    (pkt[lineStart + 3] | 0x20) == 't' &&
                    pkt[lineStart + 4] == (byte)':')
                {
                    int valStart = lineStart + 5;
                    while (valStart < lineEnd && (pkt[valStart] == (byte)' ' || pkt[valStart] == (byte)'\t'))
                    {
                        valStart++;
                    }

                    int valEnd = lineEnd;
                    while (valEnd > valStart && (pkt[valEnd - 1] == (byte)' ' || pkt[valEnd - 1] == (byte)'\t'))
                    {
                        valEnd--;
                    }

                    if (valEnd > valStart)
                    {
                        string rawHost = Encoding.ASCII.GetString(pkt, valStart, valEnd - valStart);
                        if (rawHost.Length > 0 && rawHost[0] != '[')
                        {
                            int colon = rawHost.IndexOf(':');
                            if (colon >= 0)
                            {
                                rawHost = rawHost.Substring(0, colon);
                            }
                        }
                        return rawHost.Trim().ToLowerInvariant();
                    }
                }

                pos = lineEnd;
                if (pos < end && pkt[pos] == (byte)'\r')
                {
                    pos++;
                }
                if (pos < end && pkt[pos] == (byte)'\n')
                {
                    pos++;
                }
            }

            return null;
        }

        public void ReloadBlacklist(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return;
            }

            string loadError;
            HashSet<string> loaded = LoadDomainSet(filePath, out loadError);
            if (loaded != null && loaded.Count > 0)
            {
                _allowedDomains = loaded;
                RaiseLog(string.Format("[BİLGİ] Filtre listesi yenilendi ({0} alan adı): lists\\{1}", loaded.Count, Path.GetFileName(filePath)));
            }
            else if (!string.IsNullOrEmpty(loadError))
            {
                RaiseLog("[UYARI] " + loadError);
            }
        }

        public void ReloadExcludeList(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                _excludeDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                return;
            }

            string loadError;
            HashSet<string> loaded = LoadDomainSet(filePath, out loadError);
            if (loaded != null)
            {
                _excludeDomains = loaded;
                RaiseLog(string.Format("[BİLGİ] Hariç tutma listesi yüklendi ({0} alan adı): lists\\{1}", loaded.Count, Path.GetFileName(filePath)));
            }
            else if (!string.IsNullOrEmpty(loadError))
            {
                RaiseLog("[UYARI] " + loadError);
            }
        }

        public bool IsDomainExcluded(string domain)
        {
            HashSet<string> set = _excludeDomains;
            return DomainSetMatches(domain, set, false);
        }

        private static string ResolveExcludeListPath(string configuredPath)
        {
            if (!string.IsNullOrEmpty(configuredPath))
            {
                return configuredPath;
            }

            string baseCandidate = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lists", "exclude_whitelist.txt");
            if (File.Exists(baseCandidate))
            {
                return baseCandidate;
            }

            string cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "lists", "exclude_whitelist.txt");
            if (File.Exists(cwdCandidate))
            {
                return cwdCandidate;
            }

            return null;
        }

        private static HashSet<string> LoadDomainSet(string path, out string error)
        {
            error = null;
            try
            {
                HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line))
                    {
                        continue;
                    }

                    int commentIdx = line.IndexOf('#');
                    if (commentIdx >= 0)
                    {
                        line = line.Substring(0, commentIdx);
                    }

                    line = line.Trim().TrimStart('*').Trim('.').ToLowerInvariant();
                    if (!string.IsNullOrEmpty(line))
                    {
                        set.Add(line);
                    }
                }
                return set;
            }
            catch (Exception ex)
            {
                error = string.Format("Alan adı listesi okunamadı: {0}", ex.Message);
                return null;
            }
        }

        private static bool IsDomainMatched(string domain, HashSet<string> allowedDomains)
        {
            return DomainSetMatches(domain, allowedDomains, true);
        }

        private static bool DomainSetMatches(string domain, HashSet<string> domainSet, bool emptyOrNullResult)
        {
            if (domainSet == null || domainSet.Count == 0 || string.IsNullOrEmpty(domain))
            {
                return emptyOrNullResult;
            }

            string normalized = domain.Trim().TrimStart('*').Trim('.');
            if (normalized.Length == 0)
            {
                return emptyOrNullResult;
            }

            if (domainSet.Contains(normalized))
            {
                return true;
            }

            int dot = normalized.IndexOf('.');
            while (dot >= 0 && dot + 1 < normalized.Length)
            {
                string parent = normalized.Substring(dot + 1);
                if (domainSet.Contains(parent))
                {
                    return true;
                }
                dot = normalized.IndexOf('.', dot + 1);
            }

            return false;
        }

        private void StopLegacyGoodbyeDpi()
        {
            try
            {
                using (ServiceController sc = new ServiceController("GoodbyeDPI"))
                {
                    ServiceControllerStatus st = sc.Status;
                    if (st != ServiceControllerStatus.Stopped && st != ServiceControllerStatus.StopPending)
                    {
                        RaiseLog("[BİLGİ] Eski GoodbyeDPI Windows servisi durduruluyor...");
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(4));
                    }
                    else if (st == ServiceControllerStatus.StopPending)
                    {
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(4));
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
                for (int i = 0; i < procs.Length; i++)
                {
                    Process p = procs[i];
                    try
                    {
                        RaiseLog(string.Format("[BİLGİ] Çalışan legacy goodbyedpi.exe kapatılıyor (PID: {0})...", p.Id));
                        p.Kill();
                        p.WaitForExit(3000);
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
            catch
            {
            }
        }

        private static void TryStopDriverService(string serviceName)
        {
            try
            {
                RunScSilent("stop " + serviceName);
                RunScSilent("delete " + serviceName);
            }
            catch
            {
            }
        }

        private static void RunScSilent(string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Path.Combine(Environment.SystemDirectory, "sc.exe");
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            using (Process p = Process.Start(psi))
            {
                if (p != null)
                {
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit(2500);
                }
            }
        }

        private static string FormatWinDivertOpenError(int win32Err)
        {
            if (win32Err == 5)
            {
                return "Yönetici izni reddedildi veya güvenlik yazılımı (Antivirüs/Kaspersky) WinDivert64.sys sürücüsünü engelliyor (Win32 Hata 5).";
            }
            if (win32Err == 2)
            {
                return "WinDivert.dll veya WinDivert64.sys bulunamadı (Win32 Hata 2).";
            }
            if (win32Err == 577 || win32Err == 1275)
            {
                return string.Format("WinDivert64.sys sürücüsü dijital imza veya sistem politikası tarafından engellendi (Win32 Hata {0}).", win32Err);
            }
            if (win32Err == 87)
            {
                return "WinDivert filtre sözdizimi veya yüklü sürücü sürümü uyumsuz (Win32 Hata 87).";
            }
            if (win32Err == 1060 || win32Err == 1072)
            {
                return string.Format("Eski WinDivert servisi silinmeyi bekliyor (Win32 Hata {0}). Birkaç saniye sonra tekrar deneyin.", win32Err);
            }

            string sysMsg = new Win32Exception(win32Err).Message;
            return string.Format("WinDivert açılamadı (Win32 Hata {0}): {1}", win32Err, sysMsg);
        }

        private static byte[][] BuildDynamicFakeTlsPool(uint seed)
        {
            byte[][] pool = new byte[DynamicFakeSniHosts.Length][];
            uint state = seed != 0u ? seed : 0x5EED1337u;
            for (int i = 0; i < DynamicFakeSniHosts.Length; i++)
            {
                byte[] random32 = new byte[32];
                state ^= unchecked((uint)((i + 1) * 0x9E3779B9u));
                if (state == 0u)
                {
                    state = (uint)(i + 1);
                }
                for (int b = 0; b < 32; b++)
                {
                    random32[b] = (byte)(Xorshift32Step(ref state) & 0xFFu);
                }
                pool[i] = BuildFakeTlsClientHello(DynamicFakeSniHosts[i], random32);
            }
            return pool;
        }

        public static byte[] BuildFakeTlsClientHello(string sniHost)
        {
            return BuildFakeTlsClientHello(sniHost, null);
        }

        public static byte[] BuildFakeTlsClientHello(string sniHost, byte[] random32Bytes)
        {
            string effectiveHost = string.IsNullOrEmpty(sniHost) ? "www.w3.org" : sniHost.Trim();
            if (effectiveHost.Length == 0 || effectiveHost.Length > 255)
            {
                effectiveHost = "www.w3.org";
            }
            byte[] hostBytes = Encoding.ASCII.GetBytes(effectiveHost);

            // SNI extension (0x0000)
            int sniBodyLen = 2 + 1 + 2 + hostBytes.Length;
            List<byte> ext = new List<byte>(80);
            ext.Add(0x00); ext.Add(0x00); // type = server_name
            ext.Add((byte)(sniBodyLen >> 8)); ext.Add((byte)(sniBodyLen & 0xFF));
            int sniListLen = 1 + 2 + hostBytes.Length;
            ext.Add((byte)(sniListLen >> 8)); ext.Add((byte)(sniListLen & 0xFF));
            ext.Add(0x00); // host_name
            ext.Add((byte)(hostBytes.Length >> 8)); ext.Add((byte)(hostBytes.Length & 0xFF));
            ext.AddRange(hostBytes);

            // ec_point_formats (0x000B)
            ext.AddRange(new byte[] { 0x00, 0x0B, 0x00, 0x02, 0x01, 0x00 });
            // supported_groups (0x000A): x25519, secp256r1, secp384r1
            ext.AddRange(new byte[] { 0x00, 0x0A, 0x00, 0x08, 0x00, 0x06, 0x00, 0x1D, 0x00, 0x17, 0x00, 0x18 });
            // signature_algorithms (0x000D)
            ext.AddRange(new byte[] { 0x00, 0x0D, 0x00, 0x0A, 0x00, 0x08, 0x04, 0x03, 0x08, 0x04, 0x04, 0x01, 0x05, 0x03 });
            // supported_versions (0x002B): TLS 1.3, TLS 1.2
            ext.AddRange(new byte[] { 0x00, 0x2B, 0x00, 0x05, 0x04, 0x03, 0x04, 0x03, 0x03 });

            byte[] cipherSuites = new byte[]
            {
                0x13, 0x01, 0x13, 0x02, 0x13, 0x03,
                0xC0, 0x2B, 0xC0, 0x2F, 0xC0, 0x2C, 0xC0, 0x30,
                0xCC, 0xA9, 0xCC, 0xA8, 0x00, 0x9C, 0x00, 0x9D
            };

            List<byte> body = new List<byte>(160);
            // Client version TLS 1.2
            body.Add(0x03); body.Add(0x03);
            // 32-byte ClientHello Random (caller-supplied or deterministic fallback)
            for (int i = 0; i < 32; i++)
            {
                if (random32Bytes != null && i < random32Bytes.Length)
                {
                    body.Add(random32Bytes[i]);
                }
                else
                {
                    body.Add((byte)((i * 37 + 0x5A) & 0xFF));
                }
            }
            // Session ID length = 0
            body.Add(0x00);
            // Cipher suites
            body.Add((byte)(cipherSuites.Length >> 8));
            body.Add((byte)(cipherSuites.Length & 0xFF));
            body.AddRange(cipherSuites);
            // Compression methods: 1 method (null)
            body.Add(0x01); body.Add(0x00);
            // Extensions
            body.Add((byte)(ext.Count >> 8));
            body.Add((byte)(ext.Count & 0xFF));
            body.AddRange(ext);

            int handshakeLen = body.Count;
            int recordPayloadLen = 4 + handshakeLen;
            List<byte> packet = new List<byte>(5 + recordPayloadLen);
            // TLS Record header: Handshake (0x16), TLS 1.0 (0x03 0x01)
            packet.Add(0x16);
            packet.Add(0x03);
            packet.Add(0x01);
            packet.Add((byte)(recordPayloadLen >> 8));
            packet.Add((byte)(recordPayloadLen & 0xFF));
            // Handshake header: ClientHello (0x01), 24-bit length
            packet.Add(0x01);
            packet.Add((byte)((handshakeLen >> 16) & 0xFF));
            packet.Add((byte)((handshakeLen >> 8) & 0xFF));
            packet.Add((byte)(handshakeLen & 0xFF));
            packet.AddRange(body);

            return packet.ToArray();
        }

        private static bool StartsWithBytes(byte[] buf, int offset, int len, byte[] prefix)
        {
            if (len < prefix.Length)
            {
                return false;
            }
            for (int i = 0; i < prefix.Length; i++)
            {
                if (buf[offset + i] != prefix[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static bool StartsWithAsciiIgnoreCase(byte[] buf, int offset, int len, byte[] lowerAsciiPrefix)
        {
            if (len < lowerAsciiPrefix.Length)
            {
                return false;
            }
            for (int i = 0; i < lowerAsciiPrefix.Length; i++)
            {
                byte b = buf[offset + i];
                if (b >= (byte)'A' && b <= (byte)'Z')
                {
                    b = (byte)(b | 0x20);
                }
                if (b != lowerAsciiPrefix[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static ushort ReadUInt16BE(byte[] buf, int offset)
        {
            return (ushort)((buf[offset] << 8) | buf[offset + 1]);
        }

        private static void WriteUInt16BE(byte[] buf, int offset, ushort value)
        {
            buf[offset] = (byte)(value >> 8);
            buf[offset + 1] = (byte)(value & 0xFF);
        }

        private static uint ReadUInt32BE(byte[] buf, int offset)
        {
            return ((uint)buf[offset] << 24) |
                   ((uint)buf[offset + 1] << 16) |
                   ((uint)buf[offset + 2] << 8) |
                   buf[offset + 3];
        }

        private static void WriteUInt32BE(byte[] buf, int offset, uint value)
        {
            buf[offset] = (byte)(value >> 24);
            buf[offset + 1] = (byte)((value >> 16) & 0xFF);
            buf[offset + 2] = (byte)((value >> 8) & 0xFF);
            buf[offset + 3] = (byte)(value & 0xFF);
        }

        internal static bool IsQuicInitialPacket(byte[] pkt, int udpPayloadOffset, int udpPayloadLen)
        {
            if (pkt == null || udpPayloadOffset < 0 || udpPayloadLen < 1200 || udpPayloadOffset > pkt.Length || udpPayloadLen > pkt.Length - udpPayloadOffset)
            {
                return false;
            }

            byte firstByte = pkt[udpPayloadOffset];
            byte headerType = (byte)(firstByte & 0xF0);
            uint quicVersion = ReadUInt32BE(pkt, udpPayloadOffset + 1);
            if (headerType == 0xC0 && (quicVersion == 0x00000001u || quicVersion == 0x6b3343cfu))
            {
                return true;
            }
            if (headerType == 0xD0 && quicVersion == 0x6b3343cfu)
            {
                return true;
            }
            return false;
        }

        internal static void TamperHttpHostInPlace(byte[] pkt, int payloadOffset, int payloadLen)
        {
            if (pkt == null || payloadOffset < 0 || payloadLen <= 6 || payloadOffset > pkt.Length || payloadLen > pkt.Length - payloadOffset)
            {
                return;
            }

            int end = payloadOffset + payloadLen;
            int pos = payloadOffset;

            // Skip request line
            while (pos < end && pkt[pos] != (byte)'\n')
            {
                pos++;
            }
            if (pos < end)
            {
                pos++;
            }

            while (pos < end)
            {
                int lineStart = pos;
                int lineEnd = pos;
                while (lineEnd < end && pkt[lineEnd] != (byte)'\r' && pkt[lineEnd] != (byte)'\n')
                {
                    lineEnd++;
                }

                int lineLen = lineEnd - lineStart;
                if (lineLen == 0)
                {
                    break;
                }

                if (lineLen > 5 &&
                    (pkt[lineStart] | 0x20) == 'h' &&
                    (pkt[lineStart + 1] | 0x20) == 'o' &&
                    (pkt[lineStart + 2] | 0x20) == 's' &&
                    (pkt[lineStart + 3] | 0x20) == 't' &&
                    pkt[lineStart + 4] == (byte)':')
                {
                    // Equal-length header name tampering: "Host:" -> "hoSt:"
                    pkt[lineStart] = (byte)'h';
                    pkt[lineStart + 1] = (byte)'o';
                    pkt[lineStart + 2] = (byte)'S';
                    pkt[lineStart + 3] = (byte)'t';
                    pkt[lineStart + 4] = (byte)':';

                    int valStart = lineStart + 5;
                    while (valStart < lineEnd && (pkt[valStart] == (byte)' ' || pkt[valStart] == (byte)'\t'))
                    {
                        valStart++;
                    }

                    int valEnd = lineEnd;
                    while (valEnd > valStart && (pkt[valEnd - 1] == (byte)' ' || pkt[valEnd - 1] == (byte)'\t'))
                    {
                        valEnd--;
                    }

                    if (valStart < valEnd && pkt[valStart] != (byte)'[')
                    {
                        for (int c = valStart; c < valEnd; c++)
                        {
                            if (pkt[c] == (byte)':')
                            {
                                valEnd = c;
                                break;
                            }
                        }
                    }

                    int letterIdx = 0;
                    for (int idx = valStart; idx < valEnd; idx++)
                    {
                        byte b = pkt[idx];
                        bool isLower = b >= (byte)'a' && b <= (byte)'z';
                        bool isUpper = b >= (byte)'A' && b <= (byte)'Z';
                        if (!isLower && !isUpper)
                        {
                            continue;
                        }

                        if ((letterIdx & 1) == 0)
                        {
                            pkt[idx] = (byte)(b | 0x20);
                        }
                        else
                        {
                            pkt[idx] = (byte)(b & ~0x20);
                        }
                        letterIdx++;
                    }
                    return;
                }

                pos = lineEnd;
                if (pos < end && pkt[pos] == (byte)'\r')
                {
                    pos++;
                }
                if (pos < end && pkt[pos] == (byte)'\n')
                {
                    pos++;
                }
            }
        }

        private void InjectDohReplyInline(
            IntPtr handle,
            byte[] queryPkt,
            int dnsOffset,
            int dnsLen,
            byte[] scratchBuf,
            byte[] responseBytes,
            uint origSrcIp,
            uint origDstIp,
            ushort origSrcPort,
            ushort origIpId,
            ref WINDIVERT_ADDRESS capturedAddr)
        {
            if (responseBytes == null || responseBytes.Length < 12 || 28 + responseBytes.Length > 65535)
            {
                return;
            }

            int replyTotalLen = 28 + responseBytes.Length;
            byte[] replyPkt = replyTotalLen <= scratchBuf.Length ? scratchBuf : new byte[replyTotalLen];

            replyPkt[0] = 0x45;
            replyPkt[1] = 0x00;
            WriteUInt16BE(replyPkt, 2, (ushort)replyTotalLen);
            WriteUInt16BE(replyPkt, 4, unchecked((ushort)(origIpId + 1)));
            replyPkt[6] = replyTotalLen > 1500 ? (byte)0x00 : (byte)0x40;
            replyPkt[7] = 0x00;
            replyPkt[8] = 64;
            replyPkt[9] = 17;
            replyPkt[10] = 0;
            replyPkt[11] = 0;
            WriteUInt32BE(replyPkt, 12, origDstIp);
            WriteUInt32BE(replyPkt, 16, origSrcIp);

            WriteUInt16BE(replyPkt, 20, 53);
            WriteUInt16BE(replyPkt, 22, origSrcPort);
            WriteUInt16BE(replyPkt, 24, (ushort)(8 + responseBytes.Length));
            replyPkt[26] = 0;
            replyPkt[27] = 0;

            Buffer.BlockCopy(responseBytes, 0, replyPkt, 28, responseBytes.Length);
            replyPkt[28] = queryPkt[dnsOffset];
            replyPkt[29] = queryPkt[dnsOffset + 1];
            CopyQuestionCasingIfMatching(queryPkt, dnsOffset, dnsLen, replyPkt, 28, responseBytes.Length);

            WINDIVERT_ADDRESS replyAddr = capturedAddr;
            replyAddr.IsOutbound = false;
            replyAddr.IsImpostor = true;
            replyAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(replyPkt, (uint)replyTotalLen, ref replyAddr, 0);

            uint sentLen;
            if (NativeWinDivert.WinDivertSend(handle, replyPkt, (uint)replyTotalLen, out sentLen, ref replyAddr))
            {
                Interlocked.Increment(ref _dnsQueriesRedirected);
            }
        }

        private bool QueueDohResolution(
            byte[] dnsQueryCopy,
            string cacheKey,
            uint origSrcIp,
            uint origDstIp,
            ushort origSrcPort,
            ushort origIpId,
            WINDIVERT_ADDRESS capturedAddr)
        {
            if (_stopRequested || !_isRunning)
            {
                return false;
            }

            if (Interlocked.Increment(ref _dohInFlight) > MaxDohInFlight)
            {
                Interlocked.Decrement(ref _dohInFlight);
                return false;
            }

            try
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        ResolveAndInjectDohReply(dnsQueryCopy, cacheKey, origSrcIp, origDstIp, origSrcPort, origIpId, capturedAddr);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _dohInFlight);
                    }
                });
                return true;
            }
            catch
            {
                Interlocked.Decrement(ref _dohInFlight);
                return false;
            }
        }

        private void ResolveAndInjectDohReply(
            byte[] dnsQueryCopy,
            string cacheKey,
            uint origSrcIp,
            uint origDstIp,
            ushort origSrcPort,
            ushort origIpId,
            WINDIVERT_ADDRESS capturedAddr)
        {
            if (_stopRequested || !_isRunning || dnsQueryCopy == null || dnsQueryCopy.Length < 12)
            {
                return;
            }

            byte[] responseBytes = null;

            if (cacheKey != null)
            {
                CachedDns cached;
                if (_dohCache.TryGetValue(cacheKey, out cached))
                {
                    if (DateTime.UtcNow < cached.ExpiresUtc)
                    {
                        responseBytes = cached.ResponseBytes;
                    }
                    else
                    {
                        CachedDns removed;
                        _dohCache.TryRemove(cacheKey, out removed);
                    }
                }
            }

            if (responseBytes == null)
            {
                string triedUrl = _activeDohUrl;
                if (string.IsNullOrEmpty(triedUrl))
                {
                    triedUrl = _dohEndpointUrl;
                }

                if (!IsDohEndpointInCooldown(triedUrl))
                {
                    responseBytes = QueryDohBytes(triedUrl, dnsQueryCopy, cacheKey);
                    if (responseBytes == null || responseBytes.Length < 12)
                    {
                        MarkDohEndpointCooldown(triedUrl);
                    }
                }

                if ((responseBytes == null || responseBytes.Length < 12) && _enableDohFailover)
                {
                    if (_stopRequested || !_isRunning)
                    {
                        return;
                    }

                    string latestActive = _activeDohUrl;
                    if (!string.IsNullOrEmpty(latestActive) &&
                        !string.Equals(latestActive, triedUrl, StringComparison.OrdinalIgnoreCase) &&
                        !IsDohEndpointInCooldown(latestActive))
                    {
                        byte[] latestResp = QueryDohBytes(latestActive, dnsQueryCopy, cacheKey);
                        if (latestResp != null && latestResp.Length >= 12)
                        {
                            responseBytes = latestResp;
                        }
                        else
                        {
                            MarkDohEndpointCooldown(latestActive);
                            triedUrl = latestActive;
                        }
                    }

                    // Allow concurrent queries to probe failover endpoints directly (no lockout drop)
                    if (responseBytes == null || responseBytes.Length < 12)
                    {
                        for (int i = 0; i < DohFailoverPool.Length; i++)
                        {
                            if (_stopRequested || !_isRunning)
                            {
                                return;
                            }

                            string fallbackUrl = DohFailoverPool[i];
                            if (string.Equals(fallbackUrl, triedUrl, StringComparison.OrdinalIgnoreCase) ||
                                IsDohEndpointInCooldown(fallbackUrl))
                            {
                                continue;
                            }

                            byte[] fallbackResp = QueryDohBytes(fallbackUrl, dnsQueryCopy, cacheKey);
                            if (fallbackResp != null && fallbackResp.Length >= 12)
                            {
                                responseBytes = fallbackResp;

                                bool switched = false;
                                lock (_dohFailoverLock)
                                {
                                    if (string.Equals(_activeDohUrl, triedUrl, StringComparison.OrdinalIgnoreCase) &&
                                        !string.Equals(_activeDohUrl, fallbackUrl, StringComparison.OrdinalIgnoreCase))
                                    {
                                        _activeDohUrl = fallbackUrl;
                                        string newHost;
                                        uint newIp;
                                        TryParseDohHostAndIp(fallbackUrl, out newHost, out newIp);
                                        _activeDohHost = newHost;
                                        _activeDohIpUint = newIp;
                                        switched = true;
                                    }
                                }

                                if (switched)
                                {
                                    Interlocked.Increment(ref _dohFailoverSwitches);
                                    RaiseLog(string.Format("[DoH-YEDEK] Birincil DoH yanıt vermedi -> Yedek DoH aktif: {0}", fallbackUrl));
                                }
                                break;
                            }
                            else
                            {
                                MarkDohEndpointCooldown(fallbackUrl);
                            }
                        }
                    }
                }

                if (responseBytes == null || responseBytes.Length < 12)
                {
                    // All DoH endpoints failed or in cooldown: NEVER silently drop UDP/53!
                    RaiseDohFallbackWarningRateLimited("[UYARI] DoH uç noktaları yanıt vermedi -> UDP DNS yedeğine düşülüyor.");
                    FallbackFromFailedDoh(dnsQueryCopy, origSrcIp, origDstIp, origSrcPort, origIpId, capturedAddr);
                    return;
                }

                if (cacheKey != null && (responseBytes[3] & 0x0F) == 0 && (responseBytes[2] & 0x02) == 0)
                {
                    if (_dohCache.Count >= 2048)
                    {
                        PruneExpiredDohCache();
                        if (_dohCache.Count >= 2048)
                        {
                            int toEvict = 512;
                            foreach (KeyValuePair<string, CachedDns> kv in _dohCache)
                            {
                                CachedDns evicted;
                                _dohCache.TryRemove(kv.Key, out evicted);
                                if (--toEvict <= 0)
                                {
                                    break;
                                }
                            }
                        }
                    }
                    int ttlSec = ExtractMinDnsTtlSeconds(responseBytes);
                    _dohCache[cacheKey] = new CachedDns(responseBytes, DateTime.UtcNow.AddSeconds(ttlSec));
                }
            }

            if (_stopRequested || !_isRunning || 28 + responseBytes.Length > 65535)
            {
                return;
            }

            int replyTotalLen = 28 + responseBytes.Length;
            byte[] replyPkt = new byte[replyTotalLen];

            // IPv4 header (20 bytes)
            replyPkt[0] = 0x45;
            replyPkt[1] = 0x00;
            WriteUInt16BE(replyPkt, 2, (ushort)replyTotalLen);
            WriteUInt16BE(replyPkt, 4, unchecked((ushort)(origIpId + 1)));
            // Clear DF bit when synthesized inbound UDP reply exceeds standard 1500B Ethernet MTU
            replyPkt[6] = replyTotalLen > 1500 ? (byte)0x00 : (byte)0x40;
            replyPkt[7] = 0x00;
            replyPkt[8] = 64;
            replyPkt[9] = 17;
            replyPkt[10] = 0;
            replyPkt[11] = 0;
            WriteUInt32BE(replyPkt, 12, origDstIp);
            WriteUInt32BE(replyPkt, 16, origSrcIp);

            // UDP header (8 bytes)
            WriteUInt16BE(replyPkt, 20, 53);
            WriteUInt16BE(replyPkt, 22, origSrcPort);
            WriteUInt16BE(replyPkt, 24, (ushort)(8 + responseBytes.Length));
            replyPkt[26] = 0;
            replyPkt[27] = 0;

            // DNS payload with incoming query Transaction ID & 0x20 Question casing preserved
            Buffer.BlockCopy(responseBytes, 0, replyPkt, 28, responseBytes.Length);
            replyPkt[28] = dnsQueryCopy[0];
            replyPkt[29] = dnsQueryCopy[1];
            CopyQuestionCasingIfMatching(dnsQueryCopy, replyPkt, 28, responseBytes.Length);

            WINDIVERT_ADDRESS replyAddr = capturedAddr;
            replyAddr.IsOutbound = false;
            replyAddr.IsImpostor = true;
            replyAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(replyPkt, (uint)replyTotalLen, ref replyAddr, 0);

            lock (_dohSendLock)
            {
                IntPtr h = _handle;
                if (_stopRequested || !_isRunning || h == IntPtr.Zero || h == NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    return;
                }

                uint sentLen;
                if (NativeWinDivert.WinDivertSend(h, replyPkt, (uint)replyTotalLen, out sentLen, ref replyAddr))
                {
                    Interlocked.Increment(ref _dnsQueriesRedirected);
                }
            }
        }

        private void FallbackFromFailedDoh(
            byte[] dnsQueryCopy,
            uint origSrcIp,
            uint origDstIp,
            ushort origSrcPort,
            ushort origIpId,
            WINDIVERT_ADDRESS capturedAddr)
        {
            if (_stopRequested || !_isRunning || dnsQueryCopy == null || dnsQueryCopy.Length < 12)
            {
                return;
            }

            // First try forwarding the original UDP/53 query to _targetDnsIpUint:_targetDnsPort
            if (_targetDnsIpUint != 0u && 28 + dnsQueryCopy.Length <= 65535)
            {
                int fwdTotalLen = 28 + dnsQueryCopy.Length;
                byte[] fwdPkt = new byte[fwdTotalLen];

                fwdPkt[0] = 0x45;
                fwdPkt[1] = 0x00;
                WriteUInt16BE(fwdPkt, 2, (ushort)fwdTotalLen);
                WriteUInt16BE(fwdPkt, 4, origIpId);
                fwdPkt[6] = fwdTotalLen > 1500 ? (byte)0x00 : (byte)0x40;
                fwdPkt[7] = 0x00;
                fwdPkt[8] = 128;
                fwdPkt[9] = 17;
                fwdPkt[10] = 0;
                fwdPkt[11] = 0;
                WriteUInt32BE(fwdPkt, 12, origSrcIp);
                WriteUInt32BE(fwdPkt, 16, _targetDnsIpUint);

                WriteUInt16BE(fwdPkt, 20, origSrcPort);
                WriteUInt16BE(fwdPkt, 22, _targetDnsPort);
                WriteUInt16BE(fwdPkt, 24, (ushort)(8 + dnsQueryCopy.Length));
                fwdPkt[26] = 0;
                fwdPkt[27] = 0;
                Buffer.BlockCopy(dnsQueryCopy, 0, fwdPkt, 28, dnsQueryCopy.Length);

                WINDIVERT_ADDRESS fwdAddr = capturedAddr;
                fwdAddr.IsOutbound = true;
                fwdAddr.IsImpostor = true;
                fwdAddr.ClearChecksumFlags();
                NativeWinDivert.WinDivertHelperCalcChecksums(fwdPkt, (uint)fwdTotalLen, ref fwdAddr, 0);

                bool sent = false;
                lock (_dohSendLock)
                {
                    IntPtr h = _handle;
                    if (!_stopRequested && _isRunning && h != IntPtr.Zero && h != NativeWinDivert.INVALID_HANDLE_VALUE)
                    {
                        uint sentLen;
                        sent = NativeWinDivert.WinDivertSend(h, fwdPkt, (uint)fwdTotalLen, out sentLen, ref fwdAddr);
                    }
                }

                if (sent)
                {
                    Interlocked.Increment(ref _dnsQueriesRedirected);
                    return;
                }
            }

            // If target DNS IP is unavailable or forwarding failed, inject an immediate SERVFAIL (RCODE=2) reply
            byte[] errDns = BuildMinimalDnsErrorReply(dnsQueryCopy, 0, dnsQueryCopy.Length, 2);
            if (errDns == null || 28 + errDns.Length > 65535)
            {
                return;
            }

            int replyTotalLen = 28 + errDns.Length;
            byte[] replyPkt = new byte[replyTotalLen];

            replyPkt[0] = 0x45;
            replyPkt[1] = 0x00;
            WriteUInt16BE(replyPkt, 2, (ushort)replyTotalLen);
            WriteUInt16BE(replyPkt, 4, unchecked((ushort)(origIpId + 1)));
            replyPkt[6] = 0x40;
            replyPkt[7] = 0x00;
            replyPkt[8] = 64;
            replyPkt[9] = 17;
            replyPkt[10] = 0;
            replyPkt[11] = 0;
            WriteUInt32BE(replyPkt, 12, origDstIp);
            WriteUInt32BE(replyPkt, 16, origSrcIp);

            WriteUInt16BE(replyPkt, 20, 53);
            WriteUInt16BE(replyPkt, 22, origSrcPort);
            WriteUInt16BE(replyPkt, 24, (ushort)(8 + errDns.Length));
            replyPkt[26] = 0;
            replyPkt[27] = 0;
            Buffer.BlockCopy(errDns, 0, replyPkt, 28, errDns.Length);

            WINDIVERT_ADDRESS replyAddr = capturedAddr;
            replyAddr.IsOutbound = false;
            replyAddr.IsImpostor = true;
            replyAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(replyPkt, (uint)replyTotalLen, ref replyAddr, 0);

            lock (_dohSendLock)
            {
                IntPtr h = _handle;
                if (!_stopRequested && _isRunning && h != IntPtr.Zero && h != NativeWinDivert.INVALID_HANDLE_VALUE)
                {
                    uint sentLen;
                    NativeWinDivert.WinDivertSend(h, replyPkt, (uint)replyTotalLen, out sentLen, ref replyAddr);
                }
            }
        }

        private void RaiseDohFallbackWarningRateLimited(string message)
        {
            int now = Environment.TickCount;
            int prev = Volatile.Read(ref _lastDohFallbackLogTick);
            if (prev != 0 && unchecked((uint)(now - prev)) < 10000u)
            {
                return;
            }
            if (Interlocked.CompareExchange(ref _lastDohFallbackLogTick, now == 0 ? 1 : now, prev) == prev)
            {
                RaiseLog(message);
            }
        }

        private bool IsDohEndpointInCooldown(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }
            int untilTick;
            if (_dohEndpointCooldownUntil.TryGetValue(url, out untilTick))
            {
                if (unchecked(untilTick - Environment.TickCount) > 0)
                {
                    return true;
                }
                int removed;
                _dohEndpointCooldownUntil.TryRemove(url, out removed);
            }
            return false;
        }

        private void MarkDohEndpointCooldown(string url)
        {
            if (!string.IsNullOrEmpty(url))
            {
                _dohEndpointCooldownUntil[url] = unchecked(Environment.TickCount + DohEndpointCooldownMs);
            }
        }

        private static void ConfigureDohServicePoint(Uri uri)
        {
            if (uri == null)
            {
                return;
            }
            try
            {
                ServicePoint sp = ServicePointManager.FindServicePoint(uri);
                sp.ConnectionLimit = 64;
                sp.Expect100Continue = false;
                sp.UseNagleAlgorithm = false;
            }
            catch
            {
            }
        }

        private static byte[] QueryDohBytes(string endpointUrl, byte[] dnsQueryBytes, string expectedKey)
        {
            if (string.IsNullOrEmpty(endpointUrl) || dnsQueryBytes == null || dnsQueryBytes.Length == 0)
            {
                return null;
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(endpointUrl);
                req.Method = "POST";
                req.ContentType = "application/dns-message";
                req.Accept = "application/dns-message";
                req.AllowAutoRedirect = false;
                req.Proxy = null;
                req.Timeout = 2500;
                req.ReadWriteTimeout = 2500;
                req.KeepAlive = true;
                req.ContentLength = dnsQueryBytes.Length;

                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(dnsQueryBytes, 0, dnsQueryBytes.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK)
                    {
                        return null;
                    }

                    using (Stream respStream = resp.GetResponseStream())
                    {
                        if (respStream == null)
                        {
                            return null;
                        }

                        using (MemoryStream ms = new MemoryStream())
                        {
                            byte[] buf = new byte[1024];
                            int n;
                            while ((n = respStream.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (ms.Length + n > 65500)
                                {
                                    return null;
                                }
                                ms.Write(buf, 0, n);
                            }
                            byte[] data = ms.ToArray();
                            if (data.Length < 12 || (data[2] & 0x80) == 0)
                            {
                                return null;
                            }
                            string keyToCheck = !string.IsNullOrEmpty(expectedKey) ? expectedKey : BuildDnsCacheKey(dnsQueryBytes);
                            if (!string.IsNullOrEmpty(keyToCheck))
                            {
                                string actualKey = BuildDnsCacheKey(data);
                                if (!string.Equals(keyToCheck, actualKey, StringComparison.Ordinal))
                                {
                                    return null;
                                }
                            }
                            return data;
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        internal static string BuildDnsCacheKey(byte[] query)
        {
            return query == null ? null : BuildDnsCacheKey(query, 0, query.Length);
        }

        internal static string BuildDnsCacheKey(byte[] query, int offset, int length)
        {
            if (query == null || offset < 0 || length < 17 || offset > query.Length || length > query.Length - offset)
            {
                return null;
            }

            if (ReadUInt16BE(query, offset + 4) != 1)
            {
                return null;
            }

            int end = offset + length;
            int pos = offset + 12;
            while (pos < end)
            {
                byte labelLen = query[pos];
                if (labelLen == 0)
                {
                    pos++;
                    break;
                }
                if ((labelLen & 0xC0) != 0 || pos + 1 + labelLen > end)
                {
                    return null;
                }
                pos += 1 + labelLen;
            }

            if (pos + 4 > end)
            {
                return null;
            }

            int qSectionLen = (pos + 4) - (offset + 12);
            byte[] norm = new byte[qSectionLen];
            Buffer.BlockCopy(query, offset + 12, norm, 0, qSectionLen);

            int p = 0;
            int qNameEnd = pos - (offset + 12);
            while (p < qNameEnd)
            {
                byte len = norm[p];
                if (len == 0)
                {
                    break;
                }
                p++;
                for (int c = 0; c < len && p < qNameEnd; c++, p++)
                {
                    byte ch = norm[p];
                    if (ch >= (byte)'A' && ch <= (byte)'Z')
                    {
                        norm[p] = (byte)(ch | 0x20);
                    }
                }
            }

            return Convert.ToBase64String(norm);
        }

        internal static void CopyQuestionCasingIfMatching(byte[] queryBytes, byte[] replyPkt, int dnsPayloadOffset, int dnsPayloadLen)
        {
            if (queryBytes == null)
            {
                return;
            }
            CopyQuestionCasingIfMatching(queryBytes, 0, queryBytes.Length, replyPkt, dnsPayloadOffset, dnsPayloadLen);
        }

        internal static void CopyQuestionCasingIfMatching(byte[] queryBytes, int queryOffset, int queryLen, byte[] replyPkt, int dnsPayloadOffset, int dnsPayloadLen)
        {
            if (queryBytes == null || replyPkt == null || queryLen < 17 || dnsPayloadLen < 17)
            {
                return;
            }
            if (queryOffset < 0 || queryOffset > queryBytes.Length || queryLen > queryBytes.Length - queryOffset)
            {
                return;
            }
            if (dnsPayloadOffset < 0 || dnsPayloadOffset > replyPkt.Length || dnsPayloadLen > replyPkt.Length - dnsPayloadOffset)
            {
                return;
            }
            if (ReadUInt16BE(queryBytes, queryOffset + 4) < 1 || ReadUInt16BE(replyPkt, dnsPayloadOffset + 4) < 1)
            {
                return;
            }

            int qPos = queryOffset + 12;
            int qEnd = queryOffset + queryLen;
            int rPos = dnsPayloadOffset + 12;
            int rEnd = dnsPayloadOffset + dnsPayloadLen;

            while (qPos < qEnd && rPos < rEnd)
            {
                byte qLen = queryBytes[qPos];
                byte rLen = replyPkt[rPos];
                if (qLen != rLen)
                {
                    return;
                }
                if (qLen == 0)
                {
                    qPos++;
                    rPos++;
                    break;
                }
                if ((qLen & 0xC0) != 0 || qPos + 1 + qLen > qEnd || rPos + 1 + rLen > rEnd)
                {
                    return;
                }

                for (int i = 1; i <= qLen; i++)
                {
                    byte qb = queryBytes[qPos + i];
                    byte rb = replyPkt[rPos + i];
                    byte ql = (qb >= (byte)'A' && qb <= (byte)'Z') ? (byte)(qb | 0x20) : qb;
                    byte rl = (rb >= (byte)'A' && rb <= (byte)'Z') ? (byte)(rb | 0x20) : rb;
                    if (ql != rl)
                    {
                        return;
                    }
                }

                qPos += 1 + qLen;
                rPos += 1 + rLen;
            }

            if (qPos + 4 > qEnd || rPos + 4 > rEnd)
            {
                return;
            }

            for (int t = 0; t < 4; t++)
            {
                if (queryBytes[qPos + t] != replyPkt[rPos + t])
                {
                    return;
                }
            }

            int qNameWireLen = qPos - (queryOffset + 12);
            if (qNameWireLen > 0)
            {
                Buffer.BlockCopy(queryBytes, queryOffset + 12, replyPkt, dnsPayloadOffset + 12, qNameWireLen);
            }
        }

        internal static bool IsIpv6UdpDnsPacket(byte[] pkt, uint recvLen)
        {
            int udpOffset;
            int dnsOffset;
            int dnsLen;
            return TryLocateIpv6UdpDnsPayload(pkt, recvLen, out udpOffset, out dnsOffset, out dnsLen);
        }

        private static bool TryLocateIpv6UdpDnsPayload(
            byte[] pkt,
            uint recvLen,
            out int udpOffset,
            out int dnsOffset,
            out int dnsLen)
        {
            udpOffset = 0;
            dnsOffset = 0;
            dnsLen = 0;

            if (pkt == null || recvLen < 48 || recvLen > (uint)pkt.Length || (pkt[0] >> 4) != 6)
            {
                return false;
            }

            int limit = (int)recvLen;
            byte nextHeader = pkt[6];
            int offset = 40;
            for (int hop = 0; hop < 6 && offset < limit; hop++)
            {
                if (nextHeader == 17)
                {
                    if (offset + 8 > limit)
                    {
                        return false;
                    }
                    if (ReadUInt16BE(pkt, offset + 2) != 53)
                    {
                        return false;
                    }
                    udpOffset = offset;
                    dnsOffset = offset + 8;
                    dnsLen = limit - dnsOffset;
                    return true;
                }

                if (nextHeader == 0 || nextHeader == 43 || nextHeader == 60)
                {
                    if (offset + 2 > limit)
                    {
                        return false;
                    }
                    int extLen = (pkt[offset + 1] + 1) * 8;
                    nextHeader = pkt[offset];
                    offset += extLen;
                }
                else if (nextHeader == 44)
                {
                    if (offset + 8 > limit)
                    {
                        return false;
                    }
                    ushort fragOff = ReadUInt16BE(pkt, offset + 2);
                    if ((fragOff & 0xFFF8) != 0)
                    {
                        return false;
                    }
                    nextHeader = pkt[offset];
                    offset += 8;
                }
                else if (nextHeader == 51)
                {
                    if (offset + 2 > limit)
                    {
                        return false;
                    }
                    int ahLen = (pkt[offset + 1] + 2) * 4;
                    nextHeader = pkt[offset];
                    offset += ahLen;
                }
                else
                {
                    return false;
                }
            }

            return false;
        }

        internal static byte[] BuildMinimalDnsErrorReply(byte[] query, int queryOffset, int queryLen, byte rcode)
        {
            if (query == null || queryOffset < 0 || queryLen < 12 || queryOffset > query.Length || queryLen > query.Length - queryOffset)
            {
                return null;
            }

            int qdCount = ReadUInt16BE(query, queryOffset + 4);
            int questionBytesLen = 0;
            bool includeQuestion = false;
            if (qdCount >= 1)
            {
                int pos = queryOffset + 12;
                int end = queryOffset + queryLen;
                if (SkipDnsName(query, ref pos, end) && pos + 4 <= end)
                {
                    questionBytesLen = (pos + 4) - (queryOffset + 12);
                    includeQuestion = true;
                }
            }

            byte[] reply = new byte[12 + questionBytesLen];
            reply[0] = query[queryOffset];
            reply[1] = query[queryOffset + 1];
            reply[2] = (byte)(0x80 | (query[queryOffset + 2] & 0x01)); // QR=1, preserve RD
            reply[3] = (byte)(0x80 | (rcode & 0x0F));                  // RA=1, RCODE
            if (includeQuestion)
            {
                reply[4] = 0x00;
                reply[5] = 0x01;
                Buffer.BlockCopy(query, queryOffset + 12, reply, 12, questionBytesLen);
            }
            return reply;
        }

        private static void InjectIpv6DnsRefusedInline(
            IntPtr handle,
            byte[] queryPkt,
            byte[] scratchBuf,
            int udpOffset,
            int dnsOffset,
            int dnsLen,
            ref WINDIVERT_ADDRESS origAddr)
        {
            if (dnsLen < 12)
            {
                return;
            }

            byte[] errDns = BuildMinimalDnsErrorReply(queryPkt, dnsOffset, dnsLen, 5); // RCODE=5 (REFUSED)
            if (errDns == null || 48 + errDns.Length > 65535)
            {
                return;
            }

            int replyTotalLen = 48 + errDns.Length;
            byte[] replyPkt = replyTotalLen <= scratchBuf.Length ? scratchBuf : new byte[replyTotalLen];

            // IPv6 header (40 bytes): swap source & destination addresses
            replyPkt[0] = 0x60;
            replyPkt[1] = 0x00;
            replyPkt[2] = 0x00;
            replyPkt[3] = 0x00;
            WriteUInt16BE(replyPkt, 4, (ushort)(8 + errDns.Length));
            replyPkt[6] = 17; // UDP
            replyPkt[7] = 64; // Hop Limit
            Buffer.BlockCopy(queryPkt, 24, replyPkt, 8, 16);  // Reply Src = Query Dst
            Buffer.BlockCopy(queryPkt, 8, replyPkt, 24, 16);  // Reply Dst = Query Src

            // UDP header (8 bytes)
            ushort clientPort = ReadUInt16BE(queryPkt, udpOffset);
            WriteUInt16BE(replyPkt, 40, 53);
            WriteUInt16BE(replyPkt, 42, clientPort);
            WriteUInt16BE(replyPkt, 44, (ushort)(8 + errDns.Length));
            replyPkt[46] = 0;
            replyPkt[47] = 0;

            Buffer.BlockCopy(errDns, 0, replyPkt, 48, errDns.Length);

            WINDIVERT_ADDRESS replyAddr = origAddr;
            replyAddr.IsOutbound = false;
            replyAddr.IsImpostor = true;
            replyAddr.IsIPv6 = true;
            replyAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(replyPkt, (uint)replyTotalLen, ref replyAddr, 0);

            uint sentLen;
            NativeWinDivert.WinDivertSend(handle, replyPkt, (uint)replyTotalLen, out sentLen, ref replyAddr);
        }

        private static void InjectIpv4DnsErrorInline(
            IntPtr handle,
            byte[] queryPkt,
            byte[] scratchBuf,
            int dnsOffset,
            int dnsLen,
            uint origSrcIp,
            uint origDstIp,
            ushort origSrcPort,
            ushort origIpId,
            byte rcode,
            ref WINDIVERT_ADDRESS origAddr)
        {
            byte[] errDns = BuildMinimalDnsErrorReply(queryPkt, dnsOffset, dnsLen, rcode);
            if (errDns == null || 28 + errDns.Length > 65535)
            {
                return;
            }

            int replyTotalLen = 28 + errDns.Length;
            byte[] replyPkt = replyTotalLen <= scratchBuf.Length ? scratchBuf : new byte[replyTotalLen];

            replyPkt[0] = 0x45;
            replyPkt[1] = 0x00;
            WriteUInt16BE(replyPkt, 2, (ushort)replyTotalLen);
            WriteUInt16BE(replyPkt, 4, unchecked((ushort)(origIpId + 1)));
            replyPkt[6] = 0x40;
            replyPkt[7] = 0x00;
            replyPkt[8] = 64;
            replyPkt[9] = 17;
            replyPkt[10] = 0;
            replyPkt[11] = 0;
            WriteUInt32BE(replyPkt, 12, origDstIp);
            WriteUInt32BE(replyPkt, 16, origSrcIp);

            WriteUInt16BE(replyPkt, 20, 53);
            WriteUInt16BE(replyPkt, 22, origSrcPort);
            WriteUInt16BE(replyPkt, 24, (ushort)(8 + errDns.Length));
            replyPkt[26] = 0;
            replyPkt[27] = 0;
            Buffer.BlockCopy(errDns, 0, replyPkt, 28, errDns.Length);

            WINDIVERT_ADDRESS replyAddr = origAddr;
            replyAddr.IsOutbound = false;
            replyAddr.IsImpostor = true;
            replyAddr.ClearChecksumFlags();
            NativeWinDivert.WinDivertHelperCalcChecksums(replyPkt, (uint)replyTotalLen, ref replyAddr, 0);

            uint sentLen;
            NativeWinDivert.WinDivertSend(handle, replyPkt, (uint)replyTotalLen, out sentLen, ref replyAddr);
        }

        internal static bool IsPrivateOrVpnDnsIp(uint ipUint)
        {
            // Tailscale MagicDNS (100.100.100.100)
            if (ipUint == 0x64646464u)
            {
                return true;
            }
            // RFC 1918 private ranges: 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16
            if ((ipUint & 0xFF000000u) == 0x0A000000u ||
                (ipUint & 0xFFF00000u) == 0xAC100000u ||
                (ipUint & 0xFFFF0000u) == 0xC0A80000u)
            {
                return true;
            }
            return false;
        }

        private bool IsExemptPrivateOrVpnDnsDestination(uint dstIpUint)
        {
            // Tailscale MagicDNS is always exempted
            if (dstIpUint == 0x64646464u)
            {
                return true;
            }
            if (!IsPrivateOrVpnDnsIp(dstIpUint))
            {
                return false;
            }

            // Do not exempt the PC's physical default IPv4 gateway (e.g. home router 192.168.1.1 forwarding DHCP DNS
            // to ISP DNS) for public domains, while exempting non-gateway private/VPN DNS servers (corporate VPN/AD/Pi-hole).
            uint[] gateways = _physicalIpv4Gateways;
            if (gateways != null)
            {
                for (int i = 0; i < gateways.Length; i++)
                {
                    if (gateways[i] == dstIpUint)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static uint[] DetectLocalIpv4Gateways(out bool hasAnyIpv4Gateway)
        {
            hasAnyIpv4Gateway = false;
            List<uint> physicalGateways = new List<uint>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic == null ||
                        nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null || props.GatewayAddresses == null)
                    {
                        continue;
                    }

                    bool isVirtualOrVpn = IsVirtualOrVpnInterface(nic);
                    for (int g = 0; g < props.GatewayAddresses.Count; g++)
                    {
                        IPAddress gw = props.GatewayAddresses[g].Address;
                        if (gw == null || gw.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }
                        byte[] b = gw.GetAddressBytes();
                        uint gwUint = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
                        if (gwUint == 0u)
                        {
                            continue;
                        }
                        hasAnyIpv4Gateway = true;
                        if (!isVirtualOrVpn && !physicalGateways.Contains(gwUint))
                        {
                            physicalGateways.Add(gwUint);
                        }
                    }
                }
            }
            catch
            {
                // Fail-safe: assume IPv4 gateway exists if enumeration fails
                hasAnyIpv4Gateway = true;
            }
            return physicalGateways.ToArray();
        }

        private static bool IsVirtualOrVpnInterface(NetworkInterface nic)
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                return true;
            }
            string text = ((nic.Name ?? string.Empty) + " " + (nic.Description ?? string.Empty)).ToLowerInvariant();
            return text.IndexOf("tailscale", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("wireguard", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("wintun", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("openvpn", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("zerotier", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("nordlynx", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("cloudflarewarp", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("warp", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("radmin", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("hamachi", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("tap-windows", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("virtual", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("vmware", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("vbox", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("hyper-v", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("vpn", StringComparison.Ordinal) >= 0;
        }

        private static void TryParseDohHostAndIp(string url, out string lowerHost, out uint ipUint)
        {
            lowerHost = null;
            ipUint = 0u;
            if (string.IsNullOrEmpty(url))
            {
                return;
            }

            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            {
                return;
            }

            string host = uri.Host;
            if (string.IsNullOrEmpty(host))
            {
                return;
            }

            IPAddress addr;
            if (IPAddress.TryParse(host, out addr) && addr.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = addr.GetAddressBytes();
                ipUint = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
            }
            else if (uri.HostNameType == UriHostNameType.Dns)
            {
                lowerHost = host.TrimEnd('.').ToLowerInvariant();
            }
        }

        private bool IsDohEndpointTraffic(bool isIpv6, byte[] pkt, string domain)
        {
            if (!_useDohProxy)
            {
                return false;
            }

            if (!isIpv6)
            {
                uint dstIp = ReadUInt32BE(pkt, 16);
                uint activeIp = _activeDohIpUint;
                if ((activeIp != 0u && dstIp == activeIp) ||
                    (_configuredDohIpUint != 0u && dstIp == _configuredDohIpUint))
                {
                    return true;
                }

                if (_enableDohFailover)
                {
                    for (int i = 0; i < DohFailoverPoolIpv4s.Length; i++)
                    {
                        if (DohFailoverPoolIpv4s[i] != 0u && DohFailoverPoolIpv4s[i] == dstIp)
                        {
                            return true;
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(domain))
            {
                string activeHost = _activeDohHost;
                if (!string.IsNullOrEmpty(activeHost) &&
                    string.Equals(domain, activeHost, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                string bootstrapHost = _dohBootstrapHost;
                if (!string.IsNullOrEmpty(bootstrapHost) &&
                    string.Equals(domain, bootstrapHost, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsLocalOrArpaDnsQuery(byte[] pkt, int dnsOffset, int dnsLen)
        {
            if (pkt == null || dnsOffset < 0 || dnsLen < 17 || dnsOffset > pkt.Length || dnsLen > pkt.Length - dnsOffset)
            {
                return false;
            }

            if (ReadUInt16BE(pkt, dnsOffset + 4) != 1)
            {
                return false;
            }

            int pos = dnsOffset + 12;
            int end = dnsOffset + dnsLen;
            int labelCount = 0;
            int lastLabelPos = -1;
            int lastLabelLen = 0;
            bool qnameTerminated = false;

            while (pos < end)
            {
                byte len = pkt[pos];
                if (len == 0)
                {
                    pos++;
                    qnameTerminated = true;
                    break;
                }
                if ((len & 0xC0) != 0 || pos + 1 + len >= end)
                {
                    return false;
                }

                labelCount++;
                lastLabelPos = pos + 1;
                lastLabelLen = len;
                pos += 1 + len;
            }

            if (!qnameTerminated || labelCount <= 0 || pos + 4 > end)
            {
                return false;
            }

            // Single-label unqualified local hostnames (e.g. router, desktop-pc, wpad)
            if (labelCount == 1)
            {
                return true;
            }

            if (DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "local") ||
                DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "lan") ||
                DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "home") ||
                DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "internal") ||
                DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "localdomain") ||
                DnsLabelEqualsAsciiIgnoreCase(pkt, lastLabelPos, lastLabelLen, "arpa"))
            {
                return true;
            }

            // Captive-portal connectivity check domains (exact match or subdomain)
            int qnameEnd = pos;
            int walk = dnsOffset + 12;
            while (walk < qnameEnd)
            {
                byte len = pkt[walk];
                if (len == 0)
                {
                    break;
                }
                for (int c = 0; c < CaptivePortalDomains.Length; c++)
                {
                    if (DnsWireNameEqualsAsciiIgnoreCase(pkt, walk, qnameEnd, CaptivePortalDomains[c]))
                    {
                        return true;
                    }
                }
                walk += 1 + len;
            }

            return false;
        }

        private static bool DnsWireNameEqualsAsciiIgnoreCase(byte[] pkt, int startPos, int qnameEnd, string lowerDomain)
        {
            int pos = startPos;
            int hostIdx = 0;
            bool firstLabel = true;

            while (pos < qnameEnd)
            {
                byte len = pkt[pos];
                if (len == 0)
                {
                    return hostIdx == lowerDomain.Length;
                }
                if ((len & 0xC0) != 0 || pos + 1 + len >= qnameEnd)
                {
                    return false;
                }

                if (!firstLabel)
                {
                    if (hostIdx >= lowerDomain.Length || lowerDomain[hostIdx] != '.')
                    {
                        return false;
                    }
                    hostIdx++;
                }
                firstLabel = false;

                if (hostIdx + len > lowerDomain.Length)
                {
                    return false;
                }

                pos++;
                for (int i = 0; i < len; i++)
                {
                    byte b = pkt[pos + i];
                    char ch = (char)((b >= (byte)'A' && b <= (byte)'Z') ? (b | 0x20) : b);
                    if (ch != lowerDomain[hostIdx + i])
                    {
                        return false;
                    }
                }

                pos += len;
                hostIdx += len;
            }

            return false;
        }

        internal static bool IsDohBootstrapDnsQuery(byte[] pkt, int dnsOffset, int dnsLen, string lowerHost)
        {
            if (string.IsNullOrEmpty(lowerHost) || pkt == null || dnsOffset < 0 || dnsLen < 17 || dnsOffset > pkt.Length || dnsLen > pkt.Length - dnsOffset)
            {
                return false;
            }

            if (ReadUInt16BE(pkt, dnsOffset + 4) != 1)
            {
                return false;
            }

            int pos = dnsOffset + 12;
            int end = dnsOffset + dnsLen;
            int hostIdx = 0;
            bool firstLabel = true;

            while (pos < end)
            {
                byte len = pkt[pos];
                if (len == 0)
                {
                    return hostIdx == lowerHost.Length;
                }
                if ((len & 0xC0) != 0 || pos + 1 + len >= end)
                {
                    return false;
                }

                if (!firstLabel)
                {
                    if (hostIdx >= lowerHost.Length || lowerHost[hostIdx] != '.')
                    {
                        return false;
                    }
                    hostIdx++;
                }
                firstLabel = false;

                if (hostIdx + len > lowerHost.Length)
                {
                    return false;
                }

                pos++;
                for (int i = 0; i < len; i++)
                {
                    byte b = pkt[pos + i];
                    char c = (char)((b >= (byte)'A' && b <= (byte)'Z') ? (b | 0x20) : b);
                    if (c != lowerHost[hostIdx + i])
                    {
                        return false;
                    }
                }

                pos += len;
                hostIdx += len;
            }

            return false;
        }

        private static bool DnsLabelEqualsAsciiIgnoreCase(byte[] buf, int offset, int len, string lowerExpected)
        {
            if (len != lowerExpected.Length || offset < 0 || offset + len > buf.Length)
            {
                return false;
            }
            for (int i = 0; i < len; i++)
            {
                byte b = buf[offset + i];
                char c = (char)((b >= (byte)'A' && b <= (byte)'Z') ? (b | 0x20) : b);
                if (c != lowerExpected[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static bool SkipDnsName(byte[] buf, ref int pos, int end)
        {
            int steps = 0;
            while (pos < end && steps < 128)
            {
                steps++;
                byte b = buf[pos];
                if (b == 0)
                {
                    pos++;
                    return true;
                }
                if ((b & 0xC0) == 0xC0)
                {
                    if (pos + 2 > end)
                    {
                        return false;
                    }
                    pos += 2;
                    return true;
                }
                if ((b & 0xC0) != 0 || pos + 1 + b > end)
                {
                    return false;
                }
                pos += 1 + b;
            }
            return false;
        }

        internal static int ExtractMinDnsTtlSeconds(byte[] resp)
        {
            if (resp == null || resp.Length < 12)
            {
                return 60;
            }

            int qdCount = ReadUInt16BE(resp, 4);
            int anCount = ReadUInt16BE(resp, 6);
            if (anCount <= 0)
            {
                return 60;
            }

            int pos = 12;
            int end = resp.Length;
            for (int i = 0; i < qdCount; i++)
            {
                if (!SkipDnsName(resp, ref pos, end) || pos + 4 > end)
                {
                    return 60;
                }
                pos += 4;
            }

            uint minTtl = uint.MaxValue;
            bool found = false;
            for (int i = 0; i < anCount; i++)
            {
                if (!SkipDnsName(resp, ref pos, end) || pos + 10 > end)
                {
                    break;
                }
                uint ttl = ReadUInt32BE(resp, pos + 4);
                ushort rdLen = ReadUInt16BE(resp, pos + 8);
                pos += 10;
                if (pos + rdLen > end)
                {
                    break;
                }
                if (ttl < minTtl)
                {
                    minTtl = ttl;
                }
                found = true;
                pos += rdLen;
            }

            if (!found)
            {
                return 60;
            }
            if (minTtl < 15u)
            {
                return 15;
            }
            if (minTtl > 300u)
            {
                return 300;
            }
            return (int)minTtl;
        }

        private void RaiseLog(string message)
        {
            Action<string> handler = OnLog;
            if (handler != null && !string.IsNullOrEmpty(message))
            {
                try
                {
                    handler(message);
                }
                catch
                {
                }
            }
        }

        private void RaiseSniDetected(string domain)
        {
            Action<string> handler = OnSniDetected;
            if (handler != null && !string.IsNullOrEmpty(domain))
            {
                try
                {
                    handler(domain);
                }
                catch
                {
                }
            }
        }

        private void RaiseEngineFaulted(string reason)
        {
            Action<string> handler = OnEngineFaulted;
            if (handler != null)
            {
                try
                {
                    handler(reason ?? string.Empty);
                }
                catch
                {
                }
            }
        }
    }
}
