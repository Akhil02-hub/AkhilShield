using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AkhilShield.Core.Models;
using Microsoft.Data.Sqlite;

namespace AkhilShield.Core.Storage;

public sealed class LocalDatabase : IDisposable
{
    private readonly string _dbPath;
    private readonly SqliteConnection _conn;
    private readonly object _lock = new();

    public LocalDatabase(string dbPath)
    {
        _dbPath = dbPath;
        Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);
        _conn = new SqliteConnection($"Data Source={_dbPath};Mode=ReadWriteCreate;Cache=Shared");
        _conn.Open();
        InitializeSchema();
    }

    private void InitializeSchema()
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA foreign_keys = ON;

                CREATE TABLE IF NOT EXISTS security_events (
                    event_id TEXT PRIMARY KEY,
                    timestamp_utc TEXT NOT NULL,
                    category TEXT NOT NULL,
                    severity TEXT NOT NULL,
                    description TEXT NOT NULL,
                    source TEXT NOT NULL,
                    related_process TEXT,
                    recommended_action TEXT,
                    acknowledged INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS idx_events_ts ON security_events(timestamp_utc DESC);

                CREATE TABLE IF NOT EXISTS process_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    pid INTEGER NOT NULL,
                    parent_pid INTEGER,
                    process_name TEXT NOT NULL,
                    executable_path TEXT,
                    sha256 TEXT,
                    signature_status TEXT,
                    event_type TEXT NOT NULL,
                    observed_at_utc TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS idx_proc_ts ON process_history(observed_at_utc DESC);

                CREATE TABLE IF NOT EXISTS allowlist (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    process_name TEXT NOT NULL,
                    executable_path TEXT,
                    sha256 TEXT,
                    added_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS settings (
                    key TEXT PRIMARY KEY,
                    value_encrypted_b64 TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS diagnostics (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    recorded_at_utc TEXT NOT NULL,
                    component TEXT NOT NULL,
                    level TEXT NOT NULL,
                    message TEXT NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();
        }
    }

    public void AddEvent(SecurityEvent ev)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                INSERT OR REPLACE INTO security_events
                (event_id, timestamp_utc, category, severity, description, source, related_process, recommended_action, acknowledged)
                VALUES ($id, $ts, $cat, $sev, $desc, $src, $proc, $rec, $ack);
                """;
            cmd.Parameters.AddWithValue("$id", ev.EventId);
            cmd.Parameters.AddWithValue("$ts", ev.TimestampUtc);
            cmd.Parameters.AddWithValue("$cat", ev.Category);
            cmd.Parameters.AddWithValue("$sev", ev.Severity);
            cmd.Parameters.AddWithValue("$desc", ev.Description);
            cmd.Parameters.AddWithValue("$src", ev.Source);
            cmd.Parameters.AddWithValue("$proc", (object?)ev.RelatedProcess ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$rec", (object?)ev.RecommendedAction ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$ack", ev.Acknowledged ? 1 : 0);
            cmd.ExecuteNonQuery();
        }
    }

    public List<SecurityEvent> GetRecentEvents(int limit = 200)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                SELECT event_id, timestamp_utc, category, severity, description, source, related_process, recommended_action, acknowledged
                FROM security_events
                ORDER BY timestamp_utc DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", limit);

            var list = new List<SecurityEvent>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new SecurityEvent
                {
                    EventId = reader.GetString(0),
                    TimestampUtc = reader.GetString(1),
                    Category = reader.GetString(2),
                    Severity = reader.GetString(3),
                    Description = reader.GetString(4),
                    Source = reader.GetString(5),
                    RelatedProcess = reader.IsDBNull(6) ? null : reader.GetString(6),
                    RecommendedAction = reader.IsDBNull(7) ? null : reader.GetString(7),
                    Acknowledged = reader.GetInt32(8) == 1
                });
            }
            return list;
        }
    }

    public void AcknowledgeEvent(string eventId)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "UPDATE security_events SET acknowledged = 1 WHERE event_id = $id;";
            cmd.Parameters.AddWithValue("$id", eventId);
            cmd.ExecuteNonQuery();
        }
    }

    public void RecordProcessLifecycle(int pid, int? ppid, string name, string? path, string? sha256, string sigStatus, string eventType)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO process_history (pid, parent_pid, process_name, executable_path, sha256, signature_status, event_type, observed_at_utc)
                VALUES ($pid, $ppid, $name, $path, $sha, $sig, $etype, $ts);
                """;
            cmd.Parameters.AddWithValue("$pid", pid);
            cmd.Parameters.AddWithValue("$ppid", (object?)ppid ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$name", name);
            cmd.Parameters.AddWithValue("$path", (object?)path ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$sha", (object?)sha256 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$sig", sigStatus);
            cmd.Parameters.AddWithValue("$etype", eventType);
            cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }
    }

    public void AddAllowlist(string processName, string? executablePath, string? sha256)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO allowlist (process_name, executable_path, sha256, added_at_utc)
                VALUES ($name, $path, $sha, $ts);
                """;
            cmd.Parameters.AddWithValue("$name", processName);
            cmd.Parameters.AddWithValue("$path", (object?)executablePath ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$sha", (object?)sha256 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }
    }

    public (HashSet<string> Hashes, HashSet<string> Paths) GetAllowlist()
    {
        lock (_lock)
        {
            var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT executable_path, sha256 FROM allowlist;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0)) paths.Add(reader.GetString(0));
                if (!reader.IsDBNull(1)) hashes.Add(reader.GetString(1));
            }
            return (hashes, paths);
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        string json = JsonSerializer.Serialize(settings);
        byte[] plain = Encoding.UTF8.GetBytes(json);
        byte[] protectedBytes = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
        string b64 = Convert.ToBase64String(protectedBytes);

        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                INSERT OR REPLACE INTO settings (key, value_encrypted_b64, updated_at_utc)
                VALUES ('app_settings', $val, $ts);
                """;
            cmd.Parameters.AddWithValue("$val", b64);
            cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }
    }

    public AppSettings LoadSettings()
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT value_encrypted_b64 FROM settings WHERE key = 'app_settings';";
            object? result = cmd.ExecuteScalar();
            if (result is string b64 && !string.IsNullOrWhiteSpace(b64))
            {
                try
                {
                    byte[] protectedBytes = Convert.FromBase64String(b64);
                    byte[] plain = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                    string json = Encoding.UTF8.GetString(plain);
                    return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
                catch
                {
                    return new AppSettings();
                }
            }
            return new AppSettings();
        }
    }

    public int EnforceRetention(int retentionDays)
    {
        string cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, retentionDays)).ToString("O");
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM security_events WHERE timestamp_utc < $cutoff;
                DELETE FROM process_history WHERE observed_at_utc < $cutoff;
                """;
            cmd.Parameters.AddWithValue("$cutoff", cutoff);
            return cmd.ExecuteNonQuery();
        }
    }

    public void DeleteLocalHistory()
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = """
                DELETE FROM security_events;
                DELETE FROM process_history;
                DELETE FROM diagnostics;
                VACUUM;
                """;
            cmd.ExecuteNonQuery();
        }
    }

    public string ExportDiagnostics(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        string outPath = Path.Combine(outputDirectory, $"AkhilShield-Diagnostics-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
        var payload = new
        {
            exportedAtUtc = DateTime.UtcNow.ToString("O"),
            databasePath = _dbPath,
            recentEventsCount = GetRecentEvents(500).Count,
            settings = LoadSettings()
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return outPath;
    }

    public void Dispose() => _conn.Dispose();
}
