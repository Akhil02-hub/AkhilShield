# Akhil Shield — Security Model

## Non-Negotiable Privacy & Honesty Guarantees
- **Zero keystroke logging:** Akhil Shield never records, stores, or transmits keyboard input or passwords.
- **Zero screenshot or clipboard storage:** Neither screenshots nor clipboard contents are persisted.
- **No fake protection:** If `AkhilShield.Desktop.exe` is not connected, or if a Windows API fails, the UI reports `Not available` or `Attention required` with the exact Win32/Defender error.
- **Honest Input Safety:** User-mode `WH_KEYBOARD_LL` is explicitly documented as *not* a keystroke encryption mechanism.

## WebView2 & IPC Hardening
- **Origin restriction:** Navigation is canceled for any host other than `app.akhilshield.local`.
- **Disabled surfaces:** Default context menus, status bar, password autosave, general autofill, and release DevTools are disabled.
- **Strict command dispatch:** `WebMessageReceived` accepts only structured JSON envelopes matching an explicit allowlist of actions. No arbitrary shell execution is exposed to JavaScript.
- **Named Pipe ACLs:** `AkhilShield.Agent.v1` uses `PipeOptions.CurrentUserOnly` and `PipeSecurity` restricted to the current `WindowsIdentity` SID, with a 256 KB message cap and strict JSON validation.
- **Data at rest:** Settings are encrypted via Windows DPAPI (`DataProtectionScope.CurrentUser`) before storage in `AkhilShield.db`.

## Android Scope
- **Posture indicators only:** The Android app reports lock-screen configuration, ADB setting, active VPN transport, and build tags. These signals do not establish that a device is malware-free or prevent attacks.
- **Best-effort background work:** The foreground service periodically refreshes those indicators, but Android can delay or stop it due to system, battery, or user policy. It is not guaranteed 24/7 monitoring.
- **App-only screen capture exclusion:** `FLAG_SECURE` applies only to Akhil Shield's own activity; it does not protect other apps or the device display globally.
