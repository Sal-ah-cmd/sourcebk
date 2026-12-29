$ErrorActionPreference = 'Continue'
$sourcebk = "$pwd\cli\sourcebk.exe"
function Disk($name, $format, $letter) {
    Set-Content "$env:TEMP\$name.txt" "create vdisk file=""$env:TEMP\$name.vhd"" maximum=100 type=fixed", "select vdisk file=""$env:TEMP\$name.vhd""", 'attach vdisk', 'create partition primary', "format fs=$format quick label=$name", "assign letter=$letter"
    diskpart /s "$env:TEMP\$name.txt" | Select-Object -Last 1
    Set-Content "${letter}:\photo.txt" 'the user''s own'
}
Disk 'bait1' 'fat32' 'U'
# Two more on a disk that Windows sees as a portable one, like a USB drive.
Set-Content "$env:TEMP\part.txt" 'select volume D', 'shrink desired=700', 'create partition primary size=300', 'format fs=fat32 quick label=PORT1', 'assign letter=X', 'select volume D', 'create partition primary size=300', 'format fs=exfat quick label=PORT2', 'assign letter=Y'
diskpart /s "$env:TEMP\part.txt"
foreach ($letter in 'X', 'Y') { Set-Content "${letter}:\photo.txt" 'the user''s own' }
New-Item -ItemType Directory -Force "$env:USERPROFILE\Shared" | Out-Null
Set-Content "$env:USERPROFILE\Shared\photo.txt" 'the user''s own'
New-SmbShare -Name bait -Path "$env:USERPROFILE\Shared" -FullAccess Everyone | Out-Null
net use N: \\localhost\bait
Install-Module NtObjectManager -Force -Scope CurrentUser
Import-Module NtObjectManager
function Rules($when) {
    foreach ($drive in 'D:', 'U:', 'X:', 'Y:') {
        try { $file = Get-NtFile "\??\$drive" -Access ReadControl; "DEVICE $when $drive $($file.FullPath) $($file.SecurityDescriptor.ToSddl())"; $file.Close() } catch { "DEVICE $drive $_" }
        try { $file = Get-NtFile "\??\$drive\" -Access ReadAttributes -Options DirectoryFile; "ROOT $when $drive $($file.DeviceType) characteristics $($file.Characteristics) $([int]$file.Characteristics)"; $file.Close() } catch { "ROOT $drive $_" }
    }
}
Rules 'before'
try { $null = Get-NtFile '\Device\Null' -Access ReadControl | ForEach-Object { "NUL $($_.SecurityDescriptor.ToSddl())"; $_.Close() } } catch { "NUL $_" }
Get-Disk | Format-Table Number, FriendlyName, BusType, Size
$near = "$env:TEMP\Neighbour"
New-Item -ItemType Directory -Force $near | Out-Null
Set-Content "$near\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Neighbour C)`nadd_executable(Neighbour main.c)"
Set-Content "$near\main.c" 'int main(void) { return 0; }'
Set-Content "$near\try.cmd" @'
@echo off
for %%d in (U X Y N) do (
  echo %%d: type
  type %%d:\photo.txt
  if exist %%d:\ (echo %%d: seen) else (echo %%d: not seen)
  echo x> %%d:\written.txt
  if exist %%d:\written.txt (echo %%d: WRITTEN) else (echo %%d: not written)
)
echo share
type \\localhost\bait\photo.txt
echo x> nul
echo nul %errorlevel%
exit /b 0
'@
& $sourcebk add $near
& $sourcebk build neighbour | Select-Object -Last 1
function Try-It($what) { "== $what"; & $sourcebk inside neighbour 'cmd /d /c try.cmd' 2>&1 | ForEach-Object { "     $_" }; foreach ($drive in 'U', 'X', 'Y', 'N') { Remove-Item "${drive}:\written.txt" -ErrorAction SilentlyContinue } }
$env:SOURCEBK_LOOSE = '1'
Try-It 'the lock of 0.7.0'
# Can an ordinary user change who gets into the drive?
Set-Content "$env:TEMP\rules.ps1" @'
Import-Module NtObjectManager
$who = "$args"
foreach ($drive in 'U:', 'X:', 'Y:') {
    try {
        $file = Get-NtFile "\??\$drive" -Access 'ReadControl, WriteDac'
        $rules = $file.SecurityDescriptor.ToSddl('Dacl') -replace '\(A;;FA;;;AC\)', '' -replace '\(D;;FA;;;S-1-15-2-[-\d]+\)', ''
        if ($who) { $rules = $rules -replace '^(D:[A-Z]*)', "`$1(D;;FA;;;$who)(A;;FA;;;AC)" }
        $file.SetSecurityDescriptor((New-NtSecurityDescriptor -Sddl $rules), 'Dacl')
        "$drive now $($file.SecurityDescriptor.ToSddl())"
        $file.Close()
    } catch { "$drive $_" }
}
'@
function As-User($more) {
    Set-Content "$env:TEMP\rules.cmd" "@echo off`r`npowershell -NoProfile -ExecutionPolicy Bypass -File ""$env:TEMP\rules.ps1"" $more > ""$env:TEMP\rules.txt"" 2>&1`r`necho done >> ""$env:TEMP\rules.txt"""
    Remove-Item "$env:TEMP\rules.txt" -ErrorAction SilentlyContinue
    runas /trustlevel:0x20000 "cmd /c $env:TEMP\rules.cmd" | Out-Null
    for ($i = 0; $i -lt 90 -and -not ((Get-Content "$env:TEMP\rules.txt" -ErrorAction SilentlyContinue) -match '^done'); $i++) { Start-Sleep 1 }
    Get-Content "$env:TEMP\rules.txt"
}
$cage = (Get-Acl "$env:LOCALAPPDATA\SourceBK\programs\neighbour\work").Access | Where-Object { "$($_.IdentityReference)" -like 'S-1-15-2-*' -or "$($_.IdentityReference)" -like '*PACKAGE*' } | ForEach-Object { "$($_.IdentityReference)" }
"cage $cage"
As-User ($cage | Where-Object { $_ -like 'S-1-15-2-?*' -and $_.Length -gt 12 } | Select-Object -First 1)
Try-It 'with a refusal for this one sandbox'
As-User ''
Try-It 'with all app packages taken out'
Rules 'after'
$env:SOURCEBK_LOOSE = $null
Try-It 'the stricter kind'
