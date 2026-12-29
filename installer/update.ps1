# Lets an installed SourceBK update itself, from the window and in the background, and offers it things it has to refuse.
# Works with copies that trust a key made for this run and look for releases on this machine. The real key isn't needed here.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. $PSScriptRoot/helpers.ps1
New-Item -ItemType Directory -Force trial/web | Out-Null

$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$other = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$file = 'src/SourceBK.Engine/SelfUpdate.cs'
$code = Get-Content $file -Raw
$changed = $code -replace 'Key = "[^"]+"', "Key = ""$([Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo()))""" -replace 'From = "[^"]+"', 'From = "https://localhost:8443/"'
if ($changed -eq $code -or $changed -notmatch 'localhost:8443') { throw 'SelfUpdate.cs looks different than expected.' }
Set-Content $file $changed

dotnet publish src/SourceBK.Cli -c Release -r win-x64 -o publish/command
New-Item -ItemType Directory -Force publish/licenses | Out-Null
Set-Content publish/licenses/trial.txt 'x'
foreach ($version in '0.0.1', '0.0.2') {
    if (Test-Path publish/app) { Remove-Item -Recurse publish/app }
    dotnet publish src/SourceBK.App -c Release -r win-x64 -o publish/app "-p:Version=$version"
    inno/ISCC.exe /Q "/DVersion=$version" installer/sourcebk.iss
    Move-Item publish/SourceBK-Setup.exe "trial/$version.exe"
}

# A place to download from, as GitHub would be
$PSNativeCommandUseErrorActionPreference = $false
& "$env:ProgramFiles\Git\usr\bin\openssl.exe" req -x509 -newkey rsa:2048 -nodes -days 2 -subj '/CN=localhost' -addext 'subjectAltName=DNS:localhost' -keyout trial/web.key -out trial/web.crt 2>$null
Import-Certificate trial/web.crt -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
Set-Content trial/serve.py @'
import http.server, os, re, ssl
class Files(http.server.BaseHTTPRequestHandler):
    # GitHub sends a part of a file if it's asked for one. SourceBK relies on that.
    def do_GET(self):
        path = os.path.join("trial/web", os.path.basename(self.path))
        if not os.path.isfile(path): return self.send_error(404)
        data = open(path, "rb").read()
        part = re.fullmatch(r"bytes=(\d+)-(\d*)", self.headers.get("Range", ""))
        first = int(part[1]) if part else 0
        last = min(int(part[2]) if part and part[2] else len(data) - 1, len(data) - 1)
        self.send_response(206 if part else 200)
        if part: self.send_header("Content-Range", f"bytes {first}-{last}/{len(data)}")
        self.send_header("Content-Length", str(last - first + 1))
        self.end_headers()
        self.wfile.write(data[first:last + 1])
server = http.server.ThreadingHTTPServer(("localhost", 8443), Files)
context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
context.load_cert_chain("trial/web.crt", "trial/web.key")
server.socket = context.wrap_socket(server.socket, server_side=True)
server.serve_forever()
'@
$server = Start-Process python 'trial/serve.py' -PassThru -WindowStyle Hidden
Start-Sleep 3

# One command for a release: the three files, ready to be dragged onto GitHub's page
Set-Content trial/test.key $key.ExportEncryptedPkcs8PrivateKeyPem('a long password', [System.Security.Cryptography.PbeParameters]::new('Aes256Cbc', 'SHA256', 100000))
Set-Content trial/other.key $other.ExportEncryptedPkcs8PrivateKeyPem('a long password', [System.Security.Cryptography.PbeParameters]::new('Aes256Cbc', 'SHA256', 100000))
New-Item -ItemType Directory -Force "$HOME\Downloads" | Out-Null
Copy-Item trial/0.0.2.exe "$HOME\Downloads\SourceBK-Setup (1).exe"
$place = "$HOME\Downloads\SourceBK 0.0.2"
'a long password' | publish/command/sourcebk.exe release "$HOME\Downloads\SourceBK-Setup (1).exe" trial/other.key
Check 'a release with another key is refused' ($LASTEXITCODE -eq 1 -and -not (Test-Path $place))
Copy-Item trial/test.key "$HOME\sourcebk.key"
'a long password' | publish/command/sourcebk.exe release
Check 'a release takes one command' ($LASTEXITCODE -eq 0 -and ((Get-ChildItem $place).Name -join ' ') -eq 'SourceBK-Setup.exe sourcebk.json sourcebk.json.sig')
Remove-Item "$HOME\sourcebk.key"

