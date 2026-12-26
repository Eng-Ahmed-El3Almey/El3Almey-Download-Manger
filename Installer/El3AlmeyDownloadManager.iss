#ifndef PublishDir
  #error PublishDir must be supplied by Build-Release.ps1.
#endif
#ifndef RepoRoot
  #error RepoRoot must be supplied by Build-Release.ps1.
#endif
#ifndef ChromeExtensionId
  #error ChromeExtensionId must be the ID assigned by the Chrome Web Store.
#endif
#ifndef EdgeExtensionId
  #error EdgeExtensionId must be the ID assigned by Microsoft Edge Add-ons.
#endif

#define AppName "El3Almey Download Manager"
#define AppVersion "1.1.9"
#define AppPublisher "El3Almey"
#define AppExeName "El3AlmeyDownloadManager.exe"
#define NativeHostName "El3AlmeyBrowserHost.exe"

[Setup]
AppId={{B8A5F52D-8D23-4C41-A3F6-7A4B6C92E1D7}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\El3Almey Download Manager
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
OutputDir=..\artifacts\setup
OutputBaseFilename=El3AlmeyDownloadManager-Setup-x64
SetupIconFile={#RepoRoot}\Assets\app-icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
Uninstallable=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\BrowserIntegration\InstallBrowserIntegration.ps1"" -ChromeExtensionId ""{#ChromeExtensionId}"" -EdgeExtensionId ""{#EdgeExtensionId}"" -AppExePath ""{app}\{#AppExeName}"" -HostExePath ""{app}\{#NativeHostName}"""; StatusMsg: "Registering Chrome and Microsoft Edge integration..."; Flags: runhidden waituntilterminated
Filename: "https://chromewebstore.google.com/detail/{#ChromeExtensionId}"; Description: "Open the Chrome Web Store to install the browser extension"; Flags: postinstall shellexec skipifsilent
Filename: "https://microsoftedge.microsoft.com/addons/detail/{#EdgeExtensionId}"; Description: "Open Microsoft Edge Add-ons to install the browser extension"; Flags: postinstall shellexec skipifsilent
Filename: "{app}\{#AppExeName}"; Description: "Launch {#AppName}"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\BrowserIntegration\UninstallBrowserIntegration.ps1"""; Flags: runhidden waituntilterminated
