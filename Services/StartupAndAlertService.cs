using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;

namespace CryoNet.Services
{
    public static class StartupAndAlertService
    {
        private const string TaskName = "CryoNet_AutoStart";
        private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "CryoNet";
        private static readonly ConcurrentDictionary<string, DateTime> _alertLastSent = new(StringComparer.OrdinalIgnoreCase);

        public static string BuildStartupCommand(string exePath, bool minimized)
        {
            string clean = (exePath ?? "").Trim().Trim('"');
            return minimized ? $"\"{clean}\" --minimized" : $"\"{clean}\"";
        }

        public static bool IsElevated()
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: false);
                if (key?.GetValue(RunValueName) is string v && !string.IsNullOrWhiteSpace(v))
                    return true;
            }
            catch { }

            try
            {
                using var p = Process.Start(new ProcessStartInfo("schtasks", $"/Query /TN \"{TaskName}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                if (p != null)
                {
                    p.WaitForExit(2000);
                    return p.ExitCode == 0;
                }
            }
            catch { }

            return false;
        }

        public static (bool Ok, string Detail) ApplyStartup(bool enabled, bool minimized)
        {
            string exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (!enabled)
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: true);
                    key?.DeleteValue(RunValueName, throwOnMissingValue: false);
                }
                catch { }

                TryRunSchtasks($"/Delete /TN \"{TaskName}\" /F");
                return (true, "Windows startup disabled");
            }

            if (string.IsNullOrWhiteSpace(exePath))
                return (false, "Cannot resolve executable path");

            string cmd = BuildStartupCommand(exePath, minimized);

            if (IsElevated())
            {
                string trArg = minimized ? $"\\\"{exePath}\\\" --minimized" : $"\\\"{exePath}\\\"";
                int rc = TryRunSchtasks($"/Create /TN \"{TaskName}\" /TR \"{trArg}\" /SC ONLOGON /RL HIGHEST /F");
                if (rc == 0)
                {
                    try
                    {
                        using var key = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: true);
                        key?.DeleteValue(RunValueName, throwOnMissingValue: false);
                    }
                    catch { }
                    return (true, "Scheduled Task startup enabled (Admin + Minimized)");
                }
            }

            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunSubKey);
                key?.SetValue(RunValueName, cmd, RegistryValueKind.String);
                return (true, "Windows Run-key startup enabled (Minimized)");
            }
            catch (Exception ex)
            {
                return (false, $"Startup toggle failed: {ex.Message}");
            }
        }

        public static bool CanEmitAlert(string alertKey, TimeSpan cooldown, DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(alertKey)) return false;
            lock (_alertLastSent)
            {
                if (_alertLastSent.TryGetValue(alertKey, out var last) && (utcNow - last) < cooldown)
                    return false;
                _alertLastSent[alertKey] = utcNow;
                return true;
            }
        }

        public static void ResetAlertCooldownsForTest() => _alertLastSent.Clear();

        private static int TryRunSchtasks(string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("schtasks", args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                if (p == null) return -1;
                p.WaitForExit(3500);
                return p.ExitCode;
            }
            catch
            {
                return -1;
            }
        }
    }
}
