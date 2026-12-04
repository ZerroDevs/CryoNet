using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace CryoNet.Services
{
    public static class IspSupportReportService
    {
        public static string BuildHtmlReport(
            string adapterSummary,
            string watchdogDiagnosis,
            IReadOnlyList<IncidentSnapshot> incidents,
            IReadOnlyList<WatchdogOutageEvent> outages,
            IReadOnlyList<SpeedTestRecord> speedTests,
            string? lastTraceSummary = null,
            DateTime? generatedUtc = null)
        {
            var ts = (generatedUtc ?? DateTime.UtcNow).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<title>CryoNet ISP Support Diagnostic Report</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{font-family:'Segoe UI',system-ui,sans-serif;background:#0F172A;color:#E2E8F0;margin:28px;line-height:1.45;}");
            sb.AppendLine(".card{background:#1E293B;border:1px solid #334155;border-radius:8px;padding:16px;margin-bottom:16px;}");
            sb.AppendLine("h1{margin:0 0 6px;color:#38BDF8;font-size:22px;} h2{margin:0 0 10px;color:#93C5FD;font-size:15px;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:12.5px;} th,td{border-bottom:1px solid #334155;padding:7px 8px;text-align:left;}");
            sb.AppendLine("th{color:#94A3B8;font-weight:600;} .muted{color:#94A3B8;font-size:12px;}");
            sb.AppendLine("@media print{body{background:#fff;color:#111;} .card{background:#fff;border:1px solid #ccc;} h1,h2{color:#0369A1;}}");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine($"<h1>CryoNet ISP Support &amp; Latency Diagnostic Report</h1>");
            sb.AppendLine($"<p class=\"muted\">Generated: {WebUtility.HtmlEncode(ts)} · CryoNet v{WebUtility.HtmlEncode(UpdaterService.CurrentVersion)}</p>");

            sb.AppendLine("<div class=\"card\"><h2>1. Active Connection &amp; Watchdog Health</h2>");
            sb.AppendLine($"<p><strong>Adapter:</strong> {WebUtility.HtmlEncode(adapterSummary)}</p>");
            sb.AppendLine($"<p><strong>Router vs ISP Diagnosis:</strong> {WebUtility.HtmlEncode(watchdogDiagnosis)}</p></div>");

            sb.AppendLine("<div class=\"card\"><h2>2. Lag-Spike Micro-DVR Incident Snapshots</h2>");
            if (incidents.Count == 0)
            {
                sb.AppendLine("<p class=\"muted\">No lag-spike incidents captured.</p>");
            }
            else
            {
                sb.AppendLine("<table><tr><th>Time</th><th>Trigger</th><th>Router vs WAN &amp; Wi-Fi</th><th>Top Bandwidth Hogs</th></tr>");
                foreach (var inc in incidents.Take(25))
                {
                    sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(inc.TimeDisplay)}</td><td>{WebUtility.HtmlEncode(inc.TriggerReason)}</td><td>{WebUtility.HtmlEncode(inc.PathDisplay)}</td><td>{WebUtility.HtmlEncode(inc.TopHogsSummary)}</td></tr>");
                }
                sb.AppendLine("</table>");
            }
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"card\"><h2>3. Router vs ISP Outage Events</h2>");
            if (outages.Count == 0)
            {
                sb.AppendLine("<p class=\"muted\">No outage or hop-1 lag events recorded.</p>");
            }
            else
            {
                sb.AppendLine("<table><tr><th>Time</th><th>State</th><th>Router</th><th>WAN</th><th>Summary</th></tr>");
                foreach (var ev in outages.Take(30))
                {
                    sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(ev.TimeLabel)}</td><td>{WebUtility.HtmlEncode(ev.State.ToString())}</td><td>{ev.GatewayMs} ms</td><td>{ev.WanMs} ms</td><td>{WebUtility.HtmlEncode(ev.Summary)}</td></tr>");
                }
                sb.AppendLine("</table>");
            }
            sb.AppendLine("</div>");

            sb.AppendLine("<div class=\"card\"><h2>4. SpeedTest &amp; Bufferbloat History</h2>");
            if (speedTests.Count == 0)
            {
                sb.AppendLine("<p class=\"muted\">No SpeedTest calibration records saved yet.</p>");
            }
            else
            {
                sb.AppendLine("<table><tr><th>Summary</th></tr>");
                foreach (var st in speedTests.Take(20))
                {
                    sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(st.Summary)}</td></tr>");
                }
                sb.AppendLine("</table>");
            }
            sb.AppendLine("</div>");

            if (!string.IsNullOrWhiteSpace(lastTraceSummary))
            {
                sb.AppendLine("<div class=\"card\"><h2>5. Latest Multi-Hop Trace</h2>");
                sb.AppendLine($"<pre style=\"white-space:pre-wrap;font-size:12px;\">{WebUtility.HtmlEncode(lastTraceSummary)}</pre></div>");
            }

            sb.AppendLine("</body></html>");
            return sb.ToString();
        }
    }
}
