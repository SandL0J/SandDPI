using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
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
    public static partial class NetworkTools
    {
        private static DiagnosticCheckRow CheckLiveHttpsTargets()
        {
            DiagnosticCheckRow row = new DiagnosticCheckRow();
            row.CheckName = L.T("nt.diag.https.name", "Canlı HTTPS / TLS Erişimi");

            int passedCount;
            int totalCount;
            int avgMs;
            string details;
            ProbeLiveHttpsTargets(4000, true, out passedCount, out totalCount, out avgMs, out details);

            bool allPassed = passedCount == totalCount;
            row.Passed = allPassed;
            row.Details = details;
            row.Recommendation = allPassed
                ? L.T("nt.diag.https.ok_rec", "Roblox, CDN ve Discord hedeflerine TLS bağlantısı sağlıklı.")
                : L.T("nt.diag.https.fail_rec", "Erişim engeli veya zaman aşımı var. DPI motorunu başlatın ve Cloudflare veya Port 5353 (AdGuard/OpenDNS) DNS seçin.");
            return row;
        }

        private static void ProbeLiveHttpsTargets(
            int timeoutMs,
            bool forceFreshConnections,
            out int passedCount,
            out int totalCount,
            out int avgElapsedMs,
            out string detailsSummary)
        {
            ProbeLiveHttpsTargets(timeoutMs, forceFreshConnections, null, null, out passedCount, out totalCount, out avgElapsedMs, out detailsSummary);
        }

        private static void ProbeLiveHttpsTargets(
            int timeoutMs,
            bool forceFreshConnections,
            string[] customHosts,
            Func<bool> shouldCancel,
            out int passedCount,
            out int totalCount,
            out int avgElapsedMs,
            out string detailsSummary)
        {
            string[] hosts = (customHosts != null && customHosts.Length > 0)
                ? customHosts
                : new string[]
                {
                    "www.roblox.com",
                    "apis.roblox.com",
                    "tr.rbxcdn.com",
                    "discord.com"
                };

            totalCount = hosts.Length;
            bool[] passedFlags = new bool[hosts.Length];
            int[] elapsedArr = new int[hosts.Length];
            string[] summaries = new string[hosts.Length];
            Task[] tasks = new Task[hosts.Length];

            for (int i = 0; i < hosts.Length; i++)
            {
                int slot = i;
                string host = hosts[slot];
                tasks[slot] = Task.Factory.StartNew(delegate
                {
                    int statusCode;
                    int elapsedMs;
                    string err;
                    bool reachable = ProbeDirectTlsHttpsTarget(host, timeoutMs, shouldCancel, out statusCode, out elapsedMs, out err);

                    passedFlags[slot] = reachable;
                    elapsedArr[slot] = elapsedMs;
                    if (reachable)
                    {
                        summaries[slot] = string.Format("{0}: OK (HTTP {1}, {2} ms)", host, statusCode, elapsedMs);
                    }
                    else
                    {
                        summaries[slot] = string.Format("{0}: BAŞARISIZ ({1})", host, string.IsNullOrEmpty(err) ? "Erişim yok" : err);
                    }
                });
            }

            Task.WaitAll(tasks);

            int passed = 0;
            long sumElapsed = 0;
            for (int i = 0; i < passedFlags.Length; i++)
            {
                if (passedFlags[i])
                {
                    passed++;
                    sumElapsed += elapsedArr[i];
                }
            }

            passedCount = passed;
            avgElapsedMs = passed > 0 ? (int)Math.Round((double)sumElapsed / passed, MidpointRounding.AwayFromZero) : 0;
            detailsSummary = string.Join(" | ", summaries);
        }

        private static bool ProbeDirectTlsHttpsTarget(
            string host,
            int timeoutMs,
            out int statusCode,
            out int elapsedMs,
            out string errorMessage)
        {
            return ProbeDirectTlsHttpsTarget(host, timeoutMs, null, out statusCode, out elapsedMs, out errorMessage);
        }

        private static bool ProbeDirectTlsHttpsTarget(
            string host,
            int timeoutMs,
            Func<bool> shouldCancel,
            out int statusCode,
            out int elapsedMs,
            out string errorMessage)
        {
            statusCode = 0;
            elapsedMs = 0;
            errorMessage = null;

            if (timeoutMs < 600)
            {
                timeoutMs = 600;
            }

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                if (IsCancelled(shouldCancel))
                {
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = "İptal edildi";
                    return false;
                }

                // 1) Fresh IPv4 DNS resolution through active WinDivert/OS resolver within shared hard deadline
                int dnsBudget = Math.Min(1500, Math.Max(600, (timeoutMs * 55) / 100));
                IPAddress targetIp = ResolveFreshIpv4WithTimeout(host, dnsBudget, shouldCancel);
                if (IsCancelled(shouldCancel))
                {
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = "İptal edildi";
                    return false;
                }

                if (targetIp == null)
                {
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = L.T("nt.status.dns_unresolved", "DNS çözümlenemedi");
                    return false;
                }

                string ipText = targetIp.ToString();
                if (IsBogonOrPrivateIpv4(ipText) || IsKnownIspSinkholeIpv4(ipText))
                {
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = "DNS Zehirli (" + ipText + ")";
                    return false;
                }

                int remainingMs = timeoutMs - (int)sw.ElapsedMilliseconds;
                if (remainingMs <= 150)
                {
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = L.T("nt.status.timeout", "Zaman aşımı");
                    return false;
                }

                using (TcpClient tcp = new TcpClient(AddressFamily.InterNetwork))
                {
                    tcp.NoDelay = true;

                    Exception connectEx;
                    bool connected = ConnectTcpWithDeadline(tcp, targetIp, 443, sw, timeoutMs, shouldCancel, out connectEx);
                    if (IsCancelled(shouldCancel))
                    {
                        sw.Stop();
                        elapsedMs = (int)sw.ElapsedMilliseconds;
                        errorMessage = "İptal edildi";
                        return false;
                    }

                    if (!connected)
                    {
                        sw.Stop();
                        elapsedMs = (int)sw.ElapsedMilliseconds;
                        if (connectEx != null)
                        {
                            SocketException sex = connectEx as SocketException;
                            if (sex != null && sex.SocketErrorCode != SocketError.TimedOut)
                            {
                                errorMessage = "Bağlantı reddedildi/sıfırlandı";
                                return false;
                            }
                        }
                        errorMessage = L.T("nt.status.tcp_timeout", "TCP Zaman aşımı");
                        return false;
                    }

                    int tlsRemaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (tlsRemaining <= 100)
                    {
                        sw.Stop();
                        elapsedMs = (int)sw.ElapsedMilliseconds;
                        errorMessage = L.T("nt.status.timeout", "Zaman aşımı");
                        return false;
                    }

                    // Watchdog timer closes the socket if either the hard deadline expires or user cancels (<200ms cancel response)
                    int abortedByWatchdog = 0;
                    using (System.Threading.Timer watchdog = new System.Threading.Timer(
                        delegate
                        {
                            if (IsCancelled(shouldCancel) || sw.ElapsedMilliseconds >= timeoutMs)
                            {
                                if (Interlocked.Exchange(ref abortedByWatchdog, 1) == 0)
                                {
                                    try { tcp.Close(); } catch { }
                                }
                            }
                        },
                        null,
                        100,
                        100))
                    {
                        using (SslStream ssl = new SslStream(tcp.GetStream(), false))
                        {
                            ssl.ReadTimeout = tlsRemaining;
                            ssl.WriteTimeout = tlsRemaining;
                            try
                            {
                                ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12 | (SslProtocols)12288, false);
                            }
                            catch (ArgumentException)
                            {
                                ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                            }

                            if (IsCancelled(shouldCancel) || Volatile.Read(ref abortedByWatchdog) != 0)
                            {
                                sw.Stop();
                                elapsedMs = (int)sw.ElapsedMilliseconds;
                                errorMessage = IsCancelled(shouldCancel) ? "İptal edildi" : L.T("nt.status.timeout", "Zaman aşımı");
                                return false;
                            }

                            int httpRemaining = Math.Max(150, timeoutMs - (int)sw.ElapsedMilliseconds);
                            ssl.ReadTimeout = httpRemaining;
                            ssl.WriteTimeout = httpRemaining;

                            byte[] reqBytes = Encoding.ASCII.GetBytes(
                                "HEAD / HTTP/1.1\r\n" +
                                "Host: " + host + "\r\n" +
                                "User-Agent: " + BrandName + "/" + CurrentVersion + "\r\n" +
                                "Connection: close\r\n\r\n");
                            ssl.Write(reqBytes, 0, reqBytes.Length);
                            ssl.Flush();

                            byte[] respBuf = new byte[1024];
                            int bytesRead = 0;
                            while (bytesRead < respBuf.Length)
                            {
                                if (IsCancelled(shouldCancel) || sw.ElapsedMilliseconds >= timeoutMs)
                                {
                                    break;
                                }
                                int n = ssl.Read(respBuf, bytesRead, respBuf.Length - bytesRead);
                                if (n <= 0)
                                {
                                    break;
                                }
                                bytesRead += n;
                                bool hasHeaderEnd = false;
                                for (int b = 0; b + 3 < bytesRead; b++)
                                {
                                    if (respBuf[b] == '\r' && respBuf[b + 1] == '\n' && respBuf[b + 2] == '\r' && respBuf[b + 3] == '\n')
                                    {
                                        hasHeaderEnd = true;
                                        break;
                                    }
                                }
                                if (hasHeaderEnd)
                                {
                                    break;
                                }
                            }
                            sw.Stop();
                            elapsedMs = (int)sw.ElapsedMilliseconds;

                            if (IsCancelled(shouldCancel))
                            {
                                errorMessage = "İptal edildi";
                                return false;
                            }

                            if (bytesRead <= 0)
                            {
                                errorMessage = Volatile.Read(ref abortedByWatchdog) != 0
                                    ? L.T("nt.status.timeout", "Zaman aşımı")
                                    : L.T("nt.status.conn_reset_dpi", "Bağlantı sıfırlandı (DPI/Engel)");
                                return false;
                            }

                            string headerText = Encoding.ASCII.GetString(respBuf, 0, bytesRead);
                            int lineEnd = headerText.IndexOf('\n');
                            string statusLine = lineEnd > 0 ? headerText.Substring(0, lineEnd).Trim() : headerText.Trim();
                            string[] parts = statusLine.Split(' ');
                            if (parts.Length >= 2 && parts[0].StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase))
                            {
                                int parsedCode;
                                if (int.TryParse(parts[1], out parsedCode))
                                {
                                    statusCode = parsedCode;
                                }
                            }

                            if (statusCode == 451)
                            {
                                errorMessage = "HTTP 451 (Engelli)";
                                return false;
                            }

                            if (statusCode >= 300 && statusCode < 400 && IsIspBlockpageRedirect(host, headerText))
                            {
                                errorMessage = L.T("nt.status.isp_redirect", "ISS Yönlendirme Engeli");
                                return false;
                            }

                            if (statusCode >= 200 && statusCode < 500)
                            {
                                return true;
                            }

                            errorMessage = statusCode > 0 ? ("HTTP " + statusCode) : "Geçersiz HTTP yanıtı";
                            return false;
                        }
                    }
                }
            }
            catch (AuthenticationException)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                errorMessage = L.T("nt.status.tls_cert_err", "TLS/SSL sertifika hatası");
                return false;
            }
            catch (ObjectDisposedException)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                errorMessage = IsCancelled(shouldCancel)
                    ? "İptal edildi"
                    : L.T("nt.status.timeout", "Zaman aşımı");
                return false;
            }
            catch (IOException)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                if (IsCancelled(shouldCancel))
                {
                    errorMessage = "İptal edildi";
                }
                else if (sw.ElapsedMilliseconds >= timeoutMs - 50)
                {
                    errorMessage = L.T("nt.status.timeout", "Zaman aşımı");
                }
                else
                {
                    errorMessage = L.T("nt.status.conn_reset_dpi", "Bağlantı sıfırlandı (DPI/Engel)");
                }
                return false;
            }
            catch (SocketException sex)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                if (IsCancelled(shouldCancel))
                {
                    errorMessage = "İptal edildi";
                }
                else
                {
                    errorMessage = sex.SocketErrorCode == SocketError.TimedOut
                        ? L.T("nt.status.timeout", "Zaman aşımı")
                        : "Bağlantı reddedildi/sıfırlandı";
                }
                return false;
            }
            catch (Exception ex)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                errorMessage = IsCancelled(shouldCancel) ? "İptal edildi" : SanitizePathText(ex.Message);
                return false;
            }
        }

        private static bool IsCancelled(Func<bool> shouldCancel)
        {
            if (shouldCancel == null)
            {
                return false;
            }
            try
            {
                return shouldCancel();
            }
            catch
            {
                return false;
            }
        }

        internal static bool ConnectTcpWithDeadline(
            TcpClient tcp,
            IPAddress targetIp,
            int port,
            Stopwatch sw,
            int totalDeadlineMs,
            Func<bool> shouldCancel,
            out Exception connectError)
        {
            connectError = null;
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            Exception asyncErr = null;

            try
            {
                tcp.BeginConnect(
                    targetIp,
                    port,
                    delegate(IAsyncResult ar)
                    {
                        try
                        {
                            tcp.EndConnect(ar);
                            tcs.TrySetResult(true);
                        }
                        catch (Exception ex)
                        {
                            asyncErr = ex;
                            tcs.TrySetResult(false);
                        }
                    },
                    null);
            }
            catch (Exception ex)
            {
                connectError = ex;
                return false;
            }

            while (true)
            {
                if (IsCancelled(shouldCancel))
                {
                    try { tcp.Close(); } catch { }
                    return false;
                }

                int remaining = totalDeadlineMs - (int)sw.ElapsedMilliseconds;
                if (remaining <= 0)
                {
                    try { tcp.Close(); } catch { }
                    return false;
                }

                int slice = remaining > 100 ? 100 : remaining;
                if (tcs.Task.Wait(slice))
                {
                    connectError = asyncErr;
                    return tcs.Task.Result;
                }
            }
        }

        private static bool IsIspBlockpageRedirect(string probedHost, string headerText)
        {
            if (string.IsNullOrEmpty(headerText))
            {
                return false;
            }

            string locationVal = null;
            string[] lines = headerText.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.StartsWith("Location:", StringComparison.OrdinalIgnoreCase))
                {
                    locationVal = line.Substring(9).Trim();
                    break;
                }
            }

            if (string.IsNullOrEmpty(locationVal))
            {
                return false;
            }

            // Plain HTTP downgrade on HTTPS 443 is a textbook Turkish ISP blockpage redirect
            if (locationVal.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!locationVal.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Uri redirUri;
            if (!Uri.TryCreate(locationVal, UriKind.Absolute, out redirUri) || string.IsNullOrEmpty(redirUri.Host))
            {
                return false;
            }

            string redirHost = redirUri.Host.Trim().ToLowerInvariant();
            IPAddress literalIp;
            if (IPAddress.TryParse(redirHost, out literalIp))
            {
                return true;
            }

            if (redirHost.IndexOf("btk.gov.tr", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("tib.gov.tr", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("guvenliinternet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("erisimengeli", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("engelli", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("turktelekom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("ttnet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("superonline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("vodafone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("turksat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("kablonet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                redirHost.IndexOf("blockpage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            string probedRoot = ExtractRegistrableRootDomain(probedHost);
            string redirRoot = ExtractRegistrableRootDomain(redirHost);
            if (!string.IsNullOrEmpty(probedRoot) && !string.IsNullOrEmpty(redirRoot))
            {
                if (string.Equals(probedRoot, redirRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                bool bothRoblox = (probedRoot == "roblox.com" || probedRoot == "rbxcdn.com") &&
                                  (redirRoot == "roblox.com" || redirRoot == "rbxcdn.com");
                bool bothDiscord = (probedRoot == "discord.com" || probedRoot == "discordapp.com") &&
                                   (redirRoot == "discord.com" || redirRoot == "discordapp.com");
                if (!bothRoblox && !bothDiscord)
                {
                    return true;
                }
            }

            return false;
        }

        private static string ExtractRegistrableRootDomain(string host)
        {
            if (string.IsNullOrEmpty(host))
            {
                return string.Empty;
            }
            string clean = host.Trim().TrimEnd('.').ToLowerInvariant();
            string[] parts = clean.Split('.');
            if (parts.Length < 2)
            {
                return clean;
            }
            return parts[parts.Length - 2] + "." + parts[parts.Length - 1];
        }

        private static IPAddress[] ResolveHostAddressesWithTimeout(string host, int timeoutMs)
        {
            return ResolveHostAddressesWithTimeout(host, timeoutMs, null);
        }

        private static IPAddress[] ResolveHostAddressesWithTimeout(string host, int timeoutMs, Func<bool> shouldCancel)
        {
            if (string.IsNullOrEmpty(host))
            {
                return null;
            }

            TaskCompletionSource<IPAddress[]> tcs = new TaskCompletionSource<IPAddress[]>();
            try
            {
                Dns.BeginGetHostAddresses(
                    host,
                    delegate(IAsyncResult asyncRes)
                    {
                        try
                        {
                            IPAddress[] addrs = Dns.EndGetHostAddresses(asyncRes);
                            tcs.TrySetResult(addrs);
                        }
                        catch
                        {
                            tcs.TrySetResult(null);
                        }
                    },
                    null);
            }
            catch
            {
                return null;
            }

            Stopwatch sw = Stopwatch.StartNew();
            while (true)
            {
                if (IsCancelled(shouldCancel))
                {
                    return null;
                }

                int remaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                if (remaining <= 0)
                {
                    return null;
                }

                int slice = remaining > 100 ? 100 : remaining;
                if (tcs.Task.Wait(slice))
                {
                    return tcs.Task.Result;
                }
            }
        }

        private static IPAddress ResolveFreshIpv4WithTimeout(string host, int timeoutMs)
        {
            return ResolveFreshIpv4WithTimeout(host, timeoutMs, null);
        }

        private static IPAddress ResolveFreshIpv4WithTimeout(string host, int timeoutMs, Func<bool> shouldCancel)
        {
            IPAddress[] addrs = ResolveHostAddressesWithTimeout(host, timeoutMs, shouldCancel);
            if (addrs != null)
            {
                for (int i = 0; i < addrs.Length; i++)
                {
                    if (addrs[i] != null && addrs[i].AddressFamily == AddressFamily.InterNetwork)
                    {
                        return addrs[i];
                    }
                }
            }
            return null;
        }

        internal static bool IsKnownIspSinkholeIpv4(string ipStr)
        {
            if (string.IsNullOrEmpty(ipStr))
            {
                return false;
            }
            // Known Turkish ISP BTK DNS sinkhole IPs
            return string.Equals(ipStr, "195.175.254.2", StringComparison.Ordinal) ||
                   string.Equals(ipStr, "195.175.254.3", StringComparison.Ordinal);
        }

        private static DiagnosticCheckRow CheckDoHReachability()
        {
            DiagnosticCheckRow row = new DiagnosticCheckRow();
            row.CheckName = L.T("nt.diag.doh.name", "Şifreli DoH (1.1.1.1) Erişimi");

            int statusCode;
            string body;
            int elapsedMs;
            string err;
            bool ok = TryHttpRequest(
                DohCheckUrl,
                "GET",
                "application/dns-json",
                4000,
                true,
                out statusCode,
                out body,
                out elapsedMs,
                out err);

            if (ok && statusCode == 200 && !string.IsNullOrEmpty(body))
            {
                Match statusMatch = Regex.Match(body, "\"Status\"\\s*:\\s*(\\d+)", RegexOptions.IgnoreCase);
                Match ipMatch = Regex.Match(body, "\"data\"\\s*:\\s*\"(\\d{1,3}(?:\\.\\d{1,3}){3})\"", RegexOptions.IgnoreCase);

                if (statusMatch.Success && statusMatch.Groups[1].Value == "0")
                {
                    row.Passed = true;
                    string resolvedInfo = ipMatch.Success ? ipMatch.Groups[1].Value : "Yanıt alındı";
                    row.Details = L.FWithFallback("nt.diag.doh.ok_details_fmt", "1.1.1.1 DoH aktif ({0} ms) — tr.rbxcdn.com -> {1}", elapsedMs, resolvedInfo);
                    row.Recommendation = L.T("nt.diag.doh.ok_rec", "Şifreli DoH sorguları sorunsuz çalışıyor.");
                    return row;
                }

                row.Passed = false;
                row.Details = L.FWithFallback("nt.diag.doh.unexpected_fmt", "DoH beklenmeyen yanıt döndürdü (HTTP {0}, {1} ms).", statusCode, elapsedMs);
                row.Recommendation = L.T("nt.diag.doh.unexpected_rec", "Ağınızda DoH engeli olabilir; DPI motorunu ve Port 5353 DNS seçeneğini deneyin.");
                return row;
            }

            row.Passed = false;
            row.Details = L.FWithFallback("nt.diag.doh.unreachable_fmt", "1.1.1.1 DoH erişilemedi ({0}).", string.IsNullOrEmpty(err) ? "Bilinmeyen hata" : err);
            row.Recommendation = L.T("nt.diag.doh.unreachable_rec", "İnternet bağlantınızı veya güvenlik duvarınızı kontrol edin; DNS olarak AdGuard/OpenDNS (Port 5353) deneyin.");
            return row;
        }

        private static volatile bool _tlsConfigured;

        private static void EnsureTls12()
        {
            if (_tlsConfigured)
            {
                return;
            }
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
            _tlsConfigured = true;
        }

        internal static IWebProxy GetUnifiedWebProxy()
        {
            try
            {
                return WebRequest.DefaultWebProxy;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryHttpRequest(
            string url,
            string method,
            string acceptHeader,
            int timeoutMs,
            bool readBody,
            out int statusCode,
            out string responseBody,
            out int elapsedMs,
            out string errorMessage,
            bool forceFreshConnection = false)
        {
            statusCode = 0;
            responseBody = null;
            elapsedMs = 0;
            errorMessage = null;

            EnsureTls12();
            Stopwatch sw = Stopwatch.StartNew();

            HttpWebRequest req = null;
            string connGroupName = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = method;
                req.Proxy = GetUnifiedWebProxy();
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AllowAutoRedirect = true;
                req.KeepAlive = false;
                if (forceFreshConnection)
                {
                    connGroupName = Guid.NewGuid().ToString("N");
                    req.ConnectionGroupName = connGroupName;
                }
                req.UserAgent = BrandName + "/" + CurrentVersion;
                if (!string.IsNullOrEmpty(acceptHeader))
                {
                    req.Accept = acceptHeader;
                }

                int reqTimedOut = 0;
                Exception reqErr = null;
                TaskCompletionSource<HttpWebResponse> tcs = new TaskCompletionSource<HttpWebResponse>();

                req.BeginGetResponse(
                    delegate(IAsyncResult asyncRes)
                    {
                        try
                        {
                            HttpWebResponse r = (HttpWebResponse)req.EndGetResponse(asyncRes);
                            if (Interlocked.CompareExchange(ref reqTimedOut, 0, 0) != 0)
                            {
                                try { if (r != null) r.Close(); } catch { }
                                tcs.TrySetResult(null);
                                return;
                            }
                            if (!tcs.TrySetResult(r))
                            {
                                try { if (r != null) r.Close(); } catch { }
                            }
                        }
                        catch (Exception ex)
                        {
                            reqErr = ex;
                            tcs.TrySetResult(null);
                        }
                    },
                    null);

                if (!tcs.Task.Wait(timeoutMs))
                {
                    Interlocked.Exchange(ref reqTimedOut, 1);
                    try { req.Abort(); } catch { }
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = L.T("nt.status.timeout", "Zaman aşımı");
                    return false;
                }

                HttpWebResponse resp = tcs.Task.Result;
                if (resp == null)
                {
                    if (reqErr != null)
                    {
                        throw reqErr;
                    }
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    errorMessage = L.T("nt.status.timeout", "Zaman aşımı");
                    return false;
                }

                using (resp)
                {
                    statusCode = (int)resp.StatusCode;
                    if (readBody)
                    {
                        using (Stream stream = resp.GetResponseStream())
                        {
                            if (stream != null)
                            {
                                const int maxResponseBytes = 2 * 1024 * 1024;
                                long maxBodyElapsedMs = Math.Max((long)timeoutMs * 2L, 10000L);
                                using (MemoryStream ms = new MemoryStream())
                                {
                                    byte[] buf = new byte[8192];
                                    int n;
                                    while ((n = stream.Read(buf, 0, buf.Length)) > 0)
                                    {
                                        if (sw.ElapsedMilliseconds > maxBodyElapsedMs)
                                        {
                                            throw new WebException("Zaman aşımı", WebExceptionStatus.Timeout);
                                        }
                                        int remaining = maxResponseBytes - (int)ms.Length;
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
                                        responseBody = reader.ReadToEnd();
                                    }
                                }
                            }
                        }
                    }
                    sw.Stop();
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    return true;
                }
            }
            catch (WebException wex)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;

                if (wex.Response != null)
                {
                    using (WebResponse rawErrResp = wex.Response)
                    {
                        HttpWebResponse errResp = rawErrResp as HttpWebResponse;
                        if (errResp != null)
                        {
                            statusCode = (int)errResp.StatusCode;
                        }
                    }
                    errorMessage = statusCode > 0 ? string.Format("HTTP {0}", statusCode) : wex.Message;
                }
                else
                {
                    errorMessage = DescribeWebExceptionStatus(wex);
                }
                return false;
            }
            catch (Exception ex)
            {
                sw.Stop();
                elapsedMs = (int)sw.ElapsedMilliseconds;
                errorMessage = ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(connGroupName) && req != null)
                {
                    try { req.ServicePoint.CloseConnectionGroup(connGroupName); } catch { }
                }
            }
        }

        private static bool ProbeBasicInternetAndCaptivePortal(
            int timeoutMs,
            Func<bool> shouldCancel,
            out bool isOnline,
            out bool isCaptivePortal,
            out string detail)
        {
            isOnline = false;
            isCaptivePortal = false;
            detail = string.Empty;

            if (timeoutMs < 400)
            {
                timeoutMs = 900;
            }

            bool tcp1111Ok = false;
            bool tcp8888Ok = false;
            bool msftOk = false;
            bool msftCaptive = false;
            string captiveReason = null;

            Task t1 = Task.Factory.StartNew(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (TcpClient tcp = new TcpClient(AddressFamily.InterNetwork))
                {
                    Exception err;
                    tcp1111Ok = ConnectTcpWithDeadline(tcp, IPAddress.Parse("1.1.1.1"), 443, sw, timeoutMs, shouldCancel, out err);
                }
            });

            Task t2 = Task.Factory.StartNew(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (TcpClient tcp = new TcpClient(AddressFamily.InterNetwork))
                {
                    Exception err;
                    tcp8888Ok = ConnectTcpWithDeadline(tcp, IPAddress.Parse("8.8.8.8"), 443, sw, timeoutMs, shouldCancel, out err);
                }
            });

            Task t3 = Task.Factory.StartNew(delegate
            {
                CheckMsftConnectTest(timeoutMs, shouldCancel, out msftOk, out msftCaptive, out captiveReason);
            });

            Task.WaitAll(t1, t2, t3);

            if (msftCaptive)
            {
                isCaptivePortal = true;
                isOnline = false;
                detail = string.IsNullOrEmpty(captiveReason)
                    ? "Esir portal (Captive Portal / Wi-Fi giriş ekranı) algılandı."
                    : captiveReason;
                return false;
            }

            if (msftOk || tcp1111Ok || tcp8888Ok)
            {
                isOnline = true;
                detail = msftOk ? "İnternet erişimi doğrulandı (msftconnecttest)." : "İnternet erişimi doğrulandı (TCP/443).";
                return true;
            }

            isOnline = false;
            detail = "İnternet bağlantısı algılanamadı (çevrimdışı).";
            return false;
        }

        private static void CheckMsftConnectTest(
            int timeoutMs,
            Func<bool> shouldCancel,
            out bool passed,
            out bool captivePortal,
            out string reason)
        {
            passed = false;
            captivePortal = false;
            reason = null;

            if (IsCancelled(shouldCancel))
            {
                return;
            }

            HttpWebRequest req = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create("http://www.msftconnecttest.com/connecttest.txt");
                req.Method = "GET";
                req.Proxy = GetUnifiedWebProxy();
                req.AllowAutoRedirect = false;
                req.KeepAlive = false;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = BrandName + "/" + CurrentVersion;

                int timedOut = 0;
                TaskCompletionSource<HttpWebResponse> tcs = new TaskCompletionSource<HttpWebResponse>();
                req.BeginGetResponse(
                    delegate(IAsyncResult ar)
                    {
                        try
                        {
                            HttpWebResponse r = (HttpWebResponse)req.EndGetResponse(ar);
                            if (Interlocked.CompareExchange(ref timedOut, 0, 0) != 0)
                            {
                                try { if (r != null) r.Close(); } catch { }
                                tcs.TrySetResult(null);
                                return;
                            }
                            if (!tcs.TrySetResult(r))
                            {
                                try { if (r != null) r.Close(); } catch { }
                            }
                        }
                        catch (WebException wex)
                        {
                            HttpWebResponse errResp = wex.Response as HttpWebResponse;
                            if (errResp != null && Interlocked.CompareExchange(ref timedOut, 0, 0) == 0)
                            {
                                if (!tcs.TrySetResult(errResp))
                                {
                                    try { errResp.Close(); } catch { }
                                }
                            }
                            else
                            {
                                try { if (errResp != null) errResp.Close(); } catch { }
                                tcs.TrySetResult(null);
                            }
                        }
                        catch
                        {
                            tcs.TrySetResult(null);
                        }
                    },
                    null);

                Stopwatch sw = Stopwatch.StartNew();
                while (true)
                {
                    if (IsCancelled(shouldCancel))
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        return;
                    }
                    int rem = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (rem <= 0)
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        return;
                    }
                    int slice = rem > 100 ? 100 : rem;
                    if (tcs.Task.Wait(slice))
                    {
                        break;
                    }
                }

                HttpWebResponse resp = tcs.Task.Result;
                if (resp == null)
                {
                    return;
                }

                using (resp)
                {
                    int code = (int)resp.StatusCode;
                    if (code >= 300 && code < 400)
                    {
                        string loc = resp.Headers["Location"];
                        captivePortal = true;
                        reason = string.IsNullOrEmpty(loc)
                            ? "Wi-Fi giriş ekranı (Captive Portal yönlendirmesi) algılandı."
                            : "Wi-Fi giriş ekranı (Captive Portal) algılandı.";
                        return;
                    }

                    if (code == 200)
                    {
                        using (Stream s = resp.GetResponseStream())
                        {
                            if (s != null)
                            {
                                byte[] buf = new byte[512];
                                int read = s.Read(buf, 0, buf.Length);
                                string text = read > 0 ? Encoding.UTF8.GetString(buf, 0, read).Trim() : string.Empty;
                                if (string.Equals(text, "Microsoft Connect Test", StringComparison.OrdinalIgnoreCase))
                                {
                                    passed = true;
                                }
                                else if (text.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         text.IndexOf("<!doctype", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         text.IndexOf("login", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    captivePortal = true;
                                    reason = "Wi-Fi giriş ekranı (Captive Portal HTML yanıtı) algılandı.";
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static bool QueryDohARecord(
            string dohUrl,
            string domain,
            int timeoutMs,
            Func<bool> shouldCancel,
            out string resolvedIp,
            out int latencyMs,
            out string error)
        {
            resolvedIp = null;
            latencyMs = 0;
            error = null;

            if (string.IsNullOrEmpty(dohUrl) || string.IsNullOrEmpty(domain))
            {
                error = "Geçersiz DoH parametresi";
                return false;
            }

            byte tx0;
            byte tx1;
            byte[] queryPacket = BuildDnsQueryPacket(domain, out tx0, out tx1);
            if (queryPacket == null)
            {
                error = "Geçersiz alan adı";
                return false;
            }

            EnsureTls12();
            Stopwatch sw = Stopwatch.StartNew();
            HttpWebRequest req = null;

            try
            {
                req = (HttpWebRequest)WebRequest.Create(dohUrl);
                req.Method = "POST";
                req.ContentType = "application/dns-message";
                req.Accept = "application/dns-message";
                req.Proxy = GetUnifiedWebProxy();
                req.AllowAutoRedirect = false;
                req.KeepAlive = false;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = BrandName + "/" + CurrentVersion;
                req.ContentLength = queryPacket.Length;

                int timedOut = 0;
                Exception asyncErr = null;
                TaskCompletionSource<Stream> reqStreamTcs = new TaskCompletionSource<Stream>();
                req.BeginGetRequestStream(
                    delegate(IAsyncResult ar)
                    {
                        try
                        {
                            Stream st = req.EndGetRequestStream(ar);
                            if (Interlocked.CompareExchange(ref timedOut, 0, 0) != 0)
                            {
                                try { if (st != null) st.Close(); } catch { }
                                reqStreamTcs.TrySetResult(null);
                                return;
                            }
                            if (!reqStreamTcs.TrySetResult(st))
                            {
                                try { if (st != null) st.Close(); } catch { }
                            }
                        }
                        catch (Exception ex)
                        {
                            asyncErr = ex;
                            reqStreamTcs.TrySetResult(null);
                        }
                    },
                    null);

                while (true)
                {
                    if (IsCancelled(shouldCancel))
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        error = "İptal edildi";
                        return false;
                    }
                    int rem = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (rem <= 0)
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        error = L.T("nt.status.timeout", "Zaman aşımı");
                        return false;
                    }
                    int slice = rem > 100 ? 100 : rem;
                    if (reqStreamTcs.Task.Wait(slice))
                    {
                        break;
                    }
                }

                Stream reqStream = reqStreamTcs.Task.Result;
                if (reqStream == null)
                {
                    error = asyncErr != null ? SanitizePathText(asyncErr.Message) : L.T("nt.status.timeout", "Zaman aşımı");
                    return false;
                }

                using (reqStream)
                {
                    reqStream.Write(queryPacket, 0, queryPacket.Length);
                }

                asyncErr = null;
                TaskCompletionSource<HttpWebResponse> respTcs = new TaskCompletionSource<HttpWebResponse>();
                req.BeginGetResponse(
                    delegate(IAsyncResult ar)
                    {
                        try
                        {
                            HttpWebResponse r = (HttpWebResponse)req.EndGetResponse(ar);
                            if (Interlocked.CompareExchange(ref timedOut, 0, 0) != 0)
                            {
                                try { if (r != null) r.Close(); } catch { }
                                respTcs.TrySetResult(null);
                                return;
                            }
                            if (!respTcs.TrySetResult(r))
                            {
                                try { if (r != null) r.Close(); } catch { }
                            }
                        }
                        catch (Exception ex)
                        {
                            asyncErr = ex;
                            respTcs.TrySetResult(null);
                        }
                    },
                    null);

                while (true)
                {
                    if (IsCancelled(shouldCancel))
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        error = "İptal edildi";
                        return false;
                    }
                    int rem = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (rem <= 0)
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                        try { req.Abort(); } catch { }
                        error = L.T("nt.status.timeout", "Zaman aşımı");
                        return false;
                    }
                    int slice = rem > 100 ? 100 : rem;
                    if (respTcs.Task.Wait(slice))
                    {
                        break;
                    }
                }

                HttpWebResponse resp = respTcs.Task.Result;
                if (resp == null)
                {
                    error = asyncErr != null ? SanitizePathText(asyncErr.Message) : L.T("nt.status.timeout", "Zaman aşımı");
                    return false;
                }

                using (resp)
                {
                    if (resp.StatusCode != HttpStatusCode.OK)
                    {
                        error = string.Format("HTTP {0}", (int)resp.StatusCode);
                        return false;
                    }

                    using (Stream respStream = resp.GetResponseStream())
                    {
                        if (respStream == null)
                        {
                            error = "Boş DoH yanıtı";
                            return false;
                        }
                        using (MemoryStream ms = new MemoryStream())
                        {
                            byte[] buf = new byte[4096];
                            int n;
                            while ((n = respStream.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (ms.Length + n > 65536)
                                {
                                    break;
                                }
                                ms.Write(buf, 0, n);
                            }
                            sw.Stop();
                            latencyMs = (int)sw.ElapsedMilliseconds;
                            byte[] wireResp = ms.ToArray();
                            return ParseDnsARecordFromWire(wireResp, tx0, tx1, false, out resolvedIp, out error);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                latencyMs = (int)sw.ElapsedMilliseconds;
                error = SanitizePathText(ex.Message);
                return false;
            }
        }

        private static bool ParseDnsARecordFromWire(
            byte[] resp,
            byte tx0,
            byte tx1,
            bool requireTxMatch,
            out string resolvedIp,
            out string error)
        {
            resolvedIp = null;
            error = null;

            if (resp == null || resp.Length < 12)
            {
                error = "Eksik DNS yanıtı";
                return false;
            }
            if (requireTxMatch && (resp[0] != tx0 || resp[1] != tx1))
            {
                error = "DNS kimlik uyumsuzluğu";
                return false;
            }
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

        private static string DescribeWebExceptionStatus(WebException wex)
        {
            if (wex.Status == WebExceptionStatus.Timeout || wex.Status == WebExceptionStatus.RequestCanceled)
            {
                return "Zaman aşımı";
            }
            if (wex.Status == WebExceptionStatus.NameResolutionFailure)
            {
                return "DNS çözümlenemedi";
            }
            if (wex.Status == WebExceptionStatus.TrustFailure || wex.Status == WebExceptionStatus.SecureChannelFailure)
            {
                return "TLS/SSL el sıkışma hatası";
            }
            if (wex.Status == WebExceptionStatus.ConnectFailure)
            {
                return "Sunucuya bağlanılamadı";
            }
            if (wex.Status == WebExceptionStatus.ConnectionClosed ||
                wex.Status == WebExceptionStatus.ReceiveFailure ||
                wex.Status == WebExceptionStatus.SendFailure)
            {
                return "Bağlantı sıfırlandı (DPI/Engel)";
            }
            return wex.Message;
        }

        private static string NormalizeVersionString(string rawVersion)
        {
            if (string.IsNullOrEmpty(rawVersion))
            {
                return string.Empty;
            }

            string trimmed = rawVersion.Trim();
            if (trimmed.Length > 0 && (trimmed[0] == 'v' || trimmed[0] == 'V'))
            {
                trimmed = trimmed.Substring(1).Trim();
            }
            return trimmed;
        }

        private static int CompareVersionStrings(string candidate, string current)
        {
            int[] cParts;
            bool cPre;
            int[] curParts;
            bool curPre;

            if (!TryParseVersionParts(candidate, out cParts, out cPre) ||
                !TryParseVersionParts(current, out curParts, out curPre))
            {
                string left = candidate == null ? string.Empty : candidate;
                string right = current == null ? string.Empty : current;
                return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
            }

            int maxLen = cParts.Length > curParts.Length ? cParts.Length : curParts.Length;
            for (int i = 0; i < maxLen; i++)
            {
                int a = i < cParts.Length ? cParts[i] : 0;
                int b = i < curParts.Length ? curParts[i] : 0;
                if (a != b)
                {
                    return a > b ? 1 : -1;
                }
            }

            if (cPre != curPre)
            {
                return cPre ? -1 : 1;
            }
            return 0;
        }

        private static bool TryParseVersionParts(string version, out int[] parts, out bool isPreRelease)
        {
            parts = null;
            isPreRelease = false;

            string norm = NormalizeVersionString(version);
            if (string.IsNullOrEmpty(norm))
            {
                return false;
            }

            int plusIdx = norm.IndexOf('+');
            if (plusIdx >= 0)
            {
                norm = norm.Substring(0, plusIdx);
            }

            int dashIdx = norm.IndexOf('-');
            if (dashIdx >= 0)
            {
                isPreRelease = true;
                norm = norm.Substring(0, dashIdx);
            }

            string[] tokens = norm.Split('.');
            if (tokens.Length == 0)
            {
                return false;
            }

            parts = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                int num;
                if (!int.TryParse(tokens[i], out num) || num < 0)
                {
                    return false;
                }
                parts[i] = num;
            }

            return true;
        }

        private static bool TryFindLatestRobloxConnectInLog(
            string filePath,
            out string ipStr,
            out string portStr,
            out bool sawDisconnectAfterLastConnect)
        {
            ipStr = null;
            portStr = null;
            sawDisconnectAfterLastConnect = false;

            // Keep chunk & decoded UTF-8 string strictly below the 85 KB LOH threshold to avoid Gen2 GC pressure
            const int ChunkSize = 32 * 1024;
            const int OverlapBytes = 256;
            const long MaxScanBytes = 32L * 1024L * 1024L;

            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long fileLen = fs.Length;
                if (fileLen <= 0)
                {
                    return false;
                }

                long minPos = fileLen > MaxScanBytes ? fileLen - MaxScanBytes : 0;
                long chunkEnd = fileLen;
                bool sawNewerDisconnect = false;
                byte[] buf = new byte[ChunkSize];

                while (chunkEnd > minPos)
                {
                    long chunkStart = chunkEnd - ChunkSize;
                    if (chunkStart < minPos)
                    {
                        chunkStart = minPos;
                    }

                    int toRead = (int)(chunkEnd - chunkStart);
                    fs.Seek(chunkStart, SeekOrigin.Begin);

                    int offset = 0;
                    while (offset < toRead)
                    {
                        int read = fs.Read(buf, offset, toRead - offset);
                        if (read <= 0)
                        {
                            break;
                        }
                        offset += read;
                    }

                    if (offset > 0)
                    {
                        int decodeStart = 0;
                        if (chunkStart > 0)
                        {
                            // Skip leading UTF-8 continuation bytes (10xxxxxx) if chunkStart landed mid-character
                            int maxSkip = offset < 4 ? offset : 4;
                            while (decodeStart < maxSkip && (buf[decodeStart] & 0xC0) == 0x80)
                            {
                                decodeStart++;
                            }
                        }

                        string chunkText = decodeStart < offset
                            ? Encoding.UTF8.GetString(buf, decodeStart, offset - decodeStart)
                            : string.Empty;

                        if (!string.IsNullOrEmpty(chunkText))
                        {
                            MatchCollection matches = RobloxConnectRegex.Matches(chunkText);
                            if (matches.Count > 0)
                            {
                                Match lastInChunk = matches[matches.Count - 1];
                                int afterIdx = lastInChunk.Index + lastInChunk.Length;
                                bool disconnectedInSameChunk =
                                    afterIdx < chunkText.Length &&
                                    RobloxDisconnectRegex.IsMatch(chunkText, afterIdx);

                                if (sawNewerDisconnect || disconnectedInSameChunk)
                                {
                                    sawDisconnectAfterLastConnect = true;
                                    return false;
                                }

                                ipStr = lastInChunk.Groups[1].Value;
                                portStr = lastInChunk.Groups[2].Value;
                                return true;
                            }

                            if (!sawNewerDisconnect && RobloxDisconnectRegex.IsMatch(chunkText))
                            {
                                sawNewerDisconnect = true;
                            }
                        }
                    }

                    if (chunkStart <= minPos)
                    {
                        break;
                    }

                    long nextEnd = chunkStart + OverlapBytes;
                    if (nextEnd >= chunkEnd)
                    {
                        break;
                    }
                    chunkEnd = nextEnd;
                }
            }

            return false;
        }

        private static string MapRobloxServerRegion(IPAddress ip)
        {
            bool isEuropean;
            return MapRobloxServerRegion(ip, out isEuropean);
        }

        private static string MapRobloxServerRegion(IPAddress ip, out bool isEuropean)
        {
            isEuropean = false;
            if (ip == null)
            {
                return L.T("nt.roblox.game_server", "Roblox Oyun Sunucusu");
            }

            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4 && b[0] == 128 && b[1] == 116)
            {
                byte sub = b[2];
                isEuropean = RegionBlocker.IsEuRobloxThirdOctet(sub);
                if (sub == 5 || sub == 44 || sub == 123) return "Frankfurt (DE)";
                if (sub == 21 || sub == 121) return "Amsterdam (NL)";
                if (sub == 33 || sub == 119) return L.T("nt.roblox.london", "Londra (UK)");
                if (sub == 31 || sub == 124) return L.T("nt.roblox.warsaw", "Varşova (PL)");
                if (sub == 4 || sub == 122) return "Paris (FR)";
                if (IsUsNorthAmericaRobloxSubnet(sub)) return L.T("nt.roblox.us", "Kuzey Amerika (US)");
                if (sub == 50 || sub == 54 || sub == 98 || sub == 105 || sub == 120) return L.T("nt.roblox.asia", "Asya (SG/JP)");
                return L.T("nt.roblox.global", "Roblox Global Sunucu");
            }

            return L.T("nt.roblox.game_server", "Roblox Oyun Sunucusu");
        }

        private static bool IsUsNorthAmericaRobloxSubnet(byte sub)
        {
            switch (sub)
            {
                case 1:
                case 11:
                case 13:
                case 22:
                case 23:
                case 32:
                case 45:
                case 48:
                case 51:
                case 53:
                case 55:
                case 56:
                case 63:
                case 67:
                case 74:
                case 80:
                case 86:
                case 95:
                case 97:
                case 99:
                case 102:
                case 104:
                case 115:
                case 116:
                case 117:
                    return true;
                default:
                    return false;
            }
        }

        public static bool QuickCheckHttpsConnectivity(int timeoutMs = 2500)
        {
            string[] probeHosts = new string[]
            {
                "www.roblox.com",
                "discord.com"
            };

            for (int i = 0; i < probeHosts.Length; i++)
            {
                int statusCode;
                int elapsedMs;
                string err;
                if (ProbeDirectTlsHttpsTarget(probeHosts[i], timeoutMs, out statusCode, out elapsedMs, out err))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsBogonOrPrivateIpv4(string ipStr)
        {
            if (string.IsNullOrEmpty(ipStr))
            {
                return true;
            }

            IPAddress addr;
            if (!IPAddress.TryParse(ipStr, out addr) || addr.AddressFamily != AddressFamily.InterNetwork)
            {
                return true;
            }

            byte[] b = addr.GetAddressBytes();
            if (b.Length != 4)
            {
                return true;
            }

            // 0.0.0.0/8, 10.0.0.0/8, 127.0.0.0/8, >=224.0.0.0 (Multicast/Reserved)
            if (b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224)
            {
                return true;
            }
            // 100.64.0.0/10 (Carrier-Grade NAT / ISP internal sinkhole)
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
            {
                return true;
            }
            // 169.254.0.0/16 (Link-local)
            if (b[0] == 169 && b[1] == 254)
            {
                return true;
            }
            // 172.16.0.0/12
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            {
                return true;
            }
            // 192.168.0.0/16, 192.0.0.0/24, 192.0.2.0/24
            if (b[0] == 192 && (b[1] == 168 || (b[1] == 0 && (b[2] == 0 || b[2] == 2))))
            {
                return true;
            }
            // 198.18.0.0/15, 198.51.100.0/24
            if (b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100)))
            {
                return true;
            }
            // 203.0.113.0/24
            if (b[0] == 203 && b[1] == 0 && b[2] == 113)
            {
                return true;
            }

            return false;
        }

        private static string EnsureCompleteProbeBlacklistPath(string blacklistPath, out bool isTempFile)
        {
            isTempFile = false;
            string resolved = blacklistPath;
            if (string.IsNullOrEmpty(resolved) || !File.Exists(resolved))
            {
                resolved = ResolveFilePathInAppOrCwd(Path.Combine("lists", "roblox_discord_only.txt"));
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
            {
                try
                {
                    string[] lines = File.ReadAllLines(resolved, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string t = lines[i] != null ? lines[i].Trim() : string.Empty;
                        if (t.Length > 0 && t[0] != '#')
                        {
                            existing.Add(t);
                        }
                    }
                }
                catch
                {
                }
            }

            string[] requiredProbeRoots = new string[] { "roblox.com", "rbxcdn.com", "discord.com" };
            bool allPresent = true;
            for (int i = 0; i < requiredProbeRoots.Length; i++)
            {
                if (!existing.Contains(requiredProbeRoots[i]))
                {
                    allPresent = false;
                    existing.Add(requiredProbeRoots[i]);
                }
            }

            if (allPresent && !string.IsNullOrEmpty(resolved) && File.Exists(resolved))
            {
                return resolved;
            }

            try
            {
                string stagingDir = CreateSecureAdminStagingSubDir("probe");
                string tempFile = Path.Combine(stagingDir, "SandDPI_ProbeList_" + Guid.NewGuid().ToString("N") + ".txt");
                List<string> merged = new List<string>(existing);
                File.WriteAllLines(tempFile, merged.ToArray(), new UTF8Encoding(false));
                isTempFile = true;
                return tempFile;
            }
            catch (Exception ex)
            {
                ErrorLogger.Warn("StrategyFinder", "Geçici probe listesi oluşturulamadı: " + ex.Message);
                return resolved;
            }
        }

        private static string SanitizePathText(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(":\\", StringComparison.Ordinal) < 0)
            {
                return text;
            }

            return PathSanitizeRegex.Replace(
                text,
                delegate(Match m)
                {
                    try
                    {
                        string name = Path.GetFileName(m.Value);
                        return string.IsNullOrEmpty(name) ? "[yol]" : name;
                    }
                    catch
                    {
                        return "[yol]";
                    }
                });
        }

        private static bool IsVirtualOrTunnelNic(NetworkInterface nic)
        {
            if (nic == null ||
                nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                !nic.Supports(NetworkInterfaceComponent.IPv4))
            {
                return true;
            }

            string desc = nic.Description == null ? string.Empty : nic.Description;
            string name = nic.Name == null ? string.Empty : nic.Name;
            return IsVirtualNicText(desc) || IsVirtualNicText(name);
        }

        private static bool IsVirtualNicText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (text.IndexOf("Loopback", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("WAN Miniport", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Hyper-V", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("VMware", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("VirtualBox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("vEthernet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Teredo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("6to4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("ISATAP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("WireGuard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Wintun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("OpenVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("ZeroTier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("NordLynx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("CloudflareWARP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Cloudflare WARP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Hamachi", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return ContainsStandaloneAdapterToken(text, "TAP") ||
                   ContainsStandaloneAdapterToken(text, "TUN");
        }

        private static bool ContainsStandaloneAdapterToken(string text, string token)
        {
            int idx = text.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            while (idx >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetter(text[idx - 1]);
                int end = idx + token.Length;
                bool rightOk = end >= text.Length || !char.IsLetter(text[end]);
                if (leftOk && rightOk)
                {
                    return true;
                }
                idx = text.IndexOf(token, idx + 1, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private static bool IsActiveVpnTunnelNic(NetworkInterface nic)
        {
            if (nic == null ||
                nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                !nic.Supports(NetworkInterfaceComponent.IPv4))
            {
                return false;
            }

            string desc = nic.Description ?? string.Empty;
            string name = nic.Name ?? string.Empty;

            // Ignore non-VPN hypervisor/OS virtual adapters (Hyper-V/VMware/VirtualBox/Miniport/Teredo/6to4/ISATAP)
            bool looksLikeVpn =
                nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Ppp ||
                IsVpnAdapterText(desc) ||
                IsVpnAdapterText(name);
            if (!looksLikeVpn)
            {
                return false;
            }

            if (desc.IndexOf("Teredo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                desc.IndexOf("6to4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                desc.IndexOf("ISATAP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                desc.IndexOf("WAN Miniport", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            try
            {
                IPInterfaceProperties props = nic.GetIPProperties();
                if (props == null || props.GatewayAddresses == null)
                {
                    return false;
                }
                GatewayIPAddressInformationCollection gws = props.GatewayAddresses;
                for (int g = 0; g < gws.Count; g++)
                {
                    GatewayIPAddressInformation gw = gws[g];
                    if (gw != null &&
                        gw.Address != null &&
                        gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.Any.Equals(gw.Address))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        private static bool IsVpnAdapterText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            return text.IndexOf("WireGuard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Wintun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("OpenVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("ZeroTier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("NordLynx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("CloudflareWARP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Cloudflare WARP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Hamachi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("ProtonVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Mullvad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Surfshark", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("ExpressVPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Windscribe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("VPN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   ContainsStandaloneAdapterToken(text, "TAP") ||
                   ContainsStandaloneAdapterToken(text, "TUN");
        }

        private static List<string> GetActivePhysicalIpv4NicGuids()
        {
            List<string> guids = new List<string>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (IsVirtualOrTunnelNic(nic) || string.IsNullOrEmpty(nic.Id))
                    {
                        continue;
                    }

                    bool hasRoutableIpv4 = false;
                    IPInterfaceProperties ipProps = nic.GetIPProperties();
                    if (ipProps != null && ipProps.UnicastAddresses != null)
                    {
                        UnicastIPAddressInformationCollection addrs = ipProps.UnicastAddresses;
                        for (int a = 0; a < addrs.Count; a++)
                        {
                            IPAddress addr = addrs[a].Address;
                            if (addr != null && addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                            {
                                byte[] bytes = addr.GetAddressBytes();
                                if (!(bytes[0] == 169 && bytes[1] == 254))
                                {
                                    hasRoutableIpv4 = true;
                                    break;
                                }
                            }
                        }
                    }

                    if (!hasRoutableIpv4)
                    {
                        continue;
                    }

                    using (RegistryKey regNic = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + nic.Id, false))
                    {
                        if (regNic != null)
                        {
                            guids.Add(nic.Id);
                        }
                    }
                }
            }
            catch
            {
            }

            return guids;
        }

        private static bool ApplyLatencyTweaksInternal(out string message)
        {
            using (RegistryKey mmKey = Registry.LocalMachine.OpenSubKey(MultimediaSysProfileRegPath, true))
            {
                if (mmKey == null)
                {
                    message = "Multimedya sistem profili kayıt defteri anahtarı bulunamadı.";
                    return false;
                }

                using (RegistryKey backupRoot = Registry.LocalMachine.CreateSubKey(LatencyBackupRegPath))
                {
                    if (backupRoot == null)
                    {
                        message = "Yedek kayıt defteri anahtarı oluşturulamadı.";
                        return false;
                    }

                    List<string> nicGuids = GetActivePhysicalIpv4NicGuids();

                    // Phase 1: Write ALL backup metadata and commit BackupSaved=1 BEFORE mutating any target registry key
                    int alreadySavedVal;
                    bool hasRootBackup = TryReadRegistryInt32(backupRoot, "BackupSaved", out alreadySavedVal) && alreadySavedVal == 1;
                    if (!hasRootBackup)
                    {
                        // Preserve original pre-tweak values if a legacy HKCU backup exists from an older version
                        if (TryMigrateLegacyHkcuLatencyBackup(backupRoot))
                        {
                            hasRootBackup = true;
                        }
                        else
                        {
                            BackupRegistryDword(mmKey, backupRoot, "NetworkThrottlingIndex");
                        }
                    }

                    using (RegistryKey ifacesBackup = backupRoot.CreateSubKey("Interfaces"))
                    {
                        if (ifacesBackup != null)
                        {
                            for (int i = 0; i < nicGuids.Count; i++)
                            {
                                string guid = nicGuids[i];
                                using (RegistryKey nicReadKey = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + guid, false))
                                {
                                    if (nicReadKey == null)
                                    {
                                        continue;
                                    }

                                    using (RegistryKey nicBackup = ifacesBackup.CreateSubKey(guid))
                                    {
                                        if (nicBackup != null)
                                        {
                                            int nicSavedVal;
                                            if (!TryReadRegistryInt32(nicBackup, "BackupSaved", out nicSavedVal) || nicSavedVal != 1)
                                            {
                                                BackupRegistryDword(nicReadKey, nicBackup, "TcpAckFrequency");
                                                BackupRegistryDword(nicReadKey, nicBackup, "TCPNoDelay");
                                                nicBackup.SetValue("BackupSaved", 1, RegistryValueKind.DWord);
                                                nicBackup.Flush();
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    backupRoot.SetValue("BackupSaved", 1, RegistryValueKind.DWord);
                    backupRoot.Flush();

                    // Clean up any legacy HKCU backup once HKLM backup is safely committed
                    TryDeleteRegistrySubKeyTree(Registry.CurrentUser, LatencyBackupRegPath);

                    // Phase 2: Mutate target keys only after backup is durably written
                    mmKey.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);

                    int updatedNics = 0;
                    for (int i = 0; i < nicGuids.Count; i++)
                    {
                        string guid = nicGuids[i];
                        using (RegistryKey nicKey = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + guid, true))
                        {
                            if (nicKey == null)
                            {
                                continue;
                            }

                            nicKey.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                            nicKey.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                            updatedNics++;
                        }
                    }

                    message = string.Format(
                        "Windows ağ gecikme ince ayarı uygulandı ({0} etkin bağdaştırıcı optimize edildi, orijinal değerler yedeklendi).",
                        updatedNics);
                    return true;
                }
            }
        }

        private static bool RestoreLatencyTweaksInternal(out string message)
        {
            using (RegistryKey mmKey = Registry.LocalMachine.OpenSubKey(MultimediaSysProfileRegPath, true))
            {
                if (mmKey == null)
                {
                    message = "Multimedya sistem profili kayıt defteri anahtarı bulunamadı.";
                    return false;
                }

                int restoredNics;
                bool restoredFromBackup = TryRestoreLatencyFromBackupRoot(Registry.LocalMachine, mmKey, out restoredNics);
                if (!restoredFromBackup)
                {
                    // Fallback to legacy HKCU backup from older versions if HKLM backup is absent/incomplete
                    restoredFromBackup = TryRestoreLatencyFromBackupRoot(Registry.CurrentUser, mmKey, out restoredNics);
                }

                if (restoredFromBackup)
                {
                    // Backup handles are already closed before deleting both HKLM and legacy HKCU keys
                    TryDeleteRegistrySubKeyTree(Registry.LocalMachine, LatencyBackupRegPath);
                    TryDeleteRegistrySubKeyTree(Registry.CurrentUser, LatencyBackupRegPath);

                    message = string.Format(
                        "Orijinal Windows ağ ayarları yedekten geri yüklendi ({0} bağdaştırıcı).",
                        restoredNics);
                    return true;
                }

                // Clean up any partial/corrupt backup keys before falling back to Windows defaults
                TryDeleteRegistrySubKeyTree(Registry.LocalMachine, LatencyBackupRegPath);
                TryDeleteRegistrySubKeyTree(Registry.CurrentUser, LatencyBackupRegPath);

                // Fallback when no valid backup exists: reset tweaked values to Windows defaults
                bool changed = false;
                int curNti;
                if (TryReadRegistryInt32(mmKey, "NetworkThrottlingIndex", out curNti) && curNti == -1)
                {
                    mmKey.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                    changed = true;
                }

                List<string> activeNics = GetActivePhysicalIpv4NicGuids();
                for (int i = 0; i < activeNics.Count; i++)
                {
                    using (RegistryKey nicKey = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + activeNics[i], true))
                    {
                        if (nicKey == null)
                        {
                            continue;
                        }
                        if (nicKey.GetValue("TcpAckFrequency") != null)
                        {
                            nicKey.DeleteValue("TcpAckFrequency", false);
                            changed = true;
                        }
                        if (nicKey.GetValue("TCPNoDelay") != null)
                        {
                            nicKey.DeleteValue("TCPNoDelay", false);
                            changed = true;
                        }
                    }
                }

                message = changed
                    ? "Windows ağ ayarları varsayılan değerlere döndürüldü."
                    : "Ağ ayarları zaten varsayılan durumda.";
                return true;
            }
        }

        private static bool TryRestoreLatencyFromBackupRoot(RegistryKey hiveRoot, RegistryKey mmKey, out int restoredNics)
        {
            restoredNics = 0;
            using (RegistryKey backupRoot = hiveRoot.OpenSubKey(LatencyBackupRegPath, false))
            {
                if (backupRoot == null)
                {
                    return false;
                }

                int savedVal;
                if (!TryReadRegistryInt32(backupRoot, "BackupSaved", out savedVal) || savedVal != 1)
                {
                    return false;
                }

                RestoreRegistryDword(mmKey, backupRoot, "NetworkThrottlingIndex");

                using (RegistryKey ifacesBackup = backupRoot.OpenSubKey("Interfaces", false))
                {
                    if (ifacesBackup != null)
                    {
                        string[] nicGuids = ifacesBackup.GetSubKeyNames();
                        for (int i = 0; i < nicGuids.Length; i++)
                        {
                            string guid = nicGuids[i];
                            Guid parsedNicGuid;
                            if (string.IsNullOrEmpty(guid) || !Guid.TryParse(guid, out parsedNicGuid))
                            {
                                continue;
                            }
                            string canonicalGuid = parsedNicGuid.ToString("B");
                            using (RegistryKey nicBackup = ifacesBackup.OpenSubKey(guid, false))
                            using (RegistryKey nicKey = Registry.LocalMachine.OpenSubKey(TcpipInterfacesRegPath + "\\" + canonicalGuid, true))
                            {
                                if (nicBackup != null && nicKey != null)
                                {
                                    RestoreRegistryDword(nicKey, nicBackup, "TcpAckFrequency");
                                    RestoreRegistryDword(nicKey, nicBackup, "TCPNoDelay");
                                    restoredNics++;
                                }
                            }
                        }
                    }
                }

                return true;
            }
        }

        private static bool TryMigrateLegacyHkcuLatencyBackup(RegistryKey hklmBackupRoot)
        {
            try
            {
                using (RegistryKey legacyRoot = Registry.CurrentUser.OpenSubKey(LatencyBackupRegPath, false))
                {
                    int savedVal;
                    if (legacyRoot == null || !TryReadRegistryInt32(legacyRoot, "BackupSaved", out savedVal) || savedVal != 1)
                    {
                        return false;
                    }

                    CopyBackupDwordRecord(legacyRoot, hklmBackupRoot, "NetworkThrottlingIndex");

                    using (RegistryKey legacyIfaces = legacyRoot.OpenSubKey("Interfaces", false))
                    {
                        if (legacyIfaces != null)
                        {
                            using (RegistryKey hklmIfaces = hklmBackupRoot.CreateSubKey("Interfaces"))
                            {
                                if (hklmIfaces != null)
                                {
                                    string[] nicGuids = legacyIfaces.GetSubKeyNames();
                                    for (int i = 0; i < nicGuids.Length; i++)
                                    {
                                        string guid = nicGuids[i];
                                        Guid parsedNicGuid;
                                        if (string.IsNullOrEmpty(guid) || !Guid.TryParse(guid, out parsedNicGuid))
                                        {
                                            continue;
                                        }
                                        string canonicalGuid = parsedNicGuid.ToString("B");
                                        using (RegistryKey legacyNic = legacyIfaces.OpenSubKey(guid, false))
                                        using (RegistryKey hklmNic = hklmIfaces.CreateSubKey(canonicalGuid))
                                        {
                                            if (legacyNic != null && hklmNic != null)
                                            {
                                                CopyBackupDwordRecord(legacyNic, hklmNic, "TcpAckFrequency");
                                                CopyBackupDwordRecord(legacyNic, hklmNic, "TCPNoDelay");
                                                hklmNic.SetValue("BackupSaved", 1, RegistryValueKind.DWord);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    hklmBackupRoot.SetValue("BackupSaved", 1, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void CopyBackupDwordRecord(RegistryKey sourceBackup, RegistryKey destBackup, string valueName)
        {
            int existedVal;
            if (!TryReadRegistryInt32(sourceBackup, valueName + "_Existed", out existedVal))
            {
                return;
            }

            if (existedVal == 1)
            {
                int origVal;
                if (TryReadRegistryInt32(sourceBackup, valueName + "_Value", out origVal))
                {
                    destBackup.SetValue(valueName + "_Existed", 1, RegistryValueKind.DWord);
                    destBackup.SetValue(valueName + "_Value", origVal, RegistryValueKind.DWord);
                }
            }
            else if (existedVal == 0)
            {
                destBackup.SetValue(valueName + "_Existed", 0, RegistryValueKind.DWord);
            }
        }

        private static bool ValidateLatencyBackupKey(RegistryKey backupKey, out bool hasValidSavedFlag)
        {
            hasValidSavedFlag = false;
            try
            {
                backupKey.GetValueNames();
                object savedObj = backupKey.GetValue("BackupSaved");
                if (savedObj != null)
                {
                    int savedVal;
                    if (!TryReadRegistryInt32(backupKey, "BackupSaved", out savedVal) || (savedVal != 0 && savedVal != 1))
                    {
                        return false;
                    }
                    hasValidSavedFlag = savedVal == 1;
                }

                string[] subKeys = backupKey.GetSubKeyNames();
                if (subKeys != null)
                {
                    for (int s = 0; s < subKeys.Length; s++)
                    {
                        using (RegistryKey sub = backupKey.OpenSubKey(subKeys[s], false))
                        {
                            if (sub != null)
                            {
                                sub.GetValueNames();
                            }
                        }
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryReadRegistryInt32(RegistryKey key, string valueName, out int value)
        {
            value = 0;
            if (key == null || string.IsNullOrEmpty(valueName))
            {
                return false;
            }

            try
            {
                object raw = key.GetValue(valueName);
                if (raw == null)
                {
                    return false;
                }

                if (raw is int)
                {
                    value = (int)raw;
                    return true;
                }
                if (raw is uint)
                {
                    value = unchecked((int)(uint)raw);
                    return true;
                }
                if (raw is long)
                {
                    long l = (long)raw;
                    if (l >= int.MinValue && l <= uint.MaxValue)
                    {
                        value = unchecked((int)l);
                        return true;
                    }
                    return false;
                }

                string s = raw as string;
                if (s != null)
                {
                    return int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
                }

                value = Convert.ToInt32(raw, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryDeleteRegistrySubKeyTree(RegistryKey root, string subKeyPath)
        {
            if (root == null || string.IsNullOrEmpty(subKeyPath))
            {
                return false;
            }

            try
            {
                using (RegistryKey check = root.OpenSubKey(subKeyPath, false))
                {
                    if (check == null)
                    {
                        return false;
                    }
                }
                root.DeleteSubKeyTree(subKeyPath, false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void BackupRegistryDword(RegistryKey sourceKey, RegistryKey backupKey, string valueName)
        {
            int existingVal;
            if (TryReadRegistryInt32(sourceKey, valueName, out existingVal))
            {
                backupKey.SetValue(valueName + "_Existed", 1, RegistryValueKind.DWord);
                backupKey.SetValue(valueName + "_Value", existingVal, RegistryValueKind.DWord);
            }
            else if (sourceKey.GetValue(valueName) == null)
            {
                backupKey.SetValue(valueName + "_Existed", 0, RegistryValueKind.DWord);
            }
        }

        private static void RestoreRegistryDword(RegistryKey targetKey, RegistryKey backupKey, string valueName)
        {
            int existedVal;
            if (!TryReadRegistryInt32(backupKey, valueName + "_Existed", out existedVal))
            {
                return;
            }

            if (existedVal == 1)
            {
                int origVal;
                if (TryReadRegistryInt32(backupKey, valueName + "_Value", out origVal))
                {
                    targetKey.SetValue(valueName, origVal, RegistryValueKind.DWord);
                }
            }
            else if (existedVal == 0)
            {
                targetKey.DeleteValue(valueName, false);
            }
        }

        private static void SafeLog(Action<string> logger, string message)
        {
            if (logger != null && !string.IsNullOrEmpty(message))
            {
                try
                {
                    logger(message);
                }
                catch
                {
                }
            }
        }
    }
}
