function Get-GuardVersion {
    param([string]$ProjectRoot=$PSScriptRoot)
    $version=(Get-Content -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Raw).Trim()
    if($version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$'){throw 'VERSION must contain a three-part version, for example 0.1.1.'}
    foreach($part in $version.Split('.')){if([long]$part -gt 65534){throw 'Version components must be <=65534.'}}
    return $version
}
function Get-GuardReleaseNotes {
    param([string]$ProjectRoot=$PSScriptRoot,[string]$Version)
    $path=Join-Path $ProjectRoot "releases\$Version.md"
    if(-not(Test-Path -LiteralPath $path)){throw "Missing version-specific release notes: releases/$Version.md"}
    $notes=[IO.File]::ReadAllText($path)
    if($notes.Trim().Length -lt 20){throw 'Release notes are empty or too short.'}
    return $path
}
