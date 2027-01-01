# Builds projects from nothing but their links, the way someone would who pastes one: no recipe, not even where there is one.
# Then opens each program and takes a picture. One that doesn't build doesn't stop the others.
param([string[]] $Links)
$env:SOURCEBK_NO_RECIPES = '1'
Invoke-WebRequest https://github.com/pal1000/mesa-dist-win/releases/download/26.3.3/mesa3d-26.3.3-release-msvc.7z -OutFile mesa.7z
7z x mesa.7z -omesa -y x64/opengl32.dll x64/libgallium_wgl.dll | Out-Null
# A message box is a window too, but not the one that a program should open with.
Add-Type -Namespace Win -Name Api -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int room);'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
New-Item -ItemType Directory -Force shown | Out-Null
$results = foreach ($link in $Links) {
    $name = ($link.TrimEnd('/') -split '/')[-1].ToLowerInvariant()
    Write-Host "::group::$link"
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $said = cli/sourcebk.exe add $link 2>&1 | ForEach-Object { "$_"; Write-Host $_ }
    $id = if ("$said" -match 'sourcebk build ([a-z0-9-]+)') { $Matches[1] }
    $state = 'not recognized'; $window = ''; $start = ''; $trial = ''; $size = 0; $work = 0; $seconds = 0
    if ($id) {
        cli/sourcebk.exe steps $link 2>$null | Out-File "shown/$name.json"
        $said = cli/sourcebk.exe build $id 2>&1 | ForEach-Object { "$_"; Write-Host $_ }
        $built = $LASTEXITCODE -eq 0
        $minutes = $clock.Elapsed.TotalMinutes
        $app = "$env:SOURCEBK_HOME/programs/$id"
        Copy-Item "$app/log.txt" "shown/$name.txt" -ErrorAction SilentlyContinue
        $state = 'not built'
        if ($built) {
            $record = Get-Content "$app/app/.sourcebk.json" | ConvertFrom-Json
            $start = $record.start
            $trial = $record.trial
            $seconds = $record.seconds # Without the downloads of its tools, once those are there.
            $work = [math]::Round((Get-ChildItem "$app/work", "$app/given" -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1MB)
            Get-Content "$app/log.txt" | Select-String 'Started |Exception|error while loading' | Select-Object -First 6 | ForEach-Object { Write-Host "$_" }
            $size = [math]::Round((Get-ChildItem "$app/app" -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
            $state = "built, but didn't start"
            if ($record.kind -eq 'files') { $state = 'built, only files' }
            # What isn't started: a browser, another program or Windows uses it.
            $kind = if ($record.kind) { $record.kind } else { (Get-Content "$app/recipe.json" | ConvertFrom-Json).kind }
            if ($kind -in 'browser extension', 'add-on', 'font') { $said = @(cli/sourcebk.exe kind $id); $said | ForEach-Object { Write-Host $_ }; $state = "built, $kind$(if ($record.for) { " for $($record.for)" }): $(@($said | Where-Object { $_ -match '^  ' } | ForEach-Object { $_.Trim() }) -join '; ')" }
            if ($kind -eq 'web app') {
                # As the user's browser would show it, only without a window.
                cli/sourcebk.exe open $id
                $address = if ("$(cli/sourcebk.exe web $id)" -match 'http://\S+') { $Matches[0] }
                Write-Host "It's at $address"
                $chrome = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe').'(default)'
                $common = '--headless=new', '--no-first-run', '--window-size=1280,800', '--virtual-time-budget=15000', "--user-data-dir=$pwd\chrome $([guid]::NewGuid())"
                & $chrome @common "--screenshot=$pwd\shown\$name-page.png" --enable-logging=stderr $address 2>&1 | Select-String 'CONSOLE|ERR_' | Select-Object -First 12 | ForEach-Object { Write-Host "$_" }
                $common[-1] += ' again' # The first one can still be closing.
                $page = (& $chrome @common --dump-dom $address 2>$null | Out-String)
                $window = if ($page -match '<title[^>]*>\s*([^<]*?)\s*</title>') { $Matches[1] }
                $text = (($page -replace '(?s)<(script|style|svg)\b.*?</\1>', ' ' -replace '<[^>]+>', ' ') -replace '\s+', ' ').Trim()
                $state = if ($address -and $text.Length + [regex]::Matches($page, '<(canvas|img|button|input)\b').Count * 20 -gt 60) { "built, and its page shows: $($text.Substring(0, [math]::Min(80, $text.Length)))" } else { 'built, but its page is empty' }
                Get-Process chrome, msedge -ErrorAction SilentlyContinue | Stop-Process -Force
            }
            if ($record.kind -eq 'command line') {
                $first = & "$env:SOURCEBK_HOME/commands/$([IO.Path]::GetFileNameWithoutExtension($start)).exe" --version 2>&1 | Select-Object -First 1
                $state = "built, and answers in a terminal: $first"
            }
            if ($start -and $start -notlike '*.exe') { $state = "built, a file for another program to open: $start" }
            foreach ($driver in $(if ($kind -ne 'app' -or $start -notlike '*.exe') { } else { 'the one here', 'Mesa' })) {
                if ($driver -eq 'Mesa') {
                    # Without a graphics card some programs can't start. Mesa draws with the processor instead.
                    Copy-Item mesa/x64/*.dll (Split-Path "$app/app/$start")
                    $env:GALLIUM_DRIVER = 'llvmpipe'
                }
                $before = (Get-Process).Id
                # As on the PC of someone who builds nothing: GitHub's machine has folders full of libraries in its PATH.
                $path = $env:PATH
                $env:PATH = "$env:SystemRoot\System32;$env:SystemRoot;$env:SystemRoot\System32\Wbem"
                cli/sourcebk.exe open $id
                $env:PATH = $path
                foreach ($i in 1..40) {
                    Start-Sleep 1
                    if (Get-Process | Where-Object { $_.Id -notin $before -and $_.Path -like "*$id*app*" -and $_.MainWindowTitle }) { break }
                }
                Start-Sleep 20
                $mine = @(Get-Process | Where-Object { $_.Id -notin $before -and $_.Path -like "*$id*app*" })
                $window = ($mine.MainWindowTitle | Where-Object { $_ }) -join '; '
                $kinds = $mine | Where-Object MainWindowTitle | ForEach-Object { $class = [System.Text.StringBuilder]::new(200); [void][Win.Api]::GetClassName($_.MainWindowHandle, $class, 200); "$class" }
                $state = if ($kinds -contains '#32770') { 'built, but opens with a message' } elseif ($window) { 'built and started' } elseif ($mine.Count) { 'built, runs without a window' } else { "built, but didn't start" }
                Write-Host "With the graphics driver '$driver': $state $window"
                if ($state -eq 'built and started') { break }
                if ($driver -ne 'Mesa') { $mine | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2 }
            }
            $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
            $picture = [System.Drawing.Bitmap]::new($screen.Width, $screen.Height)
            [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($screen.Location, [System.Drawing.Point]::Empty, $screen.Size)
            $picture.Save("$pwd/shown/$name.png")
            if (!$record.kind -and !$mine.Count -and (Get-Item "$app/app/$start").Length -lt 25MB) { Copy-Item "$app/app/$start" "shown/$name.exe" }
            if (!$record.kind -and !$mine.Count) { Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error', '.NET Runtime', 'SideBySide' } -MaxEvents 3 -ErrorAction SilentlyContinue | ForEach-Object { $_.Message } | Out-File "shown/$name.txt" -Append }
            Get-Process | Where-Object { $_.Id -notin $before -and ($_.Path -like "*$id*app*" -or $_.ProcessName -eq 'WerFault') } | Stop-Process -Force -ErrorAction SilentlyContinue
        }
        else { Get-Content "shown/$name.txt" -Tail 40 | ForEach-Object { Write-Host $_ } }
    }
    else { $minutes = $clock.Elapsed.TotalMinutes }
    Write-Host '::endgroup::'
    $line = [pscustomobject]@{ Link = $link; State = $state; Minutes = [math]::Round($minutes, 1); MB = $size; Work = $work; Seconds = $seconds; Trial = $trial; Start = $start; Window = $window; Said = ("$($said | Select-Object -Last 1)" -replace '\s+', ' ') }
    Write-Host ($line | ConvertTo-Json -Compress)
    $line
}
foreach ($one in $results) { $one | ConvertTo-Json | Out-File "shown/result-$(($one.Link.TrimEnd('/') -split '/')[-1]).json" }
Get-ChildItem "$env:SOURCEBK_HOME/tools" -Directory | ForEach-Object { "{0}: {1:0} MB" -f $_.Name, ((Get-ChildItem $_ -Recurse -File | Measure-Object Length -Sum).Sum / 1MB) } | Write-Host
$results | Format-Table State, Minutes, MB, Trial, Start, Window, Link -AutoSize | Out-String -Width 220 | Write-Host
