# Akhil Shield — Testing & Acceptance Checklist

## Automated Unit Tests (`AkhilShield.Tests`)
Run with `.NET 8 SDK`:
```powershell
dotnet test native/AkhilShield.sln
```
Covers:
- IPC malformed JSON & oversized payload rejection
- Process risk classification rules (unsigned != malicious, temp/downloads + unsigned = `Needs review`, allowlisted = `Trusted`)
- SQLite DPAPI settings round-trip, 30-day retention purge, and history deletion
- Input Safety honest limitation reporting

## Manual Windows 11 Acceptance Tests
1. **Screen Protection:** Enable Screen Protection in `AkhilShield.Desktop.exe`, open **Private Window**, and test with Windows Snipping Tool (`Win + Shift + S`). Verify Akhil Shield windows are excluded while other desktop windows remain unaffected.
2. **Defender Integration:** Compare `Overview` Defender card against `Get-MpComputerStatus` and Windows Security.
3. **Process Monitor:** Launch a signed binary and an unsigned binary in `%TEMP%`; verify `Trusted` vs `Needs review` labels without automatic termination.
4. **Database Privacy:** Inspect `AkhilShield.db` to confirm zero keystrokes, passwords, or clipboard contents are stored.
