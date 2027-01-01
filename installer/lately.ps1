# What SourceBK remembers of what it did, and undoing it. Projects that are only watched, a real fix that wasn't released yet,
# and waiting with big downloads and updates for a good moment.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$sourcebk = "$app\command\sourcebk.exe"
function Said($lines) { @($lines) | ForEach-Object { "     $_" } | Out-Host }
function Record($id) { Get-Content "$home2\programs\$id\app\.sourcebk.json" -Raw | ConvertFrom-Json }
function Past { @(Get-Content "$home2\history.jsonl" -ErrorAction SilentlyContinue | ForEach-Object { $_ | ConvertFrom-Json }) }
function Classes($path) { Get-ItemProperty "HKCU:\Software\Classes\$path" -ErrorAction SilentlyContinue }
function Settings($change) {
    $file = "$home2\settings.json"
    $now = if (Test-Path $file) { Get-Content $file -Raw | ConvertFrom-Json } else { [pscustomobject]@{ format = 1 } }
    foreach ($one in $change.GetEnumerator()) { $now | Add-Member -NotePropertyName $one.Key -NotePropertyValue $one.Value -Force }
    $now | ConvertTo-Json -Depth 20 | Set-Content $file
}
function InBackground { Remove-Item "$home2\checked" -ErrorAction SilentlyContinue; Clear-Content "$home2\sourcebk.log" -ErrorAction SilentlyContinue; Start-Process "$app\SourceBK.exe" '--check' -Wait; Get-Content "$home2\sourcebk.log" | Select-Object -Last 12 }
$uses = { [Environment]::GetEnvironmentVariable('Path', 'User') -split ';' -contains "$home2\commands" }
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait

# ---- History ----
# A real program, and a recipe that says it's one with a window that opens a kind of file.
Set-Content "$env:TEMP\squeezer.json" @'
{ "recipe": 1, "name": "Squeezer", "source": "https://github.com/google/brotli", "opens": [".squeezed", ".squeezer"], "builds": { "windows-x64": {
  "tools": { "msvc": "17+", "cmake": "any", "ninja": "any" }, "set": { "CC": "cl", "CXX": "cl" },
  "steps": ["cmake -G Ninja -S . -B {build} -DCMAKE_BUILD_TYPE=Release -DBUILD_SHARED_LIBS=OFF", "cmake --build {build} --parallel {jobs}"], "keep": ["{build}/brotli.exe"], "start": "brotli.exe" } } }
'@
Said (& $sourcebk add "$env:TEMP\squeezer.json" 2>&1)
Said (& $sourcebk build squeezer 1.1.0 2>&1)
if (-not (Test-Path "$home2\programs\squeezer\app\brotli.exe")) { Get-Content "$home2\programs\squeezer\log.txt" -Tail 30 | ForEach-Object { "     $_" } }
Check 'a program is installed' ((Record squeezer).version -eq 'v1.1.0')
$said = @(& $sourcebk history); Said $said
$first = (Past)[-1]
Check 'the history says what came with it' ($first.what -eq 'installed' -and "$said" -match 'Installed Squeezer 1\.1\.0' -and "$said" -match '\+ A shortcut in the Start menu' -and "$said" -match '\+ Opens \.squeezed files' -and "$said" -match '\+ Opens \.squeezer files')
Check 'and that is really there' ((Test-Path "$menu\SourceBK\Squeezer.lnk") -and (Classes '.squeezed').'(default)' -eq 'SourceBK.squeezer')
Said (& $sourcebk history undo $first.id .squeezed)
Check 'one kind of file can be taken back' (-not (Classes '.squeezed').'(default)' -and $null -eq (Classes '.squeezed\OpenWithProgids').'SourceBK.squeezer' -and (Classes '.squeezer').'(default)' -eq 'SourceBK.squeezer')
Said (& $sourcebk history undo $first.id menu)
Check 'so can the shortcut' (-not (Test-Path "$menu\SourceBK\Squeezer.lnk"))
$last = (Past)[-1]
Check 'that is in the history, too' ($last.what -eq 'changed' -and $last.taken[0].what -eq 'menu')
& $sourcebk history undo $last.id menu | Out-Null
Check 'and can be undone itself' (Test-Path "$menu\SourceBK\Squeezer.lnk")
$again = @(& $sourcebk history undo $last.id menu 2>&1)
Check 'but only once' ($LASTEXITCODE -eq 1 -and "$again" -match "not as it was anymore")
Said (& $sourcebk kind squeezer command | Select-Object -First 1)
$moved = (Past)[-1]
Check 'as a command, it leaves the Start menu and has a place in the terminals' ($moved.taken.what -contains 'menu' -and $moved.put.what -contains 'command' -and $moved.put.what -contains 'path' -and (& $uses) -and (Test-Path "$home2\commands\brotli.exe"))
Said (& $sourcebk history undo $moved.id 'command brotli')
Check 'taking that back takes the folder out of the path, too' (-not (Test-Path "$home2\commands\brotli.exe") -and -not (& $uses))
Said (& $sourcebk kind squeezer original | Select-Object -First 1)

