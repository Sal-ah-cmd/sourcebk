# What isn't started by itself, with the real programs that use it: a font in Windows, add-ons in Godot, Blender, VS Code and
# Aseprite, and an extension in Chrome. The long ones only if someone asks for them.
param([switch] $Long)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/helpers.ps1
$most = 30
$sourcebk = "$app\command\sourcebk.exe"
if (-not (Test-Path $sourcebk)) { Start-Process publish/SourceBK-Setup.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=full' -Wait }
function Do-It { $said = @(& $sourcebk @args 2>&1 | ForEach-Object { "$_" }); $script:code = $LASTEXITCODE; $said }
function Show($lines) { $lines | ForEach-Object { "     $_" } }
function Add-One($link, $version) {
    $said = Do-It add $link
    $id = if ("$said" -match 'sourcebk build ([a-z0-9-]+)') { $Matches[1] }
    if (-not $id) { Show $said | Write-Host; return $null }
    $said = if ($version) { Do-It build $id $version } else { Do-It build $id }
    Show ($said | Select-Object -Last 3) | Write-Host
    if ($code -ne 0) { Show (Get-Content "$home2\programs\$id\log.txt" -Tail 25) | Write-Host }
    $id
}
function Fonts { pwsh -NoProfile -Command 'Add-Type -AssemblyName System.Drawing; [System.Drawing.Text.InstalledFontCollection]::new().Families.Name' } # A new program each time, because each one only looks once.

"== A font, built from what it was drawn in"
Check 'Windows does not have it yet' (-not ((Fonts) -match '^Pixelify Sans'))
$id = Add-One 'https://github.com/eifetx/Pixelify-Sans'
$said = Do-It kind $id; Show $said
Check 'its four styles were built' (@($said -match 'Pixelify Sans').Count -ge 4)
Check 'every new program has it' ([bool]((Fonts) -match '^Pixelify Sans'))
$list = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts'
Check 'it is only installed for this user' ([bool]($list.PSObject.Properties | Where-Object { $_.Name -like 'Pixelify Sans*' -and (Test-Path $_.Value) }) -and -not (Get-ChildItem "$env:SystemRoot\Fonts" -Filter 'Pixelify*'))
pwsh -NoProfile -Command {
    Add-Type -AssemblyName System.Drawing
    $picture = [System.Drawing.Bitmap]::new(900, 160); $draw = [System.Drawing.Graphics]::FromImage($picture); $draw.Clear([System.Drawing.Color]::White); $draw.TextRenderingHint = 'AntiAlias'
    $draw.DrawString('Pixelify Sans, built here', [System.Drawing.Font]::new('Pixelify Sans', 40), [System.Drawing.Brushes]::Black, 20, 40)
    $picture.Save("$($args[0])\shown\used, a font.png")
} -args "$pwd"
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Pixelify-Sans' 30
Press $window 'Preview of Pixelify-Sans' 15
Start-Sleep 2
Picture 'used, a font in the window'
Close-Window $window
$files = @($list.PSObject.Properties | Where-Object Name -like 'Pixelify Sans*' | ForEach-Object Value)
Show (Do-It remove $id)
for ($i = 0; $i -lt 15 -and ($left = (Fonts) -match '^Pixelify Sans'); $i++) { Start-Sleep 1 }
"     gone after $i looks$(if ($left) { ": still $($left -join ', ')" })"
if ($left) {
    $gdi = Add-Type -PassThru -Name Gdi -MemberDefinition '[DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool RemoveFontResourceW(string file);'
    foreach ($file in $files) { "     once more: $($gdi::RemoveFontResourceW($file)) $file" }
    Start-Sleep 2; "     then: $((Fonts) -match '^Pixelify Sans')"
}
Check 'and then it is gone again' (-not $left)
Check 'also from the list and the folder' (-not ((Get-ItemProperty 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts').PSObject.Properties.Name -like 'Pixelify Sans*') -and -not (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\Windows\Fonts" -Filter 'Pixelify*' -ErrorAction SilentlyContinue))

"== An add-on in a Godot project"
$from = ((Get-Content src/SourceBK.Engine/tools.json -Raw | ConvertFrom-Json).godot.versions | Select-Object -First 1).get.'windows-x64'.from
Invoke-WebRequest $from -OutFile godot.zip; Expand-Archive godot.zip godot -Force
$godot = (Get-ChildItem godot -Recurse -Filter '*console*.exe' | Select-Object -First 1).FullName
$game = "$env:USERPROFILE\Documents\My game"
New-Item -ItemType Directory -Force $game | Out-Null
Set-Content "$game\project.godot" "config_version=5`n`n[application]`n`nconfig/name=""My game""`n`n[editor_plugins]`n`nenabled=PackedStringArray(""res://addons/dialogue_manager/plugin.cfg"")`n"
$id = Add-One 'https://github.com/nathanhoad/godot_dialogue_manager'
Check 'it knows the program, but not the project' ("$(Do-It places $id)" -match 'An add-on for Godot.*any of your projects yet')
Show (Do-It places $id add $env:USERPROFILE\Pictures)
Check 'not into just any folder' ($code -ne 0 -and -not (Test-Path "$env:USERPROFILE\Pictures\addons"))
Show (Do-It places $id add $game)
Check 'it is in the project' (Test-Path "$game\addons\dialogue_manager\plugin.cfg")
Set-Content "$game\talk.dialogue" "~ start`nMe: Hello!`n=> END" # Only the add-on knows what to do with such a file.
$said = @(& $godot --headless --path $game --import 2>&1 | ForEach-Object { "$_" })
$done = (Test-Path "$game\talk.dialogue.import") -and (Select-String -Path "$game\talk.dialogue.import" -Pattern 'importer="dialogue_manager"' -Quiet) -and (Test-Path "$game\.godot\imported\talk.dialogue-*.tres")
if (-not $done) { Show ($said | Select-Object -Last 25) }
Check 'Godot turns it on, and it does its work' $done
Show (Do-It remove $id)
Check 'and it leaves the project' (-not (Test-Path "$game\addons\dialogue_manager\plugin.cfg") -and (Test-Path "$game\project.godot"))

if ($Long) {
    "== An add-on in Blender"
    $all = 'https://download.blender.org/release'
    $newest = [regex]::Matches((Invoke-WebRequest "$all/").Content, 'href="Blender(\d+\.\d+)/"') | ForEach-Object { [version]$_.Groups[1].Value } | Sort-Object | Select-Object -Last 1
    $zip = [regex]::Matches((Invoke-WebRequest "$all/Blender$newest/").Content, 'href="(blender-[\d.]+-windows-x64\.zip)"') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Last 1
    "     $zip"
    curl.exe -sSfL -o blender.zip "$all/Blender$newest/$zip"; 7z x blender.zip -oblender -y | Out-Null
    $blender = (Get-ChildItem blender -Recurse -Filter blender.exe | Select-Object -First 1).FullName
    & $blender -b --python-expr 'import bpy; bpy.ops.wm.save_userpref()' 2>&1 | Select-Object -Last 2 | ForEach-Object { "     $_" }
    $id = Add-One 'https://github.com/nutti/Screencast-Keys'
    $said = Do-It places $id; Show $said
    Check 'it went into Blender by itself' ("$said" -match "Blender $newest[\d.]*: It's in there")
    $said = @(& $blender -b --python-expr "import addon_utils; print('TURNED ON' if addon_utils.enable('bl_ext.user_default.screencast_keys', default_set=True) else 'NOT TURNED ON')" 2>&1 | ForEach-Object { "$_" }); Show ($said | Select-Object -Last 6)
    Check 'Blender turns it on' ($said -contains 'TURNED ON')
    Show (Do-It remove $id)
    Check 'and it leaves Blender' (-not (Get-ChildItem "$env:APPDATA\Blender Foundation" -Recurse -Filter 'screencast_keys*'))

    "== An extension in VS Code"
    curl.exe -sSfL -o code.exe 'https://update.code.visualstudio.com/latest/win32-x64-user/stable'
    Start-Process .\code.exe '/VERYSILENT', '/MERGETASKS=!runcode' -Wait
    $command = "$env:LOCALAPPDATA\Programs\Microsoft VS Code\bin\code.cmd"
    $id = Add-One 'https://github.com/godotengine/godot-vscode-plugin'
    Show (Do-It places $id)
    $said = @(& $command --list-extensions --show-versions); Show $said
    Check 'VS Code has it' ([bool]($said -match '^geequlim\.godot-tools@'))
    Show (Do-It remove $id)
    Check 'and then not anymore' (-not (@(& $command --list-extensions) -match 'godot-tools'))
}

"== An extension in Chrome, the way a user does it"
$link = 'https://github.com/darkreader/darkreader'
$said = Do-It add $link
$id = if ("$said" -match 'sourcebk build ([a-z0-9-]+)') { $Matches[1] }
$versions = @(Do-It versions $id | ForEach-Object { if ($_ -match '(\d+\.\d+\.\d+)') { $Matches[1] } } | Select-Object -Unique -First 6)
"     versions: $($versions -join ', ')"
$old = $versions[1]; $new = $versions[0]
Show (Do-It build $id $old | Select-Object -Last 3)
if ($code -ne 0) { Show (Get-Content "$home2\programs\$id\log.txt" -Tail 25) }
$folder = "$home2\programs\$id\app"
Check 'the extension was built' (Test-Path "$folder\manifest.json")
Show (Do-It kind $id)
$chrome = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe').'(default)'
$auto = [System.Windows.Automation.AutomationElement]; $deep = [System.Windows.Automation.TreeScope]::Descendants
function Chrome { Get-Process chrome -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1 }
function Open-Chrome($page) {
    Start-Process $chrome '--force-renderer-accessibility', '--no-first-run', '--no-default-browser-check', '--start-maximized'
    for ($i = 0; $i -lt 30 -and -not (Chrome); $i++) { Start-Sleep 1 }
    Start-Sleep 4
    [void](New-Object -ComObject WScript.Shell).AppActivate((Chrome).Id)
    [System.Windows.Forms.SendKeys]::SendWait('^l'); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait("$page{ENTER}"); Start-Sleep 5
}
function Close-Chrome { Get-Process chrome -ErrorAction SilentlyContinue | ForEach-Object { [void]$_.CloseMainWindow() }; for ($i = 0; $i -lt 20 -and (Get-Process chrome -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 } }
$press = [System.Windows.Automation.InvokePattern]::Pattern; $flip = [System.Windows.Automation.TogglePattern]::Pattern
function In-Chrome($name, $use) { # The words next to a switch are called the same as the switch.
    foreach ($one in $auto::FromHandle((Chrome).MainWindowHandle).FindAll($deep, [System.Windows.Automation.PropertyCondition]::new($auto::NameProperty, $name))) {
        $what = $null
        if (-not $use -or $one.TryGetCurrentPattern($use, [ref] $what)) { return $one }
    }
}
function Until($name, $seconds = 15, $use) { for ($i = 0; $i -lt $seconds; $i++) { if ($found = In-Chrome $name $use) { return $found }; Start-Sleep 1 } }
Open-Chrome 'chrome://extensions'
Picture 'used, Chrome before'
$switch = Until 'Developer mode' 15 $flip
# What was typed goes nowhere if Chrome wasn't ready for it yet.
for ($i = 0; $i -lt 3 -and -not $switch; $i++) {
    [void](New-Object -ComObject WScript.Shell).AppActivate((Chrome).Id); Start-Sleep 1
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}^l'); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait('chrome://extensions{ENTER}'); Start-Sleep 5
    Picture 'used, Chrome before'
    $switch = Until 'Developer mode' 15 $flip
}
if ($switch) { $switch.GetCurrentPattern($flip).Toggle(); Start-Sleep 2 }
$load = Until 'Load unpacked' 15 $press
Check 'the buttons are called what SourceBK says' ($switch -and $load)
if ($load) {
    # The button waits until the window for the folder is closed.
    [void](Start-ThreadJob { param($button) $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } -ArgumentList $load)
    Start-Sleep 4
    [System.Windows.Forms.SendKeys]::SendWait(($folder -replace '([+^%~(){}\[\]])', '{$1}')); Start-Sleep 1
    Picture 'used, Chrome asks for the folder'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2
    if ($auto::RootElement.FindFirst($deep, [System.Windows.Automation.PropertyCondition]::new($auto::NameProperty, 'Select Folder'))) { [System.Windows.Forms.SendKeys]::SendWait('{ENTER}') }
    Start-Sleep 5
}
Picture 'used, loaded in Chrome'
# Dark Reader shows a page of its own first.
for ($i = 0; $i -lt 3 -and -not (Until $old 5); $i++) { [void](New-Object -ComObject WScript.Shell).AppActivate((Chrome).Id); [System.Windows.Forms.SendKeys]::SendWait('^1'); Start-Sleep 2 }
Picture 'used, its version in Chrome'
Check 'Chrome shows the version' ($null -ne (Until $old 20))
for ($i = 0; $i -lt 40 -and "$said" -notmatch 'Loaded in Chrome'; $i++) { Start-Sleep 1; $said = Do-It kind $id }
Check 'SourceBK sees that' ("$said" -match 'Loaded in Chrome')
$window = Start-Process "$app\SourceBK.exe" -PassThru
Press $window 'Dark Reader' 30
Press $window 'Browser' 10
Start-Sleep 2
Picture 'used, an extension in the window'
Close-Window $window
$said = Do-It build $id $new; Show ($said | Select-Object -Last 3)
if ($code -ne 0) { Show (Get-Content "$home2\programs\$id\log.txt" -Tail 40) }
Check 'the next version waits while Chrome is open' ((Get-Content "$folder\manifest.json" -Raw | ConvertFrom-Json).version -eq $old -and (Test-Path "$home2\programs\$id\new\manifest.json"))
Close-Chrome
Show (Do-It build $id $new | Select-Object -Last 2)
Check 'and goes in once it is closed' ((Get-Content "$folder\manifest.json" -Raw | ConvertFrom-Json).version -eq $new)
Open-Chrome 'chrome://extensions'
Picture 'used, updated in Chrome'
Check 'Chrome has the new version by itself' ($null -ne (Until $new 20))
[System.Windows.Forms.SendKeys]::SendWait('^l'); Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait('example.com{ENTER}'); Start-Sleep 8
Picture 'used, a page with the extension'
$picture = [System.Drawing.Bitmap]::new("$pwd\shown\used, a page with the extension.png")
$middle = $picture.GetPixel([int]($picture.Width * 0.9), [int]($picture.Height * 0.7)); $picture.Dispose()
Check "it does its work: the page is dark ($($middle.R) $($middle.G) $($middle.B))" ($middle.R -lt 80 -and $middle.G -lt 80)
Close-Chrome
Show (Do-It remove $id)

if ($Long) {
    "== An extension in Aseprite"
    $mine = "$env:USERPROFILE\Documents\My palettes"
    New-Item -ItemType Directory -Force $mine | Out-Null
    Set-Content "$mine\package.json" '{ "name": "my-palettes", "displayName": "My palettes", "version": "1.0", "contributes": { "palettes": [ { "id": "Three of mine", "path": "./three.gpl" } ] } }'
    Set-Content "$mine\three.gpl" "GIMP Palette`nName: Three`n#`n255 0 0 Red`n0 255 0 Green`n0 0 255 Blue"
    $tool = Add-One 'https://github.com/aseprite/aseprite'
    $aseprite = "$home2\programs\$tool\app\aseprite.exe"
    Set-Content palette.lua "local p = Palette{ fromResource='Three of mine' }`nprint('COLORS ' .. (p and #p or 'none'))"
    $id = Add-One $mine
    New-Item -ItemType Directory -Force "$env:APPDATA\Aseprite" | Out-Null
    Show (Do-It places $id add "$env:APPDATA\Aseprite\extensions")
    $said = @(& $aseprite -b --script "$pwd\palette.lua" 2>&1 | ForEach-Object { "$_" }); Show $said
    Check 'Aseprite has its palette' ($said -contains 'COLORS 3')
    Show (Do-It remove $id)
    Check 'and it leaves Aseprite' (-not (Test-Path "$env:APPDATA\Aseprite\extensions\my-palettes"))
}
if ($problems) { "$problems problems"; exit 1 }
exit 0
