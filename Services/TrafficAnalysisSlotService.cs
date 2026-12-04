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
        CloudUpdates,
        MailRemote,
        P2pDownload,
        SystemOther
    }

    public static class TrafficAnalysisSlotService
    {
        public static TrafficSlotCategory ClassifyApp(AppNetworkEntry app)
        {
            string name = (app.AppName ?? "").ToLowerInvariant();
            string exe = (app.ExePath ?? "").ToLowerInvariant();

            if (name.Contains("steam") || name.Contains("epic") || name.Contains("riot") ||
                name.Contains("valorant") || name.Contains("cs2") || name.Contains("fortnite") ||
                name.Contains("roblox") || name.Contains("battle.net") || name.Contains("minecraft") ||
                name.Contains("javaw") || name.Contains("league") || name.Contains("overwatch") ||
                name.Contains("apex") || name.Contains("eaapp") || name.Contains("ubisoft") ||
                app.Connections.Any(c => c.RemotePort is >= 27000 and <= 27050 ||
                                         c.RemotePort is 3074 or 25565 ||
                                         (c.RemotePort is >= 7000 and <= 9000 && c.Protocol == "UDP")))
            {
                return TrafficSlotCategory.Gaming;
            }

            if (name.Contains("discord") || name.Contains("teams") || name.Contains("zoom") ||
                name.Contains("skype") || name.Contains("telegram") || name.Contains("slack") ||
                name.Contains("whatsapp") || name.Contains("viber") ||
                app.Connections.Any(c => c.RemotePort is 3478 or 3479 or 5060 or 5061 ||
                                         c.RemotePort is >= 50000 and <= 50050))
            {
                return TrafficSlotCategory.VoIP;
            }

            if (name.Contains("obs") || name.Contains("vlc") || name.Contains("spotify") ||
                name.Contains("netflix") || name.Contains("twitch") || name.Contains("mpv") ||
                name.Contains("kodi") ||
                app.Connections.Any(c => c.RemotePort is 554 or 1935))
            {
                return TrafficSlotCategory.Streaming;
            }

            if (name.Contains("qbittorrent") || name.Contains("utorrent") || name.Contains("bittorrent") ||
                name.Contains("deluge") || name.Contains("transmission") || name.Contains("emule") ||
                name.Contains("idm") || name.Contains("aria2") || name.Contains("wget") || name.Contains("curl") ||
                app.Connections.Any(c => c.RemotePort is >= 6881 and <= 6889 || c.RemotePort is 20 or 21))
            {
                return TrafficSlotCategory.P2pDownload;
            }

            if (name.Contains("onedrive") || name.Contains("dropbox") || name.Contains("googledrive") ||
                name.Contains("uso") || name.Contains("wuauclt") || name.Contains("tiworker") ||
                name.Contains("trustedinstaller") || exe.Contains("deliveryoptimization"))
            {
                return TrafficSlotCategory.CloudUpdates;
            }

            if (name.Contains("outlook") || name.Contains("thunderbird") || name.Contains("mstsc") ||
                name.Contains("anydesk") || name.Contains("teamviewer") || name.Contains("putty") ||
                name.Contains("ssh") ||
                app.Connections.Any(c => c.RemotePort is 22 or 23 or 25 or 110 or 143 or 465 or 587 or 993 or 995 or 3389))
            {
                return TrafficSlotCategory.MailRemote;
            }

            if (name.Contains("chrome") || name.Contains("msedge") || name.Contains("brave") ||
                name.Contains("firefox") || name.Contains("opera") || name.Contains("vivaldi") ||
                name.Contains("zen") || name.Contains("arc"))
            {
                return TrafficSlotCategory.Browser;
            }

            return TrafficSlotCategory.SystemOther;
        }

        public static TrafficSlotSample ComputeSnapshot(IReadOnlyList<AppNetworkEntry> apps)
        {
            double gaming = 0, voip = 0, stream = 0, browser = 0, cloud = 0, mail = 0, p2p = 0, sys = 0;
            string topGame = "", topVoip = "", topStream = "", topBrowser = "", topCloud = "", topP2p = "";
            double maxGame = 0, maxVoip = 0, maxStream = 0, maxBrowser = 0, maxCloud = 0, maxP2p = 0;

            foreach (var app in apps)
            {
                double bps = app.TotalBytesPerSec;
                if (bps <= 0) continue;
                switch (ClassifyApp(app))
                {
                    case TrafficSlotCategory.Gaming:
                        gaming += bps;
                        if (bps > maxGame) { maxGame = bps; topGame = app.AppName; }
                        break;
                    case TrafficSlotCategory.VoIP:
                        voip += bps;
                        if (bps > maxVoip) { maxVoip = bps; topVoip = app.AppName; }
                        break;
                    case TrafficSlotCategory.Streaming:
                        stream += bps;
                        if (bps > maxStream) { maxStream = bps; topStream = app.AppName; }
                        break;
                    case TrafficSlotCategory.Browser:
                        browser += bps;
                        if (bps > maxBrowser) { maxBrowser = bps; topBrowser = app.AppName; }
                        break;
                    case TrafficSlotCategory.CloudUpdates:
                        cloud += bps;
                        if (bps > maxCloud) { maxCloud = bps; topCloud = app.AppName; }
                        break;
                    case TrafficSlotCategory.MailRemote:
                        mail += bps;
                        break;
                    case TrafficSlotCategory.P2pDownload:
                        p2p += bps;
                        if (bps > maxP2p) { maxP2p = bps; topP2p = app.AppName; }
                        break;
                    default:
                        sys += bps;
                        break;
                }
            }

            return new TrafficSlotSample
            {
                GamingBps = gaming,
                VoipBps = voip,
                StreamingBps = stream,
                BrowserBps = browser,
                CloudUpdatesBps = cloud,
                MailRemoteBps = mail,
                P2pDownloadBps = p2p,
                SystemOtherBps = sys,
                TopGamingApp = topGame,
                TopVoipApp = topVoip,
                TopStreamingApp = topStream,
                TopBrowserApp = topBrowser,
                TopCloudApp = topCloud,
                TopP2pApp = topP2p
            };
        }

        public static bool IsLikelyGameProcess(int pid, IReadOnlyList<AppNetworkEntry> apps)
        {
            if (pid <= 4) return false;
            var app = apps.FirstOrDefault(a => a.ProcessId == pid);
            if (app == null) return false;
            string name = (app.AppName ?? "").ToLowerInvariant();
            if (name is "steam" or "steamwebhelper" or "epicgameslauncher" or "riotclientservices" or "battle.net")
            {
                return false;
            }
            return ClassifyApp(app) == TrafficSlotCategory.Gaming;
        }
    }
}
