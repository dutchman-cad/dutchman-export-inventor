; The source installer and Rust command share scripts/install-layout.json.
#ifndef Version
  #error Version is required
#endif
#include Layout

[Setup]
AppId=DutchmanExportInventor
AppName=Dutchman Export for Inventor
AppVersion={#Version}
VersionInfoVersion={#NumericVersion}
AppVerName=Dutchman Export for Inventor {#Version}
AppPublisher=Dutchman contributors
DefaultDirName={localappdata}\{#SupportFolder}
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
WizardStyle=modern
DisableWelcomePage=no
LicenseFile=..\..\LICENSE
SetupIconFile={#Artwork}\installer.ico
UninstallDisplayName=Dutchman Export for Inventor
UninstallDisplayIcon={app}\installer.ico
WizardImageFile={#Artwork}\wizard.bmp,{#Artwork}\wizard@2x.bmp
WizardSmallImageFile={#Artwork}\wizard-small.bmp,{#Artwork}\wizard-small@2x.bmp
OutputDir={#Output}
OutputBaseFilename=dutchman-export-inventor-{#Version}-windows-setup
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
Uninstallable=yes
ExtraDiskSpaceRequired={#PayloadSize}

[Messages]
WelcomeLabel2=This installs Dutchman Export for Inventor for your account and replaces an earlier add-in.%n%nInventor 2016 to 2024 and Windows PowerShell 4.0 or newer are required. The add-in is compiled using your installed Inventor files; no Autodesk files are included.%n%nClose Inventor before continuing. Your settings, logs, and exports are kept on an update.
FinishedLabel=Start Inventor, then choose Tools > Dutchman > Export to SolidCraft.
FinishedLabelNoIcons=Start Inventor, then choose Tools > Dutchman > Export to SolidCraft.

[Files]
Source: "{#Payload}\*"; DestDir: "{tmp}\payload"; Flags: dontcopy recursesubdirs createallsubdirs
Source: "{#Artwork}\installer.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "{tmp}\install.ini"; DestDir: "{app}"; Flags: external ignoreversion

[UninstallDelete]
Type: files; Name: "{app}\install.ini"
#include UninstallFiles

[Code]
var SavedAddins: String;

// Setup fills in the removal list while it installs, so the folder has to be known by then.
function AddinsDir(Param: String): String;
begin
  if SavedAddins = '' then RaiseException('The add-in folder is not known.');
  Result := SavedAddins;
end;

function StateDir(Param: String): String;
begin
  Result := ExpandConstant('{userappdata}\{#StateFolder}');
end;

function WaitForInventor: Boolean;
var Locator, Services, Processes: Variant; Running: Boolean;
begin
  Result := False;
  repeat
    try
      Locator := CreateOleObject('WbemScripting.SWbemLocator');
      Services := Locator.ConnectServer('', 'root\CIMV2');
      Processes := Services.ExecQuery('SELECT Name FROM Win32_Process WHERE Name = ''Inventor.exe''');
      Running := Processes.Count > 0;
    except
      SuppressibleMsgBox('We could not check whether Inventor is running. Close Inventor, then try again.', mbError, MB_OK, IDOK);
      Exit;
    end;
    if not Running then begin
      Result := True;
      Exit;
    end;
    // Cancel is highlighted, including when Enter is pressed. Silent runs fail closed.
    if SuppressibleMsgBox('Inventor is running. Close it, then choose Retry to continue.',
        mbConfirmation, MB_RETRYCANCEL or MB_DEFBUTTON2, IDCANCEL) <> IDRETRY then Exit;
  until False;
end;

function InitializeSetup: Boolean;
begin
  Result := WaitForInventor;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var ExitCode, I: Integer; Detail: TArrayOfString; Arguments, InventorPath: String;
begin
  Result := '';
  if not WaitForInventor then begin
    Result := 'Close Inventor, then try again.';
    Exit;
  end;
  // Temporary payload files are extracted before the source installer runs.
  ExtractTemporaryFiles('{tmp}\payload\*');
  Arguments := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
    ExpandConstant('{tmp}\payload\scripts\installers\bootstrap.ps1') +
    '" -Record "' + ExpandConstant('{tmp}\install.ini') +
    '" -Log "' + ExpandConstant('{tmp}\install-result.txt') +
    '" -PreviousRecord "' + ExpandConstant('{app}\install.ini') + '"';
  InventorPath := ExpandConstant('{param:INVENTORPATH|}');
  if InventorPath <> '' then Arguments := Arguments + ' -InventorPath "' + InventorPath + '"';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      Arguments, '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
    Result := 'The add-in installer could not start. Windows PowerShell 4.0 or newer is required.'
  else if ExitCode <> 0 then begin
    Result := 'The add-in could not be installed.';
    if LoadStringsFromFile(ExpandConstant('{tmp}\install-result.txt'), Detail) then
      for I := 0 to GetArrayLength(Detail) - 1 do
        Result := Result + #13#10 + Detail[I];
  end
  else begin
    SavedAddins := GetIniString('Payload', 'Addins', '', ExpandConstant('{tmp}\install.ini'));
    if SavedAddins = '' then Result := 'The add-in could not be installed: its folder was not recorded.';
  end;
end;

function InitializeUninstall: Boolean;
var Year: Integer; Expected: String;
begin
  SavedAddins := GetIniString('Payload', 'Addins', '', ExpandConstant('{app}\install.ini'));
  Result := False;
  // Only our supported per-user Inventor folders may be removed from.
  for Year := {#FirstVersion} to {#LastVersion} do begin
    Expected := ExpandConstant('{userappdata}\{#AddinsRelative}');
    StringChangeEx(Expected, 'YEAR', IntToStr(Year), True);
    if CompareText(SavedAddins, Expected) = 0 then Result := True;
  end;
  if not Result then begin
    SuppressibleMsgBox('The installation record is missing or invalid. Reinstall Dutchman Export for Inventor, then uninstall it again.', mbError, MB_OK, IDOK);
    Exit;
  end;
  Result := WaitForInventor;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssDone then
    RegWriteDWordValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\DutchmanExportInventor_is1',
      'EstimatedSize', {#InstalledKiB});
end;
