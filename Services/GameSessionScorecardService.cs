using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class GameSessionScorecardService
    {
        private readonly object _gate = new();
        private readonly string _storePath;
        private readonly List<GameSessionScorecard> _scorecards = new();

        private string _activeGameName = "";
        private string _activeExePath = "";
        private DateTime _startedUtc;
        private readonly List<int> _pings = new();
        private int _outages;
        private int _totalTicks;
        private readonly Dictionary<string, int> _bgAppCounts = new(StringComparer.OrdinalIgnoreCase);

        public GameSessionScorecardService(string? customPath = null)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CryoNet");
            _storePath = customPath ?? Path.Combine(dir, "scorecards.json");
            Load();
        }

        public void BeginOrTickSession(string gameName, string exePath, int pingMs, bool pingOk, string topBgApp)
        {
            lock (_gate)
            {
                if (!string.Equals(_activeExePath, exePath, StringComparison.OrdinalIgnoreCase))
                {
                    _activeGameName = gameName ?? "";
                    _activeExePath = exePath ?? "";
                    _startedUtc = DateTime.UtcNow;
                    _pings.Clear();
                    _outages = 0;
                    _totalTicks = 0;
                    _bgAppCounts.Clear();
                }

                _totalTicks++;
                if (pingOk && pingMs > 0) _pings.Add(pingMs);
                else if (!pingOk) _outages++;

                if (!string.IsNullOrWhiteSpace(topBgApp) &&
                    !string.Equals(topBgApp, gameName, StringComparison.OrdinalIgnoreCase))
                {
                    _bgAppCounts[topBgApp] = _bgAppCounts.TryGetValue(topBgApp, out int c) ? c + 1 : 1;
                }
            }
        }

        public GameSessionScorecard? CompleteSessionIfValid(DateTime endedUtc, int minSeconds = 60)
        {
            GameSessionScorecard? card = null;
            lock (_gate)
            {
                if (string.IsNullOrEmpty(_activeExePath) || _totalTicks <= 0) return null;
                double secs = Math.Max(_totalTicks, (endedUtc - _startedUtc).TotalSeconds);
                if (secs < minSeconds)
                {
                    _activeExePath = "";
                    return null;
                }

                var sorted = _pings.OrderBy(x => x).ToList();
                int p95Idx = sorted.Count > 0 ? Math.Clamp((int)Math.Ceiling(sorted.Count * 0.95) - 1, 0, sorted.Count - 1) : 0;
                string topBg = _bgAppCounts.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault() ?? "None";
                double loss = _totalTicks > 0 ? Math.Round((_outages / (double)_totalTicks) * 100.0, 1) : 0;

                card = new GameSessionScorecard
                {
                    GameName = _activeGameName,
                    ExePath = _activeExePath,
                    StartedUtc = _startedUtc,
                    EndedUtc = endedUtc,
                    DurationMinutes = Math.Round(secs / 60.0, 1),
                    MinPingMs = sorted.Count > 0 ? sorted[0] : 0,
                    AvgPingMs = sorted.Count > 0 ? (int)Math.Round(sorted.Average()) : 0,
                    P95PingMs = sorted.Count > 0 ? sorted[p95Idx] : 0,
                    LossPercent = loss,
                    OutageCount = _outages,
                    TopBgApp = topBg
                };

                _scorecards.Insert(0, card);
                if (_scorecards.Count > 30) _scorecards.RemoveRange(30, _scorecards.Count - 30);
                _activeExePath = "";
                Save();
            }
            return card;
        }

        public List<GameSessionScorecard> GetRecentScorecards()
        {
            lock (_gate) return _scorecards.ToList();
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_storePath)) return;
                var loaded = JsonSerializer.Deserialize<List<GameSessionScorecard>>(File.ReadAllText(_storePath));
                if (loaded != null) _scorecards.AddRange(loaded.Take(30));
            }
            catch { }
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
                File.WriteAllText(_storePath, JsonSerializer.Serialize(_scorecards, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        public static Task<bool> SuppressBackgroundUpdatersAsync(bool suppress) => Task.Run(() =>
        {
            if (!FirewallAndQosService.IsElevated()) return false;
            string script = suppress
                ? "Stop-Service -Name 'BITS','dosvc' -Force -ErrorAction SilentlyContinue"
                : "Start-Service -Name 'BITS' -ErrorAction SilentlyContinue; Start-Service -Name 'dosvc' -ErrorAction SilentlyContinue";
            return FirewallAndQosService.RunElevatedPowerShell(script);
        });
    }
}
