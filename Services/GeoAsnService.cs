using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class GeoAsnService
    {
        private readonly record struct PrefixEntry(uint Network, uint Mask, string Badge);

        private static readonly PrefixEntry[] KnownPrefixes =
        {
            Build("1.1.1.0", 24, "US · Cloudflare"),
            Build("1.0.0.0", 24, "US · Cloudflare"),
            Build("104.16.0.0", 12, "US · Cloudflare"),
            Build("172.64.0.0", 13, "US · Cloudflare"),
            Build("162.158.0.0", 15, "US · Cloudflare"),
            Build("8.8.8.0", 24, "US · Google"),
            Build("8.8.4.0", 24, "US · Google"),
            Build("142.250.0.0", 15, "US · Google"),
            Build("172.217.0.0", 16, "US · Google"),
            Build("216.58.192.0", 19, "US · Google"),
            Build("9.9.9.0", 24, "CH · Quad9"),
            Build("94.140.14.0", 23, "CY · AdGuard"),
            Build("13.64.0.0", 11, "US · Microsoft"),
            Build("20.0.0.0", 11, "US · Microsoft"),
            Build("40.64.0.0", 10, "US · Microsoft"),
            Build("52.96.0.0", 12, "US · Microsoft"),
            Build("3.0.0.0", 8, "US · AWS"),
            Build("18.128.0.0", 9, "US · AWS"),
            Build("52.0.0.0", 11, "US · AWS"),
            Build("54.64.0.0", 10, "US · AWS"),
            Build("151.101.0.0", 16, "US · Fastly"),
            Build("199.232.0.0", 16, "US · Fastly"),
            Build("23.32.0.0", 11, "US · Akamai"),
            Build("104.64.0.0", 10, "US · Akamai"),
            Build("162.254.192.0", 21, "US · Valve/Steam"),
            Build("155.133.224.0", 19, "US · Valve/Steam"),
            Build("208.64.200.0", 22, "US · Valve/Steam"),
            Build("162.159.128.0", 17, "US · Discord"),
            Build("104.160.128.0", 18, "US · Riot Games"),
            Build("192.64.168.0", 21, "US · Riot Games"),
            Build("5.9.0.0", 16, "DE · Hetzner"),
            Build("78.46.0.0", 15, "DE · Hetzner"),
            Build("116.202.0.0", 15, "DE · Hetzner"),
            Build("135.181.0.0", 16, "FI · Hetzner"),
            Build("51.38.0.0", 16, "FR · OVH"),
            Build("51.68.0.0", 16, "FR · OVH"),
            Build("144.217.0.0", 16, "CA · OVH"),
            Build("104.131.0.0", 16, "US · DigitalOcean"),
            Build("159.89.0.0", 16, "US · DigitalOcean"),
            Build("157.240.0.0", 16, "US · Meta"),
            Build("185.60.216.0", 22, "IE · Meta"),
            Build("17.0.0.0", 8, "US · Apple"),
        };

        private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.OrdinalIgnoreCase);

        private static PrefixEntry Build(string cidrIp, int prefixLen, string badge)
        {
            uint ip = ToUInt32(IPAddress.Parse(cidrIp));
            uint mask = prefixLen == 0 ? 0u : uint.MaxValue << (32 - prefixLen);
            return new PrefixEntry(ip & mask, mask, badge);
        }

        private static uint ToUInt32(IPAddress addr)
        {
            byte[] b = addr.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        public static string ResolveBadge(string remoteIp, NetZone zone)
        {
            if (zone == NetZone.LocalNetwork) return "LAN";
            if (string.IsNullOrWhiteSpace(remoteIp)) return "";
            if (Cache.TryGetValue(remoteIp, out string? cached)) return cached;

            string resolved = "WAN";
            if (IPAddress.TryParse(remoteIp, out var ip))
            {
                if (IPAddress.IsLoopback(ip)) resolved = "LOCAL";
                else if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    uint val = ToUInt32(ip);
                    foreach (var entry in KnownPrefixes)
                    {
                        if ((val & entry.Mask) == entry.Network)
                        {
                            resolved = entry.Badge;
                            break;
                        }
                    }
                }
            }

            Cache[remoteIp] = resolved;
            return resolved;
        }
    }
}
