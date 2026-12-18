#define MyAppName "Lighter"
#ifndef MyAppVersion
  #define MyAppVersion "1.29.1"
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
Name: "startup"; Description: "Start Lighter when Windows starts"; Flags: unchecked

[Files]
Source: "..\dist\Lighter.exe"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
Root: HKCU; Subkey: "Software\Classes\lighter"; ValueType: string; ValueName: ""; ValueData: "URL:Lighter Protocol"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\lighter"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\lighter\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Lighter.exe"",0"
Root: HKCU; Subkey: "Software\Classes\lighter\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Lighter.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Lighter"; ValueData: """{app}\Lighter.exe"""; Flags: uninsdeletevalue; Tasks: startup

[Icons]
Name: "{group}\Lighter"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall Lighter"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Lighter"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch Lighter"; Flags: nowait postinstall skipifsilent






























