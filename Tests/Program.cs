using System;
using System.Collections.Generic;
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

        private static void AssertTrue(bool cond)
        {
            if (!cond) throw new InvalidOperationException("Assertion failed.");
        }
    }
}
