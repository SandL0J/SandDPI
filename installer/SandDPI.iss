#ifndef MyAppVersion
  #define MyAppVersion "2.0.0"
#endif
#ifndef OutputBaseName
  #define OutputBaseName "SandDPI-v" + MyAppVersion + "-setup"
#endif

[Setup]
AppId={{8F6C4B3E-2A7D-4E51-9B8A-5C2E3F1A4D90}}
AppName=SandDPI
AppVersion={#MyAppVersion}
AppVerName=SandDPI {#MyAppVersion}
AppPublisher=SandL0J
AppPublisherURL=https://github.com/SandL0J/SandDPI
AppSupportURL=https://github.com/SandL0J/SandDPI/issues
DefaultDirName={autopf}\SandDPI
DefaultGroupName=SandDPI
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
LicenseFile=..\LICENSE
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\SandDPI.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
OutputDir=..\dist
OutputBaseFilename={#OutputBaseName}

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
turkish.AutoStartTask=Windows ile birlikte başlat (Yönetici görevi)
english.AutoStartTask=Start with Windows (Elevated task)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\SandDPI.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WinDivert.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WinDivert64.sys"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\lists\*"; DestDir: "{app}\lists"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.en.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\SandDPI"; Filename: "{app}\SandDPI.exe"
Name: "{group}\{cm:UninstallProgram,SandDPI}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\SandDPI"; Filename: "{app}\SandDPI.exe"; Tasks: desktopicon

[Run]
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /F /RL HIGHEST /SC ONLOGON /TN ""SandDPI_AutoStart"" /TR ""\""{app}\SandDPI.exe\"" --autostart"""; Tasks: autostart; Flags: runhidden waituntilterminated
Filename: "{app}\SandDPI.exe"; Description: "{cm:LaunchProgram,SandDPI}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\SandDPI.exe"; Parameters: "--uninstall-cleanup"; RunOnceId: "SandDPIUninstallCleanup"; Flags: runhidden waituntilterminated
