-- Akhil Shield — Local SQLite Schema (AkhilShield.db)
-- Privacy invariant: Never store keyboard input, passwords, screenshots, or clipboard contents.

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
CREATE INDEX IF NOT EXISTS idx_events_cat_sev ON security_events(category, severity);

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
