# Collects the licenses of everything that ships with SourceBK, from the packages themselves.
param($to)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $to | Out-Null
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget/packages' }
$lock = Get-Content src/SourceBK.App/packages.lock.json -Raw | ConvertFrom-Json -AsHashtable
$names = $lock.dependencies.Values | ForEach-Object { $_.GetEnumerator() } | Where-Object { $_.Value.type -ne 'Project' } | ForEach-Object { "$($_.Key)/$($_.Value.resolved)" } | Sort-Object -Unique
$list = foreach ($name in $names) {
    $folder = Join-Path $packages $name.ToLowerInvariant()
    if (-not (Test-Path $folder)) { continue }
    $spec = [xml](Get-Content (Get-ChildItem $folder -Filter *.nuspec)[0])
    $meta = $spec.package.metadata
    foreach ($file in Get-ChildItem $folder -Recurse -File | Where-Object Name -Match '^(license|third.?party|notice|copying)') { Copy-Item $file "$to/$($meta.id)-$($file.Name)" }
    "$($meta.id) $($meta.version)`n    License: $($meta.license.InnerText)`n    $($meta.copyright)`n    $($meta.projectUrl)"
}
Copy-Item tools/bundled/ninja/COPYING "$to/Ninja-COPYING.txt"
$dotnet = Split-Path (Get-Command dotnet).Source
foreach ($file in 'LICENSE.txt', 'ThirdPartyNotices.txt') { if (Test-Path "$dotnet/$file") { Copy-Item "$dotnet/$file" "$to/dotnet-$file" } }
@("SourceBK contains these parts, made by others.", "", ($list -join "`n`n"), "", "Ninja 1.13.2, changed to run inside Windows' sandbox`n    License: Apache-2.0`n    https://github.com/ninja-build/ninja", "", ".NET runtime`n    License: MIT`n    https://github.com/dotnet/runtime", "", "The MIT license, which most of these use:", "", (Get-Content installer/mit.txt -Raw)) | Set-Content "$to/licenses.txt"
