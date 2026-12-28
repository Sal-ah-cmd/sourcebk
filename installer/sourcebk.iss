; The installer. Installs for the current user only, so Windows never asks for administrator rights.
; Built with: iscc /DVersion=0.1.0 installer\sourcebk.iss

#ifndef Version
  #define Version "0.0.0"
#endif

[Setup]
AppId={{6E2B7F0C-3C8B-4C0E-9B8C-53A1D7F2B6A4}
AppName=SourceBK
AppVersion={#Version}
AppVerName=SourceBK {#Version}
AppPublisher=SourceBK
VersionInfoVersion={#Version}
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\SourceBK
DisableProgramGroupPage=yes
DisableDirPage=yes
WizardStyle=modern dynamic
SetupIconFile=..\src\SourceBK.App\app.ico
UninstallDisplayIcon={app}\SourceBK.exe
UninstallDisplayName=SourceBK
OutputDir=..\publish
OutputBaseFilename=SourceBK-Setup
Compression=lzma2/max
SolidCompression=yes
CloseApplications=force
RestartApplications=no
ChangesEnvironment=yes

[Types]
Name: "light"; Description: "Light: paste a link, get a program that stays up to date"
Name: "everything"; Description: "Everything"
Name: "custom"; Description: "Let me pick"; Flags: iscustom

[Components]
Name: "app"; Description: "SourceBK"; Types: light everything custom; Flags: fixed
Name: "command"; Description: "The ""sourcebk"" command, for terminals and scripts"; Types: everything

[Tasks]
Name: "desktop"; Description: "Put SourceBK on the desktop"; Flags: unchecked

[Files]
Source: "..\publish\app\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs; Components: app
Source: "..\publish\command\sourcebk.exe"; DestDir: "{app}\command"; Flags: ignoreversion; Components: command
Source: "..\publish\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs; Components: app

[InstallDelete]
; What an older version had and this one doesn't. Nothing of the user's is ever kept in here.
Type: filesandordirs; Name: "{app}\recipes"
Type: filesandordirs; Name: "{app}\types"
Type: filesandordirs; Name: "{app}\bundled"

[Icons]
Name: "{userprograms}\SourceBK"; Filename: "{app}\SourceBK.exe"
Name: "{userdesktop}\SourceBK"; Filename: "{app}\SourceBK.exe"; Tasks: desktop

[Run]
Filename: "{app}\SourceBK.exe"; Description: "Open SourceBK"; Flags: nowait postinstall skipifsilent
Filename: "{app}\SourceBK.exe"; Flags: nowait; Check: OpenAgain

[Code]
const
  Env = 'Environment';

// The window passes /OPENAGAIN=1 when it updates itself.
function OpenAgain: Boolean;
begin
  Result := ExpandConstant('{param:OPENAGAIN|0}') = '1';
end;

function CommandFolder: String;
begin
  Result := ExpandConstant('{app}\command');
end;

procedure ChangePath(Add: Boolean);
var
  Old, Path: String;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, Env, 'Path', Old) then Old := '';
  Path := ';' + Old + ';';
  StringChangeEx(Path, ';' + CommandFolder + ';', ';', True);
  while (Length(Path) > 0) and (Path[1] = ';') do Delete(Path, 1, 1);
  while (Length(Path) > 0) and (Path[Length(Path)] = ';') do Delete(Path, Length(Path), 1);
  if Add then
    if Path = '' then Path := CommandFolder else Path := Path + ';' + CommandFolder;
  if Path <> Old then RegWriteExpandStringValue(HKEY_CURRENT_USER, Env, 'Path', Path);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  if WizardIsComponentSelected('command') then ChangePath(True)
  else if DirExists(CommandFolder) then
  begin
    ChangePath(False);
    DelTree(CommandFolder, True, True, True);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  What: String;
begin
  if CurUninstallStep <> usUninstall then Exit;
  What := '--goodbye';
  if not UninstallSilent then
    if MsgBox('Also remove the programs you built with SourceBK?' + #13#10#13#10 + 'If you keep them, they go on working but don''t get updates anymore. Files you saved yourself are kept either way.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      What := '--goodbye --everything';
  Exec(ExpandConstant('{app}\SourceBK.exe'), What, '', SW_HIDE, ewWaitUntilTerminated, Code);
  if DirExists(CommandFolder) then ChangePath(False);
end;
