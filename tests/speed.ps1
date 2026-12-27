# Runs inside the sandbox and outside it, and prints how long simple things take in both.
param($headers, $here)
$files = [IO.Directory]::GetFiles($headers, '*.h') | Select-Object -First 200
function Time($name, $times, $what) { $w = [Diagnostics.Stopwatch]::StartNew(); try { for ($i = 0; $i -lt $times; $i++) { & $what $i } } catch { $name += " FAILED $($_.Exception.Message)" }; "{0}: {1:0.000} ms each" -f $name, ($w.Elapsed.TotalMilliseconds / $times) }
Time 'nothing' 2000 { param($i) }
Time 'open a header, first time' 200 { param($i) [IO.File]::OpenRead($files[$i % 200]).Dispose() }
Time 'open a header, again' 1000 { param($i) [IO.File]::OpenRead($files[$i % 200]).Dispose() }
Time 'read a header' 1000 { param($i) [void][IO.File]::ReadAllBytes($files[$i % 200]) }
Time 'a header that is not there' 1000 { param($i) [void][IO.File]::Exists("$headers\nothing$i.h") }
Time 'write a small file' 300 { param($i) [IO.File]::WriteAllText("$here\t$i.txt", 'x') }
Time 'write a large file' 10 { param($i) [IO.File]::WriteAllBytes("$here\big$i.bin", [byte[]]::new(20MB)) }
Time 'delete a file' 300 { param($i) [IO.File]::Delete("$here\t$i.txt") }
Time 'start a program' 30 { param($i) & "$env:SystemRoot\system32\hostname.exe" | Out-Null }
