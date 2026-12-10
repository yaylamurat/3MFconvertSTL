#define AppVersion "1.0.0"
[Setup]
AppId={{7B82C52A-831C-47AD-BF17-2510884F208A}
AppName=3MF STL Dönüştürücü
AppVersion={#AppVersion}
AppPublisher=3MF STL
DefaultDirName={localappdata}\Programs\3MFSTL
DefaultGroupName=3MF STL Dönüştürücü
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.17763
OutputDir=dist
OutputBaseFilename=3MFSTL-Setup-{#AppVersion}
SetupIconFile=build\app.ico
UninstallDisplayIcon={app}\3MFSTL.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
CloseApplications=yes
RestartApplications=no
VersionInfoDescription=3MF STL Dönüştürücü Kurulumu
VersionInfoVersion={#AppVersion}

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "dist\3MFSTL.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist\3MFSTL.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist\KULLANIM.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "samples\20mm-kup.3mf"; DestDir: "{app}\Ornekler"; Flags: ignoreversion

[Icons]
Name: "{group}\3MF STL Dönüştürücü"; Filename: "{app}\3MFSTL.exe"
Name: "{autodesktop}\3MF STL Dönüştürücü"; Filename: "{app}\3MFSTL.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\3MFSTL.exe"; Description: "{cm:LaunchProgram,3MF STL}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release);
  if Result then Result := Release >= 528040;
  if not Result then
  begin
    if ActiveLanguage = 'turkish' then
      MsgBox('Bu program için .NET Framework 4.8 veya üzeri gerekir. Microsoft .NET Framework 4.8 Runtime kurulumunu tamamlayıp yeniden deneyin.' + #13#10 + 'https://dotnet.microsoft.com/download/dotnet-framework/net48', mbError, MB_OK)
    else
      MsgBox('This application requires .NET Framework 4.8 or later. Install the Microsoft .NET Framework 4.8 Runtime and try again.' + #13#10 + 'https://dotnet.microsoft.com/download/dotnet-framework/net48', mbError, MB_OK);
  end;
end;