$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Settings' 40
Switch-On $window 'Notifications'
for ($i = 0; $i -lt 30 -and -not (Get-ScheduledTask 'SourceBK updates' -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
Start-Sleep 3
Press $window 'History' 20
Check 'the window shows it' ($null -ne (WaitFor $window 'Installed Squeezer 1.1.0' 20))
Start-Sleep 1
Picture 'lately, history'
Press $window 'Undo, Opens .squeezer files' 20
Start-Sleep 2
Check 'with a button for each thing' (-not (Classes '.squeezer').'(default)')
Check 'that Windows starts the check is in it' ($null -ne (Past | Where-Object { $_.what -eq 'checks' -and $_.put.what -eq 'task' }))
Close-Window $window

# ---- A fix that wasn't in a release yet ----
# It was made for brotli after 1.1.0, and 1.2.0 has it, with the same lines changed again since.
$pull = 'https://github.com/google/brotli/pull/1204'
$said = @(& $sourcebk fix squeezer $pull 2>&1); Said $said
$print = [regex]::Match("$said", 'pull/1204 ([0-9a-f]{12})').Groups[1].Value
Check 'a pull request shows who made it and what it changes' ("$said" -match '#1204' -and "$said" -match 'c/enc/literal_cost\.c' -and "$said" -match '3 files' -and $print)
Check 'and nothing is added by looking' (-not (Get-Content "$home2\programs\squeezer\choices.json" -Raw | ConvertFrom-Json).fixes)
Check 'not with another fingerprint' ((& $sourcebk fix squeezer $pull 0123456789ab 2>&1) -and -not (Get-Content "$home2\programs\squeezer\choices.json" -Raw | ConvertFrom-Json).fixes)
Said (& $sourcebk fix squeezer $pull $print)
Said (& $sourcebk build squeezer again 2>&1 | Select-Object -Last 1)
Get-Content "$home2\programs\squeezer\log.txt" | Select-String '1204' | ForEach-Object { "     $_" }
Check 'the version is built with it' ((Record squeezer).version -eq 'v1.1.0' -and @((Record squeezer).fixes).Count -eq 1)
Check 'the source has its lines' ((Get-Content "$home2\programs\squeezer\work\source\c\enc\literal_cost.c" -Raw) -match 'prologue_length')
Set-Content "$env:TEMP\text.txt" ('SourceBK ' * 500) -NoNewline
& "$home2\programs\squeezer\app\brotli.exe" -f -o "$env:TEMP\text.br" "$env:TEMP\text.txt"; & "$home2\programs\squeezer\app\brotli.exe" -d -f -o "$env:TEMP\back.txt" "$env:TEMP\text.br"
Check 'and it works' ((Get-FileHash "$env:TEMP\back.txt").Hash -eq (Get-FileHash "$env:TEMP\text.txt").Hash -and (Get-Item "$env:TEMP\text.br").Length -lt 200)
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Squeezer' 40
Press $window 'Versions' 20
[void](WaitFor $window 'Fixes on top' 20)
Start-Sleep 2
Picture 'lately, fixes on top'
Press $window 'Look for changes in it, #1204' 20
Check 'the window shows what it does' ($null -ne (WaitFor $window "Nothing in it is different since you've added it." 40))
Start-Sleep 2
Picture 'lately, a fix'
Close-Window $window
Said (& $sourcebk build squeezer 1.2.0 2>&1 | Select-Object -Last 3)
Get-Content "$home2\programs\squeezer\log.txt" | Select-String '1204' | ForEach-Object { "     $_" }
Check 'the release that has it gets along without it' ((Record squeezer).version -eq 'v1.2.0' -and -not (Record squeezer).fixes -and -not (Get-Content "$home2\programs\squeezer\choices.json" -Raw | ConvertFrom-Json).fixes)
Check 'and the history says so' ($null -ne (Past | Where-Object what -eq 'merged'))

# The same on the two other sites. These are only looked at.
foreach ($one in @{ Name = 'Ink'; Source = 'https://gitlab.com/inkscape/inkscape'; Link = 'https://gitlab.com/inkscape/inkscape/-/merge_requests/1036'; File = 'spray-tool\.cpp' }, @{ Name = 'Foot'; Source = 'https://codeberg.org/dnkl/foot'; Link = 'https://codeberg.org/dnkl/foot/pulls/2442'; File = 'foot-server\.socket' }) {
    Set-Content "$env:TEMP\$($one.Name).json" "{ `"recipe`": 1, `"name`": `"$($one.Name)`", `"source`": `"$($one.Source)`", `"builds`": { `"windows-x64`": { `"steps`": [`"cmake --version`"], `"start`": `"x.exe`" } } }"
    & $sourcebk add "$env:TEMP\$($one.Name).json" | Out-Null
    $said = @(& $sourcebk fix $one.Name $one.Link 2>&1); Said $said
    Check "$($one.Link) shows what it changes" ("$said" -match $one.File -and "$said" -match 'To put exactly this on top')
    & $sourcebk remove $one.Name | Out-Null
}

