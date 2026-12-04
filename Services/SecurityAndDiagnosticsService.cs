using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class AppSignatureInfo
    {
        public bool IsSigned { get; init; }
        public bool IsTrusted { get; init; }
        public string SignerName { get; init; } = "Unsigned";
        public string BadgeText => IsTrusted ? $"Signed: {SignerName}" : (IsSigned ? $"Unverified: {SignerName}" : "Unsigned Executable");
    }

    public sealed class IpRdapInfo
    {
        public string IpAddress { get; init; } = "";
        public string NetworkName { get; init; } = "-";
        public string Organization { get; init; } = "-";
        public string Country { get; init; } = "-";
        public string Cidr { get; init; } = "";
        public string Summary { get; init; } = "";
    }

    public static class SecurityAndDiagnosticsService
    {
        private static readonly ConcurrentDictionary<string, AppSignatureInfo> SigCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, IpRdapInfo> RdapCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HttpClient RdapHttp = CreateRdapClient();
        private static readonly object CrashLock = new();

        public static string CrashLogPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CryoNet",
            "crash.log");

        private static HttpClient CreateRdapClient()
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = true };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CryoNet-Inspector/1.0");
            return client;
        }

        public static string ComputeFileSha256(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return "";
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                byte[] hash = System.Security.Cryptography.SHA256.HashData(stream);
                return Convert.ToHexString(hash).ToLowerInvariant();
            }
            catch
            {
                return "";
            }
        }

        public static (bool Tampered, string CurrentHash) EvaluateHashGuard(AppNetworkRule rule)
        {
            if (rule == null || string.IsNullOrWhiteSpace(rule.ExePath) || string.IsNullOrWhiteSpace(rule.Sha256Hash))
                return (false, "");

            string cur = ComputeFileSha256(rule.ExePath);
            if (string.IsNullOrEmpty(cur)) return (false, "");
            bool tampered = !string.Equals(cur, rule.Sha256Hash.Trim(), StringComparison.OrdinalIgnoreCase);
            return (tampered, cur);
        }

        public static AppSignatureInfo GetExecutableSignature(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath))
                return new AppSignatureInfo { SignerName = "Unknown" };

            return SigCache.GetOrAdd(exePath, EvaluateSignature);
        }

        private static AppSignatureInfo EvaluateSignature(string exePath)
        {
            try
            {
                if (!File.Exists(exePath))
                    return new AppSignatureInfo { SignerName = "File not found" };

                bool trusted = VerifyAuthenticodeTrust(exePath);
                string signer = ReadEmbeddedSignerCn(exePath);
                if (string.IsNullOrWhiteSpace(signer) && trusted)
                    signer = "Windows Catalog";

                return new AppSignatureInfo
                {
                    IsSigned = trusted || !string.IsNullOrWhiteSpace(signer),
                    IsTrusted = trusted,
                    SignerName = string.IsNullOrWhiteSpace(signer) ? "Unsigned" : signer
                };
            }
            catch
            {
                return new AppSignatureInfo { SignerName = "Unsigned" };
            }
        }

        public static async Task<IpRdapInfo> LookupIpRdapAsync(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || !IPAddress.TryParse(ip, out var addr))
            {
                return new IpRdapInfo { IpAddress = ip ?? "", Summary = "Invalid IP address" };
            }

            if (IPAddress.IsLoopback(addr) || IsPrivateOrLinkLocal(addr))
            {
                return new IpRdapInfo
                {
                    IpAddress = ip,
                    NetworkName = "LOCAL-NET",
                    Organization = "Local / Private Subnet",
                    Country = "LAN",
                    Summary = $"{ip} · Private / Local Network"
                };
            }

            if (RdapCache.TryGetValue(ip, out var cached)) return cached;

            try
            {
                string json = await RdapHttp.GetStringAsync($"https://rdap.arin.net/registry/ip/{Uri.EscapeDataString(ip)}").ConfigureAwait(false);
                var parsed = ParseRdapJson(json, ip);
                RdapCache[ip] = parsed;
                return parsed;
            }
            catch (Exception ex)
            {
                return new IpRdapInfo { IpAddress = ip, Summary = $"RDAP unavailable ({ex.Message})" };
            }
        }

        internal static IpRdapInfo ParseRdapJson(string json, string ip)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                string netName = root.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "-" : "-";
                string country = root.TryGetProperty("country", out var cEl) ? cEl.GetString() ?? "-" : "-";
                string cidr = "";
                if (root.TryGetProperty("cidr0_cidrs", out var cidrs) && cidrs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in cidrs.EnumerateArray())
                    {
                        if (item.TryGetProperty("v4prefix", out var v4) && item.TryGetProperty("length", out var len))
                        {
                            cidr = $"{v4.GetString()}/{len.GetInt32()}";
                            break;
                        }
                        if (item.TryGetProperty("v6prefix", out var v6) && item.TryGetProperty("length", out var v6len))
                        {
                            cidr = $"{v6.GetString()}/{v6len.GetInt32()}";
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(cidr) && root.TryGetProperty("handle", out var hEl))
                {
                    cidr = hEl.GetString() ?? "";
                }

                string org = ExtractEntityOrg(root);
                if (string.IsNullOrEmpty(org)) org = netName;

                string summary = $"{org} ({country})" + (string.IsNullOrEmpty(cidr) ? "" : $" · {cidr}");
                return new IpRdapInfo
                {
                    IpAddress = ip,
                    NetworkName = netName,
                    Organization = org,
                    Country = country,
                    Cidr = cidr,
                    Summary = summary
                };
            }
            catch
            {
                return new IpRdapInfo { IpAddress = ip, Summary = "RDAP parse error" };
            }
        }

        private static string ExtractEntityOrg(JsonElement root)
        {
            if (!root.TryGetProperty("entities", out var entities) || entities.ValueKind != JsonValueKind.Array)
                return "";

            foreach (var ent in entities.EnumerateArray())
            {
                if (ent.TryGetProperty("vcardArray", out var vcard) && vcard.ValueKind == JsonValueKind.Array && vcard.GetArrayLength() >= 2)
                {
                    foreach (var prop in vcard[1].EnumerateArray())
                    {
                        if (prop.ValueKind == JsonValueKind.Array && prop.GetArrayLength() >= 4 &&
                            prop[0].GetString() is "fn" or "org")
                        {
                            string? val = prop[3].ValueKind == JsonValueKind.String ? prop[3].GetString() : prop[3].ToString();
                            if (!string.IsNullOrWhiteSpace(val)) return val.Trim();
                        }
                    }
                }
            }
            return "";
        }

        private static bool IsPrivateOrLinkLocal(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
            {
                return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
            }
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        public static void LogUnhandledException(string source, Exception? ex)
        {
            if (ex == null) return;
            try
            {
                lock (CrashLock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
                    if (File.Exists(CrashLogPath) && new FileInfo(CrashLogPath).Length > 512 * 1024)
                    {
                        string backup = CrashLogPath + ".prev";
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(CrashLogPath, backup);
                    }
                    string entry = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC] {source}: {ex}\r\n{new string('-', 60)}\r\n";
                    File.AppendAllText(CrashLogPath, entry);
                }
            }
            catch { }
        }

        public static void CreateDiagnosticsBundle(
            string zipPath,
            NetSettings settings,
            TrafficHistoryAndStatsService? stats = null,
            string? selectedAdapterId = null)
        {
            if (string.IsNullOrWhiteSpace(zipPath))
                throw new ArgumentException("Diagnostics output path is required.", nameof(zipPath));

            string? dir = Path.GetDirectoryName(zipPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(zipPath)) File.Delete(zipPath);

            var ov = TcpTuningAndAdapterService.GetAdapterOverview(selectedAdapterId ?? settings.SelectedAdapterId);
            var tcp = TcpTuningAndAdapterService.ReadTcpStackAndStats();

            using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            var summary = new StringBuilder()
                .AppendLine($"CryoNet v{UpdaterService.CurrentVersion}")
                .AppendLine($"GeneratedUtc: {DateTime.UtcNow:O}")
                .AppendLine($"OS: {Environment.OSVersion}")
                .AppendLine($"Profile: {settings.ActiveShapingProfile} · TcpProfile: {settings.TcpProfile}")
                .AppendLine($"UpdateChannel: {settings.UpdateChannel} · UpdateStatus: {UpdateStatusService.Instance.Outcome} {UpdateStatusService.Instance.Version}")
                .AppendLine($"WorkingSetMb: {MemoryTrimService.CurrentWorkingSetMb:0.0} MB")
                .AppendLine($"AppRules: {settings.AppRules.Count} · CustomFilters: {settings.CustomFilters.Count} · Quotas: {settings.Quotas.Count} · NetworkProfiles: {settings.NetworkProfiles.Count}");
            AddEntry(zip, "summary.txt", summary.ToString());

            var netInfo = new StringBuilder()
                .AppendLine($"Adapter: {ov.Name} ({ov.KindLabel}) [{ov.StatusText}]")
                .AppendLine($"Description: {ov.Description}")
                .AppendLine($"IPv4: {ov.Ipv4Address} · Gateway: {ov.GatewayAddress} · DNS: {ov.DnsServers}")
                .AppendLine($"Link: {ov.LinkSpeedLabel} · MTU: {ov.MtuBytes} · DHCP: {ov.DhcpEnabled}")
                .AppendLine($"TCP Auto-Tuning: {tcp.AutoTuningLevel} · Congestion: {tcp.CongestionProvider} · ECN: {tcp.EcnCapability} · Retransmit: {tcp.RetransmitPercent}%");
            AddEntry(zip, "adapter-overview.txt", netInfo.ToString());

            var redacted = new
            {
                settings.Theme,
                settings.AccentPreset,
                settings.BorderColorPreset,
                settings.Language,
                settings.ActiveShapingProfile,
                settings.TcpProfile,
                settings.HudSkin,
                settings.OverlaySnapCorner,
                settings.OverlayShowSparkline,
                settings.FavorPingMode,
                settings.ForegroundBoostEnabled,
                settings.BlockerAskMode,
                settings.GlobalBlockerEnabled,
                settings.GlobalLimiterEnabled,
                settings.GlobalPriorityEnabled,
                settings.StartWithWindows,
                settings.AutoGamingProfileEnabled,
                settings.UpdateChannel,
                settings.AutoCheckUpdates,
                settings.AutoInstallUpdates,
                settings.SaveRollbackOnUpdate,
                HasPinConfigured = !string.IsNullOrEmpty(settings.PermissionsPinHash),
                settings.RemoteAdminEnabled,
                settings.RemoteAdminPort,
                HasApiToken = !string.IsNullOrEmpty(settings.RemoteAdminToken),
                NetworkProfileCount = settings.NetworkProfiles.Count
            };
            AddEntry(zip, "settings-redacted.json", JsonSerializer.Serialize(redacted, new JsonSerializerOptions { WriteIndented = true }));

            if (stats != null)
            {
                var recent = stats.GetLogsSnapshot().Take(50).Select(l =>
                    $"{l.TimestampUtc:yyyy-MM-dd HH:mm:ss}\t{l.EventType}\t{l.AppName}\t{l.RemoteEndpoint}\t{l.Details}");
                AddEntry(zip, "recent-logs.txt", string.Join(Environment.NewLine, recent));
            }

            if (File.Exists(CrashLogPath))
            {
                try { AddEntry(zip, "crash.log", File.ReadAllText(CrashLogPath)); } catch { }
            }
        }

        private static void AddEntry(ZipArchive zip, string entryName, string content)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write(content ?? "");
        }

        #region Win32 Authenticode Helpers

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const uint CERT_QUERY_OBJECT_FILE = 1;
        private const uint CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED = 1 << 10;
        private const uint CERT_QUERY_FORMAT_FLAG_BINARY = 1 << 1;
        private const uint CERT_NAME_SIMPLE_DISPLAY_TYPE = 4;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WINTRUST_DATA pWVTData);

        [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CryptQueryObject(
            uint dwObjectType,
            [MarshalAs(UnmanagedType.LPWStr)] string pvObject,
            uint dwExpectedContentTypeFlags,
            uint dwExpectedFormatTypeFlags,
            uint dwFlags,
            out uint pdwMsgAndCertEncodingType,
            out uint pdwContentType,
            out uint pdwFormatType,
            out IntPtr phCertStore,
            out IntPtr phMsg,
            out IntPtr ppvContext);

        [DllImport("crypt32.dll")]
        private static extern IntPtr CertEnumCertificatesInStore(IntPtr hCertStore, IntPtr pPrevCertContext);

        [DllImport("crypt32.dll")]
        private static extern bool CertFreeCertificateContext(IntPtr pCertContext);

        [DllImport("crypt32.dll")]
        private static extern bool CertCloseStore(IntPtr hCertStore, uint dwFlags);

        [DllImport("crypt32.dll")]
        private static extern bool CryptMsgClose(IntPtr hCryptMsg);

        [DllImport("crypt32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CertGetNameStringW(
            IntPtr pCertContext,
            uint dwType,
            uint dwFlags,
            IntPtr pvTypePara,
            StringBuilder pszNameString,
            uint cchNameString);

        private static bool VerifyAuthenticodeTrust(string filePath)
        {
            Guid action = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = filePath
            };

            IntPtr filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            try
            {
                Marshal.StructureToPtr(fileInfo, filePtr, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_FILE,
                    pFile = filePtr,
                    dwStateAction = WTD_STATEACTION_VERIFY,
                    dwProvFlags = 0x00001000 // WTD_CACHE_ONLY_URL_RETRIEVAL
                };

                uint result = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
                data.dwStateAction = WTD_STATEACTION_CLOSE;
                WinVerifyTrust(IntPtr.Zero, ref action, ref data);
                return result == 0;
            }
            finally
            {
                Marshal.FreeHGlobal(filePtr);
            }
        }

        private static string ReadEmbeddedSignerCn(string filePath)
        {
            if (!CryptQueryObject(
                    CERT_QUERY_OBJECT_FILE,
                    filePath,
                    CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED,
                    CERT_QUERY_FORMAT_FLAG_BINARY,
                    0,
                    out _, out _, out _,
                    out IntPtr hStore,
                    out IntPtr hMsg,
                    out _))
            {
                return "";
            }

            try
            {
                if (hStore == IntPtr.Zero) return "";
                IntPtr cert = CertEnumCertificatesInStore(hStore, IntPtr.Zero);
                if (cert == IntPtr.Zero) return "";
                try
                {
                    var sb = new StringBuilder(128);
                    uint len = CertGetNameStringW(cert, CERT_NAME_SIMPLE_DISPLAY_TYPE, 0, IntPtr.Zero, sb, 128);
                    return len > 1 ? sb.ToString() : "";
                }
                finally
                {
                    CertFreeCertificateContext(cert);
                }
            }
            finally
            {
                if (hStore != IntPtr.Zero) CertCloseStore(hStore, 0);
                if (hMsg != IntPtr.Zero) CryptMsgClose(hMsg);
            }
        }

        #endregion
    }
}
