; The installer. Installs for the current user only, so Windows never asks for administrator rights.
; Built with: iscc /DVersion=0.1.0 installer\sourcebk.iss
; With /DLook=1 it makes an installer without the program in it, for trying out how it looks.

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

; Everything the installer says that isn't Inno Setup's own.
[Messages]
WizardSelectComponents=What do you want to use it for?
SelectComponentsDesc=You can change this later by running the installer again.
SelectComponentsLabel2=SourceBK is installed for you only, so it needs no administrator rights.

[CustomMessages]
Light=Light: one program that stays updated
Full=Full: a library of programs, with all parts
Custom=Custom: pick the parts yourself
App=SourceBK, with everything that keeps builds locked in
Recipes=Tested programs: the steps for some that are known to build
Addons=Add-ons for other programs: builds them and puts them in place
Games=Console games: builds Game Boy games and opens them in an emulator
Command=The sourcebk command, for terminals and scripts
Desktop=Put SourceBK on the desktop
Open=Open SourceBK
AlsoPrograms=Also remove the programs you built with SourceBK?%n%nIf you keep them, they go on working but don't get updates anymore. Files you saved yourself are kept either way.

[Types]
Name: "light"; Description: "{cm:Light}"
Name: "full"; Description: "{cm:Full}"
Name: "custom"; Description: "{cm:Custom}"; Flags: iscustom

[Components]
Name: "app"; Description: "{cm:App}"; Types: light full custom; Flags: fixed
Name: "recipes"; Description: "{cm:Recipes}"; Types: light full
Name: "addons"; Description: "{cm:Addons}"; Types: light full
Name: "games"; Description: "{cm:Games}"; Types: full
Name: "command"; Description: "{cm:Command}"; Types: full

[Tasks]
Name: "desktop"; Description: "{cm:Desktop}"; Flags: unchecked

[Files]
#ifndef Look
Source: "..\publish\app\*"; DestDir: "{app}"; Excludes: "*.pdb,\plugins"; Flags: ignoreversion recursesubdirs; Components: app
Source: "..\publish\app\plugins\tested\*"; DestDir: "{app}\plugins\tested"; Flags: ignoreversion recursesubdirs; Components: recipes
Source: "..\publish\app\plugins\add-ons\*"; DestDir: "{app}\plugins\add-ons"; Flags: ignoreversion recursesubdirs; Components: addons
Source: "..\publish\app\plugins\games\*"; DestDir: "{app}\plugins\games"; Flags: ignoreversion recursesubdirs; Components: games
Source: "..\publish\command\sourcebk.exe"; DestDir: "{app}\command"; Flags: ignoreversion; Components: command
Source: "..\publish\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs; Components: app
#endif

; Tells SourceBK to open without the library. An update keeps it, and choosing another type takes it away again.
Source: "light"; DestDir: "{app}"; Check: IsLight

[InstallDelete]
Type: files; Name: "{app}\light"
; What an older version had and this one doesn't. Nothing of the user's is ever kept in here.
Type: filesandordirs; Name: "{app}\recipes"
Type: filesandordirs; Name: "{app}\plugins"
Type: filesandordirs; Name: "{app}\types"
Type: filesandordirs; Name: "{app}\bundled"

[Icons]
Name: "{userprograms}\SourceBK"; Filename: "{app}\SourceBK.exe"
Name: "{userdesktop}\SourceBK"; Filename: "{app}\SourceBK.exe"; Tasks: desktop

[Run]
Filename: "{app}\SourceBK.exe"; Description: "{cm:Open}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\SourceBK.exe"; Flags: nowait; Check: OpenAgain

[Code]
const
  Env = 'Environment';
  Kept = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E2B7F0C-3C8B-4C0E-9B8C-53A1D7F2B6A4}_is1';

var
  Kinds: array[0..2] of TNewRadioButton; // Light, Full and Custom, in place of Inno Setup's list.
  Ticked: TNotifyEvent;
  Following: Boolean;

procedure Follow;
begin
  Following := True;
  Kinds[WizardForm.TypesCombo.ItemIndex].Checked := True;
  Following := False;
end;

procedure Choose(Kind: Integer);
begin
  WizardForm.TypesCombo.ItemIndex := Kind;
  WizardForm.TypesCombo.OnChange(WizardForm.TypesCombo);
  if Kind = 2 then WizardSelectComponents('recipes,addons,games,command'); // Custom starts with everything, and you take out what you don't want.
end;

procedure KindClick(Sender: TObject);
var
  I: Integer;
begin
  if Following then Exit;
  for I := 0 to 2 do if Sender = Kinds[I] then Choose(I);
  Follow;
end;

// Ticking or unticking a part makes it Custom. Inno Setup does that in its own list, and the buttons follow.
procedure PartClick(Sender: TObject);
begin
  Ticked(Sender);
  Follow;
end;

procedure InitializeWizard;
var
  I, Top, Lower: Integer;
  Before, Had, Left: String;
begin
  Top := WizardForm.TypesCombo.Top;
  for I := 0 to 2 do
  begin
    Kinds[I] := TNewRadioButton.Create(WizardForm);
    Kinds[I].Parent := WizardForm.SelectComponentsPage;
    Kinds[I].SetBounds(WizardForm.TypesCombo.Left, Top, WizardForm.TypesCombo.Width, ScaleY(20));
    Kinds[I].Caption := WizardForm.TypesCombo.Items[I];
    Top := Top + ScaleY(22);
  end;
  Lower := Top + ScaleY(8) - WizardForm.ComponentsList.Top;
  WizardForm.ComponentsList.Top := WizardForm.ComponentsList.Top + Lower;
  WizardForm.ComponentsList.Height := WizardForm.ComponentsList.Height - Lower;
  WizardForm.TypesCombo.Visible := False;
  // Full, unless something else was picked before. Older installers had a type that's called differently now.
  if not RegQueryStringValue(HKEY_CURRENT_USER, Kept, 'Inno Setup: Setup Type', Before) then Before := '';
  if (Before <> 'light') and (Before <> 'full') and (Before <> 'custom') and (ExpandConstant('{param:TYPE|}') = '') and (ExpandConstant('{param:COMPONENTS|}') = '') then Choose(1);
  // Up to 0.16.0, these two weren't parts to pick, but simply there. So whoever had picked their own parts keeps them.
  if not RegQueryStringValue(HKEY_CURRENT_USER, Kept, 'Inno Setup: Selected Components', Had) then Had := '';
  if not RegQueryStringValue(HKEY_CURRENT_USER, Kept, 'Inno Setup: Deselected Components', Left) then Left := '';
  if (Before = 'custom') and (Pos('addons', Had + ',' + Left) = 0) and (ExpandConstant('{param:TYPE|}') = '') and (ExpandConstant('{param:COMPONENTS|}') = '') then WizardSelectComponents('addons,games');
  Follow;
  for I := 0 to 2 do Kinds[I].OnClick := @KindClick;
  Ticked := WizardForm.ComponentsList.OnClickCheck;
  WizardForm.ComponentsList.OnClickCheck := @PartClick;
end;

function IsLight: Boolean;
begin
  Result := WizardSetupType(False) = 'light';
end;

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
    if MsgBox(CustomMessage('AlsoPrograms'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      What := '--goodbye --everything';
  Exec(ExpandConstant('{app}\SourceBK.exe'), What, '', SW_HIDE, ewWaitUntilTerminated, Code);
  if DirExists(CommandFolder) then ChangePath(False);
end;
