@echo off
rem The same as Yarn's own, but without looking at NUL, which nothing in the sandbox may open.
rem Called in quotes and found by its name, "%~dp0" is the folder it was called from. In a call of its own it's this one.
goto start
:here
set "own=%~dp0"
exit /b
:start
setlocal
call :here
node "%own%yarn.js" %*
