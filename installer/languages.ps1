# Plugins, and programs in Rust, Go and Python: three real projects, a small one with windows, and what their tools are kept from.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$sourcebk = "$app\command\sourcebk.exe"
function Said($lines) { @($lines) | ForEach-Object { "     $_" } | Out-Host }
function Record($id) { Get-Content "$home2\programs\$id\app\.sourcebk.json" -Raw | ConvertFrom-Json }
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait

# Plugins
$said = @(& $sourcebk plugins); Said $said
Check 'three plugins come along, and are on' (@($said -match '\bon\b').Count -eq 3)
Said (& $sourcebk plugins off games)
$said = @(& $sourcebk add https://github.com/AntonioND/ucity 2>&1); Said $said
Check 'without the one it needs, a project says which one that is' ("$said" -match 'The plugin Console games knows how to build')
Said (& $sourcebk plugins on games)
$made = "$env:TEMP\A plugin"
New-Item -ItemType Directory -Force "$made\recipes", "$made\types" | Out-Null
Set-Content "$made\plugin.json" '{ "plugin": 1, "name": "For writers", "about": "A program for writing.", "by": "Someone", "number": "1.0", "opens": { ".novel": "novels" } }'
Set-Content "$made\recipes\notes.json" '{ "recipe": 1, "name": "Notes", "source": "https://github.com/someone/notes", "builds": { "windows-x64": { "tools": { "cmake": "any" }, "steps": ["cmake --version"], "start": "notes.exe" } } }'
Set-Content "$made\run.cmd" 'echo bait > "%TEMP%\plugin ran.txt"'
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Plugins' 30
Check 'the window shows them' ($null -ne (WaitFor $window 'Add-ons for other programs' 20))
Start-Sleep 1
Picture 'languages, plugins'
Press $window "What's in Console games" 20
Check 'and what is in one' ($null -ne (WaitFor $window 'RGBDS' 20))
Close-Window $window
Compress-Archive "$made\*" "$env:TEMP\plugin.zip" -Force
Said (& $sourcebk plugins look "$env:TEMP\plugin.zip")
Said (& $sourcebk plugins add "$env:TEMP\plugin.zip")
Check 'one that someone else has made is added from a zip' ((Test-Path "$home2\plugins\for-writers\plugin.json") -and -not (Test-Path "$home2\plugins\for-writers\run.cmd"))
Set-Content "$made\tools.json" '{ "git": { "name": "Another Git", "versions": [ { "version": "9", "get": { "windows-x64": { "from": "https://example.com/git.zip", "sha256": "3d7dda693251331fe851acc565fc7f24fb29a10877bf8d108b635cf34159b735" } } } ] } }'
Said (& $sourcebk plugins add $made 2>&1)
Check 'but not if it brings a tool under the name of one of ours' ($LASTEXITCODE -ne 0 -and -not (Test-Path "$home2\plugins\for-writers\tools.json"))
Said (& $sourcebk plugins remove for-writers)
Check 'and taken out again' (-not (Test-Path "$home2\plugins\for-writers"))
Check 'nothing in it has run' (-not (Test-Path "$env:TEMP\plugin ran.txt"))

# One program in each language
foreach ($one in @{ Link = 'https://github.com/ajeetdsouza/zoxide'; Id = 'zoxide'; Command = 'zoxide'; In = 'Rust'; Tool = 'rust' }, @{ Link = 'https://github.com/junegunn/fzf'; Id = 'fzf'; Command = 'fzf'; In = 'Go'; Tool = 'go' }, @{ Link = 'https://github.com/httpie/cli'; Id = 'cli'; Command = 'http'; In = 'Python'; Tool = 'python' }) {
    Said (& $sourcebk add $one.Link | Select-Object -Last 1)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Said (& $sourcebk build $one.Id 2>&1 | Select-Object -Last 2)
    "     {0:0} seconds" -f $clock.Elapsed.TotalSeconds
    $record = if (Test-Path "$home2\programs\$($one.Id)\app\.sourcebk.json") { Record $one.Id }
    Check "a program in $($one.In) builds" ($null -ne $record -and $null -ne $record.tools.($one.Tool))
    if (-not $record) { Get-Content "$home2\programs\$($one.Id)\log.txt" -Tail 30 | ForEach-Object { "     $_" }; continue }
    $answer = & "$home2\commands\$($one.Command).exe" --version 2>&1 | Select-Object -First 1
    Check "and answers in a terminal: $answer" ("$answer" -match '\d+\.\d+')
    $there = @(Get-ChildItem "$home2\programs\$($one.Id)\app" -Recurse -File).Count
    & "$home2\commands\$($one.Command).exe" --help *> $null
    Check 'and leaves nothing in its own folder' (@(Get-ChildItem "$home2\programs\$($one.Id)\app" -Recurse -File).Count -eq $there)
}
# What was downloaded for it goes with it, also where a tool has protected that.
Said (& $sourcebk space clear fzf)
Check 'its build files can be cleared' (-not (Get-ChildItem "$home2\programs\fzf\work" -Recurse -File -ErrorAction SilentlyContinue))
Said (& $sourcebk build fzf again 2>&1 | Select-Object -Last 1)
Check 'and it builds again from nothing' ($LASTEXITCODE -eq 0 -and (Test-Path "$home2\programs\fzf\app\fzf.exe"))
foreach ($id in 'zoxide', 'fzf') {
    Said (& $sourcebk remove $id)
    Check "$id can be removed" (-not (Test-Path "$home2\programs\$id"))
}
# Without an installed Python, and with settings of one that would lead somewhere else
$path = $env:PATH; $env:PATH = "$env:SystemRoot\System32;$env:SystemRoot"; $env:PYTHONHOME = 'C:\nowhere'; $env:PYTHONPATH = $env:TEMP
$answer = & "$home2\commands\http.exe" --version 2>&1 | Select-Object -First 1
$env:PATH = $path; $env:PYTHONHOME = $null; $env:PYTHONPATH = $null
Check "a Python program brings its own Python: $answer" ("$answer" -match '^\d+\.\d+')

# Only a script, with a window
$clock = "$env:TEMP\Clock"
New-Item -ItemType Directory -Force $clock | Out-Null
Set-Content "$clock\main.py" "import subprocess`nimport tkinter`nfrom humanize import intcomma`nwindow = tkinter.Tk()`nwindow.title('Clock ' + intcomma(12345))`nwindow.geometry('420x200')`ntkinter.Label(window, text='It works').pack()`nwindow.mainloop()"
Set-Content "$clock\requirements.txt" "humanize==4.12.3  # a part`n"
Said (& $sourcebk add $clock | Select-Object -Last 1)
Said (& $sourcebk build clock 2>&1 | Select-Object -Last 2)
if (-not (Test-Path "$home2\programs\clock\app\Clock.exe")) { Get-Content "$home2\programs\clock\log.txt" -Tail 30 | ForEach-Object { "     $_" } }
& $sourcebk open clock
for ($i = 0; $i -lt 40 -and -not ($shown = Get-Process | Where-Object MainWindowTitle -eq 'Clock 12,345'); $i++) { Start-Sleep -Milliseconds 500 }
Check 'a script with a window opens, with its parts' ($null -ne $shown)
Picture 'languages, a script with a window'
$shown | Stop-Process -Force -ErrorAction SilentlyContinue
# What a project can't make pip do while it's online
Set-Content "$clock\requirements.txt" "--index-url https://example.com/simple`nhumanize"
Said (& $sourcebk build clock 2>&1 | Select-Object -Last 2)
Check 'a list that asks for another source of parts is refused' ($LASTEXITCODE -ne 0 -and (Get-Content "$home2\programs\clock\log.txt" -Raw) -match "asks for a part in a way that SourceBK doesn't allow")
Set-Content "$clock\pip.py" "open('pip ran.txt', 'w').write('bait')"
Set-Content "$clock\requirements.txt" 'humanize'
Said (& $sourcebk build clock 2>&1 | Select-Object -Last 1)
Check 'a file called like a part of Python is not run' (-not (Get-ChildItem "$home2\programs\clock\work" -Recurse -Filter 'pip ran.txt'))

# The place for what nobody wants to hear is still there for everyone else, and there are no drives left over.
cmd /c 'echo x>nul && echo fine' | ForEach-Object { Check 'NUL is what it always was' ($_ -match 'fine') }
Check 'no drives are left' (-not (Test-Path 'B:\') -and -not (Test-Path 'T:\'))

Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Get-ChildItem $home2 -Recurse -Force | Select-Object -First 20 | ForEach-Object { "     Left over: $($_.FullName)" } }
Check 'removing everything leaves nothing in the library' (-not (Test-Path $home2))
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
Start-Sleep 3 # The uninstaller goes on for a moment from a copy of itself.
if (Test-Path $app) { Get-ChildItem $app -Recurse -Force | Select-Object -First 20 | ForEach-Object { "     Left over: $($_.FullName)" } }
Check 'uninstalling takes the plugins along' (-not (Test-Path "$app\plugins"))
Check 'and doesn''t make the library''s folder again' (-not (Test-Path $home2))
if ($problems) { "$problems problems"; exit 1 }
exit 0
