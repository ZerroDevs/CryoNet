using System;
using System.Collections.Generic;
using System.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class BurstGuardEvaluation
    {
        public List<AppNetworkEntry> HogsToCap { get; } = new();
        public List<string> ExesToRestore { get; } = new();
    }

    /// <summary>
    /// Temporarily snoozes global blocks/caps/schedules for 15-60m and guards against background updater bursts.
    /// </summary>
    public sealed class RuleSnoozeService
    {
        private static readonly HashSet<string> BackgroundUpdaterNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "steam", "steamwebhelper", "onedrive", "epicgameslauncher", "battlenet", "agent",
            "utorrent", "qbittorrent", "svchost", "trustedinstaller", "tiworker", "deliveryoptimization"
        };

        private bool _prevBlocker;
        private bool _prevLimiter;
        private readonly HashSet<string> _burstCappedExes = new(StringComparer.OrdinalIgnoreCase);

        public bool IsActive { get; private set; }
        public DateTime ExpiresUtc { get; private set; } = DateTime.MinValue;

        public void Activate(NetSettings settings, int minutes, DateTime? nowUtc = null)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            if (!IsActive)
            {
                _prevBlocker = settings.GlobalBlockerEnabled;
                _prevLimiter = settings.GlobalLimiterEnabled;
            }
            IsActive = true;
            ExpiresUtc = now.AddMinutes(Math.Clamp(minutes, 1, 180));
            settings.GlobalBlockerEnabled = false;
            settings.GlobalLimiterEnabled = false;
        }

        public void Cancel(NetSettings settings)
        {
            if (!IsActive) return;
            IsActive = false;
            ExpiresUtc = DateTime.MinValue;
            settings.GlobalBlockerEnabled = _prevBlocker;
            settings.GlobalLimiterEnabled = _prevLimiter;
        }

        public bool CheckExpired(NetSettings settings, DateTime? nowUtc = null)
        {
            if (!IsActive) return false;
            if ((nowUtc ?? DateTime.UtcNow) < ExpiresUtc) return false;
            Cancel(settings);
            return true;
        }

        public string GetRemainingLabel(DateTime? nowUtc = null)
        {
            if (!IsActive) return "";
            var rem = ExpiresUtc - (nowUtc ?? DateTime.UtcNow);
            if (rem <= TimeSpan.Zero) return "00:00";
            return $"{(int)rem.TotalMinutes:00}:{rem.Seconds:00}";
        }

        public BurstGuardEvaluation EvaluateBurstGuard(
            NetSettings settings,
            IReadOnlyList<AppNetworkEntry> apps,
            int foregroundPid,
            bool isFullscreen)
        {
            var res = new BurstGuardEvaluation();
            if (!settings.BurstGuardEnabled || (!isFullscreen && foregroundPid <= 0))
            {
                if (_burstCappedExes.Count > 0)
                {
                    res.ExesToRestore.AddRange(_burstCappedExes);
                    _burstCappedExes.Clear();
                }
                return res;
            }

            double thresholdBps = Math.Max(1.0, settings.BurstGuardThresholdMbps) * 1024.0 * 1024.0 / 8.0;
            var activeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.ExePath) || app.ProcessId == foregroundPid) continue;
                bool isUpdater = BackgroundUpdaterNames.Contains(app.AppName ?? "");
                if (!isUpdater || app.DownloadBytesPerSec < thresholdBps) continue;
                if (settings.AppRules.ContainsKey(app.ExePath)) continue;

                activeSet.Add(app.ExePath);
                if (_burstCappedExes.Add(app.ExePath))
                {
                    res.HogsToCap.Add(app);
                }
            }

            foreach (var prev in _burstCappedExes.ToList())
            {
                if (!activeSet.Contains(prev))
                {
                    _burstCappedExes.Remove(prev);
                    res.ExesToRestore.Add(prev);
                }
            }

            return res;
        }
    }
}
