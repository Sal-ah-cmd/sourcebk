# What both trials use: checks, pictures, and pressing buttons.
New-Item -ItemType Directory -Force shown | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
$problems = 0
function Check($what, $good) { if ($good) { "ok   $what" } else { "FAIL $what"; $script:problems++ } }
function Picture($name) {
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen($size.Location, [System.Drawing.Point]::Empty, $size.Size)
    $picture.Save("$pwd/shown/$name.png")
}
# Presses buttons the way a screen reader does, by their name.
function Named($window, $name) {
    if ($window.MainWindowHandle -eq 0) { return $null } # Not there yet.
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($window.MainWindowHandle)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $name))
}
function WaitFor($window, $name, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { $window.Refresh(); if ($found = Named $window $name) { return $found }; Start-Sleep -Milliseconds 300 }
}
function Press($window, $name, $seconds = 10) {
    $button = WaitFor $window $name $seconds
    if (-not $button) { Check "there's a ""$name"" to press" $false; return }
    while (-not $button.Current.IsEnabled -and $seconds-- -gt 0) { Start-Sleep 1; $button = Named $window $name }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
$app = "$env:LOCALAPPDATA\Programs\SourceBK"; $home2 = "$env:LOCALAPPDATA\SourceBK"; $menu = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs"
