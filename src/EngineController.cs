using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SandDPI
{
    public sealed class EngineStartResult
    {
        public bool Success { get; set; }
        public bool DriverMissing { get; set; }
        public string ErrorMessage { get; set; }
        public List<string> ConflictWarnings { get; set; }
        public DpiEngineConfig AppliedConfig { get; set; }

        public EngineStartResult()
        {
            ConflictWarnings = new List<string>();
        }
    }

    public sealed class EngineController : IDisposable
    {
        private const int MaxLogQueueSize = 500;
        private const int AutoHealDebounceMs = 2000;
        private const int AutoHealMinCooldownSeconds = 6;
        private const string DohCacheFileName = "doh_cache.txt";

        private readonly DpiEngine _engine;
        private readonly SemaphoreSlim _opGate = new SemaphoreSlim(1, 1);
        private readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();
        private readonly Timer _autoHealTimer;
        private readonly string _dohCachePath;

        private int _logQueueCount;
        private int _busyCount;
        private int _autoHealInFlight;
        private int _disposed;
        private bool _dohUsedInSession;
        private string _lastError = string.Empty;
        private string _currentNetFingerprint = "DEFAULT";
        private DateTime _lastAutoHealUtc = DateTime.MinValue;
        private AppSettings _activeSettings;

        public event Action<bool> RunningStateChanged;
        public event Action<string> Faulted;
        public event Action<string> StatusNotice;

        public EngineController()
        {
            _engine = new DpiEngine();
            _engine.OnLog += NotifyEngineLog;
            _engine.OnEngineFaulted += HandleEngineFaulted;
            _dohCachePath = ResolveSecureAdminDohCachePath();
            _autoHealTimer = new Timer(OnAutoHealTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);

            try
            {
                NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
                NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
            }
            catch
            {
                // Ignore if OS event hook is unavailable
            }
        }

        public bool IsRunning
        {
            get { return Volatile.Read(ref _disposed) == 0 && _engine.IsRunning; }
        }

        public bool IsBusy
        {
            get { return Volatile.Read(ref _busyCount) > 0; }
        }

        public string LastError
        {
            get { return _lastError ?? string.Empty; }
        }

        public DpiStatsSnapshot GetStats()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return new DpiStatsSnapshot();
            }
            return _engine.GetSnapshot();
        }

        public void SetVerbosePacketLogging(bool enabled)
        {
            _engine.SuppressVerbosePacketLogs = !enabled;
        }

        public void SetBlockNonEuRobloxServers(bool block)
        {
            _engine.BlockNonEuRobloxServers = block;
        }

        public void ReloadLists(AppSettings settings)
        {
            if (settings == null || !IsRunning)
            {
                return;
            }

            try
            {
                string blacklistPath = SettingsStore.ResolveDomainListPath(settings);
                if (!string.IsNullOrEmpty(blacklistPath) && File.Exists(blacklistPath))
                {
                    _engine.ReloadBlacklist(blacklistPath);
                }
                string whitelistPath = SettingsStore.ResolveWhitelistPath();
                if (!string.IsNullOrEmpty(whitelistPath) && File.Exists(whitelistPath))
                {
                    _engine.ReloadExcludeList(whitelistPath);
                }
            }
            catch (Exception ex)
            {
                NotifyEngineLog("[UYARI] Liste yenilenemedi: " + ex.Message);
            }
        }

        /// <summary>
        /// Lock-free bounded log enqueue safe to call from the WinDivert packet thread.
        /// Performs ZERO synchronous disk I/O or Regex work.
        /// </summary>
        public void NotifyEngineLog(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            _logQueue.Enqueue(line);
            int count = Interlocked.Increment(ref _logQueueCount);
            while (count > MaxLogQueueSize)
            {
                string dropped;
                if (_logQueue.TryDequeue(out dropped))
                {
                    count = Interlocked.Decrement(ref _logQueueCount);
                }
                else
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Drains up to <paramref name="max"/> queued log lines and mirrors warnings/errors
        /// to ErrorLogger off the packet thread.
        /// </summary>
        public List<string> DrainLogs(int max)
        {
            if (max <= 0)
            {
                return new List<string>(0);
            }

            List<string> lines = new List<string>(Math.Min(max, 128));
            string item;
            while (lines.Count < max && _logQueue.TryDequeue(out item))
            {
                Interlocked.Decrement(ref _logQueueCount);
                lines.Add(item);
                MirrorImportantLineToErrorLogger(item);
            }
            return lines;
        }

        public async Task<EngineStartResult> StartAsync(AppSettings settings, CancellationToken ct)
        {
            ThrowIfDisposed();
            await _opGate.WaitAsync(ct).ConfigureAwait(false);
            Interlocked.Increment(ref _busyCount);
            try
            {
                return await Task.Run(delegate
                {
                    return StartCore(settings, ct);
                }, ct).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        public async Task StopAsync(bool flushDns = true)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            await _opGate.WaitAsync().ConfigureAwait(false);
            Interlocked.Increment(ref _busyCount);
            try
            {
                await Task.Run(delegate
                {
                    StopCore(flushDns);
                }).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        public async Task<EngineStartResult> RestartAsync(AppSettings settings, CancellationToken ct)
        {
            ThrowIfDisposed();
            await _opGate.WaitAsync(ct).ConfigureAwait(false);
            Interlocked.Increment(ref _busyCount);
            try
            {
                return await Task.Run(delegate
                {
                    if (_engine.IsRunning)
                    {
                        StopCore(false);
                    }
                    ct.ThrowIfCancellationRequested();
                    return StartCore(settings, ct);
                }, ct).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        public async Task<StrategyFinderResult> RunAutoTuneAsync(
            AppSettings settings,
            Action<string, int> onProgress,
            CancellationToken ct)
        {
            ThrowIfDisposed();
            await _opGate.WaitAsync(ct).ConfigureAwait(false);
            Interlocked.Increment(ref _busyCount);
            try
            {
                return await Task.Run(delegate
                {
                    AppSettings working = settings ?? new AppSettings();
                    SafeProgress(onProgress, L.T("v2.onboarding.running", "Bağlantınız test ediliyor..."), 5);

                    if (_engine.IsRunning)
                    {
                        StopCore(false);
                    }

                    string dnsSpec = SettingsStore.GetDnsEndpointString(working);
                    string blacklistPath = SettingsStore.ResolveDomainListPath(working);

                    StrategyFinderResult result = NetworkTools.RunProgressiveStrategyFinder(
                        dnsSpec,
                        blacklistPath,
                        true,
                        delegate { return ct.IsCancellationRequested || Volatile.Read(ref _disposed) != 0; },
                        delegate(StrategyTestRow row, int completed, int total)
                        {
                            int pct = total > 0 ? Math.Min(90, 15 + (completed * 75) / total) : 50;
                            string label = row != null && !string.IsNullOrEmpty(row.ProfileName)
                                ? row.ProfileName
                                : L.T("v2.onboarding.running", "Bağlantınız test ediliyor...");
                            SafeProgress(onProgress, label, pct);
                        },
                        NotifyEngineLog);

                    if (result == null)
                    {
                        return new StrategyFinderResult
                        {
                            Success = false,
                            Details = L.T("wizard.summary_none", "Çalışan bir bypass kademesi bulunamadı."),
                            Rows = new List<StrategyTestRow>()
                        };
                    }

                    if (!result.Cancelled && !result.IsOffline && !result.IsCaptivePortal &&
                        (result.Success || result.IsPartialSuccess))
                    {
                        // Apply optimal mode/DNS WITHOUT ever overwriting working.ScopeId
                        working.ModeId = SettingsStore.DpiModeToModeId(result.RecommendedMode);
                        string customEp;
                        working.DnsId = SettingsStore.MapStrategyToDnsId(
                            result.RecommendedDnsEndpoint,
                            result.RecommendedUseDohProxy,
                            result.RecommendedDohEndpointUrl,
                            out customEp);
                        if (string.Equals(working.DnsId, SettingsStore.DnsCustom, StringComparison.OrdinalIgnoreCase))
                        {
                            working.CustomDnsEndpoint = customEp;
                        }
                        working.BlockQuic = result.RecommendedBlockQuicInitial;

                        SettingsStore.Save(working);
                        SafeProgress(onProgress, L.T("v2.action.connecting", "Bağlanıyor..."), 95);

                        if (!result.AlreadyUnblocked)
                        {
                            StartCore(working, ct);
                        }
                        else
                        {
                            _activeSettings = working.Clone();
                        }
                    }

                    SafeProgress(onProgress, result.Details ?? string.Empty, 100);
                    return result;
                }, ct).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        public async Task<NetworkResetResult> ResetNetworkAsync(bool fullUninstall, Action<string> onProgress)
        {
            ThrowIfDisposed();
            await _opGate.WaitAsync().ConfigureAwait(false);
            Interlocked.Increment(ref _busyCount);
            try
            {
                return await Task.Run(delegate
                {
                    if (_engine.IsRunning)
                    {
                        StopCore(false);
                    }
                    return NetworkTools.ResetNetworkState(fullUninstall, onProgress);
                }).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        private EngineStartResult StartCore(AppSettings settings, CancellationToken ct)
        {
            EngineStartResult res = new EngineStartResult();
            AppSettings effective = settings ?? new AppSettings();
            SettingsStore.Normalize(effective);
            _activeSettings = effective.Clone();

            string missingDriverMsg;
            if (!CheckDriverFilesPresent(out missingDriverMsg))
            {
                res.Success = false;
                res.DriverMissing = true;
                res.ErrorMessage = missingDriverMsg;
                _lastError = missingDriverMsg;
                NotifyEngineLog("[HATA] " + missingDriverMsg);
                return res;
            }

            if (ct.IsCancellationRequested)
            {
                res.Success = false;
                res.ErrorMessage = L.T("v2.action.cancel", "İptal");
                return res;
            }

            List<string> conflicts = DetectQuickConflicts();
            if (conflicts.Count > 0)
            {
                res.ConflictWarnings.AddRange(conflicts);
                NotifyEngineLog("[UYARI] Çakışan yazılım algılandı: " + string.Join(", ", conflicts.ToArray()));
            }

            DpiEngineConfig cfg = SettingsStore.BuildEngineConfig(effective);
            res.AppliedConfig = cfg;

            if (cfg.UseDohProxy)
            {
                _dohUsedInSession = true;
                TryImportWarmDohCache();
            }

            _engine.BlockNonEuRobloxServers = effective.BlockNonEuRobloxServers;

            string err;
            bool ok = _engine.Start(cfg, out err);
            if (!ok)
            {
                string cleanErr = ErrorLogger.SanitizeText(
                    string.IsNullOrEmpty(err)
                        ? L.T("dlg.engine.unknown_err", "Bilinmeyen başlatma hatası.")
                        : err);
                res.Success = false;
                res.DriverMissing = IsDriverMissingOrBlockedError(cleanErr);
                res.ErrorMessage = cleanErr;
                _lastError = cleanErr;
                NotifyEngineLog("[HATA] Motor başlatılamadı: " + cleanErr);
                RaiseRunningStateChanged(false);
                return res;
            }

            _lastError = string.Empty;
            NetworkTools.FlushDnsCacheFast();
            RecordNetworkMemory(effective);

            NotifyEngineLog(string.Format(
                "[AKTİF] Bağlantı açıldı (Mod: {0} | Kapsam: {1} | DNS: {2} | DoH: {3})",
                effective.ModeId,
                effective.ScopeId,
                cfg.DnsIpv4 + ":" + cfg.DnsPort,
                cfg.UseDohProxy ? "Açık" : "Kapalı"));

            res.Success = true;
            RaiseRunningStateChanged(true);
            return res;
        }

        private void StopCore(bool flushDns)
        {
            bool wasRunning = _engine.IsRunning;
            try
            {
                TryExportWarmDohCache();
                if (wasRunning)
                {
                    _engine.Stop();
                }
            }
            catch (Exception ex)
            {
                NotifyEngineLog("[UYARI] Motor durdurulurken hata: " + ex.Message);
            }

            if (flushDns)
            {
                try
                {
                    NetworkTools.FlushDnsCacheFast();
                }
                catch
                {
                }
            }

            FlushPendingImportantLogs();

            if (wasRunning)
            {
                NotifyEngineLog("[DURDURULDU] Bağlantı kapatıldı.");
                RaiseRunningStateChanged(false);
            }
        }

        private void OnNetworkAddressChanged(object sender, EventArgs e)
        {
            ScheduleAutoHealDebounce();
        }

        private void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            if (e == null || e.IsAvailable)
            {
                ScheduleAutoHealDebounce();
            }
        }

        private void ScheduleAutoHealDebounce()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            try
            {
                _autoHealTimer.Change(AutoHealDebounceMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void OnAutoHealTimerElapsed(object state)
        {
            if (Volatile.Read(ref _disposed) != 0 || !IsRunning || IsBusy)
            {
                return;
            }

            AppSettings snapshot = _activeSettings;
            if (snapshot == null || !snapshot.AutoHealEnabled)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _autoHealInFlight, 1, 0) != 0)
            {
                return;
            }

            try
            {
                DateTime nowUtc = DateTime.UtcNow;
                if (_lastAutoHealUtc != DateTime.MinValue &&
                    (nowUtc - _lastAutoHealUtc).TotalSeconds < AutoHealMinCooldownSeconds)
                {
                    return;
                }
                _lastAutoHealUtc = nowUtc;

                RunAutoHealCore(snapshot);
            }
            catch (Exception ex)
            {
                NotifyEngineLog("[UYARI] Oto-onarım hatası: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _autoHealInFlight, 0);
            }
        }

        private void RunAutoHealCore(AppSettings snapshot)
        {
            if (!IsRunning || Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            string nextFp = SafeGetNetworkFingerprint();
            bool fpChanged = !string.IsNullOrEmpty(nextFp) &&
                             !string.Equals(nextFp, _currentNetFingerprint, StringComparison.OrdinalIgnoreCase);
            _currentNetFingerprint = nextFp;

            // 1. Apply remembered profile for this network (NEVER overwriting ScopeId!)
            NetworkProfileSnapshot saved;
            if (fpChanged &&
                snapshot.NetworkMemory != null &&
                snapshot.NetworkMemory.TryGetValue(nextFp, out saved) &&
                saved != null)
            {
                bool differs =
                    !string.Equals(snapshot.ModeId, saved.ModeId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(snapshot.DnsId, saved.DnsId, StringComparison.OrdinalIgnoreCase) ||
                    snapshot.BlockQuic != saved.BlockQuic;

                if (differs && _opGate.Wait(500))
                {
                    Interlocked.Increment(ref _busyCount);
                    try
                    {
                        snapshot.ModeId = SettingsStore.NormalizeModeId(saved.ModeId);
                        snapshot.DnsId = SettingsStore.NormalizeDnsId(saved.DnsId);
                        if (string.Equals(snapshot.DnsId, SettingsStore.DnsCustom, StringComparison.OrdinalIgnoreCase))
                        {
                            snapshot.CustomDnsEndpoint = saved.CustomDnsEndpoint ?? string.Empty;
                        }
                        snapshot.BlockQuic = saved.BlockQuic;

                        SettingsStore.Save(snapshot);
                        NotifyEngineLog("[AĞ HAFIZASI] Bilinen ağ algılandı; kayıtlı ayar uygulanıyor.");
                        if (_engine.IsRunning)
                        {
                            StopCore(false);
                            StartCore(snapshot, _disposeCts.Token);
                        }
                        return;
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _busyCount);
                        _opGate.Release();
                    }
                }
            }

            // 2. Always flush stale DNS & DoH caches on network change
            NetworkTools.FlushDnsCacheFast();
            _engine.ClearDohCache();
            NotifyEngineLog("[OTO-ONARIM] Ağ değişikliği algılandı; DNS önbelleği yenilendi.");

            // 3. Gate escalation with basic internet check so offline state never escalates
            if (!HasBasicInternetConnectivity(1500))
            {
                NotifyEngineLog("[OTO-ONARIM] İnternet erişimi henüz hazır değil; kademe yükseltme atlandı.");
                return;
            }

            if (NetworkTools.QuickCheckHttpsConnectivity(2500))
            {
                return;
            }

            // Brief wait & second check before escalating
            if (_disposeCts.Token.WaitHandle.WaitOne(3000))
            {
                return;
            }

            if (!IsRunning || !HasBasicInternetConnectivity(1500))
            {
                return;
            }

            if (NetworkTools.QuickCheckHttpsConnectivity(2500))
            {
                return;
            }

            TryAutoEscalateOneTier(snapshot);
        }

        private void TryAutoEscalateOneTier(AppSettings snapshot)
        {
            if (snapshot == null || !_opGate.Wait(500))
            {
                return;
            }

            Interlocked.Increment(ref _busyCount);
            try
            {
                if (!_engine.IsRunning)
                {
                    return;
                }

                string curMode = SettingsStore.NormalizeModeId(snapshot.ModeId);
                string curDns = SettingsStore.NormalizeDnsId(snapshot.DnsId);
                bool curIsDoh = curDns == SettingsStore.DnsCloudflareDoh ||
                                curDns == SettingsStore.DnsAdguardDoh ||
                                curDns == SettingsStore.DnsGoogleDoh;

                string nextMode = curMode;
                string nextDns = curDns;

                if (curMode == SettingsStore.ModeLight || curMode == SettingsStore.ModeClassic)
                {
                    nextMode = SettingsStore.ModeBalanced;
                }
                else if (curMode == SettingsStore.ModeBalanced)
                {
                    nextMode = SettingsStore.ModeSuperonline;
                }
                else if (curMode == SettingsStore.ModeSuperonline && !curIsDoh)
                {
                    nextMode = SettingsStore.ModeSuperonline;
                    nextDns = SettingsStore.DnsCloudflareDoh;
                }
                else
                {
                    NotifyEngineLog("[OTO-ONARIM] Zaten en yüksek koruma kademesi aktif.");
                    return;
                }

                // Never overwrite snapshot.ScopeId
                snapshot.ModeId = nextMode;
                snapshot.DnsId = nextDns;
                snapshot.BlockQuic = true;
                SettingsStore.Save(snapshot);

                string notice = L.F("tray.tip.autoescalate_fmt", nextMode);
                NotifyEngineLog("[OTO-YÜKSELTME] " + notice);

                StopCore(false);
                StartCore(snapshot, _disposeCts.Token);
                RaiseStatusNotice(notice);
            }
            finally
            {
                Interlocked.Decrement(ref _busyCount);
                _opGate.Release();
            }
        }

        private static bool HasBasicInternetConnectivity(int timeoutMs)
        {
            try
            {
                if (!NetworkInterface.GetIsNetworkAvailable())
                {
                    return false;
                }
            }
            catch
            {
            }

            string[] targets = new string[] { "1.1.1.1", "8.8.8.8", "208.67.222.222" };
            for (int i = 0; i < targets.Length; i++)
            {
                try
                {
                    using (TcpClient client = new TcpClient(AddressFamily.InterNetwork))
                    {
                        IAsyncResult ar = client.BeginConnect(IPAddress.Parse(targets[i]), 443, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(timeoutMs, false))
                        {
                            client.EndConnect(ar);
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        private static bool CheckDriverFilesPresent(out string errorMessage)
        {
            errorMessage = null;
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string dllPath = Path.Combine(baseDir, "WinDivert.dll");
            string sysPath = Path.Combine(baseDir, "WinDivert64.sys");

            bool hasDll = File.Exists(dllPath);
            bool hasSys = File.Exists(sysPath);
            if (hasDll && hasSys)
            {
                return true;
            }

            errorMessage = L.T(
                "v2.err.driver_body",
                "WinDivert sürücü dosyaları eksik veya antivirüs tarafından engelleniyor. Uygulama klasörünü istisna listesine ekleyip tekrar deneyin.");
            return false;
        }

        private static bool IsDriverMissingOrBlockedError(string errText)
        {
            if (string.IsNullOrEmpty(errText))
            {
                return false;
            }

            return errText.IndexOf("WinDivert", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("sürücü", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("driver", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("577", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("225", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("erişim engellendi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   errText.IndexOf("access is denied", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<string> DetectQuickConflicts()
        {
            List<string> found = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string[] conflictProcs = new string[] { "goodbyedpi", "winws", "ciadpi", "byedpi" };
                for (int i = 0; i < conflictProcs.Length; i++)
                {
                    Process[] procs = Process.GetProcessesByName(conflictProcs[i]);
                    try
                    {
                        if (procs != null && procs.Length > 0 && seen.Add(conflictProcs[i]))
                        {
                            found.Add(conflictProcs[i]);
                        }
                    }
                    finally
                    {
                        if (procs != null)
                        {
                            for (int p = 0; p < procs.Length; p++)
                            {
                                try { procs[p].Dispose(); } catch { }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                string[] conflictServices = new string[] { "GoodbyeDPI", "CloudflareWARP" };
                for (int i = 0; i < conflictServices.Length; i++)
                {
                    try
                    {
                        using (ServiceController sc = new ServiceController(conflictServices[i]))
                        {
                            if (sc.Status == ServiceControllerStatus.Running && seen.Add(conflictServices[i]))
                            {
                                found.Add(conflictServices[i]);
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return found;
        }

        private void RecordNetworkMemory(AppSettings settings)
        {
            try
            {
                string fp = SafeGetNetworkFingerprint();
                _currentNetFingerprint = fp;
                if (string.IsNullOrEmpty(fp) || settings == null)
                {
                    return;
                }

                if (settings.NetworkMemory == null)
                {
                    settings.NetworkMemory = new Dictionary<string, NetworkProfileSnapshot>(StringComparer.OrdinalIgnoreCase);
                }

                NetworkProfileSnapshot snap = new NetworkProfileSnapshot();
                snap.ModeId = settings.ModeId;
                snap.DnsId = settings.DnsId;
                snap.CustomDnsEndpoint = settings.CustomDnsEndpoint ?? string.Empty;
                snap.BlockQuic = settings.BlockQuic;
                snap.UpdatedUtcTicks = DateTime.UtcNow.Ticks;

                settings.NetworkMemory[fp] = snap;
                SettingsStore.TrimNetworkMemory(settings.NetworkMemory);
                SettingsStore.Save(settings);
            }
            catch
            {
            }
        }

        private static string SafeGetNetworkFingerprint()
        {
            try
            {
                string fp = NetworkTools.GetActiveNetworkFingerprint();
                return string.IsNullOrEmpty(fp) ? "DEFAULT" : fp;
            }
            catch
            {
                return "DEFAULT";
            }
        }

        private static string ResolveSecureAdminDohCachePath()
        {
            try
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                if (string.IsNullOrEmpty(programData))
                {
                    return null;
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
                if (!Directory.Exists(appRoot))
                {
                    Directory.CreateDirectory(appRoot, dirSec);
                }
                if ((new DirectoryInfo(appRoot).Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return null;
                }
                Directory.SetAccessControl(appRoot, dirSec);

                string cacheDir = Path.Combine(appRoot, "Cache");
                if (!Directory.Exists(cacheDir))
                {
                    Directory.CreateDirectory(cacheDir, dirSec);
                }
                if ((new DirectoryInfo(cacheDir).Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return null;
                }
                Directory.SetAccessControl(cacheDir, dirSec);

                return Path.Combine(cacheDir, DohCacheFileName);
            }
            catch
            {
                return null;
            }
        }

        private void TryImportWarmDohCache()
        {
            try
            {
                if (string.IsNullOrEmpty(_dohCachePath) || !File.Exists(_dohCachePath))
                {
                    return;
                }

                FileInfo fi = new FileInfo(_dohCachePath);
                if ((fi.Attributes & FileAttributes.ReparsePoint) != 0 || fi.Length > 256 * 1024)
                {
                    return;
                }

                string[] rawLines = File.ReadAllLines(_dohCachePath, Encoding.UTF8);
                if (rawLines == null || rawLines.Length == 0)
                {
                    return;
                }

                List<string> toImport = new List<string>(32);
                for (int i = 0; i < rawLines.Length && toImport.Count < 32; i++)
                {
                    string line = rawLines[i] != null ? rawLines[i].Trim() : string.Empty;
                    if (!string.IsNullOrEmpty(line))
                    {
                        toImport.Add(line);
                    }
                }

                if (toImport.Count > 0)
                {
                    int imported = _engine.ImportDohCacheEntries(toImport, 120);
                    if (imported > 0)
                    {
                        NotifyEngineLog(string.Format("[DOH] Önbellekten {0} kayıt yüklendi.", imported));
                    }
                }
            }
            catch
            {
            }
        }

        private void TryExportWarmDohCache()
        {
            try
            {
                if (string.IsNullOrEmpty(_dohCachePath))
                {
                    return;
                }

                List<string> entries = _engine.ExportDohCacheEntries(32);
                bool hasEntries = entries != null && entries.Count > 0;
                if (!hasEntries && !_dohUsedInSession)
                {
                    return;
                }

                if (File.Exists(_dohCachePath) &&
                    (new FileInfo(_dohCachePath).Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return;
                }

                if (hasEntries)
                {
                    string content = string.Join(Environment.NewLine, entries.ToArray()) + Environment.NewLine;
                    SettingsStore.WriteFileAtomicUtf8(_dohCachePath, content);
                }
                else if (File.Exists(_dohCachePath))
                {
                    SettingsStore.WriteFileAtomicUtf8(_dohCachePath, string.Empty);
                }
            }
            catch
            {
            }
        }

        private void HandleEngineFaulted(string message)
        {
            string clean = ErrorLogger.SanitizeText(message ?? string.Empty);
            _lastError = clean;
            NotifyEngineLog("[HATA] " + clean);
            RaiseRunningStateChanged(false);

            Action<string> handler = Faulted;
            if (handler != null)
            {
                try { handler(clean); } catch { }
            }
        }

        private void RaiseRunningStateChanged(bool running)
        {
            Action<bool> handler = RunningStateChanged;
            if (handler != null)
            {
                try { handler(running); } catch { }
            }
        }

        private void RaiseStatusNotice(string message)
        {
            Action<string> handler = StatusNotice;
            if (handler != null)
            {
                try { handler(message); } catch { }
            }
        }

        private static void SafeProgress(Action<string, int> callback, string status, int percent)
        {
            if (callback == null)
            {
                return;
            }
            try
            {
                callback(status ?? string.Empty, Math.Max(0, Math.Min(100, percent)));
            }
            catch
            {
            }
        }

        private static void MirrorImportantLineToErrorLogger(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }
            if (line.IndexOf("[HATA]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("[ERROR]", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ErrorLogger.Error("Engine", line);
            }
            else if (line.IndexOf("[UYARI]", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("[WARN]", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ErrorLogger.Warn("Engine", line);
            }
        }

        private void FlushPendingImportantLogs()
        {
            string item;
            int guard = 0;
            while (guard++ < MaxLogQueueSize && _logQueue.TryDequeue(out item))
            {
                Interlocked.Decrement(ref _logQueueCount);
                MirrorImportantLineToErrorLogger(item);
            }
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException("EngineController");
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try { _disposeCts.Cancel(); } catch { }

            try
            {
                NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
                NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
            }
            catch
            {
            }

            try { _autoHealTimer.Dispose(); } catch { }

            try
            {
                _engine.OnLog -= NotifyEngineLog;
                _engine.OnEngineFaulted -= HandleEngineFaulted;
                TryExportWarmDohCache();
                if (_engine.IsRunning)
                {
                    _engine.Stop();
                }
                _engine.Dispose();
            }
            catch
            {
            }

            FlushPendingImportantLogs();

            try { _opGate.Dispose(); } catch { }
            try { _disposeCts.Dispose(); } catch { }
        }
    }
}
