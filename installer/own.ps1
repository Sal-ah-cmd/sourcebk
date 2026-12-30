# The makers' own download, the user's own files and changes to the code, files that someone else changed, and getting the next
# program's source while one is being built. With real projects, the real sandbox and the real Windows.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function Record($id, $which = 'app') { Get-Content "$home2\programs\$id\$which\.sourcebk.json" -Raw | ConvertFrom-Json }
function Said($lines) { $lines | ForEach-Object { "     $_" } }
function Running($folder) { @(Get-Process | Where-Object { $_.Path -like "$folder\*" }) }

# What real makers publish, and which of it is taken
foreach ($link in 'godotengine/godot', 'mapeditor/tiled') {
    "== $link"
    Said (& $sourcebk makers "https://github.com/$link" | Select-Object -First 6)
}

# A tool that SourceBK can't build
$said = & $sourcebk add https://github.com/BurntSushi/ripgrep download
Said $said
Check 'it is said that this is not built here' ($said -match 'Not built here')
Said (& $sourcebk build ripgrep)
$record = Record 'ripgrep'
Check 'a tool that SourceBK cannot build is there' ($record.file -match '^ripgrep-.*x86_64-pc-windows.*\.zip$' -and $record.start -match 'rg\.exe$')
Check 'and it is the file that was published' ($record.proven -eq $true)
Check 'its command works' ((& "$home2\commands\rg.exe" --version | Select-Object -First 1) -match '^ripgrep \d')
Check 'Windows knows that it came from the internet' ((Get-Content "$home2\programs\ripgrep\app\$($record.start)" -Stream Zone.Identifier -Raw) -match 'ZoneId=3')
Said (& $sourcebk makers ripgrep off 2>&1)
Check 'it cannot be built here' ($LASTEXITCODE -eq 1)

# One that can be had in both ways
& $sourcebk add pixelorama | Out-Null
Said (& $sourcebk build pixelorama)
$built = Record 'pixelorama'
Said (& $sourcebk makers pixelorama on)
Said (& $sourcebk build pixelorama)
$theirs = Record 'pixelorama'
"     $($built.version) built here with $($built.files.PSObject.Properties.Name.Count) files, $($theirs.version) is $($theirs.file)"
Check 'the makers'' download takes the place of the own build' (-not $built.file -and $theirs.file -match 'Windows' -and (Record 'pixelorama' 'previous').version -eq $built.version)
Check 'it was scanned and started once' ($theirs.scanned -and $theirs.trial -eq 'good')
Get-Content "$home2\programs\pixelorama\log.txt" | ForEach-Object { "     $_" }
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'the library says that it is not built here' ($null -ne (Says $window 'not built here' 30))
Press $window 'Pixelorama' 20
Check 'and so does its page' ($null -ne (Says $window 'from its makers\. It wasn''t built on this PC' 20))
Start-Sleep 1
Picture 'own, from its makers'
Press $window 'Build' 10
Check 'the other way is one press away' ($null -ne (WaitFor $window 'Your own build' 20))
Check 'the file that was taken is the one that is shown' ($null -ne (WaitFor $window 'Pixelorama-Windows-64bit.zip' 5) -and $null -eq (Named $window 'Pixelorama-Windows-32bit.zip'))
Start-Sleep 1
Picture 'own, two ways'
Close-Window $window
Said (& $sourcebk back pixelorama)
Check 'going back leads to the own build, without building it again' (-not (Record 'pixelorama').file -and (Get-Content "$home2\programs\pixelorama\log.txt" -Raw) -match 'is still here')
& $sourcebk remove pixelorama | Out-Null

function Helps { cmd /d /c "$home2\commands\brotli.exe --help 2>&1" | Select-Object -First 1 }
# A change to the code of a real project, which goes along into its next version
& $sourcebk add https://github.com/google/brotli v1.1.0 | Out-Null
Said (& $sourcebk build brotli v1.1.0)
Check 'before the change' ((Helps) -match '^Usage: ')
$said = & $sourcebk edit brotli c/tools/brotli.c
Said $said
$file = ($said -join '') -replace '^This is your copy: ', ''
Check 'a file of the source can be changed' ((Test-Path $file) -and $file -like "$home2\programs\brotli\own\code\*")
(Get-Content $file -Raw).Replace('"Usage: ', '"Mine: ') | Set-Content $file -NoNewline
Said (& $sourcebk edit brotli)
Get-Content "$home2\programs\brotli\log.txt" | Where-Object { $_ -match 'Source is|Visual Studio|Using' } | ForEach-Object { "     $_" }
Said (& $sourcebk build brotli v1.1.0)
Check 'the same version has it after another build' ((Helps) -match '^Mine: ' -and (Record 'brotli').edits)
Said (& $sourcebk build brotli v1.2.0)
Get-Content "$home2\programs\brotli\log.txt" | Select-String 'change' | ForEach-Object { "     $_" }
Check 'and the next version, too' ((Helps) -match '^Mine: ' -and (Record 'brotli').version -eq 'v1.2.0')

