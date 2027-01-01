# A build that fails, the report about it, steps of the user's own, projects that use yarn and pnpm, and games. With real
# projects, the real sandbox and the real Windows.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function Record($id, $which = 'app') { Get-Content "$home2\programs\$id\$which\.sourcebk.json" -Raw | ConvertFrom-Json }
function Said($lines) { $lines | ForEach-Object { "     $_" } }
function Own($id, $change) {
    $recipe = Get-Content "$home2\programs\$id\recipe.json" -Raw | ConvertFrom-Json
    $build = $recipe.builds.PSObject.Properties | Select-Object -First 1 -ExpandProperty Value
    & $change $build
    $recipe | ConvertTo-Json -Depth 20 | Set-Content "$pwd\own steps.json"
    & $sourcebk steps $id own "$pwd\own steps.json"
}

# A project of the user's that doesn't build
$project = "$env:USERPROFILE\Documents\Broken box"
New-Item -ItemType Directory -Force "$project\src" | Out-Null
Set-Content "$project\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(broken-box C)`nadd_executable(broken-box src/main.c)`nadd_custom_command(TARGET broken-box PRE_BUILD COMMAND touch made.txt)"
Set-Content "$project\src\main.c" "int main(void) { return 0; }"
Said (& $sourcebk add $project)
Said (& $sourcebk build broken-box 2>&1)
Check 'a build that cannot work fails' ($LASTEXITCODE -ne 0)
$stopped = Get-Content "$home2\programs\broken-box\stopped.json" -Raw | ConvertFrom-Json
Check 'where it stopped is written down' ($stopped.part -eq 'steps' -and $stopped.step -eq 1 -and $stopped.command -match '--build')
$report = & $sourcebk report broken-box
Said $report
Check 'the report names the step and what it said' (($report -match 'Stopped at step 2 of') -and ($report -match "'touch' is not recognized"))
Check 'and not whose PC it was' (-not ($report -match [regex]::Escape($env:USERNAME)) -and -not ($report -match [regex]::Escape($env:COMPUTERNAME)) -and -not ($report -match 'Users'))

# The window says it, too, and what could help
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Broken box' 30
Check 'the page shows the step and what it said' ($null -ne (WaitFor $window 'What it said' 20) -and $null -ne (Says $window "'touch' is not recognized" 5))
Check 'and which tool is missing' ($null -ne (Says $window 'It needs touch, which comes with' 5))
Start-Sleep 1
Picture 'fixing, a build that failed'
Press $window 'Copy report' 10
Start-Sleep 1
Check 'the report is on the clipboard' ((Get-Clipboard -Raw) -match 'Report from SourceBK')
Press $window 'Edit steps' 10
Check 'its steps can be changed' ($null -ne (WaitFor $window 'Commands that build' 10))
Start-Sleep 1
Picture 'fixing, edit steps'
Press $window 'Cancel' 10
Press $window 'Add Make and GCC (w64devkit)' 10
for ($i = 0; $i -lt 120 -and -not (Test-Path "$home2\programs\broken-box\app\.sourcebk.json"); $i++) { Start-Sleep 2 }
Check 'one press gets it and builds it' (Test-Path "$home2\programs\broken-box\app\.sourcebk.json")
Start-Sleep 2
Picture 'fixing, it builds'
Close-Window $window
Get-Content "$home2\programs\broken-box\log.txt" | Select-Object -Last 12 | ForEach-Object { "     $_" }
Check 'the program is there' (Test-Path "$home2\programs\broken-box\app\broken-box.exe")
Check 'nothing is left of the failed one' (-not (Test-Path "$home2\programs\broken-box\stopped.json"))
Said (& $sourcebk steps broken-box reset)
Said (& $sourcebk build broken-box again 2>&1)
Check 'with the steps from before, it fails again' ($LASTEXITCODE -ne 0)

