# Real programs, opened so that they only get to their own files. On the real screen, the way a user would.
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait
Add-Type -Namespace Win -Name Token -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, int id);
[DllImport("advapi32.dll", SetLastError = true)] public static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
[DllImport("advapi32.dll", SetLastError = true)] public static extern bool GetTokenInformation(IntPtr token, int what, out int answer, int size, out int needed);
[DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
public static string Caged(int id) {
    IntPtr process = OpenProcess(0x1000, false, id), token; int answer, needed;
    if (process == IntPtr.Zero || !OpenProcessToken(process, 8, out token)) { CloseHandle(process); return "unknown"; }
    bool ok = GetTokenInformation(token, 29, out answer, 4, out needed);
    CloseHandle(token); CloseHandle(process);
    return !ok ? "unknown" : answer != 0 ? "yes" : "no";
}
'@
# Some run from a drive that SourceBK shows them: "T:\: => C:\Users\..."
function Usual($path) { foreach ($line in & subst.exe) { $letter, $folder = $line -split '\\: => '; if ($path -like "$letter\*") { return $folder + $path.Substring(2) } }; $path }
function Running($id) { @(Get-Process | Where-Object { (Usual $_.Path) -like "$home2\programs\$id\app\*" }) }
function Shown($id, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { if ($found = Running $id | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle }) { return $found[0] }; Start-Sleep -Milliseconds 500 }
}
function Stop($id) { Running $id | ForEach-Object { [void]$_.CloseMainWindow() }; Start-Sleep 3; Running $id | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 1 }

$art = "$env:USERPROFILE\Pictures\Art"; $private = "$env:USERPROFILE\Documents\Private"
New-Item -ItemType Directory -Force $art, $private | Out-Null
Set-Content "$private\diary.txt" 'a diary'
Add-Type -AssemblyName System.Drawing
$picture = [System.Drawing.Bitmap]::new(64, 64); [System.Drawing.Graphics]::FromImage($picture).Clear([System.Drawing.Color]::Tomato)
$picture.Save("$art\square.png"); $picture.Save("$private\secret.png")

foreach ($one in ('https://github.com/Orama-Interactive/Pixelorama', 'pixelorama'), ('https://github.com/LibreSprite/LibreSprite', 'libresprite'), ('https://github.com/notepad-plus-plus/notepad-plus-plus', 'notepad'), ('https://github.com/tildearrow/furnace', 'furnace'), ('https://github.com/JannisX11/blockbench', 'blockbench'), ('https://github.com/jgraph/drawio-desktop', 'draw')) {
    $link, $like = $one
    "== $link"
    $said = & $sourcebk add $link download
    $id = (Get-ChildItem "$home2\programs" -Directory | Where-Object Name -like "*$like*" | Select-Object -First 1).Name
    if (-not $id) { $said | ForEach-Object { "     $_" }; Check "$link is there" $false; continue }
    & $sourcebk build $id | Select-Object -Last 2 | ForEach-Object { "     $_" }
    "     Tried in the sandbox: $((Get-Content "$home2\programs\$id\app\.sourcebk.json" -Raw | ConvertFrom-Json).trial)"
    $lock = @(& $sourcebk lock $id add $art 2>&1 | ForEach-Object { "$_" }); $lock | ForEach-Object { "     $_" }
    if ((Get-Content "$home2\programs\$id\app\.sourcebk.json" -Raw | ConvertFrom-Json).trial -eq 'never') { Check "$id can't be locked in, and that's said before" ("$lock" -match "Windows can't start"); continue }
    $link = Get-ChildItem "$menu\SourceBK" -Filter *.lnk | Where-Object { $_.BaseName -replace '[^a-z]' -like "*$($like -replace '[^a-z]')*" } | Select-Object -First 1
    $before = Get-Date
    if ($link) { Start-Process $link.FullName } else { Check "$id has a shortcut" $false; & $sourcebk open $id }
    $window = Shown $id 60
    Check "$id opens locked in" ($null -ne $window)
    if (-not $window) {
        Running $id | ForEach-Object { "     $($_.Name) $($_.MainWindowTitle)" }
        Picture "locked, $id"
        Stop $id
        Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error'; StartTime = $before } -MaxEvents 3 -ErrorAction SilentlyContinue | ForEach-Object { "     $($_.Message -replace '\s+', ' ')" }
        # What programs made with a browser write down about themselves
        $file = "$home2\programs\$id\choices.json"; $choices = Get-Content $file -Raw | ConvertFrom-Json -AsHashtable
        $choices.arguments = '--enable-logging=file --log-file=B:\home\said.txt --v=0'
        $choices | ConvertTo-Json -Depth 9 | Set-Content $file
        & $sourcebk open $id | ForEach-Object { "     $_" }
        Start-Sleep 15
        Running $id | ForEach-Object { "     $($_.Name) $($_.MainWindowTitle)" }
        Stop $id
        Get-ChildItem "$home2\programs\$id\locked" -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 15 | ForEach-Object { "     $($_.FullName.Substring("$home2\programs\$id".Length))" }
        Get-ChildItem "$home2\programs\$id\locked" -Recurse -Include said.txt, chrome_debug.log, debug.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_ | Select-Object -First 40 | ForEach-Object { "     | $_" } }
        continue
    }
    "     ""$($window.MainWindowTitle)"" after $([int]((Get-Date) - $before).TotalSeconds) seconds"
    Start-Sleep 4
    $caged = @(Running $id | ForEach-Object { [Win.Token]::Caged($_.Id) })
    Check "$id and all it started are locked in ($($caged -join ' '))" (-not ($caged | Where-Object { $_ -ne 'yes' }))
    Picture "locked, $id"
    Stop $id
    $its = @(Get-ChildItem "$home2\programs\$id\locked\home" -Recurse -File -ErrorAction SilentlyContinue)
    "     It saved $($its.Count) files in its own folder"
    Get-ChildItem "$env:LOCALAPPDATA\Packages" -Directory -Filter 'SourceBK.Locked.*' | ForEach-Object { "     $($_.Name): $(@(Get-ChildItem $_.FullName -Recurse -File).Count) files where Windows keeps them" }
}

