using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SandDPI
{
    public sealed class UpdateDownloadResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string ExtractedExePath { get; set; }
        public string StagingDir { get; set; }
        public string Version { get; set; }
        public string Sha256 { get; set; }
    }

    public static class AutoUpdater
    {
        private const string RepoPathPrefix = "/SandL0J/SandDPI/";
        private const string TargetExeFileName = "SandDPI.exe";
        private const string UpdaterUserAgent = "SandDPI-Updater/" + NetworkTools.CurrentVersion;
        private const long MaxDownloadBytes = 150L * 1024L * 1024L;
        private const int HttpTimeoutMs = 30000;
        private const int MaxZipEntries = 512;
        private const long MaxExtractedBytes = 200L * 1024L * 1024L;
        private static readonly char[] UnsafeCmdChars = new char[] { '"', '\r', '\n', '&', '^', '!', '%', '|', '<', '>', '(', ')' };
        private static readonly Regex VersionInUrlRegex = new Regex(@"v?(\d+\.\d+(?:\.\d+)*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static Task<UpdateDownloadResult> DownloadAndStageUpdateAsync(
            string downloadUrl,
            string expectedSha256OrNull,
            Action<int> onProgress)
        {
            return Task.Run(delegate
            {
                return DownloadAndStageUpdateInternal(downloadUrl, expectedSha256OrNull, onProgress);
            });
        }

        public static bool LaunchSelfReplaceAndRestart(
            string stagingDir,
            string currentExePath,
            out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(stagingDir))
            {
                error = "Geçersiz güncelleme klasörü.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(currentExePath))
            {
                error = "Geçerli uygulama yolu bulunamadı.";
                return false;
            }

            string fullStagingDir;
            string fullCurrentExe;
            string targetDir;
            try
            {
                fullStagingDir = Path.GetFullPath(stagingDir.Trim());
                fullCurrentExe = Path.GetFullPath(currentExePath.Trim());
                targetDir = Path.GetDirectoryName(fullCurrentExe);
            }
            catch (Exception ex)
            {
                error = "Dosya yolu çözümlenemedi: " + ex.Message;
                return false;
            }

            if (string.IsNullOrEmpty(targetDir) || !Directory.Exists(targetDir))
            {
                error = "Hedef uygulama klasörü bulunamadı.";
                return false;
            }

            string stagedExePath = Path.Combine(fullStagingDir, TargetExeFileName);
            if (!File.Exists(stagedExePath))
            {
                error = "İndirilen paket içinde SandDPI.exe bulunamadı.";
                return false;
            }

            string stagedListsDir = Path.Combine(fullStagingDir, "lists");
            string targetListsDir = Path.Combine(targetDir, "lists");

            if (HasUnsafeCmdChars(fullStagingDir) ||
                HasUnsafeCmdChars(fullCurrentExe) ||
                HasUnsafeCmdChars(targetDir) ||
                HasUnsafeCmdChars(stagedExePath) ||
                HasUnsafeCmdChars(stagedListsDir) ||
                HasUnsafeCmdChars(targetListsDir))
            {
                error = "Uygulama yolunda desteklenmeyen karakter bulunuyor.";
                return false;
            }

            int currentPid = Process.GetCurrentProcess().Id;
            string scriptDir;
            try
            {
                scriptDir = CreateSecureAdminStagingDirectory("sanddpi_script_");
            }
            catch (Exception ex)
            {
                error = "Güvenli geçici güncelleme klasörü oluşturulamadı: " + ex.Message;
                return false;
            }
            string scriptPath = Path.Combine(
                scriptDir,
                "sanddpi_update_" + Guid.NewGuid().ToString("N") + ".cmd");

            if (HasUnsafeCmdChars(scriptDir) || HasUnsafeCmdChars(scriptPath))
            {
                TryDeleteDirectory(scriptDir);
                error = "Geçici güncelleme yolunda desteklenmeyen karakter bulunuyor.";
                return false;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("setlocal");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("set \"PID=" + currentPid.ToString() + "\"");
            sb.AppendLine("set \"STAGING_DIR=" + EscapeCmdPercent(fullStagingDir) + "\"");
            sb.AppendLine("set \"STAGED_EXE=" + EscapeCmdPercent(stagedExePath) + "\"");
            sb.AppendLine("set \"STAGED_LISTS=" + EscapeCmdPercent(stagedListsDir) + "\"");
            sb.AppendLine("set \"TARGET_DIR=" + EscapeCmdPercent(targetDir) + "\"");
            sb.AppendLine("set \"TARGET_EXE=" + EscapeCmdPercent(fullCurrentExe) + "\"");
            sb.AppendLine("set \"TARGET_LISTS=" + EscapeCmdPercent(targetListsDir) + "\"");
            sb.AppendLine("set /a RETRIES=0");
            sb.AppendLine(":wait_exit");
            sb.AppendLine("tasklist /FI \"PID eq %PID%\" /FO CSV /NH 2>nul | findstr /C:\",\\\"%PID%\\\",\" >nul");
            sb.AppendLine("if errorlevel 1 goto exited");
            sb.AppendLine("set /a RETRIES+=1");
            sb.AppendLine("if %RETRIES% GEQ 60 goto exited");
            sb.AppendLine("ping 127.0.0.1 -n 2 >nul");
            sb.AppendLine("goto wait_exit");
            sb.AppendLine(":exited");
            sb.AppendLine("ping 127.0.0.1 -n 2 >nul");
            sb.AppendLine("set /a COPY_TRY=0");
            sb.AppendLine(":copy_exe");
            sb.AppendLine("copy /Y \"%STAGED_EXE%\" \"%TARGET_EXE%\" >nul 2>&1");
            sb.AppendLine("if not errorlevel 1 goto copy_ok");
            sb.AppendLine("set /a COPY_TRY+=1");
            sb.AppendLine("if %COPY_TRY% GEQ 10 goto copy_failed");
            sb.AppendLine("ping 127.0.0.1 -n 2 >nul");
            sb.AppendLine("goto copy_exe");
            sb.AppendLine(":copy_failed");
            sb.AppendLine("start \"\" /D \"%TARGET_DIR%\" \"%TARGET_EXE%\"");
            sb.AppendLine("goto cleanup");
            sb.AppendLine(":copy_ok");
            sb.AppendLine("if not exist \"%STAGED_LISTS%\\*.txt\" goto start_app");
            sb.AppendLine("if not exist \"%TARGET_LISTS%\" mkdir \"%TARGET_LISTS%\" >nul 2>&1");
            sb.AppendLine("for %%f in (\"%STAGED_LISTS%\\*.txt\") do if not exist \"%TARGET_LISTS%\\%%~nxf\" copy /Y \"%%~ff\" \"%TARGET_LISTS%\\%%~nxf\" >nul 2>&1");
            sb.AppendLine(":start_app");
            sb.AppendLine("start \"\" /D \"%TARGET_DIR%\" \"%TARGET_EXE%\"");
            sb.AppendLine(":cleanup");
            sb.AppendLine("rmdir /S /Q \"%STAGING_DIR%\" >nul 2>&1");
            sb.AppendLine("del /F /Q \"%~f0\" >nul 2>&1 & rmdir /Q \"" + EscapeCmdPercent(scriptDir) + "\" >nul 2>&1");
            sb.AppendLine("endlocal");

            try
            {
                UTF8Encoding utf8NoBom = new UTF8Encoding(false);
                File.WriteAllText(scriptPath, sb.ToString(), utf8NoBom);

                string cmdExePath = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                if (!File.Exists(cmdExePath))
                {
                    TryDeleteDirectory(scriptDir);
                    error = "Sistem komut yorumlayıcısı (System32\\cmd.exe) bulunamadı.";
                    return false;
                }

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = cmdExePath;
                psi.Arguments = "/c \"" + scriptPath + "\"";
                psi.WorkingDirectory = Environment.SystemDirectory;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process started = Process.Start(psi))
                {
                    if (started == null)
                    {
                        TryDeleteDirectory(scriptDir);
                        error = "Güncelleme yardımcı betiği başlatılamadı.";
                        return false;
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                TryDeleteDirectory(scriptDir);
                error = "Güncelleme başlatılamadı: " + ex.Message;
                return false;
            }
        }

        private static UpdateDownloadResult DownloadAndStageUpdateInternal(
            string downloadUrl,
            string expectedSha256OrNull,
            Action<int> onProgress)
        {
            UpdateDownloadResult result = new UpdateDownloadResult();
            result.Success = false;

            Uri validatedUri;
            string urlError;
            if (!TryValidateGitHubDownloadUrl(downloadUrl, out validatedUri, out urlError))
            {
                result.Message = urlError;
                return result;
            }

            string normalizedExpected = NormalizeSha256(expectedSha256OrNull ?? string.Empty);
            if (!IsValidSha256Hex(normalizedExpected))
            {
                result.Message = "Güncelleme paketi için geçerli SHA-256 doğrulama özeti bulunamadı. Güvenlik nedeniyle otomatik kurulum iptal edildi.";
                return result;
            }

            string stagingDir = null;
            try
            {
                stagingDir = CreateSecureAdminStagingDirectory("SandDPI_Update_");
                string zipPath = Path.Combine(stagingDir, "update_package.zip");
                EnableTls12();
                ReportProgress(onProgress, 0);

                DownloadFileWithProgress(validatedUri, zipPath, onProgress);

                ReportProgress(onProgress, 92);
                string actualSha256 = ComputeFileSha256Hex(zipPath);
                result.Sha256 = actualSha256;

                if (!string.Equals(actualSha256, normalizedExpected, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteDirectory(stagingDir);
                    result.Message = "SHA-256 doğrulaması başarısız oldu. İndirilen dosya bozuk veya eşleşmiyor.";
                    return result;
                }

                ReportProgress(onProgress, 95);
                string extractedExePath;
                string extractError;
                if (!ExtractUpdateZipSafely(zipPath, stagingDir, out extractedExePath, out extractError))
                {
                    TryDeleteDirectory(stagingDir);
                    result.Message = extractError;
                    return result;
                }

                TryDeleteFile(zipPath);

                string detectedVersion = DetectVersion(extractedExePath, downloadUrl);
                ReportProgress(onProgress, 100);

                result.Success = true;
                result.ExtractedExePath = extractedExePath;
                result.StagingDir = stagingDir;
                result.Version = detectedVersion;
                result.Message = !string.IsNullOrEmpty(detectedVersion)
                    ? string.Format("Sürüm {0} indirildi ve kuruluma hazırlandı.", detectedVersion)
                    : "Güncelleme indirildi ve kuruluma hazırlandı.";
                return result;
            }
            catch (Exception ex)
            {
                TryDeleteDirectory(stagingDir);
                result.Success = false;
                result.Message = "Güncelleme indirilemedi: " + ex.Message;
                return result;
            }
        }

        private static bool TryValidateGitHubDownloadUrl(string downloadUrl, out Uri uri, out string error)
        {
            uri = null;
            error = null;

            if (string.IsNullOrWhiteSpace(downloadUrl))
            {
                error = "İndirme adresi boş.";
                return false;
            }

            if (!Uri.TryCreate(downloadUrl.Trim(), UriKind.Absolute, out uri))
            {
                error = "Geçersiz indirme adresi.";
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                error = "Güvenlik nedeniyle yalnızca HTTPS indirme adresleri desteklenir.";
                return false;
            }

            string host = uri.Host ?? string.Empty;
            if (!string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                error = "Yalnızca GitHub (SandL0J/SandDPI) indirme adreslerine izin verilir.";
                return false;
            }

            string unescapedPath = Uri.UnescapeDataString(uri.AbsolutePath ?? string.Empty);
            if (!uri.AbsolutePath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase) ||
                !unescapedPath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase) ||
                unescapedPath.IndexOf("..", StringComparison.Ordinal) >= 0)
            {
                error = "İndirme adresi SandL0J/SandDPI deposuna ait değil.";
                return false;
            }

            return true;
        }

        private static bool IsAllowedRedirectUri(Uri uri)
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
                string unescapedPath = Uri.UnescapeDataString(uri.AbsolutePath ?? string.Empty);
                return uri.AbsolutePath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase) &&
                       unescapedPath.StartsWith(RepoPathPrefix, StringComparison.OrdinalIgnoreCase) &&
                       unescapedPath.IndexOf("..", StringComparison.Ordinal) < 0;
            }

            return string.Equals(host, "objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(host, "release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(host, "codeload.github.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsValidSha256Hex(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64)
            {
                return false;
            }
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    return false;
                }
            }
            return true;
        }

        private static string CreateSecureAdminStagingDirectory(string prefix)
        {
            string commonAppData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string appRoot = !string.IsNullOrEmpty(commonAppData)
                ? Path.Combine(commonAppData, "SandDPI")
                : null;
            string baseRoot = !string.IsNullOrEmpty(appRoot)
                ? Path.Combine(appRoot, "UpdateStaging")
                : Path.Combine(Path.GetTempPath(), "SandDPI_UpdateStaging");

            DirectorySecurity dirSec = new DirectorySecurity();
            dirSec.SetAccessRuleProtection(true, false);
            SecurityIdentifier adminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            SecurityIdentifier systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            dirSec.AddAccessRule(new FileSystemAccessRule(
                adminsSid,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
            dirSec.AddAccessRule(new FileSystemAccessRule(
                systemSid,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));

            if (!string.IsNullOrEmpty(appRoot))
            {
                EnsureSecureNonReparseDirectory(appRoot, dirSec);
            }

            EnsureSecureNonReparseDirectory(baseRoot, dirSec);

            string dirPath = Path.Combine(baseRoot, prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dirPath, dirSec);
            Directory.SetAccessControl(dirPath, dirSec);
            return dirPath;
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

        private static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            }
            catch
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            }
        }

        private static void DownloadFileWithProgress(Uri uri, string destinationPath, Action<int> onProgress)
        {
            Uri currentUri = uri;
            const int maxRedirects = 10;

            for (int redirectCount = 0; redirectCount <= maxRedirects; redirectCount++)
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(currentUri);
                request.Method = "GET";
                request.UserAgent = UpdaterUserAgent;
                request.Accept = "application/octet-stream, application/zip, */*";
                request.AllowAutoRedirect = false;
                request.KeepAlive = false;
                request.Timeout = HttpTimeoutMs;
                request.ReadWriteTimeout = HttpTimeoutMs;
                request.Proxy = WebRequest.DefaultWebProxy;

                HttpWebResponse response = null;
                try
                {
                    response = (HttpWebResponse)request.GetResponse();
                }
                catch (WebException wex)
                {
                    HttpWebResponse errResp = wex.Response as HttpWebResponse;
                    if (errResp != null)
                    {
                        int errStatus = (int)errResp.StatusCode;
                        if (errStatus == 301 || errStatus == 302 || errStatus == 303 || errStatus == 307 || errStatus == 308)
                        {
                            response = errResp;
                        }
                        else
                        {
                            errResp.Close();
                            throw;
                        }
                    }
                    else
                    {
                        throw;
                    }
                }

                using (response)
                {
                    int statusInt = (int)response.StatusCode;
                    if (statusInt == 301 || statusInt == 302 || statusInt == 303 || statusInt == 307 || statusInt == 308)
                    {
                        string location = response.Headers["Location"];
                        Uri nextUri;
                        if (string.IsNullOrWhiteSpace(location) ||
                            !Uri.TryCreate(currentUri, location.Trim(), out nextUri) ||
                            !IsAllowedRedirectUri(nextUri))
                        {
                            throw new IOException("Güncelleme yönlendirmesi güvenilir olmayan bir adrese işaret ediyor.");
                        }
                        currentUri = nextUri;
                        continue;
                    }

                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        throw new IOException(string.Format("HTTP {0}", statusInt));
                    }

                    long contentLength = response.ContentLength;
                    if (contentLength > MaxDownloadBytes)
                    {
                        throw new IOException("Güncelleme paketi izin verilen boyut sınırını aşıyor.");
                    }

                    using (Stream responseStream = response.GetResponseStream())
                    {
                        if (responseStream == null)
                        {
                            throw new IOException("Sunucudan veri akışı alınamadı.");
                        }

                        using (FileStream fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            byte[] buffer = new byte[16384];
                            long totalRead = 0;
                            int lastReportedPercent = 0;
                            int bytesRead;

                            while ((bytesRead = responseStream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                totalRead += bytesRead;
                                if (totalRead > MaxDownloadBytes)
                                {
                                    throw new IOException("Güncelleme paketi izin verilen boyut sınırını aşıyor.");
                                }

                                fileStream.Write(buffer, 0, bytesRead);

                                if (contentLength > 0)
                                {
                                    int percent = (int)((totalRead * 90L) / contentLength);
                                    if (percent > 90)
                                    {
                                        percent = 90;
                                    }

                                    if (percent > lastReportedPercent)
                                    {
                                        lastReportedPercent = percent;
                                        ReportProgress(onProgress, percent);
                                    }
                                }
                            }

                            if (totalRead == 0)
                            {
                                throw new IOException("İndirilen güncelleme dosyası boş.");
                            }
                        }
                    }

                    return;
                }
            }

            throw new IOException("Çok fazla HTTP yönlendirmesi.");
        }

        private static string ComputeFileSha256Hex(string filePath)
        {
            using (FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        private static string NormalizeSha256(string sha256)
        {
            string trimmed = sha256.Trim();
            if (trimmed.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(7);
            }
            return trimmed.Replace(" ", string.Empty).Replace("-", string.Empty).Trim().ToLowerInvariant();
        }

        private static bool ExtractUpdateZipSafely(
            string zipPath,
            string stagingDir,
            out string extractedExePath,
            out string error)
        {
            extractedExePath = null;
            error = null;

            string targetExeDest = Path.Combine(stagingDir, TargetExeFileName);
            string targetListsRoot = Path.Combine(stagingDir, "lists");

            try
            {
                string fullStagingRoot = Path.GetFullPath(stagingDir);
                if (!fullStagingRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                {
                    fullStagingRoot += Path.DirectorySeparatorChar;
                }

                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    if (archive.Entries.Count > MaxZipEntries)
                    {
                        error = "ZIP arşivi çok fazla dosya içeriyor.";
                        return false;
                    }

                    ZipArchiveEntry exeEntry = null;
                    string exeNormalized = null;
                    int exeDepth = int.MaxValue;

                    for (int i = 0; i < archive.Entries.Count; i++)
                    {
                        ZipArchiveEntry entry = archive.Entries[i];
                        string normalized = NormalizeZipEntryPath(entry.FullName);
                        if (string.IsNullOrEmpty(normalized))
                        {
                            continue;
                        }

                        // Zip Slip guard: validate EVERY entry before anything is written.
                        string entryDestPath = Path.GetFullPath(Path.Combine(stagingDir, normalized));
                        if (IsPathTraversal(normalized) ||
                            !entryDestPath.StartsWith(fullStagingRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            error = "ZIP arşivinde geçersiz dosya yolu tespit edildi.";
                            return false;
                        }

                        if (normalized.EndsWith("/", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (string.Equals(Path.GetFileName(normalized), TargetExeFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            int depth = CountChar(normalized, '/');
                            if (depth < exeDepth)
                            {
                                exeDepth = depth;
                                exeEntry = entry;
                                exeNormalized = normalized;
                            }
                        }
                    }

                    if (exeEntry == null)
                    {
                        error = "İndirilen ZIP paketinde SandDPI.exe bulunamadı.";
                        return false;
                    }

                    long budget = MaxExtractedBytes;

                    if (exeEntry.Length > budget)
                    {
                        error = "ZIP paketi izin verilen boyut sınırını aşıyor.";
                        return false;
                    }
                    budget -= CopyEntryBounded(exeEntry, targetExeDest, budget);
                    extractedExePath = Path.GetFullPath(targetExeDest);

                    int lastSlash = exeNormalized.LastIndexOf('/');
                    string exeParentPrefix = lastSlash >= 0 ? exeNormalized.Substring(0, lastSlash + 1) : string.Empty;
                    string listsPrefix = exeParentPrefix + "lists/";
                    string fullListsRoot = Path.GetFullPath(targetListsRoot);
                    if (!fullListsRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    {
                        fullListsRoot += Path.DirectorySeparatorChar;
                    }

                    for (int i = 0; i < archive.Entries.Count; i++)
                    {
                        ZipArchiveEntry entry = archive.Entries[i];
                        string normalized = NormalizeZipEntryPath(entry.FullName);
                        if (string.IsNullOrEmpty(normalized) ||
                            normalized.EndsWith("/", StringComparison.Ordinal) ||
                            !normalized.StartsWith(listsPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string rel = normalized.Substring(listsPrefix.Length);
                        if (rel.Length == 0 ||
                            rel.IndexOf('/') >= 0 ||
                            !rel.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                            rel.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        {
                            continue;
                        }

                        string destFile = Path.GetFullPath(Path.Combine(targetListsRoot, rel));
                        if (!destFile.StartsWith(fullListsRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (entry.Length > budget)
                        {
                            error = "ZIP paketi izin verilen boyut sınırını aşıyor.";
                            return false;
                        }

                        Directory.CreateDirectory(targetListsRoot);
                        budget -= CopyEntryBounded(entry, destFile, budget);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "ZIP paketi açılamadı: " + ex.Message;
                return false;
            }
        }

        private static long CopyEntryBounded(ZipArchiveEntry entry, string destPath, long maxBytes)
        {
            long total = 0;
            using (Stream input = entry.Open())
            using (FileStream output = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[16384];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes)
                    {
                        throw new IOException("ZIP paketi izin verilen boyut sınırını aşıyor.");
                    }
                    output.Write(buffer, 0, read);
                }
            }
            return total;
        }

        private static int CountChar(string s, char c)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == c)
                {
                    n++;
                }
            }
            return n;
        }

        private static string NormalizeZipEntryPath(string entryFullName)
        {
            if (string.IsNullOrEmpty(entryFullName))
            {
                return string.Empty;
            }
            return entryFullName.Replace('\\', '/').TrimStart('/');
        }

        private static bool IsPathTraversal(string normalizedPath)
        {
            if (normalizedPath.IndexOf(':') >= 0)
            {
                return true;
            }

            string[] segments = normalizedPath.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == "..")
                {
                    return true;
                }
            }

            return false;
        }

        private static string DetectVersion(string extractedExePath, string downloadUrl)
        {
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(extractedExePath);
                if (!string.IsNullOrWhiteSpace(fvi.ProductVersion) &&
                    !string.Equals(fvi.ProductVersion.Trim(), "0.0.0.0", StringComparison.Ordinal))
                {
                    return fvi.ProductVersion.Trim();
                }

                if (!string.IsNullOrWhiteSpace(fvi.FileVersion) &&
                    !string.Equals(fvi.FileVersion.Trim(), "0.0.0.0", StringComparison.Ordinal))
                {
                    return fvi.FileVersion.Trim();
                }
            }
            catch
            {
            }

            if (!string.IsNullOrEmpty(downloadUrl))
            {
                Match match = VersionInUrlRegex.Match(downloadUrl);
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
            }

            return string.Empty;
        }

        private static void ReportProgress(Action<int> onProgress, int percent)
        {
            if (onProgress == null)
            {
                return;
            }

            try
            {
                onProgress(percent);
            }
            catch
            {
            }
        }

        private static bool HasUnsafeCmdChars(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }

            return path.IndexOfAny(UnsafeCmdChars) >= 0;
        }

        private static string EscapeCmdPercent(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            return value.Replace("%", "%%");
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }
    }
}
