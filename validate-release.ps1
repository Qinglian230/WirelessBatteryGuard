param([Parameter(Mandatory=$true)][string]$Tag,[string]$ProjectRoot=$PSScriptRoot)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'version-tools.ps1')
$version=Get-GuardVersion -ProjectRoot $ProjectRoot
if($Tag -cne "v$version"){throw "Release tag must match VERSION exactly: v$version"}
$null=Get-GuardReleaseNotes -ProjectRoot $ProjectRoot -Version $version
$changelog=[IO.File]::ReadAllText((Join-Path $ProjectRoot 'CHANGELOG.md'))
if($changelog -notmatch ('(?m)^## \['+[regex]::Escape($version)+'\] - \d{4}-\d{2}-\d{2}\s*$')){throw "CHANGELOG.md has no dated entry for $version."}
Write-Output "Validated $Tag and its archived notes/changelog."
