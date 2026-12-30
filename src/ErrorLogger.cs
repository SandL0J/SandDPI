using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SandDPI
{
    /// <summary>
    /// Lightweight, thread-safe, privacy-sanitized rotating file logger and global crash recorder.
    /// Never called in the packet hot path; captures lifecycle events, warnings, errors, and unhandled exceptions.
    /// </summary>
    public static class ErrorLogger
    {
        private const long DefaultMaxLogBytes = 1024L * 1024L; // 1 MB per log file
        private const int MaxRotatedFiles = 2; // sanddpi.log + .1 + .2 (max ~3 MB total)

        private static readonly object WriteLock = new object();
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly Regex UsersPathRegex = new Regex(@"[A-Za-z]:\\Users\\[^\\\r\n\s""']+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OneDrivePathRegex = new Regex(@"\\OneDrive[^\\\r\n\s""']*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PrivateNextDnsRegex = new Regex(@"(https?://(?:[A-Za-z0-9-]+\.)?nextdns\.io)/[^\s""'<>)\]]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PrivateControlDRegex = new Regex(@"(https?://(?:[A-Za-z0-9-]+\.)?controld\.com)/[^\s""'<>)\]]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PrivateDohTokenPathRegex = new Regex(@"(https?://[^\s/""'<>)\]]+/dns-query)/[^\s""'<>)\]]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SupportReportSniLogRegex = new Regex(@"(\[(?:TLS-SNI(?:-v6)?|HTTP)\]\s+)(?!\()([^\s\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SupportReportLastSniRegex = new Regex(@"((?:Son|Last)\s+SNI\s*:(?>[ \t]*))(?!(?:-|Bekleniyor|Waiting)[ \t]*(?:\r|\n|$))([^\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static int _globalHandlersInstalled;
        private static int _sessionInitialized;
        private static string _logFilePathOverride;
        private static long _maxLogBytes = DefaultMaxLogBytes;

        public static string LogFilePath
        {
            get
            {
                string ov = _logFilePathOverride;
                if (!string.IsNullOrEmpty(ov))
                {
                    return ov;
                }
                return Path.Combine(ResolveDefaultLogDirectory(), "sanddpi.log");
            }
        }

        public static string LogDirectory
        {
            get
            {
                try
                {
                    return Path.GetDirectoryName(LogFilePath);
                }
                catch
                {
                    return ResolveDefaultLogDirectory();
                }
            }
        }

        internal static void ConfigureForTests(string customLogFilePath, long maxBytes)
        {
            lock (WriteLock)
            {
                _logFilePathOverride = customLogFilePath;
                _maxLogBytes = maxBytes > 0 ? maxBytes : DefaultMaxLogBytes;
            }
        }

        public static void Initialize()
        {
            if (Interlocked.Exchange(ref _sessionInitialized, 1) != 0)
            {
                return;
            }

            try
            {
                string osBuild = GetOsBuildDescription();
                bool is64Os = Environment.Is64BitOperatingSystem;
                bool is64Proc = Environment.Is64BitProcess;
                bool isAdmin = IsProcessElevated();
                string dnscacheStatus = GetDnsCacheServiceStatus();
                int activeNicCount = CountActiveNetworkInterfaces();

                string banner = string.Format(
                    "=== Oturum Başlatıldı | SandDPI v{0} | OS: {1} | x64OS={2} x64Proc={3} | Admin={4} | Dnscache={5} | ActiveNICs={6} | PID={7} ===",
                    NetworkTools.CurrentVersion,
                    osBuild,
                    is64Os,
                    is64Proc,
                    isAdmin,
                    dnscacheStatus,
                    activeNicCount,
                    Process.GetCurrentProcess().Id);
                Info("Session", banner);
            }
            catch
            {
            }
        }

        public static void InstallGlobalHandlers()
        {
            Initialize();

            if (Interlocked.Exchange(ref _globalHandlersInstalled, 1) != 0)
            {
                return;
            }

            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            }
            catch
            {
            }

            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                Fatal("UI.ThreadException", "Yakalanmayan arayüz iş parçacığı hatası", e != null ? e.Exception : null);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e != null ? e.ExceptionObject as Exception : null;
                string extra = (ex == null && e != null && e.ExceptionObject != null)
                    ? e.ExceptionObject.ToString()
                    : "Yakalanmayan uygulama alanı hatası (IsTerminating=" + (e != null && e.IsTerminating) + ")";
                Fatal("AppDomain.UnhandledException", extra, ex);
            };

            TaskScheduler.UnobservedTaskException += delegate(object sender, UnobservedTaskExceptionEventArgs e)
            {
                if (e != null)
                {
                    Error("TaskScheduler.Unobserved", "Gözlemlenmeyen arka plan görevi hatası", e.Exception);
                    try { e.SetObserved(); } catch { }
                }
            };
        }

        public static void Info(string category, string message)
        {
            WriteEntry("INFO", category, message, null);
        }

        public static void Warn(string category, string message)
        {
            WriteEntry("WARN", category, message, null);
        }

        public static void Error(string category, string message, Exception ex = null)
        {
            WriteEntry("ERROR", category, message, ex);
        }

        public static void Fatal(string category, string message, Exception ex = null)
        {
            WriteEntry("FATAL", category, message, ex);
        }

        public static string SanitizeText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = UsersPathRegex.Replace(text, @"C:\Users\<user>");
            result = OneDrivePathRegex.Replace(result, @"\OneDrive");
            result = PrivateNextDnsRegex.Replace(result, "$1/[REDACTED]");
            result = PrivateControlDRegex.Replace(result, "$1/[REDACTED]");
            result = PrivateDohTokenPathRegex.Replace(result, "$1/[REDACTED]");
            return result;
        }

        public static string SanitizeForSupportReport(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = SanitizeText(text);
            result = SupportReportSniLogRegex.Replace(result, "$1[REDACTED_HOST]");
            result = SupportReportLastSniRegex.Replace(result, "$1[REDACTED_HOST]");
            return result;
        }

        public static List<string> ReadRecentEntries(int maxLines = 80)
        {
            List<string> result = new List<string>();
            if (maxLines <= 0)
            {
                return result;
            }

            lock (WriteLock)
            {
                try
                {
                    string path = LogFilePath;
                    if (!File.Exists(path))
                    {
                        return result;
                    }

                    Queue<string> ring = new Queue<string>(maxLines + 1);
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            ring.Enqueue(line);
                            if (ring.Count > maxLines)
                            {
                                ring.Dequeue();
                            }
                        }
                    }

                    result.AddRange(ring);
                }
                catch
                {
                }
            }
            return result;
        }

        private static void WriteEntry(string level, string category, string message, Exception ex)
        {
            try
            {
                StringBuilder sb = new StringBuilder(256);
                sb.Append('[');
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                sb.Append("] [");
                sb.Append(level);
                sb.Append("] [");
                sb.Append(string.IsNullOrEmpty(category) ? "App" : category);
                sb.Append("] ");
                sb.Append(SanitizeText(message ?? string.Empty));
                sb.AppendLine();

                if (ex != null)
                {
                    AppendExceptionDetails(sb, ex, 0);
                }

                string entryText = sb.ToString();

                lock (WriteLock)
                {
                    string path = LogFilePath;
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    bool isNewFile = !File.Exists(path);
                    if (!isNewFile)
                    {
                        RotateIfNeededLocked(path);
                        isNewFile = !File.Exists(path);
                    }

                    if (isNewFile)
                    {
                        string header = string.Format(
                            "# SandDPI v{0} | OS: {1} | CLR: {2} | x64: {3} | PID: {4}{5}",
                            NetworkTools.CurrentVersion,
                            Environment.OSVersion,
                            Environment.Version,
                            Environment.Is64BitProcess,
                            Process.GetCurrentProcess().Id,
                            Environment.NewLine);
                        File.AppendAllText(path, header, Utf8NoBom);
                    }

                    File.AppendAllText(path, entryText, Utf8NoBom);
                }
            }
            catch
            {
                // Logger must never throw into application flow
            }
        }

        private static void AppendExceptionDetails(StringBuilder sb, Exception ex, int depth)
        {
            if (ex == null || depth > 5)
            {
                return;
            }

            string indent = new string(' ', (depth + 1) * 2);
            sb.Append(indent);
            sb.Append(ex.GetType().FullName);
            sb.Append(": ");
            sb.AppendLine(SanitizeText(ex.Message ?? string.Empty));

            if (!string.IsNullOrEmpty(ex.StackTrace))
            {
                string[] frames = SanitizeText(ex.StackTrace).Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int maxFrames = Math.Min(frames.Length, 20);
                for (int i = 0; i < maxFrames; i++)
                {
                    sb.Append(indent);
                    sb.Append("  ");
                    sb.AppendLine(frames[i].Trim());
                }
            }

            AggregateException agg = ex as AggregateException;
            if (agg != null && agg.InnerExceptions != null && agg.InnerExceptions.Count > 0)
            {
                for (int i = 0; i < agg.InnerExceptions.Count && i < 4; i++)
                {
                    AppendExceptionDetails(sb, agg.InnerExceptions[i], depth + 1);
                }
            }
            else if (ex.InnerException != null)
            {
                AppendExceptionDetails(sb, ex.InnerException, depth + 1);
            }
        }

        private static void RotateIfNeededLocked(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < _maxLogBytes)
                {
                    return;
                }

                string oldest = path + "." + MaxRotatedFiles.ToString();
                if (File.Exists(oldest))
                {
                    File.Delete(oldest);
                }

                for (int i = MaxRotatedFiles - 1; i >= 1; i--)
                {
                    string src = path + "." + i.ToString();
                    string dst = path + "." + (i + 1).ToString();
                    if (File.Exists(src))
                    {
                        File.Move(src, dst);
                    }
                }

                File.Move(path, path + ".1");
            }
            catch
            {
            }
        }

        private static string GetOsBuildDescription()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (key != null)
                    {
                        string productName = key.GetValue("ProductName") as string;
                        string currentBuild = key.GetValue("CurrentBuild") as string;
                        object ubrObj = key.GetValue("UBR");
                        string displayVersion = key.GetValue("DisplayVersion") as string;
                        if (!string.IsNullOrEmpty(currentBuild))
                        {
                            string verPart = !string.IsNullOrEmpty(displayVersion) ? (" " + displayVersion) : string.Empty;
                            string ubrPart = ubrObj != null ? ("." + ubrObj.ToString()) : string.Empty;
                            string namePart = !string.IsNullOrEmpty(productName) ? productName : Environment.OSVersion.ToString();
                            return string.Format("{0}{1} (Build {2}{3})", namePart, verPart, currentBuild, ubrPart);
                        }
                    }
                }
            }
            catch
            {
            }

            return Environment.OSVersion.ToString();
        }

        private static bool IsProcessElevated()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (identity == null)
                    {
                        return false;
                    }
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string GetDnsCacheServiceStatus()
        {
            try
            {
                using (ServiceController sc = new ServiceController("Dnscache"))
                {
                    return sc.Status.ToString();
                }
            }
            catch
            {
                return "Unknown";
            }
        }

        private static int CountActiveNetworkInterfaces()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                if (nics == null)
                {
                    return 0;
                }
                int count = 0;
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic != null &&
                        nic.OperationalStatus == OperationalStatus.Up &&
                        nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        count++;
                    }
                }
                return count;
            }
            catch
            {
                return -1;
            }
        }

        private static string ResolveDefaultLogDirectory()
        {
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localAppData))
                {
                    return Path.Combine(Path.Combine(localAppData, "SandDPI"), "logs");
                }
            }
            catch
            {
            }
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        }
    }
}
