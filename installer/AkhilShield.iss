
; ============================================================
; Akhil Shield — Inno Setup Installer
; Platform: Windows 11 x64
; Installation: Per-user (no administrator required)
; Version: 1.0.0
; Default build: Unsigned
; ============================================================

#define MyAppName "Akhil Shield"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Akhil Shield Project"
#define MyAppExeName "AkhilShield.Desktop.exe"

[Setup]
AppId={{8F9D4E21-7C3A-4B12-9F55-4E2A9B10C777}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}

DefaultDirName={localappdata}\Programs\AkhilShield
DefaultGroupName={#MyAppName}

PrivilegesRequired=lowest

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir=..\dist\installer
OutputBaseFilename=AkhilShield-Setup-win-x64

Compression=lzma2
SolidCompression=yes
WizardStyle=modern

UninstallDisplayIcon={app}\{#MyAppExeName}

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "..\dist\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\frontend\*"; DestDir: "{app}\frontend"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
