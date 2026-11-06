; Installateur et mise à jour de NAS Connector (bêta de test).
; Compiler deux fois :
;   ISCC /DBuildMode=setup NasConnector-Setup.iss
;   ISCC /DBuildMode=update NasConnector-Setup.iss

#ifndef BuildMode
#define BuildMode "setup"
#endif

#define MyAppName "NAS Connector"
#define MyAppVersion "1.0.0-beta.1"
#define MyAppPublisher "NAS Connector Project"
#define MyAppExeName "NASConnector.exe"
#define MyAppId "{{E82F2493-2708-41E7-85FB-6E3E4B07B901}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
#if BuildMode == "update"
OutputBaseFilename=NASConnector-Update
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=yes
#else
OutputBaseFilename=NASConnector-Setup
#endif
OutputDir=..\output
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0.19041
SetupIconFile=..\..\src\NasConnector.App\Assets\nas-connector.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
AppMutex=NASConnector_SingleInstance_Mutex
CloseApplications=yes
CloseApplicationsFilter=NASConnector.exe
VersionInfoVersion=1.0.0.1
VersionInfoTextVersion={#MyAppVersion}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

#if BuildMode != "update"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
#endif

[Files]
; Uniquement l'application C# publiée. Aucun script n'est copié.
Source: "..\..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.ps1,*.psm1,*.psd1"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
#if BuildMode != "update"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
#endif

[Registry]
; Repère lu par NASConnector-Update.exe. La désinstallation Windows reste la clé Uninstall créée par Inno Setup.
Root: HKCU; Subkey: "Software\NAS Connector"; ValueType: string; ValueName: "InstalledVersion"; ValueData: "{#MyAppVersion}"; Flags: uninsdeletekey

[Run]
#if BuildMode != "update"
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
#endif

[Code]
function IsUpdatePackage: Boolean;
begin
#if BuildMode == "update"
  Result := True;
#else
  Result := False;
#endif
end;

function ReadInstalledVersion(var Version: string): Boolean;
begin
  Result := RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{E82F2493-2708-41E7-85FB-6E3E4B07B901}_is1', 'DisplayVersion', Version)
    or RegQueryStringValue(HKLM, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{E82F2493-2708-41E7-85FB-6E3E4B07B901}_is1', 'DisplayVersion', Version)
    or RegQueryStringValue(HKCU32, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{E82F2493-2708-41E7-85FB-6E3E4B07B901}_is1', 'DisplayVersion', Version)
    or RegQueryStringValue(HKLM32, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{E82F2493-2708-41E7-85FB-6E3E4B07B901}_is1', 'DisplayVersion', Version);
  if not Result then
    Result := RegQueryStringValue(HKCU, 'Software\NAS Connector', 'InstalledVersion', Version);
end;

function ParseVersion(const Value: string; var Major, Minor, Patch, Beta, IsBeta: Integer): Boolean;
var
  Core, Tail: string;
  Marker, Dot, Code: Integer;
begin
  Major := 0;
  Minor := 0;
  Patch := 0;
  Beta := 0;
  IsBeta := 0;
  Core := Lowercase(Trim(Value));
  Result := Core <> '';
  if not Result then
    Exit;

  Marker := Pos('-beta.', Core);
  if Marker > 0 then
  begin
    Tail := Copy(Core, Marker + 6, 8);
    Core := Copy(Core, 1, Marker - 1);
    Val(Tail, Beta, Code);
    if Code <> 0 then
      Beta := 0;
    IsBeta := 1;
  end;

  Dot := Pos('.', Core);
  if Dot > 0 then
  begin
    Val(Copy(Core, 1, Dot - 1), Major, Code);
    Core := Copy(Core, Dot + 1, 32);
  end
  else
  begin
    Val(Core, Major, Code);
    Exit;
  end;

  Dot := Pos('.', Core);
  if Dot > 0 then
  begin
    Val(Copy(Core, 1, Dot - 1), Minor, Code);
    Val(Copy(Core, Dot + 1, 16), Patch, Code);
  end
  else
    Val(Core, Minor, Code);
end;

{ -1 si Left est plus ancienne, 0 si identique, 1 si Left est plus récente. Une finale 1.0.0 est plus récente que 1.0.0-beta.N. }
function CompareVersions(const Left, Right: string): Integer;
var
  LMajor, LMinor, LPatch, LBeta, LIsBeta: Integer;
  RMajor, RMinor, RPatch, RBeta, RIsBeta: Integer;
begin
  ParseVersion(Left, LMajor, LMinor, LPatch, LBeta, LIsBeta);
  ParseVersion(Right, RMajor, RMinor, RPatch, RBeta, RIsBeta);

  if LMajor <> RMajor then
  begin
    if LMajor < RMajor then Result := -1 else Result := 1;
    Exit;
  end;
  if LMinor <> RMinor then
  begin
    if LMinor < RMinor then Result := -1 else Result := 1;
    Exit;
  end;
  if LPatch <> RPatch then
  begin
    if LPatch < RPatch then Result := -1 else Result := 1;
    Exit;
  end;
  if LIsBeta <> RIsBeta then
  begin
    if LIsBeta = 1 then Result := -1 else Result := 1;
    Exit;
  end;
  if LBeta = RBeta then
    Result := 0
  else if LBeta < RBeta then
    Result := -1
  else
    Result := 1;
end;

function InitializeSetup: Boolean;
var
  Installed: string;
  Compared: Integer;
begin
  Result := True;
  if not ReadInstalledVersion(Installed) then
  begin
    if IsUpdatePackage then
    begin
      MsgBox('Aucune installation de NAS Connector n''a été détectée.' + #13#10 +
        'Utilisez NASConnector-Setup.exe pour la première installation.',
        mbInformation, MB_OK);
      Result := False;
    end;
    Exit;
  end;

  Compared := CompareVersions(Installed, '{#MyAppVersion}');
  if IsUpdatePackage then
  begin
    if Compared = 0 then
    begin
      MsgBox('NAS Connector ' + Installed + ' est déjà installé. Aucune mise à jour n''est nécessaire.',
        mbInformation, MB_OK);
      Result := False;
    end
    else if Compared > 0 then
    begin
      MsgBox('Une version plus récente est déjà installée : ' + Installed + '.' + #13#10 +
        'Cette mise à jour ({#MyAppVersion}) ne sera pas appliquée.',
        mbInformation, MB_OK);
      Result := False;
    end
    else if MsgBox('Version installée : ' + Installed + #13#10 +
      'Nouvelle version : {#MyAppVersion}' + #13#10#13#10 +
      'Remplacer les fichiers de l''application ? Les profils enregistrés dans votre dossier personnel sont conservés.',
      mbConfirmation, MB_YESNO) <> IDYES then
      Result := False;
  end
  else if Compared > 0 then
  begin
    if MsgBox('Une version plus récente est déjà installée : ' + Installed + '.' + #13#10 +
      'Installer quand même {#MyAppVersion} ?',
      mbConfirmation, MB_YESNO) <> IDYES then
      Result := False;
  end
  else if Compared = 0 then
  begin
    if MsgBox('NAS Connector ' + Installed + ' est déjà installé.' + #13#10 +
      'Réinstaller cette version ?',
      mbConfirmation, MB_YESNO) <> IDYES then
      Result := False;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: string;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\NASConnector');
    if DirExists(DataDir) then
    begin
      if MsgBox('Souhaitez-vous également supprimer définitivement vos profils et paramètres NAS enregistrés sur ce PC ?',
        mbConfirmation, MB_YESNO) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
