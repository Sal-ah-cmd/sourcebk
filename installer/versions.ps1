# Branches and commits, two versions side by side, and the ways to install something, with real programs.
# Each program is started the way a user would do it, and then it's looked at where it really put its settings.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function Link($name) { (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\SourceBK\$name.lnk") }
function Running($folder) { @(Get-Process | Where-Object { $_.Path -like "$folder\*" }) }
function Stop-In($folder) { Running $folder | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2 }
# Everything about files in the user's profile that has a program's name in it
function Profile($like) { @(Get-ChildItem $env:APPDATA, $env:LOCALAPPDATA -Recurse -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match $like -and $_.FullName -notlike "$home2\*" -and $_.FullName -notlike "$app\*" -and $_.FullName -notlike "$menu\*" -and $_.FullName -notlike '*\Recent\*' } | ForEach-Object { "$($_.FullName) $($_.LastWriteTimeUtc.Ticks)" } | Sort-Object) }
# What's new or different in the second list. Nothing, if they're the same.
function Different($before, $now) { @($now | Where-Object { @($before) -notcontains $_ }) }
function WaitRunning($folder, $seconds = 30) { for ($i = 0; $i -lt $seconds; $i++) { if ((Running $folder).Count) { return $true }; Start-Sleep 1 }; $false }

# Two versions of a Godot program
& $sourcebk add pixelorama
& $sourcebk build pixelorama
Start-Process "$menu\SourceBK\Pixelorama.lnk"
Check 'the first one runs' (WaitRunning "$home2\programs\pixelorama\app")
Start-Sleep 12
Stop-In "$home2\programs\pixelorama\app"
$before = Profile 'pixelorama'
"     $($before.Count) files in the profile, such as $($before | Select-Object -First 2)"
Check 'it has its settings where programs have them' ($before.Count -gt 0)
& $sourcebk beside pixelorama 1.2.4
$old = "$home2\programs\pixelorama-1-2-4"
Check 'both versions are there' ((& $sourcebk list) -match '^pixelorama +1\.2\.5' -and (& $sourcebk list) -match '^pixelorama-1-2-4 +1\.2\.4')
Check 'the source was only downloaded once' ((Get-Content "$old\log.txt") -match 'Copied the source from Pixelorama')
Check 'it begins with a copy of the settings' (@(Get-ChildItem "$old\app\settings" -Recurse -File -ErrorAction SilentlyContinue).Count -gt 0)
Check 'each has its shortcut' ((Link 'Pixelorama').TargetPath -eq "$home2\programs\pixelorama\app\Pixelorama.exe" -and (Link 'Pixelorama 1.2.4').TargetPath -eq "$app\SourceBK.exe" -and (Link 'Pixelorama 1.2.4').Arguments -eq '--open pixelorama-1-2-4')
Check 'a double click still opens the first one' ((Get-ItemProperty 'HKCU:\Software\Classes\.pxo').'(default)' -eq 'SourceBK.pixelorama')
Get-ChildItem "$old\app\settings" -Recurse -File | Remove-Item -Force
Start-Process "$menu\SourceBK\Pixelorama 1.2.4.lnk"
Check 'the older one runs from its shortcut' (WaitRunning "$old\app")
Start-Sleep 12
Picture 'versions, both'
Stop-In "$old\app"
$own = @(Get-ChildItem "$old\app\settings" -Recurse -File -ErrorAction SilentlyContinue)
"     its own settings: $($own.FullName | Select-Object -First 3)"
Check 'it wrote its settings next to itself' ($own.Count -gt 0)
Check 'and nothing into those of the first one' (-not (Different $before (Profile 'pixelorama')))

