# What someone is making and the programs it needs, web apps in the browser, and the user's own groups.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$sourcebk = "$app\command\sourcebk.exe"
function Said($lines) { @($lines) | ForEach-Object { "     $_" } | Out-Host }
function Choices($id) { Get-Content "$home2\programs\$id\choices.json" -Raw | ConvertFrom-Json }
function Helpers { @(Get-CimInstance Win32_Process -Filter "Name = 'SourceBK.exe'" | Where-Object CommandLine -match '--serve') }
# As a browser asks, but without one. "localhost" with something in front only means this PC in browsers.
function Ask($path, $name = "${id}.localhost:$port", $at = '127.0.0.1') {
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        if (-not $client.ConnectAsync($at, $port).Wait(3000)) { return 'nobody' }
        $stream = $client.GetStream()
        $question = [System.Text.Encoding]::ASCII.GetBytes("GET $path HTTP/1.1`r`nHost: $name`r`nAccept: text/html`r`nConnection: close`r`n`r`n")
        $stream.Write($question, 0, $question.Length)
        return [System.IO.StreamReader]::new($stream).ReadToEnd()
    } catch { return 'nobody' } finally { $client.Dispose() }
}
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait

# ---- A web app that has to be built, and one that only has to be opened ----
$studio = "$env:TEMP\Studio"
New-Item -ItemType Directory -Force "$studio\src", "$studio\public" | Out-Null
Set-Content "$studio\package.json" '{ "name": "studio", "version": "1.0.0", "private": true, "scripts": { "build": "node build.mjs" } }'
Set-Content "$studio\package-lock.json" '{ "name": "studio", "version": "1.0.0", "lockfileVersion": 3, "requires": true, "packages": { "": { "name": "studio", "version": "1.0.0" } } }'
Set-Content "$studio\index.html" '<!doctype html><title>Not built</title><script type="module" src="/src/main.js"></script>'
Set-Content "$studio\src\main.js" 'document.title = "raw";'
Set-Content "$studio\build.mjs" @'
import fs from 'node:fs';
fs.mkdirSync('dist/assets', { recursive: true });
fs.writeFileSync('dist/index.html', '<!doctype html><title>Studio</title><link rel="icon" href="/icon.png"><h1 id="said">...</h1><script src="/assets/app.js"></script>');
fs.writeFileSync('dist/assets/app.js', `const n = Number(localStorage.getItem('opened') ?? 0) + 1; localStorage.setItem('opened', n);
document.getElementById('said').textContent = 'Opened ' + n + ' times';
fetch('https://example.com/', { mode: 'no-cors' }).then(() => document.title += ', online', () => document.title += ', offline');`);
fs.copyFileSync('icon.png', 'dist/icon.png');
'@
Add-Type -AssemblyName System.Drawing
$icon = [System.Drawing.Bitmap]::new(256, 256); [System.Drawing.Graphics]::FromImage($icon).Clear([System.Drawing.Color]::SeaGreen); $icon.Save("$studio\icon.png")
Said (& $sourcebk add $studio | Select-Object -Last 1)
Said (& $sourcebk build studio 2>&1 | Select-Object -Last 2)
if (-not (Test-Path "$home2\programs\studio\app\index.html")) { Get-Content "$home2\programs\studio\log.txt" -Tail 30 | ForEach-Object { "     $_" } }
Check 'a web app is built, and only its finished pages are kept' ((Get-Content "$home2\programs\studio\app\index.html" -Raw) -match 'Studio' -and -not (Test-Path "$home2\programs\studio\app\package.json"))
$shortcut = "$menu\SourceBK\Studio.lnk"
$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
Check 'it has a place in the Start menu, with its own icon' ((Test-Path $shortcut) -and $link.TargetPath -eq "$app\SourceBK.exe" -and $link.Arguments -eq '--open studio' -and $link.IconLocation -match 'page\.ico')
Start-Process $shortcut
for ($i = 0; $i -lt 60 -and -not ($browser = Get-Process chrome, msedge, firefox -ErrorAction SilentlyContinue | Where-Object MainWindowTitle -match 'Studio'); $i++) { Start-Sleep 1 }
Start-Sleep 8
Picture 'projects, a web app in the browser'
if (-not $browser) {
    Get-Process | Where-Object { $_.MainWindowTitle -or $_.ProcessName -match 'edge|chrome|firefox|explore|OpenWith' } | ForEach-Object { "     $($_.ProcessName): $($_.MainWindowTitle)" }
    "     http opens with $((Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice' -ErrorAction SilentlyContinue).ProgId), or $((Get-ItemProperty 'Registry::HKEY_CLASSES_ROOT\http\shell\open\command' -ErrorAction SilentlyContinue).'(default)')"
    Get-Content "$home2\sourcebk.log" -Tail 12 -ErrorAction SilentlyContinue | ForEach-Object { "     $_" }
}
Check "the Start menu opens it in the browser: $($browser.MainWindowTitle)" ($null -ne $browser)
$id = 'studio'; $port = (Choices studio).port
$said = @(& $sourcebk web studio); Said $said
Check 'SourceBK says where it is' ("$said" -match "http://studio\.localhost:$port/")
Check 'one helper hands it out' ((Helpers).Count -eq 1)
"     The helper takes {0:0} MB" -f ((Get-Process -Id (Helpers)[0].ProcessId).PrivateMemorySize64 / 1MB)
Check 'its pages come from there' ((Ask '/') -match '(?s)^HTTP/1.1 200.*Studio')
Check 'but not under another name' ((Ask '/' "evil.example:$port") -match '^HTTP/1.1 421')
Check 'nobody gets to other files with it' ((Ask '/../choices.json') -match '^HTTP/1.1 404' -and (Ask '/..%5c..%5cchoices.json') -match '^HTTP/1.1 404' -and (Ask '/.sourcebk.json') -match '^HTTP/1.1 404' -and (Ask '/C:/Windows/win.ini') -match '^HTTP/1.1 404' -and (Ask '/index.html::$DATA') -match '^HTTP/1.1 404')
$address = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -ne '127.0.0.1' } | Select-Object -First 1).IPAddress
Check "other computers can't reach it ($address)" ((Ask '/' "studio.localhost:$port" $address) -eq 'nobody')
Check 'Windows'' firewall had nothing to ask' (-not (Get-Process | Where-Object MainWindowTitle -match 'Firewall'))

