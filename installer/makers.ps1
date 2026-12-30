# Takes the finished programs that real makers publish, and sees whether each one opens. Only run by hand: GitHub answers 60
# questions an hour, and this asks most of them.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
foreach ($link in 'tildearrow/furnace', 'JannisX11/blockbench', 'godotengine/godot', 'LibreSprite/LibreSprite', 'ShareX/ShareX', 'audacity/audacity', 'notepad-plus-plus/notepad-plus-plus', 'jgraph/drawio-desktop', 'PintaProject/Pinta') {
    "== $link"
    $said = & $sourcebk add "https://github.com/$link" download
    $id = if ($LASTEXITCODE -eq 0) { ($said[-1] -split ' ')[-1] }
    & $sourcebk makers "https://github.com/$link" | Select-Object -First 3 | ForEach-Object { "     $_" }
    if (-not $id) { $said | Select-Object -Last 2 | ForEach-Object { "     $_" }; Check "$link only has an installer" ($link -match 'Pinta' -and ($said -match 'only publish an installer')); continue }
    & $sourcebk build $id | Select-Object -Last 1 | ForEach-Object { "     $_" }
    if ($LASTEXITCODE) { Check "$link is there" $false; Get-Content "$home2\programs\$id\log.txt" | Select-Object -Last 15 | ForEach-Object { "     $_" }; continue }
    $record = Get-Content "$home2\programs\$id\app\.sourcebk.json" -Raw | ConvertFrom-Json
    "     $($record.file), starts $($record.start), $($record.seconds) seconds, published fingerprint: $($record.proven), trial: $($record.trial)"
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    & $sourcebk open $id
    "     Looking over $([int](($record.files.PSObject.Properties.Name | ForEach-Object { (Get-Item "$home2\programs\$id\app\$_" -ErrorAction SilentlyContinue).Length } | Measure-Object -Sum).Sum / 1MB)) MB and opening it took $($clock.ElapsedMilliseconds) ms"
    for ($i = 0; $i -lt 40 -and -not ($run = Get-Process | Where-Object { $_.Path -like "$home2\programs\$id\*" -and $_.MainWindowHandle -ne 0 }); $i++) { Start-Sleep 1 }
    if (-not $run) { $run = Get-Process | Where-Object { $_.MainWindowTitle -and $_.StartTime -gt (Get-Date).AddSeconds(-60) -and $_.Name -notmatch 'SourceBK|pwsh|explorer' } } # One that unpacks itself runs from somewhere else.
    Start-Sleep 2
    Picture "makers, $id"
    Check "$link opens" ($null -ne $run)
    $run | ForEach-Object { "     $($_.Name): $($_.MainWindowTitle)" }
    Get-Process | Where-Object { $_.Path -like "$home2\programs\$id\*" -or $_.Id -in $run.Id } | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep 2
    & $sourcebk remove $id | Out-Null
}
if ($problems) { "$problems problems"; exit 1 }
exit 0
