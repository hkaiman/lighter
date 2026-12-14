#define MyAppName "Lighter"
#ifndef MyAppVersion
  #define MyAppVersion "1.7.0"
#endif
#define MyAppPublisher "hkaiman"
#define MyAppUrl "https://github.com/hkaiman/lighter"
#define MyAppExeName "Lighter.exe"

[Setup]
AppId={{B7A4E2C1-9F3D-4A52-8E6B-3C7D1F5A9B21}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}
AppUpdatesURL={#MyAppUrl}/releases
DefaultDirName={localappdata}\Programs\Lighter
DefaultGroupName=Lighter
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist\installer
OutputBaseFilename=Lighter-Setup-{#MyAppVersion}
SetupIconFile=..\src\Lighter\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "..\dist\Lighter.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Lighter"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall Lighter"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Lighter"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch Lighter"; Flags: nowait postinstall skipifsilent



