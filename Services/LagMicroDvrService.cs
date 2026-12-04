using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class MicroDvrTelemetryFrame
    {
        public DateTime TimestampUtc { get; init; }
        public int GatewayPingMs { get; init; }
        public bool GatewayOk { get; init; }
        public int WanPingMs { get; init; }
        public bool WanOk { get; init; }
        public int WifiSignalPct { get; init; }
        public string TopHogsSummary { get; init; } = "";
    }

    public sealed class IncidentSnapshot
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;
        public string TriggerReason { get; set; } = "";
        public int RouterPingMs { get; set; }
        public int WanPingMs { get; set; }
        public int WifiSignalPct { get; set; }
        public string TopHogsSummary { get; set; } = "";
        public int PreSpikePeakPingMs { get; set; }

        public string TimeDisplay => CapturedUtc.ToLocalTime().ToString("MM-dd HH:mm:ss");
        public string PathDisplay => $"Router {RouterPingMs}ms · WAN {(WanPingMs > 0 ? $"{WanPingMs}ms" : "Timeout")} · Wi-Fi {(WifiSignalPct > 0 ? $"{WifiSignalPct}%" : "--")}";
    }

    /// <summary>
    /// Auto-records 60s lag-spike incident snapshots when WAN ping exceeds threshold or 2+ timeouts occur.
    /// </summary>
    public sealed class LagMicroDvrService
    {
        private readonly string _storagePath;
        private readonly List<MicroDvrTelemetryFrame> _ring = new();
        private readonly List<IncidentSnapshot> _incidents = new();
        private readonly object _lock = new();
        private int _consecutiveLosses;
        private DateTime _cooldownUntilUtc = DateTime.MinValue;

        public LagMicroDvrService(string? storagePath = null)
        {
            _storagePath = storagePath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CryoNet",
                "incidents.json");
            Load();
        }

        public IReadOnlyList<IncidentSnapshot> GetIncidents()
        {
            lock (_lock) return _incidents.OrderByDescending(i => i.CapturedUtc).ToList();
        }

        public void ClearIncidents()
        {
            lock (_lock)
            {
                _incidents.Clear();
                SaveLocked();
            }
        }

        public IncidentSnapshot? EvaluateAndRecord(
            bool enabled,
            int thresholdMs,
            int gatewayPingMs,
            bool gatewayOk,
            int wanPingMs,
            bool wanOk,
            int wifiSignalPct,
            IReadOnlyList<AppNetworkEntry> apps,
            DateTime? nowUtc = null)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            string topHogs = string.Join(", ", apps
                .Where(a => a.TotalBytesPerSec > 0)
                .OrderByDescending(a => a.TotalBytesPerSec)
                .Take(5)
                .Select(a => $"{a.AppName} ({NetworkMonitorService.FormatSpeed(a.TotalBytesPerSec, RateUnitMode.Auto)})"));
            if (string.IsNullOrWhiteSpace(topHogs)) topHogs = "No active hogs";

            lock (_lock)
            {
                _ring.Add(new MicroDvrTelemetryFrame
                {
                    TimestampUtc = now,
                    GatewayPingMs = gatewayPingMs,
                    GatewayOk = gatewayOk,
                    WanPingMs = wanPingMs,
                    WanOk = wanOk,
                    WifiSignalPct = wifiSignalPct,
                    TopHogsSummary = topHogs
                });
                if (_ring.Count > 30) _ring.RemoveRange(0, _ring.Count - 30);

                if (!enabled) return null;

                _consecutiveLosses = wanOk ? 0 : _consecutiveLosses + 1;
                bool highPing = wanOk && wanPingMs > Math.Max(40, thresholdMs);
                bool multiLoss = !wanOk && _consecutiveLosses >= 2;
                if ((!highPing && !multiLoss) || now < _cooldownUntilUtc) return null;

                _cooldownUntilUtc = now.AddSeconds(60);
                int prePeak = _ring.Where(r => r.WanOk).Select(r => r.WanPingMs).DefaultIfEmpty(0).Max();
                var snap = new IncidentSnapshot
                {
                    CapturedUtc = now,
                    TriggerReason = multiLoss ? $"Packet Loss ({_consecutiveLosses}x Timeout)" : $"Latency Spike ({wanPingMs} ms > {thresholdMs} ms)",
                    RouterPingMs = gatewayOk ? gatewayPingMs : -1,
                    WanPingMs = wanOk ? wanPingMs : 0,
                    WifiSignalPct = wifiSignalPct,
                    TopHogsSummary = topHogs,
                    PreSpikePeakPingMs = prePeak
                };
                _incidents.Insert(0, snap);
                if (_incidents.Count > 50) _incidents.RemoveRange(50, _incidents.Count - 50);
                SaveLocked();
                return snap;
            }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_storagePath)) return;
                var loaded = JsonSerializer.Deserialize<List<IncidentSnapshot>>(File.ReadAllText(_storagePath));
                if (loaded != null)
                {
                    lock (_lock)
                    {
                        _incidents.Clear();
                        _incidents.AddRange(loaded);
                    }
                }
            }
            catch { }
        }

        private void SaveLocked()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_storagePath)!);
                File.WriteAllText(_storagePath, JsonSerializer.Serialize(_incidents, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
