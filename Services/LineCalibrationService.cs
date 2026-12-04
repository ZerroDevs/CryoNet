using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class LineCalibrationService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

        public static string GradeBufferbloat(int deltaMs) => deltaMs switch
        {
            <= 5 => "A+",
            <= 15 => "A",
            <= 35 => "B",
            <= 75 => "C",
            <= 150 => "D",
            _ => "F"
        };

        public static int ComputeFavorPingCapKbps(NetSettings settings)
        {
            if (!settings.FavorPingMode || settings.CalibratedDownloadKbps <= 0) return 0;
            int pct = Math.Clamp(settings.FavorPingCapPercent, 50, 95);
            return Math.Max(128, (int)Math.Round(settings.CalibratedDownloadKbps * (pct / 100.0)));
        }

        public static async Task<LineCalibrationResult> RunCalibrationAsync(
            string pingTarget,
            IProgress<string>? status = null,
            CancellationToken ct = default)
        {
            string host = string.IsNullOrWhiteSpace(pingTarget) ? "1.1.1.1" : pingTarget.Trim();

            status?.Report("Measuring idle ping baseline (10 probes)...");
            int idlePing = await ProbeMedianPingAsync(host, 10, ct).ConfigureAwait(false);

            status?.Report("Testing Download speed & latency under load...");
            var (downMbps, downPing) = await MeasureDownloadWithLoadAsync(host, ct).ConfigureAwait(false);

            status?.Report("Testing Upload speed & latency under load...");
            var (upMbps, upPing) = await MeasureUploadWithLoadAsync(host, ct).ConfigureAwait(false);

            int loadedMax = Math.Max(downPing, upPing);
            int delta = idlePing > 0 && loadedMax > 0 ? Math.Max(0, loadedMax - idlePing) : 0;

            return new LineCalibrationResult
            {
                DownloadMbps = Math.Round(downMbps, 2),
                UploadMbps = Math.Round(upMbps, 2),
                IdlePingMs = idlePing,
                LoadedDownloadPingMs = downPing,
                LoadedUploadPingMs = upPing,
                BufferbloatDeltaMs = delta,
                BufferbloatGrade = GradeBufferbloat(delta),
                TestedUtc = DateTime.UtcNow
            };
        }

        private static async Task<int> ProbeMedianPingAsync(string host, int count, CancellationToken ct)
        {
            var rtts = new List<int>(count);
            using var p = new Ping();
            for (int i = 0; i < count && !ct.IsCancellationRequested; i++)
            {
                try
                {
                    var reply = await p.SendPingAsync(host, 1000).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success) rtts.Add((int)reply.RoundtripTime);
                }
                catch { }
                await Task.Delay(75, ct).ConfigureAwait(false);
            }
            if (rtts.Count == 0) return 0;
            rtts.Sort();
            return rtts[rtts.Count / 2];
        }

        private static async Task<(double Mbps, int LoadedPingMs)> MeasureDownloadWithLoadAsync(string pingHost, CancellationToken ct)
        {
            long totalBytes = 0;
            var sw = Stopwatch.StartNew();
            int loadedPing = 0;

            using var loadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            loadCts.CancelAfter(TimeSpan.FromSeconds(5));

            var pingTask = ProbeMedianPingAsync(pingHost, 8, loadCts.Token);
            try
            {
                // Cloudflare speed endpoint 10 MB payload; fallback smoothly on offline/blocked setups
                using var req = new HttpRequestMessage(HttpMethod.Get, "https://speed.cloudflare.com/__down?bytes=10000000");
                using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, loadCts.Token).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    await using var stream = await resp.Content.ReadAsStreamAsync(loadCts.Token).ConfigureAwait(false);
                    byte[] buf = new byte[65536];
                    int read;
                    while ((read = await stream.ReadAsync(buf, loadCts.Token).ConfigureAwait(false)) > 0)
                    {
                        totalBytes += read;
                    }
                }
            }
            catch { }
            sw.Stop();

            try { loadedPing = await pingTask.ConfigureAwait(false); } catch { }
            double secs = Math.Max(0.25, sw.Elapsed.TotalSeconds);
            double mbps = (totalBytes * 8.0) / (secs * 1_000_000.0);
            return (mbps, loadedPing);
        }

        private static async Task<(double Mbps, int LoadedPingMs)> MeasureUploadWithLoadAsync(string pingHost, CancellationToken ct)
        {
            const int PayloadBytes = 3_000_000;
            var sw = Stopwatch.StartNew();
            int loadedPing = 0;
            long sent = 0;

            using var loadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            loadCts.CancelAfter(TimeSpan.FromSeconds(5));

            var pingTask = ProbeMedianPingAsync(pingHost, 8, loadCts.Token);
            try
            {
                byte[] data = new byte[PayloadBytes];
                using var content = new ByteArrayContent(data);
                using var resp = await Http.PostAsync("https://speed.cloudflare.com/__up", content, loadCts.Token).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode) sent = PayloadBytes;
            }
            catch { }
            sw.Stop();

            try { loadedPing = await pingTask.ConfigureAwait(false); } catch { }
            double secs = Math.Max(0.25, sw.Elapsed.TotalSeconds);
            double mbps = (sent * 8.0) / (secs * 1_000_000.0);
            return (mbps, loadedPing);
        }

        public static async Task<LineCalibrationResult> RunMultiStreamSpeedTestAsync(
            string pingTarget,
            int streams = 4,
            IProgress<string>? status = null,
            CancellationToken ct = default)
        {
            string host = string.IsNullOrWhiteSpace(pingTarget) ? "1.1.1.1" : pingTarget.Trim();
            int nStreams = Math.Clamp(streams, 1, 6);

            status?.Report("Measuring idle ping baseline...");
            int idlePing = await ProbeMedianPingAsync(host, 8, ct).ConfigureAwait(false);

            status?.Report($"Running {nStreams}-stream Download speed test...");
            long totalDl = 0;
            using var dlCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            dlCts.CancelAfter(TimeSpan.FromSeconds(6));
            var dlPingTask = ProbeMedianPingAsync(host, 10, dlCts.Token);
            var swDl = Stopwatch.StartNew();
            var dlTasks = Enumerable.Range(0, nStreams).Select(async _ =>
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, "https://speed.cloudflare.com/__down?bytes=6000000");
                    using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, dlCts.Token).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode) return;
                    await using var s = await resp.Content.ReadAsStreamAsync(dlCts.Token).ConfigureAwait(false);
                    byte[] buf = new byte[65536];
                    int r;
                    while ((r = await s.ReadAsync(buf, dlCts.Token).ConfigureAwait(false)) > 0)
                    {
                        Interlocked.Add(ref totalDl, r);
                    }
                }
                catch { }
            });
            await Task.WhenAll(dlTasks).ConfigureAwait(false);
            swDl.Stop();
            int dlPing = 0;
            try { dlPing = await dlPingTask.ConfigureAwait(false); } catch { }
            double dlMbps = (totalDl * 8.0) / (Math.Max(0.3, swDl.Elapsed.TotalSeconds) * 1_000_000.0);

            status?.Report($"Running {Math.Min(2, nStreams)}-stream Upload speed test...");
            long totalUl = 0;
            using var ulCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            ulCts.CancelAfter(TimeSpan.FromSeconds(5));
            var ulPingTask = ProbeMedianPingAsync(host, 8, ulCts.Token);
            var swUl = Stopwatch.StartNew();
            var ulTasks = Enumerable.Range(0, Math.Min(2, nStreams)).Select(async _ =>
            {
                try
                {
                    const int Chunk = 2_000_000;
                    using var content = new ByteArrayContent(new byte[Chunk]);
                    using var resp = await Http.PostAsync("https://speed.cloudflare.com/__up", content, ulCts.Token).ConfigureAwait(false);
                    if (resp.IsSuccessStatusCode) Interlocked.Add(ref totalUl, Chunk);
                }
                catch { }
            });
            await Task.WhenAll(ulTasks).ConfigureAwait(false);
            swUl.Stop();
            int ulPing = 0;
            try { ulPing = await ulPingTask.ConfigureAwait(false); } catch { }
            double ulMbps = (totalUl * 8.0) / (Math.Max(0.3, swUl.Elapsed.TotalSeconds) * 1_000_000.0);

            int loadedMax = Math.Max(dlPing, ulPing);
            int delta = idlePing > 0 && loadedMax > 0 ? Math.Max(0, loadedMax - idlePing) : 0;

            return new LineCalibrationResult
            {
                DownloadMbps = Math.Round(dlMbps, 2),
                UploadMbps = Math.Round(ulMbps, 2),
                IdlePingMs = idlePing,
                LoadedDownloadPingMs = dlPing,
                LoadedUploadPingMs = ulPing,
                BufferbloatDeltaMs = delta,
                BufferbloatGrade = GradeBufferbloat(delta),
                TestedUtc = DateTime.UtcNow
            };
        }
    }
}
