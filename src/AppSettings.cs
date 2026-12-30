using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SandDPI
{
    [DataContract]
    public sealed class SerializableCustomOptions
    {
        [DataMember] public bool TlsFragmentation { get; set; }
        [DataMember] public bool TlsThreeWaySplit { get; set; }
        [DataMember] public bool ReverseOrderSplit { get; set; }
        [DataMember] public bool MidSniSplit { get; set; }
        [DataMember] public bool RandomizeSniSplit { get; set; }

        [DataMember] public bool FakeAutoTtl { get; set; }
        [DataMember] public bool FakeFixedTtl5 { get; set; }
        [DataMember] public bool FakeBadSeq { get; set; }
        [DataMember] public bool FakeWrongChecksum { get; set; }
        [DataMember] public bool FakeNoAck { get; set; }
        [DataMember] public bool FakeDynamicTls { get; set; }
        [DataMember] public bool FakeBurst2x { get; set; }

        [DataMember] public bool HttpHostTamper { get; set; }
        [DataMember] public bool HttpFragmentation { get; set; }
        [DataMember] public bool BlockPassiveDpi { get; set; }

        [DataMember] public bool BlockQuic { get; set; }
        [DataMember] public bool DiscordRtcDesync { get; set; }
        [DataMember] public bool DiscordMultiDesync { get; set; }
        [DataMember] public bool BlockIpv6Dns { get; set; }

        public SerializableCustomOptions()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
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

        public CustomBypassOptions ToEngineOptions()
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

        public static SerializableCustomOptions FromEngineOptions(CustomBypassOptions source)
        {
            SerializableCustomOptions s = new SerializableCustomOptions();
            if (source == null)
            {
                return s;
            }

            s.TlsFragmentation = source.TlsFragmentation;
            s.TlsThreeWaySplit = source.TlsThreeWaySplit;
            s.ReverseOrderSplit = source.ReverseOrderSplit;
            s.MidSniSplit = source.MidSniSplit;
            s.RandomizeSniSplit = source.RandomizeSniSplit;
            s.FakeAutoTtl = source.FakeAutoTtl;
            s.FakeFixedTtl5 = source.FakeFixedTtl5;
            s.FakeBadSeq = source.FakeBadSeq;
            s.FakeWrongChecksum = source.FakeWrongChecksum;
            s.FakeNoAck = source.FakeNoAck;
            s.FakeDynamicTls = source.FakeDynamicTls;
            s.FakeBurst2x = source.FakeBurst2x;
            s.HttpHostTamper = source.HttpHostTamper;
            s.HttpFragmentation = source.HttpFragmentation;
            s.BlockPassiveDpi = source.BlockPassiveDpi;
            s.BlockQuic = source.BlockQuic;
            s.DiscordRtcDesync = source.DiscordRtcDesync;
            s.DiscordMultiDesync = source.DiscordMultiDesync;
            s.BlockIpv6Dns = source.BlockIpv6Dns;
            return s;
        }

        public SerializableCustomOptions Clone()
        {
            return FromEngineOptions(ToEngineOptions());
        }
    }

    [DataContract]
    public sealed class NetworkProfileSnapshot
    {
        [DataMember] public string ModeId { get; set; }
        [DataMember] public string DnsId { get; set; }
        [DataMember] public string CustomDnsEndpoint { get; set; }
        [DataMember] public bool BlockQuic { get; set; }
        [DataMember] public long UpdatedUtcTicks { get; set; }

        public NetworkProfileSnapshot()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            ModeId = SettingsStore.ModeBalanced;
            DnsId = SettingsStore.DnsAuto;
            CustomDnsEndpoint = string.Empty;
            BlockQuic = true;
            UpdatedUtcTicks = DateTime.UtcNow.Ticks;
        }

        public NetworkProfileSnapshot Clone()
        {
            NetworkProfileSnapshot copy = new NetworkProfileSnapshot();
            copy.ModeId = ModeId;
            copy.DnsId = DnsId;
            copy.CustomDnsEndpoint = CustomDnsEndpoint ?? string.Empty;
            copy.BlockQuic = BlockQuic;
            copy.UpdatedUtcTicks = UpdatedUtcTicks;
            return copy;
        }
    }

    [DataContract]
    public sealed class AppSettings
    {
        [DataMember] public int SchemaVersion { get; set; }
        [DataMember] public bool OnboardingCompleted { get; set; }
        [DataMember] public string Language { get; set; }
        [DataMember] public string ScopeId { get; set; }
        [DataMember] public string ModeId { get; set; }
        [DataMember] public string DnsId { get; set; }
        [DataMember] public string CustomDnsEndpoint { get; set; }
        [DataMember] public string ActiveCountryPackId { get; set; }
        [DataMember] public string SelectedIspId { get; set; }
        [DataMember] public bool UseWhitelist { get; set; }
        [DataMember] public bool BlockQuic { get; set; }
        [DataMember] public bool AutoHealEnabled { get; set; }
        [DataMember] public bool MinimizeToTrayOnClose { get; set; }
        [DataMember] public bool MinimizeNoticeShown { get; set; }
        [DataMember] public bool HotkeysEnabled { get; set; }
        [DataMember] public bool MiniOverlayEnabled { get; set; }
        [DataMember] public bool BlockNonEuRobloxServers { get; set; }
        [DataMember] public bool GameModeAutoStart { get; set; }
        [DataMember] public bool GameModeAutoStop { get; set; }
        [DataMember] public SerializableCustomOptions CustomOptions { get; set; }
        [DataMember] public Dictionary<string, NetworkProfileSnapshot> NetworkMemory { get; set; }

        public AppSettings()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            SchemaVersion = SettingsStore.CurrentSchemaVersion;
            OnboardingCompleted = false;
            Language = "tr";
            ScopeId = SettingsStore.ScopeAll;
            ModeId = SettingsStore.ModeBalanced;
            DnsId = SettingsStore.DnsAuto;
            CustomDnsEndpoint = string.Empty;
            ActiveCountryPackId = "tr_blocked";
            SelectedIspId = string.Empty;
            UseWhitelist = true;
            BlockQuic = true;
            AutoHealEnabled = true;
            MinimizeToTrayOnClose = true;
            MinimizeNoticeShown = false;
            HotkeysEnabled = false;
            MiniOverlayEnabled = false;
            BlockNonEuRobloxServers = false;
            GameModeAutoStart = false;
            GameModeAutoStop = false;
            CustomOptions = new SerializableCustomOptions();
            NetworkMemory = new Dictionary<string, NetworkProfileSnapshot>(StringComparer.OrdinalIgnoreCase);
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.SchemaVersion = SchemaVersion;
            copy.OnboardingCompleted = OnboardingCompleted;
            copy.Language = Language;
            copy.ScopeId = ScopeId;
            copy.ModeId = ModeId;
            copy.DnsId = DnsId;
            copy.CustomDnsEndpoint = CustomDnsEndpoint ?? string.Empty;
            copy.ActiveCountryPackId = ActiveCountryPackId;
            copy.SelectedIspId = SelectedIspId ?? string.Empty;
            copy.UseWhitelist = UseWhitelist;
            copy.BlockQuic = BlockQuic;
            copy.AutoHealEnabled = AutoHealEnabled;
            copy.MinimizeToTrayOnClose = MinimizeToTrayOnClose;
            copy.MinimizeNoticeShown = MinimizeNoticeShown;
            copy.HotkeysEnabled = HotkeysEnabled;
            copy.MiniOverlayEnabled = MiniOverlayEnabled;
            copy.BlockNonEuRobloxServers = BlockNonEuRobloxServers;
            copy.GameModeAutoStart = GameModeAutoStart;
            copy.GameModeAutoStop = GameModeAutoStop;
            copy.CustomOptions = CustomOptions != null ? CustomOptions.Clone() : new SerializableCustomOptions();
            copy.NetworkMemory = new Dictionary<string, NetworkProfileSnapshot>(StringComparer.OrdinalIgnoreCase);
            if (NetworkMemory != null)
            {
                foreach (KeyValuePair<string, NetworkProfileSnapshot> kv in NetworkMemory)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null)
                    {
                        copy.NetworkMemory[kv.Key] = kv.Value.Clone();
                    }
                }
            }
            return copy;
        }
    }

    public static class SettingsStore
    {
        public const int CurrentSchemaVersion = 2;
        public const string SettingsFileName = "settings.json";
        public const string LegacyRegistryPath = @"Software\SandDPI";

        public const string ScopeAll = "all";
        public const string ScopeDiscordRoblox = "discord_roblox";
        public const string ScopeCustom = "custom";

        public const string ModeLight = "light";
        public const string ModeBalanced = "balanced";
        public const string ModeClassic = "classic";
        public const string ModeSuperonline = "superonline";
        public const string ModeCustom = "custom";

        public const string DnsAuto = "auto";
        public const string DnsCloudflareUdp = "cloudflare_udp";
        public const string DnsCloudflareDoh = "cloudflare_doh";
        public const string DnsAdguardDoh = "adguard_doh";
        public const string DnsGoogleDoh = "google_doh";
        public const string DnsOpenDns5353 = "opendns_5353";
        public const string DnsAdguard5353 = "adguard_5353";
        public const string DnsCustom = "custom";

        private const int MaxSettingsFileBytes = 2 * 1024 * 1024;
        private const int MaxImportFileBytes = 1024 * 1024;
        private const int MaxNetworkMemoryEntries = 12;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

        public static string SettingsFilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, SettingsFileName); }
        }

        public static AppSettings Load()
        {
            return LoadFromPath(SettingsFilePath, true);
        }

        public static AppSettings LoadFromPath(string filePath, bool allowRegistryMigration)
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    FileInfo fi = new FileInfo(filePath);
                    if (fi.Length > 0 && fi.Length <= MaxSettingsFileBytes)
                    {
                        string rawJson = File.ReadAllText(filePath, Encoding.UTF8);
                        if (!string.IsNullOrWhiteSpace(rawJson))
                        {
                            bool migrated;
                            AppSettings loaded = ParseJsonOrMigrateLegacy(rawJson, out migrated);
                            if (loaded != null)
                            {
                                Normalize(loaded);
                                if (migrated)
                                {
                                    SaveToPath(loaded, filePath);
                                }
                                return loaded;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("SettingsStore.Load", "settings.json okunamadı, varsayılanlara dönülüyor: " + ex.Message);
            }

            if (allowRegistryMigration)
            {
                AppSettings regMigrated = TryMigrateFromLegacyRegistry();
                if (regMigrated != null)
                {
                    Normalize(regMigrated);
                    SaveToPath(regMigrated, filePath);
                    return regMigrated;
                }
            }

            AppSettings fresh = new AppSettings();
            Normalize(fresh);
            return fresh;
        }

        public static bool Save(AppSettings settings)
        {
            return SaveToPath(settings, SettingsFilePath);
        }

        public static bool SaveToPath(AppSettings settings, string filePath)
        {
            if (settings == null || string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            try
            {
                Normalize(settings);
                string json = SerializeToJson(settings);
                WriteFileAtomicUtf8(filePath, json);
                return true;
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("SettingsStore.Save", "Ayarlar kaydedilemedi: " + ex.Message);
                return false;
            }
        }

        public static void ExportToFile(AppSettings settings, string filePath)
        {
            if (settings == null)
            {
                throw new ArgumentNullException("settings");
            }
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Export file path cannot be empty.", "filePath");
            }

            AppSettings copy = settings.Clone();
            Normalize(copy);
            string json = SerializeToJson(copy);
            WriteFileAtomicUtf8(filePath, json);
        }

        public static AppSettings ImportFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Settings file not found.", filePath);
            }

            FileInfo fi = new FileInfo(filePath);
            if (fi.Length > MaxImportFileBytes)
            {
                throw new InvalidDataException(L.T("dlg.profile.too_large", "Profil dosyası çok büyük (en fazla 1 MB desteklenir)."));
            }

            string rawJson = File.ReadAllText(filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                throw new InvalidDataException("Settings file is empty.");
            }

            bool migrated;
            AppSettings parsed = ParseJsonOrMigrateLegacy(rawJson, out migrated);
            if (parsed == null)
            {
                throw new InvalidDataException("Invalid settings JSON format.");
            }

            Normalize(parsed);
            return parsed;
        }

        public static string ResolveWhitelistPath()
        {
            return ResolveWhitelistPath(AppDomain.CurrentDomain.BaseDirectory);
        }

        public static string ResolveWhitelistPath(string baseDirectory)
        {
            string root = string.IsNullOrEmpty(baseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : baseDirectory;
            return Path.Combine(Path.Combine(root, "lists"), "exclude_whitelist.txt");
        }

        public static string ResolveUserCustomListPath()
        {
            return ResolveUserCustomListPath(AppDomain.CurrentDomain.BaseDirectory);
        }

        public static string ResolveUserCustomListPath(string baseDirectory)
        {
            string root = string.IsNullOrEmpty(baseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : baseDirectory;
            return Path.Combine(Path.Combine(root, "lists"), "user_custom.txt");
        }

        public static string ResolveDiscordRobloxListPath()
        {
            return ResolveDiscordRobloxListPath(AppDomain.CurrentDomain.BaseDirectory);
        }

        public static string ResolveDiscordRobloxListPath(string baseDirectory)
        {
            string root = string.IsNullOrEmpty(baseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : baseDirectory;
            return Path.Combine(Path.Combine(root, "lists"), "roblox_discord_only.txt");
        }

        public static string ResolveCountryPackPath(string packId)
        {
            return ResolveCountryPackPath(packId, AppDomain.CurrentDomain.BaseDirectory);
        }

        public static string ResolveCountryPackPath(string packId, string baseDirectory)
        {
            string root = string.IsNullOrEmpty(baseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : baseDirectory;
            string safeId = SanitizeFileToken(packId, "tr_blocked");
            return Path.Combine(Path.Combine(Path.Combine(root, "lists"), "countries"), safeId + ".txt");
        }

        public static string ResolveDomainListPath(AppSettings settings)
        {
            return ResolveDomainListPath(settings, AppDomain.CurrentDomain.BaseDirectory);
        }

        public static string ResolveDomainListPath(AppSettings settings, string baseDirectory)
        {
            string root = string.IsNullOrEmpty(baseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : baseDirectory;
            string scope = settings != null ? NormalizeScopeId(settings.ScopeId) : ScopeAll;
            string packId = settings != null ? settings.ActiveCountryPackId : "tr_blocked";

            string discordRobloxPath = ResolveDiscordRobloxListPath(root);
            string userCustomPath = ResolveUserCustomListPath(root);
            string countryPackPath = ResolveCountryPackPath(packId, root);

            if (string.Equals(scope, ScopeDiscordRoblox, StringComparison.OrdinalIgnoreCase))
            {
                return discordRobloxPath;
            }

            if (string.Equals(scope, ScopeCustom, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(userCustomPath))
                {
                    return userCustomPath;
                }
                if (File.Exists(countryPackPath))
                {
                    return countryPackPath;
                }
                return discordRobloxPath;
            }

            if (File.Exists(countryPackPath))
            {
                return countryPackPath;
            }

            return discordRobloxPath;
        }

        public static DpiEngineConfig BuildEngineConfig(AppSettings settings)
        {
            return BuildEngineConfig(settings, AppDomain.CurrentDomain.BaseDirectory);
        }

        public static DpiEngineConfig BuildEngineConfig(AppSettings settings, string baseDirectory)
        {
            AppSettings s = settings ?? new AppSettings();
            string scope = NormalizeScopeId(s.ScopeId);
            DpiMode mode = ModeIdToDpiMode(s.ModeId);

            string dnsIp;
            ushort dnsPort;
            bool useDoh;
            string dohUrl;
            ResolveDns(s, out dnsIp, out dnsPort, out useDoh, out dohUrl);

            DpiEngineConfig cfg = new DpiEngineConfig();
            cfg.Mode = mode;
            cfg.DnsIpv4 = dnsIp;
            cfg.DnsPort = dnsPort;
            cfg.UseDohProxy = useDoh;
            cfg.DohEndpointUrl = DpiEngine.NormalizeDohEndpointUrl(dohUrl);
            cfg.EnableDohFailover = true;
            cfg.EnableWhitelist = s.UseWhitelist;
            cfg.ExcludeListFilePath = ResolveWhitelistPath(baseDirectory);
            cfg.BlacklistFilePath = ResolveDomainListPath(s, baseDirectory);
            cfg.InlineDomainList = null;
            cfg.OnlyListedDomains = !string.Equals(scope, ScopeAll, StringComparison.OrdinalIgnoreCase);
            cfg.BlockQuicInitial = s.BlockQuic;
            cfg.BlockIpv6Dns = true;
            cfg.EnableDiscordRtcFix = true;
            cfg.EnableDiscordMultiDesync = true;
            cfg.SplitAtMidSni = true;
            cfg.RandomizeSniSplit = true;
            cfg.DynamicFakeTls = true;
            cfg.FakeNoAck = (mode == DpiMode.SuperonlineBadSeq);
            cfg.PrewarmDnsOnStart = s.GameModeAutoStart || string.Equals(scope, ScopeDiscordRoblox, StringComparison.OrdinalIgnoreCase);
            cfg.CustomOptions = s.CustomOptions != null ? s.CustomOptions.ToEngineOptions() : new CustomBypassOptions();
            return cfg;
        }

        public static void ResolveDns(
            AppSettings settings,
            out string dnsIpv4,
            out ushort dnsPort,
            out bool useDohProxy,
            out string dohEndpointUrl)
        {
            string dnsId = settings != null ? NormalizeDnsId(settings.DnsId) : DnsAuto;
            dnsIpv4 = "1.1.1.1";
            dnsPort = 53;
            useDohProxy = false;
            dohEndpointUrl = "https://1.1.1.1/dns-query";

            switch (dnsId)
            {
                case DnsCloudflareDoh:
                    dnsIpv4 = "1.1.1.1";
                    dnsPort = 53;
                    useDohProxy = true;
                    dohEndpointUrl = "https://1.1.1.1/dns-query";
                    break;
                case DnsAdguardDoh:
                    dnsIpv4 = "94.140.14.140";
                    dnsPort = 53;
                    useDohProxy = true;
                    dohEndpointUrl = "https://94.140.14.140/dns-query";
                    break;
                case DnsGoogleDoh:
                    dnsIpv4 = "8.8.8.8";
                    dnsPort = 53;
                    useDohProxy = true;
                    dohEndpointUrl = "https://8.8.8.8/dns-query";
                    break;
                case DnsOpenDns5353:
                    dnsIpv4 = "208.67.222.222";
                    dnsPort = 5353;
                    useDohProxy = false;
                    dohEndpointUrl = "https://208.67.222.222/dns-query";
                    break;
                case DnsAdguard5353:
                    dnsIpv4 = "94.140.14.140";
                    dnsPort = 5353;
                    useDohProxy = false;
                    dohEndpointUrl = "https://94.140.14.140/dns-query";
                    break;
                case DnsCustom:
                    IPAddress customAddr;
                    int customPort;
                    if (settings != null &&
                        NetworkTools.ParseDnsEndpoint(settings.CustomDnsEndpoint, out customAddr, out customPort))
                    {
                        dnsIpv4 = customAddr.ToString();
                        dnsPort = (ushort)customPort;
                    }
                    break;
                case DnsCloudflareUdp:
                case DnsAuto:
                default:
                    dnsIpv4 = "1.1.1.1";
                    dnsPort = 53;
                    useDohProxy = false;
                    dohEndpointUrl = "https://1.1.1.1/dns-query";
                    break;
            }
        }

        public static string GetDnsEndpointString(AppSettings settings)
        {
            string ip;
            ushort port;
            bool useDoh;
            string dohUrl;
            ResolveDns(settings, out ip, out port, out useDoh, out dohUrl);
            return port == 53 ? ip : string.Format(CultureInfo.InvariantCulture, "{0}:{1}", ip, port);
        }

        public static DpiMode ModeIdToDpiMode(string modeId)
        {
            string id = NormalizeModeId(modeId);
            switch (id)
            {
                case ModeLight:
                    return DpiMode.PureFragmentation;
                case ModeClassic:
                    return DpiMode.ClassicFixedTtl5;
                case ModeSuperonline:
                    return DpiMode.SuperonlineBadSeq;
                case ModeCustom:
                    return DpiMode.Custom;
                case ModeBalanced:
                default:
                    return DpiMode.ZeroStutterAutoTtl;
            }
        }

        public static string DpiModeToModeId(DpiMode mode)
        {
            switch (mode)
            {
                case DpiMode.PureFragmentation:
                    return ModeLight;
                case DpiMode.ClassicFixedTtl5:
                    return ModeClassic;
                case DpiMode.SuperonlineBadSeq:
                    return ModeSuperonline;
                case DpiMode.Custom:
                    return ModeCustom;
                case DpiMode.ZeroStutterAutoTtl:
                case DpiMode.FilteredRobloxDiscord:
                default:
                    return ModeBalanced;
            }
        }

        public static string MapStrategyToDnsId(string dnsEndpoint, bool useDoh, string dohUrl, out string customEndpoint)
        {
            customEndpoint = string.Empty;

            if (useDoh)
            {
                string norm = DpiEngine.NormalizeDohEndpointUrl(dohUrl);
                if (norm.IndexOf("94.140.14.140", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return DnsAdguardDoh;
                }
                if (norm.IndexOf("8.8.8.8", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return DnsGoogleDoh;
                }
                return DnsCloudflareDoh;
            }

            IPAddress addr;
            int port;
            if (!NetworkTools.ParseDnsEndpoint(dnsEndpoint, out addr, out port))
            {
                return DnsCloudflareUdp;
            }

            string ip = addr.ToString();
            if (ip == "1.1.1.1" && port == 53)
            {
                return DnsCloudflareUdp;
            }
            if (ip == "208.67.222.222" && port == 5353)
            {
                return DnsOpenDns5353;
            }
            if (ip == "94.140.14.140" && port == 5353)
            {
                return DnsAdguard5353;
            }

            customEndpoint = port == 53 ? ip : string.Format(CultureInfo.InvariantCulture, "{0}:{1}", ip, port);
            return DnsCustom;
        }

        public static void ApplyIspPreset(AppSettings settings, IspPreset preset)
        {
            if (settings == null || preset == null)
            {
                return;
            }

            settings.SelectedIspId = preset.Id ?? string.Empty;
            settings.ModeId = DpiModeToModeId(preset.Mode);
            string customEp;
            string epSpec = preset.DnsServer ?? "1.1.1.1";
            if (epSpec.IndexOf(':') < 0 && preset.DnsPort != 0 && preset.DnsPort != 53)
            {
                epSpec = string.Format(CultureInfo.InvariantCulture, "{0}:{1}", epSpec, preset.DnsPort);
            }
            settings.DnsId = MapStrategyToDnsId(epSpec, preset.UseDoH, preset.DoHUrl, out customEp);
            if (string.Equals(settings.DnsId, DnsCustom, StringComparison.OrdinalIgnoreCase))
            {
                settings.CustomDnsEndpoint = customEp;
            }
            settings.BlockQuic = preset.BlockQuic;
        }

        public static void Normalize(AppSettings s)
        {
            if (s == null)
            {
                return;
            }

            s.SchemaVersion = CurrentSchemaVersion;
            s.Language = (!string.IsNullOrWhiteSpace(s.Language) &&
                          s.Language.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase))
                ? "en"
                : "tr";
            s.ScopeId = NormalizeScopeId(s.ScopeId);
            s.ModeId = NormalizeModeId(s.ModeId);
            s.DnsId = NormalizeDnsId(s.DnsId);
            s.ActiveCountryPackId = SanitizeFileToken(s.ActiveCountryPackId, "tr_blocked");
            s.SelectedIspId = s.SelectedIspId != null ? s.SelectedIspId.Trim() : string.Empty;

            if (!string.IsNullOrWhiteSpace(s.CustomDnsEndpoint))
            {
                IPAddress addr;
                int port;
                if (NetworkTools.ParseDnsEndpoint(s.CustomDnsEndpoint, out addr, out port))
                {
                    s.CustomDnsEndpoint = port == 53
                        ? addr.ToString()
                        : string.Format(CultureInfo.InvariantCulture, "{0}:{1}", addr, port);
                }
                else
                {
                    s.CustomDnsEndpoint = string.Empty;
                }
            }
            else
            {
                s.CustomDnsEndpoint = string.Empty;
            }

            if (string.Equals(s.DnsId, DnsCustom, StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrEmpty(s.CustomDnsEndpoint))
            {
                s.DnsId = DnsAuto;
            }

            if (s.CustomOptions == null)
            {
                s.CustomOptions = new SerializableCustomOptions();
            }

            if (s.NetworkMemory == null)
            {
                s.NetworkMemory = new Dictionary<string, NetworkProfileSnapshot>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                TrimNetworkMemory(s.NetworkMemory);
            }
        }

        internal static void TrimNetworkMemory(Dictionary<string, NetworkProfileSnapshot> map)
        {
            if (map == null || map.Count <= MaxNetworkMemoryEntries)
            {
                return;
            }

            while (map.Count > MaxNetworkMemoryEntries)
            {
                string oldestKey = null;
                long oldestTicks = long.MaxValue;
                foreach (KeyValuePair<string, NetworkProfileSnapshot> kv in map)
                {
                    long ticks = kv.Value != null ? kv.Value.UpdatedUtcTicks : 0L;
                    if (ticks < oldestTicks)
                    {
                        oldestTicks = ticks;
                        oldestKey = kv.Key;
                    }
                }
                if (oldestKey == null)
                {
                    break;
                }
                map.Remove(oldestKey);
            }
        }

        public static string NormalizeScopeId(string scopeId)
        {
            if (string.IsNullOrWhiteSpace(scopeId))
            {
                return ScopeAll;
            }

            string s = scopeId.Trim().ToLowerInvariant();
            if (s == ScopeAll || s == "all_traffic")
            {
                return ScopeAll;
            }
            if (s == ScopeDiscordRoblox || s == "roblox_discord" || s == "roblox_only" || s == "discord_only")
            {
                return ScopeDiscordRoblox;
            }
            if (s == ScopeCustom || s == "custom_list")
            {
                return ScopeCustom;
            }
            return ScopeAll;
        }

        public static string NormalizeModeId(string modeId)
        {
            if (string.IsNullOrWhiteSpace(modeId))
            {
                return ModeBalanced;
            }

            string m = modeId.Trim().ToLowerInvariant();
            switch (m)
            {
                case ModeLight:
                case ModeBalanced:
                case ModeClassic:
                case ModeSuperonline:
                case ModeCustom:
                    return m;
                default:
                    return ModeBalanced;
            }
        }

        public static string NormalizeDnsId(string dnsId)
        {
            if (string.IsNullOrWhiteSpace(dnsId))
            {
                return DnsAuto;
            }

            string d = dnsId.Trim().ToLowerInvariant();
            switch (d)
            {
                case DnsAuto:
                case DnsCloudflareUdp:
                case DnsCloudflareDoh:
                case DnsAdguardDoh:
                case DnsGoogleDoh:
                case DnsOpenDns5353:
                case DnsAdguard5353:
                case DnsCustom:
                    return d;
                default:
                    return DnsAuto;
            }
        }

        private static string SanitizeFileToken(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return fallback;
            }
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
            }
            return sb.Length > 0 ? sb.ToString() : fallback;
        }

        private static DataContractJsonSerializer CreateSerializer()
        {
            DataContractJsonSerializerSettings settings = new DataContractJsonSerializerSettings();
            settings.UseSimpleDictionaryFormat = true;
            return new DataContractJsonSerializer(typeof(AppSettings), settings);
        }

        private static string SerializeToJson(AppSettings settings)
        {
            DataContractJsonSerializer ser = CreateSerializer();
            using (MemoryStream ms = new MemoryStream())
            {
                ser.WriteObject(ms, settings);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static AppSettings ParseJsonOrMigrateLegacy(string rawJson, out bool migrated)
        {
            migrated = false;

            bool looksLikeV2 =
                rawJson.IndexOf("\"SchemaVersion\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawJson.IndexOf("\"ModeId\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawJson.IndexOf("\"DnsId\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawJson.IndexOf("\"ScopeId\"", StringComparison.OrdinalIgnoreCase) >= 0;

            bool looksLikeLegacy =
                !looksLikeV2 && (
                rawJson.IndexOf("\"ProfileIndex\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawJson.IndexOf("\"DnsIndex\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawJson.IndexOf("\"CustomBypassMask\"", StringComparison.OrdinalIgnoreCase) >= 0);

            if (looksLikeLegacy)
            {
                migrated = true;
                return MigrateLegacyJson(rawJson);
            }

            try
            {
                DataContractJsonSerializer ser = CreateSerializer();
                byte[] bytes = Encoding.UTF8.GetBytes(rawJson);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    AppSettings result = ser.ReadObject(ms) as AppSettings;
                    if (result != null)
                    {
                        return result;
                    }
                }
            }
            catch
            {
                // Fallback to legacy parser if serializer fails on older hand-written JSON
                if (rawJson.IndexOf("\"ProfileIndex\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    rawJson.IndexOf("\"DnsIndex\"", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    migrated = true;
                    return MigrateLegacyJson(rawJson);
                }
            }

            return null;
        }

        private static AppSettings MigrateLegacyJson(string json)
        {
            AppSettings s = new AppSettings();
            s.OnboardingCompleted = true;

            int intVal;
            bool boolVal;
            string strVal;

            if (TryMatchJsonString(json, "CustomDns", out strVal) && !string.IsNullOrWhiteSpace(strVal))
            {
                s.CustomDnsEndpoint = strVal.Trim();
            }
            if (TryMatchJsonInt(json, "ProfileIndex", out intVal))
            {
                s.ModeId = MapLegacyProfileIndex(intVal);
            }
            if (TryMatchJsonInt(json, "DnsIndex", out intVal))
            {
                string customFallback;
                s.DnsId = MapLegacyDnsIndex(intVal, s.CustomDnsEndpoint, out customFallback);
                if (!string.IsNullOrEmpty(customFallback))
                {
                    s.CustomDnsEndpoint = customFallback;
                }
            }
            if (TryMatchJsonBool(json, "BlockQuicInitial", out boolVal))
            {
                s.BlockQuic = boolVal;
            }
            if (TryMatchJsonBool(json, "AutoHealNetwork", out boolVal))
            {
                s.AutoHealEnabled = boolVal;
            }
            if (TryMatchJsonBool(json, "GameModeAutoStart", out boolVal))
            {
                s.GameModeAutoStart = boolVal;
            }
            if (TryMatchJsonBool(json, "GameModeAutoStop", out boolVal))
            {
                s.GameModeAutoStop = boolVal;
            }
            if (TryMatchJsonBool(json, "EnableWhitelist", out boolVal))
            {
                s.UseWhitelist = boolVal;
            }
            if (TryMatchJsonBool(json, "MiniOverlay", out boolVal))
            {
                s.MiniOverlayEnabled = boolVal;
            }
            if (TryMatchJsonBool(json, "BlockNonEuRobloxServers", out boolVal))
            {
                s.BlockNonEuRobloxServers = boolVal;
            }
            if (TryMatchJsonString(json, "TargetScope", out strVal) && !string.IsNullOrEmpty(strVal))
            {
                s.ScopeId = NormalizeScopeId(strVal);
            }
            else if (TryMatchJsonBool(json, "OnlyListedDomains", out boolVal) && boolVal)
            {
                s.ScopeId = ScopeCustom;
            }
            if (TryMatchJsonInt(json, "CustomBypassMask", out intVal))
            {
                s.CustomOptions = DecodeLegacyCustomMask(intVal);
            }
            if (TryMatchJsonString(json, "Language", out strVal) && !string.IsNullOrEmpty(strVal))
            {
                s.Language = strVal;
            }

            return s;
        }

        private static AppSettings TryMigrateFromLegacyRegistry()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(LegacyRegistryPath, false))
                {
                    if (key == null)
                    {
                        return null;
                    }

                    object profObj = key.GetValue("ProfileIndex");
                    object dnsObj = key.GetValue("DnsIndex");
                    object langObj = key.GetValue("Language");
                    if (profObj == null && dnsObj == null && langObj == null)
                    {
                        return null;
                    }

                    AppSettings s = new AppSettings();
                    s.OnboardingCompleted = true;

                    string customDns = key.GetValue("CustomDns") as string;
                    if (!string.IsNullOrWhiteSpace(customDns))
                    {
                        s.CustomDnsEndpoint = customDns.Trim();
                    }

                    if (profObj is int)
                    {
                        s.ModeId = MapLegacyProfileIndex((int)profObj);
                    }
                    if (dnsObj is int)
                    {
                        string customFallback;
                        s.DnsId = MapLegacyDnsIndex((int)dnsObj, s.CustomDnsEndpoint, out customFallback);
                        if (!string.IsNullOrEmpty(customFallback))
                        {
                            s.CustomDnsEndpoint = customFallback;
                        }
                    }

                    object quicObj = key.GetValue("BlockQuicInitial");
                    if (quicObj is int) s.BlockQuic = ((int)quicObj) != 0;

                    object healObj = key.GetValue("AutoHealNetwork");
                    if (healObj is int) s.AutoHealEnabled = ((int)healObj) != 0;

                    object gameStartObj = key.GetValue("GameModeAutoStart");
                    if (gameStartObj is int) s.GameModeAutoStart = ((int)gameStartObj) != 0;

                    object gameStopObj = key.GetValue("GameModeAutoStop");
                    if (gameStopObj is int) s.GameModeAutoStop = ((int)gameStopObj) != 0;

                    object wlObj = key.GetValue("EnableWhitelist");
                    if (wlObj is int) s.UseWhitelist = ((int)wlObj) != 0;

                    object overlayObj = key.GetValue("MiniOverlay");
                    if (overlayObj is int) s.MiniOverlayEnabled = ((int)overlayObj) != 0;

                    object nonEuObj = key.GetValue("BlockNonEuRobloxServers");
                    if (nonEuObj is int) s.BlockNonEuRobloxServers = ((int)nonEuObj) != 0;

                    string scopeStr = key.GetValue("TargetScope") as string;
                    if (!string.IsNullOrEmpty(scopeStr))
                    {
                        s.ScopeId = NormalizeScopeId(scopeStr);
                    }
                    else
                    {
                        object onlyListed = key.GetValue("OnlyListedDomains");
                        if (onlyListed is int && ((int)onlyListed) != 0)
                        {
                            s.ScopeId = ScopeCustom;
                        }
                    }

                    object maskObj = key.GetValue("CustomBypassMask");
                    if (maskObj is int)
                    {
                        s.CustomOptions = DecodeLegacyCustomMask((int)maskObj);
                    }

                    if (langObj is string && !string.IsNullOrEmpty((string)langObj))
                    {
                        s.Language = (string)langObj;
                    }

                    return s;
                }
            }
            catch
            {
                return null;
            }
        }

        private static string MapLegacyProfileIndex(int idx)
        {
            // Legacy dropdown order: 0=AutoTTL, 1=PureFrag, 2=ClassicTTL5, 3=SuperonlineBadSeq, 4=Custom
            switch (idx)
            {
                case 1:
                    return ModeLight;
                case 2:
                    return ModeClassic;
                case 3:
                    return ModeSuperonline;
                case 4:
                    return ModeCustom;
                case 0:
                default:
                    return ModeBalanced;
            }
        }

        private static string MapLegacyDnsIndex(int idx, string existingCustom, out string customEndpoint)
        {
            customEndpoint = string.Empty;
            // Legacy dropdown order:
            // 0=Cloudflare 1.1.1.1, 1=Quad9 9.9.9.9, 2=AdGuard 94.140.14.140,
            // 3=AdGuard 5353, 4=OpenDNS 5353, 5=DoH Cloudflare, 6=DoH OpenDNS,
            // 7=DoH AdGuard, 8=DoH Google, 9=Custom
            switch (idx)
            {
                case 0:
                    return DnsCloudflareUdp;
                case 1:
                    customEndpoint = "9.9.9.9";
                    return DnsCustom;
                case 2:
                    customEndpoint = "94.140.14.140";
                    return DnsCustom;
                case 3:
                    return DnsAdguard5353;
                case 4:
                    return DnsOpenDns5353;
                case 5:
                    return DnsCloudflareDoh;
                case 6:
                    return DnsCloudflareDoh;
                case 7:
                    return DnsAdguardDoh;
                case 8:
                    return DnsGoogleDoh;
                case 9:
                    customEndpoint = existingCustom ?? string.Empty;
                    return string.IsNullOrEmpty(customEndpoint) ? DnsAuto : DnsCustom;
                default:
                    return DnsAuto;
            }
        }

        private static SerializableCustomOptions DecodeLegacyCustomMask(int m)
        {
            SerializableCustomOptions c = new SerializableCustomOptions();
            c.TlsFragmentation = (m & (1 << 0)) != 0;
            c.TlsThreeWaySplit = (m & (1 << 1)) != 0;
            c.ReverseOrderSplit = (m & (1 << 2)) != 0;
            c.MidSniSplit = (m & (1 << 3)) != 0;
            c.RandomizeSniSplit = (m & (1 << 4)) != 0;
            c.FakeAutoTtl = (m & (1 << 5)) != 0;
            c.FakeFixedTtl5 = (m & (1 << 6)) != 0;
            c.FakeBadSeq = (m & (1 << 7)) != 0;
            c.FakeWrongChecksum = (m & (1 << 8)) != 0;
            c.FakeDynamicTls = (m & (1 << 9)) != 0;
            c.FakeBurst2x = (m & (1 << 10)) != 0;
            c.HttpHostTamper = (m & (1 << 11)) != 0;
            c.HttpFragmentation = (m & (1 << 12)) != 0;
            c.BlockPassiveDpi = (m & (1 << 13)) != 0;
            c.BlockQuic = (m & (1 << 14)) != 0;
            c.DiscordRtcDesync = (m & (1 << 15)) != 0;
            c.DiscordMultiDesync = (m & (1 << 16)) != 0;
            c.BlockIpv6Dns = (m & (1 << 17)) != 0;
            c.FakeNoAck = c.FakeBadSeq;
            return c;
        }

        private static bool TryMatchJsonInt(string json, string key, out int value)
        {
            value = 0;
            try
            {
                Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?\\d+)", RegexOptions.IgnoreCase, RegexTimeout);
                return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryMatchJsonBool(string json, string key, out bool value)
        {
            value = false;
            try
            {
                Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase, RegexTimeout);
                if (!m.Success)
                {
                    return false;
                }
                value = string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryMatchJsonString(string json, string key, out string value)
        {
            value = string.Empty;
            try
            {
                Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase, RegexTimeout);
                if (!m.Success)
                {
                    return false;
                }
                value = m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static void WriteFileAtomicUtf8(string targetPath, string content)
        {
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmpPath = targetPath + ".tmp";
            try
            {
                File.WriteAllText(tmpPath, content ?? string.Empty, Utf8NoBom);
                if (File.Exists(targetPath))
                {
                    File.Replace(tmpPath, targetPath, null, true);
                }
                else
                {
                    File.Move(tmpPath, targetPath);
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(tmpPath))
                    {
                        File.Delete(tmpPath);
                    }
                }
                catch
                {
                }
                File.WriteAllText(targetPath, content ?? string.Empty, Utf8NoBom);
            }
        }
    }
}
