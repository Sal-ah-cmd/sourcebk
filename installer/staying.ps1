# What stays when things go wrong: a new version that doesn't start, one that keeps closing, a project that's gone, and no
# internet. With a real program, the real sandbox, and what Windows itself writes down about crashes.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
function Running($folder) { @(Get-Process | Where-Object { $_.Path -like "$folder\*" }) }
function Stop-In($folder) { Running $folder | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2 }
function WaitRunning($folder, $seconds = 20) { for ($i = 0; $i -lt $seconds; $i++) { if ((Running $folder).Count) { return $true }; Start-Sleep 1 }; $false }
function WaitEnded($folder, $seconds = 40) { for ($i = 0; $i -lt $seconds; $i++) { if (-not (Running $folder).Count) { return $true }; Start-Sleep 1 }; $false }
function Record($id, $which = 'app') { Get-Content "$home2\programs\$id\$which\.sourcebk.json" -Raw | ConvertFrom-Json }

# A small program with a window. What it does with it can be told from outside, and the sandbox doesn't see that.
$mine = "$env:USERPROFILE\Documents\Shaky"; $mode = "$env:USERPROFILE\Documents\mode.txt"
New-Item -ItemType Directory -Force $mine | Out-Null
Set-Content "$mine\CMakeLists.txt" "cmake_minimum_required(VERSION 3.20)`nproject(Shaky CXX)`nadd_executable(Shaky WIN32 main.cpp)"
function Source($title, $first) {
    Set-Content "$mine\main.cpp" @"
#include <windows.h>
#include <fstream>
#include <string>
#include <cstdlib>
void crash() { volatile int* nothing = nullptr; *nothing = 1; }
int WINAPI WinMain(HINSTANCE here, HINSTANCE, LPSTR, int show) {
    $first
    std::string mode;
    if (const char* home = std::getenv("USERPROFILE")) std::ifstream(std::string(home) + "\\Documents\\mode.txt") >> mode;
    WNDCLASSA look{}; look.lpfnWndProc = DefWindowProcA; look.hInstance = here; look.lpszClassName = "Shaky"; look.hbrBackground = (HBRUSH)(COLOR_WINDOW + 1);
    RegisterClassA(&look);
    CreateWindowA("Shaky", "$title", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 100, 100, 420, 260, nullptr, nullptr, here, nullptr);
    UINT_PTR mine = mode.empty() ? 0 : SetTimer(nullptr, 0, 3000, nullptr);
    for (MSG m; GetMessageA(&m, nullptr, 0, 0) > 0; DispatchMessageA(&m)) {
        if (m.message != WM_TIMER || !mine || m.wParam != mine) continue; // Windows has timers of its own in there.
        if (mode == "crash") crash();
        TerminateProcess(GetCurrentProcess(), mode == "quiet" ? 0xC0000005 : 1); // As a program ends that catches its own crashes.
    }
    return 0;
}
"@
}
Source 'Shaky one' ''
& $sourcebk add $mine
& $sourcebk build shaky
$folder = "$home2\programs\shaky"; $one = (Record 'shaky').version
Get-Content "$folder\log.txt" | Select-Object -Last 8 | ForEach-Object { "     $_" }
Check 'it was started once, on a screen that nobody sees' ((Get-Content "$folder\log.txt" -Raw) -match 'Started Shaky\.exe: it stayed open, with a window called "Shaky one"' -and (Record 'shaky').trial -eq 'good')

# The new version crashes at once.
Start-Sleep 2
Source 'Shaky two' 'crash();'
$said = & $sourcebk update shaky
$worked = $LASTEXITCODE
$said | ForEach-Object { "     $_" }
Picture 'staying, nothing pops up'
Check 'a new version that crashes at once is not installed' ($worked -eq 1 -and ($said -match 'closes right after it starts, with code 0xC0000005') -and (Record 'shaky').version -eq $one)
Check 'and Windows showed no message about it' (@(Get-Process WerFault -ErrorAction SilentlyContinue).Count -eq 0)
Start-Process "$menu\SourceBK\Shaky.lnk"
Check 'the one from before still runs' (WaitRunning "$folder\app")
Stop-In "$folder\app"
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Shaky' 30
Check 'the window says so' ($null -ne (Says $window 'closes right after it starts' 20) -and $null -ne (WaitFor $window 'Use it anyway' 10))
Start-Sleep 1
Picture 'staying, closes at once'
Press $window 'Use it anyway'
for ($i = 0; $i -lt 90 -and (Record 'shaky').version -eq $one; $i++) { Start-Sleep 1 }
Check 'but it can be used anyway' ((Record 'shaky').version -ne $one -and (Record 'shaky').trial -eq 'crashed' -and (Record 'shaky' 'previous').version -eq $one)
Close-Window $window
& $sourcebk back shaky
Check 'and back again' ((Record 'shaky').version -eq $one)

