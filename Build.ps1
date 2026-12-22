# KDS Image Viewer build for Windows x64; uses the Windows .NET Framework compiler.
# No project files, system application settings, or other KDS programs are modified.
param([string]$OutputDir = (Join-Path $PSScriptRoot 'release'))
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$out = [IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Force $out | Out-Null
$csc = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '64-bit .NET Framework C# compiler not found.' }
$zip = Join-Path $out 'vips.zip'
$expected = '78E56BA30C267BA32FF965200534BD5721364CADBEAD8C4D595E44B58DFEFF15'
if (!(Test-Path $zip)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing 'https://github.com/libvips/build-win64-mxe/releases/download/v8.18.7/vips-dev-x64-all-8.18.7.zip' -OutFile $zip
}
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $expected) { throw 'Runtime checksum mismatch.' }
$viewer = Join-Path $out 'KDS Image Viewer.exe'
$uninstall = Join-Path $out 'Uninstall.exe'
$offline = Join-Path $out 'KDS-Image-Viewer-2.0.0-Full-Setup.exe'
$online = Join-Path $out 'KDS-Image-Viewer-2.0.0-Setup.exe'
$icon = Join-Path $src 'Viewer.ico'
$base = @('/nologo','/platform:x64','/optimize+','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/win32icon:$icon")
$docs = @("LICENSE","USER-MANUAL.txt","THIRD-PARTY-NOTICES.md","README.md") | ForEach-Object {"/resource:$src\$($_),$($_)"}
$setup = @('/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:Microsoft.CSharp.dll')
& $csc @base /target:winexe "/out:$viewer" "$src\Viewer.cs"
if ($LASTEXITCODE -ne 0) { throw 'Viewer build failed.' }
& $csc @base /target:exe "/out:$out\ViewerTest.exe" "$src\Viewer.cs"
if ($LASTEXITCODE -ne 0) { throw 'Viewer test build failed.' }
& $csc @base @setup /target:winexe "/out:$uninstall" "$src\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw 'Uninstaller build failed.' }
& $csc @base @setup @docs /target:winexe "/resource:$viewer,viewer.exe" "/resource:$uninstall,uninstall.exe" "/out:$online" "$src\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw 'Online setup build failed.' }
& $csc @base @setup @docs /target:winexe "/resource:$viewer,viewer.exe" "/resource:$uninstall,uninstall.exe" "/resource:$zip,vips.zip" "/out:$offline" "$src\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw 'Offline setup build failed.' }
# Verify the installed payload in an isolated build folder, without registering or installing it.
$verify = Join-Path $out ('verified-portable-' + [Guid]::NewGuid().ToString('N'))
$p = Start-Process -FilePath $offline -ArgumentList @('--verify-package', ('"' + $verify + '"')) -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "Package verification failed: $verify.error.txt" }
Copy-Item "$src\README.txt" "$verify\README.txt"
Compress-Archive -Path "$verify\*" -DestinationPath "$out\KDS-Image-Viewer-2.0.0-Portable.zip" -Force
Write-Output "Full setup: $offline"
Write-Output "Internet-required setup: $online"
Write-Output "Portable zip: $out\KDS-Image-Viewer-2.0.0-Portable.zip"
Write-Output "Verified extracted runtime: $verify"
