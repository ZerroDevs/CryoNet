; CryoNet installer script (Inno Setup 6.3+)
; Build from repository root via Build-CryoNet.cmd / build-installer.ps1, or directly:
;   ISCC.exe /DAppVersion=0.0.1 /DVariant=Full Installer\CryoNet.iss
;   ISCC.exe /DAppVersion=0.0.1 /DVariant=Lite Installer\CryoNet.iss

#ifndef AppVersion
#define AppVersion "0.0.100"
#endif

#ifndef Variant
#define Variant "Full"
#endif

#if Variant == "Lite"
#define PublishDir "..\publish\win-x64-lite"
#define BaseOutputName "CryoNet-Setup-Lite-" + AppVersion
#define AppVariantVerName "CryoNet " + AppVersion + " (Lite)"
#else
#define PublishDir "..\publish\win-x64"
#define BaseOutputName "CryoNet-Setup-" + AppVersion
#define AppVariantVerName "CryoNet " + AppVersion
#endif

[Setup]
AppId={{91D47F12-6C38-4A5B-B3E2-7E5A9B8F2210}
AppName=CryoNet
AppVersion={#AppVersion}
AppVerName={#AppVariantVerName}
AppPublisher=ZeroNuxi - ZerroDevs
AppPublisherURL=https://github.com/ZerroDevs/CryoNet
AppSupportURL=https://github.com/ZerroDevs/CryoNet/issues
AppUpdatesURL=https://github.com/ZerroDevs/CryoNet/releases
DefaultDirName={localappdata}\Programs\CryoNet
DefaultGroupName=CryoNet
PrivilegesRequired=lowest
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
AllowNoIcons=yes
LicenseFile=..\LICENSE
SetupIconFile=..\Images\CryoNet.ico
UninstallDisplayIcon={app}\CryoNet.exe
ArchitecturesAllowed=x64compatible
MinVersion=10.0
OutputDir=Output
OutputBaseFilename={#BaseOutputName}
VersionInfoVersion={#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

#if Variant == "Lite"
[InstallDelete]
Type: files; Name: "{app}\*.dll"
Type: filesandordirs; Name: "{app}\en"
Type: filesandordirs; Name: "{app}\ar"
#endif

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; Excludes: "*.pdb,LICENSE,NOTICE,VERSION"
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\VERSION"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\CryoNet"; Filename: "{app}\CryoNet.exe"
Name: "{autodesktop}\CryoNet"; Filename: "{app}\CryoNet.exe"; Tasks: desktopicon

[Run]
Filename: "{sys}\compact.exe"; Parameters: "/c /s:""{app}"" /i /q"; Flags: runhidden waituntilterminated skipifdoesntexist
Filename: "{app}\CryoNet.exe"; Description: "{cm:LaunchProgram,CryoNet}"; Flags: nowait postinstall skipifsilent shellexec

[Code]
#if Variant == "Lite"
const
  DotNet10DesktopUrl = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe';
  DotNet10SetupFile = 'windowsdesktop-runtime-10-win-x64.exe';

var
  DownloadPage: TDownloadWizardPage;
  RuntimeDownloaded: Boolean;
#endif

procedure StopCryoNet;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM CryoNet.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

#if Variant == "Lite"
function HasDotNet10Prefix(const Value: String): Boolean;
begin
  Result := (Length(Value) >= 3) and (Copy(Value, 1, 3) = '10.');
end;

function IsDotNetDesktop10Installed: Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  FindRec: TFindRec;
begin
  Result := False;
  if RegGetValueNames(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App', Names) then
  begin
    for I := 0 to GetArrayLength(Names) - 1 do
    begin
      if HasDotNet10Prefix(Names[I]) then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;

  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), FindRec) then
  begin
    FindClose(FindRec);
    Result := True;
  end;
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(
    'Installing .NET 10 Desktop Runtime',
    'CryoNet Lite requires Microsoft .NET 10 Desktop Runtime (x64).',
    nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ErrorMsg: String;
begin
  Result := True;
  if (CurPageID = wpReady) and (not IsDotNetDesktop10Installed) and (not RuntimeDownloaded) then
  begin
    DownloadPage.Clear;
    DownloadPage.Add(DotNet10DesktopUrl, DotNet10SetupFile, '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        RuntimeDownloaded := True;
      except
        if DownloadPage.AbortedByUser then
          Log('Runtime download aborted by user.')
        else begin
          ErrorMsg := Format('Could not download .NET 10 Desktop Runtime (%s). Connect to internet or use CryoNet Full Setup.', [GetExceptionMessage]);
          SuppressibleMsgBox(ErrorMsg, mbCriticalError, MB_OK, IDOK);
        end;
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  TempInstaller: String;
  ResultCode: Integer;
  Switches: String;
begin
  Result := '';
  if IsDotNetDesktop10Installed then
    Exit;

  TempInstaller := ExpandConstant('{tmp}\') + DotNet10SetupFile;
  if not RuntimeDownloaded then
  begin
    try
      DownloadTemporaryFile(DotNet10DesktopUrl, DotNet10SetupFile, '', nil);
      RuntimeDownloaded := True;
    except
      Result := Format('CryoNet Lite requires .NET 10 Desktop Runtime (x64), download failed: %s.', [GetExceptionMessage]);
      Exit;
    end;
  end;

  if WizardSilent then
    Switches := '/install /quiet /norestart'
  else
    Switches := '/install /passive /norestart';

  if not ShellExec('', TempInstaller, Switches, '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := Format('Failed to launch .NET 10 Desktop Runtime installer (%d).', [ResultCode]);
    Exit;
  end;

  if (ResultCode = 3010) then
    NeedsRestart := True
  else if (ResultCode <> 0) and (ResultCode <> 1638) then
    Result := Format('.NET 10 Desktop Runtime install did not complete (%d).', [ResultCode]);
end;
#endif

function InitializeSetup: Boolean;
begin
  StopCryoNet;
  Result := True;
end;

function InitializeUninstall: Boolean;
begin
  StopCryoNet;
  Result := True;
end;
