using System;
using System.Collections.Generic;
using System.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public enum TrafficSlotCategory
    {
        Gaming,
        VoIP,
        Streaming,
        Browser,
        P2pDownload,
        SystemOther
    }

    public static class TrafficAnalysisSlotService
    {
        public static TrafficSlotCategory ClassifyApp(AppNetworkEntry app)
        {
            string name = (app.AppName ?? "").ToLowerInvariant();
            if (name.Contains("steam") || name.Contains("epic") || name.Contains("riot") ||
                name.Contains("valorant") || name.Contains("cs2") || name.Contains("fortnite") ||
                name.Contains("roblox") || name.Contains("battle.net") ||
                app.Connections.Any(c => c.RemotePort is >= 27000 and <= 27050 || c.RemotePort is >= 7000 and <= 9000 && c.Protocol == "UDP"))
            {
                return TrafficSlotCategory.Gaming;
            }

            if (name.Contains("discord") || name.Contains("teams") || name.Contains("zoom") ||
                name.Contains("skype") || name.Contains("telegram") ||
                app.Connections.Any(c => c.RemotePort is 3478 or 3479 or 5060 || c.RemotePort is >= 50000 and <= 50050))
            {
                return TrafficSlotCategory.VoIP;
            }

            if (name.Contains("obs") || name.Contains("vlc") || name.Contains("spotify") || name.Contains("netflix"))
            {
                return TrafficSlotCategory.Streaming;
            }

            if (name.Contains("qbittorrent") || name.Contains("utorrent") || name.Contains("idm") ||
                name.Contains("aria2") || name.Contains("wget") || name.Contains("curl"))
            {
                return TrafficSlotCategory.P2pDownload;
            }

            if (name.Contains("chrome") || name.Contains("msedge") || name.Contains("brave") ||
                name.Contains("firefox") || name.Contains("opera") || name.Contains("vivaldi"))
            {
                return TrafficSlotCategory.Browser;
            }

            return TrafficSlotCategory.SystemOther;
        }

        public static TrafficSlotSample ComputeSnapshot(IReadOnlyList<AppNetworkEntry> apps)
        {
            double gaming = 0, voip = 0, stream = 0, browser = 0, p2p = 0, sys = 0;
            foreach (var app in apps)
            {
                double bps = app.TotalBytesPerSec;
                if (bps <= 0) continue;
                switch (ClassifyApp(app))
                {
                    case TrafficSlotCategory.Gaming: gaming += bps; break;
                    case TrafficSlotCategory.VoIP: voip += bps; break;
                    case TrafficSlotCategory.Streaming: stream += bps; break;
                    case TrafficSlotCategory.Browser: browser += bps; break;
                    case TrafficSlotCategory.P2pDownload: p2p += bps; break;
                    default: sys += bps; break;
                }
            }

            return new TrafficSlotSample
            {
                GamingBps = gaming,
                VoipBps = voip,
                StreamingBps = stream,
                BrowserBps = browser,
                P2pDownloadBps = p2p,
                SystemOtherBps = sys
            };
        }
    }
}
