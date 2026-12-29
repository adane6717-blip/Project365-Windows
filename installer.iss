[Setup]
AppName=PROJECT 365
AppVersion=1.0.0
DefaultDirName={autopf}\PROJECT 365
OutputDir=release
OutputBaseFilename=PROJECT_365_Setup
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\PROJECT_365.exe

[Files]
Source: "out\*"; DestDir: "{app}"; Flags: recursesubdirs

[Icons]
Name: "{autoprograms}\PROJECT 365"; Filename: "{app}\PROJECT_365.exe"
Name: "{autodesktop}\PROJECT 365"; Filename: "{app}\PROJECT_365.exe"

[Run]
Filename: "{app}\PROJECT_365.exe"; Description: "Open PROJECT 365"; Flags: nowait postinstall skipifsilent
