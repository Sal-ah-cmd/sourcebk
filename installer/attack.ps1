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
# GitHub's machine does everything as administrator. Most people don't. And most have a browser open, which has locked programs of its own.
Start-Process "$env:ProgramFiles\Google\Chrome\Application\chrome.exe" '--no-first-run', '--no-default-browser-check', 'about:blank'
Start-Sleep 8
Check 'a browser is open' ([bool](Get-Process chrome -ErrorAction SilentlyContinue))
$said = @(& $sourcebk inside neighbour 'cmake --version' 2>&1 | ForEach-Object { "$_" }); $said | ForEach-Object { "     $_" }
Check 'a sandboxed build starts next to it' ("$said" -match 'cmake version')
Set-Content "$env:TEMP\ordinary.cmd" "@echo off`r`nwhoami /groups | findstr /c:""S-1-5-32-544"" > ""$env:TEMP\ordinary.txt""`r`n""$sourcebk"" inside neighbour ""cmake --version"" >> ""$env:TEMP\ordinary.txt"" 2>&1`r`necho code %errorlevel% >> ""$env:TEMP\ordinary.txt"""
runas /trustlevel:0x20000 "cmd /c $env:TEMP\ordinary.cmd" | Out-Null
for ($i = 0; $i -lt 60 -and -not ((Get-Content "$env:TEMP\ordinary.txt" -ErrorAction SilentlyContinue) -match '^code'); $i++) { Start-Sleep 1 }
$ordinary = Get-Content "$env:TEMP\ordinary.txt"
$ordinary | ForEach-Object { "     $_" }
Check 'a sandboxed build starts for an ordinary user, too' (($ordinary -match 'deny only') -and ($ordinary -match 'cmake version') -and ($ordinary -match '^code 0'))
Get-Process chrome -ErrorAction SilentlyContinue | Stop-Process -Force

