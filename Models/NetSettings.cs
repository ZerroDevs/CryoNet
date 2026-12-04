using System;
using System.Collections.Generic;

namespace CryoNet.Models
{
    public enum NetRuleAction
    {
        Allow,
        Block,
        Ask
    }

    public enum NetPriorityLevel
    {
        Normal = 0,
        High = 1,
        Low = 2,
        Highest = 3,
        Lowest = 4
    }

    public enum KeyboardLedMode
    {
        Off,
        Ping,
        Speed,
        Connections
    }

    public enum NetRuleDirection
    {
        Both,
        Outbound,
        Inbound
    }

    public enum NetZone
    {
        Any,
        Internet,
        LocalNetwork
    }

    public enum RateUnitMode
    {
        Auto,
        Bytes,
        Kilobytes,
        Megabytes
    }

    public enum QuotaPeriod
    {
        Session,
        Daily,
        Monthly
    }

    public enum QuotaAction
    {
        Notify,
        Block,
        Limit
    }

    public enum HotspotMode
    {
        WifiHotspot,
        WiredRouter
    }

    public enum HotspotBand
    {
        Auto,
        TwoFourGhz,
        FiveGhz
    }

    public enum ShapingProfile
    {
        Balanced,
        Gaming,
        Streaming,
        MaxDownload
    }

    public enum HudSkin
    {
        Compact,
        Detailed,
        Gamer
    }

    public enum TrayBadgeMode
    {
        SpeedDualRow,
        SpeedDualRowDark,
        ActivityBars,
        MiniSparkline,
        LivePingMs,
        ClassicIcon
    }

    public enum TrayLeftClickAction
    {
        QuickFlyout,
        OpenMainWindow,
        ToggleMiniDock
    }

    public enum TcpTuningProfile
    {
        Balanced,
        Gaming,
        Throughput,
        Default
    }

    public sealed class AppNetworkRule
    {
        public string ExePath { get; set; } = "";
        public string AppName { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public NetRuleAction Action { get; set; } = NetRuleAction.Allow;
        public NetPriorityLevel Priority { get; set; } = NetPriorityLevel.Normal;
        public NetRuleDirection Direction { get; set; } = NetRuleDirection.Both;
        public NetZone Zone { get; set; } = NetZone.Any;
        public int ThrottleKbps { get; set; }
        public int UploadThrottleKbps { get; set; }
        public string Sha256Hash { get; set; } = "";
        public bool EnforceHashGuard { get; set; }
        public bool IsTemporary { get; set; }
        public DateTime? ExpiresUtc { get; set; }
        public string Note { get; set; } = "";
    }

    public sealed class CustomFilterRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public string ExePattern { get; set; } = "*";
        public string Domains { get; set; } = ""; // comma-separated hostnames, e.g. telemetry.example.com
        public string IpRanges { get; set; } = ""; // comma-separated IPs/CIDR, e.g. 1.2.3.4,10.0.0.0/8
        public string Ports { get; set; } = ""; // comma-separated ports/ranges, e.g. 80,443,8000-8080
        public string Protocol { get; set; } = "Any"; // Any, TCP, UDP
        public NetZone Zone { get; set; } = NetZone.Any;
        public NetRuleDirection Direction { get; set; } = NetRuleDirection.Both;
        public NetRuleAction Action { get; set; } = NetRuleAction.Allow;
        public NetPriorityLevel Priority { get; set; } = NetPriorityLevel.Normal;
        public int DownloadLimitKbps { get; set; }
        public int UploadLimitKbps { get; set; }
        public string Note { get; set; } = "";
    }

    public sealed class RuleScheduleEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public string TargetExePath { get; set; } = "";
        public string TargetAppName { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public bool ActiveNow { get; set; }
        public string DaysCsv { get; set; } = "Daily"; // Daily or Mon,Tue,...
        public string StartTime { get; set; } = "22:00";
        public string StopTime { get; set; } = "06:00";
        public NetRuleAction ActiveAction { get; set; } = NetRuleAction.Block;
        public NetPriorityLevel ActivePriority { get; set; } = NetPriorityLevel.Normal;
        public int ActiveDownloadKbps { get; set; }
        public int ActiveUploadKbps { get; set; }
    }

