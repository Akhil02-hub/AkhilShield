using System.Diagnostics;
using System.Drawing;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using AkhilShield.Core.Ipc;
using AkhilShield.Core.Models;
using AkhilShield.Core.Security;
using AkhilShield.Core.Storage;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AkhilShield.Desktop;

public sealed class MainForm : Form
{
    private const string VirtualHost = "app.akhilshield.local";
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private readonly LocalDatabase _db;
    private readonly ScreenProtectionService _screenService = new();
    private readonly DefenderService _defenderService = new();
    private readonly ProcessMonitorService _processService = new();
    private readonly StartupSecurityService _startupService = new();
    private readonly InputSafetyService _inputSafetyService = new();
    private readonly ClipboardPrivacyService _clipboardService = new();
    private readonly System.Windows.Forms.Timer _clipboardTimer = new();
    private PrivateWindow? _privateWindow;
    private bool _screenProtectionEnabled;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public MainForm(LocalDatabase db)
    {
        _db = db;

        Text = "Akhil Shield — Windows Privacy & Security Suite";
        Size = new Size(1440, 900);
        MinimumSize = new Size(1024, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(10, 13, 20);

        Controls.Add(_webView);

        _clipboardTimer.Tick += (_, _) => _clipboardService.ClearClipboardNow();
        ApplyInitialSettings();
        _ = InitializeWebViewAsync();
        EnsureAgentRunning();
    }

    private void ApplyInitialSettings()
    {
        var settings = _db.LoadSettings();
        if (settings.EnableScreenProtectionOnLaunch)
        {
            _screenProtectionEnabled = true;
        }
        ConfigureClipboardTimer(settings);
        if (settings.StartMinimized)
        {
            WindowState = FormWindowState.Minimized;
        }
    }

    private void ConfigureClipboardTimer(AppSettings settings)
    {
        _clipboardTimer.Stop();
        if (settings.ClipboardAutoClearEnabled && settings.ClipboardAutoClearSeconds >= 10)
        {
            _clipboardTimer.Interval = settings.ClipboardAutoClearSeconds * 1000;
            _clipboardTimer.Start();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_screenProtectionEnabled)
        {
            _screenService.ApplyToWindow(Handle, true, _privateWindow is { IsDisposed: false });
        }
    }

    private async Task InitializeWebViewAsync()
    {
        string userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AkhilShield", "WebView2");

        var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        await _webView.EnsureCoreWebView2Async(env);

        var core = _webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.AreDevToolsEnabled = Debugger.IsAttached;

        string frontendPath = ResolveFrontendPath();
        core.SetVirtualHostNameToFolderMapping(
            VirtualHost,
            frontendPath,
            CoreWebView2HostResourceAccessKind.Allow);

        // Restrict navigation strictly to trusted local virtual host
        core.NavigationStarting += (_, args) =>
        {
            if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) ||
                !uri.Host.Equals(VirtualHost, StringComparison.OrdinalIgnoreCase))
            {
                args.Cancel = true;
            }
        };

        core.WebMessageReceived += async (_, args) =>
        {
            await HandleWebMessageAsync(args.TryGetWebMessageAsString());
        };

