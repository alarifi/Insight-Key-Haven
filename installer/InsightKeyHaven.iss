; Insight KeyHaven — Inno Setup Installer Script
; Installs cleanly to C:\Program Files\Insight Software\Insight KeyHaven

#define MyAppName "Insight KeyHaven"
#define MyAppVersion "0.8.1"
#define MyAppPublisher "Insight Software"
#define MyAppURL "https://software.insight-ye.com/"
#define MyAppExeName "InsightKeyHaven.exe"

[Setup]
AppId={{8F3B9C1A-4D2E-4A7B-9E15-3C6D8A2B1F09}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL=https://github.com/InsightSoftwareHub/Insight-Key-Haven/releases
VersionInfoVersion=0.8.1.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Offline Vault Setup
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCopyright=Copyright (C) 2026-2027 {#MyAppPublisher}
DefaultDirName={autopf}\Insight Software\Insight KeyHaven
DefaultGroupName=Insight Software\{#MyAppName}
AllowNoIcons=yes
LicenseFile=..\embedded\License.txt
SetupIconFile=..\embedded\Appicon.ico
WizardImageFile=..\embedded\WizardImage0.bmp
WizardSmallImageFile=..\embedded\WizardSmallImage0.bmp
WizardStyle=modern
OutputDir=..\dist
OutputBaseFilename=InsightKeyHaven_Setup_v{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Clean release binaries only — never include local vault databases or personal config
Source: "..\InsightKeyHaven_App_Executable\*"; DestDir: "{app}"; Excludes: "*.db,*.ikhvault,config\*,vault\*,backups\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\User Guide (PDF)"; Filename: "{app}\docs\InsightKeyHaven_User_Guide_EN.pdf"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