# In Chrome, with what it saves, and with and without the internet
$chrome = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe').'(default)'
function Page {
    for ($i = 0; $i -lt 40 -and (Get-Process chrome -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 } # The last one can still be closing, and would take over.
    & $chrome --headless=new --no-first-run "--user-data-dir=$env:TEMP\chrome for pages" --virtual-time-budget=8000 --dump-dom "http://studio.localhost:$port/" 2>$null | Out-String
}
Check 'Chrome shows it' ((Page) -match 'Opened 1 times')
$said = Page
Check 'and what it saves is there the next time' ($said -match 'Opened 2 times')
Check "it gets to the internet: $([regex]::Match($said, '<title>.*?</title>').Value)" ($said -match '<title>Studio, online')
Said (& $sourcebk web studio alone)
$said = Page
Check "until it's kept off it: $([regex]::Match($said, '<title>.*?</title>').Value)" ($said -match '<title>Studio, offline' -and $said -match 'Opened 3 times')

# Another version goes in while it's open, and nothing has to be closed for that.
(Get-Content "$studio\build.mjs" -Raw).Replace("'Opened '", "'Now opened '") | Set-Content "$studio\build.mjs"
Said (& $sourcebk build studio 2>&1 | Select-Object -Last 1)
Check 'a new version goes in while the old one is open' ((Page) -match 'Now opened 4 times' -and (Helpers).Count -eq 1)
Said (& $sourcebk web studio close)
Start-Sleep 1
Check 'it can be closed' ((Helpers).Count -eq 0 -and (Ask '/') -eq 'nobody')
$other = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $port); $other.Start()
$said = @(& $sourcebk open studio 2>&1); Said $said
Check 'if something else is in its place, SourceBK says so' ($LASTEXITCODE -ne 0 -and "$said" -match 'Another program on this PC')
$other.Stop()
Get-Process chrome, msedge -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

