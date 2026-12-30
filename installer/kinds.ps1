# Command line tools, builds that only make files, Windows' high contrast colors, and a library from a newer SourceBK. With
# real programs, the real sandbox and the real Windows.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function UserPath { (Get-Item 'HKCU:\Environment').GetValue('Path', $null, 'DoNotExpandEnvironmentNames') }
# As a terminal that's opened now: Explorer reads both parts again.
function InTerminal($line) {
    $env:PATH_NOW = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
    $said = cmd /d /c "set ""PATH=%PATH_NOW%""& $line"
    $script:code = $LASTEXITCODE
    $said
}
# What people have in there: names in percent signs, and things in an order that matters.
Set-ItemProperty 'HKCU:\Environment' Path '%USERPROFILE%\my tools;C:\Other;' -Type ExpandString
$before = UserPath

# Two tools with a library of their own, the way real ones come
$mine = "$env:USERPROFILE\Documents\Wordy"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Wordy CXX)`nadd_library(words SHARED words.cpp)`nadd_executable(wordy main.cpp)`ntarget_link_libraries(wordy words)`nadd_executable(hostname main.cpp)`ntarget_link_libraries(hostname words)`ninstall(TARGETS wordy hostname words RUNTIME DESTINATION bin)"
Set-Content "$mine\words.cpp" "#include <cstdio>`n__declspec(dllexport) void say(int n, const char* w) { std::printf(""%d<%s>\n"", n, w); }"
Set-Content "$mine\main.cpp" @'
#include <cstring>
#include <iostream>
#include <string>
__declspec(dllimport) void say(int, const char*);
int main(int count, char** words) {
    for (int i = 1; i < count; i++) say(i, words[i]);
    if (count > 1 && !std::strcmp(words[1], "read")) for (std::string line; std::getline(std::cin, line);) say(0, line.c_str());
    return count > 1 ? 40 + count : 0;
}
'@
$said = & $sourcebk add $mine
$said | ForEach-Object { "     $_" }
Check 'it says how long and how much room before' (($said -match 'on a PC with 4 processor cores') -and ($said -match 'of room'))
& $sourcebk build wordy
$folder = "$home2\programs\wordy"
$said = & $sourcebk kind wordy
$said | ForEach-Object { "     $_" }
Check 'a tool for terminals is taken for one' ($said -match 'Command line tool')
Check 'with both of its commands' (($said -contains 'wordy') -and ($said -match '^hostname'))
Check 'and it says that Windows has one of the same name' ($said -match 'hostname.*you get another one first: .*System32\\hostname')
Check 'how long it took is written down' (Test-Path "$folder\times.json")
Check 'there is no shortcut for it' (-not (Test-Path "$menu\SourceBK\Wordy.lnk"))
Check 'the rest of the path is as it was' ((UserPath) -eq "%USERPROFILE%\my tools;C:\Other;$home2\commands" -and (Get-Item 'HKCU:\Environment').GetValueKind('Path') -eq 'ExpandString')
$real = """$(Get-ChildItem "$folder\app" -Recurse -Filter wordy.exe | Select-Object -First 1 -ExpandProperty FullName)"""
$typed = 'one "two  three" a\"b "c:\dir\\" ^& 100% ""'
$said = InTerminal "wordy $typed"
$said | ForEach-Object { "     $_" }
Check 'it works in a new terminal' ($said -contains '1<one>' -and $said -contains '2<two  three>')
Check 'its code gets through' ($code -eq 48)
$direct = InTerminal "$real $typed"
Check 'every word arrives as it does without the stand-in' (@($direct).Count -eq 7 -and ($said -join '|') -eq ($direct -join '|'))
if (($said -join '|') -ne ($direct -join '|')) { $direct | ForEach-Object { "     without it: $_" } }
$said = InTerminal '(echo first& echo second)| wordy read'
Check 'and so does what is sent to it' (@($said).Count -eq 3 -and ($said -join '|') -eq ((InTerminal "(echo first& echo second)| $real read") -join '|'))
Check 'Windows'' own command stays the first one' ((InTerminal 'hostname') -eq $env:COMPUTERNAME)
Push-Location $env:TEMP
Check 'other programs find it by its name, too' (((InTerminal 'powershell -NoProfile -Command "& wordy.exe hi"') -join '') -eq '1<hi>')
Pop-Location
Move-Item "$folder\app" "$folder\away"
$said = InTerminal 'wordy 2>&1'
Check 'it says so if the tool is not there' ($code -eq 127 -and ($said -match 'SourceBK: this command isn''t there right now'))
Move-Item "$folder\away" "$folder\app"

