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

# ---- Changes on the other sites, only looked at ----
foreach ($one in @{ Name = 'Ink'; Source = 'https://gitlab.com/inkscape/inkscape'; Link = 'https://gitlab.com/inkscape/inkscape/-/merge_requests/1036' }, @{ Name = 'Foot'; Source = 'https://codeberg.org/dnkl/foot'; Link = 'https://codeberg.org/dnkl/foot/pulls/2442' }) {
    Set-Content "$env:TEMP\$($one.Name).json" "{ `"recipe`": 1, `"name`": `"$($one.Name)`", `"source`": `"$($one.Source)`", `"builds`": { `"windows-x64`": { `"steps`": [`"cmake --version`"], `"start`": `"x.exe`" } } }"
    Said (& $sourcebk add "$env:TEMP\$($one.Name).json" 2>&1)
    $said = @(& $sourcebk fix $one.Name $one.Link 2>&1); Said $said
    Check "$($one.Link) can be read" ("$said" -match 'To put exactly this on top')
    Said (& $sourcebk watch "$($one.Source)" 2>&1)
}
Said (& $sourcebk watch https://gitlab.com/inkscape/extensions 2>&1)
Start-Process "$app\unins000.exe" '/VERYSILENT' -Wait
if ($problems) { exit 1 }
exit 0