Said (& $sourcebk add https://github.com/gabrielecirulli/2048 | Select-Object -Last 1)
Said (& $sourcebk build 2048 2>&1 | Select-Object -Last 1)
& $sourcebk open 2048
$id = '2048'; $port = (Choices 2048).port
Check 'pages that nobody has to build open, too' ((Ask '/') -match '(?s)^HTTP/1.1 200.*2048')
Check 'each web app has a place of its own' ($port -and $port -ne (Choices studio).port)

# ---- Links between a project's own folders ----
Said (& $sourcebk add https://github.com/Wilfred/difftastic | Select-Object -Last 1)
Said (& $sourcebk build difftastic 2>&1 | Select-Object -Last 1)
$answer = if (Test-Path "$home2\commands\difft.exe") { & "$home2\commands\difft.exe" --version 2>&1 | Select-Object -First 1 }
Check "a project with links between its own folders is built: $answer" ("$answer" -match '\d+\.\d+')
Check 'because copies took their place' ((Get-Content "$home2\programs\difftastic\log.txt" -Raw) -match 'Put copies in place of \d+ links')

# ---- Something the user is making ----
$game = "$env:USERPROFILE\Documents\My game"
New-Item -ItemType Directory -Force $game | Out-Null
Set-Content "$game\project.godot" "config_version=5`n`n[application]`nconfig/features=PackedStringArray(`"4.8`", `"Forward Plus`")"
Set-Content "$game\sourcebk.json" '{ "sourcebk": 1, "programs": { "zoxide": { "version": "0.9.8", "from": "https://github.com/ajeetdsouza/zoxide" } } }'
$said = @(& $sourcebk projects add $game); Said $said
Check 'a project says what it needs and what its files were made with' ("$said" -match 'zoxide\s+0\.9\.8\s+Not in your library' -and "$said" -match 'Made with Godot 4\.8')
$said = @(& $sourcebk projects 'My game' get 2>&1); Said $said
Check 'it says where that would come from, and adds nothing' ("$said" -match 'github\.com/ajeetdsouza/zoxide' -and -not (Test-Path "$home2\programs\zoxide"))
Said (& $sourcebk projects 'My game' get add 2>&1)
Said (& $sourcebk build zoxide 2>&1 | Select-Object -Last 1)
$answer = & "$home2\commands\zoxide.exe" --version 2>&1 | Select-Object -First 1
Check "the exact version is built: $answer" ("$answer" -match '0\.9\.8')
$said = @(& $sourcebk projects 'My game'); Said $said
Check 'and the project has what it needs' ("$said" -match 'Installed: 0\.9\.8')
Check 'so it stays' ((Choices zoxide).heldBy -contains 'My game')
Said (& $sourcebk update zoxide 2>&1)
Check 'also when there is a newer one' ("$(& "$home2\commands\zoxide.exe" --version 2>&1)" -match '0\.9\.8')
Said (& $sourcebk projects 'My game' use difftastic newer)
Check 'another program goes on the list, or any newer one of it' ((Get-Content "$game\sourcebk.json" -Raw | ConvertFrom-Json).programs.difftastic.version -match '^\d.*\+$')

$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Projects' 30
Press $window 'My game' 20
Check 'the window shows the project' ($null -ne (WaitFor $window 'Made with Godot 4.8, says project.godot.' 20))
Start-Sleep 1
Picture 'projects, one'
Press $window 'Updates' 10
Check 'and why a program isn''t updated' ($null -ne (Says $window 'My game needs version 0\.9\.8' 20))
Start-Sleep 1
Picture 'projects, updates'

# ---- The user's own groups ----
Press $window 'Library' 10
Press $window 'New collection' 20
Fill $window 'Name' 'For the game'
Switch-On $window 'Put difftastic into it'
Press $window 'Save' 10
Check 'a group of one''s own' ($null -ne (WaitFor $window 'For the game is saved.' 10))
Start-Sleep 1
Picture 'projects, a collection'
Check 'the command knows it' ((@(& $sourcebk collections 'For the game') -join '|') -eq 'Difftastic')
Close-Window $window

Said (& $sourcebk projects 'My game' remove)
Check 'a project that''s taken out keeps its list, and its programs get updates again' ((Test-Path "$game\sourcebk.json") -and -not (Choices zoxide).version)

# ---- Away again, with a web app still open ----
Check 'a web app is open' ((Helpers).Count -eq 1)
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Check 'SourceBK can be installed over itself meanwhile' ($LASTEXITCODE -in 0, $null -and (Helpers).Count -eq 0 -and (Test-Path "$app\SourceBK.exe"))
& $sourcebk open 2048
Check 'and opens it again' ((Ask '/') -match '^HTTP/1.1 200')
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
Start-Sleep 3
Check 'uninstalling closes it, and takes its place in the Start menu along' ((Helpers).Count -eq 0 -and -not (Test-Path "$app\SourceBK.exe") -and -not (Test-Path $shortcut) -and (Test-Path "$home2\programs\studio\app\index.html"))
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER' -Wait
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Get-ChildItem $home2 -Recurse -Force | Select-Object -First 20 | ForEach-Object { "     Left over: $($_.FullName)" } }
Check 'removing everything leaves nothing in the library' (-not (Test-Path $home2))
Check 'and the project is as it was' ((Test-Path "$game\project.godot") -and (Test-Path "$game\sourcebk.json"))
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
if ($problems) { "$problems problems"; exit 1 }
exit 0