# In the window
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Pixelorama' 30
Press $window 'Versions'
[void](WaitFor $window 'Keep both, 1.2.4' 30)
Start-Sleep 1
Picture 'versions'
Press $window 'A branch or commit'
Check 'the window lists its branches' ($null -ne (WaitFor $window 'Look at it, master' 30))
Fill $window 'Branch, commit or link' 'https://github.com/Orama-Interactive/Pixelorama/tree/master'
Check 'and finds one by its link' ($null -ne (WaitFor $window 'Follow this branch' 30))
Start-Sleep 1
Picture 'versions, a branch'
Press $window 'Keep both'
Start-Sleep 1
Picture 'versions, keep both'
Press $window 'Cancel'
Press $window 'Library'
Press $window 'Add a program'
Fill $window 'Link to the source code' 'https://github.com/tildearrow/furnace'
[void](WaitFor $window 'Version' 30)
Start-Sleep 3
Picture 'versions, adding'
Close-Window $window

# An Electron program, portable and on another drive
& $sourcebk add https://github.com/JannisX11/blockbench portable
& $sourcebk build blockbench
$box = "$home2\programs\blockbench\app"
Check 'a portable one has no shortcut' ((Test-Path "$box\Blockbench.exe") -and -not (Test-Path "$menu\SourceBK\Blockbench.lnk"))
$stick = 'C:\A stick\Blockbench'
New-Item -ItemType Directory -Force (Split-Path $stick) | Out-Null
Copy-Item -Recurse $box $stick
$before = Profile 'blockbench'
Start-Process "$stick\Start Blockbench.cmd"
Check 'it runs from where it was copied' (WaitRunning $stick)
Start-Sleep 15
Picture 'versions, portable'
Stop-In $stick
$own = @(Get-ChildItem "$stick\settings" -Recurse -File -ErrorAction SilentlyContinue)
"     its settings there: $($own.Count) files, such as $($own.Name | Select-Object -First 4)"
Check 'with its settings there' ($own.Count -gt 3)
$left = Different $before (Profile 'blockbench')
$left | ForEach-Object { "     in the profile: $_" }
Check 'and none in the profile' (-not $left)
Remove-Item -Recurse -Force 'C:\A stick'
& $sourcebk open blockbench
Check 'SourceBK opens it, too' (WaitRunning $box)
Start-Sleep 10
Stop-In $box
Check 'with its settings next to it' (@(Get-ChildItem "$box\settings" -Recurse -File -ErrorAction SilentlyContinue).Count -gt 3 -and -not (Different $before (Profile 'blockbench')))
& $sourcebk install blockbench normal
Check 'and it can be a normal one again' ((Link 'Blockbench').TargetPath -eq "$box\Blockbench.exe" -and -not (Test-Path "$box\Start Blockbench.cmd"))
& $sourcebk remove blockbench

# A branch, only to try, and one of its commits next to it
$said = & $sourcebk add https://github.com/nezvers/Godot-GameTemplate/tree/file_loader try
$said
Check 'a link to a branch is that branch' ($said -match '^The branch file_loader\. Its code is from')
& $sourcebk build game-template
$game = "$home2\programs\game-template"
Check 'its newest code was built' ((Get-Content "$game\app\.sourcebk.json" -Raw) -match 'a393a48df7a1a4916b9c6d28baf5c5afba7cb61f' -or (Get-Content "$game\choices.json" -Raw) -match '"branch": "file_loader"')
Check 'one that is only tried has no shortcut' (-not (Test-Path "$menu\SourceBK\Game Template*.lnk"))
& $sourcebk beside game-template https://github.com/nezvers/Godot-GameTemplate/commit/089530dbb3e722630f14fc6c74c3803e3bf1f1e3 'Game Template, before'
Check 'one exact commit' ((Get-Content "$home2\programs\game-template-before\app\.sourcebk.json" -Raw) -match '"commit": "089530dbb3e722630f14fc6c74c3803e3bf1f1e3"')
& $sourcebk open game-template
Check 'it runs' (WaitRunning "$game\app")
Start-Sleep 12
& $sourcebk check | Out-Null
Check 'it stays while it is open' (Test-Path "$game\app\.sourcebk.json")
Stop-In "$game\app"
& $sourcebk check | Out-Null
Check 'and is gone after it was closed' (-not (Test-Path $game))
Check 'the other one is not' (Test-Path "$home2\programs\game-template-before\app\.sourcebk.json")
& $sourcebk remove game-template-before