# A version that starts, and then keeps closing.
Source 'Shaky three' ''
& $sourcebk build shaky
$three = (Record 'shaky').version
Check 'a good one goes in' ($three -ne $one -and (Record 'shaky').trial -eq 'good')
Set-Content $mode 'crash'
foreach ($i in 1..2) { # Each time for three seconds
    Start-Process "$menu\SourceBK\Shaky.lnk"
    Check "it runs, $i" (WaitRunning "$folder\app")
    Check "it closed by itself, $i" (WaitEnded "$folder\app")
    if ($i -eq 1) { Start-Sleep 5; Check 'once is no reason yet' (-not ((& $sourcebk check) -match 'keeps closing')) }
    Start-Sleep 25 # Less apart, and it could be one crash that was noticed twice.
}
$said = & $sourcebk check
$said | ForEach-Object { "     $_" }
Check 'twice is, although SourceBK was not running' ($said -match 'keeps closing by itself')
Check 'the list says so' ((& $sourcebk list) -match '^shaky .*keeps closing')
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Shaky' 30
Check 'the window offers the version before' ($null -ne (Says $window 'has closed by itself twice' 20))
Start-Sleep 1
Picture 'staying, keeps closing'
Press $window (Says $window '^Go back to ' 10)
for ($i = 0; $i -lt 60 -and (Record 'shaky').version -ne $one; $i++) { Start-Sleep 1 }
Check 'one press goes back' ((Record 'shaky').version -eq $one)
[void](Says $window 'You went back from' 20)
Start-Sleep 1
Picture 'staying, went back'
Check 'and the bad one is not offered again' ($null -ne (Says $window 'You went back from' 5) -and $null -eq (Named $window 'Update now'))
& $sourcebk update shaky
Check 'nor put in by itself' ((Record 'shaky').version -eq $one)

# One that catches its own crash. Windows doesn't write that down, but SourceBK sees how a program ends that it has opened.
Set-Content $mode 'quiet'
foreach ($i in 1..3) { # The one before has closed twice today, so this has to be more.
    Press $window 'Open Shaky'
    Check "it was opened, $i" (WaitRunning "$folder\app")
    [void](WaitEnded "$folder\app")
    Start-Sleep 25
}
Check 'one that catches its own crashes is noticed, too' ($null -ne (Says $window 'has closed by itself 3 times' 90))
Press $window 'Keep this one'
Start-Sleep 2
Check 'and can be kept' ($null -eq (Named $window 'Keep this one'))
Remove-Item $mode
Close-Window $window

& $sourcebk remove shaky