# ---- Only watched ----
$said = @(& $sourcebk watch https://github.com/tildearrow/furnace 2>&1); Said $said
Check 'a project can be watched' ("$said" -match 'Furnace' -and -not (Test-Path "$home2\programs\furnace"))
Said (& $sourcebk watch https://github.com/google/brotli 2>&1)
Check 'not one that is in the library' ($LASTEXITCODE -eq 1)
$list = Get-Content "$home2\watching.json" -Raw | ConvertFrom-Json
$newest = $list.projects[0].latest
$list.projects[0].latest = $list.projects[0].known = 'v0.6.1' # As if that had been the newest one when it was added.
$list | ConvertTo-Json -Depth 5 | Set-Content "$home2\watching.json"
Said (InBackground)
$said = @(& $sourcebk watch); Said $said
Check "a check finds the new release, $newest" ("$said" -match 'New' -and (Get-Content "$home2\watching.json" -Raw | ConvertFrom-Json).projects[0].latest -eq $newest)
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Updates' 40
Check 'the page with updates has it' ($null -ne (WaitFor $window 'Furnace, new' 20))
Start-Sleep 1
Picture 'lately, watch list'
Press $window "What's new, Furnace" 20
Start-Sleep 4
Picture 'lately, what is new in a watched project'
Close-Window $window
Said (& $sourcebk watch stop furnace)
Check 'and it can go again' (-not (Test-Path "$home2\watching.json"))

# ---- Good moments ----
function Older { # The library believes that 1.1.0 is in, and that 1.2.1 has been out for long.
    Said (& $sourcebk build squeezer 1.1.0 2>&1 | Select-Object -Last 1)
    $file = "$home2\programs\squeezer\choices.json"
    $choices = Get-Content $file -Raw | ConvertFrom-Json
    $choices.PSObject.Properties.Remove('version'); $choices.PSObject.Properties.Remove('skip')
    $choices | Add-Member -NotePropertyName auto -NotePropertyValue $true -Force
    $choices | Add-Member -NotePropertyName waitDays -NotePropertyValue 0 -Force
    $choices | ConvertTo-Json -Depth 20 | Set-Content $file
}
Older
Settings @{ buildWhen = 'night'; nightFrom = ((Get-Date).Hour + 3) % 24; nightTo = ((Get-Date).Hour + 5) % 24 }
$said = InBackground; Said $said
Start-Process "$app\SourceBK.exe" '--check' -Wait
Check 'one check soon after another looks again, because something waits' (@(Select-String 'Checking' "$home2\sourcebk.log").Count -eq 2)
Check 'by day, an update for the night waits' ("$said" -match "it's only built between" -and (Record squeezer).version -eq 'v1.1.0' -and (Test-Path "$home2\later"))
Add-Type -Namespace Win -Name Input -MemberDefinition '[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);'
[Win.Input]::mouse_event(1, 1, 1, 0, 0); [Win.Input]::mouse_event(1, -1, -1, 0, 0)
Settings @{ buildWhen = 'idle' }
$said = InBackground; Said $said
Check 'while someone is here, one for when they are away waits, too' ("$said" -match 'someone is using this PC')

# A phone's hotspot: an Android phone tells Windows that it's metered when it hands out an address, and Windows writes that down
# as it came. Here it's written behind what this machine was really told.
$adapter = Get-NetRoute -DestinationPrefix '0.0.0.0/0' | Sort-Object RouteMetric | Select-Object -First 1 | Get-NetAdapter
$told = "HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$($adapter.InterfaceGuid)"
$was = (Get-ItemProperty $told -ErrorAction SilentlyContinue).DhcpInterfaceOptions
"     $($adapter.Name) was told $(@($was).Count) bytes, and gets to the internet through $((Get-NetIPConfiguration -InterfaceIndex $adapter.ifIndex).IPv4DefaultGateway.NextHop)"
Set-ItemProperty $told DhcpInterfaceOptions ([byte[]](@($was | Where-Object { $null -ne $_ }) + 43, 0, 0, 0, 0, 0, 0, 0, 15, 0, 0, 0, 255, 255, 255, 127 + [System.Text.Encoding]::ASCII.GetBytes('ANDROID_METERED') + 0)) -Type Binary
Settings @{ buildWhen = 'any' }
$said = InBackground; Said $said
$counts = "$said" -match 'this connection is metered'
Check 'a phone''s hotspot is noticed' $counts
if ($counts) {
    Check 'over a metered connection, nothing big is downloaded' ((Record squeezer).version -eq 'v1.1.0')
    Said (& $sourcebk update 2>&1)
    $window = Start-Process "$app\SourceBK.exe" -PassThru
    Press $window 'Squeezer' 40
    Press $window 'Update now' 20
    Press $window 'Building' 10
    Check 'by hand, it waits in line' ($null -ne (Says $window '^Waits for another connection' 20))
    Start-Sleep 1
    Picture 'lately, a metered connection'
    Press $window 'Download it anyway' 20
    for ($i = 0; $i -lt 120 -and (Record squeezer).version -eq 'v1.1.0'; $i++) { Start-Sleep 2 }
    Check 'until the user wants it anyway' ((Record squeezer).version -ne 'v1.1.0')
    Close-Window $window
}
if ($null -ne $was) { Set-ItemProperty $told DhcpInterfaceOptions ([byte[]]$was) -Type Binary } else { Remove-ItemProperty $told DhcpInterfaceOptions }
Start-Sleep 3
if ((Record squeezer).version -ne 'v1.1.0') { Older }
Settings @{ buildWhen = 'night'; nightFrom = (Get-Date).Hour; nightTo = ((Get-Date).Hour + 3) % 24 }
$said = InBackground; Said $said
Check 'at night, and over any other connection, it goes in' ((Record squeezer).version -ne 'v1.1.0' -and -not (Test-Path "$home2\later"))
Check 'the history says that nobody asked for it' ((Past)[-1].what -eq 'updated' -and (Past)[-1].alone)

# ---- And out again ----
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Settings' 40
Switch-On $window 'Notifications'
Start-Sleep 5
Picture 'lately, settings'
Close-Window $window
$triggers = "$((Get-ScheduledTask 'SourceBK updates').Triggers | ForEach-Object { $_.CimClass.CimClassName })"
Check "Windows also starts the check when the night begins: $triggers" ($triggers -match 'TimeTrigger' -and $triggers -match 'DailyTrigger')
Said (& $sourcebk remove squeezer)
$last = (Past)[-1]
Check 'uninstalling is the last thing in it' ($last.what -eq 'removed' -and $last.source -eq 'https://github.com/google/brotli' -and -not (Test-Path "$menu\SourceBK\Squeezer.lnk"))
& $sourcebk watch https://github.com/tildearrow/furnace | Out-Null
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Get-ChildItem $home2 -Recurse -Force | Select-Object -First 20 | ForEach-Object { "     Left over: $($_.FullName)" } }
Check 'removing everything takes the history and the watch list along' (-not (Test-Path $home2) -and -not (Get-ScheduledTask 'SourceBK updates' -ErrorAction SilentlyContinue))
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
if ($problems) { "$problems problems"; exit 1 }
exit 0
