# Installs SourceBK, uses it and removes it again. Fails if any of that leaves the wrong things behind.
# With -Look it only takes pictures of the installer.
param([switch]$Look)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force shown | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
$problems = 0
function Check($what, $good) { if ($good) { "ok   $what" } else { "FAIL $what"; $script:problems++ } }
function Picture($name) {
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($size.Location, [System.Drawing.Point]::Empty, $size.Size)
    $picture.Save("$pwd/shown/$name.png")
}
# Presses buttons the way a screen reader does, by their name.
function Named($window, $name) {
    if ($window.MainWindowHandle -eq 0) { return $null } # Not there yet.
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name))
}
function WaitFor($window, $name, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { $window.Refresh(); if ($found = Named $window $name) { return $found }; Start-Sleep -Milliseconds 300 }
}
function Press($window, $name, $seconds = 10) {
    $button = WaitFor $window $name $seconds
    if (-not $button) { Check "there's a ""$name"" to press" $false; return }
    while (-not $button.Current.IsEnabled -and $seconds-- -gt 0) { Start-Sleep 1; $button = Named $window $name }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
$app = "$env:LOCALAPPDATA\Programs\SourceBK"; $home2 = "$env:LOCALAPPDATA\SourceBK"; $menu = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs"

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
Click 'Tested recipes:*'
Picture 'installer custom, without recipes'
Click 'Full:*'
Picture 'installer full'
Get-Process | Where-Object { $_.Path -like '*SourceBK-Setup*' } | Stop-Process -Force
Start-Sleep 2
if ($Look) { if ($problems) { exit 1 } else { exit 0 } }

Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=custom', '/COMPONENTS=app' -Wait
Check 'custom can leave everything else out' ((Test-Path "$app\SourceBK.exe") -and -not (Test-Path "$app\recipes") -and -not (Test-Path "$app\command"))
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'and the window opens without recipes' ($null -ne (WaitFor $window 'Choose a folder' 30))
Picture 'without the list of recipes'
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=light', '/LOG=light.txt' -Wait
Check 'light installs' (Test-Path "$app\recipes\pixelorama.json")
Check 'light has no command' (-not (Test-Path "$app\command"))
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'an update keeps it light' (-not (Test-Path "$app\command"))
Check 'in the Start menu' (Test-Path "$menu\SourceBK.lnk")
"Installed size: {0:0.0} MB" -f ((Get-ChildItem $app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
# As SourceBK 0.3.0 left it, which called this type something else
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E2B7F0C-3C8B-4C0E-9B8C-53A1D7F2B6A4}_is1' 'Inno Setup: Setup Type' 'everything'
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'full has the command and the recipes' ((Test-Path "$app\command\sourcebk.exe") -and (Test-Path "$app\recipes\pixelorama.json"))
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
Press $window 'Pixelorama'
Press $window 'Build it' 30
for ($i = 1; $i -le 12; $i++) { Start-Sleep 5; if ($i -in 1, 4, 7, 10) { Picture "building $i" } }
Check 'the window says when it is done' ($null -ne (WaitFor $window 'Open Pixelorama' 240))
Picture 'built'
Press $window 'Open Pixelorama'
Start-Sleep 12
Picture 'opened'
Check 'Pixelorama opens' ($null -ne (Get-Process Pixelorama -ErrorAction SilentlyContinue))
Get-Process Pixelorama -ErrorAction SilentlyContinue | Stop-Process -Force

# A link that has no recipe
Press $window 'Add a program'
$box = WaitFor $window 'Link to the source code' 10
$box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('https://github.com/JannisX11/blockbench')
Check 'it finds out how to build a link without a recipe' ($null -ne (WaitFor $window 'Try it' 60))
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
Press $window 'Add a program'
$box = WaitFor $window 'Link to the source code' 10
$box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("$mine\CMakeLists.txt")
Check 'it knows what is in a folder' ($null -ne (WaitFor $window 'Try it' 60))
Picture 'a folder'
Press $window 'Try it' 30
Check 'and builds it' ($null -ne (WaitFor $window 'Look for changes' 400))
Picture 'a folder, built'
Press $window 'Open Hello there'
Start-Sleep 3
Check 'the program from the folder runs' ((Get-Content $said -ErrorAction SilentlyContinue) -eq 'one')
Check 'the folder is as it was' ((Prints) -eq $before)
Hello 'two'
Press $window 'Look for changes'
Start-Sleep 2
Check 'it is built again after a change' ($null -ne (WaitFor $window 'Look for changes' 200))
Press $window 'Open Hello there'
Start-Sleep 3
Check 'with the change in it' ((Get-Content $said -ErrorAction SilentlyContinue) -eq 'two')
$log = Get-Content "$home2\programs\hello-there\log.txt"
Check 'only what changed was compiled' (($log -match 'Building C object.*main\.c').Count -eq 1 -and ($log -match 'Building C object.*other\.c').Count -eq 0)
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
$sourcebk = "$app\command\sourcebk.exe"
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
foreach ($link in 'https://github.com/KoBeWi/Metroidvania-System', 'https://github.com/KoBeWi/Metroidvania-System/archive/refs/heads/master.zip') {
    & $sourcebk add $link
    $id = if ($link -like '*.zip') { 'metroidvania-system-my-copy' } else { 'metroidvania-system' }
    & $sourcebk build $id
    $game = Get-ChildItem "$home2\programs\$id\app\*.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($game) { $running = Start-Process $game.FullName -PassThru; Start-Sleep 10; Picture $id }
    Check "$link runs" ($game -and -not $running.HasExited)
    if ($game) { $running | Stop-Process -Force -ErrorAction SilentlyContinue }
}
Start-Sleep 2
foreach ($id in 'hello-there', 'hello', 'metroidvania-system', 'metroidvania-system-my-copy') { & $sourcebk remove $id }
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

# An Aseprite from Aseprite Updater, made up of just enough to look real
$old = "$env:LOCALAPPDATA\AsepriteUpdater"
New-Item -ItemType Directory -Force "$old\Aseprite\data" | Out-Null
Copy-Item "$env:SystemRoot\System32\hostname.exe" "$old\Aseprite\aseprite.exe"
Set-Content "$old\Aseprite\data\gui.xml" 'x'
Set-Content "$old\Aseprite\.files" "aseprite.exe`r`ndata\gui.xml"
Set-Content "$old\Aseprite\.version" 'v1.3.18.7' -NoNewline
Set-Content "$old\settings.ini" "cpu=light"
New-Item -Force 'HKCU:\Software\Classes\.aseprite' -Value 'AsepriteUpdater.Sprite' | Out-Null
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' AsepriteUpdater 'x'
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Add a program'
Start-Sleep 1
Picture 'take over'
Press $window 'Move it here'
Check 'it says so' ($null -ne (WaitFor $window 'Aseprite' 20))
Start-Sleep 2
Picture 'taken over'
Check 'Aseprite came along' (Test-Path "$home2\programs\aseprite\app\data\gui.xml")
Check 'sprites open with the new one' ((Get-ItemProperty 'HKCU:\Software\Classes\.aseprite').'(default)' -eq 'SourceBK.aseprite')
Check 'the old one no longer starts with Windows' (-not (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run').AsepriteUpdater)
Check 'its files are untouched' (Test-Path "$old\Aseprite\aseprite.exe")
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)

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
if ($problems) { "$problems problems"; exit 1 }