# Without the internet, a project that gets parts from elsewhere. As far as SourceBK can tell, all their servers are gone.
$offline = @('github.com', 'api.github.com', 'codeload.github.com', 'objects.githubusercontent.com', 'api.nuget.org', 'www.nuget.org', 'gitlab.com')
$hosts = "$env:SystemRoot\System32\drivers\etc\hosts"
$usual = [IO.File]::ReadAllText($hosts)
# SolveSpace, which is made of several projects, went through this on December 29, 2026, with its build files cleared in
# between. It takes 12 minutes, so it isn't done every time. The tests do the same with a small project.
& $sourcebk add https://github.com/PintaProject/Pinta
& $sourcebk build pinta
$pinta = "$home2\programs\pinta"
Check 'Pinta is built' (Test-Path "$pinta\app\.sourcebk.json")
Get-Content "$pinta\log.txt" | Select-String 'Started |Exception|LoadLibrary' | Select-Object -First 6 | ForEach-Object { "     $_" }
[IO.File]::AppendAllText($hosts, "`r`n" + (($offline | ForEach-Object { "127.0.0.1 $_" }) -join "`r`n") + "`r`n")
& ipconfig /flushdns | Out-Null
try {
    & $sourcebk versions pinta
    Check 'there is no internet' ($LASTEXITCODE -eq 1)
    $before = (Record 'pinta').date
    Remove-Item -Recurse -Force "$pinta\work\source\Pinta" # Something that has to come back.
    & $sourcebk build pinta again
    $code = $LASTEXITCODE
    Get-Content "$pinta\log.txt" | Select-String 'still here|Finished|Started |Exception' | Select-Object -First 6 | ForEach-Object { "     $_" }
    Check 'it is built again without the internet' ($code -eq 0 -and (Record 'pinta').date -ne $before)
    Check 'and downloaded nothing for that' ((Get-Content "$pinta\log.txt" -Raw) -match 'Its parts are still here')
    Check 'what can be had is listed' (@(& $sourcebk versions pinta here).Count -eq 1)
    $window = Start-Process "$app\SourceBK.exe" -PassThru
    Press $window 'Pinta' 30
    Press $window 'Versions'
    Check 'the window shows what is on this PC' ($null -ne (WaitFor $window "What's on this PC" 90))
    Start-Sleep 1
    Picture 'staying, no internet'
    Close-Window $window
}
finally { [IO.File]::WriteAllText($hosts, $usual); & ipconfig /flushdns | Out-Null }

# With the internet, but its project isn't there. GitHub is asked for real.
$recipe = "$pinta\recipe.json"; $right = [IO.File]::ReadAllText($recipe)
Check 'without the internet it was not taken for gone' (-not ((& $sourcebk list) -match 'project gone'))
[IO.File]::WriteAllText($recipe, $right.Replace('github.com/PintaProject/Pinta', 'github.com/PintaProject/not-there-any-more'))
$said = & $sourcebk check
$said | ForEach-Object { "     $_" }
Check 'a project that is gone is said' (($said -match "project is gone from the internet") -and ((& $sourcebk list) -match '^pinta .*project gone'))
Check 'once' (-not ((& $sourcebk check) -match 'project is gone from the internet'))
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Pinta' 30
Check 'the page says so' ($null -ne (WaitFor $window 'Its project is gone from the internet' 60))
Start-Sleep 1
Picture 'staying, its project is gone'
Close-Window $window
[IO.File]::WriteAllText($recipe, $right)
& $sourcebk check | Out-Null
Check 'and not anymore once it is back' (-not ((& $sourcebk list) -match 'project gone'))

# Smart App Control isn't in this edition of Windows. SourceBK reads where Windows writes down that it's on.
$policy = 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy'; $value = 'VerifiedAndReputablePolicyState'
$had = (Get-ItemProperty $policy -ErrorAction SilentlyContinue).$value
"     here it says: $had. Windows Security can be opened: $(Test-Path 'Registry::HKEY_CLASSES_ROOT\windowsdefender')"
Set-ItemProperty $policy $value 1 -Type DWord
try {
    $window = Start-Process "$app\SourceBK.exe" -PassThru
    Press $window 'Add a program' 30
    Fill $window 'Link to the source code' 'https://github.com/tildearrow/furnace'
    Check 'Smart App Control is said before the first build' ($null -ne (WaitFor $window 'Windows would block what you build' 30))
    Start-Sleep 3
    Picture 'staying, Windows would block it'
    Close-Window $window
    Check 'and in the command' ((& $sourcebk add furnace) -match 'Smart App Control is on')
    & $sourcebk remove furnace
    & $sourcebk remove pinta
}
finally { if ($null -eq $had) { Remove-ItemProperty $policy $value } else { Set-ItemProperty $policy $value $had -Type DWord } }

Start-Process "$app\SourceBK.exe" '--goodbye', '--everything' -Wait
if (Test-Path $home2) { Remove-Item -Recurse -Force $home2 }
if ($problems) { "$problems problems"; exit 1 }
exit 0
