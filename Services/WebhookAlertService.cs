using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class WebhookAlertService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
        private static readonly ConcurrentDictionary<string, DateTime> Cooldowns = new(StringComparer.OrdinalIgnoreCase);

        public static string BuildPayloadJson(string eventType, string title, string detail, DateTime? nowUtc = null, string format = "Discord")
        {
            var ts = (nowUtc ?? DateTime.UtcNow).ToString("O");
            string normalized = (format ?? "Discord").Trim().ToLowerInvariant();
            if (normalized == "slack")
            {
                var slackPayload = new
                {
                    text = $"*[CryoNet · {eventType}]* {title}\n{detail}",
                    attachments = new[]
                    {
                        new { color = "#38BDF8", title, text = detail, footer = $"CryoNet · {ts}" }
                    }
                };
                return JsonSerializer.Serialize(slackPayload);
            }
            if (normalized == "json")
            {
                var rawPayload = new
                {
                    source = "CryoNet",
                    @event = eventType,
                    title,
                    detail,
                    timestampUtc = ts
                };
                return JsonSerializer.Serialize(rawPayload);
            }
            var payload = new
            {
                content = $"**[CryoNet · {eventType}]** {title}\n{detail}",
                @event = eventType,
                title,
                detail,
                timestampUtc = ts
            };
            return JsonSerializer.Serialize(payload);
        }

        public static async Task<(bool Ok, string Detail)> SendAlertAsync(
            NetSettings settings,
            string dedupKey,
            string eventType,
            string title,
            string detail,
            bool bypassCooldown = false)
        {
            if (!bypassCooldown && (!settings.WebhookAlertsEnabled || string.IsNullOrWhiteSpace(settings.WebhookUrl)))
            {
                return (false, "Webhook alerts disabled");
            }

            if (!Uri.TryCreate(settings.WebhookUrl.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return (false, "Invalid webhook URL");
            }

            var now = DateTime.UtcNow;
            if (!bypassCooldown &&
                Cooldowns.TryGetValue(dedupKey, out var until) &&
                until > now)
            {
                return (false, "Cooldown active");
            }

            Cooldowns[dedupKey] = now.AddMinutes(5);
            try
            {
                string json = BuildPayloadJson(eventType, title, detail, now, settings.WebhookFormat);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await Http.PostAsync(uri, content);
                return resp.IsSuccessStatusCode
                    ? (true, "Webhook delivered")
                    : (false, $"HTTP {(int)resp.StatusCode}");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}
