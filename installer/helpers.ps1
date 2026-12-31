# What both trials use: checks, pictures, and pressing buttons.
New-Item -ItemType Directory -Force shown | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
$problems = 0; $most = 8
function Check($what, $good) { if ($good) { "ok   $what" } else { "FAIL $what"; if (++$script:problems -ge $most) { 'Too many problems. The rest would only wait for things that never come.'; exit 1 } } }
function Picture($name) {
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($size.Location, [System.Drawing.Point]::Empty, $size.Size)
    $picture.Save("$pwd/shown/$name.png")
}
# Presses buttons the way a screen reader does, by their name.
function Named($window, $name) {
    if ($window.MainWindowHandle -eq 0) { return $null } # Not there yet.
    try {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle)
        return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name))
    } catch { return $null } # The tree can change mid-read; the caller polls and tries again.
}
function WaitFor($window, $name, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { $window.Refresh(); if ($found = Named $window $name) { return $found }; Start-Sleep -Milliseconds 300 }
}
function Press($window, $name, $seconds = 10) {
    # The text next to a button can say the same as the button.
    $both = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name), [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty, $true))
    $end = (Get-Date).AddSeconds($seconds)
    $seen = $false
    while ((Get-Date) -lt $end) {
        $window.Refresh()
        # A page can be drawn anew between finding the button and pressing it. Then it's another button, and it has to be found again.
        try {
            if ($window.MainWindowHandle -ne 0) { $button = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $both) } else { $button = $null }
            if ($button) { $seen = $true }
            if ($button -and $button.Current.IsEnabled) { $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); return }
        } catch { $last = $_ }
        Start-Sleep -Milliseconds 300
    }
    if ($seen) { Check "there's a ""$name"" that can be pressed ($last)" $false } else { Check "there's a ""$name"" to press" $false }
}
# Turns a switch on or off.
function Switch-On($window, $name) {
    [void](WaitFor $window $name 10)
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle)
    $both = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name), [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::IsTogglePatternAvailableProperty, $true))
    $switch = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $both)
    if (-not $switch) { Check "there's a switch ""$name""" $false; return }
    $switch.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
}
function Fill($window, $name, $text) {
    $box = WaitFor $window $name 10
    if (-not $box) { Check "there's a box ""$name""" $false; return }
    # The heading above a box can have the same name.
    $all = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle).FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name))
    $box = $all | Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Edit } | Select-Object -First 1
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text)
}
# Picks a file in one of Windows' own dialogs, by what the dialog says about its parts.
function PickFile($title, $file) {
    $auto = [System.Windows.Automation.AutomationElement]; $all = [System.Windows.Automation.TreeScope]::Descendants
    function Is($what, $value) { [System.Windows.Automation.PropertyCondition]::new($what, $value) }
    for ($i = 0; $i -lt 30 -and -not $dialog; $i++) { Start-Sleep 1; $dialog = $auto::RootElement.FindFirst($all, (Is $auto::NameProperty $title)) }
    if (-not $dialog) { Check "there's a window ""$title""" $false; return }
    for ($i = 0; $i -lt 4 -and -not $edit; $i++) { Start-Sleep 2; $edit = $dialog.FindFirst($all, [System.Windows.Automation.AndCondition]::new((Is $auto::NameProperty 'File name:'), (Is $auto::ControlTypeProperty ([System.Windows.Automation.ControlType]::Edit)))) }
    if (-not $edit) {
        # Sometimes Windows doesn't say what the parts of its own dialog are. The cursor is in the box for the name, so typing works.
        [System.Windows.Forms.SendKeys]::SendWait($file)
        Start-Sleep 1
        Picture 'a file name, typed'
        [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
        return
    }
    $edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($file)
    Start-Sleep 1
    $open = $dialog.FindFirst($all, [System.Windows.Automation.AndCondition]::new((Is $auto::AutomationIdProperty '1'), (Is $auto::NameProperty 'Open'))) # A file in the list can have the same number.
    $open.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
# Waits for a text that isn't known to the letter.
function Says($window, $like, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) {
        try {
            $found = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle).FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -match $like } | Select-Object -First 1
            if ($found) { return $found.Current.Name }
        } catch { Start-Sleep -Milliseconds 200 } # The tree can change mid-read; try again.
        Start-Sleep -Milliseconds 500
    }
}
function Close-Window($window) { [void]$window.CloseMainWindow(); [void]$window.WaitForExit(10000) }
$app = "$env:LOCALAPPDATA\Programs\SourceBK"; $home2 = "$env:LOCALAPPDATA\SourceBK"; $menu = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs"
# GitHub answers 60 questions an hour for each address, without a sign-in. One trial after the other can use those up, and then
# what makers publish can't be looked up. Asking how many are left doesn't count.
try {
    $left = (Invoke-RestMethod https://api.github.com/rate_limit).resources.core
    "     GitHub answers $($left.remaining) more questions this hour"
    if ($left.remaining -lt 30) {
        $wait = [math]::Min(3660, [math]::Max(5, $left.reset - [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + 5))
        "     Waiting $([math]::Ceiling($wait / 60)) minutes for the next hour"
        Start-Sleep $wait
    }
} catch { "     GitHub didn't say how many questions it still answers: $_" }
