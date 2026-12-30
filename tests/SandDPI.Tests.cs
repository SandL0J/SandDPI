using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SandDPI.Tests
{
    internal static class TestRunner
    {
        private static int _passed;
        private static int _failed;
        private static int _skipped;

        [STAThread]
        private static int Main(string[] args)
        {
            bool runLiveNetworkTests = true;
            bool runUiTests = true;
            string repoRoot = Directory.GetCurrentDirectory();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--offline", StringComparison.OrdinalIgnoreCase))
                {
                    runLiveNetworkTests = false;
                }
                else if (string.Equals(args[i], "--headless", StringComparison.OrdinalIgnoreCase))
                {
                    runUiTests = false;
                }
                else if (Directory.Exists(args[i]))
                {
                    repoRoot = Path.GetFullPath(args[i]);
                }
            }

            Console.WriteLine("=== SandDPI Automated Test & Debug Suite ===");
            Console.WriteLine("Repo root: " + repoRoot);
            Console.WriteLine();

            // 1. DpiEngine unit tests
            Run("DpiEngine.BuildFilterString (default + all flags)", TestBuildFilterString);
            Run("DpiEngine.TestFilterCompilation (native WinDivert.dll)", TestNativeFilterCompilation);
            Run("DpiEngine.TlsSniExtraction & MidSniSplit", TestTlsSniAndSplit);
            Run("DpiEngine.PostQuantumTruncatedClientHello", TestPostQuantumTruncatedClientHello);
            Run("DpiEngine.ComputeAutoTtl", TestComputeAutoTtl);
            Run("DpiEngine.IsQuicInitialPacket", TestQuicInitialDetection);
            Run("DpiEngine.TamperHttpHostInPlace", TestHttpHostTamper);
            Run("DpiEngine.DnsCacheKey & QuestionCasing", TestDnsCacheKeyAndCasing);
            Run("DpiEngine.LocalAndBootstrapDnsDetection", TestLocalAndBootstrapDns);
            Run("DpiEngine.Ipv6UdpDnsDetection", TestIpv6UdpDnsDetection);
            Run("DpiEngine.DohCacheImportExport", TestDohCacheImportExport);
            Run("DpiEngine.NormalizeDohEndpointUrl", TestNormalizeDohUrl);
            Run("DpiEngine.CustomBypassOptionsPresets", TestCustomBypassPresets);

            // 2. RegionBlocker tests
            Run("RegionBlocker.EuAndNonEuClassification", TestRegionBlocker);

            // 3. CountryPacks, IspPresets, Localization
            Run("CountryPacks.DiscoverAll, InlineComments, Dedupe & Cache", delegate { TestCountryPacks(repoRoot); });
            Run("IspPresets.GetAll, FindById, Vodafone & Superonline", TestIspPresets);
            Run("Localization.FullTrEnParityAndNoEmojiCheck", TestLocalization);

            // 4. AppSettings / SettingsStore round-trip & legacy migration
            Run("AppSettings.JsonRoundTripAndLegacyMigration", TestAppSettingsRoundTripAndMigration);

            // 5. AutoUpdater path safety, ZipSlip & real ZIP fixture extraction
            Run("AutoUpdater.ProgramFilesX86AndSecurityGuards", TestAutoUpdaterPathSafety);
            Run("AutoUpdater.ExtractUpdateZipSafely (ZipSlip + Staging + UserCustom)", TestAutoUpdaterZipExtraction);

            // 6. NetworkTools & ErrorLogger unit tests
            Run("NetworkTools.IpClassification", TestNetworkToolsIpHelpers);
            Run("ErrorLogger.WriteSanitizeRotateAndRead", TestErrorLogger);
            Run("ErrorLogger.PrivacySanitizationAndSupportReport", TestErrorLoggerPrivacySanitization);

            // 7. Frontend WinForms UI smoke test (MainForm/SettingsForm/DiagnosticsForm/MiniOverlayForm/AppIcon)
            if (runUiTests)
            {
                Run("Frontend.UiFormsAndIcons SmokeTest", delegate { TestMainFormUiSmoke(repoRoot); });
            }
            else
            {
                _skipped++;
            }

            // 7. Live network debug tests (optional)
            if (runLiveNetworkTests)
            {
                Run("Live.MeasureHostPingStats (tr.rbxcdn.com)", TestLivePingRobloxCdn);
                Run("Live.MeasureHostPingStats (1.1.1.1)", TestLivePingCloudflare);
                Run("Live.QuickCheckHttpsConnectivity", TestLiveQuickHttps);
            }
            else
            {
                _skipped += 3;
            }

            Console.WriteLine();
            Console.WriteLine(string.Format("=== Results: {0} passed, {1} failed, {2} skipped ===", _passed, _failed, _skipped));
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (SkipException sex)
            {
                _skipped++;
                Console.WriteLine("[SKIP] " + name + " — " + sex.Message);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " — " + ex.Message);
            }
        }

        private sealed class SkipException : Exception
        {
            public SkipException(string msg) : base(msg) { }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("Assertion failed: " + message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(string.Format("Assertion failed ({0}): expected '{1}', actual '{2}'", message, expected, actual));
            }
        }

        private static void TestBuildFilterString()
        {
            string err;
            string f1 = DpiEngine.BuildFilterString("1.1.1.1", 53, true, true, true, true, out err);
            Assert(f1 != null && err == null, "Expected valid filter, got err: " + err);
            Assert(f1.IndexOf("tcp.DstPort == 443 and tcp.PayloadLength >= 6", StringComparison.Ordinal) >= 0, "Expected narrowed port 443 ClientHello filter");
            Assert(f1.IndexOf("tcp.DstPort == 80 and tcp.PayloadLength < 1200", StringComparison.Ordinal) >= 0, "Expected port 80 filter");
            Assert(f1.IndexOf("(ipv6 and (", StringComparison.Ordinal) >= 0, "Expected IPv6 DPI bypass rule group");
            Assert(f1.IndexOf("udp.DstPort == 53", StringComparison.Ordinal) >= 0, "Expected IPv6 DNS block");
            Assert(f1.IndexOf("128.116.0.0", StringComparison.Ordinal) >= 0, "Expected Roblox AS22697 filter");

            string fBad = DpiEngine.BuildFilterString("not-an-ip", 53, false, false, false, false, out err);
            Assert(fBad == null && !string.IsNullOrEmpty(err), "Invalid IP should fail BuildFilterString");
        }

        private static void TestNativeFilterCompilation()
        {
            string dllPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WinDivert.dll");
            if (!File.Exists(dllPath))
            {
                throw new SkipException("WinDivert.dll not in test runner directory");
            }

            string err;
            bool ok1 = DpiEngine.TestFilterCompilation("1.1.1.1", 53, true, true, true, true, out err);
            Assert(ok1, "WinDivert filter (all flags ON) failed to compile: " + err);

            bool ok2 = DpiEngine.TestFilterCompilation("94.140.14.140", 5353, false, false, false, false, out err);
            Assert(ok2, "WinDivert filter (minimal flags, port 5353) failed to compile: " + err);
        }

        private static void TestTlsSniAndSplit()
        {
            byte[] hello = DpiEngine.BuildFakeTlsClientHello("discord.com");
            int sniOffset;
            int sniLen;
            string extracted = DpiEngine.TryExtractTlsSniWithOffset(hello, 0, hello.Length, out sniOffset, out sniLen);
            AssertEqual("discord.com", extracted, "Extracted SNI");
            Assert(sniOffset > 10 && sniLen == "discord.com".Length, "Valid SNI offset/length");

            int split = DpiEngine.ComputeMidSniSplitPos(sniOffset, sniLen, hello.Length, 0, 2, hello.Length - 2);
            Assert(split > sniOffset && split < sniOffset + sniLen, "Split must be strictly inside SNI");
            Assert(!DpiEngine.IsTruncatedTlsClientHello(hello, 0, hello.Length), "Complete ClientHello must not be flagged as truncated");
        }

        private static void TestPostQuantumTruncatedClientHello()
        {
            // Simulate a 1750-byte Post-Quantum (ML-KEM768) TLS 1.3 ClientHello truncated at 1460B TCP MSS
            byte[] pqSeg1 = new byte[1460];
            pqSeg1[0] = 0x16; // Handshake
            pqSeg1[1] = 0x03; // TLS 1.0 record layer
            pqSeg1[2] = 0x01;
            pqSeg1[3] = (byte)(1745 >> 8);
            pqSeg1[4] = (byte)(1745 & 0xFF);
            pqSeg1[5] = 0x01; // ClientHello
            Assert(DpiEngine.IsTruncatedTlsClientHello(pqSeg1, 0, pqSeg1.Length), "Truncated 1750B PQ ClientHello must be detected");
        }

        private static void TestComputeAutoTtl()
        {
            AssertEqual((byte)3, DpiEngine.ComputeAutoTtl(0), "Unknown TTL fallback (AutoTtlFallback = 3)");
            AssertEqual((byte)0, DpiEngine.ComputeAutoTtl(63), "Distance 1 (<4) must return 0");
            AssertEqual((byte)0, DpiEngine.ComputeAutoTtl(62), "Distance 2 (<4) must return 0");
            AssertEqual((byte)0, DpiEngine.ComputeAutoTtl(61), "Distance 3 (<4) must return 0");
            AssertEqual((byte)2, DpiEngine.ComputeAutoTtl(60), "Distance 4 -> fake TTL 2");
            AssertEqual((byte)4, DpiEngine.ComputeAutoTtl(58), "Distance 6 -> fake TTL 4");
            AssertEqual((byte)4, DpiEngine.ComputeAutoTtl(57), "Distance 7 -> fake TTL 4");
            AssertEqual((byte)6, DpiEngine.ComputeAutoTtl(55), "Distance 9 -> fake TTL 6");
            AssertEqual((byte)6, DpiEngine.ComputeAutoTtl(54), "Distance 10 -> fake TTL 6");
            AssertEqual((byte)6, DpiEngine.ComputeAutoTtl(100), "Distance 28 -> clamped to AutoTtlMax 6");
            AssertEqual((byte)6, DpiEngine.ComputeAutoTtl(200), "Distance 55 (init 255) -> clamped to AutoTtlMax 6");
        }

        private static void TestQuicInitialDetection()
        {
            byte[] quicV1 = new byte[1200];
            quicV1[0] = 0xC3; // Long header Initial
            quicV1[1] = 0x00; quicV1[2] = 0x00; quicV1[3] = 0x00; quicV1[4] = 0x01;
            Assert(DpiEngine.IsQuicInitialPacket(quicV1, 0, quicV1.Length), "QUIC v1 Initial should match");

            byte[] shortPkt = new byte[500];
            shortPkt[0] = 0xC3; shortPkt[4] = 0x01;
            Assert(!DpiEngine.IsQuicInitialPacket(shortPkt, 0, shortPkt.Length), "Short packet (<1200B) should not match");
        }

        private static void TestHttpHostTamper()
        {
            string raw = "GET / HTTP/1.1\r\nHost: example.com:80\r\nUser-Agent: test\r\n\r\n";
            byte[] bytes = Encoding.ASCII.GetBytes(raw);
            int origLen = bytes.Length;
            DpiEngine.TamperHttpHostInPlace(bytes, 0, bytes.Length);
            AssertEqual(origLen, bytes.Length, "Equal-length tamper");
            string tampered = Encoding.ASCII.GetString(bytes);
            Assert(tampered.IndexOf("hoSt: eXaMpLe.CoM:80", StringComparison.Ordinal) >= 0, "Unexpected tampered HTTP: " + tampered);
        }

        private static void TestDnsCacheKeyAndCasing()
        {
            // Minimal DNS query for "ExAmPlE.CoM" type A (1), class IN (1)
            byte[] q = new byte[]
            {
                0x12, 0x34, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                7, (byte)'E', (byte)'x', (byte)'A', (byte)'m', (byte)'P', (byte)'l', (byte)'E',
                3, (byte)'C', (byte)'o', (byte)'M',
                0,
                0x00, 0x01, 0x00, 0x01
            };

            string kFull = DpiEngine.BuildDnsCacheKey(q);
            Assert(!string.IsNullOrEmpty(kFull), "Cache key should not be empty");

            // Test offset/length overload with 28-byte IP+UDP prefix
            byte[] framed = new byte[28 + q.Length];
            Buffer.BlockCopy(q, 0, framed, 28, q.Length);
            string kSlice = DpiEngine.BuildDnsCacheKey(framed, 28, q.Length);
            AssertEqual(kFull, kSlice, "Offset/length BuildDnsCacheKey must match full-array overload");

            // Test 0x20 casing copy
            byte[] reply = new byte[28 + q.Length];
            Buffer.BlockCopy(q, 0, reply, 28, q.Length);
            for (int i = 28 + 12; i < reply.Length - 4; i++)
            {
                if (reply[i] >= 'A' && reply[i] <= 'Z') reply[i] = (byte)(reply[i] | 0x20);
            }
            DpiEngine.CopyQuestionCasingIfMatching(framed, 28, q.Length, reply, 28, q.Length);
            AssertEqual((byte)'E', reply[28 + 13], "0x20 casing must be restored from query");
            AssertEqual((byte)'C', reply[28 + 21], "0x20 casing must be restored for TLD");
        }

        private static void TestLocalAndBootstrapDns()
        {
            // Single-label "router"
            byte[] localQ = new byte[]
            {
                0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                6, (byte)'r', (byte)'o', (byte)'u', (byte)'t', (byte)'e', (byte)'r', 0,
                0x00, 0x01, 0x00, 0x01
            };
            Assert(DpiEngine.IsLocalOrArpaDnsQuery(localQ, 0, localQ.Length), "Single-label hostname must be local");

            // "dns.google"
            byte[] dohQ = new byte[]
            {
                0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                3, (byte)'d', (byte)'n', (byte)'s',
                6, (byte)'g', (byte)'o', (byte)'o', (byte)'g', (byte)'l', (byte)'e', 0,
                0x00, 0x01, 0x00, 0x01
            };
            Assert(!DpiEngine.IsLocalOrArpaDnsQuery(dohQ, 0, dohQ.Length), "dns.google is not local");
            Assert(DpiEngine.IsDohBootstrapDnsQuery(dohQ, 0, dohQ.Length, "dns.google"), "Should match DoH bootstrap host");
        }

        private static void TestIpv6UdpDnsDetection()
        {
            byte[] pkt = new byte[48];
            pkt[0] = 0x60; // IPv6
            pkt[6] = 17;   // UDP
            pkt[42] = 0x00; pkt[43] = 53; // DstPort = 53
            Assert(DpiEngine.IsIpv6UdpDnsPacket(pkt, (uint)pkt.Length), "IPv6 UDP/53 should be detected");

            pkt[42] = 0x01; pkt[43] = 0xBB; // DstPort = 443
            Assert(!DpiEngine.IsIpv6UdpDnsPacket(pkt, (uint)pkt.Length), "IPv6 UDP/443 should not be detected as DNS");
        }

        private static void TestDohCacheImportExport()
        {
            byte[] resp = new byte[]
            {
                0x12, 0x34, 0x81, 0x80, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                7, (byte)'e', (byte)'x', (byte)'a', (byte)'m', (byte)'p', (byte)'l', (byte)'e',
                3, (byte)'c', (byte)'o', (byte)'m', 0,
                0x00, 0x01, 0x00, 0x01
            };
            string key = DpiEngine.BuildDnsCacheKey(resp);
            string line = key + "|" + Convert.ToBase64String(resp);

            using (DpiEngine eng = new DpiEngine())
            {
                int imported = eng.ImportDohCacheEntries(new string[] { line, "invalid|line", "bad|!!!" }, 120);
                AssertEqual(1, imported, "Only valid DNS response should be imported");
                List<string> exported = eng.ExportDohCacheEntries(10);
                AssertEqual(1, exported.Count, "Export should contain 1 entry");
                AssertEqual(line, exported[0], "Exported line must match imported");
            }
        }

        private static void TestNormalizeDohUrl()
        {
            AssertEqual("https://1.1.1.1/dns-query", DpiEngine.NormalizeDohEndpointUrl(null), "Null fallback");
            AssertEqual("https://8.8.8.8/dns-query", DpiEngine.NormalizeDohEndpointUrl("https://dns.google/dns-query"), "Google normalize");
            AssertEqual("https://94.140.14.140/dns-query", DpiEngine.NormalizeDohEndpointUrl("https://dns.adguard-dns.com/dns-query"), "AdGuard normalize");
        }

        private static void TestCustomBypassPresets()
        {
            CustomBypassOptions pure = CustomBypassOptions.FromPreset(DpiMode.PureFragmentation);
            Assert(pure.TlsFragmentation && !pure.FakeAutoTtl && !pure.FakeBadSeq && !pure.FakeFixedTtl5, "PureFragmentation must disable fakes");

            CustomBypassOptions classic = CustomBypassOptions.FromPreset(DpiMode.ClassicFixedTtl5);
            Assert(classic.FakeFixedTtl5 && !classic.FakeAutoTtl, "ClassicFixedTtl5 must use fixed TTL 5");

            CustomBypassOptions badSeq = CustomBypassOptions.FromPreset(DpiMode.SuperonlineBadSeq);
            Assert(badSeq.FakeBadSeq && badSeq.TlsThreeWaySplit && badSeq.HttpHostTamper, "SuperonlineBadSeq must enable BadSeq + 3-way + HostTamper");

            CustomBypassOptions clone = badSeq.Clone();
            clone.FakeBadSeq = false;
            Assert(badSeq.FakeBadSeq, "Clone must not mutate source options");
        }

        private static uint Ip(byte a, byte b, byte c, byte d)
        {
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d;
        }

        private static void TestRegionBlocker()
        {
            uint frankfurt = Ip(128, 116, 5, 10);
            uint amsterdam = Ip(128, 116, 21, 5);
            uint usEast = Ip(128, 116, 1, 10);
            uint asia = Ip(128, 116, 50, 20);
            uint cloudflare = Ip(1, 1, 1, 1);

            Assert(RegionBlocker.IsEuRobloxIp(frankfurt) && !RegionBlocker.IsNonEuRobloxIp(frankfurt), "Frankfurt must be EU");
            Assert(RegionBlocker.IsEuRobloxIp(amsterdam) && !RegionBlocker.IsNonEuRobloxIp(amsterdam), "Amsterdam must be EU");
            Assert(!RegionBlocker.IsEuRobloxIp(usEast) && RegionBlocker.IsNonEuRobloxIp(usEast), "US must be Non-EU Roblox");
            Assert(!RegionBlocker.IsEuRobloxIp(asia) && RegionBlocker.IsNonEuRobloxIp(asia), "Asia must be Non-EU Roblox");
            Assert(!RegionBlocker.IsRobloxUdmuxIp(cloudflare) && !RegionBlocker.IsNonEuRobloxIp(cloudflare), "1.1.1.1 is not Roblox");
        }

        private static void TestCountryPacks(string repoRoot)
        {
            List<CountryPack> packs1 = CountryPacks.DiscoverAll(repoRoot);
            Assert(packs1.Count >= 2, "Expected at least 2 country packs in lists/countries");
            AssertEqual("TR", packs1[0].Code, "TR pack should sort first");
            Assert(packs1[0].DomainCount > 0, "TR pack should have domains");

            // Second call should hit cache and return identical metadata
            List<CountryPack> packs2 = CountryPacks.DiscoverAll(repoRoot);
            AssertEqual(packs1.Count, packs2.Count, "Cached pack count must match");
            AssertEqual(packs1[0].DomainCount, packs2[0].DomainCount, "Cached domain count must match");

            // Verify inline # comment stripping, normalization and deduplication in an isolated fixture
            string tmpDir = Path.Combine(Path.GetTempPath(), "SandDPI_CountryPackTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                string countriesDir = Path.Combine(Path.Combine(tmpDir, "lists"), "countries");
                Directory.CreateDirectory(countriesDir);
                string packFile = Path.Combine(countriesDir, "xx_fixture.txt");
                File.WriteAllLines(packFile, new string[]
                {
                    "# @id: xx_fixture",
                    "# @code: XX",
                    "# @name_tr: Test Paketi",
                    "# @name_en: Test Pack",
                    "",
                    "# full line comment",
                    "example.com # inline comment should be stripped",
                    "EXAMPLE.COM   # uppercase duplicate",
                    "*.example.com # wildcard duplicate",
                    ".example.com. # leading/trailing dot duplicate",
                    "discord.com # chat platform",
                    "   # whitespace comment"
                }, Encoding.UTF8);

                List<CountryPack> parsed = CountryPacks.DiscoverAll(tmpDir);
                AssertEqual(1, parsed.Count, "Fixture should discover exactly 1 country pack");
                AssertEqual("xx_fixture", parsed[0].Id, "Fixture pack ID");
                AssertEqual("XX", parsed[0].Code, "Fixture pack code");
                AssertEqual(2, parsed[0].DomainCount, "Inline # comments must be stripped and domains deduplicated");
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void TestIspPresets()
        {
            IspPreset[] all = IspPresets.GetAll();
            Assert(all.Length >= 5, "Expected at least 5 ISP presets including Vodafone");
            IspPreset found = IspPresets.FindById(all[0].Id);
            Assert(found != null && found.Id == all[0].Id, "FindById should return matching preset");

            IspPreset vodafone = IspPresets.FindById("vodafone");
            Assert(vodafone != null, "Vodafone ISP preset must exist");
            AssertEqual(DpiMode.ZeroStutterAutoTtl, vodafone.Mode, "Vodafone preset mode");
            Assert(vodafone.UseDoH, "Vodafone preset should enable DoH");
            Assert(!string.IsNullOrEmpty(vodafone.DescriptionTr) && !string.IsNullOrEmpty(vodafone.DescriptionEn),
                "Vodafone preset must have TR and EN descriptions");

            IspPreset superonline = IspPresets.FindById("superonline");
            Assert(superonline != null, "Superonline ISP preset must exist");
            AssertEqual(DpiMode.SuperonlineBadSeq, superonline.Mode, "Superonline preset mode");
            Assert(superonline.UseDoH, "Superonline preset should enable DoH");
            Assert(superonline.DoHUrl.IndexOf("1.1.1.1", StringComparison.OrdinalIgnoreCase) < 0,
                "Superonline default DoH must not be 1.1.1.1 (got: " + superonline.DoHUrl + ")");
            Assert(superonline.DoHUrl.IndexOf("adguard", StringComparison.OrdinalIgnoreCase) >= 0,
                "Superonline default DoH should use AdGuard");

            for (int i = 0; i < all.Length; i++)
            {
                Assert(!string.IsNullOrEmpty(all[i].Id), "Preset ID must not be empty");
                Assert(!string.IsNullOrEmpty(all[i].Name), "Preset Name must not be empty");
                Assert(!string.IsNullOrEmpty(all[i].GetDescription("tr")), "Preset TR description must not be empty: " + all[i].Id);
                Assert(!string.IsNullOrEmpty(all[i].GetDescription("en")), "Preset EN description must not be empty: " + all[i].Id);
            }
        }

        private static bool ContainsEmojiOrSymbolSlop(string value, out char offendingChar)
        {
            offendingChar = '\0';
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                int code = (int)c;
                if (char.IsSurrogate(c) ||
                    (code >= 0x2600 && code <= 0x27BF) ||
                    (code >= 0x2300 && code <= 0x23FF) ||
                    (code >= 0x2B00 && code <= 0x2BFF) ||
                    code == 0xFE0E ||
                    code == 0xFE0F ||
                    code == 0x200D ||
                    code == 0x20E3)
                {
                    offendingChar = c;
                    return true;
                }
            }
            return false;
        }

        private static void TestLocalization()
        {
            FieldInfo trField = typeof(L).GetField("TrStrings", BindingFlags.NonPublic | BindingFlags.Static);
            FieldInfo enField = typeof(L).GetField("EnStrings", BindingFlags.NonPublic | BindingFlags.Static);
            Dictionary<string, string> trDict = (Dictionary<string, string>)trField.GetValue(null);
            Dictionary<string, string> enDict = (Dictionary<string, string>)enField.GetValue(null);
            Assert(trDict.Count >= 400, "Expected >= 400 TR localization keys");
            AssertEqual(trDict.Count, enDict.Count, "TR and EN dictionary key counts must match");

            foreach (KeyValuePair<string, string> kv in trDict)
            {
                Assert(enDict.ContainsKey(kv.Key), "Missing EN key: " + kv.Key);
                Assert(!string.IsNullOrEmpty(kv.Value), "Empty TR value for key: " + kv.Key);
                Assert(!string.IsNullOrEmpty(enDict[kv.Key]), "Empty EN value for key: " + kv.Key);

                char badTr;
                Assert(!ContainsEmojiOrSymbolSlop(kv.Value, out badTr),
                    string.Format("Emoji/symbol found in TR key '{0}': U+{1:X4}", kv.Key, (int)badTr));
            }

            foreach (KeyValuePair<string, string> kv in enDict)
            {
                Assert(trDict.ContainsKey(kv.Key), "Missing TR key: " + kv.Key);
                Assert(!string.IsNullOrEmpty(kv.Value), "Empty EN value for key: " + kv.Key);

                char badEn;
                Assert(!ContainsEmojiOrSymbolSlop(kv.Value, out badEn),
                    string.Format("Emoji/symbol found in EN key '{0}': U+{1:X4}", kv.Key, (int)badEn));
            }

            string prev = L.CurrentLanguage;
            try
            {
                L.SetLanguage("tr");
                string tr = L.T("status.unreachable", "Erişim Yok");
                L.SetLanguage("en");
                string en = L.T("status.unreachable", "Erişim Yok");
                Assert(!string.IsNullOrEmpty(tr) && !string.IsNullOrEmpty(en) && en != tr, "EN string should differ from TR");
            }
            finally
            {
                L.SetLanguage(prev);
            }
        }

        private static void TestAppSettingsRoundTripAndMigration()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "SandDPI_SettingsTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmpDir);
                string v2Path = Path.Combine(tmpDir, "settings.json");

                AppSettings orig = new AppSettings();
                orig.OnboardingCompleted = true;
                orig.Language = "en";
                orig.ScopeId = SettingsStore.ScopeDiscordRoblox;
                orig.ModeId = SettingsStore.ModeSuperonline;
                orig.DnsId = SettingsStore.DnsCustom;
                orig.CustomDnsEndpoint = "9.9.9.9:5353";
                orig.ActiveCountryPackId = "tr_blocked";
                orig.SelectedIspId = "superonline";
                orig.UseWhitelist = false;
                orig.BlockQuic = false;
                orig.AutoHealEnabled = false;
                orig.MinimizeToTrayOnClose = false;
                orig.MinimizeNoticeShown = true;
                orig.HotkeysEnabled = true;
                orig.MiniOverlayEnabled = true;
                orig.BlockNonEuRobloxServers = true;
                orig.GameModeAutoStart = true;
                orig.GameModeAutoStop = true;
                orig.CustomOptions.FakeBadSeq = true;
                orig.CustomOptions.TlsThreeWaySplit = true;
                orig.CustomOptions.HttpHostTamper = true;

                NetworkProfileSnapshot snap = new NetworkProfileSnapshot();
                snap.ModeId = SettingsStore.ModeSuperonline;
                snap.DnsId = SettingsStore.DnsAdguardDoh;
                snap.BlockQuic = true;
                snap.UpdatedUtcTicks = 638000000000000000L;
                orig.NetworkMemory["NET_TEST_FP"] = snap;

                bool saved = SettingsStore.SaveToPath(orig, v2Path);
                Assert(saved, "SaveToPath should succeed");
                Assert(File.Exists(v2Path), "settings.json should exist after SaveToPath");

                AppSettings reloaded = SettingsStore.LoadFromPath(v2Path, false);
                AssertEqual(SettingsStore.CurrentSchemaVersion, reloaded.SchemaVersion, "SchemaVersion");
                AssertEqual(true, reloaded.OnboardingCompleted, "OnboardingCompleted");
                AssertEqual("en", reloaded.Language, "Language");
                AssertEqual(SettingsStore.ScopeDiscordRoblox, reloaded.ScopeId, "ScopeId");
                AssertEqual(SettingsStore.ModeSuperonline, reloaded.ModeId, "ModeId");
                AssertEqual(SettingsStore.DnsCustom, reloaded.DnsId, "DnsId");
                AssertEqual("9.9.9.9:5353", reloaded.CustomDnsEndpoint, "CustomDnsEndpoint");
                AssertEqual("tr_blocked", reloaded.ActiveCountryPackId, "ActiveCountryPackId");
                AssertEqual("superonline", reloaded.SelectedIspId, "SelectedIspId");
                AssertEqual(false, reloaded.UseWhitelist, "UseWhitelist");
                AssertEqual(false, reloaded.BlockQuic, "BlockQuic");
                AssertEqual(false, reloaded.AutoHealEnabled, "AutoHealEnabled");
                AssertEqual(false, reloaded.MinimizeToTrayOnClose, "MinimizeToTrayOnClose");
                AssertEqual(true, reloaded.MinimizeNoticeShown, "MinimizeNoticeShown");
                AssertEqual(true, reloaded.HotkeysEnabled, "HotkeysEnabled");
                AssertEqual(true, reloaded.MiniOverlayEnabled, "MiniOverlayEnabled");
                AssertEqual(true, reloaded.BlockNonEuRobloxServers, "BlockNonEuRobloxServers");
                AssertEqual(true, reloaded.GameModeAutoStart, "GameModeAutoStart");
                AssertEqual(true, reloaded.GameModeAutoStop, "GameModeAutoStop");
                Assert(reloaded.CustomOptions.FakeBadSeq && reloaded.CustomOptions.TlsThreeWaySplit && reloaded.CustomOptions.HttpHostTamper,
                    "CustomOptions round-trip failed");
                Assert(reloaded.NetworkMemory.ContainsKey("NET_TEST_FP"), "NetworkMemory key should round-trip");
                AssertEqual(SettingsStore.DnsAdguardDoh, reloaded.NetworkMemory["NET_TEST_FP"].DnsId, "NetworkMemory DnsId");

                // Legacy v1 JSON migration test
                string legacyPath = Path.Combine(tmpDir, "legacy_settings.json");
                string legacyJson =
                    "{\n" +
                    "  \"ProfileIndex\": 3,\n" +
                    "  \"DnsIndex\": 7,\n" +
                    "  \"BlockQuicInitial\": false,\n" +
                    "  \"AutoHealNetwork\": false,\n" +
                    "  \"EnableWhitelist\": false,\n" +
                    "  \"MiniOverlay\": true,\n" +
                    "  \"BlockNonEuRobloxServers\": true,\n" +
                    "  \"TargetScope\": \"roblox_discord\",\n" +
                    "  \"CustomBypassMask\": 131,\n" +
                    "  \"Language\": \"en\"\n" +
                    "}";
                File.WriteAllText(legacyPath, legacyJson, Encoding.UTF8);

                AppSettings migrated = SettingsStore.LoadFromPath(legacyPath, false);
                AssertEqual(SettingsStore.CurrentSchemaVersion, migrated.SchemaVersion, "Migrated SchemaVersion");
                AssertEqual(true, migrated.OnboardingCompleted, "Migrated user should skip onboarding");
                AssertEqual(SettingsStore.ModeSuperonline, migrated.ModeId, "Migrated ProfileIndex 3 -> superonline");
                AssertEqual(SettingsStore.DnsAdguardDoh, migrated.DnsId, "Migrated DnsIndex 7 -> adguard_doh");
                AssertEqual(SettingsStore.ScopeDiscordRoblox, migrated.ScopeId, "Migrated TargetScope -> discord_roblox");
                AssertEqual(false, migrated.BlockQuic, "Migrated BlockQuic");
                AssertEqual(false, migrated.AutoHealEnabled, "Migrated AutoHealEnabled");
                AssertEqual(false, migrated.UseWhitelist, "Migrated UseWhitelist");
                AssertEqual(true, migrated.MiniOverlayEnabled, "Migrated MiniOverlayEnabled");
                AssertEqual(true, migrated.BlockNonEuRobloxServers, "Migrated BlockNonEuRobloxServers");
                AssertEqual("en", migrated.Language, "Migrated Language");
                Assert(migrated.CustomOptions.TlsFragmentation && migrated.CustomOptions.TlsThreeWaySplit && migrated.CustomOptions.FakeBadSeq,
                    "Migrated CustomBypassMask (1+2+128=131) should decode correctly");

                string rewritten = File.ReadAllText(legacyPath, Encoding.UTF8);
                Assert(rewritten.IndexOf("\"SchemaVersion\"", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Migrated file should be rewritten in v2 schema");
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void TestAutoUpdaterZipExtraction()
        {
            MethodInfo extractMethod = typeof(AutoUpdater).GetMethod(
                "ExtractUpdateZipSafely",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert(extractMethod != null, "ExtractUpdateZipSafely reflection lookup failed");

            string tmpDir = Path.Combine(Path.GetTempPath(), "SandDPI_ZipTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmpDir);

                // 1. ZipSlip rejection test
                string badZipPath = Path.Combine(tmpDir, "zipslip.zip");
                string badStaging = Path.Combine(tmpDir, "staging_bad");
                Directory.CreateDirectory(badStaging);
                using (FileStream fs = new FileStream(badZipPath, FileMode.Create, FileAccess.Write))
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    AddZipTextEntry(zip, "SandDPI.exe", "fake-exe");
                    AddZipTextEntry(zip, "../evil.txt", "pwned");
                }

                object[] badArgs = new object[] { badZipPath, badStaging, null, null };
                bool badOk = (bool)extractMethod.Invoke(null, badArgs);
                Assert(!badOk, "ZipSlip archive with ../evil.txt must be rejected");
                Assert(!string.IsNullOrEmpty(badArgs[3] as string), "ZipSlip rejection must return an error message");
                Assert(!File.Exists(Path.Combine(tmpDir, "evil.txt")), "evil.txt must never be written outside staging dir");
                Assert(!File.Exists(Path.Combine(badStaging, "SandDPI.exe")), "Rejected archive must not extract SandDPI.exe");

                // 2. Valid update ZIP with companion files, lists, countries, and user_custom.txt preservation
                string goodZipPath = Path.Combine(tmpDir, "valid_update.zip");
                string goodStaging = Path.Combine(tmpDir, "staging_good");
                Directory.CreateDirectory(goodStaging);
                using (FileStream fs = new FileStream(goodZipPath, FileMode.Create, FileAccess.Write))
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    AddZipTextEntry(zip, "SandDPI-v2.0/SandDPI.exe", "MZ-fake-binary");
                    AddZipTextEntry(zip, "SandDPI-v2.0/WinDivert.dll", "fake-windivert-dll");
                    AddZipTextEntry(zip, "SandDPI-v2.0/WinDivert64.sys", "fake-windivert-sys");
                    AddZipTextEntry(zip, "SandDPI-v2.0/LICENSE", "MIT");
                    AddZipTextEntry(zip, "SandDPI-v2.0/lists/exclude_whitelist.txt", "turkiye.gov.tr\n");
                    AddZipTextEntry(zip, "SandDPI-v2.0/lists/countries/tr_blocked.txt", "discord.com\n");
                    AddZipTextEntry(zip, "SandDPI-v2.0/lists/user_custom.txt", "should-not-stage.example\n");
                }

                object[] goodArgs = new object[] { goodZipPath, goodStaging, null, null };
                bool goodOk = (bool)extractMethod.Invoke(null, goodArgs);
                Assert(goodOk, "Valid update ZIP failed to extract: " + (goodArgs[3] as string));
                string extractedExe = goodArgs[2] as string;
                Assert(!string.IsNullOrEmpty(extractedExe) && File.Exists(extractedExe), "Extracted SandDPI.exe must exist");
                Assert(File.Exists(Path.Combine(goodStaging, "WinDivert.dll")), "WinDivert.dll must be staged");
                Assert(File.Exists(Path.Combine(goodStaging, "WinDivert64.sys")), "WinDivert64.sys must be staged");
                Assert(File.Exists(Path.Combine(goodStaging, "LICENSE")), "LICENSE must be staged");
                Assert(File.Exists(Path.Combine(Path.Combine(goodStaging, "lists"), "exclude_whitelist.txt")),
                    "lists/exclude_whitelist.txt must be staged");
                Assert(File.Exists(Path.Combine(Path.Combine(Path.Combine(goodStaging, "lists"), "countries"), "tr_blocked.txt")),
                    "lists/countries/tr_blocked.txt must be staged");
                Assert(!File.Exists(Path.Combine(Path.Combine(goodStaging, "lists"), "user_custom.txt")),
                    "lists/user_custom.txt must NOT be staged so user's custom list is preserved");
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void AddZipTextEntry(ZipArchive zip, string entryName, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName);
            using (Stream s = entry.Open())
            using (StreamWriter sw = new StreamWriter(s, Encoding.UTF8))
            {
                sw.Write(content);
            }
        }

        private static void TestErrorLoggerPrivacySanitization()
        {
            string rawTokens =
                "NextDNS=https://dns.nextdns.io/a1b2c3/my-laptop " +
                "ControlD=https://freedns.controld.com/p2/secretToken99 " +
                "CustomDoH=https://doh.example.net/dns-query/privateKey77 " +
                @"Path=C:\Users\GizliKullanici\Desktop\SandDPI.exe";

            string sanitized = ErrorLogger.SanitizeText(rawTokens);
            Assert(sanitized.IndexOf("a1b2c3", StringComparison.OrdinalIgnoreCase) < 0, "NextDNS token must be redacted");
            Assert(sanitized.IndexOf("my-laptop", StringComparison.OrdinalIgnoreCase) < 0, "NextDNS device label must be redacted");
            Assert(sanitized.IndexOf("secretToken99", StringComparison.OrdinalIgnoreCase) < 0, "ControlD token must be redacted");
            Assert(sanitized.IndexOf("privateKey77", StringComparison.OrdinalIgnoreCase) < 0, "DoH path token must be redacted");
            Assert(sanitized.IndexOf("GizliKullanici", StringComparison.OrdinalIgnoreCase) < 0, "Windows username must be redacted");
            Assert(sanitized.IndexOf("[REDACTED]", StringComparison.Ordinal) >= 0, "SanitizeText must insert [REDACTED]");

            string rawReport =
                "DoH: https://dns.nextdns.io/deadbeef/device\r\n" +
                "[TLS-SNI] secret-browsing.example.org (split @ 5)\r\n" +
                "[TLS-SNI-v6] ipv6-private.example.net\r\n" +
                "[HTTP] plain-secret.example.com\r\n" +
                "Son SNI: last-visited.example.org\r\n" +
                "Last SNI: another-visited.example.net\r\n" +
                "Son SNI: Bekleniyor\r\n" +
                "Last SNI: Waiting\r\n" +
                "Mode: balanced\r\n";

            string cleanReport = ErrorLogger.SanitizeForSupportReport(rawReport);
            Assert(cleanReport.IndexOf("deadbeef", StringComparison.OrdinalIgnoreCase) < 0, "Support report must redact NextDNS token");
            Assert(cleanReport.IndexOf("secret-browsing.example.org", StringComparison.OrdinalIgnoreCase) < 0, "[TLS-SNI] domain must be scrubbed");
            Assert(cleanReport.IndexOf("ipv6-private.example.net", StringComparison.OrdinalIgnoreCase) < 0, "[TLS-SNI-v6] domain must be scrubbed");
            Assert(cleanReport.IndexOf("plain-secret.example.com", StringComparison.OrdinalIgnoreCase) < 0, "[HTTP] domain must be scrubbed");
            Assert(cleanReport.IndexOf("last-visited.example.org", StringComparison.OrdinalIgnoreCase) < 0, "Son SNI domain must be scrubbed");
            Assert(cleanReport.IndexOf("another-visited.example.net", StringComparison.OrdinalIgnoreCase) < 0, "Last SNI domain must be scrubbed");
            Assert(cleanReport.IndexOf("[TLS-SNI] [REDACTED_HOST]", StringComparison.Ordinal) >= 0, "Expected [TLS-SNI] [REDACTED_HOST]");
            Assert(cleanReport.IndexOf("Son SNI: Bekleniyor", StringComparison.Ordinal) >= 0, "Placeholder 'Son SNI: Bekleniyor' should remain intact");
            Assert(cleanReport.IndexOf("Last SNI: Waiting", StringComparison.Ordinal) >= 0, "Placeholder 'Last SNI: Waiting' should remain intact");
            Assert(cleanReport.IndexOf("Mode: balanced", StringComparison.Ordinal) >= 0, "Non-sensitive diagnostic fields should remain intact");
        }

        private static void TestAutoUpdaterPathSafety()
        {
            MethodInfo hasUnsafe = typeof(AutoUpdater).GetMethod("HasUnsafeCmdChars", BindingFlags.NonPublic | BindingFlags.Static);
            Assert(hasUnsafe != null, "HasUnsafeCmdChars reflection lookup failed");

            bool x86Unsafe = (bool)hasUnsafe.Invoke(null, new object[] { @"C:\Program Files (x86)\SandDPI\SandDPI.exe" });
            Assert(!x86Unsafe, "Program Files (x86) path must be allowed");

            bool ampUnsafe = (bool)hasUnsafe.Invoke(null, new object[] { @"C:\Test&calc\SandDPI.exe" });
            Assert(ampUnsafe, "Path with '&' must be rejected");

            bool pctUnsafe = (bool)hasUnsafe.Invoke(null, new object[] { @"C:\Test%TEMP%\SandDPI.exe" });
            Assert(pctUnsafe, "Path with '%' must be rejected");

            MethodInfo isTraversal = typeof(AutoUpdater).GetMethod("IsPathTraversal", BindingFlags.NonPublic | BindingFlags.Static);
            Assert(isTraversal != null, "IsPathTraversal reflection lookup failed");
            Assert((bool)isTraversal.Invoke(null, new object[] { "../evil.exe" }), "ZipSlip ../ must be blocked");
            Assert(!(bool)isTraversal.Invoke(null, new object[] { "lists/countries/tr_blocked.txt" }), "Valid nested list path must be allowed");
        }

        private static void TestNetworkToolsIpHelpers()
        {
            Assert(NetworkTools.IsBogonOrPrivateIpv4("127.0.0.1"), "Loopback is private");
            Assert(NetworkTools.IsBogonOrPrivateIpv4("192.168.1.1"), "RFC1918 is private");
            Assert(!NetworkTools.IsBogonOrPrivateIpv4("1.1.1.1"), "1.1.1.1 is public");
            Assert(NetworkTools.IsKnownIspSinkholeIpv4("195.175.254.2"), "BTK sinkhole must be detected");
            Assert(!NetworkTools.IsKnownIspSinkholeIpv4("93.186.137.202"), "Normal IP is not sinkhole");
        }

        private static void TestErrorLogger()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "SandDPI_ErrLogTest_" + Guid.NewGuid().ToString("N"));
            string logPath = Path.Combine(tmpDir, "sanddpi.log");
            try
            {
                ErrorLogger.ConfigureForTests(logPath, 512);
                ErrorLogger.Info("TestCat", @"Loaded C:\Users\SecretName\Desktop\SandDPI\file.txt");
                ErrorLogger.Error("TestCat", "Simulated failure", new InvalidOperationException(@"Bad path C:\Users\Alice\OneDrive - Corp\x"));

                Assert(File.Exists(logPath), "Log file should be created");
                string content = File.ReadAllText(logPath, Encoding.UTF8);
                Assert(content.IndexOf("SecretName", StringComparison.OrdinalIgnoreCase) < 0, "Username must be sanitized");
                Assert(content.IndexOf("Alice", StringComparison.OrdinalIgnoreCase) < 0, "Exception username must be sanitized");
                Assert(content.IndexOf("InvalidOperationException", StringComparison.Ordinal) >= 0, "Exception type must be logged");

                // Trigger rotation past 512 bytes
                for (int i = 0; i < 10; i++)
                {
                    ErrorLogger.Warn("RotTest", "Padding line " + i + " — " + new string('X', 80));
                }
                Assert(File.Exists(logPath + ".1"), "Log rotation should create .1 archive");

                List<string> recent = ErrorLogger.ReadRecentEntries(5);
                Assert(recent.Count > 0 && recent.Count <= 5, "ReadRecentEntries must respect maxLines cap");
            }
            finally
            {
                ErrorLogger.ConfigureForTests(null, 0);
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void TestMainFormUiSmoke(string repoRoot)
        {
            string prevDir = Directory.GetCurrentDirectory();
            string origLang = L.CurrentLanguage;
            try
            {
                Directory.SetCurrentDirectory(repoRoot);
                Application.EnableVisualStyles();
                List<Exception> uiExceptions = new List<Exception>();
                ThreadExceptionEventHandler handler = delegate(object s, ThreadExceptionEventArgs e) { uiExceptions.Add(e.Exception); };
                Application.ThreadException += handler;
                try
                {
                    // 1. AppIcon smoke checks
                    using (Icon appIcon = AppIcon.CreateAppIcon())
                    {
                        Assert(appIcon != null && appIcon.Width > 0 && appIcon.Height > 0, "CreateAppIcon returned invalid icon");
                    }
                    using (Icon trayActive = AppIcon.CreateTrayIcon(true, false))
                    using (Icon trayIdle = AppIcon.CreateTrayIcon(false, false))
                    using (Icon trayBusy = AppIcon.CreateTrayIcon(false, true))
                    {
                        Assert(trayActive != null && trayActive.Width > 0, "CreateTrayIcon(true, false) returned invalid icon");
                        Assert(trayIdle != null && trayIdle.Width > 0, "CreateTrayIcon(false, false) returned invalid icon");
                        Assert(trayBusy != null && trayBusy.Width > 0, "CreateTrayIcon(false, true) returned invalid icon");
                    }

                    // 2. MainForm smoke check (TR/EN localization + visual state transitions)
                    using (MainForm form = new MainForm(false))
                    {
                        form.StartPosition = FormStartPosition.Manual;
                        form.Location = new Point(-2000, -2000);
                        form.Show();
                        Application.DoEvents();

                        MethodInfo applyLoc = typeof(MainForm).GetMethod("ApplyLocalization", BindingFlags.NonPublic | BindingFlags.Instance);
                        MethodInfo refreshVis = typeof(MainForm).GetMethod("RefreshVisualState", BindingFlags.NonPublic | BindingFlags.Instance);
                        MethodInfo showErr = typeof(MainForm).GetMethod("ShowErrorCard", BindingFlags.NonPublic | BindingFlags.Instance);
                        Assert(applyLoc != null && refreshVis != null && showErr != null, "MainForm reflection methods missing");

                        L.SetLanguage("en");
                        applyLoc.Invoke(form, null);
                        refreshVis.Invoke(form, null);
                        Application.DoEvents();

                        L.SetLanguage("tr");
                        applyLoc.Invoke(form, null);
                        showErr.Invoke(form, new object[] { true, "Sürücü hatası", "Test hata gövdesi." });
                        Application.DoEvents();

                        form.Hide();
                        Application.DoEvents();
                    }

                    // 3. SettingsForm & DiagnosticsForm smoke checks (all tabs)
                    using (EngineController ctrl = new EngineController())
                    {
                        AppSettings testSettings = new AppSettings();
                        testSettings.OnboardingCompleted = true;

                        using (SettingsForm settingsForm = new SettingsForm(
                            ctrl,
                            testSettings,
                            0,
                            delegate(bool restartNeeded) { },
                            delegate { },
                            delegate(int diagTab) { }))
                        {
                            settingsForm.StartPosition = FormStartPosition.Manual;
                            settingsForm.Location = new Point(-2000, -2000);
                            settingsForm.Show();
                            Application.DoEvents();

                            for (int tab = 0; tab < 4; tab++)
                            {
                                settingsForm.SelectTab(tab);
                                Application.DoEvents();
                            }
                            settingsForm.RefreshFromSettings();
                            Application.DoEvents();

                            settingsForm.Hide();
                            Application.DoEvents();
                        }

                        using (DiagnosticsForm diagForm = new DiagnosticsForm(
                            ctrl,
                            testSettings,
                            0,
                            delegate { },
                            delegate { }))
                        {
                            diagForm.StartPosition = FormStartPosition.Manual;
                            diagForm.Location = new Point(-2000, -2000);
                            diagForm.Show();
                            Application.DoEvents();

                            for (int tab = 0; tab < 3; tab++)
                            {
                                diagForm.SelectTab(tab);
                                Application.DoEvents();
                            }

                            diagForm.Hide();
                            Application.DoEvents();
                        }
                    }

                    // 4. MiniOverlayForm smoke check
                    using (MiniOverlayForm overlay = new MiniOverlayForm())
                    {
                        overlay.StartPosition = FormStartPosition.Manual;
                        overlay.Location = new Point(-2000, -2000);
                        overlay.Show();
                        overlay.UpdateStatus(true, 28, null);
                        Application.DoEvents();
                        overlay.StoppedText = "Kapalı";
                        overlay.UpdateStatus(false, 0, null);
                        Application.DoEvents();
                        overlay.Hide();
                        Application.DoEvents();
                    }
                }
                finally
                {
                    Application.ThreadException -= handler;
                }

                Assert(uiExceptions.Count == 0, uiExceptions.Count > 0 ? ("UI ThreadException: " + uiExceptions[0].Message) : "");
            }
            finally
            {
                L.SetLanguage(origLang);
                Directory.SetCurrentDirectory(prevDir);
            }
        }

        private static void TestLivePingRobloxCdn()
        {
            int? avg;
            int? jitter;
            double loss;
            bool ok = NetworkTools.MeasureHostPingStats("tr.rbxcdn.com", 2, 800, out avg, out jitter, out loss);
            Assert(ok && avg.HasValue && avg.Value >= 0 && loss < 100.0,
                string.Format("tr.rbxcdn.com ping failed: ok={0} avg={1} loss={2}", ok, avg, loss));
            Console.WriteLine(string.Format("       -> tr.rbxcdn.com: {0} ms (jitter={1} ms, loss={2:0.0}%)", avg, jitter, loss));
        }

        private static void TestLivePingCloudflare()
        {
            int? avg;
            int? jitter;
            double loss;
            bool ok = NetworkTools.MeasureHostPingStats("1.1.1.1", 2, 800, out avg, out jitter, out loss);
            Assert(ok && avg.HasValue && avg.Value >= 0 && loss < 100.0,
                string.Format("1.1.1.1 ping failed: ok={0} avg={1} loss={2}", ok, avg, loss));
            Console.WriteLine(string.Format("       -> 1.1.1.1: {0} ms (jitter={1} ms, loss={2:0.0}%)", avg, jitter, loss));
        }

        private static void TestLiveQuickHttps()
        {
            bool ok = NetworkTools.QuickCheckHttpsConnectivity(2500);
            Console.WriteLine("       -> QuickCheckHttpsConnectivity: " + ok);
        }
    }
}
