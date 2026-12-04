using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CryoNet.Services
{
    public sealed class SpeedTestRecord
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public double DownloadMbps { get; set; }
        public double UploadMbps { get; set; }
        public int IdlePingMs { get; set; }
        public int LoadedPingMs { get; set; }
        public string BufferbloatGrade { get; set; } = "A";
        public string ModeLabel { get; set; } = "Calibration";
        public string Summary => $"{TimestampUtc.ToLocalTime():MM-dd HH:mm} · ↓ {DownloadMbps:0.0} Mbps · ↑ {UploadMbps:0.0} Mbps · {IdlePingMs}->{LoadedPingMs} ms · Grade {BufferbloatGrade}";
    }

    public sealed class SpeedTestHistoryService
    {
        private const int MaxRecords = 50;
        private readonly string _filePath;
        private readonly object _sync = new();
        private List<SpeedTestRecord> _records = new();

        public SpeedTestHistoryService(string? customPath = null)
        {
            _filePath = customPath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "CryoNet",
                "speedtests.json");
            Load();
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return;
                var loaded = JsonSerializer.Deserialize<List<SpeedTestRecord>>(File.ReadAllText(_filePath));
                if (loaded != null) _records = loaded.Take(MaxRecords).ToList();
            }
            catch { }
        }

        public void AddRecord(SpeedTestRecord rec)
        {
            lock (_sync)
            {
                _records.Insert(0, rec);
                if (_records.Count > MaxRecords) _records.RemoveRange(MaxRecords, _records.Count - MaxRecords);
                SaveInternal();
            }
        }

        public List<SpeedTestRecord> GetRecords()
        {
            lock (_sync) return _records.ToList();
        }

        public void Clear()
        {
            lock (_sync)
            {
                _records.Clear();
                SaveInternal();
            }
        }

        private void SaveInternal()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath))!);
                File.WriteAllText(_filePath, JsonSerializer.Serialize(_records, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
