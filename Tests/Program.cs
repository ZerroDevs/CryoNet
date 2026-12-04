using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using CryoNet.Models;
using CryoNet.Services;

namespace CryoNet.Tests
{
    public static class Program
    {
        private static int _checks;
        private static int _failures;

        [STAThread]
        public static int Main()
        {
            Test("NetworkMonitorService filters NDIS shims and sorts top bandwidth usage first", () =>
            {
                AssertTrue(NetworkMonitorService.IsVirtualOrFilterAdapter("Ethernet 2", "Ethernet 2-cFosSpeed for faster Internet", NetworkInterfaceType.Ethernet));
                AssertTrue(NetworkMonitorService.IsVirtualOrFilterAdapter("Ethernet 2", "QoS Packet Scheduler-0000", NetworkInterfaceType.Ethernet));
                AssertTrue(!NetworkMonitorService.IsVirtualOrFilterAdapter("Ethernet 2", "Realtek PCIe GbE Family Controller", NetworkInterfaceType.Ethernet));

                var sorted = NetworkMonitorService.SortAppsByUsage(new[]
                {
                    new AppNetworkEntry { AppName = "IdleApp", DownloadBytesPerSec = 0, TcpConnections = 2 },
                    new AppNetworkEntry { AppName = "TopGame", DownloadBytesPerSec = 2_500_000, UploadBytesPerSec = 200_000 },
                    new AppNetworkEntry { AppName = "Browser", DownloadBytesPerSec = 500_000 }
                });
                AssertTrue(sorted[0].AppName == "TopGame");
                AssertTrue(sorted[1].AppName == "Browser");
                AssertTrue(sorted[2].AppName == "IdleApp");
            });

            Test("FirewallAndQosService maps DSCP priorities, throttle bits/s, and stable rule IDs", () =>
            {
                AssertTrue(FirewallAndQosService.MapPriorityToDscp(NetPriorityLevel.High) == 46);
                AssertTrue(FirewallAndQosService.MapPriorityToDscp(NetPriorityLevel.Normal) == 0);
                AssertTrue(FirewallAndQosService.MapPriorityToDscp(NetPriorityLevel.Low) == 8);
                AssertTrue(FirewallAndQosService.MapThrottleKbpsToBitsPerSec(500) == 4_000_000L);
                AssertTrue(FirewallAndQosService.BuildRuleId(@"C:\Games\App.exe") == FirewallAndQosService.BuildRuleId(@"c:\games\app.exe"));
            });

            Test("DnsService expands providers and computes stability & latency accurately", () =>
            {
                AssertTrue(DnsService.Presets.Count >= 8);
                var bench = DnsService.ComputeBenchmarkResult("cloudflare", new[] { 12, 13, 12, 14, 12 }, 5);
                AssertTrue(bench.Reachable && bench.AvgMs == 13 && bench.JitterMs <= 2 && bench.StabilityPercent >= 95);

                var script = DnsService.BuildApplyScript("Wi-Fi", DnsService.Presets[1], enableDoh: true);
                AssertTrue(script.Contains("1.1.1.1 primary"));
                AssertTrue(script.Contains("cloudflare-dns.com"));
            });

            Test("HotspotService builds Wi-Fi QR payload, parses ARP clients, and resolves OUI vendors", () =>
            {
                string qr = HotspotService.BuildWifiQrPayload("CryoNet-Hotspot", "Pass;1234");
                AssertTrue(qr == @"WIFI:T:WPA;S:CryoNet-Hotspot;P:Pass\;1234;;");
                AssertTrue(HotspotService.LookupVendor("a4-5e-60-12-7b-c3").Contains("Sony"));

                string arp = """
                Interface: 192.168.137.1 --- 0x10
                  192.168.137.24        a4-5e-60-12-7b-c3     dynamic
                  192.168.137.255       ff-ff-ff-ff-ff-ff     static
                """;
                var clients = HotspotService.ParseHotspotArpClients(arp, new Dictionary<string, HotspotClientRule>());
                AssertTrue(clients.Count == 1 && clients[0].IpAddress == "192.168.137.24");
            });

            Test("ThemeService borders and TrayIconService compact rate formatting work cleanly", () =>
            {
                AssertTrue(ThemeService.BorderPresets.ContainsKey("Copper"));
                AssertTrue(TrayIconService.FormatCompactRate(512) == "0K");
                AssertTrue(TrayIconService.FormatCompactRate(150 * 1024) == "150K");
                AssertTrue(TrayIconService.FormatCompactRate(3.2 * 1024 * 1024) == "3.2M");
            });

            Test("PingAndWifiService computes jitter and parses netsh wlan output", () =>
            {
                AssertTrue(PingAndWifiService.ComputeJitter(new[] { 10, 14, 12, 16 }) == 3);
                string sample = """
                    Name                   : Wi-Fi
                    State                  : connected
                    SSID                   : MyFiber5G
                    Radio type             : 802.11ax
                    Receive rate (Mbps)    : 1201
                    Transmit rate (Mbps)   : 1201
                    Signal                 : 88%
                    Channel                : 36
                """;
                var wifi = PingAndWifiService.ParseWlanOutput(sample);
                AssertTrue(wifi.IsConnected && wifi.Ssid == "MyFiber5G" && wifi.SignalPercent == 88);
            });

            Test("Zone classification, port descriptions, and unit formatting work accurately", () =>
            {
                // 192.168.1.1 in network byte order (little endian uint) = 0x0101A8C0
                uint lan = BitConverter.ToUInt32(new byte[] { 192, 168, 1, 1 });
                uint pub = BitConverter.ToUInt32(new byte[] { 1, 1, 1, 1 });
                AssertTrue(NetworkMonitorService.ClassifyZone(lan) == NetZone.LocalNetwork);
                AssertTrue(NetworkMonitorService.ClassifyZone(pub) == NetZone.Internet);
                AssertTrue(NetworkMonitorService.DescribePort(443) == "HTTPS / TLS");
                AssertTrue(NetworkMonitorService.FormatSpeed(2048, RateUnitMode.Kilobytes) == "2.0 KB/s");
            });

            Test("RuleSchedulerService evaluates normal and cross-midnight schedules", () =>
            {
                var sched = new RuleScheduleEntry
                {
                    TargetExePath = @"C:\Apps\Game.exe",
                    TargetAppName = "Game",
                    StartTime = "22:00",
                    StopTime = "06:00",
                    DaysCsv = "Daily",
                    ActiveAction = NetRuleAction.Block
                };
                AssertTrue(RuleSchedulerService.IsWithinWindow(sched, new DateTime(2026, 12, 4, 23, 30, 0)));
                AssertTrue(RuleSchedulerService.IsWithinWindow(sched, new DateTime(2026, 12, 5, 2, 15, 0)));
                AssertTrue(!RuleSchedulerService.IsWithinWindow(sched, new DateTime(2026, 12, 5, 14, 0, 0)));

                var settings = new NetSettings();
                settings.Schedules.Add(sched);
                var changes = RuleSchedulerService.EvaluateSchedules(settings, new DateTime(2026, 12, 4, 23, 30, 0));
                AssertTrue(changes.Count == 1 && changes[0].Action == NetRuleAction.Block);
            });

            Test("TrafficHistoryAndStatsService records logs, history, stats, and triggers quotas", () =>
            {
                string tmpStats = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"cryonet_test_stats_{Guid.NewGuid():N}.json");
                try
                {
                    var svc = new TrafficHistoryAndStatsService(tmpStats);
                    var apps = new[]
                    {
                        new AppNetworkEntry
                        {
                            ProcessId = 4242,
                            AppName = "TestApp",
                            ExePath = @"C:\Apps\TestApp.exe",
                            DownloadBytesPerSec = 2_000_000,
                            UploadBytesPerSec = 500_000,
                            Connections = new[]
                            {
                                new ConnectionDetailItem
                                {
                                    ConnectionKey = "k1",
                                    AppName = "TestApp",
                                    ExePath = @"C:\Apps\TestApp.exe",
                                    Protocol = "TCP",
                                    LocalAddr = "192.168.1.5",
                                    LocalPort = 51000,
                                    RemoteAddr = "151.101.2.132",
                                    RemotePort = 443,
                                    PortDescription = "HTTPS / TLS",
                                    Zone = NetZone.Internet,
                                    IsOutbound = true,
                                    RawTcpState = 5,
                                    DownloadBytesPerSec = 2_000_000,
                                    UploadBytesPerSec = 500_000
                                }
                            }
                        }
                    };
                    var now = DateTime.UtcNow;
                    svc.IngestSample(apps, now, 1.0);
                    var report = svc.GetStatsReport(StatsTimeRange.AllTime, StatsTrafficScope.All);
                    AssertTrue(report.TotalIn >= 2_000_000 && report.TotalOut >= 500_000);
                    AssertTrue(svc.GetHistorySnapshot(StatsTimeRange.AllTime).Count == 1);
                    AssertTrue(svc.GetLogsSnapshot().Count >= 1);

                    var settings = new NetSettings();
                    settings.Quotas.Add(new QuotaRule { TargetExePath = @"C:\Apps\TestApp.exe", TargetAppName = "TestApp", LimitMb = 1.0, ActionOnReach = QuotaAction.Block });
                    var hits = svc.EvaluateQuotas(settings, apps, now);
                    AssertTrue(hits.Count == 1 && hits[0].Triggered);
                }
                finally
                {
                    try { System.IO.File.Delete(tmpStats); } catch { }
                }
            });

