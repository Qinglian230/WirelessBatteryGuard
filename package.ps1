param([string]$Version)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'version-tools.ps1')
$current=Get-GuardVersion -ProjectRoot $PSScriptRoot
if(-not $Version){$Version=$current}
if($Version -cne $current){throw 'Package version must match VERSION. Prepare and rebuild the new version first.'}
$notes=Get-GuardReleaseNotes -ProjectRoot $PSScriptRoot -Version $Version
$binary=Join-Path $PSScriptRoot 'artifacts\WirelessBatteryGuard.exe'
if(-not(Test-Path -LiteralPath $binary)){throw 'Run build.ps1 -Test before packaging.'}
$binaryVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo($binary).FileVersion
if($binaryVersion -ne "$Version.0"){throw "Binary version $binaryVersion does not match VERSION $Version. Rebuild first."}
$dist=Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip=Join-Path $dist "WirelessBatteryGuard-$Version-win-x64.zip"
$files=@($binary,($binary+'.config'),(Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'README.zh-TW.md'),(Join-Path $PSScriptRoot 'LICENSE'),(Join-Path $PSScriptRoot 'CHANGELOG.md'),(Join-Path $PSScriptRoot 'VERSION'),$notes)
Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
$hash=Get-FileHash -LiteralPath $zip -Algorithm SHA256
Set-Content -LiteralPath ($zip+'.sha256') -Value ($hash.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)) -Encoding Ascii
Write-Output $zip
