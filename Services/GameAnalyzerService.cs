using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class GameAnalyzerService
    {
        private const int MaxSamples = 300; // 5 minutes at 1s interval
        private readonly Queue<GameAnalyzerSample> _history = new();
        private readonly object _sync = new();

        private long[] _prevIdle = Array.Empty<long>();
        private long[] _prevKernel = Array.Empty<long>();
        private long[] _prevUser = Array.Empty<long>();
        private List<PerformanceCounter>? _gpuCounters;
        private DateTime _lastGpuEnumUtc = DateTime.MinValue;

        public GameAnalyzerSample RecordSample(
            int pingMs,
            int tcpRttMs,
            double internetDownBps,
            double internetUpBps,
            string topBgApp)
        {
            var (cpuAvg, maxCore) = SampleCpuAndMaxCore();
            double ramPct = SampleRamPercent();
            double gpuPct = SampleGpuPercent();

            var sample = new GameAnalyzerSample
            {
                TimestampUtc = DateTime.UtcNow,
                PingMs = pingMs,
                MedianTcpRttMs = tcpRttMs,
                CpuPercent = Math.Round(cpuAvg, 1),
                MaxCorePercent = Math.Round(maxCore, 1),
                GpuPercent = Math.Round(gpuPct, 1),
                RamPercent = Math.Round(ramPct, 1),
                InternetDownBps = internetDownBps,
                InternetUpBps = internetUpBps,
                TopBgApp = topBgApp ?? ""
            };

            lock (_sync)
            {
                _history.Enqueue(sample);
                while (_history.Count > MaxSamples) _history.Dequeue();
            }

            return sample;
        }

        public GameAnalyzerReport BuildReport(IReadOnlyList<GameAnalyzerSample>? overrideSamples = null)
        {
            IReadOnlyList<GameAnalyzerSample> snap;
            if (overrideSamples != null)
            {
                snap = overrideSamples;
            }
            else
            {
                lock (_sync) snap = _history.ToArray();
            }

            if (snap.Count == 0)
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = "Collecting 5-minute game performance telemetry...",
                    Severity = "Ok"
                };
            }

            var recent = snap.TakeLast(15).ToList();
            double peakCore = recent.Max(s => s.MaxCorePercent);
            double peakCpu = recent.Max(s => s.CpuPercent);
            double peakGpu = recent.Max(s => s.GpuPercent);
            double peakRam = recent.Max(s => s.RamPercent);
            int peakPing = recent.Max(s => s.PingMs);
            int minPing = Math.Max(1, snap.Where(s => s.PingMs > 0).Select(s => s.PingMs).DefaultIfEmpty(20).Min());
            double maxBgBps = recent.Max(s => s.InternetDownBps + s.InternetUpBps);
            string topHog = recent.OrderByDescending(s => s.InternetDownBps + s.InternetUpBps)
                .Select(s => s.TopBgApp)
                .FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "";

            if (peakPing > Math.Max(80, minPing * 2.2) && maxBgBps > 1_500_000 && !string.IsNullOrEmpty(topHog))
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = $"Network Spike: ping hit {peakPing} ms while '{topHog}' used {NetworkMonitorService.FormatSpeed(maxBgBps)}. Set '{topHog}' to Low/Lowest or enable Favor Ping.",
                    Severity = "Critical"
                };
            }

            if (peakPing > Math.Max(95, minPing * 2.5))
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = $"Internet / Router Latency Spike ({peakPing} ms vs {minPing} ms baseline). Check Wi-Fi Channel Crowding or switch DNS/Favor Ping.",
                    Severity = "Warn"
                };
            }

            if (peakCore >= 92 && peakCpu < 85)
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = $"Single-Core CPU Bottleneck: 1 thread hit {peakCore:0}% (total CPU {peakCpu:0}%). Consider lowering CPU-heavy game settings.",
                    Severity = "Warn"
                };
            }

            if (peakGpu >= 96)
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = $"GPU Bound: graphics utilization reached {peakGpu:0}% — stutter is GPU frame time, not internet lag.",
                    Severity = "Ok"
                };
            }

            if (peakRam >= 90)
            {
                return new GameAnalyzerReport
                {
                    Samples = snap,
                    Diagnosis = $"Memory Pressure: RAM at {peakRam:0}% (possible paging stalls). Close unused background apps.",
                    Severity = "Warn"
                };
            }

            return new GameAnalyzerReport
            {
                Samples = snap,
                Diagnosis = $"Healthy: Baseline ping {minPing} ms · Peak CPU core {peakCore:0}% · GPU {peakGpu:0}% · RAM {peakRam:0}%.",
                Severity = "Ok"
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION
        {
            public long IdleTime;
            public long KernelTime;
            public long UserTime;
            public long DpcTime;
            public long InterruptTime;
            public uint InterruptCount;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, out int ReturnLength);

        private (double TotalPct, double MaxCorePct) SampleCpuAndMaxCore()
        {
            try
            {
                int procCount = Environment.ProcessorCount;
                int structSize = Marshal.SizeOf<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>();
                int bufSize = procCount * structSize;
                IntPtr buf = Marshal.AllocHGlobal(bufSize);
                try
                {
                    if (NtQuerySystemInformation(8, buf, bufSize, out _) != 0)
                        return (0, 0);

                    var curIdle = new long[procCount];
                    var curKern = new long[procCount];
                    var curUser = new long[procCount];

                    for (int i = 0; i < procCount; i++)
                    {
                        var info = Marshal.PtrToStructure<SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION>(IntPtr.Add(buf, i * structSize));
                        curIdle[i] = info.IdleTime;
                        curKern[i] = info.KernelTime;
                        curUser[i] = info.UserTime;
                    }

                    if (_prevIdle.Length != procCount)
                    {
                        _prevIdle = curIdle;
                        _prevKernel = curKern;
                        _prevUser = curUser;
                        return (0, 0);
                    }

                    double sumPct = 0;
                    double maxPct = 0;
                    for (int i = 0; i < procCount; i++)
                    {
                        long dIdle = curIdle[i] - _prevIdle[i];
                        long dTotal = (curKern[i] - _prevKernel[i]) + (curUser[i] - _prevUser[i]);
                        double busy = dTotal > 0 ? Math.Clamp((1.0 - (double)dIdle / dTotal) * 100.0, 0, 100) : 0;
                        sumPct += busy;
                        if (busy > maxPct) maxPct = busy;
                    }

                    _prevIdle = curIdle;
                    _prevKernel = curKern;
                    _prevUser = curUser;
                    return (sumPct / procCount, maxPct);
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            catch
            {
                return (0, 0);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private static double SampleRamPercent()
        {
            try
            {
                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
                return GlobalMemoryStatusEx(ref mem) ? mem.dwMemoryLoad : 0;
            }
            catch
            {
                return 0;
            }
        }

        private double SampleGpuPercent()
        {
            try
            {
                if (_gpuCounters == null || (DateTime.UtcNow - _lastGpuEnumUtc).TotalSeconds > 45)
                {
                    _lastGpuEnumUtc = DateTime.UtcNow;
                    if (_gpuCounters != null)
                    {
                        foreach (var old in _gpuCounters) { try { old.Dispose(); } catch { } }
                    }
                    if (!PerformanceCounterCategory.Exists("GPU Engine")) return 0;
                    var cat = new PerformanceCounterCategory("GPU Engine");
                    var instances = cat.GetInstanceNames()
                        .Where(n => n.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                        .Take(6)
                        .ToArray();
                    var list = new List<PerformanceCounter>();
                    foreach (var inst in instances)
                    {
                        var pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true);
                        _ = pc.NextValue();
                        list.Add(pc);
                    }
                    _gpuCounters = list;
                }

                double sum = 0;
                foreach (var pc in _gpuCounters)
                {
                    try { sum += pc.NextValue(); } catch { }
                }
                return Math.Clamp(sum, 0, 100);
            }
            catch
            {
                return 0;
            }
        }
    }
}
