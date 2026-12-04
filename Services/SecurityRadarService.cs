using System;
using System.Collections.Generic;
using System.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public enum RadarSeverity
    {
        Info,
        Warning,
        Critical
    }

    public sealed class SecurityAlertItem
    {
        public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public RadarSeverity Severity { get; init; } = RadarSeverity.Warning;
        public string Category { get; init; } = "";
        public string Title { get; init; } = "";
        public string Detail { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string RemoteEndpoint { get; init; } = "";
        public string SeverityLabel => Severity switch
        {
            RadarSeverity.Critical => "CRITICAL",
            RadarSeverity.Warning => "WARN",
            _ => "INFO"
        };
        public string TimeLabel => TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
    }

    public sealed class SecurityRadarService
    {
        private const int MaxEvents = 100;
        private readonly object _sync = new();
        private readonly List<SecurityAlertItem> _alerts = new();
        private readonly Dictionary<string, DateTime> _dedupCooldowns = new(StringComparer.OrdinalIgnoreCase);

        public event Action? AlertsChanged;

        public bool RecordEvent(
            string dedupKey,
            TimeSpan cooldown,
            RadarSeverity severity,
            string category,
            string title,
            string detail,
            string exePath = "",
            string remoteEndpoint = "",
            DateTime? nowUtc = null)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            lock (_sync)
            {
                if (!string.IsNullOrWhiteSpace(dedupKey) &&
                    _dedupCooldowns.TryGetValue(dedupKey, out var until) &&
                    until > now)
                {
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(dedupKey))
                {
                    _dedupCooldowns[dedupKey] = now.Add(cooldown);
                }

                _alerts.Insert(0, new SecurityAlertItem
                {
                    TimestampUtc = now,
                    Severity = severity,
                    Category = category,
                    Title = title,
                    Detail = detail,
                    ExePath = exePath,
                    RemoteEndpoint = remoteEndpoint
                });

                if (_alerts.Count > MaxEvents)
                {
                    _alerts.RemoveRange(MaxEvents, _alerts.Count - MaxEvents);
                }
            }

            AlertsChanged?.Invoke();
            return true;
        }

        public void ScanRiskySockets(NetSettings settings, IReadOnlyList<AppNetworkEntry> apps, DateTime nowUtc)
        {
            foreach (var app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.ExePath)) continue;
                if (settings.AppRules.TryGetValue(app.ExePath, out var r) && r.Action == NetRuleAction.Block) continue;

                foreach (var conn in app.Connections)
                {
                    if (NetworkMonitorService.IsRiskyWanPort(conn.RemotePort, conn.Zone))
                    {
                        string geo = string.IsNullOrWhiteSpace(conn.GeoBadge) ? "" : $" [{conn.GeoBadge}]";
                        RecordEvent(
                            $"risky_{app.ExePath}_{conn.RemotePort}",
                            TimeSpan.FromMinutes(15),
                            conn.RemotePort is 4444 or 6667 or 3389 or 445 ? RadarSeverity.Critical : RadarSeverity.Warning,
                            "Risky Port",
                            $"{app.AppName} -> :{conn.RemotePort}{geo}",
                            $"{NetworkMonitorService.DescribePort(conn.RemotePort)} ({conn.RemoteAddr}:{conn.RemotePort})",
                            app.ExePath,
                            $"{conn.RemoteAddr}:{conn.RemotePort}",
                            nowUtc);
                    }
                }
            }
        }

        public List<SecurityAlertItem> GetSnapshot()
        {
            lock (_sync)
            {
                return _alerts.ToList();
            }
        }

        public void Clear()
        {
            lock (_sync)
            {
                _alerts.Clear();
                _dedupCooldowns.Clear();
            }
            AlertsChanged?.Invoke();
        }
    }
}
