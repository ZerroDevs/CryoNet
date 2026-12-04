using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class NetTalkService : IDisposable
    {
        private readonly ConcurrentDictionary<string, NetTalkPeer> _peers = new(StringComparer.OrdinalIgnoreCase);
        private UdpClient? _udp;
        private CancellationTokenSource? _cts;
        private int _port = 889;

        public bool IsRunning => _udp != null;

        public void Start(int port = 889)
        {
            if (IsRunning && _port == port) return;
            Stop();
            _port = port is >= 1024 and <= 65535 || port == 889 ? port : 889;

            try
            {
                _udp = new UdpClient();
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, _port));
                _udp.EnableBroadcast = true;
                _udp.Ttl = 1; // cFosSpeed net_talk TTL=1 local subnet only
                _cts = new CancellationTokenSource();
                _ = Task.Run(() => ReceiveLoopAsync(_udp, _cts.Token));
            }
            catch
            {
                Stop();
            }
        }

        public void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            try { _udp?.Close(); _udp?.Dispose(); } catch { }
            _cts = null;
            _udp = null;
            _peers.Clear();
        }

        public void BroadcastStatus(double downBps, double upBps, int pingMs, bool favorPing)
        {
            var udp = _udp;
            if (udp == null) return;
            try
            {
                byte[] payload = BuildPacketBytes(Environment.MachineName, downBps, upBps, pingMs, favorPing);
                udp.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, _port));
            }
            catch { }
        }

        internal static byte[] BuildPacketBytes(string machineName, double downBps, double upBps, int pingMs, bool favorPing)
        {
            string json = JsonSerializer.Serialize(new
            {
                m = machineName,
                d = Math.Round(downBps),
                u = Math.Round(upBps),
                p = pingMs,
                fp = favorPing
            });
            return Encoding.UTF8.GetBytes(json);
        }

        internal static NetTalkPeer? ParsePacket(byte[] data, string senderIp)
        {
            try
            {
                using var doc = JsonDocument.Parse(data);
                var root = doc.RootElement;
                string name = root.TryGetProperty("m", out var pm) ? (pm.GetString() ?? senderIp) : senderIp;
                double d = root.TryGetProperty("d", out var pd) ? pd.GetDouble() : 0;
                double u = root.TryGetProperty("u", out var pu) ? pu.GetDouble() : 0;
                int p = root.TryGetProperty("p", out var pp) ? pp.GetInt32() : 0;
                bool fp = root.TryGetProperty("fp", out var pfp) && pfp.GetBoolean();
                return new NetTalkPeer
                {
                    MachineName = name,
                    IpAddress = senderIp,
                    DownBps = d,
                    UpBps = u,
                    PingMs = p,
                    FavorPing = fp,
                    LastSeenUtc = DateTime.UtcNow
                };
            }
            catch
            {
                return null;
            }
        }

        private async Task ReceiveLoopAsync(UdpClient udp, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var res = await udp.ReceiveAsync(ct);
                    var peer = ParsePacket(res.Buffer, res.RemoteEndPoint.Address.ToString());
                    if (peer != null && !string.Equals(peer.MachineName, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
                    {
                        _peers[peer.MachineName] = peer;
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        public List<NetTalkPeer> GetActivePeers()
        {
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-12);
            foreach (var kv in _peers.ToArray())
            {
                if (kv.Value.LastSeenUtc < cutoff) _peers.TryRemove(kv.Key, out _);
            }
            return _peers.Values.OrderBy(p => p.MachineName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public void Dispose() => Stop();
    }
}
