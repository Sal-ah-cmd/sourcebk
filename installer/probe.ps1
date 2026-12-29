$ErrorActionPreference = 'Continue'
$sourcebk = "$pwd\cli\sourcebk.exe"
Set-Content "$env:TEMP\stick.txt" "create vdisk file=""$env:TEMP\stick.vhd"" maximum=100 type=fixed", "select vdisk file=""$env:TEMP\stick.vhd""", 'attach vdisk', 'create partition primary', 'format fs=fat32 quick label=BAIT', 'assign letter=U'
diskpart /s "$env:TEMP\stick.txt" | Select-Object -Last 2
Set-Content "$env:TEMP\stick2.txt" "create vdisk file=""$env:TEMP\stick2.vhd"" maximum=100 type=fixed", "select vdisk file=""$env:TEMP\stick2.vhd""", 'attach vdisk', 'create partition primary', 'format fs=exfat quick label=BAIT2', 'assign letter=V'
diskpart /s "$env:TEMP\stick2.txt" | Select-Object -Last 2
Set-Content 'U:\photo.txt' 'the user''s own'
Set-Content 'V:\photo.txt' 'the user''s own'
New-Item -ItemType Directory -Force "$env:USERPROFILE\Shared" | Out-Null
Set-Content "$env:USERPROFILE\Shared\photo.txt" 'the user''s own'
New-SmbShare -Name bait -Path "$env:USERPROFILE\Shared" -FullAccess Everyone | Out-Null
net use N: \\localhost\bait
Get-Content N:\photo.txt
Install-Module NtObjectManager -Force -Scope CurrentUser
Import-Module NtObjectManager
foreach ($drive in 'C:', 'D:', 'U:', 'V:') {
    try { $file = Get-NtFile "\??\$drive" -Access ReadControl; "DEVICE $drive $($file.Win32PathName) $($file.FullPath) $($file.SecurityDescriptor.ToSddl())"; $file.Close() } catch { "DEVICE $drive $_" }
    try { $file = Get-NtFile "\??\$drive\" -Access ReadAttributes -Options DirectoryFile; "ROOT $drive $($file.DeviceType) characteristics $($file.Characteristics)"; $file.Close() } catch { "ROOT $drive $_" }
}
$near = "$env:TEMP\Neighbour"
New-Item -ItemType Directory -Force $near | Out-Null
Set-Content "$near\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Neighbour C)`nadd_executable(Neighbour main.c)"
Set-Content "$near\main.c" 'int main(void) { return 0; }'
& $sourcebk add $near
foreach ($mode in '', 'lpac', 'lpac caps') {
    $env:SOURCEBK_PROBE = $mode
    foreach ($command in 'cmd /d /c echo hello', 'cmd /d /c type U:\photo.txt', 'cmd /d /c echo x>U:\w.txt', 'cmd /d /c type V:\photo.txt', 'cmd /d /c type \\?\U:\photo.txt', 'cmd /d /c type N:\photo.txt', 'cmd /d /c type \\localhost\bait\photo.txt', 'cmd /d /c dir T:\', 'cmd /d /c echo x>here.txt', 'cmd /d /c reg query HKLM\SOFTWARE\Microsoft\NET', 'powershell -NoProfile -Command 1+1') {
        "== [$mode] $command"
        & $sourcebk inside neighbour $command 2>&1 | Select-Object -Last 4 | ForEach-Object { "     $_" }
    }
}
$env:SOURCEBK_PROBE = ''
& $sourcebk build neighbour 2>&1 | Select-Object -Last 3
Get-Volume | Format-Table DriveLetter, DriveType, FileSystem, FileSystemLabel
