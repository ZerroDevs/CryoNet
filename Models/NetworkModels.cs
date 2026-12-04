using System;
using System.Collections.Generic;

namespace CryoNet.Models
{
    public sealed class NetworkAdapterItem
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";
        public string KindLabel { get; init; } = "";
        public bool IsUp { get; init; }
        public bool IsWifi { get; init; }
        public bool IsUsbTether { get; init; }
        public bool IsVpn { get; init; }
    }

    public sealed class NetworkSnapshot
    {
        public double DownloadBytesPerSec { get; init; }
        public double UploadBytesPerSec { get; init; }
        public long SessionDownloadedBytes { get; init; }
        public long SessionUploadedBytes { get; init; }
        public IReadOnlyList<double> DownloadHistory { get; init; } = Array.Empty<double>();
        public IReadOnlyList<double> UploadHistory { get; init; } = Array.Empty<double>();
        public IReadOnlyList<int> PingHistory { get; init; } = Array.Empty<int>();
        public int PingMs { get; init; }
        public int JitterMs { get; init; }
        public int LossPercent { get; init; }
        public bool PingReachable { get; init; }
        public int TcpSockets { get; init; }
        public int UdpSockets { get; init; }
        public int QuicSockets { get; init; }
    }

    public sealed class AppNetworkEntry
    {
        public int ProcessId { get; init; }
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public int TcpConnections { get; init; }
        public int UdpSockets { get; init; }
        public int TotalSockets => TcpConnections + UdpSockets;
        public double DownloadBytesPerSec { get; init; }
        public double UploadBytesPerSec { get; init; }
        public double TotalBytesPerSec => DownloadBytesPerSec + UploadBytesPerSec;
        public long SessionBytes { get; init; }
        public long SessionInBytes { get; init; }
        public long SessionOutBytes { get; init; }
        public string RemoteSample { get; init; } = "";
        public NetRuleAction RuleAction { get; set; } = NetRuleAction.Allow;
        public NetPriorityLevel Priority { get; set; } = NetPriorityLevel.Normal;
        public int ThrottleKbps { get; set; }
        public int UploadThrottleKbps { get; set; }
        public NetZone Zone { get; set; } = NetZone.Any;
        public bool HasQuota { get; set; }
        public bool QuotaTriggered { get; set; }
        public bool HasSchedule { get; set; }
        public IReadOnlyList<ConnectionDetailItem> Connections { get; init; } = Array.Empty<ConnectionDetailItem>();
    }

    public sealed class ConnectionDetailItem
    {
        public string ConnectionKey { get; init; } = "";
        public int ProcessId { get; init; }
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string Protocol { get; init; } = "TCP";
        public string LocalAddr { get; init; } = "";
        public int LocalPort { get; init; }
        public string RemoteAddr { get; init; } = "";
        public int RemotePort { get; init; }
        public string RemoteHost { get; set; } = "";
        public string GeoBadge { get; init; } = "";
        public string PortDescription { get; init; } = "";
        public string TcpState { get; init; } = "ESTABLISHED";
        public int RawTcpState { get; init; }
        public uint RawLocalAddr { get; init; }
        public uint RawLocalPort { get; init; }
        public uint RawRemoteAddr { get; init; }
        public uint RawRemotePort { get; init; }
        public NetZone Zone { get; init; } = NetZone.Internet;
        public bool IsOutbound { get; init; } = true;
        public DateTime OpenedUtc { get; init; } = DateTime.UtcNow;
        public double DownloadBytesPerSec { get; init; }
        public double UploadBytesPerSec { get; init; }
        public long EstimatedBytes { get; init; }
    }

    public enum ConnectionLogEventType
    {
        Opened,
        Closed,
        Allowed,
        Blocked,
        Asked,
        QuotaHit
    }

    public sealed class ConnectionLogEntry
    {
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public ConnectionLogEventType EventType { get; init; }
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string Protocol { get; init; } = "TCP";
        public string LocalEndpoint { get; init; } = "";
        public string RemoteEndpoint { get; init; } = "";
        public string RemoteHost { get; init; } = "";
        public NetZone Zone { get; init; } = NetZone.Internet;
        public string Details { get; init; } = "";
        public string TimeDisplay => TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
    }

    public sealed class ConnectionHistoryRow
    {
        public string HistoryKey { get; init; } = "";
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string RemoteAddr { get; init; } = "";
        public int RemotePort { get; init; }
        public string PortDescription { get; init; } = "";
        public string Protocol { get; init; } = "TCP";
        public NetZone Zone { get; init; } = NetZone.Internet;
        public long DataInBytes { get; set; }
        public long DataOutBytes { get; set; }
        public int ConnectionCount { get; set; }
        public DateTime FirstSeenUtc { get; init; } = DateTime.UtcNow;
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }

    public enum StatsTimeRange
    {
        Last24Hours,
        Today,
        ThisMonth,
        AllTime
    }

    public enum StatsTrafficScope
    {
        All,
        Internet,
        Local
    }

    public sealed class HourlyTrafficBucket
    {
        public string HourKey { get; set; } = ""; // yyyy-MM-dd HH
        public long InternetInBytes { get; set; }
        public long InternetOutBytes { get; set; }
        public long LocalInBytes { get; set; }
        public long LocalOutBytes { get; set; }
        public long PingSumMs { get; set; }
        public int PingCount { get; set; }
        public int AvgPingMs => PingCount > 0 ? (int)Math.Round(PingSumMs / (double)PingCount) : 0;
    }

    public sealed class HeatmapCell
    {
        public string DayLabel { get; init; } = "";
        public int Hour { get; init; }
        public long TotalBytes { get; init; }
        public int AvgPingMs { get; init; }
        public int Intensity { get; init; } // 0..4
        public string TooltipText { get; init; } = "";
    }

    public sealed class EntityTrafficAggregate
    {
        public string Key { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string SubLabel { get; set; } = "";
        public NetZone Zone { get; set; } = NetZone.Internet;
        public long DataInBytes { get; set; }
        public long DataOutBytes { get; set; }
        public long TotalBytes => DataInBytes + DataOutBytes;
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class StatsPersistedData
    {
        public Dictionary<string, HourlyTrafficBucket> HourlyBuckets { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, EntityTrafficAggregate> AppTotals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EntityTrafficAggregate> IpTotals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EntityTrafficAggregate> PortTotals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class AppFileMetadata
    {
        public string FileDescription { get; init; } = "";
        public string ProductName { get; init; } = "";
        public string ProductVersion { get; init; } = "";
        public string CompanyName { get; init; } = "";
        public string ExePath { get; init; } = "";
    }

    public sealed class WifiStatusInfo
    {
        public bool IsConnected { get; init; }
        public string InterfaceName { get; init; } = "";
        public string Ssid { get; init; } = "";
        public int SignalPercent { get; init; }
        public string RadioType { get; init; } = "";
        public string Channel { get; init; } = "";
        public string ReceiveRateMbps { get; init; } = "";
        public string TransmitRateMbps { get; init; } = "";
    }

    public sealed class DnsPreset
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Primary { get; init; } = "";
        public string Secondary { get; init; } = "";
        public string DohTemplate { get; init; } = "";
        public string Summary { get; init; } = "";
        public string Category { get; init; } = "Fast";
    }

    public sealed class DnsBenchmarkResult
    {
        public string PresetId { get; init; } = "";
        public bool Reachable { get; init; }
        public int AvgMs { get; init; }
        public int JitterMs { get; init; }
        public int StabilityPercent { get; init; }
        public bool IsBest { get; set; }
        public string DisplaySummary => Reachable
            ? $"{AvgMs} ms · ±{JitterMs} ms · {StabilityPercent}%"
            : "Unreachable";
    }

    public sealed class HotspotClientInfo
    {
        public string IpAddress { get; init; } = "";
        public string MacAddress { get; init; } = "";
        public string Vendor { get; init; } = "";
        public string HostName { get; init; } = "";
        public string CustomName { get; init; } = "";
        public bool InternetAllowed { get; set; } = true;
        public bool GamingMode { get; set; }
    }

    public sealed class HotspotRuntimeStatus
    {
        public bool IsRunning { get; init; }
        public string StateLabel { get; init; } = "Stopped";
        public string Ssid { get; init; } = "";
        public string Password { get; init; } = "";
        public int ClientCount { get; init; }
        public int MaxClientCount { get; init; } = 8;
        public string SourceName { get; init; } = "";
        public TimeSpan Uptime { get; init; }
        public IReadOnlyList<(string Mac, string Host)> ConnectedClients { get; init; } = Array.Empty<(string, string)>();
    }

    public sealed class GameAnalyzerSample
    {
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public int PingMs { get; init; }
        public int MedianTcpRttMs { get; init; }
        public double CpuPercent { get; init; }
        public double MaxCorePercent { get; init; }
        public double GpuPercent { get; init; }
        public double RamPercent { get; init; }
        public double InternetDownBps { get; init; }
        public double InternetUpBps { get; init; }
        public string TopBgApp { get; init; } = "";
    }

    public sealed class GameAnalyzerReport
    {
        public IReadOnlyList<GameAnalyzerSample> Samples { get; init; } = Array.Empty<GameAnalyzerSample>();
        public string Diagnosis { get; init; } = "Collecting telemetry...";
        public string Severity { get; init; } = "Ok"; // Ok, Warn, Critical
    }

    public sealed class WifiBssEntry
    {
        public string Ssid { get; init; } = "";
        public string Bssid { get; init; } = "";
        public int SignalPercent { get; init; }
        public int RssiDbm { get; init; }
        public int Channel { get; init; }
        public string Band { get; init; } = "2.4 GHz"; // 2.4 GHz, 5 GHz, 6 GHz
        public uint FrequencyKhz { get; init; }
    }

    public sealed class WifiChannelScore
    {
        public string Band { get; init; } = "2.4 GHz";
        public int Channel { get; init; }
        public int NetworkCount { get; init; }
        public int PeakSignalPercent { get; init; }
        public int CrowdingScore { get; init; }
        public bool IsRecommended { get; init; }
        public bool IsCurrent { get; init; }
    }

    public sealed class TcpStackInfo
    {
        public string AutoTuningLevel { get; init; } = "normal";
        public string CongestionProvider { get; init; } = "default";
        public string EcnCapability { get; init; } = "disabled";
        public string RscState { get; init; } = "enabled";
        public int MtuBytes { get; init; } = 1500;
        public long TcpSegmentsSent { get; init; }
        public long TcpSegmentsRetransmitted { get; init; }
        public double RetransmitPercent => TcpSegmentsSent > 0
            ? Math.Round(TcpSegmentsRetransmitted * 100.0 / TcpSegmentsSent, 2)
            : 0;
        public string AdapterOffloadsSummary { get; init; } = "";
    }

    public sealed class NetTalkPeer
    {
        public string MachineName { get; set; } = "";
        public string IpAddress { get; set; } = "";
        public double DownBps { get; set; }
        public double UpBps { get; set; }
        public int PingMs { get; set; }
        public bool FavorPing { get; set; }
        public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class LineCalibrationResult
    {
        public double DownloadMbps { get; init; }
        public double UploadMbps { get; init; }
        public int IdlePingMs { get; init; }
        public int LoadedDownloadPingMs { get; init; }
        public int LoadedUploadPingMs { get; init; }
        public int BufferbloatDeltaMs { get; init; }
        public string BufferbloatGrade { get; init; } = "B";
        public DateTime TestedUtc { get; init; } = DateTime.UtcNow;
    }

    public sealed class MultiHopPingResult
    {
        public string RouterHopIp { get; init; } = "";
        public int RouterHopMs { get; init; }
        public string IspHopIp { get; init; } = "";
        public int IspHopMs { get; init; }
        public string TargetIp { get; init; } = "";
        public int TargetMs { get; init; }
        public string Verdict { get; init; } = "";
    }

    public sealed class TrafficSlotSample
    {
        public double GamingBps { get; init; }
        public double VoipBps { get; init; }
        public double StreamingBps { get; init; }
        public double BrowserBps { get; init; }
        public double CloudUpdatesBps { get; init; }
        public double MailRemoteBps { get; init; }
        public double P2pDownloadBps { get; init; }
        public double SystemOtherBps { get; init; }
        public double TotalBps => GamingBps + VoipBps + StreamingBps + BrowserBps + CloudUpdatesBps + MailRemoteBps + P2pDownloadBps + SystemOtherBps;
        public string TopGamingApp { get; init; } = "";
        public string TopVoipApp { get; init; } = "";
        public string TopStreamingApp { get; init; } = "";
        public string TopBrowserApp { get; init; } = "";
        public string TopCloudApp { get; init; } = "";
        public string TopP2pApp { get; init; } = "";
    }

    public sealed class PingStatsSnapshot
    {
        public int Sent { get; init; }
        public int Received { get; init; }
        public int Lost => Math.Max(0, Sent - Received);
        public int ReplyPercent => Sent > 0 ? (int)Math.Round(Received * 100.0 / Sent) : 100;
        public int LastMs { get; init; }
        public int MinMs { get; init; }
        public int AvgMs { get; init; }
        public int P95Ms { get; init; }
        public int MaxMs { get; init; }
        public int JitterMs { get; init; }
        public int VarianceMs { get; init; }
        public int Outages1 { get; init; }
        public int Outages2To4 { get; init; }
        public int Outages5Plus { get; init; }
        public int CurrentOutageStreak { get; init; }
        public int LongestOutageStreak { get; init; }
    }

    public sealed class AdapterConnectionOverview
    {
        public string AdapterId { get; init; } = "";
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";
        public string KindLabel { get; init; } = "";
        public string StatusText { get; init; } = "Disconnected";
        public string Ipv4Address { get; init; } = "-";
        public string Ipv6Address { get; init; } = "-";
        public string GatewayAddress { get; init; } = "-";
        public string DnsServers { get; init; } = "-";
        public string LinkSpeedLabel { get; init; } = "-";
        public string MacAddress { get; init; } = "-";
        public int MtuBytes { get; init; } = 1500;
        public bool DhcpEnabled { get; init; }
    }

    public sealed class TraceHopEntry
    {
        public int HopNumber { get; init; }
        public string IpAddress { get; init; } = "*";
        public int LatencyMs { get; init; }
        public bool Responded { get; init; }
    }

    public sealed class GameServerPingEntry
    {
        public string Region { get; init; } = "";
        public string Name { get; init; } = "";
        public string Host { get; init; } = "";
        public int LatencyMs { get; init; }
        public bool Reachable { get; init; }
    }

    public sealed class DnsLeakCheckResult
    {
        public string ActiveAdapterDns { get; init; } = "-";
        public string ObservedResolverIp { get; init; } = "-";
        public string ResolverOrgHint { get; init; } = "";
        public bool IsLeakingToIsp { get; init; }
        public string Summary { get; init; } = "";
    }

    public sealed class LanDeviceEntry
    {
        public string IpAddress { get; init; } = "";
        public string MacAddress { get; init; } = "";
        public string Vendor { get; init; } = "";
        public string HostName { get; init; } = "";
        public int LatencyMs { get; init; }
        public bool IsGateway { get; init; }
    }

    public sealed class DnsCacheEntry
    {
        public string Domain { get; init; } = "";
        public string RecordType { get; init; } = "";
        public string IpAddress { get; init; } = "";
        public int TtlSeconds { get; init; }
    }

    public sealed class VisualTraceHopEntry
    {
        public int HopNumber { get; init; }
        public string IpAddress { get; init; } = "*";
        public string HostName { get; init; } = "";
        public int MinMs { get; init; }
        public int AvgMs { get; init; }
        public int MaxMs { get; init; }
        public int LossPercent { get; init; }
    }

    public sealed class DualStackTestResult
    {
        public bool Ipv4Reachable { get; init; }
        public int Ipv4Ms { get; init; }
        public bool Ipv6Reachable { get; init; }
        public int Ipv6Ms { get; init; }
        public bool Port53Hijacked { get; init; }
        public string Summary { get; init; } = "";
    }

    public sealed class ProtocolTrafficBucket
    {
        public string ProtocolGroup { get; init; } = "";
        public long InboundBytes { get; init; }
        public long OutboundBytes { get; init; }
        public long TotalBytes => InboundBytes + OutboundBytes;
        public double SharePercent { get; init; }
    }

    public sealed class ConnectionTimelineEvent
    {
        public DateTime OpenedUtc { get; init; }
        public DateTime ClosedUtc { get; init; }
        public string AppName { get; init; } = "";
        public string Protocol { get; init; } = "";
        public string RemoteEndpoint { get; init; } = "";
        public NetZone Zone { get; init; }
        public double DurationSec => Math.Max(0, (ClosedUtc - OpenedUtc).TotalSeconds);
        public long BytesTotal { get; init; }
    }

    public sealed class GameSessionScorecard
    {
        public string GameName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public DateTime StartedUtc { get; init; }
        public DateTime EndedUtc { get; init; }
        public double DurationMinutes { get; init; }
        public int MinPingMs { get; init; }
        public int AvgPingMs { get; init; }
        public int P95PingMs { get; init; }
        public double LossPercent { get; init; }
        public int OutageCount { get; init; }
        public string TopBgApp { get; init; } = "";
    }

    public sealed class FirewallAuditEntry
    {
        public string RuleName { get; init; } = "";
        public string Direction { get; init; } = "";
        public string Action { get; init; } = "";
        public string Program { get; init; } = "";
        public string IssueType { get; init; } = "";
    }
}
