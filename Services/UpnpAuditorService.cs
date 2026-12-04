using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class UpnpPortMappingItem
    {
        public string Protocol { get; init; } = "TCP";
        public int ExternalPort { get; init; }
        public int InternalPort { get; init; }
        public string InternalClient { get; init; } = "";
        public string Description { get; init; } = "";
        public string Source { get; init; } = "UPnP";
        public string Summary => $"{Protocol} :{ExternalPort} -> {InternalClient}:{InternalPort} ({(string.IsNullOrWhiteSpace(Description) ? Source : Description)})";
    }

    public sealed class UpnpAuditResult
    {
        public bool GatewayFound { get; init; }
        public string GatewayLocation { get; init; } = "";
        public List<UpnpPortMappingItem> Mappings { get; } = new();
        public string Summary { get; init; } = "";
    }

    public static class UpnpAuditorService
    {
        public static string? ParseSsdpLocation(string ssdpResponse)
        {
            if (string.IsNullOrWhiteSpace(ssdpResponse)) return null;
            foreach (string raw in ssdpResponse.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
                {
                    return line[9..].Trim();
                }
            }
            return null;
        }

        public static UpnpPortMappingItem? ParseUpnpMappingXml(string soapXml)
        {
            if (string.IsNullOrWhiteSpace(soapXml)) return null;
            try
            {
                var doc = XDocument.Parse(soapXml);
                string GetVal(string localName) =>
                    doc.Descendants().FirstOrDefault(e => e.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))?.Value.Trim() ?? "";

                if (!int.TryParse(GetVal("NewExternalPort"), out int extPort) || extPort <= 0) return null;
                int.TryParse(GetVal("NewInternalPort"), out int intPort);
                string proto = GetVal("NewProtocol");
                if (string.IsNullOrWhiteSpace(proto)) proto = "TCP";
                return new UpnpPortMappingItem
                {
                    Protocol = proto.ToUpperInvariant(),
                    ExternalPort = extPort,
                    InternalPort = intPort > 0 ? intPort : extPort,
                    InternalClient = GetVal("NewInternalClient"),
                    Description = GetVal("NewPortMappingDescription"),
                    Source = "Router UPnP"
                };
            }
            catch
            {
                return null;
            }
        }

        public static async Task<UpnpAuditResult> AuditRouterAndLocalSocketsAsync(IReadOnlyList<AppNetworkEntry> latestApps)
        {
            var resultList = new List<UpnpPortMappingItem>();
            string? location = await DiscoverIgdLocationAsync();

            if (!string.IsNullOrWhiteSpace(location))
            {
                var upnpEntries = await FetchUpnpMappingsAsync(location);
                resultList.AddRange(upnpEntries);
            }

            // Append active local listening sockets (0.0.0.0 / ::)
            foreach (var app in latestApps)
            {
                foreach (var c in app.Connections.Where(x => x.RawTcpState == 2 || string.Equals(x.TcpState, "LISTEN", StringComparison.OrdinalIgnoreCase)))
                {
                    resultList.Add(new UpnpPortMappingItem
                    {
                        Protocol = c.Protocol,
                        ExternalPort = c.LocalPort,
                        InternalPort = c.LocalPort,
                        InternalClient = c.LocalAddr,
                        Description = $"{app.AppName} (Local LISTEN)",
                        Source = "Local Socket"
                    });
                }
            }

            string summary = string.IsNullOrWhiteSpace(location)
                ? $"No UPnP IGD router responded · {resultList.Count} local listening sockets found"
                : $"Router UPnP IGD found ({location}) · {resultList.Count(m => m.Source == "Router UPnP")} UPnP + {resultList.Count(m => m.Source == "Local Socket")} local listeners";

            var audit = new UpnpAuditResult
            {
                GatewayFound = !string.IsNullOrWhiteSpace(location),
                GatewayLocation = location ?? "",
                Summary = summary
            };
            audit.Mappings.AddRange(resultList.Take(40));
            return audit;
        }

        private static async Task<string?> DiscoverIgdLocationAsync()
        {
            try
            {
                const string req =
                    "M-SEARCH * HTTP/1.1\r\n" +
                    "HOST: 239.255.255.250:1900\r\n" +
                    "MAN: \"ssdp:discover\"\r\n" +
                    "MX: 2\r\n" +
                    "ST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n";
                byte[] bytes = Encoding.ASCII.GetBytes(req);
                using var udp = new UdpClient();
                udp.Client.ReceiveTimeout = 2000;
                var ep = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                await udp.SendAsync(bytes, bytes.Length, ep);

                var receiveTask = udp.ReceiveAsync();
                if (await Task.WhenAny(receiveTask, Task.Delay(2200)) == receiveTask)
                {
                    string text = Encoding.UTF8.GetString(receiveTask.Result.Buffer);
                    return ParseSsdpLocation(text);
                }
            }
            catch { }
            return null;
        }

        private static async Task<List<UpnpPortMappingItem>> FetchUpnpMappingsAsync(string locationUrl)
        {
            var list = new List<UpnpPortMappingItem>();
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                string xmlText = await http.GetStringAsync(locationUrl);
                var doc = XDocument.Parse(xmlText);
                var svc = doc.Descendants().FirstOrDefault(e =>
                    e.Name.LocalName == "service" &&
                    (e.Elements().FirstOrDefault(x => x.Name.LocalName == "serviceType")?.Value.Contains("WANIPConnection", StringComparison.OrdinalIgnoreCase) == true ||
                     e.Elements().FirstOrDefault(x => x.Name.LocalName == "serviceType")?.Value.Contains("WANPPPConnection", StringComparison.OrdinalIgnoreCase) == true));
                if (svc == null) return list;

                string? ctrlPath = svc.Elements().FirstOrDefault(x => x.Name.LocalName == "controlURL")?.Value.Trim();
                string? svcType = svc.Elements().FirstOrDefault(x => x.Name.LocalName == "serviceType")?.Value.Trim();
                if (string.IsNullOrWhiteSpace(ctrlPath) || string.IsNullOrWhiteSpace(svcType)) return list;

                var ctrlUri = new Uri(new Uri(locationUrl), ctrlPath);
                for (int idx = 0; idx < 24; idx++)
                {
                    string soap = $@"<?xml version=""1.0""?>
<s:Envelope xmlns:s=""http://schemas.xmlsoap.org/soap/envelope/"" s:encodingStyle=""http://schemas.xmlsoap.org/soap/encoding/"">
  <s:Body>
    <u:GetGenericPortMappingEntry xmlns:u=""{svcType}"">
      <NewPortMappingIndex>{idx}</NewPortMappingIndex>
    </u:GetGenericPortMappingEntry>
  </s:Body>
</s:Envelope>";
                    using var msg = new HttpRequestMessage(HttpMethod.Post, ctrlUri)
                    {
                        Content = new StringContent(soap, Encoding.UTF8, "text/xml")
                    };
                    msg.Headers.Add("SOAPAction", $"\"{svcType}#GetGenericPortMappingEntry\"");
                    var resp = await http.SendAsync(msg);
                    if (!resp.IsSuccessStatusCode) break;
                    string respXml = await resp.Content.ReadAsStringAsync();
                    var item = ParseUpnpMappingXml(respXml);
                    if (item == null) break;
                    list.Add(item);
                }
            }
            catch { }
            return list;
        }
    }
}
