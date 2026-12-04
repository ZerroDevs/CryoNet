using System;
using System.IO;
using System.Text.Json;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class SettingsService
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CryoNet");

        private static readonly string FilePath = Path.Combine(Folder, "settings.json");

        public static SettingsService Instance { get; } = new();

        public NetSettings Current { get; private set; }

        public event Action? SettingsChanged;

        private SettingsService()
        {
            Current = Load();
        }

        private static NetSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonSerializer.Deserialize<NetSettings>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        loaded.AppRules ??= new(StringComparer.OrdinalIgnoreCase);
                        return loaded;
                    }
                }
            }
            catch
            {
            }

            return new NetSettings();
        }

        public void Save(bool notify = true)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(
                    FilePath,
                    JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
            }

            if (notify)
            {
                SettingsChanged?.Invoke();
            }
        }

        public void ReplaceAll(NetSettings next)
        {
            Current = next ?? new NetSettings();
            Save(notify: true);
        }
    }
}
