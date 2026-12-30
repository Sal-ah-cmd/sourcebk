# Moving things: a program to another drive, a project to another address, and a whole library to another PC. With real
# programs, the real sandbox, and a second drive that comes and goes.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function Running($folder) { @(Get-Process | Where-Object { $_.Path -like "$folder\*" }) }
function Stop-In($folder) { Running $folder | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2 }
function WaitRunning($folder, $seconds = 20) { for ($i = 0; $i -lt $seconds; $i++) { if ((Running $folder).Count) { return $true }; Start-Sleep 1 }; $false }
function Record($folder, $which = 'app') { Get-Content "$folder\$which\.sourcebk.json" -Raw | ConvertFrom-Json }
function Target($link) { (New-Object -ComObject WScript.Shell).CreateShortcut($link).TargetPath }

# A second drive, in a file. Diskpart makes it, so nothing has to be installed for it.
$disk = "$env:RUNNER_TEMP\second.vhdx"
function Part($lines) { $lines | Set-Content "$env:RUNNER_TEMP\part.txt"; diskpart /s "$env:RUNNER_TEMP\part.txt" | Out-Null }
Part @("create vdisk file=""$disk"" maximum=30000 type=expandable", "select vdisk file=""$disk""", 'attach vdisk', 'create partition primary', 'format fs=ntfs label=Second quick', 'assign letter=S')
Check 'there is a second drive' (Test-Path 'S:\')

# A small program that opens a kind of file, from a folder on this PC
$mine = "$env:USERPROFILE\Documents\Roomy"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Roomy CXX)`nadd_executable(Roomy WIN32 main.cpp)"
function Source($title) {
    Set-Content "$mine\main.cpp" @"
#include <windows.h>
int WINAPI WinMain(HINSTANCE here, HINSTANCE, LPSTR, int) {
    WNDCLASSA look{}; look.lpfnWndProc = DefWindowProcA; look.hInstance = here; look.lpszClassName = "Roomy"; look.hbrBackground = (HBRUSH)(COLOR_WINDOW + 1);
    RegisterClassA(&look);
    CreateWindowA("Roomy", "$title", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 100, 100, 420, 260, nullptr, nullptr, here, nullptr);
    for (MSG m; GetMessageA(&m, nullptr, 0, 0) > 0; DispatchMessageA(&m)) { }
    return 0;
}
"@
}
Source 'Roomy one'
& $sourcebk add $mine
& $sourcebk build roomy
$near = "$home2\programs\roomy"; $far = 'S:\SourceBK programs\roomy'; $link = "$menu\SourceBK\Roomy.lnk"
$one = (Record $near).version
Check 'it was built here' ($null -ne $one -and (Target $link) -eq "$near\app\Roomy.exe")

# While it runs, it stays
Start-Process $link
[void](WaitRunning "$near\app")
$said = & $sourcebk move roomy S:
Check 'not while it is open' ($LASTEXITCODE -eq 1 -and (Test-Path "$near\app\Roomy.exe") -and -not (Test-Path $far))
Stop-In "$near\app"

# In the window
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Roomy' 30
Press $window 'Move it' 30
Start-Sleep 2
Picture 'moving, which drive'
Press $window (Says $window '^Move it, Second' 20)
Check 'the window says where it is now' ($null -ne (Says $window 'is in S:\\SourceBK programs\\roomy now' 60))
Start-Sleep 1
Picture 'moving, moved'
Close-Window $window
Check 'it is on the other drive, and gone from here' ((Test-Path "$far\app\Roomy.exe") -and -not (Test-Path "$near\app") -and (Get-Content "$near\elsewhere.txt" -Raw).Trim() -eq $far)
Check 'the shortcut leads there' ((Target $link) -eq "$far\app\Roomy.exe")
Start-Process $link
Check 'and starts it' (WaitRunning "$far\app")
Stop-In "$far\app"
$who = (Get-Acl 'S:\SourceBK programs').Access | ForEach-Object { $_.IdentityReference.Value }
"     May change files there: $($who -join ', ')"
Check 'only this user, administrators and Windows get into that folder' ((Get-Acl 'S:\SourceBK programs').AreAccessRulesProtected -and -not ($who -match 'Users|Everyone|Authenticated'))
$uninstall = Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall' | Where-Object { $_.GetValue('DisplayName') -eq 'Roomy' }
Check 'Windows knows, too' ($null -eq $uninstall -or "$($uninstall.GetValue('InstallLocation'))$($uninstall.GetValue('DisplayIcon'))" -match 'S:\\')

# Updates are built there, locked in like anywhere else
Start-Sleep 2
Source 'Roomy two'
& $sourcebk update roomy
$two = (Record $far).version
Check 'an update is built there' ($two -ne $one -and (Record $far 'previous').version -eq $one -and -not (Test-Path "$near\app") -and -not (Test-Path "$near\work"))
Check 'in the sandbox, and it was started for a try' ((Record $far).sandbox -eq 'AppContainer' -and (Record $far).trial -eq 'good')
Set-Content "S:\private.txt" 'secret'
$said = & $sourcebk inside roomy 'cmd /c type S:\private.txt'
Check 'a build there cannot read the rest of that drive' (-not ($said -match 'secret'))
$said = & $sourcebk inside roomy "cmd /c dir ""$env:USERPROFILE\Documents"""
Check 'nor the documents' (-not ($said -match 'Roomy'))
& $sourcebk back roomy
Check 'going back works there' ((Record $far).version -eq $one)

# The drive is taken out
Part @("select vdisk file=""$disk""", 'detach vdisk')
Check 'the drive is gone' (-not (Test-Path 'S:\'))
Check 'the list says so' ((& $sourcebk list) -match "^roomy .*drive isn't there")
$said = & $sourcebk update roomy
Check 'nothing is built for it meanwhile' ($LASTEXITCODE -ne 0 -or -not (Test-Path "$near\app"))
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Roomy' 30
Check 'the window says what is wrong' ($null -ne (Says $window "Roomy's drive isn't there" 20))
Start-Sleep 1
Picture 'moving, the drive is gone'
# It comes back with another letter
Part @("select vdisk file=""$disk""", 'attach vdisk')
Start-Sleep 3
Get-Volume -FileSystemLabel Second | Get-Partition | Set-Partition -NewDriveLetter T
Start-Sleep 2
Check 'the drive is back as T:' ((Test-Path 'T:\SourceBK programs\roomy\app\Roomy.exe') -and -not (Test-Path 'S:\'))
Press $window 'Look again' 20
Check 'it is found there' ($null -ne (Says $window "It's back" 20) -and (Target $link) -eq 'T:\SourceBK programs\roomy\app\Roomy.exe')
Close-Window $window
Start-Process $link
Check 'and starts from there' (WaitRunning 'T:\SourceBK programs\roomy\app')
Stop-In 'T:\SourceBK programs\roomy\app'
& $sourcebk move roomy back
Check 'and back into the library' ((Record $near).version -eq $one -and -not (Test-Path 'T:\SourceBK programs') -and (Target $link) -eq "$near\app\Roomy.exe")

# A folder there that everyone can write to, made by someone else
New-Item -ItemType Directory 'T:\SourceBK programs' | Out-Null
icacls 'T:\SourceBK programs' /setowner 'NT AUTHORITY\LOCAL SERVICE' | Out-Null
$said = & $sourcebk move roomy T:
Check 'not into a folder of someone else' ($LASTEXITCODE -eq 1 -and ($said -match 'made by someone else') -and (Test-Path "$near\app\Roomy.exe"))
icacls 'T:\SourceBK programs' /setowner $env:USERNAME | Out-Null
Remove-Item 'T:\SourceBK programs' -Recurse -Force

# A project that goes on somewhere else
$next = "$env:USERPROFILE\Documents\Roomy goes on"
Copy-Item $mine $next -Recurse
(Get-Content "$next\main.cpp" -Raw).Replace('Roomy two', 'Roomy next') | Set-Content "$next\main.cpp"
& $sourcebk icon roomy "$env:GITHUB_WORKSPACE\src\SourceBK.App\app.ico" | Out-Null
& $sourcebk tags roomy 'mine,small' | Out-Null
$said = & $sourcebk point roomy $next
$said | ForEach-Object { "     $_" }
Check 'the program has another address' ($LASTEXITCODE -eq 0 -and (Get-Content "$near\recipe.json" -Raw) -match 'Roomy%20goes%20on' -and (Record $near).version -eq $one)
& $sourcebk update roomy
Check 'and is built from there' ((Record $near).version -ne $one -and (Record $near).source -match 'Roomy%20goes%20on' -and (Record $near 'previous').version -eq $one)
Check 'with what was picked for it' ((& $sourcebk tags roomy) -eq 'mine, small' -and (Get-ChildItem "$near\own").Count -gt 0)
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Roomy' 30
Check 'the window says where it came from' ($null -ne (Says $window 'It came from .*Roomy before' 20))
Start-Sleep 1
Picture 'moving, another address'
Press $window 'Go back to the old address'
for ($i = 0; $i -lt 60 -and (Record $near).version -ne $one; $i++) { Start-Sleep 1 }
Check 'one press takes it back, with the version from before' ((Record $near).version -eq $one -and (Get-Content "$near\recipe.json" -Raw) -notmatch 'goes%20on')
Close-Window $window

# The library for another PC. This one plays both of them.
& $sourcebk add pixelorama | Out-Null
$settings = "$env:APPDATA\Pixelorama"
New-Item -ItemType Directory -Force "$settings\brushes" | Out-Null
Set-Content "$settings\config.ini" 'volume=5'
Set-Content "$settings\brushes\run me.bat" 'echo hello'
& $sourcebk category pixelorama 'Games,For work' | Out-Null
$said = & $sourcebk point pixelorama https://github.com/DaedalGames/Pixelorama # A real copy, with the same versions.
$said | ForEach-Object { "     $_" }
Check 'a recipe is as good for a copy of the project' ($LASTEXITCODE -eq 0 -and ($said -match 'The same as before') -and ($said -match 'copy'))
& $sourcebk point pixelorama back | Out-Null
Check 'and that can be taken back' ((Get-Content "$home2\programs\pixelorama\recipe.json" -Raw) -match 'github.com/Orama-Interactive/Pixelorama"')
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Settings' 30
Press $window 'Save your library' 20
Check 'it says what stays here' ($null -ne (Says $window 'only on this PC' 20))
Start-Sleep 1
Picture 'moving, save the library'
Close-Window $window
$file = "$env:USERPROFILE\Documents\My library.sourcebk"
$said = & $sourcebk export $file settings
$said | ForEach-Object { "     $_" }
Check 'the library is in one small file' ((Test-Path $file) -and (Get-Item $file).Length -lt 1MB)
& $sourcebk remove pixelorama
& $sourcebk remove roomy
Remove-Item $settings -Recurse -Force
Remove-Item $home2 -Recurse -Force
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Do you have a library on another PC?' 40
Press $window 'Choose the file' 20
PickFile 'Pick the file with your library' $file
Check 'the window shows what is in it' ($null -ne (Says $window 'Orama-Interactive/Pixelorama' 30) -and $null -ne (Says $window 'Only open a file that you made yourself' 5))
Start-Sleep 1
Picture 'moving, bring it in'
Press $window 'Bring these in'
Check 'it is here, and not built yet' ($null -ne (Says $window "isn't built yet" 30) -and (Test-Path "$home2\programs\pixelorama\recipe.json") -and -not (Test-Path "$home2\programs\pixelorama\app"))
Start-Sleep 1
Picture 'moving, brought in'
Check 'with its categories' ((& $sourcebk category pixelorama) -eq 'Games, For work')
Check 'its settings wait' (-not (Test-Path $settings))
Press $window 'Build them all now'
for ($i = 0; $i -lt 900 -and -not (Test-Path "$home2\programs\pixelorama\app\.sourcebk.json"); $i++) { Start-Sleep 1 }
Start-Sleep 5
Check 'it is built again from its source' (Test-Path "$home2\programs\pixelorama\app\Pixelorama.exe")
Check 'and its settings are back, without what Windows would start' ((Get-Content "$settings\config.ini") -eq 'volume=5' -and -not (Test-Path "$settings\brushes\run me.bat"))
Picture 'moving, built again'
Close-Window $window
& $sourcebk remove pixelorama
Part @("select vdisk file=""$disk""", 'detach vdisk')
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
if ($problems) { "$problems problems"; exit 1 }
exit 0
