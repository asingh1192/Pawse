; Pawse installer (Inno Setup 6). Build:
;   1. dotnet publish src\Pawse.App -c Release -r win-x64 --self-contained ^
;        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
;   2. ISCC.exe installer\Pawse.iss
; Per-user install, no admin rights, matching Pawse's privacy stance.

#define MyAppName "Pawse"
#define MyAppVersion "0.7.0"
#define MyAppPublisher "asingh1192"
#define MyAppExeName "Pawse.exe"

[Setup]
AppId={{8F3A2C41-6B7D-4E2A-9C51-PAWSE0000001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Pawse
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=Pawse-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#MyAppName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startup"; Description: "Start Pawse when Windows starts"; Flags: unchecked

[Files]
Source: "..\publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
  ValueType: string; ValueName: "Pawse"; ValueData: """{app}\{#MyAppExeName}"""; \
  Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch Pawse"; \
  Flags: nowait postinstall skipifsilent
