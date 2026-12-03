using AkhilShield.Core.Ipc;
using AkhilShield.Core.Models;
using AkhilShield.Core.Security;
using AkhilShield.Core.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace AkhilShield.Tests;

public sealed class SecurityCoreTests
{
    [Fact]
    public void IpcValidation_RejectsMalformedAndOversizedPayloads()
    {
        Assert.False(PipeSecurityHelper.TryValidateMessage("{not-json", out _, out _));
        Assert.False(PipeSecurityHelper.TryValidateMessage("{}", out _, out _));

        string oversized = new string('a', IpcConstants.MaxMessageBytes + 100);
        Assert.False(PipeSecurityHelper.TryValidateMessage(oversized, out _, out _));

        Assert.True(PipeSecurityHelper.TryValidateMessage("{\"command\":\"ping\"}", out var msg, out _));
        Assert.Equal("ping", msg!.Command);
    }

    [Fact]
    public void ProcessRiskClassification_NeverMarksUnsignedAloneAsMalicious()
    {
        var unsignedNormal = new ProcessMonitorService.FileTrustInfo("abc", false, "Unsigned", null);
        Assert.Equal("Unknown", ProcessMonitorService.ClassifyRisk("customapp", @"C:\Apps\customapp.exe", unsignedNormal, allowlisted: false));

        Assert.Equal("Needs review", ProcessMonitorService.ClassifyRisk("installer", @"C:\Users\Test\AppData\Local\Temp\setup.exe", unsignedNormal, allowlisted: false));

        Assert.Equal("Trusted", ProcessMonitorService.ClassifyRisk("installer", @"C:\Users\Test\AppData\Local\Temp\setup.exe", unsignedNormal, allowlisted: true));

        var signed = new ProcessMonitorService.FileTrustInfo("def", true, "Valid Authenticode", "Microsoft Corporation");
        Assert.Equal("Trusted", ProcessMonitorService.ClassifyRisk("notepad", @"C:\Windows\System32\notepad.exe", signed, allowlisted: false));
    }

    [Fact]
    public void LocalDatabase_DpapiSettingsAndRetentionWork()
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"akhilshield-test-{Guid.NewGuid():N}.db");
        try
        {
            using var db = new LocalDatabase(tempDb);

            var settings = new AppSettings { RetentionDays = 14, ClipboardAutoClearEnabled = true };
            db.SaveSettings(settings);
            var loaded = db.LoadSettings();
            Assert.Equal(14, loaded.RetentionDays);
            Assert.True(loaded.ClipboardAutoClearEnabled);

            db.AddEvent(new SecurityEvent
            {
                EventId = "old-ev",
                TimestampUtc = DateTime.UtcNow.AddDays(-40).ToString("O"),
                Category = "Process activity",
                Severity = "Informational",
                Description = "Old event",
                Source = "Test"
            });
            db.AddEvent(new SecurityEvent
            {
                EventId = "new-ev",
                TimestampUtc = DateTime.UtcNow.ToString("O"),
                Category = "Process activity",
                Severity = "Informational",
                Description = "Recent event",
                Source = "Test"
            });

            db.EnforceRetention(30);
            var events = db.GetRecentEvents();
            Assert.Single(events);
            Assert.Equal("new-ev", events[0].EventId);

            db.DeleteLocalHistory();
            Assert.Empty(db.GetRecentEvents());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    [Fact]
    public void InputSafety_ReportsHonestLimitationWhenDefenderUnavailable()
    {
        var svc = new InputSafetyService();
        var res = svc.Assess(
            new DefenderState { Status = SecurityStatus.Unavailable },
            new ProcessMonitorState { NeedsReviewCount = 0 });

        Assert.Equal(SecurityStatus.Limited, res.Status);
        Assert.Contains("cannot provide kernel keystroke encryption", res.Summary);
    }
}
