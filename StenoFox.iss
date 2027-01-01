; Compiler inputs supplied by Build-Installer.ps1. Inno Setup 6.3+.
#ifndef PayloadDir
  #error PayloadDir is required. Use Build-Installer.ps1.
#endif
#ifndef PrereqDir
  #error PrereqDir is required.
#endif
#ifndef OutputDir
  #error OutputDir is required.
#endif

[Setup]
AppId={{8E64EECE-0780-4B4A-BFFA-68B23D592A2A}
AppName=StenoFox
AppVersion=0.20.0
AppPublisher=StenoFox
AppPublisherURL=https://github.com/ZAKosma/StenoFox
DefaultDirName={autopf}\StenoFox
DefaultGroupName=StenoFox
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
WizardStyle=modern
SetupIconFile=StenoFox.ico
UninstallDisplayIcon={app}\StenoFox.exe
LicenseFile=LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=StenoFox-0.20.0-Setup-x64
Compression=lzma2
SolidCompression=yes
AppMutex=Local\VoxKeyTray
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PrereqDir}\vc_redist.x64.exe"; Flags: dontcopy

[Icons]
Name: "{group}\StenoFox"; Filename: "{app}\StenoFox.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\StenoFox"; Filename: "{app}\StenoFox.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\StenoFox.exe"; Description: "Launch StenoFox"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
function HasDotNet48: Boolean;
var Release: Cardinal;
begin
  Result := (RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040));
  if not Result then
    Result := (RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040));
end;

function InitializeSetup: Boolean;
begin
  Result := HasDotNet48;
  if not Result then
    MsgBox('StenoFox requires .NET Framework 4.8 or later. Install the runtime from https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48 and run Setup again.', mbError, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  Result := '';
  ExtractTemporaryFile('vc_redist.x64.exe');
  if not Exec(ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, Code) then
    Result := 'Could not run the Microsoft Visual C++ prerequisite. Install the x64 redistributable and retry.'
  else if (Code = 3010) or (Code = 1641) then begin
    NeedsRestart := True;
    Result := 'Windows must restart to finish installing the Visual C++ runtime. Then run StenoFox Setup again.';
  end
  else if (Code <> 0) and (Code <> 1638) and (Code <> -2147023258) then
    Result := 'Microsoft Visual C++ setup returned error ' + IntToStr(Code) + '. Install the x64 redistributable and retry.';
end;

; No uninstall delete rules for profile folders, registry settings, transcripts,
; recordings, managed models or recovery data. Inno removes its own app files.