    public sealed class QuotaRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string TargetExePath { get; set; } = "";
        public string TargetAppName { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public double LimitMb { get; set; } = 1024;
        public int LimitMinutes { get; set; } = 0; // 0 = volume only; >0 = online time budget
        public QuotaPeriod Period { get; set; } = QuotaPeriod.Daily;
        public QuotaAction ActionOnReach { get; set; } = QuotaAction.Notify;
        public int ThrottleKbpsOnReach { get; set; } = 128;
        public long UsedBytes { get; set; }
        public double UsedMinutes { get; set; }
        public string LastResetIso { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd");
        public bool Triggered { get; set; }
    }

    public sealed class NetPortPresetRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public string Protocol { get; set; } = "Any"; // Any, TCP, UDP
        public string PortSpec { get; set; } = ""; // e.g. 80,443,1000:1010
        public NetPriorityLevel Priority { get; set; } = NetPriorityLevel.High;
        public bool Enabled { get; set; } = true;
    }

    public sealed class IpBlocklistSource
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public string FilePath { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public int EntryCount { get; set; }
    }

    public sealed class AdapterCalibrationEntry
    {
        public double DownloadKbps { get; set; }
        public double UploadKbps { get; set; }
        public int BaselinePingMs { get; set; }
        public string BufferbloatGrade { get; set; } = "--";
    }

    public sealed class HotspotClientRule
    {
        public string MacAddress { get; set; } = "";
        public string IpAddress { get; set; } = "";
        public string CustomName { get; set; } = "";
        public bool InternetAllowed { get; set; } = true;
        public bool GamingMode { get; set; } = false;
        public int DownloadLimitKbps { get; set; } = 0;
        public int UploadLimitKbps { get; set; } = 0;
        public DateTime? AccessExpiresUtc { get; set; }
        public long SessionQuotaMb { get; set; } = 0;
    }