# In the window
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Wordy' 30
Press $window 'Launch' 20
Check 'the window lists them' ($null -ne (Says $window '^wordy$' 20) -and $null -ne (Says $window 'you get another one first' 5))
Start-Sleep 1
Picture 'kinds, commands'
$open = @(Get-Process cmd -ErrorAction SilentlyContinue).Id
Press $window 'Open a terminal for Wordy'
for ($i = 0; $i -lt 20 -and -not ($new = Get-Process cmd -ErrorAction SilentlyContinue | Where-Object Id -notin $open); $i++) { Start-Sleep 1 }
Check 'and opens a terminal' ($null -ne $new)
Start-Sleep 2
[System.Windows.Forms.SendKeys]::SendWait('wordy from here{ENTER}')
Start-Sleep 2
Picture 'kinds, a terminal'
$new | Stop-Process -Force -ErrorAction SilentlyContinue

# The user knows better, and changes their mind
& $sourcebk kind wordy app | Out-Null
Check 'as a program it has a shortcut and no commands' ((Test-Path "$menu\SourceBK\Wordy.lnk") -and -not (Test-Path "$home2\commands") -and (UserPath) -eq '%USERPROFILE%\my tools;C:\Other')
& $sourcebk kind wordy original | Out-Null
Check 'and back' (-not (Test-Path "$menu\SourceBK\Wordy.lnk") -and (Test-Path "$home2\commands\wordy.exe") -and (UserPath) -match 'commands$')
Add-Content "$mine\main.cpp" '// changed'
& $sourcebk update wordy
Check 'an update keeps the commands' (((InTerminal 'wordy again') -join '') -eq '1<again>')

# Something without a program in it
$parts = "$env:USERPROFILE\Documents\Headers"
New-Item -ItemType Directory -Force "$parts\include" | Out-Null
Set-Content "$parts\include\parts.h" '#pragma once'
Set-Content "$parts\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Headers CXX)`nadd_library(headers INTERFACE)`ninstall(DIRECTORY include/ DESTINATION include)"
& $sourcebk add $parts | Out-Null
& $sourcebk build headers
Check 'a build that only makes files is fine' ((Test-Path "$home2\programs\headers\app\include\parts.h") -and ((& $sourcebk kind headers) -match 'Files only'))
& $sourcebk remove headers

# Windows' high contrast mode
Add-Type -Namespace Contrast -Name Api -MemberDefinition @'
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct Setting { public uint Size; public uint Flags; public string Scheme; }
[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool Set(uint what, uint size, ref Setting value, uint how);
[DllImport("user32.dll")] public static extern uint GetSysColor(int which);
[DllImport("user32.dll")] public static extern bool SetSysColors(int count, int[] which, uint[] colors);
'@
function Contrast($on) {
    $setting = [Contrast.Api+Setting]::new()
    $setting.Size = [System.Runtime.InteropServices.Marshal]::SizeOf($setting); $setting.Flags = 126 + [int]$on; $setting.Scheme = 'High Contrast Black'
    [void][Contrast.Api]::Set(0x43, $setting.Size, [ref]$setting, 3)
    Start-Sleep 5
}
function Middle { # The color of the empty lower part of the window
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($size.Location, [System.Drawing.Point]::Empty, $size.Size)
    $box = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle).Current.BoundingRectangle
    $picture.GetPixel([int]($box.X + $box.Width * 0.6), [int]($box.Y + $box.Height - 30))
}
Press $window 'Library' 20
Start-Sleep 2
$usual = Middle
Contrast $true
$back = [Contrast.Api]::GetSysColor(5)
$now = Middle
"     usual $usual, with high contrast $now, Windows' own background $('{0:X6}' -f $back), its text $('{0:X6}' -f [Contrast.Api]::GetSysColor(8))"
Picture 'kinds, high contrast'
Check 'the window takes over Windows'' colors while it is open' ([int]$now.R -eq ($back -band 255) -and [int]$now.G -eq (($back -shr 8) -band 255) -and [int]$now.B -eq (($back -shr 16) -band 255) -and $now -ne $usual)
Contrast $false
Check 'and gives them back' ((Middle) -eq $usual)
Close-Window $window

# A library that a newer SourceBK has used
$settings = "$home2\settings.json"
& $sourcebk space limit 50 | Out-Null
$was = Get-Content $settings -Raw
$newer = $was.Replace('"format": 1', '"format": 2')
Set-Content $settings $newer -NoNewline
$said = & $sourcebk update wordy
Check 'the command leaves a newer library alone' ($LASTEXITCODE -eq 1 -and ($said -match 'A newer SourceBK has written this'))
Start-Process "$app\SourceBK.exe" '--check' -Wait
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'the window says so' ($null -ne (Says $window 'Your library was used with a newer SourceBK' 30))
Start-Sleep 5
Picture 'kinds, a newer library'
Close-Window $window
Check 'and nothing was written' ((Get-Content $settings -Raw) -eq $newer)
Check 'the tool still works meanwhile' (((InTerminal 'wordy still') -join '') -eq '1<still>')
Set-Content $settings $was -NoNewline

& $sourcebk remove wordy
Check 'removing it leaves the path as it was' ((UserPath) -eq $before.TrimEnd(';') -and -not (Test-Path "$home2\commands"))
Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
if ($problems) { "$problems problems"; exit 1 }
exit 0
