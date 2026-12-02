using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using AkhilShield.Core.Ipc;
using AkhilShield.Core.Models;
using AkhilShield.Core.Security;
using AkhilShield.Core.Storage;

namespace AkhilShield.Agent;

internal static class Program
{
    private static readonly DateTime StartedAtUtc = DateTime.UtcNow;

    public static async Task Main(string[] args)
    {
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AkhilShield");
        string dbPath = Path.Combine(appDataDir, "AkhilShield.db");

        using var db = new LocalDatabase(dbPath);
        var procService = new ProcessMonitorService();
        var knownPids = new HashSet<int>();

        db.AddEvent(new SecurityEvent
        {
            Category = "Application security events",
            Severity = "Informational",
            Description = $"AkhilShield.Agent started (PID {Environment.ProcessId}, standard-user privilege).",
            Source = "AkhilShield.Agent"
        });

        Task monitorTask = RunProcessLifecycleLoopAsync(db, procService, knownPids, cts.Token);
        Task pipeTask = RunIpcServerAsync(db, procService, cts.Token);

        await Task.WhenAll(monitorTask, pipeTask);
    }

    private static async Task RunProcessLifecycleLoopAsync(
        LocalDatabase db,
        ProcessMonitorService procService,
        HashSet<int> knownPids,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var (hashes, paths) = db.GetAllowlist();
                var running = procService.CaptureRunningProcesses(hashes, paths);
                var currentPids = running.Select(p => p.Pid).ToHashSet();

                foreach (var proc in running)
                {
                    if (knownPids.Add(proc.Pid))
                    {
                        db.RecordProcessLifecycle(
                            proc.Pid,
                            proc.ParentPid,
                            proc.Name,
                            proc.ExecutablePath,
                            proc.Sha256,
                            proc.SignatureStatus,
                            "Start");

                        if (proc.RiskLabel == "Needs review")
                        {
                            db.AddEvent(new SecurityEvent
                            {
                                Category = "Process activity",
                                Severity = "Medium",
                                Description = $"Unsigned process launched from temp/downloads: {proc.Name} (PID {proc.Pid}).",
                                Source = "AkhilShield.Agent",
                                RelatedProcess = proc.ExecutablePath ?? proc.Name,
                                RecommendedAction = "Inspect digital signature and file location in Process Monitor."
                            });
                        }
                    }
                }

                knownPids.RemoveWhere(pid => !currentPids.Contains(pid));
                var settings = db.LoadSettings();
                db.EnforceRetention(settings.RetentionDays);
            }
            catch (Exception ex)
            {
                db.AddEvent(new SecurityEvent
                {
                    Category = "Monitoring errors",
                    Severity = "Low",
                    Description = $"Process monitoring cycle error: {ex.Message}",
                    Source = "AkhilShield.Agent"
                });
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task RunIpcServerAsync(
        LocalDatabase db,
        ProcessMonitorService procService,
        CancellationToken ct)
    {
        var pipeSecurity = PipeSecurityHelper.CreateCurrentUserOnlySecurity();

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = NamedPipeServerStreamAcl.Create(
                    IpcConstants.PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
                    4096,
                    4096,
                    pipeSecurity);

                await server.WaitForConnectionAsync(ct);

                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                await using var writer = new StreamWriter(server, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };

                string? line = await reader.ReadLineAsync(ct);
                if (line == null) continue;

                IpcReply reply;
                if (!PipeSecurityHelper.TryValidateMessage(line, out var msg, out string err) || msg == null)
                {
                    reply = new IpcReply(false, Error: err);
                }
                else
                {
                    reply = HandleCommand(msg, db, procService);
                }

                await writer.WriteLineAsync(JsonSerializer.Serialize(reply));
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(250, ct);
            }
        }
    }

    private static IpcReply HandleCommand(IpcMessage msg, LocalDatabase db, ProcessMonitorService procService)
    {
        switch (msg.Command)
        {
            case "ping":
                return new IpcReply(true, new
                {
                    pid = Environment.ProcessId,
                    uptime = (DateTime.UtcNow - StartedAtUtc).ToString(@"hh\:mm\:ss")
                });

            case "getProcesses":
                var (hashes, paths) = db.GetAllowlist();
                var list = procService.CaptureRunningProcesses(hashes, paths);
                return new IpcReply(true, list);

            default:
                return new IpcReply(false, Error: $"Unknown IPC command '{msg.Command}'.");
        }
    }
}
