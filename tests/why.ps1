# After a build that failed its test: runs the program in the sandbox and outside it, and shows what differs.
$program = $env:PROGRAM; $work = "$env:SOURCEBK_HOME\programs\$program\work"; $exe = "$work\build\bin\$program.exe"
function Limited($what, $file, $arguments, $seconds) {
    $process = Start-Process $file $arguments -PassThru -NoNewWindow
    if ($process.WaitForExit($seconds * 1000)) { "$what ended with $($process.ExitCode)" } else { "$what is stuck"; Get-Process | Where-Object MainWindowTitle | Format-Table ProcessName, MainWindowTitle; Stop-Process $process -Force; Get-Process $program -ErrorAction SilentlyContinue | Stop-Process -Force }
}
Invoke-WebRequest https://download.sysinternals.com/files/ProcessMonitor.zip -OutFile pm.zip
Expand-Archive pm.zip pm
Limited 'Version, caged' cli/sourcebk.exe @('inside', $program, "`"{build}/bin/$program.exe --version`"") 40
Start-Process pm/Procmon64.exe '/AcceptEula', '/Quiet', '/Minimized', '/BackingFile', "$pwd\log.pml"
Start-Sleep 4
Limited 'Converting, caged' cli/sourcebk.exe @('inside', $program, "`"{build}/bin/$program.exe --batch {sample}/picture.png --save-as {sample}/caged.aseprite`"") 40
Start-Process pm/Procmon64.exe '/AcceptEula', '/Terminate' -Wait
Limited 'Converting, free' $exe @('--batch', "`"$work\sample\picture.png`"", '--save-as', "`"$work\sample\free.aseprite`"") 40
Get-ChildItem $work\sample | Format-Table Name, Length
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error', 'Windows Error Reporting' } -MaxEvents 6 -ErrorAction SilentlyContinue | ForEach-Object { $_.Message }
Start-Process pm/Procmon64.exe '/AcceptEula', '/Quiet', '/OpenLog', "$pwd\log.pml", '/SaveAs', "$pwd\log.csv" -Wait
Import-Csv log.csv | Where-Object { $_.'Process Name' -eq "$program.exe" } | Export-Csv shown/events.csv
