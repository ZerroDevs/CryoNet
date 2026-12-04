using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class TrafficHistoryAndStatsService
    {
        private const int MaxLogEntries = 1000;
        private const int MaxHistoryRows = 2000;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly object _sync = new();
        private readonly string _statsPath;
        private readonly List<ConnectionLogEntry> _logs = new();
        private readonly Dictionary<string, ConnectionHistoryRow> _history = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _activeConnectionKeys = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (DateTime OpenedUtc, string AppName, string Protocol, string RemoteEndpoint, NetZone Zone, long Bytes)> _timelineDrafts = new(StringComparer.Ordinal);
        private readonly List<ConnectionTimelineEvent> _recordedTimeline = new();
        private StatsPersistedData _stats = new();
        private DateTime _lastFlushUtc = DateTime.MinValue;

        public bool IsLoggingEnabled { get; set; } = true;
        public bool IsRecordingTimeline { get; private set; }

        public TrafficHistoryAndStatsService(string? customStatsPath = null)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CryoNet");
            Directory.CreateDirectory(dir);
            _statsPath = customStatsPath ?? Path.Combine(dir, "stats.json");
            LoadStats();
        }

        private void LoadStats()
        {
            try
            {
                if (File.Exists(_statsPath))
                {
                    string json = File.ReadAllText(_statsPath);
                    var loaded = JsonSerializer.Deserialize<StatsPersistedData>(json, JsonOptions);
                    if (loaded != null) _stats = loaded;
                }
            }
            catch
            {
                _stats = new StatsPersistedData();
            }
        }

        public void FlushStatsIfDue(bool force = false)
        {
            lock (_sync)
            {
                if (!force && (DateTime.UtcNow - _lastFlushUtc).TotalSeconds < 20) return;
                _lastFlushUtc = DateTime.UtcNow;
                try
                {
                    string json = JsonSerializer.Serialize(_stats, JsonOptions);
                    File.WriteAllText(_statsPath, json, Encoding.UTF8);
                }
                catch { }
            }
        }

        public void RecordLog(ConnectionLogEntry entry)
        {
            if (!IsLoggingEnabled) return;
            lock (_sync)
            {
                _logs.Add(entry);
                if (_logs.Count > MaxLogEntries)
                {
                    _logs.RemoveRange(0, _logs.Count - MaxLogEntries);
                }
            }
        }

        public List<ConnectionLogEntry> GetLogsSnapshot(string? search = null, ConnectionLogEventType? filterType = null)
        {
            lock (_sync)
            {
                IEnumerable<ConnectionLogEntry> q = _logs;
                if (filterType.HasValue) q = q.Where(x => x.EventType == filterType.Value);
                if (!string.IsNullOrWhiteSpace(search))
                {
                    q = q.Where(x =>
                        x.AppName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        x.RemoteEndpoint.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        x.RemoteHost.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        x.Details.Contains(search, StringComparison.OrdinalIgnoreCase));
                }
                return q.Reverse().ToList();
            }
        }

        public void ClearLogs()
        {
            lock (_sync) { _logs.Clear(); }
        }

        public void ExportLogsCsv(string filePath)
        {
            var rows = GetLogsSnapshot();
            var sb = new StringBuilder();
            sb.AppendLine("Time,Event,Application,Protocol,Local,Remote,Host,Zone,Details");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")),
                    Csv(r.EventType.ToString()),
                    Csv(r.AppName),
                    Csv(r.Protocol),
                    Csv(r.LocalEndpoint),
                    Csv(r.RemoteEndpoint),
                    Csv(r.RemoteHost),
                    Csv(r.Zone.ToString()),
                    Csv(r.Details)));
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private static string Csv(string value) =>
            "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

        public void IngestSample(IReadOnlyList<AppNetworkEntry> apps, DateTime nowUtc, double intervalSeconds = 1.0)
        {
            lock (_sync)
            {
                string hourKey = nowUtc.ToLocalTime().ToString("yyyy-MM-dd HH");
                if (!_stats.HourlyBuckets.TryGetValue(hourKey, out var bucket))
                {
                    bucket = new HourlyTrafficBucket { HourKey = hourKey };
                    _stats.HourlyBuckets[hourKey] = bucket;
                }

                var currentConnKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var app in apps)
                {
                    long deltaIn = (long)Math.Max(0, app.DownloadBytesPerSec * intervalSeconds);
                    long deltaOut = (long)Math.Max(0, app.UploadBytesPerSec * intervalSeconds);

                    if (deltaIn > 0 || deltaOut > 0)
                    {
                        bool hasLocal = app.Connections.Any(c => c.Zone == NetZone.LocalNetwork) &&
                                        !app.Connections.Any(c => c.Zone == NetZone.Internet);
                        if (hasLocal)
                        {
                            bucket.LocalInBytes += deltaIn;
                            bucket.LocalOutBytes += deltaOut;
                        }
                        else
                        {
                            bucket.InternetInBytes += deltaIn;
                            bucket.InternetOutBytes += deltaOut;
                        }

                        if (!string.IsNullOrEmpty(app.ExePath))
                        {
                            if (!_stats.AppTotals.TryGetValue(app.ExePath, out var agg))
                            {
                                agg = new EntityTrafficAggregate
                                {
                                    Key = app.ExePath,
                                    DisplayName = app.AppName,
                                    SubLabel = Path.GetFileName(app.ExePath)
                                };
                                _stats.AppTotals[app.ExePath] = agg;
                            }
                            agg.DataInBytes += deltaIn;
                            agg.DataOutBytes += deltaOut;
                            agg.LastSeenUtc = nowUtc;
                        }
                    }

                    foreach (var conn in app.Connections)
                    {
                        currentConnKeys.Add(conn.ConnectionKey);
                        if (!_activeConnectionKeys.Contains(conn.ConnectionKey))
                        {
                            _activeConnectionKeys.Add(conn.ConnectionKey);
                            if (IsLoggingEnabled && conn.IsOutbound && conn.RemoteAddr != "0.0.0.0" && conn.RemoteAddr != "*")
                            {
                                RecordLog(new ConnectionLogEntry
                                {
                                    TimestampUtc = nowUtc,
                                    EventType = app.RuleAction == NetRuleAction.Block ? ConnectionLogEventType.Blocked : ConnectionLogEventType.Opened,
                                    AppName = app.AppName,
                                    ExePath = app.ExePath,
                                    Protocol = conn.Protocol,
                                    LocalEndpoint = $"{conn.LocalAddr}:{conn.LocalPort}",
                                    RemoteEndpoint = $"{conn.RemoteAddr}:{conn.RemotePort}",
                                    RemoteHost = conn.RemoteHost,
                                    Zone = conn.Zone,
                                    Details = conn.PortDescription
                                });
                            }
                        }

                        if (conn.RemotePort <= 0 || conn.RemoteAddr == "0.0.0.0" || conn.RemoteAddr == "*") continue;

                        string histKey = $"{app.ExePath}|{conn.Protocol}|{conn.RemoteAddr}:{conn.RemotePort}";
                        long cIn = (long)Math.Max(0, conn.DownloadBytesPerSec * intervalSeconds);
                        long cOut = (long)Math.Max(0, conn.UploadBytesPerSec * intervalSeconds);

                        if (IsRecordingTimeline && conn.IsOutbound && conn.RemotePort > 0)
                        {
                            if (_timelineDrafts.TryGetValue(conn.ConnectionKey, out var draft))
                            {
                                draft.Bytes += cIn + cOut;
                                _timelineDrafts[conn.ConnectionKey] = draft;
                            }
                            else
                            {
                                _timelineDrafts[conn.ConnectionKey] = (nowUtc, app.AppName, conn.Protocol, $"{conn.RemoteAddr}:{conn.RemotePort}", conn.Zone, cIn + cOut);
                            }
                        }

                        if (!_history.TryGetValue(histKey, out var hRow))
                        {
                            if (_history.Count >= MaxHistoryRows)
                            {
                                var oldest = _history.Values.OrderBy(x => x.LastSeenUtc).FirstOrDefault();
                                if (oldest != null) _history.Remove(oldest.HistoryKey);
                            }

                            hRow = new ConnectionHistoryRow
                            {
                                HistoryKey = histKey,
                                AppName = app.AppName,
                                ExePath = app.ExePath,
                                RemoteAddr = conn.RemoteAddr,
                                RemotePort = conn.RemotePort,
                                PortDescription = conn.PortDescription,
                                Protocol = conn.Protocol,
                                Zone = conn.Zone,
                                FirstSeenUtc = nowUtc,
                                LastSeenUtc = nowUtc,
                                ConnectionCount = 1
                            };
                            _history[histKey] = hRow;
                        }

                        hRow.DataInBytes += cIn;
                        hRow.DataOutBytes += cOut;
                        hRow.LastSeenUtc = nowUtc;

                        if (cIn > 0 || cOut > 0)
                        {
                            if (!_stats.IpTotals.TryGetValue(conn.RemoteAddr, out var ipAgg))
                            {
                                ipAgg = new EntityTrafficAggregate
                                {
                                    Key = conn.RemoteAddr,
                                    DisplayName = string.IsNullOrEmpty(conn.RemoteHost) ? conn.RemoteAddr : conn.RemoteHost,
                                    SubLabel = conn.RemoteAddr,
                                    Zone = conn.Zone
                                };
                                _stats.IpTotals[conn.RemoteAddr] = ipAgg;
                            }
                            ipAgg.DataInBytes += cIn;
                            ipAgg.DataOutBytes += cOut;
                            ipAgg.LastSeenUtc = nowUtc;

                            string portKey = $"{conn.Protocol}:{conn.RemotePort}";
                            if (!_stats.PortTotals.TryGetValue(portKey, out var portAgg))
                            {
                                portAgg = new EntityTrafficAggregate
                                {
                                    Key = portKey,
                                    DisplayName = conn.PortDescription,
                                    SubLabel = portKey
                                };
                                _stats.PortTotals[portKey] = portAgg;
                            }
                            portAgg.DataInBytes += cIn;
                            portAgg.DataOutBytes += cOut;
                            portAgg.LastSeenUtc = nowUtc;
                        }
                    }
                }

                _activeConnectionKeys.IntersectWith(currentConnKeys);
                if (IsRecordingTimeline && _timelineDrafts.Count > 0)
                {
                    foreach (string closedKey in _timelineDrafts.Keys.Where(k => !currentConnKeys.Contains(k)).ToList())
                    {
                        var d = _timelineDrafts[closedKey];
                        _timelineDrafts.Remove(closedKey);
                        _recordedTimeline.Add(new ConnectionTimelineEvent
                        {
                            OpenedUtc = d.OpenedUtc,
                            ClosedUtc = nowUtc,
                            AppName = d.AppName,
                            Protocol = d.Protocol,
                            RemoteEndpoint = d.RemoteEndpoint,
                            Zone = d.Zone,
                            BytesTotal = d.Bytes
                        });
                    }
                    if (_recordedTimeline.Count > 4000) _recordedTimeline.RemoveRange(0, _recordedTimeline.Count - 4000);
                }
            }

            FlushStatsIfDue();
        }

        public List<ConnectionHistoryRow> GetHistorySnapshot(StatsTimeRange range, string? search = null)
        {
            DateTime cutoff = range switch
            {
                StatsTimeRange.Today => DateTime.Today.ToUniversalTime(),
                StatsTimeRange.Last24Hours => DateTime.UtcNow.AddHours(-24),
                StatsTimeRange.ThisMonth => new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                _ => DateTime.MinValue
            };

            lock (_sync)
            {
                IEnumerable<ConnectionHistoryRow> q = _history.Values.Where(x => x.LastSeenUtc >= cutoff);
                if (!string.IsNullOrWhiteSpace(search))
                {
                    q = q.Where(x =>
                        x.AppName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        x.RemoteAddr.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        x.PortDescription.Contains(search, StringComparison.OrdinalIgnoreCase));
                }
                return q.OrderByDescending(x => x.DataInBytes + x.DataOutBytes)
                        .ThenByDescending(x => x.LastSeenUtc)
                        .ToList();
            }
        }

        public (List<HourlyTrafficBucket> Buckets, long TotalIn, long TotalOut, List<EntityTrafficAggregate> Apps, List<EntityTrafficAggregate> Ips, List<EntityTrafficAggregate> Ports)
            GetStatsReport(StatsTimeRange range, StatsTrafficScope scope)
        {
            lock (_sync)
            {
                DateTime nowLocal = DateTime.Now;
                IEnumerable<HourlyTrafficBucket> bQuery = _stats.HourlyBuckets.Values;
                bQuery = range switch
                {
                    StatsTimeRange.Last24Hours => bQuery.Where(b => DateTime.TryParseExact(b.HourKey, "yyyy-MM-dd HH", null, System.Globalization.DateTimeStyles.None, out var dt) && dt >= nowLocal.AddHours(-23)),
                    StatsTimeRange.Today => bQuery.Where(b => b.HourKey.StartsWith(nowLocal.ToString("yyyy-MM-dd"), StringComparison.Ordinal)),
                    StatsTimeRange.ThisMonth => bQuery.Where(b => b.HourKey.StartsWith(nowLocal.ToString("yyyy-MM"), StringComparison.Ordinal)),
                    _ => bQuery
                };

                var buckets = bQuery.OrderBy(b => b.HourKey, StringComparer.Ordinal).TakeLast(24).ToList();
                long totalIn = buckets.Sum(b => scope switch
                {
                    StatsTrafficScope.Internet => b.InternetInBytes,
                    StatsTrafficScope.Local => b.LocalInBytes,
                    _ => b.InternetInBytes + b.LocalInBytes
                });
                long totalOut = buckets.Sum(b => scope switch
                {
                    StatsTrafficScope.Internet => b.InternetOutBytes,
                    StatsTrafficScope.Local => b.LocalOutBytes,
                    _ => b.InternetOutBytes + b.LocalOutBytes
                });

                var apps = _stats.AppTotals.Values.OrderByDescending(x => x.TotalBytes).Take(30).ToList();
                var ips = _stats.IpTotals.Values
                    .Where(x => scope == StatsTrafficScope.All || (scope == StatsTrafficScope.Internet ? x.Zone == NetZone.Internet : x.Zone == NetZone.LocalNetwork))
                    .OrderByDescending(x => x.TotalBytes)
                    .Take(40)
                    .ToList();
                var ports = _stats.PortTotals.Values.OrderByDescending(x => x.TotalBytes).Take(30).ToList();

                return (buckets, totalIn, totalOut, apps, ips, ports);
            }
        }

        public List<QuotaRule> EvaluateQuotas(NetSettings settings, IReadOnlyList<AppNetworkEntry> apps, DateTime nowUtc)
        {
            var triggeredNow = new List<QuotaRule>();
            if (settings.Quotas.Count == 0) return triggeredNow;

            string todayIso = nowUtc.ToLocalTime().ToString("yyyy-MM-dd");
            string monthIso = nowUtc.ToLocalTime().ToString("yyyy-MM");

            foreach (var quota in settings.Quotas)
            {
                if (!quota.Enabled) continue;

                // Reset check based on Period
                if (quota.Period == QuotaPeriod.Daily && quota.LastResetIso != todayIso)
                {
                    quota.UsedBytes = 0;
                    quota.Triggered = false;
                    quota.LastResetIso = todayIso;
                }
                else if (quota.Period == QuotaPeriod.Monthly && !quota.LastResetIso.StartsWith(monthIso, StringComparison.Ordinal))
                {
                    quota.UsedBytes = 0;
                    quota.Triggered = false;
                    quota.LastResetIso = todayIso;
                }

                var app = apps.FirstOrDefault(a => string.Equals(a.ExePath, quota.TargetExePath, StringComparison.OrdinalIgnoreCase));
                if (app != null)
                {
                    long delta = (long)Math.Max(0, app.TotalBytesPerSec);
                    quota.UsedBytes += delta;
                    if (app.ProcessId > 0 && (app.TotalBytesPerSec > 0 || app.TotalSockets > 0))
                    {
                        quota.UsedMinutes += 1.0 / 60.0;
                    }
                }

                long capBytes = (long)(quota.LimitMb * 1024.0 * 1024.0);
                bool bytesHit = capBytes > 0 && quota.UsedBytes >= capBytes;
                bool timeHit = quota.LimitMinutes > 0 && quota.UsedMinutes >= quota.LimitMinutes;
                if (!quota.Triggered && (bytesHit || timeHit))
                {
                    quota.Triggered = true;
                    triggeredNow.Add(quota);

                    RecordLog(new ConnectionLogEntry
                    {
                        TimestampUtc = nowUtc,
                        EventType = ConnectionLogEventType.QuotaHit,
                        AppName = quota.TargetAppName,
                        ExePath = quota.TargetExePath,
                        Details = timeHit
                            ? $"Time budget {quota.LimitMinutes}m reached ({quota.ActionOnReach})"
                            : $"Quota {quota.LimitMb:0.##} MB reached ({quota.ActionOnReach})"
                    });
                }
            }

            return triggeredNow;
        }

        public string ExportHourlyCsvReport(string filePath, int days = 7)
        {
            var range = days <= 1 ? StatsTimeRange.Last24Hours : StatsTimeRange.ThisMonth;
            var (buckets, totalIn, totalOut, apps, _, _) = GetStatsReport(range, StatsTrafficScope.All);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Section,Key,InboundBytes,OutboundBytes,TotalBytes");
            foreach (var b in buckets)
            {
                long bIn = b.InternetInBytes + b.LocalInBytes;
                long bOut = b.InternetOutBytes + b.LocalOutBytes;
                sb.AppendLine($"Hourly,{b.HourKey},{bIn},{bOut},{bIn + bOut}");
            }
            foreach (var a in apps.Take(25))
            {
                string safeName = "\"" + (a.DisplayName ?? "").Replace("\"", "\"\"") + "\"";
                sb.AppendLine($"App,{safeName},{a.DataInBytes},{a.DataOutBytes},{a.TotalBytes}");
            }
            sb.AppendLine($"Summary,All Traffic ({days}d),{totalIn},{totalOut},{totalIn + totalOut}");

            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(filePath, sb.ToString(), System.Text.Encoding.UTF8);
            return filePath;
        }

        public List<ProtocolTrafficBucket> GetProtocolBreakdown()
        {
            lock (_sync)
            {
                var groups = new Dictionary<string, (long InB, long OutB)>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in _stats.PortTotals.Values)
                {
                    string bucket = ClassifyProtocolBucket(p.SubLabel);
                    var cur = groups.TryGetValue(bucket, out var v) ? v : (InB: 0L, OutB: 0L);
                    groups[bucket] = (cur.InB + p.DataInBytes, cur.OutB + p.DataOutBytes);
                }

                long grand = Math.Max(1, groups.Values.Sum(x => x.InB + x.OutB));
                return groups
                    .Select(kv => new ProtocolTrafficBucket
                    {
                        ProtocolGroup = kv.Key,
                        InboundBytes = kv.Value.InB,
                        OutboundBytes = kv.Value.OutB,
                        SharePercent = Math.Round(((kv.Value.InB + kv.Value.OutB) * 100.0) / grand, 1)
                    })
                    .OrderByDescending(b => b.TotalBytes)
                    .ToList();
            }
        }

        private static string ClassifyProtocolBucket(string portSpec)
        {
            if (portSpec.EndsWith(":443", StringComparison.Ordinal))
                return portSpec.StartsWith("UDP", StringComparison.OrdinalIgnoreCase) ? "QUIC / UDP (443)" : "HTTPS (443)";
            if (portSpec.EndsWith(":80", StringComparison.Ordinal)) return "HTTP (80)";
            if (portSpec.EndsWith(":53", StringComparison.Ordinal) || portSpec.EndsWith(":853", StringComparison.Ordinal)) return "DNS / DoT";
            if (portSpec.EndsWith(":22", StringComparison.Ordinal) || portSpec.EndsWith(":3389", StringComparison.Ordinal)) return "SSH / RDP";
            if (portSpec.EndsWith(":445", StringComparison.Ordinal) || portSpec.EndsWith(":139", StringComparison.Ordinal)) return "LAN SMB";
            return "Other TCP/UDP";
        }

        public long ComputeBillingCycleUsageBytes(int billingDay, DateTime nowLocal)
        {
            int day = Math.Clamp(billingDay, 1, 28);
            DateTime cycleStart = nowLocal.Day >= day
                ? new DateTime(nowLocal.Year, nowLocal.Month, day)
                : new DateTime(nowLocal.AddMonths(-1).Year, nowLocal.AddMonths(-1).Month, day);

            lock (_sync)
            {
                long total = 0;
                foreach (var b in _stats.HourlyBuckets.Values)
                {
                    if (DateTime.TryParseExact(b.HourKey, "yyyy-MM-dd HH", null, System.Globalization.DateTimeStyles.None, out var dt) &&
                        dt >= cycleStart)
                    {
                        total += b.InternetInBytes + b.InternetOutBytes;
                    }
                }
                return total;
            }
        }

        public void StartTimelineRecording()
        {
            lock (_sync)
            {
                _recordedTimeline.Clear();
                _timelineDrafts.Clear();
                IsRecordingTimeline = true;
            }
        }

        public List<ConnectionTimelineEvent> StopTimelineRecording()
        {
            DateTime now = DateTime.UtcNow;
            lock (_sync)
            {
                IsRecordingTimeline = false;
                foreach (var d in _timelineDrafts.Values)
                {
                    _recordedTimeline.Add(new ConnectionTimelineEvent
                    {
                        OpenedUtc = d.OpenedUtc,
                        ClosedUtc = now,
                        AppName = d.AppName,
                        Protocol = d.Protocol,
                        RemoteEndpoint = d.RemoteEndpoint,
                        Zone = d.Zone,
                        BytesTotal = d.Bytes
                    });
                }
                _timelineDrafts.Clear();
                return _recordedTimeline.ToList();
            }
        }

        public List<ConnectionTimelineEvent> GetRecordedTimeline()
        {
            lock (_sync) return _recordedTimeline.ToList();
        }

        public void ExportTimeline(string filePath)
        {
            var items = GetRecordedTimeline();
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            if (filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllText(filePath, JsonSerializer.Serialize(items, JsonOptions));
                return;
            }
            var sb = new StringBuilder();
            sb.AppendLine("OpenedUtc,ClosedUtc,DurationSec,AppName,Protocol,RemoteEndpoint,Zone,BytesTotal");
            foreach (var x in items)
            {
                sb.AppendLine($"{x.OpenedUtc:O},{x.ClosedUtc:O},{x.DurationSec:0.0},{Csv(x.AppName)},{Csv(x.Protocol)},{Csv(x.RemoteEndpoint)},{x.Zone},{x.BytesTotal}");
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public void RecordPingSample(DateTime utcNow, int pingMs)
        {
            if (pingMs <= 0) return;
            string hourKey = utcNow.ToLocalTime().ToString("yyyy-MM-dd HH");
            lock (_sync)
            {
                if (!_stats.HourlyBuckets.TryGetValue(hourKey, out var bucket))
                {
                    bucket = new HourlyTrafficBucket { HourKey = hourKey };
                    _stats.HourlyBuckets[hourKey] = bucket;
                }
                bucket.PingSumMs += pingMs;
                bucket.PingCount++;
            }
        }

        public List<HeatmapCell> BuildWeeklyHeatmap(DateTime localNow)
        {
            var cells = new List<HeatmapCell>(7 * 24);
            var startDate = localNow.Date.AddDays(-6);
            long maxBytes = 1;
            var dayHourTotals = new (long Bytes, int PingMs)[7, 24];

            lock (_sync)
            {
                for (int d = 0; d < 7; d++)
                {
                    var day = startDate.AddDays(d);
                    for (int h = 0; h < 24; h++)
                    {
                        var localHour = day.AddHours(h);
                        string localKey = localHour.ToString("yyyy-MM-dd HH");
                        if (_stats.HourlyBuckets.TryGetValue(localKey, out var b))
                        {
                            long tot = b.InternetInBytes + b.InternetOutBytes + b.LocalInBytes + b.LocalOutBytes;
                            dayHourTotals[d, h] = (tot, b.AvgPingMs);
                            if (tot > maxBytes) maxBytes = tot;
                        }
                    }
                }
            }

            for (int d = 0; d < 7; d++)
            {
                string dayLbl = startDate.AddDays(d).ToString("ddd");
                for (int h = 0; h < 24; h++)
                {
                    var (bytes, ping) = dayHourTotals[d, h];
                    double ratio = bytes / (double)maxBytes;
                    int lvl = bytes == 0 ? 0
                        : ratio < 0.25 ? 1
                        : ratio < 0.50 ? 2
                        : ratio < 0.75 ? 3
                        : 4;
                    string pingStr = ping > 0 ? $" · Avg Ping {ping} ms" : "";
                    cells.Add(new HeatmapCell
                    {
                        DayLabel = dayLbl,
                        Hour = h,
                        TotalBytes = bytes,
                        AvgPingMs = ping,
                        Intensity = lvl,
                        TooltipText = $"{dayLbl} {h:00}:00 · {NetworkMonitorService.FormatBytes(bytes)}{pingStr}"
                    });
                }
            }

            return cells;
        }
    }
}
