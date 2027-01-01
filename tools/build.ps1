# Builds the tools that come with SourceBK.
#
# Ninja, from its official source with two changes, both needed inside Windows' sandbox:
# - A sandboxed program may only open channels (named pipes) whose name starts with LOCAL\.
# - It may not open the NUL device. SourceBK hands it one as its input, so Ninja passes that on instead.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$commit = '3441b633c2fe2c494e958780ba0f4227b1327634' # v1.13.2
$work = Join-Path $env:RUNNER_TEMP 'ninja'
git init --quiet $work
git -C $work fetch --quiet --depth 1 https://github.com/ninja-build/ninja $commit
git -C $work checkout --quiet FETCH_HEAD
$file = Join-Path $work 'src/subprocess-win32.cc'
$before = [IO.File]::ReadAllText($file)
$pipe = $before.Replace('\\\\.\\pipe\\ninja_pid', '\\\\.\\pipe\\LOCAL\\ninja_pid')
$after = $pipe.Replace('    Fatal("couldn''t open nul");', '    if (!DuplicateHandle(GetCurrentProcess(), GetStdHandle(STD_INPUT_HANDLE), GetCurrentProcess(), &nul, 0, TRUE, DUPLICATE_SAME_ACCESS)) Fatal("couldn''t open nul");')
if ($pipe -eq $before -or $after -eq $pipe) { throw 'Ninja changed. Look at both places again.' }
[IO.File]::WriteAllText($file, $after)
cmake -S $work -B "$work/build" -A x64 -DBUILD_TESTING=OFF -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded
cmake --build "$work/build" --config Release --target ninja
$to = Join-Path $PSScriptRoot 'bundled/ninja'
New-Item -ItemType Directory -Force $to | Out-Null
Copy-Item "$work/build/Release/ninja.exe", "$work/COPYING" $to
& "$to/ninja.exe" --version

# The stand-in for git, see tools/git/git.c.
cmake -S "$PSScriptRoot/git" -B "$env:RUNNER_TEMP/git" -A x64
cmake --build "$env:RUNNER_TEMP/git" --config Release
New-Item -ItemType Directory -Force "$PSScriptRoot/bundled/git" | Out-Null
Copy-Item "$env:RUNNER_TEMP/git/Release/git.exe" "$PSScriptRoot/bundled/git"

# The way out of the sandbox for builds that download packages, see tools/door/door.c.
cmake -S "$PSScriptRoot/door" -B "$env:RUNNER_TEMP/door" -A x64
cmake --build "$env:RUNNER_TEMP/door" --config Release
New-Item -ItemType Directory -Force "$PSScriptRoot/bundled/door" | Out-Null
Copy-Item "$env:RUNNER_TEMP/door/Release/door.exe" "$PSScriptRoot/bundled/door"

# Stands in for command line tools that SourceBK has built, see tools/shim/shim.c.
cmake -S "$PSScriptRoot/shim" -B "$env:RUNNER_TEMP/shim" -A x64
cmake --build "$env:RUNNER_TEMP/shim" --config Release
New-Item -ItemType Directory -Force "$PSScriptRoot/bundled/shim" | Out-Null
Copy-Item "$env:RUNNER_TEMP/shim/Release/shim.exe" "$PSScriptRoot/bundled/shim"

# For Rust's compiler, see tools/rust/paths.c.
cmake -S "$PSScriptRoot/rust" -B "$env:RUNNER_TEMP/rust" -A x64
cmake --build "$env:RUNNER_TEMP/rust" --config Release
New-Item -ItemType Directory -Force "$PSScriptRoot/bundled/rust" | Out-Null
Copy-Item "$env:RUNNER_TEMP/rust/Release/starter.exe" "$PSScriptRoot/bundled/rust"
Copy-Item (Get-ChildItem "$env:RUNNER_TEMP/rust" -Recurse -Filter paths.obj)[0] "$PSScriptRoot/bundled/rust"
