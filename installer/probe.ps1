$ErrorActionPreference = 'Continue'
$sourcebk = "$pwd\cli\sourcebk.exe"
Install-Module NtObjectManager -Force -Scope CurrentUser
Import-Module NtObjectManager
foreach ($name in '\Device\Null', '\??\NUL') { try { $file = Get-NtFile $name -Access ReadControl; "NUL $name $($file.SecurityDescriptor.ToSddl())"; $file.Close() } catch { "NUL $name $_" } }
$near = "$env:TEMP\Neighbour"
New-Item -ItemType Directory -Force $near | Out-Null
Set-Content "$near\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Neighbour C)`nadd_executable(Neighbour main.c)"
Set-Content "$near\main.c" 'int main(void) { return 0; }'
Set-Content "$near\open.ps1" @'
foreach ($name in 'NUL', '\\.\NUL') { foreach ($how in 'Read', 'Write', 'ReadWrite') { try { $handle = [System.IO.File]::OpenHandle($name, 'Open', $how, 'ReadWrite'); "$name $how works"; $handle.Close() } catch { "$name $how $($_.Exception.InnerException.Message)" } } }
'@
Set-Content "$near\open.c" @'
#include <windows.h>
#include <stdio.h>
static void t(const char* n, DWORD a, DWORD d, const char* w) { HANDLE h = CreateFileA(n, a, 3, 0, d, 0, 0); printf("%s %s %lu\n", n, w, h == INVALID_HANDLE_VALUE ? GetLastError() : 0); if (h != INVALID_HANDLE_VALUE) CloseHandle(h); }
int main(void) { t("NUL", GENERIC_READ, OPEN_EXISTING, "read"); t("NUL", GENERIC_WRITE, OPEN_EXISTING, "write"); t("NUL", GENERIC_WRITE, CREATE_ALWAYS, "create"); t("NUL", GENERIC_READ | GENERIC_WRITE, OPEN_EXISTING, "both"); t("\\\\.\\NUL", GENERIC_WRITE, OPEN_EXISTING, "write"); t("B:\\source\\nul", GENERIC_WRITE, CREATE_ALWAYS, "create"); printf("fopen %p\n", (void*)fopen("NUL", "w")); return 0; }
'@
Set-Content "$near\try.cmd" @'
@echo off
echo x> nul
echo one done
echo x>NUL
echo two done
echo x> \\.\NUL
echo three done
type nul
echo four done
dir >nul 2>&1
echo five %errorlevel%
cd /d %TEMP%
echo x> nul
echo six done
B:\build\open.exe
'@
Add-Content "$near\CMakeLists.txt" "add_executable(open open.c)"
& $sourcebk add $near
& $sourcebk build neighbour | Select-Object -Last 1
Copy-Item "$near\try.cmd" "$env:LOCALAPPDATA\SourceBK\programs\neighbour\work\source\try.cmd" -Force
foreach ($mode in '', 'noscreen', 'nolesser', 'noscreen nolesser') {
    $env:SOURCEBK_PROBE = $mode
    "== [$mode]"
    & $sourcebk inside neighbour 'cmd /d /c try.cmd' 2>&1 | ForEach-Object { "     $_" }
}
