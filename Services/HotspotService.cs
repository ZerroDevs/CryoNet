using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CryoNet.Models;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace CryoNet.Services
{
    public sealed class HotspotActivityEntry
    {
        public DateTime Timestamp { get; init; } = DateTime.Now;
        public string Message { get; init; } = "";
        public string DisplayLine => $"[{Timestamp:HH:mm:ss}] {Message}";
    }

    /// <summary>
    /// Native Windows Hotspot, QR join code, connected client manager,
    /// per-device firewall/gaming control, and hotspot DNS/ad-blocker service.
    /// </summary>
    public static class HotspotService
    {
        public static bool IsSessionActive { get; private set; }
        public static HotspotRuntimeStatus LatestStatusSnapshot { get; private set; } = new();
        private static readonly object _activityLock = new();
        private static readonly List<HotspotActivityEntry> _activityLog = new();

        public static void RecordActivity(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            lock (_activityLock)
            {
                _activityLog.Insert(0, new HotspotActivityEntry { Timestamp = DateTime.Now, Message = message });
                if (_activityLog.Count > 20) _activityLog.RemoveRange(20, _activityLog.Count - 20);
            }
        }

        public static List<HotspotActivityEntry> GetActivitySnapshot()
        {
            lock (_activityLock) return _activityLog.ToList();
        }

        public static void ClearActivityLog()
        {
            lock (_activityLock) _activityLog.Clear();
        }
        private static readonly IReadOnlyDictionary<string, string> OuiVendors =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["A4-5E-60"] = "Sony / PlayStation",
                ["BC-60-A7"] = "Sony Interactive",
                ["F8-46-1C"] = "Sony",
                ["00-50-F2"] = "Microsoft Xbox",
                ["7C-ED-8D"] = "Microsoft",
                ["98-B6-E9"] = "Nintendo",
                ["00-17-F2"] = "Apple",
                ["A4-83-E7"] = "Apple",
                ["F0-18-98"] = "Apple",
                ["3C-22-FB"] = "Apple",
                ["00-1A-11"] = "Google",
                ["1C-5A-6B"] = "Samsung",
                ["8C-77-12"] = "Samsung",
                ["B0-72-BF"] = "Samsung",
                ["D4-3B-04"] = "Intel",
                ["00-21-6A"] = "Intel",
                ["F8-B1-56"] = "Dell",
                ["B0-83-FE"] = "Dell",
                ["50-C7-BF"] = "TP-Link",
                ["00-0C-29"] = "VMware"
            };

        private static DateTime? _startedUtc;

        public static string BuildWifiQrPayload(string ssid, string password)
        {
            static string Esc(string v) => (v ?? "")
                .Replace("\\", "\\\\")
                .Replace(";", "\\;")
                .Replace(",", "\\,")
                .Replace(":", "\\:");
            return string.IsNullOrEmpty(password)
                ? $"WIFI:T:nopass;S:{Esc(ssid)};;"
                : $"WIFI:T:WPA;S:{Esc(ssid)};P:{Esc(password)};;";
        }

        public static BitmapSource RenderWifiQrBitmap(string ssid, string password, int sizePx = 156)
        {
            string payload = BuildWifiQrPayload(ssid, password);
            var writer = new QRCodeWriter();
            var hints = new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 1 };
            BitMatrix matrix = writer.encode(payload, BarcodeFormat.QR_CODE, sizePx, sizePx, hints);

            int w = matrix.Width;
            int h = matrix.Height;
            byte[] pixels = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = (y * w + x) * 4;
                    bool black = matrix[x, y];
                    byte c = black ? (byte)0x14 : (byte)0xFF;
                    pixels[idx + 0] = c;
                    pixels[idx + 1] = c;
                    pixels[idx + 2] = c;
                    pixels[idx + 3] = 255;
                }
            }

            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
            bmp.Freeze();
            return bmp;
        }

        public static string LookupVendor(string macAddress)
        {
            if (string.IsNullOrWhiteSpace(macAddress)) return "Unknown";
            string norm = macAddress.Trim().Replace(':', '-').ToUpperInvariant();
            if (norm.Length >= 8 && OuiVendors.TryGetValue(norm[..8], out string? vendor))
            {
                return vendor;
            }
            return "Connected Device";
        }

        internal static bool IsRandomizedMac(string macAddress)
        {
            string norm = LanGuardAndDnsTailService.NormalizeMac(macAddress);
            return norm.Length >= 2
                && byte.TryParse(norm[..2], System.Globalization.NumberStyles.HexNumber, null, out byte firstOctet)
                && (firstOctet & 0x02) != 0;
        }

        public static async Task<HotspotRuntimeStatus> QueryStatusAsync()
        {
            return await Task.Run(() =>
            {
                string ps = @"
$ErrorActionPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Runtime.WindowsRuntime | Out-Null
[Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime] | Out-Null
[Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager, Windows.Networking.NetworkOperators, ContentType=WindowsRuntime] | Out-Null
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$profile = [Windows.Networking.Connectivity.NetworkInformation]::GetInternetConnectionProfile()
if (-not $profile) {
  @{ state='NoInternet'; ssid=''; pwd=''; count=0; max=8; src='' } | ConvertTo-Json -Compress
  exit 0
}
$mgr = [Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager]::CreateFromConnectionProfile($profile)
$cfg = $mgr.GetCurrentAccessPointConfiguration()
$tClients = @()
try {
  $tClients = @($mgr.GetTetheringClients() | ForEach-Object {
    $names = @()
    try {
      foreach ($hn in $_.HostNames) {
        foreach ($v in @($hn.DisplayName, $hn.CanonicalName, $hn.RawName)) {
          if ($v -and ($v -ine 'Unknown') -and ($names -notcontains $v)) { $names += $v }
        }
      }
    } catch {}
    @{ mac = $_.MacAddress; names = $names }
  })
} catch {}
@{
  state = $mgr.TetheringOperationalState.ToString()
  ssid = $cfg.Ssid
  pwd = $cfg.Passphrase
  count = [int]$mgr.ClientCount
  max = [int]$mgr.MaxClientCount
  src = $profile.ProfileName
  clients = $tClients
} | ConvertTo-Json -Compress -Depth 3
";
                string json = RunHiddenPowerShellCapture(ps);
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    var r = doc.RootElement;
                    string state = r.TryGetProperty("state", out var st) ? st.GetString() ?? "Off" : "Off";
                    bool running = state.Equals("On", StringComparison.OrdinalIgnoreCase);
                    if (running && !_startedUtc.HasValue) _startedUtc = DateTime.UtcNow;
                    if (!running) { _startedUtc = null; IsSessionActive = false; }

                    var tList = new List<(string Mac, string Host)>();
                    if (r.TryGetProperty("clients", out var clEl) && clEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in clEl.EnumerateArray())
                        {
                            string mac = item.TryGetProperty("mac", out var mEl) ? mEl.GetString() ?? "" : "";
                            string host = "";
                            string ipFallback = "";
                            if (item.TryGetProperty("names", out var namesEl) && namesEl.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var nEl in namesEl.EnumerateArray())
                                {
                                    string? cand = nEl.GetString()?.Trim();
                                    if (string.IsNullOrWhiteSpace(cand) || cand.Equals("Unknown", StringComparison.OrdinalIgnoreCase)) continue;
                                    if (IPAddress.TryParse(cand, out var parsedIp))
                                    {
                                        if (parsedIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && string.IsNullOrEmpty(ipFallback))
                                        {
                                            ipFallback = cand;
                                        }
                                        continue;
                                    }
                                    host = cand;
                                    break;
                                }
                            }
                            else if (item.TryGetProperty("host", out var hEl))
                            {
                                string cand = hEl.GetString()?.Trim() ?? "";
                                if (!cand.Equals("Unknown", StringComparison.OrdinalIgnoreCase)) host = cand;
                            }
                            if (string.IsNullOrEmpty(host) && !string.IsNullOrEmpty(ipFallback)) host = ipFallback;
                            if (!string.IsNullOrWhiteSpace(mac)) tList.Add((mac, host));
                        }
                    }

                    var status = new HotspotRuntimeStatus
                    {
                        IsRunning = running,
                        StateLabel = state,
                        Ssid = r.TryGetProperty("ssid", out var ss) ? ss.GetString() ?? "" : "",
                        Password = r.TryGetProperty("pwd", out var pw) ? pw.GetString() ?? "" : "",
                        ClientCount = r.TryGetProperty("count", out var ct) ? ct.GetInt32() : 0,
                        MaxClientCount = r.TryGetProperty("max", out var mx) ? mx.GetInt32() : 8,
                        SourceName = r.TryGetProperty("src", out var sr) ? sr.GetString() ?? "" : "",
                        Uptime = _startedUtc.HasValue ? DateTime.UtcNow - _startedUtc.Value : TimeSpan.Zero,
                        ConnectedClients = tList
                    };
                    LatestStatusSnapshot = status;
                    return status;
                }
                catch
                {
                    return new HotspotRuntimeStatus { StateLabel = "Unavailable" };
                }
            }).ConfigureAwait(false);
        }

        public static async Task<(bool Ok, string Message)> StartHotspotAsync(
            string ssid,
            string password,
            HotspotBand band,
            string hotspotDnsId,
            bool adBlockEnabled,
            Action<string>? onProgress = null)
        {
            if (string.IsNullOrWhiteSpace(ssid)) ssid = "CryoNet-Hotspot";
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            {
                return (false, "Password must be at least 8 characters.");
            }

            string bandName = band switch
            {
                HotspotBand.TwoFourGhz => "TwoPointFourGigahertz",
                HotspotBand.FiveGhz => "FiveGigahertz",
                _ => "Auto"
            };

            string safeSsid = ssid.Replace("'", "''");
            string safePwd = password.Replace("'", "''");
            string ps = $@"
$ErrorActionPreference = 'Stop'
try {{
    'STEP:Checking internet connection & Windows Runtime...|Preparing: Configure hotspot SSID & band'
    Add-Type -AssemblyName System.Runtime.WindowsRuntime | Out-Null
    [Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime] | Out-Null
    [Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager, Windows.Networking.NetworkOperators, ContentType=WindowsRuntime] | Out-Null
    $mAsTask1 = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {{ $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' }})[0]
    $mAsTask0 = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {{ $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' }})[0]

    $profile = [Windows.Networking.Connectivity.NetworkInformation]::GetInternetConnectionProfile()
    if (-not $profile) {{ throw 'No active internet connection to share.' }}
    $mgr = [Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager]::CreateFromConnectionProfile($profile)

    if ($mgr.TetheringOperationalState.ToString() -eq 'InTransition') {{
        'STEP:Waiting for previous hotspot transition to finish...|Preparing: Apply SSID & password'
        for ($i = 0; $i -lt 15 -and $mgr.TetheringOperationalState.ToString() -eq 'InTransition'; $i++) {{
            Start-Sleep -Milliseconds 300
        }}
    }}
    if ($mgr.TetheringOperationalState.ToString() -eq 'On') {{
        'STEP:Stopping previous hotspot session...|Preparing: Reconfigure SSID & password'
        $opPreStop = $mgr.StopTetheringAsync()
        $mAsTask1.MakeGenericMethod([Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult]).Invoke($null, @($opPreStop)).GetAwaiter().GetResult() | Out-Null
        for ($i = 0; $i -lt 12 -and $mgr.TetheringOperationalState.ToString() -ne 'Off'; $i++) {{
            Start-Sleep -Milliseconds 250
        }}
    }}

    'STEP:Configuring SSID, password & band ({bandName})...|Preparing: Start Wi-Fi Direct access point'
    $cfg = $mgr.GetCurrentAccessPointConfiguration()
    $cfg.Ssid = '{safeSsid}'
    $cfg.Passphrase = '{safePwd}'
    $cfg.Band = [Windows.Networking.NetworkOperators.TetheringWiFiBand]::{bandName}
    $opCfg = $mgr.ConfigureAccessPointAsync($cfg)
    $mAsTask0.Invoke($null, @($opCfg)).GetAwaiter().GetResult()

    'STEP:Starting Wi-Fi Direct access point...|Preparing: Apply DNS filter & refresh devices'
    $opStart = $mgr.StartTetheringAsync()
    $res = $mAsTask1.MakeGenericMethod([Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult]).Invoke($null, @($opStart)).GetAwaiter().GetResult()
    if ($res.Status.ToString() -ne 'Success') {{
        'STEP:Retrying access point startup...|Preparing: Apply DNS filter & refresh devices'
        Start-Sleep -Milliseconds 800
        $opStart2 = $mgr.StartTetheringAsync()
        $res = $mAsTask1.MakeGenericMethod([Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult]).Invoke($null, @($opStart2)).GetAwaiter().GetResult()
    }}
    if ($res.Status.ToString() -eq 'Success') {{
        'Success'
    }} else {{
        ""$($res.Status): $($res.AdditionalErrorMessage)""
    }}
}} catch {{
    ""ERR: $($_.Exception.Message)""
}}
";
            return await Task.Run(() =>
            {
                string lastResult = "";
                string res = RunHiddenPowerShellCapture(ps, line =>
                {
                    if (line.StartsWith("STEP:", StringComparison.Ordinal))
                    {
                        onProgress?.Invoke(line["STEP:".Length..]);
                    }
                    else if (!string.IsNullOrWhiteSpace(line))
                    {
                        lastResult = line;
                    }
                });
                string finalOut = string.IsNullOrWhiteSpace(lastResult) ? res : lastResult;
                bool ok = finalOut.Contains("Success", StringComparison.OrdinalIgnoreCase);
                if (ok)
                {
                    IsSessionActive = true;
                    _startedUtc = DateTime.UtcNow;
                    string effectiveDnsId = adBlockEnabled ? "adguard" : (string.IsNullOrWhiteSpace(hotspotDnsId) ? "dhcp" : hotspotDnsId);
                    if (effectiveDnsId.Equals("dhcp", StringComparison.OrdinalIgnoreCase))
                    {
                        onProgress?.Invoke("Setting Wi-Fi Direct DNS to ISP Default (DHCP)...|Preparing: Refresh hotspot status & device list");
                        FirewallAndQosService.RunElevatedPowerShell(
                            "Get-NetAdapter | Where-Object { $_.InterfaceDescription -like '*Wi-Fi Direct*' } | ForEach-Object { netsh interface ipv4 set dns name=\"$($_.Name)\" dhcp } > $null 2>&1");
                    }
                    else
                    {
                        var dns = DnsService.Presets.FirstOrDefault(p => string.Equals(p.Id, effectiveDnsId, StringComparison.OrdinalIgnoreCase));
                        if (dns != null && !string.IsNullOrEmpty(dns.Primary))
                        {
                            onProgress?.Invoke($"Applying {dns.Name} DNS to Wi-Fi Direct adapter...|Preparing: Refresh hotspot status & device list");
                            FirewallAndQosService.RunElevatedPowerShell(
                                $"Get-NetAdapter | Where-Object {{ $_.InterfaceDescription -like '*Wi-Fi Direct*' }} | ForEach-Object {{ netsh interface ipv4 set dns name=\"$($_.Name)\" static {dns.Primary} primary; if ('{dns.Secondary}') {{ netsh interface ipv4 add dns name=\"$($_.Name)\" {dns.Secondary} index=2 }} }} > $null 2>&1");
                        }
                    }
                    RecordActivity($"Hotspot started ({ssid}, {bandName})");
                    onProgress?.Invoke("Finalizing startup & loading device list...|Hotspot active");
                }
                return (ok, ok ? "Hotspot active" : (string.IsNullOrWhiteSpace(finalOut) ? "Failed to start hotspot" : finalOut.Trim()));
            }).ConfigureAwait(false);
        }

        public static async Task<bool> StopHotspotAsync(Action<string>? onProgress = null)
        {
            onProgress?.Invoke("Stopping per-device WinDivert shaper...|Preparing: Shut down Windows Mobile Hotspot");
            HotspotForwardShaper.Instance.Stop();

            string ps = @"
$ErrorActionPreference = 'SilentlyContinue'
'STEP:Sending stop request to Windows Mobile Hotspot...|Preparing: Wait for Wi-Fi Direct adapter to turn off'
Add-Type -AssemblyName System.Runtime.WindowsRuntime | Out-Null
[Windows.Networking.Connectivity.NetworkInformation, Windows.Networking.Connectivity, ContentType=WindowsRuntime] | Out-Null
[Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager, Windows.Networking.NetworkOperators, ContentType=WindowsRuntime] | Out-Null
$mAsTask1 = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
$profile = [Windows.Networking.Connectivity.NetworkInformation]::GetInternetConnectionProfile()
if (-not $profile) { exit 1 }
$mgr = [Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager]::CreateFromConnectionProfile($profile)
if ($mgr.TetheringOperationalState.ToString() -eq 'Off') { 'Success'; exit 0 }
$opStop = $mgr.StopTetheringAsync()
$res = $mAsTask1.MakeGenericMethod([Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult]).Invoke($null, @($opStop)).GetAwaiter().GetResult()
'STEP:Waiting for Wi-Fi Direct adapter to power down...|Preparing: Clear session & refresh status'
for ($i = 0; $i -lt 12 -and $mgr.TetheringOperationalState.ToString() -ne 'Off'; $i++) {
    Start-Sleep -Milliseconds 250
}
$res.Status.ToString()
";
            return await Task.Run(() =>
            {
                string lastResult = "";
                string outStr = RunHiddenPowerShellCapture(ps, line =>
                {
                    if (line.StartsWith("STEP:", StringComparison.Ordinal))
                    {
                        onProgress?.Invoke(line["STEP:".Length..]);
                    }
                    else if (!string.IsNullOrWhiteSpace(line))
                    {
                        lastResult = line;
                    }
                });
                _startedUtc = null;
                IsSessionActive = false;
                LatestStatusSnapshot = new HotspotRuntimeStatus { StateLabel = "Off" };
                RecordActivity("Hotspot stopped");
                onProgress?.Invoke("Clearing session & refreshing hotspot status...|Hotspot stopped");
                string finalOut = string.IsNullOrWhiteSpace(lastResult) ? outStr : lastResult;
                return finalOut.Contains("Success", StringComparison.OrdinalIgnoreCase);
            }).ConfigureAwait(false);
        }

        public static List<HotspotClientInfo> GetConnectedClients(
            IReadOnlyDictionary<string, HotspotClientRule> savedRules,
            IReadOnlyList<(string Mac, string Host)>? winrtClients = null)
        {
            var clients = new List<HotspotClientInfo>();
            string arpOut = "";
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "arp",
                    Arguments = "-a",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (proc != null)
                {
                    arpOut = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2000);
                    clients = ParseHotspotArpClients(arpOut, savedRules);
                }
            }
            catch { }

            if (winrtClients != null && winrtClients.Count > 0)
            {
                // Build global MAC -> IP lookup from full ARP table (handles non-192.168.137.x ICS subnets)
                var arpMacToIp = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string raw in arpOut.Split('\n'))
                {
                    var parts = raw.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 3 && parts[2].Equals("dynamic", StringComparison.OrdinalIgnoreCase))
                    {
                        string norm = LanGuardAndDnsTailService.NormalizeMac(parts[1]);
                        if (norm.Length == 12 && !arpMacToIp.ContainsKey(norm)) arpMacToIp[norm] = parts[0];
                    }
                }

                var existingMacs = new HashSet<string>(clients.Select(c => LanGuardAndDnsTailService.NormalizeMac(c.MacAddress)), StringComparer.OrdinalIgnoreCase);
                foreach (var (rawMac, rawHost) in winrtClients)
                {
                    string norm = LanGuardAndDnsTailService.NormalizeMac(rawMac);
                    if (norm.Length != 12) continue;
                    string cleanHost = !string.IsNullOrWhiteSpace(rawHost)
                        && !rawHost.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                        && !IPAddress.TryParse(rawHost, out _)
                        ? rawHost.Trim()
                        : "";
                    string rawIp = IPAddress.TryParse(rawHost, out _) ? rawHost.Trim() : "";
                    string dashedMac = string.Join("-", Enumerable.Range(0, 6).Select(i => norm.Substring(i * 2, 2)));
                    if (existingMacs.Contains(norm))
                    {
                        int idx = clients.FindIndex(c => LanGuardAndDnsTailService.NormalizeMac(c.MacAddress) == norm);
                        if (idx >= 0 && !string.IsNullOrWhiteSpace(cleanHost) && clients[idx].HostName == clients[idx].IpAddress)
                        {
                            var old = clients[idx];
                            clients[idx] = new HotspotClientInfo
                            {
                                IpAddress = old.IpAddress,
                                MacAddress = old.MacAddress,
                                Vendor = old.Vendor,
                                HostName = cleanHost,
                                CustomName = old.CustomName,
                                InternetAllowed = old.InternetAllowed,
                                GamingMode = old.GamingMode
                            };
                        }
                        continue;
                    }
                    arpMacToIp.TryGetValue(norm, out string? ip);
                    string ipVal = !string.IsNullOrWhiteSpace(ip) ? ip : (!string.IsNullOrWhiteSpace(rawIp) ? rawIp : "Connected");
                    var rule = FindClientRule(savedRules, dashedMac, ipVal);
                    clients.Add(new HotspotClientInfo
                    {
                        IpAddress = ipVal,
                        MacAddress = dashedMac,
                        Vendor = LookupVendor(dashedMac),
                        HostName = !string.IsNullOrWhiteSpace(cleanHost) ? cleanHost : ipVal,
                        CustomName = rule?.CustomName ?? "",
                        InternetAllowed = rule?.InternetAllowed ?? true,
                        GamingMode = rule?.GamingMode ?? false
                    });
                    existingMacs.Add(norm);
                }
            }
            return clients;
        }

        public static async Task<List<HotspotClientInfo>> GetConnectedClientsAsync(
            IReadOnlyDictionary<string, HotspotClientRule> savedRules,
            IReadOnlyList<(string Mac, string Host)>? winrtClients = null)
        {
            var clients = await Task.Run(() => GetConnectedClients(savedRules, winrtClients)).ConfigureAwait(false);
            if (clients.Count == 0) return clients;

            var tasks = clients.Select(async (c, index) =>
            {
                bool needsName = string.IsNullOrWhiteSpace(c.HostName)
                    || c.HostName.Equals(c.IpAddress, StringComparison.OrdinalIgnoreCase)
                    || c.HostName.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                    || c.HostName.Equals("Connected", StringComparison.OrdinalIgnoreCase);
                if (!needsName || !IPAddress.TryParse(c.IpAddress, out _)) return;

                string resolved = NetworkMonitorService.GetCachedReverseDns(c.IpAddress);
                if (string.IsNullOrWhiteSpace(resolved) || resolved.Equals(c.IpAddress, StringComparison.OrdinalIgnoreCase))
                {
                    var mdnsTask = ResolveMdnsPtrAsync(c.IpAddress, 450);
                    var nbtTask = ResolveNetBiosNameAsync(c.IpAddress, 300);
                    var dnsTask = Task.Run(async () =>
                    {
                        try
                        {
                            var t = Dns.GetHostEntryAsync(c.IpAddress);
                            if (await Task.WhenAny(t, Task.Delay(450)).ConfigureAwait(false) == t)
                            {
                                return (await t.ConfigureAwait(false)).HostName ?? "";
                            }
                        }
                        catch { }
                        return "";
                    });

                    await Task.WhenAll(mdnsTask, nbtTask, dnsTask).ConfigureAwait(false);
                    foreach (string cand in new[] { mdnsTask.Result, nbtTask.Result, dnsTask.Result })
                    {
                        if (!string.IsNullOrWhiteSpace(cand)
                            && !cand.Equals(c.IpAddress, StringComparison.OrdinalIgnoreCase)
                            && !cand.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                        {
                            resolved = cand;
                            break;
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(resolved)
                    && !resolved.Equals(c.IpAddress, StringComparison.OrdinalIgnoreCase)
                    && !resolved.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                {
                    if (resolved.EndsWith(".mshome.net", StringComparison.OrdinalIgnoreCase))
                        resolved = resolved[..^".mshome.net".Length];
                    if (resolved.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
                        resolved = resolved[..^".local".Length];
                    clients[index] = new HotspotClientInfo
                    {
                        IpAddress = c.IpAddress,
                        MacAddress = c.MacAddress,
                        Vendor = c.Vendor,
                        HostName = resolved,
                        CustomName = c.CustomName,
                        InternetAllowed = c.InternetAllowed,
                        GamingMode = c.GamingMode
                    };
                }
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
            return clients;
        }

        private static async Task<string> ResolveMdnsPtrAsync(string ipAddress, int timeoutMs = 450)
        {
            if (!IPAddress.TryParse(ipAddress, out var targetIp) || targetIp.AddressFamily != AddressFamily.InterNetwork)
                return "";

            try
            {
                byte[] b = targetIp.GetAddressBytes();
                string ptrName = $"{b[3]}.{b[2]}.{b[1]}.{b[0]}.in-addr.arpa";
                byte[] query = BuildDnsPtrQuery(ptrName);

                using var udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.ReceiveTimeout = timeoutMs;
                // Send unicast directly to device port 5353 (iOS/macOS mDNSResponder answers unicast PTR)
                // and multicast 224.0.0.251:5353 as fallback
                await udp.SendAsync(query, query.Length, new IPEndPoint(targetIp, 5353)).ConfigureAwait(false);
                await udp.SendAsync(query, query.Length, new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353)).ConfigureAwait(false);

                using var cts = new System.Threading.CancellationTokenSource(timeoutMs);
                while (!cts.IsCancellationRequested)
                {
                    var res = await udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
                    string name = ParseMdnsPtrResponse(res.Buffer);
                    if (!string.IsNullOrWhiteSpace(name)) return name;
                }
            }
            catch { }
            return "";
        }

        private static byte[] BuildDnsPtrQuery(string domain)
        {
            var buf = new List<byte>
            {
                0x00, 0x00, // Transaction ID (0 for mDNS)
                0x00, 0x00, // Flags: standard query
                0x00, 0x01, // Questions: 1
                0x00, 0x00, // Answer RRs
                0x00, 0x00, // Authority RRs
                0x00, 0x00  // Additional RRs
            };
            foreach (string label in domain.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                byte[] lbl = Encoding.ASCII.GetBytes(label);
                buf.Add((byte)lbl.Length);
                buf.AddRange(lbl);
            }
            buf.Add(0x00); // root label
            buf.Add(0x00); buf.Add(0x0C); // Type PTR (12)
            buf.Add(0x80); buf.Add(0x01); // Class IN + unicast-response bit (QM/QU)
            return buf.ToArray();
        }

        internal static string ParseMdnsPtrResponse(byte[] pkt)
        {
            if (pkt == null || pkt.Length < 12) return "";
            int qdCount = (pkt[4] << 8) | pkt[5];
            int anCount = (pkt[6] << 8) | pkt[7];
            if (anCount <= 0) return "";

            int pos = 12;
            for (int q = 0; q < qdCount && pos < pkt.Length; q++)
            {
                if (!SkipDnsName(pkt, ref pos)) return "";
                pos += 4;
            }

            for (int a = 0; a < anCount && pos + 10 <= pkt.Length; a++)
            {
                if (!SkipDnsName(pkt, ref pos)) return "";
                if (pos + 10 > pkt.Length) break;
                int type = (pkt[pos] << 8) | pkt[pos + 1];
                int rdLen = (pkt[pos + 8] << 8) | pkt[pos + 9];
                pos += 10;
                if (pos + rdLen > pkt.Length) break;
                if (type == 12) // PTR
                {
                    int p = pos;
                    string name = ReadDnsName(pkt, ref p);
                    if (!string.IsNullOrWhiteSpace(name)) return name;
                }
                pos += rdLen;
            }
            return "";
        }

        private static bool SkipDnsName(byte[] pkt, ref int pos)
        {
            while (pos < pkt.Length)
            {
                byte len = pkt[pos];
                if (len == 0) { pos++; return true; }
                if ((len & 0xC0) == 0xC0) { pos += 2; return true; }
                pos += 1 + len;
            }
            return false;
        }

        private static string ReadDnsName(byte[] pkt, ref int pos)
        {
            var sb = new StringBuilder();
            int jumps = 0;
            int endPos = -1;
            int p = pos;
            while (p < pkt.Length && jumps++ < 16)
            {
                byte len = pkt[p];
                if (len == 0)
                {
                    if (endPos < 0) endPos = p + 1;
                    break;
                }
                if ((len & 0xC0) == 0xC0)
                {
                    if (p + 1 >= pkt.Length) break;
                    if (endPos < 0) endPos = p + 2;
                    p = ((len & 0x3F) << 8) | pkt[p + 1];
                    continue;
                }
                p++;
                if (p + len > pkt.Length) break;
                if (sb.Length > 0) sb.Append('.');
                sb.Append(Encoding.UTF8.GetString(pkt, p, len));
                p += len;
            }
            if (endPos >= 0) pos = endPos;
            return sb.ToString();
        }

        private static async Task<string> ResolveNetBiosNameAsync(string ipAddress, int timeoutMs = 300)
        {
            if (!IPAddress.TryParse(ipAddress, out var targetIp) || targetIp.AddressFamily != AddressFamily.InterNetwork)
                return "";

            try
            {
                // Standard NetBIOS Node Status (NBSTAT) wildcard query
                byte[] query = new byte[50];
                query[0] = 0x13; query[1] = 0x37; // TX ID
                query[5] = 0x01; // 1 question
                query[12] = 0x20; // length 32
                query[13] = (byte)'C'; query[14] = (byte)'K';
                for (int i = 15; i < 45; i++) query[i] = (byte)'A';
                query[47] = 0x21; // Type NBSTAT
                query[49] = 0x01; // Class IN

                using var udp = new UdpClient(AddressFamily.InterNetwork);
                await udp.SendAsync(query, query.Length, new IPEndPoint(targetIp, 137)).ConfigureAwait(false);
                using var cts = new System.Threading.CancellationTokenSource(timeoutMs);
                byte[] buf = (await udp.ReceiveAsync(cts.Token).ConfigureAwait(false)).Buffer;
                if (buf.Length < 57) return "";
                int numNames = buf[56];
                int off = 57;
                for (int i = 0; i < numNames && off + 18 <= buf.Length; i++)
                {
                    byte suffix = buf[off + 15];
                    ushort flags = (ushort)((buf[off + 16] << 8) | buf[off + 17]);
                    bool isGroup = (flags & 0x8000) != 0;
                    if (!isGroup && (suffix == 0x00 || suffix == 0x20))
                    {
                        string name = Encoding.ASCII.GetString(buf, off, 15).Trim();
                        if (!string.IsNullOrWhiteSpace(name)) return name;
                    }
                    off += 18;
                }
            }
            catch { }
            return "";
        }

        internal static List<HotspotClientInfo> ParseHotspotArpClients(
            string arpOutput,
            IReadOnlyDictionary<string, HotspotClientRule> savedRules)
        {
            var list = new List<HotspotClientInfo>();
            if (string.IsNullOrWhiteSpace(arpOutput)) return list;

            foreach (string raw in arpOutput.Split('\n'))
            {
                string line = raw.Trim();
                if (!line.StartsWith("192.168.137.", StringComparison.Ordinal)) continue;
                string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) continue;

                string ip = parts[0];
                string mac = parts[1];
                string type = parts[2];
                if (ip.EndsWith(".1", StringComparison.Ordinal) ||
                    ip.EndsWith(".255", StringComparison.Ordinal) ||
                    mac.Equals("ff-ff-ff-ff-ff-ff", StringComparison.OrdinalIgnoreCase) ||
                    !type.Equals("dynamic", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var rule = FindClientRule(savedRules, mac, ip);
                list.Add(new HotspotClientInfo
                {
                    IpAddress = ip,
                    MacAddress = mac.ToUpperInvariant(),
                    Vendor = LookupVendor(mac),
                    HostName = ip,
                    CustomName = rule?.CustomName ?? "",
                    InternetAllowed = rule?.InternetAllowed ?? true,
                    GamingMode = rule?.GamingMode ?? false
                });
            }

            return list;
        }

        public static HotspotClientRule? FindClientRule(
            IReadOnlyDictionary<string, HotspotClientRule>? savedRules,
            string macAddress,
            string ipAddress)
        {
            if (savedRules == null || savedRules.Count == 0) return null;
            string norm = LanGuardAndDnsTailService.NormalizeMac(macAddress);
            if (norm.Length == 12)
            {
                if (savedRules.TryGetValue(norm, out var byKey)) return byKey;
                foreach (var r in savedRules.Values)
                {
                    if (LanGuardAndDnsTailService.NormalizeMac(r.MacAddress) == norm) return r;
                }
            }
            if (!string.IsNullOrWhiteSpace(ipAddress) && savedRules.TryGetValue(ipAddress, out var byIp))
            {
                return byIp;
            }
            return null;
        }

        public static bool ApplyClientRule(HotspotClientRule rule)
        {
            if (string.IsNullOrWhiteSpace(rule.IpAddress)) return false;
            string safeIp = rule.IpAddress.Trim();
            string blockName = $"CryoNet_ClientBlock_{safeIp.Replace('.', '_')}";
            string gameName = $"CryoNet_ClientGame_{safeIp.Replace('.', '_')}";

            var sb = new StringBuilder();
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{blockName}\" > $null 2>&1");
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{gameName}\" > $null 2>&1");

            if (!rule.InternetAllowed)
            {
                sb.AppendLine($"netsh advfirewall firewall add rule name=\"{blockName}\" dir=in action=block remoteip={safeIp} enable=yes | Out-Null");
            }
            else if (rule.GamingMode)
            {
                // Allow gaming/NAT traversal ports (Xbox Live / PSN / Nintendo / UPnP) cleanly for console client
                sb.AppendLine($"netsh advfirewall firewall add rule name=\"{gameName}\" dir=in action=allow remoteip={safeIp} protocol=UDP enable=yes | Out-Null");
            }

            return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
        }

        public static List<HotspotClientRule> EnforceExpiredDeviceTimers(
            IDictionary<string, HotspotClientRule>? rules,
            DateTime? nowUtc = null)
        {
            var expired = new List<HotspotClientRule>();
            if (rules == null || rules.Count == 0) return expired;
            DateTime now = nowUtc ?? DateTime.UtcNow;
            foreach (var r in rules.Values)
            {
                if (r.AccessExpiresUtc.HasValue && r.AccessExpiresUtc.Value <= now)
                {
                    r.AccessExpiresUtc = null;
                    r.InternetAllowed = false;
                    expired.Add(r);
                    RecordActivity($"Timer expired — blocked {(!string.IsNullOrWhiteSpace(r.CustomName) ? r.CustomName : r.IpAddress)}");
                }
            }
            return expired;
        }

        public static (List<HotspotClientRule> NewlyBlocked, List<string> NewlyJoinedLabels) ApplyJoinPolicies(
            IReadOnlyList<HotspotClientInfo> clients,
            NetSettings settings,
            HashSet<string> knownSessionMacs)
        {
            var newlyBlocked = new List<HotspotClientRule>();
            var newlyJoined = new List<string>();
            if (clients == null || clients.Count == 0 || settings == null) return (newlyBlocked, newlyJoined);

            int maxAllowed = Math.Clamp(settings.HotspotMaxClients, 1, 12);
            int activeAllowed = clients.Count(c =>
            {
                string normC = LanGuardAndDnsTailService.NormalizeMac(c.MacAddress);
                string keyC = normC.Length == 12 ? normC : c.IpAddress;
                if (!knownSessionMacs.Contains(keyC)) return false;
                var r = FindClientRule(settings.HotspotClients, c.MacAddress, c.IpAddress);
                return r?.InternetAllowed ?? true;
            });

            foreach (var c in clients)
            {
                string norm = LanGuardAndDnsTailService.NormalizeMac(c.MacAddress);
                string key = norm.Length == 12 ? norm : c.IpAddress;
                if (string.IsNullOrWhiteSpace(key)) continue;

                bool firstSeenThisSession = knownSessionMacs.Add(key);
                if (!firstSeenThisSession) continue;

                string label = !string.IsNullOrWhiteSpace(c.CustomName) ? c.CustomName
                    : (!string.IsNullOrWhiteSpace(c.HostName) && c.HostName != c.IpAddress ? c.HostName : c.IpAddress);
                newlyJoined.Add(label);

                var existing = FindClientRule(settings.HotspotClients, c.MacAddress, c.IpAddress);
                bool shouldBlockForGuestGuard = settings.HotspotGuestGuardEnabled && existing == null;
                bool shouldBlockForMaxCap = (existing?.InternetAllowed ?? true) && activeAllowed >= maxAllowed;

                if (shouldBlockForGuestGuard || shouldBlockForMaxCap)
                {
                    var rule = existing ?? new HotspotClientRule
                    {
                        MacAddress = c.MacAddress,
                        IpAddress = c.IpAddress
                    };
                    rule.InternetAllowed = false;
                    if (!string.IsNullOrWhiteSpace(c.IpAddress) && c.IpAddress != "Connected") rule.IpAddress = c.IpAddress;
                    if (!string.IsNullOrWhiteSpace(c.MacAddress)) rule.MacAddress = c.MacAddress;
                    settings.HotspotClients[key] = rule;
                    c.InternetAllowed = false;
                    newlyBlocked.Add(rule);
                    RecordActivity($"Auto-blocked {label} ({(shouldBlockForGuestGuard ? "Guest Guard" : $"Max {maxAllowed} limit")})");
                    continue;
                }
                else if (existing?.InternetAllowed ?? true)
                {
                    activeAllowed++;
                }
                RecordActivity($"Device joined: {label} ({c.IpAddress})");
            }

            return (newlyBlocked, newlyJoined);
        }

        public static List<HotspotClientRule> EnforceDeviceDataQuotas(
            IDictionary<string, HotspotClientRule>? rules,
            IReadOnlyDictionary<string, (long DlBps, long UlBps, long SessionTotalBytes)>? trafficMap)
        {
            var exceeded = new List<HotspotClientRule>();
            if (rules == null || trafficMap == null || rules.Count == 0 || trafficMap.Count == 0) return exceeded;
            foreach (var r in rules.Values)
            {
                if (!r.InternetAllowed || r.SessionQuotaMb <= 0 || string.IsNullOrWhiteSpace(r.IpAddress)) continue;
                if (trafficMap.TryGetValue(r.IpAddress, out var tf) && tf.SessionTotalBytes >= r.SessionQuotaMb * 1024L * 1024L)
                {
                    r.InternetAllowed = false;
                    exceeded.Add(r);
                    RecordActivity($"Quota {r.SessionQuotaMb} MB reached — blocked {(!string.IsNullOrWhiteSpace(r.CustomName) ? r.CustomName : r.IpAddress)}");
                }
            }
            return exceeded;
        }

        public static Task<(bool Ok, string Message)> RepairIcsServiceAsync(Action<string>? onProgress = null) => Task.Run(() =>
        {
            onProgress?.Invoke("Stopping Windows SharedAccess service...|Preparing: Restart Mobile Hotspot Service (icssvc)");
            bool okStop = FirewallAndQosService.RunElevatedPowerShell("Stop-Service -Name 'SharedAccess' -Force -ErrorAction SilentlyContinue");
            if (!okStop) return (false, "ICS repair cancelled or requires Administrator elevation.");

            onProgress?.Invoke("Restarting Windows Mobile Hotspot Service (icssvc)...|Preparing: Start SharedAccess");
            FirewallAndQosService.RunElevatedPowerShell("Restart-Service -Name 'icssvc' -Force -ErrorAction SilentlyContinue");

            onProgress?.Invoke("Starting SharedAccess & refreshing Hotspot state...|ICS repair complete");
            bool okStart = FirewallAndQosService.RunElevatedPowerShell("Start-Service -Name 'SharedAccess' -ErrorAction SilentlyContinue");
            return okStart
                ? (true, "Windows ICS (SharedAccess + icssvc) restarted cleanly.")
                : (false, "ICS repair cancelled or requires Administrator elevation.");
        });

        public static async Task<List<LanDeviceEntry>> ScanLanDevicesAsync(string? adapterId = null)
        {
            var ov = await Task.Run(() => TcpTuningAndAdapterService.GetAdapterOverview(adapterId)).ConfigureAwait(false);
            if (!IPAddress.TryParse(ov.Ipv4Address, out var localIp)) return new List<LanDeviceEntry>();
            byte[] b = localIp.GetAddressBytes();
            string prefix = $"{b[0]}.{b[1]}.{b[2]}.";

            // Quick parallel ping sweep across /24 subnet to warm OS ARP table
            var sem = new System.Threading.SemaphoreSlim(48);
            var latencyMap = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
            var pingTasks = Enumerable.Range(1, 254).Select(async host =>
            {
                string ip = prefix + host;
                await sem.WaitAsync().ConfigureAwait(false);
                try
                {
                    using var p = new Ping();
                    var reply = await p.SendPingAsync(ip, 220).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success) latencyMap[ip] = (int)Math.Max(1, reply.RoundtripTime);
                }
                catch { }
                finally { sem.Release(); }
            });
            await Task.WhenAll(pingTasks).ConfigureAwait(false);

            string arpOut = "";
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "arp",
                    Arguments = "-a",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (proc != null)
                {
                    arpOut = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(2500);
                }
            }
            catch { }

            var list = ParseLanArpDevices(arpOut, prefix, ov.GatewayAddress, latencyMap);
            return list;
        }

        internal static List<LanDeviceEntry> ParseLanArpDevices(
            string arpOutput,
            string subnetPrefix,
            string gatewayIp,
            IReadOnlyDictionary<string, int>? latencies = null)
        {
            var devices = new List<LanDeviceEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in (arpOutput ?? "").Split('\n'))
            {
                var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) continue;
                string ip = parts[0];
                string mac = parts[1];
                string type = parts[2];
                if (!ip.StartsWith(subnetPrefix, StringComparison.OrdinalIgnoreCase) ||
                    ip.EndsWith(".255", StringComparison.Ordinal) ||
                    mac.Equals("ff-ff-ff-ff-ff-ff", StringComparison.OrdinalIgnoreCase) ||
                    !type.Equals("dynamic", StringComparison.OrdinalIgnoreCase) && !string.Equals(ip, gatewayIp, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!seen.Add(ip)) continue;

                int ms = latencies != null && latencies.TryGetValue(ip, out int lat) ? lat : 0;
                bool isGw = string.Equals(ip, gatewayIp, StringComparison.OrdinalIgnoreCase);
                string host = NetworkMonitorService.GetCachedReverseDns(ip);
                devices.Add(new LanDeviceEntry
                {
                    IpAddress = ip,
                    MacAddress = mac.ToUpperInvariant(),
                    Vendor = isGw ? $"Gateway · {LookupVendor(mac)}" : LookupVendor(mac),
                    HostName = host,
                    LatencyMs = ms,
                    IsGateway = isGw
                });
            }
            return devices
                .OrderByDescending(d => d.IsGateway)
                .ThenBy(d => d.IpAddress, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static byte[] BuildWakeOnLanPacket(string macAddress)
        {
            string hex = new string((macAddress ?? "").Where(Uri.IsHexDigit).ToArray());
            if (hex.Length != 12) throw new ArgumentException("Invalid MAC address.", nameof(macAddress));

            byte[] macBytes = Convert.FromHexString(hex);
            byte[] packet = new byte[6 + 16 * 6];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int i = 0; i < 16; i++)
            {
                Buffer.BlockCopy(macBytes, 0, packet, 6 + i * 6, 6);
            }
            return packet;
        }

        public static bool SendWakeOnLan(string macAddress)
        {
            try
            {
                byte[] magic = BuildWakeOnLanPacket(macAddress);
                using var udp = new System.Net.Sockets.UdpClient { EnableBroadcast = true };
                udp.Send(magic, magic.Length, new IPEndPoint(IPAddress.Broadcast, 9));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string RunHiddenPowerShellCapture(string script, Action<string>? onLine = null)
        {
            string temp = Path.Combine(Path.GetTempPath(), "CryoNet", $"hs_{Guid.NewGuid():N}.ps1");
            Directory.CreateDirectory(Path.GetDirectoryName(temp)!);
            File.WriteAllText(temp, script, Encoding.UTF8);
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{temp}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (proc == null) return "";
                var errTask = proc.StandardError.ReadToEndAsync();
                if (onLine != null)
                {
                    var sb = new StringBuilder();
                    proc.OutputDataReceived += (_, e) =>
                    {
                        if (e.Data == null) return;
                        sb.AppendLine(e.Data);
                        onLine(e.Data);
                    };
                    proc.BeginOutputReadLine();
                    proc.WaitForExit(15000);
                    string stdout = sb.ToString();
                    string stderr = "";
                    try { if (errTask.Wait(500)) stderr = errTask.Result; } catch { }
                    return string.IsNullOrWhiteSpace(stdout) ? stderr : stdout;
                }
                string outStr = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(15000);
                string errStr = "";
                try { if (errTask.Wait(500)) errStr = errTask.Result; } catch { }
                return string.IsNullOrWhiteSpace(outStr) ? errStr : outStr;
            }
            catch
            {
                return "";
            }
            finally
            {
                try { File.Delete(temp); } catch { }
            }
        }
    }
}