# A program with a picture of its own, and one of the user's in its place
$mine = "$env:USERPROFILE\Documents\Canvas"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Canvas CXX)`nadd_library(paint SHARED paint.cpp)`nadd_executable(Canvas WIN32 main.cpp)`ntarget_link_libraries(Canvas paint)`ninstall(TARGETS Canvas paint RUNTIME DESTINATION .)`ninstall(FILES splash.txt notes.ini DESTINATION .)"
Set-Content "$mine\paint.cpp" '__declspec(dllexport) const char* title() { return "Canvas one"; }'
Set-Content "$mine\main.cpp" @'
#include <windows.h>
__declspec(dllimport) const char* title();
int WINAPI WinMain(HINSTANCE here, HINSTANCE, LPSTR, int) {
    WNDCLASSA look{}; look.lpfnWndProc = DefWindowProcA; look.hInstance = here; look.lpszClassName = "Canvas"; look.hbrBackground = (HBRUSH)(COLOR_WINDOW + 1);
    RegisterClassA(&look);
    CreateWindowA("Canvas", title(), WS_OVERLAPPEDWINDOW | WS_VISIBLE, 100, 100, 420, 260, nullptr, nullptr, here, nullptr);
    for (MSG m; GetMessageA(&m, nullptr, 0, 0) > 0; DispatchMessageA(&m));
    return 0;
}
'@
Set-Content "$mine\splash.txt" 'their splash 1'; Set-Content "$mine\notes.ini" 'a=1'
$zip = "$env:USERPROFILE\Documents\Canvas-1.0.zip"
Compress-Archive "$mine\*" $zip -Force
& $sourcebk add $zip
Said (& $sourcebk build canvas)
if ($LASTEXITCODE) { Get-Content "$home2\programs\canvas\log.txt" | Select-Object -Last 40 | ForEach-Object { "     $_" }; exit 1 }
$folder = "$home2\programs\canvas\app"
$own = "$env:USERPROFILE\Documents\my splash.txt"; Set-Content $own 'my splash'
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Canvas' 30
Press $window 'Customize' 10
Press $window 'Swap a file' 10
Check 'the program''s files are listed' ($null -ne (WaitFor $window 'Swap, splash.txt' 20))
Start-Sleep 1
Picture 'own, swap a file'
Press $window 'Swap, splash.txt'
PickFile 'Pick a file to put in place of splash.txt' $own
Check 'the user''s file is in' ($null -ne (Says $window 'Your file is in place of splash.txt now' 20) -and (Get-Content "$folder\splash.txt") -eq 'my splash')
Start-Sleep 1
Picture 'own, a swapped file'
Press $window 'Open Canvas'
for ($i = 0; $i -lt 20 -and -not (Running $folder); $i++) { Start-Sleep 1 }
Check 'the program opens with it' ((Running $folder).Count -eq 1)
Said (& $sourcebk swap canvas splash.txt original)
Check 'and it can be taken back while the program is open' ((Get-Content "$folder\splash.txt") -eq 'their splash 1' -or (& $sourcebk swap canvas) -eq $null)
Running $folder | Stop-Process -Force; Start-Sleep 2
Said (& $sourcebk swap canvas splash.txt $own)
Set-Content "$mine\splash.txt" 'their splash 2'
Compress-Archive "$mine\*" $zip -Force
Said (& $sourcebk update canvas)
Check 'the next version has it, too, and the new original is kept' ((Get-Content "$folder\splash.txt") -eq 'my splash' -and (Get-Content "$folder\.sourcebk.originals\splash.txt") -eq 'their splash 2')
Said (& $sourcebk swap canvas Canvas.exe $own 2>&1)
Check 'the program itself cannot be swapped' ($LASTEXITCODE -eq 1)

# A library that someone puts next to it, which Windows would load
Set-Content "$folder\notes.ini" 'a=2'
Copy-Item "$env:WINDIR\System32\version.dll" "$folder\version.dll"
Add-Content "$folder\paint.dll" 'x' -NoNewline
Press $window 'Open Canvas' 20
Check 'it is not opened with files that do not belong there' ($null -ne (WaitFor $window 'version.dll wasn''t there before' 20) -and $null -ne (WaitFor $window 'paint.dll was changed' 5) -and (Running $folder).Count -eq 0)
Check 'its own settings do not matter' ($null -eq (Says $window 'notes\.ini' 2))
Start-Sleep 1
Picture 'own, changed files'
Said (& $sourcebk open canvas)
Check 'nor from a terminal' ($LASTEXITCODE -eq 1 -and (Running $folder).Count -eq 0)
Press $window 'Put the right ones back'
for ($i = 0; $i -lt 120 -and (Get-FileHash "$folder\paint.dll" -ErrorAction SilentlyContinue).Hash -ne (Record 'canvas').files.'paint.dll'; $i++) { Start-Sleep 1 }
Start-Sleep 5
Check 'the right ones are back' (-not (Test-Path "$folder\version.dll") -and (Get-FileHash "$folder\paint.dll").Hash -eq (Record 'canvas').files.'paint.dll' -and (Get-Content "$folder\splash.txt") -eq 'my splash')
Press $window 'Open Canvas' 60
for ($i = 0; $i -lt 20 -and -not (Running $folder); $i++) { Start-Sleep 1 }
Check 'and it opens again' ((Running $folder).Count -eq 1)
Running $folder | Stop-Process -Force; Start-Sleep 2
$clock = [System.Diagnostics.Stopwatch]::StartNew()
& $sourcebk open ripgrep | Out-Null
"     Looking a program over and opening it took $($clock.ElapsedMilliseconds) ms"
Get-Process cmd -ErrorAction SilentlyContinue | Where-Object StartTime -gt (Get-Date).AddSeconds(-20) | Stop-Process -Force -ErrorAction SilentlyContinue
Close-Window $window

# The next one's source comes while one is being built
$slow = "$env:USERPROFILE\Documents\Slow"
New-Item -ItemType Directory -Force $slow | Out-Null
Set-Content "$slow\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Slow CXX)`nadd_custom_command(OUTPUT made.cpp COMMAND `${CMAKE_COMMAND} -E sleep 100 COMMAND `${CMAKE_COMMAND} -E copy `${CMAKE_SOURCE_DIR}/main.cpp made.cpp)`nadd_executable(Slow made.cpp)"
Set-Content "$slow\main.cpp" 'int main() { return 0; }'
& $sourcebk add $slow | Out-Null
& $sourcebk add https://github.com/g-truc/glm | Out-Null
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Slow' 30
Press $window 'Build it' 20
Press $window 'Library' 10
Press $window 'glm' 20
Press $window 'Build it' 20
Press $window 'Building' 10
Check 'the next one''s download is here before its turn' ($null -ne (Says $window 'Its download is here already' 170) -and (Test-Path "$home2\programs\glm\work\source\CMakeLists.txt") -and -not (Test-Path "$home2\programs\slow\app\.sourcebk.json"))
Picture 'own, the next one is here'
for ($i = 0; $i -lt 240 -and -not (Test-Path "$home2\programs\glm\app\.sourcebk.json"); $i++) { Start-Sleep 1 }
Start-Sleep 2
Check 'and both get built' ((Test-Path "$home2\programs\slow\app\.sourcebk.json") -and (Test-Path "$home2\programs\glm\app\.sourcebk.json"))
Get-Content "$home2\programs\slow\log.txt", "$home2\programs\glm\log.txt" | Where-Object { $_ -notmatch '--|Worked out|cmake' } | ForEach-Object { "     $_" }
Check 'nothing is left behind' (-not (Test-Path "$home2\ahead") -and -not (Test-Path "$home2\busy"))
Close-Window $window

# What the background check says
Copy-Item "$env:WINDIR\System32\version.dll" "$folder\version.dll"
$choices = "$home2\programs\canvas\choices.json"
(Get-Content $choices -Raw) -replace '"looked": "[^"]*"', '"looked": "2026-01-01T00:00:00+00:00"' | Set-Content $choices -NoNewline
$said = & $sourcebk check
Said $said
Check 'the background check finds it, too' ($said -match 'version\.dll isn''t as it was installed')

Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
if ($problems) { "$problems problems"; exit 1 }
exit 0