function Offer($version, $signer, [switch]$Swapped) {
    Copy-Item trial/0.0.2.exe trial/web/SourceBK-Setup.exe -Force
    $manifest = [Text.Encoding]::UTF8.GetBytes((@{ format = 1; version = $version; installer = 'SourceBK-Setup.exe'; sha256 = (Get-FileHash trial/web/SourceBK-Setup.exe).Hash.ToLower() } | ConvertTo-Json))
    [IO.File]::WriteAllBytes("$pwd/trial/web/sourcebk.json", $manifest)
    [IO.File]::WriteAllBytes("$pwd/trial/web/sourcebk.json.sig", $signer.SignData($manifest, [System.Security.Cryptography.HashAlgorithmName]::SHA256))
    if ($Swapped) { Add-Content trial/web/SourceBK-Setup.exe 'x' }
}
function Have { ((Get-Item "$app\SourceBK.exe").VersionInfo.ProductVersion -split '\+')[0] }
function Reaches($version, $seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { try { if ((Have) -eq $version) { return $true } } catch { }; Start-Sleep 1 }
    return $false
}
function Old { Start-Process trial/0.0.1.exe '/VERYSILENT', '/CURRENTUSER', '/TYPE=light' -Wait }
function InBackground { Start-Process "$app\SourceBK.exe" '--check' -Wait; Start-Sleep 12 }

Old
Check 'the old one is there' ((Have) -eq '0.0.1')
$theme = "$home2\themes\Mine.json"
New-Item -ItemType Directory -Force (Split-Path $theme) | Out-Null
Set-Content $theme 'mine'

InBackground
Check 'without a release it stays' ((Have) -eq '0.0.1')
Offer '0.0.2' $other
InBackground
Check 'signed with another key: refused' ((Have) -eq '0.0.1')
Check 'and the log says so' ((Get-Content "$home2\sourcebk.log" -Tail 1) -like '*isn''t signed*')
Offer '0.0.2' $key -Swapped
InBackground
Check 'another installer than the signed one: refused' ((Have) -eq '0.0.1')
Check 'and for that reason' ((Get-Content "$home2\sourcebk.log" -Tail 1) -like '*isn''t the file it should be*')
Check 'and not kept' (-not (Test-Path "$home2\update\SourceBK-Setup.exe"))
Offer '0.0.1' $key
InBackground
Check 'the same version again: left alone' ((Have) -eq '0.0.1')

Offer '0.0.2' $key
Start-Process "$app\SourceBK.exe" '--check'
Check 'it updates itself in the background' (Reaches '0.0.2' 90)
Start-Sleep 8
Check 'without opening a window' (-not (Get-Process SourceBK -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0))
Check 'and it is still the light version' (Test-Path "$app\light")
Check 'what is the user''s stays' ((Get-Content $theme) -eq 'mine')

Copy-Item "$place\*" trial/web -Force # What that command made is what gets installed now.
Old
$window = Start-Process "$app\SourceBK.exe" -PassThru
Check 'the window says that there is a newer one' ($null -ne (WaitFor $window 'SourceBK 0.0.2 is out.' 30))
Picture 'a newer SourceBK'
Press $window 'Install it'
Check 'and it installs that' (Reaches '0.0.2' 90)
$end = (Get-Date).AddSeconds(40)
do { Start-Sleep 1; $window = Get-Process SourceBK -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1 } while (-not $window -and (Get-Date) -lt $end)
Check 'then the new one opens' ($null -ne $window)
Start-Sleep 3
Picture 'after updating itself'
Get-Content "$home2\sourcebk.log"
Stop-Process $server
if ($problems) { "$problems problems"; exit 1 }