# Commits that GitHub shows under a project's address, though they aren't part of it
$ours = & $sourcebk add https://github.com/octocat/Hello-World/commit/7fd1a60b01f91b314f59955a4e4d4e80d8edf11d
$theirs = & $sourcebk add https://github.com/octocat/Hello-World/commit/549d75694b43ff0d0f71018200401d956374841e
$ours; $theirs
Check 'a commit of the project' (($ours -match 'The commit 7fd1a60') -and -not ($ours -match 'main branch'))
Check 'a commit from a stranger' (($theirs -match 'The commit 549d756') -and ($theirs -match "isn't in the project's main branch|couldn't find out whether"))
$pull = & $sourcebk add https://github.com/octocat/Hello-World/pull/1
$pull
Check 'a pull request is not taken for a version of the project' ($LASTEXITCODE -eq 1 -and "$pull" -notmatch 'The commit')

# A zip for another PC. This program needs Microsoft's runtime, which isn't on every PC.
$mine = "$env:USERPROFILE\Documents\Hello zip"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(HelloZip CXX)`nadd_executable(HelloZip main.cpp)"
Set-Content "$mine\main.cpp" "#include <iostream>`n#include <string>`nint main() { std::string s = `"packed`"; std::cout << s << std::endl; return 0; }"
& $sourcebk add $mine zip
& $sourcebk build hello-zip
$zip = Get-ChildItem "$env:USERPROFILE\Downloads\HelloZip*.zip", "$env:USERPROFILE\Downloads\Hello zip*.zip" -ErrorAction SilentlyContinue | Select-Object -First 1
Check 'the zip is in the downloads' ($null -ne $zip)
if ($zip) {
    Expand-Archive $zip.FullName 'C:\Unpacked'
    Get-ChildItem 'C:\Unpacked' -Recurse -File | ForEach-Object { "     $($_.FullName) $($_.Length)" }
    Check 'with the runtime' (@(Get-ChildItem 'C:\Unpacked' -Recurse -Filter 'vcruntime140*.dll').Count -gt 0 -and @(Get-ChildItem 'C:\Unpacked' -Recurse -Filter 'msvcp140.dll').Count -eq 1)
    Check 'and it runs' ((& (Get-ChildItem 'C:\Unpacked' -Recurse -Filter 'HelloZip.exe').FullName) -eq 'packed')
    Check 'nothing of it is in the Start menu' (-not (Test-Path "$menu\SourceBK\Hello*.lnk"))
}
& $sourcebk remove hello-zip

# Without SourceBK, the shortcut of the older version goes on working.
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
Start-Sleep 3
Check 'its shortcut does without SourceBK' ((Link 'Pixelorama 1.2.4').TargetPath -eq "$old\app\Start Pixelorama 1.2.4.cmd")
Start-Process "$menu\SourceBK\Pixelorama 1.2.4.lnk"
Check 'and starts the program' (WaitRunning "$old\app")
Start-Sleep 5
Stop-In "$old\app"
$before = Profile 'pixelorama'
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
& $sourcebk remove pixelorama-1-2-4
Check 'removing it leaves the first one and its settings' ((Test-Path "$menu\SourceBK\Pixelorama.lnk") -and -not (Test-Path "$menu\SourceBK\Pixelorama 1.2.4.lnk") -and -not (Different $before (Profile 'pixelorama')) -and @(Profile 'pixelorama').Count -ge @($before).Count)
& $sourcebk remove pixelorama
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
if ($problems) { "$problems problems"; exit 1 }
exit 0