# A step that builds but wants the internet
Said (Own 'broken-box' { param($build) $build.steps = @('curl.exe -sS -o {out}/page.txt https://example.com/') + $build.steps; $build.tools | Add-Member w64devkit any -Force })
Said (& $sourcebk build broken-box 2>&1)
Check 'without internet, that step fails' ($LASTEXITCODE -ne 0 -and (Get-Content "$home2\programs\broken-box\stopped.json" -Raw | ConvertFrom-Json).step -eq 0)
Said (Own 'broken-box' { param($build) $build.steps[0] = "online: $($build.steps[0])" })
Said (& $sourcebk build broken-box 2>&1)
$question = Get-Content "$home2\programs\broken-box\question.json" -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json
Check 'with it, a site that is not known for packages is asked about' ("$($question.sites)" -eq 'example.com')
Said (& $sourcebk sites broken-box allow example.com)
Said (& $sourcebk build broken-box 2>&1)
Check 'once that is allowed, it works' ($LASTEXITCODE -eq 0 -and (Get-Content "$home2\programs\broken-box\app\page.txt" -Raw) -match 'Example Domain')
& $sourcebk remove broken-box | Out-Null

# yarn and pnpm
foreach ($one in @{ Link = 'https://github.com/openstyles/stylus'; Id = 'stylus'; With = 'pnpm' }, @{ Link = 'https://github.com/chathub-dev/chathub'; Id = 'chathub-extension'; With = 'yarn' }) {
    Said (& $sourcebk add $one.Link | Select-Object -Last 1)
    Said (& $sourcebk build $one.Id 2>&1 | Select-Object -Last 2)
    $record = if (Test-Path "$home2\programs\$($one.Id)\app\.sourcebk.json") { Record $one.Id }
    Check "a project that uses $($one.With) builds" ($null -ne $record -and $null -ne $record.tools.($one.With))
    & $sourcebk remove $one.Id | Out-Null
}

# A file that another program opens: here a game for the Game Boy, which is what a plugin knows about
Said (& $sourcebk add https://github.com/AntonioND/ucity)
Said (& $sourcebk build ucity 2>&1)
$game = Record 'ucity'
Check 'the game is built, and only the game' ($game.start -eq 'ucity.gbc' -and @($game.files.PSObject.Properties).Count -eq 1)
Check 'it is a real one' (([IO.File]::ReadAllBytes("$home2\programs\ucity\app\ucity.gbc")[0x104..0x107] -join ' ') -eq '206 237 102 102')
Said (& $sourcebk open ucity 2>&1)
Check 'nothing opens it yet, and it says so' ($LASTEXITCODE -ne 0)
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'ucity' 30
Press $window 'Open ucity' 20
Check 'the window asks what opens it' ($null -ne (WaitFor $window 'What opens Game Boy Color games?' 20))
Start-Sleep 1
Picture 'fixing, a file that nothing opens'
Close-Window $window
Said (& $sourcebk open-with ucity "$env:SystemRoot\System32\notepad.exe")
$link = (New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('Programs'))\SourceBK\ucity.lnk")
Check 'its shortcut goes through SourceBK' ($link.TargetPath -match 'SourceBK\.exe$' -and $link.Arguments -eq '--open ucity')
$before = (Get-Process).Id
Start-Process $link.FullName
Start-Sleep 6
$playing = Get-CimInstance Win32_Process | Where-Object { $_.ProcessId -notin $before -and $_.CommandLine -match 'ucity\.gbc' }
Said ($playing | ForEach-Object CommandLine)
Check 'what was picked opens with the game' ($null -ne $playing)
$playing | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Set-Content "$home2\programs\ucity\app\ucity.sav" 'a city'
Said (& $sourcebk build ucity again 2>&1)
Check 'what it saved stays when it is built again' ((Get-Content "$home2\programs\ucity\app\ucity.sav" -ErrorAction SilentlyContinue) -eq 'a city')
& $sourcebk remove ucity | Out-Null
Check 'and its shortcut goes with it' (-not (Test-Path $link.FullName))

Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
Remove-Item -Recurse -Force $project
if ($problems) { "$problems problems"; exit 1 }
exit 0
