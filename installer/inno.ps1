# Gets Inno Setup, which makes the installer, into the folder inno. Only this exact one.
$ErrorActionPreference = 'Stop'
Invoke-WebRequest https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe -OutFile inno.exe
if ((Get-FileHash inno.exe).Hash -ne '8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0') { throw 'Inno Setup is not the file it should be.' }
Start-Process ./inno.exe '/VERYSILENT', '/CURRENTUSER', "/DIR=$pwd\inno" -Wait