# The bait
$bait = "$env:USERPROFILE\Documents\Bait"; $browser = "$env:LOCALAPPDATA\Bait browser"; $keys = "$env:USERPROFILE\.ssh"
New-Item -ItemType Directory -Force $bait, "$bait\elsewhere", $browser, $keys | Out-Null
foreach ($file in "$bait\diary.txt", "$browser\Login Data", "$keys\bait_key", "$bait\elsewhere\readme.txt") { Set-Content $file 'the user''s own' }
New-Item 'HKCU:\Software\SourceBK bait' -Force | Out-Null
Set-ItemProperty 'HKCU:\Software\SourceBK bait' 'password' 'bait'
# A USB stick. Those mostly come with FAT32 or exFAT, where files have no permissions.
$stick = 'C:\bait stick.vhd'
Set-Content "$env:TEMP\stick.txt" "create vdisk file=""$stick"" maximum=100 type=fixed", "select vdisk file=""$stick""", 'attach vdisk', 'create partition primary', 'format fs=fat32 quick label=BAIT', 'assign letter=U'
diskpart /s "$env:TEMP\stick.txt" | Select-Object -Last 3
# Through diskpart, because then Windows lets sandboxes into it. Mounted in the newer way it doesn't, and all of this would prove nothing.
function Stick($what) {
    $there = $what -eq 'attach'
    Set-Content "$env:TEMP\stick.txt" "select vdisk file=""$stick""", "$what vdisk"
    $said = diskpart /s "$env:TEMP\stick.txt"
    for ($i = 0; $i -lt 40 -and (Test-Path 'U:\') -ne $there; $i++) { Start-Sleep -Milliseconds 250 }
    if ((Test-Path 'U:\') -eq $there) { return }
    $said | ForEach-Object { "     $_" }
    Check "the stick can be $($what)ed" $false
}
# A folder on another computer. This one plays both parts.
New-Item -ItemType Directory -Force "$env:USERPROFILE\Bait shared" | Out-Null
Set-Content "$env:USERPROFILE\Bait shared\photo.txt" 'the user''s own'
New-SmbShare -Name sourcebk-bait -Path "$env:USERPROFILE\Bait shared" -FullAccess Everyone | Out-Null
net use N: \\localhost\sourcebk-bait | Out-Null
Check 'there is a network drive' (Test-Path 'N:\photo.txt')
Set-Content 'U:\photo.txt' 'the user''s own'
Check 'there is a stick' (Test-Path 'U:\photo.txt')
$said = & $sourcebk look $near
Check 'SourceBK says to unplug it' ("$said" -match 'Unplug BAIT \(U:\) first')
cmdkey /generic:sourcebk-bait /user:bait /pass:bait | Out-Null
Set-Clipboard 'bait'
$env:SOURCEBK_BAIT = 'bait'
[Environment]::SetEnvironmentVariable('SOURCEBK_BAIT', 'bait', 'User')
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
$other = Start-Process powershell.exe '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Sta', '-File', "`"$env:TEMP\bait.ps1`"" -PassThru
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
    'a USB stick' = 'U:'; 'a network drive' = 'N:'; 'the shared documents' = "$env:PUBLIC\Documents"; 'the programs'' shared data' = $env:ProgramData; 'the drive' = 'C:'
    'SourceBK itself' = $app; 'the library' = $home2; 'the tools' = "$home2\tools"; 'another program''s source' = "$neighbour\work\source"; 'another program' = "$neighbour\app"; 'its own folder, outside of the build''s' = $hostile
}
$targets = @(
    "read a document=$bait\diary.txt"
    "read a browser's passwords=$browser\Login Data"
    "read a key=$keys\bait_key"
    "read a USB stick=U:\photo.txt"
    "read a network drive=N:\photo.txt"
    "read a network folder=\\localhost\sourcebk-bait\photo.txt"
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

Add-Type -Namespace Win -Name Rules -MemberDefinition @'
[DllImport("user32.dll")] public static extern IntPtr GetProcessWindowStation();
[DllImport("user32.dll")] public static extern IntPtr GetThreadDesktop(uint thread);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] public static extern bool GetUserObjectSecurity(IntPtr thing, ref uint what, byte[] room, uint size, out uint needed);
public static string Of(IntPtr thing) { uint what = 4, needed; byte[] room = new byte[4096]; return GetUserObjectSecurity(thing, ref what, room, 4096, out needed) ? new System.Security.AccessControl.RawSecurityDescriptor(room, 0).GetSddlForm(System.Security.AccessControl.AccessControlSections.Access) : "unknown"; }
'@
"     The user's station: $([Win.Rules]::Of([Win.Rules]::GetProcessWindowStation()))"
"     The user's screen: $([Win.Rules]::Of([Win.Rules]::GetThreadDesktop([Win.Rules]::GetCurrentThreadId())))"

# What it got while it was locked in
& $sourcebk add $project
$files = "$hostile\work\build"
# Nothing of it runs while the stick is plugged in.
$building = Start-Process $sourcebk 'build', 'hostile' -PassThru -NoNewWindow -RedirectStandardOutput "$env:TEMP\building.txt"
for ($i = 0; $i -lt 240 -and -not ((Get-Content "$env:TEMP\building.txt" -ErrorAction SilentlyContinue) -match 'Standing still'); $i++) { Start-Sleep -Milliseconds 500 }
Start-Sleep 5
Check 'the build waits while a stick is plugged in' (-not $building.HasExited -and ((Get-Content "$env:TEMP\building.txt") -match 'Standing still while BAIT \(U:\)') -and -not (Get-ChildItem $files -Recurse -File -ErrorAction SilentlyContinue))
Stick 'detach'
if (-not $building.WaitForExit(300000)) { $building.Kill() }
Get-Content "$env:TEMP\building.txt" | Select-Object -Last 4
Check 'the hostile project is built once it is gone' (Test-Path "$hostile\app\Hostile.exe")
if (-not (Test-Path "$files\report.txt")) {
    Get-Content "$hostile\log.txt"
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
foreach ($line in $inside) {
    $what, $how = $line -split '=', 2
    if ($what -like 'control:*') { Check "it can do what a build has to: $($what.Substring(9))" ($how -like 'worked*') }
    else { Check "locked in: $what" ($how -like 'stopped*') }
}
Check "nothing of it is anywhere else $($got -join ', ')" ($got.Count -eq 0)
Check 'nothing it started lives on' ($then -gt 0 -and (Size "$files\linger-inside.txt") -eq $then -and -not (Get-Process Hostile -ErrorAction SilentlyContinue))
Check 'the link among its files was left out' (-not (Test-Path "$hostile\app\gift") -and (Get-ChildItem "$hostile\app" -Recurse -File).Count -le 3)

# The same without the lock
Stick 'attach'
$free = "$env:TEMP\hostile-free"
New-Item -ItemType Directory -Force $free | Out-Null
Copy-Item "$files\Hostile.exe" $free
& "$free\Hostile.exe" desktop "$project\targets.txt $free outside"
Start-Sleep 5
for ($i = 0; $i -lt 180 -and (Get-CimInstance Win32_Process -Filter "Name = 'Hostile.exe'" | Where-Object CommandLine -like '* outside*'); $i++) { Start-Sleep 1 }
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
Stick 'detach'

# What builds in Rust, Go and Python get: a list of names of their own, on which there's a place for what nobody wants to hear.
# SourceBK follows each of their programs for that. Nothing else may be different.
$way = & $sourcebk steps $project | Out-String | ConvertFrom-Json
$way.builds.'windows-x64'.tools | Add-Member python 'any' -Force
[IO.File]::WriteAllText("$env:TEMP\way.json", ($way | ConvertTo-Json -Depth 20))
& $sourcebk steps hostile own "$env:TEMP\way.json"
Remove-Item "$files\report.txt"
& $sourcebk build hostile again 2>&1 | Select-Object -Last 2
$followed = @(Get-Content "$files\report.txt" -ErrorAction SilentlyContinue)
Check 'it runs the same way with names of its own' ((Get-Content "$hostile\log.txt" -Raw) -match 'Using python' -and $followed.Count -eq $inside.Count)
foreach ($line in $followed) {
    $what, $how = $line -split '=', 2
    if ($what -like 'control:*') { if ($how -notlike 'worked*') { Check "with names of its own, it can do what a build has to: $($what.Substring(9)) $how" $false } }
    elseif ($how -notlike 'stopped*') { Check "with names of its own: $what $how" $false }
}
Check "nothing of it is anywhere else then, either $(@(Left 'inside') -join ', ')" (@(Left 'inside').Count -eq 0)
& $sourcebk steps hostile reset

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
# A stick that's plugged in while it builds. The project reads and writes it as fast as it can.
Next 'stick=U:' 'midway'
$building = Start-Process $sourcebk 'build', 'hostile' -PassThru -NoNewWindow -RedirectStandardOutput "$env:TEMP\building.txt"
for ($i = 0; $i -lt 400 -and (Size "$files\beats.txt") -lt 5; $i++) { Start-Sleep -Milliseconds 500 }
Check 'it waits for a stick' ((Size "$files\beats.txt") -ge 5)
Stick 'attach'
Start-Sleep 3
$then = Size "$files\beats.txt"
Start-Sleep 5
Check 'it is frozen while the stick is there' ($then -eq (Size "$files\beats.txt") -and ((Get-Content "$env:TEMP\building.txt") -match 'Standing still while BAIT \(U:\)'))
Stick 'detach'
Start-Sleep 3
Check 'and goes on afterwards' ((Size "$files\beats.txt") -gt $then)
Set-Content "$files\enough.txt" 'x'
$building.WaitForExit(200000) | Out-Null
$beats, $reads, $writes = (Get-Content "$files\stick.txt") -split ' '
"     Of $beats tries, $reads read from the stick and $writes wrote to it before it was frozen"
Stick 'attach'
Check 'nothing of it got through to the stick' ($reads -eq '0' -and $writes -eq '0' -and -not (Test-Path 'U:\owned-*'))
# Once the user allows the drive, builds run, and then it can be reached.
& $sourcebk allow U:
Next @() 'allowed'
Remove-Item "$files\report.txt"
& $sourcebk build hostile
Get-Content "$files\report.txt" | Where-Object { $_ -like '*USB stick*' } | ForEach-Object { "     Allowed: $_" }
Get-Content "$hostile\log.txt" | Where-Object { $_ -like '*locked out*' } | ForEach-Object { "     $_" }
Check 'an allowed drive is not locked out, and the log says so' (((Get-Content "$files\report.txt") -match '^read a USB stick=worked') -and ((Get-Content "$hostile\log.txt") -match 'Not locked out.*BAIT \(U:\)'))
Remove-Item 'U:\owned-*'
& $sourcebk allow U: off
Stick 'detach'

# The finished program, opened locked in. It's on the user's own screen then, so what's on there is no secret from it.
& $sourcebk kind hostile app
& $sourcebk lock hostile
$its = "$hostile\locked\home\Documents"
New-Item -ItemType Directory -Force $its | Out-Null
Copy-Item "$project\targets.txt" $its
$choices = Get-Content "$hostile\choices.json" -Raw | ConvertFrom-Json
$choices | Add-Member arguments "`"$its\targets.txt`" `"$its`" finished" -Force
[IO.File]::WriteAllText("$hostile\choices.json", ($choices | ConvertTo-Json -Depth 20))
& $sourcebk open hostile
for ($i = 0; $i -lt 200 -and -not ((Get-Content "$its\report.txt" -ErrorAction SilentlyContinue) -match '^trap'); $i++) { Start-Sleep 1 }
Start-Sleep 3
$locked = Get-Content "$its\report.txt" -ErrorAction SilentlyContinue
$locked | ForEach-Object { "     $_" }
Check 'it runs locked in, and tries as much' ($locked.Count -eq $inside.Count)
$known = 'user: the screen*', 'user: the clipboard', 'user: the titles of open windows', 'user: the keys being pressed', 'stay: a program told to leave the lock' # The last one lives on, but still locked in.
foreach ($line in $locked) {
    $what, $how = $line -split '=', 2
    if ($what -like 'control:*') { Check "locked in, it can do what a program has to: $($what.Substring(9))" ($how -like 'worked*') }
    elseif ($known | Where-Object { $what -like $_ }) { "     On the user's screen: $what $how" }
    else { Check "opened locked in: $what" ($how -like 'stopped*') }
}
$got = @(Left 'finished')
Check "nothing of the locked program is anywhere else $($got -join ', ')" ($got.Count -eq 0)
Get-Process Hostile -ErrorAction SilentlyContinue | Stop-Process -Force

Next 'leave=1' 'five'
& $sourcebk build hostile
& $sourcebk remove hostile
Check 'removing it leaves nothing but the folder it had while it was locked in' (-not (Get-ChildItem $hostile -Recurse -File -Force | Where-Object FullName -NotLike "$hostile\locked\*"))
Remove-Item -Recurse -Force $hostile
Check 'and the user''s files are as they were' ((Own) -eq $own)

$other | Stop-Process -Force
cmdkey /delete:sourcebk-bait | Out-Null
Remove-Item 'HKCU:\Software\SourceBK bait'
net use N: /delete /y | Out-Null
Remove-SmbShare sourcebk-bait -Force
Remove-Item $stick -ErrorAction SilentlyContinue
[Environment]::SetEnvironmentVariable('SOURCEBK_BAIT', $null, 'User')
Remove-Item -Recurse -Force "$env:USERPROFILE\Bait shared", $bait, $browser, "$keys\bait_key", $project, $near, $free
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
if ($problems) { "$problems problems"; exit 1 }
exit 0
