using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class RemoteAdminService : IDisposable
    {
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private Func<object>? _statusProvider;
        private Func<object>? _appsProvider;
        private Func<NetSettings>? _settingsProvider;
        private Action<AppNetworkRule>? _applyRuleCallback;
        private Func<Task<bool>>? _toggleHotspotCallback;
        private Func<bool, Task<bool>>? _toggleKillSwitchCallback;

        public bool IsRunning => _listener?.IsListening ?? false;
        public string LastError { get; private set; } = "";

        public void ConfigureCallbacks(
            Func<object> statusProvider,
            Func<object> appsProvider,
            Func<NetSettings> settingsProvider,
            Action<AppNetworkRule> applyRuleCallback,
            Func<Task<bool>>? toggleHotspotCallback = null,
            Func<bool, Task<bool>>? toggleKillSwitchCallback = null)
        {
            _statusProvider = statusProvider;
            _appsProvider = appsProvider;
            _settingsProvider = settingsProvider;
            _applyRuleCallback = applyRuleCallback;
            _toggleHotspotCallback = toggleHotspotCallback;
            _toggleKillSwitchCallback = toggleKillSwitchCallback;
        }

        public bool Start(int port, string token)
        {
            Stop();
            LastError = "";
            if (port < 1024 || port > 65535) port = 9845;

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://+:{port}/");
                _listener.Start();
            }
            catch
            {
                try { _listener?.Close(); } catch { }
                try
                {
                    _listener = new HttpListener();
                    _listener.Prefixes.Add($"http://localhost:{port}/");
                    _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                    _listener.Start();
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Stop();
                    return false;
                }
            }

            _cts = new CancellationTokenSource();
            _ = Task.Run(() => ListenLoopAsync(_listener, token, _cts.Token));
            return true;
        }

        public void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); _listener?.Close(); } catch { }
            _cts = null;
            _listener = null;
        }

        private async Task ListenLoopAsync(HttpListener listener, string requiredToken, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && listener.IsListening)
            {
                try
                {
                    var ctx = await listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequestAsync(ctx, requiredToken), ct);
                }
                catch
                {
                    break;
                }
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext ctx, string requiredToken)
        {
            try
            {
                if (!string.IsNullOrEmpty(requiredToken))
                {
                    string reqPath = ctx.Request.Url?.AbsolutePath?.TrimEnd('/').ToLowerInvariant() ?? "";
                    bool isPhoneShell = ctx.Request.HttpMethod == "GET" && (reqPath == "" || reqPath == "/index.htm" || reqPath == "/index.html" || reqPath == "/phone");
                    if (!isPhoneShell)
                    {
                        string? supplied = ctx.Request.Headers["X-CryoNet-Token"] ?? ctx.Request.QueryString["token"];
                        if (!string.Equals(supplied, requiredToken, StringComparison.Ordinal))
                        {
                            ctx.Response.StatusCode = 401;
                            await WriteJsonAsync(ctx.Response, new { error = "Unauthorized" });
                            return;
                        }
                    }
                }

                string path = ctx.Request.Url?.AbsolutePath?.TrimEnd('/').ToLowerInvariant() ?? "";
                if (ctx.Request.HttpMethod == "GET" && (path == "" || path == "/index.htm" || path == "/index.html" || path == "/phone"))
                {
                    await WriteHtmlAsync(ctx.Response, BuildPhoneSkinHtml(requiredToken));
                    return;
                }

                if (ctx.Request.HttpMethod == "GET" && path == "/api/status")
                {
                    object payload = _statusProvider?.Invoke() ?? new { ok = true };
                    await WriteJsonAsync(ctx.Response, payload);
                    return;
                }

                if (ctx.Request.HttpMethod == "GET" && path == "/api/apps")
                {
                    object payload = _appsProvider?.Invoke() ?? Array.Empty<object>();
                    await WriteJsonAsync(ctx.Response, payload);
                    return;
                }

                if (ctx.Request.HttpMethod == "GET" && path == "/api/rules")
                {
                    var s = _settingsProvider?.Invoke();
                    await WriteJsonAsync(ctx.Response, new
                    {
                        appRules = s?.AppRules.Values.ToList() ?? new List<AppNetworkRule>(),
                        filters = s?.CustomFilters ?? new List<CustomFilterRule>(),
                        quotas = s?.Quotas ?? new List<QuotaRule>(),
                        schedules = s?.Schedules ?? new List<RuleScheduleEntry>()
                    });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/profile/set")
                {
                    using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync();
                    using var doc = JsonDocument.Parse(body);
                    string profStr = doc.RootElement.TryGetProperty("profile", out var pEl) ? (pEl.GetString() ?? "") : "";
                    var s = _settingsProvider?.Invoke();
                    if (s != null && Enum.TryParse<ShapingProfile>(profStr, ignoreCase: true, out var prof))
                    {
                        await ShapingProfileService.ApplyProfileAndSyncAsync(s, prof);
                        await WriteJsonAsync(ctx.Response, new { ok = true, profile = prof.ToString() });
                        return;
                    }
                    ctx.Response.StatusCode = 400;
                    await WriteJsonAsync(ctx.Response, new { error = "Invalid profile" });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/rules/set")
                {
                    using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync();
                    var rule = JsonSerializer.Deserialize<AppNetworkRule>(body, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (rule != null && !string.IsNullOrWhiteSpace(rule.ExePath))
                    {
                        _applyRuleCallback?.Invoke(rule);
                        await WriteJsonAsync(ctx.Response, new { ok = true, exe = rule.ExePath, action = rule.Action.ToString() });
                        return;
                    }
                    ctx.Response.StatusCode = 400;
                    await WriteJsonAsync(ctx.Response, new { error = "Invalid rule payload" });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/hotspot/toggle")
                {
                    bool ok = _toggleHotspotCallback != null && await _toggleHotspotCallback();
                    await WriteJsonAsync(ctx.Response, new { ok });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/dns/flush")
                {
                    bool ok = await Task.Run(DnsService.FlushDnsCache);
                    await WriteJsonAsync(ctx.Response, new { ok });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/dns/set")
                {
                    using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync();
                    using var doc = JsonDocument.Parse(body);
                    string presetId = doc.RootElement.TryGetProperty("presetId", out var el) ? (el.GetString() ?? "") : "";
                    var preset = DnsService.Presets.FirstOrDefault(p => p.Id.Equals(presetId, StringComparison.OrdinalIgnoreCase));
                    var s = _settingsProvider?.Invoke();
                    var adapters = NetworkMonitorService.GetAdapters();
                    var adapter = (!string.IsNullOrEmpty(s?.SelectedAdapterId) ? adapters.FirstOrDefault(a => a.Id == s.SelectedAdapterId) : null)
                                  ?? adapters.FirstOrDefault(a => a.IsUp);
                    bool ok = preset != null && adapter != null && await Task.Run(() => DnsService.ApplyPreset(adapter.Name, preset, enableDoh: true));
                    await WriteJsonAsync(ctx.Response, new { ok, preset = preset?.Name ?? "" });
                    return;
                }

                if (ctx.Request.HttpMethod == "POST" && path == "/api/killswitch/toggle")
                {
                    var s = _settingsProvider?.Invoke();
                    bool next = !(s?.KillSwitchActive ?? false);
                    bool ok = _toggleKillSwitchCallback != null && await _toggleKillSwitchCallback(next);
                    await WriteJsonAsync(ctx.Response, new { ok, killSwitchActive = s?.KillSwitchActive ?? false });
                    return;
                }

                ctx.Response.StatusCode = 404;
                await WriteJsonAsync(ctx.Response, new { error = "Not found" });
            }
            catch (Exception ex)
            {
                try
                {
                    ctx.Response.StatusCode = 500;
                    await WriteJsonAsync(ctx.Response, new { error = ex.Message });
                }
                catch { }
            }
        }

        private static async Task WriteHtmlAsync(HttpListenerResponse resp, string html)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(html);
            resp.ContentType = "text/html; charset=utf-8";
            resp.ContentLength64 = bytes.Length;
            await resp.OutputStream.WriteAsync(bytes);
            resp.Close();
        }

        internal static string BuildPhoneSkinHtml(string hasToken)
        {
            string tokPrompt = string.IsNullOrEmpty(hasToken) ? "" : "const t=localStorage.getItem('cryonet_tok')||prompt('Enter CryoNet Token:')||'';if(t)localStorage.setItem('cryonet_tok',t);";
            string html = """
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"/><meta name="viewport" content="width=device-width,initial-scale=1"/>
            <title>CryoNet Mobile Monitor</title>
            <style>
            :root{--bg:#141414;--card:#1c1c1c;--border:#2b88d8;--muted:#9ca3af;--text:#f3f4f6}
            body{margin:0;padding:16px;background:var(--bg);color:var(--text);font-family:Segoe UI,sans-serif}
            .card{background:var(--card);border:1px solid var(--border);border-radius:6px;padding:14px;margin-bottom:12px}
            .grid{display:grid;grid-template-columns:1fr 1fr 1fr;gap:8px;text-align:center}
            .val{font-size:18px;font-weight:700;margin-top:4px}.dl{color:#4fc3f7}.ul{color:#c6d85d}.pg{color:#4ade80}
            .sub{font-size:11px;color:var(--muted);margin-top:8px;text-align:center}
            .profiles{display:grid;grid-template-columns:1fr 1fr;gap:6px;margin-top:8px}
            .row{display:flex;justify-content:space-between;align-items:center;padding:8px 0;border-bottom:1px solid #292929;font-size:13px;gap:8px}
            button{background:#242424;color:var(--text);border:1px solid #3f3f46;border-radius:4px;padding:6px 10px;cursor:pointer;font-size:12px}
            button.active{background:#2b88d8;border-color:#2b88d8;color:#fff;font-weight:600}
            button.danger{border-color:#7f1d1d;color:#fca5a5}
            </style></head><body>
            <div class="card">
            <h3 style="margin:0 0 10px">CryoNet Live Mobile Skin</h3>
            <div class="grid">
            <div><div>Download</div><div id="dl" class="val dl">0 B/s</div></div>
            <div><div>Upload</div><div id="ul" class="val ul">0 B/s</div></div>
            <div><div>Ping</div><div id="pg" class="val pg">-- ms</div></div>
            </div>
            <canvas id="spk" width="320" height="52" style="width:100%;height:52px;margin-top:8px;background:#121212;border-radius:4px"></canvas>
            <div id="meta" class="sub">Jitter 0 ms · Loss 0% · Profile: Balanced</div>
            <div class="profiles">
            <button id="p_Balanced" onclick="setProfile('Balanced')">Balanced</button>
            <button id="p_Gaming" onclick="setProfile('Gaming')">Gaming</button>
            <button id="p_Streaming" onclick="setProfile('Streaming')">Streaming</button>
            <button id="p_MaxDownload" onclick="setProfile('MaxDownload')">Max Download</button>
            </div>
            <div class="profiles" style="margin-top:6px">
            <button onclick="postApi('/api/hotspot/toggle',{})">Toggle Hotspot</button>
            <button onclick="postApi('/api/dns/flush',{})">Flush DNS</button>
            <button onclick="postApi('/api/dns/set',{presetId:'cloudflare'})">DNS: Cloudflare</button>
            <button id="btnKs" class="danger" onclick="postApi('/api/killswitch/toggle',{})">Freeze Internet</button>
            </div>
            </div>
            <div class="card"><h4 style="margin:0 0 8px">Active Connections</h4><div id="apps">Loading...</div></div>
            <script>
            __TOKPROMPT__
            const dlHist=[],ulHist=[];
            function hdr(){const k=localStorage.getItem('cryonet_tok');return k?{'X-CryoNet-Token':k,'Content-Type':'application/json'}:{'Content-Type':'application/json'}}
            function fmt(b){return b<1024?b.toFixed(0)+' B/s':b<1048576?(b/1024).toFixed(1)+' KB/s':(b/1048576).toFixed(2)+' MB/s'}
            async function postApi(u,b){await fetch(u,{method:'POST',headers:hdr(),body:JSON.stringify(b)});tick()}
            async function setPrio(exe,p){await postApi('/api/rules/set',{exePath:exe,priority:p,action:0})}
            async function setBlock(exe,blk){await postApi('/api/rules/set',{exePath:exe,action:blk?1:0})}
            async function setProfile(name){await postApi('/api/profile/set',{profile:name})}
            function drawSpk(){const c=document.getElementById('spk'),x=c.getContext('2d'),w=c.width,h=c.height;x.clearRect(0,0,w,h);const mx=Math.max(32768,...dlHist,...ulHist);const line=(a,col)=>{if(a.length<2)return;x.strokeStyle=col;x.lineWidth=1.8;x.beginPath();a.forEach((v,i)=>{const px=i*(w/Math.max(1,a.length-1)),py=h-4-(v/mx)*(h-8);i?x.lineTo(px,py):x.moveTo(px,py)});x.stroke()};line(dlHist,'#4fc3f7');line(ulHist,'#c6d85d')}
            async function tick(){
              try{
                const s=await (await fetch('/api/status',{headers:hdr()})).json();
                document.getElementById('dl').textContent=fmt(s.downloadBps||0);
                document.getElementById('ul').textContent=fmt(s.uploadBps||0);
                document.getElementById('pg').textContent=(s.pingMs||0)+' ms';
                dlHist.push(s.downloadBps||0);ulHist.push(s.uploadBps||0);if(dlHist.length>30){dlHist.shift();ulHist.shift()}drawSpk();
                document.getElementById('meta').textContent=`Jitter ${s.jitterMs||0} ms · Loss ${s.lossPercent||0}% · Reply ${s.replyPercent??100}% · Profile: ${s.shapingProfile||'Balanced'}`;
                const ks=document.getElementById('btnKs');if(ks)ks.textContent=s.killSwitchActive?'UNFREEZE Internet':'Freeze Internet';
                ['Balanced','Gaming','Streaming','MaxDownload'].forEach(p=>{const el=document.getElementById('p_'+p);if(el)el.className=(s.shapingProfile===p)?'active':''});
                const apps=await (await fetch('/api/apps',{headers:hdr()})).json();
                document.getElementById('apps').innerHTML=apps.length?apps.slice(0,15).map(a=>`<div class="row"><div><b>${a.appName}</b><br/><small>↓${fmt(a.downloadBytesPerSec)} · ↑${fmt(a.uploadBytesPerSec)} · ${a.priority} · ${a.action}</small></div><div><button onclick="setPrio('${a.exePath.replaceAll('\\','\\\\')}',1)">High</button><button onclick="setPrio('${a.exePath.replaceAll('\\','\\\\')}',2)">Low</button><button class="danger" onclick="setBlock('${a.exePath.replaceAll('\\','\\\\')}',${a.action!=='Block'})">${a.action==='Block'?'Allow':'Block'}</button></div></div>`).join(''):'<div class="sub">No active apps right now.</div>';
              }catch(e){}
            }
            tick();setInterval(tick,1500);
            </script></body></html>
            """;
            return html.Replace("__TOKPROMPT__", tokPrompt);
        }

        private static async Task WriteJsonAsync(HttpListenerResponse resp, object payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
            resp.ContentType = "application/json; charset=utf-8";
            resp.ContentLength64 = bytes.Length;
            await resp.OutputStream.WriteAsync(bytes);
            resp.Close();
        }

        public static async Task<string> FetchRemoteJsonAsync(string baseUrl, string endpoint, string token)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var req = new HttpRequestMessage(HttpMethod.Get, baseUrl.TrimEnd('/') + endpoint);
            if (!string.IsNullOrEmpty(token)) req.Headers.TryAddWithoutValidation("X-CryoNet-Token", token);
            using var resp = await http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync();
        }

        public void Dispose() => Stop();
    }
}
