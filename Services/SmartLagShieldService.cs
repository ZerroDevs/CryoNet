using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class SmartLagShieldEvaluation
    {
        public bool ShieldActive { get; set; }
        public int BaselinePingMs { get; init; }
        public List<AppNetworkEntry> HogsToThrottle { get; } = new();
        public List<string> ExesToRestore { get; } = new();
    }

    public sealed class SmartLagShieldService
    {
        private static readonly HashSet<string> KnownHogNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "steam", "steamwebhelper", "epicgameslauncher", "battle.net", "agent",
            "onedrive", "qbittorrent", "utorrent", "googleupdate", "usoclient",
            "tiworker", "dropbox", "megasync", "ea desktop", "ubisoftconnect"
        };

        private readonly Queue<int> _baselineWindow = new();
        private readonly Dictionary<string, DateTime> _throttledExes = new(StringComparer.OrdinalIgnoreCase);
        private DateTime _lastSpikeUtc = DateTime.MinValue;

        public IReadOnlyCollection<string> ActiveThrottledExes => _throttledExes.Keys;

        public void UpdatePingSample(int pingMs, bool pingOk)
        {
            if (!pingOk || pingMs <= 0) return;
            _baselineWindow.Enqueue(pingMs);
            while (_baselineWindow.Count > 24) _baselineWindow.Dequeue();
        }

        public int GetBaselinePingMs()
        {
            if (_baselineWindow.Count == 0) return 0;
            var sorted = _baselineWindow.OrderBy(x => x).ToArray();
            return sorted[sorted.Length / 4];
        }

        public SmartLagShieldEvaluation EvaluateHogs(
            NetSettings settings,
            IReadOnlyList<AppNetworkEntry> apps,
            int foregroundPid,
            int pingMs,
            double jitterMs,
            bool isGameActive,
            DateTime nowUtc)
        {
            var result = new SmartLagShieldEvaluation { BaselinePingMs = GetBaselinePingMs() };
            if (!settings.SmartLagShieldEnabled)
            {
                if (_throttledExes.Count > 0)
                {
                    result.ExesToRestore.AddRange(_throttledExes.Keys);
                    _throttledExes.Clear();
                }
                return result;
            }

            int baseline = result.BaselinePingMs > 0 ? result.BaselinePingMs : Math.Max(15, settings.CalibratedBaselinePingMs);
            bool latencySpiking = (pingMs > 0 && pingMs > baseline + 25) || jitterMs > 20.0;
            if (latencySpiking || isGameActive)
            {
                _lastSpikeUtc = nowUtc;
            }

            bool shieldShouldEngage = latencySpiking || isGameActive || (nowUtc - _lastSpikeUtc).TotalSeconds < 12;
            result.ShieldActive = shieldShouldEngage;

            if (!shieldShouldEngage)
            {
                if (_throttledExes.Count > 0)
                {
                    result.ExesToRestore.AddRange(_throttledExes.Keys);
                    _throttledExes.Clear();
                }
                return result;
            }

            foreach (var app in apps)
            {
                if (app.ProcessId == foregroundPid || string.IsNullOrWhiteSpace(app.ExePath)) continue;
                if (settings.AppRules.TryGetValue(app.ExePath, out var existing) &&
                    (existing.Action == NetRuleAction.Block || existing.Priority is NetPriorityLevel.High or NetPriorityLevel.Highest))
                {
                    continue;
                }

                string procName = Path.GetFileNameWithoutExtension(app.ExePath);
                bool isKnownHog = KnownHogNames.Contains(procName);
                bool isHeavyBg = app.TotalBytesPerSec >= 200_000;
                if (isKnownHog && app.TotalBytesPerSec >= 20_000 || isHeavyBg)
                {
                    if (_throttledExes.TryAdd(app.ExePath, nowUtc))
                    {
                        result.HogsToThrottle.Add(app);
                    }
                }
            }

            return result;
        }
    }
}
