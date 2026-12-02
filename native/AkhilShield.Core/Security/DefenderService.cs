using System.Diagnostics;
using System.Text.Json;
using AkhilShield.Core.Models;

namespace AkhilShield.Core.Security;

public sealed class DefenderService
{
    public async Task<DefenderState> QueryStatusAsync(CancellationToken ct = default)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(
                "Get-MpComputerStatus | Select-Object AntivirusEnabled,RealTimeProtectionEnabled,AntispywareEnabled,AntivirusSignatureVersion,AntivirusSignatureLastUpdated,QuickScanAge | ConvertTo-Json -Compress");

            using var proc = Process.Start(psi);
            if (proc == null)
            {
                return Unavailable("Failed to start PowerShell for Defender check.");
            }

            string stdout = await proc.StandardOutput.ReadToEndAsync(ct);
            string stderr = await proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);

            if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            {
                return Unavailable(string.IsNullOrWhiteSpace(stderr)
                    ? "Microsoft Defender status unavailable on this system."
                    : stderr.Trim());
            }

            using var doc = JsonDocument.Parse(stdout);
            var root = doc.RootElement;

            bool av = root.TryGetProperty("AntivirusEnabled", out var avEl) && avEl.ValueKind == JsonValueKind.True;
            bool rtp = root.TryGetProperty("RealTimeProtectionEnabled", out var rtpEl) && rtpEl.ValueKind == JsonValueKind.True;
            string sigVer = root.TryGetProperty("AntivirusSignatureVersion", out var svEl) ? svEl.GetString() ?? "—" : "—";

            string lastUpdated = "—";
            bool? sigCurrent = null;
            if (root.TryGetProperty("AntivirusSignatureLastUpdated", out var luEl))
            {
                var raw = luEl.ToString();
                if (DateTime.TryParse(raw, out var dt))
                {
                    lastUpdated = dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                    sigCurrent = (DateTime.UtcNow - dt.ToUniversalTime()).TotalDays <= 7;
                }
                else
                {
                    lastUpdated = raw;
                }
            }

            int? scanAge = root.TryGetProperty("QuickScanAge", out var qaEl) && qaEl.TryGetInt32(out var days) ? days : null;

            string status = (av && rtp && sigCurrent != false)
                ? SecurityStatus.Protected
                : (av || rtp ? SecurityStatus.Limited : SecurityStatus.Attention);

            return new DefenderState
            {
                Status = status,
                AntivirusEnabled = av,
                RealTimeProtectionEnabled = rtp,
                SignatureCurrent = sigCurrent,
                SignatureVersion = sigVer,
                LastUpdated = lastUpdated,
                QuickScanAgeDays = scanAge
            };
        }
        catch (Exception ex)
        {
            return Unavailable($"Defender query failed: {ex.Message}");
        }
    }

    public void OpenWindowsSecurity()
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "windowsdefender://",
            UseShellExecute = true
        });
    }

    private static DefenderState Unavailable(string error) => new()
    {
        Status = SecurityStatus.Unavailable,
        AntivirusEnabled = null,
        RealTimeProtectionEnabled = null,
        SignatureCurrent = null,
        Error = error
    };
}
