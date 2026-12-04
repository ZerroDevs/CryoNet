using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class RuleSchedulerService
    {
        public static bool IsWithinWindow(RuleScheduleEntry schedule, DateTime localNow)
        {
            if (!schedule.Enabled) return false;

            if (!string.IsNullOrWhiteSpace(schedule.DaysCsv) &&
                !schedule.DaysCsv.Equals("Daily", StringComparison.OrdinalIgnoreCase))
            {
                string todayShort = localNow.DayOfWeek.ToString()[..3];
                bool dayMatch = schedule.DaysCsv
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(d => d.StartsWith(todayShort, StringComparison.OrdinalIgnoreCase));
                if (!dayMatch) return false;
            }

            if (!TimeSpan.TryParse(schedule.StartTime, out var start) ||
                !TimeSpan.TryParse(schedule.StopTime, out var stop))
            {
                return false;
            }

            TimeSpan now = localNow.TimeOfDay;
            if (start <= stop)
            {
                return now >= start && now < stop;
            }

            // Cross-midnight window, e.g. 22:00 -> 06:00
            return now >= start || now < stop;
        }

        public static List<AppNetworkRule> EvaluateSchedules(NetSettings settings, DateTime localNow)
        {
            var changedRules = new List<AppNetworkRule>();
            foreach (var schedule in settings.Schedules)
            {
                if (string.IsNullOrWhiteSpace(schedule.TargetExePath)) continue;

                bool inWindow = IsWithinWindow(schedule, localNow);
                if (inWindow == schedule.ActiveNow) continue;

                schedule.ActiveNow = inWindow;
                if (!settings.AppRules.TryGetValue(schedule.TargetExePath, out var rule))
                {
                    rule = new AppNetworkRule
                    {
                        ExePath = schedule.TargetExePath,
                        AppName = schedule.TargetAppName
                    };
                    settings.AppRules[schedule.TargetExePath] = rule;
                }

                if (inWindow)
                {
                    rule.Enabled = true;
                    rule.Action = schedule.ActiveAction;
                    rule.Priority = schedule.ActivePriority;
                    rule.ThrottleKbps = schedule.ActiveDownloadKbps;
                    rule.UploadThrottleKbps = schedule.ActiveUploadKbps;
                }
                else
                {
                    rule.Action = NetRuleAction.Allow;
                    rule.Priority = NetPriorityLevel.Normal;
                    rule.ThrottleKbps = 0;
                    rule.UploadThrottleKbps = 0;
                }

                changedRules.Add(rule);
            }

            return changedRules;
        }
    }

    public static class PermissionsPinService
    {
        public static string HashPin(string pin)
        {
            if (string.IsNullOrEmpty(pin)) return "";
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes("CryoNet::" + pin.Trim()));
            return Convert.ToHexString(bytes);
        }

        public static bool VerifyPin(NetSettings settings, string inputPin)
        {
            if (string.IsNullOrEmpty(settings.PermissionsPinHash)) return true;
            return string.Equals(settings.PermissionsPinHash, HashPin(inputPin), StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class BlockerPromptService
    {
        private readonly ConcurrentDictionary<string, DateTime> _promptedOrSnoozed = new(StringComparer.OrdinalIgnoreCase);

        public ConnectionDetailItem? FindNextUnruledOutbound(
            NetSettings settings,
            IReadOnlyList<AppNetworkEntry> apps,
            DateTime nowUtc)
        {
            if (!settings.GlobalBlockerEnabled || !settings.BlockerAskMode) return null;

            foreach (var app in apps)
            {
                if (string.IsNullOrEmpty(app.ExePath)) continue;

                // Clean expired temporary rules
                if (settings.AppRules.TryGetValue(app.ExePath, out var existing))
                {
                    if (existing.IsTemporary && existing.ExpiresUtc.HasValue && existing.ExpiresUtc.Value <= nowUtc)
                    {
                        settings.AppRules.Remove(app.ExePath);
                    }
                    else if (existing.Action != NetRuleAction.Ask)
                    {
                        continue;
                    }
                }

                if (_promptedOrSnoozed.TryGetValue(app.ExePath, out var snoozeUntil) && snoozeUntil > nowUtc)
                {
                    continue;
                }

                var outbound = app.Connections.FirstOrDefault(c =>
                    c.IsOutbound &&
                    c.Zone == NetZone.Internet &&
                    c.Protocol == "TCP" &&
                    c.RawTcpState == 5);

                if (outbound != null)
                {
                    // Avoid re-prompting same exe while user responds or within cooldown
                    _promptedOrSnoozed[app.ExePath] = nowUtc.AddMinutes(5);
                    return outbound;
                }
            }

            return null;
        }

        public void SnoozeExe(string exePath, TimeSpan duration)
        {
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                _promptedOrSnoozed[exePath] = DateTime.UtcNow.Add(duration);
            }
        }

        public ConnectionDetailItem? FindFirstSeenOutbound(
            NetSettings settings,
            IReadOnlyList<AppNetworkEntry> apps,
            DateTime nowUtc)
        {
            if (!settings.FirstSeenGuardEnabled) return null;

            foreach (var app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.ExePath)) continue;
                if (settings.AppRules.ContainsKey(app.ExePath)) continue;
                if (settings.KnownSeenExes.Contains(app.ExePath)) continue;
                if (_promptedOrSnoozed.TryGetValue(app.ExePath, out var snoozeUntil) && snoozeUntil > nowUtc) continue;

                var outbound = app.Connections.FirstOrDefault(c =>
                    c.IsOutbound &&
                    c.Zone == NetZone.Internet);
                if (outbound != null)
                {
                    _promptedOrSnoozed[app.ExePath] = nowUtc.AddMinutes(5);
                    return outbound;
                }
            }

            return null;
        }
    }
}