        core.Navigate($"https://{VirtualHost}/index.html");
    }

    private static string ResolveFrontendPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string packaged = Path.Combine(baseDir, "frontend");
        if (Directory.Exists(packaged)) return packaged;

        string devPath = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "frontend"));
        return Directory.Exists(devPath) ? devPath : baseDir;
    }

    private async Task HandleWebMessageAsync(string rawJson)
    {
        WebBridgeRequest? req;
        try
        {
            req = JsonSerializer.Deserialize<WebBridgeRequest>(rawJson);
        }
        catch
        {
            return;
        }

        if (req == null || string.IsNullOrWhiteSpace(req.RequestId) || string.IsNullOrWhiteSpace(req.Action))
            return;

        WebBridgeResponse response;
        try
        {
            object? payload = await DispatchActionAsync(req.Action, req.Params);
            response = new WebBridgeResponse { RequestId = req.RequestId, Ok = true, Payload = payload };
        }
        catch (Exception ex)
        {
            response = new WebBridgeResponse { RequestId = req.RequestId, Ok = false, Error = ex.Message };
        }

        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(response, JsonOpts));
    }

    private async Task<object?> DispatchActionAsync(string action, JsonElement? parameters)
    {
        switch (action)
        {
            case "getFullSnapshot":
                return await BuildSnapshotAsync();

            case "setScreenProtection":
            {
                bool enabled = parameters?.TryGetProperty("enabled", out var el) == true && el.GetBoolean();
                _screenProtectionEnabled = enabled;
                var sp = _screenService.ApplyToWindow(Handle, enabled, _privateWindow is { IsDisposed: false });
                _db.AddEvent(new SecurityEvent
                {
                    Category = "Screen protection changes",
                    Severity = "Informational",
                    Description = enabled ? "Screen protection enabled for Akhil Shield windows." : "Screen protection disabled.",
                    Source = "AkhilShield.Desktop"
                });
                return sp;
            }

            case "openPrivateWindow":
                OpenPrivateWindow();
                return new { opened = true };

            case "openWindowsSecurity":
                _defenderService.OpenWindowsSecurity();
                return new { opened = true };

            case "openFileLocation":
            {
                string? path = parameters?.TryGetProperty("path", out var p) == true ? p.GetString() : null;
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    throw new FileNotFoundException("Executable file does not exist.");
                Process.Start("explorer.exe", $"/select,\"{path}\"");
                return new { opened = true };
            }

            case "verifyFileSignature":
            {
                string? path = parameters?.TryGetProperty("path", out var p) == true ? p.GetString() : null;
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    throw new FileNotFoundException("File not found.");
                var (isSigned, status, publisher) = ProcessMonitorService.VerifyAuthenticode(path);
                return new { isSigned, status, publisher };
            }

            case "allowlistProcess":
            {
                string name = parameters?.GetProperty("processName").GetString() ?? "Unknown";
                string? path = parameters?.TryGetProperty("executablePath", out var p) == true ? p.GetString() : null;
                string? sha = parameters?.TryGetProperty("sha256", out var s) == true ? s.GetString() : null;
                _db.AddAllowlist(name, path, sha);
                _db.AddEvent(new SecurityEvent
                {
                    Category = "Process activity",
                    Severity = "Informational",
                    Description = $"User added '{name}' to process allowlist.",
                    Source = "AkhilShield.Desktop",
                    RelatedProcess = path ?? name
                });
                return new { allowlisted = true };
            }

            case "disableStartupItem":
            {
                string id = parameters?.GetProperty("id").GetString() ?? "";
                string loc = parameters?.GetProperty("location").GetString() ?? "";
                string name = parameters?.GetProperty("name").GetString() ?? "";
                bool ok = _startupService.DisableUserStartupItem(id, loc, name);
                if (!ok) throw new InvalidOperationException("Startup entry cannot be disabled automatically from this location.");
                _db.AddEvent(new SecurityEvent
                {
                    Category = "Startup changes",
                    Severity = "Low",
                    Description = $"Disabled startup entry '{name}' ({loc}).",
                    Source = "AkhilShield.Desktop"
                });
                return new { disabled = true };
            }

            case "acknowledgeEvent":
            {
                string id = parameters?.GetProperty("eventId").GetString() ?? "";
                _db.AcknowledgeEvent(id);
                return new { acknowledged = true };
            }

            case "clearClipboardNow":
                return new { cleared = _clipboardService.ClearClipboardNow() };

            case "updateSettings":
            {
                var updated = JsonSerializer.Deserialize<AppSettings>(parameters!.Value.GetRawText(), JsonOpts) ?? new AppSettings();
                _db.SaveSettings(updated);
                ConfigureClipboardTimer(updated);
                return updated;
            }

            case "resetSettings":
            {
                var defaults = new AppSettings();
                _db.SaveSettings(defaults);
                ConfigureClipboardTimer(defaults);
                return defaults;
            }

            case "deleteLocalHistory":
                _db.DeleteLocalHistory();
                return new { deleted = true };

            case "exportDiagnostics":
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string path = _db.ExportDiagnostics(Path.Combine(docs, "AkhilShield"));
                return new { path };
            }

            default:
                throw new InvalidOperationException($"Unsupported bridge action '{action}'.");
        }
    }

    private void OpenPrivateWindow()
    {
        if (_privateWindow is { IsDisposed: false })
        {
            _privateWindow.Activate();
            return;
        }
        _privateWindow = new PrivateWindow(_screenService);
        _privateWindow.Show(this);
    }

    private async Task<SecuritySnapshot> BuildSnapshotAsync()
    {
        var settings = _db.LoadSettings();
        var defender = await _defenderService.QueryStatusAsync();
        var (hashes, paths) = _db.GetAllowlist();
        var processes = _processService.CaptureRunningProcesses(hashes, paths);
        var startup = _startupService.GetStartupItems();
        var events = _db.GetRecentEvents();
        var agentState = await QueryAgentPingAsync();

        var spState = _screenService.QueryWindow(Handle, _privateWindow is { IsDisposed: false });
        int needsReview = processes.Count(p => p.RiskLabel == "Needs review" || p.RiskLabel == "Detection reported");

        var procState = new ProcessMonitorState
        {
            Status = agentState.Connected
                ? (needsReview > 0 ? SecurityStatus.Limited : SecurityStatus.Protected)
                : SecurityStatus.Limited,
            AgentRunning = agentState.Connected,
            TrackedCount = processes.Count,
            NeedsReviewCount = needsReview
        };

        var inputState = _inputSafetyService.Assess(defender, procState);

        string overall = SecurityStatus.Protected;
        if (defender.Status == SecurityStatus.Attention || spState.Status == SecurityStatus.Attention)
            overall = SecurityStatus.Attention;
        else if (defender.Status != SecurityStatus.Protected || !spState.Active || !agentState.Connected || needsReview > 0)
            overall = SecurityStatus.Limited;

        return new SecuritySnapshot
        {
            AppVersion = "1.0.0",
            CheckedAtUtc = DateTime.UtcNow.ToString("O"),
            Dashboard = new DashboardState
            {
                OverallStatus = overall,
                ScreenProtection = spState,
                InputSafety = inputState,
                Defender = defender,
                ProcessMonitor = procState,
                Agent = agentState
            },
            Processes = processes,
            StartupItems = startup,
            Events = events,
            Settings = settings
        };
    }

    private static async Task<AgentState> QueryAgentPingAsync()
    {
        try
        {
            await using var client = new NamedPipeClientStream(".", IpcConstants.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(400);
            using var reader = new StreamReader(client, Encoding.UTF8, leaveOpen: true);
            await using var writer = new StreamWriter(client, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

            await writer.WriteLineAsync(JsonSerializer.Serialize(new IpcMessage("ping")));
            string? raw = await reader.ReadLineAsync();
            if (raw == null) return new AgentState { Connected = false };

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("Ok", out var okEl) && okEl.GetBoolean() &&
                doc.RootElement.TryGetProperty("Data", out var dataEl))
            {
                int? pid = dataEl.TryGetProperty("pid", out var pidEl) ? pidEl.GetInt32() : null;
                string uptime = dataEl.TryGetProperty("uptime", out var upEl) ? upEl.GetString() ?? "—" : "—";
                return new AgentState { Connected = true, Pid = pid, Uptime = uptime };
            }
        }
        catch
        {
            // Agent not running or unreachable
        }
        return new AgentState { Connected = false };
    }

    private static void EnsureAgentRunning()
    {
        try
        {
            if (Process.GetProcessesByName("AkhilShield.Agent").Length > 0) return;
            string agentPath = Path.Combine(AppContext.BaseDirectory, "AkhilShield.Agent.exe");
            if (File.Exists(agentPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = agentPath,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
        }
        catch
        {
            // Non-fatal if agent binary isn't co-located during dev
        }
    }
}
