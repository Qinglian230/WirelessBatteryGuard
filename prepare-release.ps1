param(
    [Parameter(Mandatory=$true)][string]$Version,
    [Parameter(Mandatory=$true)][string]$NotesFile,
    [string]$ProjectRoot=$PSScriptRoot
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'version-tools.ps1')
$ProjectRoot=(Resolve-Path -LiteralPath $ProjectRoot).Path
$current=Get-GuardVersion -ProjectRoot $ProjectRoot
if($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$'){throw 'Use a three-part version such as 0.1.1.'}
foreach($part in $Version.Split('.')){if([long]$part -gt 65534){throw 'Version components must be <=65534.'}}
if([version]$Version -le [version]$current){throw "New version must be greater than $current."}
$archive=Join-Path $ProjectRoot "releases\$Version.md"
if(Test-Path -LiteralPath $archive){throw 'That version already has archived notes; do not overwrite version history.'}
$notes=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $NotesFile).Path).Trim()
if($notes.Length -lt 20){throw 'Provide meaningful release notes (at least 20 characters).'}
$changelogPath=Join-Path $ProjectRoot 'CHANGELOG.md'
$changelog=[IO.File]::ReadAllText($changelogPath)
$marker='## [Unreleased]'
if(-not $changelog.Contains($marker)){throw 'CHANGELOG.md is missing its Unreleased heading.'}
# Dates are supplied by the machine performing the release, not hardcoded in source.
$date=Get-Date -Format 'yyyy-MM-dd'
$updated=$changelog.Replace($marker,($marker+"`n`n## [$Version] - $date`n`n"+$notes))
$encoding=New-Object Text.UTF8Encoding($false)
New-Item -ItemType Directory -Force -Path (Split-Path $archive) | Out-Null
[IO.File]::WriteAllText($archive,"# v$Version`n`n$notes`n",$encoding)
[IO.File]::WriteAllText($changelogPath,$updated,$encoding)
[IO.File]::WriteAllText((Join-Path $ProjectRoot 'VERSION'),"$Version`n",$encoding)
Write-Output "Prepared v$Version. Review VERSION, CHANGELOG.md and releases/$Version.md before committing. Nothing was published or tagged."
