# Only on this branch: does the scenario from the end of try.ps1 again and again, and looks inside when it hangs.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$sourcebk = "$app\command\sourcebk.exe"
$mine = "$env:USERPROFILE\Documents\My projects\Hello there"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(HelloThere C)`nadd_executable(HelloThere WIN32 main.c)"
Set-Content "$mine\main.c" "#include <windows.h>`nint WINAPI WinMain(HINSTANCE a, HINSTANCE b, LPSTR c, int d) { return 0; }"
$place = 'C:\Own place'
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
$cdb = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\Debuggers\x64\cdb.exe" -ErrorAction SilentlyContinue
"cdb: $cdb"
foreach ($round in 1..8) {
    "--- round $round $(Get-Date -Format HH:mm:ss)"
    New-Item -ItemType Directory -Force $place | Out-Null
    $window = Start-Process "$app\SourceBK.exe" -PassThru
    Fill $window 'Where should programs and build files go?' $place
    Start-Sleep 1
    Press $window 'Start with an empty library'
    [void](WaitFor $window 'Your library is empty' 10)
    Close-Window $window
    & $sourcebk add $mine | Out-Null
    & $sourcebk build hello-there | Select-Object -Last 1
    Rename-Item $place 'Gone'
    $window = Start-Process "$app\SourceBK.exe" -PassThru
    [void](WaitFor $window 'Your library isn''t there' 30)
    Rename-Item 'C:\Gone' 'Own place'
    Press $window 'Try again'
    [void](WaitFor $window 'Hello there' 10)
    "closing $(Get-Date -Format HH:mm:ss)"
    Close-Window $window
    "window ended: $($window.HasExited) $(Get-Date -Format HH:mm:ss)"
    $bye = Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -PassThru
    if ($bye.WaitForExit(60000)) { "goodbye: $($bye.ExitCode) $(Get-Date -Format HH:mm:ss)"; Get-ChildItem $place, $home2 -Recurse -Force -ErrorAction SilentlyContinue | Select-Object -First 10 | ForEach-Object FullName; continue }
    "HANGS"
    Get-CimInstance Win32_Process | Where-Object { $_.Name -match 'SourceBK|schtasks|conhost|cmake|msbuild|mspdb' } | ForEach-Object { "$($_.ProcessId) of $($_.ParentProcessId): $($_.CommandLine)" }
    (Get-Process -Id $bye.Id).Threads | ForEach-Object { "thread $($_.Id) $($_.ThreadState) $($_.WaitReason) cpu $($_.TotalProcessorTime)" }
    Get-ChildItem $place, $home2 -Recurse -Force -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object FullName
    foreach ($log in "$place\sourcebk.log", "$home2\sourcebk.log") { if (Test-Path $log) { $log; Get-Content $log } }
    if ($cdb) { & $cdb.FullName -pv -p $bye.Id -y "$pwd\publish\app" -c '.reload /f SourceBK.exe; ~*k 40; qd' | Select-Object -Last 120 }
    exit 1
}
