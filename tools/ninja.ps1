# Builds Ninja from its official source with one change: the name of the channel it talks to compilers through.
# A sandboxed program on Windows may only open channels whose name starts with LOCAL\. Everything else is untouched.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$commit = '3441b633c2fe2c494e958780ba0f4227b1327634' # v1.13.2
$work = Join-Path $env:RUNNER_TEMP 'ninja'
git init --quiet $work
git -C $work fetch --quiet --depth 1 https://github.com/ninja-build/ninja $commit
git -C $work checkout --quiet FETCH_HEAD
$file = Join-Path $work 'src/subprocess-win32.cc'
$before = [IO.File]::ReadAllText($file)
$after = $before.Replace('\\\\.\\pipe\\ninja_pid', '\\\\.\\pipe\\LOCAL\\ninja_pid')
if ($after -eq $before) { throw 'Ninja changed. Look at the channel name again.' }
[IO.File]::WriteAllText($file, $after)
cmake -S $work -B "$work/build" -A x64 -DBUILD_TESTING=OFF -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded
cmake --build "$work/build" --config Release --target ninja
$to = Join-Path $PSScriptRoot 'bundled/ninja'
New-Item -ItemType Directory -Force $to | Out-Null
Copy-Item "$work/build/Release/ninja.exe", "$work/COPYING" $to
& "$to/ninja.exe" --version