            Test("PermissionsPinService, BlockerPromptService, and RemoteAdminService work cleanly", () =>
            {
                var settings = new NetSettings { GlobalBlockerEnabled = true, BlockerAskMode = true };
                settings.PermissionsPinHash = PermissionsPinService.HashPin("2468");
                AssertTrue(PermissionsPinService.VerifyPin(settings, "2468"));
                AssertTrue(!PermissionsPinService.VerifyPin(settings, "0000"));

                var blocker = new BlockerPromptService();
                var candidate = blocker.FindNextUnruledOutbound(settings, new[]
                {
                    new AppNetworkEntry
                    {
                        AppName = "NewApp",
                        ExePath = @"C:\Apps\NewApp.exe",
                        Connections = new[]
                        {
                            new ConnectionDetailItem { ConnectionKey = "c1", ExePath = @"C:\Apps\NewApp.exe", AppName = "NewApp", Protocol = "TCP", RawTcpState = 5, IsOutbound = true, Zone = NetZone.Internet, RemoteAddr = "8.8.8.8", RemotePort = 443 }
                        }
                    }
                }, DateTime.UtcNow);
                AssertTrue(candidate != null && candidate.RemotePort == 443);

                using var remote = new RemoteAdminService();
                remote.ConfigureCallbacks(() => new { ok = true, ping = 12 }, () => Array.Empty<object>(), () => settings, _ => { });
                if (remote.Start(19845, "tok123"))
                {
                    string json = RemoteAdminService.FetchRemoteJsonAsync("http://127.0.0.1:19845", "/api/status", "tok123").GetAwaiter().GetResult();
                    AssertTrue(json.Contains("\"ping\": 12") || json.Contains("12"));
                    string html = RemoteAdminService.BuildPhoneSkinHtml("tok123");
                    AssertTrue(html.Contains("CryoNet Live Mobile Skin"));
                }
            });

            Test("cFosSpeed 5-tier DSCP, port ranges, Wi-Fi spectrum scoring, Game Analyzer, IP blocklists, and NetTalk work", () =>
            {
                AssertTrue(FirewallAndQosService.MapPriorityToDscp(NetPriorityLevel.Highest) == 48);
                AssertTrue(FirewallAndQosService.MapPriorityToDscp(NetPriorityLevel.Lowest) == 2);
                var ranges = FirewallAndQosService.ParsePortExpression("80,443,1000:1010");
                AssertTrue(ranges.Count == 3 && ranges[2].Start == 1000 && ranges[2].End == 1010);

                string wlanBss = """
                    SSID 1 : CrowdedNet
                        BSSID 1                 : aa:bb:cc:dd:ee:01
                             Signal             : 90%
                             Channel            : 6
                        BSSID 2                 : aa:bb:cc:dd:ee:02
                             Signal             : 85%
                             Channel            : 6
                    """;
                var parsedBss = PingAndWifiService.ParseWlanBssOutput(wlanBss);
                var chanScores = PingAndWifiService.ScoreWifiChannels(parsedBss, "2.4 GHz", 6);
                var best = System.Linq.Enumerable.First(chanScores, c => c.IsRecommended);
                AssertTrue(parsedBss.Count == 2 && (best.Channel == 1 || best.Channel == 11));

                var ga = new GameAnalyzerService();
                var diag = ga.BuildReport(new[]
                {
                    new GameAnalyzerSample { PingMs = 20, CpuPercent = 55, MaxCorePercent = 96, InternetDownBps = 5000 }
                });
                AssertTrue(diag.Diagnosis.Contains("Single-Core"));

                var ipList = IpBlocklistService.ParseLines(new[]
                {
                    "BadPeer:10.0.0.1-10.0.0.10",
                    "10.0.0.5 - 10.0.0.20 , duplicate"
                });
                AssertTrue(ipList.Count == 1 && IpBlocklistService.FormatRange(ipList[0]) == "10.0.0.1-10.0.0.20");

                byte[] pkt = NetTalkService.BuildPacketBytes("GamingRig", 1_500_000, 200_000, 18, favorPing: true);
                var peer = NetTalkService.ParsePacket(pkt, "192.168.1.50");
                AssertTrue(peer != null && peer.MachineName == "GamingRig" && peer.FavorPing && peer.PingMs == 18);

                var tcpInfo = TcpTuningAndAdapterService.ParseTcpGlobalOutput("Receive Window Auto-Tuning Level : normal\nAdd-On Congestion Control Provider : ctcp");
                AssertTrue(tcpInfo.AutoTuning == "normal" && tcpInfo.Congestion == "ctcp");
            });

            Test("MemoryTrimService pause, UpdateCompletionService v->v lifecycle, and UpdaterService SemVer/SHA256 checks work", () =>
            {
                MemoryTrimService.ResetForTest();
                int runs = 0;
                MemoryTrimService.TrimExecutorForTest = () => runs++;
                MemoryTrimService.TrimNow();
                AssertTrue(runs == 1);
                MemoryTrimService.ResetForTest();

                string stateFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"cryonet_comp_{Guid.NewGuid():N}.json");
                try
                {
                    string? id = UpdateCompletionService.RecordPending("0.0.1", "0.0.2", stateFile);
                    AssertTrue(!string.IsNullOrEmpty(id));
                    AssertTrue(UpdateCompletionService.MarkApplied(id!, stateFile));
                    var info = UpdateCompletionService.ReadPending("0.0.2", stateFile);
                    AssertTrue(info != null && info.FromVersion == "0.0.1" && info.ToVersion == "0.0.2");
                }
                finally
                {
                    try { System.IO.File.Delete(stateFile); } catch { }
                }

                AssertTrue(UpdaterService.IsNewer("0.0.2", "0.0.1"));
                AssertTrue(!UpdaterService.IsNewer("0.0.1", "0.0.1"));
                string fakeHash = new string('a', 64);
                AssertTrue(UpdaterService.ParseExpectedSha256($"{fakeHash}  CryoNet-Setup-0.0.2.exe", "CryoNet-Setup-0.0.2.exe") == fakeHash);
            });

            Test("LineCalibrationService grades bufferbloat, MultiHop diagnoses path, TA slots classify apps, spd console responds", () =>
            {
                AssertTrue(LineCalibrationService.GradeBufferbloat(3) == "A+");
                AssertTrue(LineCalibrationService.GradeBufferbloat(42) == "C");
                AssertTrue(LineCalibrationService.GradeBufferbloat(180) == "F");

                var capSettings = new NetSettings { FavorPingMode = true, CalibratedDownloadKbps = 50000, FavorPingCapPercent = 80 };
                AssertTrue(LineCalibrationService.ComputeFavorPingCapKbps(capSettings) == 40000);

                AssertTrue(PingAndWifiService.ClassifyHopLatency(32, 12, 45).Contains("Hop 1"));
                AssertTrue(PingAndWifiService.ClassifyHopLatency(4, 65, 80).Contains("Hop 2"));

                var slots = TrafficAnalysisSlotService.ComputeSnapshot(new[]
                {
                    new AppNetworkEntry { AppName = "steam", DownloadBytesPerSec = 100_000 },
                    new AppNetworkEntry { AppName = "Discord", UploadBytesPerSec = 50_000 },
                    new AppNetworkEntry { AppName = "brave", DownloadBytesPerSec = 250_000 }
                });
                AssertTrue(slots.GamingBps == 100_000 && slots.VoipBps == 50_000 && slots.BrowserBps == 250_000);

                string helpOut = SpdConsoleService.ExecuteAsync("help", capSettings, Array.Empty<AppNetworkEntry>(), new NetworkSnapshot()).GetAwaiter().GetResult();
                AssertTrue(helpOut.Contains("pingstat") && helpOut.Contains("icsrepair"));
            });

