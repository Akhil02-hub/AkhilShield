# Akhil Shield — Technical Architecture

## Component Separation

1. **`AkhilShield.Desktop` (`native/AkhilShield.Desktop`)**
   - Standard-user WinForms + Microsoft WebView2 host (`1440 × 900` target layout).
   - Serves `frontend/` strictly via `SetVirtualHostNameToFolderMapping` (`https://app.akhilshield.local/`).
   - Hosts the main dashboard and the dedicated `PrivateWindow` for sensitive in-memory viewing.
   - Dispatches allowlisted JSON bridge commands to `AkhilShield.Core`.

2. **`AkhilShield.Core` (`native/AkhilShield.Core`)**
   - `ScreenProtectionService`: P/Invoke `SetWindowDisplayAffinity` (`WDA_EXCLUDEFROMCAPTURE = 0x00000011`, `WDA_NONE = 0x00000000`) and `GetWindowDisplayAffinity` verification.
   - `DefenderService`: Read-only PowerShell `Get-MpComputerStatus` integration and `windowsdefender://` launcher.
   - `ProcessMonitorService`: Process enumeration, `QueryFullProcessImageName`, `NtQueryInformationProcess` parent PID, `WinVerifyTrust` Authenticode verification, SHA-256 hashing, and non-alarmist risk classification.
   - `StartupSecurityService`: Reads `HKCU\...\Run`, `HKLM\...\Run`, `StartupApproved\Run`, and User Startup folder. Disables user Run items safely via `StartupApproved\Run`.
   - `LocalDatabase`: SQLite (`AkhilShield.db`) with parameterized queries, DPAPI-protected settings (`DataProtectionScope.CurrentUser`), 30-day retention enforcement, and diagnostics export.

3. **`AkhilShield.Agent` (`native/AkhilShield.Agent`)**
   - Standard-user background process (`AkhilShield.Agent.exe`) with no kernel driver or always-elevated service.
   - Monitors process lifecycle events, records metadata into `AkhilShield.db`, and exposes a current-user-only Named Pipe (`AkhilShield.Agent.v1`) for UI recovery.
