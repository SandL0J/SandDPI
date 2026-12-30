using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SandDPI
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Global\SandDPI_SingleInstance";
        internal const string ShowExistingMessageName = "SandDPI_ShowExistingInstance_Msg";
        private const int DefaultMutexWaitMs = 1000;
        private const int RelaunchMutexWaitMs = 5000;
        private const int MutexRetryIntervalMs = 200;
        private static readonly IntPtr HwndBroadcast = new IntPtr(0xFFFF);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        internal static readonly uint ShowExistingInstanceMsg = RegisterWindowMessage(ShowExistingMessageName);

        [STAThread]
        private static int Main(string[] args)
        {
            bool isAutoStart = HasArg(args, "--autostart");
            bool isUninstallCleanup = HasArg(args, "--uninstall-cleanup");
            bool isWaitMutex = HasArg(args, "--updated") || HasArg(args, "--wait-mutex");

            SetBaseWorkingDirectory();

            if (isUninstallCleanup)
            {
                try
                {
                    NetworkTools.ResetNetworkState(true);
                }
                catch (Exception ex)
                {
                    try
                    {
                        ErrorLogger.Error("Program.UninstallCleanup", "Temiz kaldırma sırasında hata oluştu", ex);
                    }
                    catch
                    {
                    }
                }
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (IsRunningFromTempArchiveTrap())
            {
                ErrorLogger.Warn("Program.StartupGuard", "SandDPI geçici/ZIP klasöründen başlatılmaya çalışıldı: " + AppDomain.CurrentDomain.BaseDirectory);
                MessageBox.Show(
                    "SandDPI'yı doğrudan ZIP içinden çalıştıramazsınız.\n" +
                    "Önce tüm dosyaları bir klasöre çıkarın (Extract All / Tümünü Ayıkla) ve SandDPI.exe'yi o klasörden başlatın.\n\n" +
                    "You cannot run SandDPI directly from inside a ZIP archive.\n" +
                    "Please extract all files to a folder first (Extract All) and run SandDPI.exe from there.",
                    "SandDPI",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return 0;
            }

            Mutex instanceMutex = null;
            int waitBudgetMs = isWaitMutex ? RelaunchMutexWaitMs : DefaultMutexWaitMs;
            bool acquired = TryAcquireSingleInstanceMutex(waitBudgetMs, out instanceMutex);

            if (!acquired)
            {
                if (instanceMutex != null)
                {
                    instanceMutex.Dispose();
                }

                bool signalled = false;
                if (ShowExistingInstanceMsg != 0)
                {
                    try
                    {
                        signalled = PostMessage(HwndBroadcast, ShowExistingInstanceMsg, IntPtr.Zero, IntPtr.Zero);
                    }
                    catch
                    {
                        signalled = false;
                    }
                }

                if (!signalled)
                {
                    MessageBox.Show(
                        "SandDPI zaten çalışıyor!\nLütfen sistem tepsisini (sağ alt saat yanındaki kalkan simgesi) kontrol edin.",
                        "SandDPI",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return 0;
            }

            try
            {
                ErrorLogger.InstallGlobalHandlers();
                ErrorLogger.Info("Program", "SandDPI başlatılıyor (autostart=" + isAutoStart + ")");
                using (MainForm mainForm = new MainForm(isAutoStart))
                {
                    Application.Run(mainForm);
                }
                ErrorLogger.Info("Program", "SandDPI normal olarak kapatıldı.");
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    ErrorLogger.Fatal("Program.Main", "Uygulama başlatma/çalışma sırasında beklenmeyen hata", ex);
                }
                catch
                {
                }

                try
                {
                    NetworkTools.FlushDnsCacheFast();
                }
                catch
                {
                }

                try
                {
                    string logPath = @"%LocalAppData%\SandDPI\logs\sanddpi.log";
                    try
                    {
                        if (!string.IsNullOrEmpty(ErrorLogger.LogFilePath))
                        {
                            logPath = ErrorLogger.LogFilePath;
                        }
                    }
                    catch
                    {
                    }

                    string summary = ex != null && !string.IsNullOrEmpty(ex.Message)
                        ? ex.Message
                        : "Bilinmeyen hata / Unknown error";

                    MessageBox.Show(
                        "SandDPI beklenmeyen bir hata nedeniyle kapatıldı.\n" +
                        "Hata: " + summary + "\n\n" +
                        "Ayrıntılı kayıt dosyası:\n" + logPath + "\n\n" +
                        "SandDPI encountered an unexpected error and had to close.\n" +
                        "See the log file above for details.",
                        "SandDPI — Hata / Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                catch
                {
                }

                return 1;
            }
            finally
            {
                if (instanceMutex != null)
                {
                    try
                    {
                        instanceMutex.ReleaseMutex();
                    }
                    catch
                    {
                    }
                    instanceMutex.Dispose();
                }
            }
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null || string.IsNullOrEmpty(flag))
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void SetBaseWorkingDirectory()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(baseDir) && Directory.Exists(baseDir))
                {
                    Directory.SetCurrentDirectory(baseDir);
                }
            }
            catch
            {
                // Working directory fallback
            }
        }

        private static bool TryAcquireSingleInstanceMutex(int maxWaitMs, out Mutex acquiredMutex)
        {
            acquiredMutex = null;
            Stopwatch sw = Stopwatch.StartNew();

            while (true)
            {
                bool createdNew = false;
                Mutex mutex = null;
                try
                {
                    mutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
                }
                catch (UnauthorizedAccessException)
                {
                    createdNew = false;
                    mutex = null;
                }

                if (createdNew && mutex != null)
                {
                    acquiredMutex = mutex;
                    return true;
                }

                if (mutex != null)
                {
                    try
                    {
                        while (true)
                        {
                            int remaining = maxWaitMs - (int)sw.ElapsedMilliseconds;
                            if (remaining <= 0)
                            {
                                break;
                            }

                            int step = remaining < MutexRetryIntervalMs ? remaining : MutexRetryIntervalMs;
                            try
                            {
                                if (mutex.WaitOne(step))
                                {
                                    acquiredMutex = mutex;
                                    return true;
                                }
                            }
                            catch (AbandonedMutexException)
                            {
                                acquiredMutex = mutex;
                                return true;
                            }
                        }
                    }
                    catch
                    {
                    }

                    mutex.Dispose();
                    return false;
                }

                int remainingAfterAuth = maxWaitMs - (int)sw.ElapsedMilliseconds;
                if (remainingAfterAuth <= 0)
                {
                    return false;
                }

                Thread.Sleep(remainingAfterAuth < MutexRetryIntervalMs ? remainingAfterAuth : MutexRetryIntervalMs);
            }
        }

        private static bool IsRunningFromTempArchiveTrap()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(baseDir))
                {
                    return false;
                }

                string fullBaseDir = NormalizeDirPath(baseDir);
                string fullTempDir = NormalizeDirPath(Path.GetTempPath());
                if (string.IsNullOrEmpty(fullBaseDir) || string.IsNullOrEmpty(fullTempDir))
                {
                    return false;
                }

                bool insideTemp = fullBaseDir.StartsWith(fullTempDir, StringComparison.OrdinalIgnoreCase);
                if (!insideTemp)
                {
                    return false;
                }

                bool explorerZipTrap =
                    fullBaseDir.IndexOf("Temp", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    fullBaseDir.IndexOf(".zip", StringComparison.OrdinalIgnoreCase) >= 0;
                if (explorerZipTrap)
                {
                    return true;
                }

                bool hasWinDivertDll = File.Exists(Path.Combine(fullBaseDir, "WinDivert.dll"));
                bool hasWinDivertSys = File.Exists(Path.Combine(fullBaseDir, "WinDivert64.sys"));
                bool hasListsDir = Directory.Exists(Path.Combine(fullBaseDir, "lists"));

                if ((!hasWinDivertDll || !hasWinDivertSys) && !hasListsDir)
                {
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private static string NormalizeDirPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            string full = Path.GetFullPath(path.Trim());
            if (!full.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                full += Path.DirectorySeparatorChar;
            }
            return full;
        }
    }
}
