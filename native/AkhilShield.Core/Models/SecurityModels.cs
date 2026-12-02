using System.Text.Json.Serialization;

namespace AkhilShield.Core.Models;

public static class SecurityStatus
{
    public const string Protected = "Protected";
    public const string Limited = "Limited protection";
    public const string Attention = "Attention required";
    public const string Unavailable = "Not available";
}

public sealed class SecuritySnapshot
{
    public string AppVersion { get; set; } = "1.0.0";
    public string CheckedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public DashboardState Dashboard { get; set; } = new();
    public List<ProcessEntry> Processes { get; set; } = new();
    public List<StartupEntry> StartupItems { get; set; } = new();
    public List<SecurityEvent> Events { get; set; } = new();
    public AppSettings Settings { get; set; } = new();
}

public sealed class DashboardState
{
    public string OverallStatus { get; set; } = SecurityStatus.Unavailable;
    public ScreenProtectionState ScreenProtection { get; set; } = new();
    public InputSafetyState InputSafety { get; set; } = new();
    public DefenderState Defender { get; set; } = new();
    public ProcessMonitorState ProcessMonitor { get; set; } = new();
    public AgentState Agent { get; set; } = new();
}

public sealed class ScreenProtectionState
{
    public string Status { get; set; } = SecurityStatus.Unavailable;
    public bool Active { get; set; }
    public string Scope { get; set; } = "Akhil Shield windows";
    public string ApiResult { get; set; } = "Not queried";
    public bool PrivateWindowOpen { get; set; }
}

public sealed class InputSafetyState
{
    public string Status { get; set; } = SecurityStatus.Limited;
    public string Summary { get; set; } = string.Empty;
}

public sealed class DefenderState
{
    public string Status { get; set; } = SecurityStatus.Unavailable;
    public bool? AntivirusEnabled { get; set; }
    public bool? RealTimeProtectionEnabled { get; set; }
    public bool? SignatureCurrent { get; set; }
    public string SignatureVersion { get; set; } = "—";
    public string LastUpdated { get; set; } = "—";
    public int? QuickScanAgeDays { get; set; }
    public string? Error { get; set; }
}

public sealed class ProcessMonitorState
{
    public string Status { get; set; } = SecurityStatus.Unavailable;
    public bool AgentRunning { get; set; }
    public int TrackedCount { get; set; }
    public int NeedsReviewCount { get; set; }
}

public sealed class AgentState
{
    public bool Connected { get; set; }
    public int? Pid { get; set; }
    public string Uptime { get; set; } = "—";
}

public sealed class ProcessEntry
{
    public int Pid { get; set; }
    public int? ParentPid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public bool IsSigned { get; set; }
    public string SignatureStatus { get; set; } = "Unknown";
    public string? Publisher { get; set; }
    public string? Sha256 { get; set; }
    public string? StartTimeUtc { get; set; }
    public string RunningState { get; set; } = "Running";
    public string RiskLabel { get; set; } = "Unknown";
    public bool Allowlisted { get; set; }
}

public sealed class StartupEntry
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Publisher { get; set; }
    public string? FilePath { get; set; }
    public string Location { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool CanDisable { get; set; }
}

public sealed class SecurityEvent
{
    public string EventId { get; set; } = Guid.NewGuid().ToString("N");
    public string TimestampUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public string Category { get; set; } = "Application security events";
    public string Severity { get; set; } = "Informational";
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = "AkhilShield.Core";
    public string? RelatedProcess { get; set; }
    public string? RecommendedAction { get; set; }
    public bool Acknowledged { get; set; }
}

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool RunBackgroundMonitoring { get; set; } = true;
    public bool EnableScreenProtectionOnLaunch { get; set; }
    public bool NotificationsEnabled { get; set; } = true;
    public int RetentionDays { get; set; } = 30;
    public bool ClipboardAutoClearEnabled { get; set; }
    public int ClipboardAutoClearSeconds { get; set; } = 60;
}

public sealed class WebBridgeRequest
{
    [JsonPropertyName("version")]
    public int Version { get; set; }

    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("params")]
    public System.Text.Json.JsonElement? Params { get; set; }
}

public sealed class WebBridgeResponse
{
    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("payload")]
    public object? Payload { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
