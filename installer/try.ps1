# Installs SourceBK, uses it and removes it again. Fails if any of that leaves the wrong things behind.
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force shown | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$problems = 0
function Check($what, $good) { if ($good) { "ok   $what" } else { "FAIL $what"; $script:problems++ } }
function Picture($name) {
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($size.Location, [System.Drawing.Point]::Empty, $size.Size)
    $picture.Save("$pwd/shown/$name.png")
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

# A small program, built through the command, then seen in the window
& "$app\command\sourcebk.exe" add Pixelorama
& "$app\command\sourcebk.exe" build pixelorama
Check 'Pixelorama is installed' (Test-Path "$home2\programs\pixelorama\app\Pixelorama.exe")
Check 'Pixelorama is in the Start menu' (Test-Path "$menu\SourceBK\Pixelorama.lnk")
Check '.pxo opens with it' ((Get-ItemProperty 'HKCU:\Software\Classes\.pxo' -ErrorAction SilentlyContinue).'(default)' -eq 'SourceBK.pixelorama')
$window = Start-Process "$app\SourceBK.exe" -PassThru
Start-Sleep 8
Picture 'program'
[void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000)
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
if ($problems) { "$problems problems"; exit 1 }
