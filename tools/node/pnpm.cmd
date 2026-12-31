@echo off
rem What "pnpm" is in the scripts of a project. pnpm's own package leaves that to whatever installs it.
rem Called in quotes and found by its name, "%~dp0" is the folder it was called from. In a call of its own it's this one.
goto start
:here
set "own=%~dp0"
exit /b
:start
setlocal
call :here
node "%own%pnpm.cjs" %*
