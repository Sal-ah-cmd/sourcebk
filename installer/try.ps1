# Installs SourceBK, uses it and removes it again. Fails if any of that leaves the wrong things behind.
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
$setup = Start-Process publish/SourceBK-Setup.exe '/CURRENTUSER' -PassThru
Start-Sleep 6
Picture 'installer'
[System.Windows.Forms.SendKeys]::SendWait('{DOWN}')
Start-Sleep 1
Picture 'installer everything'
Get-Process | Where-Object { $_.Path -like '*SourceBK-Setup*' } | Stop-Process -Force
Start-Sleep 2

Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=light', '/LOG=light.txt' -Wait
Check 'light installs' (Test-Path "$app\SourceBK.exe")
Check 'light has no command' (-not (Test-Path "$app\command"))
Check 'in the Start menu' (Test-Path "$menu\SourceBK.lnk")
"Installed size: {0:0.0} MB" -f ((Get-ChildItem $app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=everything' -Wait
Check 'everything adds the command' (Test-Path "$app\command\sourcebk.exe")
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
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
& "$app\command\sourcebk.exe" list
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