            Test("ShapingProfileService, 8 L7 slots, Ping variance/outage stats, Adapter overview, and expanded spd commands work", () =>
            {
                var settings = new NetSettings();
                string title = ShapingProfileService.ApplyProfileSettings(settings, ShapingProfile.Gaming);
                AssertTrue(title.Contains("Gaming") && settings.FavorPingMode && settings.ForegroundBoostEnabled && settings.PortPriorityRules.Count >= 3);

                var slots = TrafficAnalysisSlotService.ComputeSnapshot(new[]
                {
                    new AppNetworkEntry { AppName = "OneDrive", DownloadBytesPerSec = 120_000 },
                    new AppNetworkEntry { AppName = "mstsc", UploadBytesPerSec = 40_000 },
                    new AppNetworkEntry { AppName = "valorant", DownloadBytesPerSec = 80_000 }
                });
                AssertTrue(slots.CloudUpdatesBps == 120_000 && slots.MailRemoteBps == 40_000 && slots.TopGamingApp == "valorant");

                AssertTrue(PingAndWifiService.ComputeVariance(new[] { 10, 10, 10 }) == 0);
                AssertTrue(PingAndWifiService.ComputeVariance(new[] { 10, 30, 50 }) >= 15);
                var pw = new PingAndWifiService();
                bool cleared = false;
                string clearOut = SpdConsoleService.ExecuteAsync(
                    "pingstat -clear",
                    settings,
                    Array.Empty<AppNetworkEntry>(),
                    new NetworkSnapshot(),
                    resetPingStatsAction: () => cleared = true).GetAwaiter().GetResult();
                AssertTrue(cleared && clearOut.Contains("cleared"));

                string slotsOut = SpdConsoleService.ExecuteAsync(
                    "slots",
                    settings,
                    new[] { new AppNetworkEntry { AppName = "valorant", DownloadBytesPerSec = 80_000 } },
                    new NetworkSnapshot()).GetAwaiter().GetResult();
                AssertTrue(slotsOut.Contains("Gaming") && slotsOut.Contains("valorant"));

                settings.Quotas.Add(new QuotaRule { TargetAppName = "Steam", LimitMb = 2048, UsedBytes = 512L * 1024 * 1024 });
                string budgetOut = SpdConsoleService.ExecuteAsync("budget", settings, Array.Empty<AppNetworkEntry>(), new NetworkSnapshot()).GetAwaiter().GetResult();
                AssertTrue(budgetOut.Contains("Steam") && budgetOut.Contains("2048"));

                var ov = TcpTuningAndAdapterService.GetAdapterOverview("");
                AssertTrue(ov != null);
            });

            Test("StartupAndAlertService, DNS leak parser, LAN ARP scanner, Auto-Gaming classifier, and Game Ping Matrix work", () =>
            {
                string cmdMin = StartupAndAlertService.BuildStartupCommand(@"C:\Apps\CryoNet.exe", minimized: true);
                string cmdNorm = StartupAndAlertService.BuildStartupCommand(@"C:\Apps\CryoNet.exe", minimized: false);
                AssertTrue(cmdMin == "\"C:\\Apps\\CryoNet.exe\" --minimized");
                AssertTrue(cmdNorm == "\"C:\\Apps\\CryoNet.exe\"");

                StartupAndAlertService.ResetAlertCooldownsForTest();
                var t0 = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
                AssertTrue(StartupAndAlertService.CanEmitAlert("q80_test", TimeSpan.FromMinutes(30), t0));
                AssertTrue(!StartupAndAlertService.CanEmitAlert("q80_test", TimeSpan.FromMinutes(30), t0.AddMinutes(10)));
                AssertTrue(StartupAndAlertService.CanEmitAlert("q80_test", TimeSpan.FromMinutes(30), t0.AddMinutes(31)));

                string fakeWhoami = "Server:  one.one.one.one\nAddress:  1.1.1.1\n\nName:    whoami.akamai.net\nAddress:  172.68.10.5\n";
                var dnsRes = DnsService.ParseNslookupWhoami(fakeWhoami, "1.1.1.1");
                AssertTrue(dnsRes.ObservedResolverIp == "172.68.10.5" && dnsRes.ResolverOrgHint == "Cloudflare" && !dnsRes.IsLeakingToIsp);

                string fakeLeak = "Server:  router.local\nAddress:  192.168.1.1\n\nName:    whoami.akamai.net\nAddress:  41.44.12.88\n";
                var leakRes = DnsService.ParseNslookupWhoami(fakeLeak, "192.168.1.1");
                AssertTrue(leakRes.ObservedResolverIp == "41.44.12.88" && leakRes.IsLeakingToIsp);

                string arpSample =
                    "  192.168.1.1           bc-22-28-11-22-33     dynamic\n" +
                    "  192.168.1.45          a4-83-e7-01-02-03     dynamic\n" +
                    "  192.168.1.255         ff-ff-ff-ff-ff-ff     static\n";
                var lan = HotspotService.ParseLanArpDevices(arpSample, "192.168.1.", "192.168.1.1", new Dictionary<string, int> { ["192.168.1.1"] = 1 });
                AssertTrue(lan.Count == 2 && lan[0].IsGateway && lan[0].LatencyMs == 1);

                var apps = new[]
                {
                    new AppNetworkEntry { ProcessId = 101, AppName = "valorant" },
                    new AppNetworkEntry { ProcessId = 102, AppName = "steam" },
                    new AppNetworkEntry { ProcessId = 103, AppName = "brave" }
                };
                AssertTrue(TrafficAnalysisSlotService.IsLikelyGameProcess(101, apps));
                AssertTrue(!TrafficAnalysisSlotService.IsLikelyGameProcess(102, apps));
                AssertTrue(!TrafficAnalysisSlotService.IsLikelyGameProcess(103, apps));

                AssertTrue(PingAndWifiService.GameServerTargets.Count >= 6);
            });

