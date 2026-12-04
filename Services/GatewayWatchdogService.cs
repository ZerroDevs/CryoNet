using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace CryoNet.Services
{
    public enum WatchdogState
    {
        Healthy,
        LocalRouterLag,
        IspUpstreamIssue
    }

    public sealed class WatchdogOutageEvent
    {
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public WatchdogState State { get; init; }
        public int GatewayMs { get; init; }
        public int WanMs { get; init; }
        public string Summary { get; init; } = "";
        public string TimeLabel => TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
    }

    public sealed class GatewayWatchdogService
    {
        private const int MaxEvents = 60;
        private readonly object _sync = new();
        private readonly List<WatchdogOutageEvent> _events = new();
        private DateTime _lastLoggedUtc = DateTime.MinValue;

        public WatchdogState CurrentState { get; private set; } = WatchdogState.Healthy;
        public int LastGatewayMs { get; private set; }
        public bool LastGatewayOk { get; private set; } = true;
        public string LastDiagnosis { get; private set; } = "Router & ISP healthy";

        public WatchdogState EvaluateDualProbe(int gatewayMs, bool gatewayOk, int wanMs, bool wanOk, DateTime nowUtc)
        {
            LastGatewayMs = gatewayMs;
            LastGatewayOk = gatewayOk;

            WatchdogState next;
            string diag;
            if (!gatewayOk || gatewayMs >= 35)
            {
                next = WatchdogState.LocalRouterLag;
                diag = gatewayOk
                    ? $"Local Wi-Fi / Router Lag (Hop 1: {gatewayMs} ms · WAN: {(wanOk ? $"{wanMs} ms" : "Timeout")})"
                    : "Local Router Unreachable (Check Wi-Fi / Ethernet cable)";
            }
            else if (!wanOk || wanMs >= 160)
            {
                next = WatchdogState.IspUpstreamIssue;
                diag = wanOk
                    ? $"ISP Upstream Spike (Router: {gatewayMs} ms · WAN: {wanMs} ms)"
                    : $"ISP Upstream Outage (Router: {gatewayMs} ms · WAN: Timeout)";
            }
            else
            {
                next = WatchdogState.Healthy;
                diag = $"Healthy (Router: {gatewayMs} ms · WAN: {wanMs} ms)";
            }

            CurrentState = next;
            LastDiagnosis = diag;

            if (next != WatchdogState.Healthy && (nowUtc - _lastLoggedUtc).TotalSeconds >= 20)
            {
                _lastLoggedUtc = nowUtc;
                lock (_sync)
                {
                    _events.Insert(0, new WatchdogOutageEvent
                    {
                        TimestampUtc = nowUtc,
                        State = next,
                        GatewayMs = gatewayMs,
                        WanMs = wanMs,
                        Summary = diag
                    });
                    if (_events.Count > MaxEvents) _events.RemoveRange(MaxEvents, _events.Count - MaxEvents);
                }
            }

            return next;
        }

        public static string? GetDefaultGatewayIp()
        {
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var gw = nic.GetIPProperties().GatewayAddresses
                        .Select(g => g.Address)
                        .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a));
                    if (gw != null) return gw.ToString();
                }
            }
            catch { }
            return null;
        }

        public static async Task<(int PingMs, bool Ok)> ProbeGatewayAsync(string? gatewayIp)
        {
            if (string.IsNullOrWhiteSpace(gatewayIp)) return (0, false);
            try
            {
                using var p = new Ping();
                var reply = await p.SendPingAsync(gatewayIp.Trim(), 1200);
                return reply.Status == IPStatus.Success ? ((int)reply.RoundtripTime, true) : (0, false);
            }
            catch
            {
                return (0, false);
            }
        }

        public List<WatchdogOutageEvent> GetEventsSnapshot()
        {
            lock (_sync) return _events.ToList();
        }
    }
}
