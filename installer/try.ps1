# Installs SourceBK, uses it and removes it again. Fails if any of that leaves the wrong things behind.
# With -Look it only takes pictures of the installer.
param([switch]$Look)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1

# What the installer itself looks like
Add-Type -Namespace Win -Name Mouse -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern void mouse_event(int what, int x, int y, int data, int more);'
function Click($like) {
    $all = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like 'Setup - SourceBK*' }
    $it = $all | ForEach-Object { $_.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) } | Where-Object { $_.Current.Name -like $like } | Select-Object -First 1
    if (-not $it) { Check "the installer has ""$like""" $false; $all | ForEach-Object { $_.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) } | ForEach-Object { "     $($_.Current.ClassName): $($_.Current.Name)" }; return }
    $at = $it.Current.BoundingRectangle
    [void][Win.Mouse]::SetCursorPos($at.X + 12, $at.Y + $at.Height / 2)
    [Win.Mouse]::mouse_event(2, 0, 0, 0, 0); [Win.Mouse]::mouse_event(4, 0, 0, 0, 0)
    Start-Sleep 1
}
Start-Process publish/SourceBK-Setup.exe '/CURRENTUSER'
Start-Sleep 6
Picture 'installer'
Click 'Light:*'
Picture 'installer light'
Click 'Custom:*'
Picture 'installer custom'
Click 'Tested programs:*'
Picture 'installer custom, without tested programs'
Click 'Full:*'
Picture 'installer full'
Get-Process | Where-Object { $_.Path -like '*SourceBK-Setup*' } | Stop-Process -Force
Start-Sleep 2
if ($Look) { if ($problems) { exit 1 } else { exit 0 } }

Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=custom', '/COMPONENTS=app' -Wait
Check 'custom can leave everything else out' ((Test-Path "$app\SourceBK.exe") -and -not (Test-Path "$app\plugins") -and -not (Test-Path "$app\command"))
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'and the window opens without recipes' ($null -ne (WaitFor $window 'Choose a folder' 30))
Picture 'without the list of recipes'
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
# As 0.16.0 left it with parts of the user's choice. Two of the plugins weren't parts to pick back then.
$ours = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E2B7F0C-3C8B-4C0E-9B8C-53A1D7F2B6A4}_is1'
Set-ItemProperty $ours 'Inno Setup: Selected Components' 'app'
Set-ItemProperty $ours 'Inno Setup: Deselected Components' 'recipes,command'
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'an update keeps what was there before it could be picked' ((Test-Path "$app\plugins\games\plugin.json") -and (Test-Path "$app\plugins\add-ons\plugin.json"))
Check 'and leaves out what was left out' (-not (Test-Path "$app\plugins\tested") -and -not (Test-Path "$app\command"))
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=light', '/LOG=light.txt' -Wait
Check 'light installs' (Test-Path "$app\plugins\tested\recipes\pixelorama.json")
Check 'light has no command' (-not (Test-Path "$app\command"))
Check 'nor console games, but add-ons' (-not (Test-Path "$app\plugins\games") -and (Test-Path "$app\plugins\add-ons\plugin.json"))
Check 'light goes without the library' (Test-Path "$app\light")
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'light starts with adding a program' ($null -ne (WaitFor $window 'Link to the source code' 30))
Check 'and has no sidebar' (-not (Named $window 'Plugins'))
Picture 'light'
Close-Window $window
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'an update keeps it light' (-not (Test-Path "$app\command") -and (Test-Path "$app\light"))
Check 'in the Start menu' (Test-Path "$menu\SourceBK.lnk")
"Installed size: {0:0.0} MB" -f ((Get-ChildItem $app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
# As SourceBK 0.3.0 left it, which called this type something else
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E2B7F0C-3C8B-4C0E-9B8C-53A1D7F2B6A4}_is1' 'Inno Setup: Setup Type' 'everything'
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'full has the command and the recipes' ((Test-Path "$app\command\sourcebk.exe") -and (Test-Path "$app\plugins\tested\recipes\pixelorama.json"))
Check 'and all plugins' (Test-Path "$app\plugins\games\types\gameboy.json")
Check 'and the library' (-not (Test-Path "$app\light"))
Check 'and it is on the path' ((Get-ItemProperty HKCU:\Environment).Path -like "*$app\command*")
& "$app\command\sourcebk.exe" recipes

$clock = [Diagnostics.Stopwatch]::StartNew()
$window = Start-Process "$app\SourceBK.exe" -PassThru
while ($window.MainWindowHandle -eq 0 -and $clock.Elapsed.TotalSeconds -lt 30) { Start-Sleep -Milliseconds 20; $window.Refresh() }
"Window after {0:0.0} s" -f $clock.Elapsed.TotalSeconds
Start-Sleep 5
$window.Refresh()
"Memory: {0:0} MB" -f ($window.PrivateMemorySize64 / 1MB)
Check 'the window opens' ($window.MainWindowTitle -eq 'SourceBK')
Picture 'window'
$second = Start-Process "$app\SourceBK.exe" -PassThru -Wait
Check 'only one window at a time' (-not $window.HasExited)
[void]$window.CloseMainWindow()
Check 'the window closes' ($window.WaitForExit(10000))

# A small program, picked, built and opened in the window
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'the first start asks where things should go' ($null -ne (WaitFor $window 'Set up SourceBK' 30))
Switch-On $window 'Pixelorama'
Start-Sleep 1
Picture 'first start'
Press $window 'Build Pixelorama'
for ($i = 1; $i -le 12; $i++) { Start-Sleep 5; if ($i -in 1, 4, 7, 10) { Picture "building $i" } }
Check 'the window says when it is done' ($null -ne (WaitFor $window 'Done since you opened SourceBK' 240))
Picture 'built'
Press $window 'Library'
Start-Sleep 1
Picture 'library'
Press $window 'More for Pixelorama'
Start-Sleep 1
Picture 'library, a menu'
[System.Windows.Forms.SendKeys]::SendWait('{ESC}')
Start-Sleep 1
Press $window 'Pixelorama'
Press $window 'Open Pixelorama'
Start-Sleep 12
Picture 'opened'
Check 'Pixelorama opens' ($null -ne (Get-Process Pixelorama -ErrorAction SilentlyContinue))
Get-Process Pixelorama -ErrorAction SilentlyContinue | Stop-Process -Force

# A link that has no recipe
Press $window 'Library'
Press $window 'Add a program'
Fill $window 'Link to the source code' 'https://github.com/JannisX11/blockbench'
Check 'it finds out how to build a link without a recipe' ($null -ne (WaitFor $window 'Try it' 60))
$from = Says $window "^(Kept by JannisX11|github\.com didn't say)" 30 # GitHub only answers so many questions an hour, and others ask from here, too.
"     $from"
Check 'it says who keeps it, or that it could not ask' ($null -ne $from)
Picture 'without a recipe'
Press $window 'Try it' 30
Start-Sleep 25
Picture 'building without a recipe'
Check 'and builds it' ($null -ne (WaitFor $window 'Open Blockbench' 700))
Press $window 'Open Blockbench'
Start-Sleep 15
Picture 'opened without a recipe'
Check 'Blockbench opens' ($null -ne (Get-Process Blockbench -ErrorAction SilentlyContinue))
Get-Process Blockbench -ErrorAction SilentlyContinue | Stop-Process -Force

# A folder of the user's own. The program writes down what it is, so it's clear which one was built.
$mine = "$env:USERPROFILE\Documents\My projects\Hello there"
$said = "$env:TEMP\hello.txt"
New-Item -ItemType Directory -Force "$mine\old build" | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(HelloThere C)`nadd_executable(HelloThere WIN32 main.c other.c)"
Set-Content "$mine\other.c" 'int other(void) { return 1; }'
Set-Content "$mine\old build\CMakeCache.txt" 'left from before'
function Hello($text) { Set-Content "$mine\main.c" "#include <stdio.h>`n#include <stdlib.h>`n#include <windows.h>`nint WINAPI WinMain(HINSTANCE a, HINSTANCE b, LPSTR c, int d) { char at[999]; sprintf(at, `"%s\\hello.txt`", getenv(`"TEMP`")); FILE* f = fopen(at, `"w`"); fprintf(f, `"$text`"); fclose(f); return 0; }" }
function Prints { (Get-ChildItem $mine -Recurse -File | Sort-Object FullName | ForEach-Object { $_.FullName + $_.LastWriteTimeUtc.Ticks + (Get-FileHash $_.FullName).Hash }) -join '|' }
Hello 'one'
$before = Prints
Press $window 'Library'
Press $window 'Add a program'
Fill $window 'Link to the source code' "$mine\CMakeLists.txt"
Check 'it knows what is in a folder' ($null -ne (WaitFor $window 'Try it' 60))
Picture 'a folder'
Press $window 'Try it' 30
Check 'and builds it' ($null -ne (WaitFor $window 'Look for changes' 400))
Picture 'a folder, built'
Press $window 'Open Hello there'
Start-Sleep 3
Check 'the program from the folder runs' ((Get-Content $said -ErrorAction SilentlyContinue) -eq 'one')
Check 'the folder is as it was' ((Prints) -eq $before)

# The user's own icon, picked in the window: a PNG that isn't square
$art = "$env:TEMP\my icon.png"
$drawn = [System.Drawing.Bitmap]::new(300, 200)
$brush = [System.Drawing.Graphics]::FromImage($drawn)
$brush.Clear([System.Drawing.Color]::FromArgb(255, 12, 200, 34))
$drawn.Save($art, [System.Drawing.Imaging.ImageFormat]::Png)
$brush.Dispose(); $drawn.Dispose()
$built = "$home2\programs\hello-there\app\HelloThere.exe"
$first = (Get-FileHash $built).Hash
function Color($file) { $icon = [System.Drawing.Icon]::ExtractAssociatedIcon($file); $picture = $icon.ToBitmap(); $c = $picture.GetPixel(16, 16); $picture.Dispose(); $icon.Dispose(); "$($c.R) $($c.G) $($c.B)" }
function Link($name) { (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\SourceBK\$name.lnk") }
Press $window 'Customize'
Press $window 'Choose a picture'
PickFile 'Pick a picture for the icon' $art
Check 'a picture can be picked as the icon' ($null -ne (WaitFor $window 'Use the original' 15))
Start-Sleep 1
Picture 'own icon'
Check 'Windows shows it on the program file' ((Color $built) -eq '12 200 34')
Check 'and on the shortcut' ((Link 'Hello there').IconLocation -like '*\own\icon-*.ico,0')
Press $window 'Launch'
Fill $window 'Start options' '--small'
Start-Sleep 2
Picture 'start options'
Check 'what a program is started with is in its shortcut' ((Link 'Hello there').Arguments -eq '--small')
Press $window 'Files'
Press $window 'Check its files'
Start-Sleep 1
Picture 'files'
$whole = Says $window 'as (it was|they were) built\.$' 10
"     $whole"
Check 'its files still count as whole' ($null -ne $whole)
Press $window 'Log'
Start-Sleep 1
Picture 'log'
$settings = "$env:APPDATA\Hello there"
New-Item -ItemType Directory -Force "$settings\Cache" | Out-Null
Set-Content "$settings\settings.ini" 'volume=5'
Set-Content "$settings\Cache\much.bin" 'passing'
Hello 'two'
Press $window 'Library'
Press $window 'Hello there'
Press $window 'Update now' 30 # It has looked by itself.
Start-Sleep 2
Check 'it is built again after a change' ($null -ne (WaitFor $window 'Look for changes' 200))
Press $window 'Open Hello there'
Start-Sleep 3
Press $window 'Library'
Start-Sleep 1
Picture 'library with three programs'
Check 'with the change in it' ((Get-Content $said -ErrorAction SilentlyContinue) -eq 'two')
Check 'the icon came along with the update' ((Color $built) -eq '12 200 34' -and (Get-FileHash $built).Hash -ne $first)
$log = Get-Content "$home2\programs\hello-there\log.txt"
Check 'only what changed was compiled' (($log -match 'Building C object.*main\.c').Count -eq 1 -and ($log -match 'Building C object.*other\.c').Count -eq 0)
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
$sourcebk = "$app\command\sourcebk.exe"
$saved = & $sourcebk settings hello-there
$saved
Check 'the settings were saved before the update' (($saved -match 'before an update').Count -eq 1)
Set-Content "$settings\settings.ini" 'ruined'
& $sourcebk settings hello-there restore (($saved | Where-Object { $_ -match '^\d{8}-\d{6}' } | Select-Object -Last 1) -split ' ')[0]
Check 'and can be put back' ((Get-Content "$settings\settings.ini") -eq 'volume=5')
Remove-Item -Recurse $settings
& $sourcebk look https://github.com/Orama-Interactive/Pixelorama
# A change to how it's built isn't run before the user has seen it.
Hello 'three'
Add-Content "$mine\CMakeLists.txt" 'option(HELLO_WERROR "Stop at warnings" ON)'
$asks = & $sourcebk build hello-there
$asks
Check 'another way of building it is asked about first' ($LASTEXITCODE -eq 1 -and ($asks -match 'HELLO_WERROR=OFF') -and ($asks -match 'sourcebk agree hello-there'))
& "$home2\programs\hello-there\app\HelloThere.exe" | Out-Null
Start-Sleep 2
Check 'and the old one stays' ((Get-Content $said) -eq 'two')
& $sourcebk agree hello-there
& "$home2\programs\hello-there\app\HelloThere.exe" | Out-Null
Start-Sleep 2
Check 'and then it is built' ((Get-Content $said) -eq 'three')
& $sourcebk icon hello-there original
Check 'the original icon comes back' ((Color $built) -ne '12 200 34' -and (Link 'Hello there').IconLocation -notlike '*own*')
& $built | Out-Null
Start-Sleep 2
Check 'and it is the program that was built' ((Get-Content $said) -eq 'three' -and -not (Test-Path "$home2\programs\hello-there\app\.sourcebk.originals"))
# A large program from another compiler
$png = [IO.File]::ReadAllBytes($art)
$ico = [byte[]](0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 0, 32, 0) + [BitConverter]::GetBytes([int]$png.Length) + [BitConverter]::GetBytes(22) + $png
[IO.File]::WriteAllBytes("$env:TEMP\mine.ico", $ico)
& $sourcebk icon pixelorama "$env:TEMP\mine.ico"
$running = Start-Process "$home2\programs\pixelorama\app\Pixelorama.exe" -PassThru
Start-Sleep 12
Picture 'Pixelorama with another icon'
Check 'Pixelorama opens with another icon in it' (-not $running.HasExited)
$running | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep 1
& $sourcebk icon blockbench "$env:TEMP\mine.ico"
$running = Start-Process "$home2\programs\blockbench\app\Blockbench.exe" -PassThru
Start-Sleep 12
Check 'Blockbench, too' (@(Get-Process Blockbench -ErrorAction SilentlyContinue).Count -gt 0)
Get-Process Blockbench -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 1
& $sourcebk icon pixelorama original
& $sourcebk inside hello-there 'cmake -E cat main.c' | Out-Null
$copy = $LASTEXITCODE
& $sourcebk inside hello-there "cmake -E cat `"$($mine.Replace('\', '/'))/main.c`""
Check 'while building, it can read the copy but not the folder' ($copy -eq 0 -and $LASTEXITCODE -ne 0)

# A zip, a link to a zip, and a project that never made a release
Hello 'zipped'
Compress-Archive $mine "$env:TEMP\Hello-2.0.zip"
& $sourcebk add "$env:TEMP\Hello-2.0.zip"
& $sourcebk build hello
Remove-Item "$env:TEMP\Hello-2.0.zip"
& "$home2\programs\hello\app\HelloThere.exe" | Out-Null
Start-Sleep 2
Check 'a zip is built, next to the other one' ((Get-Content $said) -eq 'zipped')
& $sourcebk update hello
Check 'and does not need the zip anymore' ($LASTEXITCODE -eq 0)
foreach ($link in 'https://github.com/KenneyNL/Starter-Kit-City-Builder', 'https://github.com/KenneyNL/Starter-Kit-City-Builder/archive/refs/heads/main.zip') {
    & $sourcebk add $link
    $id = if ($link -like '*.zip') { 'starter-kit-city-builder-my-copy' } else { 'starter-kit-city-builder' }
    & $sourcebk build $id
    $game = Get-ChildItem "$home2\programs\$id\app\*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($game) { $running = Start-Process $game.FullName -PassThru; Start-Sleep 10; Picture $id }
    Check "$link runs" ($game -and -not $running.HasExited)
    if ($game) { $running | Stop-Process -Force -ErrorAction SilentlyContinue }
}
Start-Sleep 2
# What takes up space, and uninstalling in the window
$settings = "$env:APPDATA\Hello there"
New-Item -ItemType Directory -Force $settings | Out-Null
Set-Content "$settings\settings.ini" 'volume=5'
& $sourcebk icon hello-there "$env:TEMP\mine.ico"
$worn = Color $built
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Settings' 30
Press $window 'Storage and tools' 60
Check 'the storage page measures everything' ($null -ne (WaitFor $window 'Clear build files, Hello there' 120))
Start-Sleep 1
Picture 'storage'
Check 'Visual Studio is named as Windows'' own' ($null -ne (Named $window 'Visual Studio''s C++ tools'))
Press $window 'Clear build files, Hello there'
Start-Sleep 3
Check 'build files can be cleared' (-not (Test-Path "$home2\programs\hello-there\work"))
Press $window 'Library'
Press $window 'Hello there'
Press $window 'Files'
Press $window 'Uninstall Hello there'
Check 'it asks what goes and what stays' ($null -ne (WaitFor $window 'Hello there''s own settings' 15))
Check 'settings that another program uses, too, stay' ($null -ne (Says $window 'uses them, too, so they stay\.$' 10)) # The one from the zip.
Close-Window $window
& $sourcebk remove hello
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Hello there' 30
Press $window 'Files'
Press $window 'Uninstall Hello there'
[void](WaitFor $window 'Hello there''s own settings' 15)
Switch-On $window 'Hello there''s own settings'
Start-Sleep 1
Picture 'uninstall'
Press $window 'Uninstall'
Start-Sleep 3
Check 'the program is gone' (-not (Test-Path "$home2\programs\hello-there\app") -and -not (Test-Path "$menu\SourceBK\Hello there.lnk"))
Check 'its settings are in the Recycle Bin' (-not (Test-Path $settings) -and ((New-Object -ComObject Shell.Application).Namespace(10).Items() | Where-Object Name -like 'Hello there*'))
Check 'what the user picked for it is kept' (Test-Path "$home2\programs\hello-there\kept.json")
Close-Window $window
& $sourcebk add $mine
Check 'and is back when it is added again' ((Get-Content "$home2\programs\hello-there\choices.json" -Raw) -match '--small' -and (Test-Path "$home2\programs\hello-there\own\icon-*.ico"))
& $sourcebk build hello-there
Check 'with the icon in it' ((Color $built) -eq $worn -and (Link 'Hello there').IconLocation -like '*\own\icon-*.ico,0')
& $sourcebk space
foreach ($id in 'hello-there', 'starter-kit-city-builder', 'starter-kit-city-builder-my-copy') { & $sourcebk remove $id }
Check 'removing them leaves nothing' ((Get-ChildItem "$home2\programs").Name -join ' ' -eq 'blockbench pixelorama')
Check 'and the folder is still there' (Test-Path "$mine\main.c")

& $sourcebk list
Check 'Pixelorama is installed' (Test-Path "$home2\programs\pixelorama\app\Pixelorama.exe")
Check 'Pixelorama is in the Start menu' (Test-Path "$menu\SourceBK\Pixelorama.lnk")
Check '.pxo opens with it' ((Get-ItemProperty 'HKCU:\Software\Classes\.pxo' -ErrorAction SilentlyContinue).'(default)' -eq 'SourceBK.pixelorama')
$task = Get-ScheduledTask -TaskName 'SourceBK updates' -ErrorAction SilentlyContinue
Check 'Windows knows when to check' ($task.Actions[0].Execute -eq "$app\SourceBK.exe" -and $task.Actions[0].Arguments -eq '--check')
$check = Start-Process "$app\SourceBK.exe" '--check' -PassThru -Wait
Check 'the background check runs' ($check.ExitCode -eq 0)
Get-Content "$home2\sourcebk.log"

# Uninstalling keeps the programs unless asked otherwise
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
Start-Sleep 3
Check 'SourceBK is gone' (-not (Test-Path "$app\SourceBK.exe"))
Check 'the program still works' (Test-Path "$home2\programs\pixelorama\app\Pixelorama.exe")
Check 'off the path' ((Get-ItemProperty HKCU:\Environment).Path -notlike "*SourceBK*")
Check 'nothing left to run' (-not (Get-ScheduledTask -TaskName 'SourceBK updates' -ErrorAction SilentlyContinue))
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=light' -Wait
Set-Content "$home2\programs\pixelorama\app\my art.txt" 'mine'
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
Check 'the user''s file is kept' (Test-Path "$home2\programs\pixelorama\app\my art.txt")
Check 'and nothing else' ((Get-ChildItem $home2 -Recurse -File).Count -eq 1)
Get-ChildItem $home2 -Recurse -File | ForEach-Object FullName | Select-Object -First 10
Check 'out of the Start menu' (-not (Test-Path "$menu\SourceBK"))
Check '.pxo is free again' (-not (Get-ItemProperty 'HKCU:\Software\Classes\.pxo' -ErrorAction SilentlyContinue).'(default)')

# The library in a folder that the user picks, outside of their own ones
Remove-Item -Recurse $home2
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
$place = 'C:\Own place'
New-Item -ItemType Directory -Force $place | Out-Null
$window = Start-Process "$app\SourceBK.exe" -PassThru
Fill $window 'Where should programs and build files go?' 'C:\Windows\SourceBK'
Check 'not into the Windows folder' ($null -ne (WaitFor $window 'Windows or another program uses that folder. Pick one of your own.' 5))
Fill $window 'Where should programs and build files go?' $place
Start-Sleep 1
Picture 'first start, another folder'
Press $window 'Start with an empty library'
Check 'the library is there' ($null -ne (WaitFor $window 'Your library is empty' 10) -and (Test-Path "$place\settings.json"))
Close-Window $window
$who = (Get-Acl $place).Access
Check 'only this user, Windows and administrators get in' ($who.Count -eq 3 -and -not ($who | Where-Object { $_.IdentityReference -like '*Users*' -or $_.IdentityReference -like 'Everyone' }))
Hello 'elsewhere'
& $sourcebk add $mine
& $sourcebk build hello-there
Check 'a program is built there' (Test-Path "$place\programs\hello-there\app\HelloThere.exe")
& "$place\programs\hello-there\app\HelloThere.exe" | Out-Null
Start-Sleep 2
Check 'and runs' ((Get-Content $said) -eq 'elsewhere')
& $sourcebk inside hello-there "cmake -E cat `"$($mine.Replace('\', '/'))/main.c`""
Check 'and is locked in like anywhere else' ($LASTEXITCODE -ne 0)
Rename-Item $place 'Gone'
& $sourcebk list
Check 'without its folder, it says so' ($LASTEXITCODE -eq 1)
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'and the window does, too' ($null -ne (WaitFor $window 'Your library isn''t there' 30))
Picture 'the library is gone'
Rename-Item 'C:\Gone' 'Own place'
Press $window 'Try again'
Check 'once it is back, everything is' ($null -ne (WaitFor $window 'Hello there' 10))
Close-Window $window
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
foreach ($left in $place, $home2) { if (Test-Path $left) { Get-ChildItem $left -Recurse -Force | ForEach-Object FullName } } # Without the check, PowerShell looks for that name on the whole drive.
Check 'nothing is left of it' (-not (Test-Path $place) -and -not (Test-Path $home2))
if ($problems) { "$problems problems"; exit 1 }
exit 0
