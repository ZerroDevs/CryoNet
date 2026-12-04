using System;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class FocusModeService
    {
        public bool IsActive { get; private set; }
        public DateTime EndUtc { get; private set; }
        public int DurationMinutes { get; private set; }
        public string TargetAppName { get; private set; } = "";
        public string TargetExePath { get; private set; } = "";
        public ShapingProfile PreviousProfile { get; private set; } = ShapingProfile.Balanced;
        public bool PreviousLagShield { get; private set; }

        public event Action? FocusStateChanged;

        public void Activate(NetSettings settings, int minutes, string targetAppName, string targetExePath, DateTime? nowUtc = null)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            if (!IsActive)
            {
                PreviousProfile = settings.ActiveShapingProfile;
                PreviousLagShield = settings.SmartLagShieldEnabled;
            }

            IsActive = true;
            DurationMinutes = Math.Clamp(minutes, 1, 240);
            EndUtc = now.AddMinutes(DurationMinutes);
            TargetAppName = targetAppName;
            TargetExePath = targetExePath;
            settings.SmartLagShieldEnabled = true;

            FocusStateChanged?.Invoke();
        }

        public bool CheckExpired(NetSettings settings, DateTime nowUtc)
        {
            if (!IsActive || nowUtc < EndUtc) return false;
            Deactivate(settings);
            return true;
        }

        public void Deactivate(NetSettings settings)
        {
            if (!IsActive) return;
            IsActive = false;
            settings.SmartLagShieldEnabled = PreviousLagShield;
            FocusStateChanged?.Invoke();
        }

        public string GetRemainingLabel(DateTime? nowUtc = null)
        {
            if (!IsActive) return "";
            var rem = EndUtc - (nowUtc ?? DateTime.UtcNow);
            if (rem <= TimeSpan.Zero) return "00:00";
            return $"{(int)rem.TotalMinutes:00}:{rem.Seconds:00}";
        }
    }
}
