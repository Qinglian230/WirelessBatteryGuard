param([bool]$Prerelease=$true)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'version-tools.ps1')
$version=Get-GuardVersion -ProjectRoot $PSScriptRoot
& (Join-Path $PSScriptRoot 'validate-release.ps1') -Tag "v$version"
$request=[ordered]@{version=$version;prerelease=$Prerelease}
$json=ConvertTo-Json -InputObject $request
$path=Join-Path $PSScriptRoot 'releases\publish-request.json'
[IO.File]::WriteAllText($path,$json+"`n",(New-Object Text.UTF8Encoding($false)))
Write-Output "Prepared publish request for v$version. Review, commit and push releases/publish-request.json to main to build/test and publish the GitHub Release."