# In the window
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Pixelorama' 30
Press $window 'Launch' 10
Check 'the folder is there' ($null -ne (WaitFor $window $art 20))
Start-Sleep 1
Picture 'locked, in the window'
Close-Window $window

# With a file, and without the lock
if (Test-Path "$home2\programs\pixelorama") {
    Start-Process "$app\SourceBK.exe" '--open', 'pixelorama', "`"$private\secret.png`"" # Not -Wait. That also waits for the program it opens.
    $window = Shown 'pixelorama' 60
    Start-Sleep 4
    Picture 'locked, with a file'
    $rules = (Get-Acl "$private\secret.png").Access.IdentityReference.Value -match '^S-1-15-2-'
    Check 'the file it was opened with is let in' ($rules.Count -gt 0)
    Check 'and nothing next to it' (-not ((Get-Acl "$private\diary.txt").Access.IdentityReference.Value -match '^S-1-15-2-'))
    Stop 'pixelorama'
    & $sourcebk lock pixelorama off | ForEach-Object { "     $_" }
    Check 'then the file is closed to it again' (-not ((Get-Acl "$private\secret.png").Access.IdentityReference.Value -match '^S-1-15-2-'))
}
# Not with Pixelorama: its makers don't sign it, so Windows asks before it's opened in the usual way.
if ($id = (Get-ChildItem "$home2\programs" -Directory -Filter 'notepad*' | Select-Object -First 1).Name) {
    & $sourcebk lock $id off | ForEach-Object { "     $_" }
    Check 'what it has put next to itself went away with the lock' (-not (Test-Path "$home2\programs\$id\app\config.xml") -and (Test-Path "$home2\programs\$id\locked\beside\config.xml"))
    explorer.exe (Get-ChildItem "$menu\SourceBK" -Filter 'Notepad*.lnk' | Select-Object -First 1).FullName # The way a click opens it. If Windows asks something, this doesn't wait.
    $window = Shown $id 60
    Start-Sleep 2
    Picture 'locked, let out again'
    Check 'without the lock it opens as before' ($window -and [Win.Token]::Caged($window.Id) -eq 'no')
    Stop $id
}
foreach ($id in (Get-ChildItem "$home2\programs" -Directory).Name) { & $sourcebk remove $id | Out-Null }
Check 'nobody is let in anymore' (-not ((Get-Acl $art).Access.IdentityReference.Value -match '^S-1-15-2-') -and -not ((Get-Acl "$art\square.png").Access.IdentityReference.Value -match '^S-1-15-2-'))
Check 'no drive is left' (-not (& subst.exe))
Check 'the user''s files are as they were' ((Get-ChildItem $art).Count -ge 1 -and (Get-Content "$private\diary.txt") -eq 'a diary')
Get-ChildItem "$home2\programs" -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 5 | ForEach-Object { "     Left: $($_.FullName)" }
if (Test-Path "$home2\sourcebk.log") { Get-Content "$home2\sourcebk.log" | Select-Object -Last 10 | ForEach-Object { "     $_" } }
if ($problems) { "$problems problems"; exit 1 }
exit 0
