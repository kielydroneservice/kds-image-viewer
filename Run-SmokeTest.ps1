param([string]$BuildDir = (Join-Path $PSScriptRoot 'release'))
$ErrorActionPreference='Stop'
$verified=Get-ChildItem $BuildDir -Directory -Filter 'verified-portable-*' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (!$verified) {throw 'Run Build.ps1 first.'}
$test=Join-Path $BuildDir ('smoke-test-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $test | Out-Null
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $verified.FullName 'ZoomPreviewSmoke.exe'
& $csc /nologo /platform:x64 /optimize+ /target:exe /main:ZoomPreviewSmoke /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" "$PSScriptRoot\Viewer.cs" "$PSScriptRoot\ZoomPreviewSmoke.cs"
if ($LASTEXITCODE -ne 0) {throw 'Smoke test compilation failed.'}
& $exe $test
if ($LASTEXITCODE -ne 0) {throw 'Smoke test failed.'}
Write-Output "Smoke test output: $test"