    public sealed class NetworkLocationProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public string MatchKey { get; set; } = ""; // Wi-Fi SSID or Gateway MAC/IP
        public ShapingProfile ShapingProfile { get; set; } = ShapingProfile.Balanced;
        public bool EnableAskMode { get; set; } = false;
        public bool BlockLocalNetworkShares { get; set; } = false;
        public string DnsPresetId { get; set; } = "";
        public bool Enabled { get; set; } = true;
    }

    public sealed class AppAutomationBundle
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "";
        public string TriggerProcess { get; set; } = ""; // e.g. obs64, cs2, zoom
        public string BoostExesCsv { get; set; } = "";   // e.g. obs64,discord
        public string CapExesCsv { get; set; } = "";     // e.g. steam,onedrive
        public int CapKbps { get; set; } = 250;
        public bool Enabled { get; set; } = true;
    }

    public sealed class NetSettings
    {
        public string Theme { get; set; } = "Nord"; // Nord, Dark, CryoTray, CryoUtils, Midnight, WarmPaper, Light, System
        public string AccentPreset { get; set; } = "CryoBlue";
        public string BorderColorPreset { get; set; } = "CryoBlue"; // CryoBlue, Copper, Cyan, Emerald, Violet, Crimson
        public string Language { get; set; } = "English"; // English or العربية
        public string SelectedAdapterId { get; set; } = "";
        public string PingTarget { get; set; } = "1.1.1.1";
        public bool DynamicTrayIcon { get; set; } = true;
        public bool OverlayEnabled { get; set; } = true;
        public bool OverlayClickThrough { get; set; } = false;
        public bool OverlayShowPing { get; set; } = true;
        public double OverlayOpacity { get; set; } = 0.92;
        public double? OverlayLeft { get; set; }
        public double? OverlayTop { get; set; }
        public string OverlayHotkeyModifiers { get; set; } = "Ctrl+Alt";
        public string OverlayHotkeyKey { get; set; } = "N";
        public string CustomDnsPrimary { get; set; } = "1.1.1.2";
        public string CustomDnsSecondary { get; set; } = "1.0.0.2";

        // Global traffic controls & security
        public bool GlobalBlockerEnabled { get; set; } = true;
        public bool GlobalLimiterEnabled { get; set; } = true;
        public bool GlobalPriorityEnabled { get; set; } = true;
        public bool BlockerAskMode { get; set; } = false;
        public RateUnitMode RateUnitMode { get; set; } = RateUnitMode.Auto;
        public int GlobalDownloadLimitKbps { get; set; }
        public int GlobalUploadLimitKbps { get; set; }
        public string PermissionsPinHash { get; set; } = "";
        public bool RemoteAdminEnabled { get; set; } = false;
        public int RemoteAdminPort { get; set; } = 9845;
        public string RemoteAdminToken { get; set; } = "";

        // Traffic Shaping & Diagnostics toggles
        public ShapingProfile ActiveShapingProfile { get; set; } = ShapingProfile.Balanced;
        public HudSkin HudSkin { get; set; } = HudSkin.Compact;
        public TcpTuningProfile TcpProfile { get; set; } = TcpTuningProfile.Balanced;
        public bool FavorPingMode { get; set; } = false;
        public bool ForegroundBoostEnabled { get; set; } = false;
        public bool AutoDnsRefreshEnabled { get; set; } = false;
        public bool OverlayHideOnFullscreen { get; set; } = true;
        public bool OverlayAutoClickThrough { get; set; } = false;
        public bool NetTalkEnabled { get; set; } = false;
        public int NetTalkPort { get; set; } = 889;
        public KeyboardLedMode KeyboardLedMode { get; set; } = KeyboardLedMode.Off;

        // Line Calibration & Bufferbloat
        public double CalibratedDownloadKbps { get; set; }
        public double CalibratedUploadKbps { get; set; }
        public int CalibratedBaselinePingMs { get; set; }
        public Dictionary<string, AdapterCalibrationEntry> AdapterCalibrations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public string BufferbloatGrade { get; set; } = "";
        public int FavorPingCapPercent { get; set; } = 80;

        // Memory Trim & Self-Updater
        public bool AutoTrimRam { get; set; } = true;
        public string UpdateChannel { get; set; } = "Stable"; // Stable or Beta
        public bool AutoCheckUpdates { get; set; } = true;
        public bool AutoInstallUpdates { get; set; } = false;
        public bool SaveRollbackOnUpdate { get; set; } = true;
        public DateTime? LastUpdateCheckUtc { get; set; }
        public string LastUpdateOutcome { get; set; } = "";
        public string LastUpdateVersion { get; set; } = "";
        public string LastUpdateDetail { get; set; } = "";

        public string OverlaySnapCorner { get; set; } = "Free"; // Free, TopLeft, TopRight, BottomRight
        public bool OverlayShowSparkline { get; set; } = true;
        public List<NetworkLocationProfile> NetworkProfiles { get; set; } = new();

        // Startup, Automation & Alert Notifications
        public bool StartWithWindows { get; set; } = false;
        public bool StartMinimized { get; set; } = true;
        public bool AutoGamingProfileEnabled { get; set; } = false;
        public bool AlertsEnabled { get; set; } = true;
        public bool AlertOnQuota { get; set; } = true;
        public bool AlertOnOutage { get; set; } = true;
        public bool AlertOnHotspotJoin { get; set; } = true;
        public bool AlertOnUpdate { get; set; } = true;
        public List<string> CustomPingTargets { get; set; } = new();

        // Security, Kill-Switch, Hosts, Packet RX, ISP Cap, Gaming & Dock Modes
        public bool KillSwitchActive { get; set; } = false;
        public bool VpnKillSwitchEnabled { get; set; } = false;
        public bool SuppressBgUpdatesInGame { get; set; } = false;
        public bool WinDivertEnabled { get; set; } = false;
        public bool HostsBlockerEnabled { get; set; } = false;
        public bool HostsBlockAds { get; set; } = true;
        public bool HostsBlockTelemetry { get; set; } = true;
        public List<string> CustomBlockedDomains { get; set; } = new();
        public double IspMonthlyCapGb { get; set; } = 0;
        public int IspBillingDay { get; set; } = 1;
        public TrayBadgeMode TrayBadgeMode { get; set; } = TrayBadgeMode.SpeedDualRow;
        public TrayLeftClickAction TrayLeftClickAction { get; set; } = TrayLeftClickAction.QuickFlyout;
        public bool MiniDockEnabled { get; set; } = false;
        public bool MiniDockRightSide { get; set; } = true;
        public Dictionary<string, string> LanDeviceAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> KnownLanMacs { get; set; } = new();

        // Smart Lag Shield & First-Seen Outbound Guard
        public bool SmartLagShieldEnabled { get; set; } = false;
        public int SmartLagShieldCapKbps { get; set; } = 250;
        public bool FirstSeenGuardEnabled { get; set; } = false;
        public HashSet<string> KnownSeenExes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        // Hotspot settings
        public bool HotspotAutoStartOnBoot { get; set; } = false;
        public string HotspotSsid { get; set; } = "CryoNet-Hotspot";
        public string HotspotPassword { get; set; } = "CryoNet2026";
        public HotspotBand HotspotBand { get; set; } = HotspotBand.Auto;
        public HotspotMode HotspotMode { get; set; } = HotspotMode.WifiHotspot;
        public string HotspotSourceAdapterId { get; set; } = "";
        public string HotspotDnsId { get; set; } = "adguard"; // adguard acts as ad-blocker
        public bool HotspotAdBlockEnabled { get; set; } = true;
        public bool HotspotGuestGuardEnabled { get; set; } = false;
        public int HotspotMaxClients { get; set; } = 8;
        public int HotspotGlobalCapKbps { get; set; } = 0;
        public bool TrayAlertsEnabled { get; set; } = true;

        public Dictionary<string, AppNetworkRule> AppRules { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<CustomFilterRule> CustomFilters { get; set; } = new();
        public List<RuleScheduleEntry> Schedules { get; set; } = new();
        public List<QuotaRule> Quotas { get; set; } = new();
        public List<NetPortPresetRule> PortPriorityRules { get; set; } = new();
        public List<IpBlocklistSource> IpBlocklists { get; set; } = new();
        public Dictionary<string, HotspotClientRule> HotspotClients { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<AppAutomationBundle> AutomationBundles { get; set; } = new();
        public bool WebhookAlertsEnabled { get; set; } = false;
        public string WebhookUrl { get; set; } = "";
        public string WebhookFormat { get; set; } = "Discord"; // Discord, Slack, Json
        public bool WebhookNotifyIspRestored { get; set; } = true;
        public bool WebhookNotifyLanIntruder { get; set; } = true;
        public bool LanIntruderAlertEnabled { get; set; } = true;
        public bool MicroDvrEnabled { get; set; } = true;
        public int MicroDvrThresholdMs { get; set; } = 100;
        public bool BurstGuardEnabled { get; set; } = false;
        public double BurstGuardThresholdMbps { get; set; } = 5.0;
        public bool NightlyMaxDlEnabled { get; set; } = false;
        public int NightlyMaxDlStartHour { get; set; } = 1;
        public int NightlyMaxDlEndHour { get; set; } = 7;
        public bool IspCapAutoThrottleEnabled { get; set; } = false;
        public bool SimpleUiMode { get; set; } = false;
        public bool AdaptiveBufferbloatEnabled { get; set; } = true;
        public string ConnectionMedium { get; set; } = "Auto"; // Auto, Fiber, PPPoE, Cable, WiFi, 5G
        public bool HasCompletedOnboarding { get; set; } = false;
        public bool SidebarCollapsed { get; set; } = false;
        public double MainWindowWidth { get; set; } = 980;
        public double MainWindowHeight { get; set; } = 680;
        public int AutopilotBeforeLoadedPingMs { get; set; }
        public int AutopilotAfterLoadedPingMs { get; set; }
        public string AutopilotBeforeGrade { get; set; } = "";
        public string AutopilotAfterGrade { get; set; } = "";
        public string AutopilotLastGainSummary { get; set; } = "";
        public List<string> CommandPaletteHistory { get; set; } = new();
    }
}
