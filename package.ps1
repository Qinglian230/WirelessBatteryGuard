param([string]$Version='0.1.0')
$ErrorActionPreference='Stop'
if($Version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.]+)?$'){throw 'Invalid release version.'}
$binary=Join-Path $PSScriptRoot 'artifacts\WirelessBatteryGuard.exe'
if(-not(Test-Path -LiteralPath $binary)){throw 'Run build.ps1 -Test before packaging.'}
$dist=Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip=Join-Path $dist "WirelessBatteryGuard-$Version-win-x64.zip"
$files=@($binary,($binary+'.config'),(Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'README.zh-TW.md'),(Join-Path $PSScriptRoot 'LICENSE'))
Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
$hash=Get-FileHash -LiteralPath $zip -Algorithm SHA256
Set-Content -LiteralPath ($zip+'.sha256') -Value ($hash.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)) -Encoding Ascii
Write-Output $zip
