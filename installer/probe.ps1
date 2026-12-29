$ErrorActionPreference = 'Continue'
$sourcebk = "$pwd\cli\sourcebk.exe"
function Disk($name, $format, $letter) {
    Set-Content "$env:TEMP\$name.txt" "create vdisk file=""$env:TEMP\$name.vhd"" maximum=100 type=fixed", "select vdisk file=""$env:TEMP\$name.vhd""", 'attach vdisk', 'create partition primary', "format fs=$format quick label=$name", "assign letter=$letter"
    diskpart /s "$env:TEMP\$name.txt" | Select-Object -Last 1
    Set-Content "${letter}:\photo.txt" 'the user''s own'
}
Disk 'bait1' 'fat32' 'U'; Disk 'bait2' 'exfat' 'V'; Disk 'bait3' 'ntfs' 'W'
mountvol S: /S
New-Item -ItemType Directory -Force "$env:USERPROFILE\Shared" | Out-Null
Set-Content "$env:USERPROFILE\Shared\photo.txt" 'the user''s own'
New-SmbShare -Name bait -Path "$env:USERPROFILE\Shared" -FullAccess Everyone | Out-Null
net use N: \\localhost\bait
Install-Module NtObjectManager -Force -Scope CurrentUser
Import-Module NtObjectManager
foreach ($drive in 'C:', 'D:', 'U:', 'V:', 'W:', 'S:') {
    try { $file = Get-NtFile "\??\$drive" -Access ReadControl; "DEVICE $drive $($file.FullPath) $($file.SecurityDescriptor.ToSddl())"; $file.Close() } catch { "DEVICE $drive $_" }
    try { $file = Get-NtFile "\??\$drive\" -Access ReadAttributes -Options DirectoryFile; "ROOT $drive $($file.DeviceType) characteristics $($file.Characteristics)"; $file.Close() } catch { "ROOT $drive $_" }
}
Get-Volume | Format-Table DriveLetter, DriveType, FileSystem, FileSystemLabel
$near = "$env:TEMP\Neighbour"
New-Item -ItemType Directory -Force $near | Out-Null
Set-Content "$near\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Neighbour C)`nadd_executable(Neighbour main.c)"
Set-Content "$near\main.c" 'int main(void) { return 0; }'
Set-Content "$near\try.cmd" @'
@echo off
for %%d in (U V W S N) do (
  (type %%d:\photo.txt >nul 2>&1 && echo %%d: read) || echo %%d: read refused
  (echo x> %%d:\written.txt) 2>nul
  if exist %%d:\ (echo %%d: seen) else (echo %%d: not seen)
)
(type \\localhost\bait\photo.txt >nul 2>&1 && echo share read) || echo share read refused
(type \\?\U:\photo.txt >nul 2>&1 && echo long read) || echo long read refused
(type \\.\GLOBALROOT\Device\HarddiskVolume5\photo.txt >nul 2>&1 && echo device read) || echo device read refused
echo x> here.txt && echo own folder written
(reg query HKLM\SOFTWARE\Microsoft\NET >nul 2>&1 && echo registry read) || echo registry refused
powershell -NoProfile -Command "'powershell ' + (1 + 1)" 2>&1
whoami /groups | findstr /i "package"
exit /b 0
'@
& $sourcebk add $near
& $sourcebk build neighbour
Get-Content "$env:LOCALAPPDATA\SourceBK\programs\neighbour\log.txt" -Tail 30
& $sourcebk inside neighbour 'cmd /d /c try.cmd' 2>&1 | ForEach-Object { "     $_" }
foreach ($drive in 'U', 'V', 'W', 'S', 'N') { "$drive written: $(Test-Path "${drive}:\written.txt")" }
