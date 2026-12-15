; Inno Setup script for Lecksplorer. Build the publish folder first:
;   powershell -ExecutionPolicy Bypass -File tools/publish.ps1 -SelfContained
#define AppName "Lecksplorer"
#define AppVersion "1.0.1"
#define AppPublisher "DJ LECK"
#define AppExe "Lecksplorer.exe"

[Setup]
AppId={{B7F4C2A1-9D3E-4A6B-8C15-2F7D1E9A4B60}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion} by DJ LECK
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/leckminartor/Lecksplorer
AppSupportURL=https://github.com/leckminartor/Lecksplorer/issues
AppUpdatesURL=https://github.com/leckminartor/Lecksplorer/releases
DefaultDirName={localappdata}\Programs\Lecksplorer
DefaultGroupName={#AppName}
PrivilegesRequired=lowest
OutputDir=..\publish
OutputBaseFilename=Lecksplorer-Setup
SetupIconFile=..\src\Lecksplorer.App\app.ico
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Files]
Source: "..\publish\Lecksplorer\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Registry]
; Remove the per-user Explorer context menu entries created by the app.
Root: HKCU; Subkey: "Software\Classes\*\shell\Lecksplorer"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\Lecksplorer"; Flags: uninsdeletekey

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start {#AppName}"; Flags: nowait postinstall skipifsilent