            Test("Adaptive MemoryTrim, RDAP parser, Diagnostics ZIP, SSID profile matcher, and Hourly CSV work", () =>
            {
                AssertTrue(MemoryTrimService.ShouldTrimAdaptiveWorkingSet(25L * 1024 * 1024, isMinimizedToTray: true, isInteractive: false));
                AssertTrue(!MemoryTrimService.ShouldTrimAdaptiveWorkingSet(25L * 1024 * 1024, isMinimizedToTray: false, isInteractive: false));
                AssertTrue(!MemoryTrimService.ShouldTrimAdaptiveWorkingSet(50L * 1024 * 1024, isMinimizedToTray: true, isInteractive: true));

                string rdapSample = "{\"name\":\"CLOUDFLARENET\",\"country\":\"US\",\"cidr0_cidrs\":[{\"v4prefix\":\"1.1.1.0\",\"length\":24}],\"entities\":[{\"vcardArray\":[\"vcard\",[[\"fn\",{},\"text\",\"Cloudflare, Inc.\"]]]}]}";
                var rdap = SecurityAndDiagnosticsService.ParseRdapJson(rdapSample, "1.1.1.1");
                AssertTrue(rdap.Country == "US" && rdap.Organization.Contains("Cloudflare") && rdap.Cidr == "1.1.1.0/24");

                var profs = new[]
                {
                    new NetworkLocationProfile { Id = "p1", Name = "Disabled", MatchKey = "CafeWiFi", Enabled = false, ShapingProfile = ShapingProfile.Balanced },
                    new NetworkLocationProfile { Id = "p2", Name = "Cafe", MatchKey = "CafeWiFi", Enabled = true, ShapingProfile = ShapingProfile.Streaming, EnableAskMode = true }
                };
                var match = NetworkProfileMatcherService.FindMatchingProfile(profs, "CafeWiFi", "192.168.10.1", "");
                AssertTrue(match != null && match.Id == "p2" && match.EnableAskMode);

                string tmpDir = Path.Combine(Path.GetTempPath(), "CryoNet_Tests_" + Guid.NewGuid().ToString("N")[..6]);
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var settings = new NetSettings { PermissionsPinHash = "secret_hash", RemoteAdminToken = "secret_tok" };
                    string zipPath = Path.Combine(tmpDir, "diag.zip");
                    SecurityAndDiagnosticsService.CreateDiagnosticsBundle(zipPath, settings);
                    AssertTrue(File.Exists(zipPath));
                    using (var z = System.IO.Compression.ZipFile.OpenRead(zipPath))
                    {
                        var redactedEntry = z.GetEntry("settings-redacted.json");
                        AssertTrue(redactedEntry != null && z.GetEntry("summary.txt") != null && z.GetEntry("adapter-overview.txt") != null);
                        using var sr = new StreamReader(redactedEntry!.Open());
                        string json = sr.ReadToEnd();
                        AssertTrue(!json.Contains("secret_tok") && !json.Contains("secret_hash"));
                    }

                    var statsSvc = new TrafficHistoryAndStatsService();
                    string csvPath = Path.Combine(tmpDir, "hourly.csv");
                    statsSvc.ExportHourlyCsvReport(csvPath, days: 7);
                    string csv = File.ReadAllText(csvPath);
                    AssertTrue(csv.Contains("Section,Key,InboundBytes") && csv.Contains("Summary,All Traffic"));
                }
                finally
                {
                    try { Directory.Delete(tmpDir, true); } catch { }
                }
            });

            Test("Waves 1-3: DisplayDNS, Visual Trace, Hash Guard, KillSwitch/VPN/Audit, Hosts Blocker, WoL & WinDivert work", () =>
            {
                string dnsRaw =
                    "    discord.com\n" +
                    "    ----------------------------------------\n" +
                    "    Record Name . . . . . : discord.com\n" +
                    "    Record Type . . . . . : 1\n" +
                    "    Time To Live  . . . . : 120\n" +
                    "    A (Host) Record . . . : 162.159.135.232\n";
                var dnsEntries = NetworkMonitorService.ParseDisplayDnsOutput(dnsRaw);
                AssertTrue(dnsEntries.Count == 1 && dnsEntries[0].Domain == "discord.com" && dnsEntries[0].IpAddress == "162.159.135.232");

                string tracertRaw =
                    "  1     2 ms     1 ms     1 ms  192.168.1.1\n" +
                    "  2    14 ms    15 ms    14 ms  10.24.0.1\n" +
                    "  3     *        *        *     Request timed out.\n";
                var hops = PingAndWifiService.ParseTracertHops(tracertRaw);
                AssertTrue(hops.Count == 3 && hops[0].IpAddress == "192.168.1.1" && !hops[2].Responded);

                AssertTrue(KillSwitchAndAuditService.BuildKillSwitchCommand(true).Contains("CryoNet_KillSwitch_Out"));
                AssertTrue(KillSwitchAndAuditService.EvaluateVpnDropTransition(true, true, false) == true);
                AssertTrue(KillSwitchAndAuditService.EvaluateVpnDropTransition(true, false, true) == false);

                var auditSettings = new NetSettings();
                auditSettings.AppRules[@"C:\app.exe"] = new AppNetworkRule { ExePath = @"C:\app.exe" };
                string auditRaw = "CryoNet_Block_Out_000000000000|Outbound|Block|C:\\gone.exe\nOtherRule|Outbound|Block|C:\\app.exe\n";
                var auditIssues = KillSwitchAndAuditService.ParseFirewallAuditOutput(auditRaw, auditSettings);
                AssertTrue(auditIssues.Count == 2 && auditIssues[0].IssueType.StartsWith("Orphaned") && auditIssues[1].IssueType.Contains("Overlapping"));

                byte[] wol = HotspotService.BuildWakeOnLanPacket("AA:BB:CC:11:22:33");
                AssertTrue(wol.Length == 102 && wol[0] == 0xFF && wol[5] == 0xFF && wol[6] == 0xAA && wol[11] == 0x33 && wol[96] == 0xAA);

                var hostsSettings = new NetSettings { HostsBlockerEnabled = true, HostsBlockAds = false, HostsBlockTelemetry = true };
                hostsSettings.CustomBlockedDomains.Add("track.example.com");
                string hostsOut = HostsBlockerService.BuildManagedHostsContent("127.0.0.1 localhost\n", hostsSettings);
                AssertTrue(hostsOut.Contains("127.0.0.1 localhost") && hostsOut.Contains("0.0.0.0 track.example.com") && hostsOut.Contains(HostsBlockerService.BeginMarker));
                hostsSettings.HostsBlockerEnabled = false;
                string hostsCleared = HostsBlockerService.BuildManagedHostsContent(hostsOut, hostsSettings);
                AssertTrue(hostsCleared.Contains("127.0.0.1 localhost") && !hostsCleared.Contains(HostsBlockerService.BeginMarker));

                byte[] pkt = new byte[28];
                pkt[0] = 0x45; // IPv4, IHL=5 (20 bytes)
                pkt[9] = 6;    // TCP
                pkt[22] = 0x01; pkt[23] = 0xBB; // dst port 443
                AssertTrue(WinDivertShaperService.ExtractDestPort(pkt, pkt.Length) == 443);

                string tmpExe = Path.Combine(Path.GetTempPath(), $"cryonet_hash_{Guid.NewGuid():N}.bin");
                File.WriteAllText(tmpExe, "v1");
                try
                {
                    string h1 = SecurityAndDiagnosticsService.ComputeFileSha256(tmpExe);
                    var rule = new AppNetworkRule { ExePath = tmpExe, Sha256Hash = h1, EnforceHashGuard = true };
                    AssertTrue(!SecurityAndDiagnosticsService.EvaluateHashGuard(rule).Tampered);
                    File.WriteAllText(tmpExe, "v2-tampered");
                    AssertTrue(SecurityAndDiagnosticsService.EvaluateHashGuard(rule).Tampered);
                }
                finally { try { File.Delete(tmpExe); } catch { } }
            });

            Test("Waves 4-5: GameScorecard, ISP Cap/Protocols/Timeline, and Phone Skin v2 work", () =>
            {
                string tmpDir = Path.Combine(Path.GetTempPath(), "CryoNet_W45_" + Guid.NewGuid().ToString("N")[..6]);
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var sc = new GameSessionScorecardService(Path.Combine(tmpDir, "sc.json"));
                    sc.BeginOrTickSession("valorant", @"C:\valorant.exe", 35, true, "OneDrive");
                    sc.BeginOrTickSession("valorant", @"C:\valorant.exe", 45, true, "OneDrive");
                    sc.BeginOrTickSession("valorant", @"C:\valorant.exe", 0, false, "");
                    var saved = sc.CompleteSessionIfValid(DateTime.UtcNow.AddMinutes(5), minSeconds: 1);
                    AssertTrue(saved != null && saved.GameName == "valorant" && saved.MinPingMs == 35 && saved.P95PingMs == 45 && saved.OutageCount == 1);

                    var statsSvc = new TrafficHistoryAndStatsService(Path.Combine(tmpDir, "stats.json"));
                    statsSvc.StartTimelineRecording();
                    AssertTrue(statsSvc.IsRecordingTimeline);
                    statsSvc.IngestSample(new[]
                    {
                        new AppNetworkEntry
                        {
                            AppName = "brave", ExePath = @"C:\brave.exe", ProcessId = 401,
                            DownloadBytesPerSec = 2000, UploadBytesPerSec = 1000,
                            Connections = new List<ConnectionDetailItem>
                            {
                                new() { Protocol = "TCP", LocalAddr = "192.168.1.5", LocalPort = 50001, RemoteAddr = "1.1.1.1", RemotePort = 443, Zone = NetZone.Internet, IsOutbound = true, DownloadBytesPerSec = 2000, UploadBytesPerSec = 1000 }
                            }
                        }
                    }, intervalSeconds: 1.0, nowUtc: DateTime.UtcNow);
                    var timeline = statsSvc.StopTimelineRecording();
                    AssertTrue(timeline.Count == 1 && timeline[0].BytesTotal == 3000);
                    string tlCsv = Path.Combine(tmpDir, "tl.csv");
                    statsSvc.ExportTimeline(tlCsv);
                    AssertTrue(File.ReadAllText(tlCsv).Contains("1.1.1.1:443"));

                    var protos = statsSvc.GetProtocolBreakdown();
                    AssertTrue(protos.Any(p => p.ProtocolGroup == "HTTPS (443)" && p.TotalBytes >= 3000));
                    long capUsed = statsSvc.ComputeBillingCycleUsageBytes(1, DateTime.Now);
                    AssertTrue(capUsed >= 3000);

                    string html = RemoteAdminService.BuildPhoneSkinHtml("tok");
                    AssertTrue(html.Contains("/api/hotspot/toggle") && html.Contains("/api/killswitch/toggle") && html.Contains("id=\"spk\""));
                }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }
            });

            Test("Wave 6: SmartLagShield, Win11 DoH parser, RiskyPorts, FirstSeenGuard, and ProfileRecovery work", () =>
            {
                var s = new NetSettings { SmartLagShieldEnabled = true, SmartLagShieldCapKbps = 180, FirstSeenGuardEnabled = true };
                var shield = new SmartLagShieldService();
                shield.UpdatePingSample(20, true);
                shield.UpdatePingSample(22, true);
                var t0 = DateTime.UtcNow;
                var apps = new List<AppNetworkEntry>
                {
                    new() { AppName = "steam", ExePath = @"C:\Steam\steam.exe", ProcessId = 500, DownloadBytesPerSec = 1_500_000 },
                    new() { AppName = "game", ExePath = @"C:\Games\game.exe", ProcessId = 700, DownloadBytesPerSec = 50_000 }
                };
                var evalSpike = shield.EvaluateHogs(s, apps, foregroundPid: 700, pingMs: 95, jitterMs: 28, isGameActive: false, t0);
                AssertTrue(evalSpike.ShieldActive && evalSpike.HogsToThrottle.Count == 1 && evalSpike.HogsToThrottle[0].AppName == "steam");

                var evalCalm = shield.EvaluateHogs(s, apps, foregroundPid: 700, pingMs: 21, jitterMs: 2, isGameActive: false, t0.AddSeconds(20));
                AssertTrue(!evalCalm.ShieldActive && evalCalm.ExesToRestore.Contains(@"C:\Steam\steam.exe"));

                const string dohOut = "Encryption settings for 1.1.1.1\n-----------------------------------\nDNS-over-HTTPS template     : https://cloudflare-dns.com/dns-query\n";
                AssertTrue(DnsService.ParseDohEncryptionOutput(dohOut, "1.1.1.1"));
                AssertTrue(!DnsService.ParseDohEncryptionOutput(dohOut, "9.9.9.9"));

                AssertTrue(NetworkMonitorService.IsRiskyWanPort(3389, NetZone.Internet));
                AssertTrue(!NetworkMonitorService.IsRiskyWanPort(3389, NetZone.LocalNetwork));
                AssertTrue(NetworkMonitorService.DescribePort(80).Contains("Plaintext"));

                var bp = new BlockerPromptService();
                var unseenApps = new List<AppNetworkEntry>
                {
                    new()
                    {
                        AppName = "unknown", ExePath = @"C:\Temp\unknown.exe", ProcessId = 900,
                        Connections = new List<ConnectionDetailItem>
                        {
                            new() { AppName = "unknown", ExePath = @"C:\Temp\unknown.exe", IsOutbound = true, Zone = NetZone.Internet, RemoteAddr = "93.184.216.34", RemotePort = 443 }
                        }
                    }
                };
                var firstSeen = bp.FindFirstSeenOutbound(s, unseenApps, t0);
                AssertTrue(firstSeen != null && firstSeen.ExePath == @"C:\Temp\unknown.exe");
                s.KnownSeenExes.Add(@"C:\Temp\unknown.exe");
                AssertTrue(bp.FindFirstSeenOutbound(s, unseenApps, t0.AddMinutes(10)) == null);

                string tmpDir = Path.Combine(Path.GetTempPath(), "CryoNet_W6_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    string bundlePath = Path.Combine(tmpDir, "backup.json");
                    ProfileRecoveryService.ExportProfileBundle(s, bundlePath);
                    var imp = ProfileRecoveryService.ImportProfileBundle(bundlePath);
                    AssertTrue(imp.Ok && imp.Settings != null && imp.Settings.SmartLagShieldCapKbps == 180);

                    string panicScript = ProfileRecoveryService.BuildPanicRecoveryScript(new[] { "Ethernet" });
                    AssertTrue(panicScript.Contains("CryoNet_KillSwitch_Out") && panicScript.Contains("source=dhcp"));

                    foreach (string th in new[] { "Dark", "CryoTray", "CryoUtils", "Midnight", "Nord", "WarmPaper", "Light", "System" })
                    {
                        ThemeService.Apply(th, "CryoBlue", "Copper");
                    }
                }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }
            });

            Test("Wave 7: SecurityRadar, UpnpAuditor parsers, FocusMode timer, and PingHistory work", () =>
            {
                var radar = new SecurityRadarService();
                var t0 = DateTime.UtcNow;
                AssertTrue(radar.RecordEvent("k1", TimeSpan.FromMinutes(5), RadarSeverity.Warning, "Risky Port", "app -> :80", "HTTP", @"C:\app.exe", "1.2.3.4:80", t0));
                AssertTrue(!radar.RecordEvent("k1", TimeSpan.FromMinutes(5), RadarSeverity.Warning, "Risky Port", "app -> :80", "HTTP", @"C:\app.exe", "1.2.3.4:80", t0.AddSeconds(10)));
                AssertTrue(radar.GetSnapshot().Count == 1);
                radar.Clear();
                AssertTrue(radar.GetSnapshot().Count == 0);

                const string ssdp = "HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nLOCATION: http://192.168.1.1:49152/gatedesc.xml\r\n";
                AssertTrue(UpnpAuditorService.ParseSsdpLocation(ssdp) == "http://192.168.1.1:49152/gatedesc.xml");

                const string soap = @"<s:Envelope xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/""><s:Body><u:GetGenericPortMappingEntryResponse xmlns:u=""urn:schemas-upnp-org:service:WANIPConnection:1""><NewExternalPort>25565</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>25565</NewInternalPort><NewInternalClient>192.168.1.50</NewInternalClient><NewPortMappingDescription>Minecraft</NewPortMappingDescription></u:GetGenericPortMappingEntryResponse></s:Body></s:Envelope>";
                var map = UpnpAuditorService.ParseUpnpMappingXml(soap);
                AssertTrue(map != null && map.ExternalPort == 25565 && map.InternalClient == "192.168.1.50" && map.Description == "Minecraft");

                var s = new NetSettings { ActiveShapingProfile = ShapingProfile.Balanced, SmartLagShieldEnabled = false };
                var focus = new FocusModeService();
                focus.Activate(s, 30, "cs2", @"C:\cs2.exe", t0);
                AssertTrue(focus.IsActive && s.SmartLagShieldEnabled && focus.GetRemainingLabel(t0.AddMinutes(10)).StartsWith("20:"));
                AssertTrue(!focus.CheckExpired(s, t0.AddMinutes(10)));
                AssertTrue(focus.CheckExpired(s, t0.AddMinutes(31)) && !focus.IsActive && !s.SmartLagShieldEnabled);

                var mon = new NetworkMonitorService();
                var snap = mon.Sample(null, 27, 3, 0, true);
                AssertTrue(snap.PingHistory.Count == 1 && snap.PingHistory[0] == 27);
            });

            Test("Wave 8: GatewayWatchdog, GeoAsn badges, 24x7 Heatmap, and SpeedTestHistory work", () =>
            {
                var wd = new GatewayWatchdogService();
                var t0 = DateTime.UtcNow;
                AssertTrue(wd.EvaluateDualProbe(2, true, 20, true, t0) == WatchdogState.Healthy);
                AssertTrue(wd.EvaluateDualProbe(55, true, 75, true, t0.AddSeconds(5)) == WatchdogState.LocalRouterLag);
                AssertTrue(wd.EvaluateDualProbe(2, true, 0, false, t0.AddSeconds(30)) == WatchdogState.IspUpstreamIssue);
                AssertTrue(wd.GetEventsSnapshot().Count == 2);

                AssertTrue(GeoAsnService.ResolveBadge("1.1.1.1", NetZone.Internet) == "US · Cloudflare");
                AssertTrue(GeoAsnService.ResolveBadge("192.168.1.1", NetZone.LocalNetwork) == "LAN");
                AssertTrue(GeoAsnService.ResolveBadge("5.9.10.20", NetZone.Internet) == "DE · Hetzner");

                string tmpDir = Path.Combine(Path.GetTempPath(), "CryoNet_W8_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var statsSvc = new TrafficHistoryAndStatsService(Path.Combine(tmpDir, "stats.json"));
                    statsSvc.IngestSample(new[]
                    {
                        new AppNetworkEntry
                        {
                            AppName = "steam", ExePath = @"C:\steam.exe", ProcessId = 10, DownloadBytesPerSec = 500_000,
                            Connections = new List<ConnectionDetailItem>
                            {
                                new() { Protocol = "TCP", LocalAddr = "192.168.1.5", LocalPort = 51000, RemoteAddr = "1.1.1.1", RemotePort = 443, Zone = NetZone.Internet, IsOutbound = true, DownloadBytesPerSec = 500_000 }
                            }
                        }
                    }, DateTime.UtcNow, 2.0);
                    statsSvc.RecordPingSample(DateTime.UtcNow, 28);
                    var hm = statsSvc.BuildWeeklyHeatmap(DateTime.Now);
                    AssertTrue(hm.Count == 7 * 24 && hm.Any(c => c.TotalBytes > 0 && c.AvgPingMs == 28 && c.Intensity > 0));

                    var stHist = new SpeedTestHistoryService(Path.Combine(tmpDir, "speedtests.json"));
                    stHist.AddRecord(new SpeedTestRecord { DownloadMbps = 120.5, UploadMbps = 35.2, IdlePingMs = 18, LoadedPingMs = 24, BufferbloatGrade = "A+" });
                    var reloaded = new SpeedTestHistoryService(Path.Combine(tmpDir, "speedtests.json"));
                    AssertTrue(reloaded.GetRecords().Count == 1 && reloaded.GetRecords()[0].BufferbloatGrade == "A+");
                }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }
            });

            Test("Wave 9: CommandPalette, AppAutomationBundles, Wi-Fi link history, and Webhook payload work", () =>
            {
                var p1 = CommandPaletteService.ParseCommand("cap steam 500");
                AssertTrue(p1.Kind == PaletteActionKind.CapApp && p1.Target == "steam" && p1.NumericArg == 500);
                var p2 = CommandPaletteService.ParseCommand("theme nord");
                AssertTrue(p2.Kind == PaletteActionKind.ThemeSwitch && p2.Target == "nord");
                AssertTrue(CommandPaletteService.FilterSuggestions("focus").Count >= 1);

                var s = new NetSettings();
                s.AutomationBundles.AddRange(AppAutomationBundleService.CreateSeedTemplates());
                var bundleSvc = new AppAutomationBundleService();
                var activeApps = new List<AppNetworkEntry>
                {
                    new() { AppName = "obs64", ExePath = @"C:\obs64.exe", ProcessId = 101 },
                    new() { AppName = "discord", ExePath = @"C:\discord.exe", ProcessId = 102 },
                    new() { AppName = "steam", ExePath = @"C:\steam.exe", ProcessId = 103 }
                };
                var evRun = bundleSvc.EvaluateActiveBundles(s, activeApps);
                AssertTrue(evRun.BoostApps.Count == 2 && evRun.CapApps.Count == 1 && evRun.CapApps[0].CapKbps == 250);
                var evExit = bundleSvc.EvaluateActiveBundles(s, new List<AppNetworkEntry> { activeApps[2] });
                AssertTrue(evExit.RestoreExes.Count == 3);

                var pw = new PingAndWifiService();
                pw.RecordWifiSample(new WifiStatusInfo { IsConnected = true, SignalPercent = 82, ReceiveRateMbps = "866 Mbps", TransmitRateMbps = "433 Mbps" });
                var wh = pw.GetWifiHistory();
                AssertTrue(wh.Count == 1 && wh[0].SignalPercent == 82 && wh[0].RxMbps > 800);

                string json = WebhookAlertService.BuildPayloadJson("ISP Outage", "WAN Timeout", "3 timeouts", DateTime.UtcNow);
                AssertTrue(json.Contains("ISP Outage") && json.Contains("WAN Timeout"));
            });

            Test("Wave 10: LagMicroDvr, LanGuard/DnsTail, Webhook formats, and CommandPalette app autocomplete work", () =>
            {
                string tmpDir = Path.Combine(Path.GetTempPath(), "CryoNet_W10_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    var dvr = new LagMicroDvrService(Path.Combine(tmpDir, "incidents.json"));
                    var t0 = DateTime.UtcNow;
                    var hogs = new List<AppNetworkEntry> { new() { AppName = "steam", DownloadBytesPerSec = 900_000 } };
                    AssertTrue(dvr.EvaluateAndRecord(true, 100, 2, true, 24, true, 85, hogs, t0) == null);
                    var snap = dvr.EvaluateAndRecord(true, 100, 3, true, 165, true, 82, hogs, t0.AddSeconds(2));
                    AssertTrue(snap != null && snap.WanPingMs == 165 && snap.TopHogsSummary.Contains("steam"));
                    var dvrReloaded = new LagMicroDvrService(Path.Combine(tmpDir, "incidents.json"));
                    AssertTrue(dvrReloaded.GetIncidents().Count == 1);

                    var unknown = LanGuardAndDnsTailService.FindUnknownMacs(
                        new[] { "AA-BB-CC-DD-EE-01" },
                        new List<LanDeviceEntry>
                        {
                            new() { IpAddress = "192.168.1.1", MacAddress = "aa:bb:cc:dd:ee:01" },
                            new() { IpAddress = "192.168.1.99", MacAddress = "11-22-33-44-55-66" }
                        });
                    AssertTrue(unknown.Count == 1 && unknown[0].IpAddress == "192.168.1.99");

                    const string dnsOut = "Record Name . . . . . : api.example.com\r\nRecord Type . . . . . : 1\r\nTime To Live . . . . : 120\r\nA (Host) Record . . . : 93.184.216.34\r\n";
                    var tail = LanGuardAndDnsTailService.ParseDisplayDnsTail(dnsOut);
                    AssertTrue(tail.Count == 1 && tail[0].Domain == "api.example.com" && tail[0].TargetIp == "93.184.216.34");

                    AssertTrue(WebhookAlertService.BuildPayloadJson("ISP Restored", "OK", "20ms", t0, "Slack").Contains("\"attachments\""));
                    AssertTrue(WebhookAlertService.BuildPayloadJson("LAN", "Alert", "MAC", t0, "Json").Contains("\"source\":\"CryoNet\""));

                    var sug = CommandPaletteService.FilterSuggestions("cap ch", new[] { "chrome", "steam" }, new[] { "focus 30" });
                    AssertTrue(sug.Any(x => x.CommandText == "cap chrome 250"));

                    var sDef = new NetSettings();
                    AssertTrue(sDef.TrayBadgeMode == TrayBadgeMode.SpeedDualRow && sDef.TrayLeftClickAction == TrayLeftClickAction.QuickFlyout);
                    foreach (var tm in new[] { TrayBadgeMode.SpeedDualRow, TrayBadgeMode.SpeedDualRowDark, TrayBadgeMode.ActivityBars, TrayBadgeMode.MiniSparkline, TrayBadgeMode.LivePingMs })
                    {
                        IntPtr hIcon = TrayIconService.RenderBadgeForMode(tm, 250_000, 45_000, 24, new[] { 1000.0, 250000.0 }, new[] { 500.0, 45000.0 });
                        AssertTrue(hIcon != IntPtr.Zero);
                    }
                }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }
            });

            Test("Wave 11: RuleSnooze, BurstGuard, IspSupportReport HTML, Telemetry DNS check, and Palette verbs work", () =>
            {
                var s = new NetSettings { GlobalBlockerEnabled = true, GlobalLimiterEnabled = true, BurstGuardEnabled = true, BurstGuardThresholdMbps = 4.0 };
                var sn = new RuleSnoozeService();
                var t0 = DateTime.UtcNow;
                sn.Activate(s, 15, t0);
                AssertTrue(sn.IsActive && !s.GlobalBlockerEnabled && !s.GlobalLimiterEnabled && sn.GetRemainingLabel(t0.AddMinutes(5)).StartsWith("10:"));
                AssertTrue(sn.CheckExpired(s, t0.AddMinutes(16)) && !sn.IsActive && s.GlobalBlockerEnabled && s.GlobalLimiterEnabled);

                var apps = new List<AppNetworkEntry>
                {
                    new() { AppName = "steam", ExePath = @"C:\steam.exe", ProcessId = 10, DownloadBytesPerSec = 2_000_000 },
                    new() { AppName = "cs2", ExePath = @"C:\cs2.exe", ProcessId = 20, DownloadBytesPerSec = 50_000 }
                };
                var bg = sn.EvaluateBurstGuard(s, apps, foregroundPid: 20, isFullscreen: true);
                AssertTrue(bg.HogsToCap.Count == 1 && bg.HogsToCap[0].AppName == "steam");

                AssertTrue(LanGuardAndDnsTailService.IsTelemetryOrAdDomain("telemetry.example.com"));
                AssertTrue(!LanGuardAndDnsTailService.IsTelemetryOrAdDomain("github.com"));

                string html = IspSupportReportService.BuildHtmlReport("Ethernet (192.168.1.5)", "Router & ISP healthy", Array.Empty<IncidentSnapshot>(), Array.Empty<WatchdogOutageEvent>(), Array.Empty<SpeedTestRecord>());
                AssertTrue(html.Contains("CryoNet ISP Support") && html.Contains("Ethernet (192.168.1.5)"));

                var c1 = CommandPaletteService.ParseCommand("snooze 20");
                var c2 = CommandPaletteService.ParseCommand("lanonly chrome");
                var c3 = CommandPaletteService.ParseCommand("report");
                AssertTrue(c1.Kind == PaletteActionKind.SnoozeRules && c1.NumericArg == 20);
                AssertTrue(c2.Kind == PaletteActionKind.LanOnlyApp && c2.Target == "chrome");
                AssertTrue(c3.Kind == PaletteActionKind.ExportIspReport);
            });

            Test("Wave 12: WinDivert FastLane classifier, CfosPlus L7 tiering, AutoBufferbloat, HealthGrade, and MTU work", () =>
            {
                // Minimal 40-byte IPv4 + TCP pure ACK packet (version=4, ihl=5, proto=6, flags=0x10 ACK)
                byte[] ackPkt = new byte[40];
                ackPkt[0] = 0x45;
                ackPkt[9] = 6;
                ackPkt[22] = 0x01; ackPkt[23] = 0xBB; // dstPort 443
                ackPkt[33] = 0x10; // ACK only
                WinDivertShaperService.ClassifyPacket(ackPkt, ackPkt.Length, out int dstPort, out bool fastAck);
                AssertTrue(dstPort == 443 && fastAck);

                // Bulk PSH+ACK packet > 64 bytes should not be fast-laned
                byte[] bulkPkt = new byte[200];
                bulkPkt[0] = 0x45;
                bulkPkt[9] = 6;
                bulkPkt[22] = 0x01; bulkPkt[23] = 0xBB;
                bulkPkt[33] = 0x18; // PSH+ACK
                WinDivertShaperService.ClassifyPacket(bulkPkt, bulkPkt.Length, out _, out bool fastBulk);
                AssertTrue(!fastBulk);

                AssertTrue(CfosPlusEngineService.ClassifySocketTier("discord", "UDP", 50001) == PacketQueueTier.High);
                AssertTrue(CfosPlusEngineService.ClassifySocketTier("steam", "TCP", 443) == PacketQueueTier.Low);

                var eng = new CfosPlusEngineService();
                var s = new NetSettings { AdaptiveBufferbloatEnabled = true, CalibratedDownloadKbps = 50_000 };
                var t0 = DateTime.UtcNow;
                var trig = eng.EvaluateBufferbloat(s, 20, 75, 2_000_000, 500_000, t0);
                AssertTrue(trig.Changed && trig.CeilingKbps == 44_000 && eng.IsBufferbloatCeilingActive);
                var rel = eng.EvaluateBufferbloat(s, 20, 22, 100_000, 10_000, t0.AddSeconds(15));
                AssertTrue(rel.Changed && rel.CeilingKbps == 0 && !eng.IsBufferbloatCeilingActive);

                var hogs = new List<AppNetworkEntry> { new() { AppName = "steam", ExePath = @"C:\steam.exe", DownloadBytesPerSec = 5_000_000 } };
                var diag = CfosPlusEngineService.DiagnoseLatencyAndGrade(20, 95, 22, 0, WatchdogState.Healthy, 2, hogs);
                AssertTrue(diag.Grade == "C" && diag.DiagnosisText.Contains("steam"));
                AssertTrue(CfosPlusEngineService.GetRecommendedMtu("PPPoE") == 1492);
            });

            Test("Wave 13: Onboarding defaults and Gaming Region Ping Radar definitions work", () =>
            {
                var s = new NetSettings();
                AssertTrue(!s.HasCompletedOnboarding);
                AssertTrue(CfosPlusEngineService.GamingRegions.Count >= 5);
                AssertTrue(CfosPlusEngineService.ClassifyRegionSeverity(25, true) == "Good");
                AssertTrue(CfosPlusEngineService.ClassifyRegionSeverity(85, true) == "Warn");
                AssertTrue(CfosPlusEngineService.ClassifyRegionSeverity(0, false) == "High");
            });

            Test("Wave 14: Autopilot gain summary, 60s app history, and 60s loss/jitter alert window work", () =>
            {
                string gain = CfosPlusEngineService.FormatAutopilotGainSummary(94, 26, "D", "A");
                AssertTrue(gain.Contains("-72%") && gain.Contains("D -> A"));

                var eng = new CfosPlusEngineService();
                eng.RecordAppBandwidthSamples(new List<AppNetworkEntry>
                {
                    new() { AppName = "steam", ExePath = @"C:\steam.exe", DownloadBytesPerSec = 500_000, UploadBytesPerSec = 50_000 }
                });
                var hist = eng.GetAppHistory(@"C:\steam.exe");
                AssertTrue(hist.DownHistory.Length == 1 && hist.SessionBytes == 550_000);

                for (int i = 0; i < 9; i++) eng.RecordPingWindowSample(true, 4);
                eng.RecordPingWindowSample(false, 42);
                var lj = eng.GetLossAndJitterWindow();
                AssertTrue(lj.LossPct == 10 && lj.PeakJitterMs == 42 && lj.AlertActive);
            });

            Test("Wave 15: Nightly Off-Peak MaxDL scheduler and CommandPalette new verbs work", () =>
            {
                var eng = new CfosPlusEngineService();
                var s = new NetSettings { NightlyMaxDlEnabled = true, ActiveShapingProfile = ShapingProfile.Gaming };
                var night = eng.EvaluateNightlyMaxDl(s, new DateTime(2026, 12, 4, 2, 30, 0));
                AssertTrue(night.Changed && night.TargetProfile == ShapingProfile.MaxDownload);
                var morning = eng.EvaluateNightlyMaxDl(s, new DateTime(2026, 12, 4, 7, 15, 0));
                AssertTrue(morning.Changed && morning.TargetProfile == ShapingProfile.Gaming);

                AssertTrue(CommandPaletteService.ParseCommand("repair").Kind == PaletteActionKind.RepairFlush);
                AssertTrue(CommandPaletteService.ParseCommand("mtu").Kind == PaletteActionKind.DiscoverMtu);
                AssertTrue(CommandPaletteService.ParseCommand("regions").Kind == PaletteActionKind.ProbeRegions);
                var simp = CommandPaletteService.ParseCommand("simple");
                var pro = CommandPaletteService.ParseCommand("pro");
                AssertTrue(simp.Kind == PaletteActionKind.ToggleSimpleMode && simp.BoolArg);
                AssertTrue(pro.Kind == PaletteActionKind.ToggleSimpleMode && !pro.BoolArg);
            });

            Test("Enhancements: WinDivert BuildAppPortLimits maps throttled and low-tier app local ports", () =>
            {
                var s = new NetSettings { FavorPingMode = true };
                s.AppRules[@"C:\dl.exe"] = new AppNetworkRule { ExePath = @"C:\dl.exe", ThrottleKbps = 300 };
                var apps = new List<AppNetworkEntry>
                {
                    new()
                    {
                        AppName = "dl", ExePath = @"C:\dl.exe",
                        Connections = new List<ConnectionDetailItem> { new() { LocalPort = 51001, RemotePort = 443 } }
                    },
                    new()
                    {
                        AppName = "steam", ExePath = @"C:\steam.exe",
                        Connections = new List<ConnectionDetailItem> { new() { LocalPort = 51002, RemotePort = 443 } }
                    }
                };
                var map = WinDivertShaperService.BuildAppPortLimits(s, apps);
                AssertTrue(map.TryGetValue(51001, out int c1) && c1 == 300);
                AssertTrue(map.TryGetValue(51002, out int c2) && c2 == 500);

                var defLayout = new NetSettings();
                AssertTrue(!defLayout.SidebarCollapsed && defLayout.MainWindowWidth == 980 && defLayout.MainWindowHeight == 680);
            });

            Test("Hotspot: mDNS PTR parser, randomized MAC check, and IPv4 forward extractor work", () =>
            {
                AssertTrue(HotspotService.IsRandomizedMac("2A-B5-C3-9A-4A-0B"));
                AssertTrue(!HotspotService.IsRandomizedMac("A4-5E-60-12-7B-C3"));

                // Synthetic mDNS PTR response: 0 questions, 1 answer (PTR -> "iPhone.local")
                var pkt = new List<byte>
                {
                    0x00, 0x00, 0x84, 0x00, // ID=0, Flags=Response
                    0x00, 0x00,             // QDCOUNT=0
                    0x00, 0x01,             // ANCOUNT=1
                    0x00, 0x00, 0x00, 0x00, // NS/AR=0
                    0x01, (byte)'1', 0x00,  // QNAME "1."
                    0x00, 0x0C, 0x00, 0x01, // TYPE PTR (12), CLASS IN (1)
                    0x00, 0x00, 0x00, 0x78, // TTL 120
                    0x00, 0x0E,             // RDLENGTH 14
                    0x06, (byte)'i', (byte)'P', (byte)'h', (byte)'o', (byte)'n', (byte)'e',
                    0x05, (byte)'l', (byte)'o', (byte)'c', (byte)'a', (byte)'l', 0x00
                };
                AssertTrue(HotspotService.ParseMdnsPtrResponse(pkt.ToArray()) == "iPhone.local");

                byte[] ipv4 = new byte[20];
                ipv4[0] = 0x45;
                ipv4[12] = 192; ipv4[13] = 168; ipv4[14] = 137; ipv4[15] = 59;
                ipv4[16] = 1; ipv4[17] = 1; ipv4[18] = 1; ipv4[19] = 1;
                AssertTrue(HotspotForwardShaper.ExtractIpv4Addresses(ipv4, ipv4.Length, out uint src, out uint dst));
                AssertTrue(src == 0xC0A8893Bu && dst == 0x01010101u);
                AssertTrue(HotspotForwardShaper.UIntToIp(src) == "192.168.137.59");

                var rules = new Dictionary<string, HotspotClientRule>(StringComparer.OrdinalIgnoreCase)
                {
                    ["2AB5C39A4A0B"] = new HotspotClientRule
                    {
                        MacAddress = "2A-B5-C3-9A-4A-0B",
                        IpAddress = "192.168.137.59",
                        CustomName = "My iPhone",
                        DownloadLimitKbps = 1000
                    }
                };
                var sticky = HotspotService.FindClientRule(rules, "2A-B5-C3-9A-4A-0B", "192.168.137.104");
                AssertTrue(sticky != null && sticky.CustomName == "My iPhone" && sticky.DownloadLimitKbps == 1000);
                var byIp = HotspotService.FindClientRule(rules, "AA-BB-CC-DD-EE-FF", "192.168.137.59");
                AssertTrue(byIp == null); // keyed by MAC, not IP

                DateTime now = new DateTime(2026, 12, 4, 19, 0, 0, DateTimeKind.Utc);
                rules["EXPIRED"] = new HotspotClientRule { IpAddress = "192.168.137.70", InternetAllowed = true, AccessExpiresUtc = now.AddMinutes(-1) };
                rules["ACTIVE"] = new HotspotClientRule { IpAddress = "192.168.137.71", InternetAllowed = true, AccessExpiresUtc = now.AddMinutes(15) };
                var expired = HotspotService.EnforceExpiredDeviceTimers(rules, now);
                AssertTrue(expired.Count == 1 && !rules["EXPIRED"].InternetAllowed && rules["EXPIRED"].AccessExpiresUtc == null);
                AssertTrue(rules["ACTIVE"].InternetAllowed && rules["ACTIVE"].AccessExpiresUtc.HasValue);
                var totalSummary = HotspotForwardShaper.Instance.GetTotalTrafficSummary();
                AssertTrue(totalSummary.TotalDlBps >= 0 && totalSummary.TotalUlBps >= 0);

                // Command Palette hotspot verbs
                AssertTrue(CommandPaletteService.ParseCommand("hotspot start").Kind == PaletteActionKind.HotspotAction);
                AssertTrue(CommandPaletteService.ParseCommand("hotspot stop").Target == "stop");
                AssertTrue(CommandPaletteService.ParseCommand("hotspot repair").Target == "repair");

                // Guest Guard disabled by default + Max Clients limit
                var sDef = new NetSettings();
                AssertTrue(!sDef.HotspotGuestGuardEnabled && sDef.HotspotMaxClients == 8);
                var c1 = new HotspotClientInfo { IpAddress = "192.168.137.10", MacAddress = "AA-BB-CC-11-22-33" };
                var c2 = new HotspotClientInfo { IpAddress = "192.168.137.11", MacAddress = "AA-BB-CC-11-22-44" };
                var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                sDef.HotspotMaxClients = 1;
                var polMax = HotspotService.ApplyJoinPolicies(new[] { c1, c2 }, sDef, known);
                AssertTrue(polMax.NewlyJoinedLabels.Count == 2 && polMax.NewlyBlocked.Count == 1 && !c2.InternetAllowed);

                // Guest Guard enabled auto-blocks unknown device
                var sGuard = new NetSettings { HotspotGuestGuardEnabled = true };
                var c3 = new HotspotClientInfo { IpAddress = "192.168.137.12", MacAddress = "AA-BB-CC-11-22-55" };
                var polGuard = HotspotService.ApplyJoinPolicies(new[] { c3 }, sGuard, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                AssertTrue(polGuard.NewlyBlocked.Count == 1 && !c3.InternetAllowed);

                HotspotForwardShaper.Instance.ResetTrafficCounters();

                // Per-device data quota enforcement
                var qRules = new Dictionary<string, HotspotClientRule>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Q1"] = new HotspotClientRule { IpAddress = "192.168.137.80", InternetAllowed = true, SessionQuotaMb = 500 },
                    ["Q2"] = new HotspotClientRule { IpAddress = "192.168.137.81", InternetAllowed = true, SessionQuotaMb = 1000 }
                };
                var qTraffic = new Dictionary<string, (long DlBps, long UlBps, long SessionTotalBytes)>
                {
                    ["192.168.137.80"] = (0, 0, 500L * 1024 * 1024),
                    ["192.168.137.81"] = (0, 0, 200L * 1024 * 1024)
                };
                var exceeded = HotspotService.EnforceDeviceDataQuotas(qRules, qTraffic);
                AssertTrue(exceeded.Count == 1 && !qRules["Q1"].InternetAllowed && qRules["Q2"].InternetAllowed);

                // Activity log 20-entry cap
                HotspotService.ClearActivityLog();
                for (int i = 0; i < 25; i++) HotspotService.RecordActivity($"Event {i}");
                AssertTrue(HotspotService.GetActivitySnapshot().Count == 20);
                HotspotService.ClearActivityLog();
                AssertTrue(new NetSettings().HotspotGlobalCapKbps == 0);
            });

            Test("Custom Nightly MaxDL windows (including cross-midnight) and new NetSettings defaults work", () =>
            {
                var def = new NetSettings();
                AssertTrue(!def.IspCapAutoThrottleEnabled);
                AssertTrue(def.NightlyMaxDlStartHour == 1 && def.NightlyMaxDlEndHour == 7);
                AssertTrue(def.AdapterCalibrations != null && def.AdapterCalibrations.Count == 0);

                // Standard same-day window [1..7)
                AssertTrue(CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 1, 0, 0), 1, 7));
                AssertTrue(CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 6, 59, 0), 1, 7));
                AssertTrue(!CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 7, 0, 0), 1, 7));
                AssertTrue(!CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 0, 30, 0), 1, 7));

                // Cross-midnight window [23..6)
                AssertTrue(CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 23, 30, 0), 23, 6));
                AssertTrue(CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 2, 3, 15, 0), 23, 6));
                AssertTrue(!CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 2, 6, 0, 0), 23, 6));
                AssertTrue(!CfosPlusEngineService.IsNightlyOffPeakWindow(new DateTime(2026, 1, 1, 22, 0, 0), 23, 6));
            });

            Console.WriteLine($"CHECKS={_checks} FAILURES={_failures}");
            return _failures == 0 ? 0 : 1;
        }

        private static void Test(string name, Action body)
        {
            _checks++;
            try
            {
                body();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception ex)
            {
                _failures++;
                Console.WriteLine($"FAIL {name}: {ex.Message}");
            }
        }

        private static void AssertTrue(bool cond, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (!cond) throw new InvalidOperationException($"Assertion failed at line {line}.");
        }
    }
}
