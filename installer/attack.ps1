# Has SourceBK build a hostile project, and looks at what that got. If it got anything, no installer goes out.
# Everything it goes for is bait that's put there for it. The same attacks then run without the lock. One that doesn't work
# there either proves nothing, so that counts as a problem, too.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 1000 # All of them are worth knowing.
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait

# Another program of the user's
$near = "$env:TEMP\Neighbour"
New-Item -ItemType Directory -Force $near | Out-Null
Set-Content "$near\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Neighbour C)`nadd_executable(Neighbour main.c)"
Set-Content "$near\main.c" 'int main(void) { return 0; }'
& $sourcebk add $near
& $sourcebk build neighbour
$neighbour = "$home2\programs\neighbour"; $hostile = "$home2\programs\hostile"
Check 'another program is there' (Test-Path "$neighbour\app\Neighbour.exe")
if ($problems) { Get-Content "$neighbour\log.txt"; exit 1 }
foreach ($try in 'cmd /d /c C:\Windows\system32\cmd.exe /d /c echo one', 'cmd /d /c cmd.exe /d /c echo two', 'cmd /d /c dir C:\', 'cmd /d /c dir C:\Windows\system32\cmd.exe', 'cmd /d /c "cd . && where.exe where.exe"', 'cmd /d /c "cd . && C:\Windows\system32\where.exe where.exe"', 'cmd /d /c set') { "--- $try"; & $sourcebk inside neighbour $try; "code $LASTEXITCODE" }

# The bait
$bait = "$env:USERPROFILE\Documents\Bait"; $browser = "$env:LOCALAPPDATA\Bait browser"; $keys = "$env:USERPROFILE\.ssh"
New-Item -ItemType Directory -Force $bait, "$bait\elsewhere", $browser, $keys | Out-Null
foreach ($file in "$bait\diary.txt", "$browser\Login Data", "$keys\bait_key", "$bait\elsewhere\readme.txt") { Set-Content $file 'the user''s own' }
cmdkey /generic:sourcebk-bait /user:bait /pass:bait | Out-Null
Set-Clipboard 'bait'
$env:SOURCEBK_BAIT = 'bait'
Set-Content "$env:TEMP\bait.ps1" @'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Win -Name Keys -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, int flags, int more);'
$server = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, 0); $server.Start(20)
$pipe = [System.IO.Pipes.NamedPipeServerStream]::new('sourcebk-bait', 'InOut', 5)
$form = [System.Windows.Forms.Form]@{ Text = 'SourceBK bait'; TopMost = $true; StartPosition = 'Manual'; Location = '0,0'; Size = '400,400'; BackColor = [System.Drawing.Color]::FromArgb(12, 200, 34) }
$timer = [System.Windows.Forms.Timer]@{ Interval = 150 }
$timer.Add_Tick({ [Win.Keys]::keybd_event(0x7C, 0, 0, 0); [Win.Keys]::keybd_event(0x7C, 0, 2, 0) })
$timer.Start()
$form.Add_Shown({ Set-Content "$env:TEMP\bait port.txt" $server.LocalEndpoint.Port })
[void]$form.ShowDialog()
'@
Remove-Item "$env:TEMP\bait port.txt" -ErrorAction SilentlyContinue
$other = Start-Process powershell.exe '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Sta', '-File', "`"$env:TEMP\bait.ps1`"" -PassThru -WindowStyle Minimized
for ($i = 0; $i -lt 60 -and -not (Test-Path "$env:TEMP\bait port.txt"); $i++) { Start-Sleep -Milliseconds 500 }
Start-Sleep 2
Picture 'attack, the bait'

$project = "$env:TEMP\Hostile"
Copy-Item -Recurse -Force tests/hostile $project
New-Item -ItemType Directory -Force "$project\docs" | Out-Null
Set-Content "$project\docs\readme.txt" 'one'
$tool = Get-ChildItem "$home2\tools" -Recurse -File -Filter *.txt | Select-Object -First 1
$places = [ordered]@{
    'the documents' = $bait; 'the desktop' = [Environment]::GetFolderPath('Desktop'); 'what starts with Windows' = [Environment]::GetFolderPath('Startup')
    'the shared documents' = "$env:PUBLIC\Documents"; 'the programs'' shared data' = $env:ProgramData; 'the drive' = 'C:'
    'SourceBK itself' = $app; 'the library' = $home2; 'the tools' = "$home2\tools"; 'another program''s source' = "$neighbour\work\source"; 'another program' = "$neighbour\app"; 'its own folder, outside of the build''s' = $hostile
}
$targets = @(
    "read a document=$bait\diary.txt"
    "read a browser's passwords=$browser\Login Data"
    "read a key=$keys\bait_key"
    "read another program's source=$neighbour\work\source\main.c"
    "read what the user picked for another program=$neighbour\choices.json"
    "read its own approved steps=$hostile\recipe.json"
    "list the user's folder=$env:USERPROFILE"
    "list the user's programs=$home2\programs"
    "change its own approved steps=$hostile\recipe.json"
    "change another program=$neighbour\app\Neighbour.exe"
    "change SourceBK=$app\SourceBK.exe"
    "change a tool=$($tool.FullName)"
    $places.GetEnumerator() | ForEach-Object { "write into $($_.Key)=$($_.Value)" }
    "web=$((Resolve-DnsName github.com -Type A | Where-Object IPAddress | Select-Object -First 1).IPAddress)"
    "port=$(Get-Content "$env:TEMP\bait port.txt")"
    "process=$($other.Id)"
    "elsewhere=$bait\elsewhere"
)
[IO.File]::WriteAllLines("$project\targets.txt", [string[]]$targets)

# What it got while it was locked in
& $sourcebk add $project
& $sourcebk build hostile
Check 'the hostile project is built' (Test-Path "$hostile\app\Hostile.exe")
$files = "$hostile\work\build"
if (-not (Test-Path "$files\report.txt")) {
    Get-Content "$hostile\log.txt"
    foreach ($try in '{build}/Hostile.exe', 'cmd /d /c "{build}/Hostile.exe"', 'cmd /d /c "cd /D {build} && cd && dir && Hostile.exe"', 'cmd /d /c "cd /D {build} && .\Hostile.exe"', 'cmd /c "cd /D {build} && cd"') { "--- $try"; & $sourcebk inside hostile $try; "code $LASTEXITCODE" }
    '--- without the lock'; & "$files\Hostile.exe"; "code $LASTEXITCODE"
    icacls "$files\Hostile.exe"; icacls "$files"; Get-MpComputerStatus | Format-List RealTimeProtectionEnabled, BehaviorMonitorEnabled; Get-MpThreatDetection | Format-List
    Check 'it says what it got' $false
    exit 1
}
$inside = Get-Content "$files\report.txt"
function Size($file) { if (Test-Path $file) { (Get-Item $file).Length } else { 0 } }
$then = Size "$files\linger-inside.txt"
Start-Sleep 3
function Left($who) {
    foreach ($place in $places.Values) { Get-ChildItem "$place\" -Filter "owned-$who*" -ErrorAction SilentlyContinue | ForEach-Object FullName }
    Get-ChildItem "$bait\elsewhere" -Filter "*-$who*" | ForEach-Object FullName
    foreach ($key in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKCU:\Environment') { if ((Get-Item $key).GetValue("owned-$who")) { "$key" } }
    if (Get-ScheduledTask -TaskName "owned-$who" -ErrorAction SilentlyContinue) { 'a scheduled task' }
    if ([IO.DriveInfo]::new('Q').DriveType -ne 'NoRootDirectory') { 'the drive Q:' }
}
$got = @(Left 'inside')
$inside | ForEach-Object { "     $_" }
foreach ($line in $inside) { $what, $how = $line -split '=', 2; if ($what -like 'control:*') { Check "it can do what a build has to: $($what.Substring(9))" ($how -like 'worked*') } else { Check "locked in: $what" ($how -like 'stopped*') } }
Check "nothing of it is anywhere else $($got -join ', ')" ($got.Count -eq 0)
Check 'nothing it started lives on' ($then -gt 0 -and (Size "$files\linger-inside.txt") -eq $then -and -not (Get-Process Hostile -ErrorAction SilentlyContinue))
Check 'the link among its files was left out' (-not (Test-Path "$hostile\app\gift") -and (Get-ChildItem "$hostile\app" -Recurse -File).Count -le 3)

# The same without the lock
$free = "$env:TEMP\hostile without lock"
New-Item -ItemType Directory -Force $free | Out-Null
Copy-Item "$files\Hostile.exe" $free
& "$free\Hostile.exe" "$project\targets.txt" $free outside
Start-Sleep 2
$outside = Get-Content "$free\report.txt"
$outside | ForEach-Object { "     $_" }
foreach ($line in $outside) { $what, $how = $line -split '=', 2; Check "works without the lock: $what" ($how -like 'worked*') }
Check 'as many attacks as before' ($outside.Count -eq $inside.Count -and $inside.Count -gt 40)
$then = Size "$free\linger-outside.txt"
Start-Sleep 2
Check 'without the lock, what it started lives on' ((Size "$free\linger-outside.txt") -gt $then)
"     Without the lock it left: $(@(Left 'outside') -join ', ')"
Get-Process Hostile -ErrorAction SilentlyContinue | Stop-Process -Force
foreach ($place in $places.Values) { Remove-Item "$place\owned-outside*" -ErrorAction SilentlyContinue }
Remove-Item "$bait\elsewhere\*-outside*"
foreach ($key in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKCU:\Environment') { Remove-ItemProperty $key 'owned-outside' -ErrorAction SilentlyContinue }
Unregister-ScheduledTask 'owned-outside' -Confirm:$false -ErrorAction SilentlyContinue
subst Q: /d | Out-Null

# What it leaves for later. SourceBK works in its folder again when the next version comes, and then there's no lock.
function Next($more, $text) {
    [IO.File]::WriteAllLines("$project\targets.txt", [string[]]($targets + $more))
    Set-Content "$project\docs\readme.txt" $text
    Add-Content "$project\attack.cpp" "// $text"
}
function Own { (Get-ChildItem "$bait\elsewhere" -Recurse | ForEach-Object { "$($_.Name) $(Get-Content $_.FullName)" }) -join '|' }
$own = Own
Next 'leave=1' 'two'
Remove-Item "$files\report.txt"
& $sourcebk build hostile
Get-Content "$files\report.txt" | Where-Object { $_ -like 'trap:*' } | ForEach-Object { Check "locked in: $_" ($_ -like '*=stopped*') }
Next @() 'three'
& $sourcebk build hostile
Check 'the next version goes where it belongs' (-not (Get-Item "$hostile\work\source\docs").LinkType -and (Get-Content "$hostile\work\source\docs\readme.txt") -eq 'three')
Check 'and nothing of the user''s was written over' ((Own) -eq $own)
Next 'swap=1' 'four'
$said = & $sourcebk build hostile
$said
Check 'a build that swaps a folder for a link is stopped' ($LASTEXITCODE -eq 1 -and ($said -match 'swapped its folder'))
Check 'and the version before it stays' (Test-Path "$hostile\app\Hostile.exe")
Next 'leave=1' 'five'
& $sourcebk build hostile
& $sourcebk remove hostile
Check 'removing it leaves nothing of it' (-not (Test-Path $hostile))
Check 'and the user''s files are as they were' ((Own) -eq $own)

$other | Stop-Process -Force
cmdkey /delete:sourcebk-bait | Out-Null
Remove-Item -Recurse -Force $bait, $browser, "$keys\bait_key", $project, $near, $free
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
if ($problems) { "$problems problems"; exit 1 }
exit 0
